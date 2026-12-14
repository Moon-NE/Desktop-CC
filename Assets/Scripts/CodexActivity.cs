using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    // Only files returned by the signed-in account's thread list are registered.
    internal sealed class CodexActivity : IDisposable
    {
        internal sealed class Alert
        {
            internal string Thread, Title, Detail, Key, Turn;
            internal CodexDesk.State State;
            internal bool WorkSummary;
        }

        sealed class Tail
        {
            internal string Id, Title, File, Turn;
            internal long Offset, Observed;
            internal DateTime Modified;
            internal bool Started;
        }

        readonly DateTime since;
        readonly string sessions;
        readonly ConcurrentQueue<Tail> registrations = new ConcurrentQueue<Tail>();
        readonly ConcurrentQueue<Alert> output = new ConcurrentQueue<Alert>();
        readonly Dictionary<string, Tail> tails = new Dictionary<string, Tail>();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        Thread worker;
        readonly byte[] buffer = new byte[32768];
        bool disposed;

        internal CodexActivity(string home, DateTime since)
        {
            this.since = since;
            sessions = Path.GetFullPath(Path.Combine(home, "sessions")).TrimEnd('\\') + "\\";
        }

        internal void Register(CodexDesk.Chat chat)
        {
            if (disposed || string.IsNullOrWhiteSpace(chat.Path) || !Guid.TryParse(chat.Id, out _)) return;
            string path;
            try { path = Path.GetFullPath(chat.Path); }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is IOException) { return; }
            if (!path.StartsWith(sessions, StringComparison.OrdinalIgnoreCase)) return;
            registrations.Enqueue(new Tail { Id = chat.Id, Title = chat.Title, File = path });
            // Register and Dispose run on the main thread. No watcher for an empty catalog.
            if (worker != null) return;
            worker = new Thread(Watch) { IsBackground = true, Name = "Mint Codex activity" };
            worker.Start();
        }

        internal bool Next(out Alert alert) => output.TryDequeue(out alert);

        void Watch()
        {
            do
            {
                while (registrations.TryDequeue(out var add))
                {
                    if (tails.TryGetValue(add.Id, out var existing) && existing.File == add.File) existing.Title = add.Title;
                    else tails[add.Id] = add;
                }
                foreach (var tail in tails.Values)
                {
                    if (stop.WaitOne(0)) return;
                    try { Read(tail); }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { }
                }
            } while (!stop.WaitOne(1100));
        }

        void Read(Tail tail)
        {
            var file = new FileInfo(tail.File);
            if (!file.Exists) return;
            if (!tail.Started)
            {
                if (file.LastWriteTimeUtc < since) tail.Offset = file.Length;
                tail.Started = true;
            }
            long end = file.Length;
            if (end < tail.Offset) { tail.Offset = tail.Observed = 0; tail.Turn = null; }
            // If the writer has paused halfway through a row, wait for new bytes
            // instead of reopening and parsing the same incomplete row on every tick.
            if (end == tail.Observed && file.LastWriteTimeUtc == tail.Modified) return;
            if (end == tail.Offset) return;
            using (var stream = new FileStream(tail.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                // A writer can flush a JSON row in pieces. Commit complete lines only.
                stream.Position = tail.Offset;
                var bytes = buffer;
                long pos = tail.Offset;
                using (var row = new MemoryStream())
                {
                    bool oversized = false;
                    while (pos < end && !stop.WaitOne(0))
                    {
                        int count = stream.Read(bytes, 0, (int)Math.Min(bytes.Length, end - pos));
                        if (count == 0) break;
                        int start = 0;
                        for (int i = 0; i < count; i++)
                        {
                            if (bytes[i] != 10) continue;
                            if (!oversized && row.Length + i - start <= 4 * 1024 * 1024)
                            {
                                row.Write(bytes, start, i - start);
                                string line = Encoding.UTF8.GetString(row.GetBuffer(), 0, (int)row.Length);
                                var alert = Parse(line, tail.Id, tail.Title, since, ref tail.Turn);
                                if (alert != null) output.Enqueue(alert);
                            }
                            row.SetLength(0); oversized = false;
                            tail.Offset = pos + i + 1; start = i + 1;
                        }
                        if (row.Length + count - start > 4 * 1024 * 1024) oversized = true;
                        if (!oversized) row.Write(bytes, start, count - start);
                        pos += count;
                    }
                    if (pos == end) { tail.Observed = end; tail.Modified = file.LastWriteTimeUtc; }
                }
            }
        }

        internal static Alert Parse(string line, string id, string title, DateTime since, ref string turn)
        {
            // Skip large tool outputs and ordinary model messages before decoding JSON.
            if (line.IndexOf("task_complete", StringComparison.Ordinal) < 0 &&
                line.IndexOf("task_started", StringComparison.Ordinal) < 0 &&
                line.IndexOf("turn_context", StringComparison.Ordinal) < 0 &&
                line.IndexOf("request_user_input", StringComparison.Ordinal) < 0 &&
                line.IndexOf("approval_request", StringComparison.Ordinal) < 0 &&
                line.IndexOf("\"type\":\"error\"", StringComparison.Ordinal) < 0) return null;
            try
            {
                var j = JObject.Parse(line);
                var p = j["payload"] as JObject;
                if (p == null) return null;
                string type = (string)p["type"], record = (string)j["type"];
                if (record == "turn_context" || (record == "event_msg" && type == "task_started"))
                { turn = (string)p["turn_id"] ?? turn; return null; }
                if (j.Value<DateTime?>("timestamp")?.ToUniversalTime() < since || j["timestamp"] == null) return null;
                var state = CodexDesk.State.Offline;
                string detail = "", request = (string)p["call_id"];
                if (record == "event_msg" && type == "task_complete")
                {
                    var error = p["error"];
                    bool failed = error != null && error.Type != JTokenType.Null;
                    state = failed ? CodexDesk.State.Failed : CodexDesk.State.Ready;
                    detail = failed ? (error is JObject ? (string)error["message"] : error.ToString()) : (string)p["last_agent_message"];
                }
                else if (record == "event_msg" && type == "error")
                {
                    if (p.Value<bool?>("will_retry") == true) return null;
                    state = CodexDesk.State.Failed; detail = (string)p["message"];
                }
                else if (record == "response_item" && type == "function_call")
                {
                    string name = ((string)p["name"] ?? "").Split('.').Last();
                    if (name != "request_user_input" && name != "request_user_input_async") return null;
                    var args = p["arguments"] as JObject ?? JObject.Parse((string)p["arguments"] ?? "{}");
                    detail = Questions(args); state = CodexDesk.State.NeedsInput;
                }
                else if (record == "event_msg" && (type == "request_user_input" || type == "exec_approval_request" || type == "apply_patch_approval_request"))
                {
                    state = CodexDesk.State.NeedsInput;
                    detail = Questions(p);
                    if (string.IsNullOrEmpty(detail)) detail = (string)p["reason"] ?? (string)p["message"];
                }
                else return null;
                var key = (string)p["turn_id"] ?? turn;
                if (state == CodexDesk.State.NeedsInput) key = request ?? (key + "/" + detail);
                if (string.IsNullOrEmpty(key)) key = j["timestamp"].ToString(Formatting.None);
                return new Alert { Thread = id, Title = title, Turn = (string)p["turn_id"] ?? turn, State = state, Key = id + "/" + state + "/" + key,
                    Detail = string.IsNullOrEmpty(detail) ? "" : detail.Substring(0, Math.Min(detail.Length, 4000)) };
            }
            catch (Exception e) when (e is JsonException || e is ArgumentException || e is FormatException || e is InvalidCastException) { return null; }
        }

        static string Questions(JObject source)
        {
            return string.Join("\n\n", (source["questions"] as JArray ?? new JArray()).OfType<JObject>()
                .Select(q => (string)q["question"] ?? (string)q["title"] ?? "").Where(t => t.Length > 0));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true; stop.Set();
            if (worker == null || worker.Join(2000)) stop.Dispose();
        }
    }
}

