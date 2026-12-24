using System; using System.IO; using System.Collections.Generic; using System.Globalization; using UnityEngine; using BDArmoryProcPanels;
// Turning panels into mesh armour, on a small made-up craft and on any craft files given as arguments.
static class ConvertTest {
 static int fails=0; static void Check(bool ok,string w){ if(!ok){fails++;Console.WriteLine("FAIL: "+w);} else Console.WriteLine("ok   "+w);}
 static readonly CultureInfo CI=CultureInfo.InvariantCulture;
 static ConfigNode Load(IEnumerable<string> lines){ var root=new ConfigNode("root"); var at=new Stack<ConfigNode>(); at.Push(root); string last=null;
  foreach(var raw in lines){ var l=raw.Trim(); if(l=="") continue; if(l=="{"){ var n=new ConfigNode(last); at.Peek().AddNode(n); at.Push(n);} else if(l=="}") at.Pop(); else { int e=l.IndexOf('='); if(e>0) at.Peek().AddValue(l.Substring(0,e).Trim(), l.Substring(e+1).Trim()); else last=l; } } return root; }
 static ConfigNode Module(ConfigNode p,string name){ foreach(var m in p.GetNodes("MODULE")) if(m.GetValue("name")==name) return m; return null; }
 static float F(ConfigNode n,string k){ return float.Parse(n.GetValue(k),CI); }
 // the points of BDArmory's models (read from the .mu files), scaled the way BDAdjustableArmor scales them
 static List<Vector3> Points(string part,ConfigNode m,float t){ float w=F(m,"Width"),l=F(m,"Length"); var r=new List<Vector3>(); Action<float,float,float> add=(x,y,s)=>{ foreach(int z in new[]{-1,1}) r.Add(new Vector3(x*s,z*t/2,-y*l)); };
  if(part.StartsWith("BD.PanelArmorIsoTri")){ float s=m.GetValue("scaleneTri")=="True"?F(m,"scaleneWidth"):w; for(int two=0;two<2;two++){ add(0,-.5f,w);add(0,.5f,w);add(.5f,-.5f,w); add(0,-.5f,s);add(0,.5f,s);add(-.5f,-.5f,s);} foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1}) foreach(int z in new[]{-1,1}) r.Add(new Vector3(x*4e-4f,y*4e-4f,z*4e-4f)); }
  else { add(-.5f,-.5f,w);add(-.5f,.5f,w);add(.5f,-.5f,w); if(!part.StartsWith("BD.PanelArmorTri")) add(.5f,.5f,w); } return r; }
 static List<List<int>> OneFace(int n){ var f=new List<int>(); for(int i=0;i<n;i++) f.Add(i); return new List<List<int>>{f}; }
 static List<ArmorShape> Panels(ConfigNode craft){ var r=new List<ArmorShape>(); foreach(var p in craft.GetNodes("PART")){ var a=Module(p,"BDAdjustableArmor"); if(a==null) continue; var h=Module(p,"HitpointTracker"); string id=p.GetValue("part"); float t=F(h,"Armor")/1000f; var c=MeshGeometry.FlatOutline(Points(id,a,t),new Vector3(0,1,0)); int want=id.StartsWith("BD.PanelArmor_")?4:3; if(c==null||c.Count!=want) Check(false,"outline of "+id); else r.Add(new ArmorShape{id=id,kind=h.GetValue("Armor")+" "+h.GetValue("ArmorTypeNum"),verts=c,faces=OneFace(c.Count)}); } return r; }
 static Vector3 P(ConfigNode n){ return KSPUtil.ParseVector3(n.GetValue("pos")); } static Quaternion R(ConfigNode n){ return KSPUtil.ParseQuaternion(n.GetValue("rot")); }
 static bool Mentions(ConfigNode n,HashSet<string> ids){ foreach(var v in n.values) foreach(var id in ids) if(v.value.Contains(id)) return true; foreach(var c in n.nodes) if(Mentions(c,ids)) return true; return false; }
 static void Whole(string what,Func<ConfigNode> load,bool join,bool sides=false){
  var before=load(); var craft=load(); var panels=Panels(craft); int n0=craft.GetNodes("PART").Length;
  var want=new List<Vector3>(); var at=new Dictionary<string,ConfigNode>(); foreach(var p in before.GetNodes("PART")) at[p.GetValue("part")]=p; foreach(var f in panels) foreach(var c in f.verts) want.Add(P(at[f.id])+R(at[f.id])*c);
  var kinds=new HashSet<string>(); foreach(var f in panels) kinds.Add(f.kind);
  var res=CraftConvert.Convert(craft,panels,join,sides,m=>m=="HitpointTracker"||m=="ModulePartVariants",100000,1000f);
  what+=sides?" two sides: ":join?" joined: ":" each: "; var parts=craft.GetNodes("PART"); int meshes=0; var ids=new Dictionary<string,ConfigNode>(); foreach(var p in parts) ids[p.GetValue("part")]=p;
  Check(res.panels==panels.Count&&(sides?res.meshes>=kinds.Count&&res.meshes<=3*kinds.Count:res.meshes==(join?kinds.Count:panels.Count))&&parts.Length==n0-panels.Count+res.meshes,what+panels.Count+" panels into "+res.meshes+" meshes, "+parts.Length+" parts");
  var old=new HashSet<string>(); foreach(var f in panels) old.Add(f.id); bool left=false; foreach(var p in parts) left|=Mentions(p,old); Check(!left,what+"nothing mentions the old panels");
  // a tree from the first part, parents before children
  var parent=new Dictionary<string,string>(); bool tree=true; var seen=new HashSet<string>(); foreach(var p in parts){ string id=p.GetValue("part"); if(join&&seen.Count>0&&!parent.ContainsKey(id)) tree=false; seen.Add(id); foreach(var l in p.GetValues("link")){ if(!ids.ContainsKey(l)||parent.ContainsKey(l)||(join&&seen.Contains(l))) tree=false; parent[l]=id; } }
  Check(tree&&parent.Count==parts.Length-1&&parts[0].GetValue("pos")!=null,what+"one tree"+(join?", parents first":""));
  bool sym=true,place=true,attach=true,mods=true; var got=new List<Vector3>();
  foreach(var p in parts){ string id=p.GetValue("part"), par; foreach(var s in p.GetValues("sym")) if(s==id||!ids.ContainsKey(s)||Array.IndexOf(ids[s].GetValues("sym"),id)<0) sym=false;
   bool mesh=id.StartsWith("BDPP.MeshArmor_");
   if(parent.TryGetValue(id,out par)){ var q=ids[par]; bool touched=mesh||par.StartsWith("BDPP.MeshArmor_"); if(touched){ if(p.GetValue("attm")!="1"||!p.GetValue("srfN").StartsWith("srfAttach,"+par+",")||p.GetValue("srfN").Split(',').Length!=6) attach=false; }
    if(touched&&join){ var rel=KSPUtil.ParseVector3(p.GetValue("attPos0"))+KSPUtil.ParseVector3(p.GetValue("attPos")); if((P(q)+R(q)*rel-P(p)).magnitude>0.02f) { place=false; } } }
   if(!mesh){ if(P(p)!=P(at[id])) place=false; continue; }
   meshes++; if(p.GetValues("attN").Length>0) attach=false;
   var a=p.GetNodes("MODULE"); if(a[0].GetValue("name")!="HitpointTracker"||a[1].GetValue("name")!="ModuleBDMeshArmor"||Module(p,"BDAdjustableArmor")!=null) mods=false;
   var v=MeshGeometry.ParseVerts(a[1].GetValue("meshVerts")); var fs=MeshGeometry.ParseFaces(a[1].GetValue("meshFaces"),v.Count); foreach(var x in v) got.Add(P(p)+R(p)*x);
   foreach(bool merge in new[]{true,false}){ var md=new MeshData(); var h=new List<Vector3[]>(); float area=MeshGeometry.BuildShell(v,fs,0.02f,1,md,h,Hitboxes.Exact,merge); if(area<=0||h.Count==0) mods=false; foreach(var x in md.v) if(float.IsNaN(x.x+x.y+x.z)) mods=false; }
   string dump=Environment.GetEnvironmentVariable("DUMP"); if(join&&dump!=null&&v.Count>50) foreach(bool merge in new[]{true,false}){ var md=new MeshData(); MeshGeometry.BuildShell(v,fs,0.05f,1,md,null,Hitboxes.Exact,merge); using(var o=new StreamWriter(dump+"_"+v.Count+"_"+merge+".obj")){ foreach(var x in md.v) o.WriteLine(string.Format(CI,"v {0} {1} {2}",x.x,x.y,x.z)); for(int k=0;k<md.t.Count;k+=3) o.WriteLine("f "+(md.t[k]+1)+" "+(md.t[k+1]+1)+" "+(md.t[k+2]+1)); } }
   if(join) Console.WriteLine("     "+v.Count+" vertices, "+fs.Count+" faces");
  }
  if(join){ bool onRoot=true; string rootId=parts[0].GetValue("part"); foreach(var p in parts){ string id=p.GetValue("part"); if(id.StartsWith("BDPP.MeshArmor_")&&id!=rootId&&parent[id]!=rootId) onRoot=false; } Check(onRoot,what+"every mesh is on the root"); }
  if(join){ int linked=0; float off=0,edit=0; var rp=P(parts[0]); var rr=R(parts[0])*new Vector3(1,0,0); foreach(var p in parts) if(p.GetValue("part").StartsWith("BDPP.MeshArmor_")) foreach(var s in p.GetValues("sym")){ linked++; var q=ids[s]; off=Math.Max(off,(P(p)-rr*(2*Vector3.Dot(P(p)-rp,rr))-P(q)).magnitude); if(p.GetValue("symMethod")!="Mirror"||(R(p)*new Vector3(0,1,0)-R(q)*new Vector3(0,1,0)).magnitude>1e-3) off=9;
     var mp=Module(p,"ModuleBDMeshArmor"); var mq=Module(q,"ModuleBDMeshArmor"); var shift=mp.GetValue("mirrorShift")!=null?KSPUtil.ParseVector3(mp.GetValue("mirrorShift")):new Vector3(0,0,0); var back=Quaternion.Inverse(R(q));
     var made=MeshGeometry.MirrorVerts(MeshGeometry.ParseVerts(mp.GetValue("meshVerts")),x=>P(p)+R(p)*x,x=>back*(x-P(q)),P(p),P(q)); var has=MeshGeometry.ParseVerts(mq.GetValue("meshVerts")); if(made.Count!=has.Count||mp.GetValue("meshFaces")!=mq.GetValue("meshFaces")) edit=9; else for(int k=0;k<has.Count;k++) edit=Math.Max(edit,(made[k]+shift-has[k]).magnitude); }
   if(sides){ int stray=0,mid=0; foreach(var p in parts) if(p.GetValue("part").StartsWith("BDPP.MeshArmor_")&&p.GetValues("sym").Length==0){ var mm=Module(p,"ModuleBDMeshArmor"); var vv=MeshGeometry.ParseVerts(mm.GetValue("meshVerts")).ConvertAll(x=>Vector3.Dot(P(p)+R(p)*x-rp,rr)); foreach(var f in MeshGeometry.ParseFaces(mm.GetValue("meshFaces"),vv.Count)){ mid++; if(f.TrueForAll(k=>vv[k]>0.02f)||f.TrueForAll(k=>vv[k]<-0.02f)) stray++; } } Console.WriteLine("     middle: "+mid+" panels, "+stray+" of them to one side"); }
   Check(linked==2*res.pairs,what+res.meshes+" meshes, "+res.pairs+" mirrored pairs, "+res.unlinked+" not linked"); Check(off<1e-3,what+"moving one side leaves the other where it is, off by "+off); Check(edit<1e-3,what+"editing one side gives the other's shape, off by "+edit); }
  Check(sym,what+"symmetry links go both ways"); Check(attach,what+"mesh parts and what's on them are surface attached"); Check(place,what+"parts stay where they were"); Check(mods&&meshes==res.meshes,what+"armour settings kept, meshes build");
  float worst=0; foreach(var w in want){ float b=1e9f; foreach(var g in got) b=Math.Min(b,(g-w).magnitude); worst=Math.Max(worst,b); } Check(worst<(sides?0.006f:0.0015f),what+"corners stay in place, off by "+(worst*1000).ToString("0.000",CI)+" mm at most");
 }
 static string Part(string id,string pos,string rot,string attm,string links,string extra,string modules){ string l=""; foreach(var x in links.Split(' ')) if(x!="") l+="link = "+x+"\n"; return "PART\n{\npart = "+id+"\npersistentId = "+id.Substring(id.LastIndexOf('_')+1)+"\npos = "+pos+"\nattPos = 0,0,0\nattPos0 = 0,0,0\nrot = "+rot+"\nattRot = 0,0,0,1\nattRot0 = 0,0,0,1\nmir = 1,1,1\nattm = "+attm+"\n"+l+extra+modules+"}\n"; }
 static string Panel(float w,float l,float mm){ return "MODULE\n{\nname = HitpointTracker\nArmor = "+mm.ToString(CI)+"\nArmorTypeNum = 2\n}\nMODULE\n{\nname = BDAdjustableArmor\nWidth = "+w.ToString(CI)+"\nLength = "+l.ToString(CI)+"\nscaleneWidth = 1\nscaleneTri = False\n}\nMODULE\n{\nname = ModuleMirrorPlacement\n}\nMODULE\n{\nname = ModulePartVariants\nselectedVariant = Light Gray\n}\n"; }
 static void Main(string[] args){
  // angles kept apart: each plate has its own square corners, flat neighbours still join
  var v=MeshGeometry.ParseVerts("0,0,0;1,0,0;1,0,1;0,0,1;1,1,0;1,1,1;-1,0,0;-1,0,1"); var fc=MeshGeometry.ParseFaces("0 1 2 3;1 4 5 2;0 3 7 6",8);
  foreach(bool merge in new[]{true,false}){ var md=new MeshData(); var h=new List<Vector3[]>(); float area=MeshGeometry.BuildShell(v,fc,0.1f,1,md,h,Hitboxes.Exact,merge); float hi=-9,lo=9; foreach(var p in md.v){ hi=Math.Max(hi,p.x); lo=Math.Min(lo,p.y); } var c=new HashSet<string>(); foreach(var p in md.v) c.Add(Math.Round(p.x*1e3)+","+Math.Round(p.y*1e3)+","+Math.Round(p.z*1e3));
   Check(Math.Abs(area-3)<1e-4&&Math.Abs(hi-1.05f)<1e-4&&Math.Abs(lo+0.05f)<1e-4,"right angle, merge "+merge+": thickness and area");
   Check(c.Contains("1050,-50,0")==merge&&c.Contains("1000,-50,0")!=merge&&c.Contains("1050,0,0")!=merge,"right angle, merge "+merge+(merge?": mitred corner":": square edges"));
   Check(h.Count==(merge?3:2)||h.Count==2,"hitboxes, merge "+merge+": "+h.Count); }
  // merging vertices in the same place
  var mv=MeshGeometry.ParseVerts("0,0,0;1,0,0;1,0,1;0,0,1;1,0,0;2,0,0;2,0,1;1,0,1;0,0,0;5,0,0;5,0,0.001"); var mf=MeshGeometry.ParseFaces("0 1 2 3;4 5 6 7;8 4;9 10;0 1 2 3",11);
  int gone=MeshGeometry.MergeSamePlace(mv,mf); Check(gone==3&&mv.Count==8,"3 doubled vertices merged, 1 mm apart isn't doubled"); Check(MeshGeometry.FormatFaces(mf)=="0 1 2 3;1 4 5 2;6 7","shared edge, doubled face and spare edge gone: "+MeshGeometry.FormatFaces(mf));
  Check(MeshGeometry.MergeSamePlace(mv,mf)==0&&mf.Count==3,"nothing left to merge");
  // not flat
  var wedge=new List<Vector3>{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,0,1),new Vector3(0,0,1),new Vector3(0,.2f,0),new Vector3(0,.2f,1)}; Check(MeshGeometry.FlatOutline(wedge,new Vector3(0,1,0))==null,"a wedge isn't a flat panel");
  // ids
  var ids=new Dictionary<string,KeyValuePair<string,string>>{{"42",new KeyValuePair<string,string>("BD.PanelArmor_42","M_42")}};
  Check(CraftConvert.Rename("top,BD.PanelArmor_42_0|1|0_1",ids)=="top,M_42_0|1|0_1"&&CraftConvert.Rename("BD.PanelArmor_421 XBD.PanelArmor_42 Other_42 _42",ids)=="BD.PanelArmor_421 XBD.PanelArmor_42 Other_42 _42"&&CraftConvert.Rename("BD.PanelArmor_42 BD.PanelArmor_42",ids)=="M_42 M_42","only exact ids are renamed");
  // root - A(stack) - B(stack) - tank(stack on B), strut on A; C is on the tank, D is thicker; mirrored pair B/C
  string turned="0,0.38268343,0,0.92387953";
  string made=Part("pod_1","0,5,0","0,0,0,1","0","BD.PanelArmor_2","attN = top,BD.PanelArmor_2_0|1|0_0|1|0_0|1|0_0|1|0\n","")
   +Part("BD.PanelArmor_2","0,5,1","0,0,0,1","0","BD.PanelArmor_3 strut_5","attN = left,pod_1_0|0|0_0|0|1_0|0|0_0|0|1\nattN = right,BD.PanelArmor_3_0|0|0_0|0|1_0|0|0_0|0|1\n",Panel(1,1,25))
   +Part("BD.PanelArmor_3","0,5,2",turned,"0","tank_4","attN = left,BD.PanelArmor_2_0|0|0_0|0|1_0|0|0_0|0|1\nsym = BD.PanelArmorTri_6\n",Panel(2,1,25))
   +Part("tank_4","0,6,2","0.70710678,0,0,0.70710678","0","BD.PanelArmorTri_6 BD.PanelArmorIsoTri_7","attN = bottom,BD.PanelArmor_3_0|0|0_0|0|1_0|0|0_0|0|1\nattN = top,Null_0_0|0|0_0|0|1_0|0|0_0|0|1\n","")
   +Part("BD.PanelArmorTri_6","1,6,2",turned,"1","","srfN = srfAttach,tank_4,col,0|0|0.5,0|0|-1,0|0|0.5\nsym = BD.PanelArmor_3\n",Panel(1,2,25))
   +Part("BD.PanelArmorIsoTri_7","-1,6,2",turned,"1","","srfN = srfAttach,tank_4,col,0|0|0.5,0|0|-1,0|0|0.5\n",Panel(1,2,50)).Replace("attPos0 = 0,0,0","attPos0 = -1,0,0")
   +Part("strut_5","0,5,1","0,0,0,1","1","","srfN = srfAttach,BD.PanelArmor_2,,0|0|0.5,0|0|-1,0|0|0.5\n","MODULE\n{\nname = CompoundPart\ntgt = BD.PanelArmorTri_6\n}\n");
  Func<ConfigNode> small=()=>Load(made.Split('\n')); Whole("small craft",small,true); Whole("small craft",small,false);
  var j=small(); CraftConvert.Convert(j,Panels(j),true,false,m=>true,1024,32); foreach(var p in j.GetNodes("PART")){ string id=p.GetValue("part"); if(id=="pod_1") Check(p.GetValue("attN").StartsWith("top,Null_0_0|1|0_"),"the root's node is free again"); if(id=="tank_4") Check(p.GetValue("srfN").StartsWith("srfAttach,BDPP.MeshArmor_2,")&&p.GetValue("attN").StartsWith("bottom,Null_0_"),"tank is on the joined mesh"); if(id=="strut_5") Check(p.GetNodes("MODULE")[0].GetValue("tgt")=="BDPP.MeshArmor_2","strut points at the joined mesh"); }
  foreach(bool verts in new[]{true,false}) try { var s=small(); CraftConvert.Convert(s,Panels(s),true,false,m=>true,verts?5:1024,verts?32:1); Check(false,"too big is refused"); } catch(ConvertException e){ Check(true,"refused: "+e.Message); }
  // a mesh panel, a BDArmory panel and a freeform one (with a notch) welded together
  { Func<string,string,string,string> own=(name,armor,rest)=>"MODULE\n{\nname = HitpointTracker\nArmor = "+armor+"\nArmorTypeNum = 2\n}\nMODULE\n{\nname = "+name+"\n"+rest+"}\n";
   Func<ConfigNode> mixed=()=>Load((Part("pod_1","0,5,0","0,0,0,1","0","BD.PanelArmor_2","","")
    +Part("BD.PanelArmor_2","0,5,0","0,0,0,1","1","BDPP.MeshArmor_3 BDPP.ProcArmorPanel_4","srfN = srfAttach,pod_1,col,0|0|0,0|1|0,0|0|0\n",Panel(1,1,20))
    +Part("BDPP.MeshArmor_3","1,5,0","0,0.7071068,0,0.7071068","1","tank_5","sym = BDPP.MeshArmor_9\nsrfN = srfAttach,BD.PanelArmor_2,col,0|0|0,0|1|0,0|0|0\n",own("ModuleBDMeshArmor","20","meshVerts = 9,9,9\nmeshFaces = \nmergeAngles = False\nhitboxMode = Flat\nhitboxCount = 12\n"))
    +Part("tank_5","1,6,0","0,0,0,1","1","","sym = tank_6\nsrfN = srfAttach,BDPP.MeshArmor_3,col,0|0|0,0|1|0,0|0|0\n","")
    +Part("BDPP.ProcArmorPanel_4","0.5,5,1.5","0,0,0,1","1","BDPP.MeshArmor_9","srfN = srfAttach,BD.PanelArmor_2,col,0|0|0,0|1|0,0|0|0\nattN = root,Null_0_0|0|0_0|0|-1_0|0|0_0|0|-1\n",own("ModuleBDProcArmorPanel","20","span = 1\n"))
    +Part("BDPP.MeshArmor_9","-3,5,0","0,0,0,1","1","tank_6","sym = BDPP.MeshArmor_3\nsrfN = srfAttach,BDPP.ProcArmorPanel_4,col,0|0|0,0|1|0,0|0|0\n",own("ModuleBDMeshArmor","20","meshVerts = 0,0,0;1,0,0;0,0,1\nmeshFaces = 0 1 2\n"))
    +Part("tank_6","-3,6,0","0,0,0,1","1","","sym = tank_5\nsrfN = srfAttach,BDPP.MeshArmor_9,col,0|0|0,0|1|0,0|0|0\n","")).Split('\n'));
   var c=mixed(); var shapes=Panels(c);
   // the mesh panel, turned 90 degrees, is a square next to the first with a wall on its far side
   var box=new ArmorShape{id="BDPP.MeshArmor_3",kind="20 2",verts=MeshGeometry.ParseVerts("-0.5,0,-0.5;0.5,0,-0.5;0.5,0,0.5;-0.5,0,0.5;0.5,1,0.5;-0.5,1,0.5"),faces=MeshGeometry.ParseFaces("0 1 2 3;3 2 4 5",6)};
   var notched=new ArmorShape{id="BDPP.ProcArmorPanel_4",kind="20 2",verts=MeshGeometry.ParseVerts("-1,0,-1;1,0,-1;1,0,1;0,0,0;-1,0,1"),faces=OneFace(5)};
   shapes.Add(box); shapes.Add(notched);
   var want=new List<Vector3>(); foreach(var sh in shapes) foreach(var p in c.GetNodes("PART")) if(p.GetValue("part")==sh.id) foreach(var x in sh.verts) want.Add(P(p)+R(p)*x);
   var res=CraftConvert.Convert(c,shapes,true,false,m=>m!="ModuleBDProcArmorPanel"&&m!="BDAdjustableArmor",1024,32); var by=new Dictionary<string,ConfigNode>(); foreach(var p in c.GetNodes("PART")) by[p.GetValue("part")]=p;
   Check(res.panels==3&&res.meshes==1&&by.Count==5,"mixed: 3 panels into 1, "+by.Count+" parts left");
   var w=by["BDPP.MeshArmor_2"]; int own1=0; foreach(var m in w.GetNodes("MODULE")) if(m.GetValue("name")=="ModuleBDMeshArmor") own1++;
   var mm=Module(w,"ModuleBDMeshArmor"); var vs=MeshGeometry.ParseVerts(mm.GetValue("meshVerts")); var fs=MeshGeometry.ParseFaces(mm.GetValue("meshFaces"),vs.Count);
   Check(own1==1&&mm.GetValue("mergeAngles")=="False"&&mm.GetValue("hitboxCount")=="12"&&mm.GetValue("hitboxMode")=="Exact","mixed: takes the mesh panel's settings, but not a flat hitbox");
   float worst=0; foreach(var x in want){ float b=1e9f; foreach(var g in vs) b=Math.Min(b,(P(w)+R(w)*g-x).magnitude); worst=Math.Max(worst,b); } Check(worst<0.0015f,"mixed: corners stay in place");
   Check(vs.Count<want.Count,"mixed: shared corners are one vertex, "+want.Count+" to "+vs.Count); Check(fs.Count==4,"mixed: every face is there");
   var md=new MeshData(); float area=MeshGeometry.BuildShell(vs,fs,0.02f,1,md,new List<Vector3[]>(),Hitboxes.Exact,false); Check(Math.Abs(area-6)<1e-3,"mixed: area with the notch left out, "+area);
   Check(by["BDPP.MeshArmor_9"].GetValues("sym").Length==0&&by["tank_5"].GetValues("sym").Length==0&&by["tank_6"].GetValues("sym").Length==0,"mixed: only one side was welded, so nothing on it is symmetric any more");
   Check(by["tank_5"].GetValue("srfN").StartsWith("srfAttach,BDPP.MeshArmor_2,"),"mixed: what was on the mesh panel is on the welded one"); }
  // clicking: the nearest triangle, from either side
  { var tv=MeshGeometry.ParseVerts("0,0,0;1,0,0;0,0,1;0,-1,0;1,-1,0;0,-1,1"); var tt=new List<int>{3,4,5,0,1,2}; float d=float.MaxValue; int hit=MeshGeometry.RayHit(tv,tt,new Vector3(.2f,2,.2f),new Vector3(0,-1,0),ref d); Check(hit==1&&Math.Abs(d-2)<1e-5,"click hits the nearest triangle");
   d=float.MaxValue; hit=MeshGeometry.RayHit(tv,tt,new Vector3(.2f,-3,.2f),new Vector3(0,1,0),ref d); Check(hit==0&&Math.Abs(d-2)<1e-5,"and from behind"); d=1; Check(MeshGeometry.RayHit(tv,tt,new Vector3(.2f,2,.2f),new Vector3(0,-1,0),ref d)<0,"not beyond something nearer"); }
  foreach(var a in args){ var lines=File.ReadAllLines(a); foreach(bool join in new[]{true,false}) Whole(Path.GetFileName(a),()=>Load(lines),join); Whole(Path.GetFileName(a),()=>Load(lines),true,true); }
  Console.WriteLine(fails==0?"ALL PASSED":fails+" FAILURES");
 }}
