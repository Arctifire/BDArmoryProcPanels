using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class MeshTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static bool Near(float a,float b,float e=1e-4f){return Math.Abs(a-b)<e;}
 static int BadWinding(MeshData md){ int bad=0; for(int i=0;i<md.t.Count;i+=3){ var a=md.v[md.t[i]]; var b=md.v[md.t[i+1]]; var c=md.v[md.t[i+2]]; if(Vector3.Dot(Vector3.Cross(b-a,c-a), md.n[md.t[i]])<=0) bad++; } return bad; }
 static List<Vector3> Sq(){ return new List<Vector3>{ new Vector3(-0.5f,0,-0.5f), new Vector3(0.5f,0,-0.5f), new Vector3(0.5f,0,0.5f), new Vector3(-0.5f,0,0.5f) }; }
  static void DeleteTests()
  {
    // delete face / line: two quads sharing the edge 1-2
    Func<List<List<int>>> two=()=>new List<List<int>>{new List<int>{0,1,2,3},new List<int>{1,4,5,2}};
    Func<int,int,Func<int,int,bool>> line=(p,q)=>(a,b)=>(a==p&&b==q)||(a==q&&b==p);
    var dl=two(); Check(MeshGeometry.DeleteFaces(dl,f=>f.Contains(0))==1&&MeshGeometry.FormatFaces(dl)=="1 4 5 2;0 1;2 3;3 0","delete face: the other face and the outline stay, got "+MeshGeometry.FormatFaces(dl));
    dl=two(); Check(MeshGeometry.DeleteEdges(dl,line(0,1))==1&&MeshGeometry.FormatFaces(dl)=="1 4 5 2;2 3;3 0","delete outer line: its face goes, the rest stays, got "+MeshGeometry.FormatFaces(dl));
    dl=two(); Check(MeshGeometry.DeleteEdges(dl,line(1,2))==1&&dl.Count==6&&dl.TrueForAll(f=>f.Count==2)&&!MeshGeometry.HasEdge(dl,1,2),"delete shared line: both faces go, 6 lines stay, got "+MeshGeometry.FormatFaces(dl));
    dl=two(); Check(MeshGeometry.DeleteEdges(dl,line(0,2))==0&&dl.Count==2,"a diagonal isn't a line");
    dl=new List<List<int>>{new List<int>{0,1}}; Check(MeshGeometry.DeleteFaces(dl,f=>true)==0&&MeshGeometry.DeleteEdges(dl,line(1,0))==1&&dl.Count==0,"a loose line: only delete line removes it");
    var ev=MeshGeometry.ParseVerts("0,0,0;1,0,0;1,0,1;0,0,1"); dl=new List<List<int>>{new List<int>{0,1,2,3}}; MeshGeometry.DeleteFaces(dl,f=>true); MeshGeometry.BuildShell(ev,dl,0.1f,1,new MeshData(),null); Check(dl.Count==4,"deleting the only face leaves its outline and still builds");
    // what was clicked
    var pk=new PickedItems(); var sl=new List<int>(); var sq=two();
    Func<SelectKind,string> got=k=>string.Join(";",pk.Selected(k,sq,sl).ConvertAll(x=>string.Join(" ",Array.ConvertAll(x,q=>q.ToString()))).ToArray());
    Action<SelectKind,bool,int[]> click=(k,add,ids)=>pk.Click(ids,add,k,sq,sl);
    var E=SelectKind.Edge; var F=SelectKind.Face; var V=SelectKind.Vertex;
    click(E,false,new[]{0,1}); click(E,true,new[]{2,3}); Check(sl.Count==4&&got(E)=="0 1;2 3","two opposite edges of a face: not the sides between them, got "+got(E));
    click(E,true,new[]{1,0}); Check(got(E)=="2 3"&&sl.Count==2,"shift-click takes an edge off, either way round");
    click(E,true,new[]{1,2}); click(E,true,new[]{2,3}); Check(got(E)=="1 2"&&sl.Contains(2),"taking an edge off leaves the corner it shares with another");
    click(F,false,new[]{0,1,2,3}); click(F,true,new[]{1,4,5,2}); Check(sl.Count==6,"two faces"); click(F,true,new[]{0,1,2,3}); Check(sl.Count==4&&got(F)=="1 4 5 2","take one off: the other keeps all its corners");
    click(V,false,new[]{5}); click(V,true,new[]{1}); click(V,true,new[]{4}); Check(string.Join(" ",sl.ConvertAll(q=>q.ToString()).ToArray())=="5 1 4","vertices keep the order they're clicked in"); click(V,true,new[]{1}); Check(sl.Count==2&&!sl.Contains(1),"and come off one by one");
    sl.Clear(); sl.AddRange(new[]{0,1,2,3}); Check(got(F)=="0 1 2 3"&&got(E)=="0 1;1 2;2 3;3 0","a selection not made by clicking: every face / edge within it, got "+got(E));
    pk.Set(PickedItems.Within(E,sq,new List<int>{0,1,5}),sl); Check(sl.Count==2&&got(E)=="0 1","vertices to edges keeps complete edges");
    pk.Set(PickedItems.Within(F,sq,sl),sl); Check(sl.Count==0,"edges to faces: no complete face, nothing selected");
    Check(PickedItems.EdgeKeys(new List<int[]>{new[]{0,1,2,3}}).Count==4&&PickedItems.EdgeKeys(new List<int[]>{new[]{3,1}}).Count==1&&PickedItems.FaceKey(new[]{3,1,2})==PickedItems.FaceKey(new[]{1,2,3}),"sides of a face, one edge, faces compare in any order");
  }
 static void Main(){
  var v=Sq(); var f=new List<List<int>>{ new List<int>{0,1,2,3} };
  // serialisation
  var v2=MeshGeometry.ParseVerts(MeshGeometry.FormatVerts(new List<Vector3>{ new Vector3(0.00012f,-3.5f,1e-5f) }));
  Check(v2.Count==1 && Near(v2[0].x,0.00012f,1e-6f) && Near(v2[0].y,-3.5f) && Near(v2[0].z,0.00001f,1e-6f), "vertex coordinates keep sub-millimetre precision through save/load");
  Check(MeshGeometry.FormatFaces(MeshGeometry.ParseFaces("0 1 2 3;1 2 9;4 4 5", 4))=="0 1 2 3", "bad faces (out-of-range or too few corners) are dropped on load");
  // flat face
  var md=new MeshData(); var tris=new List<Vector3[]>();
  MeshGeometry.AppendFace(md, v, 0.025f, 1, 0.002f, tris);
  Check(Near(MeshGeometry.FaceArea(v),1) && tris.Count==2 && BadWinding(md)==0, "flat square: area 1, 2 collider triangles, all faces wound correctly");
  // tilted 45 degrees
  float c=(float)Math.Cos(Math.PI/4), s=(float)Math.Sin(Math.PI/4);
  var tilt=new List<Vector3>(); foreach(var p in v) tilt.Add(new Vector3(p.x, p.z*s, p.z*c));
  md=new MeshData(); tris.Clear(); MeshGeometry.AppendFace(md, tilt, 0.025f, 1, 0.002f, tris);
  Vector3 o,U,V,N; MeshGeometry.FaceFrame(tilt,out o,out U,out V,out N);
  Check(Near(MeshGeometry.FaceArea(tilt),1) && Near(Math.Abs(N.y),c) && BadWinding(md)==0, "face tilted 45 degrees: same area, normal tilted, winding correct");
  // thickness really is along the normal
  float minD=float.MaxValue,maxD=float.MinValue; foreach(var p in md.v){ float d=Vector3.Dot(p-o,N); minD=Math.Min(minD,d); maxD=Math.Max(maxD,d);} 
  Check(Near(maxD-minD,0.025f) && Near(maxD,0.0125f), "plate is 25 mm thick, centred on the face, along its normal");
  // bent quad
  var bent=Sq(); bent[2]=new Vector3(0.5f,0.3f,0.5f);
  md=new MeshData(); tris.Clear(); MeshGeometry.AppendFace(md, bent, 0.025f, 1, 0.002f, tris);
  Check(tris.Count==2 && BadWinding(md)==0, "bent quad is split into 2 triangle plates");
  // face ordering
  var ord=MeshGeometry.OrderFace(v, new List<int>{0,2,1,3});
  var pts=new List<Vector3>(); foreach(int i in ord) pts.Add(v[i]);
  Check(Near(MeshGeometry.FaceArea(pts),1), "vertices clicked in a crossing order still make a proper face");
  var kept=MeshGeometry.OrderFace(v, new List<int>{3,2,1,0});
  Check(kept[0]==3 && kept[1]==2, "a valid click order is kept as is");
  // extrude an edge
  var ev=Sq(); var ef=new List<List<int>>{ new List<int>{0,1,2,3} };
  var fresh=MeshGeometry.Extrude(ev, ef, new List<int>{0,1});
  Check(ev.Count==6 && ef.Count==2 && fresh.Count==2 && new HashSet<int>(ef[1]).SetEquals(new[]{0,1,4,5}), "extrude edge 0-1: 2 new vertices and a joining quad");
  var fresh2=MeshGeometry.Extrude(ev, ef, new List<int>{2});
  Check(ev.Count==7 && ef.Count==2, "extrude a lone vertex: copies it, no face");
  // merge
  var mv=Sq(); var mf=new List<List<int>>{ new List<int>{0,1,2,3} };
  int k=MeshGeometry.Merge(mv, mf, new List<int>{2,3});
  Check(mv.Count==3 && mf.Count==1 && mf[0].Count==3 && Near(mv[k].x,0) && Near(mv[k].z,0.5f), "merge two corners of a square: triangle, merged at their midpoint");
  // delete
  var dv=Sq(); var df=new List<List<int>>{ new List<int>{0,1,2}, new List<int>{0,2,3} };
  MeshGeometry.DeleteVerts(dv, df, new HashSet<int>{1});
  Check(dv.Count==3 && df.Count==1 && new HashSet<int>(df[0]).SetEquals(new[]{0,1,2}), "delete a vertex: its faces go, the rest are renumbered");
  // closed cube
  var cv=new List<Vector3>(); for(int i=0;i<8;i++) cv.Add(new Vector3((i&1)-0.5f, ((i>>1)&1)-0.5f, ((i>>2)&1)-0.5f));
  var cf=MeshGeometry.ParseFaces("0 1 3 2;4 5 7 6;0 1 5 4;2 3 7 6;0 2 6 4;1 3 7 5", 8);
  float area=0; md=new MeshData(); foreach(var face in cf){ var p=new List<Vector3>(); foreach(int i in face) p.Add(cv[i]); area+=MeshGeometry.FaceArea(p); MeshGeometry.AppendFace(md,p,0.02f,1,0.002f,null);} 
  Check(cf.Count==6 && Near(area,6) && BadWinding(md)==0, "closed 1 m cube: 6 faces, 6 m² of armour, all wound correctly");
  // axis maths
  bool ok;
  float sx=MeshGeometry.ClosestOnAxis(Vector3.zero, new Vector3(1,0,0), new Vector3(2,5,0), new Vector3(0,-1,0), out ok);
  Check(ok && Near(sx,2), "cursor ray straight down at x=2 drags the X arrow to x=2");
  float sz=MeshGeometry.ClosestOnAxis(new Vector3(0,0,1), new Vector3(0,0,1), new Vector3(3,1,-4), new Vector3(-1,-0.2f,1).normalized, out ok);
  // brute-force check
  float bestS=0,bestD=float.MaxValue; for(float t=-10;t<10;t+=0.001f){ Vector3 q=new Vector3(0,0,1+t); Vector3 w=q-new Vector3(3,1,-4); Vector3 dd=new Vector3(-1,-0.2f,1).normalized; float along=Vector3.Dot(w,dd); float dist=(w-dd*along).magnitude; if(dist<bestD){bestD=dist;bestS=t;} }
  Check(ok && Near(sz,bestS,0.002f), "oblique ray: closest point on the axis matches brute force ("+sz.ToString("F3")+" vs "+bestS.ToString("F3")+")");
  MeshGeometry.ClosestOnAxis(Vector3.zero, new Vector3(0,0,1), new Vector3(0,0,-5), new Vector3(0,0,1), out ok);
  Check(!ok, "arrow pointing straight at the camera: drag ignored (no jump)");
  Check(Near(MeshGeometry.PointSegment2D(new Vector2(5,3), new Vector2(0,0), new Vector2(10,0)),3) && Near(MeshGeometry.PointSegment2D(new Vector2(-4,3), new Vector2(0,0), new Vector2(10,0)),5), "arrow hit-test distance");
  // hidden behind the armour: a cube seen from in front, a plate from both sides
  { var ov=new List<Vector3>(); for(int i=0;i<8;i++) ov.Add(new Vector3((i&1)-0.5f,((i>>1)&1)-0.5f,((i>>2)&1)-0.5f));
    var of=MeshGeometry.ParseFaces("0 1 3 2;4 5 7 6;0 1 5 4;2 3 7 6;0 2 6 4;1 3 7 5",8); var om=new MeshData(); MeshGeometry.BuildShell(ov,of,0.2f,1,om,null);
    var oc=new Occlusion(ov,of,om); oc.SetEye(new Vector3(2,3,-5)); string hid=""; for(int i=0;i<8;i++) if(oc.Hidden(ov[i],i,i)) hid+=i;
    Check(hid=="4","cube seen from a corner: only the far corner is hidden ("+hid+")");
    int he=0; var es=new HashSet<string>(); foreach(var f0 in of) for(int j=0;j<4;j++){ int a0=f0[j],b0=f0[(j+1)%4]; if(es.Add(Math.Min(a0,b0)+" "+Math.Max(a0,b0)) && oc.Hidden((ov[a0]+ov[b0])*0.5f,a0,b0)) he++; } Check(he==3,"...and its three edges ("+he+")");
    oc.SetEye(new Vector3(0,0,-5)); hid=""; for(int i=0;i<8;i++) if(oc.Hidden(ov[i],i,i)) hid+=i; Check(hid=="4567","seen square on: the back four are hidden ("+hid+")");
    var pv0=MeshGeometry.ParseVerts("-1,0,-1;1,0,-1;1,0,1;-1,0,1;0,-0.5,0;0,-0.5,0.5"); var pf0=MeshGeometry.ParseFaces("0 1 2 3;4 5",6); var pm0=new MeshData(); MeshGeometry.BuildShell(pv0,pf0,0.3f,1,pm0,null); oc=new Occlusion(pv0,pf0,pm0);
    oc.SetEye(new Vector3(0,4,0)); Check(!oc.Hidden(pv0[0],0,0)&&!oc.Hidden((pv0[0]+pv0[1])*0.5f,0,1)&&oc.Hidden(pv0[4],4,4)&&oc.Hidden((pv0[4]+pv0[5])*0.5f,4,5),"a thick plate shows its own vertices and edges, and hides what's under it");
    oc.SetEye(new Vector3(0,-4,0)); Check(!oc.Hidden(pv0[0],0,0)&&!oc.Hidden(pv0[4],4,4),"from below, everything shows");
    DeleteTests();
    // a flat panel in front of other panels' vertices: an L, so the notch lets you see past it
    oc=Occlusion.Flat(new List<Vector2>{new Vector2(0,0),new Vector2(2,0),new Vector2(2,1),new Vector2(1,1),new Vector2(1,2),new Vector2(0,2)},0); oc.SetEye(new Vector3(0.5f,5,0.5f));
    Check(oc.Hidden(new Vector3(0.5f,-1,0.5f),-1,-1),"a vertex behind another panel is hidden");
    Check(!oc.Hidden(new Vector3(0.5f,1,0.5f),-1,-1),"in front of it: shown");
    Check(!oc.Hidden(new Vector3(1.8f,-0.2f,1.8f),-1,-1)&&!oc.Hidden(new Vector3(4,-0.2f,0.5f),-1,-1),"past its edges, or through its notch: shown");
    Check(!oc.Hidden(new Vector3(0.5f,-0.005f,0.5f),-1,-1,1-0.02f/5),"snapped onto it: shown");
    Check(Occlusion.SegmentHitsBox(new Vector3(0,5,0),new Vector3(0,-5,0),new Vector3(-1,-1,-1),new Vector3(1,1,1))&&!Occlusion.SegmentHitsBox(new Vector3(0,5,0),new Vector3(0,2,0),new Vector3(-1,-1,-1),new Vector3(1,1,1))&&!Occlusion.SegmentHitsBox(new Vector3(3,5,0),new Vector3(3,-5,0),new Vector3(-1,-1,-1),new Vector3(1,1,1)),"box check: through, short of it, beside it");
    // speed on a big mesh
    int N0=32; var bv=new List<Vector3>(); var bf=new List<List<int>>(); for(int i=0;i<N0;i++) for(int j=0;j<N0;j++) bv.Add(new Vector3(i,(float)Math.Sin(i*0.7+j),j)); for(int i=0;i<N0-1;i++) for(int j=0;j<N0-1;j++) bf.Add(new List<int>{i*N0+j,i*N0+j+1,(i+1)*N0+j+1,(i+1)*N0+j}); var bm=new MeshData(); MeshGeometry.BuildShell(bv,bf,0.1f,1,bm,null); oc=new Occlusion(bv,bf,bm); oc.SetEye(new Vector3(-20,10,-20));
    var sw=System.Diagnostics.Stopwatch.StartNew(); int hn=0; for(int i=0;i<bv.Count;i++) if(oc.Hidden(bv[i],i,i)) hn++; Console.WriteLine("     1024 vertices, "+bm.middle.Count+" triangles: "+hn+" hidden, "+sw.ElapsedMilliseconds+" ms");
  }
  // loose edges
  { var l_ev=MeshGeometry.ParseVerts("0,0,0;1,0,0;1,0,1;0,0,1"); var l_ef=MeshGeometry.ParseFaces("0 1;1 2 3",4);
    Check(MeshGeometry.FormatFaces(l_ef)=="0 1;1 2 3","an edge saves and loads next to a face");
    Check(MeshGeometry.HasEdge(l_ef,1,0)&&MeshGeometry.HasEdge(l_ef,3,1)&&!MeshGeometry.HasEdge(l_ef,0,2),"finds edges, loose or on a face, either way round");
    var l_em=new MeshData(); float l_ea=MeshGeometry.BuildShell(l_ev,l_ef,0.1f,1,l_em,new List<Vector3[]>()); Check(Math.Abs(l_ea-0.5f)<1e-4f&&l_em.t.Count==8*3,"a loose edge adds no armour");
    var l_only=new MeshData(); Check(MeshGeometry.BuildShell(l_ev,MeshGeometry.ParseFaces("0 1",4),0.1f,1,l_only,new List<Vector3[]>())==0&&l_only.v.Count==0,"only an edge: nothing to draw, no error");
    MeshGeometry.AddFace(l_ef,new List<int>{0,1,3}); Check(MeshGeometry.FormatFaces(l_ef)=="1 2 3;0 1 3","a face takes over the loose edges on its sides");
    var l_xv=MeshGeometry.ParseVerts("0,0,0;1,0,0"); var l_xf=MeshGeometry.ParseFaces("0 1",2); MeshGeometry.Extrude(l_xv,l_xf,new List<int>{0,1}); Check(l_xv.Count==4&&l_xf.Count==1&&l_xf[0].Count==4,"extruding a loose edge makes one face");
    l_xv=MeshGeometry.ParseVerts("0,0,0;1,0,0;2,0,0"); l_xf=MeshGeometry.ParseFaces("0 1;1 2",3); MeshGeometry.Merge(l_xv,l_xf,new List<int>{0,1}); Check(MeshGeometry.FormatFaces(l_xf)=="0 1","merging an edge's ends removes it and keeps the next one");
  }
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
