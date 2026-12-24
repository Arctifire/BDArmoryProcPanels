// The "Vertex" build mode: clicking an armour panel shows its vertex handles. See BuildMode for how it's added to the editor.

using System.Collections.Generic;
using UnityEngine;

namespace BDArmoryProcPanels
{
    // A panel whose vertices can be edited in the mode.
    public interface IVertexEditable
    {
        bool VertexEditing { get; set; }
        Part EditedPart { get; }
        bool WantsFaceKey { get; } // F would make an edge or a face
        int FaceAt(Ray ray, out float distance); // the face it hits first, or -1
        void SelectFace(int face, bool add);
        int PointAt(Vector2 mouse, Camera cam, ref float pixels); // the vertex or edge (whichever clicks select) closest to the cursor, if closer than pixels
        void SelectPoint(int point, bool add);
        void SelectKindChanged();                        // clicks select something else now
        Bounds PlateBounds { get; }                      // in the world
        bool Covers(Vector3 eye, Vector3 point);         // whether this panel is in front of a point on another one
        void WorldShape(List<Vector3> verts, List<List<int>> faces); // adds the middle of the plate, in the world
    }

    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class VertexMode : BuildMode
    {
        const float PointPixels = 14f; // how close to a vertex or an edge's handle a click has to be

        static VertexMode instance;
        static readonly List<IVertexEditable> panels = new List<IVertexEditable>();
        static readonly HashSet<uint> edited = new HashSet<uint>(); // by part id, so undo (which reloads every part) keeps them
        static int hoverFrame = -10;

        KeyCode wireframeKey = KeyCode.T;

        protected override ConstructionMode Id { get { return (ConstructionMode)22680471; } }
        protected override int Order { get { return 0; } }
        protected override string ToolName { get { return "vertex"; } }
        protected override string Tooltip { get { return "Tool: Vertex (armour panels)"; } }
        protected override string Hint { get { return "Vertex mode: click an armour panel to edit it\n1 vertices, 2 edges, 3 faces"; } }

        // The editor is in vertex mode, showing the craft.
        public static bool CanEdit { get { return instance != null && instance.OnCraft; } }

        // Dragged vertices snap only while the editor's angle snap is on.
        public static bool SnapOn { get { return GameSettings.VAB_USE_ANGLE_SNAP; } }

        // Arrows along the world's axes (absolute) or the panel's own (local), like the move tool. Kept until KSP closes.
        public static bool Absolute { get; private set; }

        // In this mode, every armour panel is drawn as a wireframe. Kept until KSP closes, like Absolute.
        static bool wireframeOn;
        public static bool Wireframe { get { return wireframeOn && CanEdit; } }

        // What clicks select. Kept until KSP closes, like Absolute.
        public static SelectKind Kind { get; private set; }

        static readonly Vector3[] Axes = { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1) };
        public static Vector3 ArrowDirection(Transform panel, int axis) { return Absolute ? Axes[axis] : panel.TransformDirection(Axes[axis]).normalized; }
        public static Quaternion ArrowRotation(Transform panel) { return Absolute ? Quaternion.identity : panel.rotation; }

        // ---------- vertices behind other panels ----------
        struct Cover { public IVertexEditable panel; public Vector3 min, max; }
        static readonly List<Cover> covers = new List<Cover>();
        static Vector3 coverEye;

        // Call before a round of Covered.
        public static void StartCovers(IVertexEditable self, Vector3 eye)
        {
            covers.Clear();
            coverEye = eye;
            for (int i = 0; i < panels.Count; i++)
            {
                if (panels[i] == self) continue;
                Bounds b = panels[i].PlateBounds;
                covers.Add(new Cover { panel = panels[i], min = b.min, max = b.max });
            }
        }

        public static bool Covered(Vector3 point)
        {
            for (int i = 0; i < covers.Count; i++)
                if (Occlusion.SegmentHitsBox(coverEye, point, covers[i].min, covers[i].max) && covers[i].panel.Covers(coverEye, point)) return true;
            return false;
        }

