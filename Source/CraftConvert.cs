// Turns armour panels in a saved craft into mesh armour, either one mesh each or joined.
// Works on the craft's ConfigNode only, so it can be tested outside KSP.

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BDArmoryProcPanels
{
    public class ConvertException : Exception { public ConvertException(string message) : base(message) { } }

    public class ArmorShape
    {
        public string id;   // partname_craftID, as in the craft file
        public string kind; // panels are only joined with others of the same kind (thickness and material)
        // the middle of its plate, from its position and rotation, in metres
        public List<Vector3> verts = new List<Vector3>();
        public List<List<int>> faces = new List<List<int>>();
    }

    public class ConvertResult
    {
        public int panels, meshes;
        public int pairs;    // of meshes that mirror each other and are symmetry counterparts
        public int unlinked; // ...and that couldn't be made counterparts
    }

    public static class CraftConvert
    {
        public const string PartName = "BDPP.MeshArmor"; // as KSP writes it: _ in a part's name becomes a dot
        const string MeshModuleName = "ModuleBDMeshArmor";
        static readonly string[] MeshSettings = { "mergeAngles", "hitboxMode", "hitboxCount" };
        const float JoinDistance = 1e-3f; // corners this close (m) become one vertex when panels are joined

        class Item
        {
            public ConfigNode node;
            public string id;
            public Item parent, newParent;
            public int depth;
            public Vector3 pos;
            public Quaternion rot;
            public ArmorShape panel; // null for the other parts
            public Item into;       // the panel whose part takes this one's place (itself, unless joined)
            public Vector3 newPos;
            public Quaternion newRot;
            public Item mirror;     // the welded mesh on the other side that this one becomes the symmetry counterpart of
            public List<Item> children = new List<Item>();
        }

        // Panels that become one mesh.
        class Weld
        {
            public Item main; // the one whose part becomes the mesh
            public List<Item> panels;
            public List<Vector3> verts = new List<Vector3>();
            public List<List<int>> faces = new List<List<int>>();
            public bool middle; // of two sides
            public Weld other;  // the same on the other side
            public bool onRight;
            public Vector3 mirrorShift; // see ModuleBDMeshArmor
        }

        struct Mirror
        {
            public Vector3 normal; public float offset;
            public float Side(Vector3 p) { return Vector3.Dot(p, normal) - offset; }
            public Vector3 Reflect(Vector3 p) { return p - normal * (2f * Side(p)); }
        }

        // join: into one mesh per kind instead of each its own. sides: when joining, panels that mirror each other go into
        // two meshes, one per side, and the rest into one in the middle.
        // hasModule: whether the mesh part has a module of that name. Others are left behind.
        public static ConvertResult Convert(ConfigNode craft, List<ArmorShape> panels, bool join, bool sides, Func<string, bool> hasModule, int maxVerts, float maxSize)
        {
            List<Item> items = Read(craft, panels);
            ConvertResult result = new ConvertResult();
            Item root = items.Find(i => i.parent == null);
            Dictionary<string, Item> byId = new Dictionary<string, Item>();
            foreach (Item i in items) byId[i.id] = i;
            Mirror mirror = join && sides ? FindMirror(items, byId, root) : default(Mirror);
            List<Weld> welds = Group(items, join, sides, mirror);

            // shapes first: they may turn out not to fit in one part
            foreach (Weld w in welds)
            {
                foreach (Item i in w.panels) i.into = w.main;
                Build(w, join, root, mirror);
                if (w.verts.Count > maxVerts) throw new ConvertException("joined, that's " + w.verts.Count + " vertices, and a mesh panel can have " + maxVerts + ". Select fewer panels.");
                foreach (Vector3 v in w.verts)
                    if (Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z))) > maxSize)
                        throw new ConvertException("joined, that's more than " + (maxSize * 2f).ToString("0.#", CultureInfo.InvariantCulture) + " m across. Select fewer panels.");
                result.panels += w.panels.Count;
                result.meshes++;
            }

            // a joined mesh always goes on the root part; the root's own mesh is the root
            foreach (Item i in items)
                i.newParent = join && i.into == i ? (i == Into(root) ? null : Into(root)) : i.parent != null ? Into(i.parent) : null;
            foreach (Weld w in welds)
                if (w.other != null && w.onRight)
                {
                    if (LinkSides(w, Into(root), mirror)) result.pairs++;
                    else result.unlinked++;
                }

            foreach (Weld w in welds)
            {
                Item mesh = null; // the mesh panel closest to the root, whose settings the joined one takes
                foreach (Item i in w.panels) if (MeshModule(i.node) != null && (mesh == null || i.depth < mesh.depth)) mesh = i;
                SetModules(w.main.node, mesh != null ? MeshModule(mesh.node) : null, w, hasModule);
            }
            foreach (Item i in items) if (i.into == null || i.into == i) Rewire(i);
            if (join) DropJoined(craft, items, byId);

            // last, every mention of a panel anywhere in the craft (links, symmetry, struts' targets...)
            Dictionary<string, KeyValuePair<string, string>> ids = new Dictionary<string, KeyValuePair<string, string>>();
            foreach (Item i in items)
                if (i.panel != null) ids[Number(i.id)] = new KeyValuePair<string, string>(i.id, PartName + "_" + Number(i.into.id));
            foreach (ConfigNode n in craft.GetNodes("PART")) Rename(n, ids);
            return result;
        }

        // The mesh, around its part's origin. When not joining, that stays where it was. A joined mesh gets the craft's own axes, and the
        // middle of the mesh as its origin.
        static void Build(Weld w, bool join, Item root, Mirror mirror)
        {
            Item b = w.main;
            if (join) b.newRot = root.rot;
            Quaternion back = Quaternion.Inverse(b.newRot);
            foreach (Item i in w.panels)
            {
                int first = w.verts.Count;
                foreach (Vector3 v in i.panel.verts) w.verts.Add(back * (i.pos + i.rot * v - b.pos));
                foreach (List<int> f in i.panel.faces) w.faces.Add(f.ConvertAll(k => k + first));
            }
            if (!join) return;
            Vector3 mid = b.newRot * Middle(w.verts);
            if (w.middle) mid = mid - mirror.normal * mirror.Side(b.pos + mid); // KSP mirrors what's on it around its origin
            b.newPos = b.pos + mid;
            for (int i = 0; i < w.verts.Count; i++) w.verts[i] = w.verts[i] - back * mid;
            MeshGeometry.MergeSamePlace(w.verts, w.faces, JoinDistance);
        }

        // ---------- two sides ----------
        // The plane most of the craft's symmetry pairs mirror across.
        static Mirror FindMirror(List<Item> items, Dictionary<string, Item> byId, Item root)
        {
            Vector3 right = root.rot * Vector3.right;
            Mirror best = new Mirror { normal = right, offset = Vector3.Dot(root.pos, right) };
            List<Mirror> all = new List<Mirror>();
            foreach (Item i in items)
                foreach (string s in i.node.GetValues("sym"))
                {
                    Item c;
                    if (!byId.TryGetValue(s, out c) || (i.pos - c.pos).magnitude < 0.01f) continue;
                    Vector3 n = (i.pos - c.pos).normalized;
                    if (Vector3.Dot(n, right) < 0) n = n * -1f;
                    all.Add(new Mirror { normal = n, offset = Vector3.Dot((i.pos + c.pos) * 0.5f, n) });
                }
            int most = 0;
            foreach (Mirror m in all)
            {
                int votes = all.FindAll(o => Vector3.Dot(o.normal, m.normal) > 0.9999f && Mathf.Abs(o.offset - m.offset) < 0.005f).Count;
                if (votes > most) { most = votes; best = m; }
            }
            // the root's own axis is more exact than one worked out from two positions
            if (Vector3.Dot(best.normal, right) > 0.9999f && most > 0)
            {
                List<float> offsets = all.FindAll(o => Vector3.Dot(o.normal, best.normal) > 0.9999f && Mathf.Abs(o.offset - best.offset) < 0.005f)
                    .ConvertAll(o => o.offset);
                offsets.Sort();
                best = new Mirror { normal = right, offset = offsets[offsets.Count / 2] };
            }
            return best;
        }

        // Splits panels into the two sides, in the same order, and the ones without a mirror image.
        static void Split(List<Item> panels, Mirror mirror, List<Item> left, List<Item> right, List<Item> middle)
        {
            const float close = 0.005f;
            Dictionary<Item, List<Vector3>> world = new Dictionary<Item, List<Vector3>>();
            foreach (Item i in panels) world[i] = i.panel.verts.ConvertAll(v => i.pos + i.rot * v);
            HashSet<Item> done = new HashSet<Item>();
            foreach (Item i in panels)
            {
                if (done.Contains(i)) continue;
                List<Vector3> image = world[i].ConvertAll(v => mirror.Reflect(v));
                Predicate<Item> same = c => world[c].Count == image.Count
                    && image.TrueForAll(v => world[c].Exists(o => (o - v).magnitude < close)) && world[c].TrueForAll(o => image.Exists(v => (o - v).magnitude < close));
                if (same(i)) { middle.Add(i); continue; }
                HashSet<string> sym = new HashSet<string>(i.node.GetValues("sym"));
                Item twin = panels.Find(c => c != i && !done.Contains(c) && sym.Contains(c.id) && same(c)) ?? panels.Find(c => c != i && !done.Contains(c) && same(c));
                if (twin == null || Mathf.Abs(mirror.Side(Middle(world[i]))) < 1e-4f) { middle.Add(i); continue; }
                done.Add(i); done.Add(twin);
                bool onRight = mirror.Side(Middle(world[i])) > 0;
                right.Add(onRight ? i : twin);
                left.Add(onRight ? twin : i);
            }
        }

        // Makes the two sides symmetry counterparts, if KSP can mirror one to the other: it does that across the root part.
        static bool LinkSides(Weld w, Item root, Mirror mirror)
        {
            Item a = w.main, b = w.other.main;
            Vector3 right = a.newRot * Vector3.right;
            float off = mirror.Side(root.newPos); // the root isn't always exactly in the middle of the panels
            float distance = 2f * Vector3.Dot(a.newPos - root.newPos, right);
            if (a == root || b == root || Vector3.Dot(mirror.normal, right) < 0.9999f || Mathf.Abs(distance) < 0.01f) return false;
            a.mirror = b;
            b.mirror = a;
            b.newPos = a.newPos - right * distance;
            // the mesh still has to be where the panels were, not where that puts it
            w.mirrorShift = w.other.mirrorShift = new Vector3(-2f * off, 0f, 0f);
            w.other.verts = w.verts.ConvertAll(v => new Vector3(-v.x - 2f * off, v.y, v.z));
            w.other.faces = w.faces.ConvertAll(f => new List<int>(f));
            return true;
        }

        static Item Into(Item i) { return i.into ?? i; }

        static List<Item> Read(ConfigNode craft, List<ArmorShape> panels)
        {
            Dictionary<string, ArmorShape> byId = new Dictionary<string, ArmorShape>();
            foreach (ArmorShape p in panels) byId[p.id] = p;
            List<Item> items = new List<Item>();
            Dictionary<string, Item> all = new Dictionary<string, Item>();
            int found = 0;
            foreach (ConfigNode n in craft.GetNodes("PART"))
            {
                Item i = new Item { node = n, id = n.GetValue("part"), pos = KSPUtil.ParseVector3(n.GetValue("pos")), rot = KSPUtil.ParseQuaternion(n.GetValue("rot")) };
                i.newPos = i.pos; i.newRot = i.rot;
                if (byId.TryGetValue(i.id, out i.panel)) found++;
                items.Add(i);
                all[i.id] = i;
            }
            if (found != byId.Count) throw new ConvertException("a selected panel isn't part of the craft");
            foreach (Item i in items)
                foreach (string link in i.node.GetValues("link"))
                {
                    Item c;
                    if (!all.TryGetValue(link, out c)) continue;
                    c.parent = i;
                    i.children.Add(c);
                }
            foreach (Item i in items)
                for (Item p = i.parent; p != null; p = p.parent)
                    if (++i.depth > items.Count) throw new ConvertException("the craft's parts are linked in a loop");
            return items;
        }

        // The panel closest to the craft's root in each group is the one the others join. Its parent is always closer to
        // the root still, so moving the others' children over to it can't make a loop.
        static List<Weld> Group(List<Item> items, bool join, bool sides, Mirror mirror)
        {
            Dictionary<string, List<Item>> byKind = new Dictionary<string, List<Item>>();
            List<List<Item>> order = new List<List<Item>>();
            foreach (Item i in items)
            {
                if (i.panel == null) continue;
                List<Item> l;
                string kind = join ? i.panel.kind : i.id;
                if (!byKind.TryGetValue(kind, out l)) { l = new List<Item>(); byKind[kind] = l; order.Add(l); }
                l.Add(i);
            }
            List<Weld> welds = new List<Weld>();
            foreach (List<Item> l in order)
            {
                if (!join || !sides) { welds.Add(NewWeld(l)); continue; }
                List<Item> left = new List<Item>(), right = new List<Item>(), middle = new List<Item>();
                Split(l, mirror, left, right, middle);
                if (middle.Count > 0) { Weld m = NewWeld(middle); m.middle = true; welds.Add(m); }
                if (left.Count == 0) continue;
                Weld a = NewWeld(right), b = NewWeld(left);
                // the same panel on both sides, if both are the closest to the root
                Item twin = left[right.IndexOf(a.main)];
                if (twin.depth == b.main.depth) b.main = twin;
                a.other = b; b.other = a; a.onRight = true;
                welds.Add(a); welds.Add(b);
            }
            return welds;
        }

        static Weld NewWeld(List<Item> panels)
        {
            Item b = panels[0];
            foreach (Item i in panels) if (i.depth < b.depth) b = i;
            return new Weld { main = b, panels = panels };
        }

        static Vector3 Middle(List<Vector3> v)
        {
            Vector3 lo = v[0], hi = v[0];
            foreach (Vector3 p in v)
            {
                lo = new Vector3(Mathf.Min(lo.x, p.x), Mathf.Min(lo.y, p.y), Mathf.Min(lo.z, p.z));
                hi = new Vector3(Mathf.Max(hi.x, p.x), Mathf.Max(hi.y, p.y), Mathf.Max(hi.z, p.z));
            }
            return (lo + hi) * 0.5f;
        }

        static ConfigNode MeshModule(ConfigNode part)
        {
            foreach (ConfigNode m in part.GetNodes("MODULE")) if (m.GetValue("name") == MeshModuleName) return m;
            return null;
        }

        // Keeps the armour settings, paint and so on, with the mesh in place of the panel's own shape.
        static void SetModules(ConfigNode part, ConfigNode settings, Weld w, Func<string, bool> hasModule)
        {
            ConfigNode mesh = new ConfigNode("MODULE");
            mesh.AddValue("name", MeshModuleName);
            mesh.AddValue("isEnabled", "True");
            mesh.AddValue("meshVerts", MeshGeometry.FormatVerts(w.verts));
            mesh.AddValue("meshFaces", MeshGeometry.FormatFaces(w.faces));
            if (w.mirrorShift.magnitude > 1e-5f) mesh.AddValue("mirrorShift", KSPUtil.WriteVector(w.mirrorShift));
            foreach (string s in MeshSettings)
            {
                string v = settings != null ? settings.GetValue(s) : null;
                if (v == "Flat") v = "Exact"; // one flat plate is no hitbox for several panels
                if (v != null) mesh.AddValue(s, v);
            }
            mesh.AddValue("stagingEnabled", "True");

            ConfigNode[] old = part.GetNodes("MODULE");
            part.RemoveNodes("MODULE");
            bool added = false;
            foreach (ConfigNode m in old)
            {
                string name = m.GetValue("name");
                if (name != MeshModuleName && hasModule(name)) part.AddNode(m);
                if (name == "HitpointTracker") { part.AddNode(mesh); added = true; } // the same order as in the part's config
            }
            if (!added) part.AddNode(mesh);
        }

        // Mesh armour has no stack nodes, so whatever was attached by one is surface attached instead, in the same place.
        static void Rewire(Item i)
        {
            ConfigNode n = i.node;
            bool panel = i.panel != null;
            Item parent = i.newParent;
            bool parentPanel = parent != null && parent.panel != null, sameParent = parent == i.parent;

            if (panel) { n.RemoveValues("attN"); n.SetValue("mir", "1,1,1"); }
            else
                foreach (ConfigNode.Value v in n.values)
                {
                    if (v.name != "attN") continue;
                    foreach (Item c in Neighbours(i))
                        if (c.panel != null) v.value = v.value.Replace("," + c.id + "_", ",Null_0_");
                }

            if (parent != null && (panel || parentPanel))
            {
                string old = n.GetValue("srfN");
                string[] f = old != null ? old.Split(',') : new string[0];
                // node, part, collider (a panel's own no longer exists), position, direction, position again
                string at = !panel && f.Length >= 6 ? f[3] + "," + f[4] + "," + f[5] : "0|0|0,0|1|0,0|0|0";
                string collider = !parentPanel && sameParent && f.Length >= 6 ? f[2] : "";
                n.RemoveValues("srfN");
                n.AddValue("srfN", "srfAttach," + parent.id + "," + collider + "," + at);
                n.SetValue("attm", "1");
            }

            bool moved = i.newPos != i.pos || !i.newRot.Equals(i.rot) || (parent != null && (parent != i.parent || parent.newPos != parent.pos || !parent.newRot.Equals(parent.rot)));
            if (!moved) return;
            Quaternion back = parent != null ? Quaternion.Inverse(parent.newRot) : Quaternion.identity;
            n.SetValue("pos", KSPUtil.WriteVector(i.newPos));
            n.SetValue("rot", KSPUtil.WriteQuaternion(i.newRot));
            n.SetValue("attPos", "0,0,0");
            n.SetValue("attPos0", KSPUtil.WriteVector(parent != null ? back * (i.newPos - parent.newPos) : i.newPos));
            n.SetValue("attRot", "0,0,0,1");
            n.SetValue("attRot0", KSPUtil.WriteQuaternion(parent != null ? back * i.newRot : i.newRot));
        }

        static IEnumerable<Item> Neighbours(Item i)
        {
            if (i.parent != null) yield return i.parent;
            foreach (Item c in i.children) yield return c;
        }

        // Takes out the panels that are now part of another one's mesh, and hangs their children on that one.
        static void DropJoined(ConfigNode craft, List<Item> items, Dictionary<string, Item> byId)
        {
            Dictionary<Item, List<Item>> children = new Dictionary<Item, List<Item>>();
            foreach (Item i in items)
            {
                if (i.into != null && i.into != i) continue;
                children[i] = new List<Item>();
            }
            foreach (Item i in items)
                if (i.newParent != null && children.ContainsKey(i)) children[i.newParent].Add(i);

            foreach (Item i in children.Keys)
            {
                i.node.RemoveValues("link");
                foreach (Item c in children[i]) i.node.AddValue("link", c.id);
            }
            // all worked out before any is changed, because they depend on each other
            Dictionary<Item, List<string>> syms = new Dictionary<Item, List<string>>();
            foreach (Item i in children.Keys)
                syms[i] = i.into == null ? new List<string>(i.node.GetValues("sym")).FindAll(s => StillSymmetric(i, s, byId))
                    : i.mirror != null ? new List<string> { i.mirror.id } : new List<string>();
            foreach (Item i in children.Keys)
            {
                i.node.RemoveValues("sym");
                foreach (string s in syms[i]) i.node.AddValue("sym", s);
                if (i.mirror != null) { i.node.RemoveValues("symMethod"); i.node.AddValue("symMethod", "Mirror"); }
            }

            // parents before their children, as KSP writes them
            craft.RemoveNodes("PART");
            List<Item> tops = new List<Item>();
            foreach (Item i in items) if (children.ContainsKey(i) && i.newParent == null) tops.Add(i);
            Stack<Item> next = new Stack<Item>();
            for (int t = tops.Count - 1; t >= 0; t--) next.Push(tops[t]);
            while (next.Count > 0)
            {
                Item i = next.Pop();
                craft.AddNode(i.node);
                List<Item> c = children[i];
                for (int k = c.Count - 1; k >= 0; k--) next.Push(c[k]);
            }
        }

        // Counterparts are on the same part, or on counterparts. When only one side of a symmetry pair is joined, what's on
        // the two sides isn't symmetric any more either.
        static bool StillSymmetric(Item i, string counterpart, Dictionary<string, Item> byId)
        {
            Item c;
            if (!byId.TryGetValue(counterpart, out c) || c == i || i.into != null || c.into != null) return false;
            while (i.parent != c.parent && i.parent != null && c.parent != null)
            {
                i = i.parent; c = c.parent;
                if (i.into != null || c.into != null) return Into(i) == Into(c) || (Into(i).mirror != null && Into(i).mirror == Into(c));
            }
            return true;
        }

        static string Number(string id) { return id.Substring(id.LastIndexOf('_') + 1); }

        static void Rename(ConfigNode n, Dictionary<string, KeyValuePair<string, string>> ids)
        {
            foreach (ConfigNode.Value v in n.values) v.value = Rename(v.value, ids);
            foreach (ConfigNode c in n.nodes) Rename(c, ids);
        }

        // ids: by craft number, the id to look for and what to put there
        public static string Rename(string s, Dictionary<string, KeyValuePair<string, string>> ids)
        {
            int from = 0;
            while (s != null && (from = s.IndexOf('_', from)) >= 0)
            {
                int end = from + 1;
                while (end < s.Length && s[end] >= '0' && s[end] <= '9') end++;
                KeyValuePair<string, string> id;
                int start = end;
                if (end - from > 1 && ids.TryGetValue(s.Substring(from + 1, end - from - 1), out id)) start = end - id.Key.Length;
                else id = default(KeyValuePair<string, string>);
                if (id.Key != null && start >= 0 && string.CompareOrdinal(s, start, id.Key, 0, id.Key.Length) == 0
                    && (start == 0 || !(char.IsLetterOrDigit(s[start - 1]) || s[start - 1] == '.')))
                {
                    s = s.Substring(0, start) + id.Value + s.Substring(end);
                    end = start + id.Value.Length;
                }
                from = end;
            }
            return s;
        }
    }
}
