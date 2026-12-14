using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal sealed partial class CodexDesk
    {
        readonly List<string> workOrder = new List<string>();
        readonly Dictionary<string, string> workItems = new Dictionary<string, string>();

        internal static JArray WorkspaceInput(string text,CodexDraftStore.Entry draft=null)
        {
            var input = new JArray(new JObject { ["type"] = "text", ["text"] = text });
            if (draft?.Mentions!=null && draft.Text.Trim()==text)
                input[0]["text"]=DraftMention.Encode(draft,input,false).Trim();
            var included = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in text.Split('\n'))
            {
                string marker = line.Trim();
                if (!marker.StartsWith("@file \"", StringComparison.Ordinal) || !marker.EndsWith("\"", StringComparison.Ordinal) || marker.Length < 10) continue;
                string path = marker.Substring(7, marker.Length - 8);
                if (!File.Exists(path) || !Path.IsPathRooted(path) || !included.Add(path)) continue;
                switch (Path.GetExtension(path).ToLowerInvariant())
                {
                    case ".jpg": case ".jpeg": case ".png": case ".webp": case ".gif":
                        input.Add(new JObject { ["type"] = "localImage", ["path"] = path });
                        break;
                }
            }
            return input;
        }

        internal readonly CodexMentionCatalog Mentions=new CodexMentionCatalog();
        internal string CopyDraft()
        {
            var entry=drafts.Get(draftKey);
            return entry==null ? "" : DraftMention.Encode(entry,null,true);
        }

        internal int InsertMention(int start,int end,CodexMention item)
        {
            var entry=drafts.Get(draftKey);
            if(entry==null || start<0 || end<=start || end>entry.Text.Length || entry.Text[start]!='@') return -1;
            bool hasSpace=end<entry.Text.Length && char.IsWhiteSpace(entry.Text[end]);
            string insert=hasSpace ? item.Token : item.Token+" ";
            string text=entry.Text.Substring(0,start)+insert+entry.Text.Substring(end);
            if(text.Length>64000) return -1;
            var spans=DraftMention.AfterEdit(entry,text) ?? new List<DraftMention>();
            spans.RemoveAll(m=>m.Start<start+insert.Length && m.End>start);
            spans.Add(new DraftMention {Start=start,Target=item});
            drafts.Set(draftKey,text,Directory,spans);
            return start+insert.Length+(hasSpace ? 1 : 0);
        }

        void BeginMessage(string id)
        {
            if (currentMessageId == id) return;
            if (reply.Length > 0) reply.Append("\n\n");
            currentMessageId = id;
            currentMessageStart = reply.Length;
        }

        static string WorkItem(JObject item)
        {
            var status = (string)item?["status"];
            var prefix = string.IsNullOrEmpty(status) ? "" : "[" + status + "] ";
            switch ((string)item?["type"])
            {
                case "agentMessage":
                    return (string)item["phase"] == "commentary" ? (string)item["text"] : null;
                case "commandExecution":
                    string output = (string)item["aggregatedOutput"] ?? "";
                    if (output.Length > 8000) output = "…\n" + output.Substring(output.Length - 8000);
                    return (prefix + "$ " + (string)item["command"] + "\n" + output).TrimEnd();
                case "fileChange":
                    return prefix + string.Join("\n", (item["changes"] as JArray ?? new JArray()).Select(file =>
                        (string)file["path"] + "\n" + Clip((string)file["diff"], 8000)));
                case "mcpToolCall":
                    return prefix + (string)item["server"] + " / " + (string)item["tool"];
                case "dynamicToolCall":
                    return prefix + (string)item["namespace"] + " / " + (string)item["tool"];
                case "webSearch":
                    return "⌕ " + (string)item["query"];
                case "plan":
                    return (string)item["text"];
                default: return null;
            }
        }

        void RecordWork(JObject item)
        {
            var id = (string)item?["id"];
            var entry = WorkItem(item);
            if (id == null || string.IsNullOrWhiteSpace(entry)) return;
            SetWork(id, entry);
        }

        void SetWork(string id, string entry)
        {
            if (!workItems.ContainsKey(id)) workOrder.Add(id);
            workItems[id] = entry;
            WorkLog = string.Join("\n\n", workOrder.Select(key => workItems[key]));
        }
    }
}
