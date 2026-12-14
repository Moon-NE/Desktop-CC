using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    // Only a confirmed update writes to the official standalone installation.
    internal sealed class CodexCliUpdate
    {
        internal enum Phase { Idle, Checking, Current, Available, Queued, Installing, Updated, CheckFailed, InstallFailed, Missing }

        internal Phase Status { get; private set; }
        internal string Installed { get; private set; }
        internal string Latest { get; private set; }
        internal bool BlocksTasks => Status == Phase.Queued || Status == Phase.Installing;
        internal event Action<Phase> Changed;
        readonly Func<Task<string[]>> check;
        readonly Func<string,Task<string>> install;
        Task<string[]> checking;
        Task<string> installing;

        internal CodexCliUpdate() : this(CheckOnline, InstallOfficial) {}
        internal CodexCliUpdate(Func<Task<string[]>> check, Func<string,Task<string>> install)
        {
            this.check = check;
            this.install = install;
        }

        void Set(Phase phase) { Status = phase; Changed?.Invoke(phase); }

        internal void Check()
        {
            if (BlocksTasks || Status == Phase.Checking) return;
            Set(Phase.Checking);
            checking = check();
        }

        internal void Confirm()
        {
            if (Status == Phase.Available) Set(Phase.Queued);
        }

        internal void Pump(bool busy)
        {
            if (checking != null && checking.IsCompleted)
            {
                var task = checking;
                checking = null;
                try
                {
                    var versions = task.GetAwaiter().GetResult();
                    if (versions == null) { Set(Phase.Missing); return; }
                    Installed = versions[0];
                    Latest = versions[1];
                    Set(IsNewer(Latest,Installed) ? Phase.Available : Phase.Current);
                }
                catch (Exception e) { Report(Phase.CheckFailed,e); }
            }
            if (Status == Phase.Queued && !busy)
            {
                Set(Phase.Installing);
                installing = install(Latest);
            }
            if (installing != null && installing.IsCompleted)
            {
                var task = installing;
                installing = null;
                try { Installed = task.GetAwaiter().GetResult(); Set(Phase.Updated); }
                catch (Exception e) { Report(Phase.InstallFailed,e); }
            }
        }

        void Report(Phase phase, Exception e)
        {
            UnityEngine.Debug.LogWarning("Codex CLI " + phase + " (" + e.GetType().Name + ")");
            Set(phase);
        }

        static readonly Regex VersionText = new Regex(@"^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?$");
        static readonly Regex ReleaseFolder = new Regex(@"^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?-(?:x86_64|aarch64)-pc-windows-msvc$");
        static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        static string Root => Path.Combine(CodexDesk.CodexHome,"packages","standalone");
        static string Current => Path.Combine(Root,"current","bin","codex.exe");
        static string RecoveryFile => Path.Combine(Root,"desktop-cc-recovery.txt");

        // The installer switches "current". Pin the previous versioned release before it starts,
        // so an interrupted or unsuccessful update leaves this pet a working executable on restart.
        internal static string ManagedExecutable()
        {
            try
            {
                if (File.Exists(RecoveryFile))
                {
                    string release = File.ReadAllText(RecoveryFile).Trim();
                    if (ReleaseFolder.IsMatch(release))
                    {
                        var prior = Path.Combine(Root,"releases",release,"bin","codex.exe");
                        if (File.Exists(prior)) return prior;
                    }
                }
            }
            catch (IOException) {}
            catch (UnauthorizedAccessException) {}
            return File.Exists(Current) ? Current : null;
        }

        internal static bool IsNewer(string latest, string installed)
        {
            var target = Version.Parse(latest);
            var active = Version.Parse(installed.Split('-')[0]);
            return target > active || target == active && installed.Contains("-");
        }

        static string ParseLatest(string json)
        {
            var data = JObject.Parse(json);
            var tag = (string)data["tag_name"];
            if (data.Value<bool?>("draft") == true || data.Value<bool?>("prerelease") == true ||
                tag == null || !tag.StartsWith("rust-v",StringComparison.Ordinal))
                throw new InvalidDataException("Invalid Codex release");
            var version = tag.Substring(6);
            if (!VersionText.IsMatch(version) || version.Contains("-")) throw new InvalidDataException("Expected stable release");
            return version;
        }

        static async Task<string> LatestVersion()
        {
            try
            {
                return ParseLatest(await Client.GetStringAsync("https://releases.openai.com/codex/channels/latest").ConfigureAwait(false));
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is Newtonsoft.Json.JsonException)
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/openai/codex/releases/latest"))
                {
                    request.Headers.UserAgent.ParseAdd("DesktopCC/4");
                    using (var response = await Client.SendAsync(request).ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();
                        return ParseLatest(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    }
                }
            }
        }

        static Task<string[]> CheckOnline() => Task.Run(async () =>
        {
            var path = ManagedExecutable();
            if (path == null) return null;
            var installed = ReadVersion(path);
            return new[] {installed, await LatestVersion().ConfigureAwait(false)};
        });

        static ProcessStartInfo StartInfo(string path, string args) => new ProcessStartInfo(path,args)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(path)
        };

        static string ReadVersion(string path)
        {
            using (var process = Process.Start(StartInfo(path,"--version")))
            {
                process.StandardInput.Close();
                var output = process.StandardOutput.ReadToEndAsync();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(10000)) { process.Kill(); throw new TimeoutException(); }
                var line = output.GetAwaiter().GetResult().Trim();
                const string prefix = "codex-cli ";
                if (process.ExitCode != 0 || !line.StartsWith(prefix,StringComparison.Ordinal)) throw new InvalidDataException();
                var version = line.Substring(prefix.Length);
                if (!VersionText.IsMatch(version)) throw new InvalidDataException();
                return version;
            }
        }

        static Task<string> InstallOfficial(string target) => Task.Run(() =>
        {
            var path = ManagedExecutable() ?? throw new FileNotFoundException("Codex CLI");
            var installed = ReadVersion(path);
            if (!IsNewer(target,installed)) return installed;
            var package = Directory.GetParent(Path.GetDirectoryName(path));
            var manifest = JObject.Parse(File.ReadAllText(Path.Combine(package.FullName,"codex-package.json")));
            var release = installed + "-" + (string)manifest["target"];
            if (!ReleaseFolder.IsMatch(release) || (string)manifest["version"] != installed) throw new InvalidDataException();
            var previous = Path.Combine(Root,"releases",release,"bin","codex.exe");
            if (!File.Exists(previous) || ReadVersion(previous) != installed) throw new InvalidDataException();

            // A previously interrupted updater may already have activated the desired version.
            if (!File.Exists(RecoveryFile))
            {
                string temp = RecoveryFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try { File.WriteAllText(temp,release); File.Move(temp,RecoveryFile); }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }

            string active = File.Exists(Current) ? TryVersion(Current) : null;
            if (active == null || IsNewer(target,active))
            {
                var info = StartInfo(previous,"update");
                info.EnvironmentVariables["CODEX_RELEASE"] = "latest";
                info.EnvironmentVariables["CODEX_NON_INTERACTIVE"] = "1";
                using (var process = Process.Start(info))
                {
                    process.StandardInput.Close();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                    {
                        if (TryVersion(Current) == installed) File.Delete(RecoveryFile);
                        throw new IOException("Codex update failed");
                    }
                }
                active = ReadVersion(Current);
            }
            if (IsNewer(target,active)) throw new InvalidDataException("Selected version was not activated");
            VerifyModels(Current);
            File.Delete(RecoveryFile);
            return active;
        });

        static void VerifyModels(string path)
        {
            bool finished = false, usable = false;
            CodexConnection candidate = null;
            using (candidate = new CodexConnection((_,error) =>
            {
                if (error != null) { finished = true; return; }
                candidate.Request("model/list",new JObject { ["limit"]=100 },(result,failure) =>
                {
                    usable = failure == null && SharedCharacterChats.ParseModels(result).Any();
                    finished = true;
                });
            },taskExecution:true,executable:path))
            {
                candidate.Disconnected += _ => finished = true;
                var elapsed = Stopwatch.StartNew();
                while (!finished && elapsed.Elapsed < TimeSpan.FromSeconds(40))
                {
                    candidate.Pump();
                    if (!finished) System.Threading.Thread.Sleep(25);
                }
            }
            if (!usable) throw new IOException("Updated CLI did not return a usable model catalog");
        }

        static string TryVersion(string path)
        {
            try { return ReadVersion(path); }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is System.ComponentModel.Win32Exception || e is TimeoutException) { return null; }
        }
    }
}
