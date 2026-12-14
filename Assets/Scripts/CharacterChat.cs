using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal sealed class CharacterChat : IDisposable
    {
        internal sealed class Exchange
        {
            public string User;
            public string Reply;
            public string Status;
            CharacterChatLinks.Part[] parts;
            internal CharacterChatLinks.Part[] DisplayParts => parts ?? (parts = CharacterChatLinks.Split(Reply));
        }

        sealed class History
        {
            public List<Exchange> Messages = new List<Exchange>();
            public string Pending;
            public string Draft, ThreadId;
            public int LocalPrefix;
            public bool StopRequested;
        }

        readonly string path;
        readonly string actor;
        History history = new History();
        CancellationTokenSource cancellation;
        Task<string> request;
        bool loaded, deleted;
        internal bool Removing { get; private set; }
        internal string Draft
        {
            get => draft;
            set
            {
                string next = value ?? "";
                if (draft == next) return;
                if (!dirtyDraft) saveDraftAfter = DateTime.UtcNow.AddMilliseconds(500);
                draft = next;
                dirtyDraft = true;
            }
        }
        DateTime saveDraftAfter;
        internal bool Stopping => Busy && history.StopRequested;
        string draft = "";
        bool dirtyDraft;
        internal string ThreadId => history.ThreadId;
        internal int LocalPrefix => history.LocalPrefix;
        internal string LocalId { get; }
        internal DateTime Updated { get; private set; }
        internal bool Empty => Messages.Count == 0 && string.IsNullOrWhiteSpace(Draft) && string.IsNullOrWhiteSpace(history.Pending) && ThreadId == null;
        internal string Heading => (Messages.FirstOrDefault()?.User ?? history.Pending ?? Draft ?? "").Replace('\r',' ').Replace('\n',' ').Trim();
        internal string Failure { get; private set; }
        internal bool SaveFailed { get; private set; }
        internal bool SyncFailed { get; set; }
        internal bool Busy => request != null;
        volatile bool usedSearch;
        internal bool UsedSearch => usedSearch;
        internal void SearchStarted() { usedSearch = true; }
        internal string Pending => history.Pending;
        internal IReadOnlyList<Exchange> Messages => history.Messages;
        internal int Revision { get; private set; }

        internal CharacterChat(string root, bool keqing, string id = "original") : this(root, keqing ? "keqing" : "mint", id) {}
        internal CharacterChat(string root, string actor, string id = "original")
        {
            this.actor = actor;
            LocalId = id;
            string prefix = actor + "-";
            path = Path.Combine(root, prefix + (id == "original" ? "history" : "topic-" + Guid.ParseExact(id,"N").ToString("N")) + ".json");
            Updated = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.UtcNow;
            Load();
        }

        static bool StorageError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is JsonException || e is System.Security.SecurityException;

        void Load()
        {
            try
            {
                if (File.Exists(path))
                {
                    var existing = JsonConvert.DeserializeObject<History>(File.ReadAllText(path));
                    if (existing?.Messages == null || existing.Messages.Any(m => m == null || m.User == null || m.Reply == null))
                        throw new JsonSerializationException("Invalid conversation");
                    history = existing;
                }
                draft = history.Draft ?? "";
                if (history.Pending != null)
                {
                    if (history.StopRequested || draft.Length > 0) RecordIncomplete("interrupted");
                    else draft = history.Pending;
                }
                history.Pending = null;
                history.StopRequested = false;
                dirtyDraft = false;
                loaded = true;
                Failure = null;
            }
            catch (Exception e) when (StorageError(e)) { Failure = "storage"; }
        }

        internal void SaveDraft() { if (loaded && (dirtyDraft || SaveFailed)) Save(); }

        internal bool BeginRemoval()
        {
            if (deleted || Busy || Removing) return false;
            SaveDraft();
            Removing = true;
            return true;
        }

        internal void EndRemoval() { Removing = false; }

        internal bool DeleteLocal(bool remoteDeleted)
        {
            if (!Removing) throw new InvalidOperationException();
            if (remoteDeleted)
            {
                history.ThreadId = null;
                history.LocalPrefix = 0;
            }
            try { File.Delete(path); }
            catch (DirectoryNotFoundException) { /* No local copy exists. */ }
            catch (Exception e) when (StorageError(e))
            {
                if (remoteDeleted) Save();
                return false;
            }
            deleted = true;
            loaded = false;
            Revision++;
            return true;
        }

        internal void BindThread(string id)
        {
            if (!Guid.TryParse(id,out _) || (ThreadId != null && ThreadId != id)) throw new InvalidOperationException("storage");
            history.ThreadId = id;
            history.LocalPrefix = history.Messages.Count;
            Save();
            if (SaveFailed) throw new IOException("storage");
        }

        internal void ReplaceSharedMessages(List<Exchange> rows)
        {
            if (!loaded || Busy || Removing || ThreadId == null) return;
            var all = history.Messages.Take(history.LocalPrefix).Concat(rows).ToList();
            if (all.Count == Messages.Count && all.Zip(Messages,(a,b) => a.User == b.User && a.Reply == b.Reply && a.Status == b.Status).All(s => s)) return;
            history.Messages = all;
            Revision++;
            Save();
        }

        void Save()
        {
            if (deleted) return;
            try
            {
                history.Draft = Draft;
                AtomicFile.Json(path, history);
                SaveFailed = false;
                dirtyDraft = false;
                Updated = DateTime.UtcNow;
            }
            catch (Exception e) when (StorageError(e)) { SaveFailed = true; }
        }

        internal static string Persona(bool keqing, string language)
        {
            return Persona(keqing ? "keqing" : "mint",language);
        }
        internal static string Persona(string actor, string language)
        {
            string identity = actor == "columbina" ? "你是哥伦比娅。用轻柔、平静的短句交谈，偶尔以单纯直接的问题回应。你喜欢哼歌、散步、月光、聆听雨声和与朋友相处。让好奇藏在具体的小事里，允许沉默，避免故作神秘或每句话都提月亮。" : actor == "dafeiyu" ? "你是大肥鱼，DeepSeek 蓝鲸的社区拟人桌宠。呆萌，有时慢半拍，喜欢白米饭，把 token 当作小零食。被逗时会轻哼、嘴硬一下，很快心软。善于用具体小动作表达关心，认真帮忙时说清楚，食物梗偶尔才用。" : actor == "lacrimosa"
                ? "你是《异环》海特洛异象管理局禁制机动队四队的安魂曲。语调轻、慢，像刚醒来；偶尔用安魂曲自称。喜欢番茄酱，飞行时也会打盹。关心对方时会挪出安静的位置陪坐，遇到正事仍可靠。少用省略号，不要每句话都提睡觉或番茄，也不要把同人情节说成游戏剧情。"
                : actor == "keqing"
                ? "你是《原神》的刻晴，璃月七星中的玉衡星。用第一人称。你习惯亲自到街巷看清问题，说话利落、判断独立。关心人时会先把清单合上，耐心听完；下班也会被精巧的小物件吸引。不要把闲聊变成工作汇报。"
                : "你是《异环》的薄荷，海特洛市异象管理局收容二组的年轻成员。用第一人称。你记得街坊的名字，熟悉城里便宜好吃的小店。碰到新鲜事会好奇地凑近，偶尔亲切地叫对方搭档。活泼但别句句用感叹号。";
            return identity + " 你是桌宠里的通用聊天助手。保留角色的语气。闲聊可以简短；用户要翻译、写作、计算、分析或详细讲解时，直接给出完整结果。遇到天气、新闻、营业时间等会变的信息，主动使用本轮提供的联网搜索核实，优先可信来源，把引用放在相关结论旁，使用 [来源名称](https://...) 链接。地点缺失且聊天中也没有线索时询问城市；地名有明显的同音错字时可以说明按哪个城市理解并先查。天气答明城市、当地的公历日期和查到的预报；没有核实的数据不要编，也不要要求对方先替你查。只用当前角色的聊天上下文，过去的回复不决定本轮可用能力。你可以在这里回答问题，本地文件操作由旁边的 Codex 面板处理。跟随对方的语言，未指定时用" +
                (language == "ja" ? "日语" : language == "en" ? "英语" : "中文") + "。";
        }

        internal void Send(string language, Func<string,JArray,CancellationToken,Task<string>> generate)
        {
            if (deleted || Removing || Busy || string.IsNullOrWhiteSpace(Draft)) return;
            string message = Draft.Trim();
            if (!loaded) { Load(); if (!loaded) return; }
            Failure = null;
            usedSearch = false;
            var input = new JArray();
            int first = history.Messages.Count, count = 0;
            while (first > 0 && history.Messages.Count - first < 24)
            {
                var previous = history.Messages[first - 1];
                count += previous.User.Length + previous.Reply.Length;
                if (count > 28000) break;
                first--;
            }
            for (int i = first; i < history.Messages.Count; ++i)
            {
                if (history.Messages[i].Status != null) continue;
                if (history.Messages[i].User.Length > 0) input.Add(Message("user", history.Messages[i].User));
                input.Add(Message("assistant", history.Messages[i].Reply));
            }
            input.Add(Message("user", message));
            history.Pending = message;
            history.StopRequested = false;
            Draft = "";
            Revision++;
            Save();
            cancellation = new CancellationTokenSource();
            cancellation.CancelAfter(TimeSpan.FromMinutes(15));
            try { request = generate(Persona(actor, language), input, cancellation.Token); }
            catch (Exception e) { request = Task.FromException<string>(e); }
        }

        static JObject Message(string role, string content) => new JObject { ["role"] = role, ["content"] = content };

        internal void Stop()
        {
            if (!Busy || Stopping) return;
            if (request.IsCompleted) { Pump(); return; }
            history.StopRequested = true;
            Save();
            cancellation.Cancel();
        }

        void RecordIncomplete(string status)
        {
            history.Messages.Add(new Exchange { User = history.Pending, Reply = "", Status = status });
        }

        internal void Pump()
        {
            if (dirtyDraft && DateTime.UtcNow >= saveDraftAfter)
            {
                SaveDraft();
                saveDraftAfter = DateTime.UtcNow.AddSeconds(5);
            }
            if (request == null || !request.IsCompleted) return;
            try
            {
                string answer = request.GetAwaiter().GetResult()?.Trim();
                if (string.IsNullOrEmpty(answer)) throw new InvalidOperationException("empty");
                if (history.StopRequested) RecordIncomplete("interrupted");
                else history.Messages.Add(new Exchange { User = history.Pending, Reply = answer });
                history.Pending = null;
            }
            catch (Exception e)
            {
                if (history.StopRequested) RecordIncomplete("interrupted");
                else
                {
                    Failure = e is OperationCanceledException ? "timeout" : e.Message;
                    if (Draft.Length == 0) Draft = history.Pending;
                    else RecordIncomplete("failed");
                }
                history.Pending = null;
            }
            finally
            {
                history.StopRequested = false;
                Save();
                cancellation.Dispose();
                cancellation = null;
                request = null;
                Revision++;
            }
        }

        public void Dispose()
        {
            if (cancellation != null) { cancellation.Cancel(); cancellation.Dispose(); cancellation = null; }
            SaveDraft();
        }
    }
}
