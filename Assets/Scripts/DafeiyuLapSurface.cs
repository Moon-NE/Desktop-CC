using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
    // Small skinned copies of the visible lap layers, queried after the dress and leg bones settle.
    internal sealed class DafeiyuLapSurface {
        readonly Transform[] bones;
        readonly Matrix4x4[] bind,pose;
        readonly int[] used;
        readonly Vector3[] rest,world;
        readonly BoneWeight[] weights;
        sealed class Patch {
            public int[] triangles,vertices;
            public Bounds bounds;
            public int revision=-1;
        }
        readonly Patch[][] layers;
        readonly int[] updated;
        readonly DafeiyuOutfit outfit;
        readonly Transform[] toes;
        readonly Vector3[] capsuleStart=new Vector3[6],capsuleAxis=new Vector3[6];
        readonly float[] capsuleInverse=new float[6],capsuleRadius=new float[6];
        int revision;
        public DafeiyuLapSurface(SkinnedMeshRenderer skin,DafeiyuOutfit outfit,Transform leftToe,Transform rightToe){
            this.outfit=outfit;
            var mesh=outfit.handSupport;
            if(!mesh)throw new InvalidOperationException("Dafeiyu hand support mesh is missing. Run BakeDafeiyuLap.Prepare.");
            rest=mesh.vertices;weights=mesh.boneWeights;world=new Vector3[rest.Length];updated=new int[rest.Length];
            bones=skin.bones;bind=mesh.bindposes;pose=new Matrix4x4[bones.Length];toes=new[]{leftToe,rightToe};
            var indices=new System.Collections.Generic.HashSet<int>();
            foreach(var w in weights){
                indices.Add(w.boneIndex0);if(w.weight1>0)indices.Add(w.boneIndex1);
                if(w.weight2>0)indices.Add(w.boneIndex2);if(w.weight3>0)indices.Add(w.boneIndex3);
            }
            used=new int[indices.Count];indices.CopyTo(used);
            // Neighboring triangles deform together. Reject whole areas before testing individual faces.
            layers=new Patch[mesh.subMeshCount][];
            for(int i=0;i<layers.Length;i++){
                var tris=mesh.GetTriangles(i);
                var groups=new Dictionary<Vector3Int,List<int>>();
                for(int t=0;t<tris.Length;t+=3){
                    var key=Vector3Int.FloorToInt((rest[tris[t]]+rest[tris[t+1]]+rest[tris[t+2]])/(3*.14f));
                    if(!groups.TryGetValue(key,out var group))groups.Add(key,group=new List<int>());
                    group.Add(tris[t]);group.Add(tris[t+1]);group.Add(tris[t+2]);
                }
                layers[i]=groups.Values.Select(g=>new Patch{triangles=g.ToArray(),vertices=g.Distinct().ToArray()}).ToArray();
            }
        }
        public void Update(MintRigV2 rig){
            revision++;
            for(int j=0;j<6;j++){
                int k=j+3;
                var a=k<7?(Vector3)rig.CapsulesA[k]:(Vector3)rig.CapsulesB[k-2];
                var b=k<7?(Vector3)rig.CapsulesB[k]:toes[k-7].position;
                capsuleStart[j]=a;capsuleAxis[j]=b-a;capsuleInverse[j]=1/Mathf.Max(.000001f,(b-a).sqrMagnitude);
                capsuleRadius[j]=k<7?rig.CapsulesA[k].w:.052f;
            }
            foreach(int i in used)pose[i]=bones[i].localToWorldMatrix*bind[i];
        }
        Vector3 Vertex(int i,int layer){
            if(updated[i]==revision)return world[i];
            var v=rest[i];var w=weights[i];
            var p=pose[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0;
            if(w.weight1>0)p+=pose[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1;
            if(w.weight2>0)p+=pose[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2;
            if(w.weight3>0)p+=pose[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
            if(layer>=4){
                // Match the whale branch of FitMintGarment, including the thicker apron.
                for(int j=0;j<6;j++){
                    var a=capsuleStart[j];var axis=capsuleAxis[j];
                    float radius=capsuleRadius[j]+(layer==5?.026f:.014f);
                    var delta=p-(a+axis*Mathf.Clamp01(Vector3.Dot(p-a,axis)*capsuleInverse[j]));
                    float dsq=delta.sqrMagnitude;
                    if(dsq<radius*radius&&dsq>1e-10f){
                        float d=Mathf.Sqrt(dsq);p+=delta*(Mathf.Min(radius-d,.095f)/d);
                    }
                }
            }
            updated[i]=revision;return world[i]=p;
        }
        public bool Find(Vector3 origin,Vector3 normal,out Vector3 contact){
            float best=float.NegativeInfinity;
            var ray=new Ray(origin-normal*.115f,normal);
            for(int layer=0;layer<layers.Length;layer++){
                if(layer<4 && ((layer>=2)!=outfit.Garters) || layer==4&&!outfit.MainSkirtVisible || layer==5&&!outfit.ApronVisible)continue;
                foreach(var patch in layers[layer]){
                if(patch.revision!=revision){
                    var bounds=new Bounds(Vertex(patch.vertices[0],layer),Vector3.zero);
                    foreach(int index in patch.vertices)bounds.Encapsulate(Vertex(index,layer));
                    bounds.Expand(.0001f);patch.bounds=bounds;patch.revision=revision;
                }
                if(!patch.bounds.IntersectRay(ray,out float enter)||enter>.535f)continue;
                var tris=patch.triangles;bool vertical=normal==Vector3.up;
                for(int i=0;i<tris.Length;i+=3){
                    var a=world[tris[i]];var b=world[tris[i+1]];var c=world[tris[i+2]];
                    var ab=b-a;var ac=c-a;var rel=origin-a;
                    if(vertical && ((rel.x<0 && origin.x<b.x && origin.x<c.x)||(rel.x>0 && origin.x>b.x && origin.x>c.x)||
                        (rel.z<0 && origin.z<b.z && origin.z<c.z)||(rel.z>0 && origin.z>b.z && origin.z>c.z)))continue;
                    var h=Vector3.Cross(normal,ac);float det=Vector3.Dot(ab,h);
                    if(Mathf.Abs(det)<.00000005f)continue;
                    float u=Vector3.Dot(rel,h)/det;if(u<0||u>1)continue;
                    var q=Vector3.Cross(rel,ab);float v=Vector3.Dot(normal,q)/det;if(v<0||u+v>1)continue;
                    float dist=Vector3.Dot(ac,q)/det;
                    if(dist<.42f && dist>-.115f && dist>best)best=dist;
                }
                }
            }
            contact=origin+normal*(float.IsNegativeInfinity(best)?0:best);
            return !float.IsNegativeInfinity(best);
        }
    }
}

