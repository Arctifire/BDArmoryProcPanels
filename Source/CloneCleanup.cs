using System;
using UnityEngine;

namespace BDArmoryProcPanels
{
    // KSP makes symmetry counterparts and Alt-click copies by cloning a live part, generated meshes and all.
    // A clone must never reuse (and later destroy) the original's meshes, colliders or editor handles,
    // so each part removes every inherited "BDPP_" object on start and builds its own.
    public static class CloneCleanup
    {
        public const string Prefix = "BDPP_";

        public static void RemoveInherited(Transform root)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t == root || !t.name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                GameObject go = t.gameObject;
                go.name = "deleted_" + go.name; // so Find() can't pick it up before Destroy runs at end of frame
                go.SetActive(false);
                UnityEngine.Object.Destroy(go);
            }
        }
    }
}
