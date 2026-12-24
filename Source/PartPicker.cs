// Which part of the craft is under the cursor, going by what's drawn. Hitboxes can be simpler than the model, and an
// invisible one from another part or mod can be in front of the panel being clicked.

using System.Collections.Generic;
using UnityEngine;

namespace BDArmoryProcPanels
{
    public static class PartPicker
    {
        public static Part At(Ray ray)
        {
            Part found = null;
            float nearest = float.MaxValue;
            List<Part> parts = EditorLogic.fetch.ship.parts;
            for (int i = 0; i < parts.Count; i++)
            {
                // not everything below the part: the parts attached to it are there too
                Transform model = parts[i] != null ? parts[i].transform.Find("model") : null;
                if (model == null) continue;
                foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(false))
                {
                    float d;
                    if (!r.enabled || !r.bounds.IntersectRay(ray, out d) || d >= nearest) continue;
                    MeshFilter f = r.GetComponent<MeshFilter>();
                    Mesh m = f != null ? f.sharedMesh : null;
                    if (m == null || !m.isReadable) continue;
                    // the direction isn't normalised, so the distance is still in world metres
                    Vector3 origin = f.transform.InverseTransformPoint(ray.origin), dir = f.transform.InverseTransformVector(ray.direction);
                    Vector3[] v = m.vertices;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        if (m.GetTopology(s) != MeshTopology.Triangles) continue;
                        if (MeshGeometry.RayHit(v, m.GetTriangles(s), origin, dir, ref nearest) >= 0) found = parts[i];
                    }
                }
            }

            // models that can't be read (skinned ones, for example): by hitbox, on the layers KSP's own tools use
            RaycastHit hit;
            Collider box = Physics.Raycast(ray, out hit, 5000f, EditorLogic.LayerMask | 4 | 0x200000, QueryTriggerInteraction.Ignore) ? hit.collider : null;
            Part boxPart = box != null ? box.GetComponentInParent<Part>() : null;
            if (found == null) return boxPart;
            if (boxPart != found)
                Debug.Log("[BDProcArmorPanels] Clicked " + found.partInfo.name + "; the hitbox in front is "
                    + (box == null ? "missing" : box.name + " of " + (boxPart != null ? boxPart.partInfo.name : "no part") + ", layer " + box.gameObject.layer));
            return found;
        }
    }
}
