using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace MintUnityFull
{
    internal sealed class Settings
    {
        internal double Size = Motion.DefaultSize, X = double.NaN, Y = double.NaN, Lift;
        internal bool Free, AutoActions = true;
        internal int AutoIntervalSeconds = 30;
        readonly Dictionary<string,HashSet<string>> disabledMotions = new Dictionary<string,HashSet<string>>();
        internal HashSet<string> DisabledMotions(string actor)
        {
            if (!disabledMotions.TryGetValue(actor, out var clips))
                disabledMotions[actor] = clips = new HashSet<string>(StringComparer.Ordinal);
            return clips;
        }
        internal int Posture;
        internal int FrameRate = 60;
        internal bool IdleSaver = true;
        internal bool EnterSends;
        internal long WorkUntilUtc;
        internal int WorkCompletions, WorkFailures;
        internal int GraphicsQuality = 1, AntiAliasing = 4, SupportedPosture = 3;
        internal bool AutoRelocate = true;
        internal bool QuietMode, LockPosition;
        internal bool MouseTracking = true;
        internal string Character = "lacrimosa";
        internal int CoatStage, SkirtStage;
        internal bool ShoesOff;
        internal string MoonTalkHistory = "";
        internal bool MoonMaskOff, MoonShoesOff;
        internal int MoonCloakStage;
        internal string FishTalkHistory = "";
        internal int FishSleeveStage, FishSkirtStage;
        internal bool FishStockings, FishShoesOff;
        internal bool FishApronOff => FishSkirtStage > 0;
        internal bool MintCoatOff, MintShoesOff, MintOriginalLook;
        internal bool MintCapeOff, MintBootTrimOff;
        internal int MintSkirtStage;
        internal int KeqingTopStage;
        internal bool KeqingShortSkirt, KeqingShoesOff;
        internal bool UseKeqing => Character == "keqing";
        internal int RelocateMinutes = 5;
        internal bool ChatEnabled = true;
        internal string MintTalkHistory = "", KeqingTalkHistory = "", LacrimosaTalkHistory = "";
        internal int ChatSeconds = 60;
        internal int VoiceVolume = 100, LastAudibleVolume = 100;
        internal static readonly int[] ChatIntervals = {15,60,300,900};
        internal string UiLanguage = "zh";
        internal string CodexModel = "", CodexEffort = "";
        internal bool CodexExpanded;
        internal static string FilePath { get { return Path.Combine(System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath), "settings.xml"); } }
        internal bool ReadFailed { get; private set; }
        internal bool SaveFailed { get; private set; }

        internal static Settings Load()
        { return Load(FilePath); }
        internal static Settings Load(string path)
        {
            Settings s = new Settings();
            try
            {
                using var input = File.OpenRead(path);
                XmlReaderSettings options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                XmlDocument doc = new XmlDocument(); doc.XmlResolver = null;
                using (XmlReader reader = XmlReader.Create(input, options)) doc.Load(reader);
                XmlElement e = doc.DocumentElement;
                // 4.0.0 wardrobe settings also shipped with the legacy <settings> root.
                if (e?.Name != "mint" && e?.Name != "settings") throw new XmlException("Unknown settings root.");
                foreach (XmlElement entry in e.SelectNodes("motionOptions/actor"))
                {
                    string id = entry.GetAttribute("id");
                    if (id.Length > 0) s.DisabledMotions(id).UnionWith(
                        entry.GetAttribute("disabled").Split(new[]{','}, StringSplitOptions.RemoveEmptyEntries));
                }
                s.Size = Motion.Clamp(Read(e, "size", s.Size), Motion.MinSize, Motion.MaxSize);
                s.X = Read(e, "x", double.NaN); s.Y = Read(e, "y", double.NaN);
                s.Lift = Motion.Clamp(Read(e, "lift", 0), 0, 240); s.Free = e.GetAttribute("mode") == "free";
                s.AutoActions = e.GetAttribute("auto") != "false";
                s.AutoIntervalSeconds = (int)Motion.Clamp(Read(e, "autoSeconds", 30), 1, 999);
                s.UiLanguage = Localization.Normalize(e.GetAttribute("language"));
                s.CodexModel = e.GetAttribute("codexModel");
                s.CodexEffort = e.GetAttribute("codexEffort");
                s.CodexExpanded = e.GetAttribute("codexExpanded") == "true";
                s.LastAudibleVolume = (int)Motion.Clamp(Read(e, "lastAudibleVolume", 100), 1, 100);
                s.VoiceVolume = (int)Motion.Clamp(Read(e, "voiceVolume", 100), 0, 100);
                s.FrameRate = (int)Motion.Clamp(Read(e, "fps", 30), 15, 60);
                s.EnterSends = e.GetAttribute("sendShortcut") == "enter";
                s.IdleSaver = e.GetAttribute("idleSaver") != "false";
                long.TryParse(e.GetAttribute("workUntilUtc"), out s.WorkUntilUtc);
                if (s.WorkUntilUtc < 0 || s.WorkUntilUtc > DateTime.UtcNow.AddHours(2).Ticks) s.WorkUntilUtc = 0;
                s.WorkCompletions = (int)Motion.Clamp(Read(e, "workCompletions", 0), 0, 1000000);
                s.WorkFailures = (int)Motion.Clamp(Read(e, "workFailures", 0), 0, 1000000);
                string quality=e.GetAttribute("quality");s.GraphicsQuality=quality=="low"?0:quality=="high"?2:1;
                int aa=(int)Read(e,"aa",4);s.AntiAliasing=aa==2||aa==4||aa==8?aa:0;
                s.SupportedPosture=(int)Motion.Clamp(Read(e,"supportedPosture",3),1,MotionLibraryV2.PoseCount-1);
                string posture=e.GetAttribute("posture");
                s.Posture = posture switch {
                    "frontProne" => 9, "angledProne" => 10, "rearProne" => 11,
                    "wSeat" => MotionLibraryV2.WSeatPose,
                    "crossSeatFront" => MotionLibraryV2.FrontCrossSeatPose,
                    "crossSeatSide" => MotionLibraryV2.SideCrossSeatPose,
                    "recline" or "sideLying" => 5,
                    "original" or "mintSit0" => 3,
                    "alternate" or "mintSit1" => 4,
                    "lying" => 2, "standing" => 0, _ => 1
                };
                if(!e.HasAttribute("supportedPosture")&&MotionLibraryV2.IsOrdinarySeat(s.Posture))s.SupportedPosture=s.Posture;
                s.SupportedPosture=s.OrdinarySupportedPosture;
                if(MotionLibraryV2.IsAutomaticSeat(s.Posture))s.Posture=s.SupportedPosture;
                bool oldPoses = e.GetAttribute("autoPostures") == "true";
                if(e.HasAttribute("autoBehavior"))s.AutoActions=e.GetAttribute("autoBehavior")!="false";
                else if(!s.AutoActions&&oldPoses){s.AutoActions=true;s.AutoIntervalSeconds=(int)Motion.Clamp(Read(e,"postureSeconds",60),1,999);}
                if(e.HasAttribute("behaviorSeconds"))s.AutoIntervalSeconds=(int)Motion.Clamp(Read(e,"behaviorSeconds",30),1,999);
                s.MintTalkHistory=e.GetAttribute("mintTalkHistory");
                s.KeqingTalkHistory=e.GetAttribute("keqingTalkHistory");
                s.ChatEnabled=e.GetAttribute("chatEnabled")!="false";
                int chatSeconds=(int)Read(e,"chatSeconds",60);
                if(Array.IndexOf(ChatIntervals,chatSeconds)>=0)s.ChatSeconds=chatSeconds;
                s.AutoRelocate=e.GetAttribute("autoRelocate")!="false";
                s.RelocateMinutes=(int)Motion.Clamp(Read(e,"relocateMinutes",5),1,120);
                s.QuietMode = e.GetAttribute("quiet") == "true";
                s.LockPosition = e.GetAttribute("lockPosition") == "true";
                s.MouseTracking = e.GetAttribute("mouseTracking") != "false";
                s.Character = e.GetAttribute("character");
                if (s.Character != "keqing" && s.Character != "lacrimosa" && s.Character != "dafeiyu" && s.Character != "columbina") s.Character = "mint";
                s.CoatStage = (int)Motion.Clamp(Read(e, "coatStage", 0), 0, 2);
                s.SkirtStage = (int)Motion.Clamp(Read(e, "skirtStage", 0), 0, 3);
                s.ShoesOff = e.GetAttribute("shoesOff") == "true";
                s.KeqingTopStage = (int)Motion.Clamp(Read(e, "keqingTopStage", 0), 0, 2);
                s.KeqingShortSkirt = e.GetAttribute("keqingShortSkirt") == "true";
                s.KeqingShoesOff = e.GetAttribute("keqingShoesOff") == "true";
                s.MintCoatOff = e.GetAttribute("mintCoatOff") == "true";
                s.MintOriginalLook = e.GetAttribute("mintOriginalLook") == "true";
                s.MintCapeOff = e.GetAttribute("mintCapeOff") == "true";
                s.MintBootTrimOff = e.GetAttribute("mintBootTrimOff") == "true";
                if(int.TryParse(e.GetAttribute("mintSkirtStage"),out int mintStage))
                    s.MintSkirtStage=Math.Max(0,Math.Min(2,mintStage));
                s.MintShoesOff = e.GetAttribute("mintShoesOff") == "true";
                s.FishSleeveStage = (int)Motion.Clamp(Read(e, "fishSleeveStage", e.GetAttribute("fishSleevesOff") == "true" ? 2 : 0), 0, 2);
                s.FishSkirtStage = (int)Motion.Clamp(Read(e, "fishSkirtStage", e.GetAttribute("fishApronOff") == "true" ? 1 : 0), 0, 2);
                s.FishStockings = e.GetAttribute("fishStockings") == "true";
                s.FishShoesOff = e.GetAttribute("fishShoesOff") == "true";
                s.MoonMaskOff = e.GetAttribute("moonMaskOff") == "true";
                s.MoonShoesOff = e.GetAttribute("moonShoesOff") == "true";
                s.MoonCloakStage = (int)Motion.Clamp(Read(e,"moonCloakStage",0),0,2);
                s.MoonTalkHistory = e.GetAttribute("moonTalkHistory");
                s.FishTalkHistory = e.GetAttribute("fishTalkHistory");
                s.LacrimosaTalkHistory = e.GetAttribute("lacrimosaTalkHistory");
            }
            catch (FileNotFoundException) { return s; }
            catch (DirectoryNotFoundException) { return s; }
            catch (Exception ex) when (ex is XmlException || ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                Program.Log("Settings unreadable, preserving original: " + ex.GetType().Name);
                return new Settings { ReadFailed = true };
            }
            return s;
        }
        private static double Read(XmlElement e, string name, double fallback)
        {
            double value; return double.TryParse(e.GetAttribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value) ? value : fallback;
        }
        internal void Save()
        { Save(FilePath); }
        int OrdinarySupportedPosture => MotionLibraryV2.IsOrdinarySeat(SupportedPosture)?SupportedPosture:
            MotionLibraryV2.IsOrdinarySeat(Posture)?Posture:3;
        internal void Save(string path)
        {
            if (ReadFailed) return;
            try
            {
                XmlDocument doc = new XmlDocument(); XmlElement e = doc.CreateElement("mint"); doc.AppendChild(e);
                var options = doc.CreateElement("motionOptions");
                foreach (var actor in disabledMotions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (actor.Value.Count == 0) continue;
                    var entry = doc.CreateElement("actor");
                    entry.SetAttribute("id", actor.Key);
                    entry.SetAttribute("disabled", string.Join(",", actor.Value.OrderBy(id => id, StringComparer.Ordinal)));
                    options.AppendChild(entry);
                }
                if (options.HasChildNodes) e.AppendChild(options);
                e.SetAttribute("size", Size.ToString("R", CultureInfo.InvariantCulture));
                e.SetAttribute("x", X.ToString("R", CultureInfo.InvariantCulture)); e.SetAttribute("y", Y.ToString("R", CultureInfo.InvariantCulture));
                e.SetAttribute("lift", Lift.ToString("R", CultureInfo.InvariantCulture)); e.SetAttribute("mode", Free ? "free" : "taskbar");
                e.SetAttribute("auto", AutoActions ? "true" : "false");
                e.SetAttribute("autoSeconds", AutoIntervalSeconds.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("language", Localization.Normalize(UiLanguage));
                e.SetAttribute("codexModel", CodexModel);
                e.SetAttribute("codexEffort", CodexEffort);
                e.SetAttribute("codexExpanded", CodexExpanded ? "true" : "false");
                e.SetAttribute("lastAudibleVolume", LastAudibleVolume.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("voiceVolume", VoiceVolume.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("sendShortcut", EnterSends ? "enter" : "ctrlEnter");
                e.SetAttribute("idleSaver", IdleSaver ? "true" : "false");
                e.SetAttribute("workUntilUtc", WorkUntilUtc.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("workCompletions", WorkCompletions.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("workFailures", WorkFailures.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("fps", FrameRate.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("quality", GraphicsQuality==0?"low":GraphicsQuality==2?"high":"middle");
                e.SetAttribute("aa", AntiAliasing.ToString(CultureInfo.InvariantCulture));
                int supported=OrdinarySupportedPosture;
                e.SetAttribute("supportedPosture", supported.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("version", "2");
                int posture=MotionLibraryV2.IsAutomaticSeat(Posture)?supported:Posture;
                e.SetAttribute("posture", posture switch {
                    9 => "frontProne", 10 => "angledProne", 11 => "rearProne",
                    5 => "sideLying", 4 => "mintSit1", 3 => "mintSit0", 2 => "lying", 1 => "sitting", _ => "standing"
                });
                e.SetAttribute("autoBehavior", AutoActions ? "true" : "false");
                e.SetAttribute("behaviorSeconds", AutoIntervalSeconds.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("mintTalkHistory", MintTalkHistory);
                e.SetAttribute("keqingTalkHistory", KeqingTalkHistory);
                e.SetAttribute("chatEnabled", ChatEnabled ? "true" : "false");
                e.SetAttribute("chatSeconds", ChatSeconds.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("autoRelocate", AutoRelocate ? "true" : "false");
                e.SetAttribute("relocateMinutes", RelocateMinutes.ToString(CultureInfo.InvariantCulture));
                // Keep older executables compatible with the single cadence.
                e.SetAttribute("autoPostures", AutoActions ? "true" : "false");
                e.SetAttribute("quiet", QuietMode ? "true" : "false");
                e.SetAttribute("lockPosition", LockPosition ? "true" : "false");
                e.SetAttribute("mouseTracking", MouseTracking ? "true" : "false");
                e.SetAttribute("character", Character);
                e.SetAttribute("coatStage", CoatStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("skirtStage", SkirtStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("shoesOff", ShoesOff ? "true" : "false");
                e.SetAttribute("keqingTopStage", KeqingTopStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("keqingShortSkirt", KeqingShortSkirt ? "true" : "false");
                e.SetAttribute("keqingShoesOff", KeqingShoesOff ? "true" : "false");
                e.SetAttribute("mintCoatOff", MintCoatOff ? "true" : "false");
                e.SetAttribute("mintOriginalLook", MintOriginalLook ? "true" : "false");
                e.SetAttribute("mintCapeOff", MintCapeOff ? "true" : "false");
                e.SetAttribute("mintBootTrimOff", MintBootTrimOff ? "true" : "false");
                e.SetAttribute("mintSkirtStage", MintSkirtStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("mintShoesOff", MintShoesOff ? "true" : "false");
                e.SetAttribute("fishSleeveStage", FishSleeveStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("fishSkirtStage", FishSkirtStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("fishSleevesOff", FishSleeveStage == 2 ? "true" : "false");
                e.SetAttribute("fishApronOff", FishApronOff ? "true" : "false");
                e.SetAttribute("fishStockings", FishStockings ? "true" : "false");
                e.SetAttribute("fishShoesOff", FishShoesOff ? "true" : "false");
                e.SetAttribute("moonMaskOff", MoonMaskOff ? "true" : "false");
                e.SetAttribute("moonShoesOff", MoonShoesOff ? "true" : "false");
                e.SetAttribute("moonCloakStage", MoonCloakStage.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("moonTalkHistory", MoonTalkHistory);
                e.SetAttribute("fishTalkHistory", FishTalkHistory);
                e.SetAttribute("lacrimosaTalkHistory", LacrimosaTalkHistory);
                e.SetAttribute("postureSeconds", AutoIntervalSeconds.ToString(CultureInfo.InvariantCulture));
                AtomicFile.Write(path, doc.Save);
                SaveFailed = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is XmlException ||
                                       ex is ArgumentException || ex is System.Security.SecurityException)
            {
                if (!SaveFailed) Program.Log("Settings save failed: " + ex.GetType().Name);
                SaveFailed = true;
            }
        }
    }
}

