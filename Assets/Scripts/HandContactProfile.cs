using System;
using UnityEngine;

namespace MintUnityFull {
 public sealed class HandContactProfile : ScriptableObject {
  [Serializable] public sealed class Track {
   public string clip;
   public float[] left,right;
   public Vector2[] palmShift;
   public Vector3 PalmShift(float phase){
    if(palmShift==null||palmShift.Length==0)return Vector3.zero;
    float t=Mathf.Clamp01(phase)*(palmShift.Length-1);int i=(int)t;
    var shift=Vector2.Lerp(palmShift[i],palmShift[Mathf.Min(i+1,palmShift.Length-1)],t-i);
    return new Vector3(shift.x,0,shift.y);
   }
   // Surface clearance measured against the posed mesh at this clip phase.
   public float Sample(bool leftHand,float phase) {
    var keys=leftHand?left:right;
    float t=Mathf.Clamp01(phase)*(keys.Length-1);
    int a=Mathf.FloorToInt(t);
    return Mathf.Lerp(keys[a],keys[Mathf.Min(a+1,keys.Length-1)],t-a);
   }
  }
  public Track[] tracks;
  public Track Find(string clip) {return Array.Find(tracks,t=>t.clip==clip);}
 }
}
