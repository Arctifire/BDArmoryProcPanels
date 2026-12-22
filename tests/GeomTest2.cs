using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using BDArmoryProcPanels;

static class GeomTest2
{
    static int fails = 0;
    static void Check(bool ok, string what) { if (!ok) { fails++; Console.WriteLine("FAIL: " + what); } else Console.WriteLine("ok   " + what); }
    static T Call<T>(object o, string name, params object[] a) { return (T)o.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, a); }
    static void CallV(object o, string name) { o.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, null); }
    static void SetPriv(object o, string name, object v) { o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(o, v); }
    static float Area(List<Vector2> o) { return Math.Abs(ModuleBDProcArmorPanel.SignedArea(o)); }

    static void CheckMesh(string label, List<Vector2> o, float y0, float y1)
    {
        var tris = ModuleBDProcArmorPanel.Triangulate(o);
        float triArea = 0;
        for (int i = 0; i < tris.Count; i += 3)
            triArea += Math.Abs(ModuleBDProcArmorPanel.SignedArea(new List<Vector2> { o[tris[i]], o[tris[i + 1]], o[tris[i + 2]] }));
        Check(Math.Abs(triArea - Area(o)) < 1e-3, label + ": triangulation covers exactly the outline (" + triArea.ToString("F3") + " vs " + Area(o).ToString("F3") + ")");
        Mesh m = ModuleBDProcArmorPanel.BuildPrism(o, tris, y0, y1, 1f);
        int bad = 0;
        for (int i = 0; i < m.T.Count; i += 3)
        {
            Vector3 a = m.V[m.T[i]], b = m.V[m.T[i + 1]], c = m.V[m.T[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), m.N[m.T[i]]) <= 0) bad++;
        }
        Check(bad == 0, label + ": all " + m.T.Count / 3 + " triangles face the right way");
    }

    static void Main()
    {
        // ---- freeform quad, moved corner ----
        var q = new ModuleBDProcArmorPanel();
        q.span = 2; q.rootWidth = 2; q.tipWidth = 2; q.tipOffset = 0;
        q.vertexOffsets = "0,0;0,0;0,0;0,0";
        SetPriv(q, "offsets", ModuleBDProcArmorPanel.ParseOffsets(q.vertexOffsets));
        var o = Call<List<Vector2>>(q, "BuildOutline");
        Check(Math.Abs(Area(o) - 4) < 1e-4, "2x2 square area 4");
        // pull the tip-right corner (index 2) inward to make a concave dart
        SetPriv(q, "offsets", ModuleBDProcArmorPanel.ParseOffsets("0,0;0,0;-1.5,-1.5;0,0"));
        o = Call<List<Vector2>>(q, "BuildOutline");
        Check(ModuleBDProcArmorPanel.IsValidOutline(o), "concave quad is valid");
        Check(!ModuleBDProcArmorPanel.IsConvex(o), "concave quad detected as concave");
        CheckMesh("concave quad", o, -0.01f, 0.01f);
        // drag corner across the opposite edge -> edges cross
        SetPriv(q, "offsets", ModuleBDProcArmorPanel.ParseOffsets("0,0;0,0;-3,0;0,0"));
        o = Call<List<Vector2>>(q, "BuildOutline");
        Check(!ModuleBDProcArmorPanel.IsValidOutline(o), "crossed edges rejected");

        // ---- edge move on a hexagon ----
        var p = new ModuleBDProcArmorPanel();
        p.shape = "Polygon"; p.sides = 6; p.polyWidth = 2; p.polyLength = 2;
        CallV(p, "ResizeOffsets");
        float a0 = Area(Call<List<Vector2>>(p, "BuildOutline"));
        p.editEdges = true; p.selected = 1;
        CallV(p, "LoadSelectionIntoSliders");
        p.offA = 0.5f;                          // push edge 1 outward
        CallV(p, "ApplySelectionSliders");
        o = Call<List<Vector2>>(p, "BuildOutline");
        float a1 = Area(o);
        // edge length of a unit-radius hexagon is 1, so pushing it out 0.5 adds 0.5 m^2
        Check(Math.Abs(a1 - a0 - 0.75f) < 1e-3, "push edge out 0.5 adds 0.75 m^2 (edge + two neighbour wedges) (" + a0.ToString("F3") + " -> " + a1.ToString("F3") + ")");
        p.offA = -0.3f;                         // now pull it in, past the original line
        CallV(p, "ApplySelectionSliders");
        a1 = Area(Call<List<Vector2>>(p, "BuildOutline"));
        Check(Math.Abs(a1 - a0 + 0.45f) < 1e-3, "pull edge in to -0.3 removes 0.45 m^2");
        p.offB = 0.2f;                          // slide along edge: area unchanged
        CallV(p, "ApplySelectionSliders");
        Check(Math.Abs(Area(Call<List<Vector2>>(p, "BuildOutline")) - a1) < 1e-3, "slide along edge keeps area");

        // ---- vertex move on an octagon: make a star-ish concave shape ----
        var s = new ModuleBDProcArmorPanel();
        s.shape = "Polygon"; s.sides = 8; s.polyWidth = 2; s.polyLength = 2;
        CallV(s, "ResizeOffsets");
        var basePts = Call<List<Vector2>>(s, "BaseOutline");
        var offs = new List<Vector2>();
        for (int i = 0; i < 8; i++) offs.Add(i % 2 == 0 ? new Vector2(-basePts[i].x * 0.6f, -basePts[i].y * 0.6f) : Vector2.zero);
        s.vertexOffsets = ModuleBDProcArmorPanel.FormatOffsets(offs);
        SetPriv(s, "offsets", ModuleBDProcArmorPanel.ParseOffsets(s.vertexOffsets));
        o = Call<List<Vector2>>(s, "BuildOutline");
        Check(ModuleBDProcArmorPanel.IsValidOutline(o) && !ModuleBDProcArmorPanel.IsConvex(o), "4-point star from octagon is valid and concave");
        CheckMesh("star", o, 0f, 0.02f);

        // ---- offsets string round-trip, odd locales ----
        string str = ModuleBDProcArmorPanel.FormatOffsets(new List<Vector2> { new Vector2(1.25f, -0.5f), new Vector2(0, 3) });
        Check(str == "1.25,-0.5;0,3", "offset string format: " + str);
        var back = ModuleBDProcArmorPanel.ParseOffsets(str);
        Check(back.Count == 2 && back[0].x == 1.25f && back[1].y == 3, "offset string parse");

        // ---- sides change keeps offsets list in step ----
        s.sides = 5; CallV(s, "ResizeOffsets");
        Check(ModuleBDProcArmorPanel.ParseOffsets(s.vertexOffsets).Count == 5, "offsets resized with side count");

        // ---- 48-gon tri count for single convex collider ----
        var big = new ModuleBDProcArmorPanel(); big.shape = "Polygon"; big.sides = 48; CallV(big, "ResizeOffsets");
        var bo = Call<List<Vector2>>(big, "BuildOutline");
        Mesh bm = ModuleBDProcArmorPanel.BuildPrism(bo, 0, 0.02f, 1);
        Check(bm.T.Count / 3 <= 255, "48-gon prism " + bm.T.Count / 3 + " tris, within convex collider limit");

        Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILURES");
    }
}
