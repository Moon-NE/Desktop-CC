using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
    internal sealed class DafeiyuHands {
        sealed class Arm {
            public Transform upper,elbow,wrist,middle,knee,hip,ankle,tip,eye;
            public Transform[] fingers,tips;
            public float[] curlFactors;
            public Quaternion[] rest;
            public float sign;
            public Vector3 previousReach;
            public Quaternion previousRotation;
            public bool following;
            public Quaternion palmFrame;
            public Vector3 Pad=>Vector3.Lerp(wrist.position,middle.position,.73f);
        }
        readonly Arm[] arms=new Arm[2];
        readonly DafeiyuLapSurface lap;
        readonly Transform head;
        readonly Vector3 headUp,headFront;
        public DafeiyuHands(Dictionary<string,Transform> bones,SkinnedMeshRenderer skin,DafeiyuOutfit outfit){
            lap=new DafeiyuLapSurface(skin,outfit,bones["左つま先"],bones["右つま先"]);
            head=bones["頭"];headUp=head.InverseTransformDirection(Vector3.up);headFront=head.InverseTransformDirection(outfit.transform.forward);
            for(int i=0;i<2;i++){
                string s=i==0?"左":"右";Transform B(string n)=>bones[s+n];
                var arm=new Arm{upper=B("腕"),elbow=B("ひじ"),wrist=B("手首"),middle=B("中指１"),knee=B("ひざ"),hip=B("足"),ankle=B("足首"),tip=B("中指３"),eye=B("目"),sign=i==0?-1:1};
                arm.fingers=arm.wrist.GetComponentsInChildren<Transform>().Where(f=>f.name.Contains("指") &&
                    (f.name.EndsWith("１")||f.name.EndsWith("２")||f.name.EndsWith("３")) && f.childCount>0).ToArray();
                arm.rest=arm.fingers.Select(f=>f.localRotation).ToArray();
                arm.tips=arm.fingers.Select(f=>f.GetChild(0)).ToArray();
                arm.curlFactors=arm.fingers.Select(f=>f.name.Contains("親指")?0f:(f.name.EndsWith("２")?1f:.52f)*(f.name.Contains("小指")||f.name.Contains("薬指")?1.20f:1f)).ToArray();
                arm.palmFrame=Quaternion.Inverse(arm.wrist.rotation)*Quaternion.LookRotation(arm.middle.position-arm.wrist.position,B("小指１").position-B("人指１").position);
                arms[i]=arm;
            }
        }

        static void LimitWrist(Arm arm,float limit){
            var fore=(arm.wrist.position-arm.elbow.position).normalized;
            var hand=(arm.middle.position-arm.wrist.position).normalized;
            if(Vector3.Dot(fore,hand)>=Mathf.Cos(limit*Mathf.Deg2Rad))return;
            var direction=Vector3.RotateTowards(fore,hand,limit*Mathf.Deg2Rad,0);
            arm.wrist.rotation=Quaternion.FromToRotation(hand,direction)*arm.wrist.rotation;
        }

        static void Place(Arm a,Vector3 pad,Vector3 direction,Vector3 outside,Vector3 elbowOut,float weight,float curl){
            if(weight<=0)return;
            direction.Normalize();
            var width=Vector3.Cross(outside,direction)*a.sign;
            if(width.sqrMagnitude<.00001f)return;
            var rotation=Quaternion.LookRotation(direction,width)*Quaternion.Inverse(a.palmFrame);
            var localPad=a.wrist.InverseTransformDirection(a.Pad-a.wrist.position);
            var authored=a.wrist.rotation;
            var original=a.Pad;
            rotation=Quaternion.Slerp(authored,rotation,weight);
            var target=Vector3.Lerp(original,pad,weight)-rotation*localPad;
            var axis=(target-a.upper.position).normalized;
            var elbow=Vector3.ProjectOnPlane(a.elbow.position-a.upper.position,axis);
            var preferred=Vector3.ProjectOnPlane(-direction+elbowOut*.38f,axis);
            if(preferred.sqrMagnitude>.0001f)elbow=Vector3.Slerp(elbow.normalized,preferred.normalized,.77f*weight);
            SeatTransitionIK.Place(a.upper,a.elbow,a.wrist,target,elbow);
            a.wrist.rotation=rotation;
            for(int i=0;i<a.fingers.Length;i++){
                var f=a.fingers[i];bool thumb=a.curlFactors[i]==0;
                f.localRotation=Quaternion.Slerp(f.localRotation,a.rest[i],weight*(thumb?.52f:.90f));
                if(thumb)continue;
                var segment=a.tips[i].position-f.position;
                var bend=Vector3.Cross(segment,-outside);
                if(bend.sqrMagnitude<1e-9f)continue;
                float amount=curl*a.curlFactors[i];
                f.rotation=Quaternion.AngleAxis(amount*weight,bend)*f.rotation;
            }
        }

        public void Apply(string clip,MintRigV2 rig,float blend,bool dragging,float dt){
            var left=arms[0];var right=arms[1];
            var across=Vector3.ProjectOnPlane(right.hip.position-left.hip.position,Vector3.up).normalized;
            var front=Vector3.Cross(across,Vector3.up);
            bool chair=clip=="B1"||clip=="M_00"||clip=="M_08";
            bool cross=MotionLibraryV2.IsCrossSeat(clip);
            bool together=clip==MotionLibraryV2.HandsTogetherClip;
            bool legUp=clip==MotionLibraryV2.LegUpClip;
            bool lean=clip==MotionLibraryV2.LeanIn;
            bool recline=clip=="M_27";
            bool supported=!dragging && (chair||cross||together||legUp||recline||lean||clip==MotionLibraryV2.WSeatClip||clip==MotionLibraryV2.HeelSitClip);
            if(supported){
                lap.Update(rig);
                float weight=lean?blend*rig.PortraitWeight:blend;
                var paired=Vector3.Lerp(Vector3.Lerp(left.hip.position,left.knee.position,.61f),Vector3.Lerp(right.hip.position,right.knee.position,.61f),.5f);
                for(int i=0;i<2;i++){
                    var a=arms[i];var outward=across*a.sign;
                    // The far hand props up the body in the raised-knee pose.
                    if((legUp||recline) && i==1){
                        var goal=a.Pad;
                        // AlignSupport puts the underside of the seated body at world y=0.
                        goal.y=.010f;
                        var forward=Vector3.ProjectOnPlane(a.middle.position-a.wrist.position,Vector3.up);
                        if(forward.sqrMagnitude<.001f)forward=front;
                        Place(a,goal,forward,Vector3.up,outward-front*.18f,weight,3);
                        continue;
                    }
                    var thigh=a.knee.position-a.hip.position;
                    float along=legUp?.89f:recline?.48f:chair?.65f:.72f;
                    var target=Vector3.Lerp(a.hip.position,a.knee.position,along);
                    var dir=Vector3.ProjectOnPlane(thigh,Vector3.up).normalized;
                    if(dir.sqrMagnitude<.1f)dir=front;
                    dir=Vector3.Slerp(dir,front,cross?.57f:.29f)-outward*(cross?.12f:.09f);
                    Vector3 normal=Vector3.up;
                    if(cross){
                        // The authored motion puts the palms over the crossed shins; keep that forward reach.
                        target=Vector3.Lerp(a.knee.position,a.ankle.position,i==0?.35f:.45f);
                        normal=(Vector3.up+front*.42f).normalized;
                        dir=front*.75f-outward*.30f;
                    }
                    if(together){target=paired+outward*.020f+front*(i==0?.015f:-.010f);dir=front*.68f-outward*.73f;}
                    if(lean){
                        target=Vector3.Lerp(a.hip.position,a.knee.position,.83f);
                        normal=Vector3.ProjectOnPlane(front+outward*.16f,thigh).normalized;
                        dir=Vector3.ProjectOnPlane(thigh.normalized,normal).normalized;
                    }
                    if(legUp){
                        target=a.knee.position;
                        normal=(Vector3.up*.65f+front+outward*.13f).normalized;
                        dir=Vector3.ProjectOnPlane(a.ankle.position-a.knee.position,normal).normalized;
                    }
                    if(!lap.Find(target,normal,out var contact)){
                        if(together){
                            // With the skirt removed the shared hand position lies between the thighs.
                            // Keep the palms together at lap height even when there is no cloth beneath them.
                            contact=target+normal*.070f;
                        }else{
                            target=Vector3.Lerp(a.hip.position,a.knee.position,.53f);
                            if(!lap.Find(target,normal,out contact))contact=target+normal*.082f;
                        }
                    }
                    // Leave room for the palm pad and let the fingers drape over the support.
                    float padHeight=together && i==1?.031f:lean||legUp?.021f:.015f;
                    var slope=Vector3.ProjectOnPlane(dir,normal).normalized;
                    var tipOrigin=target+slope*.062f;
                    if(lap.Find(tipOrigin,normal,out var tip)){
                        float drop=Mathf.Clamp(Vector3.Dot(tip-contact,normal)/.062f,-.52f,.30f);
                        slope=(slope+normal*drop).normalized;
                    }
                    var pole=outward*.55f-front*.33f+Vector3.down*.30f;
                    Place(a,contact+normal*padHeight,slope,normal,pole,weight,together?6:4);
                    // Check the cuff and fingertips at their solved positions as well as the palm centre.
                    float Clearance(Vector3 point,float thickness){
                        if(!lap.Find(point,normal,out var surface))return 0;
                        return Mathf.Clamp(Vector3.Dot(surface-point,normal)+thickness,0,.105f);
                    }
                    float raise=Mathf.Max(Clearance(a.wrist.position,.024f),Clearance(a.tip.position,.007f));
                    if(raise>.001f){
                        var goal=a.wrist.position+normal*(raise*weight);
                        var axis=(goal-a.upper.position).normalized;
                        SeatTransitionIK.Place(a.upper,a.elbow,a.wrist,goal,Vector3.ProjectOnPlane(a.elbow.position-a.upper.position,axis));
                    }
                }
            }else if(!dragging&&(clip=="B5"||clip==MotionLibraryV2.RearProneClip)){
                var up=head.TransformDirection(headUp);var forward=head.TransformDirection(headFront);
                var cheekSide=(left.eye.position-right.eye.position).normalized;
                var normal=(cheekSide*.84f+forward*.28f-up*.30f).normalized;
                var cheek=left.eye.position+cheekSide*.032f-up*.060f+forward*.008f;
                Place(left,cheek+normal*.012f,Vector3.ProjectOnPlane(up-forward*.34f,normal),normal,cheekSide*.45f-up*.75f,blend,15);
            }else if(!dragging && clip=="A3"){
                float phase=rig.ClipPhase;
                float hold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.17f,phase))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.95f,phase)));
                var normal=(-Vector3.up-front*.18f).normalized;
                Place(left,right.elbow.position+normal*.026f,across*.86f-front*.34f+Vector3.up*.22f,normal,-across-front*.2f,blend*hold,22);
            }
            foreach(var arm in arms){
                // At a skirt edge the next ray can land on the lower fold. Ease that correction in shoulder space.
                if(supported && arm.following && dt>0){
                    var reach=arm.wrist.position-arm.upper.position;
                    var offset=Vector3.MoveTowards(arm.previousReach,reach,1.30f*dt);
                    var rotation=Quaternion.RotateTowards(arm.previousRotation,arm.wrist.rotation,600f*dt);
                    if((offset-reach).sqrMagnitude>.0000001f){
                        var axis=offset.normalized;
                        SeatTransitionIK.Place(arm.upper,arm.elbow,arm.wrist,arm.upper.position+offset,Vector3.ProjectOnPlane(arm.elbow.position-arm.upper.position,axis));
                    }
                    arm.wrist.rotation=rotation;
                }
                LimitWrist(arm,72);
                arm.previousReach=arm.wrist.position-arm.upper.position;
                arm.previousRotation=arm.wrist.rotation;arm.following=supported;
            }
        }
    }
}

