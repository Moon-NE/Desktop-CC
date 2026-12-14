using System;
using System.Collections.Generic;
using UnityEngine;
namespace MintUnityFull {
    public sealed class CrossSeatCalibration : ScriptableObject {
        [Serializable] public struct ContactVertex {
            public Vector3 rest;
            public Vector4 weights;
            public int sourceIndex,first,second,third,fourth;
        }
        [Serializable] public struct Fit {
            public Vector2 ankleY,solePitch;
            public Vector3 leftSole,rightSole,pelvisSole;
            public float sittingDrop;
            public ContactVertex[] pelvisPatch,leftKneePatch,rightKneePatch;
        }
        public Fit mint,keqing,lacrimosa,dafeiyu,columbina;
    }

    // A chair uses its original support vertices. Knees use a sphere around each joint,
    // and the pelvis uses a horizontal disk so the supporting skin can move with flexion.
    internal sealed class SeatContactPatch {
        readonly Transform[] bones;
        readonly Transform first,second;
        readonly Matrix4x4[] bind,world;
        readonly int[] used;
        readonly CrossSeatCalibration.ContactVertex[] vertices;
        readonly Vector3[] near;
        readonly float radiusSquared;
        readonly bool isChair,isPelvis;

        public SeatContactPatch(SkinnedMeshRenderer skin,SupportContactData contacts,CrossSeatCalibration.ContactVertex[] patch,Transform first,Transform second){
            bones=skin.bones;bind=contacts.bindposes;world=new Matrix4x4[bones.Length];
            this.first=first;this.second=second;
            isChair=first==null;isPelvis=second!=null;
            var arm=Array.Find(bones,b=>b.name=="左腕");var elbow=Array.Find(bones,b=>b.name=="左ひじ");
            float scale=Vector3.Distance(arm.position,elbow.position)/.215f;
            radiusSquared=(isPelvis?.0196f:.017f)*scale*scale;
            vertices=patch??Array.Empty<CrossSeatCalibration.ContactVertex>();near=new Vector3[vertices.Length];
            var indices=new HashSet<int>();
            foreach(var v in vertices){
                indices.Add(v.first);
                if(v.weights.y>0)indices.Add(v.second);
                if(v.weights.z>0)indices.Add(v.third);
                if(v.weights.w>0)indices.Add(v.fourth);
            }
            used=new int[indices.Count];indices.CopyTo(used);
        }

        public float ProjectedHeight(Vector3 up,float fallback){
            foreach(var i in used)world[i]=bones[i].localToWorldMatrix*bind[i];
            var center=isChair?Vector3.zero:isPelvis?(first.position+second.position)*.5f:first.position;
            float bottom=float.PositiveInfinity,lowestProjected=float.PositiveInfinity;int count=0;
            foreach(var v in vertices){
                var p=world[v.first].MultiplyPoint3x4(v.rest)*v.weights.x;
                if(v.weights.y>0)p+=world[v.second].MultiplyPoint3x4(v.rest)*v.weights.y;
                if(v.weights.z>0)p+=world[v.third].MultiplyPoint3x4(v.rest)*v.weights.z;
                if(v.weights.w>0)p+=world[v.fourth].MultiplyPoint3x4(v.rest)*v.weights.w;
                if(isChair){lowestProjected=Mathf.Min(lowestProjected,Vector3.Dot(up,p));continue;}
                var delta=p-center;
                if(isPelvis)delta.y=0;
                if(delta.sqrMagnitude>=radiusSquared)continue;
                near[count++]=p;bottom=Mathf.Min(bottom,p.y);
            }
            if(isChair&&!float.IsInfinity(lowestProjected))return lowestProjected;
            if(count==0)return fallback;
            Vector3 sum=Vector3.zero;int touching=0;
            for(int i=0;i<count;i++)if(near[i].y<=bottom+.004f){sum+=near[i];touching++;}
            var contact=sum/touching;if(isPelvis)contact.y=bottom;
            return Vector3.Dot(up,contact);
        }
        public static SeatContactPatch FromChair(SkinnedMeshRenderer skin,SupportContactData data){
            var patch=new List<CrossSeatCalibration.ContactVertex>();
            for(int i=0;i<data.points.Length;i++)if((data.groups[i]&1)!=0){
                int baseIndex=i*4;
                patch.Add(new CrossSeatCalibration.ContactVertex{rest=data.points[i],weights=data.weights[i],
                    first=data.boneIndices[baseIndex],second=data.boneIndices[baseIndex+1],third=data.boneIndices[baseIndex+2],fourth=data.boneIndices[baseIndex+3]});
            }
            return new SeatContactPatch(skin,data,patch.ToArray(),null,null);
        }
    }
}
