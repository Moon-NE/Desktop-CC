using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
// The two approved seated views share one anatomically constrained pose on the +Z stage.
public sealed class CrossSeatMotion : IDisposable
{
    readonly Dictionary<string, Transform> bones;
    readonly Transform[] nodes;
    readonly Vector3[] restPositions;
    readonly Quaternion[] restRotations;
    readonly Dictionary<string, Quaternion> bind;
    readonly Dictionary<string, Vector3> points;
    readonly MintRigV2 secondary;
    readonly float scale;
    readonly bool isKeqing;
    readonly Vector3[] ankles = new Vector3[2];
    float sittingDrop;
    Vector3 seatContactLocal;
    readonly float[] solePitch = new float[2];
#if UNITY_EDITOR
    readonly Vector3[] supportPoint=new Vector3[2];
#endif
    readonly SkinnedMeshRenderer skin;
    readonly int blink;
    Transform Bone(string s) => bones[s];
    Vector3 P(string s) => Bone(s).position;
    static Vector3 V(float x, float y, float z) => new Vector3(x,y,z);
    static Vector3 Flat(Vector3 a) => new Vector3(a.x,0,a.z).normalized;

    readonly Transform root;
    readonly Vector3[] bridgePositions;
    readonly Quaternion[] bridgeRotations;
    float progress,sideAmount,liftHands;
    bool playingTransition,ready;
    Quaternion bodyTurn=Quaternion.identity;
    Vector3 lens;
    readonly Transform waist,head,neck;
    readonly Transform[] eyes=new Transform[2];
    readonly BridgeLimb[] limbs=new BridgeLimb[4];
    readonly bool[] skirtBone;
    readonly (Transform root,Transform tip,Vector3 sweep)[] bridgeCloth;

    public CrossSeatMotion(GameObject model,SkinnedMeshRenderer renderer,MintRigV2 rig,bool keqing)
    {
        isKeqing=keqing;
        root=model.transform;
        nodes=model.GetComponentsInChildren<Transform>(true);
        bones=nodes.ToDictionary(t=>t.name);
        restPositions=nodes.Select(t=>t.localPosition).ToArray();
        restRotations=nodes.Select(t=>t.localRotation).ToArray();
        bind=nodes.ToDictionary(t=>t.name,t=>t.rotation);
        points=nodes.ToDictionary(t=>t.name,t=>t.position);
        scale=Vector3.Distance(P("左腕"),P("左ひじ"))/.215f;
        this.skin=renderer;
        // Sampling the target must not reset the running B1 cloth and elbow filters.
        secondary=new MintRigV2(model,renderer,keqing,rig);
        blink=skin.sharedMesh.GetBlendShapeIndex("まばたき");

        waist=Bone("腰");head=Bone("頭");neck=Bone("首");
        eyes[0]=Bone("左目");eyes[1]=Bone("右目");
        for(int i=0;i<2;i++){
            string s=i==0?"左":"右";
            limbs[i]=new BridgeLimb(Bone(s+"足"),Bone(s+"ひざ"),Bone(s+"足首"));
            limbs[i+2]=new BridgeLimb(Bone(s+"腕"),Bone(s+"ひじ"),Bone(s+"手首"));
        }
        skirtBone=nodes.Select(t=>t.name.StartsWith("裙_",StringComparison.Ordinal)||t.name.Contains("_qun")).ToArray();
        var hems=new List<(Transform,Transform,Vector3)>();
        if(keqing)hems.Add((Bone("左袖_0_1"),Bone("左袖_6_1"),V(-.055f,.094f,-.067f)));
        else foreach(var cloth in nodes){
            if(!cloth.name.Contains("_qun")||cloth.parent.name!="下半身"||cloth.childCount==0)continue;
            var tip=cloth;
            while(tip.childCount>0)tip=tip.GetChild(0);
            var sweep=cloth.name.StartsWith("Bn_l_",StringComparison.Ordinal)?V(-.068f,.092f,-.023f):V(.068f,.092f,-.023f);
            hems.Add((cloth,tip,sweep));
        }
        bridgeCloth=hems.ToArray();
        bridgePositions=new Vector3[nodes.Length];
        bridgeRotations=new Quaternion[nodes.Length];
        ankles[0]=V(.132f,.085f,.442f)*scale;ankles[1]=V(-.085f,.085f,.270f)*scale;
    }

