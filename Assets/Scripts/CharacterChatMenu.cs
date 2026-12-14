using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        readonly CharacterChatShelf[] characterChats = new CharacterChatShelf[Characters.Length];
        readonly SharedCharacterChats sharedChats = new SharedCharacterChats();
        enum CharacterPage { Chat, History, Models, Delete }
        CharacterPage characterPage;
        double nextSharedRead;
        string characterChatDirectory;
        bool preferCharacterChat, characterPanel, focusCharacterDraft, followCharacterReply;
        float characterScroll, characterScrollMax, imeCommitUntil;
        int chatRevision, visibleTurns;
        GUIStyle chatProse, chatEditor, chatLink;
        internal bool IsChatWorkspace => characterPanel || codexOpen;

        string RoleName => CharacterName(pet.Actor);
        string ChatWithName => T("和" + RoleName + "聊聊", RoleName + "と話す", "Chat with " + RoleName);
        CharacterChat CurrentCharacterChat => CurrentShelf.Current;
        CharacterChatShelf CurrentShelf
        {
            get
            {
                int index = Array.IndexOf(Characters,pet.Actor);
                if (characterChats[index] != null) return characterChats[index];
                string folder = characterChatDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopCCv3", "CharacterChats");
                return characterChats[index] = new CharacterChatShelf(folder, pet.Actor);
            }
        }

        internal void OpenAssistant()
        {
            if (preferCharacterChat) OpenCharacterChat();
            else OpenCodex();
        }

        void OpenCharacterChat()
        {
            cliPanel = cliBubble = false;
            preferCharacterChat = characterPanel = IsOpen = true;
            codexOpen = codexNotice = Talking = false;
            ShowCharacterPage(CharacterPage.Chat);
            desktop.PlaceConversation();
            desktop.FocusMenuInput();
        }

        bool ApiRoute => CurrentCharacterChat.ThreadId == null && (CurrentShelf.Settings.Api ?? CharacterChatReply.UsesApi);

        void ShowCharacterPage(CharacterPage page)
        {
            if (page != CharacterPage.Delete && removalTask == null)
            {
                removalChat = null;
                removalShelf = null;
            }
            characterPage = page;
            characterScroll = characterScrollMax = 0;
            focusCharacterDraft = followCharacterReply = page == CharacterPage.Chat;
            visibleTurns = 24;
            chatRevision = CurrentCharacterChat.Revision;
            if (!ApiRoute) sharedChats.Connect();
            nextSharedRead=0;
        }

        void UpdateCharacterChats()
        {
            sharedChats.Pump();
            foreach (var shelf in characterChats) shelf?.Pump();
            FinishCharacterRemoval();
            if (characterPanel && characterPage == CharacterPage.Chat && pet.Now >= nextSharedRead)
            {
                nextSharedRead=pet.Now+12;
                _ = sharedChats.Refresh(CurrentCharacterChat);
            }
        }

        void DrawCharacterShortcut(float width)
        {
            if (GUI.Button(new Rect(0,1,width,27), "ChatGPT · " + ChatWithName, selected)) OpenCharacterChat();
        }

        // Both modes share the same native pet window and the same tab positions.
        Rect ChatGptTab => new Rect(12,9,76,26);
        void DrawModeTabs()
        {
            if (GUI.Button(ChatGptTab, "ChatGPT", characterPanel ? selected : button) && !characterPanel) OpenCharacterChat();
            if (GUI.Button(new Rect(92,9,61,26), "Codex", codexOpen ? selected : button) && !codexOpen) OpenCodex();
        }

        string ChatIssue(CharacterChat chat)
        {
            if (chat.SaveFailed || chat.Failure == "storage") return T("聊天记录未能保存或读取，请检查本机存储。","会話を保存・読込できません。空き容量をご確認ください。","Could not save or read this chat. Check local storage.");
            switch (chat.Failure)
            {
                case null: return "";
                case "missing":
                case "sign-in": return T("请在这台电脑安装并登录 Codex，再点发送。","このPCでCodexにログインして、もう一度送信してください。","Sign in to Codex on this PC, then send again.");
                case "api-key": return T("请检查这台电脑的 OpenAI API 密钥，再点发送。","OpenAI API キーを確認して再送信してください。","Check this PC’s OpenAI API key and send again.");
                case "writer": return T("这条聊天正由 Codex 使用。请先在那里结束本轮，或切换到另一条聊天后重试。","Codexでこの会話を閉じてから再送信してください。","Codex is using this chat. Switch away there, then retry.");
                case "model": return T("当前模型不可用，请在「模型」里重新选择。","モデルを選び直してください。","Choose an available model in Models.");
                case "limit": return T("当前账号已到使用上限，请稍后再发。","利用上限に達しました。時間をおいて再送信してください。","Usage limit reached. Try again later.");
                case "timeout": return T("等待回复超时，可以再发一次。","応答がタイムアウトしました。再送信できます。","The reply timed out. You can send again.");
                default: return T("这次没连上，请检查连接后重试。","接続できませんでした。接続を確認して再試行してください。","Couldn’t connect. Check your connection and retry.");
            }
        }

        void SubmitCharacterChat()
        {
            if (CliBlocksTasks) return;
            var chat = CurrentCharacterChat;
            var prefs = CurrentShelf.Settings;
            bool api = ApiRoute; string actor = pet.Actor;
            chat.Send(pet.Language, (persona, messages, token) => api
                ? CharacterChatReply.GenerateApi(persona,messages,token,chat.SearchStarted,prefs.ApiModel,prefs.ApiEffort)
                : sharedChats.Send(chat,actor,persona,messages,prefs.Model,prefs.Effort,token));
            followCharacterReply = true;
            focusCharacterDraft = true;
        }

        void DrawCharacterChat(float height)
        {
            if (chatProse == null)
            {
                chatProse = new GUIStyle(label) {fontSize = 13, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false};
                chatLink = new GUIStyle(button) {fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = true, richText = false, padding = new RectOffset(8,8,4,4)};
                chatEditor = new GUIStyle(field) {alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false, padding = new RectOffset(8,8,6,4)};
            }
            var chat = CurrentCharacterChat;
            GUI.Box(new Rect(0,0,Width,height), GUIContent.none,panel);
            if (characterPage == CharacterPage.Delete) { DrawCharacterDelete(height); return; }
            DrawModeTabs();
            if (GUI.Button(new Rect(159,9,73,26),T("新聊天","新規","New chat"),button))
            { CurrentShelf.NewChat(); ShowCharacterPage(CharacterPage.Chat); }
            if (GUI.Button(new Rect(236,9,62,26),T("历史","履歴","History"),characterPage==CharacterPage.History ? selected : button))
                ShowCharacterPage(characterPage==CharacterPage.History ? CharacterPage.Chat : CharacterPage.History);
            if (GUI.Button(new Rect(Width-34,10,22,24), "×", closeButton)) desktop.CloseMenu();
            chat=CurrentCharacterChat;
            DrawActorPortrait(new Rect(13,45,30,30));
            GUI.Label(new Rect(50,42,Width-136,22), characterPage == CharacterPage.History ? T(RoleName+"的聊天记录",RoleName+"との履歴",RoleName+"’s chats") : ChatWithName, title);
            GUI.Label(new Rect(50,63,Width-60,17), CurrentModelCaption(), small);
            if (GUI.Button(new Rect(Width-75,42,62,23),T("模型","モデル","Models"),characterPage==CharacterPage.Models ? selected : button))
                ShowCharacterPage(characterPage==CharacterPage.Models ? CharacterPage.Chat : CharacterPage.Models);
            if (characterPage != CharacterPage.Chat) { DrawCharacterLibrary(height); return; }

            float editorTop = height - 72;
            var view = new Rect(12,85,Width-24,Mathf.Max(25,editorTop-91));
            string issue = CurrentShelf.StorageFailed ? T("聊天设置未能保存。","設定を保存できませんでした。","Could not save chat settings.") : ChatIssue(chat);
            if (chat.SyncFailed && string.IsNullOrEmpty(issue))
                issue = T("同步失败，显示本机记录。正在自动重试。","同期できません。端末の履歴を表示して再試行します。","Sync failed. Showing saved history while retrying.");
            if (!string.IsNullOrEmpty(issue)) view.height -= 31;
            DrawCharacterHistory(chat, view);
            if (!string.IsNullOrEmpty(issue))
                GUI.Label(new Rect(14,view.yMax+3,Width-28,30),issue,chatProse);

            GUI.enabled = !chat.Removing;
            bool sendKey = ConsumeSendKey("CharacterDraft");
            Rect editor = new Rect(12,editorTop,Width-91,46);
            GUI.SetNextControlName("CharacterDraft");
            chat.Draft = GUI.TextArea(editor,chat.Draft,4000,chatEditor);
            if (focusCharacterDraft && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("CharacterDraft");
                focusCharacterDraft = false;
            }
            var action = new Rect(Width-73,editorTop+5,61,34);
            if (chat.Busy)
            {
                GUI.enabled = !chat.Stopping;
                if (GUI.Button(action,chat.Stopping ? T("停止中","停止中","Stopping") : T("停止","停止","Stop"),button))
                    chat.Stop();
            }
            else
            {
                GUI.enabled = !chat.Removing && !CliBlocksTasks && !string.IsNullOrWhiteSpace(chat.Draft);
                if (GUI.Button(action,T("发送","送信","Send"),selected) || (GUI.enabled && sendKey)) SubmitCharacterChat();
            }
            GUI.enabled = true;
            GUI.Label(new Rect(12,editorTop+47,Width-24,20),chat.Busy
                ? T("可先写下一条，稍后手动发送","返信中も次の下書きを書けます","Draft your next message while waiting")
                : SendKeyHint,small);
            GUI.enabled = true;
        }

        void DrawCharacterHistory(CharacterChat chat, Rect view)
        {
            if (chat.Revision != chatRevision)
            {
                if (characterScroll >= characterScrollMax - 6) followCharacterReply = true;
                chatRevision = chat.Revision;
            }
            float w = view.width - 12;
            int start = Mathf.Max(0, chat.Messages.Count-visibleTurns);
            float total = start > 0 ? 31 : 0;
            for (int i=start; i<chat.Messages.Count; ++i)
            {
                var pair = chat.Messages[i];
                if (pair.User.Length > 0) total += MessageHeight(pair.User,w);
                total += ReplyHeight(pair.DisplayParts,w);
            }
            string opening = pet.IsColumbina ? T("原来是你。我听见椅子挪动的声音了。坐近一点好吗？","あ、あなただ。椅子を引く音がしたの。もう少し近くに座ってくれる？","Oh, it’s you. I heard your chair move. Will you sit a little closer?") : pet.IsDafeiyu ? T("等一下，我把饭勺放好。好啦，你说，我听着呢。","しゃもじ、ここに置いてっと。うん、聞いてるよ。","Let me put my rice paddle down. There. I’m all ears.") : pet.IsLacrimosa ? T("嗯……安魂曲听着呢。坐近一点，就不用说得那么大声了。","ん……レクイエム、聞いてるよ。もう少し近くに座って。","Mm… I’m listening. Sit a little closer so we can talk quietly.") : pet.IsKeqing
                ? T("今天想聊点什么？手头的事可以先放一放，我听着。","今日は何を話そうかしら。仕事は少し置いて、聞かせて。","What’s on your mind? The paperwork can wait. I’m listening.")
                : T("搭档，来啦！我刚路过一家香得不得了的小店。你今天碰上什么新鲜事了吗？","相棒、来たね！さっき、いい匂いのお店を見つけたよ。今日はどんな一日だった？","Hey, partner! I just walked past a place that smelled amazing. What’s new with you?");
            string waiting = chat.Stopping ? T("正在停止…","停止しています…","Stopping…") : chat.UsedSearch ? T("正在查阅网页…","ウェブを確認しています…","Checking the web…") : T("正在回复…","返事を書いています…","Replying…");
            bool showOpening = chat.Messages.Count == 0;
            if (showOpening) total += MessageHeight(opening,w);
            if (chat.Busy) total += MessageHeight(chat.Pending,w) + MessageHeight(waiting,w);
            characterScrollMax = Mathf.Max(0,total - view.height);
            if (followCharacterReply) { characterScroll = characterScrollMax; followCharacterReply = false; }
            characterScroll = Mathf.Clamp(characterScroll,0,characterScrollMax);
            HandleWheel(Event.current,view);
            characterScroll = GUI.BeginScrollView(view,new Vector2(0,characterScroll),new Rect(0,0,w,Mathf.Max(total,view.height))).y;
            float y = 0;
            if (start > 0)
            {
                if (GUI.Button(new Rect(0,0,w,25),T("更早的消息","以前のメッセージ","Earlier messages"),button)) visibleTurns += 24;
                y = 31;
            }
            if (showOpening) DrawCharacterMessage(ref y,w,opening,false);
            for (int i=start; i<chat.Messages.Count; ++i)
            {
                var pair = chat.Messages[i];
                if (pair.User.Length > 0) DrawCharacterMessage(ref y,w,pair.User,true);
                DrawCharacterMessage(ref y,w,pair.Reply,false,pair.DisplayParts,pair.Status);
            }
            if (chat.Busy)
            {
                DrawCharacterMessage(ref y,w,chat.Pending,true);
                DrawCharacterMessage(ref y,w,waiting,false);
            }
            GUI.EndScrollView();
        }

        float MessageHeight(string text, float w) => chatProse.CalcHeight(new GUIContent(text),w-43) + 36;
        float PartHeight(CharacterChatLinks.Part part, float w)
        {
            var size = (part.Url == null ? chatProse : chatLink).CalcHeight(new GUIContent(part.Text),w-43);
            return (part.Url == null ? size : Mathf.Max(23,size)) + 3;
        }
        float ReplyHeight(CharacterChatLinks.Part[] parts, float w)
        {
            float h = 33;
            foreach (var part in parts) h += PartHeight(part,w);
            return h;
        }
        void DrawCharacterMessage(ref float y, float w, string text, bool mine, CharacterChatLinks.Part[] parts = null, string status = null)
        {
            float h = parts == null ? MessageHeight(text,w) : ReplyHeight(parts,w);
            float x = mine ? 22 : 0;
            GUI.Box(new Rect(x,y,w-22,h-5), GUIContent.none, mine ? button : card);
            string speaker = mine ? T("你","あなた","You") : RoleName;
            if (status == "inProgress") speaker += T(" · 正在回复"," · 応答中"," · Replying");
            else if (status == "failed") speaker += T(" · 本轮失败"," · 失敗"," · Failed");
            else if (status == "interrupted") speaker += T(" · 已停止"," · 中断"," · Interrupted");
            GUI.Label(new Rect(x+9,y+4,w-42,15),speaker, small);
            if (parts == null) GUI.Label(new Rect(x+9,y+21,w-43,h-26),text,chatProse);
            else
            {
                float top = y + 21;
                foreach (var part in parts)
                {
                    float piece = PartHeight(part,w);
                    var rect = new Rect(x+9,top,w-43,piece-3);
                    if (part.Url == null) GUI.Label(rect,part.Text,chatProse);
                    else if (GUI.Button(rect,new GUIContent(part.Text,part.Url),chatLink)) Application.OpenURL(part.Url);
                    top += piece;
                }
            }
            y += h;
        }
    }
}
