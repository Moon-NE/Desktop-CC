using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull {
 internal static class DragTravelVerification {
  static Native.Point Grip(FullPet pet,DesktopShell desktop,GrabKind grab){
   var allowed=desktop.CurrentFigureBounds;
   var head=pet.modelCamera.WorldToViewportPoint(pet.GrabRegions.HeadCenter);
   var body=desktop.PetBounds;
   if(grab==GrabKind.Head)return new Native.Point(body.Left+head.x*body.Width,body.Top+(1-head.y)*body.Height);
   for(int y=(allowed.Top+allowed.Bottom)/2;y<allowed.Bottom;y+=3)
   for(int x=allowed.Left;x<allowed.Right;x+=3)
    if(desktop.HitScreen(x,y)&&pet.PickGrab(x,y)==GrabKind.Body)return new Native.Point(x,y);
   throw new Exception("No body grip in the current silhouette.");
  }
  struct Presented {internal Native.Rect shape,surface;}
  static Vector2 OnDesktop(FullPet pet,DesktopShell desktop,Vector3 world){
   var view=pet.modelCamera.WorldToViewportPoint(world);var bounds=desktop.PetBounds;
   return new Vector2(bounds.Left+view.x*bounds.Width,bounds.Top+(1-view.y)*bounds.Height);
  }
  internal static IEnumerator CheckPickupHand(FullPet pet,DesktopShell desktop,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(1);
   desktop.VerificationClickThrough=true;
   pet.SetQuiet(true);pet.SetActions(false,30);pet.SetRelocation(false,1);pet.SetPositionLock(false);
   var work=Native.MonitorAt(desktop.SeatPosition.x,desktop.SeatPosition.y).Work;
   var end=new WaitForEndOfFrame();
   var failures=new List<string>();
   foreach(string look in new[]{"mint","original","keqing","lacrimosa","dafeiyu","columbina"}){
    pet.SelectCharacter(look=="original"?"mint":look);
    if(pet.Actor=="mint")pet.SetMintLook(look=="original");
    var skin=pet.OriginalVisible?pet.OriginalLook.Renderer:pet.skin;
    var wrist=Array.Find(skin.bones,b=>b&&b.name=="右手首");
    var knuckle=Array.Find(skin.bones,b=>b&&b.name=="右中指１");
    check(wrist&&knuckle,"Visible right palm exists for "+look);
    foreach(var kind in new[]{GrabKind.Head,GrabKind.Body}){
     desktop.Resize(look=="mint"||look=="lacrimosa"?180:360);
     desktop.MoveSeat(work.Left+work.Width*.5,work.Top+work.Height*.62);
     yield return new WaitForSecondsRealtime(1);
     var down=Grip(pet,desktop,kind);
     var before=desktop.SeatPosition;
     desktop.VerificationPointer=down;desktop.BeginPress(down,unchecked((uint)Environment.TickCount));
     try{
      yield return null;yield return end;
      check(desktop.Pressed&&desktop.Grab==kind&&!desktop.Dragging&&Vector2.Distance(before,desktop.SeatPosition)<1,"Press holds position "+look+" "+kind);
      float worst=0;int settled=0,holdFrames=0,holdMoves=0;
      Vector2? windowOffset=null,lastHoldOrigin=null,lastHoldPalm=null;
      Quaternion? gripRotation=null;
      float windowDrift=0,palmStep=0,handTurn=0;
      for(int frame=0;frame<240&&settled<140;frame++){
       // Once lifted, drag quickly in both directions, stop, then move one pixel.
       int travel=settled<16?settled*8:settled<48?(32-settled)*8:-128;
       var pointer=new Native.Point(down.X+24+travel+(settled>=120?1:0),down.Y-18-travel/3);
       desktop.VerificationPointer=pointer;
       yield return null;yield return end;
       if(!desktop.Dragging||pet.Motion2.ClipName!=(kind==GrabKind.Head?"C2":"C1")||pet.Motion2.BlendAmount<1)continue;
       settled++;
       var cursor=new Vector2(pointer.X,pointer.Y);
       if(!Native.GetWindowRect(desktop.Handle,out var native))throw new Exception("Cannot measure the desktop pet window");
       var origin=new Vector2(native.Left,native.Top);
       if(!windowOffset.HasValue)windowOffset=origin-cursor;
       windowDrift=Mathf.Max(windowDrift,Vector2.Distance(origin-cursor,windowOffset.Value));
       var palm=OnDesktop(pet,desktop,Vector3.Lerp(wrist.position,knuckle.position,.65f));
       if(kind==GrabKind.Head){
        if(!gripRotation.HasValue)gripRotation=wrist.rotation;
        handTurn=Mathf.Max(handTurn,Quaternion.Angle(gripRotation.Value,wrist.rotation));
       }
       if(settled>48&&settled<=120){
        if(lastHoldOrigin.HasValue&&origin!=lastHoldOrigin.Value)holdMoves++;
        if(kind==GrabKind.Head&&lastHoldPalm.HasValue)palmStep=Mathf.Max(palmStep,Vector2.Distance(palm,lastHoldPalm.Value));
        lastHoldPalm=palm;
        lastHoldOrigin=origin;holdFrames++;
       }
       float error=kind==GrabKind.Head
        ?Vector2.Distance(palm,cursor)
        :Vector2.Distance(desktop.SeatPosition,before+cursor-new Vector2(down.X,down.Y));
       worst=Mathf.Max(worst,error);
      }
      string row=look+" "+kind+" frames="+settled+" palmOrBodyError="+worst.ToString("F2")+" windowDrift="+windowDrift.ToString("F2")+" holdFrames="+holdFrames+" stationaryMoves="+holdMoves+" maxHeldPalmStep="+palmStep.ToString("F3")+" wristDegrees="+handTurn.ToString("F2");
      Debug.Log("PICKUP_STABILITY "+row);
      if(settled<140||worst>1||windowDrift!=0||holdMoves!=0||palmStep>.25f||handTurn>.1f)failures.Add(row);
      else check(true,"Stable pickup "+row);
     }finally{desktop.EndPress();desktop.VerificationPointer=null;}
     yield return null;yield return end;
     check(!desktop.Dragging&&!desktop.Pressed,"Release clears pickup "+look+" "+kind);
    }
   }
   check(failures.Count==0,"Pickup stability: "+string.Join(" / ",failures));
  }
  static void SampleFrame(FullPet pet,DesktopShell desktop,PopupWindowRegion coverage,TransparencyProof backdrop,Native.Rect area,Color32 background,List<Presented> recent,string label,int frame,ref int blank,ref int outside,ref int obstructed){
   // The clickable mask is read asynchronously. Read the actual current camera here:
   // grab and release can change both its aspect ratio and where it was drawn.
   var alpha=coverage.ReadShape(pet.Picture);var rect=desktop.PetBounds;
   var shape=new Native.Rect{Left=rect.Left+(int)Math.Floor(rect.Width*alpha.xMin)-3,Right=rect.Left+(int)Math.Ceiling(rect.Width*alpha.xMax)+3,
       Top=rect.Top+(int)Math.Floor(rect.Height*alpha.yMin)-3,Bottom=rect.Top+(int)Math.Ceiling(rect.Height*alpha.yMax)+3};
   var surface=desktop.WindowBounds;
   recent.Add(new Presented{shape=PopupWindowRegion.Local(shape,surface),surface=surface});
   if(recent.Count>4)recent.RemoveAt(0);
   var expected=new List<Native.Rect>(16);
   // A native move translates the image already on the desktop, independent
   // of the Unity Present. Match real camera bounds at real in-flight origins.
   foreach(var pos in recent)foreach(var image in recent){
    var r=image.shape;
    r.Left+=pos.surface.Left;r.Right+=pos.surface.Left;r.Top+=pos.surface.Top;r.Bottom+=pos.surface.Top;
    expected.Add(r);
   }
   if(!backdrop.TryCaptureVisibleFrame(out var pixels)){obstructed++;return;}
   int visible=0,extra=0;
   for(int y=8;y<area.Height-8;y+=4)for(int x=8;x<area.Width-8;x+=4){
    Color32 c=pixels[y*area.Width+x];
    if(Math.Max(Math.Abs(c.r-background.r),Math.Max(Math.Abs(c.g-background.g),Math.Abs(c.b-background.b)))<32)continue;
    visible++;
    int sx=x+area.Left,sy=y+area.Top;
    bool valid=false;
    foreach(var candidate in expected)if(candidate.Contains(sx,sy)){valid=true;break;}
    if(!valid)extra++;
   }
   if((extra>0&&outside==0)||(visible<35&&blank==0)){
    Debug.Log("DRAG_MISMATCH "+label+" frame="+frame+" visible="+visible+" extra="+extra+" area="+area.Left+","+area.Top+" expected="+string.Join(" / ",expected.ConvertAll(r=>r.Left+","+r.Top+","+r.Right+","+r.Bottom)));
   }
   if(visible<35)blank++;
   outside=Math.Max(outside,extra);
  }
  static IEnumerator Carry(FullPet pet,DesktopShell desktop,Native.Point release,int dy){
   var down=new Native.Point(release.X-38,release.Y-dy);
   desktop.VerificationPointer=down;
   desktop.BeginPress(down,unchecked((uint)(pet.Now*1000)));
   desktop.VerificationPointer=release;
   for(int i=0;i<3;i++)yield return null;
   if(!desktop.Dragging||pet.Motion2.ClipName!="C1"&&pet.Motion2.ClipName!="C2")
    throw new InvalidOperationException("The native pickup did not enter a grab animation");
   desktop.EndPress();desktop.VerificationPointer=null;
   yield return null;yield return null;
  }

  static void SettleDrop(FullPet pet){
   double now=pet.Now;
   for(int frame=0;frame<360&&pet.Busy;frame++){
    double at=now+frame*.05;
    pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,.05f,Vector2.zero);
   }
  }

  internal static IEnumerator CheckDropPose(FullPet pet,DesktopShell desktop,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(1);
   desktop.VerificationClickThrough=true;pet.SetQuiet(true);pet.SetActions(false,30);
   pet.SetRelocation(false,1);pet.SetPositionLock(false);desktop.Resize(180);
   var seat=desktop.SeatPosition;var work=Native.MonitorAt(seat.x,seat.y).Work;
   int x=(work.Left+work.Right)/2;
   var edge=new Native.Rect{Left=x-work.Width/3,Right=x+work.Width/3,Top=work.Top+work.Height/2,Bottom=work.Top+work.Height*3/4};
   var bar=new Native.Point(x,work.Bottom-1);
   var blank=new Native.Point(x,work.Top+work.Height/4);
   var ledge=new Native.Point(x,edge.Top);
   string[] idles={"A3","B1","B5","M_00","M_08","M_27","CrossSeatFront","CrossSeatSide","WSeat","FrontProne","AngledProne","RearProne","HeelSit","HandsTogether","LegUp"};
   using(var cover=new TransparencyProof(work,new Color32(219,227,229,255),true,true))
   using(var host=new TransparencyProof(edge,new Color32(232,236,240,255),true,true)){
    cover.Raise(desktop.Handle);host.Raise(desktop.Handle);Native.DwmFlush();yield return null;
    foreach(string actor in new[]{"lacrimosa","mint","keqing"}){
     pet.SelectCharacter(actor);var motion=pet.Motion2;
     for(int pose=1;pose<idles.Length;pose++){
      desktop.MoveSeat(x,work.Bottom-5);desktop.Dock(false);pet.RefreshSupportAfterRelocation();pet.ChoosePose(11);
      // A relocation's displayed pose is temporary. Its saved ordinary pose stays rear-prone.
      pet.PoseAtArrival(desktop.CurrentSupport());motion.SampleForTest(idles[pose],.6f,pose);
      var carry=Carry(pet,desktop,pose%2==0?bar:ledge,pose%2==0?0:edge.Top-work.Bottom);
      while(carry.MoveNext())yield return carry.Current;
      check(desktop.CanRest&&(pose%2==0?desktop.OnTaskbar:desktop.OnWindow),actor+" landed on intended surface from taskbar "+pose);
      check(motion.DesiredPose==pose,actor+" keeps the displayed pose "+pose+" on release, actual "+motion.DesiredPose);
      SettleDrop(pet);pet.ApplySupportPolicy();
      check(motion.Pose==pose&&motion.ClipName==idles[pose]&&!pet.Busy,actor+" resumed "+idles[pose]);
      if(desktop.OnWindow){
       var back=Carry(pet,desktop,bar,work.Bottom-edge.Top);while(back.MoveNext())yield return back.Current;
       check(desktop.OnTaskbar&&motion.DesiredPose==pose,actor+" carries the same pose back from a window "+pose);
       SettleDrop(pet);
      }
     }
     desktop.Dock(false);pet.RefreshSupportAfterRelocation();pet.ChoosePose(11);motion.SampleForTest("A3",.3f,0);
     pet.SetQuiet(false);pet.SetRelocation(true,1);double start=pet.Now;
     check(pet.Roaming.TryBegin(start),actor+" starts the native relocation before pickup");
     motion.Tick(start+2.1,false);pet.Roaming.Tick(start+2.1);
     int arrivalSeed=0;
     for(;arrivalSeed<1000;arrivalSeed++){UnityEngine.Random.InitState(arrivalSeed);if(UnityEngine.Random.Range(1,MotionLibraryV2.PoseCount)==6)break;}
     UnityEngine.Random.InitState(arrivalSeed);pet.Roaming.Tick(start+2.8);
     check(pet.Roaming.Phase==RoamingController.Stage.Arriving&&desktop.OnWindow&&motion.DesiredPose==6,actor+" arrives with a transient cross-legged pose");
     var pickup=Carry(pet,desktop,bar,work.Bottom-edge.Top);while(pickup.MoveNext())yield return pickup.Current;
     check(!pet.Roaming.Active&&desktop.OnTaskbar&&motion.DesiredPose==6,actor+" keeps the pose when picked up during arrival");
     SettleDrop(pet);pet.SetRelocation(false,1);pet.SetQuiet(true);
     // A one-off interaction and a mid-transition pickup both use the regular native drop path.
     pet.ChoosePose(3);motion.SampleForTest("M_00",.5f,3);motion.RandomAction(pet.Now);string gesture=motion.ClipName;
     double wait=pet.Now+.35;while(pet.Now<wait)yield return null;
     var again=Carry(pet,desktop,bar,0);while(again.MoveNext())yield return again.Current;
     check(motion.DesiredPose==3&&motion.ClipName==gesture&&motion.SampleTime>=.3f,actor+" continues interrupted gesture "+gesture);
     SettleDrop(pet);motion.SampleForTest("M_00",0,3);pet.ChoosePose(5);
     again=Carry(pet,desktop,bar,0);while(again.MoveNext())yield return again.Current;
     check(motion.DesiredPose==5,actor+" retains the destination of an interrupted pose change");SettleDrop(pet);
     var free=Carry(pet,desktop,blank,blank.Y-work.Bottom);while(free.MoveNext())yield return free.Current;
     check(!desktop.CanRest&&motion.DesiredPose==0,actor+" leaves the ledge for a standing pose");SettleDrop(pet);
     motion.SampleForTest("A4",.4f,0);
     free=Carry(pet,desktop,blank,0);while(free.MoveNext())yield return free.Current;
     check(!desktop.CanRest&&motion.StandingIdle=="A4"&&motion.ClipName=="A4",actor+" retains the same standing idle in free space");SettleDrop(pet);
     foreach(int target in new[]{1,3,4,6,7,8,12,13,14}){
      desktop.MoveSeat(x,blank.Y);pet.ApplySupportPolicy();motion.SampleForTest("A3",.3f,0);
      var end=target%2==0?bar:ledge;
      int[] poses={1,3,4,6,7,8,12,13,14};int seed=0;
      for(;seed<1000;seed++){UnityEngine.Random.InitState(seed);if(poses[UnityEngine.Random.Range(0,poses.Length)]==target)break;}
      UnityEngine.Random.InitState(seed);
      var land=Carry(pet,desktop,end,end.Y-blank.Y);while(land.MoveNext())yield return land.Current;
      check((target%2==0?desktop.OnTaskbar:desktop.OnWindow)&&motion.DesiredPose==target,actor+" free-to-edge draws seated pose "+target+" with automation off");
      SettleDrop(pet);check(motion.Pose==target&&!pet.Busy,actor+" settles into the drawn sitting pose "+target);
     }
    }
   }
  }


  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);
   pet.SetActions(false,30);pet.SetRelocation(false,5);pet.SetMouseTracking(false);pet.SetQuiet(true);
   var work=Native.MonitorAt(desktop.PetBounds.Left+desktop.PetBounds.Width/2,desktop.PetBounds.Top+desktop.PetBounds.Height/2).Work;
   var routes=new List<Native.Rect>();
   routes.Add(new Native.Rect{Left=work.Left+work.Width/3,Right=work.Right-8,Top=work.Top+work.Height/5,Bottom=work.Bottom-work.Height/6});
   // Use a continuous strip of the actual desktop when a neighboring monitor is available.
   for(int y=work.Top+100;y<work.Bottom-100&&routes.Count==1;y+=100){
    foreach(int x in new[]{work.Left-2,work.Right+2}){
     var next=Native.MonitorAt(x,y).Work;
     if(next.Equals(work)||!next.Contains(x,y)||Math.Min(work.Bottom,next.Bottom)-Math.Max(work.Top,next.Top)<500)continue;
     int border=x<work.Left?work.Left:work.Right;
     routes.Add(new Native.Rect{Left=border-450,Right=border+450,Top=Math.Max(work.Top,next.Top)+10,Bottom=Math.Min(work.Bottom,next.Bottom)-10});
     break;
    }
   }
   var end=new WaitForEndOfFrame();var green=new Color32(65,119,77,255);
   var problems=new List<string>();
   using(var coverage=new PopupWindowRegion())
   foreach(var area in routes){
    var sampleArea=area;
    int routeY=(area.Top+area.Bottom)/2;
    Debug.Log("DRAG_ROUTE bounds="+area.Left+","+area.Right+" scales="+Native.ScaleAt(area.Left,routeY)+","+Native.ScaleAt(area.Right-1,routeY));
    // Leave background witnesses outside the native pet window on both outputs.
    if(routes.IndexOf(area)>0){
     int y=(area.Top+area.Bottom)/2;
     sampleArea.Left=Math.Max(Native.MonitorAt(area.Left,y).Work.Left+8,area.Left-800);
     sampleArea.Right=Math.Min(Native.MonitorAt(area.Right,y).Work.Right-8,area.Right+800);
    }
    using(var backdrop=new TransparencyProof(sampleArea,green)){
    backdrop.Raise(desktop.Handle);
    foreach(bool keqing in new[]{false,true})foreach(int fps in new[]{30,60})foreach(var grab in new[]{GrabKind.Head,GrabKind.Body}){
     pet.SelectCharacter(keqing?"keqing":"mint");
     pet.SetFps(fps);desktop.Resize(220/desktop.Dpi);
     int startX=area.Left+(routes.IndexOf(area)==0?area.Width/4:area.Width/3),startY=(area.Top+area.Bottom)/2+70;
     desktop.MoveSeat(startX,startY);
     yield return new WaitForSecondsRealtime(1);
     var grip=Grip(pet,desktop,grab);
     desktop.VerificationPointer=grip;desktop.BeginPress(grip,unchecked((uint)Environment.TickCount));
     var initial=desktop.WindowBounds;int resized=0,blank=0,outside=0,count=0,rebase=0,obstructed=0;
     int anchorX=initial.Left-startX,anchorY=initial.Top-startY,grabWidth=desktop.PetBounds.Width;
     var expected=new List<Presented>();
     string label=(keqing?"Keqing":"Mint")+" "+fps+" FPS "+grab+(routes.IndexOf(area)==0?" single display":" across displays");
     try{
      check(desktop.Pressed&&desktop.Grab==grab,"Grabbed intended region "+label);
      yield return end;
      SampleFrame(pet,desktop,coverage,backdrop,sampleArea,green,expected,label,-1,ref blank,ref outside,ref obstructed);
      int lastX=startX,lastY=startY;
      int finishX=grab==GrabKind.Body&&routes.IndexOf(area)>0?area.Right-190:startX;
      foreach(var target in new[]{new Native.Point(area.Right-120,startY-65),new Native.Point(area.Left+area.Width*.40,startY+40),new Native.Point(area.Right-140,startY),new Native.Point(finishX,startY)}){
       for(int j=1;j<=32;j++){
        int x=lastX+(target.X-lastX)*j/32,y=lastY+(target.Y-lastY)*j/32;
        desktop.VerificationPointer=new Native.Point(grip.X+x-startX,grip.Y+y-startY);
        yield return null;yield return end;
        var frame=desktop.WindowBounds;
        if(!Native.GetWindowRect(desktop.Handle,out var actual)||!actual.Equals(frame))rebase++;
        if(frame.Width!=initial.Width||frame.Height!=initial.Height||desktop.PetBounds.Width!=grabWidth)resized++;
        if(grab==GrabKind.Body){
         if(Math.Abs(frame.Left-x-anchorX)>1||Math.Abs(frame.Top-y-anchorY)>1)rebase++;
        }else if(desktop.Dragging&&pet.Motion2.ClipName=="C2"&&pet.Motion2.BlendAmount==1){
         var rig=pet.OriginalVisible?pet.OriginalLook.GrabRegions:pet.GrabRegions;
         var pointer=desktop.VerificationPointer.Value;
         if(Vector2.Distance(OnDesktop(pet,desktop,rig.PickupPalm),new Vector2(pointer.X,pointer.Y))>1)rebase++;
        }
        int before=outside;
         SampleFrame(pet,desktop,coverage,backdrop,sampleArea,green,expected,label,count,ref blank,ref outside,ref obstructed);
        if(outside>before)Debug.Log("DRAG_OUTSIDE "+label+" frame="+count+" seat="+x+","+y+" dpi="+desktop.Dpi+" outside="+outside);
        count++;
       }
       lastX=target.X;lastY=target.Y;
      }
      check(desktop.Dragging,"Drag stayed captured "+label);
     }finally{desktop.EndPress();desktop.VerificationPointer=null;}
     check(!desktop.Pressed&&!desktop.Dragging,"Release finished "+label);
     for(int i=0;i<fps;i++){
      yield return end;
      var frame=desktop.WindowBounds;
      if(frame.Width!=initial.Width||frame.Height!=initial.Height)resized++;
      SampleFrame(pet,desktop,coverage,backdrop,sampleArea,green,expected,label,count,ref blank,ref outside,ref obstructed);count++;
     }
     check(Math.Abs(desktop.PetBounds.Width-desktop.Size*desktop.Dpi*1.4)<2,"Released size matches destination scale "+label);
     var row=label+" samples="+(count+1-obstructed)+" obstructed="+obstructed+" resized="+resized+" rebased="+rebase+" blank="+blank+" outside="+outside;
     if(obstructed>3||resized!=0||rebase!=0||blank!=0||outside!=0)problems.Add(row);else check(true,row);
     Debug.Log("DRAG_TRAVEL "+row);
    }
    }
   }
   check(problems.Count==0,"Drag and release traces; failures "+problems.Count+" "+string.Join(" / ",problems));
  }
 }
}
