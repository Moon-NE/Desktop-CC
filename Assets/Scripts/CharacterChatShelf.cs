using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace MintUnityFull
{
    internal sealed class CharacterChatShelf : IDisposable
    {
        internal sealed class Preferences
        {
            public bool? Api;
            public string ApiModel = "gpt-4.1-mini", ApiEffort = "low";
            public string Selected = "original", Model = "", Effort = "low";
        }

        readonly string root, settingsPath;
        readonly string actor;
        readonly List<CharacterChat> chats = new List<CharacterChat>();
        internal IReadOnlyList<CharacterChat> Chats => chats;
        internal CharacterChat Current { get; private set; }
        internal Preferences Settings { get; private set; } = new Preferences();
        internal bool StorageFailed { get; private set; }
        bool preferencesReadable = true;

        internal CharacterChatShelf(string root, bool keqing) : this(root, keqing ? "keqing" : "mint") {}
        internal CharacterChatShelf(string root, string actor)
        {
            this.root = root; this.actor = actor;
            string prefix = actor + "-";
            settingsPath = Path.Combine(root,prefix+"chat-settings.json");
            chats.Add(new CharacterChat(root,actor));
            try
            {
                if (Directory.Exists(root))
                    foreach (string file in Directory.GetFiles(root,prefix+"topic-*.json"))
                    {
                        string name = Path.GetFileNameWithoutExtension(file).Substring((prefix+"topic-").Length);
                        if (Guid.TryParseExact(name,"N",out _)) chats.Add(new CharacterChat(root,actor,name));
                    }
                if (File.Exists(settingsPath))
                    Settings = JsonConvert.DeserializeObject<Preferences>(File.ReadAllText(settingsPath)) ?? throw new JsonSerializationException();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            { StorageFailed = true; preferencesReadable = false; }
            Current = chats.Find(c => c.LocalId == Settings.Selected);
            if (Current == null && Guid.TryParseExact(Settings.Selected,"N",out _)) { Current = new CharacterChat(root,actor,Settings.Selected); chats.Add(Current); }
            if (Current == null) Current=chats[0];
        }

        internal void Select(CharacterChat chat)
        {
            if (!chats.Contains(chat)) return;
            Current.SaveDraft();
            Current = chat;
            Settings.Selected = chat.LocalId;
            SaveSettings();
        }

        internal void NewChat()
        {
            if (Current.Empty) return;
            var blank = chats.Find(c => c.Empty && c.Failure == null);
            if (blank == null)
            {
                blank = new CharacterChat(root,actor,Guid.NewGuid().ToString("N"));
                chats.Add(blank);
            }
            Select(blank);
        }

        internal enum Removal { Done, Busy, RemoteFailed, RemoteMissing, LocalFailed, LocalCopyRemaining }

        internal async Task<Removal> RemoveChat(CharacterChat chat, bool both, Func<string,Task> deleteRemote)
        {
            if (!chats.Contains(chat) || !chat.BeginRemoval()) return Removal.Busy;
            try
            {
                bool remote = both && chat.ThreadId != null;
                if (remote)
                {
                    try { await deleteRemote(chat.ThreadId); }
                    catch (InvalidOperationException e) when (e.Message.IndexOf("no rollout found for thread id",StringComparison.OrdinalIgnoreCase) >= 0)
                    { return Removal.RemoteMissing; }
                    catch (Exception e) when (e is InvalidOperationException || e is IOException || e is OperationCanceledException)
                    { return Removal.RemoteFailed; }
                }
                if (!chat.DeleteLocal(remote)) return remote ? Removal.LocalCopyRemaining : Removal.LocalFailed;
                chats.Remove(chat);
                if (Current == chat)
                {
                    if (chats.Count == 0) chats.Add(new CharacterChat(root,actor));
                    Current = chats.OrderByDescending(c => !c.Empty).ThenByDescending(c => c.Updated).First();
                    Settings.Selected = Current.LocalId;
                    SaveSettings();
                }
                return Removal.Done;
            }
            finally { chat.EndRemoval(); }
        }

        internal void SaveSettings()
        {
            if (!preferencesReadable) return;
            try
            {
                AtomicFile.Json(settingsPath, Settings);
                StorageFailed = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) { StorageFailed = true; }
        }

        internal void Pump() { foreach (var chat in chats) chat.Pump(); }
        public void Dispose() { foreach (var chat in chats) chat.Dispose(); }
    }
}
