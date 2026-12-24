// BDArmory Procedural Armour Panels
// Adds free-form armour panels to BDArmory:
//   * Freeform panel: procedural-wing sliders (span, root width, tip width, tip offset) with far looser
//     limits than the stock panel, plus every corner can be moved on its own.
//   * N-gon panel: 3-48 sides, width, length, rotation, and every vertex or edge can be moved on its own.
// In the editor's Vertex mode, corners/edges can also be dragged with the mouse, and snap to the
// vertices of other armour panels (projected onto this panel's plane).
// Concave shapes are fine: the visible mesh and the hitboxes follow the real outline.
// Edges are not allowed to cross; an edit that would make them cross is undone.
// Armour thickness, material and mass are still handled by BDArmory's HitpointTracker;
// this module builds the shape and feeds BDArmory the panel's real surface area.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using BDArmory.Damage;
using BDArmory.Armor;

namespace BDArmoryProcPanels
{
    public class ModuleBDProcArmorPanel : PartModule, IVertexEditable
    {
        // ---------- config-only settings ----------
        [KSPField] public string shape = "Trapezoid";   // "Trapezoid" (freeform quad) or "Polygon"
        [KSPField] public float maxSize = 32f;          // largest allowed dimension, metres
        [KSPField] public float minSize = 0.01f;
        [KSPField] public float uvScale = 1f;           // texture repeats per metre
        [KSPField] public float defaultArmor = 25f;     // mm, used before HitpointTracker is ready
        [KSPField] public int maxSides = 48;
        [KSPField] public float dragSnap = 0.05f;        // Ctrl-drag snaps to this step (m); plain drags are continuous
        [KSPField] public float fineStep = 0.001f;       // smallest non-zero notch on the signed sliders (m)
        [KSPField] public float handlePickPixels = 18f;  // how close the cursor must be to grab a handle
        [KSPField] public float vertexSnapPixels = 22f;  // how close a dragged corner must come to another panel's vertex to snap

        // ---------- freeform quad (procedural-wing style) ----------
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Span", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.01f, maxValue = 32f)]
        public float span = 1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Root width", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.01f, maxValue = 32f, withZero = true)]
        public float rootWidth = 1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Tip width", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.01f, maxValue = 32f, withZero = true)]
        public float tipWidth = 1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Tip offset (sweep)", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.001f, maxValue = 32f, signed = true)]
        public float tipOffset = 0f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Flip shape"),
            UI_Toggle(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.None, disabledText = "No", enabledText = "Yes")]
        public bool flipOffset = false;

