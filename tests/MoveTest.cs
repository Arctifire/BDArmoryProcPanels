using System; using System.Collections.Generic; using UnityEngine; using BDArmoryProcPanels;
static class MoveTest { static void Main(){ int f=0;
 var start=new List<Vector2>{Vector2.zero,new Vector2(0.1f,0),Vector2.zero,Vector2.zero};
 var o=ModuleBDProcArmorPanel.MoveCorners(start,new List<int>{1,2},new Vector2(0.5f,-0.25f),4);
 if(!(Math.Abs(o[1].x-0.6f)<1e-5&&Math.Abs(o[2].x-0.5f)<1e-5&&o[0].x==0&&o[3].x==0&&Math.Abs(o[2].y+0.25f)<1e-5)){f++;Console.WriteLine("FAIL multi-corner move");}
 if(start[1].x!=0.1f){f++;Console.WriteLine("FAIL start offsets changed");}
 var o2=ModuleBDProcArmorPanel.MoveCorners(new List<Vector2>(),new List<int>{5},new Vector2(1,1),4);
 if(o2.Count!=4){f++;Console.WriteLine("FAIL out-of-range index handling");}
 Console.WriteLine(f==0?"ALL PASSED":f+" FAILURES");}}
