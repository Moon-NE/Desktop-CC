using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MintUnityFull;
using UnityEngine;
using Layer = MintUnityFull.KeqingWardrobe.Layer;

internal static class BakeKeqingWardrobe
{
    internal static void Prepare(GameObject model, SkinnedMeshRenderer skin)
    {
        var outfit = model.AddComponent<KeqingWardrobe>();
        outfit.original = skin;
        var mesh = skin.sharedMesh;
        var positions = mesh.vertices;
        var uv = mesh.uv;
        var materials = skin.sharedMaterials.ToList();
        var layers = materials.Select(_ => Layer.Always).ToList();
        int Slot(string name)
        {
            int slot = materials.FindIndex(m => m.name == name);
            if (slot < 0) throw new InvalidDataException("Missing Keqing surface " + name);
            return slot;
        }
        var atlas = new Dictionary<int, HashSet<Vector2Int>> { [13] = new(), [21] = new() };
        foreach (string line in File.ReadLines("Assets/Editor/KeqingWardrobeSelection.txt"))
        {
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var values = line.Split(' ').Select(int.Parse).ToArray();
            atlas[values[0]].Add(new Vector2Int(values[1], values[2]));
        }

        int leg = Slot("腿");
        outfit.wristSkin = BakeKeqingCuffs.Create(skin,Slot("体2"));
        outfit.stockingFeet = BakeKeqingFeet.Create(skin, leg);
        layers[Slot("右袖")] = Layer.Drape;
        layers[Slot("鞋")] = Layer.Shoes;

        void Split(int slot, Func<int,int,int,Layer> classify, params (Layer group, int count)[] expected)
        {
            var groups = new Dictionary<Layer,List<int>> { [Layer.Always] = new() };
            foreach (var entry in expected) groups.Add(entry.group, new List<int>());
            var indices = mesh.GetTriangles(slot);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i+1], c = indices[i+2];
                var group = groups[classify(a,b,c)];
                group.Add(a); group.Add(b); group.Add(c);
            }
            mesh.SetTriangles(groups[Layer.Always], slot, false);
            foreach (var entry in expected)
            {
                var selected = groups[entry.group];
                if (selected.Count != entry.count * 3)
                    throw new InvalidDataException($"Keqing {materials[slot].name} {entry.group}: expected {entry.count}, found {selected.Count/3}.");
                int extra = materials.Count;
                materials.Add(materials[slot]); layers.Add(entry.group);
                mesh.subMeshCount = materials.Count;
                mesh.SetTriangles(selected, extra, false);
            }
        }
        bool Marked(int material, int a, int b, int c) =>
            atlas[material].Contains(Vector2Int.RoundToInt(((uv[a]+uv[b]+uv[c])/3f)*8192f));
        bool Wrist(int a, int b, int c) => Mathf.Min(Mathf.Abs(positions[a].x), Mathf.Abs(positions[b].x), Mathf.Abs(positions[c].x)) > .32f;
        float Highest(int a, int b, int c) => Mathf.Max(positions[a].z,positions[b].z,positions[c].z);
        Split(Slot("衣袖"), (a,b,c) => Highest(a,b,c)<.28f ? Layer.Shoes : Wrist(a,b,c) ? Layer.Cuffs :
            Marked(13,a,b,c) ? Layer.Drape : Layer.Always, (Layer.Drape,304),(Layer.Cuffs,580),(Layer.Shoes,248));
        Split(Slot("体"), (a,b,c) => Wrist(a,b,c) ? Layer.Cuffs : Marked(21,a,b,c) ? Layer.Panels : Layer.Always,
            (Layer.Panels,242),(Layer.Cuffs,204));
        Split(Slot("alpha"), (a,b,c) => Highest(a,b,c)<.28f ? Layer.Shoes : Layer.Always, (Layer.Shoes,88));
        Split(leg, (a,b,c) => Highest(a,b,c)<.26f ? Layer.Shoes : Layer.Always, (Layer.Shoes,509));
        skin.sharedMaterials = materials.ToArray();
        outfit.slots = layers.ToArray();
    }

    internal static BoneWeight BlendWeights(IEnumerable<int> anchors,Vector3 p,Vector3[] rest,BoneWeight[] weights)
    {
        var influence=new Dictionary<int,float>();
        foreach(int v in anchors)
        {
            float k=1/Mathf.Max(.000001f,(rest[v]-p).sqrMagnitude);
            void Add(int b,float w){if(w>0){influence.TryGetValue(b,out float sum);influence[b]=sum+k*w;}}
            var w=weights[v];Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);
        }
        var best=influence.OrderByDescending(kv=>kv.Value).Take(4).ToArray();
        float sum=best.Sum(kv=>kv.Value);
        int Bone(int i)=>i<best.Length ? best[i].Key : 0;
        float Weight(int i)=>i<best.Length ? best[i].Value/sum : 0;
        return new BoneWeight {boneIndex0=Bone(0),boneIndex1=Bone(1),boneIndex2=Bone(2),boneIndex3=Bone(3),
            weight0=Weight(0),weight1=Weight(1),weight2=Weight(2),weight3=Weight(3)};
    }

    internal static SkinnedMeshRenderer Attach(SkinnedMeshRenderer skin,Mesh mesh,int slot,string assetName)
    {
        var child=new GameObject(mesh.name);child.layer=skin.gameObject.layer;child.transform.SetParent(skin.transform,false);
        var result=child.AddComponent<SkinnedMeshRenderer>();
        result.sharedMesh=BuildKeqing.Save(mesh,"Assets/V2/Keqing/"+assetName+".asset");
        result.sharedMaterial=skin.sharedMaterials[slot];result.bones=skin.bones;result.rootBone=skin.rootBone;
        result.localBounds=skin.localBounds;result.updateWhenOffscreen=true;result.receiveShadows=false;
        result.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;result.enabled=false;
        return result;
    }
}
