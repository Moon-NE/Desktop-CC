using System;
using System.Collections.Generic;
using UnityEngine;
namespace MintUnityFull {
 // Lightweight auxiliary bones and garment clearance. No global physics simulation or per-frame mesh readback.
 public sealed partial class MintRigV2:IDisposable {
  sealed class Secondary {public Transform bone,end;public SkirtLeg support;public Quaternion rest,filtered,authored;public Vector3 localEnd,previous,position,animatedTip,animatedDirection,lag,lagSpeed,panelRadial,restOrigin,restTip;public bool ready,skirt,front,sleeve;public float flexibility,sleeveDepth,side;}
  sealed class SkirtLeg {
   public Transform thigh,knee;
   public Vector3 restAxis,hip,axis,neutral,towards,lift,across;
   public Quaternion swing;
   public float bend,seated,hanging;
   public void Sample(Transform pelvis,float posture){
    hip=thigh.position;axis=(knee.position-hip).normalized;
    neutral=pelvis.TransformDirection(restAxis);
    towards=Vector3.ProjectOnPlane(axis,neutral).normalized;
    swing=Quaternion.FromToRotation(neutral,axis);
    lift=swing*towards;across=Vector3.Cross(axis,lift).normalized;
    bend=Mathf.InverseLerp(12,67,Quaternion.Angle(Quaternion.identity,swing));
    seated=Mathf.InverseLerp(.63f,.95f,Vector3.Dot(neutral,Vector3.down))*Mathf.Clamp01(posture);
    hanging=bend*Mathf.InverseLerp(.63f,.94f,Vector3.Dot(axis,Vector3.down));
   }
  }
  sealed class Ear {public Transform bone;public Quaternion rest;public float side,gain,phase;}
  sealed class Tail {public Transform bone;public Quaternion rest;public Vector3 tip;public int index;}
  sealed class TailLink {public Transform bone;public Vector3 axis;public Quaternion rest,previous;}
  sealed class Spring {public Transform bone;public Vector3 angle,velocity;public Vector3 basePosition;public Quaternion baseRotation;public bool applied;}
  readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
  readonly Dictionary<string,Quaternion> duplicates=new Dictionary<string,Quaternion>();
  readonly List<Secondary> secondary=new List<Secondary>();
  readonly List<Tail> tail=new List<Tail>();
  readonly List<TailLink> tailLinks=new List<TailLink>();
  bool tailSampled;
  readonly List<Ear> ears=new List<Ear>();
  readonly List<Spring> chestSprings=new List<Spring>();Vector3 previousChest,chestVelocity,chestAcceleration;bool chestReady;float chestDisplacement;
  readonly SkinnedMeshRenderer skin;readonly Material[] materials,sharedMaterials;readonly Transform model;
  readonly bool ownsMaterials;
  readonly bool keqing;readonly Transform pelvis;
  readonly Vector3 hipClearanceOffset;
  readonly Vector3 bindRight,bindForward;
  readonly Vector4[] clothBasis=new Vector4[6];
  readonly Vector4[] lapSurface=new Vector4[2];
  readonly SkirtLeg[] skirtLegs=new SkirtLeg[2];
  Vector3 hipCenter,hipSpan,shoulderSpan;
  readonly Vector4[] a=new Vector4[14],b=new Vector4[14];float lean,leanSpeed;double reaction=-100;
  Vector3 leanPivot;bool leaningFromHand;
  internal Vector3 LeanOffset=>leanPivot-model.localRotation*leanPivot;
  int blink=-1,smile=-1,corners=-1,catMouth=-1,tongue=-1,blush=-1,softBrow=-1;float playful;
  public int SecondaryBoneCount {get{return secondary.Count;}}
  public int ExpressionChannelCount {get{return (corners>=0?1:0)+(catMouth>=0?1:0)+(tongue>=0?1:0)+(blush>=0?1:0)+(softBrow>=0?1:0);}}
  public int TailBoneCount {get{return tail.Count;}}
  public int EarBoneCount {get{return ears.Count;}}
  public float FrontHairDeflection {get{float value=0;foreach(var node in secondary)if(node.front)value=Mathf.Max(value,Quaternion.Angle(node.rest,node.bone.localRotation));return value;}}
  public int ChestSpringCount {get{return chestSprings.Count;}}
  public float ChestDeflection {get{float maximum=0;foreach(var spring in chestSprings)maximum=Mathf.Max(maximum,spring.angle.magnitude);return maximum;}}
  public float ChestDisplacement {get{return chestDisplacement;}}
  public Vector4[] CapsulesA {get{return a;}}public Vector4[] CapsulesB {get{return b;}}
  public MintRigV2(GameObject root,SkinnedMeshRenderer renderer,bool useKeqing=false):this(root,renderer,useKeqing,null){}
  internal MintRigV2(GameObject root,SkinnedMeshRenderer renderer,bool useKeqing,MintRigV2 materialOwner){
   model=root.transform;skin=renderer;keqing=useKeqing;
   foreach(var t in root.GetComponentsInChildren<Transform>(true))bones[t.name]=t;
   pelvis=bones["下半身"];
   BindBodyContacts(root);
   headForward=bones["頭"].InverseTransformDirection(model.forward);
   headUp=bones["頭"].InverseTransformDirection(model.up);
   chestForward=bones["上半身2"].InverseTransformDirection(model.forward);

   hipClearanceOffset=pelvis.InverseTransformVector(model.up*.025f-model.forward*.008f);
   bindRight=pelvis.InverseTransformDirection(model.right);bindForward=pelvis.InverseTransformDirection(model.forward);
   for(int i=0;i<2;i++){
    string side=i==0?"左":"右";
    var thigh=bones[side+"足"];var knee=bones[side+"ひざ"];
    skirtLegs[i]=new SkirtLeg{thigh=thigh,knee=knee,restAxis=pelvis.InverseTransformDirection((knee.position-thigh.position).normalized)};
   }
   foreach(string s in new[]{"左","右"})foreach(string p in new[]{"足","ひざ","足首"})if(bones.TryGetValue(s+p+"D",out var helper))duplicates[s+p]=Quaternion.Inverse(bones[s+p].rotation)*helper.rotation;
   foreach(var t in bones.Values){
    bool skirt=t.name.Contains("_qun")||keqing&&t.name.StartsWith("裙_",StringComparison.Ordinal);
    bool hair=t.name.Contains("_hair")&&!t.name.Contains("-")||keqing&&(t.name.Contains("辫髮_")||t.name.Contains("侧髪_"));
    bool sleeve=keqing&&t.name.Contains("袖_");
    if((!skirt&&!hair&&!sleeve)||t.name.EndsWith("先")||t.childCount==0)continue;
    Transform end=t.GetChild(0);if(end.position==t.position&&end.childCount>0)end=end.GetChild(0);
    Vector3 delta=t.InverseTransformPoint(end.position);if(delta.sqrMagnitude<.00001f)continue;
    bool front=hair&&(t.name.Contains("_hairA_")||t.name.Contains("_hairB_")||t.name.Contains("_hairC_")||t.name.Contains("_hairD_")||t.name.Contains("_m_hair_"));
    var chainRoot=t;int depth=0;
    if(keqing&&(skirt||sleeve))while(chainRoot.parent&&(skirt?chainRoot.parent.name.StartsWith("裙_"):chainRoot.parent.name.Contains("袖_"))){chainRoot=chainRoot.parent;depth++;}
    string side=Vector3.Distance(chainRoot.position,P("左足"))<Vector3.Distance(chainRoot.position,P("右足"))?"左":"右";
    float distance=Vector3.Distance(t.position,P("頭"));
    var hipCenter=(P("左足")+P("右足"))*.5f;
    var radial=Vector3.ProjectOnPlane(chainRoot.position-hipCenter-model.forward*.020f,model.up).normalized;
    secondary.Add(new Secondary {bone=t,end=end,rest=t.localRotation,localEnd=delta,skirt=skirt,front=front,sleeve=sleeve,
     support=skirtLegs[side=="左"?0:1],
     panelRadial=pelvis.InverseTransformDirection(radial),restOrigin=pelvis.InverseTransformPoint(t.position),restTip=pelvis.InverseTransformPoint(end.position),
     sleeveDepth=Mathf.Clamp01(depth/17f),side=t.name.StartsWith("左")?-1:1,flexibility=Mathf.SmoothStep(.2f,1,Mathf.Clamp01(distance/.52f))});
   }
   for(int j=1;j<=9;j++){
    string name="Bn_m_tail_"+j.ToString("000");if(!bones.TryGetValue(name,out var t))continue;
    Vector3 tip=t.childCount>0?t.InverseTransformPoint(t.GetChild(0).position):new Vector3(0,.07f,0);
    if(tip.sqrMagnitude<.00001f&&t.childCount>0&&t.GetChild(0).childCount>0)tip=t.InverseTransformPoint(t.GetChild(0).GetChild(0).position);
    tail.Add(new Tail{bone=t,rest=t.localRotation,tip=tip,index=j-1});
   }
   if(tail.Count==9){
    var node=tail[0].bone;
    while(node){
     Transform next=null;
     foreach(Transform child in node)if(child.name.StartsWith("Bn_m_tail_",StringComparison.Ordinal)){next=child;break;}
     if(!next)break;
     tailLinks.Add(new TailLink{bone=node,axis=next.localPosition.normalized,rest=node.localRotation});
     node=next;
    }
   }
   foreach(string side in new[]{"左","右"}){
    string name=side+"胸上2";
    if(bones.TryGetValue(name,out var bone))chestSprings.Add(new Spring{bone=bone});
   }
   foreach(string side in new[]{"l","r"})foreach(string chain in new[]{"ear","earA"})for(int j=1;j<=2;j++)if(bones.TryGetValue("Bn_"+side+"_"+chain+"_"+j.ToString("000"),out var ear))ears.Add(new Ear{bone=ear,rest=ear.localRotation,side=side=="l"?-1:1,gain=(chain=="ear"?1:.42f)*(j==1?1:.45f),phase=side=="l"?0:.34f});
   ownsMaterials=materialOwner==null;
   sharedMaterials=ownsMaterials?skin.sharedMaterials:materialOwner.sharedMaterials;
   materials=ownsMaterials?skin.materials:materialOwner.materials;
   if(ownsMaterials&&!keqing&&!root.GetComponent<LacrimosaRig>())for(int i=0;i<materials.Length;i++)materials[i].SetFloat("_Garment",i==0||i==1?1:i==8?2:0);
   for(int i=0;i<skin.sharedMesh.blendShapeCount;i++){string name=skin.sharedMesh.GetBlendShapeName(i);if(name.EndsWith("まばたき")||name.EndsWith("blink"))blink=i;if(name.EndsWith("笑い")||name.EndsWith("smile"))smile=i;if(name.EndsWith("口角上げ"))corners=i;if(name.EndsWith("ω"))catMouth=i;if(name.EndsWith("ぺろっ"))tongue=i;if(name.EndsWith("照れ"))blush=i;if(name.EndsWith("にこり"))softBrow=i;}
   if(keqing)BindKeqingPose();
  }
  internal void SampleCrossSeat(float seconds){
   lean=leanSpeed=0;
   SetContactPhase("CrossSeat",0,1);
   Apply(seconds,0,Vector2.zero,false,1,false,null,default,"CrossSeat");
  }
  internal void RefreshCrossSeatSurfaces(){
   UpdateCapsules();
   if(keqing)SampleKeqingCloth(1);
   Shader.SetGlobalVectorArray("_MintCapsuleA",a);
   Shader.SetGlobalVectorArray("_MintCapsuleB",b);
  }
  float proneTailWeight,proneTailPhase;
  readonly Vector3 headForward,headUp,chestForward;
  internal double LastReaction => reaction;
  public void React(double now){reaction=now;}
  internal void RestoreChestPose(){foreach(var s in chestSprings)if(s.applied){s.bone.localPosition=s.basePosition;s.bone.localRotation=s.baseRotation;s.applied=false;}}
  internal void RestoreStrandPose(){foreach(var node in secondary)if(node.ready)node.bone.localRotation=node.authored;}
  public void SyncLegHelpers(bool authored){if(!authored)foreach(var p in duplicates){var primary=bones[p.Key];bones[p.Key+"D"].SetPositionAndRotation(primary.position,primary.rotation*p.Value);}}
  bool fittedSeat,portraitGesture;
  float gestureTailGain,gestureTailBias;
  internal float PortraitWeight {get;private set;}
  public void RefreshHeadClearance(){
   if(fittedSeat||portraitGesture){RefreshCapsules();return;}
   if(rearHandWeight>=.999f){
    var arm=lapArms[0];
    arm.upper.localRotation=rearUpperBase;arm.elbow.localRotation=rearElbowBase;arm.wrist.localRotation=rearWristBase;
    PlaceRearHand(arm,true);
   }

   UpdateCapsules();if(!keqing||!lapArms[0].placed)HandClearance("左");if(!keqing||!lapArms[1].placed)HandClearance("右");
   RefreshCapsules();
  }
  internal void RefreshCapsules(){
   UpdateCapsules();
   Shader.SetGlobalVectorArray("_MintCapsuleA",a);Shader.SetGlobalVectorArray("_MintCapsuleB",b);
  }
  Vector3 P(string name){return bones[name].position;}
  void Capsule(int i,Vector3 from,Vector3 to,float radius){a[i]=new Vector4(from.x,from.y,from.z,radius);b[i]=new Vector4(to.x,to.y,to.z,0);}
  void UpdateCapsules(){
   Capsule(0,P("腰"),P("上半身2"),.12f);Capsule(1,P("上半身2"),P("首"),.112f);
   Vector3 headCenter=bones.ContainsKey("左目")&&bones.ContainsKey("右目")?(P("左目")+P("右目"))*.5f-model.forward*.025f:P("頭")+(P("頭")-P("首")).normalized*.08f;
   Capsule(2,headCenter,headCenter,.105f);
   int i=3;foreach(string s in new[]{"左","右"})Capsule(i++,P(s+"足"),Vector3.Lerp(P(s+"足"),P(s+"ひざ"),.94f),.087f);
   foreach(string s in new[]{"左","右"})Capsule(i++,P(s+"ひざ"),P(s+"足首"),.057f);
   foreach(string s in new[]{"左","右"})Capsule(i++,P(s+"腕"),P(s+"ひじ"),.046f);
   foreach(string s in new[]{"左","右"})Capsule(i++,P(s+"ひじ"),P(s+"手首"),.034f);
   foreach(var spring in chestSprings){var p=spring.bone.position+(P("上半身2")-P("首")).normalized*.042f;Capsule(i++,p,p,.071f);}
   Capsule(13,P("腰"),P("下半身"),.126f);
  }
  void SampleKeqingCloth(float posture){
   foreach(var leg in skirtLegs)leg.Sample(pelvis,posture);
   Vector3 left=skirtLegs[0].hip,right=skirtLegs[1].hip,offset=pelvis.TransformVector(hipClearanceOffset);
   hipCenter=(left+right)*.5f;hipSpan=(right-left).normalized;
   shoulderSpan=(P("右腕")-P("左腕")).normalized;
   Vector3 first=Vector3.Lerp(left,right,.16f)+offset,last=Vector3.Lerp(right,left,.16f)+offset;
   Shader.SetGlobalVector("_KeqingHipA",new Vector4(first.x,first.y,first.z,.128f));
   Shader.SetGlobalVector("_KeqingHipB",last);
   Vector3 rightAxis=pelvis.TransformDirection(bindRight),frontAxis=pelvis.TransformDirection(bindForward);
   clothBasis[0]=rightAxis;clothBasis[1]=frontAxis;
   for(int i=0;i<2;i++){
    var leg=skirtLegs[i];
    clothBasis[2+i*2]=leg.swing*rightAxis;clothBasis[3+i*2]=leg.swing*frontAxis;
    // The standing jump also folds the knee against the chest. Read the actual
    // flexion so its front hem gets the same support as a selected sitting pose.
    float flexion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.78f,Vector3.Dot(leg.towards,frontAxis)))*leg.bend;
    leg.seated=Mathf.Max(leg.seated,flexion);
    lapSurface[i]=new Vector4(leg.lift.x,leg.lift.y,leg.lift.z,flexion);
   }
   Shader.SetGlobalVectorArray("_KeqingClothBasis",clothBasis);
   Shader.SetGlobalVectorArray("_KeqingLap",lapSurface);
  }
  public static Vector3 Clear(Vector3 p,Vector4[] ca,Vector4[] cb,float margin,int first=0,int last=14,int skip=-1){
   for(int pass=0;pass<3;pass++)for(int i=first;i<last;i++){
    if(i==skip)continue;
    Vector3 x=ca[i],y=cb[i],axis=y-x;float u=Mathf.Clamp01(Vector3.Dot(p-x,axis)/Mathf.Max(.000001f,axis.sqrMagnitude));Vector3 center=x+axis*u,d=p-center;
    float r=ca[i].w+margin;if(d.sqrMagnitude<r*r)p=center+(d.sqrMagnitude>.0000001f?d.normalized:Vector3.forward)*r;
   }return p;
  }
  void HandClearance(string s){
   var upper=bones[s+"腕"];var elbow=bones[s+"ひじ"];var hand=bones[s+"手首"];
   Vector3 target=hand.position;Vector3 corrected=Clear(target,a,b,.022f,0,3);corrected=Clear(corrected,a,b,.015f,11,14);
   if((corrected-target).sqrMagnitude<.000001f)return;
   corrected=target+Vector3.ClampMagnitude(corrected-target,.13f);
   AimArm(upper,elbow,hand,corrected);
  }
  void AimArm(Transform upper,Transform elbow,Transform hand,Vector3 corrected,Vector3 seatOutward=default,float seatedWeight=0,Vector3 elbowPole=default){
   Vector3 origin=upper.position,delta=corrected-origin;float l1=Vector3.Distance(origin,elbow.position),l2=Vector3.Distance(elbow.position,hand.position),distance=Mathf.Clamp(delta.magnitude,.03f,l1+l2-.002f);
   Vector3 dir=delta.normalized,pole=elbow.position-origin-dir*Vector3.Dot(elbow.position-origin,dir);if(pole.sqrMagnitude<.00001f)pole=Vector3.Cross(dir,model.forward);
   if(elbowPole.sqrMagnitude>0) pole=Vector3.ProjectOnPlane(elbowPole,dir);
   float along=(l1*l1-l2*l2+distance*distance)/(2*distance);
   float height=Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
   if(seatedWeight>0&&height>.0001f){
    // The elbow can lie anywhere on the two-link IK circle. Choose the
    // lower solution that keeps it just outside the shoulder's vertical line.
    var side=Vector3.ProjectOnPlane(seatOutward,dir);
    if(side.sqrMagnitude>.0001f){
     float u=Mathf.Clamp((.030f-along*Vector3.Dot(dir,seatOutward))/(height*side.magnitude),-1,1);
     side.Normalize();
     var lower=Vector3.Cross(dir,side);
     if(lower.y>0)lower=-lower;
     var tucked=side*u+lower*Mathf.Sqrt(Mathf.Max(0,1-u*u));
     pole=Vector3.Slerp(pole.normalized,tucked,seatedWeight);
    }
   }
   Vector3 nextElbow=origin+dir*along+pole.normalized*height;
   upper.rotation=Quaternion.FromToRotation(elbow.position-origin,nextElbow-origin)*upper.rotation;
   elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,corrected-elbow.position)*elbow.rotation;
  }
  void ShiftHand(string side,Vector3 offset){
   if(offset.sqrMagnitude<1e-10f)return;
   var hand=bones[side+"手首"];var rotation=hand.rotation;
   AimArm(bones[side+"腕"],bones[side+"ひじ"],hand,hand.position+offset);
   hand.rotation=rotation;
  }
  static readonly string[] HandSides={"左","右"};
  internal float ProneForearmHeight(Vector3 cameraUp){
   var left=Vector3.Lerp(P("左ひじ"),P("左手首"),.45f);
   var right=Vector3.Lerp(P("右ひじ"),P("右手首"),.45f);
   return Mathf.Max(Vector3.Dot(cameraUp,left),Vector3.Dot(cameraUp,right));
  }
  internal void AnglePronePose(){
   var waist=bones["腰"];
   waist.rotation=Quaternion.AngleAxis(-18,Vector3.up)*waist.rotation;
   // Aim into the orthographic lens while retaining the clip's slight head tilt and breathing.
   var neck=bones["首"];var head=bones["頭"];
   var towardCamera=Quaternion.AngleAxis(-MotionLibraryV2.ProneCameraPitch,Vector3.right)*Vector3.forward;
   var turn=Quaternion.FromToRotation(head.TransformDirection(headForward),towardCamera);
   var authoredHead=head.rotation;
   neck.rotation=Quaternion.Slerp(Quaternion.identity,turn,.42f)*neck.rotation;
   head.rotation=Quaternion.Slerp(Quaternion.identity,turn,.97f)*authoredHead;
   foreach(string side in HandSides){
    var thigh=bones[side+"足"];var knee=bones[side+"ひざ"];var ankle=bones[side+"足首"];
    var femur=knee.position-thigh.position;
    var shin=ankle.position-knee.position;
    float bend=Vector3.Angle(femur,shin);
    // The side-lying kick opens almost straight and curls just past a right angle.
    // Keep this clip's heel timing and knee plane, with a smaller opening on the low beat.
    float target=Mathf.Clamp(107-(105-bend)*1.35f,20,110);
    knee.rotation=Quaternion.AngleAxis(target-bend,Vector3.Cross(femur,shin).normalized)*knee.rotation;
   }
  }
  internal void LookOverShoulder(float yaw){
   var lens=Quaternion.Euler(-MotionLibraryV2.RearPronePitch,yaw,0)*Vector3.forward;
   if(keqing){KeqingLookBack(lens);return;}
   var head=bones["頭"];var chest=bones["上半身2"];var neck=bones["首"];
   var turn=Quaternion.FromToRotation(head.TransformDirection(headForward),lens);
   // Open the upper chest slightly while keeping both elbows planted on the ledge.
   var left=bones["左腕"];var right=bones["右腕"];
   var leftRotation=left.rotation;var rightRotation=right.rotation;
   var leftWrist=P("左手首");var rightWrist=P("右手首");
   chest.rotation=Quaternion.Slerp(Quaternion.identity,turn,.16f)*chest.rotation;
   left.rotation=leftRotation;right.rotation=rightRotation;
   ShiftHand("左",leftWrist-P("左手首"));ShiftHand("右",rightWrist-P("右手首"));
   var remaining=Quaternion.FromToRotation(head.TransformDirection(headForward),lens);
   var authoredHead=head.rotation;
   neck.rotation=Quaternion.Slerp(Quaternion.identity,remaining,.43f)*neck.rotation;
   head.rotation=Quaternion.Slerp(Quaternion.identity,remaining,.96f)*authoredHead;
  }
  void KeqingLookBack(Vector3 lens){
   var spine=bones["上半身"];var chest=bones["上半身2"];var neck=bones["首"];var head=bones["頭"];
   var left=bones["左腕"];var right=bones["右腕"];
   Vector3 along=Vector3.ProjectOnPlane((left.position+right.position)*.5f-pelvis.position,Vector3.up).normalized;
   var leftRotation=left.rotation;var rightRotation=right.rotation;
   Vector3 axis=(neck.position-spine.position).normalized;
   float roll=Vector3.SignedAngle(Vector3.ProjectOnPlane(chest.TransformDirection(chestForward),axis),Vector3.ProjectOnPlane(lens,axis),axis);
   // Roll around the length of the back, then raise the sternum off the supporting elbow.
   var open=Quaternion.AngleAxis(12f,Vector3.Cross(along,Vector3.up))*Quaternion.AngleAxis(Mathf.Clamp(roll,-32f,32f),axis);
   var chestRotation=chest.rotation;
   spine.rotation=Quaternion.Slerp(Quaternion.identity,open,.43f)*spine.rotation;
   chest.rotation=open*chestRotation;
   left.rotation=Quaternion.Slerp(leftRotation,left.rotation,.20f);right.rotation=Quaternion.Slerp(rightRotation,right.rotation,.20f);
   var turn=Quaternion.FromToRotation(head.TransformDirection(headForward),lens);
   var target=Quaternion.Slerp(Quaternion.identity,turn,.90f)*head.rotation;
   var ahead=target*headForward;
   float tilt=Vector3.SignedAngle(Vector3.ProjectOnPlane(target*headUp,ahead),Vector3.ProjectOnPlane(Vector3.up,ahead),ahead);
   target=Quaternion.AngleAxis(Mathf.Clamp(tilt*.6f,-18f,18f),ahead)*target;
   var delta=target*Quaternion.Inverse(head.rotation);
   neck.rotation=Quaternion.Slerp(Quaternion.identity,delta,.48f)*neck.rotation;
   head.rotation=target;
  }
  internal float MouthGestureWeight {get;private set;}
  internal Vector3 MouthContactPoint {
   get{
    var head=bones["頭"];
    var eyes=(P("左目")+P("右目"))*.5f;
    float spacing=Vector3.Distance(P("左目"),P("右目"));
    return eyes+spacing*(head.TransformDirection(headForward)*.62f-head.TransformDirection(headUp)*.68f);
   }
  }
  void FitMouthGesture(string clip){
   MouthGestureWeight=0;
   if(clip!="M_06"&&clip!="M_14"&&clip!="M_36")return;
   float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.33f,clipPhase));
   float release=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,.86f,clipPhase));
   MouthGestureWeight=reach*release*contactBlend;
   if(MouthGestureWeight<=0)return;
   var mouth=MouthContactPoint;
   if(lacrimosaBody)mouth+=bones["頭"].TransformDirection(headForward)*.037f;
   var l=mouth-P("左中指３");var r=mouth-P("右中指３");
   bool useLeft=clip=="M_36"||l.sqrMagnitude<r.sqrMagnitude;
   var gap=useLeft?l:r;
   // Leave the authored fingertip placement inside a small comfort radius.
   float distance=gap.magnitude;
   if(distance>.018f)ShiftHand(useLeft?"左":"右",gap.normalized*(distance-.018f)*MouthGestureWeight);
  }
  void RestChairArms(){
   var across=Vector3.ProjectOnPlane(P("右腕")-P("左腕"),Vector3.up).normalized;
   var front=Vector3.Cross(across,Vector3.up).normalized;
   for(int i=0;i<2;i++){
    string side=HandSides[i];float sign=i==0?-1:1;
    var shoulder=bones[side+"腕"];var elbow=bones[side+"ひじ"];var hand=bones[side+"手首"];
    var old=hand.position-shoulder.position;var pole=Vector3.ProjectOnPlane(elbow.position-shoulder.position,old).normalized;
    float lateral=keqing?.029f:i==0?.027f:.015f;
    float height=keqing?.010f:i==0?.048f:.017f;
    float ahead=keqing?.010f:i==0?.025f:.010f;
    float swivel=keqing?9:i==0?26:44;
    var target=hand.position+(across*(sign*lateral)+Vector3.up*height+front*ahead)*contactBlend;
    var dir=(target-shoulder.position).normalized;
    pole=Quaternion.AngleAxis(sign*swivel*contactBlend,dir)*Quaternion.FromToRotation(old,dir)*pole;
    SeatTransitionIK.Place(shoulder,elbow,hand,target,pole);
   }
  }
  void RefineContacts(string clip){
   if(clip=="B1"&&!keqing){
    // Let each hand rest over its own thigh. Keep the fingers above the
    // upper surface even when the knees swing towards each other.
    foreach(var side in HandSides){
     var hand=bones[side+"手首"];var tips=P(side+"中指３");
     var thigh=Vector3.Lerp(P(side+"足"),P(side+"ひざ"),.68f);
     var offset=thigh-tips;
     offset.y=Mathf.Max(0,offset.y+.112f);
     ShiftHand(side,offset*contactBlend);
    }
   }else if(clip=="B5"){
    ShiftHand("左",new Vector3(-.025f,.009f,.055f)*contactBlend);
   }else if(keqing&&clip=="A4"){
    foreach(var side in HandSides){
     float low=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.26f,P(side+"手首").y-P(side+"足").y));
     var outward=(P(side+"腕")-P(side=="左"?"右腕":"左腕")).normalized;
     ShiftHand(side,(Vector3.forward*.088f+outward*.014f)*(low*contactBlend));
    }
   }else if(clip=="B6"){
    foreach(var side in HandSides){
     var gap=Vector3.Distance(P(side+"中指２"),(Vector3)a[2]);
     float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.23f,gap));
     ShiftHand(side,Vector3.forward*(near*.078f*contactBlend));
    }
   }
  }
  readonly Quaternion[] armHistory=new Quaternion[6];
  Transform[] gestureBones;
  string previousGesture;
  float kneeClearance,kneeBlendStart;
  void SmoothGesture(string clip,float dt){
   if(gestureBones==null)gestureBones=new[]{bones["左腕"],bones["左ひじ"],bones["左手首"],bones["右腕"],bones["右ひじ"],bones["右手首"]};
   float speed=540f;
   if(clip=="F1"||clip=="F2")speed=580f;
   else if(clip=="H1")speed=510f;
   else if(clip=="D1"||clip=="D2"||clip=="E2")speed=420f;
   else if(clip=="A1"||clip=="A4")speed=450f;
   else if(keqing&&IsContactTransition(clip))speed=320f;
   for(int i=0;i<gestureBones.Length;i++){
    var bone=gestureBones[i];
    if(dt>0&&previousGesture==clip)
     bone.localRotation=Quaternion.RotateTowards(armHistory[i],bone.localRotation,dt*speed);
    armHistory[i]=bone.localRotation;
   }
   if(previousGesture!=clip)kneeBlendStart=kneeClearance;
   kneeClearance=Mathf.Lerp(kneeBlendStart,clip=="B6"?1:0,contactBlend);
   previousGesture=clip;
  }
  void RelaxLyingAnkle(string side,float weight){
   if(weight<=0)return;
   var knee=bones[side+"ひざ"];var ankle=bones[side+"足首"];var toe=bones[side+"つま先"];
   Vector3 calf=ankle.position-knee.position,instep=toe.position-ankle.position;
   if(calf.sqrMagnitude<.000001f||instep.sqrMagnitude<.000001f)return;
   // Extend the instep along the calf, keeping a small relaxed bend and the clip's twist.
   var extended=Quaternion.FromToRotation(instep,calf)*ankle.rotation;
   ankle.rotation=Quaternion.Slerp(ankle.rotation,extended,weight*.94f);
  }
  internal void ApplyChestPhysics(double now,float dt,Vector2 drag){
   if(chestSprings.Count!=2)return;
   var chest=bones["上半身2"];
   Vector3 forward=chest.TransformDirection(chestForward);
   Vector3 up=(P("首")-chest.position).normalized;
   Vector3 across=Vector3.Cross(up,forward).normalized;
   if(Vector3.Dot(across,P("右腕")-P("左腕"))<0)across=-across;
   forward=Vector3.ProjectOnPlane(forward,up).normalized;
   // An anterior tracking point also responds to a bow or turn around a stationary pivot.
   Vector3 position=(chestSprings[0].bone.position+chestSprings[1].bone.position)*.5f+forward*.065f;
   Vector3 delta=position-previousChest;
   previousChest=position;
   chestDisplacement=0;
   if(!chestReady||dt<=0||dt>.2f||delta.sqrMagnitude>.16f){
    chestVelocity=chestAcceleration=Vector3.zero;
    foreach(var spring in chestSprings)spring.angle=spring.velocity=Vector3.zero;
    chestReady=true;
    return;
   }
   Vector3 speed=delta/dt;
   // Differentiate filtered velocity. This keeps the gain comparable at 20, 30 and 60 FPS.
   var filteredSpeed=Vector3.Lerp(chestVelocity,speed,1-Mathf.Exp(-24*dt));
   chestAcceleration=Vector3.Lerp(chestAcceleration,Vector3.ClampMagnitude((filteredSpeed-chestVelocity)/dt,24),1-Mathf.Exp(-18*dt));
   chestVelocity=filteredSpeed;
   float depth=Vector3.Dot(chestAcceleration,forward);
   float breath=Mathf.Sin((float)(now%4.0)*(Mathf.PI*.5f));
   var target=new Vector3(-Vector3.Dot(chestAcceleration,up)*3.2f-depth*.9f+drag.y*.025f+breath*.85f,
                          -Vector3.Dot(chestAcceleration,across)*2.65f-drag.x*.024f,
                          -depth*2.65f+breath*1.05f);
   float age=(float)(now-reaction);
   if(age>=0&&age<.22f)target.x+=Mathf.Sin(age/.22f*Mathf.PI)*15;
   target=Vector3.ClampMagnitude(target,22);
   int steps=Mathf.Max(1,Mathf.CeilToInt(dt*120));float step=dt/steps;
   for(int side=0;side<chestSprings.Count;side++){
    var spring=chestSprings[side];
    spring.basePosition=spring.bone.localPosition;spring.baseRotation=spring.bone.localRotation;spring.applied=true;
    float stiffness=side==0?86:94, damping=side==0?6:6.5f;
    for(int i=0;i<steps;i++){
     spring.velocity+=((target-spring.angle)*stiffness-spring.velocity*damping)*step;
     spring.angle=Vector3.ClampMagnitude(spring.angle+spring.velocity*step,28);
    }
    spring.bone.rotation=Quaternion.AngleAxis(spring.angle.x*.52f,across)*Quaternion.AngleAxis(spring.angle.y*.4f,up)*spring.bone.rotation;
    Vector3 displacement=Vector3.ClampMagnitude(up*(spring.angle.x*.00165f)+across*(spring.angle.y*.00125f)+forward*(spring.angle.z*.00145f),.026f);
    spring.bone.position+=displacement;
    chestDisplacement=Mathf.Max(chestDisplacement,displacement.magnitude);
   }
   RefreshCapsules();
  }
  // Sample animated endpoints before applying any parent-chain corrections.
  // This gives each segment inertial lag without feeding collisions back into the spring.
  void SampleStrand(Secondary node,float dt,Vector2 drag){
   node.authored=node.bone.localRotation;
   node.animatedDirection=node.bone.TransformVector(node.localEnd);
   Vector3 tip=node.bone.position+node.animatedDirection,delta=tip-node.animatedTip;
   node.animatedTip=tip;
   if(!node.ready||dt<=0||delta.sqrMagnitude>.09f){node.lag=node.lagSpeed=Vector3.zero;return;}
   float length=node.bone.TransformVector(node.localEnd).magnitude;
   Vector3 velocity=delta/dt+new Vector3(-drag.x,-drag.y,0)*.00055f;
   float amplitude=node.front?.03f:node.sleeve?Mathf.Lerp(.075f,.52f,node.sleeveDepth):.32f*node.flexibility;
   var target=Vector3.ClampMagnitude(-velocity*(node.sleeve?.08f:.055f),length*amplitude);
   int steps=Mathf.CeilToInt(dt*120);float step=dt/steps;
   float stiffness=node.sleeve?Mathf.Lerp(110,57,node.sleeveDepth):105;
   for(int i=0;i<steps;i++){
    node.lagSpeed+=((target-node.lag)*stiffness-node.lagSpeed*(node.sleeve?Mathf.Lerp(15,10,node.sleeveDepth):16))*step;
    node.lag=Vector3.ClampMagnitude(node.lag+node.lagSpeed*step,length*amplitude*1.2f);
   }
  }
  static void FollowDirection(Secondary node,Vector3 direction,float dt,float limit,float speed,float damping){
   var bone=node.bone;
   var along=bone.TransformVector(node.localEnd);
   if(direction.sqrMagnitude<1e-10f)return;
   var rotation=Quaternion.FromToRotation(along,direction)*bone.rotation;
   var target=Quaternion.Inverse(bone.parent.rotation)*rotation;
   target=Quaternion.RotateTowards(node.authored,target,limit);
   if(!node.ready||dt<=0)node.filtered=target;
   else node.filtered=Quaternion.RotateTowards(node.filtered,Quaternion.Slerp(node.filtered,target,1-Mathf.Exp(-damping*dt)),speed*dt);
   bone.localRotation=node.filtered;node.ready=true;
  }
  void HairFollow(Secondary node,float dt,float posture){
   // Keep the authored world tangent as the reference. Adding the same bend
   // in every joint's local frame can curl a sixteen-link braid back on itself.
   var origin=node.bone.position;
   float length=node.animatedDirection.magnitude;
   var tangent=node.animatedDirection+node.lag;
   if(!node.front){
    tangent=Vector3.Slerp(tangent.normalized,Vector3.down,node.flexibility*Mathf.Lerp(.12f,.48f,Mathf.Clamp01(posture-.5f)))*length;
    var tip=origin+tangent;
    var clear=Clear(tip,a,b,.012f,0,14,2);
    if(posture>1.6f)clear.y=Mathf.Max(clear.y,.012f);
    tangent+=Vector3.ClampMagnitude(clear-tip,length*.32f);
   }
   FollowDirection(node,tangent,dt,node.front?2.7f:35,node.front?35:62,12);
  }
  void DrapeSleeve(Secondary node,float dt,float posture,bool chair){
   Vector3 origin=node.bone.position;
   float length=node.animatedDirection.magnitude;
   var lateral=shoulderSpan*node.side;
   var spill=Vector3.ProjectOnPlane(lateral*.72f-model.forward*.48f,Vector3.up).normalized;
   var down=(Vector3.down+spill*.18f).normalized;
   // Use the animated tangent, before any parent in this 18-link ribbon is bent.
   // The attachment holds its cut, while the hem falls and catches up later.
   float free=Mathf.SmoothStep(.39f,.94f,Mathf.Clamp01(node.sleeveDepth*1.55f));
   var tangent=Vector3.Slerp(node.animatedDirection.normalized,down,free)*length+node.lag;
   var tip=origin+tangent;
   var contact=Clear(tip,a,b,.017f,0,14,2);
   tangent+=Vector3.ClampMagnitude(contact-tip,.56f*length);
   float floorWeight=(1-poseContact.y)*Mathf.Clamp01(posture-1)*Mathf.InverseLerp(.09f,.018f,origin.y);
   if(floorWeight>0&&tangent.y<0){
    var across=Vector3.ProjectOnPlane(tangent,Vector3.up)+spill*length*.6f;
    tangent=Vector3.Slerp(tangent,across.normalized*length,floorWeight);
   }
   if(poseContact.y>0){
    // On the desk edge the free ribbon falls below the elbow. Keep it on
    // the shoulder side of the body while the feet swing behind the hips.
    var towardHead=Vector3.ProjectOnPlane((P("左腕")+P("右腕"))*.5f-hipCenter,Vector3.up).normalized;
    float root=1-node.sleeveDepth;
    var fall=(Vector3.down+towardHead*(.13f+.42f*root)+lateral*.20f).normalized;
    tangent=Vector3.Slerp(tangent,fall*length+node.lag,poseContact.y);
   }
   if(chair){
    // The free ribbon falls just behind the outside seam of the skirt in B1.
    var away=Vector3.ProjectOnPlane(lateral-model.forward,Vector3.up).normalized;
    tangent+=away*(.13f*length*contactBlend);
   }
   FollowDirection(node,tangent,dt,node.sleeveDepth==0?Mathf.Lerp(65,105,poseContact.y):42,90,Mathf.Lerp(16,9,node.sleeveDepth));
  }
  static Vector3 SkirtGuide(Vector3 point,SkirtLeg support,float coverage){
   var delta=point-support.hip;
   float depth=Vector3.Dot(delta,support.neutral);
   float free=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.115f,.018f,depth));
   // The garment turns around the hip, below the fixed waistband. Flatten the
   // flare onto the thigh on its leading side, keeping its width across the lap.
   float radius=Mathf.Lerp(.103f,.073f,Mathf.InverseLerp(0,.34f,depth));
   delta-=support.towards*(Mathf.Max(0,Vector3.Dot(delta,support.towards)-radius)*support.bend*free);
   return support.hip+Quaternion.Slerp(Quaternion.identity,support.swing,free*coverage)*delta;
  }
  void DrapePanel(Secondary node,float dt){
   Vector3 origin=node.bone.position;
   float length=node.animatedDirection.magnitude;
   var support=node.support;
   var leg=support.axis;
   var radialAtWaist=pelvis.TransformDirection(node.panelRadial);
   float facing=Vector3.Dot(radialAtWaist,support.towards);
   float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.74f,.30f,facing));
   float coverage=Mathf.Lerp(1f,front,support.seated);
   var start=SkirtGuide(pelvis.TransformPoint(node.restOrigin),support,coverage);
   var end=SkirtGuide(pelvis.TransformPoint(node.restTip),support,coverage);
   var guided=end-start+Vector3.ClampMagnitude((start-origin)*.72f,length*.8f);
   var direction=Vector3.Slerp(guided.normalized,Vector3.down,.11f)*length+node.lag*.30f;
   if(support.hanging>0){
    var radial=Vector3.ProjectOnPlane(support.swing*radialAtWaist,leg).normalized;
    float depth=Vector3.Dot(origin-hipCenter,leg);
    float radius=.12f+.046f*Mathf.Abs(Vector3.Dot(radial,hipSpan))+Mathf.Clamp(depth,0,.32f)*.25f;
    var axis=hipCenter+leg*depth;
    var towardSurface=Vector3.ClampMagnitude((axis+radial*radius-origin)*15f,1.5f);
    direction=Vector3.Slerp(direction,(leg+towardSurface).normalized*length,support.hanging);
   }
   float lap=support.seated*front*support.bend;
   if(lap>0){
    var lift=support.lift;var across=support.across;
    var delta=origin-support.hip;
    float along=Vector3.Dot(delta,leg), width=Vector3.Dot(delta,across);
    float radius=Mathf.Lerp(.108f,.074f,Mathf.InverseLerp(0,.33f,along));
    float height=Mathf.Sqrt(Mathf.Max(.0012f,radius*radius-width*width))+.011f;
    float slope=Mathf.Clamp((height-Vector3.Dot(delta,lift))*18f,-1.05f,.85f);
    var onLap=(leg+lift*slope+across*(Vector3.Dot(radialAtWaist,across)*.19f)).normalized;
    direction=Vector3.Slerp(direction,onLap*length,lap);
   }
   var tip=origin+direction;
   var clear=Clear(tip,a,b,.015f,3,7);
   FollowDirection(node,direction+Vector3.ClampMagnitude(clear-tip,length*.65f),dt,node.bone.parent==pelvis?92:45,85,15);
  }
  // Run after contact, baked poses and transitions have all finished. Limit
  // axial roll separately so a collision can steer a link without wringing it.
  internal void FinishTail(float dt){
   if(tailLinks.Count==0)return;
   Vector3 incoming=Vector3.zero;
   foreach(var link in tailLinks){
    var bone=link.bone;
    Quaternion offset=Quaternion.Inverse(link.rest)*bone.localRotation;
    float axial=offset.x*link.axis.x+offset.y*link.axis.y+offset.z*link.axis.z;
    float norm=Mathf.Sqrt(axial*axial+offset.w*offset.w);
    Quaternion twist=norm>1e-5f?new Quaternion(link.axis.x*axial/norm,link.axis.y*axial/norm,link.axis.z*axial/norm,offset.w/norm):Quaternion.identity;
    Quaternion local=link.rest*offset*Quaternion.Inverse(twist)*Quaternion.RotateTowards(Quaternion.identity,twist,22);
    Quaternion parent=bone.parent.rotation;
    Vector3 direction=parent*(local*link.axis);
    if(incoming.sqrMagnitude>.5f && Vector3.Dot(incoming,direction)<.4226183f){
     // The curled tip already bends 59 degrees in bind. Leave room for it
     // while removing the sharp folds caused by opposing collision pushes.
     var bounded=Vector3.RotateTowards(incoming,direction,65*Mathf.Deg2Rad,0);
     local=Quaternion.Inverse(parent)*Quaternion.FromToRotation(direction,bounded)*parent*local;
    }
    if(tailSampled&&dt>0)local=Quaternion.RotateTowards(link.previous,local,240f*dt);
    bone.localRotation=local;link.previous=local;
    incoming=bone.TransformDirection(link.axis);
   }
   tailSampled=true;
  }
  internal Quaternion TailSwing(double now,float index){
    float phase=(float)now*1.65f-index*.48f;
    float amplitude=(5+index*1.1f)*(1+gestureTailGain);float curious=now-reaction<1.5?Mathf.Sin((float)((now-reaction)/1.5)*Mathf.PI)*4:0;
    var sway=Quaternion.Euler(Mathf.Sin(phase*.83f)*(amplitude*.5f+curious),Mathf.Sin(phase*.71f)*amplitude+gestureTailBias,Mathf.Sin(phase)*amplitude);
    if(proneTailWeight>0){
     float follow=proneTailPhase-.45f-index*.31f;
     var curl=Quaternion.Euler(Mathf.Cos(follow)*(amplitude*.36f+curious),Mathf.Sin(follow)*amplitude*.72f,Mathf.Sin(follow-.23f)*amplitude*.86f);
     sway=Quaternion.Slerp(sway,curl,proneTailWeight);
    }
    return sway;
  }
  public void Apply(double now,float dt,Vector2 velocity,bool dragging,float posture,bool authored=false,Action alignSupport=null,Vector3 contact=default,string clipName=null,float releasePalms=0,SupportContact rearContact=null,Quaternion rearCamera=default){
   poseContact=contact;
   fittedSeat=MotionLibraryV2.IsFittedSeat(clipName);
   portraitGesture=MotionLibraryV2.IsPortraitGesture(clipName);
   PortraitWeight=portraitGesture?MotionLibraryV2.GestureEnvelope(clipPhase):0;
   float tailGain=PortraitWeight*(clipName==MotionLibraryV2.LeanIn?.24f:clipName==MotionLibraryV2.ShoulderLook?-.35f:-.15f);
   float tailBias=PortraitWeight*(clipName==MotionLibraryV2.ShoulderLook?-5f:clipName==MotionLibraryV2.HandBehindHead?4f:2f);
   float follow=dt<=0?1:1-Mathf.Exp(-7*dt);
   gestureTailGain=Mathf.Lerp(gestureTailGain,tailGain,follow);
   gestureTailBias=Mathf.Lerp(gestureTailBias,tailBias,follow);
   dt=Mathf.Clamp(dt,0,.05f);
   if(dt>0)lean=Mathf.SmoothDamp(lean,dragging?Mathf.Clamp(-velocity.x*.012f,-11,11):0,ref leanSpeed,.15f,90,dt);
   bool headPickup=dragging&&clipName=="C2";
   if(headPickup&&!leaningFromHand)
    leanPivot=Vector3.Scale(model.localScale,model.InverseTransformPoint(P("右手首")));
   else if(!headPickup&&(dragging||Mathf.Abs(lean)<.001f))leanPivot=Vector3.zero;
   leaningFromHand=headPickup;
   model.localRotation=Quaternion.Euler(0,0,lean);
   SyncLegHelpers(authored);alignSupport?.Invoke();
   UpdateCapsules();
   if(!fittedSeat&&!portraitGesture){HandClearance("左");HandClearance("右");}
   if(keqing)PlaceLapHands(clipName,now,dt);
   rearHandWeight=keqing&&rearContact!=null?contactBlend:0;
   if(rearHandWeight>0){
    rearPlane=rearContact.ProjectedProneOffset+rearContact.PronePelvisRise;
    rearOrientation=rearCamera;
    var arm=lapArms[0];
    rearUpperBase=arm.upper.localRotation;rearElbowBase=arm.elbow.localRotation;rearWristBase=arm.wrist.localRotation;
    PlaceRearHand(lapArms[0],true);
    PlaceRearHand(lapArms[1],false);
    // A forearm is also a window-ledge probe. Re-anchor the finished pose,
    // including the hands, before using its projected pelvis to frame the taskbar.
    alignSupport?.Invoke();
    rearPlane=rearContact.ProjectedProneOffset+rearContact.PronePelvisRise;
   }else RefineContacts(clipName);
   if(clipName=="B1"&&contactBlend>0)RestChairArms();
   // The preceding standing/lying animation leaves the hem gathered beneath the
   // cuffs. Release the palms while seated so they can rise with the next kneel.
   if(releasePalms>0){
    if(keqing)ShiftHand("右",Vector3.forward*(.010f*releasePalms));
    else{
     ShiftHand("左",Vector3.up*(.034f*releasePalms));
     ShiftHand("右",Vector3.up*(.028f*releasePalms));
    }
   }
   FitMouthGesture(clipName);
   FitBodyContacts(clipName);
   SmoothGesture(clipName,dt);
   float ankleWeight=authored?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(posture-1));
   RelaxLyingAnkle("左",ankleWeight);RelaxLyingAnkle("右",ankleWeight);
   SyncLegHelpers(authored);
   UpdateCapsules();
   if(keqing)SampleKeqingCloth(posture);
   Shader.SetGlobalFloat("_MintRaisedKnee",kneeClearance);
   Shader.SetGlobalFloat("_ChairSeatFit",!keqing&&clipName=="B1"?contactBlend:0);
   // Mint's tail is independent of the imported humanoid clips, including during blends and exits.
   bool angledProne=clipName==MotionLibraryV2.FrontProneClip;
   if(angledProne)proneTailPhase=clipPhase*2*Mathf.PI;
   else if(proneTailWeight>0)proneTailPhase+=dt*(2*Mathf.PI/3.4f);
   proneTailWeight=dt==0?(angledProne?1:0):Mathf.MoveTowards(proneTailWeight,angledProne?1:0,dt*2.5f);
   float tailFloor=fittedSeat?Mathf.Min(P("左ひざ").y,P("右ひざ").y)-.007f:0;
   foreach(var segment in tail){
    if(fittedSeat){
     // Aim each link from bind on a continuous clock. The clip also contains preview
     // tail curves; composing their swing with live collisions folds the tip twice.
     segment.bone.localRotation=segment.rest;
     Vector3 origin=segment.bone.position;
     Vector3 restTip=segment.bone.TransformPoint(segment.tip)-origin;
     float length=restTip.magnitude;
     if(length<.0001f)continue;
     float along=segment.index/8f;
     float wave=Mathf.Sin((float)(now*1.55%(2*Math.PI))-along*2.3f);
     float curl=(14+along*215+wave*15)*Mathf.Deg2Rad;
     Vector3 dir=model.TransformDirection(new Vector3(Mathf.Sin(curl),-.69f+along*.92f+wave*.20f,-Mathf.Cos(curl))).normalized;
     Vector3 goal=Clear(origin+dir*length,a,b,.039f)-origin;
     float rise=Mathf.Clamp(Mathf.Max(goal.y,tailFloor-origin.y),-length,length);
     Vector3 flat=Vector3.ProjectOnPlane(goal,Vector3.up);
     if(flat.sqrMagnitude<.000001f)flat=Vector3.ProjectOnPlane(dir,Vector3.up);
     Vector3 target=flat.normalized*Mathf.Sqrt(Mathf.Max(0,length*length-rise*rise))+Vector3.up*rise;
     segment.bone.rotation=Quaternion.FromToRotation(restTip,target)*segment.bone.rotation;
    }else{
     if(portraitGesture)segment.bone.localRotation=Quaternion.Slerp(segment.rest*TailSwing(now,segment.index),segment.bone.localRotation,PortraitWeight);
     else if(clipName!="M_34")segment.bone.localRotation=segment.rest*TailSwing(now,segment.index);
     Vector3 origin=segment.bone.position,end=segment.bone.TransformPoint(segment.tip),target=Clear(end,a,b,.039f);
     if(posture>1.6f)target.y=Mathf.Max(target.y,.055f);
     if((end-origin).sqrMagnitude>.000001f&&(target-origin).sqrMagnitude>.000001f)segment.bone.rotation=Quaternion.FromToRotation(end-origin,target-origin)*segment.bone.rotation;
    }
   }
   foreach(var node in secondary)SampleStrand(node,dt,velocity);
   foreach(var node in secondary){
    // Short bangs belong close to the face. The broad head collision sphere used
    // for hands must never inflate them; retain their authored silhouette.
    if(fittedSeat&&(node.sleeve||node.skirt)){node.ready=false;continue;}
    if(node.sleeve){DrapeSleeve(node,dt,posture,clipName=="B1");continue;}
    if(!node.skirt){HairFollow(node,dt,posture);continue;}
    if(keqing){DrapePanel(node,dt);continue;}
    // Aim the free coat panels from their animated tangents. Limit each
    // segment in its parent's frame when a raised thigh changes direction.
    var origin=node.bone.position;
    var tangent=node.animatedDirection;
    float length=tangent.magnitude;
    if(node.bone.parent==pelvis&&posture>.05f){
     string side=node.support==skirtLegs[0]?"左":"右";
     var thigh=(P(side+"ひざ")-P(side+"足")).normalized;
     tangent=Vector3.Slerp(tangent.normalized,(thigh*.85f+Vector3.down*.15f).normalized,Mathf.Clamp01(posture)*.72f)*length;
    }
    var goal=origin+tangent+node.lag*.25f+Vector3.down*(length*.08f);
    var clear=Clear(goal,a,b,.014f,0,14);
    if(posture>1.6f)clear.y=Mathf.Max(clear.y,.025f);
    FollowDirection(node,clear-origin,dt,75,150,15);
   }
   foreach(var ear in ears){
    EarSignals(now,ear.phase,dragging,out var sway,out var twitch,out var curious);
    ear.bone.localRotation=ear.rest*Quaternion.Euler((sway+twitch)*ear.gain,curious*ear.side*ear.gain,(twitch*.6f+curious)*ear.side*ear.gain);
   }
   Expressions(now,dt,dragging,clipName);
   Shader.SetGlobalVectorArray("_MintCapsuleA",a);Shader.SetGlobalVectorArray("_MintCapsuleB",b);
   Shader.SetGlobalFloat("_MintFloor",posture>1.6f?0:-100);
  }
  internal void EarSignals(double now,float phase,bool dragging,out float sway,out float twitch,out float curious){
   float age=(float)((now+phase)%6.8);
   sway=Mathf.Sin((float)now*1.2f+phase)*1.4f;
   twitch=age>4.7f&&age<5.55f?Mathf.Sin((age-4.7f)/.85f*Mathf.PI)*Mathf.Sin((age-4.7f)*22)*12:0;
   curious=now>=reaction&&now-reaction<1.8?Mathf.Sin((float)(now-reaction)/1.8f*Mathf.PI)*9:dragging?6:0;
  }
  void Face(int index,float weight){if(index>=0)skin.SetBlendShapeWeight(index,Mathf.Clamp(weight,0,100));}
  void Expressions(double now,float dt,bool dragging,string clipName){
   for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
   if(keqing){KeqingExpression(now,dt,dragging,clipName);return;}
   float response=now>=reaction&&now-reaction<2.4?Mathf.Sin((float)((now-reaction)/2.4)*Mathf.PI):0;
   float target=dragging?1:response;playful=dt<=0?target:Mathf.Lerp(playful,target,1-Mathf.Exp(-8*dt));
   double cycle=now%16.7;float cheeky=cycle>11.5&&cycle<14?Mathf.Sin((float)((cycle-11.5)/2.5)*Mathf.PI):0;
   float breath=.5f+.5f*Mathf.Sin((float)now*.8f);
   float seatSmile=clipName==MotionLibraryV2.HandsTogetherClip?7+3*breath:clipName==MotionLibraryV2.LegUpClip?4+4*breath:0;
   if(clipName==MotionLibraryV2.HeelSitClip)cheeky*=.5f;
   float grin=PortraitWeight*(clipName==MotionLibraryV2.HandBehindHead?15:clipName==MotionLibraryV2.LeanIn?10:6);
   cheeky=Mathf.Max(cheeky,PortraitWeight*(clipName==MotionLibraryV2.HandBehindHead?.31f:clipName==MotionLibraryV2.ShoulderLook?.20f:.12f));
   Face(corners,40+grin+seatSmile+6*breath+playful*20+(clipName=="M_36"?15:0)*MouthGestureWeight);Face(softBrow,75+playful*8);
   Face(catMouth,18+cheeky*20+playful*14+(clipName=="M_36"?4:24)*MouthGestureWeight);Face(tongue,Mathf.Max(cheeky*.38f,playful*.5f)*100);Face(blush,14+playful*12+PortraitWeight*(clipName==MotionLibraryV2.ShoulderLook?11:6));
   // Unequal intervals and an occasional double blink, with rounded smiling eyes
   // only during brief reactions. The resting eye shape is fully open.
   // Smile/blink weights share a budget so lids never invert.
   double phase=now%11.3;float closed=Mathf.Max(BlinkPulse(phase,2.1),Mathf.Max(BlinkPulse(phase,6.6),Mathf.Max(BlinkPulse(phase,6.92),BlinkPulse(phase,10.4))));
   Face(blink,closed);Face(smile,(1-closed/100)*Mathf.Max(cheeky*90,response*85));
  }
  static float BlinkPulse(double phase,double start){double t=(phase-start)/.21;return t>0&&t<1?Mathf.Sin((float)t*Mathf.PI)*100:0;}
  public void Dispose(){
   if(!ownsMaterials)return;
   if(skin)skin.sharedMaterials=sharedMaterials;
   foreach(var m in materials)if(m){if(Application.isPlaying)UnityEngine.Object.Destroy(m);else UnityEngine.Object.DestroyImmediate(m);}
  }
 }
}
