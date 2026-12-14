using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        readonly List<CodexMention> mentionResults=new List<CodexMention>();
        string mentionDraftKey,mentionQuery,dismissedQuery;
        int mentionStart=-1,mentionEnd,mentionIndex,mentionRows=3,mentionRevision=-1,mentionCaret=-1;
        float mentionCommitUntil;
        Rect mentionListRect;
        internal bool MentionMenuOpen => mentionStart>=0 && codexOpen && IsOpen && codex.DraftKey==mentionDraftKey;

        internal static bool FindMention(string text,int caret,out int start,out int end,out string query)
        {
            start=end=caret; query=null;
            if (caret<1 || caret>text.Length) return false;
            while (start>0 && SearchChar(text[start-1])) start--;
            if (start==0 || text[start-1]!='@') return false;
            start--;
            if (start>0 && (DraftMention.Word(text[start-1]) || "/\\.@".IndexOf(text[start-1])>=0)) return false;
            int line=start>0 ? text.LastIndexOf('\n',start-1)+1 : 0;
            if (text.IndexOf("@file \"",line,start-line,StringComparison.Ordinal)>=0) return false;
            while(end<text.Length && SearchChar(text[end])) end++;
            query=text.Substring(start+1,caret-start-1);
            return !string.Equals(text.Substring(start+1,end-start-1),"file",StringComparison.OrdinalIgnoreCase);
        }
        static bool SearchChar(char c) => char.IsLetterOrDigit(c) || c=='-' || c=='_' || c==':';

        void ResetMentions()
        {
            mentionStart=-1; mentionQuery=null; dismissedQuery=null; mentionCaret=-1;
        }
        internal void DismissMentionMenu()
        {
            dismissedQuery=mentionQuery; dismissedAt=mentionStart; mentionStart=-1;
        }

        void UpdateMentionQuery()
        {
            if (!GUI.enabled || GUI.GetNameOfFocusedControl()!="CodexDraft")
            {
                if(GUIUtility.hotControl==0) ResetMentions();
                return;
            }
            var editor=(TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl);
            if (editor.cursorIndex!=editor.selectIndex ||
                !FindMention(codex.Draft,editor.cursorIndex,out var start,out var end,out var query))
            { ResetMentions(); return; }
            bool changed=mentionDraftKey!=codex.DraftKey || start!=mentionStart || query!=mentionQuery;
            if (dismissedQuery==query && mentionDraftKey==codex.DraftKey && start==dismissedAt) return;
            dismissedQuery=null;
            mentionDraftKey=codex.DraftKey; mentionStart=start; mentionEnd=end; mentionQuery=query;
            if (changed) mentionRevision=-1;
            RefreshMentionResults();
        }
        void RefreshMentionResults()
        {
            string query=mentionQuery;
            var catalog=codex.Mentions;
            catalog.Load(codex.Directory);
            if (mentionRevision==catalog.Revision) return;
            mentionRevision=catalog.Revision;
            mentionIndex=0;
            mentionResults.Clear();
            mentionResults.AddRange(catalog.Items.Where(item=>ContainsQuery(item.Label,query) || ContainsQuery(item.Name,query))
                .OrderByDescending(item=>item.Label.StartsWith(query,StringComparison.OrdinalIgnoreCase) ||
                    item.Name.StartsWith(query,StringComparison.OrdinalIgnoreCase))
                .ThenBy(item=>query.Length==0 ? 0 : Math.Min(item.Label.Length,item.Name.Length))
                .ThenBy(item=>item.Label,StringComparer.OrdinalIgnoreCase).ThenBy(item=>item.Path,StringComparer.Ordinal));
        }
        int dismissedAt;
        static bool ContainsQuery(string text,string query) => text.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;

        void ChooseMention()
        {
            if (!MentionMenuOpen || mentionIndex<0 || mentionIndex>=mentionResults.Count) return;
            int caret=codex.InsertMention(mentionStart,mentionEnd,mentionResults[mentionIndex]);
            if(caret<0) { pickerError=T("草稿长度不足。","下書きの上限です。","Draft is too long."); return; }
            ResetMentions(); mentionCaret=caret; focusNewDraft=true;
        }
        void RestoreMentionCaret()
        {
            if (mentionCaret<0 || GUI.GetNameOfFocusedControl()!="CodexDraft") return;
            var editor=(TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl);
            editor.text=codex.Draft;
            editor.cursorIndex=editor.selectIndex=Math.Min(mentionCaret,codex.Draft.Length);
            mentionCaret=-1;
        }
        bool HandleMentionKey()
        {
            var e=Event.current;
            if(e.type!=EventType.KeyDown || GUI.GetNameOfFocusedControl()!="CodexDraft" ||
                e.alt || e.command || e.control || e.shift || !string.IsNullOrEmpty(Input.compositionString) ||
                Time.realtimeSinceStartup<imeCommitUntil) return false;
            bool commit=e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter || e.keyCode==KeyCode.Tab ||
                e.character=='\r' || e.character=='\n' || e.character=='\t';
            // Windows can deliver both a virtual key and its translated text to IMGUI.
            if(commit && (MentionMenuOpen || Time.realtimeSinceStartup<mentionCommitUntil))
            {
                if(MentionMenuOpen) {ChooseMention(); mentionCommitUntil=Time.realtimeSinceStartup+.25f;}
                e.Use(); return true;
            }
            if(!MentionMenuOpen) return false;
            switch(e.keyCode)
            {
                case KeyCode.Escape: DismissMentionMenu(); break;
                case KeyCode.UpArrow: MoveMention(-1); break;
                case KeyCode.DownArrow: MoveMention(1); break;
                default: return false;
            }
            e.Use(); return true;
        }
        void MoveMention(int by) => mentionIndex=Mathf.Clamp(mentionIndex+by,0,Math.Max(0,mentionResults.Count-1));

        void DrawMentionList(Rect area)
        {
            int rows=Mathf.Clamp(Mathf.FloorToInt((area.height-28)/25),1,ExpandedWorkspace ? 6 : 4);
            mentionRows=rows;
            int page=mentionIndex/rows, pages=Math.Max(1,(mentionResults.Count+rows-1)/rows);
            var box=new Rect(area.x,area.yMax-Math.Min(area.height,28+25*Math.Max(1,Math.Min(rows,mentionResults.Count))),
                area.width,Math.Min(area.height,28+25*Math.Max(1,Math.Min(rows,mentionResults.Count))));
            mentionListRect=box;
            GUI.Box(box,GUIContent.none,panel);
            string title=codex.Mentions.Partial ? T("部分列表暂不可用","一部を取得できません","Partial list") :
                T("插件与技能","プラグインとスキル","Plugins and skills");
            GUI.Label(new Rect(box.x+7,box.y+2,box.width-112,22),title,small);
            if(pages>1)
            {
                if(GUI.Button(new Rect(box.xMax-98,box.y+1,26,22),"‹",button)) MoveMention(-rows);
                GUI.Label(new Rect(box.xMax-70,box.y+2,38,22),(page+1)+"/"+pages,small);
                if(GUI.Button(new Rect(box.xMax-32,box.y+1,26,22),"›",button)) MoveMention(rows);
            }
            if(mentionResults.Count==0)
            {
                string empty=codex.Mentions.Loading ? T("正在读取…","取得中…","Loading…") :
                    T("没有匹配项","一致する項目はありません","No matches");
                GUI.Label(new Rect(box.x+8,box.y+25,box.width-16,23),empty,small);
            }
            for(int row=0;row<rows && page*rows+row<mentionResults.Count;row++)
            {
                int i=page*rows+row;
                var item=mentionResults[i];
                string type=item.Plugin ? T("插件","プラグイン","Plugin") : T("技能","スキル","Skill");
                var rowRect=new Rect(box.x+4,box.y+25+row*25,box.width-8,23);
                string caption=item.Label;
                if(mentionResults.Any(other=>other!=item && other.Plugin==item.Plugin && other.Label==item.Label))
                    caption+=" · "+(item.Plugin ? item.Path.Substring(9) : item.Name);
                if(GUI.Button(rowRect,GUIContent.none,i==mentionIndex ? selected : button)) {mentionIndex=i; ChooseMention(); break;}
                GUI.Label(new Rect(rowRect.x+6,rowRect.y,rowRect.width-75,23),caption,codexCaption);
                GUI.Label(new Rect(rowRect.xMax-68,rowRect.y,65,23),type,small);
            }
        }
    }
}
