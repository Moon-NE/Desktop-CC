using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal sealed class CodexConnection : IDisposable
    {
        readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        readonly BlockingCollection<string> outgoing = new BlockingCollection<string>();
        readonly CancellationTokenSource halt = new CancellationTokenSource();
        readonly Dictionary<int, Pending> waiting = new Dictionary<int, Pending>();
        readonly Task worker;
        readonly bool taskExecution;
        readonly string workingDirectory;
        readonly string executable;
        int nextId;
        int disposed;
        bool disconnected;

        sealed class Pending
        {
            internal DateTime Until;
            internal Action<JToken, string> Reply;
        }

        internal event Action<JObject> Message;
        internal event Action<string> Disconnected;
        internal bool Ready { get; private set; }

        internal CodexConnection(Action<JToken, string> initialized, bool taskExecution = false, string workingDirectory = null, string executable = null)
        {
            this.taskExecution = taskExecution;
            this.executable = executable;
            this.workingDirectory = workingDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            worker = Task.Run(Run);
            var capabilities = new JObject { ["experimentalApi"] = true };
            if (taskExecution) capabilities["requiredHumanApproval"] = true;
            Request("initialize", new JObject
            {
                ["clientInfo"] = new JObject { ["name"] = "mint_desktop", ["title"] = "Mint Desktop", ["version"] = "0.2.0" },
                ["capabilities"] = capabilities
            }, (result, error) =>
            {
                if (error == null)
                {
                    Ready = true;
                    Send(new JObject { ["method"] = "initialized" });
                }
                initialized(result, error);
            });
        }

        internal void Request(string method, JObject parameters, Action<JToken, string> reply)
        {
            var id = ++nextId;
            waiting[id] = new Pending { Until = DateTime.UtcNow.AddSeconds(25), Reply = reply };
            Send(new JObject { ["id"] = id, ["method"] = method, ["params"] = parameters });
        }

        // The installed-only snapshot does not activate remote capabilities in a fresh app-server.
        // Load the catalog before discovering skills in that same process and working directory.
        internal void ReadMentionCatalog(string cwd,Action<JToken,string> plugins,Action<JToken,string> skills)
        {
            var roots=new JArray(cwd);
            Request("plugin/list",new JObject {["cwds"]=roots},(data,error)=>{
                plugins(data,error);
                Request("skills/list",new JObject {["cwds"]=roots,["forceReload"]=true},skills);
            });
        }

        internal void RequestWithMentions(string method,JObject parameters,JArray input,Action<JToken,string> reply,
            string cwd=null)
        {
            var refs=input.Where(item=>(string)item["type"]=="mention" || (string)item["type"]=="skill").ToArray();
            if (refs.Length==0) { Request(method,parameters,reply); return; }
            var available=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ReadMentionCatalog(cwd ?? workingDirectory,(result,error)=>{
                foreach(var group in result?["marketplaces"] as JArray ?? new JArray())
                    foreach(var plugin in group["plugins"] as JArray ?? new JArray())
                        if((bool?)plugin["installed"]==true && (bool?)plugin["enabled"]==true)
                            available.Add("plugin://"+(string)plugin["id"]);
            },(result,error)=>{
                foreach(var group in result?["data"] as JArray ?? new JArray())
                    foreach(var skill in group["skills"] as JArray ?? new JArray())
                        if((bool?)skill["enabled"]==true) available.Add((string)skill["path"]);
                if(refs.Any(item=>!available.Contains((string)item["path"]))) { reply(null,"@mentions"); return; }
                Request(method,parameters,reply);
            });
        }

        internal void Answer(JToken id, JObject result)
        {
            Send(new JObject { ["id"] = id.DeepClone(), ["result"] = result });
        }

        internal void Unsupported(JToken id)
        {
            Send(new JObject
            {
                ["id"] = id.DeepClone(),
                ["error"] = new JObject { ["code"] = -32601, ["message"] = "This Mint client does not support this request." }
            });
        }

        void Send(JObject message)
        {
            if (Volatile.Read(ref disposed) != 0) return;
            try { outgoing.Add(message.ToString(Formatting.None)); }
            catch (InvalidOperationException) when (Volatile.Read(ref disposed) != 0) { /* Shutdown won the race. */ }
        }

        internal void Pump()
        {
            for (int count = 0; count < 256 && incoming.TryDequeue(out var line); count++)
            {
                if (line.StartsWith("!", StringComparison.Ordinal))
                {
                    disconnected = true;
                    Ready = false;
                    Disconnected?.Invoke(line.Substring(1));
                    break;
                }
                JObject data;
                try { data = JObject.Parse(line); }
                catch (JsonException) { continue; }
                if (data["method"] != null) Message?.Invoke(data);
                else if (data["id"]?.Type == JTokenType.Integer && waiting.TryGetValue(data.Value<int>("id"), out var pending))
                {
                    waiting.Remove(data.Value<int>("id"));
                    pending.Reply(data["result"], (string)(data["error"] as JObject)?["message"]);
                }
            }
            if (waiting.Count == 0) return;
            var now = DateTime.UtcNow;
            List<int> expired = null;
            foreach (var pair in waiting)
                if (disconnected || pair.Value.Until <= now) (expired ??= new List<int>()).Add(pair.Key);
            // Callbacks may issue more requests, so finish enumeration first.
            if (expired == null) return;
            foreach (var id in expired)
            {
                var pending = waiting[id];
                waiting.Remove(id);
                pending.Reply(null, disconnected ? "Codex disconnected." : "Codex did not answer in time.");
            }
        }

        void Run()
        {
            try
            {
                var path = executable ?? (taskExecution ? FindStandalone() ?? FindCodex() : FindCodex());
                if (path == null) { incoming.Enqueue("!missing"); return; }
                using (var process = new Process
                {
                    StartInfo = new ProcessStartInfo(path, "app-server --stdio --enable default_mode_request_user_input")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        WorkingDirectory = workingDirectory
                    },
                    EnableRaisingEvents = true
                })
                {
                    process.OutputDataReceived += (_, e) => { if (e.Data != null) incoming.Enqueue(e.Data); };
                    process.ErrorDataReceived += (_, e) => { };
                    process.Exited += (_, e) => { if (!halt.IsCancellationRequested) incoming.Enqueue("!closed"); halt.Cancel(); };
                    process.StartInfo.EnvironmentVariables.Remove("CODEX_THREAD_ID");
                    process.StartInfo.EnvironmentVariables.Remove("CODEX_SESSION_ID");
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    try
                    {
                        using (var writer = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true })
                            foreach (var line in outgoing.GetConsumingEnumerable(halt.Token)) writer.WriteLine(line);
                    }
                    catch (OperationCanceledException) { }
                    finally
                    {
                        if (!process.WaitForExit(1500)) process.Kill();
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidOperationException || e is System.ComponentModel.Win32Exception)
            {
                if (!halt.IsCancellationRequested) incoming.Enqueue("!launch");
            }
        }

        internal static string FindCodex()
        {
            var bundled = DesktopCodex();
            if (bundled != null) return bundled;
            return FindStandalone();
        }

        static string FindStandalone()
        {
            // The desktop bundle can require the app's runtime provisioning service for shell tools.
            // The official standalone distribution includes its own workspace sandbox runtime.
            var managed = CodexCliUpdate.ManagedExecutable();
            if (managed != null) return managed;
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            bool arm = RuntimeInformation.OSArchitecture == Architecture.Arm64;
            string triple = (arm ? "aarch64" : "x86_64") + "-pc-windows-msvc";
            string npm = Path.Combine(appData,"npm","node_modules","@openai","codex");
            foreach (string vendor in new[] { Path.Combine(npm,"vendor"), Path.Combine(npm,"node_modules","@openai",
                "codex-win32-" + (arm ? "arm64" : "x64"),"vendor") })
            {
                var executable = Path.Combine(vendor,triple,"codex","codex.exe");
                if (File.Exists(executable)) return executable;
            }
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                string path = directory.Trim().Trim('"');
                if (path.Length == 0 || !Path.IsPathRooted(path)) continue;
                if (path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0) continue;
                path = Path.Combine(path, "codex.exe");
                if (File.Exists(path)) return path;
            }
            return null;
        }

        static string DesktopCodex()
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var powershell = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
            try
            {
                using (var query = Process.Start(new ProcessStartInfo(powershell,
                    "-NoProfile -NonInteractive -Command \"(Get-AppxPackage -Name OpenAI.Codex | Select-Object -First 1).InstallLocation\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                }))
                {
                    if (query == null) return null;
                    query.BeginErrorReadLine();
                    var location = query.StandardOutput.ReadToEndAsync();
                    if (!query.WaitForExit(6500)) { query.Kill(); return null; }
                    string directory = location.GetAwaiter().GetResult().Trim();
                    if (string.IsNullOrEmpty(directory)) return null;
                    string path = Path.Combine(directory, "app", "resources", "codex.exe");
                    return File.Exists(path) ? path : null;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            outgoing.CompleteAdding();
            halt.Cancel();
            try { worker.Wait(3500); }
            catch (AggregateException e) { Program.Log("Codex worker stopped: " + e.GetBaseException().GetType().Name); }
        }
    }
}
