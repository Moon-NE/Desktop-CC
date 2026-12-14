using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        internal IEnumerator VerifyCliUpdate(string folder, Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.6f);
            double deadline = pet.Now + 40;
            while (!desktop.Ready && pet.Now < deadline) yield return null;
            OpenCodex(false);
            yield return new WaitForSecondsRealtime(.6f);
            yield return ClickCli(Width-146,22);
            check(cliPanel,"Native compact header button opens the version check");
            deadline = pet.Now + 38;
            while (cliUpdate.Status == CodexCliUpdate.Phase.Checking && pet.Now < deadline) yield return null;
            check(cliUpdate.Status == CodexCliUpdate.Phase.Current || cliUpdate.Status == CodexCliUpdate.Phase.Available,
                "Official online check: installed " + cliUpdate.Installed + ", stable " + cliUpdate.Latest + ", " + cliUpdate.Status);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"cli-check.png"));
            yield return null;
            cliPanel=false;
            yield return ClickCli(Width-66,22);
            check(ExpandedWorkspace,"Native expand button remains reachable");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"cli-expanded.png"));
            yield return null;
            desktop.CloseMenu();

            int installations=0;
            var pending=new TaskCompletionSource<string>();
            var update=new CodexCliUpdate(() => Task.FromResult(new[]{"0.147.0","0.175.0"}),v => { installations++; return pending.Task; });
            StartCliUpdates(update);
            update.Check();
            deadline=pet.Now+30;
            while (!cliBubble && pet.Now<deadline) yield return null;
            check(cliBubble && installations==0 && update.Status==CodexCliUpdate.Phase.Available,"Available version displays character dialog without installing");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"cli-invitation.png"));
            yield return null;
            yield return ClickCli(Width*.75f,CanvasHeight-22);
            check(!IsOpen && installations==0,"Later dismisses the invitation and keeps the installed version");

            OpenCodex(false);
            yield return ClickCli(Width-146,22);
            check(cliPanel && update.Status==CodexCliUpdate.Phase.Available,"Manual check can reopen a deferred update");
            yield return ClickCli(Width/2-68,52+168-22);
            deadline=pet.Now+40;
            while(installations==0 && pet.Now<deadline) yield return null;
            check(installations==1 && codex.CliUpdating,"Confirm starts one installation and holds new tasks");
            pending.SetResult("0.175.0");
            yield return null;
            yield return null;
            check(update.Status==CodexCliUpdate.Phase.Updated && !codex.CliUpdating,"Completion releases the task gate");
            deadline=pet.Now+45;
            while ((!codex.Connected || cliRefresh || codex.ReadingModels) && pet.Now<deadline) yield return null;
            check(codex.Connected && !codex.ModelLoadFailed && codex.Models.Count>0,"Model catalog is available after update");

            int attempts=0;
            var failure = new CodexCliUpdate(() => Task.FromResult(new[]{"0.147.0","0.175.0"}),v => {
                attempts++; return Task.FromException<string>(new IOException("test")); });
            failure.Check(); failure.Pump(false); failure.Confirm(); failure.Confirm(); failure.Pump(true);
            check(failure.Status==CodexCliUpdate.Phase.Queued && attempts==0,"Confirmed update waits while a task is active");
            failure.Pump(false);
            check(attempts==1 && failure.Status==CodexCliUpdate.Phase.InstallFailed && !failure.BlocksTasks &&
                failure.Installed=="0.147.0","Failed installation keeps the previous version and accepts tasks");
            check(CodexCliUpdate.IsNewer("0.175.0","0.175.0-alpha.1") && !CodexCliUpdate.IsNewer("0.175.0","0.176.0"),
                "Stable version comparison handles prereleases and newer clients");
            desktop.CloseMenu();
        }

        IEnumerator ClickCli(float x,float y)
        {
            float scale = PanelWidth/Width;
            return OutfitVerification.Click(desktop,x*scale,y*scale);
        }
    }
}
