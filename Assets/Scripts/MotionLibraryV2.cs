using System;
using System.Collections.Generic;
using UnityEngine;
namespace MintUnityFull {
 [CreateAssetMenu(menuName="Mint/Motion library v2")]
 public sealed class MotionLibraryV2:ScriptableObject {
  public Avatar avatar;
  public AnimationClip[] standingGestures;
  public const string HandBehindHead="HandBehindHead", LeanIn="LeanIn", ShoulderLook="ShoulderLook";
  internal static bool IsPortraitGesture(string name)=>name==HandBehindHead||name==LeanIn||name==ShoulderLook;
  internal static float GestureEnvelope(float phase)=>Mathf.SmoothStep(0,1,phase/.27f)*(1-Mathf.SmoothStep(0,1,(phase-.68f)/.32f));
  public AnimationClip fittedWSeat;
  public SupportContactData supportContacts;
  [NonSerialized] public AnimationClip[] clips;
  public AnimationClip[] mintClips, restoredClips, seatedClips;
  public const int FrontPronePose=9, AngledPronePose=10, RearPronePose=11;
  public const string FrontProneClip="FrontProne", AngledProneClip="AngledProne", RearProneClip="RearProne";
  public const float ProneCameraPitch=14f, RearPronePitch=3f;
  public static bool IsProne(int p)=>p==2||p>=FrontPronePose&&p<=RearPronePose;
  public static bool IsLying(int p)=>p==5||IsProne(p);
  public static int InteractionCount(int p)=>p==3||p==4?7:p==5?5:0;
  public static string InteractionClip(int p,int index)=>"M_"+((p==3?1:p==4?9:32)+index).ToString("00");
  static AssetBundle bundle;static AnimationClip[] loaded;
  public float standingOffset,sittingOffset,lyingOffset;
  public string sourceSha256;
  public void EnsureLoaded(){if(clips!=null&&clips.Length>0)return;if(loaded==null){bundle=AssetBundle.LoadFromFile(System.IO.Path.Combine(Application.streamingAssetsPath,"mint-motion-v2.bundle"));if(!bundle)throw new System.IO.IOException("Motion bundle could not be loaded");loaded=bundle.LoadAllAssets<AnimationClip>();Array.Sort(loaded,(a,b)=>string.CompareOrdinal(a.name,b.name));if(loaded.Length!=29)throw new System.IO.InvalidDataException("Motion bundle incomplete");}clips=loaded;}
  public AnimationClip Find(string name){
   if(IsPortraitGesture(name)&&standingGestures!=null)
    foreach(var gesture in standingGestures)if(gesture&&gesture.name==name)return gesture;
   int seated=FittedPose(name);
   if(seated>=0)return seatedClips[seated-HeelSitPose];
   if(name==AngledProneClip)name=FrontProneClip;if(name==RearProneClip)name="B5";if(restoredClips!=null)foreach(var c in restoredClips)if(c&&c.name==name)return c;EnsureLoaded();foreach(var c in clips)if(c.name==name)return c;if(mintClips!=null)foreach(var c in mintClips)if(c.name==name)return c;throw new ArgumentException("Unknown motion "+name);}
  public float Offset(int pose){return pose==RearPronePose?lyingOffset:pose>=3?0:pose==2?lyingOffset:pose==1?sittingOffset:standingOffset;}
  public static float Category(int pose){return pose==0?0:IsLying(pose)?2:1;}
  public static float Anchor(int pose){return pose==0?.88f:IsLying(pose)?.69f:.55f;}
  public const int FrontCrossSeatPose=6,SideCrossSeatPose=7;
  public const string FrontCrossSeatClip="CrossSeatFront",SideCrossSeatClip="CrossSeatSide";
  public static bool IsCrossSeat(int pose)=>pose==FrontCrossSeatPose||pose==SideCrossSeatPose;
  public static bool IsCrossSeat(string name)=>name==FrontCrossSeatClip||name==SideCrossSeatClip;
  public const int WSeatPose=8;
  public const string WSeatClip="WSeat";
  public const int HeelSitPose=12, HandsTogetherPose=13, LegUpPose=14;
  public const string HeelSitClip="HeelSit", HandsTogetherClip="HandsTogether", LegUpClip="LegUp";
  public const int PoseCount=LegUpPose+1;
  internal static bool IsFittedSeat(int pose)=>pose>=HeelSitPose&&pose<=LegUpPose;
  internal static bool IsFittedSeat(string clip)=>clip==HeelSitClip||clip==HandsTogetherClip||clip==LegUpClip;
  internal static string FittedClip(int pose)=>pose switch {HeelSitPose=>HeelSitClip,HandsTogetherPose=>HandsTogetherClip,LegUpPose=>LegUpClip,_=>null};
  internal static int FittedPose(string clip)=>clip switch {HeelSitClip=>HeelSitPose,HandsTogetherClip=>HandsTogetherPose,LegUpClip=>LegUpPose,_=>-1};
  internal static int DrawRestPose()=>UnityEngine.Random.Range(1,PoseCount);
  internal static int DrawNextRestPose(int current,bool hasSeat,HashSet<string> disabled=null){
   if(disabled==null||disabled.Count==0){
    int next;
    do{next=DrawRestPose();}while(next==current||(!hasSeat&&IsAutomaticSeat(next)));
    return next;
   }
   var choices=new List<int>();
   for(int p=1;p<PoseCount;p++)
    if(p!=current&&(hasSeat||!IsAutomaticSeat(p))&&!disabled.Contains(RandomMotions.RestClips[p]))choices.Add(p);
   return choices.Count==0?-1:choices[UnityEngine.Random.Range(0,choices.Count)];
  }
  // The first three seats can also use a ledge without a special-seat contact.
  static readonly int[] SittingPoses={1,3,4,FrontCrossSeatPose,SideCrossSeatPose,WSeatPose,HeelSitPose,HandsTogetherPose,LegUpPose};
  internal static int RandomSittingPose(bool specialSeats,HashSet<string> disabled=null){
   int count=specialSeats?SittingPoses.Length:3;
   if(disabled==null||disabled.Count==0)return SittingPoses[UnityEngine.Random.Range(0,count)];
   var choices=new List<int>();
   for(int i=0;i<count;i++)if(!disabled.Contains(RandomMotions.RestClips[SittingPoses[i]]))choices.Add(SittingPoses[i]);
   return choices.Count==0?-1:choices[UnityEngine.Random.Range(0,choices.Count)];
  }
  internal const int LastOrdinarySeat=5;
  internal static bool IsOrdinarySeat(int pose)=>pose>=1&&pose<=LastOrdinarySeat||pose>=FrontPronePose&&pose<=RearPronePose;
  internal static bool IsAutomaticSeat(int pose)=>IsCrossSeat(pose)||pose==WSeatPose||IsFittedSeat(pose);
 }
}
