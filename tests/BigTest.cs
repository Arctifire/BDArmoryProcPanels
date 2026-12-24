// How long large meshes take. Usage: BigTest [vertices...]
using System; using System.Collections.Generic; using System.Diagnostics; using UnityEngine; using BDArmoryProcPanels;
static class BigTest {
 static int bad=0; static void Check(bool ok,string what){ Console.WriteLine((ok?"ok   ":"FAIL ")+what); if(!ok) bad++; }
 // a closed hull-like shape, or a flat square sheet facing x
 static void Ball(int n,List<Vector3> v,List<List<int>> f){ int r=(int)Math.Sqrt(n/2.0); v.Add(new Vector3(0,3,0)); v.Add(new Vector3(0,-3,0));
  for(int i=1;i<r;i++) for(int j=0;j<2*r;j++){ double a=Math.PI*i/r,b=Math.PI*j/r; v.Add(new Vector3((float)(3*Math.Sin(a)*Math.Cos(b)),(float)(3*Math.Cos(a)),(float)(5*Math.Sin(a)*Math.Sin(b)))); }
  Func<int,int,int> id=(i,j)=>2+(i-1)*2*r+j%(2*r);
  for(int j=0;j<2*r;j++){ f.Add(new List<int>{0,id(1,j+1),id(1,j)}); f.Add(new List<int>{1,id(r-1,j),id(r-1,j+1)}); for(int i=1;i<r-1;i++) f.Add(new List<int>{id(i,j),id(i,j+1),id(i+1,j+1),id(i+1,j)}); } }
 static void Sheet(int n,List<Vector3> v,List<List<int>> f){ int r=(int)Math.Sqrt(n); for(int i=0;i<r;i++) for(int j=0;j<r;j++) v.Add(new Vector3(0,i*6f/r,j*6f/r)); for(int i=0;i<r-1;i++) for(int j=0;j<r-1;j++){ int a=i*r+j; f.Add(new List<int>{a,a+1,a+r+1,a+r}); } }
 static void Main(string[] args){
  int[] sizes=args.Length>0?Array.ConvertAll(args,int.Parse):new[]{1000,5000};
  foreach(int n in sizes) for(int kind=0;kind<2;kind++){
   var v=new List<Vector3>(); var f=new List<List<int>>(); if(kind==0) Ball(n,v,f); else Sheet(n,v,f);
   var sw=Stopwatch.StartNew(); string sv=MeshGeometry.FormatVerts(v),sf=MeshGeometry.FormatFaces(f); var v2=MeshGeometry.ParseVerts(sv); var f2=MeshGeometry.ParseFaces(sf,v2.Count); long io=sw.ElapsedMilliseconds;
   string line=$"{(kind==0?"ball ":"sheet")} {v.Count,6} vertices: save+load {io} ms ({(sv.Length+sf.Length)/1024} KB)";
   MeshData md=null; int drawn=0;
   foreach(int h in new[]{Hitboxes.Exact,8,Hitboxes.Flat}){ sw.Restart(); md=new MeshData(); var hulls=new List<Vector3[]>(); MeshGeometry.BuildShell(v2,f2,0.025f,1f,md,hulls,h); drawn=md.v.Count; line+=$", {(h==0?"exact":h>0?"simple":"flat")} {sw.ElapsedMilliseconds} ms ({hulls.Count})"; }
   sw.Restart(); var occ=new Occlusion(v2,f2,md); long made=sw.ElapsedMilliseconds; sw.Restart(); occ.SetEye(new Vector3(9,4,7)); int hid=0,q=0;
   for(int i=0;i<v2.Count;i++){ q++; if(occ.Hidden(v2[i],i,i)) hid++; } foreach(var x in f2) for(int j=0;j<x.Count;j++) if(x[j]<x[(j+1)%x.Count]){ q++; if(occ.Hidden((v2[x[j]]+v2[x[(j+1)%x.Count]])*0.5f,x[j],x[(j+1)%x.Count])) hid++; }
   Console.WriteLine(line+$", hidden lines {made}+{sw.ElapsedMilliseconds} ms ({hid} of {q}); {drawn} drawn vertices");
   if(kind==0){ var h8=new List<Vector3[]>(); MeshGeometry.BuildShell(v2,f2,0.025f,1f,new MeshData(),h8,8); Check(h8.Count==8,"Simple uses its 8 hitboxes"); }
   Check(f2.Count==f.Count&&v2.Count==v.Count&&(kind==0||hid==0),"saved and loaded whole"); }
  Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED"); Environment.Exit(bad); }}
