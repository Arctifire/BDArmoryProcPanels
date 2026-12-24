// BD Mesh Armor: a single armour part built from vertices and faces, Blender-style, in the editor.
//
// Click the part in the editor's Vertex mode, or turn on Edit mesh in its menu (which switches to that mode), for:
//   * a handle on every vertex (yellow) and on every edge midpoint (cyan); hovering only brightens one;
//     press one to select it and drag it straight away, Shift-press to add/remove; selected ones turn red;
//     clicking anywhere that isn't a handle, arrow or UI deselects
//   * the stock move tool's arrows on the selection: drag one to move the selection along that axis.
//     Movement is continuous; hold Alt for 1/10 speed. While the editor's angle snap is on, vertices snap to
//     nearby vertices, Ctrl snaps to the grid, and Shift turns snapping off. Right-click or Esc during a drag cancels it.
//   * keys (cursor over the 3D view, nothing typed into a field): N add a vertex under the cursor,
//     F make a face from the selection, E extrude, Delete remove (vertices, edges or faces, whichever clicks select), M merge
//   * exact X/Y/Z fields for the selection (type into them with KSP's "#" numeric mode)
// Each face is extruded by the BDArmory armour thickness (centred) and gets convex triangle colliders.
// BDArmory sees one armour panel whose area is the sum of the faces.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using BDArmory.Damage;

namespace BDArmoryProcPanels
{
    public class ModuleBDMeshArmor : PartModule, IVertexEditable
    {
        // ---------- config ----------
        [KSPField] public float maxSize = 32f;          // vertices stay within +/- maxSize of the part origin
        [KSPField] public float uvScale = 1f;
        [KSPField] public float defaultArmor = 25f;
        [KSPField] public int maxVerts = int.MaxValue;  // no limit, unless the part config sets one. SlopForge reads this too
        [KSPField] public float gridSnap = 0.05f;      // Ctrl-drag snap step (m)
        [KSPField] public float pickPixels = 14f;
        [KSPField] public float vertexSnapPixels = 18f;
        
        // ---------- saved shape ----------
        [KSPField(isPersistant = true)] public string meshVerts = "-0.5,0,-0.5;0.5,0,-0.5;0.5,0,0.5;-0.5,0,0.5";
        [KSPField(isPersistant = true)] public string meshFaces = "0 1 2 3";

        // KSP mirrors parts across the root part. When the panels this was welded from mirrored across another plane, a
        // counterpart's mesh is this far (its own axes) from the exact mirror image.
        [KSPField(isPersistant = true)] public Vector3 mirrorShift = Vector3.zero;

        // ---------- PAW ----------
        [KSPField(guiActiveEditor = true, guiName = "Edit mesh"),
            UI_Toggle(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.None, disabledText = "Off", enabledText = "On")]
        public bool editMesh = false;
        bool lastEditMesh;
        public bool VertexEditing { get { return editMesh; } set { editMesh = lastEditMesh = value; } }
        public Part EditedPart { get { return part; } }

        [KSPField(guiActiveEditor = true, guiName = "Mesh")]
        public string meshInfo = "";

        [KSPField(guiActiveEditor = true, guiName = "Selection X", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.None, minValue = 0.0001f, maxValue = 32f, signed = true)]
        public float selX = 0f;
        [KSPField(guiActiveEditor = true, guiName = "Selection Y", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.None, minValue = 0.0001f, maxValue = 32f, signed = true)]
        public float selY = 0f;
        [KSPField(guiActiveEditor = true, guiName = "Selection Z", guiUnits = "m"),
            UI_FloatStepLogRange(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.None, minValue = 0.0001f, maxValue = 32f, signed = true)]
        public float selZ = 0f;

        [KSPField(guiActiveEditor = true, guiName = "Panel area", guiFormat = "F3", guiUnits = " m²")]
        public float panelArea = 1f;

        // Off: faces that meet at an angle are separate plates with square edges, instead of sharing mitred corners.
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Merge angles"),
            UI_Toggle(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.Editor, disabledText = "Off", enabledText = "On")]
        public bool mergeAngles = true;

