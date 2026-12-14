using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MintUnityFull;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

internal static class BuildLacrimosa
{

    [Serializable] sealed class Slot { public string name, texture; }
    [Serializable] sealed class Slots { public Slot[] materials; }

    public static void Prepare() => Prepare("Lacrimosa");
    public static void PrepareWhale() => Prepare("Dafeiyu");
    public static void PrepareColumbina() => Prepare("Columbina");
    static void Prepare(string role)
    {
        bool whale = role == "Dafeiyu", moon = role == "Columbina";
        string Source="Assets/"+role, Output="Assets/V2/"+role;
        string prefix=whale?"WhaleMat":role+"Mat";
        Directory.CreateDirectory(Output+"/Motions");
        AssetDatabase.Refresh();
        var scene=EditorSceneManager.OpenScene("Assets/V2/MintV2.unity");
        var pet=scene.GetRootGameObjects().Select(o=>o.GetComponent<FullPet>()).First(p=>p);
        var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab");
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source+"/"+role+".fbx"));
        model.name=role;
        model.AddComponent<LacrimosaRig>();
        var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var avatar=BuildKeqing.CreateAvatar(model,pet.motionLibrary.avatar,role,Output,out var mapped);
        var slots=JsonUtility.FromJson<Slots>(File.ReadAllText(Source+"/materials.json")).materials;
        var surfaces=skin.sharedMaterials;
        var body=new List<int>();
        var slotNames=new string[surfaces.Length];
        for(int i=0;i<surfaces.Length;i++)
        {
            string slot=surfaces[i].name;
            var info=slots[int.Parse(slot.Substring(prefix.Length))];
            slotNames[i]=info.name;
            var material=new Material(Shader.Find("MintPrototype/SoftToon")){name=info.name};
            if(!string.IsNullOrEmpty(info.texture))
            {
                material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Source+"/Textures/"+info.texture);
                if(!material.mainTexture) throw new IOException("Missing "+info.texture);
            }
            material.SetFloat("_Shade",.11f);
            material.SetFloat("_Cutoff",moon && (info.name=="髮+" || info.name=="星目") || info.name=="眼影"||info.name=="表情材质"||info.name=="DS_M_bodyTransparent"?2:.27f);
            bool outer = moon && (info.name=="裙" || info.name=="带" || info.name.StartsWith("披") || info.name.StartsWith("袖") || info.name.StartsWith("髮"));
            material.SetFloat("_Garment",outer?6:info.name=="DS_M_Skirt"?4:info.name=="DS_M_Apron"?5:0);
            if(moon && info.name=="肌" || info.name=="DS_M_Body"||info.name=="腰腿"||info.name=="上衣"||info.name=="臂指"||info.name=="衣袖")body.Add(i);
            surfaces[i]=BuildKeqing.Save(material,Output+"/"+slot+".mat");
        }
        if(whale){
            var mesh=Object.Instantiate(skin.sharedMesh);
            var weights=mesh.boneWeights;
            var arm=skin.bones.Select(b=>b.name.Contains("腕")||b.name.Contains("肩")||b.name.Contains("ひじ")||b.name.Contains("手")).ToArray();
            bool OnArm(int v){
                var w=weights[v];
                return (arm[w.boneIndex0]?w.weight0:0)+(arm[w.boneIndex1]?w.weight1:0)+(arm[w.boneIndex2]?w.weight2:0)+(arm[w.boneIndex3]?w.weight3:0)>.025f;
            }
            var sourceFaces=mesh.GetTriangles(Array.IndexOf(slotNames,"DS_M_bodyTransparent"));
            // Classify in the imported rest pose. Retain the original vertices, UVs and skin weights.
            var rest=mesh.vertices.Select(p=>skin.transform.TransformPoint(p)).ToArray();
            var leftArm=skin.bones.First(b=>b.name=="左腕").position;
            var rightArm=skin.bones.First(b=>b.name=="右腕").position;
            var across=leftArm-rightArm;
            var center=(leftArm+rightArm)*.5f;
            bool Left(int a,int b,int c)=>Vector3.Dot((rest[a]+rest[b]+rest[c])/3f-center,across)>0;
            int Slot(string name)=>Array.IndexOf(slotNames,name);
            var upper=mesh.GetTriangles(Slot("DS_M_Upper"));
            // Extend the original hidden waist slightly under the fitted shirt hem so bending stays covered.
            float overlap=across.magnitude*.19f;
            float waistTop=upper.Min(i=>rest[i].y)+overlap;
            var leftFill=new List<int>();var rightFill=new List<int>();var waist=new List<int>();
            for(int j=0;j<sourceFaces.Length;j+=3){
                int a=sourceFaces[j],b=sourceFaces[j+1],c=sourceFaces[j+2];
                List<int> target;
                if(OnArm(a)||OnArm(b)||OnArm(c))target=Left(a,b,c)?leftFill:rightFill;
                else if(Mathf.Min(rest[a].y,rest[b].y,rest[c].y)<=waistTop)target=waist;
                else continue;
                target.Add(a);target.Add(b);target.Add(c);
            }
            var skirtBones=skin.bones.Select(b=>b.name.StartsWith("Skirt_C",StringComparison.Ordinal)).ToArray();
            bool SkirtVertex(int v){
                var w=weights[v];
                return (skirtBones[w.boneIndex0] && w.weight0>.01f) || (skirtBones[w.boneIndex1] && w.weight1>.01f)
                    || (skirtBones[w.boneIndex2] && w.weight2>.01f) || (skirtBones[w.boneIndex3] && w.weight3>.01f);
            }
            List<int> Separate(string name,Func<int,int,int,bool> separate){
                int slot=Slot(name);
                var selected=new List<int>();var retained=new List<int>();
                var tris=mesh.GetTriangles(slot);
                for(int j=0;j<tris.Length;j+=3){
                    int a=tris[j],b=tris[j+1],c=tris[j+2];
                    var target=separate(a,b,c)?selected:retained;
                    target.Add(a);target.Add(b);target.Add(c);
                }
                if(retained.Count==0 || selected.Count==0)throw new IOException("Cannot split "+name);
                mesh.SetTriangles(retained,slot);
                return selected;
            }
            var leftSleeve=Separate("DS_M_Sleeve",Left);
            var skirtBows=Separate("DS_M_Accssory",(a,b,c)=>SkirtVertex(a)||SkirtVertex(b)||SkirtVertex(c));
            var additions=new[]{leftSleeve,leftFill,rightFill,waist,skirtBows};
            int first=mesh.subMeshCount;
            mesh.subMeshCount+=additions.Length;
            for(int i=0;i<additions.Length;i++){
                if(additions[i].Count==0)throw new IOException("Empty whale wardrobe surface "+i);
                mesh.SetTriangles(additions[i],first+i);
            }
            skin.sharedMesh=BuildKeqing.Save(mesh,Output+"/WhaleSkin.asset");
            var bodyMat=surfaces[Slot("DS_M_Body")];
            surfaces=surfaces.Concat(new[]{surfaces[Slot("DS_M_Sleeve")],bodyMat,bodyMat,bodyMat,surfaces[Slot("DS_M_Accssory")]}).ToArray();
            slotNames=slotNames.Concat(new[]{"LeftSleeve","LeftArmFill","RightArmFill","WaistFill","SkirtBows"}).ToArray();
        }
        if(moon){
            var fabric=Object.Instantiate(skin.sharedMesh);
            var free=skin.bones.Select(b=>b.name.StartsWith("Q_") || b.name.StartsWith("pf_") || b.name.StartsWith("Bone_Hair") ||
                b.name.Contains("F_") || b.name.Contains("x_") || b.name.Contains("pj_") || b.name.Contains("qd_")).ToArray();
            fabric.colors32=fabric.boneWeights.Select(w=>{
                float coverage=(free[w.boneIndex0]?w.weight0:0)+(free[w.boneIndex1]?w.weight1:0)
                    +(free[w.boneIndex2]?w.weight2:0)+(free[w.boneIndex3]?w.weight3:0);
                return new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(coverage)*255),0,0,255);
            }).ToArray();
            skin.sharedMesh=BuildKeqing.Save(fabric,Output+"/ColumbinaSkin.asset");
        }
        skin.sharedMaterials=surfaces;skin.updateWhenOffscreen=true;skin.receiveShadows=false;
        skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var nodes=model.GetComponentsInChildren<Transform>(true);
        var restPositions=nodes.Select(t=>t.localPosition).ToArray();
        var restRotations=nodes.Select(t=>t.localRotation).ToArray();
        var library=Object.Instantiate(pet.motionLibrary);
        library.avatar=avatar;library.name=role+"Motions";
        library.supportContacts=BakeSupportContacts.Bake(skin,body.ToArray(),Output+"/SupportContacts.asset");
        var mint=Object.Instantiate(source);
        library.mintClips=BuildKeqing.Retarget(mint,pet.motionLibrary.mintClips,model.transform,mapped,Output);
        var gestureSource=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
        library.restoredClips=BuildKeqing.Retarget(gestureSource,pet.motionLibrary.restoredClips,model.transform,mapped,Output);
        UnityEngine.Object.DestroyImmediate(gestureSource);
        Object.DestroyImmediate(mint);
        mint=Object.Instantiate(source);
        var w=new WSeatPlayback(mint.GetComponentsInChildren<Transform>(true),mint.GetComponentInChildren<SkinnedMeshRenderer>(),false);
        var timing=new AnimationClip{name=role+"WSeat",frameRate=24,legacy=true};
        library.fittedWSeat=BuildKeqing.Retarget(mint,new[]{timing},model.transform,mapped,Output,w)[0];
        Object.DestroyImmediate(timing);Object.DestroyImmediate(mint);
        if(whale || moon){
            AnimationClip[] BakeSet(string folder,string[] names){
                var actor=Object.Instantiate(source);
                try {
                    var clips=names.Select(n=>AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/V2/"+folder+"/Mint/"+n+".anim")).ToArray();
                    return BuildKeqing.Retarget(actor,clips,model.transform,mapped,Output);
                } finally {Object.DestroyImmediate(actor);}
            }
            library.seatedClips=BakeSet("SeatedMotions",new[]{"HeelSit","HandsTogether","LegUp"});
            library.standingGestures=BakeSet("StandingGestures",new[]{"HandBehindHead","LeanIn","ShoulderLook"});
        }
        // Fit the soles to the desktop edge in the reference standing idle.
        var anim=model.GetComponent<Animator>();
        var graph=UnityEngine.Playables.PlayableGraph.Create("Lacrimosa standing calibration");
        var player=UnityEngine.Animations.AnimationClipPlayable.Create(graph,library.Find("A3"));
        player.SetApplyFootIK(false);
        var output=UnityEngine.Animations.AnimationPlayableOutput.Create(graph,"Standing",anim);
        output.SetSourcePlayable(player);graph.Play();player.SetTime(.2);graph.Evaluate(0);
        var baked=new Mesh();skin.BakeMesh(baked);
        int shoe=moon?Array.IndexOf(slotNames,"鞋"):whale?Array.IndexOf(slotNames,"DS_M_Shoes"):Array.FindIndex(surfaces,m=>m.name=="LacrimosaMat39"||m.name=="靴");
        if(shoe<0)shoe=Array.FindIndex(skin.sharedMaterials,m=>AssetDatabase.GetAssetPath(m).EndsWith("LacrimosaMat39.mat"));
        if(shoe<0)throw new IOException("Missing shoe material");
        var vertices=baked.vertices;
        library.standingOffset=-skin.sharedMesh.GetTriangles(shoe).Min(i=>skin.transform.TransformPoint(vertices[i]).y);
        graph.Destroy();Object.DestroyImmediate(baked);
        for(int i=0;i<nodes.Length;i++)nodes[i].SetLocalPositionAndRotation(restPositions[i],restRotations[i]);
        library=BuildKeqing.Save(library,Output+"/"+role+"Motions.asset");
        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
        if(whale){
            var wardrobe=model.AddComponent<DafeiyuOutfit>();wardrobe.Configure(skin,slotNames);
            wardrobe.handSupport=BakeDafeiyuLap.Bake(skin,slotNames);
        }
        else if(moon)model.AddComponent<ColumbinaOutfit>().Configure(skin,slotNames);
        else BuildOutfit.Attach(model,skin,surfaces);
        var prefab=PrefabUtility.SaveAsPrefabAsset(model,Output+"/"+role+"Model.prefab");
        var fit=AssetDatabase.LoadAssetAtPath<CrossSeatCalibration>("Assets/Resources/CrossSeatCalibration.asset");
        var calibration=CrossSeatBake.Measure(prefab,false);
        var portrait=AssetDatabase.LoadAssetAtPath<Texture2D>(Source+"/avatar.png");
        if(!portrait)throw new IOException("Missing "+role+" menu portrait.");
        if(whale){fit.dafeiyu=calibration;pet.dafeiyuMotionLibrary=library;pet.dafeiyuAvatar=portrait;pet.dafeiyuModel=prefab;}
        else if(moon){fit.columbina=calibration;pet.columbinaMotionLibrary=library;pet.columbinaAvatar=portrait;pet.columbinaModel=prefab;}
        else{fit.lacrimosa=calibration;pet.lacrimosaMotionLibrary=library;pet.lacrimosaAvatar=portrait;pet.lacrimosaModel=prefab;}
        EditorUtility.SetDirty(fit);
        Object.DestroyImmediate(model);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log(role+" PREPARE_OK");
    }
}
