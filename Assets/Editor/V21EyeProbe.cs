using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V21EyeProbe {
 public static void Run(){
  string folder="Evidence/v2/v2.1.0/eyes";Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");lib.EnsureLoaded();var motion=new MotionPlayerV2(model,skin,lib,3,0,false);motion.SampleForTest("M_00",1.3f,3);
  var baked=new GameObject("Baked");var filter=baked.AddComponent<MeshFilter>();baked.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;var head=model.GetComponentsInChildren<Transform>().First(t=>t.name=="頭");
  var camera=new GameObject("Camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=.29f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f);camera.allowHDR=false;camera.allowMSAA=true;camera.transform.position=new Vector3(head.position.x,head.position.y+.09f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);
  var rt=new RenderTexture(640,640,24,RenderTextureFormat.ARGB32){antiAliasing=4};camera.targetTexture=rt;var pixels=new Texture2D(640,640,TextureFormat.RGBA32,false);var mesh=new Mesh();
  string[] variations={"normal","びっくり","哀目","なごみ","上"};for(int n=0;n<variations.Length;n++){
   for(int i=0;i<skin.sharedMesh.blendShapeCount;i++){string name=skin.sharedMesh.GetBlendShapeName(i);skin.SetBlendShapeWeight(i,name.EndsWith("口角上げ")?40:name.EndsWith("にこり")?75:name.EndsWith("ω")?18:name.EndsWith("照れ")?14:name.EndsWith(variations[n])?35:0);}
   baked.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);baked.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,640,640),0,0);pixels.Apply();File.WriteAllBytes(folder+"/"+n+".png",pixels.EncodeToPNG());
  }
  RenderTexture.active=null;motion.Dispose();Debug.Log("EYE_PROBE_DONE");
 }
}
