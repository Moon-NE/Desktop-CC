using System;
using System.Collections.Generic;
using System.Linq;
using MintUnityFull;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// Separate the sleeve mascot, coat buttons and sandals from Mint's shared
// accessory submesh in the player scene. Vertex order, weights and blend shapes
// stay intact, including the vertex IDs used by the seated-pose calibrations.
internal sealed class BakeMintWardrobe : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var pet = root.GetComponent<FullPet>();
            if (!pet || !pet.skin || pet.skin.sharedMesh.name != "MintMesh(Clone)") continue;
            SplitAccessories(pet.skin);
        }
    }

    static void SplitAccessories(SkinnedMeshRenderer skin)
    {
        const int accessories = 2;
        var source = skin.sharedMesh;
        var slots = skin.sharedMaterials;
        if (source.subMeshCount != MintWardrobe.CoatTrim || slots.Length != source.subMeshCount)
            throw new BuildFailedException("Unexpected Mint material layout.");
        var triangles = source.GetTriangles(accessories);
        var positions = source.vertices;
        int count = triangles.Length / 3;
        var parent = Enumerable.Range(0, count).ToArray();
        int Root(int face)
        {
            while (parent[face] != face) face = parent[face] = parent[parent[face]];
            return face;
        }
        var firstFace = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < triangles.Length; i++)
        {
            var point = Vector3Int.RoundToInt(positions[triangles[i]] * 100000f);
            int face = i / 3;
            if (firstFace.TryGetValue(point, out int other)) parent[Root(face)] = Root(other);
            else firstFace.Add(point, face);
        }

        var retained = new List<int>();
        var trim = new List<int>();
        var shoes = new List<int>();
        int buttons = 0, mascots = 0, shoeParts = 0;
        foreach (var island in Enumerable.Range(0, count).GroupBy(Root))
        {
            int[] indices = island.SelectMany(f => new[]{triangles[f*3], triangles[f*3+1], triangles[f*3+2]}).ToArray();
            var bounds = new Bounds(positions[indices[0]], Vector3.zero);
            foreach (int index in indices) bounds.Encapsulate(positions[index]);
            // The six front buttons are identical disks. Keep the smaller bow
            // fittings on the undergarments and the nail meshes on the feet.
            if (indices.Length == 108*3 && bounds.center.y < -.12f && Mathf.Abs(bounds.center.x) < .04f)
            { trim.AddRange(indices); buttons++; }
            else if (indices.Length == 2318*3 && bounds.center.x > .19f && bounds.center.z > 1.25f)
            { trim.AddRange(indices); mascots++; }
            else if (bounds.max.z < .08f && indices.Length >= 112*3)
            { shoes.AddRange(indices); shoeParts++; }
            else retained.AddRange(indices);
        }
        if (buttons != 6 || mascots != 1 || shoeParts != 6 || shoes.Count != 1442*3)
            throw new BuildFailedException($"Mint wardrobe islands: {buttons} buttons, {mascots} sleeve mascots, {shoeParts} sandal pieces.");
        var mesh = UnityEngine.Object.Instantiate(source);
        mesh.name = "Mint wardrobe";
        mesh.subMeshCount = MintWardrobe.Sandals + 1;
        mesh.SetTriangles(retained, accessories, false);
        mesh.SetTriangles(trim, MintWardrobe.CoatTrim, false);
        mesh.SetTriangles(shoes, MintWardrobe.Sandals, false);
        Array.Resize(ref slots, mesh.subMeshCount);
        slots[MintWardrobe.CoatTrim] = slots[MintWardrobe.Sandals] = slots[accessories];
        skin.sharedMesh = mesh;
        skin.sharedMaterials = slots;
    }
}
