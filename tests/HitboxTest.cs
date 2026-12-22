// Exact, simple and flat hitboxes: counts, sizes, and an unchanged visible mesh.
using System; using System.Collections.Generic; using System.Linq; using UnityEngine; using BDArmoryProcPanels;
static class HitboxTest {
 static int bad=0; static void Check(bool ok,string what){ Console.WriteLine((ok?"ok   ":"FAIL ")+what); if(!ok) bad++; }
 static List<Vector3[]> Hulls(List<Vector3> v,List<List<int>> f,int mode,out MeshData md){ var h=new List<Vector3[]>(); md=new MeshData(); MeshGeometry.BuildShell(v,f,0.025f,1f,md,h,mode); return h; }
 static void Extent(IEnumerable<Vector3> p,out Vector3 lo,out Vector3 hi){ lo=new Vector3(1e9f,1e9f,1e9f); hi=-lo; foreach(var x in p){ lo=new Vector3(Math.Min(lo.x,x.x),Math.Min(lo.y,x.y),Math.Min(lo.z,x.z)); hi=new Vector3(Math.Max(hi.x,x.x),Math.Max(hi.y,x.y),Math.Max(hi.z,x.z)); } }
 static bool Finite(Vector3[] h){ return h.All(p=>!float.IsNaN(p.x+p.y+p.z)&&!float.IsInfinity(p.x+p.y+p.z)); }
 static void Main(string[] a){
  System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture; MeshData m0,m;
  // closed box 2 x 1 x 4
  var bv=new List<Vector3>(); for(int i=0;i<8;i++) bv.Add(new Vector3((i&1)*2-1,((i>>1)&1)-0.5f,(i>>2)*4-2)); var bf=new List<List<int>>{new List<int>{0,1,3,2},new List<int>{4,6,7,5},new List<int>{0,4,5,1},new List<int>{2,3,7,6},new List<int>{0,2,6,4},new List<int>{1,5,7,3}};
  var ex=Hulls(bv,bf,Hitboxes.Exact,out m0); Check(ex.Count==6,"box, exact: 6"); Check(Hulls(bv,bf,8,out m).Count==6,"box, simple 8: keeps the 6 exact ones");
  var one=Hulls(bv,bf,1,out m); Vector3 lo,hi; Extent(one[0],out lo,out hi); Check(one.Count==1&&Math.Abs(hi.z-2)<0.05&&Math.Abs(hi.x-1)<0.05&&Math.Abs(lo.y+0.5)<0.05,"box, simple 1: one box round it");
  var fl=Hulls(bv,bf,Hitboxes.Flat,out m); Extent(fl[0],out lo,out hi); Check(fl.Count==1&&Math.Abs(hi.y-lo.y-0.025)<1e-4&&Math.Abs(hi.y+lo.y)<1e-3&&hi.x>0.99&&hi.z>1.99&&MeshGeometry.HullHasVolume(fl[0]),$"box, flat: plate {hi-lo}"); Check(m.v.Count==m0.v.Count&&m.t.Count==m0.t.Count,"visible mesh is the same");
  // tilted square
  var q=Quaternion.identity; var tv=new List<Vector3>{new Vector3(0,0,0),new Vector3(1,1,0),new Vector3(1,1,1),new Vector3(0,0,1)}; var tf=new List<List<int>>{new List<int>{0,1,2,3}}; fl=Hulls(tv,tf,Hitboxes.Flat,out m); int k=fl[0].Length/2; Check(Math.Abs((fl[0][0]-fl[0][k]).magnitude-0.025)<1e-4&&Math.Abs(fl[0][0].x-fl[0][0].y)<0.03&&k==4,"tilted square, flat: lies in the square");
  Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED"); Environment.Exit(bad); } }
