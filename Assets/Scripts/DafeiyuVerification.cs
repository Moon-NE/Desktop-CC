using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
    internal static class DafeiyuVerification {
        internal static IEnumerator Run(FullPet pet,string folder,Action<bool,string> check) {
            yield return null;
            pet.VerificationOwnsMotion=true;
            pet.SelectCharacter("dafeiyu");
            check(Application.version==FullPet.ReleaseVersion && pet.IsDafeiyu,"Shipping player switches to Dafeiyu");
            check(pet.Gaze.Available && pet.Gaze.NeckAvailable && pet.Motion2.Rig.ChestSpringCount==2,"Eye tracking and both chest springs bound");
            var lib=pet.motionLibrary;
            check(lib.avatar.isHuman && lib.avatar.isValid && lib.clips.Length==29,"Valid humanoid and all reference motions");
            var links=pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var tail=links["tail.004"];
            var motion=pet.Motion2;
            var images=Path.Combine(folder,"Whale");
            Directory.CreateDirectory(images);
            foreach(string name in AllMotionPhysicsVerification.Catalog(lib)){
                int pose=FullPet.PoseForClip(name);
                float duration=MotionLibraryV2.IsCrossSeat(name)?4:name=="WSeat"?3:lib.Find(name).length;
                motion.SampleForTest(name,duration*.45f,pose);
                var previous=tail.localRotation;
                float chest=0,tailMove=0;
                for(int i=1;i<=12;i++){
                    motion.Evaluate(duration*.45f+i/30f,1f/30,Vector2.zero);
                    chest=Mathf.Max(chest,motion.Rig.ChestDisplacement);
                    tailMove=Mathf.Max(tailMove,Quaternion.Angle(previous,tail.localRotation));
                }
                check(float.IsFinite(tail.position.y)&&float.IsFinite(links["頭"].position.y)&&chest>0 && tailMove>.005f,"Body, chest and tail sampled "+name);
                if(pose>0 || MotionLibraryV2.IsPortraitGesture(name) || name=="A3" || name=="E2"){
                    pet.manualMotion=name;pet.manualFrame=duration*30;
                    yield return null;yield return new WaitForEndOfFrame();
                    Capture(pet.Picture,Path.Combine(images,name+".png"));
                    pet.manualMotion=null;
                }
                yield return null;
            }
            pet.manualMotion="A3";pet.manualFrame=20;
            var properties=new MaterialPropertyBlock();
            int Visible(string name){
                int n=pet.FishOutfit.IndexOf(name);
                if(n<0)throw new InvalidDataException("Missing material "+name);
                pet.skin.GetPropertyBlock(properties,n);
                return properties.GetFloat("_Cutoff")>1?0:1;
            }
            foreach(bool stockings in new[]{false,true}){
                if(stockings!=pet.settings.FishStockings)pet.CycleOutfit(OutfitPart.Hosiery);
                for(int skirt=0;skirt<3;skirt++){
                    while(pet.settings.FishSkirtStage!=skirt)pet.CycleOutfit(OutfitPart.Skirt);
                    for(int sleeve=0;sleeve<3;sleeve++){
                        while(pet.settings.FishSleeveStage!=sleeve)pet.CycleOutfit(OutfitPart.Top);
                        foreach(bool shoesOff in new[]{false,true}){
                            if(shoesOff!=pet.settings.FishShoesOff)pet.CycleOutfit(OutfitPart.Shoes);
                            bool Matches(string slot,bool visible)=>Visible(slot)==(visible?1:0);
                            check(Matches("DS_M_Upper",true) && Matches("DS_M_Skirt",skirt!=2) && Matches("SkirtBows",skirt!=2) && Matches("DS_M_Apron",skirt==0)
                                && Matches("LeftSleeve",sleeve==0) && Matches("DS_M_Sleeve",sleeve<2)
                                && Matches("LeftArmFill",sleeve>=1) && Matches("RightArmFill",sleeve==2)
                                && Matches("DS_M_Shoes",!shoesOff) && Matches("WaistFill",!stockings && skirt==2)
                                && Matches("DS_M_Pantyhose",!stockings) && Matches("DS_M_Body",!stockings)
                                && Matches("DS_M_Stocking",stockings) && Matches("DS_M_StockingBody",stockings),
                                $"Wardrobe stockings={stockings} skirt={skirt} sleeves={sleeve} shoesOff={shoesOff}");
                        }
                    }
                }
            }
            string legacy=Path.Combine(folder,"whale-legacy-settings.xml");
            File.WriteAllText(legacy,"<settings fishApronOff='true' fishSleevesOff='true' fishStockings='true'/>");
            var migrated=Settings.Load(legacy);
            check(migrated.FishSkirtStage==1 && migrated.FishSleeveStage==2 && migrated.FishStockings,"4.0.0 settings migrate to the same visible clothes");
            pet.manualMotion=null;
            foreach(string lang in new[]{"zh","ja","en"}){
                pet.settings.UiLanguage=lang;
                foreach(VoiceCue cue in Enum.GetValues(typeof(VoiceCue))){
                    var clip=pet.Voice.Select("dafeiyu",lang,cue,out var actual);
                    check(clip && actual==lang && clip.length>.2f,lang+" "+cue);
                }
                foreach(var topic in DafeiyuDialogue.Topics)for(int i=0;i<=topic.Turns.Length;i++){
                    pet.Voice.PlayConversation(topic.Id,i);
                    check(pet.Voice.Source.clip && pet.Voice.Source.clip.name=="talk-"+topic.Id+"-"+i && pet.Voice.LastLanguage==lang,lang+" dialogue "+topic.Id+"/"+i);
                }
            }
            pet.Voice.Stop();
            motion.SampleForTest("A3",.65f,0);
            pet.UpdateCamera();
            var bounds=new Rect(0,0,840,600);
            var eyes=pet.modelCamera.WorldToViewportPoint(pet.Gaze.Center);
            var mouse=new Vector2(eyes.x*bounds.width,(1-eyes.y)*bounds.height);
            for(int i=0;i<70;i++)pet.Gaze.Apply(pet.modelCamera,bounds,mouse+Vector2.right*310,true,1f/60);
            var lookingRight=pet.Gaze.LeftDirection;
            for(int i=0;i<70;i++)pet.Gaze.Apply(pet.modelCamera,bounds,mouse-Vector2.right*310,true,1f/60);
            check(Vector3.Angle(lookingRight,pet.Gaze.LeftDirection)>12,"Eyes rotate with left and right cursor targets");
            for(int i=0;i<120;i++)pet.Gaze.Apply(pet.modelCamera,bounds,mouse,false,1f/60);
            check(pet.Gaze.Angles.magnitude<1,"Eye tracking returns to neutral when disabled");
            string settingsPath=Path.Combine(folder,"whale-test-settings.xml");
            pet.settings.Save(settingsPath);
            var loaded=Settings.Load(settingsPath);
            check(loaded.Character=="dafeiyu" && loaded.FishStockings && loaded.FishSkirtStage==2 && loaded.FishSleeveStage==2 && loaded.FishShoesOff,"Character and both outfit layers persist on disk");
            foreach(string mood in new[]{"happy","pout","surprise"}){
                pet.FishOutfit.Express(mood,.1);
                motion.SampleForTest("A3",1,0);
                string shape=mood=="pout"?"^":mood=="surprise"?"お":"にっこり";
                int shapeIndex=pet.skin.sharedMesh.GetBlendShapeIndex(shape);
                check(shapeIndex>=0 && pet.skin.GetBlendShapeWeight(shapeIndex)>20,"Expression "+mood);
            }
            foreach(string actor in new[]{"mint","keqing","lacrimosa","dafeiyu"}){
                pet.SelectCharacter(actor);
                check(pet.Actor==actor && pet.Gaze.Available,"Switch and restore "+actor);
            }
            check(pet.settings.FishStockings&&pet.settings.FishSkirtStage==2&&pet.settings.FishSleeveStage==2&&pet.settings.FishShoesOff,"Whale wardrobe survives role switch");
        }
        internal static void Capture(RenderTexture picture,string path){
            var previous=RenderTexture.active;
            var image=new Texture2D(picture.width,picture.height,TextureFormat.RGBA32,false);
            try{
                RenderTexture.active=picture;
                image.ReadPixels(new Rect(0,0,picture.width,picture.height),0,0);
                image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
            }finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
        }
    }
}
