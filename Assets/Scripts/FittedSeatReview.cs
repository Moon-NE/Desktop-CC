#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MintUnityFull {
 public static class FittedSeatReview {
  const string Folder="Evidence/三种坐姿_3.0.14";
  static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
  static void Draw(string name,Func<int> pick,int[] eligible,List<string> rows){
   int[] counts=new int[15];for(int i=0;i<140000;i++)counts[pick()]++;
   float mean=140000f/eligible.Length;
   for(int i=0;i<15;i++)Check(eligible.Contains(i)?Math.Abs(counts[i]-mean)<7*Math.Sqrt(mean):counts[i]==0,name+" count "+i);
   rows.Add(name+","+string.Join(",",counts));
  }
  public static void Run(){
   Directory.CreateDirectory(Folder);
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var rows=new List<string>();var saved=UnityEngine.Random.state;
   try {
    UnityEngine.Random.InitState(30414);
    var all=Enumerable.Range(1,14).ToArray();
    Draw("Arrival",MotionLibraryV2.DrawRestPose,all,rows);
    foreach(int p in all)Draw("Change from "+p,()=>MotionLibraryV2.DrawNextRestPose(p,true),all.Where(q=>q!=p).ToArray(),rows);
    Draw("Drop",()=>MotionLibraryV2.RandomSittingPose(true),new[]{1,3,4,6,7,8,12,13,14},rows);
    Draw("Drop without special support",()=>MotionLibraryV2.RandomSittingPose(false),new[]{1,3,4},rows);
   }finally{UnityEngine.Random.state=saved;}
   File.WriteAllLines(Folder+"/probability.csv",rows);
   var csv=new List<string>{"role,clip,minBlink,maxBlink,idleLipRange,strokeLipChange,tailSkinSpanCm,tailPeakStepCm"};
   foreach(string role in new[]{"Mint","Keqing","Lacrimosa"})foreach(int id in new[]{12,13,14}){
    var path="Assets/V2/"+(role=="Mint"?"":role+"/");
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path+role+"Model.prefab");var model=Object.Instantiate(prefab);
    var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(path+(role=="Mint"?"MotionLibrary":role+"Motions")+".asset");
    var sk=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.enabled);
    var expected=Object.Instantiate(prefab);
    expected.SetActive(false);
    var referenceBones=expected.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
    var actualBones=model.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
    var mesh=new Mesh();var skinPoints=new List<Vector3>();var weights=sk.sharedMesh.boneWeights;
    string tip=role=="Mint"?"Bn_m_tail_009":"尾-6";int bone=Array.FindIndex(sk.bones,b=>b.name==tip);
    var verts=Enumerable.Range(0,weights.Length).Where(i=>weights[i].boneIndex0==bone&&weights[i].weight0>.2f).ToArray();
    Check(role=="Keqing"||verts.Length>0,role+" missing weighted tail mesh");
    var hip=sk.bones.First(t=>t.name=="下半身");
    int blink=sk.sharedMesh.GetBlendShapeIndex("まばたき"),lip=sk.sharedMesh.GetBlendShapeIndex("口角上げ");
    Check(blink>=0&&lip>=0,role+" missing face shapes");
    string clip=MotionLibraryV2.FittedClip(id);float low=100,high=0,minLip=100,maxLip=0,maxStep=0,maxSpan=0;
    using(var motion=new MotionPlayerV2(model,sk,lib,1,0,false)){
     motion.ChangePose(id,0);var tail=new List<Vector3>();
     Check(lib.Find(clip).isLooping&&FullPet.PoseForClip(clip)==id,"Clip mapping "+clip);
     for(int i=1;i<=300;i++){
      float t=i/30f;motion.Tick(t,false);motion.Evaluate(t,1f/30f,Vector2.zero);if(i<60)continue;
      Check(!motion.Busy&&motion.Pose==id&&motion.ClipName==clip,"Did not settle "+clip);
      low=Mathf.Min(low,sk.GetBlendShapeWeight(blink));high=Mathf.Max(high,sk.GetBlendShapeWeight(blink));
      minLip=Mathf.Min(minLip,sk.GetBlendShapeWeight(lip));maxLip=Mathf.Max(maxLip,sk.GetBlendShapeWeight(lip));
      if(verts.Length>0){
       sk.BakeMesh(mesh);mesh.GetVertices(skinPoints);Vector3 center=Vector3.zero;
       foreach(int j in verts)center+=skinPoints[j];
       var at=hip.InverseTransformPoint(sk.transform.TransformPoint(center/verts.Length))*Mathf.Abs(hip.lossyScale.x);
       if(tail.Count>0)maxStep=Mathf.Max(maxStep,Vector3.Distance(at,tail[tail.Count-1]));
       foreach(var other in tail)maxSpan=Mathf.Max(maxSpan,Vector3.Distance(other,at));
       tail.Add(at);
      }
      if(i%15==0){
       lib.Find(clip).SampleAnimation(expected,motion.SampleTime);
       foreach(var wrist in new[]{"左手首","右手首"}){
        var reference=referenceBones[wrist].position-referenceBones["腰"].position;
        var actual=actualBones[wrist].position-actualBones["腰"].position;
        Check(Vector3.Distance(reference,actual)<.018f,role+"/"+clip+" wrist mismatch "+wrist+": "+Vector3.Distance(reference,actual));
       }
      }
      if(i==137)Capture(sk,motion.CameraRotation,role+"_"+clip);
     }
     float baseline=sk.GetBlendShapeWeight(lip);motion.Stroke(10);
     for(int i=1;i<=24;i++)motion.Evaluate(10+i/30.0,1f/30f,Vector2.zero);
     float delta=sk.GetBlendShapeWeight(lip)-baseline;
     csv.Add(FormattableString.Invariant($"{role},{clip},{low:F1},{high:F1},{maxLip-minLip:F1},{delta:F1},{maxSpan*100:F2},{maxStep*100:F2}"));File.WriteAllLines(Folder+"/runtime.csv",csv);
     Check(high-low>60&&delta>1,"Face response "+role+" "+clip);
     Check(verts.Length==0||maxSpan>.015f&&maxStep<.15f,"Tail span or jump "+role+" "+clip+" "+maxSpan+"/"+maxStep);
     motion.Tick(12,true);motion.Evaluate(12.2,.033f,Vector2.zero);motion.Tick(12.3,false);
     for(int i=1;i<100;i++){double at=12.3+i/30.0;motion.Tick(at,false);motion.Evaluate(at,1f/30f,Vector2.zero);}
     Check(!motion.Busy&&motion.Pose==id&&motion.ClipName==clip,"Drop restore "+clip);
    }
    Object.DestroyImmediate(mesh);Object.DestroyImmediate(expected);Object.DestroyImmediate(model);
   }
   Debug.Log("FITTED_SEATS_PASS");
  }
  internal static void Capture(SkinnedMeshRenderer sk,Quaternion rotation,string name,string folder=Folder){
   var mesh=new Mesh();sk.BakeMesh(mesh);var display=new GameObject("Evaluated mesh");
   display.transform.SetParent(sk.transform,false);display.AddComponent<MeshFilter>().sharedMesh=mesh;
   display.AddComponent<MeshRenderer>().sharedMaterials=sk.sharedMaterials;sk.enabled=false;
   var cam=new GameObject("Review camera").AddComponent<Camera>();
   cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color32(232,237,239,255);cam.allowHDR=false;
   cam.transform.rotation=rotation;var r=cam.transform.right;var u=cam.transform.up;
   var v=mesh.vertices.Select(sk.transform.TransformPoint).ToArray();
   float x0=v.Min(p=>Vector3.Dot(r,p)),x1=v.Max(p=>Vector3.Dot(r,p)),y0=v.Min(p=>Vector3.Dot(u,p)),y1=v.Max(p=>Vector3.Dot(u,p));
   cam.transform.position=r*(x0+x1)*.5f+u*(y0+y1)*.5f-cam.transform.forward*4;cam.orthographicSize=Mathf.Max(x1-x0,y1-y0)*.55f;
   var rt=new RenderTexture(360,360,24){antiAliasing=4};cam.targetTexture=rt;cam.Render();
   RenderTexture.active=rt;var pixels=new Texture2D(360,360,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,360,360),0,0);pixels.Apply();
   File.WriteAllBytes(folder+"/"+name+".jpg",pixels.EncodeToJPG(92));
   RenderTexture.active=null;cam.targetTexture=null;rt.Release();sk.enabled=true;
   Object.DestroyImmediate(rt);Object.DestroyImmediate(pixels);Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(display);Object.DestroyImmediate(mesh);
  }
 }
}
#endif
