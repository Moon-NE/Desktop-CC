using System;
using System.Collections.Generic;
using MintUnityFull;
using UnityEditor;
using UnityEngine;

internal static class CrossSeatBake {
    internal static void MarkCloth(Mesh mesh,SkinnedMeshRenderer skin,bool keqing){
        var bones=skin.bones;
        var weights=mesh.boneWeights;
        var tags=new Vector2[weights.Length];
        for(int i=0;i<weights.Length;i++){
            string n=bones[weights[i].boneIndex0].name;
            bool sleeve=keqing?n.Contains("袖_"):n.Contains("腕")||n.Contains("ひじ")||n.Contains("手捩")||n.Contains("手首");
            tags[i]=new Vector2(sleeve?(n.StartsWith("左")?.25f:.75f):0,keqing&&n.StartsWith("裙_")?1:0);
        }
        mesh.uv3=tags;
    }
    internal static void Prepare(GameObject keqing){
        const string path="Assets/Resources/CrossSeatCalibration.asset";
        var data=AssetDatabase.LoadAssetAtPath<CrossSeatCalibration>(path);
        if(!data){data=ScriptableObject.CreateInstance<CrossSeatCalibration>();AssetDatabase.CreateAsset(data,path);}
        data.mint=Measure(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"),false);
        data.keqing=Measure(keqing,true);
        EditorUtility.SetDirty(data);
    }
    internal static CrossSeatCalibration.Fit Measure(GameObject prefab,bool keqing){
        var model=UnityEngine.Object.Instantiate(prefab);
        try{
            var animator=model.GetComponent<Animator>();if(animator)animator.enabled=false;
            var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
            var patch=BakePelvisPatch(skin);
            var leftKnee=BakeKneePatch(skin,"左");
            var rightKnee=BakeKneePatch(skin,"右");
            using(var rig=new MintRigV2(model,skin,keqing)){
                using(var seat=new CrossSeatMotion(model,skin,rig,keqing)){
                    var fit=seat.Measure();fit.pelvisPatch=patch;fit.leftKneePatch=leftKnee;fit.rightKneePatch=rightKnee;return fit;
                }
            }
        }finally{UnityEngine.Object.DestroyImmediate(model);}
    }

    static CrossSeatCalibration.ContactVertex[] BakeKneePatch(SkinnedMeshRenderer skin,string side){
        var mesh=skin.sharedMesh;var bones=skin.bones;var weights=mesh.boneWeights;var vertices=mesh.vertices;
        var knee=Array.Find(bones,b=>b.name==side+"ひざ");
        var arm=Array.Find(bones,b=>b.name=="左腕");var elbow=Array.Find(bones,b=>b.name=="左ひじ");
        float scale=Vector3.Distance(arm.position,elbow.position)/.215f;
        // Include nearby leg vertices in bind pose. Flexion can bring patella or upper calf into contact.
        float radiusSquared=.255f*.255f*scale*scale;
        var selected=new List<CrossSeatCalibration.ContactVertex>();
        for(int i=0;i<vertices.Length;i++){
            var w=weights[i];string bone=bones[w.boneIndex0].name;
            if(bone!=side+"足"&&bone!=side+"足D"&&!bone.StartsWith(side+"ひざ")&&!bone.Contains(side=="左"?"L-Calf":"R-Calf"))continue;
            if((skin.transform.TransformPoint(vertices[i])-knee.position).sqrMagnitude>radiusSquared)continue;
            selected.Add(new CrossSeatCalibration.ContactVertex{sourceIndex=i,rest=vertices[i],weights=new Vector4(w.weight0,w.weight1,w.weight2,w.weight3),
                first=w.boneIndex0,second=w.boneIndex1,third=w.boneIndex2,fourth=w.boneIndex3});
        }
        if(selected.Count==0)throw new InvalidOperationException("Empty "+side+" knee patch on "+skin.name);
        return selected.ToArray();
    }

    static CrossSeatCalibration.ContactVertex[] BakePelvisPatch(SkinnedMeshRenderer skin){
        var mesh=skin.sharedMesh;var bones=skin.bones;var weights=mesh.boneWeights;var vertices=mesh.vertices;
        var left=Array.Find(bones,b=>b.name=="左足");var right=Array.Find(bones,b=>b.name=="右足");
        var arm=Array.Find(bones,b=>b.name=="左腕");var elbow=Array.Find(bones,b=>b.name=="左ひじ");
        var center=(left.position+right.position)*.5f;
        float radius=.36f*Vector3.Distance(arm.position,elbow.position)/.215f;
        var selected=new List<CrossSeatCalibration.ContactVertex>();
        for(int i=0;i<vertices.Length;i++){
            var w=weights[i];string bone=bones[w.boneIndex0].name;
            if(bone!="下半身"&&bone!="腰"&&bone!="左足"&&bone!="右足"&&bone!="左足D"&&bone!="右足D"&&!bone.Contains("_butt"))continue;
            if((skin.transform.TransformPoint(vertices[i])-center).sqrMagnitude>radius*radius)continue;
            selected.Add(new CrossSeatCalibration.ContactVertex{sourceIndex=i,rest=vertices[i],weights=new Vector4(w.weight0,w.weight1,w.weight2,w.weight3),
                first=w.boneIndex0,second=w.boneIndex1,third=w.boneIndex2,fourth=w.boneIndex3});
        }
        if(selected.Count==0)throw new InvalidOperationException("Could not locate the pelvis contact patch on "+skin.name);
        return selected.ToArray();
    }
}
