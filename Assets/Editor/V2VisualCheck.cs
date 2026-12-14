using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V2VisualCheck {
 public static void Run(){
  string folder=Path.GetFullPath("Evidence/v2/visual");Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");library.EnsureLoaded();
  var motion=new MotionPlayerV2(model,skin,library,0,0,true);
  var displayed=new GameObject("Evaluated skin");displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;
  var filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("QA camera").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f,1);camera.allowHDR=false;camera.allowMSAA=false;camera.orthographicSize=1.05f;
  const int width=1024,height=768;var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);camera.targetTexture=rt;var pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);var mesh=new Mesh();
  Action render=()=>{displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.orthographicSize=1.7f;camera.transform.position=new Vector3(.08f,1,4);camera.transform.rotation=Quaternion.Euler(0,180,0);camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();};
  foreach(var clip in library.clips.Concat(library.mintClips))foreach(float phase in new[]{.08f,.38f,.67f,.91f}){motion.SampleForTest(clip.name,clip.length*phase,FullPet.PoseForClip(clip.name));render();if(ShaderUtil.ShaderHasError(Shader.Find("MintPrototype/SoftToon")))throw new Exception("Garment shader failed compilation");File.WriteAllBytes(Path.Combine(folder,clip.name+"_"+(int)(phase*100)+".png"),pixels.EncodeToPNG());}
  // A fresh instance starts below the support edge for the actual entrance sequence.
  motion.Dispose();UnityEngine.Object.DestroyImmediate(model);UnityEngine.Object.DestroyImmediate(displayed);
  model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));skin=model.GetComponentInChildren<SkinnedMeshRenderer>();motion=new MotionPlayerV2(model,skin,library,0,0,true);
  displayed=new GameObject("Movie skin");displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  string ffmpeg=Path.GetFullPath("../_render_tools/python_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe");
  var encoder=new Process {StartInfo=new ProcessStartInfo{FileName=ffmpeg,Arguments="-hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size 1024x768 -framerate 60 -i pipe:0 -vf vflip -an -c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \""+Path.Combine(folder,"薄荷_v2_进退场与姿势预览.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  encoder.Start();var errors=encoder.StandardError.ReadToEndAsync();
  try{
   for(int frame=0;frame<44*60;frame++){
    double now=frame/60.0;if(frame==5*60)motion.ChangePose(1,now);if(frame==9*60)motion.ChangePose(2,now);if(frame==15*60)motion.ChangePose(3,now);if(frame==21*60)motion.ChangePose(4,now);if(frame==26*60)motion.ChangePose(5,now);if(frame==34*60)motion.ChangePose(0,now);if(frame==41*60)motion.Exit(now);
    motion.Tick(now,false);motion.Evaluate(now,1f/60,Vector2.zero);displayed.SetActive(!motion.ExitFinished);render();var data=pixels.GetRawTextureData<byte>();encoder.StandardInput.BaseStream.Write(data.ToArray(),0,data.Length);
    if(frame%120==0)UnityEngine.Debug.Log("V2_MOVIE_FRAME "+frame);
   }
  }finally{encoder.StandardInput.Close();encoder.WaitForExit();}
  if(encoder.ExitCode!=0)throw new Exception("Video encoder failed: "+errors.Result);
  File.WriteAllText(Path.Combine(folder,"complete.txt"),"29 reference motions + 7 original Mint clips x 4 samples; six poses and 44 seconds at 60 FPS. Inspect images and movie before release.");RenderTexture.active=null;motion.Dispose();UnityEngine.Debug.Log("MINT_V2_VISUAL_COMPLETE");
 }
}
