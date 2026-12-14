using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace MintUnityFull {
 // Humanoid reference motions, with pose-continuous interruptions and one clock for all transitions.
 public sealed class MotionPlayerV2:IDisposable {
  readonly GameObject model;readonly MotionLibraryV2 library;readonly Animator animator;
  readonly PlayableGraph graph;AnimationClipPlayable playable,standingBasePlayable;readonly AnimationPlayableOutput output;
  readonly Transform[] transforms;readonly Vector3[] restPosition,restScale,sourcePosition;readonly Quaternion[] restRotation,sourceRotation,solvedRotation;
  float solvedAmount;
  readonly Transform hips,leftToe,rightToe;
  readonly Transform[] lowerBody;readonly Vector3[] lowerPosition;readonly Quaternion[] lowerRotation;
  readonly System.Random random=new System.Random();
  readonly MintRigV2 rig;AnimationClip clip;double started,blendStarted;float blendSeconds,offset,sourceOffset,viewPose,sourceViewPose,viewAnchor,sourceAnchor,playbackSpeed=1;
  readonly MouseGaze gaze;
  readonly CrossSeatMotion crossSeat;
  readonly WSeatPlayback wSeat;
  readonly LacrimosaRig lacrimosa;
  readonly WSeatBridge wBridge;
  readonly SkinnedMeshRenderer skin;
  readonly Vector3[] sitPosition;
  readonly Quaternion[] sitRotation;
  readonly float[] sitFace,sourceFace;
  readonly Transform leftKnee,rightKnee;
  float wSample,sourceWTime,sourceWWeight,sourceWAmount;
  float chairFit,sourceChairFit;
  bool wStage,fromW;
  int kneelApproachPose=-1;
  string kneelApproachClip;
  float kneelApproachTime;
  internal float WSeatWeight {get;private set;}
  internal float WSeatAmount {get;private set;}
  internal void FinishWSeat(Vector3 lens){if(WSeatWeight>0)wSeat.FaceLens(lens,WSeatWeight);}
  readonly SeatContactPatch pelvisContact,leftKneeContact,rightKneeContact,chairContact;
  float sourceWProjection,sourceFittedSupport,fittedSupport;
  readonly Camera modelCamera;
  float crossWeight,crossSide,sourceCrossWeight,sourceCrossSide,baseSitTime,baseSitStart;
  bool crossStage,enteringFromSit;
  Vector3 sourceRootPosition;
  Quaternion sourceRootRotation;
  double crossEpoch;
  internal float CrossSeatWeight=>crossWeight;
  internal float CrossSeatSide=>crossSide;
  // Seat the measured underside of the pelvis on the desktop edge. A forward
  // shoe projects lower than the hips in a tilted view and may overhang the edge.
  internal float TaskbarRestOffset {get;private set;}
  float sourceLedge,sourceFittedKneel,fittedKneel;
  internal float SupportProjection{get{
   if(WSeatWeight>0){
    if(!wStage&&fromW)return Mathf.Lerp(sourceWProjection,0,BlendAmount);
    var wUp=CameraRotation*Vector3.up;
    float settle=Ease((WSeatAmount-.65f)/.32f);
    float pelvis=pelvisContact.ProjectedHeight(wUp,0);
    if(settle==1)return pelvis;
    float ontoKnees=Ease((WSeatWeight-.18f)/.40f);
    var knee=(leftKnee.position+rightKnee.position)*.5f+wSeat.KneeOffset(wSample);
    float kneeHeight=Vector3.Dot(wUp,knee);
    if(ontoKnees>0){
     kneeHeight=(leftKneeContact.ProjectedHeight(wUp,kneeHeight)+rightKneeContact.ProjectedHeight(wUp,kneeHeight))*.5f;
    }
    // The feet initially hang over the edge. Let the hips carry the weight
    // until the knees swing up, then let the knees support the descent.
    float ontoPelvis=Ease(WSeatWeight/.13f);
    float chair=ontoPelvis<1?Mathf.Lerp(chairContact.ProjectedHeight(wUp,0),pelvis,ontoPelvis):pelvis;
    float kneeling=Mathf.Lerp(chair,kneeHeight,ontoKnees);
    return Mathf.Lerp(kneeling,pelvis,settle);
   }
   if(fittedSupport>0){
    var upAxis=CameraRotation*Vector3.up;
    float height=pelvisContact.ProjectedHeight(upAxis,0);
    if(fittedKneel>0){
     float left=leftKneeContact.ProjectedHeight(upAxis,Vector3.Dot(upAxis,leftKnee.position));
     float right=rightKneeContact.ProjectedHeight(upAxis,Vector3.Dot(upAxis,rightKnee.position));
     height=Mathf.Lerp(height,Mathf.Min(left,right),fittedKneel);
    }
    return height*fittedSupport;
   }
   if(crossWeight<=0)return 0;
   var up=CameraRotation*Vector3.up;
   float settled=crossSeat.ProjectedPelvisHeight(up);
   if(crossWeight>=1)return settled;
   float moving=pelvisContact.ProjectedHeight(up,settled);
   // B1 keeps its original chair contact at the first frame. Transfer onto the
   // deforming underside early as the thighs rotate, then into the seated idle.
   float support=Mathf.Lerp(0,moving,Ease(crossWeight/.20f));
   return Mathf.Lerp(support,settled,Ease((crossWeight-.90f)/.10f));
  }}
  internal void FinishCrossSeat(Vector3 lens){if(crossWeight>0)crossSeat.Finish(lens,crossWeight);}
  readonly SupportContact contact;readonly Action alignSupport;Vector3 contactWeight,sourceContactWeight;float sampledOffset;
  public SupportContact Contact {get{return contact;}}
  public Vector3 ContactWeights {get{return contactWeight;}}
  int pose,desiredPose,queuedPose=-1;string mode="arrival",standingIdle="A3";bool exiting,wasDragging;string lastRandom="";float sourceCanvasSpan=1;
  internal HashSet<string> DisabledMotions {get;set;}=new HashSet<string>();
  double previewUntil;
  readonly Queue<string> standingActionCycle=new Queue<string>();
  string lastStandingAction;
  internal void ResetMotionChoices(){standingCycle.Clear();standingActionCycle.Clear();}
  string DrawCycle(Queue<string> cycle,string[] pool,string previous){
   if(cycle.Count==0){
    var choices=Array.FindAll(pool,name=>!DisabledMotions.Contains(name));
    if(choices.Length==0)return null;
    for(int i=choices.Length-1;i>0;i--){int j=random.Next(i+1);(choices[i],choices[j])=(choices[j],choices[i]);}
    if(choices.Length>1&&choices[0]==previous){int j=random.Next(1,choices.Length);(choices[0],choices[j])=(choices[j],choices[0]);}
    foreach(string choice in choices)cycle.Enqueue(choice);
   }
   return cycle.Dequeue();
  }
  readonly Queue<string> standingCycle=new Queue<string>();
  public string StandingIdle {get{return standingIdle;}}
  public GrabKind DragKind {get;private set;}
  public string ClipName {get;private set;}
  // Cross-seat and W-seat poses borrow B1. Keep the actual asset separate from the logical pose.
  string assetName;
  bool loop;
  public int Pose {get{return pose;}}
  public int DesiredPose {get{return desiredPose;}}
  public bool Busy {get{return mode!="idle";}}
  public bool ExitFinished {get;private set;}
  public bool IsExiting {get{return exiting;}}
  internal bool IsArriving => mode=="arrival";
  public float HeadFollowWeight {get{return exiting||mode=="arrival"||mode=="exit"?0:mode=="drag"?.45f:mode=="authoredChange"||MotionLibraryV2.IsLying(pose)?.6f:mode=="action"?.75f:1;}}
  public float SampleTime {get;private set;}
  internal float ClipDuration => clip.length;
  public float AnchorY {get{return viewAnchor;}}
  public float CameraPitch {get;private set;}
  public float CameraYaw {get;private set;}
  internal Quaternion CameraRotation => Quaternion.Euler(CameraPitch,180+CameraYaw,0);
  float sourceCameraPitch,sourceCameraYaw;
  public float CanvasSpan {get{float needed=clip!=null&&(assetName=="C1"||assetName=="C2")?1.6f:clip!=null&&(assetName=="F1"||assetName=="F2")?1.5f:clip!=null&&IsStandingGesture(assetName)?1.4f:1;return BlendAmount<1?Mathf.Max(needed,sourceCanvasSpan):needed;}}
  public int Revision {get;private set;}
  public MintRigV2 Rig {get{return rig;}}
  public float BlendAmount {get;private set;}=1;
  public MotionPlayerV2(GameObject target,SkinnedMeshRenderer skin,MotionLibraryV2 data,int initialPose,double now,bool enter,MouseGaze mouseGaze=null,Camera camera=null){
   this.skin=skin;
   gaze=mouseGaze;
   modelCamera=camera;
   model=target;library=data;library.EnsureLoaded();desiredPose=Mathf.Clamp(initialPose,0,MotionLibraryV2.PoseCount-1);pose=0;
   foreach(var old in model.GetComponentsInChildren<Animation>()){old.Stop();old.enabled=false;}
   animator=model.GetComponent<Animator>();if(!animator)animator=model.AddComponent<Animator>();
   animator.avatar=data.avatar;animator.runtimeAnimatorController=null;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
   transforms=model.GetComponentsInChildren<Transform>(true);
   foreach(var t in transforms){if(t.name=="腰")hips=t;else if(t.name=="左つま先")leftToe=t;else if(t.name=="右つま先")rightToe=t;else if(t.name=="左ひざ")leftKnee=t;else if(t.name=="右ひざ")rightKnee=t;}
   var legs=new List<Transform>();foreach(var t in transforms)if(t==hips||t.name=="左足"||t.name=="右足"||t.name=="左ひざ"||t.name=="右ひざ"||t.name=="左足首"||t.name=="右足首"||t.name=="左つま先"||t.name=="右つま先")legs.Add(t);
   lowerBody=legs.ToArray();jumpRotations=new Quaternion[lowerBody.Length];lowerPosition=new Vector3[lowerBody.Length];lowerRotation=new Quaternion[lowerBody.Length];
   int n=transforms.Length;restPosition=new Vector3[n];restScale=new Vector3[n];restRotation=new Quaternion[n];sourcePosition=new Vector3[n];sourceRotation=new Quaternion[n];solvedRotation=new Quaternion[n];
   for(int i=0;i<n;i++){restPosition[i]=transforms[i].localPosition;restRotation[i]=transforms[i].localRotation;restScale[i]=transforms[i].localScale;}
   sitPosition=new Vector3[n];sitRotation=new Quaternion[n];sitFace=new float[skin.sharedMesh.blendShapeCount];sourceFace=new float[sitFace.Length];
   lacrimosa=model.GetComponent<LacrimosaRig>();
   if(lacrimosa)lacrimosa.Bind(transforms,skin);
   bool keqing=data.supportContacts&&!lacrimosa;
   wSeat=new WSeatPlayback(transforms,skin,keqing,data.fittedWSeat);wBridge=new WSeatBridge(model,skin,keqing);
   rig=new MintRigV2(model,skin,keqing);contact=new SupportContact(skin,data.supportContacts);alignSupport=AlignSupport;
   crossSeat=new CrossSeatMotion(model,skin,rig,keqing);
   var crossFit=Resources.Load<CrossSeatCalibration>("CrossSeatCalibration");
   var contacts=data.supportContacts?data.supportContacts:Resources.Load<SupportContactData>("MintSupportContact");
   var fit=model.GetComponent<ColumbinaOutfit>()?crossFit.columbina:model.GetComponent<DafeiyuOutfit>()?crossFit.dafeiyu:lacrimosa?crossFit.lacrimosa:keqing?crossFit.keqing:crossFit.mint;var bones=skin.bones;
   pelvisContact=new SeatContactPatch(skin,contacts,fit.pelvisPatch,Array.Find(bones,b=>b.name=="左足"),Array.Find(bones,b=>b.name=="右足"));
   leftKneeContact=new SeatContactPatch(skin,contacts,fit.leftKneePatch,leftKnee,null);
   rightKneeContact=new SeatContactPatch(skin,contacts,fit.rightKneePatch,rightKnee,null);
   chairContact=SeatContactPatch.FromChair(skin,contacts);
   graph=PlayableGraph.Create("Mint v2 motion");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);output=AnimationPlayableOutput.Create(graph,"Body",animator);
   offset=data.standingOffset;viewPose=0;viewAnchor=.88f;Switch(enter?"F2":Idle(desiredPose),now,0,enter?"arrival":"idle",enter?0:desiredPose);
   if(!enter)pose=desiredPose;
   graph.Play();Evaluate(now,0,Vector2.zero);
  }
  string Idle(int p)=>p==0?standingIdle:RandomMotions.RestClips[p];
  internal bool PreviewMotion(string name,double now){
   if(exiting||wasDragging)return false;
   int target=FullPet.PoseForClip(name);
   queuedPose=-1;
   bool gesture=Array.IndexOf(RandomMotions.Gestures[target],name)>=0;
   if(gesture)rig.React(now);
   Switch(name,now,.4f,"preview",target);
   previewUntil=now+(gesture?clip.length:target==MotionLibraryV2.WSeatPose?WSeatPlayback.BridgeTime+WSeatPlayback.LowerTime+2:3.5);
   return true;
  }
  public bool Stroke(double now){
   if(Busy||exiting)return false;rig.React(now);
   if(pose==MotionLibraryV2.WSeatPose)wSeat.React(now);
   // Desktop Mate's CharaData maps strokedStandingAnim to D1, sitting to D2,
   // both with a 0.4 s crossfade. Other Mint rest poses keep their support contact.
   if(pose==0||pose==1)Switch(pose==0?"D1":"D2",now,.4f,"action",pose);else Revision++;
   return true;
  }
  public bool ChangeStandingIdle(double now){
   if(Busy||exiting||pose!=0)return false;
   var next=DrawCycle(standingCycle,RandomMotions.StandingIdles,standingIdle);
   if(next==null||next==standingIdle)return false;
   standingIdle=next;Switch(standingIdle,now,.85f,"changing",0);return true;
  }
  bool IsStandingGesture(string name)=>name=="H1"||lacrimosa&&name=="H1_includeEmo";
  static float Ease(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(t*6-15)+10);}
  void Switch(string name,double now,float blend,string nextMode,int targetPose){
   if(WSeatWeight>0)sourceWProjection=SupportProjection;
   gaze?.Restore();
   enteringFromSit=ClipName=="B1"&&name==MotionLibraryV2.FrontCrossSeatClip&&crossWeight==0&&blend>0;
   // Springs continue across the blend; do not bake the previous spring offset
   // into the captured source pose and then apply it a second time.
   bool keepRenderedSit=enteringFromSit||(ClipName=="B1"&&name==MotionLibraryV2.WSeatClip&&blend>0);
   rig?.RestoreChestPose();
   if(crossWeight==0&&WSeatWeight==0&&!keepRenderedSit)rig?.RestoreStrandPose();
   // Capture the actually displayed pose, including an interrupted blend, to prevent a pop.
   for(int i=1;i<transforms.Length;i++){sourcePosition[i]=transforms[i].localPosition;sourceRotation[i]=transforms[i].localRotation;}
   solvedAmount=0;
   sourceRootPosition=model.transform.localPosition;sourceRootRotation=model.transform.localRotation;

   sourceChairFit=chairFit;
   fromW=WSeatWeight>0;
   sourceWTime=wSample;sourceWWeight=WSeatWeight;sourceWAmount=WSeatAmount;
   bool wTarget=name==MotionLibraryV2.WSeatClip;
   wStage=wTarget||(fromW&&name=="B1"&&nextMode=="changing");
   if(fromW||wTarget)for(int i=0;i<sourceFace.Length;i++)sourceFace[i]=skin.GetBlendShapeWeight(i);
   bool crossTarget=MotionLibraryV2.IsCrossSeat(name);
   bool continueSit=(ClipName=="B1"||crossStage||fromW)&&(crossTarget||wTarget||name=="B1");
   kneelApproachPose=name=="B1"&&queuedPose==MotionLibraryV2.WSeatPose&&(pose==0||pose==2)?pose:-1;
   if(kneelApproachPose>=0){kneelApproachClip=ClipName;kneelApproachTime=SampleTime;}
   baseSitStart=continueSit?baseSitTime:0;
   if(crossTarget&&!crossStage)crossEpoch=now;
   sourceCrossWeight=crossWeight;sourceCrossSide=crossSide;
   crossStage=crossTarget||(crossWeight>0&&name=="B1"&&nextMode=="changing");
   sourceFittedKneel=fittedKneel;sourceFittedSupport=fittedSupport;sourceLedge=TaskbarRestOffset;sourceCameraPitch=CameraPitch;sourceCameraYaw=CameraYaw;ClipName=name;
   sourceCanvasSpan=CanvasSpan;sourceOffset=offset;sourceContactWeight=contactWeight;sourceViewPose=viewPose;sourceAnchor=viewAnchor;
   clip=library.Find(crossTarget||wTarget?"B1":name);
   assetName=clip.name;
   loop=MotionLibraryV2.IsFittedSeat(assetName) || (!MotionLibraryV2.IsPortraitGesture(assetName) &&
    (clip.wrapMode==WrapMode.Loop || clip.isLooping || assetName==MotionLibraryV2.FrontProneClip || assetName=="M_00" || assetName=="M_08" || assetName=="M_27"));
   playbackSpeed=nextMode=="authoredChange"?clip.length/3.5f:1;
   if(playable.IsValid())graph.DestroyPlayable(playable);
   if(standingBasePlayable.IsValid())graph.DestroyPlayable(standingBasePlayable);
   animator.enabled=clip.humanMotion;
   if(clip.humanMotion){playable=AnimationClipPlayable.Create(graph,clip);playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);playable.SetSpeed(0);output.SetSourcePlayable(playable);}else output.SetSourcePlayable(Playable.Null);
   if(IsStandingGesture(name)){standingBasePlayable=AnimationClipPlayable.Create(graph,library.Find(standingIdle));standingBasePlayable.SetApplyFootIK(false);standingBasePlayable.SetApplyPlayableIK(false);standingBasePlayable.SetSpeed(0);}
   started=blendStarted=now;blendSeconds=blend;BlendAmount=blend>0?0:1;mode=nextMode;pose=targetPose;Revision++;
  }
  string interruptedGesture;
  float liftedSample;
  bool liftedIdle;
  public void Tick(double now,bool dragging,GrabKind grab=GrabKind.Head){
   if(ExitFinished)return;
   if(!exiting&&dragging!=wasDragging){
    wasDragging=dragging;
    if(dragging){
     interruptedGesture=mode=="action"&&pose==desiredPose?ClipName:null;
     liftedIdle=ClipName==Idle(pose)&&pose==desiredPose;
     liftedSample=SampleTime;DragKind=grab;queuedPose=-1;rig.React(now);
     Switch(grab==GrabKind.Head?"C2":"C1",now,.4f,"drag",pose);
    }else{
     bool samePose=pose==desiredPose;
     queuedPose=-1;
     if(samePose&&interruptedGesture!=null){
      Switch(interruptedGesture,now,.45f,"action",pose);started=now-liftedSample;
     }else if(MotionLibraryV2.IsCrossSeat(desiredPose)||desiredPose==MotionLibraryV2.WSeatPose){
      queuedPose=desiredPose;Switch("B1",now,.65f,"changing",1);
     }else{
      Switch(Idle(desiredPose),now,.65f,"changing",desiredPose);
      if(samePose&&liftedIdle)started=now-liftedSample;
     }
     interruptedGesture=null;liftedIdle=false;
    }
   }
   double age=now-started;
   if(mode=="preview"&&now>=previewUntil){
    Switch(Idle(desiredPose),now,desiredPose==MotionLibraryV2.WSeatPose?WSeatPlayback.BridgeTime+WSeatPlayback.LowerTime:.55f,"changing",desiredPose);
   }else if(mode=="arrival"&&age>=clip.length){Switch("A3",now,.22f,"changing",0);}
   else if(mode=="authoredChange"&&age>=clip.length/playbackSpeed){Switch(Idle(pose),now,.38f,"changing",pose);}
   else if(mode=="changing"&&now-blendStarted>=Math.Max(blendSeconds,.1f)){
    // Tick precedes Evaluate. Sample the endpoint before the next leg captures it;
    // otherwise the next seat turn can inherit the last fractional knee fold.
    if((crossStage||wStage)&&(queuedPose>=0||desiredPose!=pose||exiting)){
     rig.RestoreChestPose();
     EvaluateBody(now,0,Vector2.zero);
     if(lacrimosa)FinishLacrimosa(now,0);
    }
    mode="idle";Revision++;
    if(exiting)RoutePose(0,now);
    else if(queuedPose>=0||desiredPose!=pose){int next=queuedPose>=0?queuedPose:desiredPose;queuedPose=-1;ChangePose(next,now);}
   }else if(mode=="action"&&age>=clip.length-.04f){
    if(queuedPose>=0&&queuedPose!=pose){int next=queuedPose;queuedPose=-1;mode="idle";ChangePose(next,now);}
    else {queuedPose=-1;Switch(Idle(pose),now,.4f,"changing",pose);}
   // The original jump-out policy ends at 2 s; its clip contains an unused reset tail.
   }else if(mode=="exit"&&age>=Math.Min(2.0,clip.length)){ExitFinished=true;}
  }
  public void ChangePose(int next,double now){
   if(exiting)return;next=Mathf.Clamp(next,0,MotionLibraryV2.PoseCount-1);desiredPose=next;
   if(mode=="arrival"||mode=="action"||mode=="drag"||mode=="authoredChange"||
      mode=="changing"&&(crossStage||wStage||next==MotionLibraryV2.WSeatPose||queuedPose==MotionLibraryV2.WSeatPose||MotionLibraryV2.IsCrossSeat(next)||MotionLibraryV2.IsCrossSeat(queuedPose))){queuedPose=next;return;}
   if(next==pose&&mode=="idle")return;
   RoutePose(next,now);
  }
  void RoutePose(int destination,double now){
   int waypoint=destination;
   // Crossed legs unfold to the supported front sit before an existing route takes over.
   // Keep the requested final pose queued across every intermediate segment.
   if(pose==MotionLibraryV2.WSeatPose&&destination!=pose)waypoint=1;
   else if(pose==MotionLibraryV2.SideCrossSeatPose&&destination!=pose)waypoint=MotionLibraryV2.FrontCrossSeatPose;
   else if(pose==MotionLibraryV2.FrontCrossSeatPose&&!MotionLibraryV2.IsCrossSeat(destination))waypoint=1;
   else if(destination==MotionLibraryV2.WSeatPose&&pose!=1)waypoint=1;
   else if(MotionLibraryV2.IsCrossSeat(destination)&&!MotionLibraryV2.IsCrossSeat(pose))waypoint=pose==1?MotionLibraryV2.FrontCrossSeatPose:1;
   int next=waypoint;
   // Retain Mint's authored side-lying transitions; use sitting as the shared bridge.
   if(pose==5){next=waypoint==4?4:3;queuedPose=destination==next?-1:destination;Switch(next==4?"M_31":"M_30",now,.25f,"authoredChange",next);return;}
   if(MotionLibraryV2.IsProne(pose)&&!MotionLibraryV2.IsProne(waypoint)&&waypoint!=1)next=1;
   else if(MotionLibraryV2.IsProne(waypoint)&&!MotionLibraryV2.IsProne(pose)&&pose!=1)next=1;
   else if(waypoint==5&&pose!=3&&pose!=4)next=3;
   queuedPose=next==destination?-1:destination;
   if(waypoint==5&&(pose==3||pose==4)){Switch(pose==4?"M_29":"M_28",now,.25f,"authoredChange",5);return;}
   if(next==MotionLibraryV2.WSeatPose||pose==MotionLibraryV2.WSeatPose){Switch(Idle(next),now,WSeatPlayback.BridgeTime+WSeatPlayback.LowerTime,"changing",next);return;}
   if(MotionLibraryV2.IsCrossSeat(next)||MotionLibraryV2.IsCrossSeat(pose)){
    float duration=MotionLibraryV2.IsCrossSeat(pose)&&MotionLibraryV2.IsCrossSeat(next)?4.4f:2.6f;
    Switch(Idle(next),now,duration,"changing",next);return;
   }
   if(exiting&&next==0){Switch("F1",now,.45f,"exit",0);return;}
   Switch(Idle(next),now,MotionLibraryV2.IsProne(next)||MotionLibraryV2.IsProne(pose)?1.25f:next>=3||pose>=3?1.1f:.85f,"changing",next);
  }
  public bool RandomAction(double now){
   if(Busy||exiting)return false;
   var pool=RandomMotions.Gestures[pose];
   if(pool.Length==0){
    if(DisabledMotions.Contains(Idle(pose)))return false;
    rig.React(now);if(pose==MotionLibraryV2.WSeatPose)wSeat.React(now);
    Revision++;return true;
   }
   string next;
   if(pose==0){
    next=DrawCycle(standingActionCycle,pool,lastStandingAction);
    if(next==null)return false;
    lastStandingAction=next;
   }else{
    var choices=Array.FindAll(pool,name=>!DisabledMotions.Contains(name));
    if(choices.Length==0)return false;
    if(choices.Length>1)choices=Array.FindAll(choices,name=>name!=lastRandom);
    next=choices[random.Next(choices.Length)];
   }
   rig.React(now);
   lastRandom=next;
   Switch(next,now,pose>=3?.48f:.4f,"action",pose);return true;
  }
  public void Exit(double now){
   if(exiting)return;exiting=true;queuedPose=-1;wasDragging=false;
   if(mode=="changing"&&(crossStage||wStage)){desiredPose=0;return;}
   if(pose!=0&&mode!="drag")RoutePose(0,now);else Switch("F1",now,.35f,"exit",0);
  }
  public void Enter(int targetPose,double now){
   bool returning=ExitFinished;
   exiting=false;ExitFinished=false;wasDragging=false;queuedPose=-1;desiredPose=Mathf.Clamp(targetPose,0,MotionLibraryV2.PoseCount-1);
   Switch("F2",now,returning?.32f:0,"arrival",0);
  }
  // Spend more of the screen entrance on the visible arc. The original
  // begins with a long off-screen wind-up before crossing the edge very fast.
  static readonly AnimationCurve entranceTime=new AnimationCurve(
   new Keyframe(0,0,1.3f,1.3f),new Keyframe(.40f,.53f,1.1f,1.1f),
   new Keyframe(.62f,.68f,.72f,.72f),new Keyframe(1.11f,1.02f,.76f,.76f),
   new Keyframe(1.47f,1.34f,.97f,.97f),new Keyframe(1.90f,1.88f,1,1),
   new Keyframe(2.10f,2.10f,1,1));
  string jumpClip;
  readonly Quaternion[] jumpRotations;
  void SmoothJumpLegs(string name,float dt){
   if(name=="F1"||name=="F2"){
    for(int i=0;i<lowerBody.Length;i++){
     var joint=lowerBody[i];
     if(dt>0&&jumpClip==name)joint.localRotation=Quaternion.RotateTowards(jumpRotations[i],joint.localRotation,600f*dt);
     jumpRotations[i]=joint.localRotation;
    }
   }
   jumpClip=name;
  }
  public void Evaluate(double now,float dt,Vector2 dragVelocity){
   if(ExitFinished)return;
   rig.RestoreChestPose();
   EvaluateBody(now,dt,dragVelocity);
   rig.FinishTail(dt);
   rig.ApplyChestPhysics(now,dt,wasDragging?dragVelocity:Vector2.zero);
   if(lacrimosa)FinishLacrimosa(now,dt);
  }
  void FinishLacrimosa(double now,float dt){
   lacrimosa.Finish(now,dt,ClipName,rig,mode=="drag",WSeatWeight*WSeatAmount,Mathf.Max(fittedSupport,Mathf.Max(crossWeight,WSeatWeight*WSeatAmount)),BlendAmount,Mathf.Max(fittedKneel,Mathf.Max(crossWeight,WSeatWeight*WSeatAmount)));
  }
  void EvaluateBody(double now,float dt,Vector2 dragVelocity){
   gaze?.Restore();
   float t=(float)Math.Max(0,now-started)*playbackSpeed;
   float linear=blendSeconds<=0?1:Mathf.Clamp01((float)(now-blendStarted)/blendSeconds);
   float mix=Ease(linear);BlendAmount=mix;
   fittedSupport=Mathf.Lerp(sourceFittedSupport,MotionLibraryV2.IsFittedSeat(ClipName)?1:0,mix);
   fittedKneel=Mathf.Lerp(sourceFittedKneel,ClipName==MotionLibraryV2.HeelSitClip||ClipName==MotionLibraryV2.HandsTogetherClip?1:0,mix);
   bool crossTarget=MotionLibraryV2.IsCrossSeat(ClipName);
   crossWeight=crossStage?Mathf.Lerp(sourceCrossWeight,crossTarget?1:0,linear):0;
   crossSide=crossStage?Mathf.Lerp(sourceCrossSide,ClipName==MotionLibraryV2.SideCrossSeatClip?1:0,linear):0;
   if(crossWeight==0)crossSeat.Disable();
   if(assetName=="B1")baseSitTime=Mathf.Repeat(t+baseSitStart,clip.length);
   bool toW=ClipName==MotionLibraryV2.WSeatClip;
   // Fully sampled W and cross seats return before the normal ledge blend.
   // Do not carry the previous prone pose's taskbar lift into either case.
   if(wStage){
    float bridge=WSeatPlayback.BridgeTime,lower=WSeatPlayback.LowerTime;
    if(toW){
     float animation=blendSeconds>0?t-bridge:lower+t;
     WSeatWeight=blendSeconds>0?Ease(t/bridge):1;
     wSample=animation<lower?Mathf.Max(0,animation):lower+Mathf.Repeat(animation-lower,WSeatPlayback.IdleEnd-lower);
    }else{
     WSeatWeight=1-Ease((t-lower)/bridge);wSample=Mathf.Min(WSeatPlayback.Duration,WSeatPlayback.IdleEnd+t);
    }
    WSeatAmount=Ease((wSample-.08f)/(lower-.08f))*(1-Ease((wSample-WSeatPlayback.IdleEnd)/(lower-.08f)));
    if(WSeatWeight>=1){
     TaskbarRestOffset=0;
     model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
     wSeat.Sample(wSample,now,WSeatAmount);
     if(!toW&&t<.40f)BlendFromCapture(Ease(t/.40f),sourcePosition,sourceRotation,sourceFace,sourceRootPosition,sourceRootRotation);
     CameraPitch=Mathf.Lerp(13,WSeatPlayback.SeatedPitch,Ease((WSeatAmount-.12f)/.88f));CameraYaw=WSeatPlayback.ViewYaw;viewPose=1;viewAnchor=MotionLibraryV2.Anchor(MotionLibraryV2.WSeatPose);
     sampledOffset=offset=0;contactWeight=Vector3.right;SampleTime=wSample;
     FinishWFabric();SetChairFit(0);return;
    }
   }else{WSeatWeight=fromW?sourceWWeight*(1-mix):0;WSeatAmount=fromW?sourceWAmount*(1-mix):0;}
   SampleTime=assetName=="B1"?baseSitTime:loop?t%clip.length:Mathf.Min(t,Mathf.Max(0,clip.length-.0001f));
   if(assetName=="F2"&&SampleTime<2.10f)SampleTime=entranceTime.Evaluate(SampleTime);
   float crossTime=(float)(now-crossEpoch);
   if(crossWeight==1){
    TaskbarRestOffset=0;
    model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.identity;
    CameraPitch=12;CameraYaw=21*Ease(crossSide);offset=sampledOffset=0;
    viewPose=1;viewAnchor=MotionLibraryV2.Anchor(pose);contactWeight=Vector3.right;
    crossSeat.Sample(crossTime,crossSide,1,SeatLens());SampleTime=Mathf.Repeat(crossTime,4);SetChairFit(0);
    return;
   }
   // Clear previous secondary motion before evaluating the new humanoid sample.
   model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.identity;
   for(int i=1;i<transforms.Length;i++){transforms[i].SetLocalPositionAndRotation(restPosition[i],restRotation[i]);transforms[i].localScale=restScale[i];}
   float standingToeHeight=0;
   if(standingBasePlayable.IsValid()){
    standingBasePlayable.SetTime(t%library.Find(standingIdle).length);output.SetSourcePlayable(standingBasePlayable);graph.Evaluate(0);
    standingToeHeight=Mathf.Min(leftToe.position.y,rightToe.position.y);
    for(int i=0;i<lowerBody.Length;i++){lowerPosition[i]=lowerBody[i].localPosition;lowerRotation[i]=lowerBody[i].localRotation;}
   }
   if(clip.humanMotion){output.SetSourcePlayable(playable);playable.SetTime(SampleTime);graph.Evaluate(0);}else clip.SampleAnimation(model,SampleTime);
   bool front=assetName==MotionLibraryV2.FrontProneClip;
   bool angled=ClipName==MotionLibraryV2.AngledProneClip;
   bool rear=ClipName==MotionLibraryV2.RearProneClip;
   float rearYaw=lacrimosa?55:library.supportContacts?52:65;
   // These two characters have no tail. Carry the leisurely sway into the
   // supported torso so their hair and fabric follow while the elbows stay near the ledge.
   if(ClipName=="M_34"&&library.supportContacts){
    float wave=Mathf.Sin(SampleTime/clip.length*Mathf.PI*2);
    hips.rotation=Quaternion.AngleAxis(wave*(lacrimosa?3.5f:4.5f),Vector3.up)*hips.rotation;
   }
   SmoothJumpLegs(assetName,dt);
   if(angled)rig.AnglePronePose();
   if(rear)rig.LookOverShoulder(rearYaw);
   // Retain H1's playful upper-body gesture, but keep the selected standing
   // legs instead of its alarm-only crouch and below-screen root placement.
   if(standingBasePlayable.IsValid()){
    for(int i=0;i<lowerBody.Length;i++){lowerBody[i].localPosition=lowerPosition[i];lowerBody[i].localRotation=lowerRotation[i];}
    float supportHeight=library.supportContacts&&!lacrimosa?standingToeHeight:.025f-library.standingOffset;
    hips.position+=Vector3.up*(supportHeight-Mathf.Min(leftToe.position.y,rightToe.position.y));
   }
   // Solve hands and elbows in the destination pose. Solving against a mixture
   // of the two poses can make the elbow pole flip as a thigh passes the shoulder.
   bool mixSolvedPose=mix<1&&!crossStage&&!wStage&&!fromW;
   rig.SetContactPhase(assetName,SampleTime/clip.length,crossStage||wStage||mixSolvedPose?1:mix);
   float framing=mode=="authoredChange"?Ease(t/clip.length):mix;
   int framingPose=mode=="drag"?0:pose;
   CameraPitch=crossStage?12*Ease(crossWeight):Mathf.Lerp(sourceCameraPitch,angled?MotionLibraryV2.ProneCameraPitch:rear?MotionLibraryV2.RearPronePitch:MotionLibraryV2.IsFittedSeat(ClipName)?10:0,framing);
   CameraYaw=crossStage?21*Ease(crossSide)*Ease(crossWeight):Mathf.Lerp(sourceCameraYaw,rear?rearYaw:0,framing);
   offset=crossStage||wStage?library.Offset(1):Mathf.Lerp(sourceOffset,library.Offset(framingPose),framing);viewPose=Mathf.Lerp(sourceViewPose,MotionLibraryV2.Category(framingPose),framing);viewAnchor=Mathf.Lerp(sourceAnchor,MotionLibraryV2.Anchor(framingPose),framing);
   sampledOffset=offset;model.transform.localPosition=new Vector3(0,offset,0);
   var targetContact=SupportContact.Weights(framingPose);contactWeight=Vector3.Lerp(sourceContactWeight,targetContact,framing);
   // During a resting-pose change, the pelvis is the shared support while legs
   // lift or swing across the edge. Transfer back to the final contact region
   // only after the body has unfolded into its new pose.
   if(Vector3.Dot(sourceContactWeight,Vector3.one)>.999f&&Vector3.Dot(targetContact,Vector3.one)>.999f&&(sourceContactWeight-targetContact).sqrMagnitude>.0001f)
    contactWeight=framing<.5f?Vector3.Lerp(sourceContactWeight,Vector3.right,Ease(framing*2)):Vector3.Lerp(Vector3.right,targetContact,Ease((framing-.5f)*2));
   bool releaseFromChair=kneelApproachPose==2||kneelApproachPose==0&&!library.supportContacts;
   float releasePalms=releaseFromChair?Ease((linear-.58f)/.36f):0;
   rig.Apply(now,dt,wasDragging?dragVelocity:Vector2.zero,mode=="drag",viewPose,!clip.humanMotion&&!front&&!library.supportContacts&&!MotionLibraryV2.IsPortraitGesture(ClipName),alignSupport,mixSolvedPose?targetContact:contactWeight,assetName,releasePalms,rear?contact:null,CameraRotation);
   if(mixSolvedPose){
    // Advance from the last displayed rotation. Choosing the shortest arc
    // from the fixed source on every frame flips sign when a moving wrist
    // passes 180 degrees relative to that source.
    bool continuing=solvedAmount>0&&mix>=solvedAmount;
    float step=continuing?(mix-solvedAmount)/(1-solvedAmount):mix;
    for(int i=1;i<transforms.Length;i++){
     var joint=transforms[i];
     solvedRotation[i]=Quaternion.Slerp(continuing?solvedRotation[i]:sourceRotation[i],joint.localRotation,step);
     joint.SetLocalPositionAndRotation(Vector3.Lerp(sourcePosition[i],joint.localPosition,mix),solvedRotation[i]);
    }
    solvedAmount=mix;
    rig.SyncLegHelpers(!clip.humanMotion&&!front&&!library.supportContacts&&!MotionLibraryV2.IsPortraitGesture(ClipName));
    AlignSupport();
    rig.RefreshCapsules();
   }
   float ledge=rear?contact.PronePelvisRise:0;
   if(angled)ledge=Mathf.Max(contact.PronePelvisRise,rig.ProneForearmHeight(CameraRotation*Vector3.up)-contact.ProjectedProneOffset)+.018f;
   TaskbarRestOffset=Mathf.Lerp(sourceLedge,ledge,framing);
   if(wStage){
    if(toW&&t<.35f)BlendFromCapture(Ease(t/.35f),sourcePosition,sourceRotation,sourceFace,sourceRootPosition,sourceRootRotation);
    if(WSeatWeight>0){
     var sitRoot=model.transform.localPosition;var sitAngle=model.transform.localRotation;
     for(int i=1;i<transforms.Length;i++){sitPosition[i]=transforms[i].localPosition;sitRotation[i]=transforms[i].localRotation;}
     for(int i=0;i<sitFace.Length;i++)sitFace[i]=skin.GetBlendShapeWeight(i);
     wBridge.CaptureSit();model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
     wSeat.Sample(wSample,now,0);wBridge.CaptureKneel();
     BlendFromCapture(WSeatWeight,sitPosition,sitRotation,sitFace,sitRoot,sitAngle);wBridge.Apply(WSeatWeight,toW);wSeat.EaseBridgeHem(WSeatWeight);
     CameraPitch=13*WSeatWeight;CameraYaw=WSeatPlayback.ViewYaw*WSeatWeight;offset=model.transform.localPosition.y;
     SampleTime=wSample;FinishWFabric();
    }
   }else if(fromW&&mix<1){
    BlendFromCapture(mix,sourcePosition,sourceRotation,sourceFace,sourceRootPosition,sourceRootRotation);
    FinishWFabric();
   }
   if(enteringFromSit&&t<.35f){
    // The IK bridge starts at the rendered sit, including its wrist and shoulder
    // corrections. Hand the moving B1 base back over during the initial lift.
    float follow=Ease(t/.35f);
    model.transform.localPosition=Vector3.Lerp(sourceRootPosition,model.transform.localPosition,follow);
    model.transform.localRotation=Quaternion.Slerp(sourceRootRotation,model.transform.localRotation,follow);
    for(int i=1;i<transforms.Length;i++){
     transforms[i].localPosition=Vector3.LerpUnclamped(sourcePosition[i],transforms[i].localPosition,follow);
     transforms[i].localRotation=Quaternion.SlerpUnclamped(sourceRotation[i],transforms[i].localRotation,follow);
    }
   }
   if(crossWeight>0){
    crossSeat.Sample(crossTime,crossSide,crossWeight,SeatLens());
    offset=model.transform.localPosition.y;
   }
   SetChairFit(wStage?1-WSeatWeight:crossStage?1-crossWeight:Mathf.Lerp(sourceChairFit,assetName=="B1"?1:0,mix));
  }
  void SetChairFit(float amount){
   chairFit=library.supportContacts?0:Mathf.Clamp01(amount);
   Shader.SetGlobalFloat("_ChairSeatFit",chairFit);
  }
  void BlendFromCapture(float mix,Vector3[] previousPosition,Quaternion[] previousRotation,float[] previousFace,Vector3 previousRoot,Quaternion previousAngle){
   if(mix>=1)return;
   model.transform.SetLocalPositionAndRotation(Vector3.Lerp(previousRoot,model.transform.localPosition,mix),Quaternion.Slerp(previousAngle,model.transform.localRotation,mix));
   for(int i=1;i<transforms.Length;i++)transforms[i].SetLocalPositionAndRotation(Vector3.Lerp(previousPosition[i],transforms[i].localPosition,mix),Quaternion.Slerp(previousRotation[i],transforms[i].localRotation,mix));
   for(int i=0;i<previousFace.Length;i++)skin.SetBlendShapeWeight(i,Mathf.Lerp(previousFace[i],skin.GetBlendShapeWeight(i),mix));
  }
  void FinishWFabric(){
   wSeat.CaptureEyes();rig.RefreshCrossSeatSurfaces();
   Shader.SetGlobalFloat("_CrossSeatFit",0);Shader.SetGlobalFloat("_CrossSeatWeight",0);
   Shader.SetGlobalFloat("_SeatSleeveFit",0);Shader.SetGlobalFloat("_MintRaisedKnee",0);
   Shader.SetGlobalFloat("_MintFloor",Mathf.Lerp(-100,0,WSeatWeight));
  }
  Vector3 SeatLens()=>modelCamera?modelCamera.transform.position:Vector3.up*.5f-CameraRotation*Vector3.forward*4;
  internal void ResumeFrom(MotionPlayerV2 previous,double now){
   standingIdle=previous.standingIdle;
   gaze?.ResumeFrom(previous.gaze);
   if(previous.kneelApproachPose>=0){
    // Recreate the old clip on this character before capturing the source arm positions.
    Switch(previous.kneelApproachClip,previous.started-previous.kneelApproachTime,0,"idle",previous.kneelApproachPose);
    Evaluate(previous.started,0,Vector2.zero);
    queuedPose=MotionLibraryV2.WSeatPose;
   }
   Switch(previous.ClipName,previous.started,0,previous.mode,previous.pose);
   baseSitStart=previous.baseSitStart;
   sourceChairFit=previous.sourceChairFit;
   if(previous.kneelApproachPose>=0){blendStarted=previous.blendStarted;blendSeconds=previous.blendSeconds;}
   if(previous.crossStage){
    crossStage=true;crossEpoch=previous.crossEpoch;sourceCrossWeight=previous.sourceCrossWeight;sourceCrossSide=previous.sourceCrossSide;
    blendStarted=previous.blendStarted;blendSeconds=previous.blendSeconds;baseSitStart=previous.baseSitStart;
   }
   if(previous.wStage){
    wStage=true;fromW=previous.fromW;sourceWTime=previous.sourceWTime;sourceWWeight=previous.sourceWWeight;sourceWAmount=previous.sourceWAmount;
    blendStarted=previous.blendStarted;blendSeconds=previous.blendSeconds;
    if(fromW&&previous.mode=="changing"){
     model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);wSeat.Sample(sourceWTime,previous.blendStarted,sourceWAmount);
     sourceRootPosition=Vector3.zero;sourceRootRotation=Quaternion.identity;
     for(int i=1;i<transforms.Length;i++){sourcePosition[i]=transforms[i].localPosition;sourceRotation[i]=transforms[i].localRotation;}
     for(int i=0;i<sourceFace.Length;i++)sourceFace[i]=skin.GetBlendShapeWeight(i);
    }
   }
   if(!previous.wStage&&previous.fromW){fromW=true;sourceWProjection=previous.sourceWProjection;sourceWWeight=previous.sourceWWeight;sourceWAmount=previous.sourceWAmount;blendStarted=previous.blendStarted;blendSeconds=previous.blendSeconds;}
   desiredPose=previous.desiredPose;queuedPose=previous.queuedPose;
   exiting=previous.exiting;ExitFinished=previous.ExitFinished;
   wasDragging=previous.wasDragging;DragKind=previous.DragKind;lastRandom=previous.lastRandom;
   interruptedGesture=previous.interruptedGesture;liftedIdle=previous.liftedIdle;liftedSample=previous.liftedSample;
   lastStandingAction=previous.lastStandingAction;
   previewUntil=previous.previewUntil;
   // A switch during a blend keeps the logical destination and its timeline.
   // The source bone transforms belong to the previous character.
   Evaluate(now,0,Vector2.zero);
  }
  void AlignSupport(){
   model.transform.localPosition=new Vector3(0,sampledOffset,0);
   offset=sampledOffset+contact.Correction(contactWeight,crossStage||wStage?0:CameraPitch,CameraYaw);
   // During a head pickup, the existing mouse-driven lean swings below the raised hand.
   model.transform.localPosition=new Vector3(0,offset,0)+rig.LeanOffset;
  }
  public void SampleForTest(string name,float time,int posture){if(posture==0&&standingIdle!=name&&Array.IndexOf(RandomMotions.StandingIdles,name)>=0){standingCycle.Clear();standingIdle=name;}Switch(name,0,0,"idle",posture);baseSitStart=0;crossEpoch=0;desiredPose=posture;queuedPose=-1;Evaluate(time,0,Vector2.zero);}
  public void Dispose(){
   if(graph.IsValid())graph.Destroy();
   crossSeat.Dispose();
   rig.Dispose();
   if(!model)return;
   for(int i=0;i<transforms.Length;i++){
    transforms[i].localPosition=restPosition[i];
    transforms[i].localRotation=restRotation[i];
    transforms[i].localScale=restScale[i];
   }
  }
 }
}
