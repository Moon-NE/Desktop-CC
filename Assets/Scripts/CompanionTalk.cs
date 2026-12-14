using UnityEngine;
namespace MintUnityFull {
 public sealed partial class PetMenu {
  readonly System.Random talkRandom = new System.Random();
  DialogueTopic topic;
  DialogueTurn[] turns;
  internal bool Talking {get;private set;}
  internal double SitUntil {get;private set;}
  int step;
  double expires,nextTalk=15;
  double settleAfter, arrivalUntil;
  bool arrivalLine,chatStartedOnSupport;
  internal bool Invitation => Talking && step==0;
  internal bool BlocksRoaming => IsOpen && !Invitation;
  internal float BubbleHeight {get;private set;}=83;
  internal bool PaintedDialogueFits {get;private set;}
  Font bubbleFont;
  GUIStyle shell,bubbleText,replyChip,quietChip;
  string bubbleLanguage;
  string bubbleActor;
  internal string ConversationLine => (step==0 ? (arrivalLine ? topic.Arrival : topic.Opening) : turns[step-1].Response).In(pet.Language);
  internal string ConversationReply => step<turns.Length ? turns[step].Reply.In(pet.Language) : null;
  internal string AlternateReply => step==0 && topic.AlternateTurns!=null ? topic.AlternateTurns[0].Reply.In(pet.Language) : null;
  internal void Arrived(double now){
   settleAfter=now+1.25;
   arrivalUntil=settleAfter+7;
  }
  internal void ConfigureChat(bool enabled,int seconds){
   pet.settings.ChatEnabled=enabled;
   pet.settings.ChatSeconds=seconds;
   nextTalk=pet.Now+seconds;
   pet.Save();
  }
  internal void CheckChat(double now){
   if(pet.Working||!pet.settings.ChatEnabled||now<nextTalk||now<SitUntil||IsOpen||pet.settings.QuietMode)return;
   if(!desktop.Ready||desktop.Pressed||pet.CharacterHidden||pet.Roaming.Active||pet.Busy)return;
   if(now<settleAfter)return;
   double beforeTrip=pet.Roaming.NextAt-now;
   if(beforeTrip>0&&beforeTrip<4)return;
   arrivalLine=now<=arrivalUntil;
   topic=CompanionDialogue.Draw(pet.Actor,pet.settings,talkRandom);
   turns=topic.Turns;
   step=0;BubbleHeight=topic.AlternateTurns==null?83:107;expires=now+12;nextTalk=now+pet.settings.ChatSeconds;
   chatStartedOnSupport=desktop.CanRest;Talking=IsOpen=true;pet.PlayChatGesture(now);desktop.PlaceConversation();pet.Voice.PlayConversation(topic.Id,step);pet.Save();
  }
  internal void ContinueTalk(bool alternate=false){
   if(!Talking||step>=turns.Length)return;
   if(alternate){
    if(step!=0||topic.AlternateTurns==null)return;
    turns=topic.AlternateTurns;
   }
   step++;expires=pet.Now+90;pet.Voice.PlayConversation(topic.Id,step);
  }
  internal void SitTogether(){SitUntil=pet.Now+600;desktop.CloseMenu();}
  void BubbleStyles(){
   if(shell!=null&&bubbleLanguage==pet.Language&&bubbleActor==pet.Actor)return;
   bubbleLanguage=pet.Language;bubbleActor=pet.Actor;
   bubbleFont=Resources.Load<Font>(pet.Language=="zh"?"ChatKuaile":pet.Language=="ja"?"ChatMaru":"ChatRound");
   Color ink=pet.IsColumbina?new Color32(62,52,82,255):pet.IsDafeiyu?new Color32(28,61,113,255):pet.IsLacrimosa?Gray(238):pet.IsKeqing?new Color32(72,54,99,255):new Color32(55,72,64,255);
   Color edge=pet.IsColumbina?new Color32(178,160,194,255):pet.IsDafeiyu?new Color32(124,174,238,255):pet.IsLacrimosa?Gray(77):pet.IsKeqing?new Color32(193,169,217,255):new Color32(156,194,174,255);
   Color accent=pet.IsColumbina?new Color32(232,215,235,255):pet.IsDafeiyu?new Color32(219,237,255,255):pet.IsLacrimosa?Gray(44):pet.IsKeqing?new Color32(230,216,247,255):new Color32(214,237,221,255);
   Color paper=pet.IsColumbina?new Color32(248,246,252,255):pet.IsDafeiyu?Color.white:pet.IsLacrimosa?Gray(20):new Color32(255,251,245,255);
   shell=Surface(paper,edge);
   bubbleText=new GUIStyle(label){font=bubbleFont,fontSize=14,wordWrap=true,alignment=TextAnchor.MiddleLeft};
   TextColor(bubbleText,ink);
   replyChip=Button(accent,paper,edge,ink);replyChip.font=bubbleFont;replyChip.fontSize=12;
   quietChip=new GUIStyle(replyChip);quietChip.normal.background=null;
  }
  void DrawConversation(float height){
   BubbleStyles();
   const float inset=10,textLeft=32;
   var line=new GUIContent(ConversationLine);
   float lineHeight=Mathf.Ceil(bubbleText.CalcHeight(line,Width-textLeft-inset));
   string answer=ConversationReply,alternative=AlternateReply;
   float extra=alternative==null?0:24;
   bool fits=lineHeight<=height-35-extra+1;
   float target=Mathf.Max(67,10+lineHeight+34)+extra;
   if(Event.current.type==EventType.Repaint&&Mathf.Abs(BubbleHeight-target)>.5f)BubbleHeight=target;
   GUI.Box(new Rect(1,1,Width-2,height-2),GUIContent.none,shell);
   DrawActorPortrait(new Rect(7,9,21,21));
   GUI.Label(new Rect(textLeft,7,Width-textLeft-inset,height-35-extra),line,bubbleText);
   string sit=T("陪我坐会儿","隣にいて","Sit with me");
   float y=height-26;
   float quietWidth=Mathf.Ceil(quietChip.CalcSize(new GUIContent(sit)).x)+6;
   float available=Width-quietWidth-inset*2-4;
   if(answer!=null)DrawReply(answer,inset,y-extra,alternative==null?available:Width-inset*2,false,ref fits);
   if(alternative!=null)DrawReply(alternative,inset,y,available,true,ref fits);
   if(GUI.Button(new Rect(Width-inset-quietWidth,y,quietWidth,20),sit,quietChip))SitTogether();
   if(pet.Verify&&Event.current.type==EventType.Repaint)PaintedDialogueFits=fits;
  }
  void DrawReply(string answer,float x,float y,float available,bool alternate,ref bool fits){
   var caption=new GUIContent(answer);
   replyChip.fontSize=12;
   while(replyChip.fontSize>9&&replyChip.CalcSize(caption).x+4>available)replyChip.fontSize--;
   float width=Mathf.Min(available,Mathf.Ceil(replyChip.CalcSize(caption).x)+8);
   if(pet.Verify)fits&=replyChip.CalcSize(caption).x<=width;
   if(GUI.Button(new Rect(x,y,width,20),caption,replyChip))ContinueTalk(alternate);
  }
 }
}
