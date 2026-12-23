using System; using System.IO; using System.Collections.Generic; using System.Globalization; using UnityEngine; using BDArmoryProcPanels;
// Faces that share only a corner, fold back sharply or meet three to an edge: the plate must stay on its vertices, closed and evenly thick.
static class JoinTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static string K(Vector3 p){ return Math.Round(p.x*2e4)+","+Math.Round(p.y*2e4)+","+Math.Round(p.z*2e4); }
 // open edges: directed edges with no partner going the other way
 static int Open(MeshData md){ var d=new Dictionary<string,int>(); for(int i=0;i<md.t.Count;i+=3) for(int e=0;e<3;e++){ string a=K(md.v[md.t[i+e]]), b=K(md.v[md.t[i+(e+1)%3]]); if(a==b) continue; string f=a+"|"+b, r=b+"|"+a; int n; if(d.TryGetValue(r,out n)&&n>0) d[r]=n-1; else { d.TryGetValue(f,out n); d[f]=n+1; } } int o=0; foreach(var kv in d) o+=kv.Value; return o; }
 static float Far(MeshData md, List<Vector3> v){ float w=0; foreach(var p in md.v){ float b=1e9f; foreach(var q in v) b=Math.Min(b,(p-q).magnitude); w=Math.Max(w,b);} return w; }
 // how far the plate is from its full thickness, at worst, over all triangle corners
 static float Uneven(List<Vector3> v, List<List<int>> f, float t){ float w=0; var md=new MeshData(); var h=new List<Vector3[]>(); MeshGeometry.BuildShell(v,f,t,1,md,h); foreach(var x in h){ int k=x.Length/2; Vector3 a=(x[0]+x[k])*0.5f,b=(x[1]+x[k+1])*0.5f,c=(x[2]+x[k+2])*0.5f, n=Vector3.Cross(b-a,c-a).normalized; for(int i=0;i<k;i++) w=Math.Max(w,Math.Abs(Math.Abs(Vector3.Dot(x[i]-x[i+k],n))-t)); } return w; }
 static void Case(string name, string vs, string fs, float t, float maxFar, float maxUneven=0.02f){
  var v=MeshGeometry.ParseVerts(vs); var f=MeshGeometry.ParseFaces(fs,v.Count); var md=new MeshData(); var h=new List<Vector3[]>();
  MeshGeometry.BuildShell(v,f,t,1,md,h);
  float far=Far(md,v)/t, un=Uneven(v,f,t)/t; int open=Open(md);
  Check(far<=maxFar, name+": surface stays within "+maxFar+" thicknesses of the vertices ("+far.ToString("0.00")+")");
  Check(un<maxUneven, name+": even thickness (off by "+(un*100).ToString("0.0")+"%)");
  Check(open==0, name+": closed, "+open+" open edges");
  using(var o=new StreamWriter("/tmp/join_"+name.Replace(' ','_')+".obj")){ var ci=CultureInfo.InvariantCulture; foreach(var p in md.v) o.WriteLine(string.Format(ci,"v {0} {1} {2}",p.x,p.y,p.z)); for(int i=0;i<md.t.Count;i+=3) o.WriteLine("f "+(md.t[i]+1)+" "+(md.t[i+1]+1)+" "+(md.t[i+2]+1)); foreach(var g in f) for(int j=0;j<g.Count;j++){ var a=v[g[j]]; var b=v[g[(j+1)%g.Count]]; o.WriteLine(string.Format(ci,"#w {0} {1} {2} {3} {4} {5}",a.x,a.y,a.z,b.x,b.y,b.z)); } }
 }
 static void Main(){
  // Arc's screenshots: P joins the big sloping face to the small ones by a corner only; a second sheet folds back under it
  string arc="0,0,0;2.2,0.1,-0.7;2.9,-1.2,1.3;0.7,-1.4,2.1;-0.45,0.12,-0.1;-0.9,0.22,-0.35;-0.3,0.15,-0.95;0.25,0.1,-0.5;0.75,0.05,-0.35;0.2,-1.9,1.5;2.4,-1.8,0.6";
  Case("arc", arc, "0 1 2 3;5 4 7 6;4 0 7;0 8 7;3 2 10 9", 0.12f, 1.05f, 0.05f);
  Case("arc wound", arc, "3 2 1 0;5 4 7 6;7 0 4;0 8 7;3 2 10 9", 0.12f, 1.05f, 0.05f);
  Case("bow tie", "0,0,0;1,0,0;1,0,1;-1,0,0;-1,0,-1", "0 1 2;0 4 3", 0.1f, 0.6f);
  Case("tee", "0,0,0;1,0,0;1,0,1;0,0,1;-1,0,0;-1,0,1;0,1,0;0,1,1", "0 1 2 3;0 3 5 4;0 3 7 6", 0.1f, 1f);
  Case("cross", "0,0,0;1,0,0;1,0,1;0,0,1;-1,0,0;-1,0,1;0,1,0;0,1,1;0,-1,0;0,-1,1", "0 1 2 3;0 3 5 4;0 3 7 6;0 8 9 3", 0.1f, 1f);
  foreach(int deg in new[]{5,20,45,59,61,90,135,175}){ double r=deg*Math.PI/180; var ci=CultureInfo.InvariantCulture; string p=Math.Cos(r).ToString("0.######",ci)+","+Math.Sin(r).ToString("0.######",ci); Case("fold "+deg, "0,0,0;0,0,1;1,0,1;1,0,0;"+p+",1;"+p+",0", "0 1 2 3;0 1 4 5", 0.1f, 1.05f); }
  Case("uneven corner", "0,0,0;0,0,1;1,0,1;1,0,0;0.1,1,0;0,1,1", "0 1 2 3;0 1 5 4", 0.1f, 1.1f);
  // snapped together, not merged: same plate as merged
  Case("snapped", "0,0,0;1,0,0;1,0,1;0,0,1;1.00001,0,0;1,0.00001,1;1,1,1;1,1,0", "0 1 2 3;4 5 6 7", 0.1f, 1f);
  Case("doubled", "0,0,0;1,0,0;1,0,1;0,0,1;0,0,0;1,0,0;1,0,1;0,0,1", "0 1 2 3;4 5 6 7", 0.1f, 0.6f);
  // Moebius strip
  var sb=new System.Text.StringBuilder(); var fb=new System.Text.StringBuilder(); int N=16; for(int i=0;i<N;i++){ double a=i*2*Math.PI/N, b=a/2; for(int s=-1;s<=1;s+=2){ double R=2+0.5*s*Math.Cos(b); sb.Append(string.Format(CultureInfo.InvariantCulture,"{0:0.#####},{1:0.#####},{2:0.#####};",R*Math.Cos(a),0.5*s*Math.Sin(b),R*Math.Sin(a))); } int j=(i+1)%N; bool w=j==0; fb.Append((2*i)+" "+(2*i+1)+" "+(2*j+(w?0:1))+" "+(2*j+(w?1:0))+(i<N-1?";":"")); }
  Case("twisted loop", sb.ToString().TrimEnd(';'), fb.ToString(), 0.05f, 1f);
  // clicking a face: the first one the ray hits, from either side or on its edge wall
  var pv=MeshGeometry.ParseVerts("0,0,0;1,0,0;1,0,1;0,0,1;2,1,0;2,1,1"); var pf=MeshGeometry.ParseFaces("0 1 2 3;1 4 5 2",6); var pm=new MeshData(); MeshGeometry.BuildShell(pv,pf,0.1f,1,pm,null); float d;
  Func<float,float,float,float,float,float,int> at=(x,y,z,dx,dy,dz)=>MeshGeometry.FaceAt(pm,new Vector3(x,y,z),new Vector3(dx,dy,dz),out d);
  Check(pm.face.Count==pm.t.Count/3,"every drawn triangle knows its face");
  Check(at(0.5f,3,0.4f,0,-1,0)==0&&at(0.5f,-3,0.4f,0,1,0)==0,"flat face picked from above and below");
  Check(at(1.5f,3,0.4f,0,-1,0)==1,"sloping face picked");
  Check(at(-2,0,0.5f,1,0,0)==0&&at(-2,0.6f,0.5f,1,0,0)==1,"edge wall picks its own face; the slope behind is picked over it");
  Check(at(5,3,0.4f,0,-1,0)==-1&&at(0.5f,3,0.4f,0,1,0)==-1,"nothing beside the plate or behind the camera");
  MeshGeometry.FaceAt(pm,new Vector3(0.5f,3.05f,0.4f),new Vector3(0,-2,0),out d); Check(Math.Abs(d-1.5f)<1e-4f,"distance is in lengths of the direction");
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
