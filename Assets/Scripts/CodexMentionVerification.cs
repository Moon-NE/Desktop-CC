using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        internal IEnumerator VerifyMentions(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.6f);
            OpenCodex(false);
            double deadline=pet.Now+45;
            while(!codex.CanSend && pet.Now<deadline) yield return null;
            check(codex.CanSend,"Connected; verification sends no model turn");
            OpenCodex();
            restoreOnFirstOpen=projectPicker=codexList=activityOpen=false;
            codex.NewChat();
            codex.Directory=Path.GetDirectoryName(Application.dataPath);
            Native.SetForegroundWindow(desktop.Handle); Native.SetFocus(desktop.Handle);
            check(!FindMention("a@b.com",3,out _,out _,out _) &&
                !FindMention("@file \"C:/@unity.zip\"",16,out _,out _,out _),"Email and file references bypass the selector");
            foreach(bool expanded in new[]{false,true,false})
            {
                if(ExpandedWorkspace!=expanded) yield return ClickCli(Width-66,22);
                deadline=pet.Now+8;
                while(FileDropArea==null && pet.Now<deadline) yield return null;
                check(FileDropArea!=null,"Visible draft before testing picker (open="+IsOpen+", project="+projectPicker+")");
                yield return ClickCli(paintedDraftRect.center.x,paintedDraftRect.center.y);
                codex.Draft="请比较 @uni 和模型";
                focusNewDraft=true; mentionCaret=8;
                deadline=pet.Now+40;
                while((!MentionMenuOpen || codex.Mentions.Loading || !mentionResults.Any(x=>x.Plugin && x.Name=="unity") ||
                    !mentionResults.Any(x=>!x.Plugin && x.Name=="unity:using-unity")) && pet.Now<deadline)
                    yield return null;
                check(ExpandedWorkspace==expanded && MentionMenuOpen && mentionResults.Any(x=>x.Plugin && x.Name=="unity"),
                    "Unity from installed CLI catalog in "+(expanded?"expanded":"compact")+" composer (editor="+(FileDropArea!=null)+", open="+MentionMenuOpen+", query="+mentionQuery+", caret="+mentionCaret+", items="+codex.Mentions.Items.Count+", partial="+codex.Mentions.Partial+")");
                check(mentionResults.Any(x=>!x.Plugin && x.Name=="unity:using-unity"),
                    "Unity search also exposes its bundled individual skill ("+string.Join(", ",mentionResults.Select(x=>x.Name))+")");
                int row=mentionResults.FindIndex(x=>x.Plugin && x.Name=="unity");
                check(row<mentionRows,"Visible Unity row");
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"mention-"+(expanded?"expanded":"compact")+".png"));
                yield return ClickCli(mentionListRect.center.x,mentionListRect.y+36+row*25);
                var msg=codex.TurnOptions(codex.Draft.Trim(),false)["input"] as JArray;
                check(codex.Draft.StartsWith("请比较 @Unity ") && codex.Draft.EndsWith("和模型") &&
                    msg.Any(x=>(string)x["path"]=="plugin://unity@openai-curated-remote" && (string)x["type"]=="mention"),
                    "Click inserts exact plugin and preserves surrounding words");
            }
            codex.Draft+=" @openai-doc";
            focusNewDraft=true; mentionCaret=codex.Draft.Length;
            deadline=pet.Now+8;
            while((!MentionMenuOpen || !mentionResults.Any(x=>!x.Plugin && x.Name=="openai-docs")) && pet.Now<deadline) yield return null;
            check(MentionMenuOpen && mentionResults.Any(x=>x.Name=="openai-docs"),"Same selector finds the individual OpenAI docs skill");
            int skillRow=mentionResults.FindIndex(x=>x.Name=="openai-docs");
            yield return ClickCli(mentionListRect.center.x,mentionListRect.y+36+skillRow*25);
            var fixture=Path.Combine(folder,"mention-test.png"); File.WriteAllBytes(fixture,new byte[]{1});
            AppendFileReferences(new[]{fixture});
            var items=(JArray)codex.TurnOptions(codex.Draft.Trim(),false)["input"];
            check(items.Count==4 && items.Any(x=>(string)x["type"]=="skill" && (string)x["name"]=="openai-docs") &&
                items.Any(x=>(string)x["type"]=="localImage") && !codex.Busy && codex.Selected==null,
                "Plugin, skill and dropped image coexist without sending");
            codex.Draft="前缀 "+codex.Draft;
            check(((JArray)codex.TurnOptions(codex.Draft.Trim(),true)["input"]).Count==4,"Editing before references retains both targets");
            codex.Draft=codex.Draft.Replace("@Unity","@UnitX");
            check(!((JArray)codex.TurnOptions(codex.Draft.Trim(),false)["input"]).Any(x=>(string)x["type"]=="mention"),
                "Editing the selected plugin removes its binding");
            var storePath=Path.Combine(folder,"mention-store-"+Guid.NewGuid().ToString("N")+".json");
            var store=new CodexDraftStore(storePath);
            var target=codex.Mentions.Items.First(x=>x.Plugin && x.Name=="unity");
            store.Set("test","@Unity",folder,new System.Collections.Generic.List<DraftMention>{new DraftMention{Start=0,Target=target}});
            store.Flush(true);
            var restored=new CodexDraftStore(storePath).Get("test");
            check((string)CodexDesk.WorkspaceInput(restored.Text,restored)[1]["path"]==target.Path,"Saved draft restores exact target");
            File.Delete(storePath);
            codex.CliUpdating=true; // Keep the verification offline even if Enter handling regresses.
            pet.settings.EnterSends=true;
            codex.Draft="";
            yield return ClickCli(paintedDraftRect.center.x,paintedDraftRect.center.y);
            foreach(char c in "@uni")
            {
                SingleInstance.PostMessage(desktop.Handle,0x102,new IntPtr(c),new IntPtr(1));
                yield return new WaitForSecondsRealtime(.08f);
                if(c=='@')
                {
                    check(MentionMenuOpen && mentionResults.Any(x=>x.Plugin) && mentionResults.Any(x=>!x.Plugin),
                        "Typing @ offers both plugins and skills");
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder,"mention-menu.png"));
                }
            }
            yield return new WaitForSecondsRealtime(.3f);
            check(codex.Draft=="@uni" && MentionMenuOpen && mentionResults.Any(x=>x.Name=="unity"),
                "Native text input opens and filters @ menu (draft="+codex.Draft+", query="+mentionQuery+")");
            SingleInstance.PostMessage(desktop.Handle,0x100,new IntPtr(13),new IntPtr(1));
            SingleInstance.PostMessage(desktop.Handle,0x101,new IntPtr(13),new IntPtr(1));
            yield return new WaitForSecondsRealtime(.4f);
            check(codex.Draft.Trim()=="@Unity" && !codex.Busy && codex.Selected==null &&
                ((JArray)codex.TurnOptions(codex.Draft.Trim(),false)["input"]).Count==2,
                "Enter selects the plugin without submitting (draft="+codex.Draft.Replace("\n","/")+")");
            codex.CliUpdating=false;
            codex.Draft=""; desktop.CloseMenu();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--mention-live")>=0)
            {
                using(var isolated=new CodexDesk(folder,pet.settings,true))
                {
                    isolated.Connect(); deadline=pet.Now+45;
                    while(!isolated.CanSend && pet.Now<deadline){isolated.Pump();yield return null;}
                    check(isolated.CanSend,"Ephemeral read-only model session ready");
                    isolated.Directory=folder;
                    isolated.Draft="@u";
                    isolated.InsertMention(0,2,target);
                    isolated.Draft+="@d";
                    int end=isolated.Draft.Length;
                    isolated.InsertMention(end-2,end,codex.Mentions.Items.First(x=>x.Name=="openai-docs" && !x.Plugin));
                    isolated.Draft+="Without calling tools, reading files or guessing, return only the exact Unity skill name exposed by this turn's plugin capabilities. If none, answer NONE.";
                    isolated.SendDraft();
                    deadline=pet.Now+90;
                    while(pet.Now<deadline){isolated.Pump();if(!isolated.Busy)break;yield return null;}
                    check(isolated.Transcript.IndexOf("using-unity",StringComparison.OrdinalIgnoreCase)>=0,
                        "Normal desktop-pet send exposes actual Unity capability to the model: "+isolated.LastReply+" "+isolated.Error);
                }
            }
        }
    }
}
