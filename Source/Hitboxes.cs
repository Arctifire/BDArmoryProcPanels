// Cheaper hitboxes for detailed meshes. KSP pairs up every collider on a craft at launch, so a model with
// one collider per curved triangle can hang the game. Neither of these changes the visible mesh.
//   Simple: at most N convex hulls, each wrapped around one chunk of the plate.
//   Flat:   one flat plate through the middle of the mesh, as thick as the armour.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BDArmoryProcPanels
{
    public static class Hitboxes
    {
        public const int Exact = 0, Flat = -1;
        const int Samples = 200;    // triangles looked at when choosing a cut
        const int RingPoints = 24;  // hull detail; keeps a hull well under Unity's 255-triangle limit

        // ---------- box around a set of triangles ----------
        class Box
        {
            public Vector3[] axis = new Vector3[3];          // longest first
            public float[] lo = new float[3], hi = new float[3];
            public Vector3 centre;                            // area-weighted
            public float volume;                              // with the plate's thickness added on each side
            public float Size(int i) { return hi[i] - lo[i]; }
        }

        static Box Fit(List<Vector3> v, List<int[]> tris, List<int> set, float t)
        {
            return Fit(v, tris, Sample(set), t, 1);
        }

        // Some of the triangles, spread over the whole set. Not evenly: a regular mesh repeats itself, and every so many
        // triangles can turn out to be a single row of it.
        static List<int> Sample(List<int> set)
        {
            int step = set.Count / Samples;
            if (step < 2) return set;
            List<int> look = new List<int>();
            for (int i = 0, n = 0; i + step <= set.Count; i += step, n++) look.Add(set[i + (int)((uint)n * 2654435761u >> 8) % step]);
            return look;
        }

        static Box Fit(List<Vector3> v, List<int[]> tris, List<int> set, float t, int step)
        {
            double w = 0, x = 0, y = 0, z = 0, xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0;
            Vector3 o = v[tris[set[0]][0]];
            for (int i = 0; i < set.Count; i += step)
            {
                int[] tri = tris[set[i]];
                Vector3 a = v[tri[0]] - o, b = v[tri[1]] - o, c = v[tri[2]] - o;
                double area = Vector3.Cross(b - a, c - a).magnitude + 1e-12;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = k == 0 ? a : k == 1 ? b : c;
                    w += area; x += area * p.x; y += area * p.y; z += area * p.z;
                    xx += area * p.x * p.x; yy += area * p.y * p.y; zz += area * p.z * p.z;
                    xy += area * p.x * p.y; xz += area * p.x * p.z; yz += area * p.y * p.z;
                }
            }
            x /= w; y /= w; z /= w;
            Vector3[] main = Axes(xx / w - x * x, yy / w - y * y, zz / w - z * z, xy / w - x * y, xz / w - x * z, yz / w - y * z);
            Box best = Measure(v, tris, set, t, step, main);
            // for boxy shapes the main axes can come out at any angle, so try the part's own axes too
            Box own = Measure(v, tris, set, t, step, new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1) });
            if (own.volume < best.volume * 0.999f) best = own;
            best.centre = o + new Vector3((float)x, (float)y, (float)z);
            return best;
        }

        static Box Measure(List<Vector3> v, List<int[]> tris, List<int> set, float t, int step, Vector3[] axis)
        {
            Box b = new Box();
            float[] lo = { float.MaxValue, float.MaxValue, float.MaxValue }, hi = { float.MinValue, float.MinValue, float.MinValue };
            for (int i = 0; i < set.Count; i += step)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = v[tris[set[i]][k]];
                    for (int a = 0; a < 3; a++)
                    {
                        float d = p.x * axis[a].x + p.y * axis[a].y + p.z * axis[a].z;
                        if (d < lo[a]) lo[a] = d;
                        if (d > hi[a]) hi[a] = d;
                    }
                }
            int[] order = { 0, 1, 2 };
            Array.Sort(order, (p, q) => (hi[q] - lo[q]).CompareTo(hi[p] - lo[p]));
            b.volume = 1f;
            for (int a = 0; a < 3; a++)
            {
                b.axis[a] = axis[order[a]]; b.lo[a] = lo[order[a]]; b.hi[a] = hi[order[a]];
                b.volume *= b.Size(a) + t;
            }
            return b;
        }

        // Eigenvectors of a symmetric 3x3 matrix (Jacobi), i.e. the directions the points spread along.
        static Vector3[] Axes(double xx, double yy, double zz, double xy, double xz, double yz)
        {
            double[,] m = { { xx, xy, xz }, { xy, yy, yz }, { xz, yz, zz } };
            double[,] e = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int sweep = 0; sweep < 12; sweep++)
                for (int p = 0; p < 2; p++)
                    for (int q = p + 1; q < 3; q++)
                    {
                        if (Math.Abs(m[p, q]) < 1e-18) continue;
                        double th = (m[q, q] - m[p, p]) / (2 * m[p, q]);
                        double tn = (th >= 0 ? 1 : -1) / (Math.Abs(th) + Math.Sqrt(th * th + 1));
                        double c = 1 / Math.Sqrt(tn * tn + 1), s = tn * c;
                        for (int k = 0; k < 3; k++) { double a = m[k, p], b = m[k, q]; m[k, p] = c * a - s * b; m[k, q] = s * a + c * b; }
                        for (int k = 0; k < 3; k++) { double a = m[p, k], b = m[q, k]; m[p, k] = c * a - s * b; m[q, k] = s * a + c * b; }
                        for (int k = 0; k < 3; k++) { double a = e[k, p], b = e[k, q]; e[k, p] = c * a - s * b; e[k, q] = s * a + c * b; }
                    }
            Vector3[] r = new Vector3[3];
            for (int i = 0; i < 3; i++) r[i] = new Vector3((float)e[0, i], (float)e[1, i], (float)e[2, i]).normalized;
            return r;
        }

        // ---------- flat ----------
        public static void AddFlat(List<Vector3> v, List<int[]> tris, float thickness, List<Vector3[]> hulls)
        {
            List<int> all = new List<int>();
            for (int i = 0; i < tris.Count; i++) all.Add(i);
            Box b = Fit(v, tris, all, thickness, 1);
            Vector3 U = b.axis[0], V = b.axis[1], n = Vector3.Cross(U, V).normalized;
            if (b.Size(0) < 1e-3f || b.Size(1) < 1e-3f) return; // a line: nothing to hit
            // outline: the furthest vertex in each direction around the plate
            List<int> ids = Ring(v, tris, all, U, V, b, RingPoints * 2);
            List<Vector3> top = new List<Vector3>(), bot = new List<Vector3>();
            float mid = Vector3.Dot(b.centre, n), h = Mathf.Max(thickness, 0.0005f) * 0.5f;
            foreach (int i in ids)
            {
                Vector3 p = v[i] + n * (mid - Vector3.Dot(v[i], n));
                top.Add(p + n * h); bot.Add(p - n * h);
            }
            if (top.Count < 3) return;
            top.AddRange(bot);
            hulls.Add(top.ToArray());
        }

        // Vertices furthest out in evenly spaced directions around the (U, V) plane, in order, stretched to the
        // box's shape so the corners of long thin plates are found too.
        static List<int> Ring(List<Vector3> v, List<int[]> tris, List<int> set, Vector3 U, Vector3 V, Box b, int count)
        {
            HashSet<int> used = new HashSet<int>();
            foreach (int t in set) for (int k = 0; k < 3; k++) used.Add(tris[t][k]);
            List<int> ring = new List<int>();
            for (int d = 0; d < count; d++)
            {
                float a = (d + 0.5f) * 2f * Mathf.PI / count;
                Vector3 dir = U * (Mathf.Cos(a) / Mathf.Max(b.Size(0), 1e-4f)) + V * (Mathf.Sin(a) / Mathf.Max(b.Size(1), 1e-4f));
                int best = -1; float far = float.MinValue;
                foreach (int i in used) { float f = Vector3.Dot(v[i], dir); if (f > far) { far = f; best = i; } }
                if (ring.Count == 0 || (ring[ring.Count - 1] != best && ring[0] != best)) ring.Add(best);
            }
            return ring;
        }

        // ---------- simple ----------
        // Starts with one chunk and keeps cutting the one with the most empty space around it.
        public static void AddSimple(List<Vector3> v, List<int[]> tris, Vector3[] tn, Vector3[] top, Vector3[] bot,
            float thickness, int max, List<Vector3[]> hulls)
        {
            List<int> all = new List<int>();
            for (int i = 0; i < tris.Count; i++) if (tn[i] != Vector3.zero) all.Add(i);
            if (all.Count == 0) return;
            List<List<int>> sets = new List<List<int>> { all };
            List<Box> boxes = new List<Box> { Fit(v, tris, all, thickness) };
            List<bool> done = new List<bool> { false };
            while (sets.Count < max)
            {
                int worst = -1;
                for (int i = 0; i < sets.Count; i++) if (!done[i] && (worst < 0 || boxes[i].volume > boxes[worst].volume)) worst = i;
                if (worst < 0) break;
                List<int> a, b;
                if (!Cut(v, tris, tn, sets[worst], boxes[worst], thickness, out a, out b)) { done[worst] = true; continue; }
                sets[worst] = a; boxes[worst] = Fit(v, tris, a, thickness);
                sets.Add(b); boxes.Add(Fit(v, tris, b, thickness)); done.Add(false);
            }
            foreach (List<int> s in sets)
            {
                Vector3[] h = Wrap(v, tris, s, top, bot, thickness);
                if (h != null) hulls.Add(h);
            }
        }

        // Tries cuts across each axis of the box, by position and by which way the faces point.
        static bool Cut(List<Vector3> v, List<int[]> tris, Vector3[] tn, List<int> set, Box box, float t, out List<int> a, out List<int> b)
        {
            a = b = null;
            if (set.Count < 2) return false;
            List<int> look = Sample(set);
            float best = box.volume * 0.97f; // not worth a hitbox otherwise
            int bestAxis = -1, bestKind = 0;
            List<int> p = new List<int>(), q = new List<int>();
            for (int axis = 0; axis < 3; axis++)
                for (int kind = 0; kind < 8; kind++)
                {
                    p.Clear(); q.Clear();
                    foreach (int i in look) (Side(v, tris, tn, i, box, axis, kind) ? p : q).Add(i);
                    if (p.Count == 0 || q.Count == 0) continue;
                    float vol = Fit(v, tris, p, t, 1).volume + Fit(v, tris, q, t, 1).volume;
                    if (vol < best) { best = vol; bestAxis = axis; bestKind = kind; }
                }
            if (bestAxis < 0) return false;
            a = new List<int>(); b = new List<int>();
            foreach (int i in set) (Side(v, tris, tn, i, box, bestAxis, bestKind) ? a : b).Add(i);
            return true;
        }

        static readonly float[] Cuts = { 0.5f, 0.35f, 0.65f, 0.2f, 0.8f };
        static bool Side(List<Vector3> v, List<int[]> tris, Vector3[] tn, int i, Box box, int axis, int kind)
        {
            Vector3 d = box.axis[axis];
            if (kind < Cuts.Length)
            {
                int[] t = tris[i];
                float at = (Vector3.Dot(v[t[0]], d) + Vector3.Dot(v[t[1]], d) + Vector3.Dot(v[t[2]], d)) / 3f;
                return at < box.lo[axis] + box.Size(axis) * Cuts[kind];
            }
            float f = Vector3.Dot(tn[i], d);
            return kind == 5 ? f > 0.6f : kind == 6 ? f < -0.6f : Mathf.Abs(f) > 0.6f;
        }

        // The outermost points of one chunk of the plate; Unity makes the convex hull from them.
        static Vector3[] Wrap(List<Vector3> v, List<int[]> tris, List<int> set, Vector3[] top, Vector3[] bot, float t)
        {
            Box b = Fit(v, tris, set, t, 1);
            HashSet<int> used = new HashSet<int>();
            foreach (int i in set) for (int k = 0; k < 3; k++) used.Add(tris[i][k]);
            List<Vector3> pts = new List<Vector3>();
            foreach (int i in used) { pts.Add(top[i]); pts.Add(bot[i]); }

            Vector3 U = b.axis[0] * (1f / Mathf.Max(b.Size(0), 1e-4f)), V = b.axis[1] * (1f / Mathf.Max(b.Size(1), 1e-4f)), W = b.axis[2] * (1f / Mathf.Max(b.Size(2), t));
            List<Vector3> dirs = new List<Vector3> { W, -W };
            for (int d = 0; d < RingPoints; d++)
            {
                float a = (d + 0.5f) * 2f * Mathf.PI / RingPoints;
                Vector3 r = U * Mathf.Cos(a) + V * Mathf.Sin(a);
                dirs.Add(r + W * 0.6f); dirs.Add(r - W * 0.6f);
            }
            HashSet<int> pick = new HashSet<int>();
            foreach (Vector3 d in dirs)
            {
                int best = 0; float far = float.MinValue;
                for (int i = 0; i < pts.Count; i++) { float f = Vector3.Dot(pts[i], d); if (f > far) { far = f; best = i; } }
                pick.Add(best);
            }
            List<Vector3> h = new List<Vector3>();
            foreach (int i in pick) h.Add(pts[i]);
            if (!Solid(h)) return null;
            if ((h.Count & 1) != 0) h.Add(h[0]); // HullMesh wants pairs
            return h.ToArray();
        }

        // Unity can't make a hull from points that all lie in one plane or line.
        static bool Solid(List<Vector3> p)
        {
            if (p.Count < 4) return false;
            Vector3 far = p[0], side = Vector3.zero;
            foreach (Vector3 x in p) if ((x - p[0]).sqrMagnitude > (far - p[0]).sqrMagnitude) far = x;
            Vector3 along = (far - p[0]).normalized;
            foreach (Vector3 x in p) { Vector3 c = Vector3.Cross(along, x - p[0]); if (c.sqrMagnitude > side.sqrMagnitude) side = c; }
            if (side.magnitude < 1e-4f) return false;
            Vector3 n = side.normalized;
            float lo = 0, hi = 0;
            foreach (Vector3 x in p) { float d = Vector3.Dot(x - p[0], n); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
            return hi - lo > 1e-5f;
        }
    }
}
