using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MintUnityFull;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SoftMotionCheck {
    const string Folder="Evidence/v2/soft-motion";
    public static void Run(){
        Directory.CreateDirectory(Folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var report=new StringBuilder();
        foreach(bool keqing in new[]{false,true}) CheckCharacter(keqing,report);
        File.WriteAllText(Folder+"/measurements.txt",report.ToString());
    }
    static void CheckCharacter(bool keqing,StringBuilder report){
        string name=keqing?"Keqing":"Mint";
        string path="Assets/V2/"+(keqing?"Keqing/":"");
        var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+name+"Model.prefab"));
        var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(path+(keqing?"KeqingMotions":"MotionLibrary")+".asset");
        var mesh=new Mesh();
        var camera=new GameObject("Preview").AddComponent<Camera>();
        camera.orthographic=true;camera.transform.rotation=Quaternion.Euler(0,180,0);
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.92f,.96f,1);
        var rt=new RenderTexture(560,480,24);camera.targetTexture=rt;
        var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        using(var motion=new MotionPlayerV2(model,skin,library,0,0,false)){
            motion.Tick(0,true,GrabKind.Body);
            for(int i=0;i<24;i++)motion.Evaluate(i/60f,1/60f,new Vector2(820,620));
            skin.BakeMesh(mesh);
            var moving=mesh.vertices;
            typeof(MintRigV2).GetMethod("RestoreChestPose",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(motion.Rig,null);
            skin.BakeMesh(mesh);
            var neutral=mesh.vertices;
            var weights=skin.sharedMesh.boneWeights;
            var chest=skin.bones.Select(b=>b.name=="左胸上2"||b.name=="右胸上2").ToArray();
            var slots=skin.sharedMaterials;
            var regions=keqing?new[]{"体","体2","肌+"}.Select(n=>Array.FindIndex(slots,m=>m.name.Replace(" (Instance)","")==n)).ToArray():new[]{7,2,8};
            foreach(int sub in regions){
                int[] ids=skin.sharedMesh.GetTriangles(sub).Distinct().Where(i=>{
                    var w=weights[i];
                    return (chest[w.boneIndex0]?w.weight0:0)+(chest[w.boneIndex1]?w.weight1:0)+
                           (chest[w.boneIndex2]?w.weight2:0)+(chest[w.boneIndex3]?w.weight3:0)>.10f;
                }).ToArray();
                if(ids.Length==0)throw new Exception(name+" missing weighted material "+sub);
                float mm=ids.Average(i=>skin.transform.TransformVector(moving[i]-neutral[i]).magnitude)*1000;
                if(mm<2)throw new Exception(name+" chest surface failed to follow "+sub+" "+mm);
                report.AppendLine($"{name} material={sub} vertices={ids.Length} mean motion={mm:F2} mm");
            }
            foreach(string clip in new[]{"A3","C1","C2","B1","B5","M_27"}){
                motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));
                for(int i=0;i<45;i++)motion.Evaluate(i/60f,1/60f,Vector2.zero);
                skin.BakeMesh(mesh);
                var display=new GameObject("Sampled mesh");
                display.transform.SetParent(skin.transform,false);
                display.AddComponent<MeshFilter>().sharedMesh=mesh;
                display.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                skin.enabled=false;
                var points=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                Bounds bounds=new Bounds(points[0],Vector3.zero);
                foreach(var point in points)bounds.Encapsulate(point);
                camera.transform.position=bounds.center+Vector3.forward*4;
                camera.orthographicSize=Mathf.Max(.48f,Mathf.Max(bounds.extents.y,bounds.extents.x/camera.aspect)*1.12f);
                camera.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                File.WriteAllBytes(Folder+"/"+name+"-"+clip+".png",pixels.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(display);
                skin.enabled=true;
            }
        }
        RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(camera.gameObject);
        UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);
        UnityEngine.Object.DestroyImmediate(mesh);UnityEngine.Object.DestroyImmediate(model);
    }
}
