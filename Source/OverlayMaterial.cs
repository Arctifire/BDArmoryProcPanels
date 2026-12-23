// Materials for editor handles, arrows and wireframes that draw on top of everything (no depth test),
// so the draggers stay visible through the armour.

using UnityEngine;
using UnityEngine.Rendering;

namespace BDArmoryProcPanels
{
    public static class OverlayMaterial
    {
        // For see-through armour: coloured by its vertices, behind whatever is in front of it. Null without the shader.
        public static Material MakeGhost()
        {
            if (Shader.Find("Hidden/Internal-Colored") == null) return null;
            Material m = Make(Color.white);
            m.SetInt("_Cull", (int)CullMode.Back);
            m.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            m.renderQueue = 3000;
            return m;
        }

        public static Material Make(Color c)
        {
            Shader sh = Shader.Find("Hidden/Internal-Colored"); // Unity's built-in GL shader: has ZTest/ZWrite/Cull controls
            Material m;
            if (sh != null)
            {
                m = new Material(sh);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.SetInt("_ZWrite", 0);
                m.SetInt("_ZTest", (int)CompareFunction.Always);
            }
            else
            {
                string[] names = { "KSP/Unlit", "Unlit/Color", "KSP/Emissive/Diffuse" };
                sh = null;
                for (int i = 0; i < names.Length && sh == null; i++) sh = Shader.Find(names[i]);
                if (sh == null) return null;
                m = new Material(sh);
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", c);
            }
            m.color = c;
            m.renderQueue = 4000; // overlay: after the armour itself
            return m;
        }
    }
}
