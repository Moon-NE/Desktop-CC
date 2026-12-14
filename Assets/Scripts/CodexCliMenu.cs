using System;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        CodexCliUpdate cliUpdate;
        bool cliPanel, cliBubble, cliNotify, cliRefresh;
        bool CliBlocksTasks => cliUpdate != null && cliUpdate.BlocksTasks;
        bool CliBusy => codex.Busy || codex.ReadingModels || characterChats.Any(s => s != null && s.Chats.Any(c => c.Busy));

        void StartCliUpdates(CodexCliUpdate service)
        {
            cliUpdate = service;
            cliUpdate.Changed += CliChanged;
            if (!pet.TestMode) cliUpdate.Check();
        }

        void CliChanged(CodexCliUpdate.Phase state)
        {
            codex.CliUpdating = cliUpdate.BlocksTasks;
            if (state == CodexCliUpdate.Phase.Available || state == CodexCliUpdate.Phase.Updated ||
                state == CodexCliUpdate.Phase.InstallFailed)
                cliNotify = !(cliPanel || cliBubble);
            if (state == CodexCliUpdate.Phase.Updated) cliRefresh = true;
        }

        void PumpCliUpdate()
        {
            if (cliUpdate == null) return;
            cliUpdate.Pump(cliUpdate.Status == CodexCliUpdate.Phase.Queued && CliBusy);
            if (cliRefresh && !codex.ReadingModels)
            {
                if (codex.Connected) { cliRefresh = false; codex.LoadModels(); }
                else if (codex.Status != CodexDesk.State.Connecting) { cliRefresh = false; codex.Connect(); }
            }
            if (!cliNotify || IsOpen || !desktop.Ready || desktop.Pressed || pet.CharacterHidden || pet.Roaming.Active ||
                pet.Busy || codex.Question != null || pet.Working) return;
            cliNotify = false;
            cliBubble = codexNotice = IsOpen = true;
            codexNoticeUntil = double.PositiveInfinity;
            desktop.PlaceConversation();
        }

        internal void ManualCliCheck()
        {
            cliPanel = true;
            cliNotify = false;
            cliUpdate.Check();
        }

        string CliInvitation()
        {
            if (pet.IsColumbina) return T("有新版 CLI 了。等你手边的事做完，再一起更新吧。","新しい CLI が来たよ。一段落したら、一緒に更新しよう。","There’s a new CLI. We can update it together when you reach a stopping point.");
            if (pet.IsDafeiyu) return T("噗噜！我捞到新版 CLI 啦，要一起更新吗？","ぷくっ！ 新しい CLI を見つけたよ。一緒に更新する？","Bloop! I fished up a new CLI. Shall we update?");
            if (pet.IsKeqing) return T("新版 CLI 已经就绪。你点头，我就安排更新。","新版 CLI の準備はできたわ。よければ更新を進めるわね。","The new CLI is ready. Give me the word and I’ll handle the update.");
            if (pet.IsLacrimosa) return T("安魂曲看见新版 CLI 了……要替你换上吗？","新しい CLI、見つけたよ……安魂曲が更新してもいい？","I spotted a new CLI… shall I put it in place for you?");
            return T("我帮你瞧了一眼，CLI 出新版啦。现在更新好吗？","ちょっと見てきたよ。CLI の新版、一緒に更新する？","I took a peek and found a new CLI. Shall we update it?");
        }

        string CliMessage()
        {
            switch (cliUpdate.Status)
            {
                case CodexCliUpdate.Phase.Checking: return T("我去看看独立 CLI 有没有新版。","CLI の新版があるか見てくるね。","I’m checking for a new standalone CLI.");
                case CodexCliUpdate.Phase.Available: return CliInvitation();
                case CodexCliUpdate.Phase.Queued: return T("记下啦。这一轮结束后，我就开始更新。","覚えたよ。この作業が終わったら更新するね。","Got it. I’ll update when the current task finishes.");
                case CodexCliUpdate.Phase.Installing: return T("正在更新独立 CLI，好了就刷新模型列表。","CLI を更新中。終わったらモデル一覧も更新するね。","Updating the CLI. I’ll refresh the model list when it’s ready.");
                case CodexCliUpdate.Phase.Updated:
                    if (codex.ModelLoadFailed || !codex.Connected && !cliRefresh && codex.Status != CodexDesk.State.Connecting)
                        return T("CLI 已更新。模型列表暂时读不到，可以稍后点「刷新列表」。","CLI は更新済み。一覧は後で再読み込みしてね。","CLI updated. The model list is unavailable. Try Refresh later.");
                    return cliRefresh || codex.ReadingModels || !codex.Connected
                        ? T("CLI 已更新，正在读取模型列表。","CLI を更新したよ。モデルを読み込み中。","CLI updated. Loading the model list.")
                        : T("更新好啦，模型列表也刷新了。","更新できたよ。モデル一覧も読み込み直したよ。","All done. The model list is refreshed.");
                case CodexCliUpdate.Phase.Current: return T("我核对过啦，独立 CLI 已是最新稳定版。","確認したよ。CLI は最新の安定版だよ。","I checked. Your CLI is on the latest stable release.");
                case CodexCliUpdate.Phase.Missing: return T("这台电脑上找不到官方独立安装版 Codex CLI。","公式のスタンドアロン版 CLI が見つからないよ。","I couldn’t find the official standalone CLI installation.");
                case CodexCliUpdate.Phase.InstallFailed: return T("这次更新没成功，继续用原版。要再试一次吗？","今回は更新できなかったよ。今の版で続けられるよ。","The update didn’t finish. You can keep using the previous version.");
                default: return T("没能查到版本，当前 CLI 可以继续用。","版を確認できなかったよ。今の CLI は引き続き使えるよ。","I couldn’t check the version. You can keep using the current CLI.");
            }
        }

        void DrawCliDialog(Rect area, bool popup)
        {
            BubbleStyles();
            GUI.BeginGroup(area);
            float w = area.width, h = area.height;
            GUI.Box(new Rect(1,1,w-2,h-2),GUIContent.none,shell);
            DrawActorPortrait(new Rect(11,11,30,30));
            GUI.Label(new Rect(48,7,w-60,24),CharacterName(pet.Actor),bubbleText);
            GUI.Label(new Rect(12,34,w-24,h-94),CliMessage(),bubbleText);
            var phase = cliUpdate.Status;
            string version = phase == CodexCliUpdate.Phase.Available || cliUpdate.BlocksTasks
                ? cliUpdate.Installed + "  →  " + cliUpdate.Latest
                : phase == CodexCliUpdate.Phase.Current || phase == CodexCliUpdate.Phase.Updated ? cliUpdate.Installed : null;
            if (!string.IsNullOrEmpty(version)) GUI.Label(new Rect(12,h-61,w-24,21),"Codex CLI  " + version,small);
            float half = (w-28)/2;
            bool offer = phase == CodexCliUpdate.Phase.Available;
            bool retry = phase == CodexCliUpdate.Phase.InstallFailed || phase == CodexCliUpdate.Phase.CheckFailed;
            if ((offer || retry) && GUI.Button(new Rect(10,h-34,half,24),offer ? T("确认更新","更新する","Update") : T("重新检查","再確認","Check again"),replyChip))
            {
                if (offer) cliUpdate.Confirm();
                else cliUpdate.Check();
            }
            if (GUI.Button(new Rect(offer || retry ? half+18 : 10,h-34,offer || retry ? half : w-20,24),
                offer ? T("稍后再说","あとで","Later") : T("关闭","閉じる","Close"),quietChip))
            {
                cliNotify = false;
                if (popup) desktop.CloseMenu();
                else cliPanel = false;
            }
            GUI.EndGroup();
        }

        void DrawCliHeader()
        {
            float x = Width-194;
            if (ExpandedWorkspace)
                GUI.Label(new Rect(160,10,Mathf.Max(0,x-166),24),codex.Question?.Approval != null
                    ? T("等待授权","許可待ち","Approval") : CodexStatus(codex.Status),small);
            if (GUI.Button(new Rect(x,10,96,24),new GUIContent(T("检查模型更新","モデル更新を確認","Check updates"),CodexStatus(codex.Status)),cliNotify ? selected : button))
                ManualCliCheck();
        }
    }
}
