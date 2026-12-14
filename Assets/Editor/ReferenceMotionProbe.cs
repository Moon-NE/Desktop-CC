// Editor-only investigation. Does not modify the production scene or player settings.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

public static class ReferenceMotionProbe
{
    const string Evidence = "Evidence/motion-v1.3/asset-inspection";
    [Serializable] public class BoneInfo
    {
        public string name, path, parent;
        public Vector3 localPosition, position, localScale;
        public Quaternion localRotation, rotation;
    }
    [Serializable] public class ClipInfo { public string name; public float length, frameRate; public bool humanoid, legacy, looping; }
    [Serializable] public class Report { public ClipInfo[] clips; public BoneInfo[] mintBones; }
    public static void Inspect()
    {
        var bundle = AssetBundle.LoadFromFile(Path.GetFullPath(Evidence + "/aierutan.unity3d"));
        if (!bundle) throw new Exception("Unable to load decoded reference bundle.");
        var assets = bundle.LoadAllAssets();
        var controllers = assets.OfType<RuntimeAnimatorController>().Concat(assets.OfType<GameObject>()
            .SelectMany(g=>g.GetComponentsInChildren<Animator>(true)).Where(a=>a.runtimeAnimatorController)
            .Select(a=>a.runtimeAnimatorController)).Distinct().ToArray();
        var clips = assets.OfType<AnimationClip>().Concat(controllers.SelectMany(c=>c.animationClips)).Distinct().ToArray();
        if (clips.Length == 0) throw new Exception("No animation dependencies resolved from bundle roots: "+string.Join(", ",assets.Select(a=>a.GetType().Name+":"+a.name)));
        var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mint/interactions.fbx"));
        try
        {
            var report = new Report
            {
                clips = clips.Select(c => new ClipInfo { name=c.name, length=c.length, frameRate=c.frameRate, humanoid=c.humanMotion, legacy=c.legacy, looping=c.isLooping }).ToArray(),
                mintBones = model.GetComponentsInChildren<Transform>(true).Select(t => new BoneInfo {
                    name=t.name, path=AnimationUtility.CalculateTransformPath(t,model.transform), parent=t.parent ? t.parent.name : "",
                    localPosition=t.localPosition, position=t.position, localScale=t.localScale, localRotation=t.localRotation, rotation=t.rotation
                }).ToArray()
            };
            File.WriteAllText(Evidence + "/unity-motion-probe.json", JsonUtility.ToJson(report, true));
            Debug.Log("REFERENCE_MOTION_PROBE_OK clips="+clips.Length+" human="+clips.Count(c=>c.humanMotion)+" mintTransforms="+report.mintBones.Length);
        }
        finally { UnityEngine.Object.DestroyImmediate(model); bundle.Unload(true); }
    }
}
