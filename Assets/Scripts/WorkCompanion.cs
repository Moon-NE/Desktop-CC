using System;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class FullPet
    {
        internal const double IdleDelaySeconds = 20;
        double lastInteraction;
        Vector2 previousPointer;
        bool hadPointer;
        internal bool Working => settings != null && settings.WorkUntilUtc > 0;
        internal bool IsIdleRendering { get; private set; }

        internal void UpdateIdleFrameRate(double now)
        {
            var pointer = desktop.PointerPosition;
            bool moved = desktop.PointerAvailable && (!hadPointer || pointer != previousPointer);
            previousPointer = pointer;
            hadPointer = desktop.PointerAvailable;
            bool nearby = false;
            if (moved && desktop.Ready)
            {
                var figure = desktop.CurrentFigureBounds;
                double pad = 36 * desktop.Dpi;
                nearby = pointer.x >= figure.Left-pad && pointer.x <= figure.Right+pad &&
                         pointer.y >= figure.Top-pad && pointer.y <= figure.Bottom+pad;
            }
            bool active = nearby || menu.IsOpen || desktop.Pressed || !desktop.Ready ||
                          desktop.RevealPending || Busy || Motion2.IsExiting || Roaming.Active;
            if (active) lastInteraction = now;
            IsIdleRendering = settings.IdleSaver && !Catalog && !Benchmark &&
                              now - lastInteraction >= IdleDelaySeconds;
            int rate = IsIdleRendering ? Math.Min(15, TargetFps) : TargetFps;
            if (Application.targetFrameRate != rate) Application.targetFrameRate = rate;
        }
    }

    public sealed partial class PetMenu
    {
        static readonly int[] WorkLengths = {25,45,60};
        internal void BeginWork(int minutes)
        {
            if (pet.Working || Array.IndexOf(WorkLengths, minutes) < 0) return;
            pet.CancelRoaming();
            pet.settings.WorkCompletions = pet.settings.WorkFailures = 0;
            pet.settings.WorkUntilUtc = DateTime.UtcNow.AddMinutes(minutes).Ticks;
            // Pending questions remain actionable. Older routine notices stay in the inbox.
            var waiting = bubbles.Where(item => item.State == CodexDesk.State.NeedsInput).ToArray();
            bubbles.Clear();
            foreach (var item in waiting) bubbles.Enqueue(item);
            pet.RestartTimers();
            pet.Save();
        }

        internal void EndWork(bool completed)
        {
            if (!pet.Working) return;
            var settings = pet.settings;
            string counts = string.Format(T("完成 {0} 项 · 失败 {1} 项","完了 {0} 件 · 失敗 {1} 件",
                                            "{0} completed · {1} failed"),settings.WorkCompletions,settings.WorkFailures);
            string message = pet.IsColumbina ? T("铃响了。你听，余音还在。陪我听到它消失，好吗？","鈴が鳴ったね。まだ響いてる。消えるまで、一緒に聞いてくれる？","There’s the bell. I can still hear it ringing. Shall we listen until it fades?") : pet.IsDafeiyu ? T("休息铃响了！我把饭团掰成两半了，你挑一半。","休憩だよ！ おにぎり半分こしたよ。どっちがいい？","Break time! I split my rice ball in two. Pick a half.") : pet.IsLacrimosa ? T("到点了。靠一会儿吧……安魂曲给你留了位置。","時間だよ。少し休も……ここ、空けておいたよ。","Time for a break. Here… I saved you a seat.") : pet.IsKeqing
                ? T("先歇一会儿吧。","少し休みましょう。","Time for a short break.")
                : T("搭档，起来伸个懒腰吧！","相棒、ちょっと伸びをしよう！","Partner, time to stretch!");
            settings.WorkUntilUtc = 0;
            settings.WorkCompletions = settings.WorkFailures = 0;
            nextTalk = pet.Now + settings.ChatSeconds;
            pet.RestartTimers();
            pet.Save();
            var summary = new CodexActivity.Alert { WorkSummary = true, State = CodexDesk.State.Ready,
                Title = completed ? message : T("已结束工作陪伴","集中タイム終了","Focus session ended"), Detail = counts };
            inbox.Insert(0,summary);
            if (inbox.Count > 150) inbox.RemoveAt(inbox.Count-1);
            if (completed && !settings.QuietMode) bubbles.Enqueue(summary);
            unreadCodex = true;
        }

        void UpdateWorkSession()
        {
            if (pet.Working && DateTime.UtcNow.Ticks >= pet.settings.WorkUntilUtc) EndWork(true);
        }

        void DrawWorkControls(float width)
        {
            GUI.Box(new Rect(0,0,width,61),GUIContent.none,card);
            string title = T("工作陪伴","集中タイム","Work companion");
            if (pet.Working)
            {
                var left = TimeSpan.FromTicks(Math.Max(0, pet.settings.WorkUntilUtc-DateTime.UtcNow.Ticks));
                title += string.Format("  {0:00}:{1:00}",(int)left.TotalMinutes,left.Seconds);
                if (GUI.Button(new Rect(9,30,width-18,24),T("提前结束","終了する","End session"),button)) EndWork(false);
            }
            else
            {
                float chip = (width-26)/3;
                for (int i=0;i<WorkLengths.Length;i++)
                {
                    int minutes = WorkLengths[i];
                    if (GUI.Button(new Rect(9+i*(chip+4),30,chip,24),minutes+T(" 分钟"," 分"," min"),button))
                    {
                        BeginWork(minutes);
                        desktop.CloseMenu();
                    }
                }
            }
            GUI.Label(new Rect(10,3,width-20,23),title,label);
            GUI.Box(new Rect(0,65,width,32),GUIContent.none,card);
            GUI.Label(new Rect(10,68,width-65,24),T("空闲自动降帧","待機時に省電力","Idle frame saving"),label);
            if (GUI.Button(new Rect(width-52,70,42,21),pet.settings.IdleSaver?"ON":"OFF",
                           pet.settings.IdleSaver?selected:button))
            {
                pet.settings.IdleSaver = !pet.settings.IdleSaver;
                pet.Save();
            }
        }
    }
}
