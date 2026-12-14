using UnityEngine;

namespace MintUnityFull {
 public sealed partial class MintRigV2 {
  sealed class LapArm {
   public Transform shoulder,upper,elbow,wrist,middle,pinky,index,hip,knee;
   public Transform[] fingers;public Quaternion[] relaxed;
   public Vector3 filteredShoulder,shoulderSpeed;
   public double lastSample=double.NegativeInfinity;
   public float side;public bool placed;
  }
  readonly LapArm[] lapArms=new LapArm[2];
  Vector3 poseContact;
  int seriousBrow,oneBrow,eyeOpen,eyeCorner,focusedEye,smirk,softSmile,mouthOpen;
  float liftReaction,reclinePhase,clipPhase;

  void BindKeqingPose(){
   for(int i=0;i<2;i++){
    string s=i==0?"左":"右";
    lapArms[i]=new LapArm{upper=bones[s+"腕"],elbow=bones[s+"ひじ"],wrist=bones[s+"手首"],
     middle=bones[s+"中指１"],pinky=bones[s+"小指１"],index=bones[s+"人指１"],
     hip=bones[s+"足"],knee=bones[s+"ひざ"],side=i==0?-1:1};
    var arm=lapArms[i];bones.TryGetValue(s+"肩",out arm.shoulder);
    arm.fingers=System.Array.FindAll(arm.wrist.GetComponentsInChildren<Transform>(),t=>t.name.Contains("指")&&!t.name.EndsWith("先"));
    arm.relaxed=System.Array.ConvertAll(arm.fingers,t=>t.localRotation);
   }
   fits=Resources.Load<HandContactProfile>("KeqingHandContacts");
   var mesh=skin.sharedMesh;
   seriousBrow=mesh.GetBlendShapeIndex("真面目");oneBrow=mesh.GetBlendShapeIndex("上左");
   eyeOpen=mesh.GetBlendShapeIndex("びっくり");eyeCorner=mesh.GetBlendShapeIndex("眼角上");
   focusedEye=mesh.GetBlendShapeIndex("怒り目");
   smirk=mesh.GetBlendShapeIndex("にやり");softSmile=mesh.GetBlendShapeIndex("刻晴_浅笑");mouthOpen=mesh.GetBlendShapeIndex("え");
  }
  internal float ClipPhase => clipPhase;
  float contactBlend;
  float rearHandWeight,rearPlane;
  Quaternion rearOrientation;
  Quaternion rearUpperBase,rearElbowBase,rearWristBase;

