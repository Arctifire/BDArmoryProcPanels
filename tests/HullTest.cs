using System; using UnityEngine; using BDArmoryProcPanels;
static class HullTest { static void Main(){ int f=0;
 Func<Vector3,Vector3,Vector3,float,Vector3[]> H=(a,b,c,t)=>new[]{a+new Vector3(0,t,0),b+new Vector3(0,t,0),c+new Vector3(0,t,0),a-new Vector3(0,t,0),b-new Vector3(0,t,0),c-new Vector3(0,t,0)};
 bool good=MeshGeometry.HullHasVolume(H(Vector3.zero,new Vector3(1,0,0),new Vector3(0,0,1),0.01f));
 bool dup=MeshGeometry.HullHasVolume(H(Vector3.zero,Vector3.zero,new Vector3(0,0,1),0.01f));
 bool line=MeshGeometry.HullHasVolume(H(Vector3.zero,new Vector3(1,0,0),new Vector3(2,0,0),0.01f));
 bool flat=MeshGeometry.HullHasVolume(H(Vector3.zero,new Vector3(1,0,0),new Vector3(0,0,1),0f));
 bool small=MeshGeometry.HullHasVolume(H(Vector3.zero,new Vector3(0.01f,0,0),new Vector3(0,0,0.01f),0.001f));
 if(!good){f++;Console.WriteLine("FAIL normal plate");} if(dup){f++;Console.WriteLine("FAIL stacked corners");} if(line){f++;Console.WriteLine("FAIL corners in a line");} if(flat){f++;Console.WriteLine("FAIL no thickness");} if(!small){f++;Console.WriteLine("FAIL 1 cm triangle should still count");}
 Console.WriteLine(f==0?"ALL PASSED":f+" FAILURES");}}
