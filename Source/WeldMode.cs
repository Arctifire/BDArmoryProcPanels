// The "Weld" build mode: clicks select armour panels, of this mod's or BDArmory's, and a window joins them into one mesh
// panel or turns each into its own. The craft itself is changed by CraftConvert.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using BDArmory.Armor;
using BDArmory.Damage;
using UnityEngine;

namespace BDArmoryProcPanels
{
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class WeldMode : BuildMode
    {
        // BDArmory's fixed-size panels, from before it had adjustable ones. KSP writes a part name's _ as a dot.
        static readonly Regex OldPanel = new Regex(@"^BD[\d.]+x[\d.]+(panel|slope)Armor$");
        static readonly Color Highlight = new Color(1f, 0.55f, 0.1f);

        static readonly List<Part> selected = new List<Part>();
        static bool open;
        static Rect rect = new Rect(300, 80, 320, 10);
        static bool counterparts = true; // clicks take symmetry counterparts along. Kept until KSP closes.
        static bool sides = true;        // two meshes for mirrored panels, one per side. Kept until KSP closes.
        int kinds;                       // how many armour thicknesses and materials
        int others;                      // how many aren't mesh panels yet
        Action pending;                  // a button's work, done in Update

        protected override ConstructionMode Id { get { return (ConstructionMode)22680472; } }
        protected override int Order { get { return 1; } }
        protected override string ToolName { get { return "weld"; } }
        protected override string Tooltip { get { return "Tool: Weld (armour panels)"; } }
        protected override string Hint { get { return "Weld mode: click the armour panels to join\nClick one again to take it out"; } }

        public static bool CursorOver
        {
            get { return open && rect.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y)); }
        }

        // ---------- selecting ----------
        // Any of this mod's panels, or BDArmory's own.
        public static bool CanWeld(Part p)
        {
            return p != null && p.partInfo != null && p.FindModuleImplementing<HitpointTracker>() != null
                && (p.FindModuleImplementing<IVertexEditable>() != null || p.FindModuleImplementing<BDAdjustableArmor>() != null || OldPanel.IsMatch(p.partInfo.name));
        }

        void Click(Part p)
        {
            if (p == null) return;
            if (!CanWeld(p)) { ScreenMessages.PostScreenMessage(p.partInfo.title + " isn't an armour panel", modeMessage); return; }
            if (!Editor.ship.Contains(p)) { ScreenMessages.PostScreenMessage("Attach it to the craft first", modeMessage); return; }
            bool on = !selected.Contains(p);
            Mark(p, on);
            if (counterparts) for (int i = 0; i < p.symmetryCounterparts.Count; i++) Mark(p.symmetryCounterparts[i], on);
            Count();
        }

        static void Mark(Part p, bool on)
        {
            if (p == null || on == selected.Contains(p)) return;
            if (!on) { selected.Remove(p); p.SetHighlightDefault(); return; }
            selected.Add(p);
            p.SetHighlight(false, true); // the cursor is on it, so KSP has lit it up green, along with every part attached to it
            if (p.FindModuleImplementing<IVertexEditable>() != null)
            {
                // these make their own model, after KSP has listed what to highlight
                p.HighlightRenderer = new List<Renderer>(p.transform.Find("model").GetComponentsInChildren<MeshRenderer>(false));
                p.RefreshHighlighter();
            }
            Light(p);
        }

        static void Light(Part p)
        {
            p.highlightColor = Highlight;
            p.highlightType = Part.HighlightType.AlwaysOn;
            p.SetHighlight(true, false);
            p.highlighter.ConstantOnImmediate(Highlight); // no fading in again
        }

        // When the cursor leaves a part, KSP switches off the highlight of everything attached to it, selected panels too.
        void LateUpdate()
        {
            if (!OnCraft) return;
            for (int i = 0; i < selected.Count; i++)
            {
                Part p = selected[i];
                if (p != null && (!p.HighlightActive || p.highlightColor != Highlight || p.highlightType != Part.HighlightType.AlwaysOn)) Light(p);
            }
        }

        void Clear()
        {
            for (int i = 0; i < selected.Count; i++) if (selected[i] != null) selected[i].SetHighlightDefault();
            selected.Clear();
            Count();
        }

        void SelectAll()
        {
            List<Part> parts = Editor.ship.parts;
            for (int i = 0; i < parts.Count; i++) if (CanWeld(parts[i])) Mark(parts[i], true);
            Count();
        }

        void Count()
        {
            HashSet<string> k = new HashSet<string>();
            others = 0;
            for (int i = 0; i < selected.Count; i++)
            {
                k.Add(Kind(selected[i]));
                if (!IsMesh(selected[i])) others++;
            }
            kinds = k.Count;
        }

        static bool IsMesh(Part p) { return p.FindModuleImplementing<ModuleBDMeshArmor>() != null; }

        // One mesh has one thickness and one material.
        static string Kind(Part p)
        {
            HitpointTracker hp = p.FindModuleImplementing<HitpointTracker>();
            return hp.Armor.ToString("0.###", CultureInfo.InvariantCulture) + " " + hp.ArmorTypeNum.ToString("0", CultureInfo.InvariantCulture);
        }

        // ---------- the panel's shape ----------
        static ArmorShape Read(Part p)
        {
            ArmorShape s = new ArmorShape { id = p.partInfo.name + "_" + p.craftID, kind = Kind(p) };
            IVertexEditable own = p.FindModuleImplementing<IVertexEditable>();
            if (own != null)
            {
                own.WorldShape(s.verts, s.faces);
                Quaternion toPart = Quaternion.Inverse(p.transform.rotation);
                for (int i = 0; i < s.verts.Count; i++) s.verts[i] = toPart * (s.verts[i] - p.transform.position);
            }
            else
            {
                s.verts = BdaCorners(p);
                if (s.verts == null) return null;
                List<int> face = new List<int>();
                for (int i = 0; i < s.verts.Count; i++) face.Add(i);
                s.faces.Add(face);
            }
            return s.faces.Count > 0 ? s : null;
        }

        // Read from the model as it's shown, so it's right for every kind of BDArmory panel.
        static List<Vector3> BdaCorners(Part p)
        {
            Transform model = p.transform.Find("model");
            Quaternion back = Quaternion.Inverse(p.transform.rotation);
            List<Vector3> points = new List<Vector3>();
            Vector3 normal = Vector3.up;
            float biggest = -1f;
            foreach (MeshFilter f in (model != null ? model : p.transform).GetComponentsInChildren<MeshFilter>(false))
            {
                Mesh m = f.sharedMesh;
                if (m == null || !m.isReadable) continue;
                Vector3[] v = m.vertices;
                Vector3 lo = Vector3.zero, hi = Vector3.zero;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 q = back * (f.transform.TransformPoint(v[i]) - p.transform.position);
                    points.Add(q);
                    lo = i == 0 ? q : Vector3.Min(lo, q);
                    hi = i == 0 ? q : Vector3.Max(hi, q);
                }
                if ((hi - lo).magnitude <= biggest) continue;
                biggest = (hi - lo).magnitude;
                normal = back * f.transform.forward; // all of BDArmory's panel models are thin along their own Z
            }
            return MeshGeometry.FlatOutline(points, normal);
        }

        // ---------- converting ----------
        // Changes a copy of the craft and loads it the way KSP's own redo does, so Ctrl+Z takes it back.
        void Convert(bool join)
        {
            EditorLogic editor = EditorLogic.fetch;
            try
            {
                if (EditorLogic.SelectedPart != null) throw new ConvertException("put down the part you're holding first.");
                AvailablePart mesh = PartLoader.getPartInfoByName(CraftConvert.PartName);
                ModuleBDMeshArmor settings = mesh != null ? mesh.partPrefab.FindModuleImplementing<ModuleBDMeshArmor>() : null;
                if (settings == null) throw new ConvertException("the BD Mesh Armor part isn't loaded.");
                MethodInfo restore = typeof(EditorLogic).GetMethod("RestoreState", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                FieldInfo level = typeof(EditorLogic).GetField("undoLevel", BindingFlags.Instance | BindingFlags.NonPublic);
                if (restore == null || level == null) throw new ConvertException("this KSP version isn't supported.");

                HashSet<Part> parts = new HashSet<Part>(selected);
                if (!join)
                {
                    // the sliders of BDArmory's panels need all their counterparts to be panels too
                    foreach (Part p in selected) parts.UnionWith(p.symmetryCounterparts);
                    parts.RemoveWhere(p => p == null || IsMesh(p));
                }
                List<ArmorShape> panels = new List<ArmorShape>();
                foreach (Part p in parts)
                {
                    ArmorShape s = Read(p);
                    if (s == null) throw new ConvertException("the shape of a " + p.partInfo.title + " couldn't be read.");
                    panels.Add(s);
                }
                ConfigNode craft = editor.ship.SaveShip();
                ConvertResult done = CraftConvert.Convert(craft, panels, join, sides, name => mesh.partPrefab.Modules.Contains(name), settings.maxVerts, settings.maxSize);

                editor.SetBackup(); // so undo returns to exactly this craft
                int now = (int)level.GetValue(editor);
                if (now < ShipConstruction.backups.Count) ShipConstruction.backups.RemoveRange(now, ShipConstruction.backups.Count - now);
                ShipConstruction.backups.Add(craft);
                Clear();
                try { restore.Invoke(editor, new object[] { 1 }); }
                catch (TargetInvocationException e) { throw e.InnerException ?? e; }
                Message((join ? "welded " : "turned ") + done.panels + (done.panels == 1 ? " panel" : " panels") + " into " + done.meshes + (done.meshes == 1 ? " mesh panel" : " mesh panels")
                    + (done.unlinked > 0 ? "\nThe two sides couldn't be linked with symmetry" + (done.pairs > 0 ? " for " + done.unlinked + " of " + (done.pairs + done.unlinked) + " pairs" : "") + ", so they move separately" : ""));
            }
            catch (ConvertException e) { Message("not converted: " + e.Message); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Message("converting failed: " + e.Message);
            }
        }

        static void Message(string s) { ScreenMessages.PostScreenMessage("Mesh armour: " + s, 5f, ScreenMessageStyle.UPPER_CENTER); }

        // ---------- the mode ----------
        protected override void OnDestroy()
        {
            base.OnDestroy();
            selected.Clear();
            open = false;
        }

        protected override void OnLeft() { Clear(); }

        protected override void WhileOn()
        {
            if (selected.RemoveAll(p => p == null) > 0) Count(); // undo and loading replace every part
            if (Clicked()) Click(PartUnderCursor());
            Action a = pending;
            pending = null;
            if (a != null && OnCraft) a();
        }

        protected override void Update()
        {
            base.Update();
            open = OnCraft;
        }

        void OnGUI()
        {
            if (!open) return;
            GUI.skin = HighLogic.Skin;
            if (Event.current.type == EventType.Layout) rect.height = 10;
            rect = GUILayout.Window(GetInstanceID(), rect, Draw, "Weld armour panels", GUILayout.Width(320));
            rect.x = Mathf.Clamp(rect.x, 60 - rect.width, Screen.width - 60);
            rect.y = Mathf.Clamp(rect.y, 0, Screen.height - 40);
        }

        void Draw(int id)
        {
            int n = selected.Count;
            GUILayout.Label(n == 0 ? "Click armour panels to select them." : n + (n == 1 ? " panel selected." : " panels selected.") + " Click one again to take it out.");
            counterparts = GUILayout.Toggle(counterparts, "Clicks include symmetry counterparts");
            sides = GUILayout.Toggle(sides, "Mirrored panels: one mesh per side");
            GUI.enabled = n > 1;
            if (GUILayout.Button(n > 1 ? "Weld " + n + " panels" : "Weld")) pending = () => Convert(true);
            GUI.enabled = true;
            if (kinds > 1) GUILayout.Label("These have " + kinds + " different armour thicknesses or materials, and each is welded separately.");
            if (others > 0 && GUILayout.Button(others == 1 ? "Turn 1 into a mesh panel, not joined" : "Turn " + others + " into mesh panels, not joined")) pending = () => Convert(false);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select all on craft")) pending = SelectAll;
            if (GUILayout.Button("Select none")) pending = Clear;
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }
    }
}