        // ---------- called by the panels ----------
        public static void Register(IVertexEditable p)
        {
            panels.Add(p);
            p.VertexEditing = instance != null && instance.On && edited.Contains(p.EditedPart.persistentId);
        }

        public static void Unregister(IVertexEditable p) { panels.Remove(p); }

        // The panel's own menu toggle changed. Turning it on also turns the mode on.
        public static void Toggled(IVertexEditable p)
        {
            if (p.VertexEditing && !(instance != null && instance.TurnOn())) p.VertexEditing = false;
            if (p.VertexEditing) edited.Add(p.EditedPart.persistentId);
            else edited.Remove(p.EditedPart.persistentId);
        }

        // The cursor is on a handle or an arrow, or dragging one: a click there isn't a click on a panel.
        public static void HandleHovered() { hoverFrame = Time.frameCount; }

        // ---------- setup ----------
        protected override void Awake()
        {
            base.Awake();
            instance = this;
            edited.Clear();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Editor != null && Editor.coordSpaceBtn != null) Editor.coordSpaceBtn.onClick.RemoveListener(OnCoordButton);
            if (instance == this) instance = null;
        }

        protected override void ReadSettings(ConfigNode settings)
        {
            wireframeKey = ReadKey(settings, "wireframeKey", wireframeKey);
            Editor.coordSpaceBtn.onClick.AddListener(OnCoordButton); // the stock handler does nothing without a stock gizmo
        }

        // ---------- the mode ----------
        protected override void OnTurnedOn() { StockKeys(false); }

        protected override void OnTurnedOff()
        {
            StockKeys(true);
            if (Editor.coordSpaceBtn != null) Editor.coordSpaceBtn.gameObject.SetActive(false);
        }

        protected override void OnLeft()
        {
            for (int i = 0; i < panels.Count; i++) panels[i].VertexEditing = false;
            edited.Clear();
        }

        protected override void WhileOn()
        {
            UpdateKeys();
            UpdateCoordSpace();
            UpdateWireframe();
            if (Clicked()) PickPanel();
        }

        protected override bool ClickBlocked { get { return Time.frameCount - hoverFrame <= 1; } }

        // The toolbar's update does nothing but read the keys for Place, Move, Rotate and Root. In this mode 1, 2 and 3
        // are for choosing what to select.
        static void StockKeys(bool on) { if (Editor.toolsUI != null) Editor.toolsUI.enabled = on; }

        void UpdateKeys()
        {
            if (Typing()) return;
            SelectKind? kind = Input.GetKeyDown(KeyCode.Alpha1) ? SelectKind.Vertex : Input.GetKeyDown(KeyCode.Alpha2) ? SelectKind.Edge
                : Input.GetKeyDown(KeyCode.Alpha3) ? SelectKind.Face : (SelectKind?)null;
            if (kind != null)
            {
                if (!CanEdit || Input.GetMouseButton(0)) return;
                bool changed = kind.Value != Kind;
                Kind = kind.Value;
                if (changed) for (int i = 0; i < panels.Count; i++) panels[i].SelectKindChanged();
                ShowKind();
            }
            // the others, or these if they've been set to other keys
            else if (GameSettings.Editor_modePlace.GetKeyDown()) Editor.toolsUI.SetMode(ConstructionMode.Place, true);
            else if (GameSettings.Editor_modeOffset.GetKeyDown()) Editor.toolsUI.SetMode(ConstructionMode.Move, true);
            else if (GameSettings.Editor_modeRotate.GetKeyDown()) Editor.toolsUI.SetMode(ConstructionMode.Rotate, true);
            else if (GameSettings.Editor_modeRoot.GetKeyDown()) Editor.toolsUI.SetMode(ConstructionMode.Root, true);
        }

        void ShowKind()
        {
            ScreenMessages.PostScreenMessage(Kind == SelectKind.Vertex ? "Select: vertices" : Kind == SelectKind.Edge ? "Select: edges"
                : Wireframe ? "Select: faces (not in wireframe, " + wireframeKey + " switches it off)" : "Select: faces", modeMessage);
        }

        // ---------- absolute / local ----------
        // The move tool's own button and key (F). Mesh vertices that can make a new edge or face keep F for that.
        void UpdateCoordSpace()
        {
            GameObject b = Editor.coordSpaceBtn.gameObject;
            if (!b.activeSelf) { b.SetActive(true); ShowCoordSpace(); }
            if (!GameSettings.Editor_coordSystem.GetKeyDown() || Input.GetMouseButton(0) || Typing()) return;
            if (GameSettings.Editor_coordSystem.primary.code == KeyCode.F)
                for (int i = 0; i < panels.Count; i++) if (panels[i].WantsFaceKey) return;
            OnCoordButton();
        }

        void OnCoordButton()
        {
            if (!On) return;
            Absolute = !Absolute;
            ShowCoordSpace();
            ScreenMessages.PostScreenMessage(Absolute ? "Vertex arrows: Absolute" : "Vertex arrows: Local", modeMessage);
        }

        static void ShowCoordSpace() { Editor.coordSpaceText.text = KSP.Localization.Localizer.Format(Absolute ? "#autoLOC_6001217" : "#autoLOC_6001218"); }

        void UpdateWireframe()
        {
            if (!CanEdit || !Input.GetKeyDown(wireframeKey) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Typing()) return;
            wireframeOn = !wireframeOn;
            if (wireframeOn && Kind == SelectKind.Face) { ShowKind(); return; }
            ScreenMessages.PostScreenMessage(wireframeOn ? "Armour: wireframe" : "Armour: solid", modeMessage);
        }

        // ---------- choosing the panel ----------
        // A click on a panel edits that one instead; Shift-click adds it or takes it away.
        // When clicks select faces it also selects the face, and Shift-click adds or takes away a mesh panel's face.
        void PickPanel()
        {
            bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            Camera cam = Cam;
            if (Wireframe)
            {
                Vector2 mouse = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
                // there are no faces to click, only vertices and edges, on any panel
                if (Kind == SelectKind.Face) { ShowKind(); return; }
                float pixels = PointPixels;
                int point = -1;
                IVertexEditable on = null;
                for (int i = 0; i < panels.Count; i++)
                {
                    int p = panels[i].PointAt(mouse, cam, ref pixels);
                    if (p >= 0) { point = p; on = panels[i]; }
                }
                if (on == null) return;
                EditClicked(on, true, add);
                if (on.VertexEditing) on.SelectPoint(point, add);
                return;
            }
            Part under = PartUnderCursor();
            IVertexEditable clicked = panels.Find(p => p.EditedPart == under);
            if (clicked == null)
            {
                if (under == null) return;
                ScreenMessages.PostScreenMessage(WeldMode.CanWeld(under) ? "BDArmory's own panels can't be edited. The Weld tool turns them into mesh armour."
                    : under.partInfo.title + " isn't an armour panel", modeMessage);
                return;
            }
            float distance;
            int face = clicked.FaceAt(cam.ScreenPointToRay(Input.mousePosition), out distance);
            EditClicked(clicked, !add || !clicked.VertexEditing || face >= 0, add);
            if (Kind == SelectKind.Face && clicked.VertexEditing) clicked.SelectFace(face, add);
        }

        static void EditClicked(IVertexEditable clicked, bool on, bool add)
        {
            if (!add) for (int i = 0; i < panels.Count; i++) if (panels[i] != clicked && panels[i].VertexEditing) SetEditing(panels[i], false);
            SetEditing(clicked, on);
        }

        static void SetEditing(IVertexEditable p, bool on) { p.VertexEditing = on; Toggled(p); }
    }
}
