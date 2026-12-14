using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;
using Object=UnityEngine.Object;

public static class FullMotionReview {
 const string Folder="Evidence/v2/motion-fixes";
 public static void VerifyRevision(){
  BakeHandContacts.Regress();
  Run();Replay();InspectCrossings();
 }
 const int Samples=12, Size=280;
 struct Edge {public int a,b,slot; public string region;}
 struct Face {public int a,b,c,slot; public string region;}
 static bool Hair(string n)=>n.Contains("_hair")||n.Contains("辫髮_")||n.Contains("侧髪_");
 static string Chain(string n){
  if(Hair(n))return "hair";
  if(n.Contains("袖_"))return "sleeve";
  if(n.Contains("_qun")||n.StartsWith("裙_"))return "skirt";
  if(n.Contains("_tail"))return "tail";
  return "";
 }
 static string Body(string n){
  if(n.Contains("手首")||n.Contains("指"))return "hand";
  if(n.EndsWith("腕")||n.Contains("ひじ"))return "arm";
  if(n.Contains("足")||n.Contains("ひざ"))return "leg";
  if(n=="頭"||n=="首")return "head";
  return "torso";
 }
 static Texture2D Alpha(Material mat){
  var t=RenderTexture.GetTemporary(512,512,0,RenderTextureFormat.ARGB32);
  var prev=RenderTexture.active;Graphics.Blit(mat.mainTexture,t);RenderTexture.active=t;
  var tex=new Texture2D(512,512,TextureFormat.RGBA32,false);tex.ReadPixels(new Rect(0,0,512,512),0,0);tex.Apply();
  RenderTexture.active=prev;RenderTexture.ReleaseTemporary(t);return tex;
 }
 public static void Run(){
  Directory.CreateDirectory(Folder);
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
  try{foreach(bool k in new[]{false,true})Review(k);}finally{Physics.queriesHitBackfaces=old;}
 }
 public static void InspectCrossings(){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  foreach(bool k in new[]{false,true}){
   string name=k?"Keqing":"Mint",root="Assets/V2/"+(k?"Keqing/":"");
   string dest=Folder+"/"+name;var rows=File.ReadAllLines(dest+"/crossings.csv").Skip(1).Select(line=>line.Split(',')).ToArray();
   var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+name+"Model.prefab"));
   var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var mesh=new Mesh();
   var surface=new GameObject("sample");surface.transform.SetParent(skin.transform,false);
   surface.AddComponent<MeshFilter>().sharedMesh=mesh;var display=surface.AddComponent<MeshRenderer>();
   var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+(k?"KeqingMotions":"MotionLibrary")+".asset");
   var cam=new GameObject("contact detail").AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=.14f;
   cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.89f,.91f,.95f);
   var rt=new RenderTexture(360,320,24);cam.targetTexture=rt;
   var pair=new Texture2D(720,320,TextureFormat.RGB24,false);
   using(var motion=new MotionPlayerV2(model,skin,lib,0,0,false)){
    display.sharedMaterials=skin.sharedMaterials;skin.enabled=false;
    foreach(string item in new[]{"B1 hand leg","B6 hand head","B6 skirt leg","B5 hair hand","C1 hair torso","A4 skirt hand","F1 sleeve leg","M_00 skirt hand","A1 hand leg","A2 hair hand","D2 coat hand"}){
     var keys=item.Split(' ');var clip=lib.Find(keys[0]);
     var row=rows.Where(r=>r[0]==keys[0]&&r[3]==keys[1]&&r[4]==keys[2]).OrderByDescending(r=>int.Parse(r[6])).ThenByDescending(r=>int.Parse(r[7])).FirstOrDefault();if(row==null)continue;
     float Parse(string str)=>float.Parse(str,System.Globalization.CultureInfo.InvariantCulture);
     var focus=new Vector3(Parse(row[8]),Parse(row[9]),Parse(row[10]));
     int target=Mathf.RoundToInt(int.Parse(row[1])*Mathf.CeilToInt(clip.length*30)/(Samples-1f));
     motion.SampleForTest(clip.name,0,FullPet.PoseForClip(clip.name));
     for(int i=0;i<=target;i++)motion.Evaluate(Mathf.Min(i/30f,clip.length-.0001f),1f/30,Vector2.zero);
     skin.BakeMesh(mesh);mesh.RecalculateBounds();
     for(int view=0;view<2;view++){
      var dir=Quaternion.Euler(-3,view*65,0)*Vector3.forward;cam.transform.position=focus+dir*4;cam.transform.rotation=Quaternion.LookRotation(-dir);
      cam.Render();RenderTexture.active=rt;pair.ReadPixels(new Rect(0,0,360,320),view*360,0);
     }
     pair.Apply();File.WriteAllBytes(dest+"/"+item.Replace(' ','-')+"-surface.png",pair.EncodeToPNG());
    }
   }
   RenderTexture.active=null;foreach(var o in new Object[]{surface,mesh,cam.gameObject,rt,pair,model})Object.DestroyImmediate(o);
  }
 }
 public static void Replay(){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  foreach(bool k in new[]{false,true}){
   string name=k?"Keqing":"Mint",root="Assets/V2/"+(k?"Keqing/":"");
   string dest=Folder+"/"+name;
   var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+name+"Model.prefab"));
   var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
   var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+(k?"KeqingMotions":"MotionLibrary")+".asset");
   var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
   var mesh=new Mesh();var surface=new GameObject("display");surface.transform.SetParent(skin.transform,false);
   surface.AddComponent<MeshFilter>().sharedMesh=mesh;var display=surface.AddComponent<MeshRenderer>();
   var cam=new GameObject("detail").AddComponent<Camera>();cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.89f,.91f,.95f);
   var rt=new RenderTexture(420,340,24);cam.targetTexture=rt;var strip=new Texture2D(420*3,340,TextureFormat.RGB24,false);
   var weights=skin.sharedMesh.boneWeights;var watched=bones.Values.Where(t=>t.childCount>0&&(Chain(t.name)!=""||new[]{"右ひじ","左ひじ","右手首","左手首","左ひざ","右ひざ"}.Contains(t.name))).ToArray();
   using(var log=new StreamWriter(dest+"/replay.csv"))
   using(var events=new StreamWriter(dest+"/transitions.csv"))
   using(var motion=new MotionPlayerV2(model,skin,lib,0,0,false)){
    display.sharedMaterials=skin.sharedMaterials;skin.enabled=false;
    log.WriteLine("clip,time,bone,localDeg,worldDeg,affectedVertices,maxRelativeMM,rmsRelativeMM");
    var checks=new[]{
     ("M_27",3.700f,k?"右手首":"Bn_l_qunB_001.003","腰",.18f),
     ("B6",7.1333f,k?"右ひじ":"Bn_l_qunA_001.006","腰",.23f),
     ("E2",.6333f,"右手首","腰",.225f),("F2",.6667f,"左ひじ","上半身",.35f),
     ("M_29",3.800f,"右ひじ","上半身",.245f),("B6",2.6f,"頭","上半身",.275f),
     ("B5",.91f,"右手首","上半身",.32f),("C1",1.1f,"腰","上半身",.50f),
     ("A2",6.09f,"右手首","上半身",.32f),("B1",1.5f,"右手首","腰",.28f)};
    foreach(var entry in checks){
     var (clip,at,bone,reference,zoom)=entry;var b=bones[bone];var anchor=bones[reference];
     var family=new HashSet<Transform>(b.GetComponentsInChildren<Transform>());
     var ids=Enumerable.Range(0,weights.Length).Where(i=>family.Contains(skin.bones[weights[i].boneIndex0])).ToArray();
     int center=Mathf.RoundToInt(at*30);
     motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));
     Vector3[] previous=null;Quaternion prevLocal=Quaternion.identity,prevWorld=Quaternion.identity;
     for(int i=0;i<=center+1;i++){
      float t=i/30f;motion.Evaluate(t,1f/30,Vector2.zero);if(i<center-1)continue;
      skin.BakeMesh(mesh);mesh.RecalculateBounds();
      var points=mesh.vertices;
      var positions=ids.Select(id=>anchor.InverseTransformPoint(skin.transform.TransformPoint(points[id]))).ToArray();
      if(previous!=null){
       double sum=0;float max=0;for(int j=0;j<positions.Length;j++){float dist=(positions[j]-previous[j]).magnitude;max=Mathf.Max(dist,max);sum+=dist*dist;}
       log.WriteLine($"{clip},{t:F4},{bone},{Quaternion.Angle(prevLocal,b.localRotation):F2},{Quaternion.Angle(prevWorld,b.rotation):F2},{ids.Length},{max*1000:F2},{Math.Sqrt(sum/Math.Max(1,ids.Length))*1000:F2}");
      }else{
       var centerPoint=b.position;
       if(clip=="B5")centerPoint=(bones["頭"].position+bones["右手首"].position)*.5f;
       cam.transform.position=centerPoint+Vector3.forward*4;cam.transform.rotation=Quaternion.Euler(0,180,0);cam.orthographicSize=zoom;
      }
      previous=positions;prevLocal=b.localRotation;prevWorld=b.rotation;
      cam.Render();RenderTexture.active=rt;strip.ReadPixels(new Rect(0,0,420,340),(i-center+1)*420,0);
     }
     strip.Apply();File.WriteAllBytes(dest+"/"+clip+"-"+center+"-detail.png",strip.EncodeToPNG());
    }
    events.WriteLine("route,time,destination,displayedClip,bone,stepDeg,hairStep,clothStep");
    foreach(var route in new[]{"switches","seams"}){
     var tasks=route=="seams"?lib.clips.Concat(lib.mintClips).Where(c=>c.isLooping||new[]{"M_27","M_00","M_08"}.Contains(c.name)).ToArray():new[]{lib.Find("A3")};
     foreach(var c in tasks){
      motion.SampleForTest(c.name,0,FullPet.PoseForClip(c.name));var previous=watched.Select(t=>t.localRotation).ToArray();
      var poses=new[]{1,2,4,5,3,5,4,0};
      int count=route=="switches"?1650:Mathf.CeilToInt(c.length*30)+3;
      for(int i=1;i<=count;i++){
       double t=i/30d;
       if(route=="switches"){
        if(i%155==15&&i/155<poses.Length)motion.ChangePose(poses[i/155],t);
        bool hand=i>=1320&&i<1370,head=i>=1460&&i<1510;
        motion.Tick(t,hand||head,head?GrabKind.Head:GrabKind.Body);
        motion.Evaluate(t,1f/30,hand||head?new Vector2(Mathf.Sin(i*.19f)*560,230):Vector2.zero);
       }else motion.Evaluate(t,1f/30,Vector2.zero);
       float peak=0,hair=0,cloth=0;string joint="";
       for(int j=0;j<watched.Length;j++){
        var bone=watched[j];float d=Quaternion.Angle(previous[j],bone.localRotation);previous[j]=bone.localRotation;
        if(d>peak){peak=d;joint=bone.name;}
        if(Chain(bone.name)=="hair")hair=Mathf.Max(hair,d);
        if(Chain(bone.name)=="skirt"||Chain(bone.name)=="sleeve")cloth=Mathf.Max(cloth,d);
       }
       if(route=="switches"||Math.Abs(t-c.length)<.085f)
        events.WriteLine($"{route},{t:F4},{motion.DesiredPose},{motion.ClipName},{joint},{peak:F2},{hair:F2},{cloth:F2}");
      }
     }
    }
   }
   RenderTexture.active=null;foreach(var o in new Object[]{surface,mesh,cam.gameObject,rt,strip,model})Object.DestroyImmediate(o);
  }
 }
 static void Review(bool k){
  bool dense=Environment.GetCommandLineArgs().Contains("--dense");
  int countSamples=dense?65:Samples;
  string name=k?"Keqing":"Mint",root="Assets/V2/"+(k?"Keqing/":"");
  string dest=Folder+"/"+name+(dense?"/dense":"");Directory.CreateDirectory(dest);
  var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+name+"Model.prefab"));
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
  var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+(k?"KeqingMotions":"MotionLibrary")+".asset");
  var src=skin.sharedMesh;var owner=src.boneWeights.Select(w=>skin.bones[w.boneIndex0].name).ToArray();
  var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
  var uv=src.uv;
  var exterior=new List<Face>();var faces=new List<Face>();var edges=new List<Edge>();var edgeKeys=new HashSet<(int,int,int)>();
  var mats=skin.sharedMaterials;
  var alpha=mats.Select(Alpha).ToArray();
  
  var slots=Enumerable.Range(0,mats.Length).Select(i=>src.GetTriangles(i).Distinct().ToArray()).ToArray();
  for(int slot=0;slot<mats.Length;slot++){
   if(mats[slot].GetFloat("_Cutoff")>1)continue;
   string mat=mats[slot].name;
   bool skinSlot=k?new[]{"新規","腿","肌+","颜","体","体2","首"}.Contains(mat):slot==7||slot==3;
   var ii=src.GetTriangles(slot);
   for(int j=0;j<ii.Length;j+=3){
    int a=ii[j],b=ii[j+1],c=ii[j+2];
    string region=Body(owner[a]);
    exterior.Add(new Face{a=a,b=b,c=c,slot=slot,region=region});
    if(skinSlot&&Chain(owner[a])==""&&Chain(owner[b])==""&&Chain(owner[c])=="")
     faces.Add(new Face{a=a,b=b,c=c,slot=slot,region=region});
    for(int e=0;e<3;e++){
     int x=ii[j+e],y=ii[j+(e+1)%3];
     if(!edgeKeys.Add((Math.Min(x,y),Math.Max(x,y),slot)))continue;
     string chain=Chain(owner[x]);
     if(chain!=Chain(owner[y]))continue;
     if(chain==""&&skinSlot&&region=="hand"&&Body(owner[x])=="hand"&&Body(owner[y])=="hand")chain="hand";
     if(!k&&slot==8&&chain=="")chain="coat";
     if(chain=="")continue;
     edges.Add(new Edge{a=x,b=y,slot=slot,region=chain});
    }
   }
  }
  if(edges.Count==0||faces.Count==0)throw new Exception("Missing mesh probes");
  var outerObject=new GameObject("Visible surface");var outer=outerObject.AddComponent<MeshCollider>();
  var outerMesh=new Mesh();var outerIndices=exterior.SelectMany(f=>new[]{f.a,f.b,f.c}).ToArray();
  bool Visible(Vector3 point,Vector3 direction){
   // A small depth tolerance admits intersections at the displayed surface.
   var origin=point+direction*3;float distance=2.997f;
   for(int layer=0;layer<32;layer++){
    if(!outer.Raycast(new Ray(origin,-direction),out var cover,distance))return true;
    var face=exterior[cover.triangleIndex];var bary=cover.barycentricCoordinate;
    var texcoord=uv[face.a]*bary.x+uv[face.b]*bary.y+uv[face.c]*bary.z;
    if(alpha[face.slot].GetPixelBilinear(texcoord.x,texcoord.y).a>=mats[face.slot].GetFloat("_Cutoff"))return false;
    float travel=cover.distance+.00015f;origin-=direction*travel;distance-=travel;if(distance<=0)return true;
   }
   return false;
  }
  var faceGroups=faces.GroupBy(f=>f.region).Select(g=>{
   var arr=g.ToArray();var obj=new GameObject(g.Key);var collider=obj.AddComponent<MeshCollider>();var mesh=new Mesh();
   return (region:g.Key,arr,obj,collider,mesh,indices:arr.SelectMany(f=>new[]{f.a,f.b,f.c}).ToArray());
  }).ToArray();
  var cam=new GameObject("review camera").AddComponent<Camera>();cam.orthographic=true;cam.backgroundColor=new Color(.89f,.91f,.95f);
  cam.clearFlags=CameraClearFlags.SolidColor;var rt=new RenderTexture(Size,Size,24);cam.targetTexture=rt;
  var sheet=new Texture2D(Size*6,Size*4,TextureFormat.RGB24,false);
  var sample=new Mesh();var display=new GameObject("posed mesh");display.transform.SetParent(skin.transform,false);
  display.AddComponent<MeshFilter>().sharedMesh=sample;var renderer=display.AddComponent<MeshRenderer>();
  var watched=bones.Values.Where(t=>Chain(t.name)!=""||new[]{"左ひじ","右ひじ","左ひざ","右ひざ","左手首","右手首"}.Contains(t.name)).Where(t=>t.childCount>0).ToArray();
  using(var crossings=new StreamWriter(dest+"/crossings.csv"))
  using(var joints=new StreamWriter(dest+"/motion.csv"))
  using(var motion=new MotionPlayerV2(model,skin,lib,0,0,false)){
   renderer.sharedMaterials=skin.sharedMaterials;skin.enabled=false;
   var mode=skin.sharedMaterials.Select(m=>(int)m.GetFloat("_Garment")).ToArray();
   crossings.WriteLine("clip,sample,phase,source,target,edges,frontExposed,sideExposed,x,y,z");
   joints.WriteLine("clip,time,bone,stepDeg,leftElbow,rightElbow,leftKnee,rightKnee,hairStep,clothStep,tailStep");
   foreach(var clip in lib.clips.Concat(lib.mintClips)){
    if(dense&&!new[]{"B1","B5","B6","A4"}.Contains(clip.name))continue;
    motion.SampleForTest(clip.name,0,FullPet.PoseForClip(clip.name));
    var prev=watched.Select(t=>t.localRotation).ToArray();
    int frameCount=Mathf.CeilToInt(clip.length*30);
    int capture=0;
    for(int frame=0;frame<=frameCount;frame++){
     float time=Mathf.Min(frame/30f,clip.length-.0001f);
     motion.Evaluate(time,1f/30,Vector2.zero);
     float max=0,hair=0,cloth=0,tail=0;string fastest="";
     for(int j=0;j<watched.Length;j++){
      var t=watched[j];float angle=Quaternion.Angle(prev[j],t.localRotation);prev[j]=t.localRotation;
      string chain=Chain(t.name);
      if(chain=="hair")hair=Mathf.Max(hair,angle);
      if(chain=="skirt"||chain=="sleeve")cloth=Mathf.Max(cloth,angle);
      if(chain=="tail")tail=Mathf.Max(tail,angle);
      if(angle>max){max=angle;fastest=t.name;}
     }
     float Bend(string a,string b,string c)=>Vector3.Angle(bones[b].position-bones[a].position,bones[c].position-bones[b].position);
     joints.WriteLine($"{clip.name},{time:F4},{fastest},{max:F2},{Bend("左腕","左ひじ","左手首"):F2},{Bend("右腕","右ひじ","右手首"):F2},{Bend("左足","左ひざ","左足首"):F2},{Bend("右足","右ひざ","右足首"):F2},{hair:F2},{cloth:F2},{tail:F2}");
     if(capture>=countSamples||frame<Mathf.RoundToInt(capture*(frameCount/(countSamples-1f))))continue;
     skin.BakeMesh(sample);sample.RecalculateBounds();
     var raw=sample.vertices.Select(skin.transform.TransformPoint).ToArray();var pts=(Vector3[])raw.Clone();
     foreach(int m in mode.Distinct().Where(m=>m!=0)){
      var fitted=KeqingClothCheck.GarmentVertices(sample,raw,skin.transform,motion.Rig,m);
      for(int s=0;s<mode.Length;s++)if(mode[s]==m)foreach(int i in slots[s])pts[i]=fitted[i];
     }
     if(!dense){
     var bounds=new Bounds(pts[0],Vector3.zero);foreach(var p in pts)bounds.Encapsulate(p);
     for(int view=0;view<2;view++){
      var dir=Quaternion.Euler(-3,view==0?0:65,0)*Vector3.forward;
      cam.transform.position=bounds.center+dir*5;cam.transform.rotation=Quaternion.LookRotation(-dir);
      cam.orthographicSize=pts.Max(p=>{var v=cam.transform.InverseTransformVector(p-bounds.center);return Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y));})*1.055f;
      cam.Render();RenderTexture.active=rt;sheet.ReadPixels(new Rect(0,0,Size,Size),(capture%6)*Size,(3-view*2-capture/6)*Size);
     }
     }
     outer.sharedMesh=null;outerMesh.Clear();outerMesh.vertices=pts;outerMesh.triangles=outerIndices;outer.sharedMesh=outerMesh;
     foreach(var body in faceGroups){
      bool relevant=!dense||clip.name=="B1"&&body.region=="leg"||clip.name=="B5"&&body.region=="hand"||clip.name=="B6"&&(body.region=="head"||body.region=="leg")||clip.name=="A4"&&body.region=="hand";
      if(!relevant)continue;
      body.collider.sharedMesh=null;body.mesh.Clear();body.mesh.vertices=pts;body.mesh.triangles=body.indices;body.mesh.uv=uv;body.collider.sharedMesh=body.mesh;
      var counts=new Dictionary<string,(int n,int front,int side,Vector3 point)>();
      foreach(var e in edges){
       if(dense&&!(clip.name=="B1"&&e.region=="hand"||clip.name=="B5"&&e.region=="hair"||clip.name=="A4"&&e.region=="skirt"||clip.name=="B6"&&(body.region=="head"?e.region=="hand":e.region=="coat"||e.region=="skirt")))continue;
       if(e.region=="hand"&&(body.region=="hand"||body.region=="arm"))continue;
       if(e.region=="coat"&&(body.region=="torso"||body.region=="arm"))continue;
       var start=pts[e.a];var delta=pts[e.b]-start;float length=delta.magnitude;
       if(length<.0005f||!body.collider.Raycast(new Ray(start,delta/length),out var hit,length))continue;
       Vector2 sourceUV=Vector2.Lerp(uv[e.a],uv[e.b],hit.distance/length);
       var f=body.arr[hit.triangleIndex];
       if(e.a==f.a||e.a==f.b||e.a==f.c||e.b==f.a||e.b==f.b||e.b==f.c)continue;
       if(e.region=="hand"&&(Body(owner[f.a])=="hand"||Body(owner[f.b])=="hand"||Body(owner[f.c])=="hand"))continue;
       if(hit.distance<.00012f||length-hit.distance<.00012f)continue;
       Vector2 targetUV=uv[f.a]*hit.barycentricCoordinate.x+uv[f.b]*hit.barycentricCoordinate.y+uv[f.c]*hit.barycentricCoordinate.z;
       if(alpha[e.slot].GetPixelBilinear(sourceUV.x,sourceUV.y).a<.38f||alpha[f.slot].GetPixelBilinear(targetUV.x,targetUV.y).a<.38f)continue;
       counts.TryGetValue(e.region,out var count);bool front=Visible(hit.point,Quaternion.Euler(-3,0,0)*Vector3.forward);
       bool side=Visible(hit.point,Quaternion.Euler(-3,65,0)*Vector3.forward);
       counts[e.region]=(count.n+1,count.front+(front?1:0),count.side+(side?1:0),count.n==0||front&&count.front==0?hit.point:count.point);
      }
      foreach(var pair in counts){
       var v=pair.Value;crossings.WriteLine($"{clip.name},{capture},{time/clip.length:F4},{pair.Key},{body.region},{v.n},{v.front},{v.side},{v.point.x:F4},{v.point.y:F4},{v.point.z:F4}");
      }
     }
     capture++;
    }
    if(!dense){sheet.Apply();File.WriteAllBytes(dest+"/"+clip.name+".jpg",sheet.EncodeToJPG(87));}
    joints.Flush();crossings.Flush();
   }
  }
  RenderTexture.active=null;
  Object.DestroyImmediate(outerObject);Object.DestroyImmediate(outerMesh);
  foreach(var g in faceGroups){Object.DestroyImmediate(g.obj);Object.DestroyImmediate(g.mesh);}
  foreach(var t in alpha)Object.DestroyImmediate(t);
  foreach(var o in new Object[]{display,sample,cam.gameObject,rt,sheet,model})Object.DestroyImmediate(o);
 }
}
