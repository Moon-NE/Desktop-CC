using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V21LookProbe {
 public static void Run(){
  var folder="Evidence/v2/look-v21";Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");lib.EnsureLoaded();
  var bones=model.GetComponentsInChildren<Transform>();var report=new StringBuilder();var head=bones.First(t=>t.name=="頭");foreach(var b in bones.Where(t=>(t.name.Contains("_hair")||t.name.Contains("_ear"))&&!t.name.Contains("-")))report.AppendLine(b.name+" parent="+b.parent.name+" world="+b.position.ToString("F4")+" headDelta="+(b.position-head.position).ToString("F4"));for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)report.AppendLine("MORPH "+i+" "+skin.sharedMesh.GetBlendShapeName(i));File.WriteAllText(folder+"/rig.txt",report.ToString());
  var motion=new MotionPlayerV2(model,skin,lib,3,0,false);motion.SampleForTest("M_00",1.3f,3);
  var baked=new GameObject("Baked");var filter=baked.AddComponent<MeshFilter>();baked.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("Camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=.30f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f);camera.allowHDR=false;camera.allowMSAA=true;camera.transform.position=new Vector3(head.position.x,head.position.y+.085f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);
  var rt=new RenderTexture(640,640,24,RenderTextureFormat.ARGB32){antiAliasing=4};camera.targetTexture=rt;var pixels=new Texture2D(640,640,TextureFormat.RGBA32,false);var mesh=new Mesh();
  Action<string> render=name=>{baked.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);baked.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,640,640),0,0);pixels.Apply();File.WriteAllBytes(folder+"/"+name+".png",pixels.EncodeToPNG());};
  render("00-current");foreach(var mat in skin.sharedMaterials)mat.SetFloat("_Garment",0);render("01-without-shader-clearance");
  var rest=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab").GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t.localRotation);
  foreach(var b in bones.Where(t=>t.name.Contains("_hair")))b.localRotation=rest[b.name];render("02-authored-hair");
  string[] names={"笑い","にこり","困る","上","下","まばたき","じと目"};for(int n=0;n<names.Length;n++){for(int i=0;i<skin.sharedMesh.blendShapeCount;i++){var name=skin.sharedMesh.GetBlendShapeName(i);skin.SetBlendShapeWeight(i,name.EndsWith(names[n])?65:name.EndsWith("口角上げ")?45:0);}render((n+3).ToString("00")+"-morph");}
  RenderTexture.active=null;motion.Dispose();Debug.Log("V21_LOOK_PROBE_DONE");
 }
}
