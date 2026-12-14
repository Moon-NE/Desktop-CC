using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using MintUnityFull;
public static class BuildV2 {
 const string Folder="Assets/V2";
 static int Depth(Transform t){int d=0;while(t.parent){d++;t=t.parent;}return d;}
 static T Save<T>(T value,string path)where T:UnityEngine.Object{var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old){EditorUtility.CopySerialized(value,old);UnityEngine.Object.DestroyImmediate(value);EditorUtility.SetDirty(old);return old;}AssetDatabase.CreateAsset(value,path);return value;}
 public static void Prepare(){
  Directory.CreateDirectory(Folder+"/Motions");Directory.CreateDirectory("Evidence/v2");AssetDatabase.Refresh();
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var bundle=AssetBundle.LoadFromFile(Path.GetFullPath("Assets/StreamingAssets/mint-motion-v2.bundle"));if(!bundle)throw new Exception("Local motion archive not found");
  var sources=bundle.LoadAllAssets<AnimationClip>().Where(c=>c.humanMotion).OrderBy(c=>c.name).ToArray();
  if(sources.Length!=29)throw new Exception("Expected the previously verified 29 humanoid clips");
  var library=ScriptableObject.CreateInstance<MotionLibraryV2>();library.clips=sources;
  // Preserve the separately baked original Mint poses when regenerating the scene/avatar.
  library.mintClips=new[]{0,8,27,28,29,30,31}.Select(i=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"/MintMotions/M_"+i.ToString("00")+".anim")).Where(c=>c!=null).ToArray();
  library.sourceSha256="C7B03C9F3F408ED043C6C98652494E43DE7F2EFA6535FD31D2328E93B18BBF75";
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mint/interactions.fbx"));model.name="Mint";
  foreach(var animation in model.GetComponentsInChildren<Animation>())UnityEngine.Object.DestroyImmediate(animation);
  foreach(var c in model.GetComponentsInChildren<Camera>())UnityEngine.Object.DestroyImmediate(c.gameObject);
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var transforms=model.GetComponentsInChildren<Transform>(true);var bones=transforms.ToDictionary(t=>t.name,t=>t);
  var rest=new Dictionary<Transform,Matrix4x4>();for(int i=0;i<skin.bones.Length;i++)rest[skin.bones[i]]=skin.transform.localToWorldMatrix*skin.sharedMesh.bindposes[i].inverse;
  foreach(var t in rest.Keys.OrderBy(Depth)){var m=rest[t];t.SetPositionAndRotation(m.GetColumn(3),m.rotation);}
  foreach(string side in new[]{"左","右"}){var shoulder=bones[side+"腕"];var elbow=bones[side+"ひじ"];var wrist=bones[side+"手首"];var direction=(elbow.position-shoulder.position).x<0?Vector3.left:Vector3.right;shoulder.rotation=Quaternion.FromToRotation(elbow.position-shoulder.position,direction)*shoulder.rotation;elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,direction)*elbow.rotation;}
  var human=new List<HumanBone>();Action<string,string> map=(h,b)=>{string canonical=HumanTrait.BoneName.First(n=>n.Replace(" ","")==h);if(!bones.ContainsKey(b))throw new Exception("Missing bone "+b);human.Add(new HumanBone{humanName=canonical,boneName=b,limit=new HumanLimit{useDefaultValues=true}});};
  map("Hips","腰");map("Spine","上半身");map("Chest","上半身2");map("Neck","首");map("Head","頭");
  foreach(string side in new[]{"左","右"}){string s=side=="左"?"Left":"Right";map(s+"Shoulder",side+"肩");map(s+"UpperArm",side+"腕");map(s+"LowerArm",side+"ひじ");map(s+"Hand",side+"手首");map(s+"UpperLeg",side+"足");map(s+"LowerLeg",side+"ひざ");map(s+"Foot",side+"足首");map(s+"Toes",side+"つま先");string[] fingers={"Thumb","Index","Middle","Ring","Little"},jp={"親指","人指","中指","薬指","小指"},joints={"Proximal","Intermediate","Distal"};for(int f=0;f<5;f++)for(int j=0;j<3;j++)map(s+fingers[f]+joints[j],side+jp[f]+"０１２３"[f==0?j:j+1]);}
  var description=new HumanDescription{human=human.ToArray(),skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.02f,legStretch=.02f,feetSpacing=0,hasTranslationDoF=false};
  var avatar=AvatarBuilder.BuildHumanAvatar(model,description);if(!avatar.isValid||!avatar.isHuman)throw new Exception("Mint humanoid Avatar invalid");avatar.name="MintV2Avatar";library.avatar=Save(avatar,Folder+"/MintAvatar.asset");
  var animator=model.AddComponent<Animator>();animator.avatar=library.avatar;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
  var localP=transforms.Select(t=>t.localPosition).ToArray();var localR=transforms.Select(t=>t.localRotation).ToArray();
  var diagnostics=new System.Text.StringBuilder();diagnostics.AppendLine("Mapped human bones: "+human.Count);
  foreach(string key in new[]{"A3","B1","B5"}){
   for(int i=0;i<transforms.Length;i++){transforms[i].localPosition=localP[i];transforms[i].localRotation=localR[i];}
   var graph=PlayableGraph.Create("Support calibration");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var clip=AnimationClipPlayable.Create(graph,library.Find(key));clip.SetApplyFootIK(false);var output=AnimationPlayableOutput.Create(graph,"Calibration",animator);output.SetSourcePlayable(clip);graph.Play();clip.SetTime(.2);graph.Evaluate(0);
   float value=key=="A3"?Mathf.Min(bones["左つま先"].position.y,bones["右つま先"].position.y)-.025f:key=="B1"?bones["腰"].position.y-.085f:Mathf.Min(bones["左ひじ"].position.y,bones["右ひじ"].position.y)-.045f;
   if(key=="A3")library.standingOffset=-value;else if(key=="B1")library.sittingOffset=-value;else library.lyingOffset=-value;
   diagnostics.AppendLine(key+" support="+value+" hips="+bones["腰"].position+" elbows="+bones["左ひじ"].position+"/"+bones["右ひじ"].position);graph.Destroy();
  }
  for(int i=0;i<transforms.Length;i++){transforms[i].localPosition=localP[i];transforms[i].localRotation=localR[i];}
  skin.sharedMaterials=Enumerable.Range(0,skin.sharedMesh.subMeshCount).Select(i=>{var mat=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/MintMat"+i.ToString("00")+".mat"));mat.name="MintV2Mat"+i.ToString("00");mat.SetFloat("_Garment",i<2?1:i==8?2:0);return Save(mat,Folder+"/"+mat.name+".mat");}).ToArray();
  skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;skin.receiveShadows=false;skin.updateWhenOffscreen=true;
  library.name="MintV2Motions";library=Save(library,Folder+"/MotionLibrary.asset");library.clips=sources;AssetDatabase.SaveAssets();PrefabUtility.SaveAsPrefabAsset(model,Folder+"/MintModel.prefab");
  var root=new GameObject("Mint Unity v2");model.transform.SetParent(root.transform,false);
  var camera=new GameObject("Character camera").AddComponent<Camera>();camera.transform.SetParent(root.transform,false);camera.orthographic=true;camera.nearClipPlane=.01f;camera.farClipPlane=30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.allowHDR=false;camera.allowMSAA=false;
  var composite=new GameObject("Desktop composite").AddComponent<Camera>();composite.cullingMask=0;composite.clearFlags=CameraClearFlags.SolidColor;composite.backgroundColor=Color.clear;composite.depth=1;composite.allowHDR=false;composite.allowMSAA=false;composite.tag="MainCamera";
  var pet=root.AddComponent<FullPet>();pet.model=model;pet.skin=skin;pet.modelCamera=camera;pet.motionLibrary=library;pet.avatar=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mint/avatar.png");
  root.AddComponent<DesktopShell>();root.AddComponent<PetMenu>();root.AddComponent<PerformanceLog>();root.AddComponent<CatalogCapture>();root.AddComponent<RuntimeVerification>();
  PlayerSettings.bundleVersion=FullPet.ReleaseVersion;PlayerSettings.companyName="LocalMintUnity";PlayerSettings.productName="Mint Desktop";PlayerSettings.defaultScreenWidth=1024;PlayerSettings.defaultScreenHeight=512;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=false;PlayerSettings.runInBackground=true;PlayerSettings.colorSpace=ColorSpace.Gamma;
  PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{UnityEngine.Rendering.GraphicsDeviceType.Direct3D11});PlayerSettings.useFlipModelSwapchain=false;PlayerSettings.SplashScreen.show=false;QualitySettings.vSyncCount=0;QualitySettings.antiAliasing=0;QualitySettings.shadows=ShadowQuality.Disable;
  EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),Folder+"/MintV2.unity");EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Folder+"/MintV2.unity",true)};AssetDatabase.SaveAssets();
  diagnostics.AppendLine("Clips: "+library.clips.Length);foreach(var c in library.clips)diagnostics.AppendLine(c.name+" "+c.length+" seconds; loop="+c.isLooping);File.WriteAllText("Evidence/v2/import-report.txt",diagnostics.ToString());bundle.Unload(false);Debug.Log("MINT_V2_PREPARE_OK");
 }
 public static void Build(){
  BakeMintLegacyV2.RestoreInteractions();
  BakeSupportContacts.Run();
  BuildKeqing.Prepare();
  BuildLacrimosa.Prepare();
  BuildLacrimosa.PrepareWhale();
  BuildLacrimosa.PrepareColumbina();
  BakeHandContacts.Bake();
  BuildPrepared();
 }
 public static void BuildWhale(){BuildLacrimosa.PrepareWhale();BuildPrepared();}
 public static void BuildPrepared(){
  BuildOriginalMint.Prepare();
  PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.allowFullscreenSwitch=false;
  var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mint/avatar.png");
  if(!icon)throw new Exception("Mint application icon is missing.");
  var target=UnityEditor.Build.NamedBuildTarget.Standalone;var sizes=PlayerSettings.GetIconSizes(target,IconKind.Any);
  if(sizes.Length==0)throw new Exception("No Windows player icon slots available.");
  PlayerSettings.SetIcons(target,sizes.Select(size=>icon).ToArray(),IconKind.Any);
  PlayerSettings.productName="desktop cc v4";
  Debug.Log("MINT_EXE_ICON_SIZES "+string.Join(",",sizes));
  PlayerSettings.stripUnusedMeshComponents=false;
  var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(Folder+"/MotionLibrary.asset");
  if(!library||library.mintClips==null||library.mintClips.Length!=7||library.mintClips.Any(c=>c==null||!c.legacy))throw new Exception("Bake and retain all seven Legacy Mint motion clips before building v2.");
  foreach(string role in new[]{"Mint","Keqing","Lacrimosa"}){
   var motions=role=="Mint"?library:AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(Folder+"/"+role+"/"+role+"Motions.asset");
   motions.seatedClips=new[]{MotionLibraryV2.HeelSitClip,MotionLibraryV2.HandsTogetherClip,MotionLibraryV2.LegUpClip}
    .Select(name=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"/SeatedMotions/"+role+"/"+name+".anim")).ToArray();
   if(motions.seatedClips.Any(c=>!c||!c.legacy||!c.isLooping))throw new Exception("Missing looping seated clip for "+role);
   motions.standingGestures=new[]{MotionLibraryV2.HandBehindHead,MotionLibraryV2.LeanIn,MotionLibraryV2.ShoulderLook}
    .Select(name=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"/StandingGestures/"+role+"/"+name+".anim")).ToArray();
   if(motions.standingGestures.Any(c=>!c||!c.legacy||c.isLooping))throw new Exception("Missing standing gesture for "+role);
   EditorUtility.SetDirty(motions);
  }
  PlayerSettings.bundleVersion=FullPet.ReleaseVersion;AssetDatabase.SaveAssets();Directory.CreateDirectory("BuildV2");
  var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Folder+"/MintV2.unity"},target=BuildTarget.StandaloneWindows64,locationPathName=Path.GetFullPath("BuildV2/desktop cc v4.exe"),options=BuildOptions.None});
  File.WriteAllText("Evidence/v2/build-result.txt",report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nBytes: "+report.summary.totalSize);if(report.summary.result!=BuildResult.Succeeded)throw new Exception("V2 build failed");File.Copy("mint.ico","BuildV2/mint.ico",true);File.Copy("MODEL_LICENSE.txt","BuildV2/MODEL_LICENSE.txt",true);Debug.Log("MINT_V2_BUILD_OK");
  foreach(string license in new[]{"ChatRound-OFL.txt","ChatMaru-OFL.txt","ChatKuaile-OFL.txt"})File.Copy(license,"BuildV2/"+license,true);
  File.Copy("Assets/Columbina/MODEL_LICENSE.txt","BuildV2/COLUMBINA_MODEL_LICENSE.txt",true);
  File.AppendAllText("BuildV2/COLUMBINA_MODEL_LICENSE.txt","\n\n"+File.ReadAllText("Assets/Columbina/Sources.txt"));
  File.Copy("DAFEIYU_MODEL_LICENSE.txt","BuildV2/DAFEIYU_MODEL_LICENSE.txt",true);
  File.Copy("LACRIMOSA_MODEL_LICENSE.txt","BuildV2/LACRIMOSA_MODEL_LICENSE.txt",true);
  File.Copy("CompanionFont-OFL.txt","BuildV2/CompanionFont-OFL.txt",true);File.Copy("KEQING_MODEL_LICENSE.txt","BuildV2/KEQING_MODEL_LICENSE.txt",true);
 }
 public static void FinalizeCandidate(){V2VisualCheck.Run();Build();}
}
