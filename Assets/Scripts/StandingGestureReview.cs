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
 public static class StandingGestureReview {
  static void Require(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
  public static void Run(){
   string folder=BakeStandingGestures.Evidence;
   Directory.CreateDirectory(folder);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var rows=new List<string>{"role,move,ankleLiftCm,plantedFootTravelCm,nearHandHeadCm,handKneeCm,lipRange,browRange,lidRange,tailTipSpanCm,tailPeakStepCm"};
   bool captureFrames=Environment.GetCommandLineArgs().Contains("-portraitFrames");
   string frameFolder=Path.Combine(Path.GetTempPath(),"CCv3-portrait-frames-3015");
   if(captureFrames)Directory.CreateDirectory(frameFolder);
   var landmarks=new List<string>{"role,move,bone,x_over_leg,y_over_leg,depth_over_leg"};
   foreach(string role in new[]{"Mint","Keqing","Lacrimosa"}){
    string dir="Assets/V2/"+(role=="Mint"?"":role+"/");
    var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(dir+role+"Model.prefab"));
    var lib=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(dir+(role=="Mint"?"MotionLibrary":role+"Motions")+".asset");
    var sk=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.enabled);
    var bones=model.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
    var face=sk.sharedMesh;
    int lip=face.GetBlendShapeIndex("口角上げ"),blink=face.GetBlendShapeIndex("まばたき"),brow=face.GetBlendShapeIndex("にこり");
    var mesh=new Mesh();var verts=new List<Vector3>();var weights=face.boneWeights;
    int tip=Array.FindIndex(sk.bones,b=>b.name==(role=="Mint"?"Bn_m_tail_009":"尾-6"));
    var indices=Enumerable.Range(0,weights.Length).Where(j=>weights[j].boneIndex0==tip&&weights[j].weight0>.2f).ToArray();
    Require(role=="Keqing"||indices.Length>0,role+" tail skin");
    Vector3 P(string n)=>bones[n].position;
    using(var motion=new MotionPlayerV2(model,sk,lib,0,0,false)){
     double now=0;string previous=null;
     for(int cycle=0;cycle<2;cycle++){
      var seen=new HashSet<string>();
      for(int j=0;j<7;j++){
       Require(motion.RandomAction(now),"Random interaction not started");string name=motion.ClipName;
       Require(name!=previous&&seen.Add(name),role+" repeated "+name);previous=name;
       double start=now;float length=lib.Find(name).length;
       if(MotionLibraryV2.IsPortraitGesture(name)&&cycle==0){
        var tails=new List<Vector3>();float tailStep=0,tailSpan=0,plantTravel=0,ankleLift=0,nearHead=0,nearKnee=0;
        var lips=new List<float>();var lids=new List<float>();var brows=new List<float>();Vector3 plant=default;
        string support=name==MotionLibraryV2.LeanIn?"右":"左";string free=support=="右"?"左":"右";
        bool captured=false;
        for(int frame=0;frame<120;frame++){
         float t=frame/30f;now=start+t;motion.Tick(now,false);motion.Evaluate(now,1f/30,Vector2.zero);
         if(captureFrames&&frame%3==0)FittedSeatReview.Capture(sk,motion.CameraRotation,role+"_"+name+"_"+(frame/3).ToString("D2"),frameFolder);
         if(frame==14)plant=P(support+"足首");
         if(frame>=14)plantTravel=Mathf.Max(plantTravel,(P(support+"足首")-plant).magnitude);
         if(frame==57){
          var ground=P(support+"足首");float leg=(P("右足")-P("右ひざ")).magnitude+(P("右ひざ")-ground).magnitude;
          foreach(string bone in new[]{"腰","首","頭","左腕","右腕","左ひじ","右ひじ","左手首","右手首","左ひざ","右ひざ","左足首"}){
           var relative=(P(bone)-ground)/leg;
           landmarks.Add(FormattableString.Invariant($"{role},{name},{bone},{-relative.x:F3},{relative.y:F3},{relative.z:F3}"));
          }
          File.WriteAllLines(folder+"/landmarks.csv",landmarks);
          if(name==MotionLibraryV2.LeanIn){
           var across=Vector3.ProjectOnPlane(P("左腕")-P("右腕"),Vector3.up).normalized;
           var back=Vector3.Cross(across,Vector3.up);
           foreach(string s in new[]{"右","左"}){
            var shoulder=P(s+"腕");var elbow=P(s+"ひじ");var wrist=P(s+"手首");var line=wrist-shoulder;
            var pole=Vector3.ProjectOnPlane(elbow-shoulder,line).normalized;
            float bend=Vector3.Angle(elbow-shoulder,wrist-elbow);
            float backward=Vector3.Dot(pole,Vector3.ProjectOnPlane(back,line).normalized);
            float wristBend=Vector3.Angle(wrist-elbow,P(s+"中指１")-wrist);
            Require(bend>5&&bend<38&&backward>.12f&&wristBend<31,FormattableString.Invariant($"{role} {s} elbow {bend:F1} pole {backward:F2} wrist {wristBend:F1}"));
            Require((wrist-P("左ひざ")).magnitude<(wrist-P("右ひざ")).magnitude&&P(s+"中指３").y<P("左ひざ").y,role+" same knee and low fingertips "+s);
           }
          }else if(name==MotionLibraryV2.ShoulderLook){
           var supportThigh=P("左足")-P("左ひざ");var k=P("右ひざ");var shin=P("右足首")-k;
           float h=(k.y-P("左ひざ").y)/supportThigh.y;
           float u=(P("左ひざ").x+h*supportThigh.x-k.x)/(shin.x-shin.y*supportThigh.x/supportThigh.y);
           Vector3 crossing=k+u*shin;
           float depth=crossing.z-(P("左ひざ")+(crossing.y-P("左ひざ").y)/supportThigh.y*supportThigh).z;
           Require(u>0&&u<1&&depth>.045f,role+" folded shin in front of supporting leg "+depth);
           if(role!="Keqing"){
            string a=role=="Mint"?"Bn_m_tail_001":"尾-1",b=role=="Mint"?"Bn_m_tail_005":"尾-4",c=role=="Mint"?"Bn_m_tail_009先":"尾-7";
            Require(P(b).y<P(a).y-.06f&&P(c).y>P(role=="Mint"?"Bn_m_tail_009":"尾-6").y+.001f&&(P(c)-P(a)).sqrMagnitude>.025f,role+" curved tail "+P(a)+" "+P(b)+" "+P(c));
           }
          }


          ankleLift=P(free+"足首").y-P(support+"足首").y;
          nearHead=Mathf.Min((P("左手首")-P("頭")).magnitude,(P("右手首")-P("頭")).magnitude);
          nearKnee=Mathf.Max((P("左手首")-P("左ひざ")).magnitude,(P("右手首")-P("左ひざ")).magnitude);
         }
         if(!captured&&frame>=50&&frame<=72&&sk.GetBlendShapeWeight(blink)<20){
          FittedSeatReview.Capture(sk,motion.CameraRotation,role+"_"+name,folder);captured=true;
         }
         lips.Add(sk.GetBlendShapeWeight(lip));lids.Add(sk.GetBlendShapeWeight(blink));if(brow>=0)brows.Add(sk.GetBlendShapeWeight(brow));
         if(indices.Length>0&&frame>=12){
          sk.BakeMesh(mesh);mesh.GetVertices(verts);Vector3 sum=Vector3.zero;foreach(int i in indices)sum+=verts[i];
          var hip=bones["下半身"];var pt=hip.InverseTransformPoint(sk.transform.TransformPoint(sum/indices.Length))*Mathf.Abs(hip.lossyScale.x);
          if(tails.Count>0)tailStep=Mathf.Max(tailStep,(pt-tails[tails.Count-1]).magnitude);
          foreach(var other in tails)tailSpan=Mathf.Max(tailSpan,(other-pt).magnitude);
          tails.Add(pt);
         }
        }
        float Range(List<float> v)=>v.Count==0?0:v.Max()-v.Min();
        rows.Add(FormattableString.Invariant($"{role},{name},{ankleLift*100:F2},{plantTravel*100:F2},{nearHead*100:F2},{nearKnee*100:F2},{Range(lips):F1},{Range(brows):F1},{Range(lids):F1},{tailSpan*100:F2},{tailStep*100:F2}"));File.WriteAllLines(folder+"/runtime.csv",rows);
        Require(captured&&plantTravel<.012f&&Range(lips)>2,role+" foot or face "+name);
        Require(name==MotionLibraryV2.LeanIn?Mathf.Abs(ankleLift)<.015f&&nearKnee<.31f:ankleLift>.20f&&nearHead<.24f,role+" reference geometry "+name);
        Require(indices.Length==0||tailStep<.075f&&tailSpan>.035f,role+" tail motion "+name);
       }
       now=start+length+.02;motion.Tick(now,false);motion.Evaluate(now,.033f,Vector2.zero);now+=.5;motion.Tick(now,false);motion.Evaluate(now,.033f,Vector2.zero);
       Require(!motion.Busy&&motion.Pose==0&&motion.ClipName==motion.StandingIdle,"Return to standing "+role+" "+name);now+=.1;
      }
      Require(seen.Count==7&&lib.standingGestures.All(c=>seen.Contains(c.name)&&!c.isLooping&&Mathf.Abs(c.length-4)<.01f),role+" pool");
     }
    }
    Object.DestroyImmediate(mesh);Object.DestroyImmediate(model);
   }
   Debug.Log("STANDING_REVIEW_PASS");
  }
 }
}
#endif