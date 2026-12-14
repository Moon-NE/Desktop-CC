using System;
using System.IO;
using System.Linq;
using System.Text;
using MintUnityFull;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class HandContactCheck {
 public static void Run(){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var folder="Evidence/v2/motion-fixes/contacts/"+(Environment.GetCommandLineArgs().Contains("--baseline")?"before":"after");
  Directory.CreateDirectory(folder);
  foreach(bool keqing in new[]{false,true}){
   var name=keqing?"Keqing":"Mint";
   var root="Assets/V2/"+(keqing?"Keqing/":"");
   var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+name+"Model.prefab"));
   var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+(keqing?"KeqingMotions":"MotionLibrary")+".asset");
   var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
   var mesh=new Mesh();var surface=new GameObject("Display");surface.transform.SetParent(skin.transform,false);
   surface.AddComponent<MeshFilter>().sharedMesh=mesh;var display=surface.AddComponent<MeshRenderer>();
   var cam=new GameObject("Desktop camera").AddComponent<Camera>();cam.orthographic=true;cam.transform.rotation=Quaternion.Euler(0,180,0);
   cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.90f,.91f,.94f);
   var rt=new RenderTexture(760,560,24);cam.targetTexture=rt;
   var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
   var report=new StringBuilder();
   using(var motion=new MotionPlayerV2(model,skin,library,0,0,false)){
    display.sharedMaterials=skin.sharedMaterials;
    var sb=skin.bones;var w=skin.sharedMesh.boneWeights;var names=w.Select(b=>sb[b.boneIndex0].name).ToArray();
    for(int i=0;i<skin.sharedMesh.subMeshCount;i++){
     var ids=skin.sharedMesh.GetTriangles(i).Distinct().Where(n=>names[n].Contains("指")||names[n].EndsWith("手首")).ToArray();
     if(ids.Length>0)report.AppendLine($"mat {i} {skin.sharedMaterials[i].name} {ids.Length} palm={ids.Count(j=>names[j].EndsWith("手首"))}");
    }
    foreach(var clip in new[]{"A1","A2","A3","A4","B1","M_00","M_08","M_27"}){
     motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));double t=0;
     double stop=library.Find(clip).length*.5;
     while(t<stop){float dt=(float)Math.Min(stop-t,1d/30);t+=dt;motion.Evaluate(t,dt,Vector2.zero);}
     skin.BakeMesh(mesh);mesh.RecalculateBounds();var pts=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
     var bounds=new Bounds(pts[0],Vector3.zero);foreach(var v in pts)bounds.Encapsulate(v);
     skin.enabled=false;cam.transform.position=bounds.center+Vector3.forward*4;
     cam.orthographicSize=Mathf.Max(bounds.extents.y,bounds.extents.x/cam.aspect)*1.07f;
     cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
     File.WriteAllBytes(folder+"/"+name+"-"+clip+".png",tex.EncodeToPNG());if(keqing&&(clip=="A3"||clip=="M_00")){
      cam.transform.position=bones[clip=="A3"?"右ひじ":"左中指１"].position+Vector3.forward*4;
      cam.orthographicSize=.145f;cam.Render();RenderTexture.active=rt;
      tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
      File.WriteAllBytes(folder+(clip=="A3"?"/thinking-contact.png":"/seated-fingers.png"),tex.EncodeToPNG());
      if(clip=="A3"){
       var front=cam.transform.rotation;
       var focus=bones["右ひじ"].position;
       cam.transform.position=focus+new Vector3(.73f,.09f,.68f)*4;
       cam.transform.LookAt(focus);cam.Render();RenderTexture.active=rt;
       tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
       File.WriteAllBytes(folder+"/thinking-side.png",tex.EncodeToPNG());
       cam.transform.rotation=front;
      }
     }
     skin.enabled=true;
     foreach(var s in new[]{"左","右"})foreach(string n in new[]{"腕","ひじ","手首","中指１","中指３","足","ひざ","足首","足D","ひざD","足首D"}){
      var v=bones[s+n].position;report.AppendLine($"{clip} {s+n} {v.x:F5} {v.y:F5} {v.z:F5}");
     }
    }
   }
   File.WriteAllText(folder+"/"+name+".txt",report.ToString());RenderTexture.active=null;
   foreach(var o in new Object[]{surface,mesh,cam.gameObject,rt,tex,model})Object.DestroyImmediate(o);
  }
 }
}
