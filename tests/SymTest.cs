using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class SymTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static bool Near(Vector3 a,Vector3 b){return (a-b).magnitude<1e-4f;}
 static void Main(){
  // part A at (2,0,0), no rotation. Part B is its mirror counterpart at (-2,0,0), which KSP has turned 180° about Y.
  Vector3 pa=new Vector3(2,0,0), pb=new Vector3(-2,0,0);
  Func<Vector3,Vector3> aW = v => v + pa;
  Func<Vector3,Vector3> bW = v => new Vector3(-v.x, v.y, -v.z) + pb;          // B local -> world
  Func<Vector3,Vector3> bL = w => { var d=w-pb; return new Vector3(-d.x, d.y, -d.z); }; // world -> B local
  var shape=new List<Vector3>{ new Vector3(0,0,0), new Vector3(1.5f,0.2f,0), new Vector3(0.3f,0.8f,1.1f) }; // lopsided
  var mb=MeshGeometry.MirrorVerts(shape, aW, bL, pa, pb);
  bool mirrored=true; for(int i=0;i<3;i++){ Vector3 wa=aW(shape[i]), wb=bW(mb[i]); if(!Near(wb, new Vector3(-wa.x, wa.y, wa.z))) mirrored=false; }
  Check(mirrored, "counterpart turned 180°: every vertex lands at the true mirror image across the centre plane");
  bool copyWrong=false; for(int i=0;i<3;i++){ if(!Near(bW(shape[i]), new Vector3(-aW(shape[i]).x, aW(shape[i]).y, aW(shape[i]).z))) copyWrong=true; }
  Check(copyWrong, "(the old straight copy really was wrong for this case)");
  // editing on B mirrors back onto A exactly
  Func<Vector3,Vector3> aL = w => w - pa;
  var back=MeshGeometry.MirrorVerts(mb, bW, aL, pb, pa);
  bool round=true; for(int i=0;i<3;i++) if(!Near(back[i], shape[i])) round=false;
  Check(round, "editing the other side mirrors back exactly (round trip)");
  // oblique mirror plane: reflected points are equidistant from the plane, on opposite sides
  Vector3 qa=new Vector3(1,1,0), qb=new Vector3(-1,1,2);
  Func<Vector3,Vector3> qaW = v => v + qa; Func<Vector3,Vector3> qbL = w => w - qb; Func<Vector3,Vector3> qbW = v => v + qb;
  var mq=MeshGeometry.MirrorVerts(shape, qaW, qbL, qa, qb);
  Vector3 n=(qb-qa).normalized, mid=(qa+qb)*0.5f; bool eq=true;
  for(int i=0;i<3;i++){ float da=Vector3.Dot(qaW(shape[i])-mid,n), db=Vector3.Dot(qbW(mq[i])-mid,n); if(Math.Abs(da+db)>1e-4f) eq=false; }
  Check(eq, "any mirror plane orientation: mirror images sit at equal and opposite distances from the plane");
  var same=MeshGeometry.MirrorVerts(shape, aW, aL, pa, pa);
  Check(Near(same[1], shape[1]), "parts on the mirror plane itself: plain copy, no reflection");
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
