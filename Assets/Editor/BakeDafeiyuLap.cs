using System;
using System.Collections.Generic;
using System.Linq;
using MintUnityFull;
using UnityEditor;
using UnityEngine;

internal static class BakeDafeiyuLap {
    const string Folder="Assets/V2/Dafeiyu/";
    // Collapse the original surfaces in bind space. Keep each sampled vertex's UV-independent skin weights.
    internal static Mesh Bake(SkinnedMeshRenderer skin,string[] slots){
        var source=skin.sharedMesh;var points=source.vertices;var weights=source.boneWeights;
        var boneNames=Array.ConvertAll(skin.bones,b=>b.name);
        var verts=new List<Vector3>();var skinWeights=new List<BoneWeight>();
        string[] layers={"DS_M_Body","DS_M_Pantyhose","DS_M_StockingBody","DS_M_Stocking","DS_M_Skirt","DS_M_Apron"};
        var mesh=new Mesh{name="Whale hand support surfaces",subMeshCount=layers.Length};
        var submeshes=new List<int[]>(); 
        foreach(string layer in layers){
            var faces=source.GetTriangles(Array.IndexOf(slots,layer));var cells=new Dictionary<Vector3Int,int>();
            var outFaces=new List<int>();var unique=new HashSet<(int,int,int)>();
            bool leg=layer.EndsWith("Body",StringComparison.Ordinal);
            int Vertex(int original){
                var cell=Vector3Int.RoundToInt(points[original]/.024f);
                if(cells.TryGetValue(cell,out int index))return index;
                index=verts.Count;cells.Add(cell,index);verts.Add(points[original]);skinWeights.Add(weights[original]);return index;
            }
            for(int i=0;i<faces.Length;i+=3){
                if(leg){
                    var bone=boneNames[weights[faces[i]].boneIndex0];
                    if(!(bone.Contains("足")||bone.Contains("ひざ")||bone.Contains("下半身")||bone.Contains("尻")||bone=="腰"))continue;
                }
                int a=Vertex(faces[i]),b=Vertex(faces[i+1]),c=Vertex(faces[i+2]);
                if(a==b||b==c||c==a)continue;
                int lo=Math.Min(a,Math.Min(b,c)),hi=Math.Max(a,Math.Max(b,c));
                if(!unique.Add((lo,a+b+c-lo-hi,hi)))continue;
                outFaces.Add(a);outFaces.Add(b);outFaces.Add(c);
            }
            submeshes.Add(outFaces.ToArray());
        }
        mesh.SetVertices(verts);mesh.boneWeights=skinWeights.ToArray();mesh.bindposes=source.bindposes;
        for(int i=0;i<submeshes.Count;i++)mesh.SetTriangles(submeshes[i],i);
        Debug.Log("Whale hand support: "+verts.Count+" vertices / "+submeshes.Sum(a=>a.Length/3)+" faces");
        return BuildKeqing.Save(mesh,Folder+"WhaleHandSupport.asset");
    }
    public static void Prepare(){
        var path=Folder+"DafeiyuModel.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try{
            var outfit=root.GetComponent<DafeiyuOutfit>();
            var data=new SerializedObject(outfit);
            var slots=data.FindProperty("slots");
            var names=Enumerable.Range(0,slots.arraySize).Select(i=>slots.GetArrayElementAtIndex(i).stringValue).ToArray();
            outfit.handSupport=Bake(root.GetComponentInChildren<SkinnedMeshRenderer>(),names);
            PrefabUtility.SaveAsPrefabAsset(root,path);AssetDatabase.SaveAssets();
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    public static void ReviewAndBuild(){Prepare();DafeiyuHandReview.Run();BuildV2.BuildPrepared();}
}

