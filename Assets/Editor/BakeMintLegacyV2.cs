using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class BakeMintLegacyV2 {
 internal static AnimationCurve Compact(AnimationCurve source){
  var keys=source.keys;var keep=new bool[keys.Length];keep[0]=keep[keys.Length-1]=true;
  Action<int,int> reduce=null;reduce=(a,b)=>{float error=0;int worst=-1;for(int k=a+1;k<b;k++){float expected=Mathf.Lerp(keys[a].value,keys[b].value,(keys[k].time-keys[a].time)/(keys[b].time-keys[a].time));float difference=Mathf.Abs(keys[k].value-expected);if(difference>error){error=difference;worst=k;}}if(error>.0001f){keep[worst]=true;reduce(a,worst);reduce(worst,b);}};reduce(0,keys.Length-1);
  var compact=keys.Where((k,i)=>keep[i]).ToArray();if(compact.Length==2&&Mathf.Abs(compact[0].value-compact[1].value)<.00001f)compact=new[]{compact[0]};
  for(int k=0;k<compact.Length;k++){compact[k].inTangent=k>0?(compact[k].value-compact[k-1].value)/(compact[k].time-compact[k-1].time):0;compact[k].outTangent=k+1<compact.Length?(compact[k+1].value-compact[k].value)/(compact[k+1].time-compact[k].time):0;}
  return new AnimationCurve(compact);
 }
 public static void Run(){Bake(new[]{0,8,27,28,29,30,31},false);}
 public static void RestoreInteractions(){
  var indexes=Enumerable.Range(1,7).Concat(Enumerable.Range(9,7)).Concat(Enumerable.Range(32,5)).ToArray();
  var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");
  if(library.restoredClips!=null&&library.restoredClips.Length==20&&library.restoredClips.All(c=>c)){
   var tail=library.restoredClips.First(c=>c.name=="M_34");
   if(AnimationUtility.GetCurveBindings(tail).Any(b=>b.path.Contains("_tail")))return;
  }
  Bake(indexes,true);
 }
 static void Bake(int[] indexes,bool restored){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);Directory.CreateDirectory("Assets/V2/MintMotions");
  var manifest=JsonUtility.FromJson<V2LegacyProbe.Manifest>(File.ReadAllText("Assets/Mint/full-manifest.json"));
  var target=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
  var transforms=target.GetComponentsInChildren<Transform>(true);var paths=transforms.Select(t=>AnimationUtility.CalculateTransformPath(t,target.transform)).ToArray();
  var output=new List<AnimationClip>();Quaternion view=Quaternion.Euler(0,38.709f,0);Vector3 support=new Vector3(0,.9155f,0);
  foreach(int index in indexes){
   var item=manifest.clips.First(c=>c.index==index);string sourcePath="Assets/Mint/"+item.group+".fbx";
   var source=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath));var byName=source.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
   var original=AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>().First(c=>c.name==item.name);
   int samples=151;var curves=new AnimationCurve[transforms.Length,7];for(int i=1;i<transforms.Length;i++)for(int j=0;j<7;j++)curves[i,j]=new AnimationCurve();
   var previous=new Quaternion[transforms.Length];
   for(int frame=0;frame<samples;frame++){
    float time=frame/30f;original.SampleAnimation(source,Mathf.Min(time,original.length-.00001f));
    for(int i=1;i<transforms.Length;i++)if(byName.TryGetValue(transforms[i].name,out var bone)){transforms[i].SetPositionAndRotation(view*(bone.position-support),view*bone.rotation);transforms[i].localScale=bone.localScale;}
    for(int i=1;i<transforms.Length;i++){
     var p=transforms[i].localPosition;var q=transforms[i].localRotation;if(frame>0&&Quaternion.Dot(q,previous[i])<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w);previous[i]=q;
     float[] values={p.x,p.y,p.z,q.x,q.y,q.z,q.w};for(int j=0;j<7;j++)curves[i,j].AddKey(time,values[j]);
    }
   }
   var clip=new AnimationClip{name="M_"+index.ToString("00"),frameRate=30,legacy=true};string[] properties={"m_LocalPosition.x","m_LocalPosition.y","m_LocalPosition.z","m_LocalRotation.x","m_LocalRotation.y","m_LocalRotation.z","m_LocalRotation.w"};
   var bindings=new List<EditorCurveBinding>();var compacted=new List<AnimationCurve>();
   for(int i=1;i<transforms.Length;i++){
    string name=transforms[i].name;if(name.Contains("_hair")||(name.Contains("_tail")&&index!=34)||name.Contains("_qun"))continue;
    for(int j=0;j<7;j++){bindings.Add(EditorCurveBinding.FloatCurve(paths[i],typeof(Transform),properties[j]));compacted.Add(Compact(curves[i,j]));}
   }
   AnimationUtility.SetEditorCurves(clip,bindings.ToArray(),compacted.ToArray());
   clip.EnsureQuaternionContinuity();var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=index==0||index==8||index==27;AnimationUtility.SetAnimationClipSettings(clip,settings);
   string path="Assets/V2/MintMotions/"+clip.name+".anim";var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);if(existing){EditorUtility.CopySerialized(clip,existing);UnityEngine.Object.DestroyImmediate(clip);clip=existing;}else AssetDatabase.CreateAsset(clip,path);output.Add(clip);UnityEngine.Object.DestroyImmediate(source);Debug.Log("MINT_LEGACY_BAKED "+clip.name);
  }
  var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");if(restored){
   var front=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/V2/MintMotions/FrontProne.anim");
   if(!front)throw new IOException("Missing authored front prone animation");
   output.Add(front);library.restoredClips=output.ToArray();
  }else library.mintClips=output.ToArray();EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();
  UnityEngine.Object.DestroyImmediate(target);if(!restored)File.WriteAllText("Evidence/v2/mint-legacy-bake.txt","Preserved original idles 0, 8, 27 and authored sit/side-lying transitions 28–31. Canonical support Y=.9155, view yaw=38.709; source files unchanged.");
 }
}
