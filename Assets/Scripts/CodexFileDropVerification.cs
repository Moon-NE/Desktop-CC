using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr handle);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr handle);

        // Deliver the shell's Unicode DROPFILES packet through the shipping window procedure.
        void PostFileDrop(int x,int y,params string[] paths)
        {
            var names=Encoding.Unicode.GetBytes(string.Join("\0",paths)+"\0\0");
            var handle=GlobalAlloc(0x42,(UIntPtr)(uint)(20+names.Length));
            if (handle==IntPtr.Zero) throw new OutOfMemoryException();
            var p=GlobalLock(handle);
            if (p==IntPtr.Zero) { Native.DragFinish(handle); throw new InvalidOperationException("GlobalLock"); }
            Marshal.WriteInt32(p,0,20); Marshal.WriteInt32(p,4,x); Marshal.WriteInt32(p,8,y);
            Marshal.WriteInt32(p,16,1);
            Marshal.Copy(names,0,IntPtr.Add(p,20),names.Length);
            GlobalUnlock(handle);
            if (!SingleInstance.PostMessage(desktop.Handle,Native.DropFilesMessage,handle,IntPtr.Zero))
            { Native.DragFinish(handle); throw new InvalidOperationException("PostMessage"); }
        }

        // The Explorer driver drags real Shell items onto these screen coordinates.
        internal IEnumerator VerifyExplorerDrop(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.6f);
            OpenCodex(false);
            double deadline=pet.Now+45;
            while (!codex.CanSend && pet.Now<deadline) yield return null;
            check(codex.CanSend,"Codex ready for Explorer drag");
            restoreOnFirstOpen=projectPicker=codexList=activityOpen=false;
            codex.NewChat();
            string fixture=Path.Combine(folder,"Explorer-fixtures");
            string first=Path.Combine(fixture,"Drop A.txt"),second=Path.Combine(fixture,"Drop B.txt");
            string draft="草稿  ";
            codex.Draft=draft;
            for(int step=0;step<3;step++)
            {
                if(step==0) OpenCodex(false);
                if(ExpandedWorkspace!=(step==1)) yield return ClickCli(Width-66,22);
                deadline=pet.Now+8;
                do { yield return null; } while (FileDropArea==null && pet.Now<deadline);
                yield return new WaitForSecondsRealtime(.2f);
                check(FileDropArea!=null && ExpandedWorkspace==(step==1),"Explorer editor visible at step "+step+" (open="+IsOpen+", projectPicker="+projectPicker+", expanded="+ExpandedWorkspace+")");
                var bounds=FileDropArea.Bounds;
                var window=desktop.WindowBounds;
                int x=window.Left+(bounds.Left+bounds.Right)/2, y=window.Top+(bounds.Top+bounds.Bottom)/2;
                File.WriteAllText(Path.Combine(folder,"explorer-target-"+step+".txt"),x+","+y);
                draft=draft.TrimEnd('\n')+"\n@file \""+first+"\"\n";
                if(step==1) draft+="@file \""+second+"\"\n";
                deadline=pet.Now+55;
                while (codex.Draft!=draft && pet.Now<deadline) yield return null;
                check(codex.Draft==draft && IsOpen && !codex.Busy && codex.Selected==null,"Explorer files appended to unsent draft at step "+step);
            }
            codex.Draft="";
            desktop.CloseMenu();
        }

        internal IEnumerator VerifyFileDrop(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.6f);
            OpenCodex(false);
            double deadline=pet.Now+45;
            while (!codex.CanSend && pet.Now<deadline) yield return null;
            check(codex.CanSend,"Codex is ready");
            restoreOnFirstOpen=projectPicker=codexList=activityOpen=false;
            codex.NewChat();
            string one=Path.Combine(folder,"资料 A.txt"),two=Path.Combine(folder,"比較 图.png");
            File.WriteAllText(one,"fixture");
            File.WriteAllBytes(two,new byte[]{1,2,3});
            using (File.Open(one,FileMode.Open,FileAccess.Read,FileShare.None))
            {
                foreach(bool expanded in new[]{false,true,false})
                {
                    if(ExpandedWorkspace!=expanded) yield return ClickCli(Width-66,22);
                    yield return new WaitForSecondsRealtime(.45f);
                    check(ExpandedWorkspace==expanded && FileDropArea!=null,"Visible editor after resize: expanded="+expanded);
                    string draft="我的草稿  \n\n";
                    codex.Draft=draft;
                    var bounds=FileDropArea.Bounds;
                    int x=(bounds.Left+bounds.Right)/2,y=(bounds.Top+bounds.Bottom)/2;
                    PostFileDrop(x,y,one);
                    yield return new WaitForSecondsRealtime(.3f);
                    draft+="@file \""+one+"\"\n";
                    check(codex.Draft==draft,"Single file appended; original whitespace preserved");
                    PostFileDrop(x,y,two,folder,one);
                    yield return new WaitForSecondsRealtime(.3f);
                    draft+="@file \""+two+"\"\n@file \""+one+"\"\n";
                    check(codex.Draft==draft,"Unicode multi-file order preserved and directory skipped");
                    var figure=desktop.CurrentFigureBounds;
                    var window=desktop.WindowBounds;
                    int fx=(figure.Left+figure.Right)/2-window.Left,fy=(figure.Top+figure.Bottom)/2-window.Top;
                    check(!bounds.Contains(fx,fy),"Figure is outside the editor");
                    PostFileDrop(fx,fy,one);
                    PostFileDrop(x,bounds.Top-5,two);
                    yield return new WaitForSecondsRealtime(.3f);
                    check(codex.Draft==draft && !codex.Busy && codex.Selected==null,"Character and panel margins leave draft unsent and unchanged");
                    projectPicker=true;
                    yield return new WaitForSecondsRealtime(.2f);
                    PostFileDrop(x,y,one);
                    yield return new WaitForSecondsRealtime(.2f);
                    check(codex.Draft==draft && FileDropArea==null,"Hidden editor rejects the same coordinates");
                    projectPicker=false;
                }
            }
            check(CodexDesk.WorkspaceInput(codex.Draft).Count==2,"Send-time input includes text and referenced image");
            codex.Draft="";
            desktop.CloseMenu();
        }
    }
}
