using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class FreeTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static bool Near(Vector3 a,Vector3 b){return (a-b).magnitude<1e-5f;}
 static void Main(){
  var start=new List<Vector3>{ new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(5,5,5) };
  var sel=new List<int>{0,1};
  // dragged roughly +2 in x and up a bit; target vertex at (3.1, 0.2, -0.05): vertex 1 is nearest after the move
  var d=MeshGeometry.FreeSnapDelta(start, sel, new Vector3(2,0.3f,0), new Vector3(3.1f,0.2f,-0.05f));
  Check(Near(start[1]+d, new Vector3(3.1f,0.2f,-0.05f)), "nearest selected vertex lands exactly on the target");
  Check(Near(start[0]+d, new Vector3(2.1f,0.2f,-0.05f)), "the rest of the selection moves by the same amount (shape kept)");
  var d2=MeshGeometry.FreeSnapDelta(start, sel, new Vector3(-0.9f,0,0), new Vector3(-1,0,0.02f));
  Check(Near(start[0]+d2, new Vector3(-1,0,0.02f)), "dragging the other way snaps the other vertex");
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
