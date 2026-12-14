using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MintUnityFull
{
    internal static class CodexFilePicker
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        sealed class OpenFile
        {
            public int size;
            public IntPtr owner, instance;
            public string filter;
            public IntPtr customFilter;
            public int maxCustomFilter, filterIndex;
            public IntPtr file;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxFileTitle;
            public string initialDir, title;
            public int flags;
            public short fileOffset, extension;
            public IntPtr defaultExt, customData, hook, template, reserved;
            public int reserved2, flagsEx;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Folder
        {
            public IntPtr owner, root, displayName;
            public string title;
            public uint flags;
            public IntPtr callback, data;
            public int image;
        }
        [DllImport("comdlg32", CharSet = CharSet.Unicode)] static extern bool GetOpenFileName([In, Out] OpenFile options);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern IntPtr SHBrowseForFolder(ref Folder options);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool SHGetPathFromIDList(IntPtr item, StringBuilder path);

        internal static Task<string> Pick(IntPtr owner, string directory, string title, bool folder)
        {
            var result = new TaskCompletionSource<string>();
            var thread = new Thread(() =>
            {
                try { result.SetResult(folder ? PickFolder(owner, title) : PickFile(owner, directory, title)); }
                catch (Exception e) { result.SetException(e); }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return result.Task;
        }

        static string PickFolder(IntPtr owner, string title)
        {
            var options = new Folder { owner = owner, title = title, flags = 0x51 };
            IntPtr item = SHBrowseForFolder(ref options);
            if (item == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(260);
                return SHGetPathFromIDList(item, path) ? path.ToString() : null;
            }
            finally { Marshal.FreeCoTaskMem(item); }
        }

        static string PickFile(IntPtr owner, string directory, string title)
        {
            const int capacity = 32768;
            IntPtr buffer = Marshal.AllocHGlobal(capacity * 2);
            try
            {
                Marshal.WriteInt16(buffer, 0);
                var options = new OpenFile { size = Marshal.SizeOf(typeof(OpenFile)), owner = owner, file = buffer, maxFile = capacity,
                    initialDir = directory, title = title, flags = 0x80000 | 0x1000 | 0x800 | 0x8 };
                return GetOpenFileName(options) ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }
}
