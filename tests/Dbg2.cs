using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class D { static void Main(){
  var rv=new List<Vector3>{ new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1), new Vector3(0,0,1), new Vector3(2,0,0), new Vector3(2,0,1) };
  var rf=new List<List<int>>{ new List<int>{0,1,2,3}, new List<int>{1,2,5,4} };
  var md=new MeshData(); var hulls=new List<Vector3[]>(); MeshGeometry.BuildShell(rv,rf,0.2f,1,md,hulls);
  foreach(var h in hulls) Console.WriteLine(string.Join(" ", Array.ConvertAll(h, p=>p.ToString())));
  Console.WriteLine("tris "+md.t.Count/3);
}}
