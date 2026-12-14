using System;
using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull {
    // The whale's apron has eight short strips layered over a sixteen-column bell skirt.
    // Solve the skirt first, then follow its actual posed surface with the apron.
    internal sealed class DafeiyuDrape {
        sealed class Column {
            public Transform[] joints;
            public Quaternion[] localBind;
            public Vector3[] localPosition;
            public Attachment[] attachments;
            public float side,front;
        }
        // Locate apron joints on the original skirt instead of mapping every strip to the same row numbers.
        struct Attachment {
            public Transform a,b,c;
            public float u,v;
            public Vector3 offset;
            public Quaternion Frame(){
                var edge=b.position-a.position;var other=c.position-a.position;
                return Quaternion.LookRotation(edge,Vector3.Cross(edge,other));
            }
            public Vector3 Point()=>a.position+(b.position-a.position)*u+(c.position-a.position)*v+Frame()*offset;
        }
        readonly Column[] skirt=new Column[16],apron=new Column[8];
        readonly Transform pelvis;
        readonly Transform[] thighs,knees,feet;
        readonly Vector3 localUp,localSide,localFront;
        public DafeiyuDrape(Dictionary<string,Transform> bones,Transform model,Transform pelvis,Transform[] thighs,Transform[] knees,Transform[] feet){
            this.pelvis=pelvis;this.thighs=thighs;this.knees=knees;this.feet=feet;
            localUp=pelvis.InverseTransformDirection(model.up);
            localSide=pelvis.InverseTransformDirection((thighs[0].position-thighs[1].position).normalized);
            localFront=pelvis.InverseTransformDirection(model.forward);
            var center=(thighs[0].position+thighs[1].position)*.5f;
            Column Read(string prefix,int number,int count){
                var col=new Column{joints=new Transform[count],localBind=new Quaternion[count],localPosition=new Vector3[count]};
                for(int j=0;j<count;j++){
                    var t=bones[prefix+number.ToString("00")+"_R"+j.ToString("00")];
                    col.joints[j]=t;col.localBind[j]=t.localRotation;col.localPosition[j]=t.localPosition;
                }
                var radial=Vector3.ProjectOnPlane(col.joints[0].position-center,model.up).normalized;
                col.side=Vector3.Dot(radial,pelvis.TransformDirection(localSide));
                col.front=Vector3.Dot(radial,model.forward);
                return col;
            }
            for(int i=0;i<skirt.Length;i++)skirt[i]=Read("Skirt_C",i,14);
            for(int i=0;i<apron.Length;i++){
                var col=apron[i]=Read("apron_C",i,5);
                col.attachments=new Attachment[col.joints.Length-1];
                for(int j=0;j<col.attachments.Length;j++){
                    var point=col.joints[j+1].position;float best=float.PositiveInfinity;
                    void Fit(Transform a,Transform b,Transform c){
                        var ab=b.position-a.position;var ac=c.position-a.position;var d=point-a.position;
                        float xx=ab.sqrMagnitude,yy=ac.sqrMagnitude,xy=Vector3.Dot(ab,ac);
                        float det=xx*yy-xy*xy;if(det<1e-12f)return;
                        float dx=Vector3.Dot(d,ab),dy=Vector3.Dot(d,ac);
                        float u=Mathf.Clamp01((dx*yy-dy*xy)/det);
                        float v=Mathf.Clamp((dy*xx-dx*xy)/det,0,1-u);
                        var offset=d-ab*u-ac*v;
                        if(offset.sqrMagnitude>=best)return;
                        best=offset.sqrMagnitude;
                        var hit=new Attachment{a=a,b=b,c=c,u=u,v=v};
                        hit.offset=Quaternion.Inverse(hit.Frame())*offset;
                        col.attachments[j]=hit;
                    }
                    for(int k=0;k<skirt.Length;k++){
                        var a=skirt[k].joints;var b=skirt[(k+1)%skirt.Length].joints;
                        for(int r=0;r<8;r++){Fit(a[r],b[r],a[r+1]);Fit(b[r],b[r+1],a[r+1]);}
                    }
                }
            }
        }
        static void Aim(Transform joint,Transform child,Vector3 direction,float weight){
            var tangent=child.position-joint.position;
            if(tangent.sqrMagnitude<.000001f||direction.sqrMagnitude<.000001f)return;
            joint.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(tangent,direction),weight)*joint.rotation;
        }
        public void Apply(float floorWeight,float folded,float lean){
            var up=pelvis.TransformDirection(localUp);
            var side=pelvis.TransformDirection(localSide);
            var front=pelvis.TransformDirection(localFront);
            var hip=(thighs[0].position+thighs[1].position)*.5f;
            var lateral=Vector3.ProjectOnPlane(side,Vector3.up).normalized;
            var forward=Vector3.Cross(lateral,Vector3.up).normalized;
            if(Vector3.Dot(forward,front)<0)forward=-forward;
            float minX=-.14f,maxX=.14f,minZ=-.13f,maxZ=.13f;
            for(int i=0;i<2;i++){
                void Include(Vector3 p,float margin){
                    var delta=p-hip;float x=Vector3.Dot(delta,lateral),z=Vector3.Dot(delta,forward);
                    minX=Mathf.Min(minX,x-margin);maxX=Mathf.Max(maxX,x+margin);
                    minZ=Mathf.Min(minZ,z-margin);maxZ=Mathf.Max(maxZ,z+margin);
                }
                Include(knees[i].position,.105f);Include(feet[i].position,.066f);
            }
            float bent=0;
            foreach(var col in skirt){
                for(int r=0;r<col.joints.Length;r++)col.joints[r].localPosition=col.localPosition[r];
                float left=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.7f,.7f,col.side));
                var thigh=Vector3.Lerp(thighs[1].position,thighs[0].position,left);
                var knee=Vector3.Lerp(knees[1].position,knees[0].position,left);
                var shin=Vector3.Lerp(feet[1].position-knees[1].position,feet[0].position-knees[0].position,left).normalized;
                var radial=(side*col.side+front*col.front).normalized;
                var swing=knee-thigh;
                float bend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,65,Vector3.Angle(-up,swing)));
                bent=Mathf.Max(bent,bend);
                var flatSwing=Vector3.ProjectOnPlane(swing,up).normalized;
                float towards=Vector3.Dot(flatSwing,radial);
                float wrap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.72f,.34f,towards));
                float influence=bend*wrap;
                var root=col.joints[0].position;
                var rim=knee+up*.068f+radial*.089f;
                var toRim=rim-root;
                float reach=Mathf.Max(.14f,toRim.magnitude);
                var upper=toRim.normalized;
                var lower=Vector3.Slerp(-up,shin,.6f).normalized;
                float ringX=Mathf.Lerp(minX,maxX,(col.side+1)*.5f);
                float ringZ=Mathf.Lerp(minZ,maxZ,(col.front+1)*.5f);
                var rimOnSeat=hip+lateral*ringX+forward*ringZ;
                rimOnSeat.y=Mathf.Lerp(knees[1].position.y,knees[0].position.y,left)+.083f;
                float distance=0;
                Quaternion parentPose=col.joints[0].parent.rotation;
                for(int j=0;j+1<col.joints.Length;j++){
                    var joint=col.joints[j];var tip=col.joints[j+1];
                    parentPose*=col.localBind[j];
                    joint.rotation=parentPose;
                    var tangent=tip.position-joint.position;
                    float length=tangent.magnitude;
                    float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(reach-.065f,reach+.055f,distance+length*.5f));
                    var guide=Vector3.Slerp(upper,lower,fold);
                    var direction=Vector3.Slerp(tangent.normalized,guide,influence).normalized;
                    if(lean>0){
                        // Below the waistband a bell skirt hangs towards gravity as the pelvis tips forward.
                        var away=Vector3.ProjectOnPlane(radial,Vector3.up).normalized;
                        var hang=(Vector3.down+away*.40f).normalized;
                        direction=Vector3.Slerp(direction,hang,lean*Mathf.SmoothStep(.30f,.91f,(j+1f)/6f)).normalized;
                    }
                    float floor=Mathf.Min(hip.y-.102f,Mathf.Min(knees[0].position.y,knees[1].position.y)-.06f);
                    if(floorWeight>0 && joint.position.y+direction.y*length<floor){
                        var planar=Vector3.ProjectOnPlane(direction+radial*.66f,Vector3.up).normalized;
                        float y=Mathf.Clamp((floor-joint.position.y)/Mathf.Max(.001f,length),-1,.38f);
                        direction=Vector3.Slerp(direction,planar*Mathf.Sqrt(1-y*y)+Vector3.up*y,floorWeight);
                    }
                    Aim(joint,tip,direction,1);
                    if(folded>.001f){
                        float t=(j+1f)/(col.joints.Length-1f);
                        float lap=Mathf.Min(1,t/.69f);
                        var position=Vector3.Lerp(root,rimOnSeat,lap);
                        position.y+=Mathf.Sin(lap*Mathf.PI)*.043f;
                        float hem=Mathf.Clamp01((t-.69f)/.31f);
                        position+=(lateral*col.side+forward*col.front)*(.052f*hem);
                        position.y-=hem*.153f;
                        var preferred=Vector3.Lerp(tip.position,position,folded);
                        Aim(joint,tip,preferred-joint.position,1);
                        tip.position=preferred;
                    }
                    distance+=length;
                }
            }
            foreach(var col in apron){
                for(int r=0;r<col.joints.Length;r++)col.joints[r].localPosition=col.localPosition[r];
                for(int j=0;j+1<col.joints.Length;j++){
                    var joint=col.joints[j];var child=col.joints[j+1];
                    joint.localRotation=col.localBind[j];
                    var goal=col.attachments[j].Point();
                    float follow=Mathf.Max(lean,Mathf.Max(bent,folded));
                    var target=Vector3.Lerp(child.position,goal,follow);
                    Aim(joint,child,target-joint.position,1);
                    child.position=target;
                }
            }
        }
    }
}