// The arrows that move the selected vertices: the editor's own move-tool model ("OffsetGizmo"), so they look the same,
// with the scripts that move parts taken off. Picking and dragging are done by the panels.

using System.Collections.Generic;
using System.Reflection;
using EditorGizmos;
using UnityEngine;

namespace BDArmoryProcPanels
{
    public class MoveGizmo
    {
        public const int X = 0, Y = 1, Z = 2, Centre = 3, None = -1; // what Pick returns
        const float TipFactor = 1.57f; // the cone reaches this much further out than the handle's own position

        class Handle { public Transform t; public int axis; public Material mat; public Color normal, hover, down, disabled; }

        readonly GameObject root;
        readonly List<Handle> handles = new List<Handle>();
        readonly Material centreMat;
        readonly Color centreColor;

        // flat: panels that can't move a vertex along Y get no Y arrows
        public MoveGizmo(Camera cam, bool flat)
        {
            root = Object.Instantiate(AssetBase.GetPrefab("OffsetGizmo"));
            root.name = CloneCleanup.Prefix + "MoveGizmo";
            Object.DestroyImmediate(root.GetComponent<GizmoOffset>());
            root.GetComponent<ScreenSpaceObjectScaling>().refCamera = cam;
            LookAtObject pivot = root.GetComponentInChildren<LookAtObject>(true);
            pivot.target = cam.transform;
            centreMat = pivot.GetComponentInChildren<Renderer>(true).material;
            centreColor = centreMat.color;

            foreach (GizmoOffsetHandle h in root.GetComponentsInChildren<GizmoOffsetHandle>(true))
            {
                Vector3 p = h.transform.localPosition;
                Handle n = new Handle { t = h.transform, axis = Mathf.Abs(p.x) > 0.01f ? X : Mathf.Abs(p.y) > 0.01f ? Y : Z };
                n.normal = ColorOf(h, "normalColor"); n.hover = ColorOf(h, "hoverColor");
                n.down = ColorOf(h, "downColor"); n.disabled = ColorOf(h, "disabledColor");
                n.mat = h.GetComponent<Renderer>().material;
                foreach (Renderer r in h.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = n.mat; // arrow head and shaft
                Object.DestroyImmediate(h);
                if (flat && n.axis == Y) { Object.Destroy(n.mat); n.t.gameObject.SetActive(false); }
                else handles.Add(n);
            }
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c.gameObject); // never under the cursor
        }

        static Color ColorOf(GizmoOffsetHandle h, string field)
        {
            return (Color)typeof(GizmoHandle).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(h);
        }

        public void Show(Vector3 position, Quaternion rotation, Camera cam)
        {
            root.SetActive(true);
            root.transform.position = position;
            root.transform.rotation = rotation;
            // like the stock tool, only the arrows on the near side show
            for (int i = 0; i < handles.Count; i++)
                handles[i].t.gameObject.SetActive(Vector3.Dot(handles[i].t.position - position, cam.transform.forward) <= 0f);
        }

        public void Hide() { if (root != null) root.SetActive(false); }

        // What the cursor is on. The centre wins, so the selection can always be moved freely.
        public int Pick(Vector2 mouse, Camera cam, float pixels)
        {
            Vector3 centre = root.transform.position, c = cam.WorldToScreenPoint(centre);
            if (c.z <= 0) return None;
            Vector2 c2 = new Vector2(c.x, c.y);
            if ((c2 - mouse).magnitude < pixels * 1.2f) return Centre;
            float best = pixels;
            int axis = None;
            for (int i = 0; i < handles.Count; i++)
            {
                if (!handles[i].t.gameObject.activeSelf) continue;
                Vector3 tip = cam.WorldToScreenPoint(centre + (handles[i].t.position - centre) * TipFactor);
                if (tip.z <= 0) continue;
                float d = MeshGeometry.PointSegment2D(mouse, c2, new Vector2(tip.x, tip.y));
                if (d < best) { best = d; axis = handles[i].axis; }
            }
            return axis;
        }

        public void Colour(int hot, bool dragging)
        {
            for (int i = 0; i < handles.Count; i++)
            {
                Handle h = handles[i];
                h.mat.color = h.axis == hot ? (dragging ? h.down : h.hover) : dragging ? h.disabled : h.normal;
            }
            centreMat.color = hot == Centre ? Color.white : centreColor;
        }

        public void Destroy()
        {
            for (int i = 0; i < handles.Count; i++) Object.Destroy(handles[i].mat);
            Object.Destroy(centreMat);
            if (root != null) Object.Destroy(root);
        }
    }
}
