// Isolated editor preview for checking local reference motion retargeting on Mint.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ReferenceRetargetPreview
{
    const string Output = "Evidence/motion-v1.3/asset-inspection/retarget-preview";
    static Dictionary<string, Transform> bones;
    static List<HumanBone> human;
    static void Map(string humanName, string boneName)
    {
        if (!bones.ContainsKey(boneName)) throw new Exception("Missing bone: "+boneName);
        human.Add(new HumanBone {humanName=humanName, boneName=boneName, limit=new HumanLimit {useDefaultValues=true}});
    }
    static int Depth(Transform t) { int d=0; while(t.parent) { d++;t=t.parent; } return d; }
    public static void Run()
    {
        Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var bundle = AssetBundle.LoadFromFile(Path.GetFullPath("Evidence/motion-v1.3/asset-inspection/aierutan.unity3d"));
        if (!bundle) throw new Exception("Reference bundle unavailable");
        var roots = bundle.LoadAllAssets<GameObject>();
        var clips = roots.SelectMany(g=>g.GetComponentsInChildren<Animator>(true)).Where(a=>a.runtimeAnimatorController)
            .SelectMany(a=>a.runtimeAnimatorController.animationClips).Distinct().Where(c=>c.humanMotion).ToArray();
        var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mint/interactions.fbx"));
        var transforms = model.GetComponentsInChildren<Transform>(true);
        bones = transforms.ToDictionary(t=>t.name,t=>t);
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var bind = skin.sharedMesh.bindposes;
        var rest = new Dictionary<Transform, Matrix4x4>();
        for(int i=0;i<skin.bones.Length;i++) rest[skin.bones[i]]=skin.transform.localToWorldMatrix * bind[i].inverse;
        foreach(var t in rest.Keys.OrderBy(Depth))
        {
            var m=rest[t];t.SetPositionAndRotation(m.GetColumn(3),m.rotation);
        }
        // Canonical T pose from the mesh's bind pose. Twist helpers remain in the hierarchy.
        foreach(string side in new[]{"左","右"})
        {
            var shoulder=bones[side+"腕"];var elbow=bones[side+"ひじ"];var wrist=bones[side+"手首"];
            var direction=(elbow.position-shoulder.position).x<0 ? Vector3.left : Vector3.right;
            shoulder.rotation=Quaternion.FromToRotation(elbow.position-shoulder.position,direction)*shoulder.rotation;
            elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,direction)*elbow.rotation;
        }
        var duplicateOffsets=new Dictionary<string,Quaternion>();
        foreach(string side in new[]{"左","右"}) foreach(string part in new[]{"足","ひざ","足首"})
        {
            string key=side+part;duplicateOffsets[key]=Quaternion.Inverse(bones[key].rotation)*bones[key+"D"].rotation;
        }
        human=new List<HumanBone>();
        Map("Hips","腰");Map("Spine","上半身");Map("Chest","上半身2");Map("Neck","首");Map("Head","頭");
        foreach(string side in new[]{"左","右"})
        {
            string s=side=="左"?"Left":"Right";
            Map(s+"Shoulder",side+"肩");Map(s+"UpperArm",side+"腕");Map(s+"LowerArm",side+"ひじ");Map(s+"Hand",side+"手首");
            Map(s+"UpperLeg",side+"足");Map(s+"LowerLeg",side+"ひざ");Map(s+"Foot",side+"足首");Map(s+"Toes",side+"つま先");
            string[] fingers={"Thumb","Index","Middle","Ring","Little"}, jp={"親指","人指","中指","薬指","小指"};
            string[] joints={"Proximal","Intermediate","Distal"};
            for(int f=0;f<5;f++) for(int j=0;j<3;j++) Map(s+fingers[f]+joints[j],side+jp[f]+"０１２３"[f==0?j:j+1]);
        }
        var desc=new HumanDescription {
            human=human.ToArray(), skeleton=transforms.Select(t=>new SkeletonBone {name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),
            upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f,feetSpacing=0,hasTranslationDoF=false
        };
        var avatar=AvatarBuilder.BuildHumanAvatar(model,desc);
        if (!avatar.isValid || !avatar.isHuman) throw new Exception("Mint humanoid avatar validation failed");
        var legacy=model.GetComponent<Animation>();if(legacy) UnityEngine.Object.DestroyImmediate(legacy);
        var animator=model.AddComponent<Animator>();animator.avatar=avatar;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        skin.sharedMaterials=Enumerable.Range(0,skin.sharedMesh.subMeshCount).Select(i=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/MintMat"+i.ToString("00")+".mat")).ToArray();
        skin.updateWhenOffscreen=true;
        // Render the evaluated mesh explicitly: editor batch renders can reuse a stale GPU skinning buffer.
        var previewObject=new GameObject("EvaluatedMesh");previewObject.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);previewObject.transform.localScale=skin.transform.lossyScale;
        var previewMesh=previewObject.AddComponent<MeshFilter>();previewObject.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
        foreach(var c in model.GetComponentsInChildren<Camera>()) c.enabled=false;
        var camera=new GameObject("PreviewCamera").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.9f,.93f,.95f,1);camera.allowHDR=false;camera.allowMSAA=false;
        var rt=new RenderTexture(768,768,24,RenderTextureFormat.ARGB32);camera.targetTexture=rt;
        var pixels=new Texture2D(768,768,TextureFormat.RGB24,false);
        var log=new System.Text.StringBuilder();
        log.AppendLine("Humanoid avatar: valid; mapped bones: "+human.Count+"; source body clips: "+clips.Length);
        foreach(string name in new[]{"A3","B5","C1","C2","F1","F2"})
        {
            var clip=clips.Single(c=>c.name==name);
            var graph=PlayableGraph.Create("RetargetPreview");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var playable=AnimationClipPlayable.Create(graph,clip);playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);
            var output=AnimationPlayableOutput.Create(graph,"Body",animator);output.SetSourcePlayable(playable);graph.Play();
            for(int sample=0;sample<4;sample++)
            {
                float time=clip.length*(sample+.1f)/4f;
                playable.SetTime(time);graph.Evaluate(0);
                foreach(string side in new[]{"左","右"}) foreach(string part in new[]{"足","ひざ","足首"})
                    bones[side+part+"D"].SetPositionAndRotation(bones[side+part].position,bones[side+part].rotation*duplicateOffsets[side+part]);
                var mesh=new Mesh();skin.BakeMesh(mesh);var b=mesh.bounds;
                previewMesh.sharedMesh=mesh;
                var center=skin.transform.TransformPoint(b.center);
                float extent=Mathf.Max(b.size.x,b.size.y,b.size.z)*.5f;
                camera.orthographicSize=Mathf.Max(.45f,extent*1.18f);
                camera.transform.position=center+new Vector3(.7f,.2f,3.7f);camera.transform.LookAt(center);
                camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,768,768),0,0);pixels.Apply();
                File.WriteAllBytes(Output+"/"+name+"_"+sample+".png",pixels.EncodeToPNG());
                log.AppendLine(name+" time="+time.ToString("F3")+" bounds="+b+" leftFoot="+bones["左足首"].position+" rightFoot="+bones["右足首"].position);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            graph.Destroy();
        }
        File.WriteAllText(Output+"/retarget-result.txt",log.ToString());
        RenderTexture.active=null;camera.targetTexture=null;rt.Release();
        UnityEngine.Object.DestroyImmediate(pixels);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(model);UnityEngine.Object.DestroyImmediate(avatar);bundle.Unload(true);
        Debug.Log("REFERENCE_RETARGET_PREVIEW_OK");
    }
}
