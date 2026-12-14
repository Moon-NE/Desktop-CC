using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace MintUnityFull {
 public sealed class RuntimeVerification:MonoBehaviour {
  FullPet pet;DesktopShell desktop;string folder;readonly List<string> checks=new List<string>();
  void Check(bool value,string label){if(!value)throw new Exception(label);checks.Add(label);}
  IEnumerator Start(){
   pet=GetComponent<FullPet>();desktop=GetComponent<DesktopShell>();folder=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Verification");
   if(pet.InteractiveCheck&&Array.IndexOf(Environment.GetCommandLineArgs(),"--scroll-observe")>=0){Directory.CreateDirectory(folder);var observation=MenuScrollVerification.Observe(pet,desktop,folder);while(observation.MoveNext())yield return observation.Current;yield break;}
   bool explorerDrop=pet.InteractiveCheck&&Array.IndexOf(Environment.GetCommandLineArgs(),"--explorer-drop-check")>=0;
   if(!pet.Verify&&!explorerDrop)yield break;Directory.CreateDirectory(folder);
   var routine=Array.IndexOf(Environment.GetCommandLineArgs(),"--handoff-live")>=0?pet.menu.VerifyHandoff(folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--codex-models-only")>=0?pet.menu.VerifyCodexModels(folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--character-chat-only")>=0?pet.menu.VerifyCharacterChat(folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--popup-input-only")>=0?pet.menu.VerifyPopupInput(Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--popup-only")>=0?TransparencyProof.VerifyPopups(pet,desktop,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--exit-only")>=0?VerifyExitRoutes():Array.IndexOf(Environment.GetCommandLineArgs(),"--voice-only")>=0?VoiceVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--dialogue-only")>=0?DialogueVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--character-only")>=0?VerifyCharacters():Array.IndexOf(Environment.GetCommandLineArgs(),"--window-seat-only")>=0?WindowSeatVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--presentation-only")>=0?PresentationVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--scroll-only")>=0?MenuScrollVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--appearance-touch-only")>=0?AppearanceTouchVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--dynamics-only")>=0?SecondaryMotionVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--roaming-only")>=0?RoamingVerification.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--transparency-only")>=0?TransparencyProof.Run(pet,desktop,folder,Check):Array.IndexOf(Environment.GetCommandLineArgs(),"--menu-only")>=0?MenuVerification.Run(pet,desktop,folder,Check):Run();
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--storage-only")>=0)routine=CodexDesk.VerifyStorage(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--cli-update-only")>=0)routine=pet.menu.VerifyCliUpdate(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--file-drop-only")>=0)routine=pet.menu.VerifyFileDrop(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--mention-only")>=0)routine=pet.menu.VerifyMentions(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--columbina-only")>=0)routine=VerifyColumbina();
   if(explorerDrop)routine=pet.menu.VerifyExplorerDrop(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--whale-hands-only")>=0)routine=DafeiyuHandVerification.Run(pet,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--whale-fit-only")>=0)routine=DafeiyuFitVerification.Run(pet,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--whale-menu-only")>=0)routine=VerifyWhaleMenu();
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--whale-ears-only")>=0)routine=DafeiyuEarVerification.Run(pet,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--whale-only")>=0)routine=DafeiyuVerification.Run(pet,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--all-motion-physics-only")>=0)routine=AllMotionPhysicsVerification.Run(pet,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--standing-gestures-only")>=0)routine=VerifyStandingGestures();
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--drop-pose-only")>=0)routine=DragTravelVerification.CheckDropPose(pet,desktop,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--automatic-actions-only")>=0)routine=RoamingVerification.CheckAutomaticActions(pet,desktop,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--motion-options-only")>=0)routine=pet.menu.VerifyMotionOptions(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--mint-physics-only")>=0)routine=MintLookPhysicsVerification.Run(pet,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--original-mint-only")>=0)routine=OriginalMintVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--outfit-only")>=0)routine=OutfitVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--cross-support-only")>=0)routine=CrossSeatSupportVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--cross-seat-only")>=0)routine=CrossSeatVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--wseat-only")>=0)routine=WSeatVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--seated-gaze-only")>=0)routine=SeatedGazeVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--wseat-support-only")>=0)routine=CrossSeatSupportVerification.Run(pet,desktop,folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--moving-popup-only")>=0)routine=pet.menu.VerifyMovingPopup(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--work-drafts-live")>=0)routine=pet.menu.VerifyLiveDraftRestore(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--chat-controls-test")>=0)routine=pet.menu.VerifyChatControls(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--work-companion-test")>=0)routine=pet.menu.VerifyWorkCompanion(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--panel-motions")>=0)routine=pet.menu.VerifyPanelMotions(folder,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--drag-travel-only")>=0)routine=DragTravelVerification.Run(pet,desktop,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--pickup-hand-only")>=0)routine=DragTravelVerification.CheckPickupHand(pet,desktop,Check);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--restored-only")>=0)routine=RestoredMotionVerification.Run(pet,desktop,folder,Check);
   while(true){bool more=false;Exception failure=null;try{more=routine.MoveNext();}catch(Exception e){failure=e;}
    if(failure!=null){File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL\n"+failure+"\n"+string.Join("\n",checks));Debug.LogException(failure);Application.Quit(1);yield break;}
    if(!more){File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+checks.Count+" checks\n"+string.Join("\n",checks));Debug.Log("MINT_V2_RUNTIME_PASS "+checks.Count);Application.Quit();yield break;}
    yield return routine.Current;
   }
  }
  Transform Bone(string name){foreach(var t in pet.model.GetComponentsInChildren<Transform>())if(t.name==name)return t;throw new Exception("Missing bone "+name);}
  internal static readonly string[] TestClips=TestPoses();
  static string[] TestPoses(){
   var clips=(string[])RandomMotions.RestClips.Clone();
   clips[0]="A3";
   return clips;
  }
  IEnumerator VerifyExitRoutes(){
   yield return new WaitForSecondsRealtime(.6f);
   pet.VerificationOwnsMotion=true;
   foreach(bool keqing in new[]{false,true}){
    pet.Motion2.Enter(0,pet.Now);
    pet.SelectCharacter(keqing?"keqing":"mint");
    for(int pose=0;pose<TestClips.Length;pose++){
     var player=pet.Motion2;player.Enter(0,0);player.SampleForTest(TestClips[pose],.5f,pose);
     player.Exit(10);
     bool sawDeparture=false,standingIdle=false;
     for(int frame=0;frame<1080&&!player.ExitFinished;frame++){
      double now=10+frame/60.0;
      player.Tick(now,false);player.Evaluate(now,1f/60,Vector2.zero);
      sawDeparture|=player.ClipName=="F1";
      standingIdle|=player.ClipName.StartsWith("A",StringComparison.Ordinal);
     }
     Check(player.ExitFinished&&sawDeparture&&!standingIdle,"Exit completes without standing idle: "+(keqing?"Keqing ":"Mint ")+TestClips[pose]);
    }
   }
  }
  IEnumerable SwitchFromPortrait(string next,bool closeDuringExit=false){
   string previous=pet.Actor;
   var departing=pet.model;
   desktop.OpenMenu();
   yield return new WaitForEndOfFrame();
   yield return OutfitVerification.Click(desktop,28,26);
   Rect strip=pet.menu.VisiblePortraitStrip;
   string[] choices=Array.FindAll(new[]{"mint","keqing","lacrimosa","dafeiyu","columbina"},id=>id!=previous);
   Check(strip.width>0,"Portrait picker opens for "+previous+" to "+next);
   yield return OutfitVerification.Click(desktop,strip.x+18+40*Array.IndexOf(choices,next),26);
   Check(pet.Actor==previous && pet.settings.Character==previous && pet.Motion2.IsExiting && pet.SwitchingCharacter,"Selection starts the outgoing actor's departure: "+previous+" to "+next);
   pet.RequestCharacterSwitch(Array.Find(choices,id=>id!=next));
   if(closeDuringExit)desktop.CloseMenu();
   pet.VerificationOwnsMotion=false;
   double deadline=pet.Now+25;
   bool sawExit=false;
   while(pet.Actor==previous && pet.Now<deadline){
    if(pet.Motion2.ClipName=="F1" && pet.Motion2.SampleTime>.25f && departing.activeInHierarchy)sawExit=true;
    yield return null;
   }
   Check(sawExit && pet.Actor==next && (!departing||!departing.activeSelf) && pet.Motion2.IsArriving && pet.Motion2.ClipName=="F2","F1 finishes before the new actor starts F2: "+previous+" to "+next);
   pet.RequestCharacterSwitch(previous);
   bool sawArrival=false;
   while(pet.SwitchingCharacter && pet.Now<deadline){
    if(pet.Motion2.IsArriving && pet.Motion2.SampleTime>.25f && pet.model.activeInHierarchy)sawArrival=true;
    yield return null;
   }
   Check(sawArrival && pet.Actor==next && pet.settings.Character==next && pet.CanSwitchCharacter,"Arrival completes with the selected actor: "+previous+" to "+next);
   pet.VerificationOwnsMotion=true;
  }
  IEnumerator VerifyColumbina(){
   yield return new WaitForSecondsRealtime(.6f);
   foreach(var frame in SwitchFromPortrait("columbina"))yield return frame;
   desktop.OpenMenu();
   yield return new WaitForEndOfFrame();
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"columbina-wardrobe-icons.png"));
   yield return new WaitForEndOfFrame();yield return null;
   foreach(int x in new[]{50,132,217})yield return OutfitVerification.Click(desktop,x,65);
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"columbina-menu.png"));
   yield return new WaitForEndOfFrame();yield return null;
   Check(pet.settings.MoonMaskOff && pet.settings.MoonCloakStage==1 && pet.settings.MoonShoesOff,"Three Columbina wardrobe controls respond to menu clicks");
   yield return OutfitVerification.Click(desktop,132,65);
   Check(pet.settings.MoonCloakStage==2,"Columbina shawl icon removes shawl");
   yield return OutfitVerification.Click(desktop,132,65);
   Check(pet.settings.MoonCloakStage==0,"Columbina cape icon restores both layers");
   foreach(int x in new[]{50,217})yield return OutfitVerification.Click(desktop,x,65);
   desktop.CloseMenu();
   var sequence=ColumbinaVerification.Run(pet,folder,Check);
   while(sequence.MoveNext())yield return sequence.Current;
  }
  IEnumerator VerifyWhaleMenu(){
   yield return new WaitForSecondsRealtime(1);
   foreach(var frame in SwitchFromPortrait("dafeiyu"))yield return frame;
   desktop.OpenMenu();
   yield return new WaitForEndOfFrame();
   Check(pet.menu.MenuTitle=="大肥鱼的小屋"&&pet.CurrentAvatar==pet.dafeiyuAvatar,"Whale portrait and menu title");
   yield return OutfitVerification.Click(desktop,229,65);
   Check(pet.settings.FishStockings,"Hosiery selector switches to garters");
   for(int step=1;step<=3;step++){
    yield return OutfitVerification.Click(desktop,52,65);
    Check(pet.settings.FishSleeveStage==step%3 && pet.settings.FishSkirtStage==0,"Coat icon cycles only the sleeves "+step);
   }
   for(int step=1;step<=3;step++){
    yield return OutfitVerification.Click(desktop,106,65);
    Check(pet.settings.FishSkirtStage==step%3 && pet.settings.FishStockings,"Skirt icon cycles apron and main skirt "+step);
   }
   yield return OutfitVerification.Click(desktop,165,65);
   yield return OutfitVerification.Click(desktop,229,65);
   Check(pet.settings.FishShoesOff&&!pet.settings.FishStockings,"Shoe icon and hosiery selector are independent");
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"whale-menu.png"));
   yield return new WaitForEndOfFrame();yield return null;
   desktop.CloseMenu();
  }
  IEnumerator VerifyCharacters(){
   yield return new WaitForSecondsRealtime(1);
   pet.VerificationOwnsMotion=true;
   Check(pet.CanSwitchCharacter&&!pet.IsKeqing,"Both characters packaged; Mint starts with existing settings");
   var mint=pet.model;var mintLibrary=pet.motionLibrary;var mintAvatar=pet.CurrentAvatar;
   var mintMaterialCount=pet.skin.sharedMaterials.Length;
   pet.Motion2.SampleForTest("M_27",(float)pet.Now,5);
   foreach(var frame in SwitchFromPortrait("keqing"))yield return frame;
   Check(pet.IsKeqing&&!mint.activeSelf&&pet.model.activeSelf,"Keqing is the sole visible model");
   Check(pet.CurrentAvatar!=mintAvatar&&pet.menu.MenuTitle=="刻晴的小屋","Keqing portrait and menu title");
   Check(pet.Gaze.Available&&pet.motionLibrary.avatar.isValid&&pet.motionLibrary.avatar.isHuman,"Keqing humanoid and gaze mappings valid");
   Check(pet.motionLibrary.clips==mintLibrary.clips&&pet.motionLibrary.mintClips.Length==7,"29 shared motions and 7 Keqing retargeted clips");
   foreach(var clip in pet.motionLibrary.mintClips){
    Check(Math.Abs(clip.length-mintLibrary.Find(clip.name).length)<.001f,"Retains clip duration for "+clip.name);
    pet.Motion2.SampleForTest(clip.name,clip.length*.4f,FullPet.PoseForClip(clip.name));
    Check(Vector3.Distance(Bone("左足").position,Bone("左ひざ").position)>.3f,"Keqing leg geometry holds in "+clip.name);
    Check(Math.Abs(Vector3.Dot(pet.Motion2.Contact.Measure(pet.Motion2.ContactWeights),pet.Motion2.ContactWeights))<.03f,"Support is aligned for "+clip.name);
   }
   string path=Path.Combine(folder,"settings-character.xml");
   pet.settings.Save(path);Check(Settings.Load(path).UseKeqing,"Keqing choice saved to disk");
   var keqing=pet.model;
   foreach(var frame in SwitchFromPortrait("lacrimosa"))yield return frame;
   Check(pet.IsLacrimosa && pet.CurrentAvatar && pet.menu.MenuTitle=="安魂曲的小屋","Lacrimosa portrait and menu");
   pet.settings.Save(path);Check(Settings.Load(path).Character=="lacrimosa","Lacrimosa choice persisted");
   Check(Math.Abs(pet.motionLibrary.fittedWSeat.length-8)<.002f,"Fitted W-seat duration "+pet.motionLibrary.fittedWSeat.length);
   foreach(string lang in new[]{"zh","ja","en"}){
    Check(CharacterChat.Persona("lacrimosa",lang).Contains("四队"),"Lacrimosa persona "+lang);
    foreach(var topic in LacrimosaDialogue.Topics)
     Check(topic.Opening.In(lang).Length>0 && topic.Turns.Length>=2 && topic.AlternateTurns.Length>=2,"Lacrimosa dialogue "+lang+"/"+topic.Id);
   }
   desktop.OpenMenu();
   yield return new WaitForEndOfFrame();
   ScreenCapture.CaptureScreenshot(Path.Combine(folder,"lacrimosa-menu.png"));
   yield return null;
   desktop.CloseMenu();
   foreach(var frame in SwitchFromPortrait("mint",true))yield return frame;
   Check(pet.Actor=="mint"&&(!keqing||!keqing.activeSelf)&&pet.model==mint&&pet.CurrentAvatar==mintAvatar,"Switch back restores Mint and its portrait");
   yield return null;
   foreach(var material in pet.skin.sharedMaterials)if(!material)throw new Exception("Switch back lost a Mint material");
   Check(pet.skin.sharedMaterials.Length==mintMaterialCount,"Mint materials remain available after a round trip");
   pet.settings.Save(path);Check(!Settings.Load(path).UseKeqing,"Mint choice saved to disk");
   foreach(var target in new[]{"lacrimosa","keqing","mint"})
    foreach(var frame in SwitchFromPortrait(target))yield return frame;
   desktop.CloseMenu();
  }
  IEnumerator Run(){
   yield return new WaitForSecondsRealtime(2);
   Check(Application.version==FullPet.ReleaseVersion,"Shipping version "+FullPet.ReleaseVersion);Check(pet.motionLibrary.clips.Length==29,"29 reference humanoid clips packaged");
   Check(pet.motionLibrary.avatar.isValid&&pet.motionLibrary.avatar.isHuman,"Valid Mint humanoid mapping");
   Check(pet.Motion2.Rig.TailBoneCount==9,"Nine independent Mint tail segments");Check(pet.Motion2.Rig.SecondaryBoneCount>60,"Hair and garment secondary chains present");
   Check(pet.motionLibrary.mintClips.Length==7,"Original two sitting poses, side-lying and four authored transitions retained");Check(pet.Motion2.Rig.ChestSpringCount==2,"Two supported chest bones have bounded inertial springs");
   Check(desktop.MouseInput!=null&&desktop.MouseInput.Installed,"Desktop mouse hook installed");Check(desktop.MouseInput.ThreadId!=DesktopMouseInput.GetCurrentThreadId(),"Input thread separate from render thread");
   uint refresh=Native.DisplayRefresh();Check(refresh>0,"Windows refresh is readable: "+refresh+" Hz");
   Check(Screen.fullScreenMode==FullScreenMode.Windowed,"Saved fullscreen preference cannot override desktop window mode");
   Check(Native.GetWindowRect(desktop.Handle,out var actualWindow)&&actualWindow.Width==desktop.WindowBounds.Width&&actualWindow.Height==desktop.WindowBounds.Height&&actualWindow.Left==desktop.WindowBounds.Left&&actualWindow.Top==desktop.WindowBounds.Top,"Native desktop window matches its local character bounds");
   foreach(int fps in new[]{15,30,60}){pet.SetFps(fps);yield return new WaitForSecondsRealtime(.15f);double latency=desktop.MouseInput.ProbeWhileRendererSleeps(250);Check(latency<100,"Input pump responds during 250 ms render stall at "+fps+" FPS: "+latency.ToString("F3")+" ms");Check(Native.DisplayRefresh()==refresh,"Monitor refresh unchanged at "+fps+" FPS");}pet.SetFps(60);
   pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=60;
   foreach(var clip in pet.motionLibrary.clips){
    Check(clip.humanMotion&&clip.length>0,"Playable humanoid motion "+clip.name);
    foreach(float phase in new[]{.03f,.3f,.65f,.94f}){
     pet.Motion2.SampleForTest(clip.name,clip.length*phase,FullPet.PoseForClip(clip.name));
     foreach(var t in pet.model.GetComponentsInChildren<Transform>()){var p=t.position;CheckFinite(p,clip.name+"/"+t.name);}
     Check(Vector3.Distance(Bone("左足").position,Bone("左ひざ").position)>.2f&&Vector3.Distance(Bone("左足").position,Bone("左ひざ").position)<.6f,"Leg segment keeps its length: "+clip.name+"/"+phase);
    }
   }
   pet.Motion2.SampleForTest("B5",.1f,2);Vector3 left=Bone("左足首").position,right=Bone("右足首").position;Quaternion tail=Bone("Bn_m_tail_006").localRotation;
   pet.Motion2.SampleForTest("B5",1.35f,2);Check(Vector3.Distance(left,Bone("左足首").position)>.1f&&Vector3.Distance(right,Bone("右足首").position)>.1f,"Both legs swing through the original lying cycle");Check(Quaternion.Angle(tail,Bone("Bn_m_tail_006").localRotation)>1,"Tail continues moving while lying");
   pet.Motion2.SampleForTest("A3",.2f,0);tail=Bone("Bn_m_tail_003").localRotation;pet.Motion2.Evaluate(1.8,1f/60,Vector2.zero);Check(Quaternion.Angle(tail,Bone("Bn_m_tail_003").localRotation)>1,"Tail continues moving while standing");
   foreach(float phase in new[]{0f,.2f,.4f,.6f,.8f}){pet.Motion2.SampleForTest("B5",phase*2.5f,2);foreach(string side in new[]{"左","右"}){var calf=Bone(side+"足首").position-Bone(side+"ひざ").position;var instep=Bone(side+"つま先").position-Bone(side+"足首").position;Check(Vector3.Angle(calf,instep)<12,"Lying instep follows calf: "+side+" phase "+phase);}}
   foreach(var legacy in pet.motionLibrary.mintClips){pet.Motion2.SampleForTest(legacy.name,.7f,FullPet.PoseForClip(legacy.name));foreach(var t in pet.model.GetComponentsInChildren<Transform>())CheckFinite(t.position,legacy.name+"/"+t.name);Check(Vector3.Distance(Bone("左足").position,Bone("左ひざ").position)>.3f,"Original clip retains leg geometry: "+legacy.name);}
   // SupportVerification also checks all standing and seated routes, in a single pass.
   double now=3;
   pet.Motion2.SampleForTest("M_00",.2f,3);left=Bone("左足首D").position;pet.Motion2.SampleForTest("M_08",.2f,4);Check(Vector3.Distance(left,Bone("左足首D").position)>.025f,"Both original leg-swing styles remain distinct");
   pet.Motion2.SampleForTest("M_27",.2f,5);tail=Bone("Bn_m_tail_006").localRotation;pet.Motion2.Evaluate(1.6,1f/60,Vector2.zero);Check(Quaternion.Angle(tail,Bone("Bn_m_tail_006").localRotation)>1,"Tail remains independent in the original side-lying pose");
   pet.Motion2.SampleForTest("A3",.2f,0);pet.Motion2.Tick(now,true);float deflection=0;for(int f=0;f<90;f++){pet.Motion2.Evaluate(now+f/60.0,1f/60,new Vector2(900,600));deflection=Mathf.Max(deflection,pet.Motion2.Rig.ChestDeflection);}Check(deflection>20&&deflection<=28.001f,"Chest response is visibly stronger and stays within twenty-eight degrees: "+deflection.ToString("F2"));pet.Motion2.Tick(now+1.6,false);for(int f=0;f<360;f++){double at=now+1.6+f/60.0;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);}Check(pet.Motion2.Rig.ChestDeflection<3,"Soft chest springs settle after pickup release: "+pet.Motion2.Rig.ChestDeflection.ToString("F2"));now+=8;
   Check(pet.Motion2.Rig.ExpressionChannelCount==5,"Five supported playful expression channels");pet.Motion2.SampleForTest("A3",1.3f,0);
   Check(FaceWeight("口角上げ")>35,"Idle mouth corners retain a visible smile");pet.Motion2.Evaluate(12.75,1f/60,Vector2.zero);Check(FaceWeight("ぺろっ")>25,"Brief cheeky tongue expression appears in the idle cycle");
   pet.Motion2.SampleForTest("M_00",1.3f,3);Check(FaceWeight("笑い")<1&&FaceWeight("まばたき")==0&&FaceWeight("にこり")>=75,"Default eyes remain fully open with gentle brows");
   pet.Motion2.Evaluate(2.205,1f/60,Vector2.zero);Check(FaceWeight("まばたき")>99&&FaceWeight("笑い")<1,"Blink fully closes without stacking conflicting eyelids");pet.Motion2.Evaluate(2.6,1f/60,Vector2.zero);Check(FaceWeight("まばたき")==0&&FaceWeight("笑い")<1,"Blink returns to fully open eyes");
   pet.Motion2.Evaluate(12.75,1f/60,Vector2.zero);Check(FaceWeight("笑い")>85,"Squinting smile appears briefly as one expression");pet.Motion2.Evaluate(14.5,1f/60,Vector2.zero);Check(FaceWeight("笑い")<1,"Squinting smile ends and restores open eyes");
   pet.Motion2.Evaluate(6.705,1f/60,Vector2.zero);Check(FaceWeight("まばたき")>99,"First blink of double blink");pet.Motion2.Evaluate(7.025,1f/60,Vector2.zero);Check(FaceWeight("まばたき")>99,"Second blink of double blink");
   Check(pet.Motion2.Rig.EarBoneCount==8,"Both ears and tufts have independent motion");pet.Motion2.Evaluate(4.7,1f/60,Vector2.zero);var ear=Bone("Bn_l_ear_001").localRotation;pet.Motion2.Evaluate(5.05,1f/60,Vector2.zero);Check(Quaternion.Angle(ear,Bone("Bn_l_ear_001").localRotation)>5,"Ear twitch is visible and bounded");
   foreach(var name in TestClips){pet.Motion2.SampleForTest(name,1,FullPet.PoseForClip(name));Check(pet.Motion2.Rig.FrontHairDeflection<3,"Bangs retain their authored silhouette in "+name);}
   for(int origin=0;origin<MotionLibraryV2.PoseCount;origin++){
    pet.Motion2.SampleForTest(TestClips[origin],.2f,origin);now+=3;pet.Motion2.Tick(now,true);bool fits=true;
    for(int frame=0;frame<=90;frame++){pet.Motion2.Evaluate(now+frame/60.0,1f/60,new Vector2(900,400));pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,700,500),new Vector2(origin%2==0?-7000:7000,-7000),true,1f/60);foreach(string name in new[]{"頭","左手首","右手首"}){Vector3 point=Bone(name).position+Vector3.up*(name=="頭"?.24f:.13f);Vector3 view=pet.modelCamera.WorldToViewportPoint(point);fits&=view.x>.01f&&view.x<.99f&&view.y>.01f&&view.y<.99f&&view.z>0;}}
    Check(fits,"Head and raised hands fit the pickup viewport from pose "+origin);Check(FaceWeight("ぺろっ")>35,"Pickup has a playful expression from pose "+origin);
    int releaseFrames=origin==MotionLibraryV2.WSeatPose?720:MotionLibraryV2.IsCrossSeat(origin)?(origin==MotionLibraryV2.SideCrossSeatPose?480:240):45;
    pet.Motion2.Tick(now+1.6,false);fits=true;for(int frame=0;frame<=releaseFrames;frame++){double at=now+1.6+frame/60.0;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,700,500),new Vector2(origin%2==0?-7000:7000,-7000),true,1f/60);Vector3 view=pet.modelCamera.WorldToViewportPoint(Bone("頭").position+Vector3.up*.2f);fits&=view.y>.01f&&view.y<.99f;}Check(fits,"Head stays visible while tracking and settling back to pose "+origin);
    Check(!pet.Motion2.Busy&&pet.Motion2.Pose==origin,"Grab release returns to selected rest pose "+origin);now+=1.6+releaseFrames/60.0;
   }
   pet.Motion2.Tick(now,true);pet.Motion2.Evaluate(now+.3,1f/60,new Vector2(600,0));Check(pet.Motion2.ClipName=="C2","Dragging uses picked-up animation");pet.Motion2.Tick(now+.4,false);
   int restTarget=pet.Motion2.DesiredPose;
   for(int frame=0;frame<=480&&pet.Motion2.Busy;frame++){double at=now+.4+frame/60.0;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);}
   Check(!pet.Motion2.Busy&&pet.Motion2.Pose==restTarget,"Release settles back to the selected idle pose");
   VerifyGrabsAndStanding();
   var timer=new ActionSchedule();timer.Configure(true,20,0);Check(!timer.IsDue(19.99)&&timer.IsDue(20),"Action interval exact boundary");timer.Restart(25);Check(!timer.IsDue(44.99)&&timer.IsDue(45),"Interval restarts after completion");
   Check(!pet.menu.ApplyInterval(false,"0")&&!pet.menu.ApplyInterval(true,"1000")&&!pet.menu.ApplyInterval(false,"x"),"Invalid intervals rejected");Check(pet.menu.ApplyInterval(false,"17")&&pet.settings.AutoIntervalSeconds==17,"Action interval is editable");Check(pet.menu.ApplyInterval(true,"83")&&pet.settings.RelocateMinutes==83,"Relocation interval is editable");
   var settings=new Settings{Posture=2,UiLanguage="zh",AutoIntervalSeconds=17,RelocateMinutes=83,AutoActions=true,AutoRelocate=true,FrameRate=60,Size=321,X=901,Y=804,QuietMode=true,LockPosition=true,GraphicsQuality=2,AntiAliasing=8,SupportedPosture=4};string path=Path.Combine(folder,"settings-v2.xml");settings.Save(path);var loaded=Settings.Load(path);Check(loaded.Posture==2&&loaded.AutoIntervalSeconds==17&&loaded.RelocateMinutes==83&&loaded.Size==321&&loaded.X==901&&loaded.FrameRate==60&&loaded.QuietMode&&loaded.LockPosition,"V2 settings persist without losing size, timing or preferences");Check(loaded.GraphicsQuality==2&&loaded.AntiAliasing==8&&loaded.SupportedPosture==4,"Display quality, AA and supported pose survive restart");
   settings.MouseTracking=false;settings.Save(path);Check(!Settings.Load(path).MouseTracking,"Mouse gaze OFF survives restart");settings.MouseTracking=true;settings.Save(path);Check(Settings.Load(path).MouseTracking,"Mouse gaze ON survives restart");
   File.WriteAllText(path,"<mint posture=\"recline\" size=\"437.1\" x=\"1829\" y=\"1368\" language=\"zh\" autoSeconds=\"20\" fps=\"30\" />");loaded=Settings.Load(path);Check(loaded.Posture==5&&loaded.Size==437.1&&loaded.FrameRate==30,"V1 side-lying settings migrate to the same pose without reset");
   Check(loaded.GraphicsQuality==1&&loaded.AntiAliasing==4&&loaded.SupportedPosture==5,"Older settings migrate to Middle / 4x and retain the previous supported pose");
   Check(loaded.MouseTracking,"Existing settings enable mouse gaze on upgrade");
   pet.SetActions(false,17);pet.SetRelocation(false,83);pet.SetQuiet(true);
   pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=60;yield return new WaitForSecondsRealtime(.5f);
   Check((Native.GetWindowLong(desktop.Handle,-20)&0x80000)!=0,"Layered alpha window retained");Check(!pet.Hit(.01,.01)&&!pet.Hit(.99,.99),"Transparent corners pass input through");
   int solid=0;for(int x=1;x<40;x++)for(int y=1;y<20;y++)if(pet.Hit(x/40.0,y/20.0))solid++;Check(solid>15&&solid<300,"Mouse hits follow character silhouette");
   desktop.Resize(300);yield return new WaitForSecondsRealtime(.7f);Check(Math.Abs(desktop.PetBounds.Height-300*desktop.Dpi)<2,"Smooth zoom reaches its size target");Check(pet.Picture.height>=desktop.PetBounds.Height,"Render size follows zoom");
   desktop.Wheel(120,false);yield return new WaitForSecondsRealtime(.7f);Check(Math.Abs(desktop.Size-330)<.1,"Wheel zoom target is correct");
   int previousPixels=0;for(int quality=0;quality<3;quality++){pet.SetGraphicsQuality(quality);yield return new WaitForSecondsRealtime(.2f);int pixels=pet.Picture.width*pet.Picture.height;Check(pixels>previousPixels,"Quality increases the actual render resolution: "+quality+" = "+pet.Picture.width+"x"+pet.Picture.height);previousPixels=pixels;}
   foreach(int samples in new[]{0,2,4,8}){pet.SetAntiAliasing(samples);yield return new WaitForSecondsRealtime(.2f);var descriptor=pet.Picture.descriptor;descriptor.msaaSamples=Mathf.Max(1,samples);Check(pet.Picture.antiAliasing==SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor),"AA setting changes the actual render target: "+samples);Check(pet.modelCamera.allowMSAA==(pet.Picture.antiAliasing>1),"Camera MSAA follows the target");Check(!pet.Hit(.01,.01)&&!pet.Hit(.99,.99),"AA leaves transparent corners click-through: "+samples);}
   pet.SetGraphicsQuality(1);pet.SetAntiAliasing(4);
   var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);desktop.MoveSeat(monitor.Work.Left+monitor.Work.Width*.5,monitor.Work.Top+monitor.Work.Height*.5);pet.ApplySupportPolicy();Check(!desktop.CanRest&&pet.Motion2.DesiredPose==0,"Free placement forces standing even in Quiet mode");
   for(int requested=1;requested<MotionLibraryV2.PoseCount;requested++){pet.ChoosePose(requested);Check(pet.Motion2.DesiredPose==0,"Unsupported desktop rejects seated/lying pose "+requested);}
   desktop.Dock(false);pet.ApplySupportPolicy();Check(desktop.CanRest&&pet.Motion2.DesiredPose==pet.settings.SupportedPosture,"Taskbar docking restores a supported pose");pet.ChoosePose(5);Check(pet.Motion2.DesiredPose==5,"Side-lying remains available on a support");desktop.MoveSeat(monitor.Work.Left+monitor.Work.Width*.5,monitor.Work.Top+monitor.Work.Height*.5);pet.ApplySupportPolicy();Check(pet.Motion2.DesiredPose==0&&pet.settings.SupportedPosture==5,"Leaving a support stands up and remembers the rest pose");desktop.Dock(false);pet.ApplySupportPolicy();Check(pet.Motion2.DesiredPose==5,"Re-docking restores the remembered side-lying pose");
   var surfaceRect=new Native.Rect{Left=monitor.Work.Left+monitor.Work.Width/4,Top=monitor.Work.Top+monitor.Work.Height/2,Right=monitor.Work.Left+monitor.Work.Width*3/4,Bottom=monitor.Work.Top+monitor.Work.Height*3/4};
   using(var support=new TransparencyProof(surfaceRect,new Color32(208,225,228,255),true)){
    Native.Rect surface=default;
    bool exposed=false;
    double deadline=pet.Now+2;
    do{
     support.Raise(desktop.Handle);Native.DwmFlush();
     if(Native.Usable(support.Handle,desktop.Handle,out surface)){
      var edge=Native.FindSeat(Native.Windows(desktop.Handle),(surface.Left+surface.Right)*.5,surface.Top,desktop.WindowSnapRadius,desktop.Size*desktop.Dpi*.42);
      exposed=edge!=null&&edge.Handle==support.Handle;
     }
     if(!exposed)yield return null;
    }while(!exposed&&pet.Now<deadline);
    Check(exposed,"Test support has an exposed top edge before docking");
    desktop.MoveSeat((surface.Left+surface.Right)*.5,surface.Top);pet.ApplySupportPolicy();desktop.Snap();pet.ApplySupportPolicy();Check(desktop.OnWindow&&desktop.CanRest&&pet.Motion2.DesiredPose==5,"Real window-top docking enables the remembered rest pose");
    var before=desktop.PetBounds;Native.GetWindowRect(support.Handle,out var frame);Native.SetWindowPos(support.Handle,IntPtr.Zero,frame.Left+35,frame.Top+30,0,0,0x1|0x4|0x10);desktop.Follow();Check(Math.Abs(desktop.PetBounds.Left-before.Left-35)<=2&&Math.Abs(desktop.PetBounds.Top-before.Top-30)<=2,"Resting character follows the moving support window");
   }
   desktop.Follow();pet.ApplySupportPolicy();Check(!desktop.OnWindow&&desktop.CanRest,"Closed support window falls back to the taskbar");
   VerifyMouseGaze();
   var supports=SupportVerification.Run(pet,desktop,Check);while(supports.MoveNext())yield return supports.Current;
   var dynamics=SecondaryMotionVerification.Run(pet,desktop,folder,Check);while(dynamics.MoveNext())yield return dynamics.Current;
   var roaming=RoamingVerification.Run(pet,desktop,folder,Check);while(roaming.MoveNext())yield return roaming.Current;
   var menus=MenuVerification.Run(pet,desktop,folder,Check);while(menus.MoveNext())yield return menus.Current;
   foreach(string language in new[]{"zh","ja","en"}){
    pet.SetLanguage(language);desktop.OpenMenu();pet.menu.SelectSection("Actions");yield return new WaitForSecondsRealtime(.2f);Check(pet.menu.Section=="Intervals","Only the interval panel is available: "+language);yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,"intervals-"+language+".png"));yield return null;desktop.CloseMenu();
    yield return new WaitForSecondsRealtime(.5f);
    var bounds=desktop.PetBounds;
    var envelope=desktop.WindowBounds;var draw=desktop.PetGuiRect;
    Check(Screen.fullScreenMode==FullScreenMode.Windowed&&Screen.width==envelope.Width&&Screen.height==envelope.Height&&draw.width==bounds.Width&&draw.height==bounds.Height,"Closing menu restores matching native surface and character drawing dimensions: "+language);
    Check(Native.GetWindowRect(desktop.Handle,out var closedWindow)&&closedWindow.Left==envelope.Left&&closedWindow.Top==envelope.Top&&closedWindow.Width==envelope.Width&&closedWindow.Height==envelope.Height&&closedWindow.Left+draw.x==bounds.Left&&closedWindow.Top+draw.y==bounds.Top,"Closing menu aligns the character crop within its stable native window: "+language);
    int hitCount=0;for(int x=1;x<40;x++)for(int y=1;y<20;y++)if(desktop.HitScreen(bounds.Left+bounds.Width*x/40,bounds.Top+bounds.Height*y/20))hitCount++;
    Check(hitCount>15&&!desktop.HitScreen(bounds.Left+1,bounds.Top+1),"Character remains hittable and empty corners pass through after menu closes: "+language);
   }
   desktop.OpenMenuAt(new Native.Point(-30000,-30000));Check(desktop.MenuBounds.Left>=desktop.WindowBounds.Left&&desktop.MenuBounds.Right<=desktop.WindowBounds.Right,"Menu stays within its local transparent window");desktop.CloseMenu();
   pet.Motion2.SampleForTest("B5",.5f,2);pet.Motion2.Exit(100);Check(!pet.Motion2.ExitFinished,"Exit first sits up from lying");pet.Motion2.Tick(101.3,false);pet.Motion2.Evaluate(101.3,1f/60,Vector2.zero);Check(pet.Motion2.ClipName=="F1","Exit continues directly from sitting into departure");pet.Motion2.Tick(102.2,false);Check(pet.Motion2.ClipName=="F1","Exit plays the original departure motion");pet.Motion2.Evaluate(103.28,1f/60,Vector2.zero);Check(Bone("頭").position.y<-.2f,"Departure reaches below the support edge before quitting");pet.Motion2.Tick(103.31,false);Check(pet.Motion2.ExitFinished,"Quit follows the original 2-second exit policy without a reset frame");
  }
  IEnumerator VerifyStandingGestures(){
   yield return null;pet.VerificationOwnsMotion=true;pet.settings.QuietMode=false;
   Check(Application.version==FullPet.ReleaseVersion,"Standing gestures in shipping player "+Application.version);
   foreach(string actor in new[]{"mint","keqing","lacrimosa"}){
    pet.SelectCharacter(actor);var motion=pet.Motion2;motion.SampleForTest("A2",.3f,0);
    string last=null;
    for(int cycle=0;cycle<2;cycle++){
     var seen=new HashSet<string>();
     for(int j=0;j<7;j++){
      double start=pet.Now;
      if((cycle+j)%2==0)pet.PlayRandomInteraction();else pet.PlayChatGesture(start);
      string move=motion.ClipName;Check(motion.Busy&&motion.Pose==0&&seen.Add(move)&&move!=last,actor+" standing pool "+cycle+"/"+j+" "+move);last=move;
      var clip=pet.motionLibrary.Find(move);float duration=clip.length;
      if(MotionLibraryV2.IsPortraitGesture(move)){
       Check(!clip.isLooping&&Mathf.Abs(duration-4)<.01f,actor+" one-shot "+move);
       string support=move==MotionLibraryV2.LeanIn?"右":"左";string free=support=="右"?"左":"右";
       Vector3 plant=default;float slip=0;
       for(int frame=1;frame<120;frame++){
        var at=start+frame/30.0;motion.Tick(at,false);motion.Evaluate(at,1f/30,Vector2.zero);pet.UpdateCamera();
        if(frame==15)plant=Bone(support+"足首").position;
        if(frame>15)slip=Mathf.Max(slip,(Bone(support+"足首").position-plant).magnitude);
        if(frame==62){
         var delta=Bone(free+"足首").position.y-Bone(support+"足首").position.y;
         Check(move==MotionLibraryV2.LeanIn?Mathf.Abs(delta)<.015f:delta>.18f,actor+" foot contact "+move);
         foreach(string b in new[]{"頭","左手首","右手首","左足首","右足首"}){
          var point=pet.modelCamera.WorldToViewportPoint(Bone(b).position);
          Check(point.x>.005f&&point.x<.995f&&point.y>.005f&&point.y<.995f,actor+" visible "+move+" "+b);
         }
        }
       }
       Check(slip<.012f,actor+" planted ankle "+move+" "+slip);
      }
      motion.Tick(start+duration+.05,false);motion.Evaluate(start+duration+.05,.033f,Vector2.zero);
      motion.Tick(start+duration+.65,false);motion.Evaluate(start+duration+.65,.033f,Vector2.zero);
      Check(!motion.Busy&&motion.ClipName=="A2",actor+" restores selected idle "+move);
     }
     Check(seen.SetEquals(new[]{"A5","D1","E1","H1",MotionLibraryV2.HandBehindHead,MotionLibraryV2.LeanIn,MotionLibraryV2.ShoulderLook}),actor+" complete equal cycle "+cycle);
    }
   }
  }
  void VerifyGrabsAndStanding(){
   double now=3000;
   for(int origin=0;origin<TestClips.Length;origin++)foreach(var kind in new[]{GrabKind.Head,GrabKind.Body}){
    pet.Motion2.SampleForTest(TestClips[origin],1.3f,origin);pet.UpdateCamera();
    var headPoint=pet.modelCamera.WorldToViewportPoint(pet.GrabRegions.HeadCenter);
    Check(pet.GrabRegions.Pick(pet.modelCamera,headPoint)==GrabKind.Head,"Head hit follows the actual pose "+origin);
    foreach(string bone in new[]{"腰","上半身2","左ひざ","右足首"})Check(pet.GrabRegions.Pick(pet.modelCamera,pet.modelCamera.WorldToViewportPoint(Bone(bone).position))==GrabKind.Body,"Body hit remains separate: "+origin+"/"+bone);
    pet.Motion2.Tick(now,true,kind);Check(pet.Motion2.ClipName==(kind==GrabKind.Head?"C2":"C1"),"Selected grab starts the matching reference animation: "+kind+"/"+origin);
    bool fits=true;float maximumJump=0;Quaternion previous=Bone("腰").rotation;Vector3 wrist=Vector3.zero;bool distinct=false;
    for(int frame=0;frame<150;frame++){
     double at=now+frame/60.0;pet.Motion2.Tick(at,true,kind==GrabKind.Head?GrabKind.Body:GrabKind.Head);
     pet.Motion2.Evaluate(at,1f/60,new Vector2(Mathf.Sin(frame*.08f)*700,300));pet.UpdateCamera();
     pet.Gaze.Apply(pet.modelCamera,new Rect(-1000,200,700,500),new Vector2(-5000,-5000),true,1f/60,pet.Motion2.HeadFollowWeight);pet.Motion2.Rig.RefreshHeadClearance();
     maximumJump=Mathf.Max(maximumJump,Quaternion.Angle(previous,Bone("腰").rotation));previous=Bone("腰").rotation;
     foreach(string bone in new[]{"頭","左手首","右手首","左足首","右足首","Bn_m_tail_009"}){
      var point=Bone(bone).position+(bone=="頭"?Vector3.up*.23f:Vector3.zero);var view=pet.modelCamera.WorldToViewportPoint(point);fits&=view.x>.005f&&view.x<.995f&&view.y>.005f&&view.y<.995f;
     }
     if(frame==60)wrist=Bone("左手首").position;if(frame==120)distinct=Vector3.Distance(wrist,Bone("左手首").position)>.005f;
    }
    Check(pet.Motion2.DragKind==kind&&pet.Motion2.ClipName==(kind==GrabKind.Head?"C2":"C1"),"Grab kind stays locked until release: "+kind+"/"+origin);
    Check(fits,"Both grab styles retain the whole character viewport: "+kind+"/"+origin);
    Check(maximumJump<35,"Grab blend has no torso snap: "+kind+"/"+origin+" = "+maximumJump.ToString("F2"));
    Check(distinct,"Grab animation continues its loop: "+kind+"/"+origin);
    pet.Motion2.ChangePose(0,now+2.5);pet.Motion2.Tick(now+2.5,false,kind);
    for(int frame=0;frame<75;frame++){double at=now+2.5+frame/60.0;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);}
    Check(!pet.Motion2.Busy&&pet.Motion2.Pose==0,"Free release returns to standing: "+kind+"/"+origin);now+=5;
   }
   pet.Motion2.SampleForTest("A3",.2f,0);var visited=new HashSet<string>();string previousIdle=pet.Motion2.StandingIdle;
   for(int n=0;n<8;n++){
    Check(pet.Motion2.ChangeStandingIdle(now),"Standing cycle accepts idle change "+n);Check(pet.Motion2.ClipName!=previousIdle,"Standing cycle avoids adjacent repetition "+n);previousIdle=pet.Motion2.ClipName;visited.Add(previousIdle);
    bool fits=true;for(int frame=0;frame<=60;frame++){double at=now+frame/60.0;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);pet.UpdateCamera();var view=pet.modelCamera.WorldToViewportPoint(Bone("頭").position+Vector3.up*.23f);fits&=view.y<.995f&&view.y>.005f;}
    Check(fits&&!pet.Motion2.Busy&&pet.Motion2.Pose==0,"Standing variant blends and stays standing "+previousIdle);now+=2;
   }
   Check(visited.SetEquals(new[]{"A1","A2","A3","A4"}),"All four original standing variants are reachable");
   string retained=pet.Motion2.StandingIdle;var actions=new HashSet<string>();
   for(int n=0;n<24;n++){
    Check(pet.Motion2.RandomAction(now),"Standing interaction starts "+n);string action=pet.Motion2.ClipName;actions.Add(action);float duration=pet.motionLibrary.Find(action).length;bool fits=true;
    for(int frame=0;frame<=60;frame++){double at=now+duration*frame/60;pet.Motion2.Evaluate(at,1f/60,Vector2.zero);pet.UpdateCamera();foreach(string bone in new[]{"頭","左手首","右手首"}){var view=pet.modelCamera.WorldToViewportPoint(Bone(bone).position+Vector3.up*.15f);fits&=view.y>.005f&&view.y<.995f;}}
    Check(fits,"Standing gesture remains fully visible: "+action);now+=duration;pet.Motion2.Tick(now,false);pet.Motion2.Evaluate(now,.016f,Vector2.zero);now+=.5;pet.Motion2.Tick(now,false);pet.Motion2.Evaluate(now,.016f,Vector2.zero);
    Check(!pet.Motion2.Busy&&pet.Motion2.ClipName==retained,"Interaction returns to the selected standing variant: "+action);now+=1;
   }
   Check(actions.SetEquals(new[]{"A5","D1","E1","H1",MotionLibraryV2.HandBehindHead,MotionLibraryV2.LeanIn,MotionLibraryV2.ShoulderLook}),"All seven standing gestures are reachable");
   foreach(float phase in new[]{0f,.1f,.25f,.5f,.75f,.99f}){pet.Motion2.SampleForTest("H1",pet.motionLibrary.Find("H1").length*phase,0);float floor=Mathf.Min(Bone("左つま先").position.y,Bone("右つま先").position.y);Check(Mathf.Abs(floor-.025f)<.005f,"Adapted H1 stays on the standing floor at "+phase+": "+floor.ToString("F4"));bool standing=true;foreach(string side in new[]{"左","右"})standing&=Vector3.Angle(Bone(side+"ひざ").position-Bone(side+"足").position,Bone(side+"足首").position-Bone(side+"ひざ").position)<50;Check(standing,"H1 retains standing legs instead of the original alarm crouch at "+phase);}
   pet.Motion2.SampleForTest("A3",.2f,0);
  }
  void VerifyMouseGaze(){
   Check(pet.Gaze.Available&&pet.Gaze.NeckAvailable,"Neck, head and both eye bones are available for cursor tracking");Check(desktop.PointerAvailable,"Cursor is available from the existing desktop input path");
   var bounds=new Rect(-1800,320,700,500);var sample=MouseGaze.ScreenToViewport(bounds,new Vector2(-1450,445));Check(Vector2.Distance(sample,new Vector2(.5f,.75f))<.00001f,"Negative monitor origins and top-down cursor Y map correctly");
   sample=MouseGaze.ScreenToViewport(new Rect(-2700,480,1050,750),new Vector2(-2175,667.5f));Check(Vector2.Distance(sample,new Vector2(.5f,.75f))<.00001f,"Gaze projection stays consistent at 150 percent desktop scale");
   var offsets=new[]{Vector2.left*2500,Vector2.right*2500,Vector2.up*2500,Vector2.down*2500};
   foreach(var pose in TestClips)foreach(var offset in offsets){
    Vector3 baseline=Vector3.zero,headDirection=Vector3.zero;float separation=0;Quaternion baseEye=Quaternion.identity,headRest=Quaternion.identity,neckRest=Quaternion.identity;
    for(int frame=0;frame<60;frame++){
     pet.Motion2.SampleForTest(pose,1.3f,FullPet.PoseForClip(pose));pet.UpdateCamera();baseline=(pet.Gaze.LeftDirection+pet.Gaze.RightDirection)*.5f;separation=Vector3.Angle(pet.Gaze.LeftDirection,pet.Gaze.RightDirection);baseEye=Bone("左目").rotation;
     headDirection=pet.Gaze.HeadDirection;headRest=Bone("頭").localRotation;neckRest=Bone("首").localRotation;
     var view=pet.modelCamera.WorldToViewportPoint(pet.Gaze.Center);var pointer=new Vector2(bounds.x+view.x*bounds.width,bounds.y+(1-view.y)*bounds.height)+offset;
     pet.ApplyMouseGaze(bounds,pointer,true,1f/60);
    }
    if(MotionLibraryV2.IsCrossSeat(pose)||pose==MotionLibraryV2.WSeatClip){
     var lens=pet.modelCamera.transform.position;
     var facing=(lens-pet.Gaze.Center).normalized;
     var sight=(pet.Gaze.LeftDirection+pet.Gaze.RightDirection).normalized;
     var seatedDelta=sight-facing;
     var screenDelta=new Vector2(Vector3.Dot(seatedDelta,pet.modelCamera.transform.right),-Vector3.Dot(seatedDelta,pet.modelCamera.transform.up));
     Check(Vector2.Dot(screenDelta,offset.normalized)>.07f,"Seated eyes follow a distant cursor in screen space: "+pose+"/"+offset.normalized);
     var eyes=pet.Gaze.Angles;var head=pet.Gaze.HeadAngles;
     Check(Mathf.Abs(eyes.x)<=12.1f&&eyes.y>=-8.1f&&eyes.y<=7.1f&&Mathf.Abs(head.x)<=12.1f&&head.y>=-8.1f&&head.y<=7.1f,
         "Seated head and eye offsets stay within their tracking limits: "+pose+"/"+offset.normalized);
     pet.SetMouseTracking(false);
     for(int frame=0;frame<120;frame++){
      pet.Motion2.Evaluate(1.3f,1f/60,Vector2.zero);pet.UpdateCamera();
      pet.ApplyMouseGaze(bounds,bounds.center+offset,pet.settings.MouseTracking,1f/60);
     }
     lens=pet.modelCamera.transform.position;
     float error=Mathf.Max(Vector3.Angle(pet.Gaze.LeftDirection,lens-Bone("左目").position),Vector3.Angle(pet.Gaze.RightDirection,lens-Bone("右目").position));
     Check(error<2&&pet.Gaze.HeadAngles.magnitude<.05f,"Turning seated tracking off returns both eyes to the camera and relaxes the neck: "+pose+"/"+offset.normalized);
     pet.SetMouseTracking(true);
     continue;
    }
    Vector3 delta=(pet.Gaze.LeftDirection+pet.Gaze.RightDirection)*.5f-baseline;var projected=new Vector2(Vector3.Dot(delta,pet.modelCamera.transform.right),-Vector3.Dot(delta,pet.modelCamera.transform.up));
    Check(Vector2.Dot(projected,offset.normalized)>.015f,"Eyes move toward the cursor in "+pose+" direction "+offset.normalized);
    Check(Mathf.Abs(pet.Gaze.Angles.x)<=18.01f&&pet.Gaze.Angles.y>=-12.01f&&pet.Gaze.Angles.y<=10.01f&&Quaternion.Angle(baseEye,Bone("左目").rotation)<50,"Combined head and eye rotation stays within natural limits: "+pose+"/"+offset.normalized+" head="+pet.Gaze.HeadAngles+" eyes="+pet.Gaze.Angles+" total="+Quaternion.Angle(baseEye,Bone("左目").rotation));
    Vector3 headDelta=pet.Gaze.HeadDirection-headDirection;var headProjected=new Vector2(Vector3.Dot(headDelta,pet.modelCamera.transform.right),-Vector3.Dot(headDelta,pet.modelCamera.transform.up));
    Check(Vector2.Dot(headProjected,offset.normalized)>.02f&&Quaternion.Angle(headRest,Bone("頭").localRotation)>1&&Quaternion.Angle(neckRest,Bone("首").localRotation)>.7f,"Head and neck visibly turn toward the cursor: "+pose+"/"+offset.normalized);
    Check(Mathf.Abs(pet.Gaze.HeadAngles.x)<=24*pet.Motion2.HeadFollowWeight+.01f&&Mathf.Abs(pet.Gaze.HeadAngles.y)<=16*pet.Motion2.HeadFollowWeight+.01f,"Head rotation obeys posture-specific limits: "+pose+"/"+offset.normalized);
    Check(Vector3.Angle(pet.Gaze.LeftDirection,pet.Gaze.RightDirection)<=separation+.05f,"Tracking adds no crossed-eye convergence: "+pose+"/"+offset.normalized);
   }
   Vector2 previous=pet.Gaze.Angles;pet.Motion2.SampleForTest("M_00",1.3f,3);pet.UpdateCamera();pet.Gaze.Apply(pet.modelCamera,bounds,new Vector2(-20000,-20000),true,1f/60);Check(Vector2.Distance(previous,pet.Gaze.Angles)<4,"Abrupt pointer movement is smoothed rather than snapping");
   pet.SetMouseTracking(false);Check(!pet.settings.MouseTracking,"Menu gaze switch turns tracking off");Quaternion rest=Quaternion.identity,neutralHead=Quaternion.identity,neutralNeck=Quaternion.identity;
   for(int frame=0;frame<90;frame++){pet.Motion2.SampleForTest("M_00",1.3f,3);rest=Bone("左目").localRotation;neutralHead=Bone("頭").localRotation;neutralNeck=Bone("首").localRotation;pet.Gaze.Apply(pet.modelCamera,bounds,Vector2.zero,pet.settings.MouseTracking,1f/60);}
   Check(pet.Gaze.Angles.sqrMagnitude<.0001f&&Quaternion.Angle(rest,Bone("左目").localRotation)<.05f,"Disabling gaze smoothly restores the authored eye pose");
   Check(pet.Gaze.HeadAngles.magnitude<.02f&&Quaternion.Angle(neutralHead,Bone("頭").localRotation)<.08f&&Quaternion.Angle(neutralNeck,Bone("首").localRotation)<.08f,"Disabling tracking also restores the authored head and neck pose");
   pet.SetMouseTracking(true);Check(pet.settings.MouseTracking,"Menu gaze switch turns tracking on");
   pet.Motion2.SampleForTest("M_00",1.3f,3);pet.Gaze.Apply(pet.modelCamera,bounds,new Vector2(-20000,300),true,1f/60);Check(pet.Gaze.Angles.magnitude>pet.Gaze.HeadAngles.magnitude*1.3f,"Eyes lead the slower head response");
   var displayedHead=Bone("頭").rotation;pet.Motion2.ChangePose(4,2000);pet.Motion2.Evaluate(2000,0,Vector2.zero);pet.Gaze.Apply(pet.modelCamera,bounds,new Vector2(-20000,300),true,0);Check(Quaternion.Angle(displayedHead,Bone("頭").rotation)<.2f,"Pose transition does not double-apply the head tracking rotation");
   pet.Motion2.SampleForTest("M_00",2.205f,3);float closed=FaceWeight("まばたき");rest=Bone("左目").localRotation;pet.Gaze.Apply(pet.modelCamera,bounds,new Vector2(-20000,-20000),true,.05f);Check(closed>99&&FaceWeight("まばたき")==closed&&Quaternion.Angle(rest,Bone("左目").localRotation)<.05f,"Closed eyelids retain their expression without exposed moving pupils");
   pet.Motion2.SampleForTest("M_00",2.6f,3);pet.Gaze.Apply(pet.modelCamera,bounds,new Vector2(-20000,-20000),true,.05f);Check(FaceWeight("まばたき")==0&&FaceWeight("笑い")==0,"Mouse gaze preserves the normal open-eye expression");
   var leftEye=Bone("左目");var timer=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<10000;i++){leftEye.localRotation=rest;pet.Gaze.Apply(pet.modelCamera,bounds,new Vector2(-20000,-20000),true,1f/60);}timer.Stop();Check(timer.Elapsed.TotalMilliseconds/10000<.5,"Gaze work stays below 0.5 ms per update in the runtime probe: "+(timer.Elapsed.TotalMilliseconds/10000).ToString("F4")+" ms");
  }
  internal static void CheckFinite(Vector3 p,string label){if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||float.IsInfinity(p.x)||float.IsInfinity(p.y)||float.IsInfinity(p.z))throw new Exception("Invalid bone transform "+label);}
  float FaceWeight(string suffix){for(int i=0;i<pet.skin.sharedMesh.blendShapeCount;i++)if(pet.skin.sharedMesh.GetBlendShapeName(i).EndsWith(suffix))return pet.skin.GetBlendShapeWeight(i);return 0;}
 }
}
