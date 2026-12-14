using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        internal IEnumerator VerifyLiveDraftRestore(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(1);
            OpenCodex();
            double deadline = pet.Now+75;
            while ((!codex.SignedIn || !codex.DraftCatalogReady || codex.ProjectLoading) && pet.Now<deadline)
                yield return null;
            check(codex.SignedIn && codex.DraftCatalogReady,"Signed-in local Codex backend and account catalog available");
            var project = codex.Projects.FirstOrDefault(p => p.Roots?.Length>0);
            check(project != null,"Project accessible through real Codex project API");
            string marker = Path.Combine(folder,"draft-targets.txt");
            bool seed = Array.IndexOf(Environment.GetCommandLineArgs(),"--seed-drafts")>=0;
            const string projectDraft = "Local project draft — 未发送";
            const string chatDraft = "Local chat draft — 未发送";
            if (seed)
            {
                var chat = codex.Chats.FirstOrDefault(c => c.Directory!=null && c.Id!=null);
                check(chat != null,"Existing thread available for local draft");
                NewProjectChat(project);
                codex.Directory=folder;
                codex.Draft=projectDraft;
                codex.Select(chat);
                codex.Draft=chatDraft;
                desktop.CloseMenu();
                File.WriteAllLines(marker,new[]{project.Id,chat.Id});
                check(!codex.DraftSaveFailed,"Closing Codex panel flushed isolated drafts without sending");
            }
            else
            {
                var targets=File.ReadAllLines(marker);
                yield return null;
                check(codex.Selected?.Id==targets[1] && !projectPicker && codex.Draft==chatDraft,
                    "First open automatically restored real thread into the input view after restart");
                project=codex.Projects.Find(p=>p.Id==targets[0]);
                NewProjectChat(project);
                check(codex.Draft==projectDraft && codex.Directory==folder,"Project input and selected work folder restored independently");
            }
        }

        internal IEnumerator VerifyWorkCompanion(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(2);
            string draftFile = Path.Combine(folder,"work-test-drafts.json");
            string settingsFile = Path.Combine(folder,"work-test-settings.xml");
            const string project = "new/project-test", thread = "existing-chat";
            const string text = "整理桌宠的修改记录\\n日本語 / English  ✨";
            bool seed = Array.IndexOf(Environment.GetCommandLineArgs(),"--seed-drafts") >= 0;
            var store = new CodexDraftStore(draftFile);
            if (seed)
            {
                store.Set(project,text,folder);
                store.Set(thread,"thread text",folder);
                yield return new WaitForSecondsRealtime(.55f);
                store.Flush(false);
                check(File.Exists(draftFile) && !store.Failed,"Debounced Unicode drafts saved before exit");
                BeginWork(45);
                AddNotice(new CodexActivity.Alert { Thread=thread, State=CodexDesk.State.Ready });
                pet.settings.Save(settingsFile);
                check(pet.Working && pet.settings.WorkCompletions==1,"Active session and count staged for process restart");
                yield break;
            }
            check(store.Get(project)?.Text == text && store.Get(project).Directory == folder,"Second player restores project draft, line breaks and directory");
            check(store.Get(thread)?.Text == "thread text" && store.Latest==thread,"Second player restores independent chat and most recent destination");
            store.Set(thread,"edited after submission",folder);
            store.Accepted(thread,"thread text");
            check(store.Get(thread)?.Text=="edited after submission","Delayed acceptance preserves newer edits");
            store.Accepted(thread,"edited after submission");
            var reopened = new CodexDraftStore(draftFile);
            check(reopened.Get(thread)==null && reopened.Get(project)?.Text==text,"Accepted send clears only its own draft on disk");
            store.Set(project,"",folder);
            store.Flush(true);
            check(new CodexDraftStore(draftFile).Latest==null,"Manually emptied draft stays empty after restart");

            string broken = Path.Combine(folder,"damaged-test-draft.json");
            File.WriteAllText(broken,"broken data");
            var recovery = new CodexDraftStore(broken);
            check(recovery.Failed,"Damaged draft file reports an error");
            recovery.Set(thread,"recoverable",folder);
            recovery.Flush(true);
            check(!recovery.Failed && new CodexDraftStore(broken).Get(thread)?.Text=="recoverable" &&
                  Directory.GetFiles(folder,"damaged-test-draft.json.unreadable-*").Any(path=>File.ReadAllText(path)=="broken data"),
                  "Next edit repairs storage and retains the unreadable original");
            var saved = Settings.Load(settingsFile);
            check(saved.WorkUntilUtc>DateTime.UtcNow.Ticks && saved.WorkCompletions==1,"Session deadline and deferred count survive a real process restart");
            bool chat = pet.settings.ChatEnabled, roam=pet.settings.AutoRelocate, quiet=pet.settings.QuietMode;
            BeginWork(25);
            AddNotice(new CodexActivity.Alert{ Thread=thread, State=CodexDesk.State.Ready });
            AddNotice(new CodexActivity.Alert{ Thread=thread, State=CodexDesk.State.Failed });
            AddNotice(new CodexActivity.Alert{ Thread=thread, State=CodexDesk.State.NeedsInput });
            check(pet.settings.WorkCompletions==1 && pet.settings.WorkFailures==1 && bubbles.Count==1 && bubbles.Peek().State==CodexDesk.State.NeedsInput,"Only actionable notice bubbles during focus");
            bubbles.Clear();
            check(!pet.Roaming.TryBegin(pet.Now),"Focus blocks automatic travel");
            pet.settings.ChatEnabled=true;
            CheckChat(pet.Now+3600);
            check(!Talking,"Focus suppresses proactive conversation");
            pet.settings.ChatEnabled=chat;
            pet.settings.WorkUntilUtc=DateTime.UtcNow.AddSeconds(-1).Ticks;
            UpdateWorkSession();
            check(!pet.Working && bubbles.Count==1 && bubbles.Peek().WorkSummary && inbox[0].Detail.Contains("1"),"Expired session produces one local break reminder and summary");
            UpdateWorkSession();
            check(bubbles.Count==1,"Repeated ticks do not repeat the summary");
            bubbles.Clear();
            BeginWork(60);
            EndWork(false);
            check(!pet.Working && bubbles.Count==0 && pet.settings.ChatEnabled==chat && pet.settings.AutoRelocate==roam && pet.settings.QuietMode==quiet,"Early end preserves previous preferences and stays quiet");
            pet.SetQuiet(true);
            BeginWork(45);
            EndWork(true);
            check(bubbles.Count==0 && inbox[0].WorkSummary,"Quiet preference keeps the summary inside the inbox");
            pet.SetQuiet(false);
            pet.SetFps(60);
            pet.settings.IdleSaver=true;
            // Count actual inactivity. Startup, a late arrival or a pointer passing
            // across the pet can reset the timer after this coroutine starts.
            check(!pet.IsIdleRendering,"Startup and recent activity prevent immediate throttling");
            double deadline=pet.Now+FullPet.IdleDelaySeconds+20;
            while(!pet.IsIdleRendering && pet.Now<deadline) yield return null;
            check(pet.IsIdleRendering && Application.targetFrameRate==15,"Player reaches 15 FPS idle cap");
            float start=Time.realtimeSinceStartup;
            int frames=Time.frameCount;
            yield return new WaitForSecondsRealtime(3);
            float actual=(Time.frameCount-frames)/(Time.realtimeSinceStartup-start);
            check(actual>8 && actual<22,"Measured idle FPS "+actual.ToString("F1"));
            desktop.OpenMenu();
            yield return new WaitForSecondsRealtime(.15f);
            check(!pet.IsIdleRendering && Application.targetFrameRate==60,"Opening menu wakes the 60 FPS setting");
            desktop.CloseMenu();
            pet.SetFps(30);
            pet.settings.IdleSaver=false;
            pet.UpdateIdleFrameRate(pet.Now+60);
            check(Application.targetFrameRate==30 && !pet.IsIdleRendering,"Fixed 30 FPS preserved when saver is disabled");
        }
    }
}
