using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace MintUnityFull
{
    internal sealed class CodexDraftStore
    {
        internal sealed class Entry
        {
            public string Text, Directory;
            public long Updated;
            [JsonProperty(NullValueHandling=NullValueHandling.Ignore)]
            public List<DraftMention> Mentions;
        }

        readonly string path;
        Dictionary<string,Entry> entries = new Dictionary<string,Entry>();
        bool dirty, unreadable;
        DateTime nextWrite;
        long sequence;
        internal bool Failed { get; private set; }
        internal string Latest => entries.OrderByDescending(pair => pair.Value.Updated).FirstOrDefault().Key;
        internal Entry Get(string key) => entries.TryGetValue(key, out var entry) ? entry : null;

        internal static string AccountFile(string identity,string root=null)
        {
            using (var sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-","");
                return Path.Combine(root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DesktopCCv3","CodexDrafts"),hash+".json");
            }
        }

        internal CodexDraftStore(string path)
        {
            this.path = path;
            if (path == null || !File.Exists(path)) return;
            try
            {
                var saved = JsonConvert.DeserializeObject<Dictionary<string,Entry>>(File.ReadAllText(path));
                if (saved == null || saved.Values.Any(e => e == null || string.IsNullOrEmpty(e.Text)))
                    throw new JsonSerializationException("Invalid draft file");
                entries = saved;
                sequence = entries.Values.Select(e => e.Updated).DefaultIfEmpty(0).Max();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                // Keep the original as a recovery copy on the first successful replacement.
                Failed = unreadable = true;
            }
        }

        internal void Set(string key, string text, string directory,List<DraftMention> mentions=null)
        {
            var current = Get(key);
            if (string.IsNullOrEmpty(text))
            {
                if (!entries.Remove(key)) return;
            }
            else
            {
                if (mentions==null && current?.Text == text && current.Directory == directory) return;
                entries[key] = new Entry { Text = text, Directory = directory, Updated = ++sequence,
                    Mentions=mentions ?? DraftMention.AfterEdit(current,text) };
            }
            if (!dirty) nextWrite = DateTime.UtcNow.AddMilliseconds(450);
            dirty = true;
        }

        internal void Accepted(string key, string submitted)
        {
            if (Get(key)?.Text.Trim() != submitted) return;
            Set(key,null,null);
            Flush(true);
        }

        internal void Flush(bool now)
        {
            if (!dirty || path == null || (!now && DateTime.UtcNow < nextWrite)) return;
            try
            {
                string backup = unreadable ? path + ".unreadable-" + Guid.NewGuid().ToString("N") : null;
                AtomicFile.Json(path, entries, backup, durable: true);
                unreadable = dirty = Failed = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                Failed = true;
                nextWrite = DateTime.UtcNow.AddSeconds(5);
            }
        }
    }
}
