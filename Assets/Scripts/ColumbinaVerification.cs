using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    internal static class ColumbinaVerification
    {
        static IEnumerator SettleRenderedSkin()
        {
            // Desktop CC renders the manual camera in LateUpdate. Allow the
            // skinned buffer and any resized render target to reach that pose.
            for(int i=0;i<6;i++)yield return null;
            yield return new WaitForEndOfFrame();
        }

        internal static IEnumerator Run(FullPet pet, string folder, Action<bool,string> report)
        {
            var failures=new System.Collections.Generic.List<string>();
            void check(bool ok,string label){if(ok)report(true,label);else failures.Add(label);}
            yield return null;
            pet.VerificationOwnsMotion = true;
            pet.SelectCharacter("columbina");
            check(pet.IsColumbina && pet.CurrentAvatar && pet.menu.MenuTitle.Contains("哥伦比娅"), "Portrait and menu select Columbina");
            var lib = pet.motionLibrary;
            var motion = pet.Motion2;
            check(lib.avatar.isValid && lib.avatar.isHuman && lib.clips.Length==29, "Human avatar and shared animation bundle");
            foreach(var clip in lib.seatedClips.Concat(lib.standingGestures)){
                bool seated=MotionLibraryV2.IsFittedSeat(clip.name);
                motion.SampleForTest(clip.name,clip.length+.25f,FullPet.PoseForClip(clip.name));
                float expected=seated?.25f:clip.length;
                check(Mathf.Abs(motion.SampleTime-expected)<.01f,$"{clip.name} plays through end at {motion.SampleTime:F2} of {clip.length:F2}");
            }
            check(pet.Gaze.Available && pet.Gaze.NeckAvailable && motion.Rig.ChestSpringCount==2, "Eyes, neck and two chest springs bound");
            var nodes = pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var images = Path.Combine(folder,"Columbina");
            Directory.CreateDirectory(images);
            var neutralEye = pet.skin.sharedMesh.GetBlendShapeIndex("まばたき");
            check(neutralEye>=0, "Closed-eye shape keys retained");
            using (var surface = new AllMotionPhysicsVerification.SurfaceProbe(pet.skin)){
                foreach (string name in AllMotionPhysicsVerification.Catalog(lib)){
                    int pose = FullPet.PoseForClip(name);
                    float duration = MotionLibraryV2.IsCrossSeat(name)?4:name=="WSeat"?3:lib.Find(name).length;
                    float peak=0, surfaceMm=0;
                    for(int phase=0;phase<3;phase++){
                        float at = duration*(.12f+phase*.32f);
                        motion.SampleForTest(name,at,pose);
                        for(int i=1;i<=12;i++){
                            motion.Evaluate(at+i/60f,1f/60,Vector2.zero);
                            peak=Mathf.Max(peak,motion.Rig.ChestDisplacement);
                            if(i==4 || i==12)surfaceMm=Mathf.Max(surfaceMm,surface.Measure(motion.Rig,motion.CameraRotation));
                        }
                    }
                    check(peak>0 && surfaceMm>0 && float.IsFinite(nodes["左F_15_1"].position.y) && float.IsFinite(nodes["Q_6_1"].position.y)
                          && pet.skin.GetBlendShapeWeight(neutralEye)<1, "Motion, closed lids and weighted chest "+name);
                    pet.manualMotion=name;
                    pet.manualFrame=duration*30;
                    yield return SettleRenderedSkin();
                    DafeiyuVerification.Capture(pet.Picture,Path.Combine(images,name+".png"));
                    pet.manualMotion=null;
                }
            }
            var block=new MaterialPropertyBlock();
            bool Visible(string slot){
                pet.skin.GetPropertyBlock(block,pet.MoonOutfit.IndexOf(slot));
                return block.GetFloat("_Cutoff")<1;
            }
            for(int s=0;s<3;s++){
                foreach(bool maskOff in new[]{false,true}){
                    if(maskOff!=pet.settings.MoonMaskOff)pet.CycleOutfit(OutfitPart.Top);
                    foreach(bool shoesOff in new[]{false,true}){
                        if(shoesOff!=pet.settings.MoonShoesOff)pet.CycleOutfit(OutfitPart.Shoes);
                        check(Visible("眼罩")!=maskOff && Visible("鞋")!=shoesOff && Visible("披风")== (s==0)
                              && Visible("披风饰")== (s==0) && Visible("披肩")== (s<2) && Visible("披肩饰")== (s<2)
                              && Visible("裙"), $"Wardrobe {s}/{maskOff}/{shoesOff}");
                    }
                }
                if(s==2){
                    pet.manualMotion="A3";pet.manualFrame=30;
                    yield return SettleRenderedSkin();
                    DafeiyuVerification.Capture(pet.Picture,Path.Combine(images,"wardrobe.png"));
                    pet.manualMotion=null;
                }
                if(s<2)pet.CycleOutfit(OutfitPart.Skirt);
            }
            var path=Path.Combine(folder,"columbina-settings.xml");
            pet.settings.Save(path);
            var saved=Settings.Load(path);
            check(saved.Character=="columbina" && saved.MoonMaskOff && saved.MoonShoesOff && saved.MoonCloakStage==2,"Wardrobe and actor survive settings round-trip");
            motion.SampleForTest("A3",.65f,0);
            pet.UpdateCamera();
            var bounds=new Rect(0,0,840,600);
            var eyes=pet.modelCamera.WorldToViewportPoint(pet.Gaze.Center);
            var mouse=new Vector2(eyes.x*bounds.width,(1-eyes.y)*bounds.height);
            for(int i=0;i<70;i++)pet.Gaze.Apply(pet.modelCamera,bounds,mouse+Vector2.right*310,true,1f/60);
            var right=pet.Gaze.LeftDirection;
            for(int i=0;i<70;i++)pet.Gaze.Apply(pet.modelCamera,bounds,mouse-Vector2.right*310,true,1f/60);
            check(Vector3.Angle(right,pet.Gaze.LeftDirection)>12 && pet.Gaze.HeadAngles.magnitude>1,"Closed-eye head and gaze follow cursor across screen");
            foreach(string lang in new[]{"zh","ja","en"}){
                pet.settings.UiLanguage=lang;
                foreach(VoiceCue cue in Enum.GetValues(typeof(VoiceCue))){
                    var clip=pet.Voice.Select("columbina",lang,cue,out var actual);
                    check(clip && actual==lang && clip.length>.2f,lang+" recorded cue "+cue);
                }
                foreach(var topic in ColumbinaDialogue.Topics){
                    pet.Voice.PlayConversation(topic.Id,0);
                    check(pet.Voice.Source.clip && pet.Voice.Source.clip.name==topic.Id && pet.Voice.LastLanguage==lang,lang+" conversation "+topic.Id);
                }
            }
            foreach(var actor in new[]{"mint","keqing","lacrimosa","dafeiyu","columbina"}){
                pet.SelectCharacter(actor);
                check(pet.Actor==actor && pet.CurrentAvatar,"Switch and restore "+actor);
            }
            if(failures.Count>0)throw new InvalidDataException(string.Join("\n",failures));
        }
    }
}
