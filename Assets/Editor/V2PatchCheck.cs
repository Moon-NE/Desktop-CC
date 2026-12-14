using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V2PatchCheck {
 public static void Run(){
  string folder=Path.GetFullPath("Evidence/v2/patch-20261117");Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
  var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");library.EnsureLoaded();var motion=new MotionPlayerV2(model,skin,library,3,0,false);
  var displayed=new GameObject("Patch evaluated skin");var filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("Patch QA camera").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f,1);camera.allowHDR=false;camera.allowMSAA=false;
  const int size=1024;var rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGB32);camera.targetTexture=rt;var pixels=new Texture2D(size,size,TextureFormat.RGBA32,false);var mesh=new Mesh();
  var head=model.GetComponentsInChildren<Transform>().First(t=>t.name=="頭");
  Action<bool> render=(close)=>{displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.orthographicSize=close?.29f:1.65f;camera.transform.position=close?new Vector3(head.position.x,head.position.y+.09f,4):new Vector3(.08f,.85f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,size,size),0,0);pixels.Apply();};
  foreach(var sample in new[]{new{label="idle-smile",time=1.3},new{label="cheeky",time=12.75}}){motion.SampleForTest("A3",(float)sample.time,0);render(true);File.WriteAllBytes(Path.Combine(folder,sample.label+".png"),pixels.EncodeToPNG());}
  motion.SampleForTest("M_27",.2f,5);motion.Tick(20,true);for(int i=0;i<90;i++)motion.Evaluate(20+i/60.0,1f/60,new Vector2(900,600));render(true);File.WriteAllBytes(Path.Combine(folder,"pickup-face.png"),pixels.EncodeToPNG());render(false);File.WriteAllBytes(Path.Combine(folder,"pickup-whole-body.png"),pixels.EncodeToPNG());
  motion.Tick(22,false);motion.Tick(23,false);motion.SampleForTest("M_00",.2f,3);
  string ffmpeg=Path.GetFullPath("../_render_tools/python_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe");
  var encoder=new Process{StartInfo=new ProcessStartInfo{FileName=ffmpeg,Arguments="-hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size 1024x1024 -framerate 60 -i pipe:0 -vf vflip -an -c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \""+Path.Combine(folder,"薄荷_v2.0.1_提起表情与回弹.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  encoder.Start();var errors=encoder.StandardError.ReadToEndAsync();
  try{for(int frame=0;frame<19*60;frame++){double now=30+frame/60.0;bool dragging=(frame>=120&&frame<420)||(frame>=780&&frame<960);if(frame==600)motion.ChangePose(2,now);motion.Tick(now,dragging);motion.Evaluate(now,1f/60,dragging?new Vector2(Mathf.Sin(frame*.075f)*1100,Mathf.Cos(frame*.06f)*650):Vector2.zero);render(false);var data=pixels.GetRawTextureData<byte>();encoder.StandardInput.BaseStream.Write(data.ToArray(),0,data.Length);if(frame%180==0)UnityEngine.Debug.Log("PATCH_MOVIE "+frame);}}finally{encoder.StandardInput.Close();encoder.WaitForExit();}
  if(encoder.ExitCode!=0)throw new Exception(errors.Result);RenderTexture.active=null;motion.Dispose();File.WriteAllText(Path.Combine(folder,"complete.txt"),"19 second 60 FPS offline preview; smiles, cheeky/pickup expressions, full raised arm and stronger chest rebound.\n");BuildV2.Build();
 }
}
