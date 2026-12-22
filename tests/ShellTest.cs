using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class ShellTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static bool Near(float a,float b,float e=1e-4f){return Math.Abs(a-b)<e;}
 static int BadWinding(MeshData md){ int bad=0; for(int i=0;i<md.t.Count;i+=3){ var a=md.v[md.t[i]]; var b=md.v[md.t[i+1]]; var c=md.v[md.t[i+2]]; if(Vector3.Dot(Vector3.Cross(b-a,c-a), md.n[md.t[i]])<=0) bad++; } return bad; }
 static int SideQuads(MeshData md, int skinTris){ return (md.t.Count/3 - skinTris)/2; }
 static void Main(){
  float t=0.2f;
  // the screenshot case: a 2x2 quad with one corner pulled down -> folds along a diagonal
  var v=new List<Vector3>{ new Vector3(-1,0,-1), new Vector3(1,0,-1), new Vector3(1,0,1), new Vector3(-1,-0.6f,1) };
  var f=new List<List<int>>{ new List<int>{0,1,2,3} };
  var md=new MeshData(); var hulls=new List<Vector3[]>();
  float area=MeshGeometry.BuildShell(v,f,t,1,md,hulls);
  Check(hulls.Count==2 && BadWinding(md)==0, "bent quad: 2 triangles, all skin faces wound correctly");
  // the two triangles' top corners at the shared fold vertices must be identical (no gap)
  var h0=hulls[0]; var h1=hulls[1]; int shared=0;
  for(int i=0;i<3;i++) for(int j=0;j<3;j++) if((h0[i]-h1[j]).magnitude<1e-6f) shared++;
  int sharedBot=0; for(int i=3;i<6;i++) for(int j=3;j<6;j++) if((h0[i]-h1[j]).magnitude<1e-6f) sharedBot++;
  Check(shared==2 && sharedBot==2, "the two plates share both fold corners top and bottom: no gap");
  Check(SideQuads(md,4)==4, "side walls only on the 4 outer edges, none along the fold");
  // flat: thickness exactly t
  var flat=new List<Vector3>{ new Vector3(-1,0,-1), new Vector3(1,0,-1), new Vector3(1,0,1), new Vector3(-1,0,1) };
  md=new MeshData(); hulls.Clear(); area=MeshGeometry.BuildShell(flat,f,t,1,md,hulls);
  Check(Near(area,4) && hulls.Count==1 && Near((hulls[0][0]-hulls[0][hulls[0].Length/2]).magnitude, t), "flat 2x2 plate: 4 m², exactly 200 mm thick");
  // 90 degree fold (L): plate keeps full thickness on both legs at the shared edge
  var lv=new List<Vector3>{ new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1), new Vector3(0,0,1), new Vector3(0,1,0), new Vector3(0,1,1) };
  var lf=new List<List<int>>{ new List<int>{0,1,2,3}, new List<int>{0,3,5,4} };
  md=new MeshData(); hulls.Clear(); MeshGeometry.BuildShell(lv,lf,t,1,md,hulls);
  // find top/bottom positions for vertex 0 from hulls
  Vector3 a=Vector3.zero,b=Vector3.zero; foreach(var hh in hulls) {int K=hh.Length/2; for(int i=0;i<K;i++) if((hh[i]-hh[i+K]).magnitude>0 && ((hh[i]+hh[i+K])*0.5f - lv[0]).magnitude<1e-5f){a=hh[i];b=hh[i+K];}}
  Vector3 off=a-lv[0];
  Check(Near(Math.Abs(off.y), t/2, 1e-3f) && Near(Math.Abs(off.x), t/2, 1e-3f), "90° fold: corner offset keeps 100 mm from both legs (even thickness)");
  Check(BadWinding(md)==0, "90° fold: all faces wound correctly");
  // second face given with the opposite winding: still a consistent shell
  var rv=new List<Vector3>{ new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1), new Vector3(0,0,1), new Vector3(2,0,0), new Vector3(2,0,1) };
  var rf=new List<List<int>>{ new List<int>{0,1,2,3}, new List<int>{1,2,5,4} }; // second one wound the other way round
  md=new MeshData(); hulls.Clear(); MeshGeometry.BuildShell(rv,rf,t,1,md,hulls);
  int up=0,down=0; foreach(var hh in hulls) for(int i=0;i<3;i++) { if(hh[i].y > hh[i+3].y) up++; else down++; } bool sameSide = up==0 || down==0; // one consistent side, either way
  Check(sameSide && BadWinding(md)==0 && SideQuads(md,8)==6, "faces wound opposite ways are unified: one flat plate, walls only round the outside");
  // closed cube: no side walls at all
  var cv=new List<Vector3>(); for(int i=0;i<8;i++) cv.Add(new Vector3((i&1)-0.5f, ((i>>1)&1)-0.5f, ((i>>2)&1)-0.5f));
  var cf=MeshGeometry.ParseFaces("0 1 3 2;4 5 7 6;0 1 5 4;2 3 7 6;0 2 6 4;1 3 7 5", 8);
  md=new MeshData(); hulls.Clear(); area=MeshGeometry.BuildShell(cv,cf,0.05f,1,md,hulls);
  Check(Near(area,6) && SideQuads(md,24)==0 && BadWinding(md)==0, "closed cube: 6 m², no open edges, all wound correctly");
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
