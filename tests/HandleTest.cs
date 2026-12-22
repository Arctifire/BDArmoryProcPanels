using System; using System.Collections.Generic; using System.Reflection; using UnityEngine; using BDArmoryProcPanels;
static class HandleTest { static void Main(){
 var q=new ModuleBDProcArmorPanel(); q.span=2; q.rootWidth=2; q.tipWidth=2;
 typeof(ModuleBDProcArmorPanel).GetField("offsets",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(q,new List<Vector2>{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero});
 var h=(List<Vector2>)typeof(ModuleBDProcArmorPanel).GetMethod("AllHandlePoints",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(q,null);
 bool ok = h.Count==8 && Math.Abs(h[1].x-1)<1e-5 && Math.Abs(h[4].x)<1e-5 && Math.Abs(h[4].y)<1e-5 && Math.Abs(h[6].y-2)<1e-5;
 Console.WriteLine((ok?"ok   ":"FAIL: ")+"quad panel shows 4 corner + 4 edge handles at the right spots"); Console.WriteLine(ok?"ALL PASSED":"1 FAILURES");
}}
