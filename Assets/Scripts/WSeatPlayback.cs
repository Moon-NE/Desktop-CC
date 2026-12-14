using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace MintUnityFull {
 // The complete eight-second authored take includes its corrected garment, hair,
 // skin-deform and face tracks. The breathing loop occupies seconds 2.5 to 5.5.
 public sealed class WSeatPlayback {
  internal const float LowerTime=2.5f,IdleEnd=5.5f,Duration=8f,BridgeTime=1.95f;
  internal const float ViewYaw=34f,SeatedPitch=8f;
  sealed class Track {
   public string name;public int kind;public ushort[] ticks;public Vector4[] values;
   public Vector4 At(float tick){
    int hi=ticks.Length-1;if(hi==0||tick<=ticks[0])return values[0];if(tick>=ticks[hi])return values[hi];
    int lo=0;while(hi-lo>1){int mid=(lo+hi)>>1;if(ticks[mid]<=tick)lo=mid;else hi=mid;}
    return Vector4.LerpUnclamped(values[lo],values[hi],(tick-ticks[lo])/(ticks[hi]-ticks[lo]));
   }
  }
  static readonly Track[][] cache=new Track[2][];
  static readonly Vector3[][] kneeContact=new Vector3[2][];
  static Track[] Load(bool keqing){
   int actor=keqing?1:0;if(cache[actor]!=null)return cache[actor];
   var blob=Resources.Load<TextAsset>(keqing?"KeqingWSeat":"MintWSeat");
   if(!blob)throw new InvalidDataException("W-sitting motion missing");
   using(var memory=new MemoryStream(blob.bytes,false))
   using(var zipped=new GZipStream(memory,CompressionMode.Decompress))
   using(var reader=new BinaryReader(zipped,Encoding.UTF8)){
    if(Encoding.ASCII.GetString(reader.ReadBytes(4))!="WST2")throw new InvalidDataException("Unknown W-sitting motion");
    var tracks=new Track[reader.ReadInt32()];
    for(int i=0;i<tracks.Length;i++){
     int nameSize=reader.ReadUInt16(),kind=reader.ReadByte(),count=reader.ReadUInt16();
     var track=new Track{name=Encoding.UTF8.GetString(reader.ReadBytes(nameSize)),kind=kind,ticks=new ushort[count],values=new Vector4[count]};
     for(int j=0;j<count;j++){
      track.ticks[j]=reader.ReadUInt16();var v=new Vector4(reader.ReadSingle(),0,0,0);
      if(kind!=2){v.y=reader.ReadSingle();v.z=reader.ReadSingle();if(kind==1)v.w=reader.ReadSingle();}
      track.values[j]=v;
     }
     tracks[i]=track;
    }
    var contact=new Vector3[193];for(int j=0;j<contact.Length;j++)contact[j]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
    kneeContact[actor]=contact;cache[actor]=tracks;return tracks;
   }
  }
  readonly SkinnedMeshRenderer skin;
  readonly Transform neck,head;
  readonly WSeatSleeves sleeves;
  readonly bool keqing;
  readonly AnimationClip fittedClip;
  readonly GameObject model;
  readonly Dictionary<string,Transform> named;
  readonly Quaternion[] eyeBind=new Quaternion[2],eyeSource=new Quaternion[2];
  readonly Transform[] eyes=new Transform[2],ears=new Transform[8];
  readonly int[] faceIndices=new int[12];readonly float[] faceWeights;
  double reaction=-100;
  Track[] tracks;Transform[] bindings;int[] shapes;
  internal float GestureTime {get;private set;}
  public WSeatPlayback(Transform[] bones,SkinnedMeshRenderer renderer,bool second, AnimationClip fitted=null){
   fittedClip=fitted;model=bones[0].gameObject;
   skin=renderer;keqing=second;named=new Dictionary<string,Transform>(bones.Length);foreach(var t in bones)named[t.name]=t;
   neck=named["首"];head=named["頭"];
   if(!keqing)sleeves=new WSeatSleeves(named);
   for(int i=0;i<2;i++){
    eyes[i]=named[i==0?"左目":"右目"];eyeBind[i]=eyes[i].rotation;
    if(!keqing)for(int j=0;j<4;j++)named.TryGetValue("Bn_"+(i==0?"l":"r")+"_"+(j<2?"ear":"earA")+"_"+(j%2+1).ToString("000"),out ears[i*4+j]);
   }
   string[] morph={"口角上げ","刻晴_浅笑","にこり","真面目","怒り目","照れ","笑い","まばたき","びっくり","上","眼角上","上左"};
   faceWeights=new float[skin.sharedMesh.blendShapeCount];
   for(int i=0;i<morph.Length;i++)faceIndices[i]=skin.sharedMesh.GetBlendShapeIndex(morph[i]);
  }
  internal Vector3 KneeOffset(float seconds){
   var contact=kneeContact[keqing?1:0];float frame=Mathf.Clamp(seconds*24,0,192);int i=(int)frame;
   return contact==null?Vector3.down*(keqing?.038f:.031f):Vector3.Lerp(contact[i],contact[Mathf.Min(i+1,192)],frame-i);
  }
  public void Sample(float seconds,double clock,float amount){
   if(fittedClip){fittedClip.SampleAnimation(model,seconds);return;}
   if(tracks==null){
    tracks=Load(keqing);bindings=new Transform[tracks.Length];shapes=new int[tracks.Length];
    for(int n=0;n<tracks.Length;n++){
     var t=tracks[n];if(t.kind==2)shapes[n]=skin.sharedMesh.GetBlendShapeIndex(t.name);
     else if(!named.TryGetValue(t.name,out bindings[n]))throw new InvalidDataException("Unbound W-sitting bone "+t.name);
    }
   }
   GestureTime=(float)(clock%1200.0);float tick=seconds*240;
   Array.Clear(faceWeights,0,faceWeights.Length);
   for(int n=0;n<tracks.Length;n++){
    var t=tracks[n];var v=t.At(tick);var bone=bindings[n];
    switch(t.kind){
     case 0:bone.localPosition=v;break;
     case 1:bone.localRotation=new Quaternion(v.x,v.y,v.z,v.w).normalized;break;
     case 2:if(shapes[n]>=0)faceWeights[shapes[n]]=v.x;break;
     case 3:bone.localScale=v;break;
    }
   }
   // Turn the chin back toward the lens while preserving the authored tilt and breathing.
   // The neck and skull share the turn; the eyes cover the remaining angle after framing.
   neck.rotation=Quaternion.AngleAxis(ViewYaw*.21f,Vector3.up)*neck.rotation;
   head.rotation=Quaternion.AngleAxis(ViewYaw*.40f,Vector3.up)*head.rotation;
   float blink=faceIndices[7]<0?0:faceWeights[faceIndices[7]];
   float open=1-Mathf.Clamp01(blink*.01f);
   float warmth=.5f+.5f*Mathf.Sin(GestureTime*1.25f);
   float phase=Mathf.Repeat(GestureTime+(keqing?.4f:0),5.8f);
   float smile=Pulse(phase-2.25f,1.12f);
   float response=Pulse((float)(clock-reaction),1.85f);
   smile=Mathf.Max(smile,response)*Mathf.Lerp(.65f,1,amount);
   SetFace(0,(keqing?42:49)+warmth*4+smile*15);
   SetFace(1,48+warmth*5+smile*18);
   SetFace(2,(keqing?27:47)+smile*12);
   SetFace(3,keqing?10:0);SetFace(4,0);
   SetFace(5,18+warmth*4+smile*8);
   SetFace(6,(2+smile*(keqing?28:24))*open);
   SetFace(8,(keqing?27:29)*(1-.65f*smile)*open);
   SetFace(9,(keqing?9:12)+smile*13);
   SetFace(10,(8+smile*3)*open);SetFace(11,keqing?5:0);
   for(int i=0;i<faceWeights.Length;i++)skin.SetBlendShapeWeight(i,faceWeights[i]);
   if(!keqing){
    sleeves.Settle(amount);
    for(int i=0;i<ears.Length;i++)if(ears[i]){
     int side=i<4?-1:1;float shift=i<4?0:.41f;
     float time=GestureTime+shift,earPhase=Mathf.Repeat(time,5.35f);
     float flick=earPhase<.8f?Mathf.Sin(earPhase/.8f*Mathf.PI)*Mathf.Sin(earPhase*13.8f):0;
     float gain=(i%4<2?1:.55f)*(i%2==0?1:.38f);
     float listen=2.6f*Mathf.Sin(1.9f*time)+6*Mathf.Sin(time*.72f);
     ears[i].localRotation*=Quaternion.Euler(gain*(listen+flick*14-response*8),gain*side*(2*Mathf.Sin(time)+flick*8),gain*side*(listen*.38f+flick*9+response*6));
    }
   }
  }
  static float Pulse(float age,float duration){
   if(age<=0||age>=duration)return 0;
   float value=Mathf.Sin(Mathf.PI*age/duration);return value*value;
  }
  internal void React(double now){reaction=now;}
  void SetFace(int slot,float value){int index=faceIndices[slot];if(index>=0)faceWeights[index]=value;}
  internal void EaseBridgeHem(float kneel){
   if(fittedClip||keqing||kneel<=.46f||kneel>=.70f)return;
   // The outside corners of the shirt brush the rising thighs midway
   // through the heel transfer. Lift only those terminal drape segments.
   float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.53f,kneel))*
      (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,.70f,kneel)));
   var clear=new Vector3(0,.005f,.003f)*release;
   named["Bn_l_qunA_001.011"].position+=clear;
   named["Bn_r_qunA_001.004"].position+=clear;
   named["Bn_r_qunA_004"].position+=clear;
  }
  internal void CaptureEyes(){for(int i=0;i<2;i++)eyeSource[i]=eyes[i].rotation;}
  internal void FaceLens(Vector3 lens,float weight){
   for(int i=0;i<2;i++){
    var eye=eyes[i];var start=eyeSource[i];var forward=start*Quaternion.Inverse(eyeBind[i])*Vector3.forward;
    var shift=Quaternion.FromToRotation(forward,lens-eye.position);
    eye.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.RotateTowards(Quaternion.identity,shift,20),weight)*start;
   }
  }
 }
}
