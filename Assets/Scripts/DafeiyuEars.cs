using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull {
    // The long PMX ears point outwards and down. Calibrate both hinges in the rest pose.
    internal sealed class DafeiyuEars {
        struct Joint {
            public Transform bone;
            public Quaternion rest;
            public Vector3 liftAxis,turnAxis;
            public float phase,delay,gain,attention;
        }
        readonly Joint[] joints=new Joint[6];

        public DafeiyuEars(Dictionary<string,Transform> bones,Transform model){
            var head=bones["頭"];
            var eyes=(bones["左目"].position+bones["右目"].position)*.5f;
            var forward=Vector3.ProjectOnPlane(eyes-head.position,model.up).normalized;
            for(int side=0;side<2;side++){
                string prefix=side==0?"ear.L.00":"ear.R.00";
                var root=bones[prefix+"1"];
                var outward=Vector3.ProjectOnPlane(bones[prefix+"3"].position-root.position,model.up).normalized;
                var lift=Vector3.Cross(outward,model.up).normalized;
                var turn=Vector3.Cross(outward,forward).normalized;
                for(int depth=0;depth<3;depth++){
                    var bone=bones[prefix+(depth+1)];
                    joints[side*3+depth]=new Joint{bone=bone,rest=bone.localRotation,
                        liftAxis=bone.InverseTransformDirection(lift),turnAxis=bone.InverseTransformDirection(turn),
                        phase=side==0?0:.34f,delay=.032f*depth,gain=depth==0?1:depth==1?.57f:.32f};
                }
            }
        }
        public void Apply(MintRigV2 rig,double now,float dt,bool dragging){
            for(int i=0;i<joints.Length;i++){
                ref var j=ref joints[i];
                rig.EarSignals(now-j.delay,j.phase,dragging,out float sway,out float twitch,out float curious);
                // Smooth the held-drag signal on release, even if the next pose has a different animation.
                j.attention=dt<=0?curious:Mathf.Lerp(j.attention,curious,1-Mathf.Exp(-16*dt));
                float lift=(sway+twitch+j.attention)*j.gain;
                float turn=(twitch*.24f+j.attention*.60f)*j.gain;
                j.bone.localRotation=j.rest*Quaternion.AngleAxis(lift,j.liftAxis)*Quaternion.AngleAxis(turn,j.turnAxis);
            }
        }
    }
}
