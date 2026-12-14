using System;
using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull
{
    internal enum VoiceCue { Enter, Exit, NightExit, Rest, Tap, Stroke, Drag, Roam, Land, Chat, Reply, CoatOff, OutfitRemark, CoatOn }

    internal sealed class PetVoice
    {
        [Serializable] internal sealed class Bank
        {
            public string actor, language;
            public string[] enter, exit, nightExit, rest, tap, stroke, drag, roam, land, chat, reply;
            public string[] coatOff, outfitRemark, coatOn;

            internal string[] Clips(VoiceCue cue)
            {
                switch (cue)
                {
                    case VoiceCue.Enter: return enter;
                    case VoiceCue.Exit: return exit;
                    case VoiceCue.NightExit: return nightExit;
                    case VoiceCue.Rest: return rest;
                    case VoiceCue.Tap: return tap;
                    case VoiceCue.Stroke: return stroke;
                    case VoiceCue.Drag: return drag;
                    case VoiceCue.Land: return land;
                    case VoiceCue.Roam: return roam;
                    case VoiceCue.Chat: return chat;
                    case VoiceCue.Reply: return reply;
                    case VoiceCue.CoatOff: return coatOff;
                    case VoiceCue.OutfitRemark: return outfitRemark;
                    case VoiceCue.CoatOn: return coatOn;
                    default: return null;
                }
            }
        }

        [Serializable] sealed class Catalog { public Bank[] banks; }
        readonly Dictionary<string, Bank> banks = new Dictionary<string, Bank>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> lastForCue = new Dictionary<string, AudioClip>();
        readonly System.Random random = new System.Random();
        readonly AudioSource source;
        readonly FullPet pet;
        readonly bool enabled;
        double nextReaction;
        const double OutfitClickGap = 2.5;
        const double OutfitRemarkCooldown = 20;
        sealed class OutfitVoiceState
        {
            public bool FirstCoatRemoved;
            public double NextRemark;
            public int RestoresUntilLine;
        }
        readonly OutfitVoiceState moonOutfit = new OutfitVoiceState();
        readonly OutfitVoiceState fishOutfit = new OutfitVoiceState();
        readonly OutfitVoiceState mintOutfit = new OutfitVoiceState(), lacrimosaOutfit = new OutfitVoiceState(), keqingOutfit = new OutfitVoiceState();
        OutfitVoiceState CurrentOutfit => pet.IsColumbina ? moonOutfit : pet.IsDafeiyu ? fishOutfit : pet.IsKeqing ? keqingOutfit : pet.IsLacrimosa ? lacrimosaOutfit : mintOutfit;
        double lastOutfitClick = double.NegativeInfinity;
        int clicksUntilRemark;
        bool coatCuePending;
        internal AudioSource Source => source;
        internal string LastLanguage { get; private set; }

        internal PetVoice(FullPet pet, bool enabled)
        {
            this.pet = pet;
            this.enabled = enabled;
            mintOutfit.RestoresUntilLine = random.Next(1, 4);
            keqingOutfit.RestoresUntilLine = random.Next(1, 4);
            source = pet.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0;
            if (!UnityEngine.Object.FindFirstObjectByType<AudioListener>())
                pet.gameObject.AddComponent<AudioListener>();
            SetVolume(pet.settings.VoiceVolume);
            var data = Resources.Load<TextAsset>("Voice/catalog");
            if (data)
                foreach (var bank in JsonUtility.FromJson<Catalog>(data.text).banks)
                    banks.Add(bank.actor + "/" + bank.language, bank);
        }

        internal void SetVolume(int percent)
        {
            source.volume = Mathf.Clamp(percent, 0, 100) / 100f;
            if (percent <= 0) Stop();
        }

        internal void Stop()
        {
            source.Stop();
            nextReaction = 0;
            lastOutfitClick = double.NegativeInfinity;
            coatCuePending = false;
        }

        internal static IEnumerable<string> Languages(string selected)
        {
            if (selected == "en") yield return "en";
            if (selected == "en" || selected == "ja") yield return "ja";
            yield return "zh";
        }

        internal AudioClip Select(string actor, string language, VoiceCue cue, out string actualLanguage)
        {
            if (actor == "mint")
            {
                if (cue == VoiceCue.CoatOff || cue == VoiceCue.OutfitRemark) language = "ja";
                else if (cue == VoiceCue.CoatOn) language = "zh";
            }
            foreach (string candidate in Languages(language))
            {
                string key = actor + "/" + candidate;
                if (!banks.TryGetValue(key, out var bank)) continue;
                var names = bank.Clips(cue);
                if (names == null || names.Length == 0) continue;
                string historyKey = key + "/" + cue;
                lastForCue.TryGetValue(historyKey, out var previous);
                int start = random.Next(names.Length);
                AudioClip choice = null;
                for (int i = 0; i < names.Length; i++)
                {
                    string path = key + "/" + names[(start + i) % names.Length];
                    if (!clips.TryGetValue(path, out var current))
                        clips[path] = current = Resources.Load<AudioClip>("Voice/" + path);
                    if (!current) continue;
                    if (choice == null || choice == previous || choice == source.clip) choice = current;
                    if (current != previous && current != source.clip) break;
                }
                if (choice)
                {
                    actualLanguage = candidate;
                    lastForCue[historyKey] = choice;
                    return choice;
                }
            }
            actualLanguage = null;
            return null;
        }

        internal static VoiceCue Farewell(int hour)
        {
            return hour < 6 || hour >= 21 ? VoiceCue.NightExit : VoiceCue.Exit;
        }

        internal static bool StartsRest(int previous, int current)
        {
            return previous != current && MotionLibraryV2.IsLying(current);
        }

        internal static VoiceCue ClickReaction(string animation)
        {
            switch (animation)
            {
                case "D1":
                case "D2": return VoiceCue.Stroke;
                case "E1":
                case "E2": return VoiceCue.Drag;
                default: return VoiceCue.Tap;
            }
        }

        internal void OutfitChanged(OutfitPart part)
        {
            if (pet.IsColumbina && part == OutfitPart.Top && pet.settings.MoonMaskOff){PlayNamed("mask", false);return;}
            bool mint = pet.Actor == "mint";
            bool changedTop = part == (pet.IsDafeiyu || pet.IsColumbina ? OutfitPart.Skirt : OutfitPart.Top);
            bool keqing = pet.IsKeqing;
            bool removedCoat = changedTop && (pet.IsColumbina ? pet.settings.MoonCloakStage == 1 : pet.IsDafeiyu ? pet.settings.FishSkirtStage == 1 : mint ? (pet.settings.MintOriginalLook ? pet.settings.MintCapeOff : pet.settings.MintCoatOff) :
                keqing ? pet.settings.KeqingTopStage == 1 : pet.settings.CoatStage == 1);
            bool restoredCoat = changedTop && (pet.IsColumbina && pet.settings.MoonCloakStage==0 || pet.IsDafeiyu && !pet.settings.FishApronOff || mint && !(pet.settings.MintOriginalLook ? pet.settings.MintCapeOff : pet.settings.MintCoatOff) || keqing && pet.settings.KeqingTopStage == 0);
            var state = CurrentOutfit;
            bool firstRemoval = removedCoat && !state.FirstCoatRemoved;
            state.FirstCoatRemoved |= removedCoat;
            if (!enabled || source.volume <= 0 || pet.settings.QuietMode || pet.Motion2.IsExiting) return;

            double now = pet.Now;
            if (now - lastOutfitClick > OutfitClickGap)
                clicksUntilRemark = random.Next(3, 7);
            lastOutfitClick = now;
            if (clicksUntilRemark > 0) clicksUntilRemark--;

            if (firstRemoval) coatCuePending = true;
            if (coatCuePending)
            {
                TryPendingCoatCue();
                return;
            }
            if (pet.Verify && mint && changedTop && !removedCoat)
                Debug.Log($"Mint coat restored at {now:F2}s, eligible at {state.NextRemark:F2}s, clicks {clicksUntilRemark}, returns {state.RestoresUntilLine}, busy {source.isPlaying}");
            if (clicksUntilRemark < 0 || now < state.NextRemark || source.isPlaying) return;
            VoiceCue cue;
            if (restoredCoat && --state.RestoresUntilLine <= 0)
                cue = VoiceCue.CoatOn;
            else if (clicksUntilRemark == 0 && !(keqing && restoredCoat))
                cue = VoiceCue.OutfitRemark;
            else return;
            if (Play(cue))
            {
                clicksUntilRemark = -1;
                state.NextRemark = now + OutfitRemarkCooldown;
                if (cue == VoiceCue.CoatOn) state.RestoresUntilLine = random.Next(2, 5);
            }
        }

        internal void TryPendingCoatCue()
        {
            if (!coatCuePending) return;
            bool coatIsOff = pet.IsColumbina ? pet.settings.MoonCloakStage != 0 : pet.IsDafeiyu ? pet.settings.FishApronOff : pet.IsLacrimosa ? pet.settings.CoatStage != 0 : pet.IsKeqing ? pet.settings.KeqingTopStage != 0 : (pet.settings.MintOriginalLook ? pet.settings.MintCapeOff : pet.settings.MintCoatOff);
            if (!coatIsOff || pet.settings.QuietMode || pet.Motion2.IsExiting)
                coatCuePending = false;
            else if (Play(VoiceCue.CoatOff))
            {
                coatCuePending = false;
                if (pet.IsKeqing) clicksUntilRemark = -1;
                CurrentOutfit.NextRemark = Math.Max(CurrentOutfit.NextRemark, pet.Now + source.clip.length + OutfitClickGap);
            }
        }

        internal void PlayConversation(string topic,int step)
        {
            if(pet.IsColumbina){
                if(step==0) PlayNamed(topic, true);
                else source.Stop();
                return;
            }
            if(!pet.IsDafeiyu){Play(step==0?VoiceCue.Chat:VoiceCue.Reply);return;}
            string feeling=topic=="token"&&step==1||topic=="tail"&&step==2?"pout":step==0?"surprise":"happy";
            pet.FishOutfit.Express(feeling,pet.Now);
            PlayNamed("talk-"+topic+"-"+step, true);
        }

        void PlayNamed(string name, bool interrupt)
        {
            if(!enabled||source.volume<=0||pet.settings.QuietMode||(!interrupt&&source.isPlaying))return;
            string path=pet.Actor+"/"+pet.Language+"/"+name;
            if(!clips.TryGetValue(path,out var clip))clips[path]=clip=Resources.Load<AudioClip>("Voice/"+path);
            if(!clip)return;
            source.Stop();
            source.clip=clip;
            source.Play();
            LastLanguage=pet.Language;
        }

        internal bool Play(VoiceCue cue)
        {
            if(pet.FishOutfit){
                if(cue==VoiceCue.Tap||cue==VoiceCue.CoatOff)pet.FishOutfit.Express("surprise",pet.Now);
                if(cue==VoiceCue.OutfitRemark)pet.FishOutfit.Express("pout",pet.Now);
                if(cue==VoiceCue.Stroke||cue==VoiceCue.Land)pet.FishOutfit.Express("happy",pet.Now);
            }
            if (!enabled || source.volume <= 0) return false;
            bool farewell = cue == VoiceCue.Exit || cue == VoiceCue.NightExit;
            bool reaction = cue == VoiceCue.Tap || cue == VoiceCue.Stroke || cue == VoiceCue.Drag;
            if (!farewell && source.isPlaying) return false;
            if (reaction && pet.Now < nextReaction) return false;
            var clip = Select(pet.Actor, pet.Language, cue, out var language);
            if (!clip) return false;
            source.Stop();
            source.clip = clip;
            source.Play();
            LastLanguage = language;
            if (reaction) nextReaction = pet.Now + clip.length + 2.5;
            return true;
        }
    }
}
