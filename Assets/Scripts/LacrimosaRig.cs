using System;
using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull
{
    // The PMX skirt is a continuous ring of 32 eight-joint strips. Neighbouring
    // strips must share the leg rotation at the centre seam to keep it closed.
    public sealed class LacrimosaRig : MonoBehaviour
    {
        struct Strip
        {
            public Transform joint;
            public Quaternion bind;
            public float left, front;
        }
        struct Strand
        {
            public Transform joint, tip;
            public Quaternion bind;
            public float depth;
        }

        struct Hem
        {
            public Transform joint,tip;
            public Quaternion bind;
            public Vector3 radial;
        }
        Strip[] skirt;
        Hem[] hems, tail;
        Quaternion[] tailCorrections;
        readonly Transform[] ankles=new Transform[2], toes=new Transform[2];
        Strand[] strands;
        Transform pelvis;
        readonly Transform[] fingers=new Transform[2];
        readonly Transform[] shoulders=new Transform[2],elbows=new Transform[2],wrists=new Transform[2];
        readonly Transform[] thighs = new Transform[2], knees = new Transform[2];
        readonly Vector3[] neutral = new Vector3[2];
        readonly Quaternion[] legSwing = new Quaternion[2];
        SkinnedMeshRenderer skin;
        bool whale, moon;
        DafeiyuOutfit whaleOutfit;
        DafeiyuDrape whaleDrape;
        DafeiyuHands whaleHands;
        DafeiyuEars whaleEars;
        string mood;
        double moodStarted;
        internal void Express(string expression,double now){mood=expression;moodStarted=now;}
        int roundMouth, poutMouth, upBrow, downBrow, grin;
        int blink, brow, lip, yawn, smile;
        public const float PortraitLid = 3f;
        public const float RestBrow = 9f;
        public const float RestLip = 8f;

        internal void Bind(Transform[] nodes, SkinnedMeshRenderer renderer)
        {
            whaleOutfit=GetComponent<DafeiyuOutfit>();
            whale=whaleOutfit!=null;
            moon=GetComponent<ColumbinaOutfit>() != null;
            skin = renderer;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in nodes) bones[t.name] = t;
            pelvis = bones["下半身"];
            for (int i=0; i<2; i++)
            {
                string side = i==0 ? "左" : "右";
                fingers[i]=bones[side+"中指２"];
                shoulders[i]=bones[side+"腕"];elbows[i]=bones[side+"ひじ"];wrists[i]=bones[side+"手首"];
                thighs[i]=bones[side+"足"];
                knees[i]=bones[side+"ひざ"];
                ankles[i]=bones[side+"足首"];toes[i]=bones[side+"つま先"];
                neutral[i]=pelvis.InverseTransformDirection((knees[i].position-thighs[i].position).normalized);
            }
            Vector3 center=(thighs[0].position+thighs[1].position)*.5f;
            Vector3 left=(thighs[0].position-thighs[1].position).normalized;
            var strips=new List<Strip>();
            var locks=new List<Strand>();
            foreach (var t in nodes)
            {
                if(moon && t.name.StartsWith("Q_0_",StringComparison.Ordinal) || t.name.StartsWith("q_0_",StringComparison.Ordinal) || whale && IsWhaleCloth(t.name) && t.name.EndsWith("_R00",StringComparison.Ordinal))
                {
                    Vector3 radial=t.position-center;
                    strips.Add(new Strip {joint=t,bind=t.localRotation,
                        left=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.07f,.07f,Vector3.Dot(radial,left))),
                        front=Mathf.SmoothStep(.08f,1,Mathf.InverseLerp(-.045f,.05f,Vector3.Dot(radial,transform.forward)))});
                }
                string name=t.name.Trim();
                if(t.childCount==0 || !(moon && (name.StartsWith("左F_") || name.StartsWith("右F_") || name.StartsWith("Bone_Hair") || name.StartsWith("pf_") || name.Contains("pj_") || name.Contains("x_")) || name.StartsWith("左髪") || name.StartsWith("右髪") || whale && (name.StartsWith("backHair_") || name.StartsWith("sideHair_")))) continue;
                var tip=t.GetChild(0);
                if((t.position-tip.position).sqrMagnitude<.00001f) continue;
                locks.Add(new Strand {joint=t,tip=tip,bind=t.localRotation,
                    depth=Mathf.Clamp01(Vector3.Distance(t.position,bones["頭"].position)/.48f)});
            }
            if(whale){
                whaleDrape=new DafeiyuDrape(bones,transform,pelvis,thighs,knees,ankles);
                whaleHands=new DafeiyuHands(bones,skin,whaleOutfit);
                whaleEars=new DafeiyuEars(bones,transform);
            }
            skirt=strips.ToArray();strands=locks.ToArray();
            var cloth=new List<Hem>();
            // Interior grid joints are ordered by depth, then the three ribbon chains.
            for(int depth=0;depth<7;depth++)
                for(int sector=0;sector<32;sector++)
                    AddHem(cloth,bones,"q_"+depth+"_"+sector,"q_"+(depth+1)+"_"+sector,center);
            for(int ribbon=1;ribbon<=3;ribbon++)
                for(int j=1;j<5;j++)AddHem(cloth,bones,"qd"+ribbon+"-"+j,"qd"+ribbon+"-"+(j+1),center);
            if(whale){
                foreach(var node in nodes)
                    if(IsWhaleCloth(node.name) && node.childCount>0)
                        AddHem(cloth,bones,node.name,node.GetChild(0).name,center);
            }
            if(moon){
                foreach(var node in nodes){
                    if(node.childCount==0 || !(node.name.StartsWith("Q_") || node.name.Contains("qd_")))continue;
                    AddHem(cloth,bones,node.name,node.GetChild(0).name,center);
                }
            }
            hems=cloth.ToArray();
            var tailLinks=new List<Hem>(6);
            for(int j=1;j<7;j++)AddHem(tailLinks,bones,"尾-"+j,"尾-"+(j+1),center);
            if(whale){
                for(int j=1;j<7;j++)AddHem(tailLinks,bones,"tail."+j.ToString("000"),"tail."+(j+1).ToString("000"),center);
                foreach(string side in new[]{"L","R"})AddHem(tailLinks,bones,"tail_a."+side+".001","tail_a."+side+".002",center);
            }
            tail=tailLinks.ToArray();
            tailCorrections=new Quaternion[tail.Length];
            for(int i=0;i<tail.Length;i++)tailCorrections[i]=Quaternion.identity;
            var mesh=skin.sharedMesh;
            blink=mesh.GetBlendShapeIndex("まばたき");
            brow=mesh.GetBlendShapeIndex("にこり"); lip=mesh.GetBlendShapeIndex("口角上げ");
            upBrow=mesh.GetBlendShapeIndex("上");downBrow=mesh.GetBlendShapeIndex("下");
            roundMouth=mesh.GetBlendShapeIndex("お");poutMouth=mesh.GetBlendShapeIndex("^");grin=mesh.GetBlendShapeIndex("にっこり");
            yawn=mesh.GetBlendShapeIndex("お"); smile=mesh.GetBlendShapeIndex("笑い");
        }

        static bool IsWhaleCloth(string name)=>name.StartsWith("Skirt_C",StringComparison.Ordinal)||name.StartsWith("apron_C",StringComparison.Ordinal);

        void AddHem(List<Hem> result,Dictionary<string,Transform> bones,string a,string b,Vector3 center)
        {
            if(!bones.TryGetValue(a,out var joint)||!bones.TryGetValue(b,out var tip))return;
            var outward=Vector3.ProjectOnPlane(joint.position-center,Vector3.up);
            result.Add(new Hem{joint=joint,tip=tip,bind=joint.localRotation,radial=pelvis.InverseTransformDirection(outward.normalized)});
        }

        void SwingTail(MintRigV2 rig,double now,float dt,float floor,float floorWeight)
        {
            for(int i=0;i<tail.Length;i++)
            {
                var link=tail[i];
                // Match the root-to-tip phase of Mint's longer chain on these six weighted links.
                float phaseIndex=Mathf.Min(i,5)*8f/5f;
                var sway=link.bind*rig.TailSwing(now,phaseIndex);
                link.joint.localRotation=whale?Quaternion.Slerp(link.bind,sway,i<6?.52f:.23f):Quaternion.Slerp(sway,link.joint.localRotation,rig.PortraitWeight);
                Vector3 origin=link.joint.position, tangent=link.tip.position-origin;
                var goal=MintRigV2.Clear(link.tip.position,rig.CapsulesA,rig.CapsulesB,whale?.052f:.018f);
                var direction=(goal-origin).normalized;
                float length=tangent.magnitude;
                if(length<.0001f||direction.sqrMagnitude==0)continue;
                float rise=direction.y*length;
                if(floorWeight>0&&origin.y+rise<floor){
                    float y=Mathf.Lerp(rise,Mathf.Clamp(floor-origin.y,-length,length),floorWeight);
                    var flat=Vector3.ProjectOnPlane(direction,Vector3.up);
                    if(flat.sqrMagnitude<.00001f)flat=Vector3.ProjectOnPlane(pelvis.TransformDirection(link.radial),Vector3.up);
                    direction=flat.normalized*Mathf.Sqrt(Mathf.Max(0,length*length-y*y))+Vector3.up*y;
                }
                // Filter just the contact offset in the moving bone frame. A passing leg
                // during a jump can change the nearest side of a capsule in one frame.
                var basis=link.joint.rotation;
                var correction=Quaternion.Inverse(basis)*Quaternion.FromToRotation(tangent,direction)*basis;
                tailCorrections[i]=dt<=0?correction:Quaternion.RotateTowards(tailCorrections[i],correction,65f*Mathf.Min(dt,.1f));
                link.joint.localRotation*=tailCorrections[i];
            }
        }

        void FoldAnkles(float amount)
        {
            if(amount<=0)return;
            var left=Vector3.ProjectOnPlane(thighs[0].position-thighs[1].position,Vector3.up).normalized;
            var forward=Vector3.Cross(-left,Vector3.up).normalized;
            for(int i=0;i<2;i++)
            {
                var thigh=thighs[i];var knee=knees[i];var foot=ankles[i];
                var side=i==0?left:-left;
                var footRotation=foot.rotation;
                // Knees point forward on the support plane; calves fold back on
                // the outside of the thighs. Keep both imported bone lengths.
                var thighDirection=(forward+side*.22f-Vector3.up*.17f).normalized;
                thigh.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(knee.position-thigh.position,thighDirection),amount)*thigh.rotation;
                var calfDirection=(-forward+side*.34f+Vector3.up*.02f).normalized;
                knee.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(foot.position-knee.position,calfDirection),amount)*knee.rotation;
                foot.rotation=footRotation;
                var direction=toes[i].position-foot.position;
                foot.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(direction,-forward+side*.46f+Vector3.down*.18f),amount)*foot.rotation;
            }
        }

        internal void Finish(double now,float dt,string clip,MintRigV2 rig,bool dragging,float folded,float floorWeight,float blend,float lapFold)
        {
            FoldAnkles(folded);
            if(folded>0 && !whale)
            {
                for(int i=0;i<2;i++)
                {
                    var shoulder=shoulders[i];var elbow=elbows[i];var hand=wrists[i];
                    var side=(shoulder.position-shoulders[1-i].position).normalized;
                    var target=hand.position+(Vector3.up*.028f+side*.012f)*folded;
                    var axis=(target-shoulder.position).normalized;
                    SeatTransitionIK.Place(shoulder,elbow,hand,target,Vector3.ProjectOnPlane(elbow.position-shoulder.position,axis));
                }
            }
            rig.SyncLegHelpers(false);
            var center=(thighs[0].position+thighs[1].position)*.5f;
            float floor=MotionLibraryV2.IsFittedSeat(clip)?Mathf.Min(knees[0].position.y,knees[1].position.y)-.035f:center.y-.078f;
            float fabricFloor=floor;
            float fabricSupport=floorWeight;
            if(moon){
                if(MotionLibraryV2.IsProne(FullPet.PoseForClip(clip)) || clip=="M_27"){
                    fabricFloor=.003f;
                    fabricSupport=Mathf.Max(floorWeight,blend);
                }
                Shader.SetGlobalVector("_ColumbinaSupport",new Vector4(fabricFloor,fabricSupport,0,0));
            }
            if(whale){
                Shader.SetGlobalVector("_WhaleLeftToe",toes[0].position);
                Shader.SetGlobalVector("_WhaleRightToe",toes[1].position);
                whaleDrape.Apply(floorWeight,lapFold,clip==MotionLibraryV2.LeanIn?rig.PortraitWeight*blend:0);
                rig.RefreshCapsules();
                whaleHands.Apply(clip,rig,blend,dragging,dt);
                whaleEars.Apply(rig,now,dt,dragging);
            }
            else {
            foreach(var h in hems)h.joint.localRotation=h.bind;
            for(int i=0;i<2;i++)
            {
                Vector3 axis=pelvis.TransformDirection(neutral[i]);
                legSwing[i]=Quaternion.FromToRotation(axis,knees[i].position-thighs[i].position);
            }
            foreach(var s in skirt)
            {
                s.joint.localRotation=s.bind;
                Quaternion swing=Quaternion.Slerp(legSwing[1],legSwing[0],s.left);
                s.joint.rotation=Quaternion.Slerp(Quaternion.identity,swing,s.front)*s.joint.rotation;
            }
            if(moon){
                rig.RefreshCapsules();
                foreach(var h in hems){
                    var v=h.tip.position-h.joint.position;
                    var cleared=MintRigV2.Clear(h.tip.position,rig.CapsulesA,rig.CapsulesB,.009f);
                    h.joint.rotation=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(v,cleared-h.joint.position),22)*h.joint.rotation;
                }
            }
            if(floorWeight>.001f)
            {
                // Bend only where a free hem reaches the seat. Preserve each segment's
                // length and rest azimuth so the front, back and lining stay separate.
                foreach(var h in hems)
                {
                    var origin=h.joint.position;
                    var v=h.tip.position-origin;
                    float length=v.magnitude;
                    if(length<.0001f||h.tip.position.y>=floor)continue;
                    float dy=Mathf.Clamp(floor-origin.y,-length,length*.72f);
                    var outward=Vector3.ProjectOnPlane(pelvis.TransformDirection(h.radial),Vector3.up).normalized;
                    var flat=Vector3.ProjectOnPlane(v,Vector3.up).normalized;
                    var dir=(outward+flat*.30f).normalized;
                    var target=dir*Mathf.Sqrt(Mathf.Max(0,length*length-dy*dy))+Vector3.up*dy;
                    h.joint.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(v,target),floorWeight)*h.joint.rotation;
                }
            }
            }
            rig.RefreshCapsules();
            SwingTail(rig,now,dt,floor,floorWeight);
            var starts=rig.CapsulesA;
            var ends=rig.CapsulesB;
            foreach(var strand in strands)
            {
                var t=strand.joint;
                t.localRotation=strand.bind;
                var tangent=strand.tip.position-t.position;
                float length=tangent.magnitude;
                var goal=t.position+Vector3.Slerp(tangent/length,Vector3.down,.08f*strand.depth)*length;
                for(int j=0;j<11;j++)
                {
                    if(j==2)continue;
                    Vector3 a=starts[j], ab=(Vector3)ends[j]-a;
                    var delta=goal-(a+ab*Mathf.Clamp01(Vector3.Dot(goal-a,ab)/Mathf.Max(.000001f,ab.sqrMagnitude)));
                    float gap=starts[j].w+.012f-delta.magnitude;
                    if(gap>0)goal+=delta.normalized*gap;
                }
                if(moon && fabricSupport>0 && goal.y<fabricFloor){
                    float dy=Mathf.Lerp(goal.y-t.position.y,Mathf.Clamp(fabricFloor-t.position.y,-length,length*.85f),fabricSupport);
                    var flat=Vector3.ProjectOnPlane(goal-t.position,Vector3.up);
                    if(flat.sqrMagnitude<.000001f)flat=Vector3.ProjectOnPlane(t.position-center,Vector3.up);
                    if(flat.sqrMagnitude>.000001f)goal=t.position+flat.normalized*Mathf.Sqrt(Mathf.Max(0,length*length-dy*dy))+Vector3.up*dy;
                }
                var aim=Quaternion.FromToRotation(tangent,goal-t.position);
                t.rotation=Quaternion.RotateTowards(Quaternion.identity,aim,moon?Mathf.Lerp(22,57,fabricSupport):18)*t.rotation;
            }
            float clock=(float)(now%1500);
            float response=Mathf.Max(0,1-(float)(now-rig.LastReaction)/1.8f);
            float sleepy=.5f+.5f*Mathf.Sin(clock*.68f);
            float slowBlink=Mathf.Max(Pulse(clock,7.3f,3.8f,.46f),Pulse(clock,13.1f,9.6f,.60f));
            bool resting=clip=="B5"||clip=="M_27"||clip==MotionLibraryV2.FrontProneClip||
                clip==MotionLibraryV2.AngledProneClip||clip==MotionLibraryV2.RearProneClip||
                string.CompareOrdinal(clip,"M_32")>=0&&string.CompareOrdinal(clip,"M_36")<=0;
            // The supplied neutral eyelid already frames the iris. Keep its arch
            // between blinks and let a sleepy blink carry the expression.
            float restingLid=dragging?1f:PortraitLid+2*sleepy+(resting?6:0);
            for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
            if(moon){
                // This PMX has closed eyelids in its bind geometry.
                Set(lip,dragging?0:response*7);
                Set(upBrow,dragging?5:response*3);
                Set(roundMouth,Mathf.Max(rig.MouthGestureWeight*13,dragging?8:0));
                return;
            }
            if(clip==MotionLibraryV2.HeelSitClip)restingLid+=2+2*sleepy;
            float gentle=clip==MotionLibraryV2.HandsTogetherClip?4+3*sleepy:clip==MotionLibraryV2.LegUpClip?2+sleepy:0;
            if(clip==MotionLibraryV2.HandBehindHead){restingLid+=4*rig.PortraitWeight;gentle+=3*rig.PortraitWeight;}
            if(clip==MotionLibraryV2.LeanIn)restingLid-=4*rig.PortraitWeight;
            if(clip==MotionLibraryV2.ShoulderLook)gentle+=6*rig.PortraitWeight;
            if(whale){
                float surprised=dragging?1:Mathf.Max(0,1-response*6)*Pulse(clock,11,5,1.5f);
                Set(blink,100*slowBlink);
                Set(smile,dragging?0:response*32*(1-slowBlink));
                Set(grin,dragging?0:response*47);
                Set(upBrow,surprised*46);
                Set(downBrow,dragging?24:8+sleepy*4);
                Set(poutMouth,dragging?56:0);
                Set(roundMouth,dragging?0:Mathf.Max(4+sleepy*4+surprised*32,rig.MouthGestureWeight*30));
                float age=(float)(now-moodStarted);
                float w=Mathf.Clamp01(age*7)*Mathf.Clamp01((3.2f-age)*2);
                if(w>0 && !dragging){
                    if(mood=="pout"){Set(poutMouth,58*w);Set(downBrow,37*w);Set(roundMouth,0);}
                    if(mood=="happy"){Set(grin,50*w);Set(smile,28*w*(1-slowBlink));Set(roundMouth,0);}
                    if(mood=="surprise"){Set(upBrow,48*w);Set(roundMouth,40*w);}
                }
                return;
            }
            Set(blink,Mathf.Lerp(restingLid,100,slowBlink));
            Set(smile,(1-slowBlink)*(response*7+(clip=="M_36"?12*rig.MouthGestureWeight:0)));
            Set(brow,RestBrow+sleepy*3+response*6); Set(lip,RestLip+gentle+response*15);
            Set(yawn,Mathf.Max(Pulse(clock,17.8f,12,2.1f)*24+2,clip=="M_36"?0:rig.MouthGestureWeight*29));
        }

        static float Pulse(float t,float period,float start,float duration)
        {
            float u=Mathf.Clamp01((Mathf.Repeat(t,period)-start)/duration);
            float v=Mathf.Sin(Mathf.PI*u);
            return v*v;
        }
        void Set(int channel,float value){if(channel>=0)skin.SetBlendShapeWeight(channel,Mathf.Clamp(value,0,100));}
    }
}