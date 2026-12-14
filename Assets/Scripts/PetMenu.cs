using System.Collections.Generic;
using UnityEngine;

namespace MintUnityFull {
 public sealed partial class PetMenu:MonoBehaviour {
  FullPet pet;DesktopShell desktop;Font font;GUISkin menuSkin;
  bool choosingCharacter;
  static readonly string[] Characters={"mint","keqing","lacrimosa","dafeiyu","columbina"};
  GUIStyle label,title,small,button,selected,field,panel,card,closeButton,status;
  readonly List<Texture2D> textures=new List<Texture2D>();
  string seconds="30",relocateMinutes="60",notice="";double noticeUntil;
  bool releaseFocus;string selectOnMouseUp;Vector2 scroll;float scrollTarget,scrollVelocity;
  string palette;
  static Color32 Gray(byte level){return new Color32(level,level,level,255);}
  Color Tone(Color32 mint,Color32 keqing,byte gray){
   if(palette=="columbina"){
    if(gray==16)return new Color32(235,232,247,255);
    if(gray==27)return new Color32(248,246,251,255);
    if(gray==157)return new Color32(156,101,140,255);
    return Color.Lerp(new Color32(57,49,81,255),new Color32(251,247,251,255),Mathf.InverseLerp(.21f,.96f,((Color)keqing).grayscale));
   }
   if(palette=="dafeiyu"){
    if(gray==16)return new Color32(231,242,255,255);
    if(gray==27)return Color.white;
    if(gray==76)return new Color32(171,205,255,255);
    if(gray==157)return new Color32(68,116,242,255);
    float brightness=((Color)keqing).grayscale;
    return Color.Lerp(new Color32(19,48,107,255),new Color32(251,254,255,255),Mathf.InverseLerp(.22f,.96f,brightness));
   }
   return palette=="lacrimosa"?Gray(gray):palette=="keqing"?keqing:mint;
  }
  const float CharacterShortcutHeight=34,HeaderHeight=136,FooterHeight=44;
  const float SettingsContentHeight=CharacterShortcutHeight+574+68;
  float ContentHeight=>motionDetails?ListedMotions.Length*MotionRowHeight:SettingsContentHeight;
  static readonly string[] Languages={"zh","ja","en"},LanguageNames={"中文","日本語","English"};
  public bool IsOpen {get;private set;}
  internal const int PanelWidth=270, PanelHeight=344;
  internal bool ExpandedWorkspace => codexOpen && pet.settings.CodexExpanded;
  internal float Width => ExpandedWorkspace ? desktop.ExpandedLogicalWidth : IsChatWorkspace ? CodexWidth : cliBubble ? 268 : Talking || codexNotice ? 214 : PanelWidth;
  internal float Height => ExpandedWorkspace ? 620 : IsChatWorkspace ? CodexHeight : cliBubble ? 154 : codexNotice ? 72 : Talking ? BubbleHeight : PanelHeight;
  internal string Section {get{return "Intervals";}}
  internal float ScrollPosition {get{return scroll.y;}}
  internal float ScrollTarget {get{return scrollTarget;}}
  internal float PaintedScroll {get;private set;}
  internal int ScrollRevision {get;private set;}
  internal float CanvasHeight {get{return desktop!=null&&desktop.MenuBounds.Width>0?desktop.MenuBounds.Height*Width/desktop.MenuBounds.Width:Height;}}
  internal float BodyHeight {get{return Mathf.Max(40,CanvasHeight-(motionDetails?MotionListTop+26:HeaderHeight+FooterHeight));}}
  internal float ScrollLimit {get{return Mathf.Max(0,ContentHeight-BodyHeight);}}
  internal string MenuTitle => pet.IsColumbina?T("哥伦比娅的小屋","コロンビーナの部屋","Columbina’s cottage"):pet.IsDafeiyu?T("大肥鱼的小屋","くじらちゃんのおうち","Whale’s cottage"):pet.IsLacrimosa?T("安魂曲的小屋","レクイエムのおうち","Lacrimosa’s cottage"):pet.IsKeqing?T("刻晴的小屋","刻晴のおうち","Keqing's cottage"):T("薄荷的小屋","ミントのおうち","Mint's cottage");
  void Start(){pet=GetComponent<FullPet>();desktop=GetComponent<DesktopShell>();LoadWardrobeIcons();LoadCodex();}
  void Update(){UpdateWorkSession();UpdateCodex();UpdateCharacterChats();if(Talking){if(pet.Now>=expires||chatStartedOnSupport&&!desktop.CanRest)desktop.CloseMenu();return;}if(IsOpen&&!codexOpen&&!codexNotice&&!characterPanel)AdvanceScroll(Time.unscaledDeltaTime);}
  internal void AdvanceScroll(float dt){
   if(dt<=0)return;
   scrollTarget=Mathf.Clamp(scrollTarget,0,ScrollLimit);
   // Consume long frames in short steps. A single SmoothDamp step can move
   // at most maxSpeed * smoothTime, less than a full page of settings.
   float elapsed=Mathf.Min(dt,1f);
   int steps=Mathf.CeilToInt(elapsed/.05f);
   for(int i=0;i<steps;i++)
    scroll.y=Mathf.Clamp(Mathf.SmoothDamp(scroll.y,scrollTarget,ref scrollVelocity,.075f,5000,elapsed/steps),0,ScrollLimit);
   if(Mathf.Abs(scroll.y-scrollTarget)<.02f){scroll.y=scrollTarget;scrollVelocity=0;}
  }
  string T(string zh,string ja,string en){return pet.Language=="zh"?zh:pet.Language=="ja"?ja:en;}
  internal void Open(){choosingCharacter=motionDetails=false;IsOpen=true;releaseFocus=true;scroll=Vector2.zero;scrollTarget=scrollVelocity=0;seconds=pet.settings.AutoIntervalSeconds.ToString();relocateMinutes=pet.settings.RelocateMinutes.ToString();notice="";}
  internal void Close(){choosingCharacter=motionDetails=false;codex?.FlushDraft();if(characterPanel)CurrentCharacterChat.SaveDraft();CommitVolume();if(Talking)nextTalk=pet.Now+pet.settings.ChatSeconds;cliPanel=cliBubble=false;Talking=codexOpen=codexNotice=characterPanel=false;IsOpen=false;releaseFocus=true;selectOnMouseUp=null;notice="";}
  internal void SelectSection(string unused){desktop.ArrangeMenu();}
  internal void ScrollBy(float amount){
   if(characterPanel){characterScroll=Mathf.Clamp(characterScroll+amount,0,characterScrollMax);return;}
   if(codexOpen){ScrollCodex(amount);return;}
   if(amount==0)return;
   scrollTarget=Mathf.Clamp(scrollTarget+amount,0,ScrollLimit);ScrollRevision++;
   // Reversing the wheel should respond immediately, without a final step in
   // the old direction from the previous smooth-scroll velocity.
   if((scrollTarget-scroll.y)*scrollVelocity<0)scrollVelocity=0;
  }
  internal void HandleWheel(Event e,Rect panelRect){
   if(e.type!=EventType.ScrollWheel||!panelRect.Contains(e.mousePosition))return;
   // The native hook already queues this wheel event in the desktop player.
   // Window previews (no native hook) use IMGUI as their sole input source.
   if(!desktop.UsesNativeMenuWheel)ScrollBy(e.delta.y*18);
   e.Use();
  }
  internal void SelectLanguage(string code){pet.SetLanguage(code);notice="";releaseFocus=true;}
  Texture2D Rounded(Color fill,Color border,float radius=12){
   const int n=32;var texture=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
    float dx=Mathf.Max(radius-x-.5f,Mathf.Max(x+.5f-(n-radius),0)),dy=Mathf.Max(radius-y-.5f,Mathf.Max(y+.5f-(n-radius),0));
    float edge=Mathf.Min(Mathf.Min(x+.5f,n-x-.5f),Mathf.Min(y+.5f,n-y-.5f));
    float distance=radius-Mathf.Sqrt(dx*dx+dy*dy);if(dx>0&&dy>0)edge=distance;
    Color color=Color.Lerp(border,fill,Mathf.Clamp01(edge-1));color.a*=Mathf.Clamp01(distance);texture.SetPixel(x,y,color);
   }
   texture.Apply();textures.Add(texture);return texture;
  }
  GUIStyle Surface(Color fill,Color border){var style=new GUIStyle{border=new RectOffset(13,13,13,13)};style.normal.background=Rounded(fill,border);return style;}
  void TextColor(GUIStyle style,Color color){style.normal.textColor=style.hover.textColor=style.active.textColor=style.focused.textColor=color;}
  GUIStyle Button(Color fill,Color hover,Color border,Color text){
   var style=new GUIStyle(GUI.skin.button){font=font,fontSize=12,alignment=TextAnchor.MiddleCenter,wordWrap=false,border=new RectOffset(11,11,11,11),padding=new RectOffset(4,4,2,2)};
   style.normal.background=Rounded(fill,border,10);style.hover.background=Rounded(hover,border,10);style.active.background=style.hover.background;style.focused.background=Rounded(hover,Tone(new Color32(200,121,156,255),new Color32(153,112,195,255),157),10);TextColor(style,text);return style;
  }
  void Style(){
   if(menuSkin&&palette==pet.Actor)return;
   ClearStyles();
   palette=pet.Actor;
   if(!font)font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Yu Gothic UI","Meiryo UI","Segoe UI"},18);
   Color ink=Tone(new Color32(103,70,89,255),new Color32(76,51,108,255),238);
   Color muted=Tone(new Color32(147,108,128,255),new Color32(111,83,145,255),193);
   Color border=Tone(new Color32(235,194,212,255),new Color32(197,168,232,255),65);
   Color focus=Tone(new Color32(200,121,156,255),new Color32(153,112,195,255),157);
   label=new GUIStyle(GUI.skin.label){font=font,fontSize=13,wordWrap=false,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(0,0,0,0)};TextColor(label,ink);
   title=new GUIStyle(label){fontSize=16,fontStyle=FontStyle.Bold};small=new GUIStyle(label){fontSize=11};TextColor(small,muted);
   status=new GUIStyle(small){alignment=TextAnchor.MiddleCenter};
   panel=Surface(Tone(new Color32(255,244,248,255),new Color32(236,220,253,255),16),border);
   card=Surface(Tone(new Color32(255,252,253,255),new Color32(249,241,255,255),27),Tone(new Color32(246,224,234,255),new Color32(224,205,243,255),52));
   button=Button(Tone(new Color32(255,247,251,255),new Color32(247,236,255,255),43),Tone(new Color32(253,225,237,255),new Color32(225,204,248,255),61),Tone(new Color32(239,207,222,255),new Color32(213,188,241,255),76),ink);
   selected=Button(Tone(new Color32(248,205,224,255),new Color32(213,184,245,255),76),Tone(new Color32(244,188,213,255),new Color32(204,169,241,255),97),Tone(new Color32(225,158,190,255),new Color32(182,143,225,255),157),Tone(new Color32(110,54,80,255),new Color32(75,42,112,255),250));
   closeButton=new GUIStyle(button){fontSize=20};
   field=new GUIStyle(GUI.skin.textField){font=font,fontSize=14,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(6,6,3,3),border=new RectOffset(11,11,11,11)};
   Color inputFill=pet.IsLacrimosa?Gray(19):Color.white;
   field.normal.background=Rounded(inputFill,Tone(new Color32(234,203,218,255),new Color32(213,188,241,255),84),10);field.focused.background=Rounded(inputFill,focus,10);field.hover.background=field.normal.background;field.active.background=field.focused.background;
   field.onNormal.background=field.onHover.background=field.normal.background;field.onActive.background=field.onFocused.background=field.focused.background;TextColor(field,ink);field.onNormal.textColor=field.onHover.textColor=field.onActive.textColor=field.onFocused.textColor=ink;
   menuSkin=Instantiate(GUI.skin);menuSkin.settings.selectionColor=Tone(new Color32(244,194,218,255),new Color32(213,184,245,255),91);menuSkin.settings.cursorColor=ink;
   menuSkin.verticalScrollbar=new GUIStyle{fixedWidth=6,margin=new RectOffset(4,0,0,0),border=new RectOffset(3,3,3,3)};
   Color track=Tone(new Color32(249,230,238,255),new Color32(226,207,246,255),42);
   menuSkin.verticalScrollbar.normal.background=Rounded(track,track,3);
   menuSkin.verticalScrollbarThumb=new GUIStyle{border=new RectOffset(3,3,3,3),fixedWidth=6};
   Color thumb=Tone(new Color32(220,160,187,255),new Color32(172,131,216,255),139);
   menuSkin.verticalScrollbarThumb.normal.background=Rounded(thumb,thumb,3);
   menuSkin.verticalScrollbarThumb.hover.background=menuSkin.verticalScrollbarThumb.active.background=menuSkin.verticalScrollbarThumb.normal.background;
   menuSkin.verticalScrollbarUpButton=new GUIStyle{fixedHeight=0};menuSkin.verticalScrollbarDownButton=new GUIStyle{fixedHeight=0};
  }
  internal bool ApplyInterval(bool relocation,string input){
   if(!ActionSchedule.TrySeconds(input,out int value)||(relocation&&value>120)){notice=relocation?T("请输入 1–120 分钟","1–120 分を入力","Enter 1–120 minutes"):T("请输入 1–999 秒","1–999 秒を入力","Enter 1–999 seconds");noticeUntil=pet.Now+3;return false;}
   if(relocation)pet.SetRelocation(pet.settings.AutoRelocate,value);else pet.SetActions(pet.settings.AutoActions,value);
   notice=T("已保存 · ","保存しました · ","Saved · ")+value+(relocation?" min":" s");noticeUntil=pet.Now+2;return true;
  }
  void Timer(float top,float width,bool relocation){
   bool on=relocation?pet.settings.AutoRelocate:pet.settings.AutoActions;
   GUI.Box(new Rect(0,top,width,66),GUIContent.none,card);
   GUI.Label(new Rect(10,top+3,width-70,23),relocation?T("自动换位置","自動お引っ越し","Auto relocate"):T("自动姿势变更","自動姿勢変更","Auto pose change"),label);
   if(GUI.Button(new Rect(width-52,top+5,42,21),on?"ON":"OFF",on?selected:button)){if(relocation)pet.SetRelocation(!on,pet.settings.RelocateMinutes);else pet.SetActions(!on,pet.settings.AutoIntervalSeconds);}
   string key=relocation?"RelocateMinutes":"BehaviorSeconds";string input=relocation?relocateMinutes:seconds;
   bool enter=Event.current.type==EventType.KeyDown&&(Event.current.keyCode==KeyCode.Return||Event.current.keyCode==KeyCode.KeypadEnter)&&!Event.current.alt&&GUI.GetNameOfFocusedControl()==key;
   var inputRect=new Rect(10,top+32,relocation?62:47,25);var inputEvent=Event.current.rawType;
   bool firstClick=inputEvent==EventType.MouseDown&&Event.current.button==0&&inputRect.Contains(Event.current.mousePosition)&&GUI.GetNameOfFocusedControl()!=key;
   if(firstClick){desktop.FocusMenuInput();selectOnMouseUp=key;scrollTarget=scroll.y;scrollVelocity=0;}
   GUI.SetNextControlName(key);input=GUI.TextField(inputRect,input,3,field);if(relocation)relocateMinutes=input;else seconds=input;
   // A fresh numeric edit replaces the old value, including a full 3-digit
   // interval. Select after MouseUp so TextField cannot collapse the selection.
   if(firstClick||inputEvent==EventType.MouseUp&&selectOnMouseUp==key){
    GUI.FocusControl(key);var editor=(TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl);editor.SelectAll();
    if(inputEvent==EventType.MouseUp)selectOnMouseUp=null;
    if(pet.InteractiveCheck)Debug.Log("MENU_FIELD_FOCUS field="+key+" native="+(Native.GetFocus()==desktop.Handle)+" keyboard="+GUIUtility.keyboardControl);
   }
   GUI.Label(new Rect(relocation?79:61,top+32,relocation?42:23,25),relocation?T("分钟","分","min"):T("秒","秒","sec"),small);
   if(!relocation&&GUI.Button(new Rect(84,top+32,width-155,25),MotionDetailsTitle,button))ShowMotionDetails(true);
   bool apply=GUI.Button(new Rect(width-68,top+32,58,25),T("应用","適用","Apply"),button);
   if(enter){apply=true;if(Event.current.type!=EventType.Used)Event.current.Use();}
   if(apply&&ApplyInterval(relocation,input)){GUI.FocusControl(null);GUIUtility.keyboardControl=0;if(pet.InteractiveCheck)Debug.Log("INTERVAL_INPUT_OK field="+key+" seconds="+input+" mode="+Screen.fullScreenMode+" keyboard="+GUIUtility.keyboardControl);}
  }
  void Options(float top,float width,string caption,string[] choices,int current,System.Action<int> apply){
   GUI.Box(new Rect(0,top,width,64),GUIContent.none,card);GUI.Label(new Rect(10,top+3,width-20,24),caption,label);
   float cell=(width-20-(choices.Length-1)*4)/choices.Length;
   for(int i=0;i<choices.Length;i++)if(GUI.Button(new Rect(10+i*(cell+4),top+32,cell,24),choices[i],current==i?selected:button))apply(i);
  }
  void ChatOptions(float width){
   bool on=pet.settings.ChatEnabled;
   Options(0,width,T("主动聊天 · 间隔","おしゃべり間隔","Chat interval"),
    new[]{T("15秒","15秒","15s"),T("1分","1分","1m"),T("5分","5分","5m"),T("15分","15分","15m")},
    System.Array.IndexOf(Settings.ChatIntervals,pet.settings.ChatSeconds),i=>ConfigureChat(on,Settings.ChatIntervals[i]));
   if(GUI.Button(new Rect(width-52,5,42,21),on?"ON":"OFF",on?selected:button))
    ConfigureChat(!on,pet.settings.ChatSeconds);
  }
  string CharacterName(string id){
   return id=="columbina"?T("哥伦比娅","コロンビーナ","Columbina"):id=="dafeiyu"?T("大肥鱼","くじらちゃん","Little Whale"):id=="mint"?T("薄荷","ミント","Mint"):id=="keqing"?T("刻晴","刻晴","Keqing"):T("安魂曲","レクイエム","Lacrimosa");
  }
  const int PortraitStep=40, PortraitSize=36, PortraitTop=8;
  internal bool IsSettingsPanel => IsOpen&&!Talking&&!IsChatWorkspace&&!codexNotice&&!motionDetails;
  internal int PortraitSpace {
   get {
    if(!IsSettingsPanel)return 0;
    int count=0;
    foreach(string id in Characters)if(id!=pet.Actor&&pet.HasCharacter(id))count++;
    return count*PortraitStep;
   }
  }
  internal Rect VisiblePortraitStrip => choosingCharacter && PortraitSpace>0
   ?new Rect(-PortraitSpace,PortraitTop,PortraitSpace-4,PortraitSize):default(Rect);
  void DrawActorPortrait(Rect rect,string id=null){
   id=id??pet.Actor;
   var texture=pet.AvatarFor(id);
   if(!texture)return;
   if(id=="columbina"){
    float radius=rect.width*.5f;
    GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color32(222,213,232,255),0,radius);
    GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit,true,0,Color.white,0,radius);
   }else GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit,true);
  }
  void DrawPortraitSelector(){
   var current=new Rect(10,PortraitTop,PortraitSize,PortraitSize);
   var e=Event.current;
   if(choosingCharacter && e.type==EventType.MouseDown &&
      !current.Contains(e.mousePosition)&&!VisiblePortraitStrip.Contains(e.mousePosition))choosingCharacter=false;
   if(pet.CanSwitchCharacter && GUI.Button(current,GUIContent.none,choosingCharacter?selected:button))
    choosingCharacter=!choosingCharacter;
   DrawActorPortrait(new Rect(12,10,32,32));
   float titleWidth=pet.Actor=="mint"?MintLookRect.x-54:Width-131;
   GUI.Label(new Rect(52,7,titleWidth,22),MenuTitle,title);
   if(pet.CanSwitchCharacter&&!new Rect(Width-68,13,28,26).Contains(e.mousePosition))
    GUI.Label(new Rect(52,27,titleWidth,17),WardrobeHint(e.mousePosition)??T("点击头像选人","アイコンでキャラ選択","Click portrait to choose"),small);
   if(!choosingCharacter)return;
   float x=-PortraitSpace;
   foreach(string id in Characters){
    if(id==pet.Actor||!pet.HasCharacter(id))continue;
    var slot=new Rect(x,PortraitTop,PortraitSize,PortraitSize);
    if(GUI.Button(slot,GUIContent.none,GUIStyle.none)){
     choosingCharacter=false;pet.RequestCharacterSwitch(id);return;
    }
    DrawActorPortrait(slot,id);
    x+=PortraitStep;
   }
  }
  void OnGUI(){
   if(releaseFocus){GUI.FocusControl(null);GUIUtility.keyboardControl=0;GUIUtility.hotControl=0;releaseFocus=false;}
   if(!IsOpen||pet==null||desktop==null)return;Style();GUI.depth=-10;GUI.color=GUI.backgroundColor=GUI.contentColor=Color.white;
   if(pet.InteractiveCheck&&Event.current.type==EventType.KeyDown)Debug.Log("MENU_KEY key="+Event.current.keyCode+" focus="+GUI.GetNameOfFocusedControl()+" keyboard="+GUIUtility.keyboardControl+" mouse="+GUIUtility.hotControl);
   var rect=desktop.MenuGuiRect;float scale=rect.width/Width;if(scale<=0)return;
   var previous=GUI.matrix;var previousSkin=GUI.skin;GUI.skin=menuSkin;GUI.matrix=Matrix4x4.TRS(new Vector3(rect.x,rect.y,0),Quaternion.identity,Vector3.one*scale);
   float height=CanvasHeight;
   if(codexOpen||codexNotice||Talking||characterPanel){
    if(codexOpen){
     paintedDraftRect=default(Rect);
     DrawCodex(height);
     if(Event.current.type==EventType.Repaint){PublishDraftDropArea();if(paintedDraftRect.width<=0)ResetMentions();}
    }else if(codexNotice)DrawCodexNotice(height);else if(characterPanel)DrawCharacterChat(height);else DrawConversation(height);
    GUI.matrix=previous;GUI.skin=previousSkin;return;
   }
   HandleWheel(Event.current,new Rect(0,0,Width,height));
   GUI.Box(new Rect(0,0,Width,height),GUIContent.none,panel);
   if(motionDetails){
    DrawMotionDetails(scale);
    GUI.matrix=previous;GUI.skin=previousSkin;return;
   }
   DrawPortraitSelector();
   DrawMintLookSwitch();
   DrawPositionPin();
   if(GUI.Button(new Rect(Width-34,15,22,22),"×",closeButton))desktop.CloseMenu();
   DrawOutfitButtons();
   DrawVoiceVolume();
   var view=new Rect(10,HeaderHeight,Width-20,BodyHeight);float contentWidth=view.width-10;
   // A clip-only viewport has no hidden scroll state or wheel inertia that can
   // overwrite Update's position on Layout/Repaint. Snap only drawing to physical
   // pixels, retaining full precision in the smooth-scroll accumulator.
   PaintedScroll=Mathf.Round(scroll.y*scale)/scale;
   GUI.BeginGroup(view);GUI.BeginGroup(new Rect(0,-PaintedScroll,contentWidth,ContentHeight));
   DrawCharacterShortcut(contentWidth);
   GUI.BeginGroup(new Rect(0,CharacterShortcutHeight,contentWidth,ContentHeight-CharacterShortcutHeight));
   DrawWorkControls(contentWidth);
   GUI.BeginGroup(new Rect(0,102,contentWidth,540));
   ChatOptions(contentWidth);
   Timer(72,contentWidth,false);Timer(144,contentWidth,true);
   Options(216,contentWidth,T("帧率","フレームレート","Frame rate"),new[]{"30 FPS","60 FPS"},pet.TargetFps<=30?0:1,i=>pet.SetFps(i==0?30:60));
   Options(286,contentWidth,T("画质","画質","Quality"),new[]{"Low","Middle","High"},pet.settings.GraphicsQuality,pet.SetGraphicsQuality);
   int[] samples={0,2,4,8};Options(356,contentWidth,T("抗锯齿","アンチエイリアス","Anti-aliasing"),new[]{T("关闭","オフ","Off"),"2×","4×","8×"},System.Array.IndexOf(samples,pet.settings.AntiAliasing),i=>pet.SetAntiAliasing(samples[i]));
   GUI.Box(new Rect(0,426,contentWidth,42),GUIContent.none,card);
   GUI.Label(new Rect(10,433,contentWidth-70,27),T("视线追随鼠标","マウスを目で追う","Follow mouse"),label);
   if(GUI.Button(new Rect(contentWidth-52,436,42,21),pet.settings.MouseTracking?"ON":"OFF",pet.settings.MouseTracking?selected:button))pet.SetMouseTracking(!pet.settings.MouseTracking);
   Options(474,contentWidth,T("语言","言語","Language"),LanguageNames,System.Array.IndexOf(Languages,pet.Language),i=>SelectLanguage(Languages[i]));
   GUI.EndGroup();GUI.EndGroup();GUI.EndGroup();GUI.EndGroup();
   DrawMenuScrollbar(view);
   string message=pet.settings.ReadFailed ? T("设置读取失败，已保留原文件","設定を読めません。元ファイルは保持","Settings unreadable · original kept") :
    pet.settings.SaveFailed ? T("设置未保存，请检查写入权限","設定未保存・書込権限を確認","Not saved · check write access") :
    pet.Now<noticeUntil ? notice : "";
   if(message!="")GUI.Label(new Rect(12,height-44,Width-24,14),message,status);
   if(GUI.Button(new Rect(12,height-30,108,24),pet.settings.QuietMode?T("恢复动作","動作を再開","Resume motion"):T("安静陪伴","静かに過ごす","Quiet company"),button))pet.SetQuiet(!pet.settings.QuietMode);
   if(GUI.Button(new Rect(124,height-30,68,24),unreadCodex?"• Codex":"Codex",unreadCodex?selected:button))OpenCodex();
   if(GUI.Button(new Rect(Width-74,height-30,62,24),T("退出","終了","Exit"),button))pet.RequestExit();
   GUI.matrix=previous;GUI.skin=previousSkin;
  }
  void DrawMenuScrollbar(Rect view){
   var inputType=Event.current.rawType;
   float thumb=GUI.VerticalScrollbar(new Rect(view.xMax-6,view.y,6,view.height),scroll.y,BodyHeight,0,ContentHeight);
   if((inputType==EventType.MouseDown||inputType==EventType.MouseDrag||inputType==EventType.KeyDown)&&Mathf.Abs(thumb-scroll.y)>.01f){scroll.y=scrollTarget=Mathf.Clamp(thumb,0,ScrollLimit);scrollVelocity=0;ScrollRevision++;}
  }
  void ClearStyles(){shell=codexLongText=chatProse=null;foreach(var texture in textures)if(texture)Destroy(texture);textures.Clear();if(menuSkin)Destroy(menuSkin);}
  void OnApplicationQuit(){codex?.Dispose();foreach(var chat in characterChats)chat?.Dispose();sharedChats.Dispose();}
  void OnDestroy(){codex?.Dispose();foreach(var chat in characterChats)chat?.Dispose();sharedChats.Dispose();ClearStyles();if(font)Destroy(font);}
 }
}
