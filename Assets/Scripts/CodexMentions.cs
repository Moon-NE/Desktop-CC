using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal sealed class CodexMention
    {
        public string Name, Label, Path;
        internal bool Plugin => Path != null && Path.StartsWith("plugin://",StringComparison.Ordinal);
        internal string Token => "@" + Label;
        internal bool Valid => !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Label) &&
            (Plugin || (!string.IsNullOrEmpty(Path) && System.IO.Path.IsPathRooted(Path)));
    }

    internal sealed class DraftMention
    {
        public int Start;
        public CodexMention Target;
        internal int End => Start + Target.Token.Length;
        internal bool Matches(string text) => Target != null && Target.Valid && Start >= 0 &&
            Start <= text.Length - Target.Token.Length &&
            string.CompareOrdinal(text,Start,Target.Token,0,Target.Token.Length)==0;

        internal static List<DraftMention> AfterEdit(CodexDraftStore.Entry old,string text)
        {
            if (old?.Mentions == null) return null;
            string before=old.Text;
            int prefix=0, suffix=0, limit=Math.Min(before.Length,text.Length);
            while (prefix<limit && before[prefix]==text[prefix]) prefix++;
            while (suffix<limit-prefix && before[before.Length-1-suffix]==text[text.Length-1-suffix]) suffix++;
            var kept=new List<DraftMention>();
            foreach (var span in old.Mentions)
            {
                if (span==null || !span.Matches(before)) continue;
                int start=span.Start;
                if (span.End>prefix)
                {
                    if (start<before.Length-suffix) continue;
                    start+=text.Length-before.Length;
                }
                var next=new DraftMention {Start=start,Target=span.Target};
                if (next.Matches(text) && (next.End==text.Length || !Word(text[next.End])) &&
                    (start==0 || !Word(text[start-1]))) kept.Add(next);
            }
            return kept.Count>0 ? kept : null;
        }

        internal static bool Word(char c) => c<128 && (char.IsLetterOrDigit(c) || c=='_' || c=='-');

        internal static string Encode(CodexDraftStore.Entry entry,JArray items,bool clipboard)
        {
            if (entry.Mentions==null) return entry.Text;
            var result=new StringBuilder(entry.Text);
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var valid=entry.Mentions.Where(m=>m!=null && m.Matches(entry.Text)).OrderBy(m=>m.Start).ToArray();
            foreach (var span in valid)
            {
                var target=span.Target;
                if (items!=null && seen.Add(target.Path))
                    items.Add(new JObject {["type"]=target.Plugin ? "mention" : "skill",
                        ["name"]=target.Plugin ? target.Label : target.Name,["path"]=target.Path});
            }
            foreach (var span in valid.Reverse())
            {
                var target=span.Target;
                string token=target.Plugin ? target.Token : "$"+target.Name;
                if (clipboard || target.Plugin)
                    token="["+token.Replace("]","\\]")+"]("+target.Path.Replace('\\','/').Replace(" ","%20").Replace(")","%29")+")";
                result.Remove(span.Start,span.Target.Token.Length).Insert(span.Start,token);
            }
            return result.ToString();
        }
    }

    internal sealed class CodexMentionCatalog : IDisposable
    {
        internal readonly List<CodexMention> Items=new List<CodexMention>();
        internal int Revision { get; private set; }
        internal bool Loading => reader!=null;
        internal bool Partial { get; private set; }
        string directory;
        DateTime expires;
        CodexConnection reader;
        int pending;

        internal void Load(string cwd)
        {
            if (string.Equals(directory,cwd,StringComparison.OrdinalIgnoreCase) && (Loading || DateTime.UtcNow<expires)) return;
            Release();
            Items.Clear(); Revision++; Partial=false; directory=cwd; pending=2;
            if (string.IsNullOrWhiteSpace(cwd) || !Directory.Exists(cwd)) { Partial=true; Finish(); return; }
            CodexConnection probe=null;
            probe=new CodexConnection((_,error)=>{
                if (reader!=probe) return;
                if (error!=null) { Partial=true; Finish(); return; }
                probe.ReadMentionCatalog(cwd,(data,issue)=>Receive(probe,true,data,issue),
                    (data,issue)=>Receive(probe,false,data,issue));
            },taskExecution:true,workingDirectory:cwd);
            reader=probe;
            probe.Disconnected+=why=>{if (reader==probe) { Partial=true; Finish(); }};
        }

        void Receive(CodexConnection probe,bool plugin,JToken data,string issue)
        {
            if (reader!=probe) return;
            if (issue!=null) Partial=true;
            else
            {
                var groups=data?[plugin ? "marketplaces" : "data"] as JArray;
                if (groups==null || (data?["marketplaceLoadErrors"] as JArray)?.Count>0) Partial=true;
                foreach (var group in groups ?? new JArray())
                {
                    if ((group["errors"] as JArray)?.Count>0) Partial=true;
                    foreach (var row in group[plugin ? "plugins" : "skills"] as JArray ?? new JArray())
                    {
                        if ((bool?)row["enabled"]!=true || (plugin && (bool?)row["installed"]!=true)) continue;
                        string name=(string)row["name"], label=(string)row["interface"]?["displayName"];
                        string path=plugin ? (string)row["id"] : (string)row["path"];
                        if (string.IsNullOrEmpty(path)) continue;
                        var item=new CodexMention {Name=name, Label=string.IsNullOrWhiteSpace(label) ? name : label,
                            Path=plugin ? "plugin://"+path : path};
                        if (item.Valid && Items.All(x=>x.Path!=item.Path)) Items.Add(item);
                    }
                }
                Revision++;
            }
            if (--pending==0) Finish();
        }
        void Finish() {expires=DateTime.UtcNow.AddSeconds(Partial ? 15 : 120); Revision++; Release();}
        void Release() {var previous=reader; reader=null; if(previous!=null) Task.Run(()=>previous.Dispose());}
        internal void Pump() => reader?.Pump();
        public void Dispose() {var previous=reader; reader=null; previous?.Dispose();}
    }
}
