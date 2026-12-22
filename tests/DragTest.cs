using System; using System.Collections.Generic; using System.Reflection; using UnityEngine; using BDArmoryProcPanels;
static class DragTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static T Call<T>(object o,string n){ return (T)o.GetType().GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,null);}
 static void SetPriv(object o,string n,object v){ o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(o,v);}
 static List<Vector2> With(ModuleBDProcArmorPanel m, List<Vector2> offs){ return (List<Vector2>)typeof(ModuleBDProcArmorPanel).GetMethod("BuildOutlineWith",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,new object[]{offs}); }
 static void Main(){
  Vector2 h;
  // camera 10 m above looking straight down at (2, 3): ray hits plane y=0.0125 at x=2,z=3
  Check(ModuleBDProcArmorPanel.RayPlaneY(new Vector3(2,10,3), new Vector3(0,-1,0), 0.0125f, out h) && Math.Abs(h.x-2)<1e-5 && Math.Abs(h.y-3)<1e-5, "straight-down ray hits under the cursor");
  // angled ray from (0,4,0) heading (1,-1,0.5): hits y=0 at t=4 -> (4, 2)
  Check(ModuleBDProcArmorPanel.RayPlaneY(new Vector3(0,4,0), new Vector3(1,-1,0.5f), 0f, out h) && Math.Abs(h.x-4)<1e-5 && Math.Abs(h.y-2)<1e-5, "angled ray hits the right point");
  Check(!ModuleBDProcArmorPanel.RayPlaneY(new Vector3(0,4,0), new Vector3(1,0,0), 0f, out h), "edge-on view gives no hit (no jump)");
  Check(!ModuleBDProcArmorPanel.RayPlaneY(new Vector3(0,4,0), new Vector3(0,1,0), 0f, out h), "plane behind camera gives no hit");
  Check(Math.Abs(ModuleBDProcArmorPanel.Snap(0.137f,0.05f)-0.15f)<1e-5 && Math.Abs(ModuleBDProcArmorPanel.Snap(-0.12f,0.05f)+0.1f)<1e-5, "snap to 0.05 m");
  var start=new List<Vector2>{Vector2.zero,Vector2.zero,new Vector2(0.1f,0),Vector2.zero};
  var v=ModuleBDProcArmorPanel.DragOffsets(start,2,false,new Vector2(0.5f,-0.25f),4);
  Check(Math.Abs(v[2].x-0.6f)<1e-5 && Math.Abs(v[2].y+0.25f)<1e-5 && v[1].x==0 && v[3].x==0, "vertex drag moves only that vertex, from its start offset");
  var e=ModuleBDProcArmorPanel.DragOffsets(start,3,true,new Vector2(0,1),4);
  Check(e[3].y==1 && e[0].y==1 && e[1].y==0 && e[2].y==0, "edge drag on last edge wraps to vertex 0");
  Check(start[2].x==0.1f && start[2].y==0, "drag start offsets are not modified (cancel restores them)");
  // crossing check used by drag: square, drag tip-right corner past the left side
  var q=new ModuleBDProcArmorPanel(); q.span=2; q.rootWidth=2; q.tipWidth=2;
  SetPriv(q,"offsets",new List<Vector2>{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero});
  Check(ModuleBDProcArmorPanel.IsValidOutline(With(q,ModuleBDProcArmorPanel.DragOffsets(new List<Vector2>{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero},2,false,new Vector2(-1,-1),4))), "drag corner inward to a dart: accepted");
  Check(!ModuleBDProcArmorPanel.IsValidOutline(With(q,ModuleBDProcArmorPanel.DragOffsets(new List<Vector2>{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero},2,false,new Vector2(-3,0),4))), "drag corner across the far edge: refused");
  // mirrored panel: handle shown at -x; dragging +x on screen must store -x
  q.flipOffset=true;
  var disp=Call<List<Vector2>>(q,"DisplayPoints");
  Check(Math.Abs(disp[1].x+1)<1e-5, "flipped panel shows root-right corner at x=-1");
  var cand=ModuleBDProcArmorPanel.DragOffsets(new List<Vector2>{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero},1,false,new Vector2(-0.5f,0),4); // what UpdateDragging stores for a +0.5 screen drag
  SetPriv(q,"offsets",cand);
  disp=Call<List<Vector2>>(q,"DisplayPoints");
  Check(Math.Abs(disp[1].x+0.5f)<1e-5, "on a flipped panel the corner follows the cursor (+0.5 m)");
  // edge midpoints for handles
  q.flipOffset=false; q.editEdges=true; SetPriv(q,"offsets",new List<Vector2>{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero});
  var mids=Call<List<Vector2>>(q,"HandlePoints");
  Check(mids.Count==4 && Math.Abs(mids[0].x)<1e-5 && Math.Abs(mids[0].y)<1e-5 && Math.Abs(mids[2].y-2)<1e-5, "edge handles sit at edge midpoints");
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
