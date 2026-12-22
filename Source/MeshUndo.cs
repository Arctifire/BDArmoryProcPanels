// Ctrl+Z for mesh armour: undoes the last mesh edit if that was the last thing done, otherwise KSP's own undo runs.
// Mesh edits (a finished drag, add/face/extrude/merge/delete, typed coordinates) go on their own stack.
// Any action KSP records for its undo (attach, move, delete, load...) clears that stack, so after that
// Ctrl+Z goes back to being KSP's. While mesh edits are waiting, KSP's undo input is locked so one
// press never undoes twice.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

namespace BDArmoryProcPanels
{
    public static class MeshUndo
    {
        public struct Entry { public uint partId; public string verts, faces; }
        static readonly List<Entry> stack = new List<Entry>();
        public static bool Firing; // true while we fire editor events ourselves (so they don't count as KSP actions)
        public static int Count { get { return stack.Count; } }

        public static void Push(Part p, string verts, string faces)
        {
            if (p == null) return;
            stack.Add(new Entry { partId = p.persistentId, verts = verts, faces = faces });
            if (stack.Count > 200) stack.RemoveAt(0);
        }

        public static void Clear() { stack.Clear(); }

        public static bool Pop(out Entry e)
        {
            e = default(Entry);
            if (stack.Count == 0) return false;
            e = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            return true;
        }

        public static void FireShipModified()
        {
            if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null) return;
            Firing = true;
            try { GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship); }
            finally { Firing = false; }
        }
    }

    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class MeshUndoController : MonoBehaviour
    {
        const string LockId = "BDPP_MeshUndo";
        bool locked;
        int holdFrames;

        void Start()
        {
            MeshUndo.Clear();
            GameEvents.onEditorSetBackup.Add(OnKspBackup);
            GameEvents.onEditorUndo.Add(OnKspUndoRedo);
            GameEvents.onEditorRedo.Add(OnKspUndoRedo);
            GameEvents.onEditorLoad.Add(OnKspLoad);
            GameEvents.onEditorRestart.Add(OnKspRestart);
        }

        void OnDestroy()
        {
            GameEvents.onEditorSetBackup.Remove(OnKspBackup);
            GameEvents.onEditorUndo.Remove(OnKspUndoRedo);
            GameEvents.onEditorRedo.Remove(OnKspUndoRedo);
            GameEvents.onEditorLoad.Remove(OnKspLoad);
            GameEvents.onEditorRestart.Remove(OnKspRestart);
            SetLock(false);
            MeshUndo.Clear();
        }

        // KSP recorded an undo step of its own: that is now the most recent action
        void OnKspBackup(ShipConstruct s) { if (!MeshUndo.Firing) MeshUndo.Clear(); }
        void OnKspUndoRedo(ShipConstruct s) { MeshUndo.Clear(); }
        void OnKspLoad(ShipConstruct s, KSP.UI.Screens.CraftBrowserDialog.LoadType t) { MeshUndo.Clear(); }
        void OnKspRestart() { MeshUndo.Clear(); }

        void Update()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.Z) && !Typing() && MeshUndo.Count > 0)
            {
                MeshUndo.Entry e;
                while (MeshUndo.Pop(out e))
                {
                    ModuleBDMeshArmor m = Find(e.partId);
                    if (m == null) continue; // that part is gone: skip to the next mesh edit
                    m.RestoreShape(e.verts, e.faces);
                    ScreenMessages.PostScreenMessage("Undid mesh edit", 1f, ScreenMessageStyle.UPPER_CENTER);
                    break;
                }
                holdFrames = 2; // keep KSP's undo locked for this press even if the stack is now empty
            }
            bool want = MeshUndo.Count > 0 || holdFrames > 0;
            if (holdFrames > 0) holdFrames--;
            SetLock(want);
        }

        static ModuleBDMeshArmor Find(uint id)
        {
            if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null) return null;
            List<Part> parts = EditorLogic.fetch.ship.parts;
            for (int i = 0; i < parts.Count; i++)
                if (parts[i] != null && parts[i].persistentId == id) return parts[i].FindModuleImplementing<ModuleBDMeshArmor>();
            return null;
        }

        static bool Typing()
        {
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return sel != null && (sel.GetComponent<TMP_InputField>() != null || sel.GetComponent<UnityEngine.UI.InputField>() != null);
        }

        void SetLock(bool on)
        {
            if (on == locked) return;
            if (on) InputLockManager.SetControlLock(ControlTypes.EDITOR_UNDO_REDO, LockId);
            else InputLockManager.RemoveControlLock(LockId);
            locked = on;
        }
    }
}
