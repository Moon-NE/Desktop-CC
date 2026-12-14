using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        internal IEnumerator VerifyCharacterChat(string folder, Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.7f);
            characterChatDirectory = Path.Combine(folder, "companion-" + Guid.NewGuid().ToString("N"));
            bool live = Array.IndexOf(Environment.GetCommandLineArgs(),"--live-character-chat") >= 0;
            pet.SelectCharacter("mint");
            var hwnd = desktop.Handle;
            desktop.OpenMenu();
            OpenCodex();
            yield return new WaitForEndOfFrame();
            check(IsCodexPanel, "Shared panel opens in task mode");
            ScreenCapture.CaptureScreenshot(characterChatDirectory + "-tabs.png");
            OpenCharacterChat();
            var mint = CurrentCharacterChat;
            check(characterPanel && !codexOpen && desktop.Handle == hwnd, "ChatGPT switches in place on the pet window");
            check(mint.Messages.Count == 0, "Test conversation starts empty");
            mint.Draft = "今天给我的盆栽取名叫蓝莓星。请用中文跟我打个招呼，顺便告诉我你的名字。";
            if (live) SubmitCharacterChat();
            else mint.Send("zh", (persona, messages, token) =>
            {
                check(persona.Contains("薄荷") && !persona.Contains("刻晴") && messages.Count == 1, "Mint receives only her persona and input");
                return Task.FromResult("我是薄荷！搭档，今天也给蓝莓星浇水了吗？");
            });
            check(mint.Busy && string.IsNullOrEmpty(mint.Draft), "Submitted text moves to the conversation");
            desktop.CloseMenu();
            var deadline = pet.Now + 135;
            while (mint.Busy && pet.Now < deadline) yield return null;
            check(mint.Messages.Count == 1 && mint.Messages[0].Reply.Contains("薄荷"), "Mint replies in character with the panel closed: " + mint.Failure);
            desktop.OpenMenu(); OpenCharacterChat();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(characterChatDirectory + "-mint.png");
            desktop.CloseMenu();
            pet.SwitchCharacter();
            desktop.OpenMenu(); OpenCharacterChat();
            var keqing = CurrentCharacterChat;
            check(keqing.Messages.Count == 0 && pet.IsKeqing, "Keqing opens her separate conversation");
            keqing.Draft = "辛苦了，能用中文告诉我，你叫什么名字，在璃月担任什么职务吗？";
            if (live) SubmitCharacterChat();
            else keqing.Send("zh", (persona, messages, token) =>
            {
                check(persona.Contains("刻晴") && !messages.ToString().Contains("蓝莓星"), "No Mint history supplied to Keqing");
                return Task.FromResult("我是刻晴，璃月七星中的玉衡。");
            });
            deadline = pet.Now + 135;
            while (keqing.Busy && pet.Now < deadline) yield return null;
            check(keqing.Messages.Count == 1 && keqing.Messages[0].Reply.Contains("刻晴") && !keqing.Messages[0].Reply.Contains("蓝莓星"), "Keqing responds in the shared panel: " + keqing.Failure);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(characterChatDirectory + "-keqing.png");
            desktop.CloseMenu(); pet.SelectCharacter("mint");
            characterChats[0].Dispose(); characterChats[0] = null;
            desktop.OpenMenu(); OpenCharacterChat();
            mint = CurrentCharacterChat;
            check(mint.Messages.Count == 1 && mint.Messages[0].User.Contains("蓝莓星"), "Restart restores this character’s conversation");
            mint.Draft = "我刚给盆栽取了什么名字？";
            if (live) SubmitCharacterChat();
            else mint.Send("zh",(persona, messages, token) =>
            {
                check(messages.Count == 3 && (string)messages[1]["role"] == "assistant", "Restored context includes the earlier exchange");
                return Task.FromResult("你叫它蓝莓星呀。");
            });
            deadline = pet.Now + 135;
            while (mint.Busy && pet.Now < deadline) yield return null;
            check(mint.Messages.Count == 2 && mint.Messages[1].Reply.Contains("蓝莓星"), "Mint recalls the earlier message after restart: " + mint.Failure);
            check(keqing.Messages.Count == 1 && !mint.SaveFailed && !keqing.SaveFailed, "Role history is saved independently");
            mint.Draft = "重试草稿";
            mint.Send("zh",(p,m,t) => Task.FromException<string>(new InvalidOperationException("unavailable")));
            mint.Pump();
            check(mint.Messages.Count == 2 && mint.Draft == "重试草稿" && mint.Failure != null, "Failed request restores text for retry");
            var restored = new CharacterChat(characterChatDirectory,false);
            check(restored.Draft == mint.Draft, "Interrupted text survives reopening");
            restored.Dispose();
            var api = CharacterChatReply.ApiBody("测试设定", new JArray(new JObject {["role"]="user",["content"]="你好"}));
            var response = JObject.Parse("{'status':'completed','output':[{'type':'message','content':[{'type':'output_text','text':'你好呀'}]}]}");
            check((string)api["instructions"] == "测试设定" && !(bool)api["store"] && (string)api["tools"][0]["type"] == "web_search" && CharacterChatReply.ApiText(response) == "你好呀", "Direct API request enables search and reads ordinary replies");
            var annotated = JObject.Parse("{'text':'🌦阵雨。明天降温。','annotations':[{'type':'url_citation','start_index':1,'end_index':4,'title':'预报','url':'https://example.com/f'}]}");
            var parts = CharacterChatLinks.Split(CharacterChatLinks.WithCitations(annotated));
            check(parts.Length == 3 && parts[0].Text == "🌦阵雨。" && parts[1].Url == "https://example.com/f" && parts[2].Text == "明天降温。", "Clickable citation stays next to the claim, including Unicode");
            check(CharacterChatLinks.Split("[资料](file:///C:/note.txt)").All(p => p.Url == null), "Only web sources can open from a reply");
            if (!live)
            {
                string legacyRoot=Path.Combine(characterChatDirectory,"previous-version");
                Directory.CreateDirectory(legacyRoot);
                string legacyFile=Path.Combine(legacyRoot,"mint-history.json");
                const string oldJson="{\"Messages\":[{\"User\":\"旧话题\",\"Reply\":\"记得。\"}],\"Pending\":\"未发完\"}";
                File.WriteAllText(legacyFile,oldJson);
                using(var old=new CharacterChatShelf(legacyRoot,false))
                    check(old.Current.Messages.Count==1 && old.Current.Draft=="未发完" && File.ReadAllText(legacyFile)==oldJson,"Opens previous-version history and pending text in place");
                var shelf=CurrentShelf;
                string original=mint.LocalId;
                shelf.NewChat();
                var second=shelf.Current;
                check(second!=mint && second.Messages.Count==0 && shelf.Chats.Count==2,"New topic starts with isolated context");
                second.Draft="日语发货通知";
                var delayed=new TaskCompletionSource<string>();
                second.Send("zh",(p,m,t)=>{check(m.Count==1,"New topic excludes the previous conversation");return delayed.Task;});
                shelf.Select(mint);
                delayed.SetResult("明日発送いたします。");
                shelf.Pump();
                check(mint.Messages.Count==2 && second.Messages.Count==1,"Background reply goes to its originating topic");
                shelf.Settings.Effort="high"; shelf.SaveSettings();
                characterChats[0].Dispose(); characterChats[0]=null;
                shelf=CurrentShelf;
                check(shelf.Chats.Count==2 && shelf.Current.LocalId==original && shelf.Settings.Effort=="high","Role history, selected topic and effort persist across restart");
                ShowCharacterPage(CharacterPage.History);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(characterChatDirectory+"-history.png");
                ShowCharacterPage(CharacterPage.Models);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(characterChatDirectory+"-models.png");
                ShowCharacterPage(CharacterPage.Chat);
                var temporaryTopic = shelf.Chats.Single(c => c.LocalId != original);
                AskCharacterDelete(temporaryTopic);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(characterChatDirectory+"-delete.png");
                yield return null;
                ShowCharacterPage(CharacterPage.History);
                check(shelf.Chats.Contains(temporaryTopic) && temporaryTopic.Messages.Count == 1,"Leaving deletion confirmation preserves messages");
                yield return VerifyHistoryRemoval(check);
                ShowCharacterPage(CharacterPage.Chat);
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--shared-history-check")>=0)
                {
                    shelf.NewChat();
                    var demo=shelf.Current;
                    deadline=pet.Now+40;
                    while(sharedChats.Models.Count==0 && pet.Now<deadline)yield return null;
                    var preferred=sharedChats.Models.FirstOrDefault();
                    check(preferred!=null,"Signed-in desktop model catalog available");
                    ShowCharacterPage(CharacterPage.Models);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(characterChatDirectory+"-available-models.png");
                    yield return null;
                    ShowCharacterPage(CharacterPage.Chat);
                    shelf.Settings.Model=preferred.Id; shelf.Settings.Effort="low";
                    string previousCheck=Environment.GetEnvironmentVariable("MINT_SHARED_VERIFY_THREAD");
                    if(Guid.TryParse(previousCheck,out _))
                    {
                        demo.BindThread(previousCheck);
                        var earlier=sharedChats.Refresh(demo);
                        deadline=pet.Now+40;while(!earlier.IsCompleted && pet.Now<deadline)yield return null;
                        check(demo.Messages.Count>=1 && demo.Messages[0].User.StartsWith("桌宠同步验证"),"Reuses the original verification chat");
                    }
                    else
                    {
                        demo.Draft="桌宠同步验证。请只回复「薄荷收到」。";
                        SubmitCharacterChat();
                        deadline=pet.Now+155;
                        while(demo.Busy && pet.Now<deadline)yield return null;
                    }
                    check(demo.ThreadId!=null && demo.Messages.Count>=1,"Persistent pet turn completes: "+demo.Failure);
                    Debug.Log("MINT_SHARED_CHAT id="+demo.ThreadId+" model="+preferred.Id+" effort=low");
                    int before=demo.Messages.Count;
                    // A separate app-server client resumes the released thread, as the desktop does.
                    using(var other=new SharedCharacterChats())
                    {
                        var external=other.Send(demo,"mint",CharacterChat.Persona(false,"zh"),
                            new JArray(new JObject{["role"]="user",["content"]="从另一端续聊，请只回复「接上了」。"}),preferred.Id,"low",System.Threading.CancellationToken.None);
                        deadline=pet.Now+150;
                        while(!external.IsCompleted && pet.Now<deadline){other.Pump();yield return null;}
                        check(external.Status==TaskStatus.RanToCompletion,"Second client continues the same thread: "+external.Exception?.GetBaseException().Message);
                    }
                    var refresh=sharedChats.Refresh(demo);
                    deadline=pet.Now+45;
                    while(!refresh.IsCompleted && pet.Now<deadline)yield return null;
                    check(demo.Messages.Count==before+1 && demo.Messages[before].User.Contains("另一端") && demo.Messages[before].Reply.Contains("接上"),"Pet history reads the external turn without duplicates");
                    ShowCharacterPage(CharacterPage.History);
                    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(characterChatDirectory+"-shared.png");
                }
            }
            if (live && Array.IndexOf(Environment.GetCommandLineArgs(),"--chat-ability-check") >= 0)
            {
                characterChats[0].Dispose();
                characterChats[0] = null;
                characterChatDirectory = Path.Combine(characterChatDirectory, "weather");
                OpenCharacterChat();
                var weather = CurrentCharacterChat;
                weather.Draft = "帮我看一下明天的天气";
                SubmitCharacterChat();
                deadline = pet.Now + 135;
                while (weather.Busy && pet.Now < deadline) yield return null;
                check(weather.Messages.Count == 1 && !weather.UsedSearch && System.Text.RegularExpressions.Regex.IsMatch(weather.Messages[0].Reply,"城市|地点|地区|地方|哪里|哪儿|地名|哪座|在哪"), "Asks for the missing city");
                weather.Draft = "帮我看一下明天伤害的天气";
                SubmitCharacterChat();
                deadline = pet.Now + 135;
                while (weather.Busy && pet.Now < deadline) yield return null;
                check(weather.Messages.Count == 2 && weather.UsedSearch, "Shanghai typo follow-up actually invoked web search");
                var forecast = weather.Messages[1];
                var day = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).AddDays(1);
                check(System.Text.RegularExpressions.Regex.IsMatch(forecast.Reply, day.Month + @"\s*[-/月.]\s*0?" + day.Day + @"(?!\d)"), "Forecast names tomorrow's date in Shanghai");
                check(forecast.Reply.Contains("上海") && System.Text.RegularExpressions.Regex.IsMatch(forecast.Reply, @"\d\s*(?:℃|°|度)") &&
                    forecast.DisplayParts.Any(p => p.Url != null), "Forecast gives Shanghai temperatures and a clickable source");
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(characterChatDirectory + "-forecast.png");
                weather.Draft = "帮我用日语写一句礼貌的发货通知，内容是您的订单明天发货。";
                SubmitCharacterChat();
                deadline = pet.Now + 135;
                while (weather.Busy && pet.Now < deadline) yield return null;
                check(weather.Messages.Count == 3 && weather.Messages[2].Reply.Contains("発送"), "Completes an ordinary writing and translation request");
            }
            OpenCodex();
            check(IsCodexPanel && !characterPanel && desktop.Handle == hwnd, "Return to Codex on the original pet window");
            desktop.CloseMenu();
        }

        IEnumerator VerifyHistoryRemoval(Action<bool,string> check)
        {
            string root = Path.Combine(characterChatDirectory,"delete-check");
            using (var shelf = new CharacterChatShelf(root,false))
            using (var otherRole = new CharacterChatShelf(root,true))
            {
                var local = shelf.Current;
                local.Draft = "保留的草稿";
                otherRole.Current.Draft = "刻晴的草稿";
                otherRole.Current.SaveDraft();
                shelf.NewChat();
                var synced = shelf.Current;
                string id = Guid.NewGuid().ToString();
                synced.BindThread(id);
                shelf.Select(local);
                var pending = new TaskCompletionSource<bool>();
                int calls = 0;
                Func<string,Task> remote = thread => {
                    check(thread == id,"Removal requests only the selected shared thread"); calls++; return pending.Task;
                };
                var first = shelf.RemoveChat(synced,true,remote);
                check(shelf.RemoveChat(synced,true,remote).Result == CharacterChatShelf.Removal.Busy && calls == 1,
                    "A second click cannot submit a second deletion");
                pending.SetException(new InvalidOperationException("connection"));
                while (!first.IsCompleted) yield return null;
                check(first.Result == CharacterChatShelf.Removal.RemoteFailed && shelf.Chats.Contains(synced) && synced.ThreadId == id,
                    "A Codex failure preserves the local conversation and its link");
                var retry = shelf.RemoveChat(synced,true,thread => {calls++; return Task.CompletedTask;});
                while (!retry.IsCompleted) yield return null;
                check(retry.Result == CharacterChatShelf.Removal.Done && calls == 2 && shelf.Current == local && local.Draft == "保留的草稿",
                    "Retry removes the selected thread and preserves the active draft");
                shelf.NewChat();
                var petOnly = shelf.Current;
                petOnly.BindThread(Guid.NewGuid().ToString());
                string file = Path.Combine(root,"mint-topic-"+petOnly.LocalId+".json");
                var removed = shelf.RemoveChat(petOnly,false,remote);
                check(removed.Result == CharacterChatShelf.Removal.Done && calls == 2 && shelf.Current == local,
                    "Pet-only deletion skips Codex and selects the remaining chat");
                petOnly.ReplaceSharedMessages(new System.Collections.Generic.List<CharacterChat.Exchange>());
                petOnly.Draft = "过期草稿"; petOnly.Dispose();
                check(!File.Exists(file),"An old refresh or draft cannot restore the deleted file");
                local.Send("zh",(p,m,t)=>Task.FromResult("测试回复"));
                check(shelf.RemoveChat(local,false,remote).Result == CharacterChatShelf.Removal.Busy,"Cannot delete a chat during a reply");
                shelf.Pump();
                check(shelf.RemoveChat(local,false,remote).Result == CharacterChatShelf.Removal.Done && shelf.Current.Empty,
                    "Deleting the last conversation leaves a usable blank chat");
            }
            using (var reopened = new CharacterChatShelf(root,false))
            using (var other = new CharacterChatShelf(root,true))
                check(reopened.Chats.All(c=>c.Empty) && other.Current.Draft=="刻晴的草稿",
                    "Deletion persists across restart and leaves the other character’s history intact");
        }
    }
}
