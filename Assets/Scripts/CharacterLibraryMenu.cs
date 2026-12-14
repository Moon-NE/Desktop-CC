using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        static readonly SharedCharacterChats.Model[] ApiModels = {
            new SharedCharacterChats.Model {Id="gpt-4.1-mini",Name="GPT-4.1 mini",Efforts=new string[0]},
            new SharedCharacterChats.Model {Id="gpt-5-mini",Name="GPT-5 mini",DefaultEffort="low",Efforts=new[]{"low","medium","high"}}
        };

        string EffortLabel(string effort)
        {
            switch(effort)
            {
                case "low":return T("低","低","Low");
                case "medium":return T("中","中","Medium");
                case "high":return T("高","高","High");
                case "xhigh":return T("超高","特高","Extra high");
                case "max":return T("最大","最大","Max");
                case "ultra":return T("极限","最高","Ultra");
                default:return effort ?? "";
            }
        }

        SharedCharacterChats.Model PanelModel()
        {
            var p=CurrentShelf.Settings;
            return ApiRoute ? ApiModels.FirstOrDefault(m=>m.Id==p.ApiModel) : sharedChats.ChooseModel(p.Model);
        }

        string CurrentModelCaption()
        {
            var m=PanelModel();
            string meter=ApiRoute ? T("API 计费","API 課金","API billing") : T("Codex 额度","Codex 利用枠","Codex allowance");
            if(m==null) return meter;
            string level=EffortLabel(SharedCharacterChats.Effort(m, ApiRoute ? CurrentShelf.Settings.ApiEffort : CurrentShelf.Settings.Effort));
            return meter+" · "+m.Name+(level.Length==0 ? "" : " · "+level);
        }

        CharacterChat removalChat;
        CharacterChatShelf removalShelf;
        Task<CharacterChatShelf.Removal> removalTask;
        string removalError;

        void AskCharacterDelete(CharacterChat chat)
        {
            if (removalTask != null || chat.Busy) return;
            removalChat = chat;
            removalShelf = CurrentShelf;
            removalError = "";
            ShowCharacterPage(CharacterPage.Delete);
        }

        void FinishCharacterRemoval()
        {
            if (removalTask == null || !removalTask.IsCompleted) return;
            var result = removalTask.GetAwaiter().GetResult();
            removalTask = null;
            if (!characterPanel || characterPage != CharacterPage.Delete || CurrentShelf != removalShelf)
            {
                removalChat = null;
                removalShelf = null;
                return;
            }
            switch (result)
            {
                case CharacterChatShelf.Removal.Done:
                    ShowCharacterPage(CharacterPage.History);
                    return;
                case CharacterChatShelf.Removal.RemoteMissing:
                    removalError = T("Codex 找不到这条聊天。可以选择「仅删桌宠」。","Codexにこの会話がありません。「この端末のみ」を選べます。","Codex couldn’t find this chat. You can choose Pet only.");
                    break;
                case CharacterChatShelf.Removal.RemoteFailed:
                    removalError = T("未能确认 Codex 删除成功。桌宠记录已保留，可以重试。","Codexで削除を確認できません。端末の履歴は残っています。","Couldn’t confirm deletion in Codex. The pet copy is still here. You can retry.");
                    break;
                case CharacterChatShelf.Removal.LocalCopyRemaining:
                    removalError = T("Codex 已删除。请检查本机文件是否可写，再删除桌宠记录。","Codexから削除しました。ファイルの権限を確認して端末側も削除してください。","Deleted in Codex. Check local file permissions, then delete the pet copy.");
                    break;
                case CharacterChatShelf.Removal.LocalFailed:
                    removalError = T("未能删除桌宠记录。请检查本机文件是否可写后重试。","端末から削除できません。ファイルの権限を確認してください。","Couldn’t delete the local copy. Check file permissions and retry.");
                    break;
                default:
                    removalError = T("这条聊天正在使用，请稍后重试。","この会話は使用中です。後でもう一度お試しください。","This chat is busy. Try again when it finishes.");
                    break;
            }
        }

        void DrawCharacterDelete(float height)
        {
            if (removalShelf != CurrentShelf || removalChat == null) { ShowCharacterPage(CharacterPage.History); return; }
            bool synced = removalChat.ThreadId != null;
            float w = Width - 32;
            GUI.Label(new Rect(16,14,w,26),T("删除聊天","会話を削除","Delete chat"),title);
            string heading = removalChat.Heading;
            if (heading.Length > 55) heading = heading.Substring(0,55) + "…";
            GUI.Label(new Rect(16,50,w,52),RoleName + " · " + heading,chatProse);
            string notice = synced
                ? T("「仅删桌宠」会保留 Codex 里的聊天。「两边都删」会永久删除这条聊天及其在 Codex 中的附属聊天。","「この端末のみ」ではCodexに会話が残ります。「両方から削除」はCodexの付随する会話も完全に削除します。","Pet only keeps the chat in Codex. Delete both permanently deletes this chat and its attached chats in Codex.")
                : T("将从这台电脑删除整条聊天和草稿。删除后无法恢复。","この端末から会話全体と下書きを削除します。元には戻せません。","Permanently delete this conversation and its draft from this PC.");
            float noteHeight = chatProse.CalcHeight(new GUIContent(notice),w);
            GUI.Label(new Rect(16,107,w,noteHeight+6),notice,chatProse);
            string status = removalTask == null ? removalError : T("正在删除…","削除中…","Deleting…");
            GUI.Label(new Rect(16,119+noteHeight,w,56),status,chatProse);
            float y = height - 47;
            float col = (w - (synced ? 12 : 6)) / (synced ? 3 : 2);
            GUI.enabled = removalTask == null;
            if (GUI.Button(new Rect(16,y,col,32),T("取消","キャンセル","Cancel"),button))
                ShowCharacterPage(CharacterPage.History);
            if (GUI.Button(new Rect(22+col,y,col,32),synced ? T("仅删桌宠","この端末のみ","Pet only") : T("确认删除","削除する","Delete chat"),button))
                removalTask = removalShelf.RemoveChat(removalChat,false,sharedChats.DeleteThread);
            if (synced && GUI.Button(new Rect(28+2*col,y,col,32),T("两边都删","両方から削除","Delete both"),button))
                removalTask = removalShelf.RemoveChat(removalChat,true,sharedChats.DeleteThread);
            GUI.enabled = true;
        }

        void DrawCharacterLibrary(float height)
        {
            var shelf=CurrentShelf;
            var view=new Rect(12,87,Width-24,height-99);
            bool history=characterPage==CharacterPage.History;
            var entries=history ? shelf.Chats.Where(c=>!c.Empty || c==shelf.Current).OrderByDescending(c=>c.Updated).ToArray() : null;
            bool api=ApiRoute;
            var choices=api ? ApiModels : sharedChats.Models.ToArray();
            var model=PanelModel();
            bool showRoutes=CharacterChatReply.UsesApi && shelf.Current.ThreadId==null;
            int modelRows=(choices.Length+1)/2, effortRows=((model?.Efforts.Length ?? 0)+2)/3;
            float h=history ? entries.Length*49 : (showRoutes?38:0)+24+Mathf.Max(1,modelRows)*29+(effortRows>0?28+effortRows*28:0)+35;
            characterScrollMax=Mathf.Max(0,h-view.height);
            HandleWheel(Event.current,view);
            float w=view.width-10;
            characterScroll=GUI.BeginScrollView(view,new Vector2(0,Mathf.Clamp(characterScroll,0,characterScrollMax)),new Rect(0,0,w,Mathf.Max(view.height,h))).y;
            float y=0;
            if(history)
            {
                foreach(var chat in entries)
                {
                    bool canDelete = !chat.Empty;
                    float deleteSpace = canDelete ? 54 : 0;
                    float openWidth = w-deleteSpace-(chat.ThreadId==null ? 0 : 66);
                    string name=chat.Heading;
                    if(name.Length==0)name=T("新聊天","新しい会話","New chat");
                    var rect=new Rect(0,y,openWidth,44);
                    bool picked=GUI.Button(rect,GUIContent.none,chat==shelf.Current?selected:button);
                    GUI.Label(new Rect(9,y+2,openWidth-17,19),name,label);
                    string meta=chat.Updated.ToLocalTime().ToString("MM/dd HH:mm")+" · "+(chat.ThreadId==null ? T("本机","このPC","Local") : "Codex");
                    GUI.Label(new Rect(9,y+21,openWidth-17,18),meta,small);
                    if(chat.ThreadId!=null && GUI.Button(new Rect(w-deleteSpace-62,y+8,62,27),"Codex ↗",button)) OpenNative(chat.ThreadId);
                    GUI.enabled = !chat.Busy && removalTask == null;
                    if(canDelete && GUI.Button(new Rect(w-50,y+8,50,27),T("删除","削除","Delete"),button)) AskCharacterDelete(chat);
                    GUI.enabled = true;
                    if(picked) {shelf.Select(chat); ShowCharacterPage(CharacterPage.Chat);}
                    y+=49;
                }
            }
            else
            {
                if(showRoutes)
                {
                    if(GUI.Button(new Rect(0,y,w/2-2,26),T("Codex 登录 · 同步","Codex · 同期","Codex · synced"),api?button:selected)) {shelf.Settings.Api=false; sharedChats.Connect(); shelf.SaveSettings();}
                    if(GUI.Button(new Rect(w/2+2,y,w/2-2,26),T("API · 本机记录","API · ローカル","API · local history"),api?selected:button)) {shelf.Settings.Api=true; shelf.SaveSettings();}
                    y+=38;
                }
                GUI.Label(new Rect(0,y,w,21),T("使用模型","モデル","Model"),label); y+=24;
                if(choices.Length==0)
                {
                    if(GUI.Button(new Rect(0,y,w,26),sharedChats.CatalogError==null ? T("正在读取可用模型…","読み込み中…","Loading models…") : T("重新加载模型","再読み込み","Reload models"),button)) sharedChats.ReloadCatalog();
                    y+=30;
                }
                for(int i=0;i<choices.Length;i++)
                {
                    var choice=choices[i];
                    float col=(w-4)/2;
                    if(GUI.Button(new Rect((i%2)*(col+4),y+(i/2)*29,col,25),choice.Name,model==choice?selected:button))
                    {
                        if(api){shelf.Settings.ApiModel=choice.Id; shelf.Settings.ApiEffort=SharedCharacterChats.Effort(choice,shelf.Settings.ApiEffort);}
                        else {shelf.Settings.Model=choice.Id; shelf.Settings.Effort=SharedCharacterChats.Effort(choice,shelf.Settings.Effort);}
                        shelf.SaveSettings();
                    }
                }
                y+=modelRows*29;
                if(model!=null && model.Efforts.Length>0)
                {
                    GUI.Label(new Rect(0,y+4,w,21),T("思考强度","推論の強度","Reasoning effort"),label);y+=28;
                    string active=SharedCharacterChats.Effort(model,api?shelf.Settings.ApiEffort:shelf.Settings.Effort);
                    for(int i=0;i<model.Efforts.Length;i++)
                    {
                        string level=model.Efforts[i];
                        float col=(w-8)/3;
                        if(GUI.Button(new Rect((i%3)*(col+4),y+(i/3)*28,col,24),EffortLabel(level),level==active?selected:button))
                        {
                            if(api)shelf.Settings.ApiEffort=level;else shelf.Settings.Effort=level;
                            shelf.SaveSettings();
                        }
                    }
                    y+=effortRows*28;
                }
                if(GUI.Button(new Rect(0,y+4,w,26),T("返回聊天","会話に戻る","Back to chat"),button))ShowCharacterPage(CharacterPage.Chat);
            }
            GUI.EndScrollView();
        }
    }
}
