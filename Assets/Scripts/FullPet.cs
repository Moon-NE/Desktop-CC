using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
namespace MintUnityFull {
 public sealed partial class FullPet:MonoBehaviour {
  public const string ReleaseVersion="4.2.1";
  internal static bool StartupMasked {get;private set;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
  static void MaskStartup(){
   // Normal Explorer launches are not SW_HIDE launches. Mask Unity's loading
   // surface before scene Awake, then hand it to the fresh-frame reveal gate.
   if(Application.isEditor)return;var args=Environment.GetCommandLineArgs();
   if(Array.IndexOf(args,"--window")>=0||Array.IndexOf(args,"--catalog")>=0)return;
   var window=Native.OwnWindow();if(window==IntPtr.Zero)return;
   Native.SetWindowLong(window,-20,Native.GetWindowLong(window,-20)|0x80000);
   StartupMasked=Native.SetLayeredWindowAttributes(window,0,0,2);
   Native.ShowWindow(window,0);UnityEngine.Debug.Log("DESKTOP_STARTUP_MASKED "+StartupMasked);
  }
  public GameObject model;public Camera modelCamera;public SkinnedMeshRenderer skin;public Texture2D avatar;
  public MotionLibraryV2 motionLibrary;
  public GameObject keqingModel;
  public MotionLibraryV2 keqingMotionLibrary;
  public Texture2D keqingAvatar;
  public GameObject lacrimosaModel;
  public MotionLibraryV2 lacrimosaMotionLibrary;
  public Texture2D lacrimosaAvatar;
  public GameObject columbinaModel;
  public MotionLibraryV2 columbinaMotionLibrary;
  public Texture2D columbinaAvatar;
  internal bool IsColumbina => Actor == "columbina";
  internal ColumbinaOutfit MoonOutfit {get; private set;}
  public GameObject dafeiyuModel;
  public MotionLibraryV2 dafeiyuMotionLibrary;
  public Texture2D dafeiyuAvatar;
  internal bool IsDafeiyu => Actor == "dafeiyu";
  internal DafeiyuOutfit FishOutfit {get;private set;}
  GameObject mintModel;
  Lazy<OriginalMintLook> original;
  internal OriginalMintLook OriginalLook => original.IsValueCreated ? original.Value : null;
  internal bool OriginalVisible => OriginalLook?.Visible == true;
  internal KeqingWardrobe KeqingOutfit {get;private set;}
  internal LacrimosaOutfit Outfit {get;private set;}
  internal string Actor { get; private set; } = "mint";
  internal bool IsLacrimosa => Actor == "lacrimosa";
  SkinnedMeshRenderer mintSkin;
  MotionLibraryV2 mintMotionLibrary;
  string switchTarget;
  int switchSeatPose;
  internal bool SwitchingCharacter => switchTarget!=null;
  internal bool CanSwitchCharacter => !SwitchingCharacter && (HasCharacter("keqing")||HasCharacter("lacrimosa"));
  internal bool HasCharacter(string id){
   if(id=="columbina")return columbinaModel&&columbinaMotionLibrary&&columbinaAvatar;
   if(id=="dafeiyu")return dafeiyuModel&&dafeiyuMotionLibrary&&dafeiyuAvatar;
   if(id=="keqing")return keqingModel&&keqingMotionLibrary&&keqingAvatar;
   if(id=="lacrimosa")return lacrimosaModel&&lacrimosaMotionLibrary&&lacrimosaAvatar;
   return id=="mint"&&mintModel&&mintMotionLibrary&&avatar;
  }
  internal Texture2D AvatarFor(string id) => id=="columbina"?columbinaAvatar:id=="dafeiyu"?dafeiyuAvatar:id=="lacrimosa"?lacrimosaAvatar:id=="keqing"?keqingAvatar:avatar;
  internal bool IsKeqing => Actor=="keqing";
  internal Texture2D CurrentAvatar => AvatarFor(Actor);
  // Archived v1 editor importer fields. The v2 scene uses motionLibrary.
  public AnimationClip[] clips;public Vector3[] cameraPositions;public Quaternion[] cameraRotations;
  public RenderTexture Picture {get;private set;}
  public MotionPlayerV2 Motion2 {get;private set;}
  public MouseGaze Gaze {get;private set;}
  public GrabRegions GrabRegions {get;private set;}
  internal Settings settings;internal DesktopShell desktop;internal PetMenu menu;
  internal PetVoice Voice {get;private set;}
  bool entryVoicePending;
  internal readonly ActionSchedule actionTimer=new ActionSchedule();
  internal RoamingController Roaming {get;private set;}
  internal bool CharacterHidden {get;private set;}
  internal MouseTouch Touch {get;private set;}
  int pictureFrame=-1,maskGeneration;
  readonly Stopwatch clock=new Stopwatch();
  RenderTexture maskTexture;
  readonly byte[] maskA=new byte[MaskW*MaskH],maskB=new byte[MaskW*MaskH];
  volatile byte[] maskAlpha;
  bool maskBusy;double lastMask=-1;int lastRevision,lastPose;
  internal Rect VisibleViewport {get;private set;}=new Rect(.3f,.08f,.4f,.84f);
  Material compositeMaterial;bool? lastSupport;SeatLocation automaticSeat;
  internal const int MaskW=512,MaskH=256;
  public bool TestMode {get;private set;}public bool WindowPreview {get;private set;}public bool Benchmark {get;private set;}
  public bool InteractiveCheck {get;private set;}
  internal bool Verify,Catalog;internal bool VerificationOwnsMotion;internal int RequestedPixels;internal int manualAsset=-1;internal float manualFrame;internal string manualMotion;
  public int TargetFps {get;private set;}=60;
  public double LastRigMs {get;private set;}public double LastPlacementMs {get;private set;}
  public double Now {get{return clock.Elapsed.TotalSeconds;}}
  public int Asset {get{if(Motion2==null)return 0;return Array.FindIndex(motionLibrary.clips,c=>c.name==Motion2.ClipName);}}
  public int Frame {get{return Motion2==null?0:(int)(Motion2.SampleTime*60);}}
  internal string Language {get{return settings.UiLanguage;}}
  internal bool Busy {get{return Motion2!=null&&Motion2.Busy;}}
  internal double AnchorX {get{return .7;}}
  internal double RenderSpan {get{return Motion2==null?1:Motion2.CanvasSpan;}}
  internal double AnchorY {get{return ((Motion2==null?.88:Motion2.AnchorY)+RenderSpan-1)/RenderSpan;}}
  float stopAfter=80;bool measureProduction;
  void Awake(){
   if(SingleInstance.IsSecondary){gameObject.SetActive(false);return;}
   var args=Environment.GetCommandLineArgs();Benchmark=Array.IndexOf(args,"--benchmark")>=0;Catalog=Array.IndexOf(args,"--catalog")>=0;Verify=Array.IndexOf(args,"--verify")>=0;
   InteractiveCheck=Array.IndexOf(args,"--interactive-check")>=0;TestMode=Benchmark||Catalog||Verify||InteractiveCheck||Array.IndexOf(args,"--codex-check")>=0;WindowPreview=Catalog||Array.IndexOf(args,"--window")>=0;
   // Unity can persist Alt+Enter/fullscreen across releases. A desktop pet must
   // always use its local window, regardless of that graphics preference.
   if(Screen.fullScreenMode!=FullScreenMode.Windowed)Screen.SetResolution(1024,512,FullScreenMode.Windowed);
   measureProduction=Array.IndexOf(args,"--measure-production")>=0;
   settings=TestMode?new Settings():Settings.Load();
   Voice=new PetVoice(this,!TestMode||Verify&&(Array.IndexOf(args,"--voice-only")>=0||Array.IndexOf(args,"--whale-only")>=0||Array.IndexOf(args,"--columbina-only")>=0));
   entryVoicePending=!TestMode;
   if(!TestMode)settings.Posture=settings.Free?0:settings.SupportedPosture;
   if(TestMode){settings.Character="mint";settings.ChatEnabled=false;settings.AutoActions=false;settings.AutoRelocate=false;settings.Posture=0;settings.Size=384;settings.UiLanguage="zh";}
   TargetFps=settings.FrameRate;
   for(int i=0;i<args.Length-1;i++){
    if(args[i]=="--fps"&&int.TryParse(args[i+1],out int fps))TargetFps=Mathf.Clamp(fps,15,60);
    if(args[i]=="--pose"&&int.TryParse(args[i+1],out int pose)){
     pose=Mathf.Clamp(pose,0,MotionLibraryV2.PoseCount-1);
     if(TestMode||WindowPreview||!MotionLibraryV2.IsAutomaticSeat(pose))settings.Posture=pose;
    }
    if(args[i]=="--seconds"&&float.TryParse(args[i+1],out float secs))stopAfter=Mathf.Clamp(secs,5,900);
    if(args[i]=="--size"&&int.TryParse(args[i+1],out int size))settings.Size=Motion.Clamp(size,Motion.MinSize,Motion.MaxSize);
    if(args[i]=="--pixels"&&int.TryParse(args[i+1],out int pixels))RequestedPixels=Mathf.Clamp(pixels,168,1600);
   }
   if(Benchmark&&Array.IndexOf(args,"--activity")>=0){settings.AutoActions=true;settings.AutoIntervalSeconds=3;}
   QualitySettings.vSyncCount=0;QualitySettings.antiAliasing=0;QualitySettings.shadows=ShadowQuality.Disable;
   if(Benchmark){int queued=Array.IndexOf(args,"--queued-frames");if(queued>=0&&queued+1<args.Length&&int.TryParse(args[queued+1],out int count))QualitySettings.maxQueuedFrames=Mathf.Clamp(count,-1,4);}
   if(Camera.main!=null){Camera.main.clearFlags=CameraClearFlags.SolidColor;Camera.main.backgroundColor=WindowPreview?new Color(.9f,.93f,.95f,1):Color.clear;Camera.main.allowHDR=false;Camera.main.allowMSAA=false;}
   Application.targetFrameRate=TargetFps;Application.runInBackground=true;
   clock.Start();actionTimer.Configure(settings.AutoActions,settings.AutoIntervalSeconds,Now);
   Picture=new RenderTexture(736,512,24,RenderTextureFormat.ARGB32){antiAliasing=1,name="Mint live render"};Picture.Create();ClearPicture();
   compositeMaterial=new Material(Resources.Load<Shader>("MintComposite"));
   modelCamera.targetTexture=Picture;modelCamera.orthographic=true;modelCamera.orthographicSize=1.05f;modelCamera.aspect=2;
   modelCamera.backgroundColor=Color.clear;modelCamera.clearFlags=CameraClearFlags.SolidColor;modelCamera.allowHDR=false;modelCamera.allowMSAA=false;modelCamera.enabled=false;
   desktop=GetComponent<DesktopShell>();menu=GetComponent<PetMenu>();
   mintModel=model;mintSkin=skin;mintMotionLibrary=motionLibrary;
   original=OriginalMintLook.Capture(model,skin);
   string actor=Array.IndexOf(args,"--columbina")>=0?"columbina":Array.IndexOf(args,"--dafeiyu")>=0?"dafeiyu":Array.IndexOf(args,"--lacrimosa")>=0?"lacrimosa":Array.IndexOf(args,"--keqing")>=0?"keqing":settings.Character;
   LoadCharacter(actor,!TestMode);
   Roaming=new RoamingController(this,desktop);
   Touch=new MouseTouch(this,desktop);
   maskTexture=new RenderTexture(MaskW,MaskH,0,RenderTextureFormat.ARGB32){filterMode=FilterMode.Point};maskTexture.Create();StartCoroutine(MaskLoop());
  }
  void LoadCharacter(string actor,bool enter){
   var previous=Motion2;
   if(!HasCharacter(actor))actor="mint";
   Actor=actor;
   model.SetActive(false);
   model=Actor=="mint"?mintModel:Instantiate(IsColumbina?columbinaModel:IsDafeiyu?dafeiyuModel:IsLacrimosa?lacrimosaModel:keqingModel,mintModel.transform.parent,false);
   motionLibrary=IsColumbina?columbinaMotionLibrary:IsDafeiyu?dafeiyuMotionLibrary:IsLacrimosa?lacrimosaMotionLibrary:IsKeqing?keqingMotionLibrary:mintMotionLibrary;
   skin=Actor=="mint"?mintSkin:model.GetComponentInChildren<SkinnedMeshRenderer>(true);
   model.SetActive(true);skin.updateWhenOffscreen=true;
   Gaze=new MouseGaze(model,skin);GrabRegions=new GrabRegions(model);
   int arrivalPose=SwitchingCharacter && automaticSeat!=null && desktop.IsAtSeat(automaticSeat) ? switchSeatPose : settings.Posture;
   Motion2=new MotionPlayerV2(model,skin,motionLibrary,arrivalPose,Now,enter,Gaze,modelCamera);
   Motion2.DisabledMotions=settings.DisabledMotions(Actor);
   if(previous!=null){if(!enter)Motion2.ResumeFrom(previous,Now);previous.Dispose();}
   MoonOutfit=model.GetComponent<ColumbinaOutfit>();
   if(MoonOutfit)MoonOutfit.Apply(settings);
   FishOutfit=model.GetComponent<DafeiyuOutfit>();
   if(FishOutfit)FishOutfit.Apply(settings);
   Outfit=IsLacrimosa?model.GetComponent<LacrimosaOutfit>():null;
   KeqingOutfit=IsKeqing?model.GetComponent<KeqingWardrobe>():null;
   if(KeqingOutfit)KeqingOutfit.Apply(settings);
   if(Outfit)Outfit.Apply(settings);
   ShowMintLook(Actor=="mint" && settings.MintOriginalLook);
   if(Actor=="mint")MintWardrobe.Apply(skin,settings);
   chatGestureActive=false;lastRevision=Motion2.Revision;lastPose=Motion2.Pose;
  }
  void ShowMintLook(bool selected){
   if(!selected){OriginalLook?.Show(false);return;}
   var look=original.Value;
   look.ApplyWardrobe(settings);
   look.Show(true);
  }
  internal void SetMintLook(bool original){
   if(Actor!="mint" || SwitchingCharacter || settings.MintOriginalLook==original)return;
   ShowMintLook(original);settings.MintOriginalLook=original;OriginalLook?.Sample(Motion2);
   maskGeneration++;maskAlpha=null;pictureFrame=-1;Save();
  }
  internal void CycleOutfit(OutfitPart part){
   if(Actor=="mint"&&settings.MintOriginalLook){
    switch(part){
    case OutfitPart.Top: settings.MintCapeOff=!settings.MintCapeOff;break;
    case OutfitPart.Skirt: settings.MintSkirtStage=(settings.MintSkirtStage+1)%3;break;
    case OutfitPart.Shoes: settings.MintBootTrimOff=!settings.MintBootTrimOff;break;
    default:return;
    }
    OriginalLook.ApplyWardrobe(settings);
   }else if(Actor=="mint"){
    if(part==OutfitPart.Top)settings.MintCoatOff=!settings.MintCoatOff;
    else if(part==OutfitPart.Shoes)settings.MintShoesOff=!settings.MintShoesOff;
    else return;
    MintWardrobe.Apply(skin,settings);
   }else if(MoonOutfit){
    MoonOutfit.Cycle(settings,part);
   }else if(FishOutfit){
    if(part==OutfitPart.Top)settings.FishSleeveStage=(settings.FishSleeveStage+1)%3;
    if(part==OutfitPart.Skirt)settings.FishSkirtStage=(settings.FishSkirtStage+1)%3;
    if(part==OutfitPart.Hosiery)settings.FishStockings=!settings.FishStockings;
    if(part==OutfitPart.Shoes)settings.FishShoesOff=!settings.FishShoesOff;
    FishOutfit.Apply(settings);
   }else if(KeqingOutfit){
    switch(part){
    case OutfitPart.Top: settings.KeqingTopStage=(settings.KeqingTopStage+1)%3;break;
    case OutfitPart.Skirt: settings.KeqingShortSkirt=!settings.KeqingShortSkirt;break;
    case OutfitPart.Shoes: settings.KeqingShoesOff=!settings.KeqingShoesOff;break;
    }
    KeqingOutfit.Apply(settings);
   }else if(Outfit){
    switch(part){
    case OutfitPart.Top: settings.CoatStage=(settings.CoatStage+1)%3;break;
    case OutfitPart.Skirt: settings.SkirtStage=(settings.SkirtStage+1)%4;break;
    case OutfitPart.Shoes: settings.ShoesOff=!settings.ShoesOff;break;
    }
    Outfit.Apply(settings);
   }else return;
   Voice.OutfitChanged(part);
   maskGeneration++;maskAlpha=null;pictureFrame=-1;Save();
  }
  internal void SwitchCharacter(){
   SelectCharacter(Actor=="mint"?"keqing":IsKeqing&&lacrimosaModel?"lacrimosa":IsLacrimosa&&dafeiyuModel?"dafeiyu":IsDafeiyu&&columbinaModel?"columbina":"mint");
  }
  internal void RequestCharacterSwitch(string next){
   if(next==Actor||!HasCharacter(next)||SwitchingCharacter||Motion2.IsExiting||CharacterHidden)return;
   CancelRoaming();
   Touch.Reset();
   entryVoicePending=false;
   switchSeatPose=Motion2.DesiredPose;
   switchTarget=next;
   Motion2.Exit(Now);
  }
  internal void SelectCharacter(string next,bool enter=false){
   if(next==Actor||!HasCharacter(next)||CharacterHidden)return;
   var oldModel=model;
   Touch.Reset();
   LoadCharacter(next,enter);
   if(oldModel!=mintModel)Destroy(oldModel);
   settings.Character=Actor;Save();
   Voice.Stop();Voice.Play(VoiceCue.Enter);entryVoicePending=false;
   maskGeneration++;maskAlpha=null;pictureFrame=-1;
   if(InteractiveCheck)UnityEngine.Debug.Log("CHARACTER_SWITCH "+Actor+" "+Motion2.ClipName);
  }
  void Update(){
   if(Motion2==null)return;double now=Now;
   UpdateIdleFrameRate(now);
   if(entryVoicePending&&desktop.Ready&&!desktop.RevealPending){entryVoicePending=false;Voice.Play(VoiceCue.Enter);}
   Voice.TryPendingCoatCue();
   if((Benchmark||measureProduction)&&now>=stopAfter){Application.Quit();return;}if(Catalog||manualAsset>=0||manualMotion!=null||Verify&&VerificationOwnsMotion)return;
   bool wasBusy=Busy;if(desktop.Ready&&!Roaming.Active)ApplySupportPolicy();Motion2.Tick(now,desktop.Dragging,desktop.Grab);
   if(SwitchingCharacter){
    if(Motion2.ExitFinished){SelectCharacter(switchTarget,true);RestartTimers();return;}
    if(Actor==switchTarget&&!Motion2.IsArriving)switchTarget=null;
   }
   if(PetVoice.StartsRest(lastPose,Motion2.Pose)&&!Roaming.Active&&!Motion2.IsExiting&&!Working&&!settings.QuietMode&&!desktop.Dragging&&!menu.IsOpen)Voice.Play(VoiceCue.Rest);
   lastPose=Motion2.Pose;
   if(Roaming.Tick(now))return;
   menu.CheckChat(now);
   if(Motion2.ExitFinished){Application.Quit();return;}
   if(wasBusy&&!Busy||lastRevision!=Motion2.Revision){
    if(!chatGestureActive)actionTimer.Restart(now);
    lastRevision=Motion2.Revision;
   }
   if(!Busy)chatGestureActive=false;
   if(Motion2.IsExiting||Working||settings.QuietMode||desktop.Pressed||menu.IsOpen||Busy)return;
   if(now>=menu.SitUntil&&actionTimer.IsDue(now))RunAutomaticBehavior(now);
  }
  internal void RunAutomaticBehavior(double now){
   if(!settings.AutoActions||Busy||Working||settings.QuietMode||desktop.Pressed||menu.IsOpen||Roaming.Active)return;
   if(desktop.CanRest){
    bool allowSpecialSeats=desktop.CurrentSupport()!=null;
    int next=MotionLibraryV2.DrawNextRestPose(Motion2.Pose,allowSpecialSeats,Motion2.DisabledMotions);
    if(next>=0)ChoosePose(next,true);
   }else Motion2.ChangeStandingIdle(now);
   actionTimer.Restart(now);
  }
  void LateUpdate(){
   if(Motion2==null||CharacterHidden)return;
   Touch.Tick(Now);
   long phaseStart=Stopwatch.GetTimestamp();
   if(manualMotion!=null)Motion2.SampleForTest(manualMotion,manualFrame/60,PoseForClip(manualMotion));
   else if(manualAsset>=0){string name=motionLibrary.clips[manualAsset].name;Motion2.SampleForTest(name,manualFrame/60,PoseForClip(name));}
   else if(!(Verify&&VerificationOwnsMotion))Motion2.Evaluate(Now,Time.unscaledDeltaTime,desktop.DragVelocity);
   LastRigMs=(Stopwatch.GetTimestamp()-phaseStart)*1000.0/Stopwatch.Frequency;phaseStart=Stopwatch.GetTimestamp();
   var displayedRig=OriginalVisible?OriginalLook.GrabRegions:GrabRegions;
   bool holdPalm=desktop.Dragging&&desktop.Grab==GrabKind.Head&&Motion2.ClipName=="C2"&&displayedRig.HasPickupHand;
   desktop.Place(pictureBoundsOnly:holdPalm&&!desktop.PickupPlaced);LastPlacementMs=(Stopwatch.GetTimestamp()-phaseStart)*1000.0/Stopwatch.Frequency;if(!Catalog&&desktop.PetBounds.Height>0)ResizePicture(desktop.PetBounds.Width,desktop.PetBounds.Height);else if(Catalog)ResizePicture(736,(int)(512*RenderSpan));
   UpdateCamera();UpdateMouseGaze(Time.unscaledDeltaTime);
   // Complete this pose's camera pass before IMGUI can sample a new render target.
   // The camera is manual so this replaces, rather than duplicates, its normal pass.
   OriginalLook?.Sample(Motion2);
   if(holdPalm)desktop.HoldPickupHand(displayedRig);
   modelCamera.Render();pictureFrame=Time.frameCount;desktop.CapturePopupFrame(Picture);
  }
  internal void UpdateMouseGaze(float dt){
   var bounds=desktop.PetBounds;
   ApplyMouseGaze(new Rect(bounds.Left,bounds.Top,bounds.Width,bounds.Height),desktop.PointerPosition,settings.MouseTracking&&desktop.Ready&&desktop.PointerAvailable&&!Motion2.IsExiting,dt);
  }
  internal void ApplyMouseGaze(Rect bounds,Vector2 pointer,bool enabled,float dt){
   Gaze.Restore();
   ApplySeatGaze();
   float seatWeight=Mathf.Max(Motion2.CrossSeatWeight,Motion2.WSeatWeight);
   bool wasTurned=Gaze.HeadAngles.sqrMagnitude>.0001f;
   Gaze.Apply(modelCamera,bounds,pointer,enabled,dt,Motion2.HeadFollowWeight,seatWeight);
   if(wasTurned||Gaze.HeadAngles.sqrMagnitude>.0001f){
    if(seatWeight>0)Motion2.Rig.RefreshCapsules();
    else Motion2.Rig.RefreshHeadClearance();
   }
  }
  internal void ApplyCrossSeatGaze()=>Motion2.FinishCrossSeat(modelCamera.transform.position);
  internal void ApplySeatGaze(){ApplyCrossSeatGaze();Motion2.FinishWSeat(modelCamera.transform.position);}
  internal void UpdateCamera(){
   float span=(float)RenderSpan,y=(Motion2.AnchorY*2-1)*1.05f+(span-1)*1.05f;
   var rotation=Motion2.CameraRotation;
   var up=rotation*Vector3.up;
   var center=Vector3.ProjectOnPlane(Vector3.right*.08f,up)+up*(y+Motion2.SupportProjection+(desktop.OnTaskbar?Motion2.TaskbarRestOffset:0));
   modelCamera.transform.SetPositionAndRotation(center-rotation*Vector3.forward*4,rotation);
   modelCamera.orthographicSize=1.05f*span;modelCamera.aspect=1.4f/span;
  }
  public static int PoseForClip(string name){
   int fitted=MotionLibraryV2.FittedPose(name);if(fitted>=0)return fitted;
   if(name==MotionLibraryV2.WSeatClip)return MotionLibraryV2.WSeatPose;
   if(name==MotionLibraryV2.FrontCrossSeatClip)return MotionLibraryV2.FrontCrossSeatPose;
   if(name==MotionLibraryV2.SideCrossSeatClip)return MotionLibraryV2.SideCrossSeatPose;
   if(name==MotionLibraryV2.FrontProneClip)return MotionLibraryV2.FrontPronePose;
   if(name==MotionLibraryV2.AngledProneClip)return MotionLibraryV2.AngledPronePose;
   if(name==MotionLibraryV2.RearProneClip)return MotionLibraryV2.RearPronePose;
   if(name.StartsWith("M_")&&int.TryParse(name.Substring(2),out int i)&&i>=0&&i<16)return i<8?3:4;
   if(name=="M_31")return 4;
   if(name=="M_00"||name=="M_30")return 3;
   if(name.StartsWith("M_"))return 5;
   return name=="B5"?2:name.StartsWith("B")||name=="D2"||name=="E2"?1:0;
  }
  int requestedSamples=-1;
  void ResizePicture(int width,int height){
   float scale=settings.GraphicsQuality==0?.7f:settings.GraphicsQuality==2?1.5f:1;
   int limit=settings.GraphicsQuality==0?1024:settings.GraphicsQuality==2?2048:1600;
   height=Mathf.Clamp(Mathf.CeilToInt(height*scale/32)*32,128,limit);width=Mathf.Clamp(Mathf.CeilToInt(width*scale/32)*32,128,limit);
   if(Picture.height==height&&Picture.width==width&&requestedSamples==settings.AntiAliasing&&Picture.IsCreated())return;
   requestedSamples=settings.AntiAliasing;
   var descriptor=new RenderTextureDescriptor(width,height,RenderTextureFormat.ARGB32,24){msaaSamples=Mathf.Max(1,settings.AntiAliasing),useMipMap=false,autoGenerateMips=false};
   descriptor.msaaSamples=SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
   if(Picture.height==height&&Picture.width==width&&Picture.antiAliasing==descriptor.msaaSamples&&Picture.IsCreated())return;
   var previous=Picture;Picture=new RenderTexture(descriptor){name="Mint live render",filterMode=FilterMode.Bilinear};Picture.Create();ClearPicture();pictureFrame=-1;modelCamera.allowMSAA=descriptor.msaaSamples>1;modelCamera.targetTexture=Picture;previous.Release();Destroy(previous);
  }
  void ClearPicture(){var active=RenderTexture.active;RenderTexture.active=Picture;GL.Clear(true,true,Color.clear);RenderTexture.active=active;}
  IEnumerator MaskLoop(){
   var end=new WaitForEndOfFrame();while(true){yield return end;if(maskBusy||Now-lastMask<(IsIdleRendering ? .13 : .05)||Catalog||CharacterHidden)continue;
    lastMask=Now;int generation=maskGeneration;var previous=RenderTexture.active;Graphics.Blit(Picture,maskTexture);RenderTexture.active=previous;maskBusy=true;
    AsyncGPUReadback.Request(maskTexture,0,TextureFormat.RGBA32,request=>{
     maskBusy=false;
     if(request.hasError||this==null||generation!=maskGeneration)return;
     var data=request.GetData<byte>();
     // The native mouse thread must never see a partially written silhouette.
     var next=maskAlpha==maskA?maskB:maskA;
     int minX=MaskW,minY=MaskH,maxX=-1,maxY=-1;
     for(int y=0;y<MaskH;y++){
      int left=MaskW,right=-1;
      for(int x=0,i=y*MaskW;x<MaskW;x++,i++){
       byte alpha=next[i]=data[4*i+3];
       if(alpha<20)continue;
       if(x<left)left=x;
       right=x;
      }
      if(right<0)continue;
      minX=Math.Min(minX,left);maxX=Math.Max(maxX,right);minY=Math.Min(minY,y);maxY=y;
     }
     maskAlpha=next;
     if(maxX>=minX&&maxY>=minY)VisibleViewport=Rect.MinMaxRect(minX/(float)MaskW,1-(maxY+1)/(float)MaskH,(maxX+1)/(float)MaskW,1-minY/(float)MaskH);
    });
   }
  }
  internal bool Hit(double x,double y){var current=maskAlpha;if(CharacterHidden||desktop.RevealPending||x<0||x>=1||y<0||y>=1||current==null)return false;int px=Math.Min(MaskW-1,(int)(x*MaskW)),py=Math.Min(MaskH-1,(int)((1-y)*MaskH));return current[py*MaskW+px]>=20;}
  internal GrabKind PickGrab(int x,int y){var bounds=desktop.PetBounds;if(bounds.Width<=0||bounds.Height<=0)return GrabKind.Body;return GrabRegions.Pick(modelCamera,MouseGaze.ScreenToViewport(new Rect(bounds.Left,bounds.Top,bounds.Width,bounds.Height),new Vector2(x,y)));}
  bool chatGestureActive;
  internal void PlayChatGesture(double now){chatGestureActive=Motion2.RandomAction(now);}
  internal void PlayRandomInteraction(){if(!settings.QuietMode&&Motion2.RandomAction(Now)){Voice.Play(PetVoice.ClickReaction(Motion2.ClipName));RestartTimers();}}
  // Null outside a drag. Zero means the pickup started in free space.
  int? liftedPose;
  internal void BeginDrag(){liftedPose=desktop.CanRest?Motion2.DesiredPose:0;}
  internal void FinishDrop(){
   if(!liftedPose.HasValue)return;
   int from=liftedPose.Value;liftedPose=null;
   bool supported=desktop.CanRest;
   var seat=supported?desktop.CurrentSupport():null;
   int target=0;
   if(supported){
    target=from>0?from:MotionLibraryV2.RandomSittingPose(seat!=null,Motion2.DisabledMotions);
    if(target<0)target=settings.SupportedPosture;
    if(seat==null&&MotionLibraryV2.IsAutomaticSeat(target))target=settings.SupportedPosture;
   }
   // A pose drawn on arrival stays local to its support, even after a manual move.
   bool temporary=MotionLibraryV2.IsAutomaticSeat(target)||(from>0&&automaticSeat!=null);
   automaticSeat=temporary?seat:null;
   if(supported&&!temporary)settings.SupportedPosture=target;
   lastSupport=supported;settings.Posture=supported?settings.SupportedPosture:0;
   if(Motion2.DesiredPose!=target)Motion2.ChangePose(target,Now);
  }
  internal void ApplySupportPolicy(){
   if(liftedPose.HasValue)return;
   bool supported=desktop.CanRest;
   if(Motion2.IsExiting||lastSupport==supported&&(automaticSeat==null||desktop.IsAtSeat(automaticSeat)))return;
   RefreshSupportAfterRelocation();Motion2.ChangePose(settings.Posture,Now);RestartTimers();Save();
  }
  internal void ChoosePose(int pose,bool automatic=false){
   if(MotionLibraryV2.IsAutomaticSeat(pose)){
    if(!automatic||!settings.AutoActions)return;
    var support=desktop.CurrentSupport();if(support==null)return;
    automaticSeat=support;lastSupport=true;settings.Posture=settings.SupportedPosture;
    Motion2.ChangePose(pose,Now);actionTimer.Restart(Now);return;
   }
   automaticSeat=null;
   settings.Posture=desktop.CanRest?(MotionLibraryV2.IsOrdinarySeat(pose)?pose:1):0;
   if(settings.Posture>0)settings.SupportedPosture=settings.Posture;
   Motion2.ChangePose(settings.Posture,Now);if(automatic)actionTimer.Restart(Now);else RestartTimers();Save();
  }
  internal void RefreshSupportAfterRelocation(){
   automaticSeat=null;lastSupport=desktop.CanRest;settings.Posture=desktop.CanRest?settings.SupportedPosture:0;
  }
  internal int PoseAtArrival(SeatLocation landed){
   RefreshSupportAfterRelocation();
   if(landed==null||!desktop.IsAtSeat(landed))return settings.Posture;
   int next=MotionLibraryV2.DrawNextRestPose(-1,true,Motion2.DisabledMotions);
   if(next<0)return settings.Posture;
   automaticSeat=landed;
   return next;
  }
  internal void LeaveAutomaticSeat(double now){
   if(liftedPose.HasValue||automaticSeat==null)return;
   RefreshSupportAfterRelocation();Motion2.ChangePose(settings.Posture,now);
  }
  internal void SetCharacterHidden(bool hidden){if(CharacterHidden==hidden)return;CharacterHidden=hidden;maskGeneration++;maskAlpha=null;pictureFrame=-1;Touch.Reset();desktop.SetCharacterVisible(!hidden);}
  internal void CancelRoaming(bool keepArrivalPose=false){if(Roaming!=null&&Roaming.Active)Roaming.Cancel(Now,keepArrivalPose);}
  internal void RequestExit(){bool first=!Motion2.IsExiting||Roaming.Active||SwitchingCharacter;switchTarget=null;Roaming.StopForQuit();entryVoicePending=false;desktop.CloseMenu();if(CharacterHidden)Application.Quit();else {if(first)Voice.Play(PetVoice.Farewell(DateTime.Now.Hour));Motion2.Exit(Now);}}
  internal void SetQuiet(bool on){settings.QuietMode=on;RestartTimers();Save();}
  internal void SetPositionLock(bool on){
   if(settings.LockPosition==on)return;
   if(on)CancelRoaming();
   settings.LockPosition=on;Roaming?.Restart(Now);Save();
  }
  internal void SetActions(bool on,int seconds){settings.AutoActions=on;settings.AutoIntervalSeconds=seconds;actionTimer.Configure(on,seconds,Now);Save();}
  internal void SetRelocation(bool on,int minutes){settings.AutoRelocate=on;settings.RelocateMinutes=Mathf.Clamp(minutes,1,120);Roaming.Configure(Now);Save();}
  internal void SetLanguage(string code){var next=Localization.Normalize(code);if(next!=Language)Voice.Stop();settings.UiLanguage=next;Save();}
  internal void ToggleVoiceMute(){SetVoiceVolume(settings.VoiceVolume==0?settings.LastAudibleVolume:0);Save();}
  internal void SetVoiceVolume(int percent){if(settings.VoiceVolume>0)settings.LastAudibleVolume=settings.VoiceVolume;settings.VoiceVolume=Mathf.Clamp(percent,0,100);Voice.SetVolume(settings.VoiceVolume);}
  internal void SetFps(int fps){TargetFps=Mathf.Clamp(fps,15,60);settings.FrameRate=TargetFps;Application.targetFrameRate=TargetFps;Save();}
  internal void SetGraphicsQuality(int quality){settings.GraphicsQuality=Mathf.Clamp(quality,0,2);Save();}
  internal void SetAntiAliasing(int samples){settings.AntiAliasing=samples==2||samples==4||samples==8?samples:0;Save();}
  internal void SetMouseTracking(bool on){settings.MouseTracking=on;Save();}
  internal void RestartTimers(){actionTimer.Restart(Now);Roaming?.Restart(Now);}
  internal void Save(){if(!TestMode&&settings!=null)settings.Save();}
  void OnGUI(){if(!CharacterHidden&&Picture!=null&&desktop!=null&&pictureFrame==Time.frameCount&&Event.current.type==EventType.Repaint){GUI.depth=0;float opacity=Motion2.ClipName=="F1"?1-Mathf.SmoothStep(0,1,(Motion2.SampleTime-1.65f)/.35f):Motion2.ClipName=="F2"?Mathf.SmoothStep(0,1,Motion2.SampleTime/.15f):1;opacity*=desktop.RevealOpacity;compositeMaterial.SetFloat("_Opacity",opacity);Graphics.DrawTexture(desktop.PetGuiRect,Picture,new Rect(0,0,1,1),0,0,0,0,Color.white,compositeMaterial);Touch.Draw(desktop.PetGuiRect,opacity);desktop.RecordComposedFrame();}}
  void OnApplicationQuit(){Save();}
  void OnDestroy(){Motion2?.Dispose();Touch?.Dispose();if(compositeMaterial)Destroy(compositeMaterial);if(Picture){Picture.Release();Destroy(Picture);}if(maskTexture){maskTexture.Release();Destroy(maskTexture);}}
 }
}
