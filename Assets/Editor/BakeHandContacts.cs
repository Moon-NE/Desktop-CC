using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;
using Object=UnityEngine.Object;

// Calibrate with the actual skinned surfaces, including the renderer’s skirt
// displacement. The player only interpolates the resulting wrist corrections.
public static class BakeHandContacts {
 const int Steps=64;
 const string Asset="Assets/Resources/KeqingHandContacts.asset";
 const string Folder="Evidence/v2/motion-fixes/contacts";
 static readonly string[] Clips={"B1","M_00","M_08","M_27","M_28","M_29","M_30","M_31","A3"};
 struct Probe {public Vector3 p; public int group;}
 struct Result {
  public float minimum,palm,index,middle,ring,little;public int count;
  public string Row()=> $"{minimum*1000:F1},{palm*1000:F1},{index*1000:F1},{middle*1000:F1},{ring*1000:F1},{little*1000:F1},{count}";
 }
 static Result Measure(Probe[] probes,MeshCollider surface,Vector3 up) {
  var gaps=new[]{1f,1f,1f,1f,1f};float min=1;
  foreach(var probe in probes){
   var p=probe.p;
   if(!surface.Raycast(new Ray(p+up*.48f,-up),out var h,.93f))continue;
   float gap=Vector3.Dot(p-h.point,up);
   min=Mathf.Min(gap,min);
   if(probe.group>=0)gaps[probe.group]=Mathf.Min(gaps[probe.group],gap);
  }

  return new Result{minimum=min,palm=gaps[0],index=gaps[1],middle=gaps[2],ring=gaps[3],little=gaps[4],count=gaps.Count(gap=>gap<.99f)};
 }
 static int Region(string bone){
  if(bone.EndsWith("手首"))return 0;
  if(bone.EndsWith("１"))return -1;
  if(bone.Contains("人指"))return 1;
  if(bone.Contains("中指"))return 2;
  if(bone.Contains("薬指"))return 3;
  if(bone.Contains("小指"))return 4;
  return -1;
 }
 public static void Bake(){Run(true);}
 public static void CalibrateAndCheck(){Bake();Verify();}
 public static void Regress(){Bake();Verify();KeqingPoseCheck.Run();KeqingClothCheck.Run();}
 public static void Verify(){HandContactCheck.Run();Run(false);}
 static void Run(bool bake){
  Directory.CreateDirectory(Folder);
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var root="Assets/V2/Keqing/";
  var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+"KeqingModel.prefab"));
  var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+"KeqingMotions.asset");
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
  var src=skin.sharedMesh;var weights=src.boneWeights;var names=skin.bones.Select(b=>b.name).ToArray();
  var owner=weights.Select(w=>names[w.boneIndex0]).ToArray();var colors=src.colors32;var all=src.triangles;
  var mats=skin.sharedMaterials;
  int[] Faces(Func<int,bool> include){var v=new List<int>();for(int i=0;i<all.Length;i+=3)if(include(all[i])||include(all[i+1])||include(all[i+2]))v.AddRange(new[]{all[i],all[i+1],all[i+2]});return v.ToArray();}
  int mat=Array.FindIndex(mats,m=>m.name=="新規");if(mat<0)throw new Exception("Missing hand material.");
  int[] hand=src.GetTriangles(mat).Distinct().ToArray();
  int[][] sides=new[]{"左","右"}.Select(s=>hand.Where(v=>owner[v].StartsWith(s)&&(owner[v].EndsWith("手首")||owner[v].Contains("指"))).ToArray()).ToArray();
  if(sides.Any(ids=>ids.Length<160))throw new Exception("Missing hand skin probes.");
  int[] leg=src.GetTriangles(Array.FindIndex(mats,m=>m.name=="腿"));
  int[] skirt=Faces(i=>colors[i].g>40).Concat(leg).ToArray();
  var mesh=new Mesh();var go=new GameObject("contact");var collider=go.AddComponent<MeshCollider>();var shape=new Mesh();
  var tracks=new List<HandContactProfile.Track>();var csv=new StringBuilder("clip,phase,side,minMM,palmMM,indexMM,middleMM,ringMM,littleMM,regions,normalOffsetMM\n");
  var failures=new List<string>();
  var contactLog=new StringBuilder("phase,indexJointMM,middleJointMM,tipMM,palmMM,offsetFromJointsMM\n");
  var arms=new StringBuilder("clip,phase,side,upperDown,elbowOut,wristAboveHip,wristForward,shinForward,lowestFinger,wristPitch,indexFlex\n");
  bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
  try{
   using(var motion=new MotionPlayerV2(model,skin,library,0,0,false)){
    if(bake)motion.Rig.ClearContactProfileForBake();
    foreach(var clip in Clips){
     bool elbow=clip=="A3";
     var track=new HandContactProfile.Track{clip=clip,left=new float[Steps+1],right=new float[Steps+1]};
     motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));double time=0;
     if(elbow)track.palmShift=new Vector2[Steps+1];
     var low=new[]{float.MaxValue,float.MaxValue};var high=new[]{float.MinValue,float.MinValue};
     int frames=bake?Steps:Steps*2;
     bool seated=clip=="B1"||clip=="M_00"||clip=="M_08";
     // Breathing uses real time, so the same pose can meet a different
     // wrist phase on the next lap around the leg animation.
     int loops=!bake&&seated?3:1;
     for(int k=0;k<=frames*loops;k++){
      float phase=k==frames*loops?1:(k%frames)/(float)frames;
      int cycle=Math.Min(k/frames,loops-1);
      double until=(cycle+Math.Min(phase,.99999f))*library.Find(clip).length;
      while(time<until){float dt=(float)Math.Min(until-time,1d/30);time+=dt;motion.Evaluate(time,dt,Vector2.zero);}
      skin.BakeMesh(mesh);
      var raw=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
      var pts=KeqingClothCheck.GarmentVertices(mesh,raw,skin.transform,motion.Rig);
      collider.sharedMesh=null;shape.Clear();shape.vertices=pts;
      var elbowCenter=bones["右ひじ"].position;
      shape.triangles=elbow?Faces(i=>(owner[i]=="右ひじ"||owner[i]=="右腕")&&Vector3.Distance(pts[i],elbowCenter)<.070f):clip=="M_27"?leg:skirt;
      collider.sharedMesh=shape;
      for(int side=0;side<2;side++){
       if(side==1&&(clip=="M_27"||elbow))continue;
       var prefix=side==0?"左":"右";var wrist=bones[prefix+"手首"].position;
       var middle=bones[prefix+"中指１"].position;var axis=(middle-wrist).normalized;
       var probes=sides[side].Select(i=>new Probe{p=pts[i],group=owner[i].EndsWith("手首")&&Vector3.Dot(pts[i]-wrist,axis)<.022f?-1:Region(owner[i])}).ToArray();
       var normal=elbow?Vector3.down:motion.Rig.RestContactNormal(side==0);
       var info=Measure(probes,collider,normal);
       if(!bake&&seated){
        var across=Vector3.ProjectOnPlane(bones["右足"].position-bones["左足"].position,Vector3.up).normalized;
        var front=Vector3.Cross(across,Vector3.up);
        var upper=bones[prefix+"腕"].position;
        var segment=bones[prefix+"ひじ"].position-upper;
        var rest=wrist-bones[prefix+"足"].position;
        float down=Vector3.Dot(segment.normalized,Vector3.down);
        float elbowOut=Vector3.Dot(segment,across)*(side==0?-1:1);
        float foot=Vector3.Dot(bones[prefix+"足首"].position-bones[prefix+"ひざ"].position,front);

        var offset=new Vector3(Vector3.Dot(wrist-upper,across),wrist.y-upper.y,Vector3.Dot(wrist-upper,front));
        low[side]=Mathf.Min(low[side],offset.z);high[side]=Mathf.Max(high[side],offset.z);
        float wristPitch=Vector3.SignedAngle(Vector3.down,Vector3.ProjectOnPlane(axis,across),across);
        var baseJoint=bones[prefix+"人指１"].position;var midJoint=bones[prefix+"人指２"].position;
        float indexFlex=Vector3.Angle(midJoint-baseJoint,bones[prefix+"人指３"].position-midJoint);
        arms.AppendLine($"{clip},{phase:F4},{side},{down:F4},{elbowOut:F4},{rest.y:F4},{Vector3.Dot(rest,front):F5},{foot:F5},{probes.Min(probe=>probe.p.y):F4},{wristPitch:F3},{indexFlex:F3}");
        if(down<.89f||elbowOut>.085f||rest.y>.046f)failures.Add($"Raised seated arm: {clip} {phase:F4} {prefix}");
       }
       bool transition=clip=="M_28"||clip=="M_29"||clip=="M_30"||clip=="M_31";
       float travel=transition?Mathf.Sin(phase*Mathf.PI):0;
       if(!bake){
        bool contact=!transition&&(!elbow||phase>=.075f&&phase<=.865f);
        var fingers=new[]{info.index,info.middle,info.ring,info.little};
        if((seated&&(info.minimum<-.001f))||(contact&&!seated&&(info.minimum<-.0009f||(!elbow&&info.palm>.013f)||info.minimum>.010f||
            !elbow&&fingers.Count(gap=>gap<.015f)<2))||(transition&&info.minimum<-.0009f))
         failures.Add($"{clip} {phase:F4} {prefix} {info.Row()}");
       }
       float fit=0;
       if(bake&&info.count>0){
        float lift=(clip=="M_27"?.0018f:seated?.005f:.0025f)-info.minimum;
        // The hands are free to travel from lap to thigh or desk mid-transition.
        // Clearance is unilateral there; only settle back at the two endpoints.
        fit=Mathf.Lerp(lift,Mathf.Max(0,lift+.013f),Mathf.SmoothStep(0,1,travel));
        if(transition&&side==1)fit+=.005f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.095f,travel));
       }
       if(elbow&&phase>=.0625f&&phase<=.88f){
        Vector3[] Joint(string finger){
         var center=bones[finger+"２"].position;
         return sides[side].Where(i=>owner[i].StartsWith(finger)&&(pts[i]-center).sqrMagnitude<.012f*.012f).Select(i=>pts[i]).ToArray();
        }
        var indexJoint=Joint("左人指");var middleJoint=Joint("左中指");
        if(indexJoint.Length==0||middleJoint.Length==0)throw new InvalidOperationException("Missing knuckle skin probes.");
        var knuckles=(bones["左人指２"].position+bones["左中指２"].position)*.5f;
        var underside=pts.Where((point,i)=>(owner[i]=="右ひじ"||owner[i]=="右腕")&&(point-elbowCenter).sqrMagnitude<.055f*.055f).ToArray();
        float bottom=underside.Min(point=>point.y);
        var patch=underside.Where(point=>point.y<bottom+.003f).ToArray();
        var tip=patch.Aggregate(Vector3.zero,(sum,point)=>sum+point)/patch.Length;
        var shift=Vector3.ProjectOnPlane(tip-knuckles,Vector3.up);
        if(bake){
         track.palmShift[k]=new Vector2(shift.x,shift.z);
         var shifted=probes.Select(v=>new Probe{p=v.p+shift,group=v.group}).ToArray();
         fit=Measure(shifted,collider,normal).minimum-.0015f;
        }else if(phase>=.08f&&phase<=.86f){
         float Gap(Vector3[] pad)=>Measure(pad.Select(point=>new Probe{p=point}).ToArray(),collider,normal).minimum;
         float indexGap=Gap(indexJoint),middleGap=Gap(middleJoint);
         float contact=Mathf.Min(indexGap,middleGap);
         float tipGap=Gap(sides[side].Where(i=>owner[i]=="左人指３"||owner[i]=="左中指３").Select(i=>pts[i]).ToArray());
         contactLog.AppendLine($"{phase:F4},{indexGap*1000:F3},{middleGap*1000:F3},{tipGap*1000:F3},{info.palm*1000:F3},{shift.magnitude*1000:F3}");
         if(contact>.005f||Mathf.Max(indexGap,middleGap)>.015f||tipGap<contact+.003f||info.palm<contact+.005f||shift.magnitude>.014f)
          failures.Add($"Elbow misses knuckles {phase:F3}: {indexGap:F4}, {middleGap:F4}, palm {info.palm:F4}, offset {shift.magnitude:F4}");
        }
       }else if(elbow)fit=0;
       if(bake)(side==0?track.left:track.right)[k]=fit;
       csv.AppendLine($"{clip},{phase:F4},{side},{info.Row()},{fit*1000:F2}");
      }
     }
     if(bake&&clip.StartsWith("M_")&&clip!="M_27"&&clip!="M_00"&&clip!="M_08"){
      foreach(var keys in new[]{track.left,track.right}){
       var rawKeys=(float[])keys.Clone();
       for(int j=1;j<Steps;j++){
        float peak=Mathf.Max(rawKeys[j-1],rawKeys[j],rawKeys[j+1]);
        keys[j]=Mathf.Lerp(rawKeys[j],peak,Mathf.Sin(j*Mathf.PI/Steps));
       }
      }
     }
     if(bake&&(clip=="M_00"||clip=="M_08"||clip=="B1")){
      // A fixed clearance for the whole seated loop keeps fabric motion out of the wrists.
      foreach(var keys in new[]{track.left,track.right}){
       float clearance=Mathf.Max(0,keys.Max())+.003f;
       for(int j=0;j<keys.Length;j++)keys[j]=clearance;
      }
     }
     if(!bake&&(clip=="M_00"||clip=="M_08"||clip=="B1")){
      for(int side=0;side<2;side++)
       if(high[side]-low[side]<.006f||high[side]-low[side]>.036f)
        failures.Add($"Seated wrist motion outside relaxed range: {clip} {side} {high[side]-low[side]:F4}");
     }
     tracks.Add(track);
    }
   }
   File.WriteAllText(Folder+(bake?"/calibration.csv":"/verified.csv"),csv.ToString());
   if(!bake){File.WriteAllText(Folder+"/arm-motion.csv",arms.ToString());File.WriteAllText(Folder+"/knuckles.csv",contactLog.ToString());}
   if(failures.Count>0)throw new InvalidOperationException("Hand contact regression: "+string.Join("\n",failures.Take(20)));
   if(bake){
    var profile=AssetDatabase.LoadAssetAtPath<HandContactProfile>(Asset);
    if(!profile){profile=ScriptableObject.CreateInstance<HandContactProfile>();AssetDatabase.CreateAsset(profile,Asset);}
    profile.tracks=tracks.ToArray(); EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
   }
  }finally{
   Physics.queriesHitBackfaces=old;Object.DestroyImmediate(go);Object.DestroyImmediate(shape);Object.DestroyImmediate(mesh);Object.DestroyImmediate(model);
  }
 }
}
