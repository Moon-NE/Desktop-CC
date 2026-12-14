using System;
using System.IO;
using UnityEngine;

namespace MintUnityFull {
    // QA-only exporter, using editor-baked indices and the same material displacement
    // as the visible character. Does not require read/write-enabled release meshes.
    internal sealed class CrossSeatSurfaceVerification : IDisposable {
        struct Sample { public Vector3 p,n; public Color color; public Vector2 tag; }
        readonly SkinnedMeshRenderer skin;
        readonly Mesh baked=new Mesh();
        readonly ComputeShader shader;
        readonly int kernel;
        readonly int[] indices,sizes;
        readonly float[] garments;
        readonly Sample[] samples;
        readonly ComputeBuffer input,output;
        readonly BinaryWriter writer,joints;
        readonly Transform[] markers;
        readonly Vector3[] fitted;
        readonly byte[] bytes;
        readonly float[] xyz;
        readonly System.Collections.Generic.List<Vector3> vertices=new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector3> normals=new System.Collections.Generic.List<Vector3>();
        public int Frames {get;private set;}

        internal CrossSeatSurfaceVerification(SkinnedMeshRenderer skin,string role,string meta,string target,bool wSeat=false) {
            this.skin=skin;
            var rig=skin.bones;
            string[] anchorNames={"左腕","左ひじ","左手首","左足","左ひざ","左足首","右腕","右ひじ","右手首","右足","右ひざ","右足首"};
            markers=Array.ConvertAll(anchorNames,n=>Array.Find(rig,b=>b.name==n));
            joints=new BinaryWriter(File.Create(Path.Combine(target,role+"-joints.bin")));
            shader=Resources.Load<ComputeShader>("CrossSeatSurface");
            if(!shader)throw new InvalidDataException("Missing CrossSeatSurface shader");
            kernel=shader.FindKernel("PosedSurface");
            using(var r=new BinaryReader(File.OpenRead(Path.Combine(meta,role+(wSeat?".wtopology":".topology"))))) {
                if(r.ReadInt32()!=skin.sharedMesh.vertexCount)throw new InvalidDataException("Topology does not match player mesh: "+role);
                int count=r.ReadInt32(),numMaterials=r.ReadInt32();
                indices=new int[count];samples=new Sample[count];sizes=new int[numMaterials];garments=new float[numMaterials];
                for(int i=0;i<numMaterials;i++){sizes[i]=r.ReadInt32();r.ReadSingle();garments[i]=skin.sharedMaterials[i].GetFloat("_Garment");}
                for(int i=0;i<count;i++) {
                    indices[i]=r.ReadInt32();
                    samples[i].color=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    samples[i].tag=new Vector2(r.ReadSingle(),r.ReadSingle());
                }
                writer=new BinaryWriter(File.Create(Path.Combine(target,role+".bin")));
                writer.Write(count);
                r.BaseStream.CopyTo(writer.BaseStream);
            }
            if(!wSeat)File.Copy(Path.Combine(meta,role+"-bones.txt"),Path.Combine(target,role+"-bones.txt"),true);
            input=new ComputeBuffer(indices.Length,48);output=new ComputeBuffer(indices.Length,12);
            fitted=new Vector3[indices.Length];xyz=new float[indices.Length*3];bytes=new byte[indices.Length*12];
        }

        static readonly string[] Arrays={"_MintCapsuleA","_MintCapsuleB","_KeqingClothBasis","_KeqingLap"};
        static readonly string[] Vectors={"_KeqingHipA","_KeqingHipB","_SeatFacing","_CrossSeatOrigin"};
        static readonly string[] Floats={"_MintRaisedKnee","_MintFloor","_CrossSeatFit","_SeatSleeveFit","_CrossSeatWeight","_ChairSeatFit"};
        internal void Record() {
            skin.BakeMesh(baked);baked.GetVertices(vertices);baked.GetNormals(normals);
            var matrix=skin.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
            for(int i=0;i<samples.Length;i++) {
                int index=indices[i];
                samples[i].p=matrix.MultiplyPoint3x4(vertices[index]);
                samples[i].n=normalMatrix.MultiplyVector(normals[index]);
            }
            input.SetData(samples);
            shader.SetBuffer(kernel,"_In",input);shader.SetBuffer(kernel,"_Out",output);
            foreach(string name in Arrays) {var values=Shader.GetGlobalVectorArray(name);if(values!=null&&values.Length!=0)shader.SetVectorArray(name,values);}
            foreach(string name in Vectors)shader.SetVector(name,Shader.GetGlobalVector(name));
            foreach(string name in Floats)shader.SetFloat(name,Shader.GetGlobalFloat(name));
            int start=0;
            for(int i=0;i<sizes.Length;i++) {
                if(sizes[i]==0)continue;
                shader.SetInt("_Start",start);shader.SetInt("_Count",sizes[i]);shader.SetFloat("_Garment",garments[i]);
                shader.Dispatch(kernel,(sizes[i]+63)/64,1,1);start+=sizes[i];
            }
            output.GetData(fitted);
            for(int i=0;i<fitted.Length;i++){xyz[i*3]=fitted[i].x;xyz[i*3+1]=fitted[i].y;xyz[i*3+2]=fitted[i].z;}
            Buffer.BlockCopy(xyz,0,bytes,0,bytes.Length);writer.Write(bytes);foreach(var bone in markers){var p=bone.position;joints.Write(p.x);joints.Write(p.y);joints.Write(p.z);}Frames++;
        }

        public void Dispose(){writer.Dispose();joints.Dispose();input.Dispose();output.Dispose();UnityEngine.Object.Destroy(baked);}
    }
}
