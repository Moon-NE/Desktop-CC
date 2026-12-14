using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V21VisualCheck {
 public static void Run(){
  string folder=Path.GetFullPath("Evidence/v2/v2.1.0");Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
  var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");library.EnsureLoaded();var motion=new MotionPlayerV2(model,skin,library,3,0,false);
  var displayed=new GameObject("Evaluated skin");var filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("QA camera").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f,1);camera.allowHDR=false;camera.allowMSAA=true;
  const int size=768;var rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGB32){antiAliasing=4};camera.targetTexture=rt;var pixels=new Texture2D(size,size,TextureFormat.RGBA32,false);var mesh=new Mesh();
  var head=model.GetComponentsInChildren<Transform>().First(t=>t.name=="頭");
  Action<bool> render=close=>{displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.orthographicSize=close?.29f:1.65f;camera.transform.position=close?new Vector3(head.position.x,head.position.y+.09f,4):new Vector3(.08f,.80f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,size,size),0,0);pixels.Apply();};
  foreach(var sample in new[]{new{label="smile",time=1.3},new{label="blink",time=2.205},new{label="ear-twitch",time=5.05},new{label="cheeky",time=12.75}}){motion.SampleForTest("M_00",(float)sample.time,3);render(true);File.WriteAllBytes(Path.Combine(folder,sample.label+".png"),pixels.EncodeToPNG());}
  string[] poses={"A3","B1","B5","M_00","M_08","M_27"};for(int i=0;i<poses.Length;i++){motion.SampleForTest(poses[i],1.3f,i);render(false);File.WriteAllBytes(Path.Combine(folder,"pose-"+i+".png"),pixels.EncodeToPNG());}
  motion.SampleForTest("M_00",0,3);
  string ffmpeg=Path.GetFullPath("../_render_tools/python_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe");
  var encoder=new Process{StartInfo=new ProcessStartInfo{FileName=ffmpeg,Arguments="-hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size 768x768 -framerate 60 -i pipe:0 -vf vflip -an -c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \""+Path.Combine(folder,"薄荷_v2.1_表情与动作预览.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  encoder.Start();var errors=encoder.StandardError.ReadToEndAsync();
  try{for(int frame=0;frame<24*60;frame++){double now=frame/60.0;bool dragging=frame>=600&&frame<780;if(frame==480)motion.ChangePose(0,now);if(frame==960)motion.ChangePose(2,now);motion.Tick(now,dragging);motion.Evaluate(now,1f/60,dragging?new Vector2(Mathf.Sin(frame*.075f)*1100,Mathf.Cos(frame*.06f)*650):Vector2.zero);render(frame<480);var data=pixels.GetRawTextureData<byte>();encoder.StandardInput.BaseStream.Write(data.ToArray(),0,data.Length);if(frame%240==0)UnityEngine.Debug.Log("V21_MOVIE "+frame);}}finally{encoder.StandardInput.Close();encoder.WaitForExit();}
  if(encoder.ExitCode!=0)throw new Exception(errors.Result);RenderTexture.active=null;motion.Dispose();File.WriteAllText(Path.Combine(folder,"preview-note.txt"),"24 second offline 60 FPS render for visual review, not a real desktop performance measurement.\n");BuildV2.Build();
 }
}