    void LoadFit(){
        if(ready)return;
        var data=Resources.Load<CrossSeatCalibration>("CrossSeatCalibration");
        if(!data)throw new InvalidOperationException("Missing baked cross-seat shoe calibration.");
        var fit=root.GetComponent<ColumbinaOutfit>()?data.columbina:root.GetComponent<DafeiyuOutfit>()?data.dafeiyu:root.GetComponent<LacrimosaRig>()?data.lacrimosa:isKeqing?data.keqing:data.mint;
        ankles[0].y=fit.ankleY.x;ankles[1].y=fit.ankleY.y;
        solePitch[0]=fit.solePitch.x;solePitch[1]=fit.solePitch.y;
        sittingDrop=fit.sittingDrop;seatContactLocal=fit.pelvisSole;ready=true;
    }
#if UNITY_EDITOR
    public CrossSeatCalibration.Fit Measure()
    {
        Evaluate(0);
        var mesh=new Mesh();
        var weights=skin.sharedMesh.boneWeights;
        var joints=skin.bones;
        var indices=new int[2][];
        for(int i=0;i<2;i++){
            string s=i==0?"左":"右";
            indices[i]=Enumerable.Range(0,weights.Length).Where(v=>{
                string name=joints[weights[v].boneIndex0].name;
                return name.StartsWith(s+"足首")||name.StartsWith(s+"つま先")||name.StartsWith(s+"足先");
            }).ToArray();
        }
        for(int pass=0;pass<5;pass++){
            skin.BakeMesh(mesh);var vertices=mesh.vertices;
            for(int i=0;i<2;i++){
                var along=i==0?Vector3.right:Vector3.left;
                var shoe=indices[i].Select(v=>skin.transform.TransformPoint(vertices[v])).ToArray();
                var spans=shoe.Select(v=>Vector3.Dot(v,along)).ToArray();
                float low=spans.Min(),high=spans.Max();
                var toe=shoe.Where((v,k)=>spans[k]>Mathf.Lerp(low,high,.74f)).OrderBy(v=>v.y).First();
                var heel=shoe.Where((v,k)=>spans[k]<Mathf.Lerp(low,high,.26f)).OrderBy(v=>v.y).First();
                if(pass<4)solePitch[i]-=Mathf.Atan2(toe.y-heel.y,Vector3.Dot(toe-heel,along))*Mathf.Rad2Deg;
                else {
                    float lowest=shoe.Min(v=>v.y);
                    var sole=shoe.Where(v=>v.y<lowest+.004f).ToArray();
                    var center=sole.Aggregate(Vector3.zero,(sum,v)=>sum+v)/sole.Length;
                    center.y=lowest;
                    supportPoint[i]=Bone(i==0?"左足首":"右足首").InverseTransformPoint(center);
                    ankles[i].y+=.0015f-lowest;
                }
            }
            Evaluate(0);
        }
        skin.BakeMesh(mesh);
        var final=mesh.vertices;
        var hips=(P("左足")+P("右足"))*.5f;
        float seatBase=float.PositiveInfinity;
        for(int v=0;v<final.Length;v++){
            string n=joints[weights[v].boneIndex0].name;
            if(n!="下半身"&&n!="腰"&&n!="左足"&&n!="右足"&&n!="左足D"&&n!="右足D"&&!n.Contains("_butt"))continue;
            var world=skin.transform.TransformPoint(final[v]);
            var radial=world-hips;
            if(radial.x*radial.x+radial.z*radial.z<.14f*.14f*scale*scale)seatBase=Mathf.Min(seatBase,world.y);
        }
        if(!float.IsInfinity(seatBase))sittingDrop=Mathf.Clamp((seatBase-.004f)/scale,0,.062f);
        // Measure the weight-bearing patch again in the finished idle, with its calibrated pelvis height.
        playingTransition=true;lens=V(0,.7f,3.3f);Evaluate(0);
        skin.BakeMesh(mesh);
        final=mesh.vertices;hips=(P("左足")+P("右足"))*.5f;
        var support=new List<Vector3>();
        for(int v=0;v<final.Length;v++){
            string n=joints[weights[v].boneIndex0].name;
            if(n!="下半身"&&n!="腰"&&n!="左足"&&n!="右足"&&n!="左足D"&&n!="右足D"&&!n.Contains("_butt"))continue;
            var world=skin.transform.TransformPoint(final[v]);var delta=world-hips;
            if(delta.x*delta.x+delta.z*delta.z<.0196f*scale*scale)support.Add(world);
        }
        float minimum=support.Min(v=>v.y);
        var patch=support.Where(v=>v.y<minimum+.004f*scale).ToArray();
        var contact=patch.Aggregate(Vector3.zero,(sum,v)=>sum+v)/patch.Length;
        contact.y=minimum;
        seatContactLocal=Bone("下半身").InverseTransformPoint(contact);
        UnityEngine.Object.DestroyImmediate(mesh);
        return new CrossSeatCalibration.Fit { ankleY=new Vector2(ankles[0].y,ankles[1].y),solePitch=new Vector2(solePitch[0],solePitch[1]),leftSole=supportPoint[0],rightSole=supportPoint[1],pelvisSole=seatContactLocal,sittingDrop=sittingDrop };
    }
#endif
    void Basis(string name, Vector3 restDirection, Vector3 restUp, Vector3 direction, Vector3 up)
    {
        Bone(name).rotation=Quaternion.LookRotation(direction,up)*
            Quaternion.Inverse(Quaternion.LookRotation(restDirection,restUp))*bind[name];
    }
    void Aim(string name,string child,Vector3 direction)
    {
        var t=Bone(name);
        t.rotation=Quaternion.FromToRotation(P(child)-t.position,direction)*t.rotation;
    }
    void Chain(string upper,string lower,string end,Vector3 goal,Vector3 pole,bool leg)
    {
        Vector3 start=P(upper),line=goal-start;
        float l1=Vector3.Distance(points[upper],points[lower]),l2=Vector3.Distance(points[lower],points[end]);
        float d=Mathf.Clamp(line.magnitude,Mathf.Abs(l1-l2)+.001f,l1+l2-.0002f);
        var axis=line.normalized;
        float along=(l1*l1-l2*l2+d*d)/(2*d);
        var middle=start+axis*along+Vector3.ProjectOnPlane(pole-start,axis).normalized*
            Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
        var upperDir=middle-start;
        var lowerDir=start+axis*d-middle;
        var flex=Vector3.ProjectOnPlane(lowerDir,upperDir);
        Basis(upper,points[lower]-points[upper],Vector3.forward,upperDir,leg?-flex:flex);
        Aim(lower,end,lowerDir);
    }

