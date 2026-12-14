using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        internal const int CodexWidth = 350, CodexHeight = 402;
        CodexDesk codex;
        readonly Queue<CodexActivity.Alert> bubbles = new Queue<CodexActivity.Alert>();
        readonly List<CodexActivity.Alert> inbox = new List<CodexActivity.Alert>();
        CodexActivity.Alert bubble, detail;
        bool activityOpen, projectPicker, modelPicker, libraryInitialized;
        string chatSearch = "";
        int displayedChats = 35;
        bool codexOpen, codexNotice, codexList, unreadCodex;
        double codexNoticeUntil;
        string questionDraft = "";
        int questionIndex = -1;
        CodexDesk.Prompt previousPrompt;
        CodexDesk.Prompt announcedApproval;
        CodexApproval displayedApproval, pressedApproval;
        string approvalLanguage, approvalText;
        float codexScroll, codexScrollMaximum;
        GUIStyle codexLongText, codexEditor, codexCaption;
        bool showWork, showLinks, pickingFolder;
        bool focusNewDraft, restoreOnFirstOpen;
        CodexDesk.Project editingProject, pickerProject;
        string projectName, projectEditError;
        readonly List<string> projectRoots = new List<string>();
        int pickerRoot;
        string linkText;
        List<CodexResultLink> resultLinks = new List<CodexResultLink>();
        System.Threading.Tasks.Task<string> picker;
        internal bool PickingCodexFile => picker != null;
        string pickerError;
        double copiedUntil;

        internal bool IsCodexNotice => codexNotice;
        internal bool IsCodexPanel => codexOpen;

        bool DraftRestoreAllowed => !modelPicker && !codexList && !activityOpen && editingProject == null;

        internal void OpenCodex(bool focus = true)
        {
            if (codex == null) return;
            draftDropArea = null;
            ResetMentions();
            preferCharacterChat = characterPanel = false;
            cliPanel = cliBubble = false;
            codexOpen = IsOpen = true;
            codexNotice = Talking = unreadCodex = false;
            modelPicker = false;
            if (!libraryInitialized)
            {
                projectPicker = !CodexVerification; restoreOnFirstOpen = projectPicker && focus; libraryInitialized = true;
            }
            ResetCodexScroll();
            codex.Connect();
            codex.RefreshPreview(true);
            desktop.PlaceConversation();
            if (focus) desktop.FocusMenuInput();
        }

        void LoadCodex()
        {
            codex = new CodexDesk(Path.GetDirectoryName(Application.dataPath), pet.settings, CodexVerification,
                pet.TestMode ? Path.Combine(Path.GetDirectoryName(Application.dataPath),"Verification","draft-profile") : null);
            codex.Notice += next => AddNotice(new CodexActivity.Alert
            {
                Thread = codex.Selected?.Id, Title = codex.Selected?.Title, State = next,
                Detail = next == CodexDesk.State.Failed ? CodexError() : null
            });
            codex.ExternalNotice += AddNotice;
            StartCliUpdates(new CodexCliUpdate());
            if (CodexVerification) StartCoroutine(CheckCodex());
            else if (!pet.TestMode && !pet.Catalog && !pet.Benchmark) codex.Connect();
        }

        void AddNotice(CodexActivity.Alert alert)
        {
            inbox.Insert(0, alert);
            if (inbox.Count > 150) inbox.RemoveAt(inbox.Count - 1);
            if (pet.Working && alert.State != CodexDesk.State.NeedsInput)
            {
                if (alert.Thread != null && alert.State == CodexDesk.State.Ready) pet.settings.WorkCompletions++;
                else if (alert.Thread != null && alert.State == CodexDesk.State.Failed) pet.settings.WorkFailures++;
                unreadCodex = true;
                pet.Save();
                return;
            }
            if (alert.Key == null && alert.State == CodexDesk.State.NeedsInput && codex.Question?.Approval != null)
            {
                unreadCodex = !codexOpen;
                return;
            }
            if (codexOpen && !activityOpen && !codexList && !projectPicker && alert.Key == null) return;
            unreadCodex = true;
            if (!pet.settings.QuietMode) bubbles.Enqueue(alert);
        }

        void UpdateCodex()
        {
            if (codex == null) return;
            codex.Pump();
            PumpCliUpdate();
            if (restoreOnFirstOpen && codexOpen && projectPicker && DraftRestoreAllowed && codex.SignedIn &&
                codex.DraftCatalogReady && !codex.ProjectLoading && !codex.Busy && codex.Question == null)
            {
                restoreOnFirstOpen = false;
                if (codex.RestoreRecentDraft())
                {
                    modelPicker = codexList = projectPicker = activityOpen = false;
                    focusNewDraft = true;
                    ResetCodexScroll();
                }
            }
            if (picker != null && picker.IsCompleted)
            {
                try
                {
                    var path = picker.GetAwaiter().GetResult();
                    if (!string.IsNullOrEmpty(path))
                    {
                        if (pickerProject != null)
                        {
                            if (editingProject == pickerProject && pickerRoot < projectRoots.Count)
                            { projectRoots[pickerRoot] = path; projectEditError = null; }
                        }
                        else if (pickingFolder) codex.Directory = path;
                        else AppendFileReferences(new[] {path});
                    }
                }
                catch (Exception e) { if (pickerProject != null) projectEditError = e.Message; else pickerError = e.Message; }
                picker = null; pickerProject = null;
                if (codexOpen) desktop.FocusMenuInput();
            }
            bool viewingTask = codexOpen && !projectPicker && !codexList && !activityOpen && !modelPicker;
            codex.RefreshPreview(background: !viewingTask);
            if (codexNotice && pet.Now >= codexNoticeUntil) desktop.CloseMenu();
            var pending = codex.Question;
            if (pending?.Approval == null)
            {
                announcedApproval = null;
                displayedApproval = pressedApproval = null;
                approvalText = null;
            }
            else if (pending != announcedApproval)
            {
                if (!codexOpen && !pet.settings.QuietMode && (!IsOpen || codexNotice || Talking) && desktop.Ready &&
                    !desktop.Pressed && !pet.CharacterHidden && !pet.Roaming.Active && !pet.Busy)
                {
                    OpenCodex(focus: false);
                    pet.Voice.Play(VoiceCue.Chat);
                }
                if (codexOpen)
                {
                    announcedApproval = pending;
                    projectPicker = activityOpen = codexList = modelPicker = false;
                }
            }
            if (bubbles.Count == 0 || IsOpen || !desktop.Ready || desktop.Pressed || pet.CharacterHidden ||
                pet.Roaming.Active || pet.Busy) return;
            if (pet.settings.QuietMode) { bubbles.Clear(); return; }
            bubble = bubbles.Dequeue();
            codexNotice = IsOpen = true;
            codexNoticeUntil = pet.Now + (bubble.State == CodexDesk.State.NeedsInput ? 16 : 9);
            desktop.PlaceConversation();
            pet.Voice.Play(VoiceCue.Chat);
        }

        void ResetCodexScroll()
        {
            codexScroll = codexScrollMaximum = 0;
        }

        internal void ScrollCodex(float offset)
        {
            if (MentionMenuOpen) { MoveMention(offset>0 ? 1 : -1); return; }
            if (codexOpen)
                codexScroll = Mathf.Clamp(codexScroll + offset, 0, codexScrollMaximum);
        }

        string CodexStatus(CodexDesk.State value)
        {
            switch (value)
            {
                case CodexDesk.State.Connecting: return T("正在连接 Codex", "Codex に接続中", "Connecting to Codex");
                case CodexDesk.State.Running: return T("Codex 正在处理", "Codex が作業中", "Codex is working");
                case CodexDesk.State.NeedsInput: return T("有问题需要你回答", "確認をお願いします", "Your input is needed");
                case CodexDesk.State.Ready: return T("处理完成", "作業が完了しました", "Task complete");
                case CodexDesk.State.Failed: return T("处理遇到问题", "問題が発生しました", "Something went wrong");
                default: return T("可交办任务", "依頼できます", "Ready for a task");
            }
        }

        string CodexError()
        {
            switch (codex.Error)
            {
                case "@mentions": return T("当前 CLI 无法加载所选插件或技能。草稿已保留，可重试或用 @ 重新选择。","選択したプラグインまたはスキルを読み込めません。下書きを保持しました。再試行するか @ で選び直してください。","The CLI could not load a selected plugin or skill. Your draft is saved. Retry or choose again with @.");
                case "@missing": return T("找不到 Codex。请安装 Codex，再点重新连接。", "Codex をインストールして再接続してください。", "Install Codex, then reconnect.");
                case "@closed": return T("和 Codex 的连接已断开。", "Codex との接続が切れました。", "The Codex connection closed.");
                case "@directory": return T("请选择电脑上存在的文件夹，填写完整路径。", "存在するフォルダーの絶対パスを入力してください。", "Enter the full path to an existing folder.");
                case "@writer": return T("原聊天正由 Codex 使用。可打开原聊天回答，或在副本中继续。", "元の会話は使用中です。アプリで回答するか、コピーで続行できます。", "Codex is using this chat. Open it in the app or continue in a copy.");
                default: return codex.Error;
            }
        }

        void DrawCodexNotice(float height)
        {
            if (cliBubble) { DrawCliDialog(new Rect(0,0,Width,height),true); return; }
            BubbleStyles();
            GUI.Box(new Rect(1, 1, Width - 2, height - 2), GUIContent.none, shell);
            DrawActorPortrait(new Rect(8, 10, 23, 23));
            GUI.Label(new Rect(38, 6, Width - 49, height - 37), bubble.WorkSummary ? bubble.Title + "\n" + bubble.Detail : CodexStatus(bubble.State) + "\n" + (bubble.Title ?? "Codex"), bubbleText);
            if (GUI.Button(new Rect(9, height - 29, Width - 18, 21), bubble.WorkSummary ? T("知道了","了解","Got it") : T("打开 Codex 面板", "Codex パネルを開く", "Open Codex panel"), replyChip))
            {
                if (bubble.WorkSummary) { desktop.CloseMenu(); return; }
                OpenCodex();
                activityOpen = bubble.Key != null;
                detail = activityOpen ? bubble : null;
                projectPicker = codexList = false;
            }
        }

        void DrawCodex(float height)
        {
            if (codexLongText == null)
            {
                codexLongText = new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false };
                codexCaption = new GUIStyle(label) { clipping = TextClipping.Clip };
                codexEditor = new GUIStyle(field) { alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false, padding = new RectOffset(9, 9, 7, 5) };
            }

            GUI.Box(new Rect(0, 0, Width, height), GUIContent.none, panel);
            DrawModeTabs();
            codexLongText.fontSize = ExpandedWorkspace ? 15 : 12;
            DrawCliHeader();
            if (GUI.Button(new Rect(Width - 94, 10, 56, 24), ExpandedWorkspace ? T("还原","縮小","Restore") : T("放大","拡大","Expand"), button))
            {
                pet.settings.CodexExpanded = !pet.settings.CodexExpanded;
                pet.Save();
                desktop.PlaceConversation();
                return;
            }
            if (GUI.Button(new Rect(Width - 34, 10, 22, 24), "×", closeButton)) { desktop.CloseMenu(); return; }

            if (codex.Question?.Approval != null) { DrawApproval(codex.Question, height); return; }
            if (cliPanel && codex.Question == null)
            {
                float width = Mathf.Min(Width-24,380);
                DrawCliDialog(new Rect((Width-width)/2,52,width,168),false);
                return;
            }

            if (!codex.Connected)
            {
                DrawCodexText(new Rect(14, 50, Width - 28, height - 102), CodexError() ?? CodexStatus(codex.Status));
                if (codex.Status != CodexDesk.State.Connecting && GUI.Button(new Rect(14, height - 40, Width - 28, 27), T("重新连接", "再接続", "Reconnect"), button))
                    codex.Connect();
                return;
            }
            if (!codex.SignedIn)
            {
                DrawCodexText(new Rect(14, 54, Width - 28, height - 114), CodexError() ?? (codex.CheckingAccount
                    ? T("正在读取账户…","アカウントを確認中…","Checking account…")
                    : codex.SigningIn ? T("在浏览器中完成登录，桌宠会自动连接。","ブラウザーでログインを完了してください。","Finish signing in through your browser.")
                    : T("登录后即可在桌宠里使用 Codex。","ログインして Codex を使用できます。","Sign in to use Codex here.")));
                GUI.enabled = !codex.CheckingAccount && (!codex.SigningIn || codex.LoginUrl != null);
                if (GUI.Button(new Rect(14, height - 42, Width - 28, 28), T("浏览器登录","ブラウザーでログイン","Sign in with browser"), selected)) codex.SignIn();
                GUI.enabled = true;
                return;
            }

            if (editingProject != null) { DrawProjectEditor(height); return; }
            const float gap = 4;
            float tabWidth = (Width - 24 - gap * 3) / 4;
            GUI.enabled = !codex.Busy;
            if (GUI.Button(new Rect(12, 43, tabWidth, 26), T("项目", "プロジェクト", "Projects"), projectPicker ? selected : button))
            {
                projectPicker = true; modelPicker = codexList = activityOpen = false;
                codex.LoadProjects(); codex.Refresh(); ResetCodexScroll();
            }
            if (GUI.Button(new Rect(12 + tabWidth + gap, 43, tabWidth, 26), T("聊天", "履歴", "Chats"), codexList ? selected : button))
            {
                projectPicker = activityOpen = modelPicker = false; codexList = true; displayedChats = 35;
                codex.Refresh(); ResetCodexScroll();
            }
            if (GUI.Button(new Rect(12 + 2 * (tabWidth + gap), 43, tabWidth, 26), T("新任务", "新規", "New task"), button))
            {
                NewProjectChat(codex.CurrentProject);
            }
            GUI.enabled = true;
            var noticeLabel = T("提醒", "通知", "Alerts") + (unreadCodex ? " •" : "");
            if (GUI.Button(new Rect(12 + 3 * (tabWidth + gap), 43, tabWidth, 26), noticeLabel, activityOpen ? selected : button))
            {
                activityOpen = !activityOpen; modelPicker = false; detail = null; unreadCodex = false; bubbles.Clear(); ResetCodexScroll();
            }
            if (activityOpen) { DrawActivity(height); return; }
            if (codex.Question != null) { DrawCodexQuestion(height); return; }
            previousPrompt = null;
            if (projectPicker) { DrawProjects(height); return; }
            if (codexList) { DrawCodexChats(height); return; }
            if (modelPicker) { DrawCodexModels(height); return; }

            var chat = codex.Selected;
            GUI.Label(new Rect(13, 74, Width - 26, 21), chat == null
                ? T("新对话", "新しい会話", "New chat") + (codex.DraftProject == null ? "" : " · " + codex.DraftProject.Name)
                : (string.IsNullOrEmpty(chat.Title) ? T("当前任务", "現在のタスク", "Current task") : chat.Title), codexCaption);
            if (chat == null)
            {
                GUI.enabled = !codex.Busy;
                var roots = codex.DraftProject?.Roots;
                bool multiple = roots != null && roots.Length > 1;
                float browseLeft = Width - (multiple ? 166 : 86);
                codex.Directory = GUI.TextField(new Rect(12, 96, browseLeft - 16, 27), codex.Directory ?? "", 2048, field);
                if (GUI.Button(new Rect(browseLeft, 96, 74, 27), T("选文件夹","フォルダー","Browse"), button)) PickCodexPath(true);
                if (multiple && GUI.Button(new Rect(Width - 88, 96, 76, 27), T("换目录", "切替", "Next folder"), button))
                    codex.Directory = roots[(Array.IndexOf(roots, codex.Directory) + 1) % roots.Length];
                GUI.enabled = true;
            }
            else
            {
                if (GUI.Button(new Rect(Width - 93, 96, 81, 24), T("打开原任务", "アプリで開く", "Open in app"), button))
                    OpenNative(chat.Id);
                GUI.Label(new Rect(13, 96, Width - 113, 25), codex.IsOriginal
                    ? (codex.CanContinueOriginal ? T("可在原聊天续写", "元の会話で続行できます", "Continue in original chat") : T("发送后从这条聊天创建续聊副本", "送信するとこの履歴のコピーで続行", "Sending continues in a copy of this chat"))
                    : chat.Directory ?? "", codexCaption);
            }

            float composeY = height - (ExpandedWorkspace ? 132 : 84);
            string body = showWork ? codex.WorkLog : codex.Transcript;
            if (string.IsNullOrEmpty(body) && showWork) body = T("本页还没有执行记录。","このページには実行履歴がありません。","No activity on this page yet.");
            string issue = pickerError ?? CodexError();
            if (!string.IsNullOrEmpty(issue)) body = issue + "\n\n" + body;
            if (codex.SelectedQueued)
                body = T("消息已排入原聊天，使用该聊天的模型。","元の会話のモデルで送信待ちです。","Queued in the original chat with its current model.") + "\n\n" + body;
            if (codex.PreviewFailed)
                body = T("同步失败，显示上次读取的记录。正在自动重试。","同期できません。前回の履歴を表示し、再試行します。","Sync failed. Showing the last history while retrying.") + "\n\n" + body;
            if (string.IsNullOrWhiteSpace(body) && !codex.SignedIn)
                body = T("请先在 Codex 登录。登录后可关闭薄荷开发版再重新打开。", "Codex にログインしてから薄荷を再起動してください。", "Sign in to Codex, then restart the Mint development build.");
            else if (string.IsNullOrWhiteSpace(body) && codex.Busy)
                body = T("正在等待 Codex 的回复…", "Codex の応答を待っています…", "Waiting for Codex…");
            float bodyTop = 131;
            if (chat != null)
            {
                float x = 12;
                if (GUI.Button(new Rect(x, 128, 68, 24), showWork ? T("对话","会話","Chat") : T("执行过程","実行履歴","Activity"), button))
                { showWork = !showWork; showLinks = false; ResetCodexScroll(); }
                x += 72;
                GUI.enabled = !string.IsNullOrEmpty(showWork ? codex.WorkLog : codex.LastReply);
                if (GUI.Button(new Rect(x, 128, 84, 24), pet.Now < copiedUntil ? T("已复制","コピー済み","Copied") :
                    showWork ? T("复制过程","履歴コピー","Copy activity") : T("复制回复","回答コピー","Copy reply"), button))
                { GUIUtility.systemCopyBuffer = showWork ? codex.WorkLog : codex.LastReply; copiedUntil = pet.Now + 1.4; }
                x += 88;
                GUI.enabled = codex.CanReadOlder;
                if (GUI.Button(new Rect(x,128,64,24), T("更早","過去へ","Older"),button)) { codex.MoveHistory(true); ResetCodexScroll(); }
                GUI.enabled = codex.CanReadNewer;
                if (GUI.Button(new Rect(x+68,128,64,24), T("较新","最近へ","Newer"),button)) { codex.MoveHistory(false); ResetCodexScroll(); }
                GUI.enabled = true;
                if (ExpandedWorkspace)
                {
                    if (GUI.Button(new Rect(x+142,128,102,24),showLinks ? T("返回对话","会話に戻る","Back to chat") : T("文件与链接","ファイル・リンク","Files & links"),showLinks ? selected : button))
                    { showLinks = !showLinks; showWork = false; ResetCodexScroll(); }
                    if (GUI.Button(new Rect(Width-141,128,129,24),T("打开工作文件夹","作業フォルダー","Open working folder"),button))
                        OpenWorkspaceLink(chat.Directory, true);
                }
                bodyTop = 158;
            }
            var readingArea = new Rect(12, bodyTop, Width - 24, Mathf.Max(24, composeY - 34 - bodyTop));
            // Keep the IMGUI text editor's control ID stable when the picker opens.
            GUI.enabled = !MentionMenuOpen;
            if (ExpandedWorkspace && showLinks && chat != null) DrawWorkspaceLinks(readingArea);
            else DrawCodexText(readingArea, body, true);
            GUI.enabled = true;

            bool enabled = !codex.Busy;
            GUI.enabled = enabled;
            if (GUI.Button(new Rect(12, composeY - 30, Width - 112, 25), CodexModelCaption(), button))
            {
                modelPicker = true;
                ResetCodexScroll();
                codex.LoadModels();
            }
            GUI.enabled = enabled || codex.CanSteer;
            if (GUI.Button(new Rect(Width-96,composeY-30,84,25), T("引用文件","ファイル参照","Add file"),button)) PickCodexPath(false);
            var evt = Event.current;
            bool editingKey=evt.type==EventType.KeyDown;
            bool handledMention=HandleMentionKey();
            bool sendKey = !handledMention && ConsumeSendKey("CodexDraft");
            GUI.SetNextControlName("CodexDraft");
            var editorRect = new Rect(12, composeY, Width - 24, height - composeY - 43);
            if (GUI.enabled) paintedDraftRect = editorRect;
            bool editorClick=evt.type==EventType.MouseUp && editorRect.Contains(evt.mousePosition);
            if (MentionMenuOpen && evt.type==EventType.MouseDown && !editorRect.Contains(evt.mousePosition) &&
                !mentionListRect.Contains(evt.mousePosition)) DismissMentionMenu();
            string previousDraft=codex.Draft;
            codex.Draft = GUI.TextArea(editorRect, previousDraft, 64000, codexEditor);
            bool updateQuery=previousDraft!=codex.Draft || editorClick || (editingKey && !handledMention);
            if ((focusNewDraft || mentionCaret>=0) && evt.type == EventType.Repaint)
            {
                bool alreadyFocused=GUI.GetNameOfFocusedControl()=="CodexDraft";
                GUI.FocusControl("CodexDraft");
                if(alreadyFocused && mentionCaret>=0) { RestoreMentionCaret(); updateQuery=true; }
                focusNewDraft = false;
            }
            if (updateQuery && mentionCaret<0) UpdateMentionQuery();
            if (MentionMenuOpen && evt.type==EventType.Repaint)
            {
                if(mentionEnd>codex.Draft.Length || codex.Draft[mentionStart]!='@') ResetMentions();
                else RefreshMentionResults();
            }
            if (MentionMenuOpen) DrawMentionList(readingArea);
            GUI.enabled = true;
            if (!codex.Busy && codex.IsOriginal && !string.IsNullOrWhiteSpace(codex.Draft))
            {
                GUI.enabled = codex.CanSend;
                if (codex.CanContinueOriginal && GUI.Button(new Rect(12, height - 37, 68, 25), T("发到副本", "コピー", "In copy"), button)) codex.SendDraft(true);
                GUI.enabled = true;
                float left = codex.CanContinueOriginal ? 84 : 12;
                if (GUI.Button(new Rect(left, height - 37, Width - left - 110, 25), T("复制并打开原聊天", "コピーしてアプリへ", "Copy + open app"), button))
                { GUIUtility.systemCopyBuffer = codex.CopyDraft(); OpenNative(chat.Id); }
            }
            else GUI.Label(new Rect(12, height - 38, Width - (codex.Busy ? 218 : 128), 24),
                codex.DraftSaveFailed ? T("草稿未保存","下書き未保存","Draft not saved") :
                codex.IndexProblem ? T("聊天索引异常","履歴の保存エラー","Chat index error") : SendKeyHint, small);

            if (codex.Busy)
            {
                if (GUI.Button(new Rect(Width - 200, height - 37, 92, 25), T("停止", "停止", "Stop"), button)) codex.Stop();
                GUI.enabled = codex.CanSteer && !string.IsNullOrWhiteSpace(codex.Draft);
                if (GUI.Button(new Rect(Width - 104, height - 37, 92, 25),T("补充要求","追加指示","Steer"),selected) || (GUI.enabled && sendKey)) codex.Steer();
                GUI.enabled = true;
                return;
            }

            GUI.enabled = codex.CanSend && !string.IsNullOrWhiteSpace(codex.Draft);
            if (GUI.Button(new Rect(Width - 104, height - 37, 92, 25), codex.CanContinueOriginal ? T("发到原聊天", "元の会話へ", "Send to chat") : codex.IsOriginal ? T("续聊副本", "コピーで続行", "Send in copy") : T("发送", "送信", "Send"), selected) || (GUI.enabled && sendKey))
            {
                ResetCodexScroll();
                showWork = showLinks = false;
                codex.SendDraft();
            }
            GUI.enabled = true;
        }

        void DrawWorkspaceLinks(Rect area)
        {
            if (linkText != codex.Transcript)
            {
                linkText = codex.Transcript;
                resultLinks = CodexResultLink.Find(linkText);
            }
            if (resultLinks.Count == 0)
            {
                DrawCodexText(area,T("本页对话还没有文件或网页链接。","このページにはリンクがありません。","No file or web links on this page yet."));
                return;
            }
            float width = area.width - 16;
            OpenCodexScroll(area, new Rect(0,0,width,resultLinks.Count*32));
            for (int i=0; i<resultLinks.Count; i++)
            {
                var entry = resultLinks[i];
                if (GUI.Button(new Rect(0,i*32,width,28),new GUIContent(entry.Label + "   ·   " + entry.Target,entry.Target),button))
                    OpenWorkspaceLink(entry.Target, false);
            }
            GUI.EndScrollView();
            if (!string.IsNullOrEmpty(pickerError)) GUI.Label(new Rect(area.x,area.yMax-23,area.width,23),pickerError,small);
        }

        void OpenWorkspaceLink(string target, bool folder)
        {
            pickerError = null;
            try
            {
                if (!folder && Uri.TryCreate(target,UriKind.Absolute,out var url) &&
                    (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp))
                { Application.OpenURL(url.AbsoluteUri); return; }
                var path = CodexResultLink.LocalPath(target, codex.Directory);
                if (path == null) { pickerError = T("本机找不到这个路径。","パスが見つかりません。","This path was not found on this PC."); return; }
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer,
                    (Directory.Exists(path) ? "" : "/select,") + "\"" + path + "\"") { UseShellExecute=false })?.Dispose();
            }
            catch (Exception e) { pickerError = e.Message; }
        }

        void PickCodexPath(bool folder, int rootIndex = -1)
        {
            if (picker != null) return;
            pickerError = null;
            pickingFolder = folder;
            pickerProject = rootIndex >= 0 ? editingProject : null;
            pickerRoot = rootIndex;
            string title = folder ? T("选择工作文件夹","作業フォルダーを選択","Select working folder") : T("引用本机文件","ファイルを選択","Select a local file");
            picker = CodexFilePicker.Pick(desktop.Handle, pickerProject == null ? codex.Directory : projectRoots[rootIndex], title, folder);
        }

        string CodexModelCaption()
        {
            string prefix = T("模型", "モデル", "Model") + " · ";
            var model = codex.ChosenModel;
            if (model == null)
            {
                if (codex.ReadingModels && codex.Models.Count == 0) return prefix + T("读取中…", "読み込み中…", "Loading…");
                if (codex.Models.Count == 0) return prefix + T("查看模型列表", "モデル一覧", "View models");
                string automatic = T("自动", "自動", "Auto");
                return prefix + automatic + " · " + (codex.CanContinueOriginal
                    ? T("沿用原聊天", "元の会話に準拠", "Use chat settings") : codex.Models[0].Name);
            }
            var effort = EffortLabel(codex.ChosenEffort);
            return prefix + model.Name + (effort.Length == 0 ? "" : " · " + effort);
        }

        void DrawCodexModels(float height)
        {
            float w = Width - 24;
            GUI.Label(new Rect(12, 76, w - 100, 22), T("Codex 模型", "Codex モデル", "Codex model"), codexCaption);
            GUI.enabled = !codex.ReadingModels;
            if (GUI.Button(new Rect(Width - 108, 75, 96, 23), T("刷新列表", "一覧を更新", "Refresh"), button))
                codex.LoadModels();
            GUI.enabled = true;

            float y = 104;
            var model = codex.ChosenModel;
            if (model != null && model.Efforts.Length > 0)
            {
                GUI.Label(new Rect(12, y, w, 19), T("思考强度", "推論の強度", "Reasoning effort"), small);
                y += 21;
                float col = (w - 8) / 3;
                for (int i = 0; i < model.Efforts.Length; i++)
                {
                    string effort = model.Efforts[i];
                    if (GUI.Button(new Rect(12 + (i % 3) * (col + 4), y + (i / 3) * 27, col, 23),
                        EffortLabel(effort), effort == codex.ChosenEffort ? selected : button))
                    {
                        pet.settings.CodexEffort = effort;
                        pet.Save();
                    }
                }
                y += ((model.Efforts.Length + 2) / 3) * 27 + 4;
            }
            if (codex.ReadingModels || codex.ModelLoadFailed)
            {
                GUI.Label(new Rect(12, y, w, 22), codex.ReadingModels ? T("正在读取模型…", "読み込み中…", "Loading models…")
                    : T("未能读取可用模型。请刷新重试。", "モデルを読み込めません。一覧を更新してください。", "Couldn’t load available models. Try Refresh."), small);
                y += 24;
            }

            if (!codex.ReadingModels && !codex.ModelLoadFailed && codex.DesktopOffersMoreModels)
            {
                var hint = new GUIContent(T("桌面版还有其他模型。点「检查模型更新」查看独立 CLI 版本。",
                    "デスクトップ版には他のモデルもあります。「モデル更新を確認」で CLI の版を確認できます。",
                    "Codex Desktop has more models. Choose Check updates to check the standalone CLI."));
                float hintHeight = codexLongText.CalcHeight(hint, w);
                GUI.Label(new Rect(12, y, w, hintHeight), hint, codexLongText);
                y += hintHeight + 4;
            }

            var area = new Rect(12, y, w, Mathf.Max(24, height - y - 43));
            float width = area.width - 16;
            OpenCodexScroll(area, new Rect(0, 0, width, (codex.Models.Count + 1) * 31));
            if (GUI.Button(new Rect(0, 0, width, 27), T("自动", "自動", "Auto"), model == null ? selected : button))
            {
                pet.settings.CodexModel = pet.settings.CodexEffort = "";
                pet.Save();
            }
            for (int i = 0; i < codex.Models.Count; i++)
            {
                var choice = codex.Models[i];
                if (GUI.Button(new Rect(0, (i + 1) * 31, width, 27), new GUIContent(choice.Name, choice.Id), choice == model ? selected : button) && choice != model)
                {
                    pet.settings.CodexModel = choice.Id;
                    pet.settings.CodexEffort = choice.DefaultEffort ?? "";
                    pet.Save();
                }
            }
            GUI.EndScrollView();
            if (GUI.Button(new Rect(12, height - 36, w, 25), T("返回任务", "タスクに戻る", "Back to task"), button))
            {
                modelPicker = false;
                ResetCodexScroll();
            }
        }

        static void OpenNative(string thread)
        {
            if (Guid.TryParse(thread, out var verified)) Application.OpenURL("codex://threads/" + verified);
        }

        void DrawProjects(float height)
        {
            var area = new Rect(12, 79, Width - 24, Mathf.Max(24, height - 91));
            if (codex.Projects.Count == 0 && (codex.ProjectLoading || codex.ProjectWarning != null))
            {
                DrawCodexText(area, codex.ProjectWarning ?? T("正在读取项目…", "読み込み中…", "Loading projects…"));
                return;
            }
            float width = area.width - 16;
            OpenCodexScroll(area, new Rect(0, 0, width, (codex.Projects.Count + 1) * 32));
            if (GUI.Button(new Rect(0, 0, width, 28), T("全部聊天", "すべての会話", "All chats"), button)) BrowseProject(null);
            for (int i = 0; i < codex.Projects.Count; i++)
            {
                var project = codex.Projects[i];
                float y = (i + 1) * 32;
                float actionsLeft = ProjectActions(project, width, y, 28);
                if (GUI.Button(new Rect(0, y, actionsLeft - 4, 28), new GUIContent(project.Name, string.Join("\n", project.Roots)), button))
                    BrowseProject(project);
            }
            GUI.EndScrollView();
        }

        void BrowseProject(CodexDesk.Project project)
        {
            codex.ChooseProject(project); projectPicker = false; codexList = true;
            chatSearch = ""; displayedChats = 35; ResetCodexScroll();
        }

        void DrawCodexChats(float height)
        {
            float end = Width - 12;
            if (codex.CurrentProject != null) end = ProjectActions(codex.CurrentProject, end, 73, 24);
            GUI.Label(new Rect(13, 76, end - 17, 21), codex.CurrentProject?.Name ?? T("全部聊天", "すべての会話", "All chats"), codexCaption);
            GUI.Label(new Rect(12, 101, 52, 24), T("搜索", "検索", "Search"), small);
            string search = GUI.TextField(new Rect(64, 100, Width - 76, 24), chatSearch, 100, field);
            if (search != chatSearch) { chatSearch = search; displayedChats = 35; ResetCodexScroll(); }
            var chats = codex.Chats.Where(chat => (codex.CurrentProject == null || codex.ProjectFor(chat)?.Id == codex.CurrentProject.Id)
                && (string.IsNullOrEmpty(chatSearch) || (chat.Title ?? "").IndexOf(chatSearch, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            var area = new Rect(12, 132, Width - 24, Mathf.Max(24, height - 144));
            if (chats.Count == 0)
            {
                DrawCodexText(area, codex.CatalogError ?? (codex.ReadingCatalog ? T("正在读取…", "読み込み中…", "Loading…") :
                    T("没有符合条件的聊天。", "該当する会話がありません。", "No matching chats.")));
                return;
            }
            int count = Math.Min(chats.Count, displayedChats);
            float width = area.width - 16;
            OpenCodexScroll(area, new Rect(0, 0, width, (count + (count < chats.Count ? 1 : 0)) * 31));
            for (int i = 0; i < count; i++)
            {
                var chat = chats[i];
                var name = string.IsNullOrEmpty(chat.Title) ? T("未命名任务", "無題のタスク", "Untitled task") : chat.Title;
                if (GUI.Button(new Rect(0, i * 31, width, 27), new GUIContent(name, chat.Directory), button) && !codex.Busy)
                {
                    codex.Select(chat); codexList = false; ResetCodexScroll();
                }
            }
            if (count < chats.Count && GUI.Button(new Rect(0, count * 31, width, 27), T("显示更多", "さらに表示", "Show more"), button)) displayedChats += 35;
            GUI.EndScrollView();
        }

        float ProjectActions(CodexDesk.Project project, float right, float y, float height)
        {
            float left = right - 143;
            GUI.enabled = !codex.Busy && !codex.SavingProject;
            if (GUI.Button(new Rect(left, y, 49, height), new GUIContent(T("编辑","編集","Edit"), T("编辑项目","プロジェクトを編集","Edit project")), button))
            {
                editingProject = project;
                projectName = project.Name;
                projectRoots.Clear();
                projectRoots.AddRange(project.Roots);
                projectEditError = null;
                ResetCodexScroll();
            }
            if (GUI.Button(new Rect(left + 53, y, 90, height), T("＋ 新建对话","＋ 新しい会話","+ New chat"), selected))
                NewProjectChat(project);
            GUI.enabled = true;
            return left;
        }

        void NewProjectChat(CodexDesk.Project project)
        {
            if (codex.Busy) return;
            restoreOnFirstOpen = false;
            codex.ChooseProject(project);
            codex.NewChat();
            chatSearch = "";
            displayedChats = 35;
            showWork = showLinks = projectPicker = codexList = modelPicker = activityOpen = false;
            pickerError = null;
            ResetCodexScroll();
            focusNewDraft = true;
        }

        void DrawProjectEditor(float height)
        {
            GUI.Label(new Rect(13, 48, Width - 26, 25), T("编辑项目","プロジェクトを編集","Edit project"), title);
            GUI.enabled = !codex.SavingProject && picker == null;
            GUI.Label(new Rect(13, 82, Width - 26, 19), T("项目名称","プロジェクト名","Project name"), codexCaption);
            var name = GUI.TextField(new Rect(12, 104, Width - 24, 27), projectName, field);
            if (name != projectName) { projectName = name; projectEditError = null; }
            GUI.Label(new Rect(13, 143, Width - 135, 24), T("工作文件夹","作業フォルダー","Working folders"), codexCaption);
            if (GUI.Button(new Rect(Width - 124, 143, 112, 24), T("＋ 添加文件夹","＋ フォルダー追加","+ Add folder"), button))
            {
                projectRoots.Add("");
                projectEditError = null;
                codexScroll = float.MaxValue;
            }
            var area = new Rect(12, 177, Width - 24, Mathf.Max(32, height - 260));
            float width = area.width - 14;
            float pathWidth = width - 96;
            float RowHeight(string path) => Mathf.Max(29, Mathf.Ceil(codexEditor.CalcHeight(new GUIContent(path), pathWidth)));
            OpenCodexScroll(area, new Rect(0, 0, width, projectRoots.Sum(path => RowHeight(path) + 6)));
            int remove = -1;
            float y = 0;
            for (int i = 0; i < projectRoots.Count; i++)
            {
                float row = RowHeight(projectRoots[i]);
                var path = GUI.TextArea(new Rect(0, y, pathWidth, row), projectRoots[i], codexEditor);
                if (path != projectRoots[i]) { projectRoots[i] = path; projectEditError = null; }
                if (GUI.Button(new Rect(width - 92, y, 62, 27), T("选择…","選択…","Browse…"), button)) PickCodexPath(true, i);
                if (GUI.Button(new Rect(width - 26, y, 26, 27), new GUIContent("×", T("移除这个文件夹","このフォルダーを外す","Remove this folder")), button)) remove = i;
                y += row + 6;
            }
            GUI.EndScrollView();
            if (remove >= 0) { projectRoots.RemoveAt(remove); projectEditError = null; }
            if (!string.IsNullOrEmpty(projectEditError))
                GUI.Label(new Rect(13, height - 82, Width - 26, 42), projectEditError, codexLongText);
            if (GUI.Button(new Rect(12, height - 37, 84, 26), T("取消","キャンセル","Cancel"), button))
            { editingProject = null; ResetCodexScroll(); }
            GUI.enabled = GUI.enabled && !codex.ProjectLoading && editingProject != null;
            if (GUI.Button(new Rect(Width - 116, height - 37, 104, 26), codex.SavingProject ? T("保存中…","保存中…","Saving…") : T("保存","保存","Save"), selected))
                SaveProjectEdit();
            GUI.enabled = true;
        }

        void SaveProjectEdit()
        {
            string name = projectName.Trim();
            if (name.Length == 0) { projectEditError = T("请填写项目名称。","プロジェクト名を入力してください。","Enter a project name."); return; }
            var roots = projectRoots.Select(r => r.Trim()).ToArray();
            if (roots.Any(path => string.IsNullOrWhiteSpace(path) || (!editingProject.Roots.Contains(path) &&
                (!Path.IsPathFullyQualified(path) || !Directory.Exists(path)))))
            { projectEditError = T("请选择已有的文件夹，或移除空白行。","既存のフォルダーを選ぶか、空の行を削除してください。","Choose an existing folder or remove the empty row."); return; }
            if (roots.Select(path => path.TrimEnd('/','\\')).Distinct(StringComparer.OrdinalIgnoreCase).Count() != roots.Length)
            { projectEditError = T("文件夹重复了，请只保留一项。","同じフォルダーは一つだけ指定してください。","Each folder can appear only once."); return; }
            projectEditError = null;
            codex.UpdateProject(editingProject, name, roots, error =>
            {
                if (error == null) { editingProject = null; ResetCodexScroll(); return; }
                projectEditError = error == "@unavailable" || error == "@unconfirmed"
                    ? T("未确认保存，请重新连接后再试。","保存を確認できません。再接続して再試行してください。","Save was not confirmed. Reconnect and try again.") : error;
            });
        }

        void DrawActivity(float height)
        {
            var area = new Rect(12, 80, Width - 24, Mathf.Max(24, height - 128));
            if (detail != null)
            {
                DrawCodexText(area, CodexStatus(detail.State) + "\n" + detail.Title + "\n\n" + detail.Detail);
                if (GUI.Button(new Rect(12, height - 36, 78, 25), T("返回", "戻る", "Back"), button)) { detail = null; ResetCodexScroll(); }
                var chat = codex.Chats.Find(c => c.Id == detail?.Thread);
                if (detail != null && !detail.WorkSummary && GUI.Button(new Rect(94, height - 36, 104, 25), T("查看聊天", "会話を見る", "View chat"), button))
                {
                    if (codex.Selected?.Id == detail.Thread)
                    {
                        if (detail.Key != null && !codex.Busy && chat != null) codex.Select(chat);
                        activityOpen = projectPicker = codexList = false;
                    }
                    else if (!codex.Busy && chat != null) { codex.Select(chat); activityOpen = projectPicker = codexList = false; }
                    else OpenNative(detail.Thread);
                    ResetCodexScroll();
                }
                if (detail != null && Guid.TryParse(detail.Thread, out _) && GUI.Button(new Rect(202, height - 36, Width - 214, 25),
                    detail.State == CodexDesk.State.NeedsInput ? T("去原任务回答", "元の会話で回答", "Answer in app") : T("打开原任务", "アプリで開く", "Open in app"), selected))
                    OpenNative(detail.Thread);
                return;
            }
            if (inbox.Count == 0) { DrawCodexText(area, T("薄荷运行期间收到的任务提醒会出现在这里。", "起動中に届いた通知が表示されます。", "Task alerts received while Mint is running appear here.")); return; }
            float width = area.width - 16;
            OpenCodexScroll(area, new Rect(0, 0, width, inbox.Count * 33));
            for (int i = 0; i < inbox.Count; i++)
            {
                var alert = inbox[i];
                if (GUI.Button(new Rect(0, i * 33, width, 29), CodexStatus(alert.State) + " · " + (alert.Title ?? "Codex"), button))
                { detail = alert; ResetCodexScroll(); }
            }
            GUI.EndScrollView();
        }

        void DrawCodexQuestion(float height)
        {
            var prompt = codex.Question;
            if (previousPrompt != prompt || prompt.Index != questionIndex)
            {
                questionDraft = "";
                questionIndex = prompt.Index;
                previousPrompt = prompt;
                ResetCodexScroll();
            }

            if (prompt.Questions != null)
            {
                var question = prompt.Questions[prompt.Index];
                string titleText = (string)question["header"] ?? "";
                string text = (string)question["question"] ?? "";
                var options = question["options"] as JArray;
                GUI.Label(new Rect(12, 75, Width - 24, 20), $"{prompt.Index + 1}/{prompt.Questions.Count}   {titleText}", codexCaption);
                var area = new Rect(12, 101, Width - 24, Mathf.Max(30, height - 187));
                float textWidth = area.width - 14;
                float textHeight = codexLongText.CalcHeight(new GUIContent(text), textWidth);
                float contentHeight = textHeight + 8;
                if (options != null)
                    foreach (var option in options)
                        contentHeight += OptionHeight(option, textWidth) + 7;
                OpenCodexScroll(area, new Rect(0, 0, textWidth, contentHeight));
                GUI.Label(new Rect(0, 0, textWidth, textHeight), text, codexLongText);
                float y = textHeight + 8;
                if (options != null)
                {
                    foreach (var option in options)
                    {
                        string value = (string)option["label"];
                        var rect = new Rect(0, y, textWidth, 24);
                        if (GUI.Button(rect, value, button)) codex.AnswerQuestion(value);
                        var description = (string)option["description"] ?? "";
                        float row = OptionHeight(option, textWidth);
                        GUI.Label(new Rect(6, y + 25, textWidth - 12, row - 25), description, codexLongText);
                        y += row + 7;
                    }
                }
                GUI.EndScrollView();
                questionDraft = GUI.TextArea(new Rect(12, height - 79, Width - 24, 37), questionDraft, 2000, codexEditor);
                if (GUI.Button(new Rect(12, height - 35, 92, 24), T("取消问题", "キャンセル", "Cancel prompt"), button))
                    codex.Decide(prompt, false);
                GUI.enabled = !string.IsNullOrWhiteSpace(questionDraft);
                if (GUI.Button(new Rect(Width - 104, height - 35, 92, 24), T("发送回复", "回答を送る", "Send answer"), selected))
                    codex.AnswerQuestion(questionDraft);
                GUI.enabled = true;
                return;
            }

            GUI.Label(new Rect(12, 76, Width - 24, 23), T("Codex 请求确认", "Codex からの確認", "Codex requests approval"), codexCaption);
            DrawCodexText(new Rect(12, 104, Width - 24, Mathf.Max(30, height - 152)),
                prompt.Details ?? T("这项请求没有可供审核的详情。", "確認用の詳細がありません。", "This request has no reviewable details."));
            if (GUI.Button(new Rect(12, height - 34, 92, 24), T("拒绝", "拒否", "Decline"), button))
                codex.Decide(prompt, false);
        }

        string ApprovalLine(string method)
        {
            if (pet.IsColumbina) return T("我把下一步写在这里了。要一起看看吗？","次にすること、ここに書いたよ。一緒に見る？","I wrote down what comes next. Shall we look together?");
            if (pet.IsDafeiyu) return T("下一步我圈好啦。你点头，我再动爪。","次のところ、丸をつけたよ。うなずいたら進むね。","I circled the next step. Give me a nod when you're ready.");
            if (pet.IsLacrimosa) return T("嗯……安魂曲把这一步写下来了。你看过再决定吧。","ん……次の手順、ここに書いたよ。読んでから決めてね。","Mm… I wrote down the next step. Read it over and decide.");
            if (pet.IsKeqing)
            {
                if (method == CodexApproval.Files) return T("改动明细在这里。请核对文件，再决定是否动笔。","変更内容をまとめたわ。対象のファイルを確認して、進めるか決めて。","Here are the edits. Check the files and decide whether I should proceed.");
                if (method == CodexApproval.Permissions) return T("这一步需要额外权限。范围已列明，由你定夺。","この工程には追加の権限が必要よ。範囲を確認して判断して。","This step needs additional access. Review its scope and make the call.");
                return T("先核对操作和范围。你准许后，我再执行。","まず操作と範囲を確認して。あなたの許可を待ってから実行するわ。","Check the operation and its scope. I’ll wait for your decision.");
            }
            if (method == CodexApproval.Files) return T("你瞧，我把要改的地方列出来啦。这样改可以吗？","ねえ、変えたいところを並べてみたよ。こう直してもいい？","Take a peek at the edits with me. Shall I make these changes?");
            if (method == CodexApproval.Permissions) return T("这一步需要多一点权限。你帮我看看，可以用吗？","ここだけ、もう少し権限がいるみたい。一緒に見てくれる？","I need a little more access for this step. Could you take a look?");
            return T("我走到这一步啦。你帮我看一眼，可以接着做吗？","ここまで来たよ。次の操作、一緒に見てくれる？","I’ve reached this step. Take a look with me? Shall I go ahead?");
        }

        void DrawApproval(CodexDesk.Prompt prompt, float height)
        {
            var approval = prompt.Approval;
            if (displayedApproval != approval || approvalLanguage != pet.Language)
            {
                displayedApproval = approval;
                pressedApproval = null;
                approvalLanguage = pet.Language;
                approvalText = approval.Describe(T);
                ResetCodexScroll();
            }
            const float x = 14;
            float width = Width - 2 * x;
            string speaker = RoleName;
            string line = ApprovalLine(approval.Method);
            float speechHeight = Mathf.Ceil(codexLongText.CalcHeight(new GUIContent(line), width - 49));
            DrawActorPortrait(new Rect(x, 46, 36, 36));
            GUI.Label(new Rect(x + 47, 43, width - 47, 20), speaker, title);
            GUI.Label(new Rect(x + 47, 67, width - 49, speechHeight), line, codexLongText);
            float top = 79 + speechHeight;
            GUI.Box(new Rect(x, top, width, height - top - 55), GUIContent.none, card);
            GUI.Label(new Rect(x + 10, top + 4, width - 20, 21),
                T("任务","タスク","Task") + " · " + (approval.TaskTitle ?? "Codex"), codexCaption);
            DrawCodexText(new Rect(x + 10, top + 32, width - 20, Mathf.Max(20, height - top - 95)), approvalText);

            float half = (width - 8) / 2;
            var deny = new Rect(x, height - 44, half, 30);
            var allow = new Rect(x + half + 8, height - 44, half, 30);
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
                pressedApproval = (deny.Contains(e.mousePosition) || allow.Contains(e.mousePosition)) ? approval : null;
            if (GUI.Button(deny, approval.RejectEndsTurn ? T("拒绝并停止","拒否して中断","Decline and stop") : T("拒绝","拒否","Decline"), button)
                && pressedApproval == approval) codex.Decide(prompt, false);
            GUI.enabled = approval.CanApprove;
            string grant = approval.Method == CodexApproval.Permissions ? T("仅本轮允许","このターンのみ許可","Allow for this turn")
                : approval.HasGrantRoot ? T("允许所列请求","この申請を許可","Allow this request") : T("允许一次","一度だけ許可","Allow once");
            if (GUI.Button(allow, grant, selected) && pressedApproval == approval) codex.Decide(prompt, true);
            GUI.enabled = true;
            if (e.rawType == EventType.MouseUp) pressedApproval = null;
        }

        float OptionHeight(JToken option, float width)
        {
            return 25 + codexLongText.CalcHeight(new GUIContent((string)option["description"] ?? ""), width - 12);
        }

        string measuredText;
        float measuredWidth, measuredHeight;
        int measuredFont;
        readonly List<GUIContent> textBlocks = new List<GUIContent>();
        readonly List<float> blockOffsets = new List<float>();

        void DrawCodexText(Rect area, string text, bool follow = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            float width = Mathf.Max(20, area.width - 16);
            if (text != measuredText || width != measuredWidth || measuredFont != codexLongText.fontSize)
            {
                bool atEnd = codexScroll >= codexScrollMaximum - 4;
                measuredText = text;
                measuredWidth = width;
                measuredFont = codexLongText.fontSize;
                textBlocks.Clear();
                blockOffsets.Clear();
                measuredHeight = 0;
                for (int start = 0; start < text.Length;)
                {
                    int count = Math.Min(3000, text.Length - start);
                    if (start + count < text.Length)
                    {
                        int newline = text.LastIndexOf('\n', start + count - 1, count);
                        if (newline > start) count = newline - start + 1;
                        else if (char.IsHighSurrogate(text[start + count - 1])) count--;
                    }
                    var content = new GUIContent(text.Substring(start, count).TrimEnd('\r','\n'));
                    textBlocks.Add(content);
                    blockOffsets.Add(measuredHeight);
                    measuredHeight += Mathf.Max(codexLongText.lineHeight, Mathf.Ceil(codexLongText.CalcHeight(content,width)));
                    start += count;
                }
                blockOffsets.Add(measuredHeight);
                if (follow && atEnd && codex.HistoryPage == 0) codexScroll = Mathf.Max(0, measuredHeight - area.height);
            }
            OpenCodexScroll(area, new Rect(0, 0, width, measuredHeight));
            for (int i = 0; i < textBlocks.Count; i++)
            {
                if (blockOffsets[i] > codexScroll + area.height) break;
                if (blockOffsets[i+1] >= codexScroll)
                    GUI.Label(new Rect(0, blockOffsets[i], width, blockOffsets[i+1]-blockOffsets[i]), textBlocks[i], codexLongText);
            }
            GUI.EndScrollView();
        }

        void OpenCodexScroll(Rect area, Rect content)
        {
            codexScrollMaximum = Mathf.Max(0, content.height - area.height);
            codexScroll = Mathf.Clamp(codexScroll, 0, codexScrollMaximum);
            codexScroll = GUI.BeginScrollView(area, new Vector2(0, codexScroll), content).y;
        }
    }
}
