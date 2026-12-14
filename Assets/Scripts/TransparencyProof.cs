using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace MintUnityFull {
 // Captures only an opaque, app-owned test backdrop after desktop composition.
 // This checks the visible desktop result, not merely the render texture's alpha.
 internal sealed class TransparencyProof:IDisposable {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct WindowClass {
   public uint Size,Style;public Native.WndProc Proc;public int ClassExtra,WindowExtra;public IntPtr Instance,Icon,Cursor,Brush;public string Menu,Name;public IntPtr SmallIcon;
  }
  [StructLayout(LayoutKind.Sequential)]struct BitmapInfo {public uint Size;public int Width,Height;public ushort Planes,Bits;public uint Compression,ImageSize;public int Xppm,Yppm;public uint Used,Important;}
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern ushort RegisterClassEx(ref WindowClass cls);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool UnregisterClass(string cls,IntPtr instance);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string title,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr module,IntPtr data);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr DefWindowProc(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
  [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr hwnd);
  delegate bool EnumerateWindow(IntPtr window,IntPtr data);
  [DllImport("user32.dll")]static extern bool EnumWindows(EnumerateWindow callback,IntPtr data);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr window,StringBuilder text,int size);
  [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
  [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr hwnd);
  [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
  [DllImport("gdi32.dll")]static extern IntPtr CreateSolidBrush(uint color);
  [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
  [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,uint use,out IntPtr bits,IntPtr section,uint offset);
  [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
  [DllImport("gdi32.dll")]static extern bool BitBlt(IntPtr dst,int x,int y,int width,int height,IntPtr src,int sx,int sy,uint op);
  [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr window,IntPtr rect,IntPtr region,uint flags);
  readonly string name="Mint.TransparentProof."+Guid.NewGuid().ToString("N");
  readonly Native.WndProc proc=DefWindowProc;
  IntPtr handle,brush,petHandle;Native.Rect rect;string obstruction="";Color32 backdropColor;
  internal IntPtr Handle {get{return handle;}}
  internal TransparencyProof(Native.Rect bounds,Color32 color,bool seatTest=false,bool borderless=false){
   rect=bounds;backdropColor=color;brush=CreateSolidBrush((uint)(color.r|(color.g<<8)|(color.b<<16)));
   var cls=new WindowClass{Size=(uint)Marshal.SizeOf<WindowClass>(),Proc=proc,Instance=Native.GetModuleHandle(null),Brush=brush,Name=name};
   if(RegisterClassEx(ref cls)==0)throw new Exception("Backdrop registration failed");
   handle=CreateWindowEx(seatTest?(borderless?0:0x08000000):0x08080088,name,"Mint verification support",seatTest&&!borderless?0x90C40000u:0x90000000u,rect.Left,rect.Top,rect.Width,rect.Height,IntPtr.Zero,IntPtr.Zero,cls.Instance,IntPtr.Zero);
   if(handle==IntPtr.Zero)throw new Exception("Backdrop creation failed");
   if(!seatTest)Native.SetLayeredWindowAttributes(handle,0,255,2);
  }
  internal void Raise(IntPtr pet){
   const uint show=0x1|0x2|0x10|0x40;petHandle=pet;
   Native.SetWindowPos(handle,new IntPtr(-1),0,0,0,0,show);
   Native.SetWindowPos(pet,new IntPtr(-1),0,0,0,0,show);
   RedrawWindow(handle,IntPtr.Zero,IntPtr.Zero,0x1|0x4|0x100);
  }
  bool Unobscured(){bool safe=true,found=false;EnumWindows((window,data)=>{if(window==handle){found=true;return false;}DwmGetWindowAttribute(window,14,out int cloaked,4);if(window!=petHandle&&cloaked==0&&Native.IsWindowVisible(window)&&!Native.IsIconic(window)&&Native.GetWindowRect(window,out var r)&&r.Right>rect.Left&&r.Left<rect.Right&&r.Bottom>rect.Top&&r.Top<rect.Bottom){var name=new StringBuilder(128);GetClassName(window,name,128);Native.GetWindowThreadProcessId(window,out uint pid);obstruction=name+" pid="+pid;safe=false;return false;}return true;},IntPtr.Zero);return safe&&found;}
  sealed class BackdropObstructed:Exception{internal BackdropObstructed(string message):base(message){}}
  internal Color32[] CaptureVisibleFrame(string path=null){
   for(int attempt=0;;attempt++){
    try{return Capture(path);}
    catch(BackdropObstructed)when(attempt<3){Raise(petHandle);Native.DwmFlush();}
   }
  }
  internal bool TryCaptureVisibleFrame(out Color32[] pixels){
   try{pixels=CaptureVisibleFrame();return true;}
   catch(BackdropObstructed){pixels=null;return false;}
  }
  // Extend an already validated foreground image by a narrow strip of the real
  // support below the owned backdrop (bottom taskbar or dedicated test window).
  internal void CaptureSupportEdge(string path,Native.Rect support,int depth){
   if(support.Top!=rect.Bottom||rect.Left<support.Left||rect.Right>support.Right||depth<=0||depth>support.Height||depth>72)throw new ArgumentException("Support strip outside the measured edge");
   var top=CaptureVisibleFrame();
   IntPtr source=GetDC(IntPtr.Zero),dc=CreateCompatibleDC(source),bitmap=IntPtr.Zero,old=IntPtr.Zero;
   try{
    var info=new BitmapInfo{Size=40,Width=rect.Width,Height=-depth,Planes=1,Bits=32};
    bitmap=CreateDIBSection(dc,ref info,0,out var pixels,IntPtr.Zero,0);if(bitmap==IntPtr.Zero)throw new Exception("Edge capture allocation failed");old=SelectObject(dc,bitmap);
    if(!BitBlt(dc,0,0,rect.Width,depth,source,rect.Left,rect.Bottom,0x40CC0020))throw new Exception("Support strip capture failed");
    var bytes=new byte[rect.Width*depth*4];Marshal.Copy(pixels,bytes,0,bytes.Length);
    var combined=new Color32[rect.Width*(rect.Height+depth)];
    for(int y=0;y<rect.Height;y++)Array.Copy(top,y*rect.Width,combined,(depth+rect.Height-1-y)*rect.Width,rect.Width);
    for(int y=0;y<depth;y++)for(int x=0;x<rect.Width;x++){int i=(y*rect.Width+x)*4;combined[(depth-1-y)*rect.Width+x]=new Color32(bytes[i+2],bytes[i+1],bytes[i],255);}
    var tex=new Texture2D(rect.Width,rect.Height+depth,TextureFormat.RGB24,false);
    tex.SetPixels32(combined);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
   }finally{if(old!=IntPtr.Zero)SelectObject(dc,old);if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);DeleteDC(dc);ReleaseDC(IntPtr.Zero,source);}
  }
  internal Color32[] Capture(string path=null){
   if(!Native.IsWindowVisible(handle)||!Native.GetWindowRect(handle,out var current)||current.Left!=rect.Left||current.Top!=rect.Top||current.Width!=rect.Width||current.Height!=rect.Height)throw new Exception("Own backdrop is not covering the capture region");
   Native.DwmFlush();if(!Unobscured())throw new BackdropObstructed("Capture skipped: another window is above the app-owned backdrop: "+obstruction);
   IntPtr source=GetDC(IntPtr.Zero),dc=CreateCompatibleDC(source),bitmap=IntPtr.Zero,old=IntPtr.Zero;
   try{
    var info=new BitmapInfo{Size=40,Width=rect.Width,Height=-rect.Height,Planes=1,Bits=32};
    bitmap=CreateDIBSection(dc,ref info,0,out var pixels,IntPtr.Zero,0);if(bitmap==IntPtr.Zero)throw new Exception("Capture allocation failed");old=SelectObject(dc,bitmap);
    if(!BitBlt(dc,0,0,rect.Width,rect.Height,source,rect.Left,rect.Top,0x40CC0020))throw new Exception("Composited backdrop capture failed");
    byte[] bytes=new byte[rect.Width*rect.Height*4];Marshal.Copy(pixels,bytes,0,bytes.Length);var colors=new Color32[rect.Width*rect.Height];
    for(int i=0;i<colors.Length;i++)colors[i]=new Color32(bytes[i*4+2],bytes[i*4+1],bytes[i*4],255);
    // Shell flyouts can enter DWM composition between the z-order guard and BitBlt.
    // Validate the owned backdrop before persisting any screenshot.
    if(!Unobscured())throw new BackdropObstructed("Capture discarded: a window appeared above the owned backdrop");
    Native.GetWindowRect(petHandle,out var ownWindow);
    for(int y=12;y<rect.Height-12;y+=31)for(int x=12;x<rect.Width-12;x+=31){int sx=rect.Left+x,sy=rect.Top+y;if(sx>=ownWindow.Left-8&&sx<=ownWindow.Right+8&&sy>=ownWindow.Top-8&&sy<=ownWindow.Bottom+8)continue;if(Difference(colors[y*rect.Width+x],backdropColor)>5)throw new BackdropObstructed("Capture discarded before saving: desktop overlay outside the owned pet window at "+sx+","+sy+" expected "+backdropColor+" got "+colors[y*rect.Width+x]);}
    if(path!=null)SaveCapture(colors,rect,path);
    return colors;
   }finally{if(old!=IntPtr.Zero)SelectObject(dc,old);if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);DeleteDC(dc);ReleaseDC(IntPtr.Zero,source);}
  }
  static void SaveCapture(Color32[] colors,Native.Rect rect,string path){
   var texture=new Texture2D(rect.Width,rect.Height,TextureFormat.RGBA32,false);var flipped=new Color32[colors.Length];
   for(int y=0;y<rect.Height;y++)Array.Copy(colors,y*rect.Width,flipped,(rect.Height-1-y)*rect.Width,rect.Width);
   texture.SetPixels32(flipped);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.Destroy(texture);
  }
  public void Dispose(){if(handle!=IntPtr.Zero){DestroyWindow(handle);handle=IntPtr.Zero;}UnregisterClass(name,Native.GetModuleHandle(null));if(brush!=IntPtr.Zero){DeleteObject(brush);brush=IntPtr.Zero;}}
  static int Difference(Color32 a,Color32 b){return Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));}
  static bool CharacterRegion(int x,int y,Native.Rect pet){return x>=pet.Left+pet.Height*.12&&x<=pet.Left+pet.Height*1.28&&y>=pet.Top&&y<=pet.Bottom;}
  static int CheckBackground(Color32[] pixels,Native.Rect area,DesktopShell desktop,bool menu,Color32 color,Native.Rect? previous=null){
   int count=0;
   // Empty right half of the seated render and the gap around the menu must show the backdrop.
   for(int y=20;y<area.Height-20;y+=43)for(int x=20;x<area.Width-20;x+=47){
    int sx=area.Left+x,sy=area.Top+y;var pet=desktop.PetBounds;var panel=desktop.MenuBounds;
    // Leave a generous exclusion around the character, independent of the app's hit-test mask.
    bool character=CharacterRegion(sx,sy,pet)||(previous.HasValue&&CharacterRegion(sx,sy,previous.Value));
    bool popup=menu&&sx>=panel.Left-5&&sx<=panel.Right+5&&sy>=panel.Top-5&&sy<=panel.Bottom+5;
    if(character||popup)continue;
    if(Difference(pixels[y*area.Width+x],color)>5)throw new Exception("Opaque desktop pixel at "+sx+","+sy+" expected "+color+" got "+pixels[y*area.Width+x]);count++;
   }
   return count;
  }
  internal static IEnumerator VerifyPopups(FullPet pet,DesktopShell desktop,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(1);
   pet.SetMouseTracking(false);pet.SetActions(false,30);pet.SetRelocation(false,5);pet.VerificationOwnsMotion=true;
   desktop.Dock(true);pet.manualMotion="B1";pet.manualFrame=60;
   var area=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top).Work;
   var color=new Color32(233,242,247,255);
   using(var backdrop=new TransparencyProof(area,color)){
    backdrop.Raise(desktop.Handle);
    foreach(bool keqing in new[]{false,true}){
     pet.SelectCharacter(keqing?"keqing":"mint");
     foreach(bool chat in new[]{false,true}){
      yield return new WaitForSecondsRealtime(.6f);
      var before=backdrop.Capture();var surface=desktop.WindowBounds;
      if(chat){pet.menu.ConfigureChat(true,15);pet.menu.CheckChat(pet.Now+16);}
      else desktop.OpenMenu();
      check(pet.menu.IsOpen&&pet.menu.Talking==chat,"Requested popup opened");
      for(int frame=0;frame<5;frame++){
       if(frame>0)yield return null;
       var after=backdrop.Capture();var panel=desktop.MenuBounds;
       int silhouette=0,changed=0;
       for(int y=0;y<area.Height;y+=2)for(int x=0;x<area.Width;x+=2){
        int sx=area.Left+x,sy=area.Top+y;
        if(sx>=panel.Left-4&&sx<=panel.Right+4&&sy>=panel.Top-4&&sy<=panel.Bottom+4)continue;
        int index=y*area.Width+x;
        bool prior=Difference(before[index],color)>30,current=Difference(after[index],color)>30;
        if(prior)silhouette++;if(prior!=current)changed++;
       }
       check(surface.Equals(desktop.WindowBounds)&&silhouette>80&&changed<silhouette*.09,
        "Stable composited silhouette actor="+(keqing?"Keqing":"Mint")+" chat="+chat+" frame="+frame+" changed="+changed+"/"+silhouette+" bounds "+surface.Left+","+surface.Top+","+surface.Width+","+surface.Height+" -> "+desktop.WindowBounds.Left+","+desktop.WindowBounds.Top+","+desktop.WindowBounds.Width+","+desktop.WindowBounds.Height);
      }
      desktop.CloseMenu();
     }
    }
   }
  }
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=75;pet.SetQuiet(true);
   var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);var area=monitor.Monitor;
   var colors=new[]{new Color32(244,248,251,255),new Color32(70,92,112,255)};
   int totalSamples=0;
   for(int background=0;background<colors.Length;background++){
    using(var fixture=new TransparencyProof(area,colors[background])){
     fixture.Raise(desktop.Handle);desktop.MoveSeat(area.Left+area.Width*.35,area.Top+area.Height*.58);
     yield return new WaitForSecondsRealtime(.3f);
     foreach(int size in new[]{112,256,448,640,256}){
      var previous=desktop.PetBounds;
      desktop.Resize(size);
      yield return new WaitForSecondsRealtime(.65f);
      for(int frame=0;frame<4;frame++){
       yield return null;var pixels=fixture.Capture(frame==0||frame==3?Path.Combine(folder,"desktop-alpha-"+background+"-"+size+"-"+frame+".png"):null);
       // EndOfFrame is before Present; DWM can still display the previous character for a frame.
       // Check empty pixels around both silhouettes during that handoff, then only the new one.
       totalSamples+=CheckBackground(pixels,area,desktop,false,colors[background],frame<3?previous:(Native.Rect?)null);
       if(frame==3){int visible=0;var bounds=desktop.PetBounds;for(int y=Math.Max(0,bounds.Top-area.Top);y<Math.Min(area.Height,bounds.Bottom-area.Top);y+=3)for(int x=Math.Max(0,bounds.Left-area.Left);x<Math.Min(area.Width,bounds.Right-area.Left);x+=3)if(Difference(pixels[y*area.Width+x],colors[background])>12)visible++;check(visible>50,"Character remains visible at "+size+" on background "+background);}
      }
      var now=desktop.WindowBounds;check(Native.GetWindowRect(desktop.Handle,out var actual)&&Screen.fullScreenMode==FullScreenMode.Windowed&&actual.Width==now.Width&&actual.Height==now.Height&&now.Left<=desktop.PetBounds.Left&&now.Right>=desktop.PetBounds.Right&&now.Top<=desktop.PetBounds.Top&&now.Bottom>=desktop.PetBounds.Bottom&&now.Width<=(desktop.Size*1.4+2*(Math.Max(PetMenu.PanelWidth,PetMenu.CodexWidth)+10))*desktop.SurfaceDpi+4,"Closed-menu canvas stays within the local animation envelope at "+size);
     }
     desktop.OpenMenuAt(new Native.Point(area.Left+area.Width*.55,area.Top+100));
     foreach(string section in new[]{"Intervals"}){
      pet.menu.SelectSection(section);yield return new WaitForSecondsRealtime(.25f);
      for(int settle=0;settle<6;settle++){yield return null;fixture.Capture(Path.Combine(folder,"menu-present-"+background+"-"+settle+".png"));yield return new WaitForSecondsRealtime(.15f);}
      yield return null;
      var pixels=fixture.Capture(Path.Combine(folder,"desktop-menu-"+background+"-"+(section==""?"home":section)+".png"));totalSamples+=CheckBackground(pixels,area,desktop,true,colors[background]);
      var panel=desktop.MenuBounds;int px=(panel.Left+panel.Right)/2-area.Left,py=panel.Top+(int)(10*panel.Width/pet.menu.Width)-area.Top;
      var panelColor=pixels[py*area.Width+px];
      check(px>=0&&py>=0&&px<area.Width&&py<area.Height&&panelColor.r>235&&panelColor.g>220&&panelColor.b>230&&panelColor.r>=panelColor.g+6&&Difference(panelColor,colors[background])>8,"Pale pink menu is visible while its surrounding area stays transparent: "+section);
      foreach(int cx in new[]{panel.Left,panel.Right-1})foreach(int cy in new[]{panel.Top,panel.Bottom-1})check(Difference(pixels[(cy-area.Top)*area.Width+cx-area.Left],colors[background])<=5,"Rounded menu corner is transparent: "+section);
      var now=desktop.WindowBounds;check(now.Width<monitor.Monitor.Width||now.Height<monitor.Monitor.Height,"Menu canvas does not cover the full monitor: "+section);
     }
     desktop.CloseMenu();yield return new WaitForSecondsRealtime(.15f);yield return null;totalSamples+=CheckBackground(fixture.Capture(),area,desktop,false,colors[background]);
     yield return new WaitForSecondsRealtime(.15f);yield return null;
     totalSamples+=CheckBackground(fixture.Capture(Path.Combine(folder,"desktop-no-reminder-"+background+".png")),area,desktop,false,colors[background]);
     check(true,"No floating background reminder outside the interval menu");
    }
   }
   check(totalSamples>10000,"Composited desktop background samples passed: "+totalSamples);pet.manualAsset=-1;
  }
 }
}
