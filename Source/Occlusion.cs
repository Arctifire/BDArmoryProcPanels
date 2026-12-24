// Which vertices and edges of a mesh are behind its own faces. Pure maths, so it can be unit tested.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BDArmoryProcPanels
{
    // Tests against the middle of the plates, where the vertices are, and never against the faces a point belongs to:
    // vertices sit inside the armour's thickness, so their own plate would always hide them.
    public class Occlusion
    {
        class Tri { public Vector3 a, e1, e2; public int face; public Vector3 centre; }

        // A box around some of the triangles, split in two until there are only a few. A sight line that misses it misses them all.
        struct Node { public Vector3 min, max; public int first, count, after; } // after: the node to go on with when this one is missed
        const int FewTris = 4;

        readonly Tri[] tris; // in the nodes' order
        readonly List<Node> nodes = new List<Node>();
        float[] along; // to sort them by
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
            tris = new Tri[shell.middle.Count];
            for (int i = 0; i < tris.Length; i++)
            {
                int[] m = shell.middle[i];
                Tri t = new Tri();
                t.a = verts[m[0]]; t.e1 = verts[m[1]] - t.a; t.e2 = verts[m[2]] - t.a; t.face = m[3];
                t.centre = t.a + (t.e1 + t.e2) * (1f / 3f);
                tris[i] = t;
            }
            k = new float[tris.Length * 10];
            along = new float[tris.Length];
            if (tris.Length > 0) Divide(0, tris.Length);
            along = null;
        }

        void Divide(int first, int count)
        {
            Vector3 min = tris[first].a, max = min, cmin = tris[first].centre, cmax = cmin;
            for (int i = first; i < first + count; i++)
            {
                Tri t = tris[i];
                Vector3 b = t.a + t.e1, c = t.a + t.e2, m = t.centre;
                min = Vector3.Min(min, Vector3.Min(t.a, Vector3.Min(b, c))); max = Vector3.Max(max, Vector3.Max(t.a, Vector3.Max(b, c)));
                cmin = Vector3.Min(cmin, m); cmax = Vector3.Max(cmax, m);
            }
            Vector3 spare = new Vector3(1e-3f, 1e-3f, 1e-3f); // for rounding
            int at = nodes.Count;
            Node n = new Node { min = min - spare, max = max + spare, first = first, count = count };
            nodes.Add(n);
            if (count > FewTris)
            {
                Vector3 d = cmax - cmin;
                int axis = d.x >= d.y && d.x >= d.z ? 0 : d.y >= d.z ? 1 : 2;
                for (int i = first; i < first + count; i++) along[i] = axis == 0 ? tris[i].centre.x : axis == 1 ? tris[i].centre.y : tris[i].centre.z;
                Array.Sort(along, tris, first, count);
                n.count = 0;
                Divide(first, count / 2);
                Divide(first + count / 2, count - count / 2);
            }
            n.after = nodes.Count;
            nodes[at] = n;
        }

        public void SetEye(Vector3 p)
        {
            if (hasEye && eye == p) return;
            eye = p; hasEye = true;
            for (int i = 0; i < tris.Length; i++)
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
            for (int i = 0; i < nodes.Count;)
            {
                Node n = nodes[i];
                if (!SegmentHitsBox(eye, p, n.min, n.max)) { i = n.after; continue; }
                i++;
                if (n.count > 0 && Hit(n, x, y, z, a, b, limit)) return true;
            }
            return false;
        }

        bool Hit(Node n, float x, float y, float z, int a, int b, float limit)
        {
            for (int o = n.first * 10; o < (n.first + n.count) * 10; o += 10)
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
