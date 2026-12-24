// Geometry and topology helpers for the mesh armour part. Pure maths, no KSP state, so it can be unit tested.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BDArmoryProcPanels
{
    public class MeshData
    {
        public List<Vector3> v = new List<Vector3>();
        public List<Vector3> n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int> t = new List<int>();
        public List<int> face = new List<int>(); // BuildShell: which face each triangle comes from
        public int currentFace = -1;
        public List<int[]> middle = new List<int[]>(); // BuildShell: the faces without thickness, as triangles (three vertices, face)
        public int[] same;                             // ...and for each vertex, the first one in the same place

        public Mesh ToMesh(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.indexFormat = Indices(v.Count);
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        // Unity's usual 16-bit indices only reach this many vertices.
        public static IndexFormat Indices(int vertices) { return vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; }
    }

    public static class MeshGeometry
    {
        // ---------- serialisation ----------
        public static List<Vector3> ParseVerts(string s)
        {
            List<Vector3> list = new List<Vector3>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (string item in s.Split(';'))
            {
                string[] c = item.Split(',');
                if (c.Length != 3) continue;
                float x, y, z;
                if (float.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                    && float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                    && float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
                    list.Add(new Vector3(x, y, z));
            }
            return list;
        }

        public static string FormatVerts(List<Vector3> verts)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < verts.Count; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(verts[i].x.ToString("0.#####", CultureInfo.InvariantCulture)).Append(',')
                  .Append(verts[i].y.ToString("0.#####", CultureInfo.InvariantCulture)).Append(',')
                  .Append(verts[i].z.ToString("0.#####", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static List<List<int>> ParseFaces(string s, int vertCount)
        {
            List<List<int>> faces = new List<List<int>>();
            if (string.IsNullOrEmpty(s)) return faces;
            foreach (string item in s.Split(';'))
            {
                List<int> f = new List<int>();
                string[] toks = item.Trim().Split(' ');
                foreach (string tok in toks)
                {
                    int k;
                    if (int.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out k) && k >= 0 && k < vertCount && !f.Contains(k)) f.Add(k);
                }
                if (f.Count >= 3 || (f.Count == 2 && toks.Length == 2)) faces.Add(f); // two corners: an edge without a face
            }
            return faces;
        }

        public static string FormatFaces(List<List<int>> faces)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < faces.Count; i++)
            {
                if (i > 0) sb.Append(';');
                for (int j = 0; j < faces[i].Count; j++)
                {
                    if (j > 0) sb.Append(' ');
                    sb.Append(faces[i][j].ToString(CultureInfo.InvariantCulture));
                }
            }
            return sb.ToString();
        }

        // ---------- faces ----------
        // Newell's method: robust normal for any (even slightly non-planar) polygon. Length = 2 x area.
        public static Vector3 NewellNormal(List<Vector3> p)
        {
            Vector3 n = Vector3.zero;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 a = p[i], b = p[(i + 1) % p.Count];
                n.x += (a.y - b.y) * (a.z + b.z);
                n.y += (a.z - b.z) * (a.x + b.x);
                n.z += (a.x - b.x) * (a.y + b.y);
            }
            return n;
        }

        public static float FaceArea(List<Vector3> p) { return NewellNormal(p).magnitude * 0.5f; }

        // A frame on the face: origin at the centroid, U and V in the plane, N the normal.
        public static bool FaceFrame(List<Vector3> p, out Vector3 o, out Vector3 U, out Vector3 V, out Vector3 N)
        {
            o = Vector3.zero; U = Vector3.zero; V = Vector3.zero; N = Vector3.zero;
            if (p.Count < 3) return false;
            for (int i = 0; i < p.Count; i++) o = o + p[i];
            o = o * (1f / p.Count);
            Vector3 nn = NewellNormal(p);
            if (nn.magnitude < 1e-9f) return false;
            N = nn.normalized;
            // U: the longest direction from the centroid, flattened into the plane
            float best = -1;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 d = p[i] - o;
                d = d - N * Vector3.Dot(d, N);
                if (d.magnitude > best) { best = d.magnitude; U = d; }
            }
            if (best < 1e-9f) return false;
            U = U.normalized;
            V = Vector3.Cross(N, U).normalized;
            return true;
        }

        public static List<Vector2> Project(List<Vector3> p, Vector3 o, Vector3 U, Vector3 V)
        {
            List<Vector2> r = new List<Vector2>(p.Count);
            for (int i = 0; i < p.Count; i++) { Vector3 d = p[i] - o; r.Add(new Vector2(Vector3.Dot(d, U), Vector3.Dot(d, V))); }
            return r;
        }

        public static float Planarity(List<Vector3> p, Vector3 o, Vector3 N)
        {
            float m = 0;
            for (int i = 0; i < p.Count; i++) m = Mathf.Max(m, Mathf.Abs(Vector3.Dot(p[i] - o, N)));
            return m;
        }

        // Picks a vertex order for a new face: the order given if it makes a simple polygon,
        // otherwise the vertices sorted by angle around their centroid in the face plane.
        public static List<int> OrderFace(List<Vector3> verts, List<int> idx)
        {
            List<Vector3> p = new List<Vector3>();
            for (int i = 0; i < idx.Count; i++) p.Add(verts[idx[i]]);
            // The Newell normal cancels out for a crossing (bow-tie) order, so build the frame from the
            // largest cross product of centroid-relative corners instead: it doesn't depend on order.
            Vector3 o = Vector3.zero;
            for (int i = 0; i < p.Count; i++) o = o + p[i];
            o = o * (1f / p.Count);
            Vector3 N = Vector3.zero;
            for (int i = 0; i < p.Count; i++)
                for (int j = i + 1; j < p.Count; j++)
                {
                    Vector3 c = Vector3.Cross(p[i] - o, p[j] - o);
                    if (c.magnitude > N.magnitude) N = c;
                }
            if (N.magnitude < 1e-9f) return new List<int>(idx);
            N = N.normalized;
            Vector3 U = p[0] - o; U = U - N * Vector3.Dot(U, N);
            if (U.magnitude < 1e-9f) U = p[1] - o;
            U = U.normalized;
            Vector3 V = Vector3.Cross(N, U).normalized;
            List<Vector2> flat = Project(p, o, U, V);
            if (ModuleBDProcArmorPanel.IsValidOutline(flat)) return new List<int>(idx);
            List<int> order = new List<int>();
            for (int i = 0; i < idx.Count; i++) order.Add(i);
            order.Sort((a, b) => Mathf.Atan2(flat[a].y, flat[a].x).CompareTo(Mathf.Atan2(flat[b].y, flat[b].x)));
            List<int> result = new List<int>();
            for (int i = 0; i < order.Count; i++) result.Add(idx[order[i]]);
            return result;
        }

        // Adds a thickness-centred prism for one face to md. Planar faces become one prism; a face bent more
        // than planarTolerance is split into its triangles, each extruded along its own normal.
        // tris receives the triangles (as world-space triples) for collider building.
        public static void AppendFace(MeshData md, List<Vector3> p, float thickness, float uvScale, float planarTolerance, List<Vector3[]> tris)
        {
            Vector3 o, U, V, N;
            if (!FaceFrame(p, out o, out U, out V, out N)) return;
            List<Vector2> flat = Project(p, o, U, V);
            List<int> order = new List<int>();
            for (int i = 0; i < flat.Count; i++) order.Add(i);
            if (ModuleBDProcArmorPanel.SignedArea(flat) < 0) { flat.Reverse(); order.Reverse(); }
            List<int> cap = ModuleBDProcArmorPanel.Triangulate(flat);

            if (Planarity(p, o, N) <= planarTolerance)
            {
                AppendPrism(md, flat, cap, -thickness * 0.5f, thickness * 0.5f, o, U, V, N, uvScale);
                if (tris != null)
                    for (int i = 0; i < cap.Count; i += 3)
                        tris.Add(new Vector3[] { p[order[cap[i]]], p[order[cap[i + 1]]], p[order[cap[i + 2]]] });
                return;
            }
            for (int i = 0; i < cap.Count; i += 3)
            {
                List<Vector3> tri = new List<Vector3> { p[order[cap[i]]], p[order[cap[i + 1]]], p[order[cap[i + 2]]] };
                Vector3 to, tu, tv, tn;
                if (!FaceFrame(tri, out to, out tu, out tv, out tn)) continue;
                List<Vector2> tf = Project(tri, to, tu, tv);
                if (ModuleBDProcArmorPanel.SignedArea(tf) < 0) tf.Reverse();
                AppendPrism(md, tf, new List<int> { 0, 1, 2 }, -thickness * 0.5f, thickness * 0.5f, to, tu, tv, tn, uvScale);
                if (tris != null) tris.Add(tri.ToArray());
            }
        }

        // Prism of a CCW 2D polygon (coords along U, V) between heights h0 and h1 along N.
        public static void AppendPrism(MeshData md, List<Vector2> poly, List<int> cap, float h0, float h1, Vector3 o, Vector3 U, Vector3 V, Vector3 N, float uvScale)
        {
            int n = poly.Count;
            for (int c = 0; c < 2; c++)
            {
                float h = c == 0 ? h1 : h0;
                Vector3 normal = c == 0 ? N : -N;
                int start = md.v.Count;
                for (int i = 0; i < n; i++)
                {
                    md.v.Add(o + U * poly[i].x + V * poly[i].y + N * h);
                    md.n.Add(normal);
                    md.uv.Add(new Vector2(poly[i].x * uvScale, poly[i].y * uvScale));
                }
                for (int i = 0; i < cap.Count; i += 3) AddTri(md, start + cap[i], start + cap[i + 1], start + cap[i + 2], normal);
            }
            float run = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n], d = b - a;
                float len = d.magnitude;
                if (len < 1e-6f) continue;
                Vector3 normal = (U * d.y - V * d.x).normalized; // outward for a CCW polygon
                Vector3 pa = o + U * a.x + V * a.y, pb = o + U * b.x + V * b.y;
                int s = md.v.Count;
                md.v.Add(pa + N * h0); md.v.Add(pb + N * h0); md.v.Add(pb + N * h1); md.v.Add(pa + N * h1);
                for (int k = 0; k < 4; k++) md.n.Add(normal);
                float hh = (h1 - h0) * uvScale;
                md.uv.Add(new Vector2(run * uvScale, 0)); md.uv.Add(new Vector2((run + len) * uvScale, 0));
                md.uv.Add(new Vector2((run + len) * uvScale, hh)); md.uv.Add(new Vector2(run * uvScale, hh));
                AddTri(md, s, s + 1, s + 2, normal);
                AddTri(md, s, s + 2, s + 3, normal);
                run += len;
            }
        }

        static void AddTri(MeshData md, int a, int b, int c, Vector3 want)
        {
            Vector3 nrm = Vector3.Cross(md.v[b] - md.v[a], md.v[c] - md.v[a]);
            if (Vector3.Dot(nrm, want) < 0) { int t = b; b = c; c = t; }
            md.t.Add(a); md.t.Add(b); md.t.Add(c);
            md.face.Add(md.currentFace);
        }

        // The face a ray hits first on a BuildShell plate, or -1. distance is in lengths of dir.
        public static int FaceAt(MeshData md, Vector3 origin, Vector3 dir, out float distance)
        {
            distance = float.MaxValue;
            int i = RayHit(md.v, md.t, origin, dir, ref distance);
            return i < 0 ? -1 : md.face[i];
        }

        // The triangle a ray hits first, from either side, if it's closer than distance. Otherwise -1.
        public static int RayHit(IList<Vector3> verts, IList<int> tris, Vector3 origin, Vector3 dir, ref float distance)
        {
            int found = -1;
            for (int i = 0; i < tris.Count / 3; i++)
            {
                Vector3 a = verts[tris[i * 3]], e1 = verts[tris[i * 3 + 1]] - a, e2 = verts[tris[i * 3 + 2]] - a;
                Vector3 p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (det == 0) continue;
                Vector3 s = origin - a, q = Vector3.Cross(s, e1);
                float u = Vector3.Dot(s, p) / det, v = Vector3.Dot(dir, q) / det, d = Vector3.Dot(e2, q) / det;
                if (u < 0 || v < 0 || u + v > 1 || d <= 0 || d >= distance) continue;
                distance = d; found = i;
            }
            return found;
        }

        // ---------- solid shell (no gaps) ----------
        // Turns the whole mesh into one continuous plate, like Blender's Solidify with "even thickness":
        // every face is triangulated, triangles are given a consistent winding across shared edges, and each
        // vertex is pushed +/- thickness/2 along its averaged normal, scaled so the plate keeps its full
        // thickness where faces meet at an angle. Neighbouring faces share their offset corners, so there are
        // no gaps at folds or between faces. Side walls are added only on open (boundary) edges.
        // Sheets that only touch at a corner, or meet at a very sharp fold, get their own offsets there: one offset
        // can't suit both, and sharing it drags the plate away from its vertices.
        // With mergeAngles off, only faces that carry straight on into each other are joined. Every other face is a plate of
        // its own with square edges, as if it were a separate flat panel.
        // hulls receives the points of each convex collider. hitboxes is Hitboxes.Exact, Hitboxes.Flat or the most
        // hulls to make; the visible mesh is the same for all of them.
        public static float BuildShell(List<Vector3> verts, List<List<int>> faces, float thickness, float uvScale,
            MeshData md, List<Vector3[]> hulls, int hitboxes = Hitboxes.Exact, bool mergeAngles = true)
        {
            // 0. vertices in the same place (snapped together but not merged) count as one
            int[] same = md.same = Weld(verts, WeldDistance);

            // 1. triangulate each face in its own plane; remember the face's UV frame
            HashSet<string> made = new HashSet<string>();
            List<int[]> tris = new List<int[]>();
            List<int> faceOf = new List<int>();
            List<Vector3[]> frames = new List<Vector3[]>(); // o, U, V per triangle (for UVs)
            for (int f = 0; f < faces.Count; f++)
            {
                List<Vector3> p = new List<Vector3>();
                for (int j = 0; j < faces[f].Count; j++) p.Add(verts[faces[f][j]]);
                Vector3 o, U, V, N;
                if (!FaceFrame(p, out o, out U, out V, out N)) continue;
                List<Vector2> flat = Project(p, o, U, V);
                List<int> idx = new List<int>(faces[f]);
                if (ModuleBDProcArmorPanel.SignedArea(flat) < 0) { flat.Reverse(); idx.Reverse(); }
                List<int> cap = ModuleBDProcArmorPanel.Triangulate(flat);
                for (int i = 0; i < cap.Count; i += 3)
                {
                    int a = same[idx[cap[i]]], b = same[idx[cap[i + 1]]], c = same[idx[cap[i + 2]]];
                    if (Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]).magnitude < 1e-10f) continue;
                    if (Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), N) < 0) { int t = b; b = c; c = t; }
                    int lo = Math.Min(a, Math.Min(b, c)), hi = Math.Max(a, Math.Max(b, c));
                    if (!made.Add(lo + " " + (a + b + c - lo - hi) + " " + hi)) continue; // two faces on the same corners
                    tris.Add(new[] { a, b, c });
                    faceOf.Add(f);
                    md.middle.Add(new[] { a, b, c, f });
                    frames.Add(new[] { o, U, V });
                }
            }
            if (tris.Count == 0) return 0f;

            int nt = tris.Count;

            // 2. which triangles carry on into each other across an edge. Where more than two meet, the flattest pair does.
            //    A fold sharper than MinFold isn't joined, but gets a bevel (5).
            int[][] next = new int[nt][]; // per triangle and edge: the triangle joined there, or -1
            for (int t = 0; t < nt; t++) next[t] = new[] { -1, -1, -1 };
            List<int[]> sharp = new List<int[]>(); // t, its edge, u, its edge
            List<int[]>[] sharpAt = new List<int[]>[nt]; // the same, by triangle
            foreach (KeyValuePair<long, List<int>> kv in EdgeMap(tris))
            {
                List<int> left = new List<int>(kv.Value);
                while (left.Count > 1)
                {
                    int bi = 0, bj = 1; float best = float.MaxValue;
                    for (int i = 0; i < left.Count; i++)
                        for (int j = i + 1; j < left.Count; j++)
                        {
                            float d = Vector3.Dot(Inward(verts, tris[left[i]], kv.Key), Inward(verts, tris[left[j]], kv.Key));
                            if (d < best) { best = d; bi = i; bj = j; }
                        }
                    int t = left[bi], u = left[bj], te = EdgeIndex(tris[t], kv.Key), ue = EdgeIndex(tris[u], kv.Key);
                    if (best <= (mergeAngles || faceOf[t] == faceOf[u] ? MinFold : FlatFold)) { next[t][te] = u; next[u][ue] = t; }
                    else if (mergeAngles)
                    {
                        int[] s = { t, te, u, ue };
                        sharp.Add(s);
                        (sharpAt[t] ?? (sharpAt[t] = new List<int[]>())).Add(s);
                        (sharpAt[u] ?? (sharpAt[u] = new List<int[]>())).Add(s);
                    }
                    left.RemoveAt(bj); left.RemoveAt(bi);
                }
            }

            // consistent winding: walk across joined edges; a neighbour using the same edge in the same
            // direction is facing the other way, so flip it
            bool[] seen = new bool[nt];
            Queue<int> q = new Queue<int>();
            for (int start = 0; start < nt; start++)
            {
                if (seen[start]) continue;
                seen[start] = true; q.Enqueue(start);
                while (q.Count > 0)
                {
                    int t = q.Dequeue();
                    for (int e = 0; e < 3; e++)
                    {
                        int u = next[t][e];
                        if (u < 0) continue;
                        int a = tris[t][e], b = tris[t][(e + 1) % 3];
                        bool clash = HasDirectedEdge(tris[u], a, b);
                        if (clash && !seen[u])
                        {
                            int tmp = tris[u][1]; tris[u][1] = tris[u][2]; tris[u][2] = tmp;
                            tmp = next[u][0]; next[u][0] = next[u][2]; next[u][2] = tmp; // edges 0 and 2 swap with it
                            if (sharpAt[u] != null)
                                foreach (int[] s in sharpAt[u])
                                {
                                    if (s[0] == u && s[1] != 1) s[1] = 2 - s[1];
                                    if (s[2] == u && s[3] != 1) s[3] = 2 - s[3];
                                }
                        }
                        else if (clash) // a twisted loop (Moebius strip) has to be cut somewhere
                        {
                            next[t][e] = -1; next[u][EdgeIndex(tris[u], EdgeKey(a, b))] = -1;
                            continue;
                        }
                        if (!seen[u]) { seen[u] = true; q.Enqueue(u); }
                    }
                }
            }

            // each group of joined triangles around a vertex gets its own copy of the vertex
            int[] corner = new int[nt * 3];
            for (int i = 0; i < corner.Length; i++) corner[i] = -1;
            List<Vector3> split = new List<Vector3>();
            Stack<int> fan = new Stack<int>();
            for (int i = 0; i < corner.Length; i++)
            {
                if (corner[i] >= 0) continue;
                corner[i] = split.Count; fan.Push(i);
                while (fan.Count > 0)
                {
                    int t = fan.Peek() / 3, k = fan.Pop() % 3, vi = tris[t][k];
                    for (int side = 0; side < 2; side++)
                    {
                        int u = next[t][side == 0 ? k : (k + 2) % 3]; // the two edges at this corner
                        if (u < 0) continue;
                        int c = u * 3 + Array.IndexOf(tris[u], vi);
                        if (corner[c] < 0) { corner[c] = split.Count; fan.Push(c); }
                    }
                }
                split.Add(verts[tris[i / 3][i % 3]]);
            }
            verts = split;
            for (int t = 0; t < nt; t++) for (int k = 0; k < 3; k++) tris[t][k] = corner[t * 3 + k];
            Dictionary<long, List<int>> edgeTris = EdgeMap(tris);

            // 3. triangle normals, areas; vertex offsets
            Vector3[] tn = new Vector3[nt];
            float area = 0;
            Vector3[] vn = new Vector3[verts.Count];
            float[] weight = new float[nt * 3];
            for (int t = 0; t < nt; t++)
            {
                Vector3 c = Vector3.Cross(verts[tris[t][1]] - verts[tris[t][0]], verts[tris[t][2]] - verts[tris[t][0]]);
                area += c.magnitude * 0.5f;
                tn[t] = c.normalized;
                for (int k = 0; k < 3; k++)
                {
                    int vi = tris[t][k];
                    // angle-weighted so a vertex isn't biased by how a face happens to be triangulated
                    Vector3 e1 = verts[tris[t][(k + 1) % 3]] - verts[vi], e2 = verts[tris[t][(k + 2) % 3]] - verts[vi];
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(e1.normalized, e2.normalized), -1f, 1f));
                    weight[t * 3 + k] = ang;
                    vn[vi] = vn[vi] + tn[t] * ang;
                }
            }
            float h = thickness * 0.5f;
            Vector3[] offset = Offsets(verts.Count, tris, tn, weight, vn);
            Vector3[] top = new Vector3[verts.Count], bot = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++) { top[i] = verts[i] + offset[i] * h; bot[i] = verts[i] - offset[i] * h; }

            // 4. top and bottom skins (flat-shaded per triangle, corners shared between triangles)
            for (int t = 0; t < nt; t++)
            {
                Vector3 o = frames[t][0], U = frames[t][1], V = frames[t][2];
                int a = tris[t][0], b = tris[t][1], c = tris[t][2];
                md.currentFace = faceOf[t];
                AddSkinTri(md, top[a], top[b], top[c], tn[t], o, U, V, uvScale);
                AddSkinTri(md, bot[a], bot[c], bot[b], -tn[t], o, U, V, uvScale);
            }

            if (hulls != null && hitboxes == Hitboxes.Flat) Hitboxes.AddFlat(verts, tris, thickness, hulls);
            else if (hulls != null && !MergeHulls(verts, tris, tn, edgeTris, top, bot, hulls, hitboxes == Hitboxes.Exact ? int.MaxValue : hitboxes))
            {
                hulls.Clear();
                Hitboxes.AddSimple(verts, tris, tn, top, bot, thickness, hitboxes, hulls);
            }
            else if (hulls != null && hitboxes != Hitboxes.Exact) hulls.RemoveAll(x => !HullHasVolume(x));

            // 5. side walls on open edges only
            foreach (int[] s in sharp) { md.currentFace = faceOf[s[0]]; AddBevel(md, verts, tris, top, bot, s, uvScale); }
            float run = 0;
            foreach (KeyValuePair<long, List<int>> kv in edgeTris)
            {
                if (kv.Value.Count != 1) continue;
                int t = kv.Value[0];
                int a = -1, b = -1, other = -1;
                for (int e = 0; e < 3; e++)
                {
                    int x = tris[t][e], y = tris[t][(e + 1) % 3];
                    if (EdgeKey(x, y) == kv.Key) { a = x; b = y; other = tris[t][(e + 2) % 3]; }
                }
                Vector3 dir = verts[b] - verts[a];
                float len = dir.magnitude;
                if (len < 1e-7f) continue;
                Vector3 outward = Vector3.Cross(dir, tn[t]).normalized;
                if (Vector3.Dot(outward, verts[a] - verts[other]) < 0) outward = -outward;
                md.currentFace = faceOf[t];
                int s0 = md.v.Count;
                md.v.Add(bot[a]); md.v.Add(bot[b]); md.v.Add(top[b]); md.v.Add(top[a]);
                for (int k = 0; k < 4; k++) md.n.Add(outward);
                float hh = (top[a] - bot[a]).magnitude * uvScale;
                md.uv.Add(new Vector2(run * uvScale, 0)); md.uv.Add(new Vector2((run + len) * uvScale, 0));
                md.uv.Add(new Vector2((run + len) * uvScale, hh)); md.uv.Add(new Vector2(run * uvScale, hh));
                AddTri(md, s0, s0 + 1, s0 + 2, outward);
                AddTri(md, s0, s0 + 2, s0 + 3, outward);
                run += len;
            }
            return area;
        }


        // The two sides of a fold are joined unless the angle between them is under 60 degrees (its cosine is this). Beyond
        // that a pointed corner would stick out more than the plate's thickness.
        const float MinFold = 0.501f;
        const float FlatFold = -0.99996f; // within half a degree of flat
        public const float WeldDistance = 1e-4f; // metres

        // For each vertex, the first one in the same place (itself if there's none).
        static int[] Weld(List<Vector3> v, float distance)
        {
            int[] order = new int[v.Count], same = new int[v.Count];
            for (int i = 0; i < order.Length; i++) { order[i] = i; same[i] = i; }
            Array.Sort(order, (a, b) => v[a].x != v[b].x ? v[a].x.CompareTo(v[b].x) : a.CompareTo(b));
            // the ones kept so far, by grid cell; anything within reach is in the same cell or one next to it
            Dictionary<Cell, List<int>> kept = new Dictionary<Cell, List<int>>();
            for (int i = 0; i < order.Length; i++)
            {
                Vector3 p = v[order[i]];
                Cell c = new Cell { x = (long)Math.Floor(p.x / (double)distance), y = (long)Math.Floor(p.y / (double)distance), z = (long)Math.Floor(p.z / (double)distance) };
                int first = int.MaxValue; // place in the order of the earliest one within reach
                List<int> l;
                for (int n = 0; n < 27; n++)
                {
                    if (!kept.TryGetValue(new Cell { x = c.x + n % 3 - 1, y = c.y + n / 3 % 3 - 1, z = c.z + n / 9 - 1 }, out l)) continue;
                    foreach (int k in l) if (k < first && (p - v[order[k]]).magnitude <= distance) first = k;
                }
                if (first != int.MaxValue) { same[order[i]] = order[first]; continue; }
                if (!kept.TryGetValue(c, out l)) { l = new List<int>(1); kept[c] = l; }
                l.Add(i);
            }
            return same;
        }

        struct Cell : IEquatable<Cell>
        {
            public long x, y, z;
            public bool Equals(Cell o) { return x == o.x && y == o.y && z == o.z; }
            public override bool Equals(object o) { return o is Cell && Equals((Cell)o); }
            public override int GetHashCode() { return (int)(x * 73856093L ^ y * 19349663L ^ z * 83492791L); }
        }

        static Dictionary<long, List<int>> EdgeMap(List<int[]> tris)
        {
            Dictionary<long, List<int>> map = new Dictionary<long, List<int>>(PickedItems.ByEdge);
            for (int t = 0; t < tris.Count; t++)
                for (int e = 0; e < 3; e++)
                {
                    long key = EdgeKey(tris[t][e], tris[t][(e + 1) % 3]);
                    List<int> l;
                    if (!map.TryGetValue(key, out l)) { l = new List<int>(); map[key] = l; }
                    l.Add(t);
                }
            return map;
        }

        static int EdgeIndex(int[] tri, long key)
        {
            for (int e = 0; e < 3; e++) if (EdgeKey(tri[e], tri[(e + 1) % 3]) == key) return e;
            return -1;
        }

        // Unit vector in the triangle, square to the edge, pointing away from it.
        static Vector3 Inward(List<Vector3> v, int[] tri, long key)
        {
            int e = EdgeIndex(tri, key);
            Vector3 a = v[tri[e]], d = (v[tri[(e + 1) % 3]] - a).normalized, c = v[tri[(e + 2) % 3]] - a;
            return (c - d * Vector3.Dot(c, d)).normalized;
        }

        // How far each vertex moves per metre of half thickness: the point that lies 1 m out from every triangle around it,
        // or as close to that as possible when there are more than three directions.
        static Vector3[] Offsets(int count, List<int[]> tris, Vector3[] tn, float[] weight, Vector3[] vn)
        {
            double[][] m = new double[count][]; // xx yy zz xy xz yz, then the right-hand side
            for (int i = 0; i < count; i++) { m[i] = new double[9]; vn[i] = vn[i].normalized; }
            for (int t = 0; t < tris.Count; t++)
                for (int k = 0; k < 3; k++)
                {
                    double[] a = m[tris[t][k]];
                    Vector3 n = tn[t];
                    double w = weight[t * 3 + k], r = w * (1 - Vector3.Dot(n, vn[tris[t][k]])); // what the average normal leaves over
                    a[0] += w * n.x * n.x; a[1] += w * n.y * n.y; a[2] += w * n.z * n.z;
                    a[3] += w * n.x * n.y; a[4] += w * n.x * n.z; a[5] += w * n.y * n.z;
                    a[6] += r * n.x; a[7] += r * n.y; a[8] += r * n.z;
                }
            Vector3[] offset = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                double[] a = m[i];
                double e = 1e-4 * (a[0] + a[1] + a[2]) + 1e-12; // keeps it from sliding along a flat plate
                double xx = a[0] + e, yy = a[1] + e, zz = a[2] + e, xy = a[3], xz = a[4], yz = a[5];
                double c0 = yy * zz - yz * yz, c1 = xz * yz - xy * zz, c2 = xy * yz - xz * yy;
                double det = xx * c0 + xy * c1 + xz * c2;
                Vector3 d = new Vector3(
                    (float)((c0 * a[6] + c1 * a[7] + c2 * a[8]) / det),
                    (float)((c1 * a[6] + (xx * zz - xz * xz) * a[7] + (xy * xz - xx * yz) * a[8]) / det),
                    (float)((c2 * a[6] + (xy * xz - xx * yz) * a[7] + (xx * yy - xy * xy) * a[8]) / det));
                offset[i] = vn[i] + d;
                if (offset[i].magnitude > 4f) offset[i] = offset[i].normalized * 4f;
            }
            return offset;
        }

        // Fills the notch on the outside of a sharp fold, between the two plates' square edges.
        static void AddBevel(MeshData md, List<Vector3> v, List<int[]> tris, Vector3[] top, Vector3[] bot, int[] s, float uvScale)
        {
            int[] t = tris[s[0]], u = tris[s[2]];
            int a = t[s[1]], b = t[(s[1] + 1) % 3], c = u[s[3]], d = u[(s[3] + 1) % 3];
            if ((v[a] - v[c]).magnitude > (v[a] - v[d]).magnitude) { int tmp = c; c = d; d = tmp; }
            Vector3 into = Inward(v, t, EdgeKey(a, b)) + Inward(v, u, EdgeKey(c, d));
            Vector3 other = Inward(v, u, EdgeKey(c, d)), mine = Inward(v, t, EdgeKey(a, b));
            // the outer corners of each plate are the ones facing away from the other plate
            Vector3 n = Vector3.Cross(mine, v[b] - v[a]).normalized;
            if (Vector3.Dot(n, other) > 0) n = -n;
            Vector3 k = Vector3.Cross(other, v[b] - v[a]).normalized;
            if (Vector3.Dot(k, mine) > 0) k = -k;
            Vector3 pa = Vector3.Dot(top[a] - v[a], n) > 0 ? top[a] : bot[a], pb = Vector3.Dot(top[b] - v[b], n) > 0 ? top[b] : bot[b];
            Vector3 qa = Vector3.Dot(top[c] - v[c], k) > 0 ? top[c] : bot[c], qb = Vector3.Dot(top[d] - v[d], k) > 0 ? top[d] : bot[d];
            Vector3 along = (v[b] - v[a]).normalized, outward = -into.normalized;
            AddSkinTri(md, pa, pb, qb, outward, pa, along, Vector3.Cross(outward, along), uvScale);
            AddSkinTri(md, pa, qb, qa, outward, pa, along, Vector3.Cross(outward, along), uvScale);
            AddSkinTri(md, v[a], pa, qa, -along, v[a], outward, Vector3.Cross(along, outward), uvScale);
            AddSkinTri(md, v[b], pb, qb, along, v[b], outward, Vector3.Cross(along, outward), uvScale);
            // and its hidden sides, against the plates, so that the plate stays closed
            AddSkinTri(md, v[a], v[b], pb, mine, v[a], along, n, uvScale); AddSkinTri(md, v[a], pb, pa, mine, v[a], along, n, uvScale);
            AddSkinTri(md, v[a], v[b], qb, other, v[a], along, k, uvScale); AddSkinTri(md, v[a], qb, qa, other, v[a], along, k, uvScale);
        }

        // Collision hulls for the shell. Neighbouring triangles that lie in one plane are merged while their
        // union stays convex, so a flat or gently subdivided plate gets a handful of colliders instead of one
        // per triangle (KSP pairs up every collider on a vessel at launch, so thousands of them stall loading).
        const int MaxHullCorners = 60;
        // Gives up and returns false once there are more than limit hulls.
        static bool MergeHulls(List<Vector3> verts, List<int[]> tris, Vector3[] tn, Dictionary<long, List<int>> edgeTris,
            Vector3[] top, Vector3[] bot, List<Vector3[]> hulls, int limit)
        {
            int nt = tris.Count;
            int[] owner = new int[nt];
            for (int t = 0; t < nt; t++) owner[t] = -1;
            for (int seed = 0; seed < nt; seed++)
            {
                if (owner[seed] >= 0) continue;
                Vector3 n = tn[seed];
                if (n == Vector3.zero) continue;
                Vector3 o = verts[tris[seed][0]];
                Vector3 U = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 V = Vector3.Cross(n, U);
                float span = 0;
                List<int> cluster = new List<int> { seed };
                float sumArea = TriArea(verts, tris[seed]);
                owner[seed] = seed;
                List<int> hull = Hull2D(new HashSet<int>(tris[seed]), verts, o, U, V);
                Queue<int> q = new Queue<int>(); q.Enqueue(seed);
                while (q.Count > 0)
                {
                    int t = q.Dequeue();
                    for (int e = 0; e < 3; e++)
                    {
                        List<int> nb;
                        if (!edgeTris.TryGetValue(EdgeKey(tris[t][e], tris[t][(e + 1) % 3]), out nb)) continue;
                        foreach (int u in nb)
                        {
                            if (owner[u] >= 0 || tn[u] == Vector3.zero) continue;
                            if (Vector3.Dot(tn[u], n) < 0.9999f) continue;
                            bool flat = true;
                            for (int k = 0; k < 3; k++)
                            {
                                Vector3 d = verts[tris[u][k]] - o;
                                span = Mathf.Max(span, d.magnitude);
                                if (Mathf.Abs(Vector3.Dot(d, n)) > 1e-4f + span * 1e-4f) { flat = false; break; }
                            }
                            if (!flat) continue;
                            HashSet<int> tryPts = new HashSet<int>(hull);
                            for (int k = 0; k < 3; k++) tryPts.Add(tris[u][k]);
                            List<int> tryHull = Hull2D(tryPts, verts, o, U, V);
                            float tryArea = sumArea + TriArea(verts, tris[u]);
                            float hullArea = PolyArea(tryHull, verts, o, U, V);
                            if (tryHull.Count > MaxHullCorners || hullArea > tryArea * 1.001f + 1e-7f) continue; // not convex together
                            owner[u] = seed; cluster.Add(u); hull = tryHull; sumArea = tryArea;
                            q.Enqueue(u);
                        }
                    }
                }
                if (hull.Count < 3) continue;
                Vector3[] h = new Vector3[hull.Count * 2];
                for (int i = 0; i < hull.Count; i++) { h[i] = top[hull[i]]; h[hull.Count + i] = bot[hull[i]]; }
                hulls.Add(h);
                if (hulls.Count > limit) return false;
            }
            return true;
        }

        // The corners of a flat plate's middle plane, from all the points of its model, or null if it isn't flat across normal.
        public static List<Vector3> FlatOutline(List<Vector3> points, Vector3 normal)
        {
            if (points.Count < 3) return null;
            Vector3 n = normal.normalized;
            Vector3 U = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, V = Vector3.Cross(n, U);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (Vector3 p in points) { float d = Vector3.Dot(p, n); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
            HashSet<int> all = new HashSet<int>(), top = new HashSet<int>(), bottom = new HashSet<int>();
            for (int i = 0; i < points.Count; i++)
            {
                float d = Vector3.Dot(points[i], n);
                all.Add(i);
                if (d >= hi - (hi - lo) * 0.05f) top.Add(i);
                if (d <= lo + (hi - lo) * 0.05f) bottom.Add(i);
            }
            List<int> hull = Hull2D(all, points, Vector3.zero, U, V);
            float area = Area(hull, points, U, V);
            // on a curved or wedge-shaped plate, the top or the bottom is smaller than the whole
            if (area < 1e-8f || Area(Hull2D(top, points, Vector3.zero, U, V), points, U, V) < area * 0.99f
                || Area(Hull2D(bottom, points, Vector3.zero, U, V), points, U, V) < area * 0.99f) return null;

            List<Vector3> c = new List<Vector3>();
            foreach (int i in hull) c.Add(points[i] + n * ((lo + hi) * 0.5f - Vector3.Dot(points[i], n)));
            float tiny = Mathf.Min(1e-3f, Mathf.Sqrt(area) * 1e-2f);
            for (int i = 0; i < c.Count && c.Count > 3;) // points along a straight side, or doubled by rounding
            {
                Vector3 a = c[(i + c.Count - 1) % c.Count], b = c[(i + 1) % c.Count];
                if (Vector3.Cross(c[i] - a, b - a).magnitude <= tiny * (b - a).magnitude) { c.RemoveAt(i); i = Mathf.Max(i - 1, 0); }
                else i++;
            }
            return c;
        }

        static float Area(List<int> hull, List<Vector3> v, Vector3 U, Vector3 V)
        {
            return hull == null || hull.Count < 3 ? 0f : Mathf.Abs(PolyArea(hull, v, Vector3.zero, U, V));
        }

        static float TriArea(List<Vector3> v, int[] t) { return Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).magnitude * 0.5f; }

        static float PolyArea(List<int> h, List<Vector3> v, Vector3 o, Vector3 U, Vector3 V)
        {
            float a = 0;
            for (int i = 0; i < h.Count; i++)
            {
                Vector3 p = v[h[i]] - o, q = v[h[(i + 1) % h.Count]] - o;
                a += Vector3.Dot(p, U) * Vector3.Dot(q, V) - Vector3.Dot(q, U) * Vector3.Dot(p, V);
            }
            return Mathf.Abs(a) * 0.5f;
        }

        // Convex hull (monotone chain) of vertex indices projected on the plane (o, U, V), counter-clockwise, no collinear points.
        static List<int> Hull2D(HashSet<int> ids, List<Vector3> v, Vector3 o, Vector3 U, Vector3 V)
        {
            List<int> p = new List<int>(ids);
            Dictionary<int, Vector2> pos = new Dictionary<int, Vector2>();
            foreach (int i in p) pos[i] = new Vector2(Vector3.Dot(v[i] - o, U), Vector3.Dot(v[i] - o, V));
            // drop points sitting on top of each other
            p.Sort((a, b) => pos[a].x != pos[b].x ? pos[a].x.CompareTo(pos[b].x) : pos[a].y.CompareTo(pos[b].y));
            List<int> u = new List<int>();
            for (int i = 0; i < p.Count; i++)
                if (u.Count == 0 || (pos[p[i]] - pos[u[u.Count - 1]]).sqrMagnitude > 1e-12f) u.Add(p[i]);
            p = u;
            if (p.Count < 3) return p;
            List<int> h = new List<int>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int ii = 0; ii < p.Count; ii++)
                {
                    int i = pass == 0 ? p[ii] : p[p.Count - 1 - ii];
                    while (h.Count >= start + 2)
                    {
                        Vector2 a = pos[h[h.Count - 2]], b = pos[h[h.Count - 1]], c = pos[i];
                        if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) > 1e-10f) break;
                        h.RemoveAt(h.Count - 1);
                    }
                    h.Add(i);
                }
                h.RemoveAt(h.Count - 1);
            }
            return h;
        }

        static long EdgeKey(int a, int b) { return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; }

        static bool HasDirectedEdge(int[] tri, int a, int b)
        {
            for (int e = 0; e < 3; e++) if (tri[e] == a && tri[(e + 1) % 3] == b) return true;
            return false;
        }

        static void AddSkinTri(MeshData md, Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector3 o, Vector3 U, Vector3 V, float uvScale)
        {
            int s0 = md.v.Count;
            md.v.Add(a); md.v.Add(b); md.v.Add(c);
            for (int k = 0; k < 3; k++) md.n.Add(n);
            md.uv.Add(new Vector2(Vector3.Dot(a - o, U) * uvScale, Vector3.Dot(a - o, V) * uvScale));
            md.uv.Add(new Vector2(Vector3.Dot(b - o, U) * uvScale, Vector3.Dot(b - o, V) * uvScale));
            md.uv.Add(new Vector2(Vector3.Dot(c - o, U) * uvScale, Vector3.Dot(c - o, V) * uvScale));
            AddTri(md, s0, s0 + 1, s0 + 2, n);
        }

        // False for a collapsed hull (zero-area triangle or no thickness): Unity's convex hull builder
        // fails on those, and there is nothing there to hit anyway.
        public static bool HullHasVolume(Vector3[] p)
        {
            if (p == null || p.Length < 6 || (p.Length & 1) != 0) return false;
            int k = p.Length / 2;
            Vector3 cr = Vector3.zero;
            for (int i = 1; i + 1 < k; i++) cr = cr + Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]);
            float area = cr.magnitude * 0.5f;
            float edge = 0;
            for (int i = 0; i < k; i++) edge = Mathf.Max(edge, (p[(i + 1) % k] - p[i]).magnitude);
            float thick = (p[0] - p[k]).magnitude;
            // area must be more than a hair-thin sliver relative to its longest side, and the plate must have thickness
            return area > 1e-6f && edge > 1e-4f && area / edge > 1e-4f && thick > 1e-5f;
        }

        // A convex collider mesh from 2k hull points (top polygon, then bottom polygon in the same order).
        public static MeshData HullMesh(Vector3[] p)
        {
            MeshData md = new MeshData();
            md.v.AddRange(p);
            int k = p.Length / 2;
            for (int i = 0; i < p.Length; i++) { md.n.Add(Vector3.up); md.uv.Add(Vector2.zero); }
            // prism over a convex polygon: top fan, bottom fan, side quads (Unity cooks the hull from the points anyway)
            for (int i = 1; i + 1 < k; i++) { md.t.Add(0); md.t.Add(i); md.t.Add(i + 1); md.t.Add(k); md.t.Add(k + i + 1); md.t.Add(k + i); }
            for (int i = 0; i < k; i++)
            {
                int j = (i + 1) % k;
                md.t.Add(i); md.t.Add(k + i); md.t.Add(k + j);
                md.t.Add(i); md.t.Add(k + j); md.t.Add(j);
            }
            return md;
        }

        // ---------- topology edits ----------
        // Removes the selected vertices and every face that used one of them; returns the index remap (-1 = removed).
        public static int[] DeleteVerts(List<Vector3> verts, List<List<int>> faces, HashSet<int> sel)
        {
            int[] map = new int[verts.Count];
            List<Vector3> kept = new List<Vector3>();
            for (int i = 0; i < verts.Count; i++)
            {
                if (sel.Contains(i)) map[i] = -1;
                else { map[i] = kept.Count; kept.Add(verts[i]); }
            }
            for (int f = faces.Count - 1; f >= 0; f--)
            {
                bool drop = false;
                for (int j = 0; j < faces[f].Count; j++) if (map[faces[f][j]] < 0) { drop = true; break; }
                if (drop) { faces.RemoveAt(f); continue; }
                for (int j = 0; j < faces[f].Count; j++) faces[f][j] = map[faces[f][j]];
            }
            verts.Clear(); verts.AddRange(kept);
            return map;
        }

        // Deletes faces. Their vertices stay, and so do their edges, as loose ones.
        public static int DeleteFaces(List<List<int>> faces, Predicate<List<int>> which)
        {
            List<List<int>> removed = faces.FindAll(f => f.Count > 2 && which(f));
            faces.RemoveAll(new HashSet<List<int>>(removed).Contains);
            KeepEdges(faces, removed, null);
            return removed.Count;
        }

        // Deletes edges, along with the faces on them. The vertices stay, and so do the other edges of those faces,
        // as loose ones. Returns the number of edges deleted.
        public static int DeleteEdges(List<List<int>> faces, Func<int, int, bool> which)
        {
            HashSet<long> edges = new HashSet<long>(PickedItems.ByEdge);
            List<List<int>> removed = new List<List<int>>();
            for (int f = 0; f < faces.Count; f++)
            {
                bool hit = false;
                for (int j = 0; j < faces[f].Count; j++)
                {
                    int a = faces[f][j], b = faces[f][(j + 1) % faces[f].Count];
                    if (!which(a, b)) continue;
                    edges.Add(PickedItems.EdgeKey(a, b));
                    hit = true;
                }
                if (hit) removed.Add(faces[f]);
            }
            faces.RemoveAll(new HashSet<List<int>>(removed).Contains);
            KeepEdges(faces, removed, which);
            return edges.Count;
        }

        // Adds the edges of removed faces that no other face has, except the deleted ones.
        static void KeepEdges(List<List<int>> faces, List<List<int>> removed, Func<int, int, bool> deleted)
        {
            HashSet<long> have = PickedItems.EdgeKeys(faces.ConvertAll(f => f.ToArray()));
            foreach (List<int> face in removed)
                for (int j = 0; j < face.Count; j++)
                {
                    int a = face[j], b = face[(j + 1) % face.Count];
                    if (deleted != null && deleted(a, b)) continue;
                    if (have.Add(EdgeKey(a, b))) faces.Add(new List<int> { a, b });
                }
        }

        // Blender-style extrude: duplicates the selected vertices and joins each selected edge (two selected
        // vertices next to each other in a face) to its copy with a new quad. Returns the new vertices' indices.
        public static List<int> Extrude(List<Vector3> verts, List<List<int>> faces, List<int> sel)
        {
            Dictionary<int, int> copy = new Dictionary<int, int>();
            for (int i = 0; i < sel.Count; i++) { copy[sel[i]] = verts.Count; verts.Add(verts[sel[i]]); }
            HashSet<long> done = new HashSet<long>(PickedItems.ByEdge);
            int faceCount = faces.Count;
            for (int f = 0; f < faceCount; f++)
            {
                List<int> face = faces[f];
                for (int j = 0; j < face.Count; j++)
                {
                    int a = face[j], b = face[(j + 1) % face.Count];
                    if (!copy.ContainsKey(a) || !copy.ContainsKey(b)) continue;
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!done.Add(key)) continue;
                    faces.Add(new List<int> { b, a, copy[a], copy[b] });
                }
            }
            // loose edges that were extruded are sides of the new faces now
            faces.RemoveAll(e => e.Count == 2 && copy.ContainsKey(e[0]) && copy.ContainsKey(e[1]));
            List<int> result = new List<int>();
            for (int i = 0; i < sel.Count; i++) result.Add(copy[sel[i]]);
            return result;
        }

        public static bool HasEdge(List<List<int>> faces, int a, int b)
        {
            for (int f = 0; f < faces.Count; f++)
                for (int j = 0; j < faces[f].Count; j++)
                {
                    int x = faces[f][j], y = faces[f][(j + 1) % faces[f].Count];
                    if ((x == a && y == b) || (x == b && y == a)) return true;
                }
            return false;
        }

        // Adds a face. Loose edges along its sides become part of it.
        public static void AddFace(List<List<int>> faces, List<int> face)
        {
            List<List<int>> self = new List<List<int>> { face };
            faces.RemoveAll(e => e.Count == 2 && HasEdge(self, e[0], e[1]));
            faces.Add(face);
        }

        // Merges the selected vertices into one at their centroid; faces left with < 3 corners are dropped.
        public static int Merge(List<Vector3> verts, List<List<int>> faces, List<int> sel)
        {
            if (sel.Count < 2) return sel.Count == 1 ? sel[0] : -1;
            Vector3 c = Vector3.zero;
            for (int i = 0; i < sel.Count; i++) c = c + verts[sel[i]];
            c = c * (1f / sel.Count);
            int keep = sel[0];
            verts[keep] = c;
            HashSet<int> others = new HashSet<int>();
            for (int i = 1; i < sel.Count; i++) others.Add(sel[i]);
            for (int f = faces.Count - 1; f >= 0; f--)
            {
                List<int> nf = new List<int>();
                for (int j = 0; j < faces[f].Count; j++)
                {
                    int k = others.Contains(faces[f][j]) ? keep : faces[f][j];
                    if (nf.Count == 0 || nf[nf.Count - 1] != k) nf.Add(k);
                }
                while (nf.Count > 1 && nf[0] == nf[nf.Count - 1]) nf.RemoveAt(nf.Count - 1);
                HashSet<int> uniq = new HashSet<int>(nf);
                if (uniq.Count < Math.Min(3, faces[f].Count)) faces.RemoveAt(f); else faces[f] = nf;
            }
            int[] map = DeleteVerts(verts, faces, others);
            return map[keep];
        }

        // Makes one vertex of every group in the same place, and drops what that leaves empty or doubled. Returns how many
        // vertices went.
        public static int MergeSamePlace(List<Vector3> verts, List<List<int>> faces, float distance = WeldDistance)
        {
            int[] same = Weld(verts, distance);
            HashSet<int> extra = new HashSet<int>();
            for (int i = 0; i < same.Length; i++) if (same[i] != i) extra.Add(i);
            if (extra.Count == 0) return 0;

            List<List<int>> old = new List<List<int>>(faces);
            faces.Clear();
            HashSet<string> made = new HashSet<string>();
            for (int pass = 0; pass < 2; pass++) // faces first: an edge that's now part of one isn't needed
                for (int f = 0; f < old.Count; f++)
                {
                    if (old[f].Count > 2 != (pass == 0)) continue;
                    List<int> nf = new List<int>();
                    for (int j = 0; j < old[f].Count; j++)
                    {
                        int k = same[old[f][j]];
                        if (nf.Count == 0 || nf[nf.Count - 1] != k) nf.Add(k);
                    }
                    while (nf.Count > 1 && nf[0] == nf[nf.Count - 1]) nf.RemoveAt(nf.Count - 1);
                    List<int> key = new List<int>(new HashSet<int>(nf));
                    if (key.Count < Math.Min(3, old[f].Count)) continue;
                    if (pass == 1 && HasEdge(faces, nf[0], nf[1])) continue;
                    key.Sort();
                    if (made.Add(string.Join(" ", key))) faces.Add(nf);
                }
            DeleteVerts(verts, faces, extra);
            return extra.Count;
        }

        // ---------- symmetry ----------
        // Mirror symmetry: KSP places the two parts as reflections across the plane halfway between them,
        // perpendicular to the line joining them. Reflecting each vertex across that plane (in world space)
        // gives the counterpart's true mirror image, however KSP rotated the counterpart.
        public static Vector3 ReflectAcross(Vector3 w, Vector3 planePoint, Vector3 planeNormal)
        {
            Vector3 n = planeNormal.normalized;
            return w - n * (2f * Vector3.Dot(w - planePoint, n));
        }

        public static List<Vector3> MirrorVerts(List<Vector3> verts, Func<Vector3, Vector3> toWorldA, Func<Vector3, Vector3> toLocalB, Vector3 posA, Vector3 posB)
        {
            Vector3 d = posB - posA;
            if (d.magnitude < 1e-4f) return new List<Vector3>(verts); // both on the mirror plane: nothing to reflect
            Vector3 mid = (posA + posB) * 0.5f;
            List<Vector3> r = new List<Vector3>(verts.Count);
            for (int i = 0; i < verts.Count; i++) r.Add(toLocalB(ReflectAcross(toWorldA(verts[i]), mid, d)));
            return r;
        }

        // Free-move vertex snap: of the selected vertices (after the unsnapped move), the one nearest the
        // target is put exactly on it; returns the move that does that.
        public static Vector3 FreeSnapDelta(List<Vector3> start, List<int> sel, Vector3 move, Vector3 target)
        {
            float best = float.MaxValue;
            Vector3 result = move;
            for (int k = 0; k < sel.Count; k++)
            {
                Vector3 moved = start[sel[k]] + move;
                float d = (moved - target).magnitude;
                if (d < best) { best = d; result = target - start[sel[k]]; }
            }
            return result;
        }

        // ---------- gizmo maths ----------
        // Parameter s of the point on the axis line P + s*A closest to the ray ro + t*rd.
        // ok is false when the axis points straight at the camera (no stable answer).
        public static float ClosestOnAxis(Vector3 P, Vector3 A, Vector3 ro, Vector3 rd, out bool ok)
        {
            Vector3 a = A.normalized, d = rd.normalized, w = P - ro;
            float b = Vector3.Dot(a, d), denom = 1f - b * b;
            ok = denom > 1e-4f;
            if (!ok) return 0f;
            return (b * Vector3.Dot(d, w) - Vector3.Dot(a, w)) / denom;
        }

        // Screen-space distance from point m to the segment a-b.
        public static float PointSegment2D(Vector2 m, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = Vector2.Dot(ab, ab);
            float t = l2 < 1e-9f ? 0 : Mathf.Clamp(Vector2.Dot(m - a, ab) / l2, 0f, 1f);
            return (m - (a + ab * t)).magnitude;
        }
    }
}