    void Evaluate(float phase)
    {
        for(int i=0;i<nodes.Length;i++){nodes[i].localPosition=restPositions[i];nodes[i].localRotation=restRotations[i];}
        root.localPosition=Vector3.zero;root.localRotation=Quaternion.identity;
        float a=phase*2*Mathf.PI,breath=Mathf.Sin(a),shift=Mathf.Sin(a*2)*.5f;
        float tilt=23,turn=2,roll=-3.5f,h=.106f,dx=0;
        if(playingTransition){
            tilt=Mathf.Lerp(19.0f,18.2f,sideAmount);
            turn=Mathf.Lerp(turn,0,sideAmount);
            roll=Mathf.Lerp(roll,-5,sideAmount)-2*liftHands;
            dx=sideAmount*.003f+liftHands*.009f;
            h+=.007f*liftHands-sittingDrop;
        }

        waist.rotation=Quaternion.Euler(tilt*.55f,turn*.75f,roll*.66f)*bind["腰"];
        Bone("上半身").rotation=Quaternion.Euler(tilt+breath*1.8f,turn,roll)*bind["上半身"];
        Bone("上半身2").rotation=Quaternion.Euler(tilt+1+breath*2,turn+3*breath,roll+shift)*bind["上半身2"];
        float gaze=(Mathf.Sin(a+.55f)-Mathf.Sin(.55f))*.60f;
        neck.rotation=Quaternion.Euler(12+breath,2,-6)*bind["首"];
        head.rotation=Quaternion.Euler(8+1.4f*breath,3+3*gaze,-9+shift)*bind["頭"];
        waist.position+=V(dx,h,0)*scale-(P("左足")+P("右足"))*.5f;
        for(int i=0;i<2;i++)Leg(i);
        for(int i=0;i<2;i++)Arm(i);
        if(playingTransition){
            waist.SetPositionAndRotation(bodyTurn*waist.position,bodyTurn*waist.rotation);
            AimAtLens(lens,1);
        }
        secondary.SampleCrossSeat(phase*4);
        DrapeAtFloor(a);
        if(blink>=0){
            float u=Mathf.Clamp01((phase-.55f)/.065f);
            skin.SetBlendShapeWeight(blink,Mathf.Sin(u*Mathf.PI)*96);
        }
    }
    void DrapeAtFloor(float phase)
    {
        Vector3 pelvis=(P("左足")+P("右足"))*.5f;
        foreach(var bone in nodes){
            string n=bone.name;
            if(bone.childCount==0)continue;
            var child=bone.GetChild(0);
            if(n.StartsWith("Bn_m_tail_")&&!n.EndsWith("先")){
                if(!int.TryParse(n.Substring("Bn_m_tail_".Length),out var segment))continue;
                float t=(segment-1)/8f;
                // A low C curve beside the body keeps the plume visible in the front view.
                float swing=Mathf.Sin(phase-t*2.3f);
                float curl=(14+t*215+12*swing)*Mathf.Deg2Rad;
                var dir=V(Mathf.Sin(curl),-.69f+t*.92f+.18f*swing,-Mathf.Cos(curl));
                float len=Vector3.Distance(child.position,bone.position);
                if(len>.0001f){
                    dir.Normalize();
                    if(bone.position.y+dir.y*len<.048f)
                        dir.y=Mathf.Clamp((.048f-bone.position.y)/len,-1,1);
                    Aim(n,child.name,dir);
                }
                continue;
            }
            if(!(n.Contains("袖_")||n.StartsWith("裙_")||n.Contains("辫髮_")||n.Contains("_qun")||n.Contains("_hair")))continue;
            var v=child.position-bone.position;
            float length=v.magnitude;
            float floorHeight=isKeqing?.065f:.040f;
            if(n.Contains("袖_"))floorHeight=.112f;
            if(length<.001f||child.position.y>=floorHeight)continue;
            float dy=Mathf.Clamp(floorHeight-bone.position.y,-length,length*.82f);
            var spread=Flat(bone.position-pelvis+V(0,0,-.12f));
            var direction=Flat(Flat(v)*.35f+spread*.55f+Vector3.back*1.45f);
            if(playingTransition&&Flat(v).sqrMagnitude>.1f){
                float engage=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.036f,floorHeight-child.position.y));
                bool skirt=n.StartsWith("裙_");
                bool outerPanel=skirt&&(n.StartsWith("裙_5_")||n.StartsWith("裙_6_")||n.StartsWith("裙_7_"));
                if(outerPanel){
                    var flat=Flat(v);
                    direction=Quaternion.AngleAxis(engage*Vector3.SignedAngle(flat,direction,Vector3.up),Vector3.up)*flat;
                }else{
                    direction=Flat(Vector3.Lerp(Flat(v),direction,(skirt||n.Contains("袖_")?1:.42f)*engage));
                }
            }
            Aim(n,child.name,direction*Mathf.Sqrt(length*length-dy*dy)+Vector3.up*dy);
        }
    }

    void Leg(int i)
    {
        string s=i==0?"左":"右";float side=i==0?-1:1;
        string hip=s+"足",knee=s+"ひざ",foot=s+"足首",toe=s+"つま先";
        var start=P(hip);
        float length=Vector3.Distance(points[hip],points[knee]);
        float dy=Mathf.Clamp((i==0?.235f:.225f)*scale-start.y,-length+.0002f,length-.0002f);
        var guide=start+Vector3.up*dy+Flat(V(side*.80f,0,1))*Mathf.Sqrt(length*length-dy*dy);
        var ankleGoal=ankles[i];
        if(playingTransition)TransitionLeg(i,ref ankleGoal);
        Chain(hip,knee,foot,ankleGoal,guide,true);
        Basis(foot,points[toe]-points[foot],Vector3.up,V(-side*.86f,-.49f,.20f),V(0,.50f,.865f));
        Bone(foot).rotation=Quaternion.AngleAxis(solePitch[i],i==0?Vector3.forward:Vector3.back)*Bone(foot).rotation;
        if(playingTransition)TurnFoot(i,foot);
    }
    static readonly string[] Digits={"人指","中指","薬指","小指"};
    static readonly string[] Phalanges={"１","２"};
    void Arm(int i)
    {
        string s=i==0?"左":"右";float side=i==0?-1:1;
        string arm=s+"腕",elbow=s+"ひじ",wrist=s+"手首";
        var start=P(arm);
        Vector3 hand,pole,point,dorsal;
        // Locate the handhold on the front shin instead of the left/right knees.
        Vector3 k=P("左ひざ"),ankle=P("左足首");
        var centre=Vector3.Lerp(k,ankle,Mathf.InverseLerp(k.x,ankle.x,.012f*scale));
        hand=centre+V(i==0?-.026f:.066f,i==0?.125f:.151f,i==0?.019f:-.054f)*scale;
        hand+=(i==0?V(.001f,isKeqing?-.006f:0,-.016f):V(isKeqing?.022f:.032f,-.048f,isKeqing?-.002f:-.012f))*scale;
        pole=start+V(side*.035f,-.18f,-.095f)*scale;
        point=i==0?V(.19f,-.95f,.47f):V(-.39f,-.50f,.94f);
        dorsal=V(0,.4f,.98f);
        if(playingTransition)TransitionArm(i,ref hand,ref pole,ref point,ref dorsal);
        Chain(arm,elbow,wrist,hand,pole,false);
        if(playingTransition){
            point=Vector3.Slerp(point,(P(wrist)-P(elbow)).normalized,i==0?.30f:.15f);
            RelaxForearm(s,point,dorsal);
        }
        Basis(wrist,points[s+"中指１"]-points[wrist],Vector3.up,point,dorsal);
        for(int j=0;j<Digits.Length;j++)foreach(var segment in Phalanges){
            var finger=Bone(s+Digits[j]+segment);
            if(finger.childCount==0)continue;
            var axis=Vector3.Cross(finger.GetChild(0).position-finger.position,-dorsal);
            finger.rotation=Quaternion.AngleAxis((segment=="２"?10:4)+j*2,axis)*finger.rotation;
        }
        if(isKeqing&&i==0){
            var thumb=Bone(s+"親指０");
            Vector3 tip=P(s+"親指２")-thumb.position,index=P(s+"人指１")-thumb.position;
            var close=Quaternion.FromToRotation(tip,index);
            thumb.rotation=Quaternion.RotateTowards(Quaternion.identity,close,14)*thumb.rotation;
        }
    }
    static float Ease(float from,float to,float value){
        float u=Mathf.InverseLerp(from,to,value);
        return u*u*u*(10+u*(-15+6*u));
    }
    void TransitionLeg(int i,ref Vector3 goal){
        float footRise=FootProgress(i);
        float lift=Mathf.Sin(Mathf.PI*footRise);
        var footTurn=Quaternion.Euler(0,-34*footRise,0);
        goal=Quaternion.Inverse(bodyTurn)*(footTurn*goal+Vector3.up*(i==0?.029f:.014f)*lift*scale);
    }
    float FootProgress(int i){
        return i==0?Ease(.08f,.83f,progress):Ease(.23f,.96f,progress);
    }
    void TurnFoot(int i,string foot){
        var footTurn=Quaternion.Euler(0,-34*FootProgress(i),0);
        Bone(foot).rotation=Quaternion.Inverse(bodyTurn)*footTurn*Bone(foot).rotation;
    }
    void TransitionArm(int i,ref Vector3 hand,ref Vector3 pole,ref Vector3 point,ref Vector3 dorsal){
        float side=i==0?-1:1;
        var shoulder=P((i==0?"左":"右")+"腕");
        // Let the fingers unweight before the shin moves; both hands settle back onto it.
        float reach=liftHands*(i==0?1:.82f);
        hand+=V(side*.009f*reach,(i==0?.004f:.011f)+.014f*reach,.006f*reach)*scale;
        hand+=(i==0?V(-.009f,-.002f,-.008f):V(isKeqing?.021f:.013f,.003f,.024f))*scale;
        float rest=1-liftHands*.55f;
        hand+=(i==0?V(.003f,-.006f,-.015f):V(-.002f,isKeqing?-.023f:-.009f,-.005f))*rest*scale;
        string prefix=i==0?"左":"右";
        float upper=Vector3.Distance(points[prefix+"腕"],points[prefix+"ひじ"]);
        float fore=Vector3.Distance(points[prefix+"ひじ"],points[prefix+"手首"]);
        float softReach=Mathf.Sqrt(upper*upper+fore*fore-2*upper*fore*Mathf.Cos(158*Mathf.Deg2Rad));
        float band=.009f*scale;
        var reachVector=hand-shoulder;
        if(reachVector.magnitude>softReach-band){
            float distance=softReach-band*Mathf.Exp(-(reachVector.magnitude-softReach+band)/band);
            hand=shoulder+reachVector.normalized*distance;
        }
        if(i==1)point=Vector3.Slerp(point,V(-.24f,-.78f,.62f),.60f);
        point=Vector3.Slerp(point,(hand-shoulder).normalized,.18f);
        var outward=shoulder+V(side*.092f,-.13f,i==0?-.10f:-.055f)*scale;
        if(i==1 && isKeqing)outward+=V(-.014f,.092f,.008f)*scale;
        var alignment=hand-point.normalized*(.205f*scale);
        pole=Vector3.Lerp(outward,alignment,.49f);
        float elbowRoll=isKeqing?(i==0?30:33):(i==0?20:28);
        pole=shoulder+Quaternion.AngleAxis(side*elbowRoll,(hand-shoulder).normalized)*(pole-shoulder);
    }
    void RelaxForearm(string s,Vector3 point,Vector3 dorsal){
        var fore=Bone(s+"手捩");var wrist=Bone(s+"手首");
        var axis=(wrist.position-P(s+"ひじ")).normalized;
        var palmBasis=wrist.rotation*Quaternion.Inverse(bind[s+"手首"]);
        var current=Vector3.ProjectOnPlane(palmBasis*Vector3.up,axis);
        var intended=Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(dorsal,point),axis);
        if(current.sqrMagnitude>.001f&&intended.sqrMagnitude>.001f){
            float roll=Mathf.Clamp(Vector3.SignedAngle(current,intended,axis)*.48f,-38,38);
            fore.rotation=Quaternion.AngleAxis(roll,axis)*fore.rotation;
        }
    }

    void AimAtLens(Vector3 cameraPosition,float weight){
        Vector3 eyeMid=(eyes[0].position+eyes[1].position)*.5f;
        Vector3 aim=(cameraPosition-eyeMid).normalized;
        Quaternion delta=Quaternion.FromToRotation(head.rotation*Quaternion.Inverse(bind["頭"])*Vector3.forward,aim);
        neck.rotation=Quaternion.Slerp(Quaternion.identity,delta,.48f*weight)*neck.rotation;
        Vector3 front=head.rotation*Quaternion.Inverse(bind["頭"])*Vector3.forward;
        head.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(front,aim),.66f*weight)*head.rotation;
        foreach(var eye in eyes){
            front=eye.rotation*Quaternion.Inverse(bind[eye.name])*Vector3.forward;
            delta=Quaternion.FromToRotation(front,(cameraPosition-eye.position).normalized);
            eye.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*eye.rotation;
        }
    }
    // Endpoints are sampled from the live B1 clip and the calibrated crossed pose.
    // Feet use separate arcs, so the back leg folds first and the front ankle clears it.
    sealed class BridgeLimb {
        readonly Transform upper,middle,end;
        Vector3 fromUpper,fromMiddle,fromEnd,toUpper,toMiddle,toEnd;
        public BridgeLimb(Transform upper,Transform middle,Transform end){
            this.upper=upper;this.middle=middle;this.end=end;
        }
        public void CaptureSource(){fromUpper=upper.position;fromMiddle=middle.position;fromEnd=end.position;}
        public void CaptureTarget(){toUpper=upper.position;toMiddle=middle.position;toEnd=end.position;}
        public void PlaceLeg(float u,float side,float lift,float scale,float clearance=0){
            float arc=Mathf.Sin(u*Mathf.PI);
            var foot=Vector3.Lerp(fromEnd,toEnd,u)+V(side*.075f,lift,.075f)*arc*scale+V(side*.155f,0,.055f)*clearance*scale;
            var knee=Vector3.Lerp(fromMiddle,toMiddle,u)+V(side>0?.074f:.015f,.035f,.035f)*arc*scale+V(side*.18f,0,.025f)*clearance*scale;
            var axis=(foot-upper.position).normalized;
            SeatTransitionIK.Place(upper,middle,end,foot,Vector3.ProjectOnPlane(knee-upper.position,axis));
        }
        public void PlaceArm(float u,float side,float lift,float scale,float release,float opening,bool keqing){
            float reach=keqing?(side<0?.127f:.119f):.082f;
            var hand=Vector3.Lerp(fromEnd,toEnd,u)+V(side*reach*opening,lift*release,.115f*release)*scale;
            var axis=(hand-upper.position).normalized;
            bool departing=u<.5f;
            var shoulder=departing?fromUpper:toUpper;
            var ray=((departing?fromEnd:toEnd)-shoulder).normalized;
            var elbow=(departing?fromMiddle:toMiddle)-shoulder;
            var reference=Quaternion.FromToRotation(ray,axis)*Vector3.ProjectOnPlane(elbow,ray).normalized;
            var open=Vector3.ProjectOnPlane(V(side*.88f,-.30f,.18f),axis).normalized;
            float angle=Vector3.SignedAngle(reference,open,axis);
            // Keqing begins with the palms outside and the elbow planes nearly reversed.
            // Take the forward arc consistently when the B1 breathing cycle crosses 180 degrees.
            if(keqing&&departing){
                if(side<0&&angle<0)angle+=360;
                if(side>0&&angle>0)angle-=360;
            }
            SeatTransitionIK.Place(upper,middle,end,hand,Quaternion.AngleAxis(angle*release,axis)*reference);
        }
    }

    Vector3 previousLens;
    bool active;
    internal void Sample(float seconds,float sideProgress,float crossWeight,Vector3 lensWorld){
        if(crossWeight<=0){Disable();return;}
        LoadFit();
        if(crossWeight<1){
            var hipPosition=waist.position;var hipRotation=waist.rotation;
            root.localPosition=Vector3.zero;root.localRotation=Quaternion.identity;
            waist.SetPositionAndRotation(hipPosition,hipRotation);
            for(int i=1;i<nodes.Length;i++){bridgePositions[i]=nodes[i].localPosition;bridgeRotations[i]=nodes[i].localRotation;}
            foreach(var limb in limbs)limb.CaptureSource();
        }
        active=true;playingTransition=true;
        progress=Mathf.Clamp01(sideProgress);
        sideAmount=Ease(.12f,.92f,progress);
        liftHands=Ease(0,.27f,progress)*(1-Ease(.73f,1,progress));
        bodyTurn=Quaternion.Euler(0,-34*sideAmount,0);
        lens=previousLens=lensWorld;
        Evaluate(Mathf.Repeat(seconds*.25f,1));
        if(crossWeight<1){
            foreach(var limb in limbs)limb.CaptureTarget();
            float blend=Ease(0,1,crossWeight),skirtBlend=Ease(.24f,.87f,crossWeight);
            for(int i=1;i<nodes.Length;i++){
                float boneBlend=skirtBone[i]?skirtBlend:blend;
                nodes[i].localPosition=Vector3.LerpUnclamped(bridgePositions[i],nodes[i].localPosition,boneBlend);
                nodes[i].localRotation=Quaternion.SlerpUnclamped(bridgeRotations[i],nodes[i].localRotation,boneBlend);
            }
            limbs[0].PlaceLeg(Ease(.36f,.95f,crossWeight),-1,isKeqing?.095f:.14f,scale,Ease(.24f,.47f,crossWeight)*(1-Ease(.52f,.66f,crossWeight)));
            limbs[1].PlaceLeg(Ease(.18f,.71f,crossWeight),1,isKeqing?.048f:.075f,scale);
            float hands=Ease(.08f,.96f,crossWeight);
            float release=Ease(0,.27f,crossWeight)*(1-Ease(.68f,1,crossWeight));
            float open=Ease(0,.16f,crossWeight)*(1-Ease(.6f,.96f,crossWeight));
            if(isKeqing)release=Ease(.07f,.30f,crossWeight)*(1-Ease(.68f,1,crossWeight));
            limbs[2].PlaceArm(hands,-1,.125f,scale,release,isKeqing?open:release,isKeqing);
            float rightRelease=Ease(.021f,.3f,crossWeight)*(1-Ease(.66f,.98f,crossWeight));
            limbs[3].PlaceArm(hands,1,.145f,scale,rightRelease,isKeqing?open:rightRelease,isKeqing);
            float clothWeight=isKeqing?Ease(.46f,.66f,crossWeight)*(1-Ease(.83f,.99f,crossWeight)):
                Ease(.045f,.22f,crossWeight)*(1-Ease(.55f,.81f,crossWeight));
            float kneeRise=Ease(.30f,.47f,crossWeight)*(1-Ease(.66f,.83f,crossWeight));
            foreach(var panel in bridgeCloth){
                var tangent=panel.tip.position-panel.root.position;
                var offset=panel.sweep*clothWeight;
                if(!isKeqing&&panel.sweep.x>0)offset+=V(.024f,.083f,-.038f)*kneeRise;
                panel.root.rotation=Quaternion.FromToRotation(tangent,tangent+offset*scale)*panel.root.rotation;
            }
            secondary.SyncLegHelpers(false);
        }
        SetFit(crossWeight);
        secondary.RefreshCrossSeatSurfaces();
    }
    void SetFit(float weight){
        Shader.SetGlobalFloat("_CrossSeatFit",1);
        Shader.SetGlobalFloat("_SeatSleeveFit",1);
        Shader.SetGlobalFloat("_CrossSeatWeight",Ease(0,isKeqing?.56f:.26f,weight));
        Shader.SetGlobalVector("_SeatFacing",bodyTurn*Vector3.forward);
        var origin=root.position;
        Shader.SetGlobalVector("_CrossSeatOrigin",new Vector4(origin.x,origin.y,origin.z,weight));
    }
    internal void Finish(Vector3 actualLens,float crossWeight){
        if(!active||crossWeight<=0)return;
        var eyeMid=(eyes[0].position+eyes[1].position)*.5f;
        if((actualLens-previousLens).sqrMagnitude>.0000001f){
            var change=Quaternion.FromToRotation(previousLens-eyeMid,actualLens-eyeMid);
            neck.rotation=Quaternion.Slerp(Quaternion.identity,change,.48f*crossWeight)*neck.rotation;
            head.rotation=Quaternion.Slerp(Quaternion.identity,change,.34f*crossWeight)*head.rotation;
            previousLens=actualLens;
        }
        float gazeWeight=Ease(0,1,crossWeight);
        foreach(var eye in eyes){
            var front=eye.rotation*Quaternion.Inverse(bind[eye.name])*Vector3.forward;
            var delta=Quaternion.FromToRotation(front,(actualLens-eye.position).normalized);
            eye.rotation=Quaternion.Slerp(Quaternion.identity,delta,gazeWeight)*eye.rotation;
        }
        SetFit(crossWeight);
        secondary.RefreshCrossSeatSurfaces();
    }
    internal float ProjectedPelvisHeight(Vector3 cameraUp){
        return Vector3.Dot(Bone("下半身").TransformPoint(seatContactLocal),cameraUp);
    }
    internal void Disable(){
        if(!active)return;
        active=false;playingTransition=false;
        Shader.SetGlobalFloat("_CrossSeatFit",0);
        Shader.SetGlobalFloat("_SeatSleeveFit",0);
        Shader.SetGlobalFloat("_CrossSeatWeight",0);
    }
    public void Dispose(){Disable();}
}
}