  void PlaceRearHand(LapArm arm,bool cheek){
   arm.placed=true;
   var up=rearOrientation*Vector3.up;
   var screenRight=rearOrientation*Vector3.right;
   var towardCamera=rearOrientation*Vector3.back;
   var head=bones["頭"];
   var faceUp=head.TransformDirection(headUp);
   var faceForward=head.TransformDirection(headForward);
   var faceSide=(P("左目")-P("右目")).normalized;
   var surface=cheek?(faceSide*.85f-faceUp*.38f+faceForward*.22f).normalized:up;
   var direction=cheek?Vector3.ProjectOnPlane(faceUp-faceForward*.24f,surface).normalized:
    (screenRight*.87f+towardCamera*.49f).normalized;
   var wrist=arm.wrist.position;
   var oldRotation=arm.wrist.rotation;
   var handFrame=Quaternion.LookRotation(arm.middle.position-wrist,arm.pinky.position-arm.index.position);
   var turn=Quaternion.LookRotation(direction,Vector3.Cross(surface,direction)*arm.side)*Quaternion.Inverse(handFrame);
   Vector3 target;
   if(cheek){
    // The palm pad sits on the lower cheek. Let the fingers follow its slope towards the temple.
    var cheekPoint=(P("左目")+P("右目"))*.5f+faceSide*.053f-faceUp*.051f-faceForward*.005f;
    target=cheekPoint+surface*.024f-turn*(arm.middle.position-wrist)*.78f;
   }else{
    // Reach forwards from the shoulder and lay the palm along the projected taskbar edge.
    target=arm.upper.position+screenRight*.205f+towardCamera*.045f;
    target+=up*(rearPlane+.014f-Vector3.Dot(up,target));
   }
   var pole=cheek?-up+screenRight*.30f-towardCamera*.40f:-up+screenRight*.60f+towardCamera;
   var upperBefore=arm.upper.localRotation;var elbowBefore=arm.elbow.localRotation;
   AimArm(arm.upper,arm.elbow,arm.wrist,target,elbowPole:pole);
   if(!cheek){
    // Turn the sleeve opening clear of the upper arm without lifting the resting palm.
    var forearm=arm.elbow.rotation;
    arm.upper.rotation=Quaternion.AngleAxis(-10f,arm.elbow.position-arm.upper.position)*arm.upper.rotation;
    arm.elbow.rotation=forearm;
   }
   arm.wrist.rotation=turn*oldRotation;
   for(int i=0;i<arm.fingers.Length;i++){
    var finger=arm.fingers[i];
    finger.localRotation=Quaternion.Slerp(finger.localRotation,arm.relaxed[i],rearHandWeight);
    if(finger.childCount==0)continue;
    var segment=finger.GetChild(0).position-finger.position;
    if(!cheek){
     // The relaxed thumb points below the palm in this rig. Bring each pad onto
     // the ledge with its own segment length and its original spread in the plane.
     float pad=finger.name.EndsWith("０")?.009f:finger.name.EndsWith("１")?.007f:.005f;
     float rise=Mathf.Clamp(rearPlane+pad-Vector3.Dot(up,finger.position),-segment.magnitude*.6f,segment.magnitude*.6f);
     var flat=Vector3.ProjectOnPlane(segment,up).normalized*Mathf.Sqrt(Mathf.Max(0,segment.sqrMagnitude-rise*rise))+up*rise;
     finger.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(segment,flat),rearHandWeight)*finger.rotation;
    }else if(!finger.name.Contains("親指")){
     float bend=finger.name.EndsWith("１")?5:9;
     finger.rotation=Quaternion.AngleAxis(bend*rearHandWeight,Vector3.Cross(segment,-surface))*finger.rotation;
    }
   }
   if(rearHandWeight<1){
    var wristRotation=arm.wrist.rotation;
    arm.upper.localRotation=Quaternion.Slerp(upperBefore,arm.upper.localRotation,rearHandWeight);
    arm.elbow.localRotation=Quaternion.Slerp(elbowBefore,arm.elbow.localRotation,rearHandWeight);
    arm.wrist.rotation=Quaternion.Slerp(oldRotation,wristRotation,rearHandWeight);
   }
  }
  // Measure skirt clearance outwards for a hand beside the leg, then
  // upwards when it lands on the upper thigh or on the desk in side-lying.
  public Vector3 RestContactNormal(bool leftHand){
   var side=Vector3.ProjectOnPlane(P("右足")-P("左足"),Vector3.up).normalized*(leftHand?-1:1);
   float reclining=contactClip=="M_27"?1:IsContactTransition(contactClip)?reclinePhase:0;
   return Vector3.Slerp(side,Vector3.up,reclining);
  }
  void RestHand(LapArm arm,float sideLying,float weight,double now,float dt) {
   bool transition=IsContactTransition(contactClip);
   bool traveling=transition&&clipPhase>0&&clipPhase<1&&contactBlend>0;
   if(weight<=0&&!traveling)return;
   arm.placed=true;
   var across=Vector3.ProjectOnPlane(P("右足")-P("左足"),Vector3.up).normalized;
   var outward=across*arm.side;
   var front=Vector3.Cross(across,Vector3.up);
   float seatedWeight=weight*(1-sideLying);
   // A shared, slowly varying breath lifts the clavicles. The two wrists
   // trail this movement by slightly different amounts.
   double rhythm=now*1.48+.22*System.Math.Sin(now*.46);
   float inhale=(float)System.Math.Sin(rhythm);
   double armBeat=rhythm-.70-arm.side*(.80+.14*System.Math.Sin(now*.37));
   float swing=(float)System.Math.Sin(armBeat);
   float wristBeat=(float)System.Math.Sin(armBeat-.29);
   float fingers=(float)System.Math.Sin(armBeat-.69);
   if(arm.shoulder&&seatedWeight>0)
    arm.shoulder.rotation=Quaternion.AngleAxis(inhale*1.25f*seatedWeight,Vector3.Cross(outward,Vector3.up))*arm.shoulder.rotation;
   var shoulder=model.InverseTransformPoint(arm.upper.position)-model.InverseTransformPoint(pelvis.position);
   if(dt<=0||now-arm.lastSample>.20||now<arm.lastSample){
    arm.filteredShoulder=shoulder;arm.shoulderSpeed=Vector3.zero;
   }else arm.filteredShoulder=Vector3.SmoothDamp(arm.filteredShoulder,shoulder,ref arm.shoulderSpeed,.19f,.8f,dt);
   arm.lastSample=now;
   var lag=Vector3.ClampMagnitude(model.TransformVector(arm.filteredShoulder-shoulder),.013f);
   var wrist=arm.wrist.position;
   var thigh=arm.knee.position-arm.hip.position;
   var thighForward=Vector3.ProjectOnPlane(thigh,Vector3.up).normalized;
   // Let the arm hang from its shoulder, with the slight bend of a relaxed elbow.
   float length=(arm.elbow.position-arm.upper.position).magnitude+(wrist-arm.elbow.position).magnitude;
   var seated=arm.upper.position+length*(Vector3.down*.865f+outward*.275f+front*.16f);
   seated+=front*(swing*.009f)+Vector3.up*(inhale*.002f)+lag;
   var seatDirection=(Vector3.down+front*(.13f+.060f*wristBeat)).normalized;
   var seatWidth=Vector3.Cross(outward,seatDirection)*arm.side;
   var seatFrame=Quaternion.LookRotation(seatDirection,seatWidth);

   var resting=arm.hip.position+thigh*.62f+Vector3.up*.104f+model.TransformDirection(new Vector3(.004f,0,.008f));
   var authoredDirection=Vector3.ProjectOnPlane(arm.middle.position-wrist,Vector3.up).normalized;
   var lyingDirection=(Vector3.Slerp(authoredDirection,thighForward,.75f)+Vector3.down*.24f).normalized;
   var lyingFrame=Quaternion.Euler(5,0,24)*Quaternion.LookRotation(lyingDirection,Vector3.Cross(Vector3.up,lyingDirection)*arm.side);
   var handFrame=Quaternion.LookRotation(arm.middle.position-wrist,arm.pinky.position-arm.index.position);
   var authored=arm.wrist.rotation;
   var rotation=Quaternion.Slerp(seatFrame,lyingFrame,sideLying)*Quaternion.Inverse(handFrame)*authored;
   var goal=Vector3.Lerp(wrist,Vector3.Lerp(seated,resting,sideLying),weight);
   if(transition){
    float arc=Mathf.Sin(Mathf.PI*reclinePhase)*contactBlend;
    goal+=Vector3.up*(arc*(arm.side<0?.055f:.13f));
    if(arm.side>0)goal+=outward*(arc*.13f);
   }
   if(track!=null)goal+=RestContactNormal(arm.side<0)*track.Sample(arm.side<0,clipPhase)*contactBlend;
   AimArm(arm.upper,arm.elbow,arm.wrist,goal,outward,seatedWeight);
   arm.wrist.rotation=Quaternion.Slerp(authored,rotation,weight);
   for(int j=0;j<arm.fingers.Length;j++){
    var finger=arm.fingers[j];
    finger.localRotation=Quaternion.Slerp(finger.localRotation,arm.relaxed[j],weight*Mathf.Lerp(.78f,.62f,sideLying));
    if(seatedWeight>0&&!finger.name.Contains("親指")){
     var curl=Vector3.Cross(seatDirection,-outward).normalized;
     float taper=finger.name.Contains("小指")?1.16f:finger.name.Contains("人指")?.80f:1;
     float bend=finger.name.EndsWith("２")?17+4*fingers:
      finger.name.EndsWith("３")?8+2*(float)System.Math.Sin(armBeat-.85):4+1.5f*wristBeat;
     finger.rotation=Quaternion.AngleAxis(bend*taper*seatedWeight,curl)*finger.rotation;
    }
   }
  }

