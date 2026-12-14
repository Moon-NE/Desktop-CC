using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V212GazeCheck {
 public static void Run(){
  string folder=Path.GetFullPath("Evidence/v2/v2.1.2");Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");library.EnsureLoaded();
  var gaze=new MouseGaze(model,skin);var motion=new MotionPlayerV2(model,skin,library,3,0,false,gaze);motion.SampleForTest("M_00",1.3f,3);
  var displayed=new GameObject("Evaluated skin");var filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("Portrait camera").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f,1);camera.allowHDR=false;camera.allowMSAA=true;
  var inputCamera=new GameObject("Desktop projection").AddComponent<Camera>();inputCamera.enabled=false;inputCamera.orthographic=true;inputCamera.orthographicSize=1.05f;inputCamera.aspect=1.4f;inputCamera.transform.position=new Vector3(.08f,.2f,4);inputCamera.transform.rotation=Quaternion.Euler(0,180,0);
  const int size=640;var rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGB32){antiAliasing=4};camera.targetTexture=rt;var pixels=new Texture2D(size,size,TextureFormat.RGBA32,false);var mesh=new Mesh();
  var head=model.GetComponentsInChildren<Transform>().First(t=>t.name=="頭");var bounds=new Rect(0,0,700,500);
  Func<Vector2> eyeScreen=()=>{var p=inputCamera.WorldToViewportPoint(gaze.Center);return new Vector2(p.x*bounds.width,(1-p.y)*bounds.height);};
  Action render=()=>{displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;camera.orthographicSize=.29f;camera.transform.position=new Vector3(head.position.x,head.position.y+.09f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,size,size),0,0);pixels.Apply();};
  string[] names={"off","left","right","up","down","return-off"};Vector2[] offsets={Vector2.zero,new Vector2(-700,0),new Vector2(700,0),new Vector2(0,-700),new Vector2(0,700),Vector2.zero};
  var report=new StringBuilder();report.AppendLine("Two eye bones: "+gaze.Available);
  skin.BakeMesh(mesh);var vertices=mesh.vertices;var weights=skin.sharedMesh.boneWeights;
  foreach(string name in new[]{"左目","右目"}){int boneIndex=Array.FindIndex(skin.bones,b=>b.name==name);Vector3 center=Vector3.zero;float total=0;int count=0;for(int i=0;i<vertices.Length;i++){var w=weights[i];float weight=(w.boneIndex0==boneIndex?w.weight0:0)+(w.boneIndex1==boneIndex?w.weight1:0)+(w.boneIndex2==boneIndex?w.weight2:0)+(w.boneIndex3==boneIndex?w.weight3:0);if(weight<.01f)continue;center+=skin.transform.TransformPoint(vertices[i])*weight;total+=weight;count++;}center/=total;report.AppendLine(name+" vertices="+count+" pivot="+skin.bones[boneIndex].position.ToString("F5")+" weightedCenter="+center.ToString("F5")+" offset="+(center-skin.bones[boneIndex].position).ToString("F5"));}
  for(int n=0;n<names.Length;n++){for(int frame=0;frame<90;frame++){motion.SampleForTest("M_00",1.3f,3);gaze.Apply(inputCamera,bounds,eyeScreen()+offsets[n],n>0&&n<5,1f/60,motion.HeadFollowWeight);motion.Rig.RefreshHeadClearance();}render();File.WriteAllBytes(Path.Combine(folder,"gaze-"+names[n]+".png"),pixels.EncodeToPNG());report.AppendLine(names[n]+" head="+gaze.HeadAngles+" eyes="+gaze.Angles+" left="+gaze.LeftDirection+" right="+gaze.RightDirection);}
  File.WriteAllText(Path.Combine(folder,"gaze-directions.txt"),report.ToString());
  string[] poses={"A3","B1","B5","M_00","M_08","M_27"};
  for(int p=0;p<poses.Length;p++){
   for(int frame=0;frame<100;frame++){motion.SampleForTest(poses[p],1.3f,p);gaze.Apply(inputCamera,bounds,eyeScreen()+new Vector2(700,-300),true,1f/60,motion.HeadFollowWeight);motion.Rig.RefreshHeadClearance();}
   render();File.WriteAllBytes(Path.Combine(folder,"head-pose-"+p+".png"),pixels.EncodeToPNG());
   camera.orthographicSize=1.3f;camera.transform.position=new Vector3(.08f,.75f,4);camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,size,size),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,"body-pose-"+p+".png"),pixels.EncodeToPNG());
  }
  motion.SampleForTest("M_00",1.3f,3);
  string ffmpeg=Path.GetFullPath("../_render_tools/python_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe");
  var encoder=new Process{StartInfo=new ProcessStartInfo{FileName=ffmpeg,Arguments="-hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size 640x640 -framerate 60 -i pipe:0 -vf vflip -an -c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \""+Path.Combine(folder,"薄荷_v2.1.2_头部与目光跟随预览.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  encoder.Start();var errors=encoder.StandardError.ReadToEndAsync();
  try{for(int frame=0;frame<10*60;frame++){double now=frame/60.0;motion.Tick(now,false);motion.Evaluate(now,1f/60,Vector2.zero);gaze.Apply(inputCamera,bounds,eyeScreen()+new Vector2(Mathf.Sin((float)now*1.3f)*440,Mathf.Cos((float)now*1.05f)*280),frame<480,1f/60,motion.HeadFollowWeight);motion.Rig.RefreshHeadClearance();render();var data=pixels.GetRawTextureData<byte>();encoder.StandardInput.BaseStream.Write(data.ToArray(),0,data.Length);}}finally{encoder.StandardInput.Close();encoder.WaitForExit();}
  if(encoder.ExitCode!=0)throw new Exception(errors.Result);RenderTexture.active=null;motion.Dispose();UnityEngine.Debug.Log("MINT_GAZE_VISUAL_OK");BuildV2.Build();
 }
}
