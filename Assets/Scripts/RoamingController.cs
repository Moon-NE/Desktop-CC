using System;
namespace MintUnityFull {
 internal sealed class RoamingController {
  internal enum Stage {Waiting,Departing,Hidden,Arriving}
  readonly FullPet pet;readonly DesktopShell desktop;SeatLocation destination;double hiddenUntil;bool relocated,stopped;
  UnityEngine.Vector2 origin;
  internal Stage Phase {get;private set;}
  internal bool Active {get{return Phase!=Stage.Waiting;}}
  internal double NextAt {get;private set;}
  internal int Completed {get;private set;}
  internal RoamingController(FullPet pet,DesktopShell desktop){this.pet=pet;this.desktop=desktop;Restart(pet.Now);}
  internal void Restart(double now){if(!Active)NextAt=pet.settings.AutoRelocate&&!stopped?now+pet.settings.RelocateMinutes*60:double.PositiveInfinity;}
  internal void Configure(double now){if(!pet.settings.AutoRelocate)Cancel(now);Restart(now);}
  internal bool TryBegin(double now){
   if(pet.Working||now<pet.menu.SitUntil||stopped||Active||!pet.settings.AutoRelocate||!desktop.Ready||pet.Busy||desktop.Pressed||pet.menu.BlocksRoaming||pet.settings.QuietMode||pet.settings.LockPosition)return false;
   if(!desktop.TryFindRelocation(out destination)){NextAt=now+60;return false;}
   relocated=false;origin=desktop.SeatPosition;
   if(pet.menu.Invitation)desktop.CloseMenu();
   Phase=Stage.Departing;NextAt=double.PositiveInfinity;pet.Voice.Play(VoiceCue.Roam);pet.Motion2.Exit(now);return true;
  }
  internal bool Tick(double now){
   if(stopped)return false;
   try{
    if(Phase==Stage.Waiting){if(now>=NextAt)TryBegin(now);return Active;}
    if(!pet.settings.AutoRelocate||pet.settings.LockPosition||pet.settings.QuietMode){Cancel(now);return false;}
    if(Phase==Stage.Departing&&pet.Motion2.ExitFinished){pet.SetCharacterHidden(true);hiddenUntil=now+.65;Phase=Stage.Hidden;}
    else if(Phase==Stage.Hidden&&now>=hiddenUntil){
     relocated=desktop.TryApplyRelocation(destination);
     if(!relocated&&desktop.TryFindRelocation(out destination))relocated=desktop.TryApplyRelocation(destination);
     desktop.Follow();
     relocated=relocated&&desktop.IsAtSeat(destination)&&desktop.MovedFrom(origin);
     pet.Motion2.Enter(pet.PoseAtArrival(relocated?destination:null),now);pet.Motion2.Evaluate(now,0,UnityEngine.Vector2.zero);pet.UpdateCamera();pet.SetCharacterHidden(false);Phase=Stage.Arriving;
    }else if(Phase==Stage.Arriving){
     pet.ApplySupportPolicy();
     if(!pet.Busy||desktop.Pressed){Phase=Stage.Waiting;Completed++;if(relocated&&!desktop.Pressed){pet.Voice.Play(VoiceCue.Land);pet.menu.Arrived(now);}pet.RestartTimers();Restart(now);}
    }
    return Active;
   }catch(Exception error){Program.Log("Automatic relocation: "+error.Message);Cancel(now);return false;}
  }
  internal void Cancel(double now,bool keepArrivalPose=false){
   var previous=Phase;Phase=Stage.Waiting;
   if(previous==Stage.Departing||previous==Stage.Hidden){pet.SetCharacterHidden(true);desktop.Follow();pet.RefreshSupportAfterRelocation();pet.Motion2.Enter(pet.settings.Posture,now);pet.Motion2.Evaluate(now,0,UnityEngine.Vector2.zero);pet.UpdateCamera();}
   else if(previous==Stage.Arriving&&!keepArrivalPose)pet.LeaveAutomaticSeat(now);
   pet.SetCharacterHidden(false);Restart(now);
  }
  internal void StopForQuit(){stopped=true;Phase=Stage.Waiting;NextAt=double.PositiveInfinity;}
 }
}
