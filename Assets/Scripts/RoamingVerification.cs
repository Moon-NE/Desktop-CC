using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace MintUnityFull {
 internal static class RoamingVerification {
  static Native.Rect Rect(int x,int y,int w,int h){return new Native.Rect{Left=x,Top=y,Right=x+w,Bottom=y+h};}
  static Native.Surface Window(int id,int x,int y,int w,int h){return new Native.Surface{Handle=new IntPtr(id),Bounds=Rect(x,y,w,h)};}
  static void Reset(FullPet pet,double now){pet.Motion2.Enter(0,now);pet.Motion2.SampleForTest("A3",1,0);}
  static void Advance(FullPet pet,double now){pet.Motion2.Tick(now,false);pet.Motion2.Evaluate(now,1f/60,Vector2.zero);pet.Roaming.Tick(now);}
  static int SeedForDraw(int draw){
   for(int seed=0;seed<10000;seed++){UnityEngine.Random.InitState(seed);if(UnityEngine.Random.Range(1,MotionLibraryV2.PoseCount)==draw)return seed;}
   throw new InvalidDataException("Could not seed requested arrival draw");
  }
  static void CheckOldSpecials(string path,Action<bool,string> check){
   string[] names={"crossSeatFront","crossSeatSide","wSeat"};
   for(int i=0;i<names.Length;i++)foreach(int previous in new[]{0,4,6+i}){
    string remembered=previous==0?"":" supportedPosture=\""+previous+"\"";
    File.WriteAllText(path,"<mint posture=\""+names[i]+"\""+remembered+" mouseTracking=\"false\" size=\"321\" character=\"keqing\" />");
    var loaded=Settings.Load(path);int ordinary=previous==4?4:3;
    check(loaded.Posture==ordinary&&loaded.SupportedPosture==ordinary&&!loaded.MouseTracking&&loaded.Size==321&&loaded.UseKeqing,"Migrates old "+names[i]+" to the ordinary seat while preserving preferences: "+previous);
    loaded.Save(path);var again=Settings.Load(path);
    check(again.Posture==ordinary&&again.SupportedPosture==ordinary,"A saved and reopened automatic-seat legacy setting stays ordinary: "+names[i]+"/"+previous);
   }
  }
  static void CheckStationarySeats(FullPet pet,DesktopShell desktop,string role,StreamWriter output,Action<bool,string> check){
   pet.SetRelocation(false,5);pet.SetActions(true,30);desktop.Dock(false);pet.RefreshSupportAfterRelocation();
   var before=desktop.SeatPosition;int completed=pet.Roaming.Completed;
   for(int draw=1;draw<MotionLibraryV2.PoseCount;draw++){
    int previous=draw==4?3:4;
    pet.ChoosePose(previous);pet.Motion2.SampleForTest(previous==3?"M_00":"M_08",.55f,previous);
    for(int attempt=0;attempt<2&&pet.Motion2.Pose!=draw;attempt++){
     double now=pet.Now;UnityEngine.Random.InitState(SeedForDraw(draw));
     pet.RunAutomaticBehavior(now);
     for(int tick=1;tick<=140&&pet.Busy;tick++){
      double at=now+tick*.2;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);
     }
    }
    int settled=pet.Motion2.Pose;pet.ApplySupportPolicy();var after=desktop.SeatPosition;
    check(!pet.Busy&&settled==draw&&pet.Motion2.DesiredPose==draw,role+" automatic actions select and settle into the drawn pose at the current seat: "+draw);
    check(desktop.OnTaskbar&&Vector2.Distance(before,after)<1&&pet.Roaming.Completed==completed&&!pet.Roaming.Active&&double.IsPositiveInfinity(pet.Roaming.NextAt),
        role+" no relocation begins and the native seat stays fixed for an automatic pose: "+draw);
    int remembered=MotionLibraryV2.IsOrdinarySeat(draw)?draw:previous;
    check(pet.settings.Posture==remembered&&pet.settings.SupportedPosture==remembered&&pet.settings.AutoActions&&!pet.settings.AutoRelocate,role+" stationary poses retain the appropriate ordinary preference: "+draw);
    output.WriteLine(FormattableString.Invariant($"{role},{draw},{settled},{before.x:F2},{before.y:F2},{after.x:F2},{after.y:F2},{pet.settings.SupportedPosture},{pet.settings.AutoActions},{pet.settings.AutoRelocate}"));output.Flush();
   }
   pet.SetActions(false,30);pet.ChoosePose(4);pet.Motion2.SampleForTest("M_08",.55f,4);
   var rng=UnityEngine.Random.state;double late=pet.Now+3600;
   pet.RunAutomaticBehavior(late);
   check(!pet.actionTimer.IsDue(late)&&!pet.Roaming.Tick(late)&&pet.Motion2.Pose==4&&pet.Motion2.DesiredPose==4&&rng.Equals(UnityEngine.Random.state),
       role+" both automatic features off leave the ordinary posture in place without drawing a pose");
   pet.SetActions(true,30);
   var work=Native.MonitorAt(before.x,before.y).Work;desktop.MoveSeat(work.Left+work.Width*.5,work.Top+work.Height*.4);pet.ApplySupportPolicy();
   bool standing=!desktop.CanRest;
   for(int i=0;i<4;i++){Reset(pet,pet.Now);pet.RunAutomaticBehavior(pet.Now);standing&=pet.Motion2.DesiredPose==0;}
   check(standing,role+" automatic actions on an unsupported desktop never select a sitting pose");
   desktop.Dock(false);pet.RefreshSupportAfterRelocation();
  }
  static IEnumerator CheckArrivalSeats(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   var previousRandom=UnityEngine.Random.state;string previousRole=pet.Actor;
   try{
    using(var output=new StreamWriter(Path.Combine(folder,"relocation-poses.csv")))
    using(var stationary=new StreamWriter(Path.Combine(folder,"stationary-poses.csv"))){
     stationary.WriteLine("role,draw,settled,originX,originY,finalX,finalY,lastOrdinary,autoActions,autoRelocate");
     output.WriteLine("role,draw,expected,arrived,originX,originY,destX,destY,lastOrdinary,autoActions,autoRelocate");
     foreach(string role in new[]{"mint","keqing","lacrimosa"}){
      pet.SelectCharacter(role);
      CheckStationarySeats(pet,desktop,role,stationary,check);
      pet.SetActions(false,30);pet.SetRelocation(true,5);
      for(int draw=1;draw<MotionLibraryV2.PoseCount;draw++){
       desktop.Dock(false);pet.RefreshSupportAfterRelocation();pet.ChoosePose(4);
       double start=2500+draw*55;Reset(pet,start);var before=desktop.SeatPosition;int completed=pet.Roaming.Completed;
       check(pet.Roaming.TryBegin(start)&&pet.Motion2.DesiredPose==0,role+" starts travel without displaying the destination pose: "+draw);
       Advance(pet,start+2.01);check(pet.CharacterHidden,role+" enters hidden travel before the arrival draw: "+draw);
       UnityEngine.Random.InitState(SeedForDraw(draw));
       Advance(pet,start+2.8);var after=desktop.SeatPosition;
       check(desktop.OnWindow&&!pet.CharacterHidden&&Vector2.Distance(before,after)>30&&pet.Motion2.DesiredPose==draw,role+" real taskbar-to-window relocation chooses the drawn pose while automatic actions are off: "+draw);
       for(int tick=1;tick<=110&&pet.Roaming.Active;tick++)Advance(pet,start+2.8+tick*.25);
       check(pet.Roaming.Completed==completed+1&&!pet.Busy&&pet.Motion2.Pose==draw,role+" settles into the requested arrival pose: "+draw);
       pet.ApplySupportPolicy();
       check(pet.Motion2.DesiredPose==draw&&pet.settings.SupportedPosture==4&&pet.settings.Posture==4,role+" arrival is local to its support and the normal pose is remembered: "+draw);
       string settingsFile=Path.Combine(folder,"seated-arrival-settings.xml");pet.settings.Save(settingsFile);var saved=Settings.Load(settingsFile);
       check(saved.Posture==4&&saved.SupportedPosture==4&&!saved.AutoActions&&saved.AutoRelocate,role+" restarting after this arrival restores ordinary posture and independent switches: "+draw);
       output.WriteLine(FormattableString.Invariant($"{role},{draw},{draw},{pet.Motion2.Pose},{before.x:F2},{before.y:F2},{after.x:F2},{after.y:F2},{saved.SupportedPosture},{saved.AutoActions},{saved.AutoRelocate}"));output.Flush();
       desktop.Dock(false);pet.ApplySupportPolicy();
       check(pet.Motion2.DesiredPose==4,role+" manual re-docking from the arrival support restores the previous ordinary posture: "+draw);
       yield return null;
      }
     }
    }
   }finally{UnityEngine.Random.state=previousRandom;pet.SelectCharacter(previousRole);}
  }
  static void TraceWindow(string folder,FullPet pet,DesktopShell desktop,IntPtr fixture){
   var monitor=Native.MonitorAt(pet.settings.X,pet.settings.Y);
   var exposed=SeatPlanner.Collect(Native.Windows(desktop.Handle),monitor,desktop.Size*desktop.Dpi,false);
   var windows=exposed.ConvertAll(s=>s.Window+"@"+Math.Round(s.X)+","+Math.Round(s.Y));
   string line=$"{pet.Now:F2} {pet.Roaming.Phase} fixture={fixture} foreground={Native.GetForegroundWindow()} taskbar={desktop.OnTaskbar} window={desktop.OnWindow} seat={pet.settings.X:F1},{pet.settings.Y:F1} monitor={monitor.Work.Left},{monitor.Work.Top},{monitor.Work.Right},{monitor.Work.Bottom} eligible={string.Join(" ",windows)}";
   File.AppendAllText(Path.Combine(folder,"roaming-fixture.txt"),line+Environment.NewLine);
  }
  internal static IEnumerator CheckAutomaticActions(FullPet pet,DesktopShell desktop,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(1);
   desktop.VerificationClickThrough=true;pet.SelectCharacter("lacrimosa");desktop.Dock(false);pet.SetQuiet(false);pet.SetPositionLock(false);
   pet.menu.ConfigureChat(false,15);pet.SetActions(false,30);pet.SetRelocation(false,1);pet.ChoosePose(MotionLibraryV2.RearPronePose);
   double until=pet.Now+15;
   while(pet.Busy&&pet.Now<until)yield return null;
   var motion=pet.Motion2;
   check(!pet.Busy&&motion.ClipName==MotionLibraryV2.RearProneClip&&desktop.OnTaskbar,"Lacrimosa begins in the saved rear-prone taskbar pose");
   pet.SetActions(true,30);pet.SetRelocation(true,1);
   double due=pet.actionTimer.NextAt;
   while(motion.DesiredPose==MotionLibraryV2.RearPronePose&&pet.Now<due+2)yield return null;
   check(motion.DesiredPose!=MotionLibraryV2.RearPronePose&&pet.Now>=due&&!pet.Roaming.Active,
    "First 30-second deadline starts a different pose before the one-minute trip; elapsed "+(pet.Now-due+30).ToString("F2")+" s, clip "+motion.ClipName);
   pet.SetActions(false,30);pet.SetRelocation(false,1);
   var work=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top).Work;
   desktop.MoveSeat(work.Left+work.Width*.5,work.Top+work.Height*.5);pet.ApplySupportPolicy();
   until=pet.Now+18;
   while(pet.Busy&&pet.Now<until)yield return null;
   check(!desktop.CanRest&&!pet.Busy&&motion.Pose==0,"Free placement settles into standing");
   string standing=motion.ClipName;
   pet.SetActions(true,30);pet.SetRelocation(true,1);due=pet.actionTimer.NextAt;
   while(motion.ClipName==standing&&pet.Now<due+2)yield return null;
   check(pet.Now>=due&&Array.IndexOf(new[]{"A1","A2","A3","A4"},motion.ClipName)>=0&&motion.ClipName!=standing&&motion.DesiredPose==0&&!pet.Roaming.Active,
    "Free-standing action starts on its first deadline; elapsed "+(pet.Now-due+30).ToString("F2")+" s, clip "+motion.ClipName);
   pet.SetRelocation(false,1);
   until=pet.Now+12;while(pet.Busy&&pet.Now<until)yield return null;
   pet.SetActions(true,2);due=pet.actionTimer.NextAt;standing=motion.StandingIdle;
   pet.menu.ConfigureChat(true,15);pet.menu.CheckChat(pet.Now+16);
   // CheckChat accepts synthetic deadlines here. The update loop and gesture expiry use the live clock.
   yield return null;yield return null;
   check(pet.menu.Invitation&&pet.actionTimer.NextAt==due,"Standing chat remains open and preserves the scheduled pose deadline");
   while(pet.Now<due+.2)yield return null;
   desktop.CloseMenu();pet.menu.ConfigureChat(false,15);
   until=pet.Now+35;while(motion.StandingIdle==standing&&pet.Now<until)yield return null;
   check(motion.StandingIdle!=standing,"Overdue posture change runs once the standing chat gesture finishes");
   pet.SetActions(true,30);desktop.Dock(false);pet.RefreshSupportAfterRelocation();
   string[] idles={"A3","B1","B5","M_00","M_08","M_27","CrossSeatFront","CrossSeatSide","WSeat","FrontProne","AngledProne","RearProne","HeelSit","HandsTogether","LegUp"};
   foreach(var actor in new[]{"mint","keqing","lacrimosa"}){
    pet.SelectCharacter(actor);motion=pet.Motion2;
    var area=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top).Work;
    desktop.MoveSeat(area.Left+area.Width*.5,area.Top+area.Height*.5);pet.RefreshSupportAfterRelocation();
    var seen=new HashSet<string>();
    for(int i=0;i<4;i++){
     string previous=motion.StandingIdle;motion.SampleForTest(previous,.3f,0);
     pet.RunAutomaticBehavior(pet.Now);
     check(motion.DesiredPose==0&&motion.ClipName!=previous&&Array.IndexOf(new[]{"A1","A2","A3","A4"},motion.ClipName)>=0,actor+" only draws a new standing posture while free: "+motion.ClipName);
     seen.Add(motion.ClipName);
    }
    // A partial first shuffle may cross two cycles. The next complete cycles must visit all four.
    for(int i=0;i<4&&seen.Count<4;i++){
     motion.SampleForTest(motion.StandingIdle,.3f,0);pet.RunAutomaticBehavior(pet.Now);seen.Add(motion.ClipName);
    }
    check(seen.Count==4,actor+" visits all four standing postures");
    for(int pose=0;pose<idles.Length;pose++){
     if(pose==1){desktop.Dock(false);pet.RefreshSupportAfterRelocation();}
     motion.SampleForTest(idles[pose],.3f,pose);
     pet.SetActions(false,30);pet.menu.ConfigureChat(false,15);int revision=motion.Revision;
     pet.menu.CheckChat(pet.Now+30);
     check(!pet.menu.Talking&&motion.Revision==revision,actor+" disabled chat is silent in "+idles[pose]);
     pet.menu.ConfigureChat(true,15);pet.menu.CheckChat(pet.Now+30);
     check(pet.menu.Invitation&&motion.Revision>revision&&motion.DesiredPose==pose,actor+" proactive chat triggers a matching gesture or expression in "+idles[pose]);
     int first=motion.Revision;pet.menu.CheckChat(pet.Now+40);
     check(motion.Revision==first,actor+" opening gesture plays once in "+idles[pose]);
     desktop.CloseMenu();pet.menu.ConfigureChat(false,15);pet.SetActions(true,30);
     if(pose==0)continue;
     motion.SampleForTest(idles[pose],.3f,pose);pet.RunAutomaticBehavior(pet.Now);
     check(motion.DesiredPose>0&&motion.DesiredPose!=pose&&motion.Busy,actor+" idle timer changes posture from "+idles[pose]);
    }
   }
  }


  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   desktop.VerificationClickThrough=true;yield return new WaitForSecondsRealtime(2);
   string path=Path.Combine(folder,"settings-roaming.xml");
   CheckOldSpecials(path,check);
   foreach(var legacy in new[]{new[]{"true","true","5"},new[]{"false","true","19"},new[]{"false","false","5"}}){
    File.WriteAllText(path,"<mint auto=\""+legacy[0]+"\" autoSeconds=\"5\" autoPostures=\""+legacy[1]+"\" postureSeconds=\"19\" />");var s=Settings.Load(path);
    check(s.AutoIntervalSeconds==int.Parse(legacy[2])&&s.AutoActions==(legacy[0]=="true"||legacy[1]=="true"),"Old independent timers migrate to one enabled state and interval: "+string.Join("/",legacy));
    check(s.AutoRelocate&&s.RelocateMinutes==5,"Existing preferences receive the five-minute relocation default");
   }
   foreach(bool on in new[]{false,true}){new Settings{AutoActions=on,AutoIntervalSeconds=27,AutoRelocate=on,RelocateMinutes=12}.Save(path);var saved=Settings.Load(path);check(saved.AutoActions==on&&saved.AutoRelocate==on&&saved.AutoIntervalSeconds==27&&saved.RelocateMinutes==12,"Both independent feature switches and their units persist: "+on);}
   check(!pet.menu.ApplyInterval(true,"121")&&!pet.menu.ApplyInterval(true,"0")&&!pet.menu.ApplyInterval(true,"1.5"),"Relocation accepts only whole minutes in 1–120");
   var monitor=new Native.MonitorInfo{Monitor=Rect(0,0,1200,900),Work=Rect(0,0,1200,860)};
   var seats=SeatPlanner.Collect(new List<Native.Surface>(),monitor,200);check(seats.Count==3&&seats.TrueForAll(s=>s.Taskbar&&s.Y==860),"Real bottom taskbar provides three bounded destinations");
   var sample=new HashSet<int>();var random=new System.Random(32);
   for(int i=0;i<80;i++){
    var next=SeatPlanner.RandomTaskbarSeat(monitor,200,600,860,random);
    check(next!=null&&next.Taskbar&&next.Y==860&&Math.Abs(next.X-600)>=80&&next.X>=138&&next.X<=1062,"Random fallback has sufficient clearance and travel distance "+i);
    sample.Add((int)next.X);
   }
   check(sample.Count>30,"Taskbar fallback samples a continuous range of horizontal positions");
   var compact=new Native.MonitorInfo{Monitor=Rect(0,0,1280,950),Work=Rect(0,0,1280,910)};
   check(SeatPlanner.RandomTaskbarSeat(compact,640,640,910,random)!=null,"A large centered pet can move along a narrower taskbar");
   check(SeatPlanner.Collect(new List<Native.Surface>{Window(1,100,400,800,300)},monitor,200,false).TrueForAll(s=>!s.Taskbar),"Window-only collection excludes taskbar positions");
   monitor.Work=monitor.Monitor;check(SeatPlanner.Collect(new List<Native.Surface>(),monitor,200).Count==0,"Auto-hidden taskbar and empty desktop provide no imaginary seats");
   monitor.Work=Rect(50,0,1150,900);check(SeatPlanner.Collect(new List<Native.Surface>(),monitor,200).Count==0,"A side taskbar provides no bottom seat");monitor.Work=monitor.Monitor;
   var windows=new List<Native.Surface>{Window(1,100,400,800,300)};
   seats=SeatPlanner.Collect(windows,monitor,200);check(seats.Count==3&&seats.TrueForAll(s=>s.Window==new IntPtr(1)&&s.Y==400&&s.X>=238&&s.X<=762),"Wide exposed window provides destinations with body clearance");
   check(SeatPlanner.Collect(new List<Native.Surface>{Window(2,100,400,180,300)},monitor,200).Count==0,"Narrow windows cannot seat the character");
   check(SeatPlanner.Collect(new List<Native.Surface>{Window(2,100,100,800,300)},monitor,200).Count==0,"Window top without headroom is rejected");
   windows.Insert(0,Window(2,0,0,1200,900));check(SeatPlanner.Collect(windows,monitor,200).Count==0,"Higher covering window blocks the underlying edge");
   windows[0]=Window(2,100,0,290,500);seats=SeatPlanner.Collect(windows,monitor,200);check(seats.Count>0&&seats.Count<3&&seats.TrueForAll(s=>s.X-130>=390),"Partly exposed edge keeps only the clear seating span");
   monitor.Monitor=Rect(-1200,-900,1200,900);monitor.Work=Rect(-1200,-900,1200,860);seats=SeatPlanner.Collect(new List<Native.Surface>{Window(1,-1100,-500,800,300)},monitor,200);check(seats.Count==6&&seats.TrueForAll(s=>s.X<0&&s.Y<0),"Seat discovery supports negative monitor coordinates");
   check(SeatPlanner.Collect(new List<Native.Surface>(),monitor,1000).Count==0,"Oversized character does not select a too-small support");
   bool enabled=pet.enabled;double size=desktop.Size;pet.manualMotion=null;pet.manualAsset=-1;pet.enabled=false;pet.SetQuiet(false);pet.SetPositionLock(false);pet.SetActions(false,30);pet.SetRelocation(true,5);desktop.Resize(200);
   var startSeat=desktop.SeatPosition;var real=Native.MonitorAt(startSeat.x,startSeat.y);var bounds=Rect(real.Work.Left+real.Work.Width/5,real.Work.Top+real.Work.Height/2,real.Work.Width*3/5,real.Work.Height/3);
   try{
    using(var support=new TransparencyProof(bounds,new Color32(226,238,234,255),true,true)){
     desktop.MoveSeat(real.Work.Left+real.Work.Width*.5,real.Work.Bottom-1);desktop.Dock(false);
     support.Raise(desktop.Handle);Native.SetForegroundWindow(support.Handle);Native.DwmFlush();
     yield return new WaitForSecondsRealtime(.3f);TraceWindow(folder,pet,desktop,support.Handle);
     var originalBar=desktop.PetBounds;
     check(desktop.TryFindRelocation(out var fromBar)&&!fromBar.Taskbar,"Native relocation from the taskbar selects a window");
     bool windowsOnly=true;for(int i=0;i<50;i++)windowsOnly&=desktop.TryFindRelocation(out var choice)&&!choice.Taskbar;
     check(windowsOnly,"An exposed window wins every draw while taskbar positions are also available");
     check(!desktop.TryApplyRelocation(new SeatLocation{Taskbar=true,Ratio=.2})&&desktop.PetBounds.Left==originalBar.Left,"A newly available window takes priority over a previously drawn taskbar position");
     var available=SeatPlanner.Collect(Native.Windows(desktop.Handle),real,desktop.Size*desktop.Dpi);var destination=available.Find(s=>s.Window==support.Handle);check(destination!=null,"Native planner discovers our real exposed test window");
     check(desktop.TryApplyRelocation(destination)&&desktop.OnWindow&&desktop.CanRest,"Validated window destination docks the real character");
     check(!desktop.TryApplyRelocation(destination)&&desktop.OnWindow,"Revalidation rejects the character's exact current native seat");
     Native.GetWindowRect(support.Handle,out var frame);Native.SetWindowPos(support.Handle,IntPtr.Zero,frame.Left+30,frame.Top+20,0,0,0x1|0x4|0x10);Native.DwmFlush();
     check(!desktop.TryApplyRelocation(destination)&&desktop.OnWindow,"A 30 by 20 pixel change at the same seat is too small to count as roaming");
     desktop.Dock(false);
     check(desktop.TryApplyRelocation(destination)&&desktop.OnWindow,"Revalidating a moved window from a distinct taskbar location allows real travel");
     check(!desktop.TryApplyRelocation(new SeatLocation{Window=new IntPtr(-12345)}),"Destroyed or unknown window is never used as a destination");
     Reset(pet,100);desktop.MoveSeat(real.Work.Left+real.Work.Width*.5,real.Work.Top+real.Work.Height*.4);pet.RefreshSupportAfterRelocation();pet.Roaming.Restart(100);double due=pet.Roaming.NextAt;
     pet.SetActions(true,30);
     for(int i=0;i<4;i++){Reset(pet,100+i*20);pet.RunAutomaticBehavior(100+i*20);for(int f=0;f<900;f++)pet.Motion2.Tick(100+i*20+f/60.0,false);}
     pet.SetActions(false,30);
     check(pet.Roaming.NextAt==due,"Automatic gestures and standing changes cannot postpone relocation forever");
     Reset(pet,200);check(!pet.Roaming.Tick(due-.01)&&pet.Roaming.Phase==RoamingController.Stage.Waiting,"Relocation waits until its configured deadline");
     check(pet.Roaming.Tick(due)&&pet.Roaming.Phase==RoamingController.Stage.Departing&&pet.Motion2.ClipName=="F1","Deadline starts departure without quitting the application");
     Advance(pet,due+2.01);check(pet.CharacterHidden&&!Native.IsWindowVisible(desktop.Handle)&&!pet.Hit(.5,.5),"Departure hides the native window and disables invisible mouse hits");
     Advance(pet,due+2.3);check(pet.CharacterHidden,"Brief hidden travel phase does not expose a reset frame");
     Advance(pet,due+2.8);check(!pet.CharacterHidden&&Native.IsWindowVisible(desktop.Handle)&&pet.Motion2.ClipName=="F2"&&desktop.CanRest,"Travel returns with the original arrival at a valid support");
     for(int f=0;f<900;f++)Advance(pet,due+2.8+f/60.0);
     check(pet.Roaming.Completed==1&&!pet.Roaming.Active&&!pet.Motion2.ExitFinished&&!pet.Busy&&pet.Motion2.Pose>0&&pet.Motion2.Pose<MotionLibraryV2.PoseCount,"Arrival settles into a supported pose and keeps the application alive");
     check(pet.Roaming.NextAt>due+300,"Completed relocation rearms its independent timer");
     var poseMatrix=CheckArrivalSeats(pet,desktop,folder,check);while(poseMatrix.MoveNext())yield return poseMatrix.Current;
     Reset(pet,800);check(pet.Roaming.TryBegin(800),"Another relocation can start");Advance(pet,802.1);check(pet.CharacterHidden,"Second departure reaches hidden travel");
     var beforeCancel=UnityEngine.Random.state;var interruptedAt=desktop.SeatPosition;
     pet.SetRelocation(false,5);check(!pet.CharacterHidden&&!pet.Roaming.Active&&Native.IsWindowVisible(desktop.Handle)&&!pet.Motion2.ExitFinished,"Disabling the feature during hidden travel recovers the character");
     check(pet.Motion2.DesiredPose==pet.settings.SupportedPosture&&!MotionLibraryV2.IsAutomaticSeat(pet.Motion2.DesiredPose)&&beforeCancel.Equals(UnityEngine.Random.state)&&Vector2.Distance(interruptedAt,desktop.SeatPosition)<1,"Cancelling hidden travel stays at the original position and consumes no arrival draw");
     check(double.IsPositiveInfinity(pet.Roaming.NextAt)&&!pet.Roaming.TryBegin(900),"Disabled relocation cannot fire later");
     pet.SetRelocation(true,5);Reset(pet,1000);check(pet.Roaming.TryBegin(1000),"Re-enabling restores relocation");var beforeMenu=UnityEngine.Random.state;desktop.OpenMenu();check(!pet.Roaming.Active&&!pet.CharacterHidden&&pet.menu.IsOpen&&pet.Motion2.DesiredPose==pet.settings.SupportedPosture&&beforeMenu.Equals(UnityEngine.Random.state),"Opening settings cancels departure without a special seat or arrival draw");desktop.CloseMenu();
     Reset(pet,1100);pet.SetQuiet(true);check(!pet.Roaming.TryBegin(1100),"Quiet mode pauses relocation");pet.SetQuiet(false);pet.SetPositionLock(true);check(!pet.Roaming.TryBegin(1100),"Position lock pauses relocation");pet.SetPositionLock(false);
     desktop.Dock(false);pet.RefreshSupportAfterRelocation();Reset(pet,1200);check(pet.Roaming.TryBegin(1200),"Relocation resumes after pause");Advance(pet,1202.1);support.Dispose();
     using(var cover=new TransparencyProof(real.Monitor,new Color32(224,233,237,255),true,true)){
      cover.Raise(desktop.Handle);Native.DwmFlush();
      check(desktop.TryFindRelocation(out var fallback)&&fallback.Taskbar,"When visible windows are covered, a pet already on the taskbar can relocate to the taskbar");
      var noMoveStart=desktop.SeatPosition;Advance(pet,1202.8);
      check(!pet.CharacterHidden&&Native.IsWindowVisible(desktop.Handle)&&!pet.Motion2.ExitFinished,"Closing the target during travel safely restores a visible character");
      check(desktop.OnTaskbar&&desktop.MovedFrom(noMoveStart)&&pet.Motion2.DesiredPose>0,"Vanished target replans to a different real taskbar position in the same trip");
     }
     pet.Roaming.Cancel(1203);
    }
    // Exercise the real Unity update loop as well as the deterministic state
    // transitions: a hidden native window must keep progressing to arrival.
    using(var liveSupport=new TransparencyProof(bounds,new Color32(226,238,234,255),true,true)){
    // Previous cases exercise random destinations and destroy a host. Start the
    // real-time pass on the same monitor as its fresh, activatable native host.
    desktop.MoveSeat(real.Work.Left+real.Work.Width*.5,real.Work.Bottom-1);
    liveSupport.Raise(desktop.Handle);Native.SetForegroundWindow(liveSupport.Handle);
    yield return new WaitForSecondsRealtime(.3f);
    Reset(pet,pet.Now);desktop.Dock(false);pet.RefreshSupportAfterRelocation();pet.settings.SupportedPosture=1;pet.SetRelocation(true,1);pet.enabled=true;pet.Roaming.Restart(pet.Now-59);
    var hosts=SeatPlanner.Collect(Native.Windows(desktop.Handle),real,desktop.Size*desktop.Dpi,false);
    check(hosts.Exists(s=>s.Window==liveSupport.Handle),"Real-time relocation fixture exposes a usable window edge on the departure monitor");
    TraceWindow(folder,pet,desktop,liveSupport.Handle);var lastPhase=pet.Roaming.Phase;
    int completed=pet.Roaming.Completed;double until=pet.Now+25;bool sawDeparture=false,sawHidden=false,sawArrival=false;
    while(pet.Now<until&&pet.Roaming.Completed==completed){
     if(pet.Roaming.Phase!=lastPhase){lastPhase=pet.Roaming.Phase;TraceWindow(folder,pet,desktop,liveSupport.Handle);}
     sawDeparture|=pet.Roaming.Phase==RoamingController.Stage.Departing;sawHidden|=pet.CharacterHidden;sawArrival|=pet.Roaming.Phase==RoamingController.Stage.Arriving;
     yield return null;
    }
    TraceWindow(folder,pet,desktop,liveSupport.Handle);
    check(sawDeparture&&sawHidden&&sawArrival&&pet.Roaming.Completed==completed+1,"Real Unity updates continue through departure, hidden window and arrival without process exit");
    check(Native.IsWindowVisible(desktop.Handle)&&desktop.CanRest&&pet.Motion2.Pose>0&&pet.Motion2.Pose<MotionLibraryV2.PoseCount&&!pet.Busy&&pet.settings.SupportedPosture==1,"Real-time relocation ends visible and seated while remembering its ordinary posture");
    check(desktop.OnWindow,"Real-time taskbar departure returns on a window, never another taskbar position");
    pet.menu.ConfigureChat(true,15);
    double originalRoamDeadline=pet.Roaming.NextAt;
    double windowDeadline=pet.Now+21;
    while(!pet.menu.Talking&&pet.Now<windowDeadline)yield return null;
    check(pet.menu.Talking&&pet.menu.IsOpen,"Eligible seated return opens a local conversation");
    yield return new WaitForSecondsRealtime(.5f);
    ScreenCapture.CaptureScreenshot(Path.Combine(folder,"conversation.png"));yield return new WaitForSecondsRealtime(.3f);
    desktop.CloseMenu();
    check(pet.Roaming.NextAt==originalRoamDeadline,"Closing a chat leaves scheduled travel untouched");
    desktop.Dock(false);pet.RefreshSupportAfterRelocation();
    check(desktop.OnTaskbar,"Native taskbar provides a seated conversation target");
    pet.ChoosePose(5);
    check(!pet.menu.Talking,"Taskbar idle timer waits before offering a chat");
    double taskbarDeadline=pet.Now+24;
    while(!pet.menu.Talking&&pet.Now<taskbarDeadline)yield return null;
    check(pet.Motion2.Pose==5,"Side-lying taskbar pose can speak through the normal frame loop");
    yield return new WaitForSecondsRealtime(.5f);
    check(pet.menu.Talking&&pet.menu.IsOpen,"Taskbar conversation stays open for replies");
    ScreenCapture.CaptureScreenshot(Path.Combine(folder,"conversation-taskbar.png"));yield return new WaitForSecondsRealtime(.3f);
    check(pet.menu.Invitation&&!pet.menu.BlocksRoaming,"Unanswered invitations allow due travel");
    pet.menu.ContinueTalk();check(pet.menu.BlocksRoaming,"Accepted conversations hold the seat");
    foreach(string language in new[]{"ja","en","zh"}){
     pet.SetLanguage(language);yield return new WaitForSecondsRealtime(.4f);
     ScreenCapture.CaptureScreenshot(Path.Combine(folder,"compact-"+language+".png"));yield return new WaitForSecondsRealtime(.2f);
    }
    pet.menu.ContinueTalk();pet.menu.SitTogether();
    pet.menu.ConfigureChat(false,300);pet.settings.Save(path);var preferences=Settings.Load(path);
    check(!preferences.ChatEnabled&&preferences.ChatSeconds==300,"Chat toggle and interval survive settings reload");
    pet.menu.CheckChat(pet.Now+1000);check(!pet.menu.Talking,"Disabled chat stays silent beyond its deadline");
    check(!pet.menu.IsOpen&&pet.menu.SitUntil>pet.Now+595&&!pet.Roaming.TryBegin(pet.Now),"Quiet choice dismisses conversation and holds the seat for ten minutes");}
   }finally{pet.SetRelocation(false,5);Reset(pet,pet.Now);pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=60;desktop.CloseMenu();desktop.Resize(size);desktop.Dock(false);pet.enabled=enabled;}
  }
 }
}
