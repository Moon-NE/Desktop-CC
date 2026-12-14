using System;
using UnityEngine;

namespace MintUnityFull {
 public sealed partial class PetMenu {
  const float MotionRowHeight=30, MotionListTop=110;
  bool motionDetails,seatedMotions;
  float savedSettingsScroll;
  string MotionDetailsTitle=>T("动作详细设定","動作詳細設定","Action details");
  string[] ListedMotions=>seatedMotions?RandomMotions.Seated:RandomMotions.Standing;

  internal void ShowMotionDetails(bool open){
   if(open)savedSettingsScroll=scroll.y;
   motionDetails=open;
   seatedMotions=false;
   scroll.y=scrollTarget=open?0:savedSettingsScroll;
   scrollVelocity=0;
   choosingCharacter=false;
   releaseFocus=true;
   desktop.ArrangeMenu();
  }
  void SelectMotionGroup(bool seated){
   if(seatedMotions==seated)return;
   seatedMotions=seated;
   scroll.y=scrollTarget=scrollVelocity=0;
  }
  internal void ToggleMotion(string clip){
   if(!pet.Motion2.PreviewMotion(clip,pet.Now))return;
   var disabled=pet.Motion2.DisabledMotions;
   if(!disabled.Remove(clip))disabled.Add(clip);
   pet.Motion2.ResetMotionChoices();
   pet.Save();
  }
  internal void SetAllMotions(bool enabled){
   var disabled=pet.Motion2.DisabledMotions;
   foreach(var group in new[]{RandomMotions.Standing,RandomMotions.Seated}){
    if(enabled)disabled.ExceptWith(group);
    else disabled.UnionWith(group);
   }
   pet.Motion2.ResetMotionChoices();
   pet.Save();
  }
  string MotionName(string clip){
   switch(clip){
    case "B1":return T("垂腿坐","腰掛け","Perched sit");
    case "B5":return T("俯卧","うつ伏せ","Lying face down");
    case "M_00":return T("原版坐姿","オリジナル座り","Original sit");
    case "M_08":return T("变化坐姿","別の座り方","Alternate sit");
    case "M_27":return T("侧躺","横寝","Side lying");
    case MotionLibraryV2.FrontCrossSeatClip:return T("正面盘腿","正面あぐら","Front cross-legged sit");
    case MotionLibraryV2.SideCrossSeatClip:return T("侧身盘腿","横向きあぐら","Side cross-legged sit");
    case MotionLibraryV2.WSeatClip:return T("W 字坐","ぺたん座り","W-sit");
    case MotionLibraryV2.FrontProneClip:return T("正面趴姿","正面うつ伏せ","Front prone");
    case MotionLibraryV2.AngledProneClip:return T("斜向趴姿","斜めうつ伏せ","Angled prone");
    case MotionLibraryV2.RearProneClip:return T("背向趴姿","後ろ向きうつ伏せ","Rear prone");
    case MotionLibraryV2.HeelSitClip:return T("跪坐","正座","Heel sit");
    case MotionLibraryV2.HandsTogetherClip:return T("双手合拢坐","両手をそろえて座る","Hands-together sit");
    case MotionLibraryV2.LegUpClip:return T("屈膝坐","片膝を立てて座る","Raised-knee sit");
    case MotionLibraryV2.HandBehindHead:return T("手放脑后","頭の後ろに手を添える","Hand behind head");
    case MotionLibraryV2.LeanIn:return T("俯身靠近","身を乗り出す","Lean in");
    case MotionLibraryV2.ShoulderLook:return T("回头看","振り返る","Look over shoulder");
    case "D1":case "D2":return T("抚摸反应","なでられた反応","Petting reaction");
    case "E1":case "E2":return T("提起反应","持ち上げられた反応","Pickup reaction");
    case "H1":return T("惊讶反应","びっくりする","Startled reaction");
   }
   if(Array.IndexOf(RandomMotions.StandingIdles,clip)>=0)return T("站立待机","立ち待機","Standing idle")+" · "+clip;
   int pose=FullPet.PoseForClip(clip);
   if(pose>=3){
    int number=1+Array.IndexOf(RandomMotions.Gestures[pose],clip);
    string posture=pose==3?T("原版坐姿","オリジナル座り","Original sit"):
     pose==4?T("变化坐姿","別の座り方","Alternate sit"):T("侧躺","横寝","Side lying");
    string gesture=clip=="M_34"&&pet.Actor!="mint"?T("轻摆身体","体を揺らす","Gentle sway"):
     Localization.ActionName(pet.Language,number,pose==5?2:0);
    return posture+" · "+gesture;
   }
   return T("互动动作","しぐさ","Gesture")+" · "+clip;
  }
  void DrawMotionDetails(float scale){
   DrawActorPortrait(new Rect(12,11,32,32));
   GUI.Label(new Rect(52,5,Width-129,24),MotionDetailsTitle,title);
   GUI.Label(new Rect(52,27,Width-129,17),CharacterName(pet.Actor),small);
   if(GUI.Button(new Rect(Width-59,13,47,25),T("返回","戻る","Back"),button))ShowMotionDetails(false);
   GUI.enabled=!pet.SwitchingCharacter&&!pet.Motion2.IsExiting;
   float column=(Width-28)/2;
   if(GUI.Button(new Rect(12,49,column,24),T("全部开启","すべてオン","Enable all"),button))SetAllMotions(true);
   if(GUI.Button(new Rect(16+column,49,column,24),T("全部关闭","すべてオフ","Disable all"),button))SetAllMotions(false);
   if(GUI.Button(new Rect(12,80,column,24),T("站立","立ち","Standing")+"  "+RandomMotions.Standing.Length,seatedMotions?button:selected))SelectMotionGroup(false);
   if(GUI.Button(new Rect(16+column,80,column,24),T("坐着","座り","Seated")+"  "+RandomMotions.Seated.Length,seatedMotions?selected:button))SelectMotionGroup(true);
   var view=new Rect(12,MotionListTop,Width-24,BodyHeight);
   PaintedScroll=Mathf.Round(scroll.y*scale)/scale;
   GUI.BeginGroup(view);
   var clips=ListedMotions;
   for(int i=0;i<clips.Length;i++){
    float y=i*MotionRowHeight-PaintedScroll;
    var row=new Rect(0,y,view.width-11,MotionRowHeight-3);
    bool enabled=!pet.Motion2.DisabledMotions.Contains(clips[i]);
    if(GUI.Button(row,GUIContent.none,enabled?selected:button))ToggleMotion(clips[i]);
    GUI.Label(new Rect(10,y,row.width-56,row.height),MotionName(clips[i]),label);
    GUI.Label(new Rect(row.width-43,y,36,row.height),enabled?"ON":"OFF",status);
   }
   GUI.EndGroup();
   DrawMenuScrollbar(view);
   GUI.enabled=true;
   GUI.Label(new Rect(10,CanvasHeight-24,Width-20,20),T("点击动作可预览，并切换开关","タップでプレビューとオン・オフ切替","Click a motion to preview and toggle it"),status);
  }
 }
}
