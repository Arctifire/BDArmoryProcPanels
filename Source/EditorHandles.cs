using UnityEngine.EventSystems;

namespace BDArmoryProcPanels
{
    // One editor-wide switch: hides every drag handle, axis arrow and wireframe on every panel at once.
    public static class EditorHandles
    {
        public static bool Hidden;
        // Only one set of arrows exists at a time, on whichever armour part (mesh or panel) was last pressed.
        public static object GizmoOwner;
        public static bool OwnerAxisHovered;
        // Set by other mods (SlopForge) while the cursor is over their window: handles and edit keys underneath ignore it.
        public static bool CursorOverWindow;
        // The cursor is over a window or KSP's own UI.
        public static bool OverUI
        {
            get { return CursorOverWindow || PanelConverter.CursorOver || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()); }
        }
        public static string ButtonName { get { return Hidden ? "Show all draggers" : "Hide all draggers"; } }
    }
}
