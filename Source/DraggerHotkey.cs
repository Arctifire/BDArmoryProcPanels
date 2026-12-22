// Editor hotkey that shows/hides every dragger (handles, arrows, wireframes) on every panel at once.
// Default Ctrl+H; change it in GameData/BDArmoryProcPanels/Settings.cfg (BDPP_SETTINGS).

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

namespace BDArmoryProcPanels
{
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class DraggerHotkey : MonoBehaviour
    {
        KeyCode key = KeyCode.H;
        bool needsCtrl = true;

        void Start()
        {
            try
            {
                ConfigNode[] nodes = GameDatabase.Instance.GetConfigNodes("BDPP_SETTINGS");
                if (nodes != null && nodes.Length > 0)
                {
                    string k = nodes[0].GetValue("toggleDraggersKey");
                    if (!string.IsNullOrEmpty(k)) key = (KeyCode)Enum.Parse(typeof(KeyCode), k.Trim(), true);
                    bool c;
                    if (bool.TryParse(nodes[0].GetValue("toggleDraggersNeedsCtrl"), out c)) needsCtrl = c;
                }
            }
            catch (Exception e) { Debug.LogWarning("[BDProcArmorPanels] Bad BDPP_SETTINGS: " + e.Message); }
        }

        void Update()
        {
            if (!Input.GetKeyDown(key)) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (needsCtrl != ctrl) return;
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (sel != null && (sel.GetComponent<TMP_InputField>() != null || sel.GetComponent<UnityEngine.UI.InputField>() != null)) return; // typing
            EditorHandles.Hidden = !EditorHandles.Hidden;
            ScreenMessages.PostScreenMessage(EditorHandles.Hidden ? "Armour draggers hidden" : "Armour draggers shown", 1.5f, ScreenMessageStyle.UPPER_CENTER);
        }
    }
}