        // ---------- polygon (N-gon) ----------
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Sides"),
            UI_FloatRange(scene = UI_Scene.Editor, minValue = 3f, maxValue = 48f, stepIncrement = 1f)]
        public float sides = 6f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Width", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.01f, maxValue = 32f)]
        public float polyWidth = 1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Length", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.01f, maxValue = 32f)]
        public float polyLength = 1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Rotation", guiUnits = "°"),
            UI_FloatRange(scene = UI_Scene.Editor, minValue = 0f, maxValue = 360f, stepIncrement = 1f)]
        public float polyRotation = 0f;

        // ---------- per-vertex / per-edge editing (both shapes) ----------
        // offsets from the slider-defined shape, one (x, z) pair per base vertex: "x,z;x,z;..."
        [KSPField(isPersistant = true)] public string vertexOffsets = "";

        [KSPField(guiActiveEditor = true, guiName = "Edit shape"),
            UI_Toggle(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.None, disabledText = "Off", enabledText = "On")]
        public bool editShape = false;
        bool lastEditShape;
        public bool VertexEditing { get { return editShape; } set { editShape = lastEditShape = value; } }
        public Part EditedPart { get { return part; } }

        [KSPField(guiActiveEditor = true, guiName = "Move"),
            UI_Toggle(scene = UI_Scene.Editor, disabledText = "Vertex", enabledText = "Edge")]
        public bool editEdges = false;

        [KSPField(guiActiveEditor = true, guiName = "Select"),
            UI_FloatRange(scene = UI_Scene.Editor, minValue = 1f, maxValue = 4f, stepIncrement = 1f)]
        public float selected = 1f;

        [KSPField(guiActiveEditor = true, guiName = "Selected")]
        public string selectedName = "";

        [KSPField(guiActiveEditor = true, guiName = "Offset X", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.001f, maxValue = 32f, signed = true)]
        public float offA = 0f;

        [KSPField(guiActiveEditor = true, guiName = "Offset Z", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, minValue = 0.001f, maxValue = 32f, signed = true)]
        public float offB = 0f;

        [KSPEvent(guiActiveEditor = true, guiName = "Reset selected")]
        public void ResetSelected()
        {
            ApplyToSelfAndSymmetry(m => m.DoResetSelected());
        }

        [KSPEvent(guiActiveEditor = true, guiName = "Hide all draggers")]
        public void ToggleHandles()
        {
            EditorHandles.Hidden = !EditorHandles.Hidden;
            Events["ToggleHandles"].guiName = EditorHandles.ButtonName;
        }

        [KSPEvent(guiActiveEditor = true, guiName = "Reset whole shape")]
        public void ResetAllOffsets()
        {
            ApplyToSelfAndSymmetry(m => m.DoResetAll());
        }

        [KSPField(guiActiveEditor = true, guiName = "Panel area", guiFormat = "F2", guiUnits = " m²")]
        public float panelArea = 1f;

        const string MeshObjectName = "BDPP_ProcPanelMesh";
        const string ColliderPrefix = "BDPP_ProcPanelMesh_col";
        const string HandleName = "BDPP_ProcPanelHandle";
        static readonly string[] QuadNames = { "Root left corner", "Root right corner", "Tip right corner", "Tip left corner" };
        static readonly string[] QuadEdgeNames = { "Root edge", "Right edge", "Tip edge", "Left edge" };

        bool IsPolygon { get { return string.Equals(shape, "Polygon", StringComparison.OrdinalIgnoreCase); } }
        int BaseCount { get { return IsPolygon ? Mathf.RoundToInt(sides) : 4; } }

        HitpointTracker hp;
        GameObject meshObject;
        readonly List<GameObject> handles = new List<GameObject>();
        static Material handleMat, handleHotMat, handleEdgeMat, handleHoverMat, handleEdgeHoverMat;
        int hoverHandle = -1, dragHandle = -1;   // dragHandle >= 0 while a drag runs
        bool inputLocked;
        // selection: corner indices (an edge selects both its corners); arrows sit on it
        readonly List<int> selCorners = new List<int>();
        const int FreeMove = MoveGizmo.Centre;
        int dragMode = -1, hoverAxis = -1;       // which gizmo part is dragged / hovered
        bool dragMoved;
        Vector2 dragDownPos;
        float axisLastS, axisAccum;
        MoveGizmo gizmo;
        Vector3 dragDir;                         // the arrow being dragged, in the world
        Vector2 dragStep;                        // how corners move across the panel per metre along it
        readonly bool[] shownAxes = new bool[3];
        public bool WantsFaceKey { get { return false; } }
        public int FaceAt(Ray ray, out float distance) { distance = float.MaxValue; return -1; } // it's all one face

        // Selecting the face is selecting every corner.
        public void SelectFace(int face, bool add)
        {
            EditorHandles.GizmoOwner = this;
            selCorners.Clear();
            for (int i = 0; i < BaseCount; i++) selCorners.Add(i);
            SyncSlidersToSelection();
        }

        // Clicks select something else now: keep what's selected of it.
        public void SelectKindChanged()
        {
            int n = BaseCount;
            HashSet<int> sel = new HashSet<int>(selCorners);
            if (VertexMode.Kind == SelectKind.Edge) selCorners.RemoveAll(i => !sel.Contains((i + 1) % n) && !sel.Contains((i + n - 1) % n));
            else if (VertexMode.Kind == SelectKind.Face && sel.Count < n) selCorners.Clear();
        }

        public int PointAt(Vector2 mouse, Camera cam, ref float pixels)
        {
            if (!built) return -1;
            Transform model = ModelRoot();
            List<Vector2> hp = AllHandlePoints();
            int n = hp.Count / 2, first = VertexMode.Kind == SelectKind.Edge ? n : 0;
            float y = TopY();
            int found = -1;
            for (int i = first; i < first + n; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(model.TransformPoint(new Vector3(hp[i].x, y, hp[i].y)));
                float d = (new Vector2(sp.x, sp.y) - mouse).magnitude;
                if (sp.z > 0 && d < pixels) { pixels = d; found = i; }
            }
            return found;
        }

        public void SelectPoint(int point, bool add)
        {
            EditorHandles.GizmoOwner = this;
            if (!add) selCorners.Clear();
            ToggleSelect(HandleCorners(point, AllHandlePoints().Count / 2));
        }

        static int[] HandleCorners(int handle, int corners)
        {
            return handle < corners ? new[] { handle } : new[] { handle - corners, (handle - corners + 1) % corners };
        }

        public void WorldShape(List<Vector3> v, List<List<int>> f)
        {
            if (lastOutline == null) return;
            Transform model = ModelRoot();
            List<int> face = new List<int>();
            foreach (Vector2 p in lastOutline)
            {
                face.Add(v.Count);
                v.Add(model.TransformPoint(new Vector3(p.x, (lastY0 + lastY1) * 0.5f, p.y)));
            }
            f.Add(face);
        }

        public Bounds PlateBounds { get { return meshRenderer != null ? meshRenderer.bounds : new Bounds(part.transform.position, Vector3.zero); } }

        Occlusion occlusion;
        List<Vector2> occlusionOutline;
        float occlusionY;

        public bool Covers(Vector3 eye, Vector3 point)
        {
            if (lastOutline == null) return false;
            float y = (lastY0 + lastY1) * 0.5f;
            if (occlusionOutline != lastOutline || occlusionY != y) { occlusion = Occlusion.Flat(lastOutline, y); occlusionOutline = lastOutline; occlusionY = y; }
            Transform model = ModelRoot();
            occlusion.SetEye(model.InverseTransformPoint(eye));
            return occlusion.Hidden(model.InverseTransformPoint(point), -1, -1, 1f - Mathf.Max(lastY1 - lastY0, 0.01f) / Mathf.Max((point - eye).magnitude, 0.01f));
        }

        bool[] handleHidden = new bool[0]; // behind another panel
        Vector3 hiddenEye;
        float hiddenTime, nextHidden;

        void UpdateHidden(List<Vector2> hp, float y, Transform model, Vector3 eye)
        {
            float now = Time.realtimeSinceStartup;
            bool sized = handleHidden.Length == hp.Count;
            if (VertexMode.Wireframe) { handleHidden = sized && nextHidden < 0 ? handleHidden : new bool[hp.Count]; nextHidden = -1; return; }
            bool changed = nextHidden < 0 || dragHandle >= 0 || (eye - hiddenEye).magnitude > 1e-4f || now > hiddenTime + 0.25f;
            if (sized && (!changed || now < nextHidden)) return;
            hiddenEye = eye; hiddenTime = now;
            handleHidden = new bool[hp.Count];
            VertexMode.StartCovers(this, eye);
            for (int i = 0; i < hp.Count; i++) handleHidden[i] = VertexMode.Covered(model.TransformPoint(new Vector3(hp[i].x, y, hp[i].y)));
            float took = Time.realtimeSinceStartup - now;
            nextHidden = took > 0.002f ? now + took * 5 : 0;
        }
        List<Vector2> dragStartOffsets, dragStartDisplay;
        List<Vector3> snapTargets = new List<Vector3>();
        GameObject snapMarker;
        static Material snapMat;
        float lastY0, lastY1;
        Vector2 dragStartHit, dragLastHit, dragAccum;
        string LockId { get { return "BDPP_ProcPanelDrag_" + GetInstanceID(); } }
        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        static Material matWire;
        GameObject wireObject;       // the outline, shown instead of the plate in wireframe
        MeshFilter wireFilter;
        List<Vector2> wireOutline;   // the outline it was made from
        float wireY;
        bool plateHidden;
        MeshCollider meshCollider;
        readonly List<MeshCollider> partColliders = new List<MeshCollider>();
        Renderer materialSource;
        readonly RadarMaterial radarMat = new RadarMaterial();
        Vector3 tipNodeOriginal = new Vector3(0, 0, 1);
        float origBreakingForce, origBreakingTorque;
        List<Vector2> offsets = new List<Vector2>();
        List<Vector2> lastOutline;

        // last-built values, to detect slider changes (including ones copied by symmetry)
        float cSpan, cRoot, cTip, cOffset, cSides, cPW, cPL, cRot, cThick, cSel, cOffA, cOffB;
        bool cFlip, cEdges, cEdit, built;
        string cOffsets = "";

        // =====================================================================
        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            offsets = ParseOffsets(vertexOffsets);
            if (HighLogic.LoadedScene == GameScenes.LOADING)
            {
                try { Rebuild(false); }
                catch (Exception e) { Debug.LogWarning("[BDProcArmorPanels] Icon build failed: " + e.Message); }
            }
        }

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            CloneCleanup.RemoveInherited(part.transform); // a symmetry/copy clone must not share the original's meshes
            hp = part.FindModuleImplementing<HitpointTracker>();
            origBreakingForce = part.breakingForce;
            origBreakingTorque = part.breakingTorque;
            offsets = ParseOffsets(vertexOffsets);

            AttachNode tip = part.FindAttachNode("tip");
            if (tip != null) tipNodeOriginal = tip.originalPosition;

            ClampValues();
            ResizeOffsets();
            SetupFields();
            Rebuild(false);
            UpdateArmorStats();
            LoadSelectionIntoSliders();
            GameEvents.onVariantApplied.Add(OnVariantApplied);
            if (HighLogic.LoadedSceneIsEditor)
            {
                GameEvents.onEditorShipModified.Add(OnEditorShipModified);
                VertexMode.Register(this);
            }
        }

        void OnDestroy()
        {
            SetLock(false);
            for (int i = 0; i < handles.Count; i++) if (handles[i] != null) Destroy(handles[i]);
            if (snapMarker != null) Destroy(snapMarker);
            if (wireObject != null) { if (wireFilter.sharedMesh != null) Destroy(wireFilter.sharedMesh); Destroy(wireObject); }
            if (gizmo != null) gizmo.Destroy();
            VertexMode.Unregister(this);
            if (ReferenceEquals(EditorHandles.GizmoOwner, this)) { EditorHandles.GizmoOwner = null; EditorHandles.OwnerAxisHovered = false; }
            GameEvents.onVariantApplied.Remove(OnVariantApplied);
            GameEvents.onEditorShipModified.Remove(OnEditorShipModified);
        }

        void SetupFields()
        {
            bool poly = IsPolygon;
            Fields["span"].guiActiveEditor = !poly;
            Fields["rootWidth"].guiActiveEditor = !poly;
            Fields["tipWidth"].guiActiveEditor = !poly;
            Fields["tipOffset"].guiActiveEditor = !poly;
            Fields["flipOffset"].guiActiveEditor = !poly;
            Fields["sides"].guiActiveEditor = poly;
            Fields["polyWidth"].guiActiveEditor = poly;
            Fields["polyLength"].guiActiveEditor = poly;
            Fields["polyRotation"].guiActiveEditor = poly;

            SetLimits("span", minSize, maxSize);
            SetLimits("rootWidth", 0f, maxSize);
            SetLimits("tipWidth", 0f, maxSize);
            SetLimits("tipOffset", -maxSize, maxSize);
            SetLimits("polyWidth", minSize, maxSize);
            SetLimits("polyLength", minSize, maxSize);
            SetLimits("offA", -maxSize, maxSize);
            SetLimits("offB", -maxSize, maxSize);
            UI_FloatRange s = Fields["sides"].uiControlEditor as UI_FloatRange;
            if (s != null) s.maxValue = MaxSides;
            UpdateEditFields();
        }

        int MaxSides { get { return Mathf.Clamp(maxSides, 3, 60); } }

        void UpdateEditFields()
        {
            Fields["editEdges"].guiActiveEditor = editShape;
            Fields["selected"].guiActiveEditor = editShape;
            Fields["selectedName"].guiActiveEditor = editShape;
            Fields["offA"].guiActiveEditor = editShape;
            Fields["offB"].guiActiveEditor = editShape;
            Events["ResetSelected"].guiActiveEditor = editShape;
            Events["ToggleHandles"].guiActiveEditor = editShape;
            Events["ToggleHandles"].guiName = EditorHandles.ButtonName;
            Fields["offA"].guiName = editEdges ? "Push out / in" : "Offset X";
            Fields["offB"].guiName = editEdges ? "Slide along edge" : "Offset Z";
            UI_FloatRange sel = Fields["selected"].uiControlEditor as UI_FloatRange;
            if (sel != null) sel.maxValue = BaseCount;
            int i = SelIndex;
            if (IsPolygon) selectedName = (editEdges ? "Edge " : "Vertex ") + (i + 1) + " of " + BaseCount;
            else selectedName = editEdges ? QuadEdgeNames[i] : QuadNames[i];
        }

        // For signed sliders min is ignored here: they run -max .. 0 .. max with the smallest step at minSize.
        void SetLimits(string field, float min, float max)
        {
            UI_FloatStepLogRange e = Fields[field].uiControlEditor as UI_FloatStepLogRange;
            if (e == null) return;
            e.minValue = e.signed ? Mathf.Max(fineStep, 0.0001f) : Mathf.Max(min, Mathf.Max(minSize, 0.0001f));
            e.maxValue = max;
        }

        int SelIndex { get { return Mathf.Clamp(Mathf.RoundToInt(selected) - 1, 0, BaseCount - 1); } }

        // =====================================================================
        // Editor polling: picks up slider changes, including values KSP copies to symmetry counterparts.
        void Update()
        {
            if (!HighLogic.LoadedSceneIsEditor) return;

            if (editShape != lastEditShape) { VertexMode.Toggled(this); lastEditShape = editShape; MonoUtilities.RefreshPartContextWindow(part); }
            UpdateDragging();
            ShowWireframe(VertexMode.Wireframe && lastOutline != null);

            if (cEdit != editShape || cEdges != editEdges || cSel != selected)
            {
                bool fromSlider = cEdit == editShape && editShape; // the user moved Select / Move in the PAW
                selected = Mathf.Clamp(Mathf.Round(selected), 1, BaseCount);
                if (fromSlider)
                {
                    int i0 = SelIndex, n0 = BaseCount;
                    selCorners.Clear();
                    selCorners.Add(i0);
                    if (editEdges) selCorners.Add((i0 + 1) % n0);
                    EditorHandles.GizmoOwner = this;
                }
                if (!editShape) selCorners.Clear();
                LoadSelectionIntoSliders();
                UpdateEditFields();
                MonoUtilities.RefreshPartContextWindow(part);
            }

            bool sliderEdit = cOffA != offA || cOffB != offB;
            if (sliderEdit) ApplySelectionSliders();

            if (!built || ShapeChanged())
            {
                ClampValues();
                if (cSides != sides) { ResizeOffsets(); UpdateEditFields(); }
                Rebuild(true);
                UpdateArmorStats();
                if (!sliderEdit && dragHandle < 0) LoadSelectionIntoSliders();
            }
        }

        // TexturesUnlimited (TURD paints, recolour GUI) paints the hidden panel model's renderer; keep the
        // generated mesh on that same material in every scene, so variant switches and live recolours show.
        void LateUpdate()
        {
            radarMat.Sync(meshRenderer, materialSource, hp, false);
        }

        void OnEditorShipModified(ShipConstruct ship)
        {
            if (ShapeChanged()) { ClampValues(); Rebuild(true); UpdateArmorStats(); }
        }

        void OnVariantApplied(Part p, PartVariant v)
        {
            if (p != part) return;
            StartCoroutine(CopyMaterialNextFrame());
        }

        IEnumerator CopyMaterialNextFrame()
        {
            yield return null;
            radarMat.Sync(meshRenderer, materialSource, hp, true);
        }

        float CurrentArmor()
        {
            if (hp != null && hp.Armor > 0) return hp.Armor;
            return defaultArmor;
        }

        bool ShapeChanged()
        {
            return cSpan != span || cRoot != rootWidth || cTip != tipWidth || cOffset != tipOffset || cFlip != flipOffset
                || cSides != sides || cPW != polyWidth || cPL != polyLength || cRot != polyRotation
                || cOffsets != vertexOffsets || !Mathf.Approximately(cThick, CurrentArmor());
        }

        void ClampValues()
        {
            span = Mathf.Clamp(span, minSize, maxSize);
            rootWidth = Mathf.Clamp(rootWidth, 0f, maxSize);
            tipWidth = Mathf.Clamp(tipWidth, 0f, maxSize);
            if (rootWidth + tipWidth < minSize) rootWidth = minSize;
            tipOffset = Mathf.Clamp(tipOffset, -maxSize, maxSize);
            sides = Mathf.Round(Mathf.Clamp(sides, 3f, MaxSides));
            polyWidth = Mathf.Clamp(polyWidth, minSize, maxSize);
            polyLength = Mathf.Clamp(polyLength, minSize, maxSize);
            polyRotation = Mathf.Repeat(polyRotation, 360f);
        }

        // ---------- vertex / edge editing ----------
        void ResizeOffsets()
        {
            int n = BaseCount;
            while (offsets.Count < n) offsets.Add(Vector2.zero);
            while (offsets.Count > n) offsets.RemoveAt(offsets.Count - 1);
            vertexOffsets = FormatOffsets(offsets);
        }

        // Shows the selected vertex's offset (vertex mode), or zeroes the nudge sliders (edge mode).
        void LoadSelectionIntoSliders()
        {
            ResizeOffsets();
            if (editEdges) { offA = 0; offB = 0; }
            else
            {
                Vector2 o = offsets[SelIndex];
                offA = o.x; offB = o.y;
            }
            cOffA = offA; cOffB = offB; cSel = selected; cEdges = editEdges; cEdit = editShape;
        }

        void ApplySelectionSliders()
        {
            ResizeOffsets();
            int n = BaseCount, i = SelIndex;
            if (!editEdges)
            {
                offsets[i] = new Vector2(offA, offB);
            }
            else
            {
                // edge i runs from vertex i to i+1; move both ends by the change in push/slide
                float dPush = offA - cOffA, dSlide = offB - cOffB;
                List<Vector2> pts = OffsetOutline(BaseOutline(), offsets);
                Vector2 p = pts[i], q = pts[(i + 1) % n];
                Vector2 d = q - p;
                float len = d.magnitude;
                if (len > 1e-5f)
                {
                    Vector2 t = d / len;
                    Vector2 outN = new Vector2(t.y, -t.x);               // right-hand normal: outward for a CCW outline
                    if (SignedArea(pts) < 0) outN = outN * -1f;
                    Vector2 delta = outN * dPush + t * dSlide;
                    offsets[i] = offsets[i] + delta;
                    offsets[(i + 1) % n] = offsets[(i + 1) % n] + delta;
                }
            }
            vertexOffsets = FormatOffsets(offsets);
            cOffA = offA; cOffB = offB;
        }

        void DoResetSelected()
        {
            ResizeOffsets();
            int n = BaseCount, i = SelIndex;
            offsets[i] = Vector2.zero;
            if (editEdges) offsets[(i + 1) % n] = Vector2.zero;
            vertexOffsets = FormatOffsets(offsets);
            LoadSelectionIntoSliders();
        }

        void DoResetAll()
        {
            offsets.Clear();
            ResizeOffsets();
            LoadSelectionIntoSliders();
        }

        void ApplyToSelfAndSymmetry(Action<ModuleBDProcArmorPanel> act)
        {
            act(this);
            for (int i = 0; i < part.symmetryCounterparts.Count; i++)
            {
                Part p = part.symmetryCounterparts[i];
                if (p == null) continue;
                ModuleBDProcArmorPanel m = p.FindModuleImplementing<ModuleBDProcArmorPanel>();
                if (m != null) act(m);
            }
        }

        public static List<Vector2> ParseOffsets(string s)
        {
            List<Vector2> list = new List<Vector2>();
            if (string.IsNullOrEmpty(s)) return list;
            string[] pairs = s.Split(';');
            for (int i = 0; i < pairs.Length; i++)
            {
                string[] xz = pairs[i].Split(',');
                float x = 0, z = 0;
                if (xz.Length == 2)
                {
                    float.TryParse(xz[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                    float.TryParse(xz[1], NumberStyles.Float, CultureInfo.InvariantCulture, out z);
                }
                list.Add(new Vector2(x, z));
            }
            return list;
        }

        public static string FormatOffsets(List<Vector2> list)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(list[i].x.ToString("0.####", CultureInfo.InvariantCulture)).Append(',')
                  .Append(list[i].y.ToString("0.####", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        // =====================================================================
        // Geometry
        //
        // Part axes (same as BD_PanelArmor): the panel lies in the X-Z plane, thickness on Y.
        // Freeform quad: root edge on the X axis at z = 0, tip edge at z = span. Edge-attaches by
        //                the root like a wing; thickness centred on y = 0.
        // Polygon:       centred on the origin, bottom face on y = 0 so it sits flush when surface attached.

        // Vertices from the main sliders, before per-vertex offsets.
        List<Vector2> BaseOutline()
        {
            List<Vector2> pts = new List<Vector2>();
            if (IsPolygon)
            {
                int n = Mathf.RoundToInt(sides);
                float phase = (-90f + 180f / n + polyRotation) * Mathf.Deg2Rad; // flat edge faces -Z at rotation 0
                for (int i = 0; i < n; i++)
                {
                    float a = phase + i * 2f * Mathf.PI / n;
                    pts.Add(new Vector2(Mathf.Cos(a) * polyWidth * 0.5f, Mathf.Sin(a) * polyLength * 0.5f));
                }
            }
            else
            {
                pts.Add(new Vector2(-rootWidth * 0.5f, 0f));
                pts.Add(new Vector2(rootWidth * 0.5f, 0f));
                pts.Add(new Vector2(tipOffset + tipWidth * 0.5f, span));
                pts.Add(new Vector2(tipOffset - tipWidth * 0.5f, span));
            }
            return pts;
        }

        public static List<Vector2> OffsetOutline(List<Vector2> basePts, List<Vector2> offs)
        {
            List<Vector2> pts = new List<Vector2>(basePts.Count);
            for (int i = 0; i < basePts.Count; i++)
                pts.Add(i < offs.Count ? basePts[i] + offs[i] : basePts[i]);
            return pts;
        }

        // Final outline: offsets applied, optional mirror, coincident points removed, counter-clockwise.
        List<Vector2> BuildOutline() { return BuildOutlineWith(offsets); }

        List<Vector2> BuildOutlineWith(List<Vector2> offs)
        {
            List<Vector2> pts = OffsetOutline(BaseOutline(), offs);
            if (flipOffset && !IsPolygon)
                for (int i = 0; i < pts.Count; i++) pts[i] = new Vector2(-pts[i].x, pts[i].y);
            return CleanOutline(pts);
        }

        public static List<Vector2> CleanOutline(List<Vector2> pts)
        {
            pts = new List<Vector2>(pts);
            for (int i = pts.Count - 1; i >= 0 && pts.Count > 3; i--)
            {
                Vector2 next = pts[(i + 1) % pts.Count];
                if ((pts[i] - next).sqrMagnitude < 1e-8f) pts.RemoveAt(i);
            }
            if (SignedArea(pts) < 0) pts.Reverse();
            return pts;
        }

        public static float SignedArea(List<Vector2> pts)
        {
            float a = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i], q = pts[(i + 1) % pts.Count];
                a += p.x * q.y - q.x * p.y;
            }
            return a * 0.5f;
        }

        static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a);
            float d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
            return ((d1 > 1e-7f && d2 < -1e-7f) || (d1 < -1e-7f && d2 > 1e-7f))
                && ((d3 > 1e-7f && d4 < -1e-7f) || (d3 < -1e-7f && d4 > 1e-7f));
        }

        // A usable panel: at least 3 points, some area, and no two non-neighbouring edges crossing.
        public static bool IsValidOutline(List<Vector2> pts)
        {
            int n = pts.Count;
            if (n < 3 || Mathf.Abs(SignedArea(pts)) < 1e-6f) return false;
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    if (j == i + 1 || (i == 0 && j == n - 1)) continue;
                    if (SegmentsCross(pts[i], pts[(i + 1) % n], pts[j], pts[(j + 1) % n])) return false;
                }
            return true;
        }

        public static bool IsConvex(List<Vector2> pts)
        {
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pts[i], b = pts[(i + 1) % n], c = pts[(i + 2) % n];
                if (Cross(b - a, c - b) < -1e-6f) return false;
            }
            return true;
        }

        // Ear-clipping triangulation of a simple counter-clockwise polygon. Returns index triples.
        public static List<int> Triangulate(List<Vector2> pts)
        {
            List<int> result = new List<int>();
            List<int> idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    Vector2 a = pts[ia], b = pts[ib], c = pts[ic];
                    if (Cross(b - a, c - b) <= 1e-9f) continue; // reflex or flat corner
                    bool inside = false;
                    for (int m = 0; m < idx.Count && !inside; m++)
                    {
                        int ip = idx[m];
                        if (ip == ia || ip == ib || ip == ic) continue;
                        Vector2 p = pts[ip];
                        if (Cross(b - a, p - a) >= 0 && Cross(c - b, p - b) >= 0 && Cross(a - c, p - c) >= 0) inside = true;
                    }
                    if (inside) continue;
                    result.Add(ia); result.Add(ib); result.Add(ic);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]); }
            else if (idx.Count > 3) // fallback for near-degenerate input: fan the rest
                for (int k = 1; k < idx.Count - 1; k++) { result.Add(idx[0]); result.Add(idx[k]); result.Add(idx[k + 1]); }
            return result;
        }

        // Builds a flat-shaded prism from a simple outline (x,z) between y0 and y1, using capTris for the caps.
        public static Mesh BuildPrism(List<Vector2> outline, List<int> capTris, float y0, float y1, float uv)
        {
            List<Vector3> v = new List<Vector3>();
            List<Vector3> nrm = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            int n = outline.Count;

            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? y1 : y0;
                Vector3 normal = cap == 0 ? Vector3.up : Vector3.down;
                int start = v.Count;
                for (int i = 0; i < n; i++)
                {
                    v.Add(new Vector3(outline[i].x, y, outline[i].y));
                    nrm.Add(normal);
                    uvs.Add(new Vector2(outline[i].x * uv, outline[i].y * uv));
                }
                for (int i = 0; i < capTris.Count; i += 3)
                    AddTri(tris, v, start + capTris[i], start + capTris[i + 1], start + capTris[i + 2], normal);
            }

            bool ccw = SignedArea(outline) > 0;
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = outline[i], q = outline[(i + 1) % n];
                Vector2 d = q - p;
                float len = d.magnitude;
                if (len < 1e-5f) continue;
                Vector3 normal = new Vector3(d.y, 0, -d.x).normalized; // outward for a CCW outline
                if (!ccw) normal = -normal;
                int s = v.Count;
                v.Add(new Vector3(p.x, y0, p.y)); v.Add(new Vector3(q.x, y0, q.y));
                v.Add(new Vector3(q.x, y1, q.y)); v.Add(new Vector3(p.x, y1, p.y));
                for (int k = 0; k < 4; k++) nrm.Add(normal);
                uvs.Add(new Vector2(run * uv, 0)); uvs.Add(new Vector2((run + len) * uv, 0));
                uvs.Add(new Vector2((run + len) * uv, (y1 - y0) * uv)); uvs.Add(new Vector2(run * uv, (y1 - y0) * uv));
                AddTri(tris, v, s, s + 1, s + 2, normal);
                AddTri(tris, v, s, s + 2, s + 3, normal);
                run += len;
            }

            Mesh m = new Mesh();
            m.name = MeshObjectName;
            m.SetVertices(v);
            m.SetNormals(nrm);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        public static Mesh BuildPrism(List<Vector2> outline, float y0, float y1, float uv)
        {
            return BuildPrism(outline, Triangulate(outline), y0, y1, uv);
        }

        // Unity front faces are clockwise as seen by the viewer; Cross(b-a, c-a) then points at the viewer.
        static void AddTri(List<int> tris, List<Vector3> v, int a, int b, int c, Vector3 wantNormal)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, wantNormal) < 0) { int t = b; b = c; c = t; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        Transform ModelRoot()
        {
            Transform model = part.transform.Find("model");
            return model != null ? model : part.transform;
        }

        static bool IsOurs(GameObject go) { return go.name.StartsWith(CloneCleanup.Prefix, StringComparison.Ordinal) || go.name.StartsWith("deleted_", StringComparison.Ordinal); }

        void EnsureMeshObject()
        {
            Transform model = ModelRoot();
            if (meshObject == null)
            {
                Transform existing = model.Find(MeshObjectName);
                if (existing != null) meshObject = existing.gameObject;
            }

            // Hide the stock BD panel mesh and colliders that this part borrows its textures from.
            Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (IsOurs(rends[i].gameObject)) continue;
                if (materialSource == null) materialSource = rends[i];
                rends[i].enabled = false;
            }
            Collider[] cols = model.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (IsOurs(cols[i].gameObject) || cols[i].gameObject == part.surfaceAttachGO) continue; // KSP's Move tool needs that one
                cols[i].enabled = false;
            }

            if (meshObject == null)
            {
                meshObject = new GameObject(MeshObjectName);
                meshObject.transform.SetParent(model, false);
                meshObject.transform.localPosition = Vector3.zero;
                meshObject.transform.localRotation = Quaternion.identity;
                meshObject.transform.localScale = Vector3.one;
                if (materialSource != null) meshObject.layer = materialSource.gameObject.layer;
            }
            if (meshFilter == null) { meshFilter = meshObject.GetComponent<MeshFilter>(); if (meshFilter == null) meshFilter = meshObject.AddComponent<MeshFilter>(); }
            if (meshRenderer == null) { meshRenderer = meshObject.GetComponent<MeshRenderer>(); if (meshRenderer == null) meshRenderer = meshObject.AddComponent<MeshRenderer>(); }
            if (meshCollider == null) { meshCollider = meshObject.GetComponent<MeshCollider>(); if (meshCollider == null) meshCollider = meshObject.AddComponent<MeshCollider>(); }
            radarMat.Sync(meshRenderer, materialSource, hp, true);
            meshCollider.convex = true;
        }

        // Convex shapes get one collider. Concave shapes get one convex collider per triangle,
        // so shots that miss the cut-out actually miss.
        void BuildColliders(List<Vector2> outline, List<int> capTris, Mesh full, float y0, float y1)
        {
            bool convex = IsConvex(outline);
            meshCollider.sharedMesh = null;
            meshCollider.enabled = convex;
            if (convex) meshCollider.sharedMesh = full;

            int needed = convex ? 0 : capTris.Count / 3;
            Transform model = ModelRoot();
            while (partColliders.Count < needed)
            {
                GameObject go = new GameObject(ColliderPrefix + partColliders.Count);
                go.transform.SetParent(model, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.layer = meshObject.layer;
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
                partColliders.Add(mc);
            }
            for (int i = 0; i < partColliders.Count; i++)
            {
                MeshCollider mc = partColliders[i];
                Mesh old = mc.sharedMesh;
                mc.sharedMesh = null;
                if (old != null) Destroy(old);
                if (i < needed)
                {
                    List<Vector2> tri = new List<Vector2> { outline[capTris[i * 3]], outline[capTris[i * 3 + 1]], outline[capTris[i * 3 + 2]] };
                    if (SignedArea(tri) < 0) tri.Reverse();
                    mc.sharedMesh = BuildPrism(tri, new List<int> { 0, 1, 2 }, y0, y1, 1f);
                    mc.enabled = true;
                }
                else mc.enabled = false;
            }
            part.collider = convex ? (Collider)meshCollider : (needed > 0 ? partColliders[0] : (Collider)meshCollider);
        }

        // Rebuilds the panel. If the new values make edges cross, the change is undone instead.
        void Rebuild(bool moveChildren)
        {
            List<Vector2> outline = BuildOutline();
            if (!IsValidOutline(outline))
            {
                if (built)
                {
                    RevertToBuilt();
                    ScreenMessages.PostScreenMessage("Armour panel: edges can't cross, change undone", 3f, ScreenMessageStyle.UPPER_CENTER);
                    return;
                }
                // first build of a bad saved shape: drop the offsets
                offsets.Clear(); ResizeOffsets();
                outline = BuildOutline();
            }

            EnsureMeshObject();
            float armorMM = CurrentArmor();
            float t = Mathf.Max(armorMM / 1000f, 0.001f); // mm -> m
            float y0 = IsPolygon ? 0f : -t * 0.5f;
            float y1 = IsPolygon ? t : t * 0.5f;

            List<int> capTris = Triangulate(outline);
            Mesh old = meshFilter.sharedMesh;
            Mesh m = BuildPrism(outline, capTris, y0, y1, uvScale);
            meshFilter.sharedMesh = m;
            BuildColliders(outline, capTris, m, y0, y1);
            if (old != null && old != m && old.name == MeshObjectName) Destroy(old);

            panelArea = Mathf.Abs(SignedArea(outline));
            lastOutline = outline;
            lastY0 = y0; lastY1 = y1;
            UpdateNodes(moveChildren);

            cSpan = span; cRoot = rootWidth; cTip = tipWidth; cOffset = tipOffset; cFlip = flipOffset;
            cSides = sides; cPW = polyWidth; cPL = polyLength; cRot = polyRotation; cThick = armorMM;
            cOffsets = vertexOffsets;
            built = true;
        }

        void RevertToBuilt()
        {
            span = cSpan; rootWidth = cRoot; tipWidth = cTip; tipOffset = cOffset; flipOffset = cFlip;
            polyWidth = cPW; polyLength = cPL; polyRotation = cRot;
            if (sides != cSides) { sides = cSides; }
            vertexOffsets = cOffsets;
            offsets = ParseOffsets(vertexOffsets);
            ResizeOffsets();
            LoadSelectionIntoSliders();
            UpdateEditFields();
        }

        // Root and tip stack nodes follow the middle of the root and tip edges; children on the tip move with it.
        void UpdateNodes(bool moveChildren)
        {
            if (IsPolygon) return;
            List<Vector2> pts = OffsetOutline(BaseOutline(), offsets);
            if (flipOffset) for (int i = 0; i < pts.Count; i++) pts[i] = new Vector2(-pts[i].x, pts[i].y);
            Vector2 rootMid = (pts[0] + pts[1]) * 0.5f, tipMid = (pts[2] + pts[3]) * 0.5f;
            float tipLen = (pts[2] - pts[3]).magnitude, rootLen = (pts[0] - pts[1]).magnitude;

            AttachNode tip = part.FindAttachNode("tip");
            if (tip != null)
            {
                Vector3 prev = tip.position;
                tip.position = new Vector3(tipMid.x, tipNodeOriginal.y, tipMid.y);
                float w = Mathf.Max(tipLen, 0.1f);
                tip.size = Mathf.Max(0, Mathf.CeilToInt(w / 2f));
                tip.breakingForce = w * origBreakingForce;
                tip.breakingTorque = w * origBreakingTorque;
                if (moveChildren && HighLogic.LoadedSceneIsEditor && tip.attachedPart != null && tip.attachedPart.parent == part)
                {
                    Vector3 worldDelta = part.transform.TransformVector(tip.position - prev);
                    tip.attachedPart.transform.position += worldDelta;
                }
            }
            AttachNode root = part.FindAttachNode("root");
            if (root != null)
            {
                root.position = new Vector3(rootMid.x, root.position.y, rootMid.y);
                root.size = Mathf.Max(0, Mathf.CeilToInt(rootLen / 2f));
            }
        }

        // =====================================================================
        // Mouse dragging (editor only, in Vertex mode, while this panel is being edited)
        //
        // Handles are picked in screen space, not with colliders, so clicking one never picks up the part.
        // While the cursor is over a handle the editor's pick/place input is locked.
        // Drag moves the corner (or both ends of the edge) across the panel's top surface, continuously.
        // Alt = 1/10 speed (fine). With the editor's angle snap on: Ctrl = snap to the dragSnap grid, Shift = no snapping at all;
        // right-click or Esc during a drag cancels it.

        void UpdateDragging()
        {
            if (Events["ToggleHandles"].guiName != EditorHandles.ButtonName) Events["ToggleHandles"].guiName = EditorHandles.ButtonName;
            bool active = editShape && VertexMode.CanEdit && !EditorHandles.Hidden && lastOutline != null && EditorLogic.fetch != null && EditorLogic.SelectedPart == null;
            Camera cam = active ? (EditorLogic.fetch.editorCamera != null ? EditorLogic.fetch.editorCamera : Camera.main) : null;
            if (!active || cam == null)
            {
                if (dragHandle >= 0) EndDrag();
                if (ReferenceEquals(EditorHandles.GizmoOwner, this)) { EditorHandles.GizmoOwner = null; EditorHandles.OwnerAxisHovered = false; }
                hoverHandle = -1;
                ShowHandles(false);
                if (gizmo != null) gizmo.Hide();
                HideSnapMarker();
                SetLock(false);
                return;
            }

            Transform model = ModelRoot();
            // handles 0..n-1 are corners, n..2n-1 edges
            List<Vector2> hp = AllHandlePoints();
            int nCorners = hp.Count / 2;
            selCorners.RemoveAll(i => i >= nCorners);
            float y = TopY();
            EnsureHandles(hp.Count);
            UpdateHidden(hp, y, model, cam.transform.position);
            Vector3 up = model.TransformDirection(Vector3.up).normalized;
            Vector2 m2 = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            int best = -1;
            float bestD = handlePickPixels;
            for (int i = 0; i < hp.Count; i++)
            {
                // only what clicks select can be picked, but selected corners always show
                bool pick = VertexMode.Kind == (i < nCorners ? SelectKind.Vertex : SelectKind.Edge);
                bool shown = pick || (HandleSelected(i, nCorners) && (i < nCorners || VertexMode.Kind == SelectKind.Face));
                if (handleHidden[i] || !shown) { handles[i].SetActive(false); continue; }
                Vector3 world = model.TransformPoint(new Vector3(hp[i].x, y, hp[i].y));
                float size = Mathf.Clamp(Vector3.Distance(cam.transform.position, world) * (i < nCorners ? 0.012f : 0.009f), 0.02f, 2f);
                GameObject h = handles[i];
                h.SetActive(true);
                h.transform.position = world; // centred on the plate, not lifted off it
                h.transform.rotation = model.rotation;
                h.transform.localScale = new Vector3(size, size, size);
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0 || !pick) continue;
                float d = (new Vector2(sp.x, sp.y) - m2).magnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            for (int i = hp.Count; i < handles.Count; i++) handles[i].SetActive(false);

            // ---- gizmo: arrows along the panel plus a free-move centre, on the selection, one set across all parts ----
            bool owner = ReferenceEquals(EditorHandles.GizmoOwner, this);
            int ha = -1;
            if (owner && selCorners.Count > 0)
            {
                if (gizmo == null) gizmo = new MoveGizmo(cam);
                Vector2 unused;
                for (int a = 0; a < 3; a++) shownAxes[a] = InPlaneStep(VertexMode.ArrowDirection(model, a), model.InverseTransformVector, model.TransformVector, out unused);
                gizmo.Show(model.TransformPoint(SelCentroidLocal(y)), VertexMode.ArrowRotation(model), cam, shownAxes);
                ha = gizmo.Pick(m2, cam, handlePickPixels);
            }
            else if (gizmo != null) gizmo.Hide();

            bool overUI = EditorHandles.OverUI;
            bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (dragHandle < 0)
            {
                hoverAxis = overUI ? -1 : ha;
                if (owner) EditorHandles.OwnerAxisHovered = hoverAxis >= 0;
                bool blocked = !owner && EditorHandles.GizmoOwner != null && EditorHandles.OwnerAxisHovered;
                hoverHandle = overUI || hoverAxis >= 0 || blocked ? -1 : best; // hover only brightens
                SetLock(hoverAxis >= 0 || hoverHandle >= 0);

                if (!overUI && Input.GetMouseButtonDown(0))
                {
                    if (hoverAxis >= 0) StartPanelDrag(hoverAxis, cam, model, y);
                    else if (hoverHandle >= 0)
                    {
                        int[] ids = HandleCorners(hoverHandle, nCorners);
                        EditorHandles.GizmoOwner = this;
                        if (add) ToggleSelect(ids);           // Shift-press: add/remove
                        else
                        {
                            bool all = true;
                            for (int k = 0; k < ids.Length; k++) if (!selCorners.Contains(ids[k])) all = false;
                            if (!all) { selCorners.Clear(); selCorners.AddRange(ids); }
                            SyncSlidersToSelection();
                            StartPanelDrag(FreeMove, cam, model, y); // press selects and drags straight away
                        }
                    }
                    else if (!add && selCorners.Count > 0)
                    {
                        selCorners.Clear(); // clicking away deselects
                        if (owner) EditorHandles.GizmoOwner = null;
                    }
                }
            }
            else
            {
                SetLock(true);
                if (owner) EditorHandles.OwnerAxisHovered = true;
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
                {
                    ApplyDragOffsets(dragStartOffsets); // cancel
                    EndDrag();
                }
                else if (Input.GetMouseButton(0)) PanelDragStep(cam, model, y);
                else EndDrag();
            }

            // ---- colours: selected red, hover brighter ----
            for (int i = 0; i < hp.Count; i++)
            {
                Renderer r = handles[i].GetComponent<Renderer>();
                bool isSel = HandleSelected(i, nCorners);
                Material normal = i >= nCorners ? handleEdgeMat : handleMat, hover = i >= nCorners ? handleEdgeHoverMat : handleHoverMat;
                if (r != null) r.sharedMaterial = isSel ? handleHotMat : (i == hoverHandle ? hover : normal);
            }
            int hotAxis = dragHandle >= 0 ? dragMode : hoverAxis;
            if (gizmo != null) gizmo.Colour(hotAxis, dragHandle >= 0);
            if (dragHandle >= 0 || hoverAxis >= 0 || hoverHandle >= 0) VertexMode.HandleHovered();
        }

        bool HandleSelected(int handle, int corners)
        {
            return handle < corners ? selCorners.Contains(handle) : selCorners.Contains(handle - corners) && selCorners.Contains((handle - corners + 1) % corners);
        }

        Vector3 SelCentroidLocal(float y)
        {
            List<Vector2> pts = DisplayPoints();
            Vector2 c = Vector2.zero;
            int n = 0;
            for (int i = 0; i < selCorners.Count; i++) if (selCorners[i] < pts.Count) { c = c + pts[selCorners[i]]; n++; }
            if (n > 0) c = c / n;
            return new Vector3(c.x, y, c.y);
        }

        void ToggleSelect(int[] ids)
        {
            bool all = true;
            for (int k = 0; k < ids.Length; k++) if (!selCorners.Contains(ids[k])) all = false;
            for (int k = 0; k < ids.Length; k++)
            {
                if (all) selCorners.Remove(ids[k]);
                else if (!selCorners.Contains(ids[k])) selCorners.Add(ids[k]);
            }
            SyncSlidersToSelection();
        }

        // The PAW's Select / Offset sliders follow a single corner or a single edge.
        void SyncSlidersToSelection()
        {
            int n = BaseCount;
            if (selCorners.Count == 1) { editEdges = false; selected = selCorners[0] + 1; }
            else if (selCorners.Count == 2)
            {
                int a = selCorners[0], b = selCorners[1];
                if ((a + 1) % n == b) { editEdges = true; selected = a + 1; }
                else if ((b + 1) % n == a) { editEdges = true; selected = b + 1; }
            }
            LoadSelectionIntoSliders();
            UpdateEditFields();
        }

        void StartPanelDrag(int mode, Camera cam, Transform model, float y)
        {
            if (selCorners.Count == 0) return;
            if (mode == FreeMove)
            {
                Vector2 hit;
                if (!MouseOnPanelPlane(cam, model, y, out hit)) return;
                dragStartHit = hit; dragLastHit = hit; dragAccum = Vector2.zero;
                dragMoved = false;
            }
            else
            {
                bool ok;
                Ray r = cam.ScreenPointToRay(Input.mousePosition);
                Vector3 c = model.TransformPoint(SelCentroidLocal(y));
                Vector3 dir = VertexMode.ArrowDirection(model, mode);
                if (!InPlaneStep(dir, model.InverseTransformVector, model.TransformVector, out dragStep)) return;
                dragDir = dir;
                axisLastS = MeshGeometry.ClosestOnAxis(c, dir, r.origin, r.direction, out ok);
                if (!ok) return;
                axisAccum = 0;
                dragMoved = true;
            }
            dragMode = mode;
            dragHandle = 0; // a drag is running
            dragDownPos = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            dragStartOffsets = new List<Vector2>(offsets);
            dragStartDisplay = DisplayPoints();
            dragCentroidWorld = model.TransformPoint(SelCentroidLocal(y));
            CollectSnapTargets();
        }

        Vector3 dragCentroidWorld;

        void PanelDragStep(Camera cam, Transform model, float y)
        {
            bool fine = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);            // Alt = 1/10 speed
            bool noSnap = !VertexMode.SnapOn || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); // angle snap off, or Shift = no snapping at all
            bool grid = !noSnap && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            Vector2 d;
            if (dragMode == FreeMove)
            {
                Vector2 hit;
                if (!MouseOnPanelPlane(cam, model, y, out hit)) return;
                if (!dragMoved)
                {
                    if ((new Vector2(Input.mousePosition.x, Input.mousePosition.y) - dragDownPos).magnitude < 4f) { dragLastHit = hit; return; }
                    dragMoved = true;
                }
                dragAccum = dragAccum + (hit - dragLastHit) * (fine ? 0.1f : 1f);
                dragLastHit = hit;
                d = dragAccum;
                if (grid && dragSnap > 0) d = new Vector2(Snap(d.x, dragSnap), Snap(d.y, dragSnap));
                Vector2 snapped; Vector3 snapWorld;
                if (!noSnap && TryVertexSnap(cam, model, y, dragAccum, out snapped, out snapWorld)) { d = snapped; ShowSnapMarker(snapWorld, cam); }
                else HideSnapMarker();
            }
            else
            {
                bool ok;
                Ray r = cam.ScreenPointToRay(Input.mousePosition);
                float sNow = MeshGeometry.ClosestOnAxis(dragCentroidWorld, dragDir, r.origin, r.direction, out ok);
                if (!ok) return;
                axisAccum += (sNow - axisLastS) * (fine ? 0.1f : 1f);
                axisLastS = sNow;
                float move = axisAccum; // metres along the arrow
                if (grid && dragSnap > 0) move = Snap(move, dragSnap);
                HideSnapMarker();
                if (!noSnap && snapTargets.Count > 0)
                {
                    Vector3 path = model.TransformVector(new Vector3(dragStep.x, 0, dragStep.y)); // what a corner really does per metre
                    // near another vertex: slide along the arrow to the point closest to it
                    float bestPx = vertexSnapPixels;
                    for (int i = 0; i < snapTargets.Count; i++)
                    {
                        Vector3 sp = cam.WorldToScreenPoint(snapTargets[i]);
                        if (sp.z <= 0) continue;
                        float px = (new Vector2(sp.x, sp.y) - new Vector2(Input.mousePosition.x, Input.mousePosition.y)).magnitude;
                        if (px >= bestPx) continue;
                        float bestOff = float.MaxValue;
                        for (int k = 0; k < selCorners.Count; k++)
                        {
                            Vector2 p = dragStartDisplay[selCorners[k]];
                            Vector3 toTarget = snapTargets[i] - model.TransformPoint(new Vector3(p.x, y, p.y));
                            float along = Vector3.Dot(toTarget, path) / Vector3.Dot(path, path);
                            float off = (toTarget - path * along).magnitude;
                            if (off < bestOff) { bestOff = off; move = along; }
                        }
                        bestPx = px;
                        ShowSnapMarker(snapTargets[i], cam);
                    }
                }
                d = dragStep * move;
            }
            if (flipOffset && !IsPolygon) d = new Vector2(-d.x, d.y); // offsets are stored unmirrored
            List<Vector2> cand = MoveCorners(dragStartOffsets, selCorners, d, BaseCount);
            if (FormatOffsets(cand) != vertexOffsets && IsValidOutline(BuildOutlineWith(cand)))
                ApplyDragOffsets(cand); // an invalid position (edges crossing) is simply not taken
        }

        // Corners can't leave the panel's plane. This is the move across the panel (in its own x, z) that takes a corner
        // 1 m along a world direction. False if the direction is so close to square-on that it would need a huge move (unit tested).
        public static bool InPlaneStep(Vector3 dir, Func<Vector3, Vector3> toLocal, Func<Vector3, Vector3> toWorld, out Vector2 step)
        {
            step = Vector2.zero;
            Vector3 flat = toLocal(dir);
            flat = new Vector3(flat.x, 0, flat.z);
            Vector3 world = toWorld(flat); // dir, without the part that leaves the panel
            if (world.magnitude < 0.2f) return false;
            step = new Vector2(flat.x, flat.z) / Vector3.Dot(world, dir);
            return true;
        }

        // Offsets after moving every selected corner by delta (unit tested).
        public static List<Vector2> MoveCorners(List<Vector2> start, List<int> sel, Vector2 delta, int n)
        {
            List<Vector2> o = new List<Vector2>(start);
            while (o.Count < n) o.Add(Vector2.zero);
            for (int k = 0; k < sel.Count; k++) if (sel[k] >= 0 && sel[k] < n) o[sel[k]] = o[sel[k]] + delta;
            return o;
        }

        void EndDrag()
        {
            bool moved = dragMoved;
            dragHandle = -1;
            dragMode = -1;
            dragStartOffsets = null;
            dragStartDisplay = null;
            snapTargets.Clear();
            HideSnapMarker();
            LoadSelectionIntoSliders();
            UpdateEditFields();
            if (moved && EditorLogic.fetch != null && EditorLogic.fetch.ship != null) GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        void ApplyDragOffsets(List<Vector2> offs)
        {
            ApplyToSelfAndSymmetry(m => m.SetOffsets(offs));
            LoadSelectionIntoSliders();
        }

        void SetOffsets(List<Vector2> offs)
        {
            offsets = new List<Vector2>(offs);
            ResizeOffsets();
        }

        void SetLock(bool on)
        {
            if (on == inputLocked) return;
            if (on) InputLockManager.SetControlLock(ControlTypes.EDITOR_PAD_PICK_PLACE | ControlTypes.EDITOR_PAD_PICK_COPY, LockId);
            else InputLockManager.RemoveControlLock(LockId);
            inputLocked = on;
        }

        bool MouseOnPanelPlane(Camera cam, Transform model, float y, out Vector2 hit)
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            Vector3 o = model.InverseTransformPoint(ray.origin);
            Vector3 d = model.InverseTransformVector(ray.direction);
            return RayPlaneY(o, d, y, out hit); // hit is in displayed (mirrored) space
        }

        // Vertex positions as shown (mirror applied), or edge midpoints in edge mode.
        List<Vector2> DisplayPoints()
        {
            List<Vector2> pts = OffsetOutline(BaseOutline(), offsets);
            if (flipOffset && !IsPolygon) for (int i = 0; i < pts.Count; i++) pts[i] = new Vector2(-pts[i].x, pts[i].y);
            return pts;
        }

        List<Vector2> AllHandlePoints()
        {
            List<Vector2> pts = DisplayPoints();
            int n = pts.Count;
            for (int i = 0; i < n; i++) pts.Add((pts[i] + pts[(i + 1) % n]) * 0.5f);
            return pts;
        }

        List<Vector2> HandlePoints()
        {
            List<Vector2> pts = DisplayPoints();
            if (!editEdges) return pts;
            List<Vector2> mids = new List<Vector2>(pts.Count);
            for (int i = 0; i < pts.Count; i++) mids.Add((pts[i] + pts[(i + 1) % pts.Count]) * 0.5f);
            return mids;
        }

        // The plate's centre plane: handles, arrows and the drag plane all sit here, in the plate itself.
        float TopY()
        {
            float t = Mathf.Max(CurrentArmor() / 1000f, 0.001f);
            return IsPolygon ? t * 0.5f : 0f;
        }

        void EnsureHandles(int count)
        {
            if (handleMat == null)
            {
                handleMat = OverlayMaterial.Make(new Color(1f, 0.85f, 0.1f));   // drawn on top of the armour
                handleHotMat = OverlayMaterial.Make(new Color(1f, 0.25f, 0.1f));
                handleEdgeMat = OverlayMaterial.Make(new Color(0.2f, 0.9f, 1f));        // edges cyan, like the mesh part
                handleHoverMat = OverlayMaterial.Make(new Color(1f, 1f, 0.6f));         // hover: just brighter, not selected
                handleEdgeHoverMat = OverlayMaterial.Make(new Color(0.7f, 1f, 1f));
            }
            while (handles.Count < count)
            {
                GameObject h = GameObject.CreatePrimitive(PrimitiveType.Cube);
                h.name = HandleName;
                Collider c = h.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c); // no collider: the editor must never pick a handle as the part
                h.transform.SetParent(part.transform, true);
                Renderer r = h.GetComponent<Renderer>();
                if (r != null && handleMat != null) r.sharedMaterial = handleMat;
                handles.Add(h);
            }
        }

        void ShowWireframe(bool on)
        {
            if (on)
            {
                if (matWire == null) matWire = OverlayMaterial.Make(new Color(0.3f, 1f, 1f));
                if (wireObject == null)
                {
                    wireObject = new GameObject(HandleName + "_wire");
                    wireObject.transform.SetParent(ModelRoot(), false);
                    wireFilter = wireObject.AddComponent<MeshFilter>();
                    wireObject.AddComponent<MeshRenderer>().sharedMaterial = matWire;
                }
                float y = (lastY0 + lastY1) * 0.5f;
                if (wireOutline != lastOutline || wireY != y)
                {
                    wireOutline = lastOutline; wireY = y;
                    List<Vector3> v = new List<Vector3>();
                    List<int> idx = new List<int>();
                    for (int i = 0; i < lastOutline.Count; i++)
                    {
                        v.Add(new Vector3(lastOutline[i].x, y, lastOutline[i].y));
                        idx.Add(i); idx.Add((i + 1) % lastOutline.Count);
                    }
                    if (wireFilter.sharedMesh != null) Destroy(wireFilter.sharedMesh);
                    Mesh m = new Mesh();
                    m.name = HandleName + "_wire";
                    m.SetVertices(v);
                    m.SetIndices(idx.ToArray(), MeshTopology.Lines, 0);
                    m.RecalculateBounds();
                    wireFilter.sharedMesh = m;
                }
            }
            if (wireObject != null && wireObject.activeSelf != on) wireObject.SetActive(on);
            if (on == plateHidden || meshRenderer == null) return;
            plateHidden = on;
            meshRenderer.enabled = !on;
        }

        void ShowHandles(bool on)
        {
            for (int i = 0; i < handles.Count; i++) if (handles[i] != null && handles[i].activeSelf != on) handles[i].SetActive(on);
        }

        // ---------- vertex snapping ----------
        // World positions of this panel's corners, top and bottom faces.
        public List<Vector3> WorldCorners()
        {
            List<Vector3> w = new List<Vector3>();
            if (lastOutline == null) return w;
            Transform model = ModelRoot();
            for (int i = 0; i < lastOutline.Count; i++)
            {
                w.Add(model.TransformPoint(new Vector3(lastOutline[i].x, lastY1, lastOutline[i].y)));
                w.Add(model.TransformPoint(new Vector3(lastOutline[i].x, lastY0, lastOutline[i].y)));
            }
            return w;
        }

        // Vertices of every other armour panel on the craft (not this part or its symmetry counterparts).
        void CollectSnapTargets()
        {
            snapTargets.Clear();
            if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null) return;
            List<Part> parts = EditorLogic.fetch.ship.parts;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p == null || p == part || part.symmetryCounterparts.Contains(p)) continue;
                ModuleBDProcArmorPanel pp = p.FindModuleImplementing<ModuleBDProcArmorPanel>();
                if (pp != null) { snapTargets.AddRange(pp.WorldCorners()); continue; }
                BDAdjustableArmor bd = p.FindModuleImplementing<BDAdjustableArmor>();
                if (bd != null && !bd.isTriangularPanel)
                {
                    // BD_PanelArmor: a Width x Length rectangle centred on the part, in the part's X-Z plane
                    HitpointTracker h = p.FindModuleImplementing<HitpointTracker>();
                    float t = h != null && h.Armor > 0 ? h.Armor / 1000f : 0.025f;
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            for (int sy = -1; sy <= 1; sy += 2)
                                snapTargets.Add(p.transform.TransformPoint(new Vector3(sx * bd.Width * 0.5f, sy * t * 0.5f, sz * bd.Length * 0.5f)));
                }
            }
        }

        bool TryVertexSnap(Camera cam, Transform model, float y, Vector2 rawDelta, out Vector2 delta, out Vector3 snapWorld)
        {
            delta = rawDelta; snapWorld = Vector3.zero;
            if (snapTargets.Count == 0 || dragStartDisplay == null) return false;
            List<Vector2> moving = new List<Vector2>();
            for (int k = 0; k < selCorners.Count; k++) if (selCorners[k] < dragStartDisplay.Count) moving.Add(dragStartDisplay[selCorners[k]]);
            List<Vector3> local = new List<Vector3>(snapTargets.Count);
            for (int i = 0; i < snapTargets.Count; i++) local.Add(model.InverseTransformPoint(snapTargets[i]));
            Func<Vector3, Vector3> toScreen = lp => cam.WorldToScreenPoint(model.TransformPoint(lp));
            int hitIndex;
            if (!FindVertexSnap(moving, rawDelta, local, y, toScreen, vertexSnapPixels, out delta, out hitIndex)) { delta = rawDelta; return false; }
            snapWorld = snapTargets[hitIndex];
            return true;
        }

        // Pure snapping maths (unit tested). All points are in this panel's model space (x, y, z), the panel plane
        // being y = planeY. A moving corner snaps when its screen position comes within radius pixels of a target,
        // or of that target projected onto the panel plane; it lands on the projection, the closest point in the plane.
        // Returns the delta (in plane x,z) that puts the snapping corner there.
        public static bool FindVertexSnap(List<Vector2> moving, Vector2 rawDelta, List<Vector3> targets, float planeY,
            Func<Vector3, Vector3> toScreen, float radius, out Vector2 delta, out int targetIndex)
        {
            delta = rawDelta; targetIndex = -1;
            float best = radius;
            for (int m = 0; m < moving.Count; m++)
            {
                Vector2 at = moving[m] + rawDelta;
                Vector3 s0 = toScreen(new Vector3(at.x, planeY, at.y));
                if (s0.z <= 0) continue;
                for (int i = 0; i < targets.Count; i++)
                {
                    Vector3 tg = targets[i];
                    Vector3 st = toScreen(tg), sp = toScreen(new Vector3(tg.x, planeY, tg.z));
                    float d = float.MaxValue;
                    if (st.z > 0) d = Mathf.Min(d, new Vector2(st.x - s0.x, st.y - s0.y).magnitude);
                    if (sp.z > 0) d = Mathf.Min(d, new Vector2(sp.x - s0.x, sp.y - s0.y).magnitude);
                    if (d < best)
                    {
                        best = d;
                        targetIndex = i;
                        delta = new Vector2(tg.x, tg.z) - moving[m];
                    }
                }
            }
            return targetIndex >= 0;
        }

        void ShowSnapMarker(Vector3 world, Camera cam)
        {
            if (snapMarker == null)
            {
                snapMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                snapMarker.name = HandleName + "_snap";
                Collider c = snapMarker.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
                snapMarker.transform.SetParent(part.transform, true);
                if (snapMat == null) snapMat = OverlayMaterial.Make(new Color(0.2f, 1f, 0.3f));
                Renderer r = snapMarker.GetComponent<Renderer>();
                if (r != null && snapMat != null) r.sharedMaterial = snapMat;
            }
            float size = Mathf.Clamp(Vector3.Distance(cam.transform.position, world) * 0.018f, 0.03f, 3f);
            snapMarker.transform.position = world;
            snapMarker.transform.localScale = new Vector3(size, size, size);
            snapMarker.SetActive(true);
        }

        void HideSnapMarker() { if (snapMarker != null && snapMarker.activeSelf) snapMarker.SetActive(false); }

        // ---------- pure helpers (unit tested) ----------
        public static float Snap(float v, float step) { return step > 0 ? Mathf.Round(v / step) * step : v; }

        // Intersects a ray with the plane y = planeY; returns the (x, z) hit.
        public static bool RayPlaneY(Vector3 o, Vector3 d, float planeY, out Vector2 hit)
        {
            hit = Vector2.zero;
            if (Mathf.Abs(d.y) < 1e-6f) return false;
            float t = (planeY - o.y) / d.y;
            if (t < 0) return false;
            hit = new Vector2(o.x + d.x * t, o.z + d.z * t);
            return true;
        }

        // Offsets after dragging vertex `index` (or edge `index`, i.e. vertices index and index+1) by delta.
        public static List<Vector2> DragOffsets(List<Vector2> start, int index, bool edge, Vector2 delta, int n)
        {
            List<Vector2> o = new List<Vector2>(start);
            while (o.Count < n) o.Add(Vector2.zero);
            o[index] = o[index] + delta;
            if (edge) o[(index + 1) % n] = o[(index + 1) % n] + delta;
            return o;
        }

        // Feed BDArmory the real panel area so mass, cost and max thickness follow the shape.
        void UpdateArmorStats()
        {
            if (hp == null || lastOutline == null) return;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < lastOutline.Count; i++)
            {
                minX = Mathf.Min(minX, lastOutline[i].x); maxX = Mathf.Max(maxX, lastOutline[i].x);
                minZ = Mathf.Min(minZ, lastOutline[i].y); maxZ = Mathf.Max(maxZ, lastOutline[i].y);
            }
            float smallest = Mathf.Min(maxX - minX, maxZ - minZ);
            hp.armorVolume = panelArea;
            hp.maxSupportedArmor = Mathf.Min(Mathf.Max(smallest, 0.01f) * 1000f, 1500f);
            if (hp.Armor > hp.maxSupportedArmor) hp.Armor = hp.maxSupportedArmor;
            hp.ArmorSetup(null, null);
            if (isActiveAndEnabled) StartCoroutine(UpdateDrag());
        }

        IEnumerator UpdateDrag()
        {
            yield return null;
            if (part == null || DragCubeSystem.Instance == null) yield break;
            List<GameObject> shown = new List<GameObject>();
            for (int i = 0; i < handles.Count; i++) if (handles[i] != null && handles[i].activeSelf) { shown.Add(handles[i]); handles[i].SetActive(false); }
            if (snapMarker != null && snapMarker.activeSelf) { shown.Add(snapMarker); snapMarker.SetActive(false); }
            ShowWireframe(false); // back next frame
            DragCube cube = DragCubeSystem.Instance.RenderProceduralDragCube(part); // handles kept out of the drag cube
            for (int i = 0; i < shown.Count; i++) shown[i].SetActive(true);
            part.DragCubes.ClearCubes();
            part.DragCubes.Cubes.Add(cube);
            part.DragCubes.ResetCubeWeights();
            part.DragCubes.ForceUpdate(true, true, false);
            part.DragCubes.SetDragWeights();
            if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        public override string GetInfo()
        {
            return IsPolygon
                ? "N-gon armour panel.\nSides: 3-" + MaxSides + ", every vertex and edge can be moved.\nMax size: " + maxSize + " m"
                : "Freeform armour panel with wing-style sliders.\nSpan, root width, tip width, sweep, and every corner can be moved.\nMax size: " + maxSize + " m";
        }
    }
}
