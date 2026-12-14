using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
namespace MintUnityFull {
 internal static partial class Native {
  internal delegate IntPtr WndProc(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)] internal static extern IntPtr SetWindowLongPtr(IntPtr hwnd,int index,IntPtr value);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr CallWindowProc(IntPtr previous,IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("user32.dll")] internal static extern bool SetLayeredWindowAttributes(IntPtr hwnd,uint key,byte alpha,uint flags);
  [StructLayout(LayoutKind.Sequential)] internal struct GlassMargins {public int Left,Right,Top,Bottom;}
  [DllImport("dwmapi.dll")] internal static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref GlassMargins margins);
  [DllImport("dwmapi.dll")] internal static extern int DwmFlush();
  [StructLayout(LayoutKind.Explicit,Size=220)]internal struct DisplayMode {[FieldOffset(68)]public ushort Size;[FieldOffset(172)]public uint Width;[FieldOffset(176)]public uint Height;[FieldOffset(184)]public uint Frequency;}
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern bool EnumDisplaySettings(string device,int mode,ref DisplayMode settings);
  internal static uint DisplayRefresh(){var mode=new DisplayMode{Size=220};return EnumDisplaySettings(null,-1,ref mode)?mode.Frequency:0;}
  [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
  [DllImport("user32.dll")] internal static extern IntPtr SetCapture(IntPtr hwnd);
  [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
  [DllImport("user32.dll")] internal static extern IntPtr GetCapture();
  [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
  [DllImport("user32.dll")] internal static extern IntPtr SetFocus(IntPtr hwnd);
  [DllImport("user32.dll")] internal static extern IntPtr GetFocus();
  [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr hwnd,int command);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern bool SetWindowText(IntPtr hwnd,string title);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr LoadImage(IntPtr instance,string name,uint kind,int width,int height,uint flags);
  [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)] internal static extern bool Shell_NotifyIcon(uint message,ref NotifyIconData data);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string text);
  [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct NotifyIconData {
   public uint Size;public IntPtr Window;public uint Id,Flags,Callback;public IntPtr Icon;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Tip;
   public uint State,StateMask;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Info;
   public uint Version;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string InfoTitle;
   public uint InfoFlags;public Guid Guid;public IntPtr BalloonIcon;
  }
  internal static IntPtr OwnWindow(){
   uint own=(uint)Process.GetCurrentProcess().Id;IntPtr found=IntPtr.Zero;
   EnumWindows((hwnd,arg)=>{GetWindowThreadProcessId(hwnd,out uint pid);if(pid!=own)return true;var cls=new StringBuilder(128);GetClassName(hwnd,cls,128);if(cls.ToString()!="UnityWndClass")return true;found=hwnd;return false;},IntPtr.Zero);return found;
  }
 }
 internal static class Program {internal static void Log(string text){UnityEngine.Debug.LogWarning(text);}}
}
