using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

internal static class OriginalMintWardrobeBake
{
    public static Material[] Split(Mesh mesh,SkinnedMeshRenderer skin,Transform root,Material[] materials)
    {
        using var reader=new BinaryReader(File.OpenRead("Assets/OriginalMint/WardrobeGroups.bytes"));
        if(new string(reader.ReadChars(4))!="MW01" || mesh.subMeshCount!=16)
            throw new InvalidDataException("Original Mint wardrobe source changed.");
        var tagged=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
        mesh.subMeshCount=20;
        Array.Resize(ref materials,20);
        for(int group=0;group<2;group++)
        {
            int slot=reader.ReadInt32(),count=reader.ReadInt32();
            var expected=reader.ReadBytes(32);
            var indices=mesh.GetTriangles(slot);
            var buffer=new byte[indices.Length*sizeof(int)];
            Buffer.BlockCopy(indices,0,buffer,0,buffer.Length);
            using var sha=SHA256.Create();
            if(indices.Length!=count*3 || !expected.SequenceEqual(sha.ComputeHash(buffer)))
                throw new InvalidDataException("Original Mint wardrobe triangle order changed in slot "+slot);
            var retained=new List<int>();
            for(int face=0;face<count;face++)
            {
                int part=reader.ReadByte();
                var destination=part==0?retained:tagged[part-1];
                if(part!=0)materials[15+part]=materials[slot];
                for(int corner=0;corner<3;corner++)destination.Add(indices[face*3+corner]);
            }
            mesh.SetTriangles(retained,slot,false);
        }
        for(int part=0;part<tagged.Length;part++)
        {
            if(tagged[part].Count==0)throw new InvalidDataException("Empty Mint outfit group "+part);
            mesh.SetTriangles(tagged[part],16+part,false);
        }
        // Cut the pleats at a continuous waistline while keeping the authored
        // shorts and fitted bodice. The cutoff follows the rest coordinates.
        var heights=mesh.vertices.Select(v=>new Vector2(root.InverseTransformPoint(skin.transform.TransformPoint(v)).y,0)).ToList();
        mesh.SetUVs(6,heights);
        var skirt=new Material(materials[18]){name="原皮外裙"};
        skirt.EnableKeyword("MINT_WARDROBE_HEM");
        materials[18]=BuildKeqing.Save(skirt,"Assets/OriginalMint/SkirtPanel.mat");
        return materials;
    }
}
