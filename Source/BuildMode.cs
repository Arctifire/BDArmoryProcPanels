// A tool of this mod's own in the editor's row of build modes, after Place / Move / Rotate / Root and other mods' tools.
// While one is on, clicks never pick up or place parts.
//
// The editor runs its modes on a state machine (EditorLogic.fsm). Each of ours adds one state to it. The state has every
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
    public abstract class BuildMode : MonoBehaviour
    {
        const float ClickPixels = 15f; // a press that moves further than this is a drag, not a click
        static readonly List<BuildMode> modes = new List<BuildMode>(); // in the order of their buttons
        static Toggle previousTool; // the one to go back to, never one of ours
        static readonly List<Toggle> otherTools = new List<Toggle>();

        // ---------- what the mode is ----------
        protected abstract ConstructionMode Id { get; } // any number no other mod uses
        protected abstract int Order { get; }           // its place among ours
        protected abstract string ToolName { get; }     // "vertex": its state, button, icons and key setting
        protected abstract string Tooltip { get; }
        protected abstract string Hint { get; }         // shown when it's turned on
        protected virtual void OnTurnedOn() { }
        protected virtual void OnTurnedOff() { }
        protected virtual void OnLeft() { }             // once, on the way to a mode that isn't this one
        protected virtual void WhileOn() { }            // every update
        protected virtual bool ClickBlocked { get { return false; } }
        protected virtual void ReadSettings(ConfigNode settings) { }

        protected static EditorLogic Editor { get { return EditorLogic.fetch; } }
        protected ScreenMessage modeMessage;
        KerbalFSM fsm;
        FieldInfo modeField;
        KFSMState idle, state;
        KFSMEvent goToPlace, goToThis;
        KeyBinding key;
        KeyCode configuredKey = KeyCode.None;
        Toggle button;
        int buttonSiblings = -1;
        bool pressOk, wasOn;
        Vector2 pressPos;

        // The editor is in this mode.
        protected bool On { get { return state != null && fsm.CurrentState == state; } }
        // ...and showing the craft, not action groups or crew.
        protected bool OnCraft { get { return On && Editor.editorScreen == EditorScreen.Parts; } }

        // ---------- setup ----------
        protected virtual void Awake()
        {
            modes.Add(this);
            modes.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        protected virtual void OnDestroy()
        {
            modes.Remove(this);
            GameEvents.onEditorConstructionModeChange.Remove(OnModeChanged);
        }

        IEnumerator Start()
        {
            // Other mods add their modes in Start: wait, so their events are there to copy.
            yield return null;
            yield return null;
            try
            {
                ConfigNode[] nodes = GameDatabase.Instance.GetConfigNodes("BDPP_SETTINGS");
                ConfigNode settings = nodes != null && nodes.Length > 0 ? nodes[0] : new ConfigNode("BDPP_SETTINGS");
                configuredKey = ReadKey(settings, ToolName + "ModeKey", KeyCode.None);
                SetKey(0);
                ReadSettings(settings);
                AddState();
                AddButton();
                GameEvents.onEditorConstructionModeChange.Add(OnModeChanged);
            }
            catch (Exception e)
            {
                state = null;
                Debug.LogError("[BDProcArmorPanels] Could not add the " + ToolName + " mode: " + e);
            }
        }

        protected static KeyCode ReadKey(ConfigNode settings, string name, KeyCode auto)
        {
            string k = settings.GetValue(name);
            if (string.IsNullOrEmpty(k) || k.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase)) return auto;
            try { return (KeyCode)Enum.Parse(typeof(KeyCode), k.Trim(), true); }
            catch (ArgumentException) { Debug.LogWarning("[BDProcArmorPanels] Unknown " + name + ": " + k); }
            return auto;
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

            KFSMState s = new KFSMState("st_" + ToolName);
            s.OnEnter = delegate { ScreenMessages.PostScreenMessage(Hint, modeMessage); OnTurnedOn(); };
            s.OnUpdate = delegate { snapKey(); undoKeys(); searchKey(); };
            s.OnLeave = delegate { OnTurnedOff(); };
            fsm.AddState(s);

            // Everything that can happen while no part is held, except clicks on parts (those are checked every update).
            AddTriggers(idle, s);
            AddTriggers(EditorPrivate<KFSMState>("st_root_unselected"), s);

            goToThis = new KFSMEvent("on_goToMode_" + ToolName);
            goToThis.updateMode = KFSMUpdateMode.MANUAL_TRIGGER;
            goToThis.GoToStateOnEvent = s;
            fsm.AddEvent(goToThis, idle);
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
        // Puts the editor in this mode. False if it can't be right now (a part is held, or there's no craft).
        protected bool TurnOn()
        {
            if (state == null) return false;
            if (On) return true;
            bool holding = EditorLogic.SelectedPart != null && !Editor.ship.Contains(EditorLogic.SelectedPart);
            if (holding || EditorLogic.RootPart == null || InputLockManager.IsLocked(ControlTypes.EDITOR_GIZMO_TOOLS))
            {
                if (holding) ScreenMessages.PostScreenMessage("Put down the part you're holding first", 3f, ScreenMessageStyle.UPPER_CENTER);
                return false;
            }
            Editor.toolsUI.SetMode(Id, false); // tells the editor and every other mode
            EnterState();
            if (On && button != null) button.isOn = true;
            return On;
        }

        // Back to the tool that was in use before.
        void Leave()
        {
            if (Input.GetMouseButton(0)) return; // dragging something
            if (previousTool != null) previousTool.isOn = true; // the same as clicking it
            if (On) Editor.toolsUI.SetMode(ConstructionMode.Place, true);
        }

        static void RememberTool()
        {
            for (int i = 0; i < modes.Count; i++) if (Editor.EditorConstructionMode == modes[i].Id) return;
            for (int i = 0; i < otherTools.Count; i++) if (otherTools[i] != null && otherTools[i].isOn) previousTool = otherTools[i];
        }

        void OnModeChanged(ConstructionMode mode) { if (mode == Id) EnterState(); }

        void EnterState()
        {
            if (On) return;
            if (fsm.CurrentState != idle) fsm.RunEvent(goToPlace); // lets go of the part in the move / rotate / root tool
            if (fsm.CurrentState != idle) return;
            modeField.SetValue(Editor, Id); // the editor treats modes it doesn't know as Place unless this is already set
            fsm.RunEvent(goToThis);
        }

        protected virtual void Update()
        {
            if (state == null) return;
            if (button != null && button.transform.parent.childCount != buttonSiblings) PlaceButtons();
            if (key.GetKeyDown() && !Typing()) { if (On) Leave(); else TurnOn(); }
            if (On) { wasOn = true; WhileOn(); }
            else { RememberTool(); NotOn(); }
        }

        void NotOn()
        {
            if (Editor.EditorConstructionMode == Id)
            {
                if (fsm.CurrentState == idle && EditorLogic.SelectedPart == null) EnterState(); // loading a craft goes to idle
                return;
            }
            // Only once, on the way out: afterwards, a panel that's switched on has just been switched on in its menu,
            // and it turns the vertex mode on in its own update, which may come after this one.
            if (!wasOn) return;
            wasOn = false;
            OnLeft();
        }

        protected static bool Typing()
        {
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return Editor.NameOrDescriptionFocused() || DeltaVApp.AnyTextFieldHasFocus()
                || (sel != null && (sel.GetComponent<TMP_InputField>() != null || sel.GetComponent<InputField>() != null));
        }

        // The mouse was just clicked on the craft or the space around it. Call every update.
        protected bool Clicked()
        {
            Vector2 mouse = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0))
            {
                pressOk = OnCraft && !EditorHandles.OverUI && !ClickBlocked;
                pressPos = mouse;
            }
            if (!Input.GetMouseButtonUp(0) || !pressOk) return false;
            pressOk = false;
            return OnCraft && (mouse - pressPos).magnitude <= ClickPixels;
        }

        protected static Camera Cam { get { return Editor.editorCamera != null ? Editor.editorCamera : Camera.main; } }

        protected static Part PartUnderCursor() { return PartPicker.At(Cam.ScreenPointToRay(Input.mousePosition)); }

        // ---------- the button ----------
        void AddButton()
        {
            Toggle root = Tool("rootButton");
            GameObject go = Instantiate(root.gameObject, root.transform.parent, false);
            go.name = ToolName + "Button";
            button = go.GetComponent<Toggle>();
            button.SetIsOnWithoutNotify(false);
            go.GetComponent<TooltipController_Text>().SetText(Tooltip);
            SetIcon(go, "Background", "BDArmoryProcPanels/Icons/" + ToolName + "_off");
            SetIcon(go, "Checkmark", "BDArmoryProcPanels/Icons/" + ToolName + "_on");
            button.onValueChanged.AddListener(OnButton);
            PlaceButtons();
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

        // Ours go one step after the last other tool in the row, in their own order. Stapler only makes its button when the
        // toolbar first shows, so this runs again whenever a button is added.
        static void PlaceButtons()
        {
            Transform root = Tool("rootButton").transform, row = root.parent;
            float step = root.localPosition.x - Tool("rotateButton").transform.localPosition.x;
            List<Vector3> tools = new List<Vector3>();
            otherTools.Clear();
            for (int i = 0; i < row.childCount; i++)
            {
                Toggle tool = row.GetChild(i).GetComponent<Toggle>();
                if (tool == null || modes.Exists(m => m.button == tool)) continue;
                tools.Add(tool.transform.localPosition);
                otherTools.Add(tool);
            }
            int before;
            Vector3 at = AfterLast(tools, root.localPosition, step, out before);
            for (int i = 0; i < modes.Count; i++)
            {
                if (modes[i].button == null) continue;
                modes[i].button.transform.localPosition = at;
                modes[i].buttonSiblings = row.childCount;
                modes[i].SetKey(before++);
                at.x += step;
            }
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
            if (!on || !button.interactable || On) return;
            if (!TurnOn()) Editor.toolsUI.SetMode(ConstructionMode.Place); // light the right button again
        }
    }
}
