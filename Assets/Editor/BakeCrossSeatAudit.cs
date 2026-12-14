using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Geometry used by the external verification run. Source meshes stay GPU-only in the player.
internal sealed class BakeCrossSeatAudit : IPostprocessBuildWithReport {
    public int callbackOrder => 100;
    public void OnPostprocessBuild(BuildReport report) {
        if (Environment.GetEnvironmentVariable("MINT_CROSS_SEAT_QA") == "1") Bake();
    }
    public static void Bake() {
        string folder = Path.GetFullPath("Library/CrossSeatQA");
        Directory.CreateDirectory(folder);
        foreach (string role in new[] {"Mint", "Keqing"}) {
            bool keqing = role == "Keqing";
            string path = keqing ? "Assets/V2/Keqing/KeqingModel.prefab" : "Assets/V2/MintModel.prefab";
            var skin = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = keqing ? skin.sharedMesh : AssetDatabase.LoadAssetAtPath<Mesh>("Assets/V2/MintCrossSeatSkin.asset");
            if (!mesh) throw new InvalidDataException("Missing exported cross-seat mesh for "+role);
            var garmentTags = mesh.uv3;
            if (garmentTags.Length != mesh.vertexCount) throw new InvalidDataException("Missing cross-seat shader UVs for "+role);
            var weights = mesh.boneWeights;
            var colors = mesh.colors;
            var bones = skin.bones;
            var rest = mesh.vertices;
            var bind = mesh.bindposes;
            var names = weights.Select(w => bones[w.boneIndex0].name).ToArray();
            using(var w=new BinaryWriter(File.Create(Path.Combine(folder,role+".audit-vertices")))) {
                w.Write(mesh.vertexCount);w.Write(mesh.subMeshCount);
                for(int i=0;i<mesh.vertexCount;i++) {
                    var color=colors.Length>i?colors[i]:Color.white;
                    w.Write(color.r);w.Write(color.g);w.Write(color.b);w.Write(color.a);
                    w.Write(garmentTags[i].x);w.Write(garmentTags[i].y);
                }
            }
            var tags = new int[rest.Length];
            for (int i=0; i<tags.Length; i++) {
                var bone = bones[weights[i].boneIndex0];
                string n = bone.name;
                if (n.Contains("Twist") || n.Contains("_knee") || n.Contains("_butt")) {
                    while (bone.parent && !bone.name.StartsWith("左") && !bone.name.StartsWith("右")) bone=bone.parent;
                    n=bone.name;
                }
                int side=n.StartsWith("左")?0:n.StartsWith("右")?1:-1;
                tags[i]=-1;
                if(side<0) {
                    if(n=="上半身"||n=="上半身2"||n=="下半身"||n=="腰"||n.Contains("胸")) tags[i]=13;
                    continue;
                }
                string suffix=n.Substring(1);
                if(suffix=="足"||suffix=="足D") {
                    var hip=bind[Array.IndexOf(bones,bone)].inverse.MultiplyPoint3x4(Vector3.zero);
                    if(skin.transform.TransformVector(rest[i]-hip).y<-.093f)tags[i]=side*3;
                }
                if(suffix.StartsWith("ひざ"))tags[i]=side*3+1;
                if(suffix.StartsWith("足首")||suffix.StartsWith("つま先")||suffix.StartsWith("足先"))tags[i]=side*3+2;
                if(suffix.Contains("指")||suffix=="手首")tags[i]=7+side;
                if(suffix=="腕"||suffix.StartsWith("腕捩"))tags[i]=9+side;
                if(suffix=="ひじ"||suffix.StartsWith("手捩"))tags[i]=11+side;
            }
            var indices=new List<int>();
            var groups=Enumerable.Range(0,14).Select(_=>new List<int>()).ToArray();
            var sizes=new int[mesh.subMeshCount];
            var materialTypes=new float[sizes.Length];
            for(int sub=0;sub<sizes.Length;sub++) {
                var mat=skin.sharedMaterials[sub];
                if(mat.HasProperty("_Cutoff")&&mat.GetFloat("_Cutoff")>1)continue;
                materialTypes[sub]=mat.HasProperty("_Garment")?mat.GetFloat("_Garment"):0;
                int start=indices.Count;
                var local=new Dictionary<int,int>();
                int Map(int v) { if(!local.TryGetValue(v,out int x)){x=indices.Count;indices.Add(v);local[v]=x;}return x; }
                bool Cloth(int v) => keqing?(colors.Length>0&&colors[v].g>.14f||names[v].Contains("袖_")):sub==8;
                var triangles=mesh.GetTriangles(sub);
                for(int k=0;k<triangles.Length;k+=3) {
                    int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
                    int limb=tags[a]==tags[b]||tags[a]==tags[c]?tags[a]:tags[b]==tags[c]?tags[b]:-1;
                    int category=Cloth(a)||Cloth(b)||Cloth(c)?6:limb;
                    if(category<0)continue;
                    var tri=new[]{Map(a),Map(b),Map(c)};
                    groups[category].AddRange(tri);
                    if(category==6&&limb>=9)groups[limb].AddRange(tri);
                }
                sizes[sub]=indices.Count-start;
            }
            if(groups.Any(g=>g.Count==0))throw new InvalidDataException("Missing audit region in "+role+": "+string.Join(",",groups.Select(g=>g.Count)));
            using(var w=new BinaryWriter(File.Create(Path.Combine(folder,role+".topology")))) {
                w.Write(mesh.vertexCount);w.Write(indices.Count);
                w.Write(sizes.Length);
                for(int i=0;i<sizes.Length;i++){w.Write(sizes[i]);w.Write(materialTypes[i]);}
                foreach(int v in indices) {
                    w.Write(v);var color=colors.Length>0?colors[v]:Color.white;
                    w.Write(color.r);w.Write(color.g);w.Write(color.b);w.Write(color.a);
                    w.Write(garmentTags[v].x);
                    w.Write(garmentTags[v].y);
                }
                foreach(var group in groups){w.Write(group.Count);foreach(var x in group)w.Write(x);}
            }
            using(var w=new BinaryWriter(File.Create(Path.Combine(folder,role+".support")))) {
                var all=Enumerable.Range(0,mesh.vertexCount);
                var glutes=all.Where(i=>new[]{"下半身","腰","左足","右足","左足D","右足D"}.Contains(names[i])||names[i].Contains("_butt")).ToArray();
                var feet=new[]{"左","右"}.Select(side=>all.Where(i=>names[i].StartsWith(side+"足首")||names[i].StartsWith(side+"つま先")||names[i].StartsWith(side+"足先")).ToArray()).ToArray();
                var knees=new[]{"左","右"}.Select(side=>all.Where(i=>names[i]==side+"足"||names[i]==side+"足D"||names[i].StartsWith(side+"ひざ")||names[i].Contains(side=="左"?"L-Calf":"R-Calf")).ToArray()).ToArray();
                foreach(var set in new[]{glutes,feet[0],feet[1],knees[0],knees[1]}){w.Write(set.Length);foreach(int i in set)w.Write(i);}
            }
            File.WriteAllLines(Path.Combine(folder,role+"-bones.txt"),indices.Select(v=>names[v]));
        }
    }
}
