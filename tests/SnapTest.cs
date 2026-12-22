using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class SnapTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static bool Near(float a,float b){return Math.Abs(a-b)<1e-4;}
 static void Main(){
  // oblique "camera": 100 px per metre, height shifts the image up 30 px per metre
  Func<Vector3,Vector3> scr = p => new Vector3(p.x*100, p.z*100 + p.y*30, 1);
  var corner = new List<Vector2>{ new Vector2(1,1) };
  Vector2 d; int ti;
  // 1. target on the plane, 15 px from where the cursor has the corner
  var t1 = new List<Vector3>{ new Vector3(1.6f,0,1.05f) };
  Check(ModuleBDProcArmorPanel.FindVertexSnap(corner, new Vector2(0.5f,0), t1, 0, scr, 22, out d, out ti) && Near(d.x,0.6f) && Near(d.y,0.05f), "in-plane vertex: corner lands exactly on it");
  // 2. target 1 m above the plane: cursor near the projection -> lands on the projection (closest point in plane)
  var t2 = new List<Vector3>{ new Vector3(2,1,2) };
  Check(ModuleBDProcArmorPanel.FindVertexSnap(corner, new Vector2(0.95f,0.95f), t2, 0, scr, 22, out d, out ti) && Near(d.x,1) && Near(d.y,1), "off-plane vertex, cursor at its shadow: snaps to the projection");
  // 2b. cursor near where the raised vertex appears on screen (30 px up) also snaps to the projection
  Check(ModuleBDProcArmorPanel.FindVertexSnap(corner, new Vector2(1f,1.3f), t2, 0, scr, 22, out d, out ti) && Near(d.x,1) && Near(d.y,1), "off-plane vertex, cursor on the vertex itself: still lands in the plane below it");
  // 3. out of range
  Check(!ModuleBDProcArmorPanel.FindVertexSnap(corner, new Vector2(0,0), t1, 0, scr, 22, out d, out ti) && Near(d.x,0), "far from any vertex: no snap, delta untouched");
  // 4. two targets in range: nearest wins
  var t4 = new List<Vector3>{ new Vector3(1.15f,0,1), new Vector3(1.05f,0,1) };
  Check(ModuleBDProcArmorPanel.FindVertexSnap(corner, Vector2.zero, t4, 0, scr, 22, out d, out ti) && ti==1 && Near(d.x,0.05f), "nearest of two vertices wins");
  // 5. edge drag: the second endpoint is the one near a target
  var edge = new List<Vector2>{ new Vector2(0,0), new Vector2(1,0) };
  var t5 = new List<Vector3>{ new Vector3(1.1f,0,0.5f) };
  Check(ModuleBDProcArmorPanel.FindVertexSnap(edge, new Vector2(0,0.45f), t5, 0, scr, 22, out d, out ti) && Near(d.x,0.1f) && Near(d.y,0.5f), "edge drag snaps by whichever end is near a vertex");
  // 6. a target behind the camera is ignored
  Func<Vector3,Vector3> scr2 = p => new Vector3(p.x*100, p.z*100, p.x > 5 ? -1 : 1);
  Check(!ModuleBDProcArmorPanel.FindVertexSnap(new List<Vector2>{new Vector2(6,0)}, Vector2.zero, new List<Vector3>{new Vector3(6,0,0.05f)}, 0, scr2, 22, out d, out ti), "points behind the camera never snap");
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
