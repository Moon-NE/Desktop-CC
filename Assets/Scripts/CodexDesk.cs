using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MintUnityFull
{
    internal sealed partial class CodexDesk : IDisposable
    {
        internal enum State { Offline, Connecting, Idle, Running, NeedsInput, Ready, Failed }

        internal sealed class Chat
        {
            internal string Id, Title, Directory, ProjectId, Path, Origin, HistoryMode;
        }

        internal sealed class Prompt
        {
            internal JToken Id;
            internal string Method, ItemId, Details;
            internal JArray Questions;
            internal CodexApproval Approval;
            internal int Index;
            internal JObject Answers = new JObject();
        }

        readonly HashSet<string> owned = new HashSet<string>();
        readonly List<Prompt> prompts = new List<Prompt>();
        readonly Dictionary<string, JArray> changes = new Dictionary<string, JArray>();
        readonly StringBuilder reply = new StringBuilder();
        readonly string ownedFile;
        bool ownedUnreadable, ownedWriteFailed;
        internal bool IndexProblem => ownedUnreadable || ownedWriteFailed || linksUnreadable || linksWriteFailed;
        readonly string defaultDirectory;
        readonly Settings settings;
        readonly bool ephemeral;
        readonly CodexActivity monitor;
        readonly HashSet<string> localTurns = new HashSet<string>();
        readonly HashSet<string> seenAlerts = new HashSet<string>();
        readonly Dictionary<string, Chat> catalog = new Dictionary<string, Chat>();
        readonly DateTime launched = DateTime.UtcNow;
        DateTime nextScan;
        bool scanning;
        internal event Action<CodexActivity.Alert> ExternalNotice;
        internal bool ReadingCatalog => scanning;
        internal string CatalogError { get; private set; }
        CodexConnection connection, writer, modelReader;
        Task releasing;
        CodexDraftStore drafts = new CodexDraftStore(null);
        string draftIdentity;
        readonly string draftFolder;
        string draftKey = "new/";
        internal string DraftKey => draftKey;
        internal bool DraftSaveFailed => drafts.Failed;
        internal void FlushDraft() => drafts.Flush(true);
        internal bool DraftCatalogReady { get; private set; }
        internal bool RestoreRecentDraft()
        {
            string key = drafts.Latest;
            if (key == null || Busy) return false;
            if (key.StartsWith("new/",StringComparison.Ordinal))
            {
                string projectId = key.Substring(4);
                var project = Projects.Find(p => p.Id == projectId);
                if (projectId.Length != 0 && project == null) return false;
                ChooseProject(project);
                NewChat();
            }
            else
            {
                var chat = Chats.Find(c => c.Id == key);
                if (chat == null) return false;
                Select(chat);
            }
            return true;
        }
        int previewGeneration;
        DateTime nextPreview;
        bool readingPreview;
        internal bool PreviewFailed { get; private set; }
        readonly List<string> historyCursors = new List<string> { null };
        int historyPage;
        string olderCursor;
        internal bool CanReadOlder => !Busy && !readingPreview && olderCursor != null;
        internal bool CanReadNewer => !Busy && !readingPreview && historyPage > 0;
        internal int HistoryPage => historyPage;
        internal string LastReply { get; private set; } = "";
        internal string WorkLog { get; private set; } = "";
        internal string LoginUrl { get; private set; }
        internal bool CheckingAccount { get; private set; }
        internal bool SigningIn { get; private set; }
        int currentMessageStart;
        string currentMessageId;
        bool steering, receivingItems;
        internal bool CanSteer => writer != null && running && receivingItems && turn != null && !requesting && !steering && Question == null;
        readonly Dictionary<string,string> queued = new Dictionary<string,string>();
        readonly Dictionary<string,Tuple<string,string>> submissions = new Dictionary<string,Tuple<string,string>>();
        internal bool SelectedQueued => Selected != null && queued.ContainsKey(Selected.Id);
        string active, turn, lastSent, transcriptPrefix;
        bool requesting, running;
        State state;

        internal CodexDesk(string baseDirectory, Settings settings, bool ephemeral = false,string draftFolder = null)
        {
            this.ephemeral = ephemeral;
            this.draftFolder = draftFolder;
            this.settings = settings;
            ownedFile = Path.Combine(baseDirectory, "codex-chats.json");
            projectLinksFile = Path.Combine(baseDirectory, "codex-pending-projects.json");
            defaultDirectory = Path.GetDirectoryName(baseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            Directory = defaultDirectory;
            if (ephemeral)
            {
                var testHome = Environment.GetEnvironmentVariable("MINT_CODEX_REPLAY_HOME");
                if (!string.IsNullOrEmpty(testHome)) monitor = new CodexActivity(testHome, launched);
                return;
            }
            monitor = new CodexActivity(CodexHome, launched);
            ReadPendingProjectLinks();
            try
            {
                if (File.Exists(ownedFile))
                {
                    var ids = JArray.Parse(File.ReadAllText(ownedFile));
                    if (ids.Any(id => id.Type != JTokenType.String)) throw new JsonSerializationException();
                    owned.UnionWith(ids.Values<string>());
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                ownedUnreadable = true;
                Debug.LogWarning("Mint could not read its Codex chat list.");
            }
        }

        internal List<Chat> Chats { get; } = new List<Chat>();
        internal string Directory { get; set; }
        internal Chat Selected { get; private set; }
        internal bool Connected => connection?.Ready == true;
        internal bool Busy => requesting || running || releasing != null && !releasing.IsCompleted;
        internal bool SignedIn { get; private set; }
        internal bool CliUpdating { get; set; }
        internal bool CanSend => Connected && SignedIn && !Busy && !CliUpdating && Models.Count > 0;
        internal List<SharedCharacterChats.Model> Models { get; } = new List<SharedCharacterChats.Model>();
        internal bool ReadingModels { get; private set; }
        internal bool ModelLoadFailed { get; private set; }
        internal bool DesktopOffersMoreModels { get; private set; }
        internal SharedCharacterChats.Model ChosenModel => Models.Find(model => model.Id == settings.CodexModel);
        internal string ChosenEffort => ChosenModel == null ? null : SharedCharacterChats.Effort(ChosenModel, settings.CodexEffort);
        internal bool CanContinueOriginal => IsOriginal && !ephemeral;
        internal bool IsOriginal => Selected != null && !owned.Contains(Selected.Id);
        internal State Status => state;
        internal string Error { get; private set; }
        internal string Transcript { get; private set; } = "";
        internal string Draft
        {
            get => drafts.Get(draftKey)?.Text ?? "";
            set => drafts.Set(draftKey,value,Directory);
        }
        internal Prompt Question => prompts.Count == 0 ? null : prompts[0];
        internal event Action<State> Notice;

        internal void RegisterReplay(Chat chat) { if (ephemeral) monitor?.Register(chat); }

        internal void Pump()
        {
            drafts.Flush(false);
            Mentions.Pump();
            connection?.Pump();
            modelReader?.Pump();
            writer?.Pump();
            if (Connected && SignedIn && !scanning && DateTime.UtcNow >= nextScan) Scan(false);
            if (monitor == null) return;
            while (monitor.Next(out var alert))
            {
                if ((running && active == alert.Thread) || localTurns.Contains(alert.Thread + "/" + alert.Turn) || !seenAlerts.Add(alert.Key)) continue;
                if (Selected?.Id == alert.Thread) nextPreview = DateTime.MinValue;
                ExternalNotice?.Invoke(alert);
            }
        }

        internal void Connect()
        {
            if (state == State.Connecting || Connected) return;
            connection?.Dispose();
            state = State.Connecting;
            requesting = true;
            Error = null;
            connection = new CodexConnection((_, error) =>
            {
                if (Failed(error)) return;
                state = State.Idle;
                requesting = false;
                LoadProjects();
                ReadAccount();
                LoadModels();
            });
            connection.Message += message =>
            {
                if (message["id"] != null) connection.Unsupported(message["id"]);
                else if ((string)message["method"] == "account/login/completed" || (string)message["method"] == "account/updated")
                {
                    SigningIn = false;
                    LoginUrl = null;
                    if (message["params"]?["error"]?.Type == JTokenType.String) Error = (string)message["params"]["error"];
                    ReadAccount();
                }
            };
            connection.Disconnected += reason =>
            {
                SignedIn = false;
                SigningIn = CheckingAccount = false;
                LoginUrl = null;
                Models.Clear();
                ReadingModels = false;
                DesktopOffersMoreModels = false;
                if (writer != null) return;
                requesting = false;
                if (reason == "missing") Error = "@missing";
                else if (Error == null || Status != State.Failed) Error = "@closed";
                SetState(State.Failed, true);
            };
        }

        internal void LoadModels()
        {
            if (!Connected || ReadingModels || CliUpdating) return;
            ReadingModels = true;
            ModelLoadFailed = false;
            DesktopOffersMoreModels = false;
            CodexConnection probe = null;
            Action<JToken,string> finish = (result,error) =>
            {
                if (modelReader != probe || probe == null) return;
                modelReader = null;
                ReadingModels = false;
                if (error == null)
                {
                    Models.Clear();
                    Models.AddRange(SharedCharacterChats.ParseModels(result));
                    if (Models.Count == 1 && Connected) CheckSingleModel(Models[0]);
                }
                ModelLoadFailed = error != null || Models.Count == 0;
                Task.Run(() => probe.Dispose());
            };
            // The standalone CLI and desktop account can advertise different model IDs.
            // Query the same runtime that will actually execute the selected model.
            probe = new CodexConnection((_,error) =>
            {
                if (error != null) { finish(null,error); return; }
                probe.Request("model/list", new JObject { ["limit"] = 100 }, finish);
            }, taskExecution: true);
            modelReader = probe;
            probe.Disconnected += reason => finish(null,reason);
        }

        void CheckSingleModel(SharedCharacterChats.Model onlyModel)
        {
            var desktop = connection;
            desktop.Request("model/list", new JObject { ["limit"] = 100 }, (result, error) =>
            {
                if (error != null || desktop != connection || !Connected || ReadingModels ||
                    Models.Count != 1 || Models[0] != onlyModel) return;
                DesktopOffersMoreModels = SharedCharacterChats.ParseModels(result).Any(m => m.Id != onlyModel.Id);
            });
        }

        void ReadAccount()
        {
            CheckingAccount = true;
            connection.Request("account/read", new JObject { ["refreshToken"] = false }, (account, error) =>
            {
                CheckingAccount = false;
                if (error != null) { Error = error; return; }
                SignedIn = account?["account"] is JObject || account?.Value<bool?>("requiresOpenaiAuth") == false;
                if (SignedIn && !ephemeral)
                {
                    var profile = account?["account"] as JObject;
                    string identity = CodexHome + "|" + (string)profile?["type"] + "|" +
                        ((string)profile?["accountId"] ?? (string)profile?["email"] ?? "local");
                    if (identity != draftIdentity)
                    {
                        FlushDraft();
                        drafts = new CodexDraftStore(CodexDraftStore.AccountFile(identity,draftFolder));
                        draftIdentity = identity;
                    }
                }
                if (SignedIn) { Error = null; Refresh(); if (Models.Count == 0) LoadModels(); }
            });
        }

        internal void SignIn()
        {
            if (LoginUrl != null) { Application.OpenURL(LoginUrl); return; }
            if (!Connected || SigningIn || CheckingAccount || SignedIn) return;
            SigningIn = true;
            Error = null;
            connection.Request("account/login/start", new JObject { ["type"] = "chatgpt" }, (result, error) =>
            {
                if (!SigningIn) return;
                if (error == null && Uri.TryCreate((string)result?["authUrl"], UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps)
                {
                    LoginUrl = url.AbsoluteUri;
                    Application.OpenURL(LoginUrl);
                }
                else { SigningIn = false; Error = error ?? "Codex did not return a sign-in URL."; }
            });
        }

        internal JObject TurnOptions(string text, bool inOriginal)
        {
            var args = new JObject { ["input"] = WorkspaceInput(text,drafts.Get(draftKey)) };
            var chosen = ChosenModel;
            var model = chosen ?? (inOriginal ? null : Models.FirstOrDefault());
            if (model != null) args["model"] = model.Id;
            if (chosen != null && !string.IsNullOrEmpty(ChosenEffort)) args["effort"] = ChosenEffort;
            return args;
        }

        internal void Refresh()
        {
            if (!Connected || scanning) return;
            Scan(true);
        }

        void Scan(bool all)
        {
            if (!Connected || scanning) return;
            scanning = true;
            var rows = new List<Chat>();
            var cursors = new HashSet<string>();
            Action<string> page = null;
            page = cursor =>
            {
                var args = new JObject { ["limit"] = all ? 100 : 35, ["sortKey"] = "updated_at", ["currentAccountOnly"] = true };
                if (cursor != null) args["cursor"] = cursor;
                connection.Request("thread/list", args, (result, error) =>
                {
                    if (error == null)
                    {
                        foreach (var row in result["data"]?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                        {
                            var chat = new Chat { Id = (string)row["id"], Title = Heading(row), Directory = (string)row["cwd"],
                                ProjectId = (string)row["projectId"], Path = (string)row["path"], Origin = (string)row["originator"], HistoryMode = (string)row["historyMode"] };
                            if (!Guid.TryParse(chat.Id, out _)) continue;
                            rows.Add(chat);
                            if (owned.Contains(chat.Id) || chat.Origin == "mint_desktop" || chat.Origin == "codex_work_desktop" || chat.Origin == "Codex Desktop" || chat.Origin == "codex_desktop")
                                monitor?.Register(chat);
                        }
                        string next = (string)result["nextCursor"];
                        if (all && !string.IsNullOrEmpty(next) && cursors.Add(next)) { page(next); return; }
                        if (all) { DraftCatalogReady = true; catalog.Clear(); resolvedProjects.Clear(); }
                        foreach (var chat in rows)
                        {
                            ReconcileProjectLink(chat);
                            if (!catalog.TryGetValue(chat.Id, out var previous) || previous.Directory != chat.Directory || previous.ProjectId != chat.ProjectId)
                                resolvedProjects.Remove(chat.Id);
                            catalog[chat.Id] = chat;
                        }
                        Chats.Clear();
                        var ids = new HashSet<string>();
                        foreach (var chat in rows.Concat(catalog.Values))
                            if (ids.Add(chat.Id)) Chats.Add(chat);
                    }
                    CatalogError = error;
                    scanning = false;
                    nextScan = DateTime.UtcNow.AddSeconds(8);
                });
            };
            page(null);
        }

        internal void Select(Chat chat)
        {
            if (Busy || !Connected) return;
            Selected = chat;
            draftKey = chat.Id;
            Directory = drafts.Get(draftKey)?.Directory ?? chat.Directory;
            Transcript = "";
            ResetWorkspaceHistory();
            Error = null;
            state = State.Idle;
            InvalidatePreview();
            RefreshPreview(true);
        }

        internal void InvalidatePreview()
        {
            previewGeneration++;
            readingPreview = false;
            PreviewFailed = false;
            nextPreview = DateTime.MinValue;
        }

        void ResetWorkspaceHistory()
        {
            historyCursors.Clear();
            historyCursors.Add(null);
            historyPage = 0;
            olderCursor = null;
            LastReply = WorkLog = "";
            workOrder.Clear();
            workItems.Clear();
        }

        internal void MoveHistory(bool older)
        {
            if (older ? !CanReadOlder : !CanReadNewer) return;
            if (older) { historyCursors.Add(olderCursor); historyPage++; }
            else { historyCursors.RemoveAt(historyPage); historyPage--; }
            olderCursor = null;
            Transcript = LastReply = WorkLog = "";
            InvalidatePreview();
            RefreshPreview(true);
        }

        internal void RefreshPreview(bool force = false, bool background = false)
        {
            if (!Connected || Busy || Selected == null || readingPreview || (!force && DateTime.UtcNow < nextPreview)) return;
            if (ephemeral && owned.Contains(Selected.Id)) return;
            var chat = Selected;
            int version = previewGeneration;
            readingPreview = true;
            nextPreview = DateTime.UtcNow.AddSeconds(background ? 12 : 4);
            Action<JArray,string> finish = (rows,error) =>
            {
                if (version != previewGeneration) return;
                readingPreview = false;
                PreviewFailed = error != null;
                if (error == null)
                {
                    ReadPreview(rows);
                    if (historyPage > 0) nextPreview = DateTime.MaxValue;
                }
            };
            if (queued.TryGetValue(chat.Id, out var pendingId))
            {
                connection.Request("thread/queue/list",new JObject { ["threadId"]=chat.Id, ["limit"]=100 },(page,err) =>
                {
                    if (err == null && queued.TryGetValue(chat.Id,out var latest) && latest == pendingId && page?["nextCursor"]?.Type != JTokenType.String &&
                        !(page?["data"] as JArray ?? new JArray()).Any(q => (string)q["id"] == pendingId))
                        queued.Remove(chat.Id);
                });
            }
            connection.Request("thread/turns/list", new JObject
            {
                ["threadId"] = chat.Id, ["limit"] = 12, ["sortDirection"] = "desc", ["itemsView"] = "full", ["cursor"] = historyCursors[historyPage]
            }, (result, error) =>
            {
                if (version != previewGeneration) return;
                if (error == null) { olderCursor = (string)result["nextCursor"]; finish(result["data"] as JArray,null); }
                else if (historyPage > 0) finish(null,error);
                else
                {
                    connection.Request("thread/read", new JObject { ["threadId"] = chat.Id, ["includeTurns"] = true }, (older, olderError) =>
                    {
                        finish(new JArray(((older?["thread"] as JObject)?["turns"] as JArray ?? new JArray()).Reverse()),olderError);
                    });
                }
            });
        }

        void ReadPreview(JArray newestFirst)
        {
            var messages = new List<string>();
            LastReply = "";
            var activity = new List<string>();
            foreach (var t in (newestFirst ?? new JArray()).OfType<JObject>().Reverse())
                foreach (var item in (t["items"] as JArray ?? new JArray()).OfType<JObject>())
                {
                    string entry = WorkItem(item);
                    if (entry != null) activity.Add(entry);
                    if ((string)item["type"] == "agentMessage" && (string)item["phase"] != "commentary")
                    {
                        LastReply = (string)item["text"] ?? "";
                        messages.Add("Codex  ·  " + LastReply);
                    }
                    if ((string)item["type"] == "userMessage")
                    {
                        var text = string.Join("\n", (item["content"] as JArray ?? new JArray()).OfType<JObject>()
                            .Where(c => (string)c["type"] == "text").Select(c => (string)c["text"]));
                        if (!string.IsNullOrWhiteSpace(text)) messages.Add("›  " + text);
                    }
                }
            Transcript = string.Join("\n\n", messages);
            WorkLog = string.Join("\n\n", activity);
        }

        internal void NewChat()
        {
            if (Busy) return;
            Selected = null;
            DraftProject = CurrentProject;
            draftKey = "new/" + (DraftProject?.Id ?? "");
            ResetWorkspaceHistory();
            InvalidatePreview();
            Directory = drafts.Get(draftKey)?.Directory ?? DraftProject?.Roots.FirstOrDefault() ?? defaultDirectory;
            Transcript = "";
            Error = null;
            state = State.Idle;
        }

        internal void SendDraft(bool copy = false)
        {
            var input = Draft.Trim();
            if (!CanSend || string.IsNullOrEmpty(input)) return;
            if (string.IsNullOrWhiteSpace(Directory) || !Path.IsPathRooted(Directory) || !System.IO.Directory.Exists(Directory))
            {
                Error = "@directory";
                return;
            }

            var submittedKey = draftKey;
            var submittedDraft = drafts.Get(draftKey);
            FlushDraft();
            Error = null;
            requesting = true;
            if (historyPage > 0) Transcript = "";
            ResetWorkspaceHistory();
            InvalidatePreview();
            reply.Clear();
            currentMessageId = null;
            currentMessageStart = 0;
            receivingItems = false;
            changes.Clear();
            turn = null;
            bool inOriginal = CanContinueOriginal && !copy;
            var turnArgs = TurnOptions(input, inOriginal);
            var options = new JObject
            {
                ["cwd"] = Directory, ["approvalPolicy"] = "on-request",
                ["sandbox"] = ephemeral ? "read-only" : "workspace-write",
                ["model"] = (string)turnArgs["model"]
            };
            if (inOriginal) options = new JObject();
            if (Selected == null && !ephemeral) options["historyMode"] = "paginated";
            if (Selected == null && DraftProject != null) options["projectId"] = DraftProject.Id;
            if (Selected != null) options["threadId"] = Selected.Id;
            var method = Selected == null ? "thread/start" : IsOriginal && !inOriginal ? "thread/fork" : "thread/resume";
            if (method == "thread/start" || method == "thread/fork") options["ephemeral"] = ephemeral;
            if (method != "thread/start") options["excludeTurns"] = true;
            CodexConnection channel = null;
            channel = new CodexConnection((_, initError) =>
            {
                if (writer != channel) return;
                if (Failed(initError,true)) { ReleaseThread(); return; }
                channel.RequestWithMentions(method, options,(JArray)turnArgs["input"], (result, error) =>
                {
                    if (writer != channel) return;
                    if (error != null && error.IndexOf("active writer", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ReleaseThread();
                        if (method == "thread/resume") QueueOriginal(input,(JArray)turnArgs["input"]);
                        else { requesting = false; Error = "@writer"; }
                        return;
                    }
                    if (Failed(error, true)) { ReleaseThread(); return; }
                    var thread = result["thread"] as JObject;
                    active = (string)thread?["id"];
                    if (string.IsNullOrEmpty(active))
                    {
                        Failed("Codex did not return a chat.", true);
                        ReleaseThread();
                        return;
                    }
                    if (!inOriginal) Remember(active);
                    string projectId = (string)options["projectId"];
                    if (!ephemeral && projectId != null && (string)thread["projectId"] != projectId)
                    {
                        pendingProjectLinks[active] = projectId;
                        SavePendingProjectLinks();
                        nextScan = DateTime.MinValue;
                    }
                    Selected = new Chat
                    {
                        Id = active,
                        Title = string.IsNullOrWhiteSpace((string)thread["preview"]) ? Clip(input.Split('\r','\n')[0], 65) : Heading(thread),
                        ProjectId = (string)thread["projectId"] ?? Selected?.ProjectId ?? projectId,
                        HistoryMode = (string)thread["historyMode"],
                        Directory = (string)thread["cwd"] ?? Directory
                    };
                    draftKey = active;
                    lastSent = input;
                    var history = Transcript ?? "";
                    transcriptPrefix = history + (history.Length == 0 ? "" : "\n\n") + "›  " + input + "\n\nCodex  ·  ";
                    Transcript = transcriptPrefix;
                    running = true;
                    SetState(State.Running);
                    turnArgs["threadId"] = active;
                    channel.Request("turn/start", turnArgs, (started, startError) =>
                    {
                        if (writer != channel) return;
                        if (Failed(startError, true))
                        {
                            if (string.IsNullOrEmpty(Draft)) drafts.Set(draftKey,submittedDraft.Text,Directory,submittedDraft.Mentions);
                            if (submittedKey != draftKey && Draft.Trim() == input) drafts.Accepted(submittedKey,input);
                            FlushDraft();
                            ReleaseThread();
                            return;
                        }
                        drafts.Accepted(submittedKey,input);
                        requesting = false;
                        if (running) turn = (string)(started["turn"] as JObject)?["id"] ?? turn;
                    });
                });
            }, taskExecution: true, workingDirectory: Directory);
            writer = channel;
            channel.Message += message => { if (writer == channel) OnMessage(message); };
            channel.Disconnected += why =>
            {
                if (writer != channel) return;
                prompts.Clear();
                Failed(why,true);
                ReleaseThread();
            };
        }

        void QueueOriginal(string input,JArray items)
        {
            var id = Selected.Id;
            if (!submissions.TryGetValue(id,out var pending) || pending.Item1 != input)
                submissions[id] = pending = Tuple.Create(input,Guid.NewGuid().ToString());
            connection.RequestWithMentions("thread/queue/add",new JObject {
                ["threadId"]=id, ["clientUserMessageId"]=pending.Item2,
                ["input"]=items
            },items,(result,error) =>
            {
                requesting = false;
                if (Failed(error,true)) return;
                submissions.Remove(id);
                queued[id] = (string)result?["queuedSubmission"]?["id"];
                drafts.Accepted(id,input);
                nextPreview = DateTime.MinValue;
            },Directory);
        }

        void ReleaseThread()
        {
            var channel = writer;
            writer = null;
            prompts.Clear();
            changes.Clear();
            steering = false;
            if (active != null && pendingProjectLinks.ContainsKey(active)) nextScan = DateTime.MinValue;
            active = null;
            nextPreview = DateTime.MinValue;
            if (channel != null) releasing = Task.Run(() => channel.Dispose());
        }

        internal void Stop()
        {
            if (turn == null || !running || writer == null) return;
            writer.Request("turn/interrupt", new JObject { ["threadId"] = active, ["turnId"] = turn },
                (_, error) => { if (error != null) Error = error; });
        }

        internal void Steer()
        {
            string input = Draft.Trim();
            if (!CanSteer || input.Length == 0) return;
            var channel = writer;
            steering = true;
            Error = null;
            var items=WorkspaceInput(input,drafts.Get(draftKey));
            channel.RequestWithMentions("turn/steer", new JObject { ["threadId"] = active, ["expectedTurnId"] = turn,
                ["input"] = items },items, (_, error) =>
            {
                if (writer != channel) return;
                steering = false;
                if (error != null) { Error = error; return; }
                drafts.Accepted(draftKey,input);
                const string speaker = "\n\nCodex  ·  ";
                if (reply.Length == 0 && transcriptPrefix.EndsWith(speaker,StringComparison.Ordinal))
                    transcriptPrefix = transcriptPrefix.Substring(0,transcriptPrefix.Length-speaker.Length);
                transcriptPrefix += reply.ToString() + "\n\n›  " + input + speaker;
                reply.Clear();
                currentMessageStart = 0;
                currentMessageId = null;
                Transcript = transcriptPrefix;
            });
        }

        internal void AnswerQuestion(string answer)
        {
            var prompt = Question;
            if (prompt?.Questions == null || string.IsNullOrWhiteSpace(answer)) return;
            var key = (string)prompt.Questions[prompt.Index]["id"];
            prompt.Answers[key] = new JObject { ["answers"] = new JArray(answer.Trim()) };
            if (++prompt.Index == prompt.Questions.Count)
                Submit(prompt, new JObject { ["answers"] = prompt.Answers });
        }

        internal void Decide(Prompt prompt, bool approve)
        {
            if (prompt == null || Question != prompt || writer == null) return;
            if (prompt.Approval != null)
            {
                if (!approve && prompt.Approval.RejectByInterrupt) { Stop(); return; }
                var result = prompt.Approval.Response(approve);
                if (result != null) Submit(prompt, result);
                return;
            }
            if (approve) return;
            switch (prompt.Method)
            {
                case "item/tool/requestUserInput":
                    Submit(prompt, new JObject { ["answers"] = new JObject() });
                    break;
                case "mcpServer/elicitation/request":
                    Submit(prompt, new JObject { ["action"] = "cancel", ["content"] = JValue.CreateNull() });
                    break;
            }
        }

        void Submit(Prompt prompt, JObject result)
        {
            writer.Answer(prompt.Id, result);
            prompts.Remove(prompt);
            SetState(prompts.Count > 0 ? State.NeedsInput : State.Running);
        }

        void OnMessage(JObject message)
        {
            var data = message["params"] as JObject;
            if (data == null) return;
            var method = (string)message["method"];
            var request = message["id"];
            if (request != null)
            {
                if ((string)data["threadId"] == active && active != null &&
                    (method == "item/tool/requestUserInput" || method == "item/commandExecution/requestApproval" ||
                     method == "item/fileChange/requestApproval" || method == "item/permissions/requestApproval" ||
                     method == "mcpServer/elicitation/request"))
                {
                    if (prompts.Any(p => JToken.DeepEquals(p.Id, request))) return;
                    var itemId = (string)data["itemId"];
                    CodexApproval approval = null;
                    if (method == CodexApproval.Command || method == CodexApproval.Files || method == CodexApproval.Permissions)
                    {
                        changes.TryGetValue(itemId ?? "", out var files);
                        approval = new CodexApproval(method, data, files, Selected?.Title, Selected?.Directory ?? Directory);
                    }
                    var questions = data["questions"] as JArray;
                    prompts.Add(new Prompt { Id = request, Method = method, ItemId = itemId, Details = (string)data["message"],
                        Approval = approval, Questions = questions?.Count > 0 ? questions : null });
                    SetState(State.NeedsInput, true);
                }
                else writer.Unsupported(request);
                return;
            }

            if (active == null || (string)data["threadId"] != active) return;
            switch (method)
            {
                case "turn/started":
                    running = true;
                    turn = (string)(data["turn"] as JObject)?["id"];
                    if (turn != null) localTurns.Add(active + "/" + turn);
                    SetState(State.Running);
                    break;
                case "item/started":
                    receivingItems = true;
                    var item = data["item"] as JObject;
                    if ((string)item?["type"] == "fileChange" && item["changes"] is JArray files)
                        UpdateFileChanges((string)item["id"], files);
                    if ((string)item?["type"] == "agentMessage") BeginMessage((string)item["id"]);
                    RecordWork(item);
                    break;
                case "item/fileChange/patchUpdated":
                    if (data["changes"] is JArray updated) UpdateFileChanges((string)data["itemId"], updated);
                    break;
                case "turn/plan/updated":
                    var plan = data["plan"] as JArray;
                    if (plan != null) SetWork("plan", string.Join("\n", plan.Select(step => "[" + (string)step["status"] + "] " + (string)step["step"])));
                    break;
                case "item/agentMessage/delta":
                    string delta = (string)data["delta"];
                    if (!string.IsNullOrEmpty(delta))
                    {
                        BeginMessage((string)data["itemId"]);
                        reply.Append(delta);
                        Transcript = transcriptPrefix + reply;
                    }
                    break;
                case "item/completed":
                    var complete = data["item"] as JObject;
                    RecordWork(complete);
                    if ((string)complete?["type"] == "agentMessage" && complete["text"]?.Type == JTokenType.String)
                    {
                        BeginMessage((string)complete["id"]);
                        reply.Length = currentMessageStart;
                        reply.Append((string)complete["text"]);
                        if ((string)complete["phase"] != "commentary") LastReply = (string)complete["text"];
                        Transcript = transcriptPrefix + reply;
                    }
                    break;
                case "serverRequest/resolved":
                    if (prompts.RemoveAll(p => JToken.DeepEquals(p.Id, data["requestId"])) > 0)
                        SetState(prompts.Count > 0 ? State.NeedsInput : State.Running);
                    break;
                case "turn/completed":
                    running = false;
                    requesting = false;
                    turn = null;
                    prompts.Clear();
                    var completedTurn = data["turn"] as JObject;
                    if (completedTurn?["id"] != null) localTurns.Add(active + "/" + (string)completedTurn["id"]);
                    string status = (string)completedTurn?["status"];
                    Error = (string)(completedTurn?["error"] as JObject)?["message"];
                    if (status == "failed" && string.IsNullOrEmpty(Draft)) Draft = lastSent ?? "";
                    SetState(status == "completed" ? State.Ready : status == "interrupted" ? State.Idle : State.Failed, status != "interrupted");
                    ReleaseThread();
                    break;
            }
        }

        void UpdateFileChanges(string itemId, JArray files)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            changes[itemId] = files;
            foreach (var prompt in prompts)
                if (prompt.Method == CodexApproval.Files && prompt.ItemId == itemId)
                    prompt.Approval = prompt.Approval.WithChanges(files);
        }

        bool Failed(string error, bool alert = false)
        {
            if (error == null) return false;
            requesting = false;
            running = false;
            if (Error != "@missing" && Error != "@closed") Error = error;
            SetState(State.Failed, alert);
            return true;
        }

        void SetState(State next, bool notice = false)
        {
            state = next;
            if (notice) Notice?.Invoke(next);
        }

        void Remember(string id)
        {
            bool added = owned.Add(id);
            if (ephemeral || ownedUnreadable || (!added && !ownedWriteFailed)) return;
            try
            {
                AtomicFile.Json(ownedFile, owned);
                ownedWriteFailed = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                ownedWriteFailed = true;
                Debug.LogWarning("Mint could not save its Codex chat list.");
            }
        }

        static string Heading(JToken thread)
        {
            return Clip((string)thread["name"] ?? (string)thread["preview"] ?? "", 75).Replace('\r', ' ').Replace('\n', ' ');
        }

        static string Clip(string text, int limit = 12000)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length > limit ? text.Substring(0, limit) + "…" : text;
        }

        public void Dispose() { FlushDraft(); Mentions.Dispose(); monitor?.Dispose(); modelReader?.Dispose(); writer?.Dispose(); connection?.Dispose(); }
    }
}
