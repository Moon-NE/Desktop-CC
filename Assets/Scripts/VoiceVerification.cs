using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MintUnityFull
{
    internal static class VoiceVerification
    {
        internal static IEnumerator Run(FullPet pet, DesktopShell desktop, string folder, Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.5f);
            pet.VerificationOwnsMotion = true;
            var voice = pet.Voice;
            check(string.Join(",", PetVoice.Languages("en")) == "en,ja,zh", "English fallback order");
            check(string.Join(",", PetVoice.Languages("ja")) == "ja,zh", "Japanese fallback order");
            check(string.Join(",", PetVoice.Languages("zh")) == "zh", "Chinese selection");
            check(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1, "Single active listener");
            check(PetVoice.Farewell(5) == VoiceCue.NightExit && PetVoice.Farewell(6) == VoiceCue.Exit &&
                  PetVoice.Farewell(20) == VoiceCue.Exit && PetVoice.Farewell(21) == VoiceCue.NightExit, "Night farewells stay within local night hours");
            check(PetVoice.StartsRest(1, 2) && PetVoice.StartsRest(3, 5) && !PetVoice.StartsRest(2, 2) &&
                  !PetVoice.StartsRest(0, 1) && !PetVoice.StartsRest(5, 3), "Rest starts only on entering a lying pose");
            check(PetVoice.ClickReaction("D1") == VoiceCue.Stroke && PetVoice.ClickReaction("D2") == VoiceCue.Stroke &&
                  PetVoice.ClickReaction("E1") == VoiceCue.Drag && PetVoice.ClickReaction("E2") == VoiceCue.Drag &&
                  PetVoice.ClickReaction("B4") == VoiceCue.Tap, "User-triggered motions match authored reaction types");
            foreach (string actor in new[] { "mint", "keqing","lacrimosa" })
            foreach (string lang in new[] { "zh", "ja", "en" })
            {
                var all = Resources.LoadAll<AudioClip>("Voice/" + actor + "/" + lang);
                check(all.Length > 3, actor + "/" + lang + " has distinct local recordings");
                if (actor == "keqing")
                {
                    string[] removed = { "watch", "effort", "hop", "arrive", "go", "letsgo", "question", "travel", "great" };
                    check(Array.TrueForAll(all, c => Array.IndexOf(removed, c.name) < 0), lang + " excludes retired combat, party, chest and ascension clips");
                }
                foreach (var clip in all)
                {
                    var samples = new float[clip.samples * clip.channels];
                    bool readable = clip.GetData(samples, 0);
                    float peak = 0;
                    foreach (float v in samples) peak = Mathf.Max(peak, Mathf.Abs(v));
                    check(readable && peak > .03f && clip.length > .18f, lang + "/" + actor + "/" + clip.name + " decodes with voice signal");
                }
                foreach (VoiceCue cue in Enum.GetValues(typeof(VoiceCue)))
                {
                    var clip = voice.Select(actor, lang, cue, out string resolved);
                    if (cue == VoiceCue.CoatOff || cue == VoiceCue.OutfitRemark || cue == VoiceCue.CoatOn)
                    {
                        string expected = null, expectedLanguage = lang;
                        if (actor == "mint")
                        {
                            expected = cue == VoiceCue.CoatOff ? "hmm" : cue == VoiceCue.CoatOn ? "thanks" : "proud";
                            expectedLanguage = cue == VoiceCue.CoatOn ? "zh" : "ja";
                        }
                        if (actor == "keqing")
                        {
                            expected = cue == VoiceCue.CoatOff ? "aboutme" : cue == VoiceCue.OutfitRemark ? "favorite" : "swordlight";
                            expectedLanguage = lang;
                        }
                        if (actor == "lacrimosa" && cue != VoiceCue.CoatOn)
                            expected = cue == VoiceCue.CoatOff ? "tap" : "exit";
                        check(expected == null ? !clip : clip && clip.name == expected && resolved == expectedLanguage,
                              actor + "/" + lang + "/" + cue + " wardrobe recording");
                        continue;
                    }
                    if ((actor == "mint" && cue == VoiceCue.Rest) || (actor == "keqing" && cue == VoiceCue.Land))
                    {
                        check(!clip && resolved == null, actor + "/" + lang + "/" + cue + " stays quiet");
                        continue;
                    }
                    check(clip && resolved == lang, actor + "/" + lang + "/" + cue + " uses requested language");
                }
            }
            pet.SetVoiceVolume(6);
            voice.Stop();
            voice.Play(VoiceCue.Chat);
            var source = voice.Source;
            yield return new WaitForSecondsRealtime(.14f);
            check(source.isPlaying && source.timeSamples > 0, "Playback clock advances on a real clip");
            var original = source.clip;
            int cursor = source.timeSamples;
            voice.Play(VoiceCue.Stroke);
            check(source.clip == original && source.timeSamples >= cursor, "Stroking leaves current speech playing");
            voice.Stop();
            voice.Play(VoiceCue.Tap);
            source.Stop();
            voice.Play(VoiceCue.Drag);
            check(!source.isPlaying, "Repeated mouse gestures have a shared cooldown");
            pet.SetVoiceVolume(37);
            pet.ToggleVoiceMute();
            check(source.volume == 0 && !source.isPlaying, "Speaker mutes immediately");
            pet.ToggleVoiceMute();
            check(pet.settings.VoiceVolume == 37, "Speaker restores previous slider value");
            check(Mathf.Approximately(source.volume, .37f), "Live volume changes the playing source");
            pet.SetVoiceVolume(0);
            voice.Play(VoiceCue.Reply);
            check(!source.isPlaying && source.volume == 0, "Zero stops current speech and silences subsequent cues");
            desktop.OpenMenu();
            yield return new WaitForSecondsRealtime(.25f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "voice-volume-muted.png"));
            yield return null;
            pet.SetVoiceVolume(100);
            check(source.volume == 1f, "100 percent uses unity gain");
            string path = Path.Combine(folder, "voice-volume.xml");
            pet.SetVoiceVolume(46);
            pet.settings.Save(path);
            check(Settings.Load(path).VoiceVolume == 46, "Volume survives restart");
            File.WriteAllText(path, "<mint />");
            check(Settings.Load(path).VoiceVolume == 100, "Existing settings without volume use system level");
            pet.SetVoiceVolume(6);
            pet.SetLanguage("en");
            voice.Play(VoiceCue.Enter);
            pet.SetLanguage("ja");
            check(!source.isPlaying, "Switching language stops old speech");
            pet.SwitchCharacter();
            check(pet.IsKeqing && voice.LastLanguage == "ja" && source.isPlaying, "Portrait switch starts the new character in the selected language");
            pet.SwitchCharacter();
            yield return new WaitForSecondsRealtime(.20f);
            check(pet.IsLacrimosa && voice.LastLanguage=="ja" && source.isPlaying && source.timeSamples>0,"Lacrimosa voice plays on portrait switch");
            foreach (string language in new[] { "zh", "ja", "en" })
            {
                pet.SetLanguage(language);
                foreach (var cue in new[] { VoiceCue.Enter, VoiceCue.Stroke, VoiceCue.Drag, VoiceCue.Rest })
                {
                    voice.Stop();
                    voice.Play(cue);
                    yield return new WaitForSecondsRealtime(.12f);
                    string name = cue.ToString().ToLowerInvariant();
                    string clipName = source.clip ? source.clip.name : "";
                    check(source.isPlaying && source.timeSamples > 0 && voice.LastLanguage == language &&
                          (clipName == name || clipName == name + "2"),
                          "Lacrimosa plays " + language + "/" + cue + " on the player audio source");
                }
            }
            pet.SetLanguage("zh");
            voice.Stop();
            voice.Play(VoiceCue.Enter);
            pet.CycleOutfit(OutfitPart.Top);
            check(source.isPlaying && source.clip.name == "enter", "First coat removal lets the greeting finish");
            source.Stop();
            yield return new WaitForSecondsRealtime(.20f);
            check(source.isPlaying && source.timeSamples > 0 && source.clip.name == "tap", "First coat removal plays the short original reaction");
            source.Stop();
            for (int i = 0; i < 3; i++) pet.CycleOutfit(OutfitPart.Top);
            check(!source.isPlaying, "Cycling back to coat removal does not repeat the short reaction");
            yield return new WaitForSecondsRealtime(3.7f);
            pet.CycleOutfit(OutfitPart.Shoes);
            yield return new WaitForSecondsRealtime(2.9f);
            pet.CycleOutfit(OutfitPart.Skirt);
            pet.CycleOutfit(OutfitPart.Shoes);
            check(!source.isPlaying, "Spaced clicks and a pair of quick changes stay quiet");
            int remarks = 0;
            for (int i = 0; i < 12; i++)
            {
                pet.CycleOutfit(OutfitPart.Skirt);
                if (!source.isPlaying) continue;
                check(source.clip.name == "exit" && voice.LastLanguage == "zh", "Repeated changes play the original going-home line");
                remarks++;
                source.Stop();
            }
            check(remarks == 1, "Only one remark in a continuous burst of changes");
            yield return new WaitForSecondsRealtime(2.9f);
            for (int i = 0; i < 8; i++) pet.CycleOutfit(OutfitPart.Shoes);
            check(!source.isPlaying, "A new burst during cooldown stays quiet");
            yield return new WaitForSecondsRealtime(18f);
            for (int i = 0; i < 6; i++) pet.CycleOutfit(OutfitPart.Shoes);
            check(source.isPlaying && source.clip.name == "exit", "A later burst can play the remark again");
            voice.Stop();
            pet.SelectCharacter("mint");
            pet.SetLanguage("en");
            voice.Play(VoiceCue.Enter);
            var greeting = source.clip;
            pet.CycleOutfit(OutfitPart.Top);
            check(source.isPlaying && source.clip == greeting && voice.LastLanguage == "en", "Mint coat cue waits for her greeting");
            source.Stop();
            yield return new WaitForSecondsRealtime(.16f);
            check(source.isPlaying && source.timeSamples > 0 && source.clip.name == "hmm" && voice.LastLanguage == "ja",
                  "Mint first removal plays the Japanese question independently of Lacrimosa");
            source.Stop();
            pet.CycleOutfit(OutfitPart.Top);
            check(!source.isPlaying, "Immediate coat restoration stays quiet after the question");
            yield return new WaitForSecondsRealtime(3.4f);
            pet.CycleOutfit(OutfitPart.Shoes);pet.CycleOutfit(OutfitPart.Shoes);
            check(!source.isPlaying, "Two shoe clicks do not prompt the hum");
            int hums = 0;
            for (int i = 0; i < 10; i++)
            {
                pet.CycleOutfit(OutfitPart.Shoes);
                if (!source.isPlaying) continue;
                check(source.clip.name == "proud" && voice.LastLanguage == "ja", "Mint repeated changes play the Japanese hum");
                hums++;
                source.Stop();
            }
            check(hums == 1, "One Mint hum in the entire burst");
            pet.SelectCharacter("lacrimosa");
            check(pet.IsLacrimosa, "Leave Mint between outfit bursts");
            pet.SelectCharacter("mint");voice.Stop();
            check(pet.Actor == "mint" && !pet.settings.MintCoatOff, "Return to Mint with her coat on");
            for (int i = 0; i < 12; i++) pet.CycleOutfit(OutfitPart.Top);
            check(!source.isPlaying, "Character switching preserves Mint's first removal and shared remark cooldown");
            pet.SetLanguage("ja");
            double afterCooldown = pet.Now + 20.3;
            yield return new WaitUntil(() => pet.Now >= afterCooldown);
            bool thanked = false;
            for (int i = 0; i < 3 && !thanked; i++)
            {
                pet.CycleOutfit(OutfitPart.Top);
                check(pet.settings.MintCoatOff && !source.isPlaying, "A later single coat removal stays quiet");
                pet.CycleOutfit(OutfitPart.Top);
                check(!pet.settings.MintCoatOff, "Restore Mint's coat on the second click");
                yield return new WaitForSecondsRealtime(.12f);
                if (source.isPlaying)
                {
                    thanked = source.clip.name == "thanks" && source.timeSamples > 0 && voice.LastLanguage == "zh";
                    check(thanked, "Mint restores the coat with the Chinese thank-you in Japanese UI");
                    source.Stop();
                }
                else yield return new WaitForSecondsRealtime(2.8f);
            }
            check(thanked, "Occasional Chinese thank-you occurs on an eligible restoration");
            yield return new WaitForSecondsRealtime(2.8f);
            for (int i = 0; i < 12; i++) pet.CycleOutfit(OutfitPart.Shoes);
            check(!source.isPlaying, "Thank-you suppresses the next burst of hums");
            voice.Stop();
            pet.SelectCharacter("keqing");
            pet.SetLanguage("ja");voice.Stop();
            check(pet.IsKeqing && pet.KeqingOutfit && pet.settings.KeqingTopStage==0,
                $"Keqing wardrobe starts dressed (actor={pet.Actor}, stage={pet.settings.KeqingTopStage})");
            check(voice.Play(VoiceCue.Enter),"Start the Japanese greeting before testing an overlapping click");
            var keqingGreeting=source.clip;
            yield return new WaitForSecondsRealtime(.14f);
            check(source.isPlaying && source.timeSamples>0 && source.clip==keqingGreeting,"Japanese greeting is playing before the drape click");
            pet.CycleOutfit(OutfitPart.Top);
            check(pet.settings.KeqingTopStage==1 && source.isPlaying && source.clip==keqingGreeting,$"Drape cue waits for the greeting (stage={pet.settings.KeqingTopStage}, playing={source.isPlaying}, clip={source.clip?.name})");
            source.Stop();yield return new WaitForSecondsRealtime(.20f);
            check(source.isPlaying && source.timeSamples>0 && source.clip.name=="aboutme" && voice.LastLanguage=="ja",
                "First drape removal plays the Japanese question in Japanese UI");
            float firstQuestionLength=source.clip.length;
            source.Stop();
            pet.CycleOutfit(OutfitPart.Top);
            check(pet.settings.KeqingTopStage==2 && !source.isPlaying,"Wrist removal does not count as a restoration");
            pet.CycleOutfit(OutfitPart.Top);
            check(pet.settings.KeqingTopStage==0 && !source.isPlaying,"Immediate restoration after first removal stays quiet");

            pet.SetLanguage("zh");
            yield return new WaitForSecondsRealtime(firstQuestionLength+2.7f);
            for(int i=0;i<2;i++)pet.CycleOutfit(OutfitPart.Skirt);
            check(!source.isPlaying,"Two skirt clicks stay quiet");
            int gifts=0;
            for(int i=0;i<10;i++){
                pet.CycleOutfit(OutfitPart.Shoes);
                if(!source.isPlaying)continue;
                check(source.clip.name=="favorite" && source.clip.length>1.75f && voice.LastLanguage=="zh",
                    "Consecutive changes play the complete Chinese gift line");
                gifts++;source.Stop();
            }
            check(gifts==1,"One gift line in the entire burst");
            pet.SelectCharacter("mint");pet.SelectCharacter("keqing");voice.Stop();
            for(int i=0;i<9;i++)pet.CycleOutfit(OutfitPart.Top);
            check(pet.settings.KeqingTopStage==0 && !source.isPlaying,"Switching away and back preserves the first removal and shared cooldown");

            pet.SetLanguage("en");
            yield return new WaitForSecondsRealtime(20.4f);
            bool burstPlayed=false;
            for(int i=0;i<3 && !burstPlayed;i++){
                pet.CycleOutfit(OutfitPart.Top);
                check(!source.isPlaying && pet.settings.KeqingTopStage==1,"Subsequent drape removal stays quiet");
                pet.CycleOutfit(OutfitPart.Top);
                check(!source.isPlaying && pet.settings.KeqingTopStage==2,"No burst line on wrist removal");
                pet.CycleOutfit(OutfitPart.Top);
                if(source.isPlaying){
                    yield return new WaitForSecondsRealtime(.14f);
                    burstPlayed=pet.settings.KeqingTopStage==0 && source.timeSamples>0 && source.clip.name=="swordlight" &&
                        source.clip==Resources.Load<AudioClip>("Voice/keqing/en/swordlight") && voice.LastLanguage=="en";
                    check(burstPlayed,"Restoring the drape plays the original English Elemental Burst III");
                    source.Stop();
                }else yield return new WaitForSecondsRealtime(2.8f);
            }
            check(burstPlayed,"Occasional burst line on eligible restoration");
            yield return new WaitForSecondsRealtime(2.8f);
            for(int i=0;i<10;i++)pet.CycleOutfit(OutfitPart.Shoes);
            check(!source.isPlaying,"Burst line shares the cooldown with the gift line");
            var outfitCues=new[]{VoiceCue.CoatOff,VoiceCue.OutfitRemark,VoiceCue.CoatOn};
            var outfitClips=new[]{"aboutme","favorite","swordlight"};
            foreach(var language in new[]{"zh","ja","en"}){
                pet.SetLanguage(language);
                for(int i=0;i<outfitCues.Length;i++){
                    voice.Stop();
                    var recorded=Resources.Load<AudioClip>("Voice/keqing/"+language+"/"+outfitClips[i]);
                    check(voice.Play(outfitCues[i]),"Keqing plays "+language+"/"+outfitClips[i]);
                    yield return new WaitForSecondsRealtime(.14f);
                    check(recorded && source.clip==recorded && source.timeSamples>0 && source.isPlaying && voice.LastLanguage==language,
                        "Audible native recording "+language+"/"+outfitClips[i]);
                }
            }
            voice.Stop();desktop.CloseMenu();
        }
    }
}