        // Exact: one collider per flat patch. Simple: at most hitboxCount. Flat: one flat plate, and the part is physicsless.
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Hitbox"),
            UI_ChooseOption(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.Editor, options = new[] { "Exact", "Simple", "Flat" }, display = new[] { "Exact", "Simple", "Flat, no physics" })]
        public string hitboxMode = "Exact";
        [KSPField(isPersistant = true, guiActiveEditor = false, guiName = "Most hitboxes"),
            UI_FloatRange(scene = UI_Scene.Editor, affectSymCounterparts = UI_Scene.Editor, minValue = 1f, maxValue = 128f, stepIncrement = 1f)]
        public float hitboxCount = 8f;

        [KSPEvent(guiActiveEditor = true, guiName = "Merge vertices in the same place")] public void EvMergeSame() { MergeSamePlace(); }

        // ---------- state ----------
        const string MeshObjectName = "BDPP_MeshArmorMesh";
        const string HandleName = "BDPP_MeshArmorHandle";
        HitpointTracker hp;
        List<Vector3> verts = new List<Vector3>();
        List<List<int>> faces = new List<List<int>>();
        readonly List<int> selection = new List<int>();       // ordered, for face making (clicked)
        readonly PickedItems picked = new PickedItems();      // the vertices, edges and faces clicked to make it
        readonly List<int> target = new List<int>();          // what the arrows move: the hovered handle, or the selection
        int[] pendingClick;                                    // handle pressed: a click if the mouse doesn't move
        string builtVerts = null, builtFaces = null;
        string committedVerts, committedFaces; // last finished state, for Ctrl+Z
        float builtThick = -1;
        int builtHitboxes = int.MinValue;
        bool builtMerge;
        GameObject meshObject, wireObject;
        MeshFilter meshFilter, wireFilter;
        MeshRenderer meshRenderer, wireRenderer;
        readonly List<MeshCollider> colliders = new List<MeshCollider>();
        Renderer materialSource;
        readonly RadarMaterial radarMat = new RadarMaterial();

        // editor UI objects
        readonly List<GameObject> vHandles = new List<GameObject>(), eHandles = new List<GameObject>();
        readonly List<int[]> edges = new List<int[]>();
        GameObject snapMarker;
        MoveGizmo gizmo;
        bool plateHidden;            // only the wireframe is shown
        Occlusion occlusion;
        MeshData occlusionShell, hiddenShell; // the plates it, and the hidden handles, were worked out for
        Vector3 occlusionEye;
        bool wireWhole;              // including the edges behind the plate
        float nextOcclusion, hiddenTime;
        bool[] vertHidden = new bool[0], edgeHidden = new bool[0];
        const int FreeAxis = MoveGizmo.Centre; // "axis" index for the free-move centre handle
        // Only one set of arrows exists at a time, on the mesh part the cursor last pointed at.
        bool dragMoved;
        Vector2 dragDownPos;
        static Material matVert, matEdge, matSel, matWire, matSnap, matVertHover, matEdgeHover;
        bool inputLocked;
        string LockId { get { return "BDPP_MeshArmor_" + GetInstanceID(); } }

        // drag
        int dragAxis = -1, hoverAxis = -1, hoverVert = -1, hoverEdge = -1;
        List<Vector3> dragStartVerts;
        float dragLastS, dragAccum;
        Vector3 dragDir; // the arrow being dragged, in the world
        Vector3 freeLastHit, freeAccum, freePlanePoint, freePlaneNormal;
        List<Vector3> snapTargets = new List<Vector3>();

        // PAW field cache
        float cSelX, cSelY, cSelZ;
        int lastSymCount = -1;

        public bool WantsFaceKey { get { return editMesh && selection.Count >= 2 && !(selection.Count == 2 ? MeshGeometry.HasEdge(faces, selection[0], selection[1]) : IsFace(selection)); } }

        MeshData shell; // the plate as drawn, to find the face under the cursor

        public int FaceAt(Ray ray, out float distance)
        {
            Transform model = ModelRoot();
            distance = float.MaxValue;
            // the direction isn't normalised, so the distance is still in world metres
            return shell == null ? -1 : MeshGeometry.FaceAt(shell, model.InverseTransformPoint(ray.origin), model.InverseTransformVector(ray.direction), out distance);
        }

        public void SelectFace(int face, bool add)
        {
            if (face < 0 || face >= faces.Count) return;
            EditorHandles.GizmoOwner = this;
            ClickSelect(faces[face].ToArray(), add);
            TargetToSelection();
        }

        public int PointAt(Vector2 mouse, Camera cam, ref float pixels)
        {
            Transform model = ModelRoot();
            bool edge = VertexMode.Kind == SelectKind.Edge;
            int found = -1;
            for (int i = 0; i < (edge ? edges.Count : verts.Count); i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(model.TransformPoint(edge ? (verts[edges[i][0]] + verts[edges[i][1]]) * 0.5f : verts[i]));
                float d = (new Vector2(sp.x, sp.y) - mouse).magnitude;
                if (sp.z > 0 && d < pixels) { pixels = d; found = i; }
            }
            return found;
        }

        public void SelectPoint(int point, bool add)
        {
            EditorHandles.GizmoOwner = this;
            ClickSelect(VertexMode.Kind == SelectKind.Edge ? edges[point] : new[] { point }, add);
            TargetToSelection();
        }

        public void WorldShape(List<Vector3> v, List<List<int>> f)
        {
            Transform model = ModelRoot();
            foreach (Vector3 p in verts) v.Add(model.TransformPoint(p));
            foreach (List<int> face in faces) f.Add(new List<int>(face));
        }

        public Bounds PlateBounds { get { return meshRenderer != null ? meshRenderer.bounds : new Bounds(part.transform.position, Vector3.zero); } }

        public bool Covers(Vector3 eye, Vector3 point)
        {
            if (shell == null || shell.same == null) return false;
            BuildOcclusion();
            Transform model = ModelRoot();
            occlusion.SetEye(model.InverseTransformPoint(eye));
            return occlusion.Hidden(model.InverseTransformPoint(point), -1, -1, 1f - Mathf.Max(builtThick / 1000f, 0.01f) / Mathf.Max((point - eye).magnitude, 0.01f));
        }

        bool IsFace(List<int> ids)
        {
            HashSet<int> set = new HashSet<int>(ids);
            for (int i = 0; i < faces.Count; i++) if (faces[i].Count == ids.Count && set.SetEquals(faces[i])) return true;
            return false;
        }

        // =====================================================================
        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            ApplyPhysics(); // before the part starts, which is when KSP decides whether it gets a rigidbody
            if (HighLogic.LoadedScene == GameScenes.LOADING)
            {
                try { LoadShape(); Rebuild(); } catch (Exception e) { Debug.LogWarning("[BDMeshArmor] Icon build failed: " + e.Message); }
            }
        }

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            CloneCleanup.RemoveInherited(part.transform); // a symmetry/copy clone must not share the original's meshes
            hp = part.FindModuleImplementing<HitpointTracker>();
            LoadShape();
            committedVerts = meshVerts; committedFaces = meshFaces;
            Rebuild();
            if (HighLogic.LoadedSceneIsEditor)
            {
                ApplyPhysics();
                part.symmetryCounterparts.RemoveAll(p => p == part); // 0.1.6 saved welded meshes as their own counterpart
                FreeMoveTool();
            }
            UpdateFieldVisibility();
            if (HighLogic.LoadedSceneIsEditor)
            {
                GameEvents.onEditorShipModified.Add(OnShipModified);
                VertexMode.Register(this);
            }
            GameEvents.onVariantApplied.Add(OnVariantApplied);
        }

        void OnDestroy()
        {
            SetLock(false);
            VertexMode.Unregister(this);
            if (ReferenceEquals(EditorHandles.GizmoOwner, this)) { EditorHandles.GizmoOwner = null; EditorHandles.OwnerAxisHovered = false; }
            GameEvents.onEditorShipModified.Remove(OnShipModified);
            GameEvents.onVariantApplied.Remove(OnVariantApplied);
            DestroyEditorObjects();
        }

        void LoadShape()
        {
            verts = MeshGeometry.ParseVerts(meshVerts);
            faces = MeshGeometry.ParseFaces(meshFaces, verts.Count);
            selection.RemoveAll(i => i >= verts.Count);
            target.RemoveAll(i => i >= verts.Count);
        }

        void OnShipModified(ShipConstruct s) { if (Mathf.Abs(CurrentArmor() - builtThick) > 1e-4f) Rebuild(); }

        void OnVariantApplied(Part p, PartVariant v)
        {
            if (p == part) StartCoroutine(CopyMaterialNextFrame());
        }

        IEnumerator CopyMaterialNextFrame()
        {
            yield return null;
            radarMat.Sync(meshRenderer, materialSource, hp, true);
        }

        int HitboxLimit
        {
            get { return hitboxMode == "Flat" ? Hitboxes.Flat : hitboxMode == "Simple" ? Mathf.Clamp(Mathf.RoundToInt(hitboxCount), 1, 128) : Hitboxes.Exact; }
        }

        // Flat panels are physicsless, like KSP's own small parts: no rigidbody or joint, and their mass is carried
        // by the part they're on. KSP gives a craft's root part physics whatever this says.
        void ApplyPhysics()
        {
            bool none = hitboxMode == "Flat";
            if (none == (part.PhysicsSignificance == 1)) return;
            part.PhysicsSignificance = none ? 1 : -1;
            // in flight KSP works this one out itself when the part starts
            if (HighLogic.LoadedSceneIsEditor)
                part.physicalSignificance = part.previousPhysicalSignificance = none ? Part.PhysicalSignificance.NONE : Part.PhysicalSignificance.FULL;
        }

        // The Move tool pulls a part back when its hitboxes are too far from its parent's, measured from its origin. A welded
        // mesh can be anywhere around its parent, and got pulled about. While it measures, KSP switches on a small sphere at
        // the attachment point: one that reaches everything means there's never a gap.
        void FreeMoveTool()
        {
            SphereCollider reach = part.surfaceAttachGO != null ? part.surfaceAttachGO.GetComponent<SphereCollider>() : null;
            if (reach == null) return;
            reach.enabled = true;
            reach.radius = 1000f;
        }

        float CurrentArmor() { return hp != null && hp.Armor > 0 ? hp.Armor : defaultArmor; }

        Transform ModelRoot()
        {
            Transform m = part.transform.Find("model");
            return m != null ? m : part.transform;
        }

        // =====================================================================
        // Editing operations. Every change goes through Commit(), which saves the shape and copies it to symmetry counterparts.
        void Commit(bool fireShipModified = true)
        {
            meshVerts = MeshGeometry.FormatVerts(verts);
            meshFaces = MeshGeometry.FormatFaces(faces);
            PushToCounterparts(!fireShipModified);
            Rebuild(!fireShipModified);
            SelectionChanged();
            if (fireShipModified)
            {
                // a finished edit (not every frame of a drag): remember the state before it for Ctrl+Z
                if (meshVerts != committedVerts || meshFaces != committedFaces)
                {
                    MeshUndo.Push(part, committedVerts, committedFaces);
                    committedVerts = meshVerts; committedFaces = meshFaces;
                }
                MeshUndo.FireShipModified();
            }
        }

        // Gives every symmetry counterpart this part's shape (mirrored for mirror symmetry).
        void PushToCounterparts(bool dragging = false)
        {
            for (int i = 0; i < part.symmetryCounterparts.Count; i++)
            {
                Part p = part.symmetryCounterparts[i];
                ModuleBDMeshArmor m = p != null ? p.FindModuleImplementing<ModuleBDMeshArmor>() : null;
                if (m == null) continue;
                m.meshVerts = MeshGeometry.FormatVerts(VertsForCounterpart(m)); // mirrored for mirror symmetry
                m.meshFaces = meshFaces;
                m.LoadShape(); m.Rebuild(dragging);
                m.committedVerts = m.meshVerts; m.committedFaces = m.meshFaces;
            }
        }

        // Ctrl+Z: put the shape back as it was before the last mesh edit (symmetry counterparts follow).
        public void RestoreShape(string v, string f)
        {
            if (dragAxis >= 0) { dragAxis = -1; dragStartVerts = null; HideSnap(); }
            meshVerts = v; meshFaces = f;
            LoadShape();
            committedVerts = meshVerts; committedFaces = meshFaces;
            PushToCounterparts();
            Rebuild();
            SelectionChanged();
            MeshUndo.FireShipModified();
        }

        // Radial symmetry: counterparts are rotated copies, so the same local coordinates are right.
        // Mirror symmetry: reflect through the mirror plane so the counterpart is a true mirror image.
        List<Vector3> VertsForCounterpart(ModuleBDMeshArmor other)
        {
            if (part.symMethod != SymmetryMethod.Mirror) return verts;
            Transform a = ModelRoot(), b = other.ModelRoot();
            return MeshGeometry.MirrorVerts(verts, a.TransformPoint, b.InverseTransformPoint, part.transform.position, other.part.transform.position)
                .ConvertAll(v => v + mirrorShift);
        }

        void Message(string s) { ScreenMessages.PostScreenMessage("Mesh armour: " + s, 3f, ScreenMessageStyle.UPPER_CENTER); }

        Vector3 ClampVert(Vector3 v) { return new Vector3(Mathf.Clamp(v.x, -maxSize, maxSize), Mathf.Clamp(v.y, -maxSize, maxSize), Mathf.Clamp(v.z, -maxSize, maxSize)); }

        void AddVertexAt(Vector3 local)
        {
            if (verts.Count >= maxVerts) { Message("vertex limit (" + maxVerts + ") reached"); return; }
            verts.Add(ClampVert(local));
            selection.Clear();
            selection.Add(verts.Count - 1);
            TargetToSelection();
            Commit();
        }

        void MakeFace()
        {
            if (selection.Count < 2) { Message("select 2 vertices to make an edge, or 3 or more to make a face"); return; }
            if (selection.Count == 2)
            {
                if (MeshGeometry.HasEdge(faces, selection[0], selection[1])) { Message("that edge already exists"); return; }
                faces.Add(new List<int>(selection));
                Commit();
                return;
            }
            List<int> f = MeshGeometry.OrderFace(verts, selection);
            if (IsFace(f)) { Message("that face already exists"); return; }
            List<Vector3> p = new List<Vector3>();
            for (int i = 0; i < f.Count; i++) p.Add(verts[f[i]]);
            if (MeshGeometry.FaceArea(p) < 1e-8f) { Message("those vertices are in a line"); return; }
            MeshGeometry.AddFace(faces, f);
            Commit();
        }

        void Extrude()
        {
            if (selection.Count == 0) { Message("select vertices or edges to extrude"); return; }
            if (verts.Count + selection.Count > maxVerts) { Message("vertex limit (" + maxVerts + ") reached"); return; }
            List<int> fresh = MeshGeometry.Extrude(verts, faces, new List<int>(selection));
            selection.Clear();
            selection.AddRange(fresh);
            TargetToSelection();
            Commit();
            Message("extruded " + fresh.Count + " vertices; drag an arrow to pull them out");
        }

        void MergeSelected()
        {
            if (selection.Count < 2) { Message("select 2 or more vertices to merge"); return; }
            int k = MeshGeometry.Merge(verts, faces, new List<int>(selection));
            selection.Clear();
            if (k >= 0) selection.Add(k);
            TargetToSelection();
            Commit();
        }

        // Goes over the whole mesh, whatever is selected.
        void MergeSamePlace()
        {
            int n = MeshGeometry.MergeSamePlace(verts, faces);
            if (n == 0) { Message("no vertices are in the same place"); return; }
            selection.Clear();
            TargetToSelection();
            Commit();
            Message(n == 1 ? "merged 1 vertex into another" : "merged " + n + " vertices into others");
        }

        // The Delete key: whatever clicks select goes.
        void DeletePicked()
        {
            if (VertexMode.Kind == SelectKind.Face) DeleteFaces();
            else if (VertexMode.Kind == SelectKind.Edge) DeleteEdges();
            else DeleteSelected();
        }

        // The selected items of a kind, whichever kind clicks select.
        List<int[]> SelectedItems(SelectKind kind)
        {
            return kind == VertexMode.Kind ? picked.Selected(kind, faces, selection) : PickedItems.Within(kind, faces, selection);
        }

        void DeleteSelected()
        {
            if (selection.Count == 0) return;
            if (selection.Count >= verts.Count) { Message("can't delete every vertex"); return; }
            MeshGeometry.DeleteVerts(verts, faces, new HashSet<int>(selection));
            Deleted();
        }

        // A face leaves its vertices and edges.
        void DeleteFaces()
        {
            HashSet<string> keys = new HashSet<string>(SelectedItems(SelectKind.Face).ConvertAll(f => PickedItems.FaceKey(f)));
            int n = MeshGeometry.DeleteFaces(faces, f => keys.Contains(PickedItems.FaceKey(f)));
            if (n == 0) { Message("select a face to delete it"); return; }
            Deleted();
            Message(n == 1 ? "deleted face" : "deleted " + n + " faces");
        }

        // An edge takes the faces on it, but leaves its vertices.
        void DeleteEdges()
        {
            HashSet<long> keys = PickedItems.EdgeKeys(SelectedItems(SelectKind.Edge));
            int n = MeshGeometry.DeleteEdges(faces, (a, b) => keys.Contains(PickedItems.EdgeKey(a, b)));
            if (n == 0) { Message("select a line to delete it"); return; }
            Deleted();
            Message(n == 1 ? "deleted line" : "deleted " + n + " lines");
        }

        void Deleted()
        {
            selection.Clear();
            TargetToSelection();
            Commit();
        }

        Vector3 SelectionCentroid()
        {
            if (selection.Count == 0) return verts.Count > 0 ? verts[verts.Count - 1] : Vector3.zero;
            Vector3 c = Vector3.zero;
            for (int i = 0; i < selection.Count; i++) c = c + verts[selection[i]];
            return c * (1f / selection.Count);
        }

        void SelectionChanged()
        {
            Vector3 c = SelectionCentroid();
            selX = cSelX = c.x; selY = cSelY = c.y; selZ = cSelZ = c.z;
            meshInfo = verts.Count + " vertices, " + faces.FindAll(f => f.Count > 2).Count + " faces, " + selection.Count + " selected";
            UpdateFieldVisibility();
        }

        void UpdateFieldVisibility()
        {
            bool e = editMesh;
            bool sel = e && selection.Count > 0;
            Fields["hitboxCount"].guiActiveEditor = hitboxMode == "Simple";
            Fields["meshInfo"].guiActiveEditor = e;
            Fields["selX"].guiActiveEditor = sel;
            Fields["selY"].guiActiveEditor = sel;
            Fields["selZ"].guiActiveEditor = sel;
            Events["EvMergeSame"].guiActiveEditor = e;
        }

        // Typed / slid X, Y, Z values move the whole selection by the difference.
        void ApplySelectionFields()
        {
            Vector3 d = new Vector3(selX - cSelX, selY - cSelY, selZ - cSelZ);
            if (d.magnitude < 1e-7f || selection.Count == 0) { selX = cSelX; selY = cSelY; selZ = cSelZ; return; }
            for (int i = 0; i < selection.Count; i++) verts[selection[i]] = ClampVert(verts[selection[i]] + d);
            Commit();
        }


        // TexturesUnlimited (TURD paints, recolour GUI) paints the hidden panel model's renderer; keep the
        // generated mesh on that same material in every scene, so variant switches and live recolours show.
        void LateUpdate()
        {
            radarMat.Sync(meshRenderer, materialSource, hp, false);
        }

        // =====================================================================
        void Update()
        {
            if (!HighLogic.LoadedSceneIsEditor) return;
            if (meshVerts != builtVerts || meshFaces != builtFaces) { LoadShape(); Rebuild(); SelectionChanged(); }
            if (mergeAngles != builtMerge) Rebuild();
            if (HitboxLimit != builtHitboxes) { ApplyPhysics(); Rebuild(); UpdateFieldVisibility(); MonoUtilities.RefreshPartContextWindow(part); }

            // New symmetry copies start as plain clones: the part being placed sends them its (mirrored) shape.
            if (part.symmetryCounterparts.Count != lastSymCount)
            {
                lastSymCount = part.symmetryCounterparts.Count;
                if (EditorLogic.SelectedPart == part) mirrorShift = Vector3.zero; // being placed again, so KSP makes exact mirror images
                if (lastSymCount > 0 && EditorLogic.SelectedPart == part) PushToCounterparts();
            }

            if (editMesh != lastEditMesh) { VertexMode.Toggled(this); lastEditMesh = editMesh; MonoUtilities.RefreshPartContextWindow(part); }
            bool wasVisible = Fields["meshInfo"].guiActiveEditor;
            if (wasVisible != editMesh) { if (!editMesh) selection.Clear(); SelectionChanged(); MonoUtilities.RefreshPartContextWindow(part); }

            if (dragAxis < 0 && (selX != cSelX || selY != cSelY || selZ != cSelZ)) ApplySelectionFields();

            UpdateEditor();
        }

        void UpdateEditor()
        {
            bool active = editMesh && VertexMode.CanEdit && !EditorHandles.Hidden && EditorLogic.fetch != null && EditorLogic.SelectedPart == null;
            Camera cam = active ? (EditorLogic.fetch.editorCamera != null ? EditorLogic.fetch.editorCamera : Camera.main) : null;
            if (!active || cam == null)
            {
                if (ReferenceEquals(EditorHandles.GizmoOwner, this)) { EditorHandles.GizmoOwner = null; EditorHandles.OwnerAxisHovered = false; }
                if (dragAxis >= 0) EndDrag(false);
                ShowEditorObjects(false);
                SetLock(false);
                bool wire = VertexMode.Wireframe;
                if (wire)
                {
                    EnsureEditorObjects();
                    if (!wireWhole) BuildWire();
                    wireObject.SetActive(true);
                }
                HidePlate(wire);
                return;
            }
            EnsureEditorObjects();
            Transform model = ModelRoot();
            Vector3 mouse = Input.mousePosition;
            Vector2 m2 = new Vector2(mouse.x, mouse.y);
            bool overUI = EditorHandles.OverUI;

            // ---- place handles ----
            EnsureHandleCount(vHandles, verts.Count);
            EnsureHandleCount(eHandles, edges.Count);
            UpdateHidden(cam, model);
            HidePlate(VertexMode.Wireframe);
            HashSet<int> sel = new HashSet<int>(selection);
            // the sides of selected faces show too
            HashSet<long> selEdges = VertexMode.Kind == SelectKind.Vertex ? new HashSet<long>() : PickedItems.EdgeKeys(SelectedItems(VertexMode.Kind));
            float bestV = pickPixels, bestE = pickPixels;
            int hv = -1, he = -1;
            bool fewV = verts.Count <= ManyHandles, fewE = edges.Count <= ManyHandles;
            for (int i = 0; i < verts.Count; i++)
            {
                // only what clicks select can be picked, but selected vertices always show
                bool pick = VertexMode.Kind == SelectKind.Vertex;
                if (vertHidden[i] || !(pick || sel.Contains(i))) { HideHandle(vHandles[i]); continue; }
                Vector3 w = model.TransformPoint(verts[i]);
                Vector3 sp = cam.WorldToScreenPoint(w);
                float d = sp.z > 0 ? (new Vector2(sp.x, sp.y) - m2).magnitude : float.MaxValue;
                if (fewV || d < HandlePixels || sel.Contains(i)) PlaceHandle(vHandles, i, matVert, w, cam, 0.010f); else HideHandle(vHandles[i]);
                if (pick && d < bestV) { bestV = d; hv = i; }
            }
            for (int i = 0; i < edges.Count; i++)
            {
                bool pick = VertexMode.Kind == SelectKind.Edge;
                if (edgeHidden[i] || !(pick || selEdges.Contains(PickedItems.EdgeKey(edges[i][0], edges[i][1])))) { HideHandle(eHandles[i]); continue; }
                Vector3 w = model.TransformPoint((verts[edges[i][0]] + verts[edges[i][1]]) * 0.5f);
                Vector3 sp = cam.WorldToScreenPoint(w);
                float d = sp.z > 0 ? (new Vector2(sp.x, sp.y) - m2).magnitude : float.MaxValue;
                if (fewE || d < HandlePixels || selEdges.Contains(PickedItems.EdgeKey(edges[i][0], edges[i][1]))) PlaceHandle(eHandles, i, matEdge, w, cam, 0.007f); else HideHandle(eHandles[i]);
                if (pick && d < bestE) { bestE = d; he = i; }
            }

            // ---- gizmo ----
            if (dragAxis < 0) SetTarget(selection); // the arrows sit on the selection only
            bool hasSel = target.Count > 0;
            bool owner = ReferenceEquals(EditorHandles.GizmoOwner, this);
            int ha = -1;
            if (hasSel && owner)
            {
                if (gizmo == null) gizmo = new MoveGizmo(cam);
                gizmo.Show(model.TransformPoint(Centroid(verts)), VertexMode.ArrowRotation(model), cam, null);
                ha = gizmo.Pick(m2, cam, pickPixels);
            }
            else if (gizmo != null) gizmo.Hide();

            // ---- input ----
            if (dragAxis >= 0)
            {
                SetLock(true);
                if (owner) EditorHandles.OwnerAxisHovered = true; // nobody takes the arrows mid-drag
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape)) EndDrag(true);
                else if (Input.GetMouseButton(0)) { if (dragAxis == FreeAxis) FreeDragStep(cam, model); else DragStep(cam, model); }
                else EndDrag(false);
            }
            else
            {
                hoverAxis = overUI ? -1 : ha;
                if (owner) EditorHandles.OwnerAxisHovered = hoverAxis >= 0;
                bool blockedByOwner = !owner && EditorHandles.GizmoOwner != null && EditorHandles.OwnerAxisHovered; // don't steal while the user is on the other part's arrows
                hoverVert = overUI || hoverAxis >= 0 || blockedByOwner ? -1 : hv;
                hoverEdge = overUI || hoverAxis >= 0 || blockedByOwner || (hoverVert >= 0 && bestV <= bestE) ? -1 : he;
                if (hoverEdge >= 0) hoverVert = -1;
                bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

                // Hovering only brightens a handle: it never changes the selection or moves the arrows.
                SetLock(hoverAxis >= 0 || hoverVert >= 0 || hoverEdge >= 0);

                if (!overUI && Input.GetMouseButtonDown(0) && !add && hoverAxis < 0 && hoverVert < 0 && hoverEdge < 0
                    && selection.Count > 0)
                {
                    // clicking anywhere that isn't a handle, an arrow or the UI deselects
                    selection.Clear();
                    target.Clear();
                    SelectionChanged();
                }
                else if (!overUI && Input.GetMouseButtonDown(0))
                {
                    if (hoverAxis == FreeAxis) StartFreeDrag(cam, model);
                    else if (hoverAxis >= 0) StartDrag(hoverAxis, cam, model);
                    else if (hoverVert >= 0 || hoverEdge >= 0)
                    {
                        int[] ids = hoverVert >= 0 ? new[] { hoverVert } : edges[hoverEdge];
                        EditorHandles.GizmoOwner = this;
                        if (add) { ClickSelect(ids, true); SetTarget(selection); } // Shift-press: add/remove, no drag
                        else
                        {
                            // press selects it (or keeps the selection it's part of) and drags straight away
                            if (!AllSelected(ids)) ClickSelect(ids, false);
                            SetTarget(selection);
                            pendingClick = ids;
                            StartFreeDrag(cam, model);
                        }
                    }
                }
                if (!overUI && !TypingInField()) HandleKeys(cam, model);
            }

            // ---- colours ----
            // A key action or click above may have just added/removed vertices or edges this frame:
            // only touch handles that exist, and forget a hover that no longer points at anything.
            if (hoverVert >= verts.Count) hoverVert = -1;
            if (hoverEdge >= edges.Count) hoverEdge = -1;
            sel = new HashSet<int>(selection);
            if (VertexMode.Kind != SelectKind.Vertex) selEdges = PickedItems.EdgeKeys(SelectedItems(VertexMode.Kind));
            int nv = Mathf.Min(verts.Count, vHandles.Count), ne = Mathf.Min(edges.Count, eHandles.Count);
            for (int i = 0; i < nv; i++) SetMat(vHandles[i], sel.Contains(i) ? matSel : i == hoverVert ? matVertHover : matVert);
            for (int i = 0; i < ne; i++)
            {
                bool es = selEdges.Contains(PickedItems.EdgeKey(edges[i][0], edges[i][1]));
                SetMat(eHandles[i], es ? matSel : i == hoverEdge ? matEdgeHover : matEdge);
            }
            int hotAxis = dragAxis >= 0 ? dragAxis : hoverAxis;
            if (gizmo != null) gizmo.Colour(hotAxis, dragAxis >= 0);
            if (dragAxis >= 0 || hoverAxis >= 0 || hoverVert >= 0 || hoverEdge >= 0) VertexMode.HandleHovered();
            wireObject.SetActive(true);
        }

        static bool TypingInField()
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null) return false;
            return EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null
                || EventSystem.current.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null;
        }

        void HandleKeys(Camera cam, Transform model)
        {
            if (Input.GetKeyDown(KeyCode.N)) AddVertexAtCursor(cam, model);
            else if (Input.GetKeyDown(KeyCode.F) && WantsFaceKey) MakeFace(); // otherwise F is the absolute / local key
            else if (Input.GetKeyDown(KeyCode.E)) Extrude();
            else if (Input.GetKeyDown(KeyCode.M)) MergeSelected();
            else if (Input.GetKeyDown(KeyCode.Delete)) DeletePicked();
        }

        void SetTarget(IList<int> ids)
        {
            bool same = ids.Count == target.Count;
            for (int i = 0; same && i < ids.Count; i++) if (target[i] != ids[i]) same = false;
            if (same) return;
            target.Clear();
            for (int i = 0; i < ids.Count; i++) target.Add(ids[i]);
        }

        // After an action that sets the selection (add, extrude, merge, delete, select all/none), the arrows follow it.
        void TargetToSelection() { SetTarget(selection); }

        bool AllSelected(int[] ids)
        {
            for (int i = 0; i < ids.Length; i++) if (!selection.Contains(ids[i])) return false;
            return true;
        }

        void ClickSelect(int[] ids, bool add)
        {
            picked.Click(ids, add, VertexMode.Kind, faces, selection);
            SelectionChanged();
        }

        // Clicks select something else now: keep what's selected of it.
        public void SelectKindChanged()
        {
            picked.Set(PickedItems.Within(VertexMode.Kind, faces, selection), selection);
            SelectionChanged();
        }

        // N: a new vertex on whatever surface is under the cursor (snapping to nearby vertices),
        // or, with nothing under it, on the plane through the selection facing the camera.
        void AddVertexAtCursor(Camera cam, Transform model)
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            Vector3 world;
            RaycastHit hit;
            CollectSnapTargets(true);
            Vector3 snapped;
            if (VertexMode.SnapOn && TryScreenSnap(cam, out snapped)) world = snapped;
            else if (Physics.Raycast(ray, out hit, 5000f, 1, QueryTriggerInteraction.Ignore)) world = hit.point;
            else
            {
                Vector3 c = model.TransformPoint(SelectionCentroid());
                Vector3 n = -cam.transform.forward;
                float denom = Vector3.Dot(ray.direction, n);
                if (Mathf.Abs(denom) < 1e-5f) return;
                float t = Vector3.Dot(c - ray.origin, n) / denom;
                world = ray.origin + ray.direction * t;
            }
            AddVertexAt(model.InverseTransformPoint(world));
        }

        bool TryScreenSnap(Camera cam, out Vector3 world)
        {
            world = Vector3.zero;
            Vector2 m = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            float best = vertexSnapPixels;
            bool found = false;
            for (int i = 0; i < snapTargets.Count; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(snapTargets[i]);
                if (sp.z <= 0) continue;
                float d = (new Vector2(sp.x, sp.y) - m).magnitude;
                if (d < best) { best = d; world = snapTargets[i]; found = true; }
            }
            return found;
        }

        // ---------- axis dragging ----------
        void StartDrag(int axis, Camera cam, Transform model)
        {
            bool ok;
            Ray r = cam.ScreenPointToRay(Input.mousePosition);
            Vector3 c = model.TransformPoint(Centroid(verts));
            Vector3 dir = VertexMode.ArrowDirection(model, axis);
            float s = MeshGeometry.ClosestOnAxis(c, dir, r.origin, r.direction, out ok);
            if (!ok) return;
            dragAxis = axis;
            dragDir = dir;
            dragMoved = true;
            dragStartVerts = new List<Vector3>(verts);
            dragLastS = s;
            dragAccum = 0;
            CollectSnapTargets(false);
        }

        void DragStep(Camera cam, Transform model)
        {
            bool ok;
            Ray r = cam.ScreenPointToRay(Input.mousePosition);
            Vector3 c0 = model.TransformPoint(Centroid(dragStartVerts));
            float s = MeshGeometry.ClosestOnAxis(c0, dragDir, r.origin, r.direction, out ok);
            if (!ok) return;
            bool fine = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);      // Alt = 1/10 speed
            dragAccum += (s - dragLastS) * (fine ? 0.1f : 1f);
            dragLastS = s;

            float move = dragAccum; // metres along the arrow
            bool noSnap = !VertexMode.SnapOn || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); // angle snap off, or Shift = no snapping at all
            bool grid = !noSnap && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            if (grid && gridSnap > 0) move = ModuleBDProcArmorPanel.Snap(move, gridSnap);

            // vertex snap: slide along the axis to the point closest to a nearby vertex
            HideSnap();
            if (!noSnap && snapTargets.Count > 0)
            {
                Vector2 m = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
                float best = vertexSnapPixels;
                for (int i = 0; i < snapTargets.Count; i++)
                {
                    Vector3 sp = cam.WorldToScreenPoint(snapTargets[i]);
                    if (sp.z <= 0) continue;
                    float d = (new Vector2(sp.x, sp.y) - m).magnitude;
                    if (d >= best) continue;
                    // which selected vertex lands nearest that target along the axis?
                    float bestOff = float.MaxValue;
                    for (int k = 0; k < target.Count; k++)
                    {
                        Vector3 toTarget = snapTargets[i] - model.TransformPoint(dragStartVerts[target[k]]);
                        float along = Vector3.Dot(toTarget, dragDir);
                        float off = (toTarget - dragDir * along).magnitude;
                        if (off < bestOff) { bestOff = off; move = along; }
                    }
                    best = d;
                    ShowSnap(snapTargets[i], cam);
                }
            }

            for (int i = 0; i < verts.Count; i++) verts[i] = dragStartVerts[i];
            Vector3 localMove = model.InverseTransformVector(dragDir * move);
            for (int k = 0; k < target.Count; k++) verts[target[k]] = ClampVert(dragStartVerts[target[k]] + localMove);
            Commit(false);
        }

        // ---------- free movement (centre handle) ----------
        // Moves the selection across the plane through it that faces the camera.
        // Alt = 1/10 speed. With angle snap on: Ctrl = grid, and near another vertex the closest selected vertex lands on it exactly (Shift: no snapping).
        void StartFreeDrag(Camera cam, Transform model)
        {
            freePlanePoint = model.TransformPoint(Centroid(verts));
            freePlaneNormal = cam.transform.forward;
            Vector3 hit;
            if (!RayOnPlane(cam.ScreenPointToRay(Input.mousePosition), freePlanePoint, freePlaneNormal, out hit)) return;
            dragAxis = FreeAxis;
            dragMoved = false;
            dragDownPos = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            dragStartVerts = new List<Vector3>(verts);
            freeLastHit = hit;
            freeAccum = Vector3.zero;
            CollectSnapTargets(false);
        }

        void FreeDragStep(Camera cam, Transform model)
        {
            Vector3 hit;
            if (!RayOnPlane(cam.ScreenPointToRay(Input.mousePosition), freePlanePoint, freePlaneNormal, out hit)) return;
            if (!dragMoved)
            {
                // a press that hasn't moved 4 px yet is just a click: nothing moves
                if ((new Vector2(Input.mousePosition.x, Input.mousePosition.y) - dragDownPos).magnitude < 4f) { freeLastHit = hit; return; }
                dragMoved = true;
            }
            bool fine = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);      // Alt = 1/10 speed
            freeAccum = freeAccum + (hit - freeLastHit) * (fine ? 0.1f : 1f);
            freeLastHit = hit;
            bool noSnap = !VertexMode.SnapOn || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); // angle snap off, or Shift = no snapping at all
            bool grid = !noSnap && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            // the grid runs along the arrows
            Vector3 local = VertexMode.Absolute ? model.InverseTransformVector(grid ? SnapToGrid(freeAccum) : freeAccum)
                : grid ? SnapToGrid(model.InverseTransformVector(freeAccum)) : model.InverseTransformVector(freeAccum);

            HideSnap();
            if (!noSnap && snapTargets.Count > 0)
            {
                Vector2 m = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
                float best = vertexSnapPixels;
                int bt = -1;
                for (int i = 0; i < snapTargets.Count; i++)
                {
                    Vector3 sp = cam.WorldToScreenPoint(snapTargets[i]);
                    if (sp.z <= 0) continue;
                    float d = (new Vector2(sp.x, sp.y) - m).magnitude;
                    if (d < best) { best = d; bt = i; }
                }
                if (bt >= 0)
                {
                    Vector3 tl = model.InverseTransformPoint(snapTargets[bt]);
                    local = MeshGeometry.FreeSnapDelta(dragStartVerts, target, local, tl);
                    ShowSnap(snapTargets[bt], cam);
                }
            }

            for (int i = 0; i < verts.Count; i++) verts[i] = dragStartVerts[i];
            for (int k = 0; k < target.Count; k++) verts[target[k]] = ClampVert(dragStartVerts[target[k]] + local);
            Commit(false);
        }

        Vector3 SnapToGrid(Vector3 v)
        {
            return new Vector3(ModuleBDProcArmorPanel.Snap(v.x, gridSnap), ModuleBDProcArmorPanel.Snap(v.y, gridSnap), ModuleBDProcArmorPanel.Snap(v.z, gridSnap));
        }

        static bool RayOnPlane(Ray r, Vector3 p, Vector3 n, out Vector3 hit)
        {
            hit = Vector3.zero;
            float denom = Vector3.Dot(r.direction, n);
            if (Mathf.Abs(denom) < 1e-6f) return false;
            float t = Vector3.Dot(p - r.origin, n) / denom;
            if (t < 0) return false;
            hit = r.origin + r.direction * t;
            return true;
        }

        void EndDrag(bool cancel)
        {
            if (dragAxis == FreeAxis && !dragMoved && !cancel)
            {
                dragAxis = -1; dragStartVerts = null; snapTargets.Clear(); HideSnap();
                if (pendingClick != null) { ClickSelect(pendingClick, false); SetTarget(selection); } // a click selects
                pendingClick = null;
                return;
            }
            pendingClick = null;
            if (cancel && dragStartVerts != null) { verts = new List<Vector3>(dragStartVerts); }
            dragAxis = -1;
            dragStartVerts = null;
            snapTargets.Clear();
            HideSnap();
            Commit(true);
        }

        // Centroid of the selected vertices within the given vertex list (the drag's starting positions).
        Vector3 Centroid(List<Vector3> all)
        {
            if (target.Count == 0) return Vector3.zero;
            Vector3 c = Vector3.zero;
            for (int i = 0; i < target.Count; i++) c = c + all[target[i]];
            return c * (1f / target.Count);
        }

        // Other panels' vertices (and, for placing, this mesh's own unselected ones) as world points.
        void CollectSnapTargets(bool includeSelected)
        {
            snapTargets.Clear();
            Transform model = ModelRoot();
            HashSet<int> moving = new HashSet<int>(target);
            for (int i = 0; i < verts.Count; i++) if (includeSelected || !moving.Contains(i)) snapTargets.Add(model.TransformPoint(verts[i]));
            if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null) return;
            List<Part> parts = EditorLogic.fetch.ship.parts;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p == null || p == part || part.symmetryCounterparts.Contains(p)) continue;
                ModuleBDMeshArmor ma = p.FindModuleImplementing<ModuleBDMeshArmor>();
                if (ma != null) { snapTargets.AddRange(ma.WorldVerts()); continue; }
                ModuleBDProcArmorPanel pp = p.FindModuleImplementing<ModuleBDProcArmorPanel>();
                if (pp != null) { snapTargets.AddRange(pp.WorldCorners()); continue; }
                BDArmory.Armor.BDAdjustableArmor bd = p.FindModuleImplementing<BDArmory.Armor.BDAdjustableArmor>();
                if (bd != null && !bd.isTriangularPanel)
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            snapTargets.Add(p.transform.TransformPoint(new Vector3(sx * bd.Width * 0.5f, 0, sz * bd.Length * 0.5f)));
            }
        }

        public List<Vector3> WorldVerts()
        {
            List<Vector3> w = new List<Vector3>();
            Transform model = ModelRoot();
            for (int i = 0; i < verts.Count; i++) w.Add(model.TransformPoint(verts[i]));
            return w;
        }

        // =====================================================================
        // Mesh, wireframe and colliders
        // dragging: the hitboxes wait until the drag ends, as a detailed mesh can have thousands.
        void Rebuild(bool dragging = false)
        {
            EnsureMeshObject();
            float t = Mathf.Max(CurrentArmor() / 1000f, 0.0005f);
            MeshData md = new MeshData();
            List<Vector3[]> tris = new List<Vector3[]>();
            float area = MeshGeometry.BuildShell(verts, faces, t, uvScale, md, dragging ? null : tris, HitboxLimit, mergeAngles);

            shell = md;
            Mesh old = meshFilter.sharedMesh;
            meshFilter.sharedMesh = md.ToMesh(MeshObjectName);
            if (old != null && old.name == MeshObjectName) Destroy(old);
            if (!dragging) BuildColliders(tris, t);
            RebuildEdgeList();
            BuildWire();

            panelArea = area;
            builtVerts = meshVerts; builtFaces = meshFaces; builtThick = CurrentArmor(); builtHitboxes = HitboxLimit; builtMerge = mergeAngles;
            if (hp != null)
            {
                hp.armorVolume = Mathf.Max(area, 0.0001f);
                hp.maxSupportedArmor = Mathf.Min(Mathf.Max(Mathf.Sqrt(area), 0.01f) * 1000f, 1500f);
                if (hp.Armor > hp.maxSupportedArmor) hp.Armor = hp.maxSupportedArmor;
                hp.ArmorSetup(null, null);
            }
            if (isActiveAndEnabled && !dragging) StartCoroutine(UpdateDrag()); // not every frame of a drag
        }

        void BuildColliders(List<Vector3[]> tris, float t)
        {
            Transform model = ModelRoot();
            while (colliders.Count < tris.Count)
            {
                GameObject go = new GameObject(MeshObjectName + "_col" + colliders.Count);
                go.transform.SetParent(model, false);
                go.layer = meshObject.layer;
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
                colliders.Add(mc);
            }
            for (int i = 0; i < colliders.Count; i++)
            {
                MeshCollider mc = colliders[i];
                Mesh old = mc.sharedMesh;
                mc.sharedMesh = null;
                if (old != null) Destroy(old);
                if (i < tris.Count && (HitboxLimit != Hitboxes.Exact || MeshGeometry.HullHasVolume(tris[i]))) // the others are checked when made
                {
                    mc.sharedMesh = MeshGeometry.HullMesh(tris[i]).ToMesh(MeshObjectName); // Unity makes the convex hull
                    mc.enabled = true;
                }
                else mc.enabled = false; // collapsed (corners on top of each other or in a line): nothing to hit
            }
            // drop spare collider objects so KSP never pairs them up
            while (colliders.Count > tris.Count)
            {
                MeshCollider mc = colliders[colliders.Count - 1];
                colliders.RemoveAt(colliders.Count - 1);
                if (mc != null) { mc.enabled = false; Destroy(mc.gameObject); }
            }
            Collider first = null;
            for (int i = 0; i < colliders.Count && first == null; i++) if (colliders[i].enabled) first = colliders[i];
            if (first != null) part.collider = first;
        }

        void RebuildEdgeList()
        {
            edges.Clear();
            HashSet<long> seen = new HashSet<long>(PickedItems.ByEdge);
            for (int f = 0; f < faces.Count; f++)
                for (int j = 0; j < faces[f].Count; j++)
                {
                    int a = faces[f][j], b = faces[f][(j + 1) % faces[f].Count];
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (seen.Add(key)) edges.Add(new[] { a, b });
                }
        }

        void BuildWire()
        {
            if (wireObject == null) return;
            List<Vector3> v = new List<Vector3>(verts);
            List<int> idx = new List<int>();
            wireWhole = VertexMode.Wireframe;
            if (wireWhole || shell == null || shell.same == null)
                for (int i = 0; i < edges.Count; i++) { idx.Add(edges[i][0]); idx.Add(edges[i][1]); }
            else
            {
                // only the parts of each edge that aren't behind a face
                PrepareOcclusion();
                Transform model = ModelRoot();
                VertexMode.StartCovers(this, model.TransformPoint(occlusionEye));
                v.Clear();
                int pieces = Mathf.Clamp(600 / Mathf.Max(edges.Count, 1), 1, 16);
                for (int i = 0; i < edges.Count; i++)
                {
                    int ia = edges[i][0], ib = edges[i][1];
                    Vector3 a = verts[ia], step = (verts[ib] - a) / pieces;
                    for (int k = 0; k < pieces; k++)
                    {
                        Vector3 mid = a + step * (k + 0.5f);
                        if (occlusion.Hidden(mid, ia, ib) || VertexMode.Covered(model.TransformPoint(mid))) continue;
                        idx.Add(v.Count); idx.Add(v.Count + 1);
                        v.Add(a + step * k); v.Add(a + step * (k + 1));
                    }
                }
            }
            Mesh old = wireFilter.sharedMesh;
            Mesh m = new Mesh();
            m.name = HandleName + "_wire";
            m.indexFormat = MeshData.Indices(v.Count);
            m.SetVertices(v);
            m.SetIndices(idx.ToArray(), MeshTopology.Lines, 0);
            m.RecalculateBounds();
            wireFilter.sharedMesh = m;
            if (old != null) Destroy(old);
        }

        void PrepareOcclusion()
        {
            BuildOcclusion();
            occlusion.SetEye(occlusionEye);
        }

        void BuildOcclusion()
        {
            if (occlusionShell != shell) { occlusion = new Occlusion(verts, faces, shell); occlusionShell = shell; }
        }

        // Finds the handles that are behind the armour, whenever the view or the mesh has changed.
        void UpdateHidden(Camera cam, Transform model)
        {
            bool sized = vertHidden.Length == verts.Count && edgeHidden.Length == edges.Count;
            Vector3 eye = model.InverseTransformPoint(cam.transform.position);
            if (VertexMode.Wireframe || shell == null || shell.same == null)
            {
                if (!sized || !wireWhole) { vertHidden = new bool[verts.Count]; edgeHidden = new bool[edges.Count]; BuildWire(); }
                return;
            }
            bool changed = wireWhole || hiddenShell != shell || (eye - occlusionEye).magnitude > 1e-4f
                || Time.realtimeSinceStartup > hiddenTime + 0.25f; // another panel may have changed
            if (sized && (!changed || (!wireWhole && Time.realtimeSinceStartup < nextOcclusion))) return;
            float start = Time.realtimeSinceStartup;
            occlusionEye = eye;
            hiddenShell = shell;
            hiddenTime = start;
            BuildWire();
            vertHidden = new bool[verts.Count];
            edgeHidden = new bool[edges.Count];
            for (int i = 0; i < verts.Count; i++) vertHidden[i] = occlusion.Hidden(verts[i], i, i) || VertexMode.Covered(model.TransformPoint(verts[i]));
            for (int i = 0; i < edges.Count; i++)
            {
                Vector3 mid = (verts[edges[i][0]] + verts[edges[i][1]]) * 0.5f;
                edgeHidden[i] = occlusion.Hidden(mid, edges[i][0], edges[i][1]) || VertexMode.Covered(model.TransformPoint(mid));
            }
            float took = Time.realtimeSinceStartup - start;
            nextOcclusion = took > 0.002f ? start + took * 5 : 0; // big meshes: not every frame
        }

        // Takes the plate itself out of view, leaving the wireframe.
        void HidePlate(bool hide)
        {
            if (hide == plateHidden || meshRenderer == null) return;
            plateHidden = hide;
            meshRenderer.enabled = !hide;
        }

        void EnsureMeshObject()
        {
            Transform model = ModelRoot();
            if (meshObject == null)
            {
                Transform existing = model.Find(MeshObjectName);
                if (existing != null) meshObject = existing.gameObject;
            }
            Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i].gameObject.name.StartsWith(CloneCleanup.Prefix, StringComparison.Ordinal) || rends[i].gameObject.name.StartsWith("deleted_", StringComparison.Ordinal)) continue;
                if (materialSource == null) materialSource = rends[i];
                rends[i].enabled = false;
            }
            Collider[] cols = model.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (!cols[i].gameObject.name.StartsWith(CloneCleanup.Prefix, StringComparison.Ordinal) && cols[i].gameObject != part.surfaceAttachGO) cols[i].enabled = false;
            if (meshObject == null)
            {
                meshObject = new GameObject(MeshObjectName);
                meshObject.transform.SetParent(model, false);
                if (materialSource != null) meshObject.layer = materialSource.gameObject.layer;
            }
            if (meshFilter == null) { meshFilter = meshObject.GetComponent<MeshFilter>(); if (meshFilter == null) meshFilter = meshObject.AddComponent<MeshFilter>(); }
            if (meshRenderer == null) { meshRenderer = meshObject.GetComponent<MeshRenderer>(); if (meshRenderer == null) meshRenderer = meshObject.AddComponent<MeshRenderer>(); }
            radarMat.Sync(meshRenderer, materialSource, hp, true);
        }

        IEnumerator UpdateDrag()
        {
            yield return null;
            if (part == null || DragCubeSystem.Instance == null) yield break;
            ShowEditorObjects(false); // keep handles out of the drag cube, and the plate in it; UpdateEditor puts them back next frame
            HidePlate(false);
            DragCube cube = DragCubeSystem.Instance.RenderProceduralDragCube(part);
            part.DragCubes.ClearCubes();
            part.DragCubes.Cubes.Add(cube);
            part.DragCubes.ResetCubeWeights();
            part.DragCubes.ForceUpdate(true, true, false);
            part.DragCubes.SetDragWeights();
        }

        // =====================================================================
        // Editor visuals
        static Material MakeMat(Color c) { return OverlayMaterial.Make(c); } // drawn on top of everything

        void EnsureEditorObjects()
        {
            if (matVert == null)
            {
                matVert = MakeMat(new Color(1f, 0.85f, 0.1f));
                matEdge = MakeMat(new Color(0.2f, 0.9f, 1f));
                matVertHover = MakeMat(new Color(1f, 1f, 0.6f));   // hover: just brighter
                matEdgeHover = MakeMat(new Color(0.7f, 1f, 1f));
                matSel = MakeMat(new Color(1f, 0.2f, 0.1f));
                matWire = MakeMat(new Color(0.3f, 1f, 1f));
                matSnap = MakeMat(new Color(0.2f, 1f, 0.3f));
            }
            if (wireObject == null)
            {
                wireObject = new GameObject(HandleName + "_wireObj");
                wireObject.transform.SetParent(ModelRoot(), false);
                wireFilter = wireObject.AddComponent<MeshFilter>();
                wireRenderer = wireObject.AddComponent<MeshRenderer>();
                wireRenderer.sharedMaterial = matWire;
                BuildWire();
            }
        }

        // A mesh with more than this only shows the handles around the cursor, and the selected ones: each is an object of its own.
        const int ManyHandles = 1500;
        const float HandlePixels = 150f;

        // Handles are made when they're first shown; until then they're null.
        void EnsureHandleCount(List<GameObject> list, int count)
        {
            while (list.Count < count) list.Add(null);
            for (int i = count; i < list.Count; i++) HideHandle(list[i]); // PlaceHandle shows the others
        }

        static void HideHandle(GameObject h) { if (h != null && h.activeSelf) h.SetActive(false); }

        void PlaceHandle(List<GameObject> list, int i, Material mat, Vector3 world, Camera cam, float k)
        {
            GameObject h = list[i];
            if (h == null)
            {
                h = list[i] = GameObject.CreatePrimitive(PrimitiveType.Cube);
                h.name = HandleName;
                Collider c = h.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
                h.transform.SetParent(part.transform, true);
                SetMat(h, mat);
            }
            float size = Mathf.Clamp(Vector3.Distance(cam.transform.position, world) * k, 0.006f, 1f);
            h.transform.position = world;
            h.transform.rotation = ModelRoot().rotation;
            h.transform.localScale = new Vector3(size, size, size);
            h.SetActive(true);
        }

        static void SetMat(GameObject g, Material m)
        {
            if (g == null || !g.activeSelf) return;
            Renderer r = g.GetComponent<Renderer>();
            if (r != null && m != null && r.sharedMaterial != m) r.sharedMaterial = m;
        }

        void ShowSnap(Vector3 world, Camera cam)
        {
            if (snapMarker == null)
            {
                snapMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                snapMarker.name = HandleName + "_snap";
                Collider c = snapMarker.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
                snapMarker.transform.SetParent(part.transform, true);
                SetMat(snapMarker, matSnap);
            }
            float size = Mathf.Clamp(Vector3.Distance(cam.transform.position, world) * 0.016f, 0.01f, 2f);
            snapMarker.transform.position = world;
            snapMarker.transform.localScale = new Vector3(size, size, size);
            snapMarker.SetActive(true);
        }

        void HideSnap() { if (snapMarker != null) snapMarker.SetActive(false); }

        void ShowEditorObjects(bool on)
        {
            for (int i = 0; i < vHandles.Count; i++) if (vHandles[i] != null) vHandles[i].SetActive(on);
            for (int i = 0; i < eHandles.Count; i++) if (eHandles[i] != null) eHandles[i].SetActive(on);
            if (!on && gizmo != null) gizmo.Hide();
            if (wireObject != null) wireObject.SetActive(on);
            if (!on) HideSnap();
        }

        void DestroyEditorObjects()
        {
            for (int i = 0; i < vHandles.Count; i++) if (vHandles[i] != null) Destroy(vHandles[i]);
            for (int i = 0; i < eHandles.Count; i++) if (eHandles[i] != null) Destroy(eHandles[i]);
            if (gizmo != null) gizmo.Destroy();
            if (wireObject != null) Destroy(wireObject);
            if (snapMarker != null) Destroy(snapMarker);
        }

        void SetLock(bool on)
        {
            if (on == inputLocked) return;
            if (on) InputLockManager.SetControlLock(ControlTypes.EDITOR_PAD_PICK_PLACE | ControlTypes.EDITOR_PAD_PICK_COPY, LockId);
            else InputLockManager.RemoveControlLock(LockId);
            inputLocked = on;
        }

        public override string GetInfo()
        {
            return "Armour built from vertices and faces in the editor.\nClick it in the Vertex build mode. 1, 2 and 3 select vertices, edges or faces. N add vertex, F make face, E extrude, M merge, Del delete.\nDrag the axis arrows to move vertices and edges.";
        }
    }
}
