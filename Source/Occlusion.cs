// Which vertices and edges of a mesh are behind its own faces. Pure maths, so it can be unit tested.

using System.Collections.Generic;
using UnityEngine;

namespace BDArmoryProcPanels
{
    // Tests against the middle of the plates, where the vertices are, and never against the faces a point belongs to:
    // vertices sit inside the armour's thickness, so their own plate would always hide them.
    public class Occlusion
    {
        class Tri { public Vector3 a, e1, e2; public int face; }

        readonly List<Tri> tris = new List<Tri>();
        readonly float[] k; // ten numbers per triangle for the current eye: what a view direction is multiplied by
        readonly List<HashSet<int>> corners = new List<HashSet<int>>(); // per face, with vertices in the same place as one
        readonly int[] same;
        Vector3 eye;
        bool hasEye;

        public Occlusion(List<Vector3> verts, List<List<int>> faces, MeshData shell)
        {
            same = shell.same;
            for (int f = 0; f < faces.Count; f++)
            {
                HashSet<int> c = new HashSet<int>();
                for (int j = 0; j < faces[f].Count; j++) c.Add(same[faces[f][j]]);
                corners.Add(c);
            }
            for (int i = 0; i < shell.middle.Count; i++)
            {
                int[] m = shell.middle[i];
                Tri t = new Tri();
                t.a = verts[m[0]]; t.e1 = verts[m[1]] - t.a; t.e2 = verts[m[2]] - t.a; t.face = m[3];
                tris.Add(t);
            }
            k = new float[tris.Count * 10];
        }

        public void SetEye(Vector3 p)
        {
            if (hasEye && eye == p) return;
            eye = p; hasEye = true;
            for (int i = 0; i < tris.Count; i++)
            {
                Tri t = tris[i];
                Vector3 s = eye - t.a, det = Vector3.Cross(t.e2, t.e1), u = Vector3.Cross(t.e2, s), v = Vector3.Cross(s, t.e1);
                int o = i * 10;
                k[o] = det.x; k[o + 1] = det.y; k[o + 2] = det.z;
                k[o + 3] = u.x; k[o + 4] = u.y; k[o + 5] = u.z;
                k[o + 6] = v.x; k[o + 7] = v.y; k[o + 8] = v.z;
                k[o + 9] = Vector3.Dot(t.e2, v);
            }
        }

        public static bool SegmentHitsBox(Vector3 a, Vector3 b, Vector3 min, Vector3 max)
        {
            float t0 = 0, t1 = 1;
            return Slab(a.x, b.x, min.x, max.x, ref t0, ref t1) && Slab(a.y, b.y, min.y, max.y, ref t0, ref t1) && Slab(a.z, b.z, min.z, max.z, ref t0, ref t1);
        }

        static bool Slab(float a, float b, float min, float max, ref float t0, ref float t1)
        {
            float d = b - a;
            if (d == 0) return a >= min && a <= max;
            float u = (min - a) / d, v = (max - a) / d;
            if (u > v) { float w = u; u = v; v = w; }
            if (u > t0) t0 = u;
            if (v < t1) t1 = v;
            return t0 <= t1;
        }

        // A flat panel: its outline at height y.
        public static Occlusion Flat(List<Vector2> outline, float y)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> face = new List<int>();
            MeshData md = new MeshData();
            md.same = new int[outline.Count];
            for (int i = 0; i < outline.Count; i++) { v.Add(new Vector3(outline[i].x, y, outline[i].y)); face.Add(i); md.same[i] = i; }
            List<int> cap = ModuleBDProcArmorPanel.Triangulate(outline);
            for (int i = 0; i < cap.Count; i += 3) md.middle.Add(new[] { cap[i], cap[i + 1], cap[i + 2], 0 });
            return new Occlusion(v, new List<List<int>> { face }, md);
        }

        // Whether a face is in front of p, a point on the edge from vertex a to vertex b (or on vertex a, if they're the same).
        // For a point on another part, a and b are -1. limit: how far along the way to p still counts as in front of it.
        public bool Hidden(Vector3 p, int a, int b, float limit = 0.9999f)
        {
            a = a >= 0 && a < same.Length ? same[a] : -1; b = b >= 0 && b < same.Length ? same[b] : -1;
            float x = p.x - eye.x, y = p.y - eye.y, z = p.z - eye.z;
            for (int o = 0; o < k.Length; o += 10)
            {
                float det = x * k[o] + y * k[o + 1] + z * k[o + 2];
                if (det == 0) continue;
                float u = (x * k[o + 3] + y * k[o + 4] + z * k[o + 5]) / det;
                if (u < 0 || u > 1) continue;
                float v = (x * k[o + 6] + y * k[o + 7] + z * k[o + 8]) / det;
                if (v < 0 || u + v > 1) continue;
                float d = k[o + 9] / det;
                if (d <= 0 || d >= limit) continue;
                HashSet<int> c = corners[tris[o / 10].face];
                if (c.Contains(a) && c.Contains(b)) continue;
                return true;
            }
            return false;
        }
    }
}
