using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
namespace MintUnityFull {
 internal static class AppearanceTouchVerification {
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);
   check(FullPet.StartupMasked,"Cold-start Unity surface masked before scene initialization");
   foreach(int fps in new[]{30,60})foreach(float scale in new[]{112f,256f,640f,960f}){
    var g=new StrokeGesture();
    for(int i=0;i<fps*2;i++)g.Sample(Vector2.one*scale,scale,true,i/(double)fps);
    check(g.Count==0,"Stationary hover never strokes at "+fps+" FPS / "+scale);
    g=new StrokeGesture();for(int i=0;i<fps;i++)g.Sample(new Vector2(i/(float)fps*scale,0),scale,true,i/(double)fps);
    check(g.Count==0,"One-way cursor crossing is ignored at "+fps+" FPS / "+scale);
    g=new StrokeGesture();for(int i=0;i<fps*2;i++)g.Sample(new Vector2(Mathf.Sin(i/(float)fps*12)*scale*.09f,0),scale,true,i/(double)fps);
    check(g.Count==1,"Back-and-forth stroke triggers once with cooldown at "+fps+" FPS / "+scale);
    for(int i=0;i<fps*2;i++)g.Sample(new Vector2(Mathf.Sin(i/(float)fps*12)*scale*.09f,0),scale,false,2+i/(double)fps);
    check(g.Count==1,"Blocked input clears gesture without firing at "+fps+" FPS / "+scale);
    g=new StrokeGesture();for(int i=0;i<fps;i++)g.Sample(new Vector2((i%2)*scale*2,0),scale,true,i/(double)fps);
    check(g.Count==0,"Cursor teleport is not a stroke at "+fps+" FPS / "+scale);
    g=new StrokeGesture();for(int i=0;i<8;i++)g.Sample(new Vector2((i%2)*scale*.1f,0),scale,true,i*.3);
    check(g.Count==0,"Stalled or interrupted samples do not accumulate strokes at "+fps+" FPS / "+scale);
   }
   pet.SetActions(false,30);pet.SetRelocation(false,5);pet.SetQuiet(false);
   string[] idle={"A3","B1","B5","M_00","M_08","M_27"};
   double now=100;
   for(int pose=0;pose<idle.Length;pose++){
    pet.Motion2.Enter(pose,now);pet.Motion2.SampleForTest(idle[pose],1,pose);
    check(pet.Motion2.Stroke(now),"Touch is available in pose "+pose);
    check(pet.Motion2.ClipName==(pose==0?"D1":pose==1?"D2":idle[pose]),"Correct reference stroke / unchanged supported rest pose "+pose);
    check(pet.Motion2.Pose==pose&&pet.Motion2.DesiredPose==pose,"Touch keeps support posture "+pose);
    if(pose<2)check(!pet.Motion2.Stroke(now+.1),"Touch cannot restart a playing reaction "+pose);
    for(int frame=0;frame<600;frame++){double t=now+frame/60.0;pet.Motion2.Tick(t,false);pet.Motion2.Evaluate(t,1f/60,Vector2.zero);}
    check(!pet.Motion2.Busy&&pet.Motion2.Pose==pose,"Touch settles back to the same pose "+pose);
    now+=11;
   }
   pet.Motion2.Enter(0,now);check(!pet.Motion2.Stroke(now+.1),"Arrival is not interrupted by mouse stroking");
   pet.Motion2.SampleForTest("A3",1,0);pet.Motion2.Tick(now,true);check(!pet.Motion2.Stroke(now+.2),"Pickup is not interrupted by mouse stroking");
   pet.Motion2.Tick(now+.3,false);pet.Motion2.Exit(now+.4);check(!pet.Motion2.Stroke(now+.5),"Exit is not interrupted by mouse stroking");
   pet.Motion2.Enter(0,pet.Now);pet.Motion2.SampleForTest("A3",1,0);
   pet.manualMotion="A3";pet.manualAsset=-1;pet.manualFrame=60;desktop.CloseMenu();desktop.Resize(256);
   var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);
   var area=new Native.Rect{Left=monitor.Work.Left+60,Top=monitor.Work.Top+60,Right=Math.Min(monitor.Work.Right-60,monitor.Work.Left+1084),Bottom=Math.Min(monitor.Work.Bottom-60,monitor.Work.Top+920)};
   var record=new StringBuilder("fps,background,frame,pending,opacity,changedPixels\n");
   int frames=0;
   foreach(int fps in new[]{30,60})foreach(var color in new[]{new Color32(245,247,251,255),new Color32(65,83,105,255)}){
    pet.SetFps(fps);
    using(var fixture=new TransparencyProof(area,color)){
     fixture.Raise(desktop.Handle);desktop.MoveSeat(area.Left+area.Width*.5,area.Top+area.Height*.68);yield return new WaitForSecondsRealtime(.4f);
     pet.SetCharacterHidden(true);yield return null;
     pet.Motion2.Enter(0,pet.Now);pet.manualMotion="F2";pet.manualFrame=0;pet.Motion2.SampleForTest("F2",0,0);pet.UpdateCamera();pet.SetCharacterHidden(false);
     check(desktop.RevealPending&&desktop.RevealOpacity==0,"Reappearance stays transparent until fresh composite frames at "+fps+" FPS / "+color.r);
     check(!pet.Hit(.5,.5),"Previous silhouette cannot receive input during reveal preparation");
     double start=pet.Now;bool revealed=false;int changed=0;
     for(int frame=0;frame<28;frame++){
      pet.manualFrame=(float)(pet.Now-start)*60;yield return null;
      var pixels=fixture.Capture(frame==0||frame==27?Path.Combine(folder,"arrival-"+fps+"-"+color.r+"-"+frame+".png"):null);
      // The native window reserves extra space for popups even with menus closed.
      // Validate all backdrop pixels outside the rendered crop, including those margins.
      var bounds=desktop.WindowBounds;
      var crop=desktop.PetBounds;
      int samples=0;changed=0;
      for(int y=0;y<area.Height;y+=7)for(int x=0;x<area.Width;x+=7){
       int sx=x+area.Left,sy=y+area.Top;var p=pixels[y*area.Width+x];int delta=Math.Max(Math.Abs(p.r-color.r),Math.Max(Math.Abs(p.g-color.g),Math.Abs(p.b-color.b)));
       if(delta>12)changed++;
       bool outside=sx<crop.Left-3||sx>crop.Right+3||sy<crop.Top-3||sy>crop.Bottom+3;
       bool corner=(sx<bounds.Left+12||sx>bounds.Right-12)&&(sy<bounds.Top+12||sy>bounds.Bottom-12);
       if((outside||corner)&&delta>5)throw new Exception("Arrival exposed an opaque/stale canvas at "+fps+" FPS frame "+frame+" pixel "+sx+","+sy);
       if(outside||corner)samples++;
      }
      check(samples>200,"Arrival frame remains transparent outside its silhouette: "+fps+"/"+color.r+"/"+frame);
      if(!desktop.RevealPending){revealed=true;check(Screen.width==bounds.Width&&Screen.height==bounds.Height,"Reveal uses current native surface dimensions "+fps+"/"+color.r+"/"+frame);}
      record.AppendLine(fps+","+color.r+","+frame+","+desktop.RevealPending+","+desktop.RevealOpacity.ToString("F3")+","+changed);frames++;
     }
     check(revealed&&changed>20,"Fresh arrival becomes visible on the owned backdrop at "+fps+" FPS / "+color.r);
    }
   }
   File.WriteAllText(Path.Combine(folder,"arrival-frames.csv"),record.ToString());check(frames==112,"112 composited arrival frames inspected at 30 and 60 FPS on light/dark backdrops");
   pet.SetFps(60);pet.Motion2.Enter(0,pet.Now);pet.Motion2.SampleForTest("A3",1,0);pet.manualMotion="A3";pet.manualFrame=60;
   yield return null;
   pet.Touch.Respond(new Vector2(desktop.PetBounds.Left+desktop.PetBounds.Width*.5f,desktop.PetBounds.Top+desktop.PetBounds.Height*.25f),pet.Now);
   pet.manualMotion="D1";pet.manualFrame=30;yield return new WaitForSecondsRealtime(.35f);yield return new WaitForEndOfFrame();
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"touch-hearts.png"));yield return null;
   pet.Touch.Reset();pet.Motion2.Enter(0,pet.Now);pet.Motion2.SampleForTest("A3",1,0);pet.manualMotion=null;pet.manualAsset=-1;
  }
 }
}
