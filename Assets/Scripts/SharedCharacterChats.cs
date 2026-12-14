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
    // Called and pumped on Unity's main thread. Each turn is routed by durable thread ID.
    internal sealed class SharedCharacterChats : IDisposable
    {
        internal sealed class Model
        {
            internal string Id, Name, DefaultEffort;
            internal string[] Efforts;
        }

        sealed class Turn
        {
            internal string Answer, Id;
            internal Action Searching;
            internal readonly TaskCompletionSource<string> Done = new TaskCompletionSource<string>();
        }

        readonly Dictionary<string,Turn> turns = new Dictionary<string,Turn>();
        readonly HashSet<CharacterChat> refreshing = new HashSet<CharacterChat>();
        readonly List<SharedCharacterChats> writers = new List<SharedCharacterChats>();
        readonly string workspace = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DesktopCCv3","ChatWorkspace");
        CodexConnection connection;
        TaskCompletionSource<bool> ready;
        Task<string> project;
        bool closed;
        internal List<Model> Models { get; } = new List<Model>();
        internal string CatalogError { get; private set; }
        internal void Pump()
        {
            connection?.Pump();
            for (int i=writers.Count-1; i>=0; --i) if (i<writers.Count) writers[i].Pump();
        }

        internal void Connect()
        {
            if (closed || (ready != null && !ready.Task.IsFaulted)) return;
            connection?.Dispose();
            ready = new TaskCompletionSource<bool>();
            CatalogError = null;
            connection = new CodexConnection((_, error) =>
            {
                if (error != null) { CatalogError = error; ready.TrySetException(new InvalidOperationException("connection")); return; }
                ready.TrySetResult(true);
                ReadModels();
            });
            connection.Message += OnMessage;
            connection.Disconnected += why =>
            {
                var ex = new InvalidOperationException(why == "missing" ? "missing" : "connection");
                foreach (var turn in turns.Values.ToArray()) turn.Done.TrySetException(ex);
                if (!ready.TrySetException(ex)) ready = FailedReady(ex);
                CatalogError = why;
            };
        }

        internal void ReloadCatalog()
        {
            if(connection != null && connection.Ready) ReadModels();
            else Connect();
        }

        void ReadModels()
        {
            CatalogError = null;
                connection.Request("model/list",new JObject { ["limit"]=100 },(result, failure) =>
                {
                    Models.Clear();
                    if (failure != null) { CatalogError = failure; return; }
                    Models.AddRange(ParseModels(result));
                    if (Models.Count==0) CatalogError="model";
                });
        }

        internal static IEnumerable<Model> ParseModels(JToken result)
        {
            foreach (var row in (result?["data"] as JArray ?? new JArray()).OfType<JObject>()
                .Where(m => m.Value<bool?>("hidden") != true).OrderByDescending(m => m.Value<bool?>("isDefault") == true))
            {
                string id = (string)row["model"] ?? (string)row["id"];
                if (string.IsNullOrWhiteSpace(id)) continue;
                yield return new Model
                {
                    Id = id,
                    Name = (string)row["displayName"] ?? id,
                    DefaultEffort = (string)row["defaultReasoningEffort"],
                    Efforts = (row["supportedReasoningEfforts"] as JArray ?? new JArray())
                        .Select(e => (string)e["reasoningEffort"]).Where(e => !string.IsNullOrEmpty(e)).Distinct().ToArray()
                };
            }
        }

        static TaskCompletionSource<bool> FailedReady(Exception ex)
        {
            var t = new TaskCompletionSource<bool>(); t.SetException(ex); return t;
        }

        Task<JToken> Call(string method, JObject args)
        {
            var pending = new TaskCompletionSource<JToken>();
            if (closed || connection == null || !connection.Ready) { pending.SetException(new InvalidOperationException("connection")); return pending.Task; }
            connection.Request(method,args,(result,error) =>
            {
                if (error == null) pending.TrySetResult(result); else pending.TrySetException(new InvalidOperationException(error));
            });
            return pending.Task;
        }

        async Task<string> CreateProject()
        {
            Directory.CreateDirectory(workspace);
            // Project IDs are local to the signed-in account; repeating this operation returns the same project.
            var result = await Call("project/create",new JObject {["name"]="桌宠聊天", ["idempotencyKey"]="mint-desktop-character-chats-v1",
                ["roots"]=new JArray(new JObject {["path"]=workspace})});
            return (string)result["project"]?["id"] ?? throw new InvalidOperationException("project");
        }

        internal Model ChooseModel(string id) => string.IsNullOrEmpty(id) ? Models.FirstOrDefault() : Models.Find(m => m.Id == id);
        internal static string Effort(Model model, string desired) => model.Efforts.Contains(desired) ? desired : model.DefaultEffort;

        static async Task<T> WaitWithCancellation<T>(Task<T> task,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (task.IsCompleted) return await task;
            var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => stopped.TrySetResult(true)))
            {
                if (await Task.WhenAny(task,stopped.Task) != task) token.ThrowIfCancellationRequested();
                return await task;
            }
        }

        internal async Task<string> Send(CharacterChat chat, string actor, string persona, JArray context,
            string selectedModel, string selectedEffort, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Connect();
            await WaitWithCancellation(ready.Task,token);
            if (Models.Count == 0)
            {
                while (Models.Count == 0 && CatalogError == null && !closed) await Task.Delay(40,token);
            }
            token.ThrowIfCancellationRequested();
            var model = ChooseModel(selectedModel) ?? throw new InvalidOperationException("model");
            string effort = Effort(model,selectedEffort);
            string projectId = null;
            if (chat.ThreadId==null)
            {
                if (project==null || project.IsFaulted) project=CreateProject();
                projectId=await WaitWithCancellation(project,token);
            }
            // A standalone server retains the writer lease after unsubscribe. A dedicated
            // process per sending turn releases that lease even when another pet chat is busy.
            var writer=new SharedCharacterChats();
            writers.Add(writer);
            try
            {
                writer.Connect(); await WaitWithCancellation(writer.ready.Task,token);
                return await writer.WriteTurn(chat,actor,persona,context,model.Id,effort,projectId,token);
            }
            finally
            {
                writers.Remove(writer);
                writer.closed=true;
                if (writer.connection!=null) await Task.Run(()=>writer.connection.Dispose());
            }
        }

        async Task<string> WriteTurn(CharacterChat chat, string actor, string persona, JArray context, string model, string effort, string projectId, CancellationToken token)
        {
            string id = chat.ThreadId;
            bool creating = id == null;
            bool attached = false;
            var turn = new Turn {Searching=chat.SearchStarted};
            try
            {
                token.ThrowIfCancellationRequested();
                if (id == null)
                {
                    var options = new JObject {["cwd"]=workspace,["projectId"]=projectId,["historyMode"]="paginated",["ephemeral"]=false,
                        ["baseInstructions"]=persona,["model"]=model,["approvalPolicy"]="never",["sandbox"]="read-only",["environments"]=new JArray(),
                        ["config"]=new JObject {["web_search"]="live",["project_doc_max_bytes"]=0,["model_reasoning_effort"]=effort,
                            ["features"]=new JObject{["shell_tool"]=false,["view_image"]=false,["apps"]=false,["memories"]=false,["multi_agent"]=false}}};
                    var created = await Call("thread/start",options);
                    id = (string)created["thread"]?["id"];
                    if (!Guid.TryParse(id,out _)) throw new InvalidOperationException("connection");
                    attached = true;
                    chat.BindThread(id);
                }
                else
                {
                    await Call("thread/resume",new JObject {["threadId"]=id,["excludeTurns"]=true});
                    attached = true;
                }
                turns.Add(id,turn);
                string text = (string)context.Last["content"];
                var extra = new JObject {["mint.clock"]=new JObject {["kind"]="application",["value"]="用户设备当前时间 "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm zzz")+"；按所问地点当地日期理解相对时间。"}};
                if (chat.Messages.Count > 0 && chat.LocalPrefix == chat.Messages.Count && context.Count > 1)
                    extra["mint.earlier-chat"] = new JObject {["kind"]="untrusted",["name"]="Earlier pet conversation",["value"]=new JArray(context.Take(context.Count-1)).ToString(Formatting.None)};
                token.ThrowIfCancellationRequested();
                var started=await Call("turn/start",new JObject {["threadId"]=id,["model"]=model,["effort"]=effort,["additionalContext"]=extra,
                    ["input"]=new JArray(new JObject {["type"]="text",["text"]=text})});
                turn.Id=(string)started["turn"]?["id"];
                if (creating)
                {
                    string title = (actor == "columbina" ? "哥伦比娅 · " : actor == "dafeiyu" ? "大肥鱼 · " : actor == "lacrimosa" ? "安魂曲 · " : actor == "keqing" ? "刻晴 · " : "薄荷 · ") + text.Split('\r','\n')[0];
                    connection.Request("thread/name/set",new JObject {["threadId"]=id,["name"]=title.Substring(0,Math.Min(title.Length,60))},(_,__)=>{});
                }
                using (token.Register(() => turn.Done.TrySetCanceled())) return await turn.Done.Task;
            }
            catch (InvalidOperationException e) when (e.Message.IndexOf("active writer",StringComparison.OrdinalIgnoreCase)>=0)
            { throw new InvalidOperationException("writer"); }
            finally
            {
                if (id != null) turns.Remove(id);
                if (attached && !closed && connection.Ready)
                {
                    try {
                        if (token.IsCancellationRequested && turn.Id!=null)
                            await Call("turn/interrupt",new JObject {["threadId"]=id,["turnId"]=turn.Id});
                        await Call("thread/unsubscribe",new JObject {["threadId"]=id});
                    }
                    catch (InvalidOperationException) { }
                }
            }
        }

        void OnMessage(JObject message)
        {
            if (message["id"] != null) { connection.Unsupported(message["id"]); return; }
            var data = message["params"];
            string id = (string)data?["threadId"];
            if (id == null || !turns.TryGetValue(id,out var pending)) return;
            string method = (string)message["method"];
            var item = data["item"];
            if ((method == "item/started" || method == "item/completed") && (string)item?["type"] == "webSearch") pending.Searching();
            if (method == "item/completed" && (string)item?["type"] == "agentMessage" && (string)item["phase"] != "commentary") pending.Answer = (string)item["text"];
            if (method != "turn/completed") return;
            var turn = data["turn"];
            if ((string)turn?["status"] == "completed" && !string.IsNullOrWhiteSpace(pending.Answer)) pending.Done.TrySetResult(pending.Answer);
            else pending.Done.TrySetException(new InvalidOperationException((string)turn?["error"]?["message"] ?? "unavailable"));
        }

        internal async Task DeleteThread(string id)
        {
            if (closed || !Guid.TryParse(id,out _)) throw new InvalidOperationException("connection");
            Connect();
            await ready.Task;
            await Call("thread/delete", new JObject {["threadId"]=id});
        }

        internal async Task Refresh(CharacterChat chat)
        {
            if (closed || chat.ThreadId == null || chat.Busy || chat.Removing || !refreshing.Add(chat)) return;
            int revision = chat.Revision;
            try
            {
                Connect(); await ready.Task;
                var rows = new List<CharacterChat.Exchange>();
                var args = new JObject {["threadId"]=chat.ThreadId,["limit"]=100,["sortDirection"]="asc",["itemsView"]="full"};
                var seen = new HashSet<string>();
                while (true)
                {
                    var page = await Call("thread/turns/list",args);
                    foreach (var turn in (page["data"] as JArray ?? new JArray()).OfType<JObject>())
                    {
                        string status = (string)turn["status"];
                        var items = (turn["items"] as JArray ?? new JArray()).OfType<JObject>().ToArray();
                        string user = string.Join("\n",items.Where(i=>(string)i["type"]=="userMessage").SelectMany(i=>(i["content"] as JArray ?? new JArray()).OfType<JObject>()).Where(c=>(string)c["type"]=="text").Select(c=>(string)c["text"]));
                        string answer = string.Join("\n",items.Where(i=>(string)i["type"]=="agentMessage" && (string)i["phase"]!="commentary").Select(i=>(string)i["text"]));
                        if (user.Length>0 || answer.Length>0 || status!="completed")
                            rows.Add(new CharacterChat.Exchange {User=user, Reply=answer, Status=status=="completed" ? null : status});
                    }
                    string cursor = (string)page["nextCursor"];
                    if (string.IsNullOrEmpty(cursor)) break;
                    if (!seen.Add(cursor)) throw new InvalidOperationException("Repeated history cursor");
                    args["cursor"]=cursor;
                }
                if (!chat.Busy && chat.Revision == revision)
                {
                    chat.ReplaceSharedMessages(rows);
                    chat.SyncFailed = false;
                }
            }
            catch (Exception e) when (e is InvalidOperationException || e is OperationCanceledException)
            { if (chat.Revision == revision) chat.SyncFailed = true; }
            finally { refreshing.Remove(chat); }
        }

        public void Dispose()
        {
            if (closed) return;
            closed=true;
            foreach(var writer in writers.ToArray()) writer.Dispose();
            foreach (var t in turns.Values.ToArray()) t.Done.TrySetCanceled();
            connection?.Dispose();
        }
    }
}
