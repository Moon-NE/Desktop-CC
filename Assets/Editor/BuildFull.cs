using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using MintUnityFull;
public static class BuildFull {
 [Serializable] class ClipInfo {public int index,firstFrame,lastFrame,frames;public string id,name,group;}
 [Serializable] class GroupInfo {public string name,baseGeometrySha256;}
 [Serializable] class MatInfo {public string name,texture;}
 [Serializable] class Manifest {public ClipInfo[] clips;public GroupInfo[] groups;public MatInfo[] materials;}
 [MenuItem("Mint Full/Prepare scene")]
 public static void Prepare(){
  Directory.CreateDirectory("Assets/Generated");Directory.CreateDirectory("Evidence");AssetDatabase.Refresh();
  var info=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Mint/full-manifest.json"));
  if(info.clips.Length!=37||info.groups.Select(g=>g.baseGeometrySha256).Distinct().Count()!=1)throw new Exception("Incomplete or incompatible source geometry.");
  var all=new AnimationClip[37];var cameraPositions=new Vector3[37];var cameraRotations=new Quaternion[37];
  foreach(var group in info.groups){
   string path="Assets/Mint/"+group.name+".fbx";var importer=(ModelImporter)AssetImporter.GetAtPath(path);
   importer.animationType=ModelImporterAnimationType.Legacy;importer.importAnimation=true;importer.importBlendShapes=true;importer.importCameras=true;importer.importLights=false;
   importer.globalScale=1;importer.useFileScale=true;importer.materialImportMode=ModelImporterMaterialImportMode.None;importer.importNormals=ModelImporterNormals.Import;
   importer.animationCompression=ModelImporterAnimationCompression.KeyframeReduction;importer.animationRotationError=.01f;importer.animationPositionError=.01f;importer.animationScaleError=.01f;
   var take=importer.defaultClipAnimations.First();
   importer.clipAnimations=info.clips.Where(c=>c.group==group.name).Select(c=>new ModelImporterClipAnimation{name=c.name,takeName=take.takeName,firstFrame=take.firstFrame+c.firstFrame,lastFrame=take.firstFrame+c.lastFrame,loopTime=false,wrapMode=WrapMode.ClampForever}).ToArray();
   importer.SaveAndReimport();
   var temp=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
   foreach(var c in info.clips.Where(c=>c.group==group.name)){
    var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(x=>x.name==c.name);all[c.index]=clip;
    if(Math.Abs(clip.length-c.frames/30f)>.01f)throw new Exception("Clip duration mismatch: "+c.id+" "+clip.length);
    clip.SampleAnimation(temp,0);var camera=temp.GetComponentInChildren<Camera>(true);cameraPositions[c.index]=camera.transform.localPosition;cameraRotations[c.index]=camera.transform.localRotation;
   }
   UnityEngine.Object.DestroyImmediate(temp);
  }
  var shader=Shader.Find("MintPrototype/SoftToon");if(shader==null)throw new Exception("Toon shader missing");
  var mats=new Material[info.materials.Length];
  for(int i=0;i<mats.Length;i++){
   string texturePath="Assets/Mint/Textures/"+info.materials[i].texture;var ti=(TextureImporter)AssetImporter.GetAtPath(texturePath);
   ti.maxTextureSize=2048;ti.mipmapEnabled=true;ti.alphaIsTransparency=true;ti.textureCompression=TextureImporterCompression.Compressed;ti.SaveAndReimport();
   string materialPath="Assets/Generated/"+info.materials[i].name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
   if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}material.shader=shader;material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);EditorUtility.SetDirty(material);mats[i]=material;
  }
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var root=new GameObject("Mint Unity Desktop");
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mint/interactions.fbx"));model.name="Mint";model.transform.SetParent(root.transform,false);
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();if(skin.sharedMesh.subMeshCount!=mats.Length)throw new Exception("Material layout changed");skin.sharedMaterials=mats;
  skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;skin.receiveShadows=false;skin.updateWhenOffscreen=true;
  var characterCamera=model.GetComponentInChildren<Camera>();characterCamera.orthographic=true;characterCamera.orthographicSize=.875f;characterCamera.nearClipPlane=.01f;characterCamera.farClipPlane=100;characterCamera.allowHDR=false;characterCamera.allowMSAA=false;characterCamera.depth=0;
  var compositor=new GameObject("Desktop composite").AddComponent<Camera>();compositor.cullingMask=0;compositor.clearFlags=CameraClearFlags.SolidColor;compositor.backgroundColor=Color.clear;compositor.depth=1;compositor.allowHDR=false;compositor.allowMSAA=false;compositor.tag="MainCamera";
  all[0].SampleAnimation(model,0);
  var pet=root.AddComponent<FullPet>();pet.model=model;pet.modelCamera=characterCamera;pet.skin=skin;pet.clips=all;pet.cameraPositions=cameraPositions;pet.cameraRotations=cameraRotations;pet.avatar=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mint/avatar.png");
  root.AddComponent<DesktopShell>();root.AddComponent<PetMenu>();root.AddComponent<PerformanceLog>();root.AddComponent<CatalogCapture>();root.AddComponent<RuntimeVerification>();
  PlayerSettings.companyName="LocalMintUnity";PlayerSettings.productName="Mint Unity Desktop";PlayerSettings.defaultScreenWidth=1024;PlayerSettings.defaultScreenHeight=512;
  PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=false;PlayerSettings.runInBackground=true;PlayerSettings.colorSpace=ColorSpace.Gamma;
  PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
  PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{UnityEngine.Rendering.GraphicsDeviceType.Direct3D11});
  PlayerSettings.useFlipModelSwapchain=false;PlayerSettings.SplashScreen.show=false;
  var target=UnityEditor.Build.NamedBuildTarget.Standalone;
  var avatarIcon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mint/avatar.png");
  PlayerSettings.SetIcons(target,PlayerSettings.GetIconSizes(target,IconKind.Any).Select(_=>avatarIcon).ToArray(),IconKind.Any);
  QualitySettings.vSyncCount=0;QualitySettings.antiAliasing=0;QualitySettings.shadows=ShadowQuality.Disable;
  EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),"Assets/Generated/MintFull.unity");
  EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Generated/MintFull.unity",true)};AssetDatabase.SaveAssets();
  File.WriteAllText("Evidence/import-report.txt","Unity "+Application.unityVersion+"\nClips: "+all.Length+"\nBones: "+skin.bones.Length+"\nBlend shapes: "+skin.sharedMesh.blendShapeCount+"\n"+string.Join("\n",info.clips.OrderBy(c=>c.index).Select(c=>c.index+" "+c.id+" "+all[c.index].length+"s")));
 }
 [MenuItem("Mint Full/Build Windows")]
 public static void Build(){
  Prepare();BuildPlayerOnly();
 }
 public static void BuildPlayerOnly(){
  PlayerSettings.bundleVersion="1.2.0";
  Directory.CreateDirectory("Build");
  var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Generated/MintFull.unity"},target=BuildTarget.StandaloneWindows64,locationPathName=Path.GetFullPath("Build/MintUnityDesktop.exe"),options=BuildOptions.None});
  File.WriteAllText("Evidence/build-result.txt",report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nBytes: "+report.summary.totalSize);
  if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed");
  File.Copy("mint.ico","Build/mint.ico",true);File.Copy("MODEL_LICENSE.txt","Build/MODEL_LICENSE.txt",true);
  Debug.Log("MINT_FULL_BUILD_SUCCESS");
 }
}
