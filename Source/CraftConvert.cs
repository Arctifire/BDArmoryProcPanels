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
            public Item parent;
            public int depth;
            public Vector3 pos;
            public Quaternion rot;
            public ArmorShape panel; // null for the other parts
            public Item into;       // the panel whose part takes this one's place (itself, unless joined)
            public Vector3 newPos;
            public List<Item> children = new List<Item>();
        }

        // hasModule: whether the mesh part has a module of that name. Others are left behind.
        public static ConvertResult Convert(ConfigNode craft, List<ArmorShape> panels, bool join, Func<string, bool> hasModule, int maxVerts, float maxSize)
        {
            List<Item> items = Read(craft, panels);
            ConvertResult result = new ConvertResult();
            List<KeyValuePair<Item, List<Item>>> groups = Group(items, join);

            // shapes first: they may turn out not to fit in one part
            foreach (KeyValuePair<Item, List<Item>> g in groups)
            {
                Item b = g.Key;
                List<Vector3> verts = new List<Vector3>();
                List<List<int>> faces = new List<List<int>>();
                Item mesh = null; // the mesh panel closest to the root, whose settings the joined one takes
                Quaternion back = Quaternion.Inverse(b.rot);
                foreach (Item i in g.Value)
                {
                    i.into = b;
                    int first = verts.Count;
                    foreach (Vector3 v in i.panel.verts) verts.Add(back * (i.pos + i.rot * v - b.pos));
                    foreach (List<int> f in i.panel.faces) faces.Add(f.ConvertAll(k => k + first));
                    if (MeshModule(i.node) != null && (mesh == null || i.depth < mesh.depth)) mesh = i;
                }
                if (g.Value.Count > 1)
                {
                    Vector3 mid = Middle(verts); // the part's origin moves to the middle of the mesh
                    for (int i = 0; i < verts.Count; i++) verts[i] = verts[i] - mid;
                    b.newPos = b.pos + b.rot * mid;
                    MeshGeometry.MergeSamePlace(verts, faces, JoinDistance);
                }
                if (verts.Count > maxVerts) throw new ConvertException("joined, that's " + verts.Count + " vertices, and a mesh panel can have " + maxVerts + ". Select fewer panels.");
                foreach (Vector3 v in verts)
                    if (Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z))) > maxSize)
                        throw new ConvertException("joined, that's more than " + (maxSize * 2f).ToString("0.#", CultureInfo.InvariantCulture) + " m across. Select fewer panels.");

                SetModules(b.node, mesh != null ? MeshModule(mesh.node) : null, verts, faces, hasModule);
                result.panels += g.Value.Count;
                result.meshes++;
            }

            foreach (Item i in items) if (i.into == null || i.into == i) Rewire(i);
            if (join) DropJoined(craft, items);

            // last, every mention of a panel anywhere in the craft (links, symmetry, struts' targets...)
            Dictionary<string, KeyValuePair<string, string>> ids = new Dictionary<string, KeyValuePair<string, string>>();
            foreach (Item i in items)
                if (i.panel != null) ids[Number(i.id)] = new KeyValuePair<string, string>(i.id, PartName + "_" + Number(i.into.id));
            foreach (ConfigNode n in craft.GetNodes("PART")) Rename(n, ids);
            return result;
        }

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
                i.newPos = i.pos;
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
        static List<KeyValuePair<Item, List<Item>>> Group(List<Item> items, bool join)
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
            List<KeyValuePair<Item, List<Item>>> groups = new List<KeyValuePair<Item, List<Item>>>();
            foreach (List<Item> l in order)
            {
                Item b = l[0];
                foreach (Item i in l) if (i.depth < b.depth) b = i;
                groups.Add(new KeyValuePair<Item, List<Item>>(b, l));
            }
            return groups;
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
        static void SetModules(ConfigNode part, ConfigNode settings, List<Vector3> verts, List<List<int>> faces, Func<string, bool> hasModule)
        {
            ConfigNode mesh = new ConfigNode("MODULE");
            mesh.AddValue("name", MeshModuleName);
            mesh.AddValue("isEnabled", "True");
            mesh.AddValue("meshVerts", MeshGeometry.FormatVerts(verts));
            mesh.AddValue("meshFaces", MeshGeometry.FormatFaces(faces));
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
            Item parent = i.parent != null && i.parent.into != null ? i.parent.into : i.parent;
            bool parentPanel = i.parent != null && i.parent.panel != null;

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
                string collider = !parentPanel && f.Length >= 6 ? f[2] : "";
                n.RemoveValues("srfN");
                n.AddValue("srfN", "srfAttach," + parent.id + "," + collider + "," + at);
                n.SetValue("attm", "1");
            }

            bool moved = i.newPos != i.pos || (parent != null && (parent != i.parent || parent.newPos != parent.pos));
            if (!moved) return;
            Quaternion back = parent != null ? Quaternion.Inverse(parent.rot) : Quaternion.identity;
            n.SetValue("pos", KSPUtil.WriteVector(i.newPos));
            n.SetValue("attPos", "0,0,0");
            n.SetValue("attPos0", KSPUtil.WriteVector(parent != null ? back * (i.newPos - parent.newPos) : i.newPos));
            n.SetValue("attRot", "0,0,0,1");
            n.SetValue("attRot0", KSPUtil.WriteQuaternion(parent != null ? back * i.rot : i.rot));
        }

        static IEnumerable<Item> Neighbours(Item i)
        {
            if (i.parent != null) yield return i.parent;
            foreach (Item c in i.children) yield return c;
        }

        // Takes out the panels that are now part of another one's mesh, and hangs their children on that one.
        static void DropJoined(ConfigNode craft, List<Item> items)
        {
            HashSet<Item> joined = new HashSet<Item>(); // everything in a mesh made of several panels
            foreach (Item i in items) if (i.into != null && i.into != i) { joined.Add(i); joined.Add(i.into); }
            if (joined.Count == 0) return;
            Dictionary<string, Item> byId = new Dictionary<string, Item>();
            foreach (Item i in items) byId[i.id] = i;

            Item root = null;
            Dictionary<Item, List<Item>> children = new Dictionary<Item, List<Item>>();
            foreach (Item i in items)
            {
                if (i.into != null && i.into != i) continue;
                children[i] = new List<Item>();
                if (i.parent == null && root == null) root = i;
            }
            foreach (Item i in items)
                if (i.parent != null && children.ContainsKey(i)) children[i.parent.into != null ? i.parent.into : i.parent].Add(i);

            foreach (Item i in children.Keys)
            {
                i.node.RemoveValues("link");
                foreach (Item c in children[i]) i.node.AddValue("link", c.id);
                // one mesh made from both sides of a symmetry pair has no counterpart
                string[] sym = i.node.GetValues("sym");
                i.node.RemoveValues("sym");
                foreach (string s in sym) if (StillSymmetric(i, s, byId, joined)) i.node.AddValue("sym", s);
            }

            // parents before their children, as KSP writes them
            craft.RemoveNodes("PART");
            List<Item> tops = new List<Item>();
            foreach (Item i in items) if (children.ContainsKey(i) && i.parent == null) tops.Add(i);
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
        static bool StillSymmetric(Item i, string counterpart, Dictionary<string, Item> byId, HashSet<Item> joined)
        {
            Item c;
            if (!byId.TryGetValue(counterpart, out c)) return false;
            while (true)
            {
                if (joined.Contains(i) || joined.Contains(c)) return i.into != null && i.into == c.into;
                if (i.parent == c.parent || i.parent == null || c.parent == null) return true;
                i = i.parent; c = c.parent;
            }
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
