using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
 public sealed partial class PetMenu {
  internal IEnumerator VerifyMotionOptions(string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(1);
   pet.VerificationOwnsMotion=true;
   var all=RandomMotions.Standing.Concat(RandomMotions.Seated).ToArray();
   check(all.Length==50&&all.Distinct().Count()==50,"All 50 random motions have distinct settings");
   string path=Path.Combine(folder,"motion-options.xml");
   File.WriteAllText(path,"<mint character='keqing' autoBehavior='false' behaviorSeconds='47' size='321'/>");
   var legacy=Settings.Load(path);
   check(legacy.DisabledMotions("keqing").Count==0&&!legacy.AutoActions&&legacy.AutoIntervalSeconds==47&&legacy.Size==321,"Existing preferences load with all motions enabled");

   var m=pet.Motion2;
   desktop.Dock(false);pet.RefreshSupportAfterRelocation();
   m.SampleForTest("B1",0,1);
   yield return new WaitForSecondsRealtime(.5f);
   desktop.OpenMenu();
   yield return new WaitForSecondsRealtime(.4f);
   float detailsY=HeaderHeight+CharacterShortcutHeight+102+72+44;
   ScrollBy(detailsY-HeaderHeight-BodyHeight/2);yield return new WaitForSecondsRealtime(1);
   float priorScroll=PaintedScroll;
   yield return new WaitForEndOfFrame();
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"motion-options-entry.png"));yield return null;
   yield return OutfitVerification.Click(desktop,133,detailsY-priorScroll);
   check(motionDetails&&!seatedMotions,"Auto pose card opens the standing motion list at y="+(detailsY-priorScroll)+", scroll="+priorScroll+", panel="+desktop.MenuGuiRect+", height="+CanvasHeight);
   yield return OutfitVerification.Click(desktop,81,123);
   check(m.ClipName=="A1"&&m.DesiredPose==1&&m.DisabledMotions.SetEquals(new[]{"A1"}),"Seated pet previews and disables a standing motion");
   m.Evaluate(pet.Now+.7,.016f,Vector2.zero);
   yield return null;yield return new WaitForEndOfFrame();
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"motion-options-standing.png"));yield return null;
   m.Tick(pet.Now+10,false);m.Tick(pet.Now+12,false);
   check(m.ClipName=="B1"&&m.Pose==1&&!m.Busy,"Preview restores the prior seated posture");
   yield return OutfitVerification.Click(desktop,190,61);
   check(m.DisabledMotions.SetEquals(all),"Disable all includes standing and seated motions");
   m.SampleForTest("A3",0,0);
   check(!m.ChangeStandingIdle(pet.Now)&&!m.RandomAction(pet.Now),"Empty standing pools do not start a random motion");
   foreach(int pose in new[]{1,3,4,5,8}){
    m.SampleForTest(RandomMotions.RestClips[pose],0,pose);
    check(!m.RandomAction(pet.Now),"Empty seated pool stays idle in posture "+pose);
   }
   check(MotionLibraryV2.DrawNextRestPose(1,true,m.DisabledMotions)<0&&MotionLibraryV2.RandomSittingPose(true,m.DisabledMotions)<0,"Empty seat and drop pools make no random selection");
   m.SampleForTest("A3",0,0);
   yield return OutfitVerification.Click(desktop,187,92);
   check(seatedMotions&&ListedMotions.Length==39,"Seated tab includes all 39 supported motions");
   yield return OutfitVerification.Click(desktop,75,123);
   check(m.ClipName=="B1"&&m.DesiredPose==0&&!m.DisabledMotions.Contains("B1"),"Standing pet previews and enables a disabled seated motion");
   check(MotionLibraryV2.DrawNextRestPose(0,true,m.DisabledMotions)==1&&MotionLibraryV2.DrawNextRestPose(1,true,m.DisabledMotions)<0&&MotionLibraryV2.RandomSittingPose(false,m.DisabledMotions)==1,"Only enabled and eligible seats can be drawn");
   ScrollBy(5000);yield return new WaitForSecondsRealtime(.9f);
   check(Math.Abs(ScrollPosition-ScrollLimit)<1,"Seated list scrolls to the final entry");
   yield return OutfitVerification.Click(desktop,76,MotionListTop+BodyHeight-17);
   check(m.ClipName=="M_36"&&!m.DisabledMotions.Contains("M_36"),"Final side-lying gesture previews from standing");
   m.Evaluate(pet.Now+.8,.016f,Vector2.zero);
   yield return null;yield return new WaitForEndOfFrame();
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"motion-options-seated.png"));yield return null;
   for(int i=0;i<5;i++){
    m.SampleForTest("M_27",0,5);
    check(m.RandomAction(pet.Now)&&m.ClipName=="M_36","A single enabled gesture can repeat "+i);
   }
   yield return OutfitVerification.Click(desktop,68,61);
   check(m.DisabledMotions.Count==0,"Enable all includes both tabs");
   yield return OutfitVerification.Click(desktop,233,25);
   check(!motionDetails&&Math.Abs(scroll.y-priorScroll)<1,"Back returns to the same settings position");
   desktop.CloseMenu();
   for(int i=0;i<Characters.Length;i++){
    string actor=Characters[i];pet.SelectCharacter(actor);m=pet.Motion2;
    check(m.DisabledMotions.Count==0,actor+" initially has an independent enabled list");
    foreach(string clip in all){
     check(m.PreviewMotion(clip,pet.Now)&&m.ClipName==clip&&m.Pose==FullPet.PoseForClip(clip),actor+" previews "+clip);
     m.Evaluate(pet.Now+.8,.016f,Vector2.zero);
    }
    ToggleMotion(all[i]);
   }
   pet.settings.Save(path);
   var saved=Settings.Load(path);
   for(int i=0;i<Characters.Length;i++){
    pet.SelectCharacter(Characters[i]);
    check(saved.DisabledMotions(Characters[i]).SetEquals(new[]{all[i]})&&pet.Motion2.DisabledMotions.SetEquals(new[]{all[i]}),Characters[i]+" retains its own choice after switching and reloading XML");
   }
  }
 }
}
