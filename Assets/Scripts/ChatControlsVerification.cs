using System;
using System.Collections;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        internal IEnumerator VerifyChatControls(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(1);
            string path=Path.Combine(folder,"chat-controls-settings.xml");
            File.WriteAllText(path,"<mint fps='30' lockPosition='true'/>");
            var legacy=Settings.Load(path);
            check(!legacy.EnterSends && legacy.FrameRate==30 && legacy.LockPosition,"Legacy settings retain existing values and default to Ctrl+Enter");
            foreach(bool enter in new[]{false,true})
            {
                legacy.EnterSends=enter;
                legacy.Save(path);
                check(Settings.Load(path).EnterSends==enter,"Shortcut survives reload: "+(enter?"Enter":"Ctrl+Enter"));
                foreach(var key in new[]{KeyCode.Return,KeyCode.KeypadEnter})
                {
                    var e=new Event {type=EventType.KeyDown,keyCode=key,control=!enter};
                    check(MatchesSendKey(e,enter),"Chosen modifier and Return key send");
                    e.shift=true; check(!MatchesSendKey(e,enter),"Shift+Enter stays available to the text area");
                    e.shift=false; e.control=enter; check(!MatchesSendKey(e,enter),"Other send mode is inactive");
                    e.control=!enter; e.alt=true; check(!MatchesSendKey(e,enter),"Alt+Enter does not send");
                    e.alt=false; e.type=EventType.KeyUp; check(!MatchesSendKey(e,enter),"Key release does not send twice");
                }
            }
            characterChatDirectory=Path.Combine(folder,"controls-"+Guid.NewGuid().ToString("N"));
            OpenCharacterChat();
            var chat=CurrentCharacterChat;
            var pending=new TaskCompletionSource<string>();
            CancellationToken observed=CancellationToken.None;
            chat.Draft="first";
            chat.Send("zh",(persona,rows,token)=>{observed=token;return pending.Task;});
            chat.Draft="未发送的下一条";
            yield return new WaitForSecondsRealtime(.7f);
            var recovered=new CharacterChat(characterChatDirectory,false);
            check(recovered.Draft==chat.Draft && recovered.Messages.Count==1 && recovered.Messages[0].Status=="interrupted","Interrupted process recovers pending turn and independent Unicode draft");
            recovered.Dispose();
            desktop.CloseMenu(); OpenCharacterChat();
            check(CurrentCharacterChat==chat && chat.Busy && chat.Draft=="未发送的下一条","Closing and reopening the panel during generation preserves the next draft");
            chat.Stop(); chat.Stop();
            check(observed.IsCancellationRequested && chat.Stopping,"Stop cancels exactly the current request, repeated stop is safe");
            pending.SetResult("late response");
            chat.Pump();
            check(!chat.Busy && chat.Failure==null && chat.Messages.Count==1 && chat.Messages[0].Status=="interrupted" && chat.Messages[0].Reply.Length==0 && chat.Draft=="未发送的下一条","Late completion cannot overwrite a stopped reply or the next draft");
            chat.Send("zh",(persona,rows,token)=>Task.FromResult("ok"));
            chat.Draft="third";
            chat.Pump();
            check(chat.Messages.Count==2 && chat.Messages[1].User=="未发送的下一条" && chat.Draft=="third","Explicit send after stop works and subsequent draft survives normal completion");
            chat.Send("zh",(persona,rows,token)=>Task.FromException<string>(new IOException("connection")));
            chat.Draft="keep on failure";
            chat.Pump();
            check(chat.Messages[2].Status=="failed" && chat.Draft=="keep on failure","Failed request preserves newer input and marks the earlier message");
            var stalled=new TaskCompletionSource<string>();
            chat.Send("zh",(persona,rows,token)=>{token.Register(()=>stalled.TrySetCanceled());return stalled.Task;});
            chat.Stop();chat.Pump();
            check(chat.Messages[3].Status=="interrupted" && chat.Failure==null && chat.Draft=="","Cancellation is recorded separately from timeout");
            desktop.CloseMenu();
            var here=desktop.SeatPosition;
            var rect=desktop.CurrentFigureBounds;
            var point=new Native.Point((rect.Left+rect.Right)/2,(rect.Top+rect.Bottom)/2);
            desktop.VerificationPointer=point;
            pet.SetPositionLock(true);
            desktop.BeginPress(point,500);
            desktop.VerificationPointer=new Native.Point(point.X+80,point.Y-100);
            yield return null;yield return null;
            check(desktop.Pressed && !desktop.Dragging && Vector2.Distance(here,desktop.SeatPosition)<1,"Pin blocks drag without consuming clicks");
            desktop.EndPress();desktop.VerificationPointer=null;
            var lift=pet.settings.Lift;
            desktop.Wheel(120,true);
            check(pet.settings.Lift==lift && !pet.Roaming.TryBegin(pet.Now),"Pin blocks height adjustment and automatic relocation");
            desktop.OpenMenu();
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"position-pin.png"));
            yield return new WaitForEndOfFrame();
            desktop.CloseMenu();pet.SetPositionLock(false);
            desktop.VerificationPointer=point;desktop.BeginPress(point,1500);
            desktop.VerificationPointer=new Native.Point(point.X+80,point.Y-100);
            yield return null;yield return null;
            check(desktop.Dragging && Vector2.Distance(here,desktop.SeatPosition)>1,"Unpin restores drag");
            desktop.EndPress();desktop.VerificationPointer=null;
        }
    }
}
