using BDArmory.Damage;
using UnityEngine;

namespace BDArmoryProcPanels
{
    // Keeps a generated mesh on its own copy of the hidden stock panel's material (so TURD paints and
    // variant switches still show), and registers that copy with BDArmory's HitpointTracker shader census.
    // BDArmory's radar cross-section render only swaps in its RCS shader for materials found in
    // HitpointTracker.defaultShader; anything else renders black and the panel is invisible to radar.
    public class RadarMaterial
    {
        Material own;
        Shader registeredShader;
        int frame;

        public void Sync(Renderer dst, Renderer src, HitpointTracker hp, bool force)
        {
            if (dst == null || src == null) return;
            Material s = src.sharedMaterial;
            if (s == null) return;

            if (own == null || dst.sharedMaterial != own)
            {
                if (dst.sharedMaterial != s) dst.sharedMaterial = s;
                own = dst.material;          // instantiated by and owned by this renderer, so BDArmory's r.material returns it unchanged
                own.shader = s.shader;
                registeredShader = null;
                force = true;
            }

            // BDArmory has temporarily swapped our shader for its RCS shader: leave it alone until it restores it.
            if (registeredShader != null && own.shader != registeredShader) return;

            if (!force && !HighLogic.LoadedSceneIsEditor && (++frame % 30) != 0) return;

            if (own.shader != s.shader) own.shader = s.shader;
            own.CopyPropertiesFromMaterial(s);
            own.renderQueue = s.renderQueue;

            if (hp != null)
            {
                int key = own.GetInstanceID();
                hp.defaultShader[key] = own.shader;
                if (own.HasProperty("_Color")) hp.defaultColor[key] = own.color;
            }
            registeredShader = own.shader;
        }
    }
}
