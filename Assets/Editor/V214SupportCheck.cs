using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class V214SupportCheck {
 public static void Run(){
  BakeSupportContacts.Run();
  string folder=Path.GetFullPath("Evidence/v2/v2.1.4/after");Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");library.EnsureLoaded();var motion=new MotionPlayerV2(model,skin,library,0,0,false);
  var displayed=new GameObject("Evaluated skin");var filter=displayed.AddComponent<MeshFilter>();displayed.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
  var camera=new GameObject("Support preview").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.94f,.96f,1);camera.allowHDR=false;camera.allowMSAA=true;camera.orthographicSize=.85f;camera.transform.position=new Vector3(.08f,.24f,4);camera.transform.rotation=Quaternion.Euler(0,180,0);
  var bar=GameObject.CreatePrimitive(PrimitiveType.Cube);bar.name="Taskbar top Y=0";bar.transform.position=new Vector3(0,-.06f,-.6f);bar.transform.localScale=new Vector3(5,.12f,.01f);var mat=new Material(Shader.Find("Unlit/Color"));mat.color=new Color(.28f,.4f,.46f);bar.GetComponent<Renderer>().sharedMaterial=mat;
  const int width=960,height=640;var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};camera.targetTexture=rt;var pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);var mesh=new Mesh();var report=new StringBuilder();var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);
  var weights=skin.sharedMesh.boneWeights;var boneNames=skin.bones.Select(t=>t.name).ToArray();var dominant=weights.Select(w=>w.boneIndex0).ToArray();var materials=new int[weights.Length];for(int sub=0;sub<skin.sharedMesh.subMeshCount;sub++)foreach(int vertex in skin.sharedMesh.GetTriangles(sub))materials[vertex]=sub;
  string[] poses={"B1","B5","M_00","M_08","M_27"};
  foreach(string pose in poses)foreach(float phase in new[]{.05f,.3f,.55f,.8f}){
   motion.SampleForTest(pose,library.Find(pose).length*phase,FullPet.PoseForClip(pose));displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;
   camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,pose+"-"+(int)(phase*100)+".png"),pixels.EncodeToPNG());
   var vertices=mesh.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray();report.AppendLine(pose+" phase="+phase);
   foreach(string bone in new[]{"腰","下半身","上半身","上半身2","左足","右足","左ひざ","右ひざ","左ひじ","右ひじ"}){
    var groups=Enumerable.Range(0,vertices.Length).Where(i=>boneNames[dominant[i]]==bone||boneNames[dominant[i]]==bone+"D").GroupBy(i=>materials[i]);
    report.AppendLine(bone+" pivot="+bones[bone].position.ToString("F4")+" "+string.Join("; ",groups.Select(g=>"mat"+g.Key+" n="+g.Count()+" y="+g.Min(i=>vertices[i].y).ToString("F4")+".."+g.Max(i=>vertices[i].y).ToString("F4"))));
   }
  }
  File.WriteAllText(Path.Combine(folder,"support-samples.txt"),report.ToString());
  motion.SampleForTest("B1",.2f,1);
  string ffmpeg=Path.GetFullPath("../_render_tools/python_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe");
  var encoder=new System.Diagnostics.Process{StartInfo=new System.Diagnostics.ProcessStartInfo{FileName=ffmpeg,Arguments="-hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size 960x640 -framerate 60 -i pipe:0 -vf vflip -an -c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \""+Path.Combine(folder,"薄荷_v2.1.4_任务栏支撑与过渡.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  encoder.Start();var errors=encoder.StandardError.ReadToEndAsync();
  try{for(int frame=0;frame<30*60;frame++){
   double now=frame/60.0;if(frame==180)motion.ChangePose(2,now);if(frame==480)motion.ChangePose(3,now);if(frame==780)motion.ChangePose(4,now);if(frame==1080)motion.ChangePose(5,now);if(frame==1440)motion.ChangePose(1,now);
   motion.Tick(now,false);motion.Evaluate(now,1f/60,Vector2.zero);displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);displayed.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);filter.sharedMesh=mesh;
   camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();if(frame==210||frame==510||frame==1200||frame==1530)File.WriteAllBytes(Path.Combine(folder,"transition-"+frame+".png"),pixels.EncodeToPNG());var data=pixels.GetRawTextureData<byte>();encoder.StandardInput.BaseStream.Write(data.ToArray(),0,data.Length);
  }}finally{encoder.StandardInput.Close();encoder.WaitForExit();}
  if(encoder.ExitCode!=0)throw new Exception(errors.Result);RenderTexture.active=null;motion.Dispose();Debug.Log("MINT_SUPPORT_PROBE_OK");
 }
 public static void FinalizeCandidate(){Run();BuildV2.Build();}
}
