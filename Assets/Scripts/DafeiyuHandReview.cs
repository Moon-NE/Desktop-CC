#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MintUnityFull {
 public static class DafeiyuHandReview {
  static readonly string[] seats={"B1","M_00","M_08","CrossSeatFront","CrossSeatSide","WSeat","HeelSit","HandsTogether","LegUp","LeanIn","HandBehindHead","ShoulderLook","A3","B5","M_27","RearProne","AngledProne"};
  const string Output="Evidence/大肥鱼_v4/手部动作_4.0.2";
  public static void Run(){
   var args=Environment.GetCommandLineArgs();string stage=args[Array.IndexOf(args,"-handReview")+1];
   var folder=Path.Combine(Output,stage);Directory.CreateDirectory(folder);
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/Dafeiyu/DafeiyuMotions.asset");
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/Dafeiyu/DafeiyuModel.prefab");
   var model=Object.Instantiate(prefab);var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
   var outfit=model.GetComponent<DafeiyuOutfit>();var mesh=new Mesh();var source=skin.sharedMesh;
   var bones=model.GetComponentsInChildren<Transform>().ToDictionary(b=>b.name);
   var camera=new GameObject("Inspection camera").AddComponent<Camera>();
   camera.enabled=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.87f,.91f,.95f);
   var rt=RenderTexture.GetTemporary(640,640,24);camera.targetTexture=rt;camera.aspect=1;
   var image=new Texture2D(640,640,TextureFormat.RGB24,false);
   var frozen=new GameObject("Pose sample");frozen.transform.SetParent(skin.transform,false);
   frozen.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=frozen.AddComponent<MeshRenderer>();
   renderer.sharedMaterials=skin.sharedMaterials;renderer.enabled=false;
   using(var motion=new MotionPlayerV2(model,skin,lib,0,0,false))
   using(var csv=new StreamWriter(Path.Combine(folder,"hands.csv"))){
    csv.WriteLine("outfit,clip,frame,side,wristBend,palmUp,palmToThigh,handSeparation,palmGap,fingerGap,cheekDistance,wristX,wristY,wristZ");
    var styles=new[]{"dress","tights","garters","skirt"};
    foreach(string style in styles){
     bool garter=style=="garters";bool dressed=style=="dress"||style=="skirt";
     outfit.Apply(new Settings{FishStockings=garter,FishSkirtStage=style=="dress"?0:style=="skirt"?1:2});
     var layers=new List<(int[] faces,int cloth)>();
     var weights=source.boneWeights;var boneNames=skin.bones.Select(b=>b.name).ToArray();
     foreach(string slot in new[]{garter?"DS_M_StockingBody":"DS_M_Body",garter?"DS_M_Stocking":"DS_M_Pantyhose","DS_M_Skirt","DS_M_Apron"}){
      if(slot=="DS_M_Skirt"&&!dressed || slot=="DS_M_Apron"&&style!="dress")continue;
      int cloth=slot=="DS_M_Skirt"?1:slot=="DS_M_Apron"?2:0;
      var tris=source.GetTriangles(outfit.IndexOf(slot));
      if(slot.EndsWith("Body")){
       var valid=new List<int>();for(int t=0;t<tris.Length;t+=3){
        string n=boneNames[weights[tris[t]].boneIndex0];
        if(n.Contains("指")||n.Contains("首")||n.Contains("腕")||n.Contains("ひじ")||n.Contains("肩")||n.Contains("上半身")||n.Contains("胸"))continue;
        valid.Add(tris[t]);valid.Add(tris[t+1]);valid.Add(tris[t+2]);
       }tris=valid.ToArray();
      }
      layers.Add((tris,cloth));
     }
     var clips=style=="dress"||style=="tights"?AllMotionPhysicsVerification.Catalog(lib):seats;
     foreach(string name in clips.Distinct()){
      bool detail=seats.Contains(name);
      float duration=MotionLibraryV2.IsCrossSeat(name)?4:name=="WSeat"?3:lib.Find(name).length;
      int pose=FullPet.PoseForClip(name);
      for(int sample=1;sample<=5;sample++){
       motion.SampleForTest(name,duration*sample/6,pose);
       Vector3[] verts=null;
       if(detail){
        skin.BakeMesh(mesh);verts=mesh.vertices;
        var matrix=skin.transform.localToWorldMatrix;
        for(int j=0;j<verts.Length;j++)verts[j]=matrix.MultiplyPoint3x4(verts[j]);
       }
       float Height(Vector3 point){
        float top=float.NegativeInfinity;
        foreach(var layer in layers){
         var tri=layer.faces;
         for(int i=0;i<tri.Length;i+=3){
          Vector3 a=verts[tri[i]],b=verts[tri[i+1]],c=verts[tri[i+2]];
          if(point.x<Mathf.Min(a.x,Mathf.Min(b.x,c.x))||point.x>Mathf.Max(a.x,Mathf.Max(b.x,c.x))||
             point.z<Mathf.Min(a.z,Mathf.Min(b.z,c.z))||point.z>Mathf.Max(a.z,Mathf.Max(b.z,c.z)))continue;
          float x=b.x-a.x,z=b.z-a.z,u=c.x-a.x,v=c.z-a.z,den=x*v-z*u;
          if(Mathf.Abs(den)<1e-9f)continue;
          float s=((point.x-a.x)*v-(point.z-a.z)*u)/den,t=(x*(point.z-a.z)-z*(point.x-a.x))/den;
          if(s>=0 && t>=0 && s+t<=1)top=Mathf.Max(top,a.y+s*(b.y-a.y)+t*(c.y-a.y));
         }
        }
        return float.IsNegativeInfinity(top)?float.NaN:point.y-top;
       }
       Vector3 Palm(string side)=>Vector3.Lerp(bones[side+"手首"].position,bones[side+"中指１"].position,.73f);
       foreach(string side in new[]{"左","右"}){
        Vector3 P(string n)=>bones[side+n].position;
        var wrist=P("手首");var palm=Palm(side);var fore=wrist-P("ひじ");var aim=P("中指１")-wrist;
        var dorsal=Vector3.Cross(aim,P("小指１")-P("人指１")).normalized*(side=="左"?1:-1);
        var thigh=P("ひざ")-P("足");float along=Mathf.Clamp01(Vector3.Dot(palm-P("足"),thigh)/thigh.sqrMagnitude);
        float gap=detail?Height(palm):float.NaN,tipGap=detail?Height(P("中指３")):float.NaN;
        csv.WriteLine(FormattableString.Invariant($"{style},{name},{sample},{side},{Vector3.Angle(fore,aim):F2},{dorsal.y:F4},{Vector3.Distance(palm,P("足")+thigh*along):F4},{Vector3.Distance(palm,Palm(side=="左"?"右":"左")):F4},{gap:F4},{tipGap:F4},{Vector3.Distance(palm,P("目")):F4},{wrist.x:F4},{wrist.y:F4},{wrist.z:F4}"));
       }
       if(detail&&sample==3&&(style=="dress"||style=="tights")){
        renderer.sharedMaterials=skin.sharedMaterials;var block=new MaterialPropertyBlock();
        for(int i=0;i<source.subMeshCount;i++){skin.GetPropertyBlock(block,i);renderer.SetPropertyBlock(block,i);}
        skin.enabled=false;renderer.enabled=true;
        foreach(int angle in new[]{0,68}){
         var rot=Quaternion.AngleAxis(angle,Vector3.up)*motion.CameraRotation;
         var focus=(Palm("左")+Palm("右"))*.5f;var head=bones["頭"].position;
         var center=Vector3.Lerp(focus,head,.26f);
         camera.transform.SetPositionAndRotation(center-rot*Vector3.forward*3,rot);
         camera.orthographicSize=Mathf.Max(.34f,Vector3.Distance(Palm("左"),Palm("右"))*.65f,Vector3.Distance(center,head)+.13f);
         camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,640,640),0,0);image.Apply();
         File.WriteAllBytes(Path.Combine(folder,style+"-"+name+"-"+angle+".jpg"),image.EncodeToJPG(91));
        }
        renderer.enabled=false;skin.enabled=true;
       }
      }
     }
    }
   }
   camera.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(rt);
   Object.DestroyImmediate(image);Object.DestroyImmediate(frozen);Object.DestroyImmediate(mesh);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(model);
   Debug.Log("WHALE_HAND_REVIEW_OK "+stage);
  }
 }
}
#endif
