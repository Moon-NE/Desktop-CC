using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
namespace MintUnityFull {
 internal static class WindowSeatVerification {
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);pet.SetActions(false,30);pet.SetRelocation(false,5);pet.SetMouseTracking(false);desktop.CloseMenu();pet.VerificationOwnsMotion=true;pet.manualAsset=-1;pet.manualMotion=null;
   var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);var work=monitor.Work;int rescued=0;
   var trace=new StringBuilder("borderless,size,grab,footY,edgeY,landingOffset,legacyMiss\n");
   foreach(bool borderless in new[]{false,true})foreach(int size in new[]{112,256,448})foreach(var grab in new[]{GrabKind.Head,GrabKind.Body})foreach(int dropMode in new[]{0,1,2}){
    desktop.Resize(size);desktop.MoveSeat(work.Left+work.Width*.5,work.Top+work.Height*.65);yield return new WaitForSecondsRealtime(.7f);
    var rect=new Native.Rect{Left=work.Left+work.Width/5,Top=work.Top+work.Height/2,Right=work.Left+work.Width*4/5,Bottom=work.Top+work.Height*4/5};
    using(var support=new TransparencyProof(rect,new Color32(228,237,242,255),true,borderless)){
     support.Raise(desktop.Handle);yield return null;
     bool nearEdge=dropMode==1,pointerDrop=dropMode==2;
     string label=(borderless?"borderless":"captioned")+" / "+size+" / "+grab+" / "+(pointerDrop?"pointer":nearEdge?"near":"exact");
     check(Native.Usable(support.Handle,desktop.Handle,out var surface),"Recognizes a real application surface: "+label);
     pet.Motion2.SampleForTest("A3",1,0);double started=pet.Now;pet.Motion2.Tick(started,true,grab);pet.Motion2.Evaluate(started+.5,.016f,Vector2.zero);yield return new WaitForEndOfFrame();
     desktop.MoveSeat((surface.Left+surface.Right)*.5,surface.Top+size*desktop.Dpi*.6);yield return new WaitForEndOfFrame();
     double dropOffset=nearEdge?desktop.WindowSnapRadius*.8:0;
     double foot=desktop.VisibleFootY,delta=surface.Top+dropOffset-foot;
     if(pointerDrop){var point=pet.GrabRegions.HeadCenter;if(grab==GrabKind.Body)foreach(var bone in pet.model.GetComponentsInChildren<Transform>())if(bone.name=="上半身2"){point=bone.position;break;}var grip=pet.modelCamera.WorldToViewportPoint(point);double gripY=desktop.PetBounds.Top+(1-grip.y)*desktop.PetBounds.Height;delta=surface.Top-gripY;}
     // Offset the stored seat by the error visible to someone dropping the feet
     // on the window, reproducing the old missed-snap path rather than dropping
     // the invisible standing origin exactly onto the edge.
     double origin=desktop.PetBounds.Top+desktop.PetBounds.Height*pet.AnchorY;
     desktop.MoveSeat((surface.Left+surface.Right)*.5,origin+delta);yield return new WaitForEndOfFrame();
     foot=desktop.VisibleFootY;origin=desktop.PetBounds.Top+desktop.PetBounds.Height*pet.AnchorY;
     var old=Native.FindSeat(Native.Windows(desktop.Handle),(surface.Left+surface.Right)*.5,origin,48*desktop.Dpi,size*desktop.Dpi*.42);bool miss=old==null||old.Handle!=support.Handle||(Native.GetWindowLong(support.Handle,-16)&0x00C40000)==0;if(miss)rescued++;
     check(pointerDrop||Math.Abs(foot-surface.Top-dropOffset)<2,"Drop uses the intended pointer or visible-foot location: "+label);
     var before=desktop.WindowBounds;desktop.Snap(pointerDrop?new Native.Point((surface.Left+surface.Right)*.5,surface.Top):(Native.Point?)null);var after=desktop.WindowBounds;
     if(!desktop.OnWindow||!desktop.CanRest){
      var sx=(surface.Left+surface.Right)*.5;
      var windows=Native.Windows(desktop.Handle);
      Debug.Log("SEAT_MISS "+label+" x="+sx+" foot="+foot+" edge="+surface.Top+" origin="+origin+" supportIndex="+windows.FindIndex(w=>w.Handle==support.Handle)+" covering="+windows.FindIndex(w=>w.Bounds.Contains(sx,surface.Top+3)));
     }
     check(desktop.OnWindow&&desktop.CanRest,"Visible-foot release docks on the application: "+label);
     check(Math.Abs(before.Left-after.Left)<=1&&Math.Abs(before.Top-after.Top)<=1&&before.Width==after.Width&&before.Height==after.Height,"Window snap preserves the first displayed frame: "+label);
     trace.AppendLine(borderless+","+size+","+grab+","+foot+","+surface.Top+","+desktop.LandingOffset.y+","+miss);
     pet.Motion2.ChangePose(1,pet.Now);pet.Motion2.Tick(pet.Now,false,grab);double until=pet.Now+.9;float previous=desktop.LandingOffset.magnitude;bool smooth=true;
     while(pet.Now<until){pet.Motion2.Tick(pet.Now,false,grab);pet.Motion2.Evaluate(pet.Now,Time.unscaledDeltaTime,Vector2.zero);yield return new WaitForEndOfFrame();float offset=desktop.LandingOffset.magnitude;smooth&=offset<=previous+.01f;previous=offset;}
     check(smooth&&desktop.LandingOffset.sqrMagnitude<.001f,"Landing converges without rebound: "+label);
     var view=pet.modelCamera.WorldToViewportPoint(Vector3.zero);double supportY=desktop.PetBounds.Top+(1-view.y)*desktop.PetBounds.Height;
     check(desktop.OnWindow&&pet.Motion2.Pose==1&&Math.Abs(supportY-surface.Top)<2,"Sitting support finishes on the actual window edge: "+label);
     var prior=desktop.PetBounds;Native.GetWindowRect(support.Handle,out var frame);Native.SetWindowPos(support.Handle,IntPtr.Zero,frame.Left+30,frame.Top+20,0,0,0x1|0x4|0x10);desktop.Follow();
     check(desktop.OnWindow&&Math.Abs(desktop.PetBounds.Left-prior.Left-30)<=1&&Math.Abs(desktop.PetBounds.Top-prior.Top-20)<=1,"Seated character follows application movement: "+label);
     Native.ShowWindow(support.Handle,6);desktop.Follow();check(desktop.OnTaskbar,"Minimized application returns the character to the taskbar: "+label);
     Native.ShowWindow(support.Handle,4);support.Raise(desktop.Handle);Native.Bounds(support.Handle,out surface);desktop.MoveSeat((surface.Left+surface.Right)*.5,surface.Top);desktop.Snap();check(desktop.OnWindow,"Restored application can be used again: "+label);
     support.Dispose();desktop.Follow();check(desktop.OnTaskbar,"Closed application leaves no floating window seat: "+label);
    }
   }
   File.WriteAllText(Path.Combine(folder,"window-seat.csv"),trace.ToString());
   check(rescued>0,"Reproduced and repaired legacy misses for nearby drops or borderless windows: "+rescued);
   pet.VerificationOwnsMotion=false;pet.Motion2.SampleForTest("A3",1,0);desktop.Dock(false);
  }
 }
}
