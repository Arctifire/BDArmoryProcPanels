// Selecting BDArmory's own armour panels in the vertex mode, and the window that turns them into mesh armour.
// Clicks come from VertexMode; the craft itself is changed by CraftConvert.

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
    public class PanelConverter : MonoBehaviour
    {
        // BDArmory's fixed-size panels, from before it had adjustable ones. KSP writes a part name's _ as a dot.
        static readonly Regex OldPanel = new Regex(@"^BD[\d.]+x[\d.]+(panel|slope)Armor$");
        static readonly Color Highlight = new Color(1f, 0.55f, 0.1f);

        static readonly List<Part> selected = new List<Part>();
        static int kinds; // how many meshes joining them makes
        static bool open;
        static Rect rect = new Rect(300, 80, 300, 10);
        Action pending; // a button's work, done in Update

        public static bool CursorOver
        {
            get { return open && rect.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y)); }
        }

        // ---------- selecting ----------
        public static bool IsBdaPanel(Part p)
        {
            return p != null && p.partInfo != null && p.FindModuleImplementing<HitpointTracker>() != null
                && (p.FindModuleImplementing<BDAdjustableArmor>() != null || OldPanel.IsMatch(p.partInfo.name));
        }

        // A click selects the panel instead of the others; with add it's added or taken away.
        public static void Click(Part p, bool add)
        {
            bool on = !add || !selected.Contains(p);
            if (!add) Clear();
            Set(p, on);
        }

        // Symmetry counterparts come along: BDArmory's sliders need all of them to be its own panels.
        static void Set(Part p, bool on)
        {
            Mark(p, on);
            for (int i = 0; i < p.symmetryCounterparts.Count; i++) Mark(p.symmetryCounterparts[i], on);
            CountKinds();
        }

        static void Mark(Part p, bool on)
        {
            if (p == null || on == selected.Contains(p)) return;
            if (on)
            {
                selected.Add(p);
                p.SetHighlightColor(Highlight);
                p.SetHighlightType(Part.HighlightType.AlwaysOn);
                p.SetHighlight(true, false);
            }
            else { selected.Remove(p); p.SetHighlightDefault(); }
        }

        public static void Clear()
        {
            for (int i = 0; i < selected.Count; i++) if (selected[i] != null) selected[i].SetHighlightDefault();
            selected.Clear();
            kinds = 0;
        }

        static void SelectAll()
        {
            List<Part> parts = EditorLogic.fetch.ship.parts;
            for (int i = 0; i < parts.Count; i++) if (IsBdaPanel(parts[i])) Mark(parts[i], true);
            CountKinds();
        }

        static void CountKinds()
        {
            HashSet<string> k = new HashSet<string>();
            for (int i = 0; i < selected.Count; i++) k.Add(Kind(selected[i]));
            kinds = k.Count;
        }

        // One mesh has one thickness and one material.
        static string Kind(Part p)
        {
            HitpointTracker hp = p.FindModuleImplementing<HitpointTracker>();
            return hp.Armor.ToString("0.###", CultureInfo.InvariantCulture) + " " + hp.ArmorTypeNum.ToString("0", CultureInfo.InvariantCulture);
        }

        // ---------- the panel's shape ----------
        // Read from the model as it's shown, so it's right for every kind of BDArmory panel.
        static FlatPanel Read(Part p)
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
            List<Vector3> corners = MeshGeometry.FlatOutline(points, normal);
            return corners == null ? null : new FlatPanel { id = p.partInfo.name + "_" + p.craftID, kind = Kind(p), corners = corners };
        }

        // ---------- converting ----------
        // Changes a copy of the craft and loads it the way KSP's own redo does, so Ctrl+Z takes it back.
        static void Convert(bool join)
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

                List<FlatPanel> panels = new List<FlatPanel>();
                foreach (Part p in selected)
                {
                    FlatPanel f = Read(p);
                    if (f == null) throw new ConvertException(p.partInfo.title + " isn't a flat panel.");
                    panels.Add(f);
                }
                ConfigNode craft = editor.ship.SaveShip();
                ConvertResult done = CraftConvert.Convert(craft, panels, join, name => mesh.partPrefab.Modules.Contains(name), settings.maxVerts, settings.maxSize);

                editor.SetBackup(); // so undo returns to exactly this craft
                int now = (int)level.GetValue(editor);
                if (now < ShipConstruction.backups.Count) ShipConstruction.backups.RemoveRange(now, ShipConstruction.backups.Count - now);
                ShipConstruction.backups.Add(craft);
                Clear();
                if (join) VertexMode.EditWhenLoaded(done.partIds);
                try { restore.Invoke(editor, new object[] { 1 }); }
                catch (TargetInvocationException e) { throw e.InnerException ?? e; }
                Message("turned " + done.panels + (done.panels == 1 ? " panel" : " panels") + " into " + done.meshes + (done.meshes == 1 ? " mesh panel" : " mesh panels"));
            }
            catch (ConvertException e) { Message("not converted: " + e.Message); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Message("converting failed: " + e.Message);
            }
        }

        static void Message(string s) { ScreenMessages.PostScreenMessage("Mesh armour: " + s, 5f, ScreenMessageStyle.UPPER_CENTER); }

        // ---------- the window ----------
        void OnDestroy() { selected.Clear(); open = false; }

        void Update()
        {
            if (selected.Count > 0)
            {
                if (!VertexMode.InMode) Clear();
                else if (selected.RemoveAll(p => p == null) > 0) CountKinds(); // undo and loading replace every part
            }
            open = selected.Count > 0 && VertexMode.CanEdit;
            if (!open) pending = null;
            if (pending == null) return;
            Action a = pending;
            pending = null;
            a();
        }

        void OnGUI()
        {
            if (!open) return;
            GUI.skin = HighLogic.Skin;
            if (Event.current.type == EventType.Layout) rect.height = 10;
            rect = GUILayout.Window(GetInstanceID(), rect, Draw, "BDArmory panels", GUILayout.Width(300));
            rect.x = Mathf.Clamp(rect.x, 60 - rect.width, Screen.width - 60);
            rect.y = Mathf.Clamp(rect.y, 0, Screen.height - 40);
        }

        void Draw(int id)
        {
            int n = selected.Count;
            GUILayout.Label(n + (n == 1 ? " panel selected. Shift-click to add more." : " panels selected. Shift-click to add or remove."));
            if (n > 1)
            {
                if (GUILayout.Button(kinds == 1 ? "Join into one mesh panel" : "Join into " + kinds + " mesh panels")) pending = () => Convert(true);
                if (kinds > 1) GUILayout.Label("One for each armour thickness and material.");
            }
            if (GUILayout.Button(n == 1 ? "Turn into a mesh panel" : "Turn each into its own mesh panel")) pending = () => Convert(false);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select all on craft")) pending = SelectAll;
            if (GUILayout.Button("Select none")) pending = Clear;
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }
    }
}
