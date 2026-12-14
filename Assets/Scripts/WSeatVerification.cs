using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
 internal static class WSeatVerification {
    static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
    static readonly string[] Idles={"A3","B1","B5","M_00","M_08","M_27",MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip,MotionLibraryV2.WSeatClip};
    static readonly string[] Marks={"腰","頭","左腕","左ひじ","左手首","左ひざ","左足首","右腕","右ひじ","右手首","右ひざ","右足首"};
    const int W=MotionLibraryV2.WSeatPose;
    static string F(float x)=>x.ToString("F6",Culture);
    static string Arg(string name,string fallback){var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,name);return i>=0&&i+1<a.Length?a[i+1]:fallback;}
    static void Shot(FullPet pet,string file){
        var old=RenderTexture.active;RenderTexture.active=pet.Picture;
        var pic=new Texture2D(pet.Picture.width,pet.Picture.height,TextureFormat.RGBA32,false);
        try{pic.ReadPixels(new Rect(0,0,pic.width,pic.height),0,0);pic.Apply();File.WriteAllBytes(file,pic.EncodeToPNG());}
        finally{RenderTexture.active=old;UnityEngine.Object.Destroy(pic);}
    }
    static void Select(FullPet pet,DesktopShell desktop,int target){
        desktop.Dock(false);pet.RefreshSupportAfterRelocation();
        if(target==0){var r=desktop.PetBounds;var area=Native.MonitorAt(r.Left,r.Top).Work;desktop.MoveSeat(area.Left+area.Width*.5,area.Top+area.Height*.5);pet.ApplySupportPolicy();}
        else pet.Motion2.ChangePose(target,pet.Now);
    }
    static IEnumerator VerifyCharacterSwitch(FullPet pet,string dir,List<string> failures){
        var cases=new[]{
            (stage:"seated",from:W,to:W,elapsed:0f),
            (stage:"enter bridge",from:1,to:W,elapsed:WSeatPlayback.BridgeTime*.5f),
            (stage:"lower",from:1,to:W,elapsed:WSeatPlayback.BridgeTime+WSeatPlayback.LowerTime*.5f),
            (stage:"rise",from:W,to:1,elapsed:WSeatPlayback.LowerTime*.5f),
            (stage:"exit bridge",from:W,to:1,elapsed:WSeatPlayback.LowerTime+WSeatPlayback.BridgeTime*.5f)};
        using(var log=new StreamWriter(Path.Combine(dir,"character-switch.csv"))){
            log.WriteLine("startingRole,phase,requested,weightBefore,weightAfter,amountBefore,amountAfter,sampleTimeDelta,settled");
            foreach(bool keqing in new[]{false,true})foreach(var c in cases){
                if(pet.Actor!=(keqing?"keqing":"mint")){pet.SelectCharacter(keqing?"keqing":"mint");yield return null;}
                double at=pet.Now;
                pet.Motion2.SampleForTest(Idles[c.from],.37f,c.from);
                if(c.from!=c.to)pet.Motion2.ChangePose(c.to,at-c.elapsed);
                pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,0,Vector2.zero);
                float weight=pet.Motion2.WSeatWeight,amount=pet.Motion2.WSeatAmount,sample=pet.Motion2.SampleTime;
                int waypoint=pet.Motion2.Pose;bool busy=pet.Motion2.Busy;
                bool inPhase=c.stage=="seated"?amount>.999f: c.stage.EndsWith("bridge")?weight>.15f&&weight<.85f:amount>.15f&&amount<.85f;
                pet.SelectCharacter(keqing?"mint":"keqing");
                // Normalize load time so both characters are compared at exactly the same motion instant.
                pet.Motion2.Evaluate(at,0,Vector2.zero);pet.UpdateCamera();pet.ApplySeatGaze();
                float newWeight=pet.Motion2.WSeatWeight,newAmount=pet.Motion2.WSeatAmount,delta=Mathf.Abs(pet.Motion2.SampleTime-sample);
                bool continued=pet.IsKeqing!=keqing&&inPhase&&pet.Motion2.DesiredPose==c.to&&pet.Motion2.Pose==waypoint&&pet.Motion2.Busy==busy&&
                    Mathf.Abs(newWeight-weight)<.001f&&Mathf.Abs(newAmount-amount)<.001f&&delta<.003f;
                for(int frame=1;frame<=360&&pet.Motion2.Busy;frame++){
                    double tick=at+frame/60d;pet.Motion2.Tick(tick,false);pet.Motion2.Evaluate(tick,1f/60,Vector2.zero);
                }
                bool settled=!pet.Motion2.Busy&&pet.Motion2.Pose==c.to&&pet.Motion2.DesiredPose==c.to&&pet.Motion2.ClipName==Idles[c.to];
                string role=keqing?"Keqing":"Mint";
                log.WriteLine(string.Join(",",new[]{role,c.stage,c.to.ToString(),F(weight),F(newWeight),F(amount),F(newAmount),F(delta),settled.ToString()}));
                if(!continued||!settled)failures.Add(role+" switch at "+c.stage+" continuity="+continued+" destination="+settled+" sample delta="+F(delta));
                yield return null;
            }
        }
    }
    internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
        yield return new WaitForSecondsRealtime(.6f);
        pet.VerificationOwnsMotion=true;pet.SetActions(false,30);pet.SetRelocation(false,5);pet.SetMouseTracking(false);
        var dir=Path.GetFullPath(Arg("--cross-output",Path.Combine(folder,"WSeat")));
        string metadata=Path.GetFullPath(Arg("--cross-metadata",dir)), mode=Arg("--wseat-paths","all");
        bool film=Array.IndexOf(Environment.GetCommandLineArgs(),"--wseat-film")>=0;
        Directory.CreateDirectory(dir);
        var failures=new List<string>();
        foreach(bool keqing in new[]{false,true}){
          pet.SelectCharacter(keqing?"keqing":"mint");
          string role=keqing?"Keqing":"Mint";var joints=pet.model.GetComponentsInChildren<Transform>(true).GroupBy(x=>x.name).ToDictionary(g=>g.Key,g=>g.First());
          var marks=Marks.Select(n=>joints[n]).ToArray();var previous=new Vector3[marks.Length];var rig=pet.skin;
          var ears=keqing?Array.Empty<Transform>():new[]{joints["Bn_l_ear_001"],joints["Bn_r_ear_001"]};
          var mesh=rig.sharedMesh;int shapes=mesh.blendShapeCount;var labels=Enumerable.Range(0,shapes).Select(mesh.GetBlendShapeName).ToArray();
          var paths=new List<(int,int,bool)>();
          for(int src=0;src<W;src++)if(mode=="all"||mode=="bridge"&&src==1||mode=="others"&&src!=1){paths.Add((src,W,false));paths.Add((W,src,false));}
          if(mode=="entry"){paths.Add((0,W,false));paths.Add((2,W,false));}
          var chairPhases=new List<float>{.85f,1.25f,2.4f,4.8f,7.2f};int phaseIndex=0;
          if(mode=="phases")foreach(float phase in chairPhases)paths.Add((1,W,false));
          if(mode=="all"||mode=="others"){paths.Add((1,W,true));paths.Add((W,1,true));}
          using(var surf=new CrossSeatSurfaceVerification(rig,role,metadata,dir,true))
          using(var geom=new StreamWriter(Path.Combine(dir,role+"-frames.csv")))
          using(var timeline=new StreamWriter(Path.Combine(dir,role+"-motion.csv")))
          using(var face=new StreamWriter(Path.Combine(dir,role+"-face.csv")))
          using(var routes=new StreamWriter(Path.Combine(dir,role+"-routes.csv"))){
           geom.WriteLine("sample,route,frame,time,stage,clip,weight,amount,blend,leftKneeX,leftKneeY,leftKneeZ,rightKneeX,rightKneeY,rightKneeZ");
           timeline.WriteLine("route,frame,t,clip,weight,seatAmount,blend,maxStepM,joint,cameraStepDeg");
           face.WriteLine("route,holdFrame,holdTime,earLeftDeg,earRightDeg,eyeErrorDeg,"+string.Join(",",labels));
           routes.WriteLine("route,requested,frames,maxJointStepM,jointAtMax,peakFrame,maxCameraStepDeg,settled,clipPath");
           foreach(var path in paths){
            int from=path.Item1,to=path.Item2,requested=to;bool interrupt=path.Item3;
            float chairPhase=mode=="phases"?chairPhases[phaseIndex++]:.37f;
            string id=from+"-"+to+(interrupt?"-interrupt":mode=="phases"?"-phase-"+chairPhase.ToString("F2",Culture):"");
            bool core=mode!="phases"&&!interrupt&&(from==1||to==1);
            bool longHold=core&&to==W;int held=0,frame=0,peakFrame=0;float peakJoint=0,peakCam=0,maxEye=0;string peakName="";
            var initialEars=ears.Select(e=>e.localRotation).ToArray();var maxEar=new float[ears.Length];
            var low=Enumerable.Repeat(float.PositiveInfinity,shapes).ToArray();var high=Enumerable.Repeat(float.NegativeInfinity,shapes).ToArray();
            var clips=new List<string>();
            pet.Motion2.SampleForTest(Idles[from],mode=="phases"?0:chairPhase,from);
            if(mode=="phases"){
             for(int tick=1;tick<=Mathf.RoundToInt(chairPhase*60);tick++){
              pet.Motion2.Evaluate(tick/60d,1f/60,Vector2.zero);pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,640,640),new Vector2(320,320),false,1f/60);
             }
            }
            pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,640,640),new Vector2(320,320),false,1f/60);
            if(core&&film){yield return null;yield return new WaitForEndOfFrame();Shot(pet,Path.Combine(dir,role+"-source-"+id+".png"));}
            for(int j=0;j<marks.Length;j++)previous[j]=marks[j].position;
            var cam=pet.modelCamera.transform.rotation;bool done=false;
            Select(pet,desktop,to);double start=pet.Now;
            int framesHeld=longHold?900:2;
            for(;frame<2400;frame++){
              double at=start+frame/60d;
              if(interrupt&&frame==65){requested=from;pet.Motion2.ChangePose(from,at);}
              pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);
              pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,640,640),new Vector2(-3000,2300),false,1f/60);
              float weight=pet.Motion2.WSeatWeight,amount=pet.Motion2.WSeatAmount;string clip=pet.Motion2.ClipName;
              if(clips.Count==0||clips[clips.Count-1]!=clip)clips.Add(clip);
              float max=0;int hit=0;
              for(int j=0;j<marks.Length;j++){float step=Vector3.Distance(marks[j].position,previous[j]);if(float.IsNaN(step)||float.IsInfinity(step))throw new InvalidDataException(role+" "+id+" nonfinite "+Marks[j]);if(step>max){max=step;hit=j;}previous[j]=marks[j].position;}
              if(max>peakJoint){peakJoint=max;peakName=Marks[hit];peakFrame=frame;}
              var nowCam=pet.modelCamera.transform.rotation;float cs=Quaternion.Angle(cam,nowCam);peakCam=Mathf.Max(peakCam,cs);cam=nowCam;
              timeline.WriteLine(string.Join(",",new[]{id,frame.ToString(),F(frame/60f),clip,F(weight),F(amount),F(pet.Motion2.BlendAmount),F(max),Marks[hit],F(cs)}));
              done=!pet.Busy&&pet.Motion2.Pose==requested&&pet.Motion2.DesiredPose==requested&&(!interrupt||frame>=65);
              held=done?held+1:0;
              string stage=weight<.0001f?"old":done&&requested==W?"hold":weight<.9999f?"bridge":"fold";
              bool changingChair=weight>0&&weight<1;
              bool record=held==1||held==framesHeld||(core?(held<=1?frame%2==0:held<=182&&held%4==0):changingChair||mode=="entry"||mode=="phases"&&frame<=24?frame%2==0:frame%20==0);
              if(record){var l=joints["左ひざ"].position;var r=joints["右ひざ"].position;
                geom.WriteLine(string.Join(",",new[]{surf.Frames.ToString(),id,frame.ToString(),F(frame/60f),stage,clip,F(weight),F(amount),F(pet.Motion2.BlendAmount),F(l.x),F(l.y),F(l.z),F(r.x),F(r.y),F(r.z)}));surf.Record();}
              bool takeFace=false;
              if(longHold&&done){
                if(held==1)for(int j=0;j<ears.Length;j++)initialEars[j]=ears[j].localRotation;
                var angles=ears.Select((e,i)=>Quaternion.Angle(e.localRotation,initialEars[i])).ToArray();
                for(int j=0;j<ears.Length;j++)maxEar[j]=Mathf.Max(maxEar[j],angles[j]);
                var eyes=pet.Gaze;var lens=pet.modelCamera.transform.position;
                float eye=Mathf.Max(Vector3.Angle(eyes.LeftDirection,lens-joints["左目"].position),Vector3.Angle(eyes.RightDirection,lens-joints["右目"].position));maxEye=Mathf.Max(maxEye,eye);
                var values=new string[shapes];for(int j=0;j<shapes;j++){float v=rig.GetBlendShapeWeight(j);low[j]=Mathf.Min(low[j],v);high[j]=Mathf.Max(high[j],v);values[j]=F(v);}
                face.WriteLine(id+","+held+","+F((held-1)/60f)+","+F(ears.Length>0?angles[0]:0)+","+F(ears.Length>0?angles[1]:0)+","+F(eye)+","+string.Join(",",values));
                var gesture=Mathf.Repeat((float)(at%1200)+(keqing?.4f:0f),5.8f);
                takeFace=held==1||held%30==0||held%6==0&&rig.GetBlendShapeWeight(Array.IndexOf(labels,"まばたき"))>85||Mathf.Abs(gesture-2.81f)<.009f;
              }
              bool takeFrame=core&&film&&frame%2==0&&(held==0||held<=360);
              if(takeFace||takeFrame){
                // LateUpdate resizes the actual window target and submits GPU skinning once per engine frame.
                yield return null;yield return new WaitForEndOfFrame();
                if(takeFace)Shot(pet,Path.Combine(dir,role+"-face-"+held.ToString("D4")+".png"));
                if(takeFrame){var dest=Path.Combine(dir,"film-"+role+"-"+id);Directory.CreateDirectory(dest);Shot(pet,Path.Combine(dest,(frame/2).ToString("D4")+".png"));}
              }
              if(held==framesHeld)break;
              if(frame%32==31)yield return null;
            }
            routes.WriteLine(string.Join(",",new[]{id,requested.ToString(),frame.ToString(),F(peakJoint),peakName,peakFrame.ToString(),F(peakCam),done.ToString(),string.Join(">",clips)}));routes.Flush();geom.Flush();timeline.Flush();face.Flush();
            if(!done||pet.Motion2.ClipName!=Idles[requested]||peakJoint>.12f||peakCam>12)failures.Add(role+" "+id+" completion/continuity "+done+"/"+F(peakJoint)+"/"+F(peakCam));
            if(longHold){int blink=Array.IndexOf(labels,"まばたき");bool expressive=Enumerable.Range(0,shapes).Any(i=>i!=blink&&high[i]-low[i]>2);if(blink<0||high[blink]-low[blink]<35||!expressive||maxEar.Any(e=>e<1)||maxEye>3)failures.Add(role+" expressive hold, blink="+(blink<0?"missing":F(high[blink]))+", expression="+expressive+", ears="+string.Join("/",maxEar.Select(F))+", gaze="+F(maxEye));}
            yield return null;
           }
          }
        }
        if(mode=="all"||mode=="bridge")yield return VerifyCharacterSwitch(pet,dir,failures);
        File.WriteAllText(Path.Combine(dir,"complete.txt"),"Unity "+Application.unityVersion+" / "+Application.version+" / "+SystemInfo.graphicsDeviceName+"\n"+(failures.Count==0?"PASS":string.Join("\n",failures)));
        check(failures.Count==0,"Duck seat live player routes, expressions and ears: "+string.Join(" | ",failures));
    }
 }
}
