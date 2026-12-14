using System;
using System.Collections;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MintUnityFull
{
    internal sealed partial class CodexDesk
    {
        internal static IEnumerator VerifyStorage(string folder, Action<bool,string> check)
        {
            string root = Path.Combine(folder, "storage-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(root, "settings.xml");
            System.IO.Directory.CreateDirectory(root);
            foreach (var bad in new[] { "<mint size='321'", "<other/>", "<!DOCTYPE mint><mint/>" })
            {
                File.WriteAllText(path, bad);
                var config = Settings.Load(path);
                config.Save(path);
                check(config.ReadFailed && File.ReadAllText(path) == bad, "Unreadable settings preserved: " + bad);
            }
            File.WriteAllText(path, "<settings fps='30' character='dafeiyu' fishApronOff='true'/>");
            var saved = Settings.Load(path);
            check(!saved.ReadFailed && saved.FishApronOff && saved.Character == "dafeiyu", "Legacy settings root loads");
            saved.VoiceVolume = 43;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                saved.Save(path);
                check(saved.SaveFailed, "Locked destination reports save failure");
            }
            check(Settings.Load(path).VoiceVolume == 100, "Failed replace did not truncate the previous file");
            saved.Save(path);
            var loaded = Settings.Load(path);
            check(!saved.SaveFailed && loaded.VoiceVolume == 43 && loaded.FrameRate == 30 && loaded.FishApronOff,
                  "Retry succeeds and legacy keys survive");
            try { AtomicFile.Write(path, s => { s.WriteByte(1); throw new IOException("simulated disk error"); }); }
            catch (IOException) { }
            check(Settings.Load(path).VoiceVolume == 43 && System.IO.Directory.GetFiles(root, "*.tmp").Length == 0,
                  "Interrupted serialization leaves no partial data or temporary files");

            string id = Guid.NewGuid().ToString();
            string chats = Path.Combine(root, "codex-chats.json"), links = Path.Combine(root, "codex-pending-projects.json");
            using (var desk = new CodexDesk(root, saved))
            {
                desk.Remember(id);
                desk.pendingProjectLinks[id] = "test";
                desk.SavePendingProjectLinks();
            }
            using (var desk = new CodexDesk(root, saved))
                check(desk.owned.Contains(id) && desk.pendingProjectLinks[id]=="test" && !desk.IndexProblem,
                      "Chat ownership and project link round trip");
            File.WriteAllText(chats, "[");
            File.WriteAllText(links, "{");
            using (var desk = new CodexDesk(root, saved))
            {
                desk.Remember(id);
                desk.SavePendingProjectLinks();
                check(desk.IndexProblem && File.ReadAllText(chats)=="[" && File.ReadAllText(links)=="{",
                      "Broken chat and project indexes stay untouched");
            }

            string sessions = Path.Combine(root, "sessions");
            System.IO.Directory.CreateDirectory(sessions);
            string log = Path.Combine(sessions, "test.jsonl");
            var line = new JObject { ["type"]="event_msg", ["timestamp"]=DateTime.UtcNow,
                ["payload"]=new JObject { ["type"]="task_complete", ["turn_id"]="one", ["last_agent_message"]="完成" } }.ToString(Newtonsoft.Json.Formatting.None);
            File.WriteAllText(Path.Combine(root, "outside.jsonl"), line + "\n");
            File.WriteAllText(log, line);
            using var monitor = new CodexActivity(root, DateTime.UtcNow.AddMinutes(-1));
            monitor.Register(new Chat { Id=Guid.NewGuid().ToString(), Path=Path.Combine(sessions, "..", "outside.jsonl") });
            monitor.Register(new Chat { Id=id, Path=log });
            yield return new WaitForSecondsRealtime(1.5f);
            check(!monitor.Next(out _), "No alert for incomplete row or path outside sessions");
            File.AppendAllText(log, "\n");
            yield return new WaitForSecondsRealtime(1.5f);
            check(monitor.Next(out var alert) && alert.Thread==id && alert.Detail=="完成" && !monitor.Next(out _),
                  "A split Unicode row produces exactly one alert");
        }
    }
}
