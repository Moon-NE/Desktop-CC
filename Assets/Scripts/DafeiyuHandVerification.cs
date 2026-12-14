using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
    internal static class DafeiyuHandVerification {
        internal static IEnumerator Run(FullPet pet,string folder,Action<bool,string> check){
            pet.VerificationOwnsMotion=true;pet.SelectCharacter("dafeiyu");pet.enabled=false;
            var motion=pet.Motion2;var bones=pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var wrists=new[]{bones["左手首"],bones["右手首"]};
            var elbows=new[]{bones["左ひじ"],bones["右ひじ"]};
            var knuckles=new[]{bones["左中指１"],bones["右中指１"]};
            var last=new Vector3[2];
            float Bend(int i)=>Vector3.Angle(wrists[i].position-elbows[i].position,knuckles[i].position-wrists[i].position);
            float Measure(ref float peak,bool first){
                float step=0;
                for(int i=0;i<2;i++){
                    peak=Mathf.Max(peak,Bend(i));
                    var p=Vector3.Lerp(wrists[i].position,knuckles[i].position,.73f);
                    if(!first)step=Mathf.Max(step,Vector3.Distance(p,last[i]));
                    last[i]=p;
                }
                return step;
            }
            try{
                using(var csv=new StreamWriter(Path.Combine(folder,"whale-hand-playback.csv"))){
                    csv.WriteLine("outfit,route,clip,frames,maxWristDeg,maxPalmStepCm,msPerEvaluation");
                    foreach(string style in new[]{"dress","tights","garters","apron-off"}){
                        pet.settings.FishStockings=style=="garters";pet.settings.FishSkirtStage=style=="dress"?0:style=="apron-off"?1:2;
                        pet.FishOutfit.Apply(pet.settings);
                        foreach(var clip in AllMotionPhysicsVerification.Catalog(pet.motionLibrary)){
                            float length=MotionLibraryV2.IsCrossSeat(clip)?4:clip=="WSeat"?3:pet.motionLibrary.Find(clip).length;
                            bool seated=MotionLibraryV2.IsCrossSeat(clip)||MotionLibraryV2.IsFittedSeat(clip)||clip=="WSeat"||clip=="B1"||clip=="M_00"||clip=="M_08"||clip=="M_27"||clip=="LeanIn";
                            int count=seated?Mathf.Max(24,Mathf.CeilToInt(length*30)):9;
                            motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));
                            float peak=0,step=0,separation=0;
                            var timer=System.Diagnostics.Stopwatch.StartNew();
                            for(int i=0;i<=count;i++){
                                float t=length*i/count;motion.Evaluate(t,seated?1f/30:0,Vector2.zero);
                                pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,640,640),new Vector2(320+100*Mathf.Sin(t),320),true,1f/30);
                                step=Mathf.Max(step,Measure(ref peak,i==0));
                                if(clip==MotionLibraryV2.HandsTogetherClip)separation=Mathf.Max(separation,Vector3.Distance(last[0],last[1]));
                            }
                            timer.Stop();
                            if(clip==MotionLibraryV2.HandsTogetherClip)check(separation<.095f,style+" keeps both hands together across the kneeling loop ("+separation.ToString("F3")+" m)");
                            csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},sample,{1},{2},{3:F2},{4:F2},{5:F3}",style,clip,count+1,peak,step*100,timer.Elapsed.TotalMilliseconds/(count+1)));
                            check(float.IsFinite(peak) && peak<75,style+" hand axes across "+clip+" incl. gaze");
                            yield return null;
                        }
                        if(style=="garters"||style=="apron-off")continue;
                        motion.SampleForTest("B1",0,1);double clock=0;
                        foreach(int pose in new[]{6,7,1,8,12,13,14,0}){
                            motion.ChangePose(pose,clock);
                            float peak=0,step=0;
                            for(int i=0;i<255;i++){
                                clock+=1.0/30;motion.Tick(clock,false);motion.Evaluate(clock,1f/30,Vector2.zero);
                                step=Mathf.Max(step,Measure(ref peak,i==0));
                            }
                            csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},transition,{1},255,{2:F2},{3:F2},",style,pose,peak,step*100));
                            check(motion.Pose==pose && !motion.Busy && float.IsFinite(step),style+" continuous hand playback to posture "+pose);
                            yield return null;
                        }
                    }
                }
            }finally{pet.enabled=true;}
        }
    }
}

