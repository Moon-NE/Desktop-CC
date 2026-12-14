using System;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using UnityEngine;
namespace MintUnityFull {
 internal static class SingleInstance {
  internal const string WindowTitle="desktop cc v4";
  static Mutex mutex;internal static uint RecoverMessage;internal static bool IsSecondary;
  delegate bool EnumCallback(IntPtr hwnd,IntPtr data);
  [DllImport("user32.dll")]static extern bool EnumWindows(EnumCallback callback,IntPtr data);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
  [DllImport("user32.dll")]internal static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Initialize(){
   RecoverMessage=Native.RegisterWindowMessage("DesktopCC.v4.Recover.v1");
   var args=Environment.GetCommandLineArgs();if(Array.IndexOf(args,"--benchmark")>=0||Array.IndexOf(args,"--catalog")>=0||Array.IndexOf(args,"--verify")>=0||Array.IndexOf(args,"--interactive-check")>=0||Array.IndexOf(args,"--codex-check")>=0)return;
   mutex=new Mutex(true,@"Local\DesktopCC.v4.v1",out bool created);
   if(!created){IsSecondary=true;EnumWindows((h,d)=>{var title=new StringBuilder(128);GetWindowText(h,title,128);if(title.ToString()==WindowTitle)PostMessage(h,RecoverMessage,IntPtr.Zero,IntPtr.Zero);return true;},IntPtr.Zero);Application.Quit();return;}
   Application.quitting+=()=>{mutex.ReleaseMutex();mutex.Dispose();};
  }
 }
}
