using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V213InteractionCheck {
 public static void Run(){
  string folder=Path.GetFullPath("Evidence/v2/v2.1.3");Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");library.EnsureLoaded();
  var gaze=new MouseGaze(model,skin);var motion=new MotionPlayerV2(model,skin,library,0,0,false,gaze);
  var displayed=new GameObject("Evaluated skin");var filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("Preview").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f,1);camera.allowHDR=false;camera.allowMSAA=true;camera.orthographicSize=1.4f;camera.transform.position=new Vector3(.08f,1.05f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);
  const int width=768,height=768;var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};camera.targetTexture=rt;var pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);var mesh=new Mesh();
  Action render=()=>{displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();};
  foreach(string name in new[]{"C1","C2","A1","A2","A3","A4","A5","H1"})foreach(float phase in new[]{.1f,.4f,.7f,.9f}){
   motion.SampleForTest(name,library.Find(name).length*phase,0);render();File.WriteAllBytes(Path.Combine(folder,name+"-"+(int)(phase*100)+".png"),pixels.EncodeToPNG());
  }
  motion.SampleForTest("A3",.2f,0);
  string ffmpeg=Path.GetFullPath("../_render_tools/python_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe");
  var encoder=new Process{StartInfo=new ProcessStartInfo{FileName=ffmpeg,Arguments="-hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size 768x768 -framerate 60 -i pipe:0 -vf vflip -an -c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \""+Path.Combine(folder,"薄荷_v2.1.3_双抓取与站姿预览.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  encoder.Start();var errors=encoder.StandardError.ReadToEndAsync();
  try{for(int frame=0;frame<23*60;frame++){
   double now=frame/60.0;bool dragging=frame>=60&&frame<240||frame>=360&&frame<540;var kind=frame<360?GrabKind.Head:GrabKind.Body;
   motion.Tick(now,dragging,kind);if(frame==660||frame==840||frame==1020||frame==1200)motion.ChangeStandingIdle(now);
   motion.Evaluate(now,1f/60,dragging?new Vector2(Mathf.Sin((float)now*4)*550,0):Vector2.zero);
   gaze.Apply(camera,new Rect(0,0,width,height),new Vector2(420+Mathf.Sin((float)now)*150,320),true,1f/60,motion.HeadFollowWeight);motion.Rig.RefreshHeadClearance();
   render();var data=pixels.GetRawTextureData<byte>();encoder.StandardInput.BaseStream.Write(data.ToArray(),0,data.Length);
  }}finally{encoder.StandardInput.Close();encoder.WaitForExit();}
  if(encoder.ExitCode!=0)throw new Exception(errors.Result);RenderTexture.active=null;motion.Dispose();UnityEngine.Debug.Log("MINT_INTERACTION_VISUAL_OK");BuildV2.Build();
 }
}
