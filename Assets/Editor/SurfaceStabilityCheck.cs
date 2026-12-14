using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;

public static class SurfaceStabilityCheck {
    public static void Run(){
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var folder = "Evidence/v2/surface-stability/" + (Environment.GetCommandLineArgs().Contains("--baseline") ? "before" : "after");
        Directory.CreateDirectory(folder);
        var report=new StringBuilder();
        var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mint/interactions.fbx").GetComponentInChildren<SkinnedMeshRenderer>();
        report.AppendLine("Original FBX material slots: "+string.Join(", ",source.sharedMaterials.Select(m=>m.name)));
        foreach(bool keqing in new[]{false,true}){
            string path="Assets/V2/"+(keqing?"Keqing/":""), name=keqing?"Keqing":"Mint";
            var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+name+"Model.prefab"));
            var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
            var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(path+(keqing?"KeqingMotions":"MotionLibrary")+".asset");
            using(var motion=new MotionPlayerV2(model,skin,library,0,0,false)){
                if(!keqing) ChestComparison(folder,model,skin,motion);
                var all=model.GetComponentsInChildren<Transform>();
                var hair=all.Where(t=>t.name.Contains("_hair")&&!t.name.Contains("-")||t.name.Contains("辫髮_")||t.name.Contains("侧髪_")).ToArray();
                var cloth=all.Where(t=>t.name.StartsWith("裙_")||t.name.Contains("袖_")).ToArray();
                foreach(int fps in new[]{20,30,60}){
                    foreach(string clip in new[]{"A3","B5","C1","M_27"}){
                        motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));
                        float[] peak=new float[2],settled=new float[2];var groups=new[]{hair,cloth};
                        var prev=groups.Select(g=>g.Select(t=>t.localRotation).ToArray()).ToArray();
                        for(int frame=1;frame<=fps*5;frame++){
                            motion.Evaluate(Math.Min(frame/(double)fps,1.5),1f/fps,Vector2.zero);
                            for(int g=0;g<2;g++)for(int i=0;i<groups[g].Length;i++){
                                var q=groups[g][i].localRotation;float step=Quaternion.Angle(q,prev[g][i]);
                                peak[g]=Math.Max(peak[g],step);if(frame>fps*4)settled[g]=Math.Max(settled[g],step);
                                prev[g][i]=q;
                            }
                        }
                        report.AppendLine($"{name} {fps} {clip} hair/cloth peak={peak[0]:F2}/{peak[1]:F2} held={settled[0]:F2}/{settled[1]:F2}");
                        if(!Environment.GetCommandLineArgs().Contains("--baseline") &&
                            (peak[1]>90f/fps+.05f||settled[1]>.12f||settled[0]>.12f)){
                            throw new InvalidOperationException("Unstable secondary motion: "+name+" "+clip+" at "+fps+" FPS");
                        }
                    }
                    if(keqing){
                        motion.SampleForTest("A3",0,0);
                        var prev=cloth.Select(t=>t.localRotation).ToArray();float peak=0;
                        for(int frame=0;frame<fps*9;frame++){
                            double now=frame/(double)fps;
                            if(frame==3*fps)motion.ChangePose(1,now);
                            if(frame==5*fps)motion.ChangePose(2,now);
                            if(frame==7*fps)motion.ChangePose(0,now);
                            bool drag=now>.5&&now<2;
                            motion.Tick(now,drag,GrabKind.Body);
                            motion.Evaluate(now,1f/fps,drag?new Vector2(700*Mathf.Sin(frame*.15f),350):Vector2.zero);
                            for(int i=0;i<cloth.Length;i++){
                                var q=cloth[i].localRotation;
                                peak=Math.Max(peak,Quaternion.Angle(q,prev[i]));prev[i]=q;
                            }
                        }
                        report.AppendLine($"{name} {fps} pickup/release/posture changes cloth peak={peak:F2}");
                        if(peak>90f/fps+.05f&&!Environment.GetCommandLineArgs().Contains("--baseline"))
                            throw new InvalidOperationException("Cloth jumped during pickup or posture change");
                    }
                }
            }
            UnityEngine.Object.DestroyImmediate(model);
        }
        File.WriteAllText(folder+"/metrics.txt",report.ToString());
    }
    static void ChestComparison(string folder,GameObject model,SkinnedMeshRenderer skin,MotionPlayerV2 motion){
        motion.SampleForTest("B1",.75f,1);
        var chest=model.GetComponentsInChildren<Transform>().Where(t=>t.name=="左胸上2"||t.name=="右胸上2").ToArray();
        var cam=new GameObject("Chest inspection").AddComponent<Camera>();
        cam.orthographic=true;cam.orthographicSize=.235f;cam.transform.rotation=Quaternion.Euler(0,180,0);
        cam.transform.position=(chest[0].position+chest[1].position)*.5f+Vector3.forward*3;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.gray;
        var target=new RenderTexture(600,600,24);cam.targetTexture=target;cam.nearClipPlane=.05f;cam.farClipPlane=6;
        var pixels=new Texture2D(600,600,TextureFormat.RGB24,false);
        var sample=new Mesh();skin.BakeMesh(sample);var surface=new GameObject("Baked pose");surface.transform.SetParent(skin.transform,false);
        surface.AddComponent<MeshFilter>().sharedMesh=sample;var renderer=surface.AddComponent<MeshRenderer>();renderer.sharedMaterials=skin.sharedMaterials;skin.enabled=false;
        foreach(int hidden in new[]{-1,6,8}){
            var mat=hidden<0?null:renderer.sharedMaterials[hidden];float cutoff=mat?mat.GetFloat("_Cutoff"):0;
            if(mat)mat.SetFloat("_Cutoff",2);
            cam.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,600,600),0,0);pixels.Apply();
            File.WriteAllBytes(folder+"/chest-"+hidden+".png",pixels.EncodeToPNG());
            if(mat)mat.SetFloat("_Cutoff",cutoff);
        }
        skin.enabled=true;RenderTexture.active=null;
        foreach(var obj in new UnityEngine.Object[]{surface,sample,cam.gameObject,target,pixels})UnityEngine.Object.DestroyImmediate(obj);
    }
}
