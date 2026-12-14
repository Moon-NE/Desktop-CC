using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
namespace MintUnityFull {
 public sealed class DesktopShell:MonoBehaviour {
  FullPet pet;PetMenu menu;
  IntPtr hwnd,oldProc,attached,icon;Native.WndProc wndCallback;DesktopMouseInput mouseInput;
  Native.Rect dockedTaskbarStrip;
  readonly ConcurrentQueue<Action> pending=new ConcurrentQueue<Action>();
  readonly System.Random relocationRandom=new System.Random();
  Native.NotifyIconData tray;uint taskbarMessage;bool trayAdded,initialized,closing,dragging,pass,measureOpaqueInput;int hotkey=0;
  [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
  [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
  [DllImport("user32.dll")] static extern uint GetMessageTime();
  [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr handle,ref Native.Point point);
  bool waitingClick,secondClick;
  uint firstDownAt,pressTime;
  double clickExpires;
  Native.Point firstClick;
  Native.Point down;Native.Rect menuFigure;double downX,downY,seatX,seatY,size,lift,windowRatio,lastFollow=-1,lastOrder=-1;
  enum SeatMode{Taskbar,Window,Free} SeatMode mode;
  Native.Rect petBounds,windowBounds,menuBounds,portraitBounds;
  float visualSize,sizeVelocity;Native.Point dragPointer;Vector2 dragVelocity;
  Vector2 landingFrom;double landingStarted=-100;
  internal Vector2 LandingOffset {get{float t=Mathf.Clamp01((float)(pet.Now-landingStarted)/.65f);float ease=t*t*t*(t*(t*6-15)+10);return landingFrom*(1-ease);}}
  internal double VisibleFootY {get{float y=pet.GrabRegions.FootViewportY(pet.modelCamera);return float.IsInfinity(y)||float.IsNaN(y)?seatY:petBounds.Top+(1-y)*petBounds.Height;}}
  internal double WindowSnapRadius {get{return Motion.Clamp(size*.28,56,96)*Dpi;}}
  public bool Pressed {get;private set;}
  internal Native.Point? VerificationPointer;
  internal bool VerificationClickThrough;
  internal GrabKind Grab {get;private set;}=GrabKind.Head;
  internal bool Dragging {get{return dragging&&!pet.settings.LockPosition;}}
  Quaternion? heldPalmRotation;
  internal bool PickupPlaced=>heldPalmRotation.HasValue;
  internal bool Ready {get{return initialized;}}
  internal bool RevealPending {get;private set;}
  int composedFrame=-1,composedCount;double revealedAt=-100;
  internal float RevealOpacity {get{return RevealPending?0:Mathf.SmoothStep(0,1,(float)(pet.Now-revealedAt)/.18f);}}
  internal bool CanRest {get{return initialized&&!Dragging&&mode!=SeatMode.Free;}}
  internal bool OnWindow {get{return initialized&&mode==SeatMode.Window;}}
  internal bool OnTaskbar {get{return initialized&&mode==SeatMode.Taskbar;}}
  internal Vector2 SeatPosition=>new Vector2((float)seatX,(float)seatY);
  internal bool IsAtSeat(SeatLocation seat)=>seat!=null&&CanRest&&(seat.Taskbar?OnTaskbar&&dockedTaskbarStrip.Height>=3:OnWindow&&attached==seat.Window);
  internal SeatLocation CurrentSupport(){
   var seat=new SeatLocation{Taskbar=OnTaskbar,Window=attached};
   return IsAtSeat(seat)?seat:null;
  }
  internal string RecoveryShortcut {get{return hotkey==0x4D56?"Ctrl + Alt + U":"Ctrl + Alt + M";}}
  internal IntPtr Handle {get{return hwnd;}}
  internal DesktopMouseInput MouseInput {get{return mouseInput;}}
  internal bool UsesNativeMenuWheel {get{return mouseInput!=null&&mouseInput.Installed&&!pet.Verify&&!pet.Benchmark;}}
  internal double Size {get{return size;}}
  internal Vector2 DragVelocity {get{return dragVelocity;}}
  internal Vector2 PointerPosition {get;private set;}
  internal bool PointerAvailable {get;private set;}
  internal double Dpi {get{return Native.ScaleAt(seatX,seatY);}}
  double largestMonitorScale=1,grabScale=1,rescaleStarted=-100;
  internal double SurfaceDpi {get{return Math.Max(largestMonitorScale,Dpi);}}
  double PictureScale(double destination){
   if(Pressed)return grabScale;
   float t=Mathf.Clamp01((float)((pet.Now-rescaleStarted)/.32));
   return t>=1?destination:Mathf.SmoothStep((float)grabScale,(float)destination,t);
  }
  void RefreshMonitorLayout(){largestMonitorScale=Native.MaximumMonitorScale();Follow();}
  internal Native.Rect PetBounds {get{return petBounds;}}
  internal Native.Rect WindowBounds {get{return windowBounds;}}
  internal Native.Rect MenuBounds {get{return menuBounds;}}
  Native.Rect PortraitBounds {
   get {
    var strip=menu.VisiblePortraitStrip;
    if(strip.width<=0)return default(Native.Rect);
    float scale=menuBounds.Width/(float)PetMenu.PanelWidth;
    return new Native.Rect{Left=menuBounds.Left+Mathf.FloorToInt(strip.xMin*scale),Right=menuBounds.Left+Mathf.CeilToInt(strip.xMax*scale),
     Top=menuBounds.Top+Mathf.FloorToInt(strip.yMin*scale),Bottom=menuBounds.Top+Mathf.CeilToInt(strip.yMax*scale)};
   }
  }
  bool InsideMenu(int x,int y){return menuBounds.Contains(x,y)||portraitBounds.Contains(x,y);}
  internal Native.Rect MenuFigureBounds {get{return new Native.Rect{Left=windowBounds.Left+menuFigure.Left,Right=windowBounds.Left+menuFigure.Right,Top=windowBounds.Top+menuFigure.Top,Bottom=windowBounds.Top+menuFigure.Bottom};}}
  internal Native.Rect CurrentFigureBounds {get{return FigureBounds(pet.VisibleViewport);}}
  internal UnityEngine.Rect PetGuiRect {get{return pet!=null&&pet.WindowPreview?new UnityEngine.Rect(0,0,Screen.width,Screen.height):new UnityEngine.Rect(petBounds.Left-windowBounds.Left,petBounds.Top-windowBounds.Top,petBounds.Width,petBounds.Height);}}
  internal UnityEngine.Rect MenuGuiRect {get{return new UnityEngine.Rect(menuBounds.Left-windowBounds.Left,menuBounds.Top-windowBounds.Top,menuBounds.Width,menuBounds.Height);}}
  void Start(){pet=GetComponent<FullPet>();menu=GetComponent<PetMenu>();measureOpaqueInput=pet.Benchmark&&Array.IndexOf(Environment.GetCommandLineArgs(),"--measure-without-pass-through")>=0;size=pet.settings.Size;visualSize=(float)size;lift=pet.settings.Lift;if(pet.WindowPreview)Screen.SetResolution(1008,720,FullScreenMode.Windowed);}
  void Initialize(){
   if(Screen.fullScreenMode!=FullScreenMode.Windowed){Screen.fullScreenMode=FullScreenMode.Windowed;return;}
   hwnd=Native.OwnWindow();if(hwnd==IntPtr.Zero)return;
   // Consume a launcher's STARTUPINFO visibility command before showing our native surface.
   // The content-sized Place call below performs the final non-activating show.
   if(!pet.WindowPreview){Native.ShowWindow(hwnd,0);RevealPending=true;composedFrame=-1;composedCount=0;}
   if(pet.WindowPreview&&pet.InteractiveCheck)Native.ShowWindow(hwnd,4);
   Native.SetWindowText(hwnd,pet.InteractiveCheck?"Mint input verification":SingleInstance.WindowTitle);
   wndCallback=WindowMessage;oldProc=Native.SetWindowLongPtr(hwnd,-4,Marshal.GetFunctionPointerForDelegate(wndCallback));
   if(oldProc==IntPtr.Zero)throw new InvalidOperationException("Could not attach desktop window procedure.");
   Native.DragAcceptFiles(hwnd,true);
   Native.GetCursorPos(out Native.Point cursor);seatX=double.IsNaN(pet.settings.X)?cursor.X:pet.settings.X;seatY=double.IsNaN(pet.settings.Y)?cursor.Y:pet.settings.Y;
   if(double.IsNaN(pet.settings.X))seatX=Native.MonitorAt(seatX,seatY).Work.Right-160*Dpi;
   if(pet.RequestedPixels>0)size=Motion.Clamp(pet.RequestedPixels/Dpi,Motion.MinSize,Motion.MaxSize);visualSize=(float)size;
   mode=pet.settings.Free?SeatMode.Free:SeatMode.Taskbar;
   if(pet.InteractiveCheck&&!pet.WindowPreview){var monitor=Native.MonitorAt(seatX,seatY);seatX=(monitor.Work.Left+monitor.Work.Right)*.5;seatY=(monitor.Work.Top+monitor.Work.Bottom)*.5+size*Dpi*.3;mode=SeatMode.Free;}
   if(!pet.WindowPreview){
    largestMonitorScale=Native.MaximumMonitorScale();
    // Let SetWindowPos(SWP_SHOWWINDOW) send the real visibility transition.
    // Setting WS_VISIBLE directly can leave a hidden-start Unity swapchain occluded.
    Native.SetWindowLong(hwnd,-16,unchecked((int)0x80000000));
    Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x80000|0x80|0x08000000);
    if(pet.InteractiveCheck)Native.SetWindowLong(hwnd,-20,(Native.GetWindowLong(hwnd,-20)&~0x08000080)|0x40000);
    Native.SetWindowPos(hwnd,IntPtr.Zero,0,0,0,0,0x1|0x2|0x4|0x10|0x20);
    ApplyTransparency();
    if(mode==SeatMode.Free)ClampFree();else Dock(false);
    mouseInput=new DesktopMouseInput(HandleGlobalMouse,hwnd);
   }
   if(!pet.TestMode){
    AddTray();taskbarMessage=Native.RegisterWindowMessage("TaskbarCreated");
    if(Native.RegisterHotKey(hwnd,0x4D55,0x4003,0x33))hotkey=0x4D55;
    else if(Native.RegisterHotKey(hwnd,0x4D56,0x4007,0x33)){hotkey=0x4D56;Program.Log("Ctrl+Alt+3 is occupied; desktop cc v4 recovery uses Ctrl+Alt+Shift+3.");}
   }
   initialized=true;Place();
   if(pet.Benchmark&&Array.IndexOf(Environment.GetCommandLineArgs(),"--foreground-benchmark")>=0){Native.ShowWindow(hwnd,9);Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)&~0x08000020);Native.SetForegroundWindow(hwnd);}
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--menu")>=0)OpenMenu();
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--codex-panel")>=0){OpenMenu();menu.OpenAssistant();}
   UnityEngine.Debug.Log("DESKTOP_READY transparent="+(!pet.WindowPreview)+" mouseHook="+(mouseInput!=null&&mouseInput.Installed)+" inputThread="+(mouseInput==null?0:mouseInput.ThreadId)+" renderThread="+DesktopMouseInput.GetCurrentThreadId()+" tray="+trayAdded+" hotkey="+hotkey);
  }
  void Update(){
   if(closing)return;if(Screen.fullScreenMode!=FullScreenMode.Windowed){Screen.fullScreenMode=FullScreenMode.Windowed;return;}if(!initialized){Initialize();return;}
   while(pending.TryDequeue(out var action)){try{action();}catch(Exception e){UnityEngine.Debug.LogException(e);}}
   // EndOfFrame still precedes Present. Reveal only on a later Update after two
   // matching-size composite frames have been submitted, with alpha still zero.
   if(RevealPending&&!pet.CharacterHidden&&composedCount>=2&&composedFrame<Time.frameCount&&Screen.width==windowBounds.Width&&Screen.height==windowBounds.Height){RevealPending=false;revealedAt=pet.Now;ApplyTransparency();}
   if(pet.CharacterHidden){ReadPointer(out var hiddenPointer);return;}
   if(Math.Abs(visualSize-size)>.02){visualSize=Mathf.SmoothDamp(visualSize,(float)size,ref sizeVelocity,.11f,10000,Mathf.Min(Time.unscaledDeltaTime,.05f));Place();}
   else visualSize=(float)size;
   if(pet.WindowPreview){ReadPointer(out var previewPointer);Native.GetWindowRect(hwnd,out windowBounds);petBounds=windowBounds;if(menu.IsOpen)CalculateMenuBounds();return;}
   if(waitingClick&&!Pressed&&pet.Now>clickExpires){waitingClick=false;if(!menu.IsOpen&&!pet.settings.QuietMode)pet.PlayRandomInteraction();}
   Native.Point p=default(Native.Point);
   bool scripted=pet.Verify&&VerificationPointer.HasValue;
   if(Pressed&&(scripted||Native.GetCursorPos(out p))){
    if(scripted)p=VerificationPointer.Value;
    double dx=p.X-down.X,dy=p.Y-down.Y,threshold=5*Dpi;
    if(!dragging&&dx*dx+dy*dy>threshold*threshold){
     if(!pet.settings.LockPosition){pet.BeginDrag();seatX=downX;seatY=downY;}
     dragging=true;if(Dragging&&!pet.settings.QuietMode)pet.Voice.Play(VoiceCue.Drag);
    }
    if(Dragging){
     mode=SeatMode.Free;attached=IntPtr.Zero;landingFrom=Vector2.zero;
     var step=new Vector2(p.X-dragPointer.X,p.Y-dragPointer.Y);
     seatX+=step.x;seatY+=step.y;dragPointer=p;
     float dt=Mathf.Max(.001f,Time.unscaledDeltaTime);
     dragVelocity=Vector2.Lerp(dragVelocity,step/((float)Dpi*dt),1-Mathf.Exp(-18*dt));
     if(Grab==GrabKind.Body)Place();
    }
   }
   if(Pressed&&!scripted&&(Native.GetAsyncKeyState(1)&0x8000)==0)EndPress();
   if(!Dragging)dragVelocity=Vector2.Lerp(dragVelocity,Vector2.zero,1-Mathf.Exp(-18*Time.unscaledDeltaTime));
   if(pet.Now-lastFollow>.06){lastFollow=pet.Now;Follow();}
   ReadPointer(out Native.Point cursor);
   if(PassivePopup&&!Pressed&&Native.GetCapture()==hwnd&&
    Native.GetAsyncKeyState(1)>=0&&Native.GetAsyncKeyState(2)>=0&&Native.GetAsyncKeyState(4)>=0)Native.ReleaseCapture();
   // The popup and character keep independent hit regions even between render frames.
   UpdatePointerStyle(cursor);
   bool taskbarHover=OnTaskbar&&PointerAvailable&&dockedTaskbarStrip.Contains(cursor.X,cursor.Y);
   if(pet.Now-lastOrder>=(taskbarHover?.015:.25)){
    lastOrder=pet.Now;Native.MaintainWindowOrder(hwnd);
   }
  }
  void ReadPointer(out Native.Point point){PointerAvailable=Native.GetCursorPos(out point);if(PointerAvailable)PointerPosition=new Vector2(point.X,point.Y);}
  IntPtr WindowMessage(IntPtr h,uint msg,IntPtr w,IntPtr l){
   try{
    if(msg==Native.DropFilesMessage){
     try{
      var target=menu.FileDropArea;
      if(target!=null && Native.DragQueryPoint(w,out var point) && target.Bounds.Contains(point.X,point.Y)){
       var paths=Native.DroppedPaths(w);
       pending.Enqueue(()=>menu.ReceiveDroppedFiles(target,paths));
      }
     }catch(Exception e){Program.Log("File drop: "+e.Message);}
     finally{Native.DragFinish(w);}
     return IntPtr.Zero;
    }
    if((msg==0x104||msg==0x105||msg==0x106)&&w.ToInt32()==13)return IntPtr.Zero; // Alt+Enter never changes a desktop pet's display mode.
    if(msg==0x10){pending.Enqueue(pet.RequestExit);return IntPtr.Zero;}
    if((pet.Benchmark||VerificationClickThrough)&&msg==0x84)return new IntPtr(-1);
    if(msg==taskbarMessage&&taskbarMessage!=0){pending.Enqueue(AddTray);}
    if(msg==SingleInstance.RecoverMessage){pending.Enqueue(Recover);return IntPtr.Zero;}
    if(msg==0x8005){int kind=(int)(l.ToInt64()&0xffff);if(kind==0x203)pending.Enqueue(Recover);if(kind==0x205||kind==0x7b)pending.Enqueue(OpenMenu);return IntPtr.Zero;}
    if(msg==0x312&&(w.ToInt32()==0x4D55||w.ToInt32()==0x4D56)){pending.Enqueue(Recover);return IntPtr.Zero;}
    if(msg==0x100&&w.ToInt32()==27&&menu.IsOpen){
     if(menu.MentionMenuOpen)pending.Enqueue(menu.DismissMentionMenu);else pending.Enqueue(CloseMenu);
     return IntPtr.Zero;
    }
    if(!pet.WindowPreview){
     if(msg==0x14)return new IntPtr(1); // Do not erase the transparent surface with a window brush.
     if(msg==0x31E){pending.Enqueue(ApplyTransparency);}
     // Explicitly activate an opened menu without eating its first click. Unity's
     // player procedure was created while the pet was a no-activate window.
     if(msg==0x21)return new IntPtr(menu.IsOpen&&!PassivePopup?1:3);
     if(msg==0x84&&!Pressed){long pack=l.ToInt64();int x=(short)(pack&0xffff),y=(short)((pack>>16)&0xffff);if(!AcceptsPointer(x,y))return new IntPtr(-1);}
     if(msg==0x201||msg==0x203){
      long packed=l.ToInt64();
      var point=new Native.Point((short)(packed&0xffff),(short)((packed>>16)&0xffff));
      if(!ClientToScreen(h,ref point))Native.GetCursorPos(out point);
      bool outsideBubble=PassivePopup&&!menuBounds.Contains(point.X,point.Y)&&HitScreen(point.X,point.Y);
      if(!menu.IsOpen||outsideBubble){
       if(msg==0x203){pending.Enqueue(OpenAssistantFromPet);return IntPtr.Zero;}
       uint when=GetMessageTime();
       pending.Enqueue(()=>{if(outsideBubble)CloseMenu();BeginPress(point,when);});
       return IntPtr.Zero;
      }
      if(msg==0x201&&!PassivePopup&&InsideMenu(point.X,point.Y))FocusMenuInput();
     }
     if(msg==0x202&&!menu.IsOpen){pending.Enqueue(EndPress);return IntPtr.Zero;}
    if(msg==0x205&&(!menu.IsOpen||menu.Talking||menu.IsCodexNotice)){pending.Enqueue(OpenMenu);return IntPtr.Zero;}
     // The player positions its window in physical desktop pixels. Applying
     // Windows' suggested DPI rectangle would briefly scale and move the last image.
     if(msg==0x2E0){pending.Enqueue(RefreshMonitorLayout);return IntPtr.Zero;}
     if(msg==0x7E||msg==0x1A)pending.Enqueue(RefreshMonitorLayout);
    }else if(msg==0x205&&!pet.Catalog){pending.Enqueue(OpenMenu);}
   }catch(Exception e){Program.Log("Window event: "+e.Message);}
   return Native.CallWindowProc(oldProc,h,msg,w,l);
  }
  void ApplyTransparency(){
   bool directGlass=pet.TestMode&&Array.IndexOf(Environment.GetCommandLineArgs(),"--direct-glass")>=0;
   if(directGlass)Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)&~0x80000);
   else if(!Native.SetLayeredWindowAttributes(hwnd,0,(byte)(RevealPending||pet.CharacterHidden?0:255),2))throw new InvalidOperationException("Desktop alpha setup failed.");
   var margins=new Native.GlassMargins{Left=-1,Right=-1,Top=-1,Bottom=-1};
   int result=Native.DwmExtendFrameIntoClientArea(hwnd,ref margins);
   if(result<0)Marshal.ThrowExceptionForHR(result);
  }
  bool HandleGlobalMouse(int kind,Native.MouseInfo info){
   if(pet.Verify||pet.Benchmark)return false;
   try{if(!closing){
    if(menu.IsOpen&&!PassivePopup&&!menu.ExpandedWorkspace&&!menu.PickingCodexFile&&(kind==0x201||kind==0x204||kind==0x207)&&!InsideMenu(info.Position.X,info.Position.Y)){
     if(kind==0x201&&menu.FileDropArea!=null){
      var origin=info.Position;
      pending.Enqueue(()=>{if(!Native.IsExplorerAt(origin))CloseMenu();});
     }else pending.Enqueue(CloseMenu);
    }
    if(kind==0x20A&&ScrollMenuAt(info.Position,(short)(info.Data>>16)))return true;
    if(kind==0x20A&&!Pressed&&!menu.IsOpen&&HitScreen(info.Position.X,info.Position.Y)){
     int delta=(short)(info.Data>>16);bool shift=(Native.GetAsyncKeyState(16)&0x8000)!=0;pending.Enqueue(()=>Wheel(delta,shift));return true;
    }
   }}catch(Exception e){pending.Enqueue(()=>Program.Log("Mouse event: "+e.Message));}
   return false;
  }
  readonly PopupWindowRegion popupRegion=new PopupWindowRegion();
  Native.Rect renderedPet;
  const int CleanPresents=3;
  int closedPanelFrames;
  internal void CapturePopupFrame(RenderTexture frame){
   if(hwnd==IntPtr.Zero||pet.WindowPreview||pet.CharacterHidden)return;
   renderedPet=PopupWindowRegion.Local(petBounds,windowBounds);
   if(!menu.IsOpen&&!popupRegion.Applied)return;
   var figure=popupRegion.ReadShape(frame);
   if(menu.IsOpen&&figure.width>0){
    var rendered=FigureBounds(figure);
    if(SeatPlanner.Overlaps(menuBounds,rendered)){
     if(menu.ExpandedWorkspace)IncludeExpandedFigure(rendered);
     else CalculateMenuBounds(rendered);
    }
   }
   portraitBounds=PortraitBounds;
   popupRegion.RememberFrame(renderedPet,menu.IsOpen?PopupWindowRegion.Local(menuBounds,windowBounds):default(Native.Rect), PopupWindowRegion.Local(portraitBounds,windowBounds));
   popupRegion.Update(hwnd,windowBounds,petBounds,menu.IsOpen?menuBounds:default(Native.Rect),true,portraitBounds);
   if(!menu.IsOpen)closedPanelFrames++;
  }
  bool PassivePopup => menu.Talking||menu.IsCodexNotice;
  void UpdatePointerStyle(Native.Point cursor){
   bool next=!measureOpaqueInput&&(pet.Benchmark||VerificationClickThrough||(!popupRegion.Applied&&!Pressed&&!AcceptsPointer(cursor.X,cursor.Y)));
   if(next==pass)return;
   int ex=Native.GetWindowLong(hwnd,-20);Native.SetWindowLong(hwnd,-20,next?ex|0x20:ex&~0x20);pass=next;
  }
  bool AcceptsPointer(int x,int y){return (menu.IsOpen&&InsideMenu(x,y))||HitScreen(x,y);}
  internal bool HitScreen(int x,int y){return petBounds.Width>0&&pet.Hit((x-petBounds.Left)/(double)petBounds.Width,(y-petBounds.Top)/(double)petBounds.Height);}
  internal bool ScrollMenuAt(Native.Point point,int delta){if(!menu.IsOpen||!menuBounds.Contains(point.X,point.Y))return false;pending.Enqueue(()=>menu.ScrollBy(-delta/120f*54));return true;}
  void OpenAssistantFromPet(){
   if(pet.Motion2.IsExiting)return;
   if(Pressed){Pressed=false;dragging=false;pet.FinishDrop();Native.ReleaseCapture();}
   waitingClick=secondClick=false;
   OpenMenu();menu.OpenAssistant();
  }
  internal void BeginPress(Native.Point point,uint when){if(Pressed||menu.IsOpen||pet.SwitchingCharacter)return;pet.CancelRoaming(keepArrivalPose:true);if(pet.Motion2.IsExiting)return;
   down=dragPointer=point;pressTime=when;heldPalmRotation=null;
   secondClick=waitingClick&&unchecked(when-firstDownAt)<=GetDoubleClickTime()&&Math.Abs(down.X-firstClick.X)<=Math.Max(1,GetSystemMetrics(36)/2)&&Math.Abs(down.Y-firstClick.Y)<=Math.Max(1,GetSystemMetrics(37)/2);
   if(waitingClick&&!secondClick&&!pet.settings.QuietMode)pet.PlayRandomInteraction();
   waitingClick=false;Grab=pet.PickGrab(down.X,down.Y);var landing=LandingOffset;downX=seatX+landing.x;downY=seatY+landing.y;grabScale=PictureScale(Dpi);Pressed=true;dragging=false;if(!VerificationPointer.HasValue)Native.SetCapture(hwnd);if(pet.InteractiveCheck)Debug.Log("INPUT_PRESS grab="+Grab+" x="+seatX+" y="+seatY);}
  internal void EndPress(){if(!Pressed)return;bool moved=dragging;Pressed=false;dragging=false;if(!VerificationPointer.HasValue)Native.ReleaseCapture();if(moved){
    rescaleStarted=pet.Now;
    if(!pet.settings.LockPosition){
     if(VerificationPointer.HasValue)Snap(VerificationPointer);
     else if(Native.GetCursorPos(out var releasePoint))Snap(releasePoint);
     else Snap();
    }
    pet.FinishDrop();SavePosition();
   }else if(secondClick){OpenAssistantFromPet();}
   else{firstClick=down;firstDownAt=pressTime;waitingClick=true;clickExpires=pet.Now+GetDoubleClickTime()/1000.0;}
   secondClick=false;pet.RestartTimers();if(pet.InteractiveCheck)Debug.Log("INPUT_RELEASE moved="+moved+" x="+seatX+" y="+seatY);}
  internal void Wheel(int delta,bool shift){if(shift){if(pet.settings.LockPosition)return;lift=Motion.Clamp(lift+Math.Sign(delta)*5,0,240);Follow();SavePosition();}else Resize(size*Math.Pow(1.1,delta/120.0));}
  internal void Resize(double value){size=Motion.Clamp(value,Motion.MinSize,Motion.MaxSize);pet.settings.Size=size;Follow();SavePosition();pet.RestartTimers();if(menu.IsOpen)ArrangeMenu();if(pet.InteractiveCheck)Debug.Log("INPUT_RESIZE size="+size);}
  internal void MoveSeat(double x,double y){landingFrom=Vector2.zero;seatX=x;seatY=y;mode=SeatMode.Free;attached=IntPtr.Zero;pet.LeaveAutomaticSeat(pet.Now);ClampFree();Place();SavePosition();}
  bool IsNewLocation(double x,double y,Vector2 origin,double pixels){
   return Math.Abs(x-origin.x)>=Math.Max(80,pixels*.4)||Math.Abs(y-origin.y)>=30;
  }
  internal bool MovedFrom(Vector2 origin)=>OnTaskbar?IsNewTaskbarLocation(seatX,seatY,origin,Native.MonitorAt(seatX,seatY),size*Dpi):IsNewLocation(seatX,seatY,origin,size*Dpi);
  static bool IsNewTaskbarLocation(double x,double y,Vector2 origin,Native.MonitorInfo monitor,double pixels){
   return Math.Abs(x-origin.x)>=SeatPlanner.TaskbarMoveDistance(monitor,pixels)||Math.Abs(y-origin.y)>=30;
  }
  System.Collections.Generic.List<SeatLocation> NewWindowSeats(Native.MonitorInfo monitor,double pixels){
   var choices=SeatPlanner.Collect(Native.Windows(hwnd),monitor,pixels,false);
   var origin=SeatPosition;choices.RemoveAll(p=>!IsNewLocation(p.X,p.Y,origin,pixels));
   return choices;
  }
  internal bool TryFindRelocation(out SeatLocation location){
   location=null;if(pet.WindowPreview)return false;
   var monitor=Native.MonitorAt(seatX,seatY);double pixels=size*Dpi;
   var windows=NewWindowSeats(monitor,pixels);
   location=windows.Count>0?windows[relocationRandom.Next(windows.Count)]:SeatPlanner.RandomTaskbarSeat(monitor,pixels,seatX,seatY,relocationRandom);
   return location!=null;
  }
  internal bool TryApplyRelocation(SeatLocation requested){
   if(requested==null)return false;
   var monitor=Native.MonitorAt(seatX,seatY);double pixels=size*Dpi;var origin=SeatPosition;
   SeatLocation selected;
   if(requested.Taskbar){
    if(NewWindowSeats(monitor,pixels).Count>0)return false;
    selected=SeatPlanner.TaskbarSeat(monitor,pixels,requested.Ratio);
   }else{
    // Revalidate the chosen point before considering a different place on the same window.
    var all=SeatPlanner.Collect(Native.Windows(hwnd),monitor,pixels,false);
    selected=null;double distance=double.MaxValue;
    foreach(var candidate in all){
     if(candidate.Window!=requested.Window)continue;
     double d=Math.Abs(candidate.Ratio-requested.Ratio);
     if(d<distance){distance=d;selected=candidate;}
    }
   }
   if(selected==null)return false;
   if(!(selected.Taskbar?IsNewTaskbarLocation(selected.X,selected.Y,origin,monitor,pixels):IsNewLocation(selected.X,selected.Y,origin,pixels)))return false;
   lift=0;seatX=selected.X;seatY=selected.Y;attached=selected.Window;windowRatio=selected.Ratio;mode=selected.Taskbar?SeatMode.Taskbar:SeatMode.Window;
   Follow();SavePosition();return IsAtSeat(selected)&&MovedFrom(origin);
  }
  internal void RecordComposedFrame(){if(!RevealPending)return;if(Screen.width!=windowBounds.Width||Screen.height!=windowBounds.Height){composedCount=0;return;}if(composedFrame==Time.frameCount)return;composedCount=composedFrame==Time.frameCount-1?composedCount+1:1;composedFrame=Time.frameCount;}
  internal void SetCharacterVisible(bool visible){if(hwnd==IntPtr.Zero)return;if(pet.WindowPreview){Native.ShowWindow(hwnd,visible?4:0);return;}RevealPending=visible;composedFrame=-1;composedCount=0;ApplyTransparency();if(visible){Place();Native.ShowWindow(hwnd,4);}else Native.ShowWindow(hwnd,0);}
  internal void Snap(){Snap(null);}
  internal void Snap(Native.Point? releasePoint){
   var monitor=Native.MonitorAt(seatX,seatY);double dpi=Dpi;
   // During C1/C2 the visible feet can be far above the standing support origin.
   // Prefer an exposed window near either point before the broad taskbar fallback.
   double feet=VisibleFootY;
   var windows=Native.Windows(hwnd);
   var surface=Native.FindSeat(windows,seatX,seatY,WindowSnapRadius,size*dpi*.42,feet);
   // A head/body grab commonly releases the pointer on the title edge while
   // the feet are well below it. Honor that explicit drop target as a fallback.
   if(surface==null&&releasePoint.HasValue)surface=Native.FindSeat(windows,releasePoint.Value.X,releasePoint.Value.Y,WindowSnapRadius,size*dpi*.42);
   if(surface!=null){attached=surface.Handle;windowRatio=Motion.Clamp((seatX-surface.Bounds.Left)/surface.Bounds.Width,.05,.95);mode=SeatMode.Window;lift=0;Follow(true);}
   else if(Math.Abs(seatY-(monitor.Work.Bottom-lift*dpi))<=52*dpi||seatY>=monitor.Work.Bottom){Dock(false);}
   else{mode=SeatMode.Free;ClampFree();Place();}
   pet.LeaveAutomaticSeat(pet.Now);
   if(pet.InteractiveCheck)Debug.Log("INPUT_DOCK mode="+mode+" footY="+feet+" seatY="+seatY+" window="+attached);
  }
  internal void Dock(bool reset){
   mode=SeatMode.Taskbar;attached=IntPtr.Zero;landingFrom=Vector2.zero;
   if(reset){Native.GetCursorPos(out Native.Point p);var monitor=Native.MonitorAt(p.X,p.Y);seatX=monitor.Work.Right-160*Native.ScaleAt(p.X,p.Y);seatY=monitor.Work.Bottom-1;lift=0;}
   Follow();pet.LeaveAutomaticSeat(pet.Now);SavePosition();
  }
  internal void Follow(){Follow(false);}
  void Follow(bool settle){
   if(Pressed||closing||hwnd==IntPtr.Zero)return;
   var landing=LandingOffset;double drawnX=seatX+landing.x,drawnY=seatY+landing.y;
   var monitor=Native.MonitorAt(seatX,seatY);double dpi=Dpi;
   if(mode==SeatMode.Window){
    if(!Native.Usable(attached,hwnd,out Native.Rect rect)){Dock(false);return;}
    double x=rect.Left+rect.Width*windowRatio;var host=Native.MonitorAt(x,rect.Top);dpi=Native.ScaleAt(x,rect.Top);
    if(rect.Top-host.Monitor.Top<size*dpi*.42){seatX=x;Dock(false);return;}
    seatX=x;seatY=rect.Top-lift*dpi;
   }else if(mode==SeatMode.Taskbar){
    dockedTaskbarStrip=monitor.Monitor;dockedTaskbarStrip.Top=monitor.Work.Bottom;
    seatX=Motion.Clamp(seatX,monitor.Work.Left+size*dpi*.35,monitor.Work.Right-size*dpi*.28);seatY=monitor.Work.Bottom-lift*dpi;
   }
   else ClampFree();
   if(settle){landingFrom=new Vector2((float)(drawnX-seatX),(float)(drawnY-seatY));landingStarted=pet.Now;}
   Place();
  }
  void ClampFree(){var m=Native.MonitorAt(seatX,seatY);double px=size*Dpi;seatX=Motion.Clamp(seatX,m.Monitor.Left+px*.48,m.Monitor.Right-px*.48);seatY=Motion.Clamp(seatY,m.Monitor.Top+px*(pet.AnchorY-.04),m.Monitor.Bottom-px*(1-pet.AnchorY));}
  internal void HoldPickupHand(GrabRegions rig){
   var camera=pet.modelCamera;
   var grip=camera.WorldToViewportPoint(rig.PickupPalm);
   if(PickupPlaced){
    // The settled window follows only pointer deltas. Let the arm maintain contact inside it.
    grip.x=(dragPointer.X-petBounds.Left)/(float)petBounds.Width;
    grip.y=1-(dragPointer.Y-petBounds.Top)/(float)petBounds.Height;
    rig.PlacePickupPalm(camera.ViewportToWorldPoint(grip),heldPalmRotation.Value);
    return;
   }
   float gripToSeatX=(float)(Math.Round(seatX)-petBounds.Left)-grip.x*petBounds.Width;
   float gripToSeatY=(float)(Math.Round(seatY)-petBounds.Top)-(1-grip.y)*petBounds.Height;
   float blend=pet.Motion2.BlendAmount;
   seatX=dragPointer.X+Mathf.Lerp((float)(downX-down.X),gripToSeatX,blend);
   seatY=dragPointer.Y+Mathf.Lerp((float)(downY-down.Y),gripToSeatY,blend);
   if(blend>=1){
    heldPalmRotation=rig.PalmRotation;
    seatX=Math.Round(seatX);seatY=Math.Round(seatY);
   }
   Place();
  }
  internal void Place(bool pictureBoundsOnly=false){
   if(hwnd==IntPtr.Zero||pet.WindowPreview||pet.CharacterHidden)return;
   double dpi=Dpi,pixels=visualSize*PictureScale(dpi);var landing=LandingOffset;double drawnX=seatX+landing.x,drawnY=seatY+landing.y;
   int seatPixelY=(int)Math.Round(drawnY);
   int x=(int)Math.Round(drawnX)-(int)Math.Round(pixels*pet.AnchorX),y=seatPixelY-(int)Math.Round(pixels*pet.RenderSpan*pet.AnchorY),height=(int)Math.Round(pixels*pet.RenderSpan),width=(int)Math.Round(pixels*1.4);
   petBounds=new Native.Rect{Left=x,Top=y,Right=x+width,Bottom=y+height};
   if(pictureBoundsOnly)return;
   // A desktop pet must not cover the monitor with a frame-limited fullscreen surface.
   // DWM alpha keeps the empty part of this small content window transparent when it resizes.
   // Keep the native swapchain stationary around the seat while the camera's
   // crop/anchor changes. Resizing/moving it at the end of C1/C2 used to present
   // the preceding frame in the new geometry for one DWM frame. The 3D target
   // still uses the smaller pose crop; these extra margins are only transparent.
   double surfaceScale=Math.Max(largestMonitorScale,dpi),surfacePixels=visualSize*surfaceScale;
   int surfaceX=(int)Math.Round(drawnX)-(int)Math.Round(surfacePixels*pet.AnchorX);
   windowBounds=new Native.Rect{Left=surfaceX,Right=surfaceX+(int)Math.Round(surfacePixels*1.4),
    Top=seatPixelY-(int)Math.Ceiling(surfacePixels*1.48),Bottom=seatPixelY+(int)Math.Ceiling(surfacePixels*.45)};
   // Opening a popup must not move the previous frame to a new native origin.
   windowBounds=MenuPlacement.WithPanelSpace(windowBounds,seatPixelY,surfaceScale);
   if(menu.ExpandedWorkspace){
    CalculateMenuBounds();
    int pad=(int)Math.Ceiling(24*dpi);
    windowBounds=new Native.Rect{Left=Math.Min(petBounds.Left,menuBounds.Left-pad),Top=Math.Min(petBounds.Top,menuBounds.Top-pad),
     Right=Math.Max(petBounds.Right,menuBounds.Right+pad),Bottom=Math.Max(petBounds.Bottom,menuBounds.Bottom+pad)};
   }else if(menu.IsOpen){
    if(wasExpanded)menuFigure=PopupWindowRegion.Local(CurrentFigureBounds,windowBounds);
    CalculateMenuBounds();
   }
   wasExpanded=menu.ExpandedWorkspace;
   bool sized=Native.GetWindowRect(hwnd,out Native.Rect current)&&current.Width==windowBounds.Width&&current.Height==windowBounds.Height;
   if(!sized||current.Left!=windowBounds.Left||current.Top!=windowBounds.Top){
    // A drag is a translation. Keep both the D3D buffers and the desktop z-order on a move.
    const uint noActivate=0x10,noOwnerOrder=0x200,noSize=0x1,noCopyBits=0x100,noOrder=0x4,show=0x40;
    uint flags=noActivate|noOwnerOrder|(sized?noSize:noCopyBits)|(RevealPending?show:noOrder);
    Native.SetWindowPos(hwnd,RevealPending?new IntPtr(-1):IntPtr.Zero,windowBounds.Left,windowBounds.Top,
     sized?0:windowBounds.Width,sized?0:windowBounds.Height,flags);
   }
   bool hadRegion=popupRegion.Applied;
   if(menu.IsOpen)closedPanelFrames=0;
   // Include the picture already on screen when the panel opens, as well as
   // the next camera frame captured in LateUpdate.
   if(menu.IsOpen&&!hadRegion&&pet.Picture!=null&&renderedPet.Width>0){
    popupRegion.ReadShape(pet.Picture);
    popupRegion.RememberFrame(renderedPet,default(Native.Rect));
   }
   // Stop drawing the panel now, and expose the full window only after
   // panel-free frames have replaced the previously displayed panels.
   bool keepBody=hadRegion&&closedPanelFrames<CleanPresents;
   portraitBounds=PortraitBounds;
   popupRegion.Update(hwnd,windowBounds,petBounds,menu.IsOpen?menuBounds:default(Native.Rect),menu.IsOpen||keepBody,portraitBounds);
   if(hadRegion!=popupRegion.Applied&&Native.GetCursorPos(out var cursor))UpdatePointerStyle(cursor);
  }
  internal void ShowFullLegs(){var mon=Native.MonitorAt(seatX,seatY);lift=Math.Max(0,size*.32-(mon.Monitor.Bottom-mon.Work.Bottom)/Dpi+4);Dock(false);}
  internal void Align(){lift=0;Follow();SavePosition();}
  internal void Recover(){pet.CancelRoaming();CloseMenu();size=Motion.DefaultSize;pet.settings.Size=size;Native.ShowWindow(hwnd,5);Dock(true);}
  internal void OpenMenu(){Native.GetCursorPos(out var anchor);OpenMenuAt(anchor);}
  internal void FocusMenuInput(){
   if(!menu.IsOpen||hwnd==IntPtr.Zero)return;
   int ex=Native.GetWindowLong(hwnd,-20);Native.SetWindowLong(hwnd,-20,ex&~0x08000020);pass=false;
   if(!pet.Verify){if(Native.GetForegroundWindow()!=hwnd)Native.SetForegroundWindow(hwnd);Native.SetFocus(hwnd);}
  }
  internal void PlaceConversation(){menuFigure=PopupWindowRegion.Local(CurrentFigureBounds,windowBounds);ArrangeMenu();}
  internal void OpenMenuAt(Native.Point anchor){waitingClick=false;if(pet.Catalog||pet.Benchmark)return;if(menu.Talking||menu.IsCodexNotice)CloseMenu();if(menu.IsOpen){FocusMenuInput();return;}pet.CancelRoaming();menuFigure=PopupWindowRegion.Local(CurrentFigureBounds,windowBounds);menu.Open();FocusMenuInput();ArrangeMenu();}
  Native.Rect FigureBounds(UnityEngine.Rect view){return new Native.Rect{Left=petBounds.Left+(int)(petBounds.Width*view.xMin),Top=petBounds.Top+(int)(petBounds.Height*view.yMin),Right=petBounds.Left+(int)Math.Ceiling(petBounds.Width*view.xMax),Bottom=petBounds.Top+(int)Math.Ceiling(petBounds.Height*view.yMax)};}
  void CalculateMenuBounds(){CalculateMenuBounds(CurrentFigureBounds);}
  bool wasExpanded;
  Native.Rect expandedFigure;
  double expandedSeatX,expandedSeatY;
  void IncludeExpandedFigure(Native.Rect figure){
   expandedFigure.Left=Math.Min(expandedFigure.Left,figure.Left);expandedFigure.Top=Math.Min(expandedFigure.Top,figure.Top);
   expandedFigure.Right=Math.Max(expandedFigure.Right,figure.Right);expandedFigure.Bottom=Math.Max(expandedFigure.Bottom,figure.Bottom);
  }
  internal float ExpandedLogicalWidth {get;private set;}=820;
  void CalculateMenuBounds(Native.Rect currentFigure){
   if(menu.ExpandedWorkspace){
    var work=Native.MonitorAt(seatX,seatY).Work;
    if(pet.WindowPreview)work=new Native.Rect{Left=windowBounds.Left,Top=windowBounds.Top,Right=windowBounds.Left+Screen.width,Bottom=windowBounds.Top+Screen.height};
    double density=Dpi;
    if(!wasExpanded||Math.Abs(seatX-expandedSeatX)>2*density||Math.Abs(seatY-expandedSeatY)>2*density){
     expandedFigure=currentFigure;expandedSeatX=seatX;expandedSeatY=seatY;
    }else if(SeatPlanner.Overlaps(menuBounds,currentFigure))IncludeExpandedFigure(currentFigure);
    menuBounds=MenuPlacement.ExpandedBeside(work,expandedFigure,density);
    // Reflow before reducing fonts. Even a narrow monitor keeps every toolbar reachable.
    double scale=Math.Min(density,Math.Min(menuBounds.Width/560.0,menuBounds.Height/475.0));
    ExpandedLogicalWidth=(float)(menuBounds.Width/Math.Max(.01,scale));
    return;
   }
   // Keep the opening anchor while hair and gaze move within the small gap.
   // Grow it only if the current figure would actually touch the menu. Unconditional
   // alpha-bound growth made a one-pixel hair change move the whole settings panel.
   var mon=Native.MonitorAt(seatX,seatY);double dpi=Math.Min(Dpi,Math.Min((mon.Work.Width-16)/menu.Width,(mon.Work.Height-16)/(menu.IsChatWorkspace?menu.Height:180.0)));
   var area=new Native.Rect{Left=Math.Max(windowBounds.Left,mon.Work.Left),Top=Math.Max(windowBounds.Top,mon.Work.Top),Right=Math.Min(windowBounds.Right,mon.Work.Right),Bottom=Math.Min(windowBounds.Bottom,mon.Work.Bottom)};
   // Leave space on the monitor before the menu opens so toggling the
   // portraits never shifts the current portrait or the character window.
   if(menu.PortraitSpace>0){
    double fit=Math.Min(dpi,Math.Max(0,area.Width-12*dpi)/(menu.Width+menu.PortraitSpace));
    area.Left+=(int)Math.Ceiling(menu.PortraitSpace*fit);
    dpi=fit;
   }
   menuBounds=MenuPlacement.Beside(area,MenuFigureBounds,(int)Math.Round(menu.Width*dpi),(int)Math.Round(menu.Height*dpi),(int)Math.Round(8*dpi),(int)Math.Round(6*dpi));
   if(SeatPlanner.Overlaps(menuBounds,currentFigure)){
    var latest=PopupWindowRegion.Local(currentFigure,windowBounds);
    menuFigure.Left=Math.Min(menuFigure.Left,latest.Left);menuFigure.Top=Math.Min(menuFigure.Top,latest.Top);
    menuFigure.Right=Math.Max(menuFigure.Right,latest.Right);menuFigure.Bottom=Math.Max(menuFigure.Bottom,latest.Bottom);
    menuBounds=MenuPlacement.Beside(area,MenuFigureBounds,(int)Math.Round(menu.Width*dpi),(int)Math.Round(menu.Height*dpi),(int)Math.Round(8*dpi),(int)Math.Round(6*dpi));
   }
   if(pet.WindowPreview){Native.GetWindowRect(hwnd,out windowBounds);int width=Math.Min((int)(menu.Width*dpi),Screen.width);menuBounds=new Native.Rect{Left=windowBounds.Left+Screen.width-width,Top=windowBounds.Top,Right=windowBounds.Left+Screen.width,Bottom=windowBounds.Top+Math.Min((int)(menu.Height*dpi),Screen.height)};}
  }
  internal void ArrangeMenu(){CalculateMenuBounds();Place();}
  internal void CloseMenu(){if(!menu.IsOpen)return;bool chat=menu.Talking;menu.Close();if(!Pressed)Native.ReleaseCapture();if(!pet.WindowPreview&&!pet.InteractiveCheck)Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x08000000);if(!chat)pet.RestartTimers();Place();}
  void SavePosition(){pet.settings.Size=size;pet.settings.X=seatX;pet.settings.Y=seatY;pet.settings.Lift=lift;pet.settings.Free=mode==SeatMode.Free;pet.Save();}
  void AddTray(){
   if(icon==IntPtr.Zero)icon=Native.LoadImage(IntPtr.Zero,Path.Combine(Path.GetDirectoryName(Application.dataPath),"mint.ico"),1,0,0,0x10|0x40);
   if(icon!=IntPtr.Zero){Native.SendMessage(hwnd,0x80,IntPtr.Zero,icon);Native.SendMessage(hwnd,0x80,new IntPtr(1),icon);}
   tray=new Native.NotifyIconData{Size=(uint)Marshal.SizeOf<Native.NotifyIconData>(),Window=hwnd,Id=1,Flags=1|2|4,Callback=0x8005,Icon=icon,Tip="desktop cc v4 · 双击找回 / 右键菜单",Info="",InfoTitle=""};
   trayAdded=Native.Shell_NotifyIcon(0,ref tray);if(!trayAdded)Program.Log("Tray icon registration failed.");
  }
  void OnApplicationQuit(){Dispose();}
  void OnDestroy(){Dispose();}
  void Dispose(){
   if(closing)return;closing=true;if(pet!=null&&!pet.TestMode)SavePosition();
   mouseInput?.Dispose();popupRegion.Dispose();
   if(hotkey!=0)Native.UnregisterHotKey(hwnd,hotkey);
   if(trayAdded)Native.Shell_NotifyIcon(2,ref tray);
   if(oldProc!=IntPtr.Zero&&Native.IsWindow(hwnd)){Native.DragAcceptFiles(hwnd,false);Native.SetWindowLongPtr(hwnd,-4,oldProc);}
   if(icon!=IntPtr.Zero)Native.DestroyIcon(icon);
  }
 }
}
