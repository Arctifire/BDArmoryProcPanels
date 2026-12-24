using System;
using System.Collections.Generic;

namespace BDArmoryProcPanels
{
    // What clicks select in the vertex mode.
    public enum SelectKind { Vertex, Edge, Face }

    // The vertices, edges or faces that were clicked to make a mesh panel's selection. The selection itself is only
    // vertices, and that isn't enough to tell which edges were clicked: two opposite sides of a square have all four
    // of its corners.
    public class PickedItems
    {
        // An edge key's own hash is its two vertices xor'ed, which is the same for most edges of a regular mesh.
        class KeyHash : IEqualityComparer<long>
        {
            public bool Equals(long a, long b) { return a == b; }
            public int GetHashCode(long k) { return (int)((ulong)k * 0x9E3779B97F4A7C15UL >> 32); }
        }
        public static readonly IEqualityComparer<long> ByEdge = new KeyHash();

        readonly List<int[]> items = new List<int[]>();
        readonly HashSet<int> made = new HashSet<int>(); // the selection these items made

        // Every item of that kind whose vertices are all selected.
        public static List<int[]> Within(SelectKind kind, List<List<int>> faces, List<int> selection)
        {
            List<int[]> found = new List<int[]>();
            if (kind == SelectKind.Vertex)
            {
                for (int i = 0; i < selection.Count; i++) found.Add(new[] { selection[i] });
                return found;
            }
            HashSet<int> sel = new HashSet<int>(selection);
            HashSet<long> seen = new HashSet<long>(ByEdge);
            for (int f = 0; f < faces.Count; f++)
            {
                List<int> face = faces[f];
                if (kind == SelectKind.Face)
                {
                    if (face.Count > 2 && sel.IsSupersetOf(face)) found.Add(face.ToArray());
                    continue;
                }
                for (int j = 0; j < face.Count; j++)
                {
                    int a = face[j], b = face[(j + 1) % face.Count];
                    if (sel.Contains(a) && sel.Contains(b) && seen.Add(EdgeKey(a, b))) found.Add(new[] { a, b });
                }
            }
            return found;
        }

        // The clicked items. If something other than a click changed the selection since, all of that kind within it.
        public List<int[]> Selected(SelectKind kind, List<List<int>> faces, List<int> selection)
        {
            return made.SetEquals(selection) ? items : Within(kind, faces, selection);
        }

        // Selects an item. With add, it's added, or taken off if it was selected.
        public void Click(int[] ids, bool add, SelectKind kind, List<List<int>> faces, List<int> selection)
        {
            List<int[]> now = add ? new List<int[]>(Selected(kind, faces, selection)) : new List<int[]>();
            HashSet<int> set = new HashSet<int>(ids);
            if (now.RemoveAll(set.SetEquals) == 0) now.Add(ids);
            Set(now, selection);
        }

        // Makes these items the selection.
        public void Set(List<int[]> to, List<int> selection)
        {
            if (to != items) { items.Clear(); items.AddRange(to); }
            made.Clear();
            for (int i = 0; i < items.Count; i++) made.UnionWith(items[i]);
            // the order they were clicked in is the order a new face goes round
            selection.RemoveAll(v => !made.Contains(v));
            HashSet<int> had = new HashSet<int>(selection);
            for (int i = 0; i < items.Count; i++)
                for (int j = 0; j < items[i].Length; j++)
                    if (had.Add(items[i][j])) selection.Add(items[i][j]);
        }

        public static long EdgeKey(int a, int b) { return ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b); }

        // The edges that are items, or sides of them.
        public static HashSet<long> EdgeKeys(List<int[]> of)
        {
            HashSet<long> keys = new HashSet<long>(ByEdge);
            for (int i = 0; i < of.Count; i++)
                for (int j = 0; j < of[i].Length; j++) keys.Add(EdgeKey(of[i][j], of[i][(j + 1) % of[i].Length]));
            return keys;
        }

        public static string FaceKey(IEnumerable<int> face)
        {
            List<int> f = new List<int>(face);
            f.Sort();
            return string.Join(" ", f.ConvertAll(v => v.ToString()).ToArray());
        }
    }
}
