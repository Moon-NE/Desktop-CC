using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class BuildOriginalMint
{
    const string Folder = "Assets/OriginalMint";
    [Serializable] class Slot { public string name, texture; public int triangles; }
    [Serializable] class Manifest { public string[] bones; public Slot[] slots; public int triangles; }

    public static void Prepare()
    {
        const string path = Folder + "/OriginalMint.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.optimizeGameObjects = false;
        importer.importBlendShapes = true;
        importer.isReadable = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.SaveAndReimport();
        var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        try
        {
            root.name = "OriginalMint";
            var source = JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder + "/model.json"));
            var names = root.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
            if (source.bones.Any(n => !names.Contains(n))) throw new InvalidDataException("Missing original PMX bones: " + string.Join(", ",source.bones.Where(n=>!names.Contains(n))));
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!skin) throw new InvalidDataException("Original Mint has no skinned renderer.");
            skin.gameObject.SetActive(true);
            var mesh = skin.sharedMesh;
            if (mesh.triangles.Length != source.triangles * 3 || mesh.subMeshCount != source.slots.Length)
                throw new InvalidDataException($"Original Mint geometry: {mesh.triangles.Length/3} triangles, {mesh.subMeshCount} submeshes.");
            var materials = skin.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var id = int.Parse(materials[i].name.Substring("OriginalSlot".Length));
                var slot = source.slots[id];
                if (mesh.GetIndexCount(i) != slot.triangles * 3) throw new InvalidDataException(slot.name);
                var material = new Material(Shader.Find("MintPrototype/SoftToon")) {name=slot.name};
                if (!string.IsNullOrEmpty(slot.texture))
                {
                    material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Textures/"+slot.texture);
                    if (!material.mainTexture) throw new FileNotFoundException(slot.texture);
                }
                else
                {
                    material.shader = Shader.Find("Sprites/Default");
                    material.color = new Color(0,0,0,.30f);
                }
                if (material.HasProperty("_Garment"))
                    material.SetFloat("_Garment", slot.name.EndsWith("发") ? 1 : 0);
                materials[i] = BuildKeqing.Save(material,Folder+"/Mat"+id.ToString("00")+".mat");
            }
            var animator=root.GetComponent<Animator>();
            if(animator)UnityEngine.Object.DestroyImmediate(animator);
            var fitted=UnityEngine.Object.Instantiate(mesh);
            fitted.name="Original Mint with garment correctives";
            AddGarmentFits(fitted);
            skin.sharedMaterials=OriginalMintWardrobeBake.Split(fitted,skin,root.transform,materials);
            skin.sharedMesh=BuildKeqing.Save(fitted,Folder+"/FittedOriginalMint.asset");
            skin.updateWhenOffscreen = true;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows = false;
            PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/OriginalMint.prefab");
            Debug.Log($"ORIGINAL_MINT_OK {source.bones.Length} bones, {mesh.triangles.Length/3} triangles, {mesh.subMeshCount} materials, {mesh.blendShapeCount} expressions");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
    }

    static void AddGarmentFits(Mesh mesh)
    {
        var path=Folder+"/ClothFit.bytes";
        if(!File.Exists(path))return;
        using var input=new BinaryReader(File.OpenRead(path));
        if(input.ReadInt32()!=mesh.vertexCount)throw new InvalidDataException("Mint cloth fit vertex order changed.");
        int count=input.ReadInt32();
        for(int frame=0;frame<count;frame++)
        {
            string name=input.ReadString();
            int moved=input.ReadInt32();
            var deltas=new Vector3[mesh.vertexCount];
            for(int j=0;j<moved;j++)
            {
                int id=input.ReadInt32();
                deltas[id]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            }
            mesh.AddBlendShapeFrame(name,100,deltas,null,null);
        }
        if(count!=9 || input.BaseStream.Position!=input.BaseStream.Length)throw new InvalidDataException("Incomplete Mint cloth fits.");
    }
}
