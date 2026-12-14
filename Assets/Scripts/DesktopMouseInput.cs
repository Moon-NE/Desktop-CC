using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace MintUnityFull {
 // A low-level mouse hook must never wait for Unity's render loop or frame limiter.
 // This thread owns the hook and its native message pump; only pet work is queued to Unity.
 internal sealed class DesktopMouseInput:IDisposable {
  [StructLayout(LayoutKind.Sequential)]struct Message {public IntPtr Window;public uint Id;public IntPtr W,L;public uint Time;public Native.Point Point;public uint Private;}
  [DllImport("kernel32.dll")]internal static extern uint GetCurrentThreadId();
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool PeekMessage(out Message message,IntPtr window,uint min,uint max,uint remove);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetMessage(out Message message,IntPtr window,uint min,uint max);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool PostThreadMessage(uint thread,uint message,IntPtr w,IntPtr l);
  const uint Probe=0x8007;
  readonly Thread thread;readonly Native.MouseProc callback;readonly Func<int,Native.MouseInfo,bool> handle;
  readonly IntPtr petWindow;
  readonly Native.WinEventProc orderCallback;
  readonly WaitCallback checkOrder;
  int orderWorker,orderDirty;
  readonly ManualResetEventSlim ready=new ManualResetEventSlim(false);
  IntPtr hook;volatile bool stopping;Exception failure;long probeReply;
  internal uint ThreadId {get;private set;}
  internal bool Installed {get{return hook!=IntPtr.Zero;}}
  internal DesktopMouseInput(Func<int,Native.MouseInfo,bool> handler,IntPtr window){
   petWindow=window;orderCallback=WindowOrderChanged;checkOrder=RepairOrder;
   handle=handler;callback=Mouse;thread=new Thread(Run){IsBackground=true,Name="Mint desktop input"};thread.Start();
   if(!ready.Wait(2000)){Dispose();throw new InvalidOperationException("Desktop input thread did not start.");}
   if(failure!=null)throw new InvalidOperationException("Desktop input hook failed.",failure);
  }
  void Run(){
   IntPtr foregroundHook=IntPtr.Zero,orderHook=IntPtr.Zero;
   try{
    ThreadId=GetCurrentThreadId();PeekMessage(out var ignored,IntPtr.Zero,0,0,0);
    hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
    if(hook==IntPtr.Zero)throw new InvalidOperationException("SetWindowsHookEx failed.");
    const uint skipOwnProcess=2;
    foregroundHook=Native.SetWinEventHook(3,3,IntPtr.Zero,orderCallback,0,0,skipOwnProcess);
    // SHOW, HIDE and REORDER also cover switching thumbnails without a foreground change.
    orderHook=Native.SetWinEventHook(0x8002,0x8004,IntPtr.Zero,orderCallback,0,0,skipOwnProcess);
    ready.Set();
    while(!stopping&&GetMessage(out var message,IntPtr.Zero,0,0)>0){if(message.Id==Probe)Interlocked.Exchange(ref probeReply,Stopwatch.GetTimestamp());}
   }catch(Exception e){failure=e;ready.Set();}
   finally{
    if(foregroundHook!=IntPtr.Zero)Native.UnhookWinEvent(foregroundHook);
    if(orderHook!=IntPtr.Zero)Native.UnhookWinEvent(orderHook);
    if(hook!=IntPtr.Zero){Native.UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
   }
  }
  void WindowOrderChanged(IntPtr source,uint kind,IntPtr window,int objectId,int childId,uint eventThread,uint time){
   if(stopping||window==petWindow||childId!=0)return;
   // Desktop child-window reorders can also arrive as OBJID_CLIENT.
   if(kind!=3&&objectId!=0&&!(kind==0x8004&&objectId==-4))return;
   Interlocked.Exchange(ref orderDirty,1);
   QueueOrderCheck();
  }
  void QueueOrderCheck(){
   if(!stopping&&Interlocked.CompareExchange(ref orderWorker,1,0)==0)
    ThreadPool.QueueUserWorkItem(checkOrder);
  }
  void RepairOrder(object unused){
   // SetWindowPos may wait for the owner thread. Keep the mouse pump independent
   // and collapse all shell notifications received during a repair into one retry.
   try{
    while(!stopping&&Interlocked.Exchange(ref orderDirty,0)!=0)Native.MaintainWindowOrder(petWindow);
   }finally{
    Interlocked.Exchange(ref orderWorker,0);
    if(Volatile.Read(ref orderDirty)!=0)QueueOrderCheck();
   }
  }
  IntPtr Mouse(int code,IntPtr message,IntPtr data){
   // Ordinary movement is forwarded immediately, with no Unity access or allocation.
   int kind=message.ToInt32();
   if(code>=0&&!stopping&&(kind==0x20A||kind==0x201||kind==0x204||kind==0x207)){
    try{if(handle(kind,Marshal.PtrToStructure<Native.MouseInfo>(data)))return new IntPtr(1);}catch{ /* Always release desktop input on handler failure. */ }
   }
   return Native.CallNextHookEx(hook,code,message,data);
  }
  internal double ProbeWhileRendererSleeps(int milliseconds){
   Interlocked.Exchange(ref probeReply,0);long start=Stopwatch.GetTimestamp();
   if(!PostThreadMessage(ThreadId,Probe,IntPtr.Zero,IntPtr.Zero))return double.PositiveInfinity;
   Thread.Sleep(milliseconds);long reply=Interlocked.Read(ref probeReply);
   return reply==0?double.PositiveInfinity:(reply-start)*1000.0/Stopwatch.Frequency;
  }
  public void Dispose(){stopping=true;if(ThreadId!=0)PostThreadMessage(ThreadId,0x12,IntPtr.Zero,IntPtr.Zero);if(Thread.CurrentThread!=thread)thread.Join(1000);}
 }
}
