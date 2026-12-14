using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace MintUnityFull
{
    internal static partial class Native
    {
        internal const uint DropFilesMessage = 0x0233;
        [DllImport("shell32.dll")] internal static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll")] internal static extern bool DragQueryPoint(IntPtr drop, out Point point);
        [DllImport("shell32.dll")] internal static extern void DragFinish(IntPtr drop);
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, EntryPoint="DragQueryFileW", ExactSpelling=true)]
        static extern uint DragQueryFile(IntPtr drop, uint index, StringBuilder name, uint capacity);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        internal static bool IsExplorerAt(Point point)
        {
            var root = GetAncestor(WindowFromPoint(point),2); // GA_ROOT
            var name = new StringBuilder(64);
            GetClassName(root,name,name.Capacity);
            switch (name.ToString())
            {
                case "CabinetWClass": case "ExploreWClass": case "Progman": case "WorkerW": return true;
                default: return false;
            }
        }

        internal static List<string> DroppedPaths(IntPtr drop)
        {
            var paths = new List<string>();
            uint count = DragQueryFile(drop,uint.MaxValue,null,0);
            for (uint i=0;i<count;i++)
            {
                uint length = DragQueryFile(drop,i,null,0);
                if (length == 0) continue;
                var name = new StringBuilder(checked((int)length+1));
                if (DragQueryFile(drop,i,name,(uint)name.Capacity) == length) paths.Add(name.ToString());
            }
            return paths;
        }
    }

    public sealed partial class PetMenu
    {
        internal sealed class DraftDropArea
        {
            internal readonly Native.Rect Bounds;
            internal readonly string DraftKey;
            internal DraftDropArea(Native.Rect bounds,string key) { Bounds=bounds; DraftKey=key; }
        }

        Rect paintedDraftRect;
        volatile DraftDropArea draftDropArea;
        internal DraftDropArea FileDropArea => IsOpen && codexOpen && !PickingCodexFile ? draftDropArea : null;

        void PublishDraftDropArea()
        {
            if (paintedDraftRect.width <= 0) { draftDropArea=null; return; }
            var menuRect=desktop.MenuGuiRect;
            float scale=menuRect.width/Width;
            var bounds=new Native.Rect {
                Left=Mathf.CeilToInt(menuRect.x+paintedDraftRect.xMin*scale),
                Top=Mathf.CeilToInt(menuRect.y+paintedDraftRect.yMin*scale),
                Right=Mathf.CeilToInt(menuRect.x+paintedDraftRect.xMax*scale),
                Bottom=Mathf.CeilToInt(menuRect.y+paintedDraftRect.yMax*scale)
            };
            var old=draftDropArea;
            if (old==null || old.DraftKey!=codex.DraftKey || old.Bounds.Left!=bounds.Left || old.Bounds.Top!=bounds.Top ||
                old.Bounds.Right!=bounds.Right || old.Bounds.Bottom!=bounds.Bottom)
                draftDropArea=new DraftDropArea(bounds,codex.DraftKey);
        }

        internal void ReceiveDroppedFiles(DraftDropArea target,List<string> paths)
        {
            if (FileDropArea != null && codex.DraftKey == target.DraftKey)
                AppendFileReferences(paths);
        }

        void AppendFileReferences(IEnumerable<string> paths)
        {
            var text=new StringBuilder(codex.Draft);
            int original=text.Length;
            foreach (string path in paths)
            {
                if (!Path.IsPathRooted(path) || !File.Exists(path)) continue;
                if (text.Length>0 && text[text.Length-1]!='\n') text.Append('\n');
                text.Append("@file \"").Append(path).Append("\"\n");
                if (text.Length>64000)
                {
                    pickerError=T("草稿长度不足，请分批引用文件。","下書きの上限です。ファイルを分けて追加してください。","Draft is too long. Add fewer files at once.");
                    return;
                }
            }
            if (text.Length==original) return;
            pickerError=null;
            codex.Draft=text.ToString();
        }
    }
}
