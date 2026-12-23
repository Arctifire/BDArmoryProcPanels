// "Vertex" construction mode: a button after Place / Move / Rotate / Root (and after Stapler's, when Stapler is installed).
// While it is on, clicking an armour panel shows its vertex handles, and clicks never pick up or place parts.
//
// The editor runs its modes on a state machine (EditorLogic.fsm). This adds one state to it. The state has every
// "go to another mode" event the idle state has, so stock and modded modes can be entered from it directly, but
// none of the pick / copy / place events.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using KSP.UI.Screens;
using KSP.UI.TooltipTypes;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        int VertexAt(Vector2 mouse, Camera cam, ref float pixels); // the vertex closest to the cursor, if closer than pixels
        void SelectVertex(int vertex, bool add);
        Bounds PlateBounds { get; }                      // in the world
        bool Covers(Vector3 eye, Vector3 point);         // whether this panel is in front of a point on another one
    }

    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class VertexMode : MonoBehaviour
    {
        public const ConstructionMode Mode = (ConstructionMode)22680471; // any number no other mod uses
        const float VertexPixels = 14f; // how close to a vertex a click has to be
        const float ClickPixels = 5f; // a press that moves further than this is a drag, not a click

        static VertexMode instance;
        static readonly List<IVertexEditable> panels = new List<IVertexEditable>();
        static readonly HashSet<uint> edited = new HashSet<uint>(); // by part id, so undo (which reloads every part) keeps them
        static int hoverFrame = -10;

        KerbalFSM fsm;
        FieldInfo modeField;
        KFSMState idle, state;
        KFSMEvent goToPlace, goToVertex;
        ScreenMessage modeMessage;
        KeyBinding key;
        KeyCode configuredKey = KeyCode.None, wireframeKey = KeyCode.T;
        Toggle button;
        int buttonSiblings = -1;
        bool pressOk, wasInMode;
        Vector2 pressPos;

        static EditorLogic Editor { get { return EditorLogic.fetch; } }

        // The editor is in vertex mode.
        public static bool InMode { get { return instance != null && instance.state != null && instance.fsm.CurrentState == instance.state; } }
        // ...and showing the craft, not action groups or crew.
        public static bool CanEdit { get { return InMode && Editor.editorScreen == EditorScreen.Parts; } }

        // Dragged vertices snap only while the editor's angle snap is on.
        public static bool SnapOn { get { return GameSettings.VAB_USE_ANGLE_SNAP; } }

        // Arrows along the world's axes (absolute) or the panel's own (local), like the move tool. Kept until KSP closes.
        public static bool Absolute { get; private set; }

        // In this mode, every armour panel is drawn as a wireframe. Kept until KSP closes, like Absolute.
        static bool wireframeOn;
        public static bool Wireframe { get { return wireframeOn && CanEdit; } }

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
            p.VertexEditing = InMode && edited.Contains(p.EditedPart.persistentId);
        }

        public static void Unregister(IVertexEditable p) { panels.Remove(p); }

        // The panel's own menu toggle changed. Turning it on also turns the mode on.
        public static void Toggled(IVertexEditable p)
        {
            if (p.VertexEditing && !Enter()) p.VertexEditing = false;
            if (p.VertexEditing) edited.Add(p.EditedPart.persistentId);
            else edited.Remove(p.EditedPart.persistentId);
        }

        // The cursor is on a handle or an arrow, or dragging one: a click there isn't a click on a panel.
        public static void HandleHovered() { hoverFrame = Time.frameCount; }

        // ---------- setup ----------
        void Awake()
        {
            instance = this;
            edited.Clear();
        }

        void OnDestroy()
        {
            GameEvents.onEditorConstructionModeChange.Remove(OnModeChanged);
            if (Editor != null && Editor.coordSpaceBtn != null) Editor.coordSpaceBtn.onClick.RemoveListener(OnCoordButton);
            if (instance == this) instance = null;
        }

        IEnumerator Start()
        {
            // Other mods add their modes in Start: wait, so their events are there to copy.
            yield return null;
            yield return null;
            try
            {
                ReadSettings();
                AddState();
                AddButton();
                Editor.coordSpaceBtn.onClick.AddListener(OnCoordButton); // the stock handler does nothing without a stock gizmo
                GameEvents.onEditorConstructionModeChange.Add(OnModeChanged);
            }
            catch (Exception e)
            {
                state = null;
                Debug.LogError("[BDProcArmorPanels] Could not add the vertex mode: " + e);
            }
        }

        void ReadSettings()
        {
            ConfigNode[] nodes = GameDatabase.Instance.GetConfigNodes("BDPP_SETTINGS");
            string k = nodes != null && nodes.Length > 0 ? nodes[0].GetValue("vertexModeKey") : null;
            if (!string.IsNullOrEmpty(k) && !k.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                try { configuredKey = (KeyCode)Enum.Parse(typeof(KeyCode), k.Trim(), true); }
                catch (ArgumentException) { Debug.LogWarning("[BDProcArmorPanels] Unknown vertexModeKey: " + k); }
            }
            SetKey(0);
            string t = nodes != null && nodes.Length > 0 ? nodes[0].GetValue("wireframeKey") : null;
            if (string.IsNullOrEmpty(t)) return;
            try { wireframeKey = (KeyCode)Enum.Parse(typeof(KeyCode), t.Trim(), true); }
            catch (ArgumentException) { Debug.LogWarning("[BDProcArmorPanels] Unknown wireframeKey: " + t); }
        }

        // Stock modes are keys 1-4 and mods carry on from 5, so by default ours is the number of its place in the row.
        void SetKey(int modesBefore)
        {
            KeyCode k = configuredKey != KeyCode.None ? configuredKey
                : modesBefore > 0 && modesBefore < 9 ? KeyCode.Alpha1 + modesBefore : KeyCode.None;
            key = new KeyBinding(k, ControlTypes.KEYBOARDINPUT);
        }

        static object Private(Type t, object o, string name)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            object v = f != null ? f.GetValue(o) : null;
            if (v == null) throw new MissingFieldException(t.Name, name);
            return v;
        }

        static T EditorPrivate<T>(string name) { return (T)Private(typeof(EditorLogic), Editor, name); }

        void AddState()
        {
            fsm = (KerbalFSM)Private(typeof(EditorLogicBase), Editor, "fsm");
            modeMessage = (ScreenMessage)Private(typeof(EditorLogicBase), Editor, "modeMsg");
            modeField = typeof(EditorLogic).GetField("constructionMode", BindingFlags.Instance | BindingFlags.NonPublic);
            if (modeField == null) throw new MissingFieldException("EditorLogic", "constructionMode");
            idle = EditorPrivate<KFSMState>("st_idle");
            goToPlace = EditorPrivate<KFSMEvent>("on_goToModePlace");
            KFSMCallback snapKey = InputUpdate("snapInputUpdate"), undoKeys = InputUpdate("UndoRedoInputUpdate"), searchKey = InputUpdate("partSearchUpdate");

            KFSMState s = new KFSMState("st_vertex");
            s.OnEnter = delegate { ScreenMessages.PostScreenMessage("Vertex mode: click an armour panel to edit it", modeMessage); };
            s.OnUpdate = delegate { snapKey(); undoKeys(); searchKey(); };
            s.OnLeave = delegate { if (Editor.coordSpaceBtn != null) Editor.coordSpaceBtn.gameObject.SetActive(false); };
            fsm.AddState(s);

            // Everything that can happen while no part is held, except clicks on parts (those are checked every update).
            AddTriggers(idle, s);
            AddTriggers(EditorPrivate<KFSMState>("st_root_unselected"), s);

            goToVertex = new KFSMEvent("on_goToModeVertex");
            goToVertex.updateMode = KFSMUpdateMode.MANUAL_TRIGGER;
            goToVertex.GoToStateOnEvent = s;
            fsm.AddEvent(goToVertex, idle);
            state = s;
        }

        static KFSMCallback InputUpdate(string method)
        {
            MethodInfo m = typeof(EditorLogic).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("EditorLogic", method);
            return (KFSMCallback)Delegate.CreateDelegate(typeof(KFSMCallback), Editor, m);
        }

        static void AddTriggers(KFSMState from, KFSMState to)
        {
            foreach (KFSMEvent e in from.StateEvents)
                if (e != null && e.updateMode == KFSMUpdateMode.MANUAL_TRIGGER && !to.StateEvents.Contains(e)) to.AddEvent(e);
        }

        // ---------- switching ----------
        // Puts the editor in vertex mode. False if it can't be right now (a part is held, or there's no craft).
        public static bool Enter()
        {
            VertexMode v = instance;
            if (v == null || v.state == null) return false;
            if (InMode) return true;
            bool holding = EditorLogic.SelectedPart != null && !Editor.ship.Contains(EditorLogic.SelectedPart);
            if (holding || EditorLogic.RootPart == null || InputLockManager.IsLocked(ControlTypes.EDITOR_GIZMO_TOOLS))
            {
                if (holding) ScreenMessages.PostScreenMessage("Put down the part you're holding first", 3f, ScreenMessageStyle.UPPER_CENTER);
                return false;
            }
            Editor.toolsUI.SetMode(Mode, false); // tells the editor and every other mode
            v.EnterState();
            if (InMode && v.button != null) v.button.isOn = true;
            return InMode;
        }

        void OnModeChanged(ConstructionMode mode) { if (mode == Mode) EnterState(); }

        void EnterState()
        {
            if (InMode) return;
            if (fsm.CurrentState != idle) fsm.RunEvent(goToPlace); // lets go of the part in the move / rotate / root tool
            if (fsm.CurrentState != idle) return;
            modeField.SetValue(Editor, Mode); // the editor treats modes it doesn't know as Place unless this is already set
            fsm.RunEvent(goToVertex);
        }

        void Update()
        {
            if (state == null) return;
            if (button != null && button.transform.parent.childCount != buttonSiblings) PlaceButton();
            if (key.GetKeyDown() && !Typing()) Enter();

            if (InMode) { wasInMode = true; UpdateCoordSpace(); UpdateWireframe(); }
            else OutOfMode();
            PickPanel();
        }

        void OutOfMode()
        {
            if (Editor.EditorConstructionMode == Mode)
            {
                if (fsm.CurrentState == idle && EditorLogic.SelectedPart == null) EnterState(); // loading a craft goes to idle
                return;
            }
            // Only once, on the way out: afterwards, a panel that's switched on has just been switched on in its menu,
            // and it turns the mode on in its own update, which may come after this one.
            if (!wasInMode) return;
            wasInMode = false;
            for (int i = 0; i < panels.Count; i++) panels[i].VertexEditing = false;
            edited.Clear();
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
            if (!InMode) return;
            Absolute = !Absolute;
            ShowCoordSpace();
            ScreenMessages.PostScreenMessage(Absolute ? "Vertex arrows: Absolute" : "Vertex arrows: Local", modeMessage);
        }

        static void ShowCoordSpace() { Editor.coordSpaceText.text = KSP.Localization.Localizer.Format(Absolute ? "#autoLOC_6001217" : "#autoLOC_6001218"); }

        static bool Typing()
        {
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return Editor.NameOrDescriptionFocused() || DeltaVApp.AnyTextFieldHasFocus()
                || (sel != null && (sel.GetComponent<TMP_InputField>() != null || sel.GetComponent<InputField>() != null));
        }

        void UpdateWireframe()
        {
            if (!CanEdit || !Input.GetKeyDown(wireframeKey) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Typing()) return;
            wireframeOn = !wireframeOn;
            ScreenMessages.PostScreenMessage(wireframeOn ? "Armour: wireframe" : "Armour: solid", modeMessage);
        }

        // ---------- choosing the panel ----------
        // A click on a panel edits that one instead; Shift-click adds it or takes it away.
        // On a mesh panel it also selects the face; there, Shift-click adds or takes away the face.
        void PickPanel()
        {
            Vector2 mouse = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                bool overUI = EditorHandles.CursorOverWindow || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
                pressOk = CanEdit && !overUI && Time.frameCount - hoverFrame > 1;
                pressPos = mouse;
            }
            if (!Input.GetMouseButtonUp(0) || !pressOk) return;
            pressOk = false;
            if (!CanEdit || (mouse - pressPos).magnitude > ClickPixels) return;

            bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            RaycastHit hit;
            Camera cam = Editor.editorCamera != null ? Editor.editorCamera : Camera.main;
            if (Wireframe)
            {
                // nothing is in the way of a vertex, so those come first, on any panel
                float pixels = VertexPixels;
                int vertex = -1;
                IVertexEditable on = null;
                for (int i = 0; i < panels.Count; i++)
                {
                    int v = panels[i].VertexAt(mouse, cam, ref pixels);
                    if (v >= 0) { vertex = v; on = panels[i]; }
                }
                if (on != null)
                {
                    EditClicked(on, true, add);
                    if (on.VertexEditing) on.SelectVertex(vertex, add);
                    return;
                }
            }
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            IVertexEditable clicked = null;
            float nearest = float.MaxValue;
            if (Physics.Raycast(ray, out hit, 5000f, 1 | 4 | 0x200000, QueryTriggerInteraction.Ignore))
            {
                Part p = hit.collider.GetComponentInParent<Part>();
                for (int i = 0; i < panels.Count && clicked == null; i++) if (panels[i].EditedPart == p) clicked = panels[i];
                nearest = hit.distance + 0.005f; // a face and its hitbox are in the same place, give or take rounding
            }
            // A mesh's hitboxes can be simpler than what's drawn, so go by what's drawn.
            int face = -1;
            for (int i = 0; i < panels.Count; i++)
            {
                float d;
                int f = panels[i].FaceAt(ray, out d);
                if (f >= 0 && (d < nearest || (face < 0 && panels[i] == clicked))) { nearest = d; face = f; clicked = panels[i]; }
            }
            if (clicked == null) return;

            EditClicked(clicked, !add || !clicked.VertexEditing || face >= 0, add);
            if (face >= 0 && clicked.VertexEditing) clicked.SelectFace(face, add);
        }

        static void EditClicked(IVertexEditable clicked, bool on, bool add)
        {
            if (!add) for (int i = 0; i < panels.Count; i++) if (panels[i] != clicked && panels[i].VertexEditing) SetEditing(panels[i], false);
            SetEditing(clicked, on);
        }

        static void SetEditing(IVertexEditable p, bool on) { p.VertexEditing = on; Toggled(p); }

        // ---------- the button ----------
        void AddButton()
        {
            Toggle root = Tool("rootButton");
            GameObject go = Instantiate(root.gameObject, root.transform.parent, false);
            go.name = "vertexButton";
            button = go.GetComponent<Toggle>();
            button.SetIsOnWithoutNotify(false);
            go.GetComponent<TooltipController_Text>().SetText("Tool: Vertex (armour panels)");
            SetIcon(go, "Background", "BDArmoryProcPanels/Icons/vertex_off");
            SetIcon(go, "Checkmark", "BDArmoryProcPanels/Icons/vertex_on");
            button.onValueChanged.AddListener(OnButton);
            PlaceButton();
        }

        static Toggle Tool(string name) { return (Toggle)Private(typeof(EditorToolsUI), Editor.toolsUI, name); }

        static void SetIcon(GameObject go, string child, string url)
        {
            Texture2D t = GameDatabase.Instance.GetTexture(url, false);
            Transform c = go.transform.Find(child);
            Image image = c != null ? c.GetComponent<Image>() : null;
            if (t == null || image == null) { Debug.LogWarning("[BDProcArmorPanels] No icon " + url); return; }
            image.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }

        // One step after the last tool in the row. Stapler only makes its button when the toolbar first shows,
        // so this runs again whenever a button is added.
        void PlaceButton()
        {
            Transform root = Tool("rootButton").transform, row = root.parent;
            buttonSiblings = row.childCount;
            float step = root.localPosition.x - Tool("rotateButton").transform.localPosition.x;
            List<Vector3> tools = new List<Vector3>();
            for (int i = 0; i < row.childCount; i++)
            {
                Transform t = row.GetChild(i);
                if (t != button.transform && t.GetComponent<Toggle>() != null) tools.Add(t.localPosition);
            }
            int before;
            button.transform.localPosition = AfterLast(tools, root.localPosition, step, out before);
            SetKey(before);
        }

        // The place one step after the last tool on the root tool's row, and how many tools come before it.
        public static Vector3 AfterLast(List<Vector3> tools, Vector3 root, float step, out int before)
        {
            float last = root.x;
            for (int i = 0; i < tools.Count; i++)
                if (Mathf.Abs(tools[i].y - root.y) < Mathf.Abs(step) * 0.5f && (tools[i].x - last) * step > 0) last = tools[i].x;
            before = 4 + Mathf.RoundToInt((last - root.x) / step);
            return new Vector3(last + step, root.y, root.z);
        }

        void OnButton(bool on)
        {
            if (!on || !button.interactable || InMode) return;
            if (!Enter()) Editor.toolsUI.SetMode(ConstructionMode.Place); // light the right button again
        }
    }
}
