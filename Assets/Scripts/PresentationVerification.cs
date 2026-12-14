using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
namespace MintUnityFull {
 internal static class PresentationVerification {
  static bool Same(Native.Rect a,Native.Rect b){return a.Left==b.Left&&a.Top==b.Top&&a.Width==b.Width&&a.Height==b.Height;}
  static Vector2 Head(FullPet pet,DesktopShell desktop){var point=pet.modelCamera.WorldToViewportPoint(pet.GrabRegions.HeadCenter);var rect=desktop.PetBounds;return new Vector2(rect.Left+point.x*rect.Width,rect.Top+(1-point.y)*rect.Height);}
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);pet.SetActions(false,30);pet.SetRelocation(false,5);pet.SetMouseTracking(false);pet.VerificationOwnsMotion=true;
   desktop.CloseMenu();desktop.Resize(256);var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);var area=monitor.Work;
   desktop.MoveSeat(area.Left+area.Width*.5,area.Top+area.Height*.55);yield return new WaitForSecondsRealtime(.7f);
   var color=new Color32(240,243,248,255);var trace=new StringBuilder("fps,grab,pose,frame,blend,span,windowX,windowY,windowW,windowH,headX,headY,visiblePixels,centroidX,centroidY\n");
   using(var fixture=new TransparencyProof(area,color)){
    fixture.Raise(desktop.Handle);
    foreach(int fps in new[]{30,60})foreach(var grab in new[]{GrabKind.Head,GrabKind.Body})foreach(int pose in new[]{0,1,2,3,4,5,MotionLibraryV2.FrontCrossSeatPose,MotionLibraryV2.SideCrossSeatPose}){
     pet.SetFps(fps);float dt=1f/fps;double start=100+pose*10+(int)grab*100+fps*100;
     string idle=pose==MotionLibraryV2.SideCrossSeatPose?MotionLibraryV2.SideCrossSeatClip:pose==MotionLibraryV2.FrontCrossSeatPose?MotionLibraryV2.FrontCrossSeatClip:pose==5?"M_27":pose==4?"M_08":pose==3?"M_00":pose==2?"B5":pose==1?"B1":"A3";
     pet.Motion2.SampleForTest(idle,1,pose);pet.Motion2.Tick(start,true,grab);
     for(int frame=0;frame<=fps/2;frame++){pet.Motion2.Evaluate(start+frame*dt,dt,Vector2.zero);yield return null;}
     yield return new WaitForEndOfFrame();var bounds=desktop.WindowBounds;Vector2 previous=Head(pet,desktop);double release=start+.6;
     pet.Motion2.Tick(release,false,grab);bool stable=true,contained=true,continuous=true,present=true;float largestStep=0,largestImageStep=0;int previousCount=0;Vector2 previousCenter=Vector2.zero;
     int releaseFrames=MotionLibraryV2.IsCrossSeat(pose)?fps*(pose==MotionLibraryV2.SideCrossSeatPose?8:4):fps;
     for(int frame=0;frame<=releaseFrames;frame++){
      double time=release+frame*dt;pet.Motion2.Tick(time,false,grab);pet.Motion2.Evaluate(time,frame==0?0:dt,Vector2.zero);yield return new WaitForEndOfFrame();
      var b=desktop.WindowBounds;var p=desktop.PetBounds;var head=Head(pet,desktop);float step=Vector2.Distance(head,previous);previous=head;
      if(frame>0)largestStep=Mathf.Max(largestStep,step);
      stable&=Same(bounds,b);contained&=p.Left>=b.Left&&p.Right<=b.Right&&p.Top>=b.Top&&p.Bottom<=b.Bottom;
      continuous&=step<(float)(desktop.Size*desktop.Dpi)*.15f;
      int count=0;Vector2 center=Vector2.zero;
      if(pose==0){
       // Capture only the owned backdrop; all normal privacy/occlusion guards
       // remain enforced by TransparencyProof.Capture.
       var pixels=fixture.Capture(frame==fps?Path.Combine(folder,"release-"+fps+"-"+grab+".png"):null);double sumX=0,sumY=0;
       for(int y=Math.Max(0,b.Top-area.Top);y<Math.Min(area.Height,b.Bottom-area.Top);y+=3)for(int x=Math.Max(0,b.Left-area.Left);x<Math.Min(area.Width,b.Right-area.Left);x+=3){var c=pixels[y*area.Width+x];if(Math.Max(Math.Abs(c.r-color.r),Math.Max(Math.Abs(c.g-color.g),Math.Abs(c.b-color.b)))>25){count++;sumX+=x;sumY+=y;}}
       if(count>0)center=new Vector2((float)(sumX/count),(float)(sumY/count));
       present&=count>100&&(previousCount==0||count>previousCount*.55f);
       if(previousCount>0)largestImageStep=Mathf.Max(largestImageStep,Vector2.Distance(center,previousCenter));previousCount=count;previousCenter=center;
      }
      trace.AppendLine(fps+","+grab+","+pose+","+frame+","+pet.Motion2.BlendAmount+","+pet.RenderSpan+","+b.Left+","+b.Top+","+b.Width+","+b.Height+","+head.x+","+head.y+","+count+","+center.x+","+center.y);
     }
     string label=fps+" FPS / "+grab+" / pose "+pose;
     check(stable,"Native surface never moves or resizes at release: "+label);
     check(contained,"Both extended grab and resting camera crops fit the transparent envelope: "+label);
     check(continuous,"Projected head has no release/end-of-blend pop: "+label+" maximum="+largestStep.ToString("F2"));
     if(pose==0){check(present,"No blank composited frame during drag release: "+label);check(largestImageStep<desktop.Size*desktop.Dpi*.12,"Composited silhouette stays aligned through the last transition frame: "+label+" maximum="+largestImageStep.ToString("F2"));}
     check(!pet.Motion2.Busy&&pet.Motion2.Pose==pose,"Release reaches intended resting pose: "+label);
    }
   }
   File.WriteAllText(Path.Combine(folder,"release-presentation.csv"),trace.ToString());
   pet.VerificationOwnsMotion=false;pet.Motion2.SampleForTest("A3",1,0);pet.SetFps(60);
  }
 }
}
