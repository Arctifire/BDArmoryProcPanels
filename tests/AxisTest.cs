using System; using UnityEngine; using BDArmoryProcPanels;
// Arrows on flat panels: a drag along any arrow must move the corner that far along that arrow, without leaving the panel.
static class AxisTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static void Main(){
  Vector3[] axes={new Vector3(1,0,0),new Vector3(0,1,0),new Vector3(0,0,1)};
  foreach(float deg in new[]{0f,30f,45f,85f,90f}) foreach(float scale in new[]{1f,2.5f}){
   // panel tilted about world X, uniformly scaled
   float c=(float)Math.Cos(deg*Math.PI/180), s=(float)Math.Sin(deg*Math.PI/180);
   Func<Vector3,Vector3> toWorld=v=>new Vector3(v.x, v.y*c-v.z*s, v.y*s+v.z*c)*scale;
   Func<Vector3,Vector3> toLocal=v=>new Vector3(v.x, v.y*c+v.z*s, -v.y*s+v.z*c)*(1/scale);
   string at=" (tilt "+deg+", scale "+scale+")"; Vector2 step;
   for(int a=0;a<3;a++){
    float inPlane=a==0?1:a==1?s:c;
    bool shown=ModuleBDProcArmorPanel.InPlaneStep(axes[a],toLocal,toWorld,out step);
    Check(shown==(Math.Abs(inPlane)>=0.2f),"absolute "+"XYZ"[a]+(shown?" shown":" hidden")+at);
    if(shown) Check(Math.Abs(Vector3.Dot(toWorld(new Vector3(step.x,0,step.y)),axes[a])-1)<1e-4,"absolute "+"XYZ"[a]+": 1 m on the arrow is 1 m along the axis"+at);
    // local arrows: X and Z move straight along the panel's own axes, Y is never shown
    Vector3 dir=toWorld(axes[a])*(1/scale);
    shown=ModuleBDProcArmorPanel.InPlaneStep(dir,toLocal,toWorld,out step);
    if(a==1) Check(!shown,"local Y hidden"+at);
    else Check(shown && (toWorld(new Vector3(step.x,0,step.y))-dir).magnitude<1e-4,"local "+"XYZ"[a]+" moves along its own axis"+at);
   }}
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
