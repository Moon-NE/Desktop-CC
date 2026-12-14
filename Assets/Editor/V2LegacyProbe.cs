using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V2LegacyProbe {
 public static void LegacyMode(){var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");foreach(var c in library.mintClips){c.legacy=true;EditorUtility.SetDirty(c);}AssetDatabase.SaveAssets();Run();}
 public static void Run(){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var log=new StringBuilder();
  var info=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Mint/full-manifest.json"));
  foreach(int index in new[]{0,8,27}){
   var item=info.clips.First(c=>c.index==index);string path="Assets/Mint/"+item.group+".fbx";
   var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>c.name==item.name);clip.SampleAnimation(model,.2f);
   log.AppendLine("CLIP "+index+" "+path+" root="+model.transform.position+"/"+model.transform.rotation.eulerAngles+"/"+model.transform.localScale);
   var camera=model.GetComponentInChildren<Camera>(true);log.AppendLine("CAMERA "+camera.transform.position+"/"+camera.transform.rotation.eulerAngles);
   foreach(var t in model.GetComponentsInChildren<Transform>())if(new[]{"Armature","腰","左ひざ","左足首","左つま先","左足首D","左ひざD","左足先EX","左ひじ","Bn_l_breast_001","Bn_l_breast_002"}.Contains(t.name))log.AppendLine(t.name+" parent="+t.parent.name+" p="+t.position.ToString("F4")+" r="+t.rotation.eulerAngles.ToString("F3")+" lp="+t.localPosition.ToString("F4"));
   UnityEngine.Object.DestroyImmediate(model);
  }
  var target=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=target.GetComponentInChildren<SkinnedMeshRenderer>();var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");var motion=new MotionPlayerV2(target,skin,library,0,0,false);
  foreach(string key in new[]{"M_00","M_08","M_27"}){motion.SampleForTest(key,.2f,FullPet.PoseForClip(key));log.AppendLine("BAKED "+key+" mesh="+skin.transform.position+"/"+skin.transform.rotation.eulerAngles);foreach(var t in target.GetComponentsInChildren<Transform>())if(new[]{"MintRig","腰","頭","左ひざ","左足首","左足首D"}.Contains(t.name))log.AppendLine(t.name+" p="+t.position.ToString("F4")+" r="+t.rotation.eulerAngles.ToString("F3"));var mesh=new Mesh();skin.BakeMesh(mesh);log.AppendLine("bounds="+mesh.bounds);UnityEngine.Object.DestroyImmediate(mesh);}
  motion.Dispose();File.WriteAllText("Evidence/v2/legacy-probe.txt",log.ToString());
 }
 [Serializable]public class Item {public int index;public string name,group,id;}
 [Serializable]public class Manifest {public Item[] clips;}
}
