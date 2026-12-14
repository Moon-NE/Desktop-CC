using System.IO;
using UnityEditor;
using UnityEngine;

public static class OriginalWardrobeProbe
{
    [System.Serializable] class Slot { public string name; }
    [System.Serializable] class Manifest { public Slot[] slots; }
    public static void Export()
    {
        var root=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OriginalMint/OriginalMint.fbx");
        var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/OriginalMint/model.json"));
        var skin=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var mesh=skin.sharedMesh;
        var path="Evidence/薄荷衣柜_4.1.1/geometry.bin";
        using var writer=new BinaryWriter(File.Create(path));
        var vertices=mesh.vertices;var uvs=mesh.uv;
        writer.Write(vertices.Length);
        for(int i=0;i<vertices.Length;i++){
            var p=root.transform.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
            writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);writer.Write(uvs[i].x);writer.Write(uvs[i].y);
        }
        writer.Write(mesh.subMeshCount);
        for(int slot=0;slot<mesh.subMeshCount;slot++){
            int index=int.Parse(skin.sharedMaterials[slot].name.Substring("OriginalSlot".Length));
            writer.Write(manifest.slots[index].name);
            var faces=mesh.GetTriangles(slot);writer.Write(faces.Length);
            foreach(var vertex in faces)writer.Write(vertex);
        }
    }
}
