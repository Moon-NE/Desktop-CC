using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MintUnityFull;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class BuildKeqing
{
    const string Source = "Assets/Keqing";
    const string Output = "Assets/V2/Keqing";
    const string Scene = "Assets/V2/MintV2.unity";

    [Serializable] sealed class MaterialInfo { public string name, texture; }
    [Serializable] sealed class MaterialList { public MaterialInfo[] materials; }

    internal static T Save<T>(T data, string path) where T : UnityEngine.Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!existing)
        {
            AssetDatabase.CreateAsset(data, path);
            return data;
        }
        EditorUtility.CopySerialized(data, existing);
        UnityEngine.Object.DestroyImmediate(data);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    public static void Prepare()
    {
        Directory.CreateDirectory(Output + "/Motions");
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.OpenScene(Scene);
        var pet = scene.GetRootGameObjects().Select(root => root.GetComponent<FullPet>()).First(component => component);
        var mint = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
        var mintSkin = mint.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var mintMesh = UnityEngine.Object.Instantiate(mintSkin.sharedMesh);
        CrossSeatBake.MarkCloth(mintMesh, mintSkin, false);
        pet.skin.sharedMesh = Save(mintMesh, "Assets/V2/MintCrossSeatSkin.asset");
        var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/Keqing.fbx"));
        model.name = "Keqing";
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var avatar = CreateAvatar(model, pet.motionLibrary.avatar, "Keqing", Output, out var mapped);
        var bones = model.GetComponentsInChildren<Transform>(true).ToDictionary(bone => bone.name);
        var materialInfo = JsonUtility.FromJson<MaterialList>(File.ReadAllText(Source + "/materials.json")).materials;
        // Several slots mix fitted bodice, skin and loose panels. Use skinning
        // weights to fade collision projection in along the free chains.
        var mesh = UnityEngine.Object.Instantiate(skin.sharedMesh);
        var free = skin.bones.Select(bone => bone.name.StartsWith("裙_") ||
            bone.name.Contains("袖_") || bone.name.Contains("辫髮_") || bone.name.Contains("侧髪_")).ToArray();
        var panels = skin.bones.Select(bone => bone.name.StartsWith("裙_")).ToArray();
        var vertices=mesh.vertices;
        var skirtCenter=(bones["左足"].position+bones["右足"].position)*.5f+model.transform.forward*.020f;
        mesh.colors32 = mesh.boneWeights.Select((w,index) => {
            float mask = (free[w.boneIndex0] ? w.weight0 : 0) + (free[w.boneIndex1] ? w.weight1 : 0) +
                         (free[w.boneIndex2] ? w.weight2 : 0) + (free[w.boneIndex3] ? w.weight3 : 0);
            float skirt = (panels[w.boneIndex0] ? w.weight0 : 0) + (panels[w.boneIndex1] ? w.weight1 : 0) +
                          (panels[w.boneIndex2] ? w.weight2 : 0) + (panels[w.boneIndex3] ? w.weight3 : 0);
            var offset=model.transform.InverseTransformVector(skin.transform.TransformPoint(vertices[index])-skirtCenter);
            // Store azimuth and rest radius together. The stacked pleats need
            // slightly different clearances or they flatten onto the same surface.
            var radial=Vector2.ClampMagnitude(new Vector2(offset.x,offset.z)*3,1);
            return new Color32((byte)Mathf.RoundToInt(255 * Mathf.Clamp01(mask)), (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(skirt)),
                (byte)Mathf.RoundToInt((radial.x*.5f+.5f)*255),(byte)Mathf.RoundToInt((radial.y*.5f+.5f)*255));
        }).ToArray();
        CrossSeatBake.MarkCloth(mesh, skin, true);
        skin.sharedMesh = mesh;
        var surfaces = skin.sharedMaterials;
        var body = new List<int>();
        for (int i = 0; i < surfaces.Length; i++)
        {
            string slot = surfaces[i].name;
            var info = materialInfo[int.Parse(slot.Substring("KeqingMat".Length))];
            var material = new Material(Shader.Find("MintPrototype/SoftToon")) { name = info.name };
            bool hidden = info.name == "髪s+" || info.name == "神之眼AL";
            material.mainTexture = hidden ? Texture2D.blackTexture :
                AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/Textures/" + info.texture);
            material.SetFloat("_Cutoff", hidden ? 2 : .35f);
            material.SetFloat("_Shade", .13f);
            material.SetFloat("_Garment", 3);
            if (info.name == "体" || info.name == "腿" || info.name == "肌+" || info.name == "体2" ||
                info.name == "首" || info.name == "衣袖" || info.name == "右袖") body.Add(i);
            surfaces[i] = Save(material, Output + "/" + slot + ".mat");
        }
        skin.sharedMaterials = surfaces;
        skin.updateWhenOffscreen = true;
        skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        skin.receiveShadows = false;

        var library = UnityEngine.Object.Instantiate(pet.motionLibrary);
        library.name = "KeqingMotions";
        library.avatar = avatar;
        library.supportContacts = BakeSupportContacts.Bake(skin, body.ToArray(), Output + "/SupportContacts.asset");
        library.mintClips = Retarget(mint, pet.motionLibrary.mintClips, model.transform, mapped);
        var gestureSource=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
        library.restoredClips=BuildKeqing.Retarget(gestureSource,pet.motionLibrary.restoredClips,model.transform,mapped,Output);
        UnityEngine.Object.DestroyImmediate(gestureSource);
        library = Save(library, Output + "/KeqingMotions.asset");
        BakeKeqingWardrobe.Prepare(model, skin);
        skin.sharedMesh = Save(mesh, Output + "/KeqingSkin.asset");
        pet.keqingModel = PrefabUtility.SaveAsPrefabAsset(model, Output + "/KeqingModel.prefab");
        CrossSeatBake.Prepare(pet.keqingModel);
        pet.keqingMotionLibrary = library;
        pet.keqingAvatar = AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/avatar.png");
        if (!pet.keqingAvatar) throw new InvalidOperationException("Keqing menu portrait is missing.");
        UnityEngine.Object.DestroyImmediate(mint);
        UnityEngine.Object.DestroyImmediate(model);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("KEQING_PREPARE_OK");
    }

    internal static Avatar CreateAvatar(GameObject model, Avatar sourceAvatar, string name, string output, out Transform[] mapped)
    {
        var hierarchy = model.GetComponentsInChildren<Transform>(true);
        var bones = hierarchy.ToDictionary(bone => bone.name);
        var description = sourceAvatar.humanDescription;
        var names = description.human.Select(bone => bone.boneName).ToHashSet();
        names.Add("下半身");
        mapped = hierarchy.Where(bone => names.Contains(bone.name)).ToArray();
        if (mapped.Length != names.Count) throw new InvalidOperationException("Keqing humanoid bone mapping is incomplete.");

        foreach (string side in new[] { "左", "右" })
        {
            Transform arm = bones[side + "腕"], elbow = bones[side + "ひじ"], hand = bones[side + "手首"];
            Vector3 horizontal = (elbow.position - arm.position).x < 0 ? Vector3.left : Vector3.right;
            arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, horizontal) * arm.rotation;
            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, horizontal) * elbow.rotation;
        }
        description.skeleton = hierarchy.Select(bone => new SkeletonBone
        {
            name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale,
        }).ToArray();
        var avatar = AvatarBuilder.BuildHumanAvatar(model, description);
        if (!avatar.isValid || !avatar.isHuman) throw new InvalidOperationException("Keqing humanoid avatar is invalid.");
        avatar.name = name + "Avatar";
        avatar = Save(avatar, output + "/" + name + "Avatar.asset");
        var animator = model.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        return avatar;
    }

    internal static AnimationClip[] Retarget(GameObject mint, AnimationClip[] clips, Transform root, Transform[] target, string folder=Output, WSeatPlayback kneel=null)
    {
        var sourceBones = mint.GetComponentsInChildren<Transform>(true).ToDictionary(bone => bone.name);
        var source = target.Select(bone => sourceBones[bone.name]).ToArray();
        var alignment = source.Select((bone, index) => Quaternion.Inverse(bone.rotation) * target[index].rotation).ToArray();
        var targetRest = target.Select(bone => bone.localRotation).ToArray();
        int hips = Array.FindIndex(target, bone => bone.name == "腰");
        Vector3 restHip = target[hips].localPosition;
        Vector3 sourceRestHip = source[hips].position, targetRestHip = target[hips].position;
        float scale = targetRestHip.y / sourceRestHip.y;
        string[] rotation = { "x", "y", "z", "w" };
        string[] position = { "x", "y", "z" };
        var paths = target.Select(bone => AnimationUtility.CalculateTransformPath(bone, root)).ToArray();
        var baked = new List<AnimationClip>();
        // Their bind-pose knee axes differ by a few degrees. Those errors add
        // along a nearly horizontal leg and hide one foot behind the other.
        var legs = new[] { "左", "右" }.Select(side => new[] { "足", "ひざ", "足首" }
            .Select(joint => Array.FindIndex(target, bone => bone.name == side + joint)).ToArray()).ToArray();

        var bindNodes=mint.GetComponentsInChildren<Transform>(true);
        var bindPositions=bindNodes.Select(t=>t.localPosition).ToArray();
        var bindRotations=bindNodes.Select(t=>t.localRotation).ToArray();
        var bindScales=bindNodes.Select(t=>t.localScale).ToArray();
        foreach (var original in clips)
        {
            // The prone loop keys fewer helper bones than the full seated FBX.
            // Sample unkeyed channels in the same bind pose used by the player.
            for(int i=0;i<bindNodes.Length;i++){
                bindNodes[i].SetLocalPositionAndRotation(bindPositions[i],bindRotations[i]);
                bindNodes[i].localScale=bindScales[i];
            }
            var bindingList = new List<EditorCurveBinding>();
            var animatedCurves = new List<AnimationCurve>();
            var curves = target.Select(_ => rotation.Select(axis => new AnimationCurve()).ToArray()).ToArray();
            var hipCurves = position.Select(axis => new AnimationCurve()).ToArray();
            int frames = kneel==null ? Mathf.RoundToInt(original.frameRate * original.length) : 192;
            var previous = new Quaternion[target.Length];
            for (int frame = 0; frame <= frames; frame++)
            {
                bool frontLoop=original.name==MotionLibraryV2.FrontProneClip;
                float time=frontLoop?original.length*frame/frames:frame/original.frameRate;
                if(kneel==null) original.SampleAnimation(mint, frontLoop&&frame==frames?0:time);
                else kneel.Sample(time, time, 1);
                target[hips].position = targetRestHip + (source[hips].position - sourceRestHip) * scale;
                for (int i = 0; i < target.Length; i++)
                    target[i].rotation = source[i].rotation * alignment[i];
                foreach (var leg in legs)
                {
                    var foot = target[leg[2]].rotation;
                    for (int j = 0; j < 2; j++)
                    {
                        int a = leg[j], b = leg[j + 1];
                        target[a].rotation = Quaternion.FromToRotation(target[b].position - target[a].position,
                            source[b].position - source[a].position) * target[a].rotation;
                    }
                    target[leg[2]].rotation = foot;
                }
                for (int i = 0; i < target.Length; i++)
                {
                    Quaternion value = target[i].localRotation;
                    if (frame > 0 && Quaternion.Dot(previous[i], value) < 0)
                        value = new Quaternion(-value.x, -value.y, -value.z, -value.w);
                    previous[i] = value;
                    for (int axis = 0; axis < rotation.Length; axis++) curves[i][axis].AddKey(time, value[axis]);
                }
                for (int axis = 0; axis < position.Length; axis++) hipCurves[axis].AddKey(time, target[hips].localPosition[axis]);
            }
            for (int i = 0; i < target.Length; i++)
                for (int axis = 0; axis < rotation.Length; axis++)
                {
                    bindingList.Add(EditorCurveBinding.FloatCurve(paths[i], typeof(Transform), "m_LocalRotation." + rotation[axis]));
                    animatedCurves.Add(BakeMintLegacyV2.Compact(curves[i][axis]));
                }
            for (int axis = 0; axis < position.Length; axis++)
            {
                bindingList.Add(EditorCurveBinding.FloatCurve(paths[hips], typeof(Transform), "m_LocalPosition." + position[axis]));
                animatedCurves.Add(BakeMintLegacyV2.Compact(hipCurves[axis]));
            }
            var clip = new AnimationClip { name = original.name, frameRate = original.frameRate, legacy = true };
            AnimationUtility.SetEditorCurves(clip, bindingList.ToArray(), animatedCurves.ToArray());
            clip.EnsureQuaternionContinuity();
            clip.wrapMode = original.name == MotionLibraryV2.FrontProneClip ? WrapMode.Loop : original.wrapMode;
            var settings=AnimationUtility.GetAnimationClipSettings(original);
            if(kneel!=null){settings.startTime=0;settings.stopTime=frames/original.frameRate;settings.loopTime=false;}
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            baked.Add(Save(clip, folder + "/Motions/" + clip.name + ".anim"));
        }
        for (int i = 0; i < target.Length; i++) target[i].localRotation = targetRest[i];
        target[hips].localPosition = restHip;
        return baked.ToArray();
    }
}
