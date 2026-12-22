using System; using System.Collections.Generic; using System.Reflection; using UnityEngine; using BDArmoryProcPanels;
static class D { static void Main(){
 var p=new ModuleBDProcArmorPanel(); p.shape="Polygon"; p.sides=6; p.polyWidth=2; p.polyLength=2;
 var t=typeof(ModuleBDProcArmorPanel); BindingFlags f=BindingFlags.NonPublic|BindingFlags.Instance;
 t.GetMethod("ResizeOffsets",f).Invoke(p,null);
 foreach(var v in (List<Vector2>)t.GetMethod("BaseOutline",f).Invoke(p,null)) Console.Write("("+v.x.ToString("F3")+","+v.y.ToString("F3")+") ");
 Console.WriteLine(); p.editEdges=true; p.selected=1; t.GetMethod("LoadSelectionIntoSliders",f).Invoke(p,null);
 p.offA=0.5f; t.GetMethod("ApplySelectionSliders",f).Invoke(p,null); Console.WriteLine(p.vertexOffsets);}}
