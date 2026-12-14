#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MintUnityFull {
 public static class BakeStandingGestures {
  static readonly string[] Roles={"Mint","Keqing","Lacrimosa"};
  static readonly string[] Moves={MotionLibraryV2.HandBehindHead,MotionLibraryV2.LeanIn,MotionLibraryV2.ShoulderLook};
  const int Steps=80;
  const float Duration=4;
  const string Root="Assets/V2/StandingGestures";
  internal const string Evidence="Evidence/站姿小动作_3.0.16";
  [Serializable] sealed class ReferenceFrame {public float[] v,offsets;}
  [Serializable] sealed class Reference {
   public string[] names;public float[] rest;public ReferenceFrame[] frames;
   Dictionary<string,int> index;int first,next;float fraction;
   public void Bind(){index=names.Select((name,i)=>(name,i)).ToDictionary(x=>x.name,x=>x.i);}
   public void SetTime(float t){float f=t*(frames.Length-1);first=Mathf.FloorToInt(f);next=Mathf.Min(first+1,frames.Length-1);fraction=f-first;}
   static Vector3 Read(float[] v,int i)=>new Vector3(v[i],v[i+1],v[i+2]);
   public Vector3 Rest(string name)=>Read(rest,index[name]*3);
   public Vector3 Point(string name){int i=index[name]*7;return Vector3.Lerp(Read(frames[first].v,i),Read(frames[next].v,i),fraction);}
   public Vector3 Offset(string name){int i=index[name]*3;return Vector3.Lerp(Read(frames[first].offsets,i),Read(frames[next].offsets,i),fraction);}
   public Quaternion Delta(string name){
    int j=index[name]*7+3;Quaternion Q(float[] a)=>new Quaternion(a[j],a[j+1],a[j+2],a[j+3]).normalized;
    return Quaternion.Slerp(Q(frames[first].v),Q(frames[next].v),fraction);
   }
  }

  sealed class Skeleton {
   readonly Reference pose;readonly string role,plant;
   readonly Transform[] nodes,authored;readonly Dictionary<string,Transform> bones;
   readonly Dictionary<Transform,Vector3> restPosition,neutralPosition,basePosition;
   readonly Dictionary<Transform,Quaternion> restRotation,neutralRotation,baseRotation,calibration;
   readonly List<(Transform panel,Transform thigh,Vector3 axis)> panels=new List<(Transform,Transform,Vector3)>();
   readonly float scale;readonly Vector3 plantedAnkle;
   Vector3 P(string name)=>bones[name].position;
   public Skeleton(GameObject model,string role,int move,Reference pose,Dictionary<string,(Vector3,Quaternion)> idle,float toeY){
    this.role=role;this.pose=pose;plant=move==1?"右":"左";
    nodes=model.GetComponentsInChildren<Transform>(true);
    bones=nodes.GroupBy(n=>n.name).ToDictionary(g=>g.Key,g=>g.First());
    restPosition=nodes.ToDictionary(n=>n,n=>n.position);restRotation=nodes.ToDictionary(n=>n,n=>n.rotation);
    neutralPosition=nodes.ToDictionary(n=>n,n=>n.localPosition);neutralRotation=nodes.ToDictionary(n=>n,n=>n.localRotation);
    basePosition=new Dictionary<Transform,Vector3>(neutralPosition);baseRotation=new Dictionary<Transform,Quaternion>(neutralRotation);
    calibration=nodes.ToDictionary(n=>n,n=>Quaternion.identity);
    var specified=new HashSet<string>(pose.names);
    authored=nodes.Where(n=>specified.Contains(n.name)).ToArray();
    float leg=(P("左足")-P("左ひざ")).magnitude+(P("左ひざ")-P("左足首")).magnitude;
    scale=leg/((pose.Rest("左足")-pose.Rest("左ひざ")).magnitude+(pose.Rest("左ひざ")-pose.Rest("左足首")).magnitude);
    foreach(var side in new[]{"左","右"}){
     Vector3 target=P(side+"ひじ")-P(side+"腕"),source=pose.Rest(side+"ひじ")-pose.Rest(side+"腕");
     var armBasis=Quaternion.FromToRotation(target,source);
     foreach(var n in bones[side+"腕"].GetComponentsInChildren<Transform>(true))calibration[n]=armBasis;
     Quaternion Fingers(Func<string,Vector3> point)=>Quaternion.LookRotation(point(side+"中指１")-point(side+"手首"),point(side+"人指１")-point(side+"小指１"));
     var handBasis=Fingers(pose.Rest)*Quaternion.Inverse(Fingers(P));
     foreach(var n in bones[side+"手首"].GetComponentsInChildren<Transform>(true))calibration[n]=handBasis;
     foreach(var suffix in new[]{"","D"})foreach(var pair in new[]{("足","ひざ"),("ひざ","足首")}){
      string a=side+pair.Item1+suffix,b=side+pair.Item2+suffix;
      if(bones.ContainsKey(a)&&bones.ContainsKey(b))calibration[bones[a]]=Quaternion.FromToRotation(P(b)-P(a),pose.Rest(b)-pose.Rest(a));
     }
    }
    foreach(var n in authored){
     if(n.name.Contains("_elbow"))calibration[n]=calibration[bones[(n.name.Contains("_l_")?"左":"右")+"腕"]];
     if(idle.TryGetValue(n.name,out var state)){basePosition[n]=state.Item1;baseRotation[n]=state.Item2;}
    }
    if(role=="Mint")foreach(var panel in nodes.Where(n=>n.name.Contains("_qun")&&n.parent==bones["下半身"])){
     string side=(panel.position-P("左足")).sqrMagnitude<(panel.position-P("右足")).sqrMagnitude?"左":"右";
     panels.Add((panel,bones[side+"足"],panel.parent.InverseTransformDirection(P(side+"ひざ")-P(side+"足"))));
    }
    plantedAnkle=P(plant+"足首")+Vector3.up*(toeY-P(plant+"つま先").y);
   }

   Vector3 HandGoal(string s,int move){
    string anchor=move==1?"左ひざ":move==0&&s=="右"?"右足":move==2&&s=="左"?"上半身2":"頭";
    Vector3 goal=P(anchor)+(pose.Point(s+"手首")-pose.Point(anchor))*scale;
    if(role=="Lacrimosa"){
     if(move==1)goal+=Vector3.forward*.012f+(s=="左"?Vector3.left:Vector3.right)*.009f;
     else if(anchor=="頭")goal+=(pose.Point(s+"手首")-pose.Point("頭")).normalized*.013f;
    }
    return goal;
   }
   void FitLeanReach(){
    // Match the reference elbow opening using each actor's own arm lengths.
    // Pitch the torso first so the cuffs can reach without locking either elbow.
    var spine=bones["上半身"];var original=spine.rotation;
    var pivot=spine.position;var across=Vector3.ProjectOnPlane(P("左腕")-P("右腕"),Vector3.up).normalized;
    var sides=new[]{"右","左"};
    var goals=sides.Select(s=>HandGoal(s,1)).ToArray();
    var shoulder=sides.Select(s=>P(s+"腕")).ToArray();
    var reach=sides.Select(s=>{
     float upper=(P(s+"腕")-P(s+"ひじ")).magnitude,lower=(P(s+"手首")-P(s+"ひじ")).magnitude;
     float cosine=Vector3.Dot((pose.Point(s+"ひじ")-pose.Point(s+"腕")).normalized,(pose.Point(s+"手首")-pose.Point(s+"ひじ")).normalized);
     return Mathf.Sqrt(upper*upper+lower*lower+2*upper*lower*cosine);
    }).ToArray();
    float best=0,loss=float.PositiveInfinity;
    for(int angle=-20;angle<=20;angle++){
     var swing=Quaternion.AngleAxis(angle,across);float score=angle*angle*.00000012f;
     for(int i=0;i<2;i++){float diff=(pivot+swing*(shoulder[i]-pivot)-goals[i]).magnitude-reach[i];score+=diff*diff;}
     if(score<loss){loss=score;best=angle;}
    }
    spine.rotation=Quaternion.AngleAxis(best,across)*original;
    for(int i=0;i<2;i++){
     string s=sides[i];var delta=P(s+"腕")-goals[i];var correction=delta.normalized*(reach[i]-delta.magnitude);
     bones[s+"肩P"].position+=Vector3.ClampMagnitude(correction,.023f);
    }
   }


   void FitArms(int move){
    if(move==1)FitLeanReach();
    foreach(string s in new[]{"右","左"}){
     var goal=HandGoal(s,move);
     var sourceArm=pose.Point(s+"腕");var sourceAxis=pose.Point(s+"手首")-sourceArm;
     var pole=Vector3.ProjectOnPlane(pose.Point(s+"ひじ")-sourceArm,sourceAxis);
     var arm=bones[s+"腕"];var elbow=bones[s+"ひじ"];var wrist=bones[s+"手首"];
     SeatTransitionIK.Place(arm,elbow,wrist,goal,Vector3.ProjectOnPlane(pole,goal-arm.position));
    }
   }
   void FitTail(){
    // Sample the nine reference links by normalized chain length onto the six weighted Lacrimosa links.
    Vector3 At(float u){
     float b=u*9;int j=Mathf.Min(8,(int)b);
     string name(int k)=>k==9?"Bn_m_tail_009先":"Bn_m_tail_"+(k+1).ToString("000");
     return Vector3.Lerp(pose.Point(name(j)),pose.Point(name(j+1)),b-j);
    }
    for(int i=1;i<=6;i++){
     var n=bones["尾-"+i];var v=P("尾-"+(i+1))-n.position;
     n.rotation=Quaternion.FromToRotation(v,At(i/6f)-At((i-1)/6f))*n.rotation;
    }
   }
   public void Sample(int move,float t){
    foreach(var n in nodes)n.SetLocalPositionAndRotation(neutralPosition[n],neutralRotation[n]);
    float weight=MotionLibraryV2.GestureEnvelope(t);pose.SetTime(t);
    foreach(var n in authored){
     n.rotation=pose.Delta(n.name)*calibration[n]*restRotation[n];
     if(role=="Mint")n.position=pose.Point(n.name);
     else n.position+=pose.Offset(n.name)*scale;
    }
    if(role!="Mint"){
     if(move==1){
      var other=bones["左足首"];var leg=bones["左足"];var knee=bones["左ひざ"];
      var goal=P("右足首")+(pose.Point("左足首")-pose.Point("右足首"))*scale;
      goal.y=P("右足首").y+(restPosition[other].y-restPosition[bones["右足首"]].y);
      var bend=Vector3.ProjectOnPlane(knee.position-leg.position,goal-leg.position);
      SeatTransitionIK.Place(leg,knee,other,goal,bend);
     }
     FitArms(move);if(role=="Lacrimosa")FitTail();
    }
    foreach(var entry in panels){
     var knee=bones[(entry.thigh.name.StartsWith("左")?"左":"右")+"ひざ"];
     var swing=Quaternion.FromToRotation(entry.panel.parent.TransformDirection(entry.axis),knee.position-entry.thigh.position);
     var fit=Quaternion.Slerp(Quaternion.identity,swing,move==1?.90f:.68f);
     var pivot=entry.thigh.position;entry.panel.SetPositionAndRotation(pivot+fit*(entry.panel.position-pivot),fit*entry.panel.rotation);
    }
    foreach(var n in nodes){
     n.SetLocalPositionAndRotation(Vector3.Lerp(basePosition[n],n.localPosition,weight),Quaternion.Slerp(baseRotation[n],n.localRotation,weight));
    }
    bones["腰"].position+=plantedAnkle-P(plant+"足首");
   }
  }

  static AnimationCurve Curve(float[] values,float tolerance){
   var keep=new SortedSet<int>{0,Steps};
   void Split(int start,int end){
    int worst=-1;float error=tolerance;
    for(int i=start+1;i<end;i++){
     float diff=Mathf.Abs(values[i]-Mathf.Lerp(values[start],values[end],(i-start)/(float)(end-start)));
     if(diff>error){error=diff;worst=i;}
    }
    if(worst<0)return;keep.Add(worst);Split(start,worst);Split(worst,end);
   }
   Split(0,Steps);
   var keys=keep.Select(i=>new Keyframe(i*Duration/Steps,values[i])).ToArray();
   for(int i=1;i<keys.Length;i++)keys[i-1].outTangent=keys[i].inTangent=(keys[i].value-keys[i-1].value)/(keys[i].time-keys[i-1].time);
   return new AnimationCurve(keys);
  }
  static AnimationClip Bake(GameObject model,string role,int move,Reference reference,Dictionary<string,(Vector3,Quaternion)> idle,float toeY){
   var nodes=model.GetComponentsInChildren<Transform>(true);
   var bindP=nodes.Select(t=>t.localPosition).ToArray();var bindQ=nodes.Select(t=>t.localRotation).ToArray();
   var pos=new Vector3[Steps+1][];var rot=new Quaternion[Steps+1][];
   var rig=new Skeleton(model,role,move,reference,idle,toeY);
   for(int i=0;i<=Steps;i++){
    rig.Sample(move,i/(float)Steps);
    pos[i]=nodes.Select(t=>t.localPosition).ToArray();rot[i]=nodes.Select(t=>t.localRotation).ToArray();
    if(i>0)for(int j=0;j<nodes.Length;j++){
     var q=rot[i][j];if(Quaternion.Dot(q,rot[i-1][j])<0)rot[i][j]=new Quaternion(-q.x,-q.y,-q.z,-q.w);
    }
   }
   var clip=new AnimationClip{name=Moves[move],legacy=true,frameRate=Steps/Duration,wrapMode=WrapMode.Once};
   var keys=new List<EditorCurveBinding>();var curves=new List<AnimationCurve>();
   for(int j=1;j<nodes.Length;j++){
    var path=AnimationUtility.CalculateTransformPath(nodes[j],model.transform);
    void Add(string prop,float[] v,float tolerance){keys.Add(EditorCurveBinding.FloatCurve(path,typeof(Transform),prop));curves.Add(Curve(v,tolerance));}
    if(pos.Any(v=>(v[j]-bindP[j]).sqrMagnitude>1e-11f))for(int k=0;k<3;k++)
     Add("m_LocalPosition."+"xyz"[k],pos.Select(v=>v[j][k]).ToArray(),.000015f);
    if(rot.Any(q=>Mathf.Abs(Quaternion.Dot(q[j],bindQ[j]))<.9999999f))for(int k=0;k<4;k++)
     Add("m_LocalRotation."+"xyzw"[k],rot.Select(v=>v[j][k]).ToArray(),.0001f);
   }
   AnimationUtility.SetEditorCurves(clip,keys.ToArray(),curves.ToArray());
   string pathName=Root+"/"+role+"/"+clip.name+".anim";
   var old=AssetDatabase.LoadAssetAtPath<AnimationClip>(pathName);
   if(old){EditorUtility.CopySerialized(clip,old);Object.DestroyImmediate(clip);clip=old;EditorUtility.SetDirty(clip);}
   else AssetDatabase.CreateAsset(clip,pathName);
   return clip;
  }
  public static void Run(){
   Directory.CreateDirectory(Evidence);
   foreach(string role in Roles)Directory.CreateDirectory(Root+"/"+role);
   AssetDatabase.Refresh();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var references=new[]{"01","02","04"}.Select(id=>JsonUtility.FromJson<Reference>(File.ReadAllText("tools/stand"+id+".json"))).ToArray();
   foreach(var data in references)data.Bind();
   foreach(string role in Roles){
    string folder="Assets/V2/"+(role=="Mint"?"":role+"/");
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+role+"Model.prefab");
    var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(folder+(role=="Mint"?"MotionLibrary":role+"Motions")+".asset");
    var first=Object.Instantiate(prefab);var skin=first.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.enabled);
    float toeY;Dictionary<string,(Vector3,Quaternion)> idle;
    using(var player=new MotionPlayerV2(first,skin,lib,0,0,false)){
     player.SampleForTest("A1",.15f,0);toeY=first.GetComponentsInChildren<Transform>().Where(t=>t.name=="左つま先"||t.name=="右つま先").Min(t=>t.position.y)-lib.standingOffset;
     idle=first.GetComponentsInChildren<Transform>(true).GroupBy(n=>n.name).ToDictionary(g=>g.Key,g=>(g.First().localPosition,g.First().localRotation));
    }
    Object.DestroyImmediate(first);lib.standingGestures=new AnimationClip[Moves.Length];
    for(int i=0;i<Moves.Length;i++){var model=Object.Instantiate(prefab);lib.standingGestures[i]=Bake(model,role,i,references[i],idle,toeY);Object.DestroyImmediate(model);}
    EditorUtility.SetDirty(lib);
   }
   AssetDatabase.SaveAssets();StandingGestureReview.Run();Debug.Log("STANDING_GESTURES_PASS");
  }
 }
}
#endif