  string contactClip;
  HandContactProfile fits;
  HandContactProfile.Track track;
#if UNITY_EDITOR
  public void ClearContactProfileForBake(){ fits=null; track=null; }
#endif

  void SupportThinkingElbow(float weight) {
   if(weight<=0)return;
   var hand=lapArms[0];hand.placed=true;
   var wrist=hand.wrist.position;
   var across=Vector3.ProjectOnPlane(P("右腕")-P("左腕"),Vector3.up).normalized;
   var forward=Vector3.Cross(across,Vector3.up);
   var direction=(across*.78f-forward*.64f+Vector3.up*.38f).normalized;
   var palm=Vector3.ProjectOnPlane(-Vector3.up*.89f-forward*.45f,direction).normalized;
   var frame=Quaternion.LookRotation(hand.middle.position-wrist,hand.pinky.position-hand.index.position);
   var rotation=Quaternion.LookRotation(direction,Vector3.Cross(palm,direction))*Quaternion.Inverse(frame)*hand.wrist.rotation;
   var heldRotation=Quaternion.Slerp(hand.wrist.rotation,rotation,weight);
   hand.wrist.rotation=heldRotation;
   for(int j=0;j<hand.fingers.Length;j++){
    var finger=hand.fingers[j];
    finger.localRotation=Quaternion.Slerp(finger.localRotation,hand.relaxed[j],weight*.96f);
    if(finger.name.Contains("親指")||finger.childCount==0)continue;
    var segment=finger.GetChild(0).position-finger.position;
    var axis=Vector3.Cross(segment,palm).normalized;
    float curl=finger.name.EndsWith("２")?48f:finger.name.EndsWith("３")?17f:4f;
    if(finger.name.Contains("薬指")||finger.name.Contains("小指"))curl*=1.22f;
    finger.rotation=Quaternion.AngleAxis(curl*weight,axis)*finger.rotation;
   }
   // The PIP joints form the supporting ridge. Pose the fingers first so
   // bending them cannot move the contact away from the elbow.
   var knuckles=(P("左中指２")+P("左人指２"))*.5f;
   var target=lapArms[1].elbow.position+Vector3.down*.046f-(knuckles-wrist);
   if(track!=null){target.y+=track.Sample(true,clipPhase);target+=track.PalmShift(clipPhase);}
   AimArm(hand.upper,hand.elbow,hand.wrist,Vector3.Lerp(wrist,target,weight));
   hand.wrist.rotation=heldRotation;
  }
  static bool IsContactTransition(string clip)=>clip=="M_28"||clip=="M_29"||clip=="M_30"||clip=="M_31";
  void PlaceLapHands(string clip,double now,float dt){
   bool transition=IsContactTransition(clip);
   foreach(var arm in lapArms)arm.placed=false;
   if(fittedSeat)return;
   // These authored loops already use one arm on the ledge. The seated
   // thigh-rest solver would pull the free hand back down during the gesture.
   if(clip=="M_32"||clip=="M_33"||clip=="M_34"||clip=="M_35"||clip=="M_36")return;
   if(clip=="A3"){
    // In the opening and closing gesture the raised arm swings back past
    // the torso. Follow it only once the original animation presents the elbow.
    float hold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.075f,clipPhase))*
     (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.865f,.925f,clipPhase)));
    SupportThinkingElbow(contactBlend*hold);return;
   }
   bool front=clip=="B1";
   if(front||clip=="M_00"||clip=="M_08"||clip=="M_27"||transition){
    float side=transition?reclinePhase:clip=="M_27"?1:0;
    foreach(var arm in lapArms) {
     float weight=contactBlend;
     if(arm.side>0)weight*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.48f,side));
     RestHand(arm,arm.side<0?side:0,weight,now,dt);
    }
    return;
   }
   foreach(var arm in lapArms){
    float sitting=poseContact.x,sideRest=arm.side<0?poseContact.z:0;
    float weight=Mathf.Clamp01(sitting+sideRest)*contactBlend;
    if(weight<.001f)continue;
    var hip=arm.hip.position;var thigh=arm.knee.position-hip;
    var original=arm.wrist.position;
    float height=original.y-hip.y;
    // Preserve raised gestures and the supporting hand on the desk.
    float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.255f,height));
    weight*=near*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,.32f,Vector3.ProjectOnPlane(original-hip,Vector3.up).magnitude)));
    if(weight<.001f)continue;
    arm.placed=true;
    var across=(P("右足")-P("左足")).normalized;
    var onThigh=Vector3.Lerp(hip,arm.knee.position,Mathf.Lerp(arm.side<0?.43f:.38f,.57f,sideRest));
    float sleeveClearance=clip=="B4"||clip=="B6"?.199f:clip=="D2"?.191f:.187f;
    var target=onThigh+Vector3.up*Mathf.Lerp(sleeveClearance,.125f,sideRest)+Vector3.ProjectOnPlane(across,Vector3.up)*(arm.side*.019f);
    var restingDirection=(Vector3.ProjectOnPlane(thigh,Vector3.up).normalized-Vector3.ProjectOnPlane(across,Vector3.up)*(arm.side*.18f)+Vector3.down*Mathf.Lerp(.18f,.29f,sideRest)).normalized;
    var width=Vector3.Cross(Vector3.up,restingDirection)*arm.side;
    var handFrame=Quaternion.LookRotation(arm.middle.position-original,arm.pinky.position-arm.index.position);
    var rotation=Quaternion.LookRotation(restingDirection,width)*Quaternion.Inverse(handFrame)*arm.wrist.rotation;
    var wristRotation=arm.wrist.rotation;
    var goal=Vector3.Lerp(original,target,weight);
    AimArm(arm.upper,arm.elbow,arm.wrist,goal);
    arm.wrist.rotation=Quaternion.Slerp(wristRotation,rotation,weight);
    for(int i=0;i<arm.fingers.Length;i++){
     var finger=arm.fingers[i];
     finger.localRotation=Quaternion.Slerp(finger.localRotation,arm.relaxed[i],weight*.72f);
    }
   }
   if(clip=="B6"){
    // Lift the right hand before the high knee reaches it. The hand rejoins
    // the authored overhead gesture once it has cleared the rising front hem.
    float lead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.105f,.17f,clipPhase))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.215f,.285f,clipPhase)));
    if(lead>0){
     var arm=lapArms[1];
     arm.placed=true;
     var keep=arm.wrist.rotation;
     var outward=Vector3.ProjectOnPlane(P("右足")-P("左足"),Vector3.up).normalized;
     AimArm(arm.upper,arm.elbow,arm.wrist,arm.wrist.position+(Vector3.up*.116f+outward*.045f)*lead);
     arm.wrist.rotation=keep;
    }
   }
  }

  internal void SetContactPhase(string clip,float phase,float blend){
   clipPhase=phase;contactBlend=blend;
   if(!keqing)return;
   if(contactClip!=clip){contactClip=clip;track=fits?fits.Find(clip):null;}
   if(clip=="M_28"||clip=="M_29")reclinePhase=Mathf.SmoothStep(0,1,phase);
   else if(clip=="M_30"||clip=="M_31")reclinePhase=1-Mathf.SmoothStep(0,1,phase);
  }

  void KeqingExpression(double now,float dt,bool dragging,string clip){
   float t=(float)(now%113),rest=Mathf.Clamp01(poseContact.y+poseContact.z);
   double phase=now%11.3;
   float closed=Mathf.Max(BlinkPulse(phase,2.1),Mathf.Max(BlinkPulse(phase,6.6),Mathf.Max(BlinkPulse(phase,6.92),BlinkPulse(phase,10.4))));
   float open=1-closed/100;
   float glance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,1,Mathf.Sin(t*1.27f+.7f)));
   float mood=.5f+.5f*Mathf.Sin(t*.78f);
   float age=(float)(now-reaction);
   float touch=age>=0&&age<2.4f?Mathf.Sin(age/2.4f*Mathf.PI):0;
   bool stroking=clip=="D1"||clip=="D2";
   float warmth=Mathf.Max(touch,stroking?.70f:0);
   liftReaction=dt<=0?(dragging?1:0):Mathf.Lerp(liftReaction,dragging?1:0,1-Mathf.Exp(-10*dt));
   warmth*=1-liftReaction;
   if(clip==MotionLibraryV2.HeelSitClip)rest=Mathf.Max(rest,.28f);
   if(clip==MotionLibraryV2.HandsTogetherClip)warmth=Mathf.Max(warmth,.19f+.08f*mood);
   if(clip==MotionLibraryV2.LegUpClip)glance=Mathf.Max(glance,.25f+.2f*mood);
   if(clip==MotionLibraryV2.HandBehindHead)warmth=Mathf.Max(warmth,.30f*PortraitWeight);
   if(clip==MotionLibraryV2.LeanIn)glance=Mathf.Max(glance,.75f*PortraitWeight);
   if(clip==MotionLibraryV2.ShoulderLook)glance=Mathf.Max(glance,.9f*PortraitWeight);
   float focus=(1-.55f*rest)*(1-.72f*warmth);
   Face(seriousBrow,49*focus+13*glance+12*liftReaction);
   Face(oneBrow,9+23*glance+28*liftReaction);
   Face(softBrow,7+19*rest+47*warmth);
   Face(eyeCorner,(13+13*focus)*open);
   Face(eyeOpen,(6+6*focus+23*liftReaction)*open);
   Face(focusedEye,(14+14*glance)*focus*(1-liftReaction)*open);
   Face(corners,22+11*mood+19*rest+15*warmth);
   Face(softSmile,24+15*mood+17*rest+35*warmth-18*liftReaction+PortraitWeight*(clip==MotionLibraryV2.ShoulderLook?8:5));
   Face(smirk,11+8*glance+9*rest+(clip==MotionLibraryV2.ShoulderLook?10*PortraitWeight:0));
   Face(mouthOpen,2+3*mood+10*liftReaction+9*warmth+(clip=="M_36"?5:25)*MouthGestureWeight);
   Face(blink,closed);
   Face(smile,open*(3+6*rest+23*warmth));
  }
 }
}
