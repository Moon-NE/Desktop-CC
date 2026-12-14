using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MintUnityFull {
 internal static class CrossSeatVerification {
    static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
    static readonly string[] Idles={"A3","B1","B5","M_00","M_08","M_27",MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip};
    static readonly string[] Markers={"腰","頭","左腕","右腕","左ひじ","右ひじ","左手首","右手首","左ひざ","右ひざ","左足首","右足首"};
    const int Front=MotionLibraryV2.FrontCrossSeatPose, Side=MotionLibraryV2.SideCrossSeatPose;
    static bool IsCross(int pose)=>pose==MotionLibraryV2.FrontCrossSeatPose||pose==MotionLibraryV2.SideCrossSeatPose;
    static string Arg(string key,string other) {var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,key);return i>=0&&i+1<args.Length?args[i+1]:other;}
    static void Shot(FullPet pet,string filename) {
        pet.modelCamera.Render();
        var old=RenderTexture.active;RenderTexture.active=pet.Picture;
        var pic=new Texture2D(pet.Picture.width,pet.Picture.height,TextureFormat.RGBA32,false);
        try {pic.ReadPixels(new Rect(0,0,pic.width,pic.height),0,0);pic.Apply();File.WriteAllBytes(filename,pic.EncodeToPNG());}
        finally {RenderTexture.active=old;UnityEngine.Object.Destroy(pic);}
    }
    static void Place(FullPet pet,DesktopShell desktop,int target) {
        desktop.Dock(false);pet.RefreshSupportAfterRelocation();
        if(target==0) {
            var rect=desktop.PetBounds;var area=Native.MonitorAt(rect.Left,rect.Top).Work;
            desktop.MoveSeat(area.Left+area.Width*.5,area.Top+area.Height*.5);pet.ApplySupportPolicy();
        } else pet.Motion2.ChangePose(target,pet.Now);
    }
    internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string normalFolder,Action<bool,string> check) {
        yield return new WaitForSecondsRealtime(.8f);
        pet.VerificationOwnsMotion=true;pet.SetActions(false,30);pet.SetRelocation(false,5);pet.SetMouseTracking(false);
        var output=Path.GetFullPath(Arg("--cross-output",Path.Combine(normalFolder,"CrossSeat")));
        var meta=Path.GetFullPath(Arg("--cross-metadata",output));
        int stride=Mathf.Clamp(int.Parse(Arg("--cross-stride","4"),Invariant),1,60);
        var filter=Arg("--cross-routes","all");
        var film=Arg("--cross-film","");
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"torso.txt"),"14 groups");
        var failures=new List<string>();
        foreach(bool keqing in new[]{false,true}) {
            pet.SelectCharacter(keqing?"keqing":"mint");
            string role=keqing?"Keqing":"Mint";
            var bones=pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var marks=Markers.Select(k=>bones[k]).ToArray();
            var eyes=new[]{bones["左目"],bones["右目"]};
            var paths=new List<(int from,int to,bool interrupted)>();
            for(int old=0;old<MotionLibraryV2.FrontCrossSeatPose;old++)foreach(int next in new[]{MotionLibraryV2.FrontCrossSeatPose,MotionLibraryV2.SideCrossSeatPose}) {
                paths.Add((old,next,false));paths.Add((next,old,false));
            }
            paths.Add((Front,Side,false));paths.Add((Side,Front,false));paths.Add((1,Side,true));paths.Add((Side,1,true));
            var previous=new Vector3[marks.Length];
            using(var surface=new CrossSeatSurfaceVerification(pet.skin,role,meta,output))
            using(var frames=new StreamWriter(Path.Combine(output,role+"-frames.csv")))
            using(var summary=new StreamWriter(Path.Combine(output,role+"-routes.csv"))) {
              frames.WriteLine("sample,route,frame,time,phase,logicalClip,blend,crossWeight,crossSide");
              summary.WriteLine("route,target,frames,meshFrames,peakJointStepM,peakJoint,peakStepFrame,peakCameraDeg,endEyeErrorDeg,endElbowLeft,endElbowRight,finalClip,completed,clipPath,endCameraPitch,endCameraYaw");
              int run=0;
              foreach(var route in paths) {
                int from=route.from,to=route.to;
                string id=from+"-"+to+(route.interrupted?"-interrupt":"");
                if(filter!="all"&&Array.IndexOf(filter.Split(','),id)<0)continue;
                int requested=to;
                float dt=1f/60;
                int count=surface.Frames;
                float peakStep=0,peakCam=0,eyeError=0,left=0,right=0;
                int peakFrame=0;
                string peakBone="";
                var clips=new List<string>();
                pet.Motion2.SampleForTest(Idles[from],.37f,from);pet.UpdateCamera();
                pet.ApplyMouseGaze(new Rect(0,0,720,720),new Vector2(360,360),false,dt);
                for(int j=0;j<marks.Length;j++)previous[j]=marks[j].position;
                var previousCamera=pet.modelCamera.transform.rotation;
                frames.WriteLine(surface.Frames+","+id+",-1,-0.0167,source,"+pet.Motion2.ClipName+",1,"+pet.Motion2.CrossSeatWeight.ToString(Invariant)+","+pet.Motion2.CrossSeatSide.ToString(Invariant));
                surface.Record();
                Place(pet,desktop,to);double start=pet.Now;
                bool done=false;int hold=0,frame=0;
                // One complete four-second breathing cycle for each of the two held poses.
                int holdFrames=!route.interrupted&&((from==Front&&to==Side)||(from==Side&&to==Front))?240:2;
                for(;frame<=1200;frame++) {
                    double time=start+frame/60.0;
                    if(route.interrupted&&frame==36){requested=from;pet.Motion2.ChangePose(requested,time);}
                    pet.Motion2.Tick(time,false);pet.Motion2.Evaluate(time,dt,Vector2.zero);
                    pet.UpdateCamera();
                    pet.ApplyMouseGaze(new Rect(0,0,720,720),new Vector2(-2500,1800),false,dt);
                    if(clips.Count==0||clips[clips.Count-1]!=pet.Motion2.ClipName)clips.Add(pet.Motion2.ClipName);
                    for(int i=0;i<marks.Length;i++) {
                        float d=Vector3.Distance(previous[i],marks[i].position);
                        if(float.IsNaN(d)||float.IsInfinity(d))throw new InvalidDataException(role+" "+id+" nonfinite "+Markers[i]);
                        if(d>peakStep){peakStep=d;peakBone=Markers[i];peakFrame=frame;}
                        previous[i]=marks[i].position;
                    }
                    var rotation=pet.modelCamera.transform.rotation;
                    var delta=Quaternion.Inverse(previousCamera)*rotation;
                    float step=2*Mathf.Atan2(new Vector3(delta.x,delta.y,delta.z).magnitude,Mathf.Abs(delta.w))*Mathf.Rad2Deg;
                    peakCam=Mathf.Max(peakCam,step);previousCamera=rotation;
                    done=!pet.Busy&&pet.Motion2.Pose==requested&&pet.Motion2.DesiredPose==requested&&(!route.interrupted||frame>=36);
                    if(done)hold++;else hold=0;
                    string phase=done?"settled":"transition";
                    if(frame%stride==0||hold==1||hold==holdFrames) {
                        frames.WriteLine(string.Format(Invariant,"{0},{1},{2},{3:F3},{4},{5},{6:F4},{7:F4},{8:F4}",surface.Frames,id,frame,frame*dt,phase,pet.Motion2.ClipName,pet.Motion2.BlendAmount,pet.Motion2.CrossSeatWeight,pet.Motion2.CrossSeatSide));
                        surface.Record();
                    }
                    if(done&&IsCross(requested)) {
                        var lens=pet.modelCamera.transform.position;
                        eyeError=Mathf.Max(eyeError,Vector3.Angle(pet.Gaze.LeftDirection,lens-eyes[0].position),Vector3.Angle(pet.Gaze.RightDirection,lens-eyes[1].position));
                        left=Vector3.Angle(marks[2].position-marks[4].position,marks[6].position-marks[4].position);
                        right=Vector3.Angle(marks[3].position-marks[5].position,marks[7].position-marks[5].position);
                    }
                    if(!route.interrupted&&((from==1&&to==Front)||(from==Front&&to==Side))) {
                        if(frame==40||hold==1)Shot(pet,Path.Combine(output,role+"-"+id+"-"+phase+".png"));
                    }
                    if(id==film&&frame%2==0){
                        var directory=Path.Combine(output,"film-"+role+"-"+id);Directory.CreateDirectory(directory);
                        Shot(pet,Path.Combine(directory,(frame/2).ToString("D4")+".png"));
                    }
                    if(hold>=holdFrames)break;
                    if(frame%32==31)yield return null;
                }
                summary.WriteLine(string.Format(Invariant,"{0},{1},{2},{3},{4:F5},{5},{6},{7:F3},{8:F3},{9:F2},{10:F2},{11},{12},{13},{14:F2},{15:F2}",id,requested,frame+1,surface.Frames-count,peakStep,peakBone,peakFrame,peakCam,eyeError,left,right,pet.Motion2.ClipName,done,string.Join(">",clips),pet.Motion2.CameraPitch,pet.Motion2.CameraYaw));
                frames.Flush();summary.Flush();
                if(!done||pet.Motion2.ClipName!=Idles[requested])failures.Add(role+" "+id+" did not settle in "+Idles[requested]);
                if(peakStep>.12f||peakCam>12)failures.Add(role+" "+id+" discontinuity at "+peakBone+" frame "+peakFrame+": "+peakStep+" m / camera "+peakCam+" deg");
                if(IsCross(requested)&&(eyeError>7||left>169||right>169))failures.Add(role+" "+id+" held gaze/elbows: "+eyeError+" / "+left+" / "+right);
                if(IsCross(requested)&&!route.interrupted){
                    var path=Path.Combine(output,"restore-"+role+"-"+requested+".xml");pet.settings.Save(path);
                    var restored=Settings.Load(path);
                    if(IsCross(restored.SupportedPosture)||IsCross(restored.Posture))failures.Add(role+" "+id+" saved an automatic-only seat");
                }
                run++;yield return null;
              }
              check(run>0,role+" completed "+run+" tested routes, "+surface.Frames+" actual post-shader surface samples");
            }
        }
        File.WriteAllText(Path.Combine(output,"complete.txt"),"Unity "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceName+"\n"+string.Join("\n",failures));
        check(failures.Count==0,"Both characters reach all destinations with continuous motion and centered seated gaze. "+string.Join(" | ",failures));
    }
 }
}
