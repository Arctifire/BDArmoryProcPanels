using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using BDArmoryProcPanels;

static class GeomTest
{
    static int fails = 0;
    static void Check(bool ok, string what) { if (!ok) { fails++; Console.WriteLine("FAIL: " + what); } }

    static List<Vector2> Outline(ModuleBDProcArmorPanel m)
    {
        var mi = typeof(ModuleBDProcArmorPanel).GetMethod("BuildOutline", BindingFlags.NonPublic | BindingFlags.Instance);
        return (List<Vector2>)mi.Invoke(m, null);
    }

    // every triangle's winding (Unity: Cross(b-a,c-a) toward viewer) must agree with its vertex normal,
    // and every face normal must point away from the prism centre.
    static void CheckMesh(string label, List<Vector2> o, float y0, float y1)
    {
        Mesh m = ModuleBDProcArmorPanel.BuildPrism(o, y0, y1, 1f);
        Vector3 centre = Vector3.zero;
        foreach (var p in o) centre = centre + new Vector3(p.x, (y0 + y1) / 2, p.y);
        centre = new Vector3(centre.x / o.Count, (y0 + y1) / 2, centre.z / o.Count);
        for (int i = 0; i < m.T.Count; i += 3)
        {
            Vector3 a = m.V[m.T[i]], b = m.V[m.T[i + 1]], c = m.V[m.T[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            Check(Vector3.Dot(n, m.N[m.T[i]]) > 0, label + " tri " + i / 3 + " winding");
            Vector3 fc = new Vector3((a.x + b.x + c.x) / 3, (a.y + b.y + c.y) / 3, (a.z + b.z + c.z) / 3);
            Check(Vector3.Dot(m.N[m.T[i]], fc - centre) > 0, label + " tri " + i / 3 + " outward");
        }
        Console.WriteLine(label + ": " + o.Count + " outline pts, " + m.V.Count + " verts, " + m.T.Count / 3 + " tris, area " + Math.Abs(ModuleBDProcArmorPanel.SignedArea(o)).ToString("F4"));
        Check(m.T.Count / 3 <= 255, label + " convex collider tri limit");
    }

    static void Main()
    {
        var t = new ModuleBDProcArmorPanel();
        t.span = 2; t.rootWidth = 3; t.tipWidth = 1; t.tipOffset = 0.5f;
        var o = Outline(t);
        Check(Math.Abs(ModuleBDProcArmorPanel.SignedArea(o) - 4f) < 1e-4, "trapezoid area (3+1)/2*2 = 4");
        CheckMesh("trapezoid", o, -0.0125f, 0.0125f);

        t.tipWidth = 0; o = Outline(t);
        Check(o.Count == 3, "tip width 0 gives triangle");
        Check(Math.Abs(ModuleBDProcArmorPanel.SignedArea(o) - 3f) < 1e-4, "triangle area 3*2/2 = 3");
        CheckMesh("triangle", o, -0.0125f, 0.0125f);

        t.tipWidth = 1; t.tipOffset = -4; t.flipOffset = true; o = Outline(t);
        CheckMesh("swept+flipped", o, -0.05f, 0.05f);

        var p = new ModuleBDProcArmorPanel();
        p.shape = "Polygon";
        foreach (int n in new[] { 3, 4, 6, 8, 48 })
        {
            p.sides = n; p.polyWidth = 2; p.polyLength = 2; p.polyRotation = 0;
            o = Outline(p);
            double expect = 0.5 * n * 1 * 1 * Math.Sin(2 * Math.PI / n);
            Check(Math.Abs(ModuleBDProcArmorPanel.SignedArea(o) - expect) < 1e-3, n + "-gon area");
            // flat edge facing -Z at rotation 0: the two lowest-z points share z
            o.Sort((a, b) => a.y.CompareTo(b.y));
            Check(Math.Abs(o[0].y - o[1].y) < 1e-4, n + "-gon flat edge at -Z");
            CheckMesh(n + "-gon", Outline(p), 0f, 0.025f);
        }
        p.sides = 5; p.polyWidth = 4; p.polyLength = 1; p.polyRotation = 33;
        CheckMesh("stretched rotated pentagon", Outline(p), 0f, 0.1f);

        Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILURES");
    }
}
