using System.Collections.Generic;
using UnityEngine;
namespace MintUnityFull {
 // Sparse CPU skinning of body contact regions only. Hair, hems and dangling
 // feet must not move the support plane. No BakeMesh/GPU readback at runtime.
 public sealed class SupportContact {
  struct Probe {public Vector3 point;public BoneWeight weight;public int groups;}
  readonly Transform[] bones;readonly Matrix4x4[] bind,world;readonly int[] used;readonly Probe[] probes;
  public int ProbeCount {get{return probes.Length;}}
  public Vector3 Heights {get;private set;}
  public float ProjectedProneOffset {get;private set;}
  public float PronePelvisRise {get;private set;}
  public SupportContact(SkinnedMeshRenderer skin,SupportContactData data=null){
   if(!data)data=Resources.Load<SupportContactData>("MintSupportContact");if(!data)throw new System.InvalidOperationException("Support contacts are not packaged");
   bones=skin.bones;bind=data.bindposes;world=new Matrix4x4[bones.Length];if(bones.Length!=data.boneNames.Length)throw new System.InvalidOperationException("Support bone mapping changed");for(int i=0;i<bones.Length;i++)if(bones[i].name!=data.boneNames[i])throw new System.InvalidOperationException("Support bone order changed");
   var selected=new List<Probe>();var indices=new HashSet<int>();
   for(int index=0;index<data.points.Length;index++){
    var weight=data.weights[index];var w=new BoneWeight{boneIndex0=data.boneIndices[index*4],boneIndex1=data.boneIndices[index*4+1],boneIndex2=data.boneIndices[index*4+2],boneIndex3=data.boneIndices[index*4+3],weight0=weight.x,weight1=weight.y,weight2=weight.z,weight3=weight.w};
    selected.Add(new Probe{point=data.points[index],weight=w,groups=data.groups[index]});
    if(w.weight0>0)indices.Add(w.boneIndex0);if(w.weight1>0)indices.Add(w.boneIndex1);if(w.weight2>0)indices.Add(w.boneIndex2);if(w.weight3>0)indices.Add(w.boneIndex3);
   }
   probes=selected.ToArray();used=new int[indices.Count];indices.CopyTo(used);
  }
  public static Vector3 Weights(int pose){return pose==1||pose==3||pose==4||MotionLibraryV2.IsCrossSeat(pose)||pose==MotionLibraryV2.WSeatPose||MotionLibraryV2.IsFittedSeat(pose)?Vector3.right:MotionLibraryV2.IsProne(pose)?Vector3.up:pose==5?Vector3.forward:Vector3.zero;}
  public Vector3 Measure(Vector3 weights){return Measure(weights,0,0,out _,out _);}
  Vector3 Measure(Vector3 weights,float pitch,float yaw,out float projectedOffset,out float pelvisRise){
   foreach(int index in used)world[index]=bones[index].localToWorldMatrix*bind[index];
   var minimum=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);
   int mask=(weights.x>0?1:0)|(weights.y>0?2:0)|(weights.z>0?4:0);
   float projectedMin=float.PositiveInfinity,pelvisMin=float.PositiveInfinity,cos=Mathf.Cos(pitch*Mathf.Deg2Rad),sin=Mathf.Sin(pitch*Mathf.Deg2Rad);
   var up=pitch>0?new Vector3(-sin*Mathf.Sin(yaw*Mathf.Deg2Rad),cos,-sin*Mathf.Cos(yaw*Mathf.Deg2Rad)):Vector3.up;
   if(pitch>0)mask|=2;
   foreach(var p in probes){int groups=p.groups&mask;if(groups==0)continue;var w=p.weight;
    var point=world[w.boneIndex0].MultiplyPoint3x4(p.point)*w.weight0;
    if(w.weight1>0)point+=world[w.boneIndex1].MultiplyPoint3x4(p.point)*w.weight1;
    if(w.weight2>0)point+=world[w.boneIndex2].MultiplyPoint3x4(p.point)*w.weight2;
    if(w.weight3>0)point+=world[w.boneIndex3].MultiplyPoint3x4(p.point)*w.weight3;
    float y=point.y;
    if(pitch>0&&(groups&2)!=0){
     float height=Vector3.Dot(point,up);
     projectedMin=Mathf.Min(projectedMin,height);
     if((p.groups&1)!=0)pelvisMin=Mathf.Min(pelvisMin,height);
    }
    if((groups&1)!=0)minimum.x=Mathf.Min(minimum.x,y);if((groups&2)!=0)minimum.y=Mathf.Min(minimum.y,y);if((groups&4)!=0)minimum.z=Mathf.Min(minimum.z,y);
   }
   projectedOffset=pitch>0&&!float.IsInfinity(projectedMin)?projectedMin-minimum.y*cos:0;
   pelvisRise=float.IsInfinity(pelvisMin)?0:pelvisMin-projectedMin;
   if(float.IsInfinity(minimum.x))minimum.x=0;if(float.IsInfinity(minimum.y))minimum.y=0;if(float.IsInfinity(minimum.z))minimum.z=0;Heights=minimum;return minimum;
  }
  public float Correction(Vector3 weights,float pitch=0,float yaw=0){
   ProjectedProneOffset=PronePelvisRise=0;if(weights.sqrMagnitude<.0000001f&&pitch<=0)return 0;
   var heights=Measure(weights,pitch,yaw,out float projectedOffset,out float pelvisRise);
   ProjectedProneOffset=projectedOffset;PronePelvisRise=pelvisRise;
   return -Vector3.Dot(heights,weights);
  }
 }
}
