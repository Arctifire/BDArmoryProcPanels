using System; using System.IO; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class CraftHull { static void Main(){
 var v=MeshGeometry.ParseVerts(File.ReadAllText("craftverts.txt").Trim()); var f=MeshGeometry.ParseFaces(File.ReadAllText("craftfaces.txt").Trim(), v.Count);
 var md=new MeshData(); var hulls=new List<Vector3[]>();
 float area=MeshGeometry.BuildShell(v,f,0.025f,1f,md,hulls);
 int good=0; float ha=0; int maxk=0;
 foreach(var h in hulls){ if(MeshGeometry.HullHasVolume(h)) good++; int k=h.Length/2; maxk=Math.Max(maxk,k);
   Vector3 c=Vector3.zero; for(int i=1;i+1<k;i++) c=c+Vector3.Cross(h[i]-h[0],h[i+1]-h[0]); ha+=c.magnitude*0.5f; }
 Console.WriteLine($"verts {v.Count} faces {f.Count} skinTris {md.t.Count/3} hulls {hulls.Count} usable {good} maxCorners {maxk} shellArea {area:F4} hullArea {ha:F4}");
 // concave L-shape must not become one hull
 var lv=new List<Vector3>{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,0,1),new Vector3(0,0,1),new Vector3(2,0,0),new Vector3(2,0,1),new Vector3(1,0,2),new Vector3(0,0,2)};
 var lf=new List<List<int>>{new List<int>{0,1,2,3},new List<int>{1,4,5,2},new List<int>{3,2,6,7}};
 var lh=new List<Vector3[]>(); MeshGeometry.BuildShell(lv,lf,0.02f,1f,new MeshData(),lh);
 float la=0; foreach(var h in lh){int k=h.Length/2; Vector3 c=Vector3.zero; for(int i=1;i+1<k;i++) c=c+Vector3.Cross(h[i]-h[0],h[i+1]-h[0]); la+=c.magnitude*0.5f;}
 Console.WriteLine($"L-shape hulls {lh.Count} area {la:F3} (want >1 hulls, area 3.000)");
 // bent plate: two faces at 90 deg stay separate
 var bv=new List<Vector3>{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,0,1),new Vector3(0,0,1),new Vector3(1,1,0),new Vector3(1,1,1)};
 var bf=new List<List<int>>{new List<int>{0,1,2,3},new List<int>{1,4,5,2}}; var bh=new List<Vector3[]>(); MeshGeometry.BuildShell(bv,bf,0.02f,1f,new MeshData(),bh);
 Console.WriteLine($"bent hulls {bh.Count} (want 2)");
}}
