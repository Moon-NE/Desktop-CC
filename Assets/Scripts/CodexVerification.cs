using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        static bool CodexVerification => Array.IndexOf(Environment.GetCommandLineArgs(), "--codex-check") >= 0;

        internal IEnumerator VerifyHandoff(string folder, Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.6f);
            OpenCodex();
            double deadline = pet.Now + 60;
            while (!codex.CanSend && pet.Now < deadline) yield return null;
            check(codex.CanSend,"Signed-in Codex available");
            projectPicker = activityOpen = codexList = false;
            codex.NewChat();
            string work = Path.Combine(folder,"handoff-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            codex.Directory = work;
            var fast = codex.Models.FirstOrDefault(m => m.Efforts.Contains("low"));
            if (fast != null) { pet.settings.CodexModel=fast.Id; pet.settings.CodexEffort="low"; }
            codex.Draft="桌宠交接验证第一轮。只回复 PET_ONE，不使用工具。";
            codex.SendDraft();
            deadline = pet.Now + 150;
            while (codex.Busy && pet.Now < deadline) yield return null;
            check(codex.Status == CodexDesk.State.Ready && codex.Transcript.Contains("PET_ONE"),"Pet completed first turn: "+codex.Error);
            string id = codex.Selected.Id;
            Debug.Log("MINT_HANDOFF_THREAD "+id);
            deadline = pet.Now + 360;
            while (!codex.Transcript.Contains("Codex  ·  APP_TWO") && pet.Now < deadline) yield return null;
            check(codex.Selected.Id == id && codex.Transcript.Contains("Codex  ·  APP_TWO"),"App reply automatically appeared in the same open pet chat");
            Debug.Log("MINT_HANDOFF_APP_REPLY "+id+" panelOpen="+codexOpen);
            if (!codexOpen) OpenCodex();
            codex.Draft="桌宠交接验证第三轮。只回复 PET_THREE，不使用工具。";
            codex.SendDraft();
            deadline = pet.Now + 180;
            while ((codex.Busy || !codex.Transcript.Contains("Codex  ·  PET_THREE")) && pet.Now < deadline) yield return null;
            check(codex.Selected.Id == id && codex.Transcript.Contains("Codex  ·  PET_THREE"),"Pet completed third turn in original chat: "+codex.Error);
            Debug.Log("MINT_HANDOFF_PET_REPLY "+id);
            codex.Draft="fixture draft";
            var chat=codex.Selected;
            codex.NewChat();
            check(codex.Draft=="","New task has separate draft");
            codex.Select(chat);
            check(codex.Draft=="fixture draft","Returning to original chat restores its draft");
            check(inbox.Any(a=>a.Thread==id && a.Key!=null && a.State==CodexDesk.State.Ready),"Pet-originated chat receives external completion alert");
        }

        internal IEnumerator VerifyCodexModels(string folder, Action<bool, string> check)
        {
            yield return new WaitForSecondsRealtime(.6f);
            OpenCodex();
            var deadline = pet.Now + 35;
            while (codex.Models.Count == 0 && !codex.ModelLoadFailed && pet.Now < deadline) yield return null;
            check(codex.Models.Count > 0, "Local Codex returned a model catalog");
            var expected = Environment.GetEnvironmentVariable("MINT_EXPECT_CODEX_MODELS");
            if (!string.IsNullOrEmpty(expected))
                check(codex.Models.Select(m => m.Id).OrderBy(id => id).SequenceEqual(expected.Split(',').OrderBy(id => id)),
                    "Picker matches runtime catalog: " + string.Join(", ", codex.Models.Select(m => m.Id)));
            var defaultModel = codex.Models[0];
            check((string)codex.TurnOptions("fixture", false)["model"] == defaultModel.Id &&
                codex.TurnOptions("fixture", true)["model"] == null, "Automatic uses the default for new tasks and inherits on original chats");

            var model = codex.Models.FirstOrDefault(m => m != defaultModel && m.Efforts.Length > 1)
                ?? codex.Models.FirstOrDefault(m => m.Efforts.Length > 1);
            check(model != null, "Catalog provides reasoning choices");
            var effort = model.Efforts.Last();
            pet.settings.CodexModel = model.Id;
            pet.settings.CodexEffort = effort;
            foreach (bool original in new[] { false, true })
            {
                var turn = codex.TurnOptions("fixture", original);
                check((string)turn["model"] == model.Id && (string)turn["effort"] == effort,
                    "Explicit model and effort are included for " + (original ? "original chats" : "new, owned and copied tasks"));
            }
            var prefs = Path.Combine(folder, "codex-models-check.xml");
            pet.settings.Save(prefs);
            var saved = Settings.Load(prefs);
            check(saved.CodexModel == model.Id && saved.CodexEffort == effort, "Model and effort survive settings reload");

            projectPicker = codexList = activityOpen = false;
            modelPicker = true;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "codex-models-check.png"));
            yield return null;
            modelPicker = false;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "codex-model-button.png"));
            yield return null;
            pet.settings.CodexEffort = "retired-effort";
            check(codex.ChosenEffort == model.DefaultEffort, "A retired effort falls back to the model default");
            pet.settings.CodexModel = "retired-model";
            check((string)codex.TurnOptions("fixture", false)["model"] == defaultModel.Id &&
                codex.TurnOptions("fixture", true)["model"] == null, "A retired model falls back to Auto");
            desktop.CloseMenu();
        }

        IEnumerator CheckCodex()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--workspace-check") >= 0)
            {
                yield return CheckWorkspace();
                yield break;
            }
            var sourceId = Environment.GetEnvironmentVariable("CODEX_THREAD_ID");
            var deadline = pet.Now + 150;
            bool readOnlyCheck = Array.IndexOf(Environment.GetCommandLineArgs(), "--codex-readonly-check") >= 0;
            while (!desktop.Ready && pet.Now < deadline) yield return null;
            yield return new WaitForEndOfFrame();
            var figure = desktop.CurrentFigureBounds;
            var bounds = desktop.WindowBounds;
            int x = (figure.Left + figure.Right) / 2 - bounds.Left, y = (figure.Top + figure.Bottom) / 2 - bounds.Top;
            var location = new IntPtr((y << 16) | (x & 0xffff));
            SingleInstance.PostMessage(desktop.Handle, 0x201, IntPtr.Zero, location);
            SingleInstance.PostMessage(desktop.Handle, 0x202, IntPtr.Zero, location);
            SingleInstance.PostMessage(desktop.Handle, 0x203, IntPtr.Zero, location);
            SingleInstance.PostMessage(desktop.Handle, 0x202, IntPtr.Zero, location);
            var clickDeadline = pet.Now + 8;
            while (!IsCodexPanel && pet.Now < clickDeadline) yield return null;
            if (!IsCodexPanel) { FinishCodexCheck("double_click"); yield break; }
            Debug.Log("MINT_CODEX_CHECK double_click=ok");
            while (!codex.CanSend && pet.Now < deadline)
            {
                if (codex.Status == CodexDesk.State.Failed) { FinishCodexCheck("connection"); yield break; }
                yield return null;
            }
            if (!codex.CanSend) { FinishCodexCheck("account_or_model"); yield break; }

            while ((codex.ProjectLoading || codex.ReadingCatalog || codex.Chats.Count == 0) && pet.Now < deadline) yield return null;
            var chat = codex.Chats.FirstOrDefault(candidate => candidate.Id == sourceId);
            if (chat == null) { FinishCodexCheck("existing_chat"); yield break; }
            var project = codex.ProjectFor(chat);
            if (project == null || !project.Roots.Any(p => string.Equals(p, chat.Directory, StringComparison.OrdinalIgnoreCase))) { FinishCodexCheck("current_project_membership"); yield break; }
            BrowseProject(project);
            Debug.Log("MINT_CODEX_CHECK projects=" + codex.Projects.Count + " current_project_chats=" + codex.Chats.Count(c => codex.ProjectFor(c)?.Id == project.Id));
            yield return new WaitForEndOfFrame();
            codexList = false;
            codex.Select(chat);
            while (codex.Busy && pet.Now < deadline) yield return null;
            if (codex.Status == CodexDesk.State.Failed || string.IsNullOrWhiteSpace(codex.Transcript))
            { FinishCodexCheck("recent_reply"); yield break; }
            Debug.Log("MINT_CODEX_CHECK read_existing_chat=ok");

            var replayHome = Environment.GetEnvironmentVariable("MINT_CODEX_REPLAY_HOME");
            if (readOnlyCheck && !string.IsNullOrEmpty(replayHome))
            {
                var id = "f002cafe-2222-4333-8444-555555555555";
                codex.RegisterReplay(new CodexDesk.Chat { Id = id, Title = "Codex test",
                    Path = Path.Combine(replayHome, "sessions", "case.jsonl") });
                desktop.CloseMenu();
                Debug.Log("MINT_CODEX_CHECK watcher_listening");
                while (inbox.Count(x => x.Thread == id) < 3 && pet.Now < deadline) yield return null;
                var events = inbox.Where(x => x.Thread == id).ToList();
                if (!events.Any(x => x.State == CodexDesk.State.Ready) || !events.Any(x => x.State == CodexDesk.State.Failed) ||
                    !events.Any(x => x.State == CodexDesk.State.NeedsInput) || events.Count != 3 || !codexNotice)
                { FinishCodexCheck("external_activity"); yield break; }
                Debug.Log("MINT_CODEX_CHECK external_replay=completion+error+question dedup=ok bubble=ok");
            }
            if (readOnlyCheck) { FinishCodexCheck(null); yield break; }
            codex.Draft = "这是一次隔离的桌宠集成测试。请调用 request_user_input 问一个两选一的问题，选项是「薄荷」和「刻晴」。收到任何一个选项后直接回复 MINT_CODEX_REPLY_OK，不需要再次询问，也不要执行其他操作。";
            codex.SendDraft();
            desktop.CloseMenu();
            while ((!codexNotice || codex.Question?.Questions == null) && codex.Status != CodexDesk.State.Failed &&
                codex.Status != CodexDesk.State.Ready && pet.Now < deadline)
                yield return null;
            if (codex.Question?.Questions == null || !codexNotice || codex.Selected.Id == sourceId)
            { FinishCodexCheck("fork_question_notice"); yield break; }
            Debug.Log("MINT_CODEX_CHECK ephemeral_fork=ok question_notice=ok");

            OpenCodex();
            yield return new WaitForEndOfFrame();
            SaveCodexCheckImage("需要回答.png");
            AnswerCheckQuestion();
            desktop.CloseMenu();
            int extraQuestions = 0;
            while ((!codexNotice || codex.Status != CodexDesk.State.Ready) && codex.Status != CodexDesk.State.Failed && pet.Now < deadline)
            {
                if (codex.Question?.Questions != null && extraQuestions < 3)
                {
                    AnswerCheckQuestion();
                    extraQuestions++;
                    if (codexNotice) desktop.CloseMenu();
                }
                yield return null;
            }
            if (!codexNotice || codex.Status != CodexDesk.State.Ready || !codex.Transcript.Contains("MINT_CODEX_REPLY_OK"))
            { FinishCodexCheck("answer_completion_notice"); yield break; }
            Debug.Log("MINT_CODEX_CHECK answer_received=ok completion_notice=ok");
            yield return new WaitForEndOfFrame();
            SaveCodexCheckImage("处理完成.png");
            yield return null;
            yield return null;
            FinishCodexCheck(null);
        }

        IEnumerator CheckWorkspace()
        {
            double deadline = pet.Now + 70;
            while (!desktop.Ready && pet.Now < deadline) yield return null;
            OpenCodex();
            codex.NewChat();
            projectPicker = codexList = activityOpen = false;
            codex.Draft = "工作区测试";
            yield return new WaitForSecondsRealtime(.6f);
            var compact = desktop.MenuBounds;
            // Exercise the same native button input used by a desktop click.
            Action clickSize = () =>
            {
                var panelBounds = desktop.MenuBounds;
                var window = desktop.WindowBounds;
                float scale = panelBounds.Width / Width;
                int px = panelBounds.Right - (int)(66*scale) - window.Left;
                int py = panelBounds.Top + (int)(22*scale) - window.Top;
                var point = new IntPtr((py<<16) | (px&0xffff));
                SingleInstance.PostMessage(desktop.Handle,0x200,IntPtr.Zero,point);
                SingleInstance.PostMessage(desktop.Handle,0x201,new IntPtr(1),point);
                SingleInstance.PostMessage(desktop.Handle,0x202,IntPtr.Zero,point);
            };
            clickSize();
            yield return new WaitForSecondsRealtime(1);
            var large = desktop.MenuBounds;
            if (!ExpandedWorkspace || large.Width <= compact.Width || large.Height <= compact.Height || codex.Draft != "工作区测试")
            { FinishCodexCheck("expand"); yield break; }
            if (SeatPlanner.Overlaps(large,desktop.CurrentFigureBounds)) { FinishCodexCheck("expanded_overlaps_pet"); yield break; }
            var layoutWork = new Native.Rect { Left = -1920, Right = 0, Top = 0, Bottom = 1040 };
            foreach (var dpi in new[] { 1.0, 1.25, 1.5 })
            foreach (var x in new[] { -1880, -1080, -245 })
            foreach (var y in new[] { 18, 400, 750 })
            {
                var f = new Native.Rect { Left=x, Top=y, Right=x+205, Bottom=y+265 };
                var a = MenuPlacement.ExpandedBeside(layoutWork,f,dpi);
                int gap = (int)Math.Round(10*dpi);
                if (SeatPlanner.Overlaps(a,f) || a.Left<layoutWork.Left || a.Right>layoutWork.Right ||
                    a.Top<layoutWork.Top || a.Bottom>layoutWork.Bottom ||
                    !(a.Left==f.Right+gap || a.Right==f.Left-gap || a.Top==f.Bottom+gap || a.Bottom==f.Top-gap))
                { FinishCodexCheck("beside_layout"); yield break; }
            }
            Debug.Log("MINT_WORKSPACE compact=" + compact.Width + "x" + compact.Height + " expanded=" + large.Width + "x" + large.Height);
            clickSize();
            yield return new WaitForSecondsRealtime(.7f);
            if (ExpandedWorkspace || codex.Draft != "工作区测试") { FinishCodexCheck("restore_draft"); yield break; }
            Debug.Log("MINT_WORKSPACE 27 anchored layouts and native restore verified");
            clickSize();
            yield return new WaitForSecondsRealtime(.7f);
            while (!codex.CanSend && pet.Now < deadline) yield return null;
            if (!codex.CanSend) { FinishCodexCheck("workspace_account"); yield break; }
            Debug.Log("MINT_WORKSPACE account and models ready");
            string directory = Environment.GetEnvironmentVariable("MINT_CODEX_EVIDENCE");
            codex.Directory = directory;
            var model = codex.Models.FirstOrDefault(m => m.Efforts.Contains("low"));
            if (model != null) { pet.settings.CodexModel = model.Id; pet.settings.CodexEffort = "low"; }
            if (!ExpandedWorkspace) { FinishCodexCheck("second_expand"); yield break; }
            yield return new WaitForEndOfFrame();
            SaveCodexCheckImage("workspace-beside.png");
            string probe = Path.Combine(directory, "workspace-check.txt");
            codex.Draft = "使用一个只读命令读取下面这个文件，只回复其中的内容。\n@file \"" + probe + "\"";
            codex.SendDraft();
            deadline = pet.Now + 160;
            while ((!codex.CanSteer || string.IsNullOrEmpty(codex.WorkLog)) && codex.Busy && pet.Now < deadline) yield return null;
            if (!codex.CanSteer) { FinishCodexCheck("steer_available"); yield break; }
            codex.Draft = "仍须用命令读取 workspace-check.txt；最终答复第一行输出文件的实际内容，第二行输出 PET_STEER_OK，仅在聊天答复中添加第二行，保持测试文件原样。";
            codex.Steer();
            Debug.Log("MINT_WORKSPACE sent task and steering");
            while (codex.Busy && pet.Now < deadline) yield return null;
            if (codex.Status != CodexDesk.State.Ready || !codex.LastReply.Contains("PET_WORKSPACE_OK") || !codex.WorkLog.Contains("$ "))
            { Debug.Log("MINT_WORKSPACE fixture reply=" + codex.LastReply + " activity=" + codex.WorkLog); FinishCodexCheck("workspace_command_reply"); yield break; }
            if (!codex.LastReply.Contains("PET_STEER_OK") || codex.Draft.Length != 0)
            { FinishCodexCheck("workspace_steer_reply"); yield break; }
            yield return new WaitForEndOfFrame();
            SaveCodexCheckImage("workspace-chat.png");
            showWork = true;
            yield return new WaitForSecondsRealtime(.4f);
            SaveCodexCheckImage("workspace-activity.png");
            yield return new WaitForSecondsRealtime(.5f);
            Debug.Log("MINT_WORKSPACE command, output, reply verified");
            FinishCodexCheck(null);
        }

        void AnswerCheckQuestion()
        {
            var prompt = codex.Question;
            var option = prompt.Questions[prompt.Index]["options"]?.FirstOrDefault();
            codex.AnswerQuestion((string)option?["label"] ?? "薄荷");
        }

        static void SaveCodexCheckImage(string filename)
        {
            var checkDirectory = Environment.GetEnvironmentVariable("MINT_CODEX_EVIDENCE");
            if (string.IsNullOrEmpty(checkDirectory) || !Directory.Exists(checkDirectory)) return;
            ScreenCapture.CaptureScreenshot(Path.Combine(checkDirectory, filename));
        }

        void FinishCodexCheck(string error)
        {
            if (error == null) Debug.Log("MINT_CODEX_CHECK_OK");
            else Debug.LogError("MINT_CODEX_CHECK_FAILED stage=" + error + " state=" + codex.Status + " error=" + codex.Error);
            codex.Dispose();
            Application.Quit(error == null ? 0 : 3);
        }
    }
}
