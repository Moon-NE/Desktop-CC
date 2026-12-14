using System.Linq;
using UnityEngine;

namespace MintUnityFull {
    internal static class SeatTransitionIK {
        // Give the ankle or wrist a world-space trajectory without changing the limb lengths or the orientation of the sole/palm.
        public static void Place(Transform upper,Transform middle,Transform end,Vector3 target,Vector3 bend){
            var origin=upper.position;
            float l1=(middle.position-origin).magnitude,l2=(end.position-middle.position).magnitude;
            var axis=(target-origin).normalized;
            float d=Mathf.Clamp((target-origin).magnitude,Mathf.Abs(l1-l2)+.0002f,l1+l2-.0002f);
            float along=(l1*l1-l2*l2+d*d)/(2*d);
            if(bend.sqrMagnitude<.000001f)bend=Vector3.ProjectOnPlane(middle.position-origin,axis);
            var joint=origin+axis*along+bend.normalized*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
            var tipRotation=end.rotation;
            upper.rotation=Quaternion.FromToRotation(middle.position-origin,joint-origin)*upper.rotation;
            middle.rotation=Quaternion.FromToRotation(end.position-middle.position,origin+axis*d-middle.position)*middle.rotation;
            end.rotation=tipRotation;
        }
    }

    // The bell sleeves need room beside the shirt even after the fingers have settled on the lap.
    internal sealed class WSeatSleeves {
        readonly Transform[] shoulders=new Transform[2],elbows=new Transform[2],wrists=new Transform[2];
        public WSeatSleeves(System.Collections.Generic.Dictionary<string,Transform> bones){
            for(int i=0;i<2;i++){
                var side=i==0?"左":"右";
                shoulders[i]=bones[side+"腕"];elbows[i]=bones[side+"ひじ"];wrists[i]=bones[side+"手首"];
            }
        }
        public void Settle(float folded){
            float landing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.37f,.65f,folded));
            float approach=landing*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.91f,1f,folded)));
            for(int i=0;i<2;i++){
                float side=i==0?-1:1;
                var shoulder=shoulders[i];var elbow=elbows[i];var wrist=wrists[i];
                var wristTravel=new Vector3(side*(.014f+.010f*landing+.009f*approach),
                    .004f+.004f*landing+.031f*approach,.015f+.020f*landing+.018f*approach);
                var elbowTravel=new Vector3(side*(.030f+.016f*landing),.009f+.025f*approach,.022f+.018f*landing);
                var target=wrist.position+wristTravel;
                var pole=Vector3.ProjectOnPlane(elbow.position+elbowTravel-shoulder.position,(target-shoulder.position).normalized);
                SeatTransitionIK.Place(shoulder,elbow,wrist,target,pole);
                // As the hips finish settling, release the palms onto the two sloping thighs.
                float rest=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.92f,1,folded));
                wrist.rotation=Quaternion.AngleAxis(rest*(i==0?7.5f:9.5f),Vector3.right)*wrist.rotation;
            }
        }
    }

    // Bridge the live chair sit to the start of the approved kneeling clip. At either end the sampled source wins exactly.
    internal sealed class WSeatBridge {
        readonly struct LimbPose {
            public readonly Vector3 middle, end;
            public readonly Quaternion endRotation;
            public LimbPose(Transform b,Transform c){middle=b.position;end=c.position;endRotation=c.rotation;}
        }
        sealed class Limb {
            public readonly Transform upper,middle,end;
            public LimbPose sit,kneel;
            public Limb(Transform a,Transform b,Transform c){upper=a;middle=b;end=c;}
            public LimbPose Read()=>new LimbPose(middle,end);
            public void Place(float u,Vector3 endArc,Vector3 jointArc){
                var target=Vector3.Lerp(sit.end,kneel.end,u)+endArc;
                var axis=(target-upper.position).normalized;
                var guide=Vector3.Lerp(sit.middle,kneel.middle,u)+jointArc;
                var bend=Vector3.ProjectOnPlane(guide-upper.position,axis);
                SeatTransitionIK.Place(upper,middle,end,target,bend);
                end.rotation=Quaternion.Slerp(sit.endRotation,kneel.endRotation,u);
            }
        }
        sealed class DeformJoint {
            readonly Transform main,skinBone;
            Vector3 sittingPoint,kneelingPoint;
            Quaternion sittingRotation,kneelingRotation;
            public DeformJoint(Transform main,Transform skinBone){this.main=main;this.skinBone=skinBone;}
            public void Capture(bool kneeling){
                var p=main.InverseTransformPoint(skinBone.position);var q=Quaternion.Inverse(main.rotation)*skinBone.rotation;
                if(kneeling){kneelingPoint=p;kneelingRotation=q;}else{sittingPoint=p;sittingRotation=q;}
            }
            public void Follow(float weight){
                skinBone.SetPositionAndRotation(main.TransformPoint(Vector3.Lerp(sittingPoint,kneelingPoint,weight)),
                    main.rotation*Quaternion.Slerp(sittingRotation,kneelingRotation,weight));
            }
        }
        readonly Limb[] legs=new Limb[2],arms=new Limb[2];
        readonly DeformJoint[] deform=new DeformJoint[6];
        readonly float scale;
        readonly bool keqing;
        public WSeatBridge(GameObject model,SkinnedMeshRenderer skin,bool keqing){
            this.keqing=keqing;
            var bones=model.GetComponentsInChildren<Transform>(true).ToDictionary(b=>b.name);
            for(int i=0;i<2;i++){
                string s=i==0?"左":"右";
                arms[i]=new Limb(bones[s+"腕"],bones[s+"ひじ"],bones[s+"手首"]);
                legs[i]=new Limb(bones[s+"足"],bones[s+"ひざ"],bones[s+"足首"]);
                int j=i*3;
                foreach(string joint in new[]{"足","ひざ","足首"})deform[j++]=new DeformJoint(bones[s+joint],bones.TryGetValue(s+joint+"D",out var helper)?helper:bones[s+joint]);
            }
            scale=Vector3.Distance(arms[0].upper.position,arms[0].middle.position)/.215f;
        }
        public void CaptureSit(){for(int i=0;i<2;i++){arms[i].sit=arms[i].Read();legs[i].sit=legs[i].Read();}foreach(var j in deform)j.Capture(false);}
        public void CaptureKneel(){for(int i=0;i<2;i++){arms[i].kneel=arms[i].Read();legs[i].kneel=legs[i].Read();}foreach(var j in deform)j.Capture(true);}
        public void Apply(float kneelWeight,bool entering){
            if(kneelWeight<=0 || kneelWeight>=1)return;
            float arc=Mathf.Sin(Mathf.PI*kneelWeight);
            for(int i=0;i<2;i++){
                float side=i==0?-1:1;
                // Unweight one heel a little before the other and sweep it outside its own knee.
                float legTime=kneelWeight-side*.075f*arc;
                float lift=Mathf.Sin(Mathf.PI*legTime)*scale;
                var heelArc=new Vector3(side*.115f,.070f,.035f)*lift;
                if(!keqing){
                    // The thick calf mesh needs more room as the heel passes beside the hip.
                    float swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.56f,kneelWeight))*
                                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,.98f,kneelWeight)));
                    heelArc+=new Vector3(side*.072f,-.058f,0)*swing*scale;
                }
                legs[i].Place(legTime,heelArc,
                    new Vector3(side*.055f,.018f,.055f)*lift);
                // Release the palms from the lap before raising the hips. The wide sleeves travel outside the skirt.
                float free=arc*scale;
                arms[i].Place(kneelWeight,new Vector3(side*(keqing?.100f:.078f),.125f,.115f)*free,
                    new Vector3(side*.067f,.035f,-.028f)*free);
            }
            foreach(var j in deform)j.Follow(kneelWeight);
        }
    }
}
