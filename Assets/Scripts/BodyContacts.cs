using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull {
 public sealed partial class MintRigV2 {
  sealed class ContactArm {
   public Transform upper, elbow, wrist;
   public Transform[] fingers;
  }

  readonly ContactArm[] contactArms = new ContactArm[2];
  Transform contactChest;
  bool lacrimosaBody;

  void BindBodyContacts(GameObject root) {
   contactChest = bones["上半身2"];
   lacrimosaBody = root.GetComponent<LacrimosaRig>() != null;
   for (int i=0;i<2;i++) {
    string side=HandSides[i];
    var wrist=bones[side+"手首"];
    var fingers=new List<Transform>{wrist};
    foreach(var joint in wrist.GetComponentsInChildren<Transform>())
     if(joint.name.StartsWith(side) && joint.name.Contains("指")) fingers.Add(joint);
    contactArms[i]=new ContactArm{upper=bones[side+"腕"],elbow=bones[side+"ひじ"],wrist=wrist,fingers=fingers.ToArray()};
   }
  }

  // Separate the two envelopes along the shoulder axis. Only close, facing
  // hands need correction; the reach, wrist orientation and finger curl stay authored.
  void FitClasp(float weight) {
   var left=contactArms[0];var right=contactArms[1];
   var across=(left.upper.position-right.upper.position).normalized;
   float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.26f,
       Vector3.Distance(left.wrist.position,right.wrist.position)));
   if(near<=0)return;
   float leftEdge=float.PositiveInfinity,rightEdge=float.NegativeInfinity;
   foreach(var t in left.fingers)leftEdge=Mathf.Min(leftEdge,Vector3.Dot(t.position,across));
   foreach(var t in right.fingers)rightEdge=Mathf.Max(rightEdge,Vector3.Dot(t.position,across));
   float shift=Mathf.Clamp((rightEdge-leftEdge+.016f)*.5f,0,.085f)*near*weight;
   ShiftHand("左",across*shift);ShiftHand("右",-across*shift);
  }

  // The palm and fingertips rest on the upper envelope of either thigh.
  // Near a hip the envelope also covers the flesh above the femoral head.
  void RestAboveLap(int index,float weight,bool forearm=false) {
   if(weight<=0)return;
   var arm=contactArms[index];float lift=0,armLift=0;
   for(int j=0;j<2;j++) {
    var thigh=skirtLegs[j].thigh.position;var knee=skirtLegs[j].knee.position;
    var segment=knee-thigh;var flat=Vector3.ProjectOnPlane(segment,Vector3.up);
    float length=flat.magnitude;
    if(length<.065f)continue;
    var direction=flat/length;
    float Clearance(Vector3 p,float pad) {
     float along=Mathf.Clamp(Vector3.Dot(p-thigh,direction)/length,0,1);
     var center=thigh+along*segment;
     float distance=Vector3.ProjectOnPlane(p-center,Vector3.up).magnitude;
     float radius=Mathf.Lerp(lacrimosaBody?.120f:.134f,lacrimosaBody?.062f:.077f,along);
     float reach=radius+pad;
     if(distance>=reach || p.y<center.y-.15f)return 0;
     float height=center.y+Mathf.Sqrt(Mathf.Max(0,reach*reach-distance*distance));
     return Mathf.Clamp(height-p.y,0,.19f);
    }
    foreach(var t in arm.fingers)lift=Mathf.Max(lift,Clearance(t.position,t==arm.wrist?.027f:.020f));
    if(forearm){
     for(int k=0;k<=3;k++)armLift=Mathf.Max(armLift,Clearance(Vector3.Lerp(arm.elbow.position,arm.wrist.position,k*.25f),.031f));
    }
   }
   if(armLift<=0){ShiftHand(HandSides[index],Vector3.up*(lift*weight));return;}
   var wrist=arm.wrist.position+Vector3.up*(Mathf.Max(lift,armLift)*weight);
   var pole=arm.elbow.position-arm.upper.position+Vector3.up*(armLift*2*weight);
   var palm=arm.wrist.rotation;
   SeatTransitionIK.Place(arm.upper,arm.elbow,arm.wrist,wrist,Vector3.ProjectOnPlane(pole,wrist-arm.upper.position));
   arm.wrist.rotation=palm;
  }

  void SeparateShins(float weight) {
   var left=skirtLegs[0];var right=skirtLegs[1];
   var la=bones["左足首"];var ra=bones["右足首"];
   var axis=Vector3.ProjectOnPlane(left.thigh.position-right.thigh.position,Vector3.up).normalized;
   float needed=0;
   for(int i=0;i<=4;i++){
    float u=i*.25f;
    var point=Vector3.Lerp(left.knee.position,la.position,u);
    for(int j=0;j<=4;j++){
     float v=j*.25f;
     var delta=point-Vector3.Lerp(right.knee.position,ra.position,v);
     float lateral=Vector3.Dot(delta,axis);
     float depth=(delta-axis*lateral).magnitude;
     float clearance=Mathf.Lerp(.126f,.088f,(u+v)*.5f);
     if(depth<clearance){
      float width=Mathf.Sqrt(clearance*clearance-depth*depth);
      needed=Mathf.Max(needed,(width-lateral)/(1+(u+v)*.5f));
     }
    }
   }
   float move=Mathf.Min(.15f,Mathf.Max(0,needed))*weight;
   if(move<=0)return;
   for(int i=0;i<2;i++){
    var thigh=skirtLegs[i].thigh;var ankle=i==0?la:ra;
    var q=ankle.rotation;var leg=ankle.position-thigh.position;
    thigh.rotation=Quaternion.FromToRotation(leg,leg+axis*(i==0?move:-move))*thigh.rotation;
    ankle.rotation=q;
   }
  }

  void ClearFoldedArms(string clip,float w) {
   float hold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.078f,clipPhase))*
       (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,.96f,clipPhase)))*w;
   var front=contactChest.TransformDirection(chestForward);
   for(int i=0;i<2;i++){
    var arm=contactArms[i];
    float depth=Vector3.Dot(arm.elbow.position-contactChest.position,front);
    float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.22f,depth));
    float fit=hold*near;
    if(i==1&&clip=="A3"&&!keqing&&!lacrimosaBody)fit=hold;
    var goal=arm.wrist.position+front*(.080f*fit);var palm=arm.wrist.rotation;
    var guide=arm.elbow.position+front*(.15f*fit);
    SeatTransitionIK.Place(arm.upper,arm.elbow,arm.wrist,goal,Vector3.ProjectOnPlane(guide-arm.upper.position,goal-arm.upper.position));
    arm.wrist.rotation=palm;
   }
  }

  void SpreadRestingFeet(float weight) {
   var left=bones["左足首"];var right=bones["右足首"];
   var lToe=bones["左つま先"];var rToe=bones["右つま先"];
   var lm=Vector3.Lerp(left.position,lToe.position,.55f);
   var rm=Vector3.Lerp(right.position,rToe.position,.55f);
   var direction=(lm-rm).normalized;
   float distance=Vector3.Distance(lm,rm);
   float offset=Mathf.Clamp((.114f-distance)*.6f,0,.041f)*weight;
   if(offset<=0)return;
   for(int i=0;i<2;i++){
    var thigh=skirtLegs[i].thigh;var ankle=i==0?left:right;
    var leg=ankle.position-thigh.position;var foot=ankle.rotation;
    thigh.rotation=Quaternion.FromToRotation(leg,leg+direction*(i==0?offset:-offset))*thigh.rotation;
    ankle.rotation=foot;
   }
  }
  void ClearLowArms(float weight) {
   var front=contactChest.TransformDirection(chestForward);
   for(int i=0;i<2;i++){
    var arm=contactArms[i];
    var outward=(arm.upper.position-contactArms[1-i].upper.position).normalized;
    var delta=arm.elbow.position-skirtLegs[i].thigh.position;
    float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.46f,delta.magnitude));
    var axis=(outward*.75f+front*.65f).normalized;
    var goal=arm.wrist.position+axis*(.088f*near*weight);var palm=arm.wrist.rotation;
    var guide=arm.elbow.position+axis*(.18f*near*weight);
    SeatTransitionIK.Place(arm.upper,arm.elbow,arm.wrist,goal,Vector3.ProjectOnPlane(guide-arm.upper.position,goal-arm.upper.position));
    arm.wrist.rotation=palm;
   }
  }
  void FitBodyContacts(string clip) {
   float w=contactBlend;
   if(w<=0||string.IsNullOrEmpty(clip))return;
   bool referenceSeat=clip=="B7_L"||clip=="B7_R";
   bool referenceGesture=clip.Length==4&&clip[0]=='G'&&clip[2]=='_';
   if(referenceGesture||referenceSeat){
    ClearLowArms(w);
    if(lacrimosaBody)FitClasp(w);
   }
   if(((keqing||lacrimosaBody)&&referenceSeat) || (keqing&&(clip=="H1_includeEmo"||clip=="G3_L"||clip=="G3_R")))SeparateShins(w);
   if(lacrimosaBody&&(clip=="M_30"||clip=="M_31"))SpreadRestingFeet(w);
   if(!keqing&&!lacrimosaBody&&(clip=="M_06"||clip=="M_14")){
    var hand=contactArms[0].wrist.position;
    float close=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.26f,Vector3.Distance(hand,contactChest.position)));
    ShiftHand("左",contactChest.TransformDirection(chestForward)*(.021f*close*w));
   }
   if(lacrimosaBody&&clip=="F1"){
    var arm=contactArms[1];var head=(Vector3)a[2];float gap=1;
    foreach(var finger in arm.fingers)gap=Mathf.Min(gap,Vector3.Distance(head,finger.position));
    ShiftHand("右",(arm.wrist.position-head).normalized*(Mathf.Clamp(.152f-gap,0,.04f)*w));
   }
   bool clasp=clip=="D1"||clip=="D2"||clip=="E1"||clip=="E2";
   if(clasp||clip=="A4"||clip=="A1"||clip=="F2"||lacrimosaBody&&clip=="B6")FitClasp(w);
   if(keqing&&(clip=="E2"||clip=="A1"||clip=="A2") || (keqing||lacrimosaBody)&&clip=="D1")SeparateShins(w);
   if(clip=="B6"&&!keqing){RestAboveLap(0,w,true);RestAboveLap(1,w,true);}
   if(!keqing&&(clip=="B4"||clip=="B3") || clip=="M_06"||clip=="M_14"||clip=="M_04"||clip=="M_12"){
    // Calibrated against the skinned hand and stocking, leaving a few
    // millimetres of clearance when the fingers rest against the thigh.
    float lapFit=lacrimosaBody?(clip=="B3"?.775f:clip=="B4"?.755f:1):1;
    RestAboveLap(0,w*lapFit);RestAboveLap(1,w*lapFit);
   }
   if(clip=="M_27"||IsContactTransition(clip)||clip=="M_32"||clip=="M_33"||clip=="M_34"||clip=="M_35"||clip=="M_36"){
    bool forearm=keqing&&clip=="M_35" || lacrimosaBody&&(clip=="M_33"||clip=="M_35"||clip=="M_36");
    float lapFit=1;
    if(lacrimosaBody&&(clip=="M_27"||clip=="M_34")){
     float sway=.5f-.5f*Mathf.Cos(clipPhase*2*Mathf.PI);
     lapFit=.710f+(clip=="M_27"?.085f:.060f)*sway;
    }
    RestAboveLap(0,w*lapFit,forearm);
   }
   if(clip=="A3"||clip=="A4")ClearFoldedArms(clip,w);
   if(clip=="A1") {
    var front=contactChest.TransformDirection(chestForward);
    float hang=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.11f,.23f,contactArms[0].wrist.position.y-skirtLegs[0].thigh.position.y));
    ShiftHand("左",front*((lacrimosaBody?.087f:keqing?.065f:.032f)*hang*w));
   }
  }
 }
}

