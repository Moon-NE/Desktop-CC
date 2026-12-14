using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace MintUnityFull {
 internal static class MenuVerification {
  static bool Inside(Native.Rect item,Native.Rect area){return item.Left>=area.Left&&item.Top>=area.Top&&item.Right<=area.Right&&item.Bottom<=area.Bottom;}
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);
   foreach(var work in new[]{new Native.Rect{Left=0,Top=0,Right=1920,Bottom=1040},new Native.Rect{Left=-1920,Top=-1080,Right=0,Bottom=-40},new Native.Rect{Left=0,Top=0,Right=800,Bottom=560}})
   foreach(double dpi in new[]{1.0,1.25,1.5,2.0})foreach(float x in new[]{.02f,.5f,.98f})foreach(float y in new[]{.04f,.5f,.96f}){
    int width=(int)(270*dpi),height=(int)(344*dpi),gap=(int)Math.Round(8*dpi),margin=(int)Math.Round(6*dpi),cx=work.Left+(int)(work.Width*x),cy=work.Top+(int)(work.Height*y);
    var figure=new Native.Rect{Left=cx-70,Right=cx+70,Top=cy-100,Bottom=cy+100};var menu=MenuPlacement.Beside(work,figure,width,height,gap,margin);
    check(Inside(menu,work)&&menu.Width>0&&menu.Height>0,"Menu fits work area including negative-origin/high-DPI monitor: "+work.Left+" / "+work.Width+" / "+dpi+" / "+x+" / "+y);
    check(menu.Right<=figure.Left||menu.Left>=figure.Right||menu.Bottom<=figure.Top||menu.Top>=figure.Bottom,"Menu never covers the figure");
    bool roomRight=work.Right-margin-figure.Right-gap>=width,roomLeft=figure.Left-work.Left-margin-gap>=width;
    check(!(roomRight||roomLeft)||menu.Left-figure.Right==gap||figure.Left-menu.Right==gap,"Available side keeps a small exact gap to the visible figure");
   }
   string previousLanguage=pet.Language;double previousSize=desktop.Size;
   var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);
   pet.manualAsset=-1;desktop.Resize(256);yield return new WaitForSecondsRealtime(1.8f);
   foreach(string pose in new[]{"A3","B1","B5","M_00","M_08","M_27"})foreach(float x in new[]{.12f,.5f,.88f}){
    pet.manualMotion=pose;pet.manualFrame=60;desktop.MoveSeat(monitor.Work.Left+monitor.Work.Width*x,monitor.Work.Top+monitor.Work.Height*.6);
    yield return new WaitForSecondsRealtime(.4f);var closed=desktop.WindowBounds;desktop.OpenMenuAt(new Native.Point(-30000,30000));yield return new WaitForSecondsRealtime(.2f);
    check(desktop.WindowBounds.Equals(closed),"Opening settings preserves native size and origin for "+pose+" at "+x);
    var figure=desktop.MenuFigureBounds;var menu=desktop.MenuBounds;
    check(Inside(menu,monitor.Work),"Live menu stays on screen for "+pose+" at "+x);
    // The portrait strip uses the left margin. A wide sleeping pose near the
    // right edge may only leave a full-size slot above or below the character.
    int margin=(int)Math.Round(6*desktop.Dpi),expected=(int)Math.Round(8*desktop.Dpi);
    int left=Math.Max(closed.Left,monitor.Work.Left)+margin+(int)Math.Ceiling(pet.menu.PortraitSpace*desktop.Dpi);
    int right=Math.Min(closed.Right,monitor.Work.Right)-margin;
    bool roomBeside=Math.Max(figure.Left-left,right-figure.Right)>=menu.Width+expected;
    int sideGap=Math.Max(menu.Left-figure.Right,figure.Left-menu.Right);
    int verticalGap=Math.Max(menu.Top-figure.Bottom,figure.Top-menu.Bottom);
    bool aligned=Math.Abs(sideGap-expected)<=2||(!roomBeside&&Math.Abs(verticalGap-expected)<=2);
    check(pet.menu.IsOpen&&aligned&&!SeatPlanner.Overlaps(menu,figure),
     "Live menu clears the silhouette: "+pose+" at "+x+" horizontal="+sideGap+" vertical="+verticalGap+" sideAvailable="+roomBeside+" dpi="+desktop.Dpi);
    check(figure.Width<desktop.PetBounds.Width*.92,"Visible figure excludes transparent side padding: "+pose);
    desktop.CloseMenu();
   }
   pet.manualMotion="A3";desktop.MoveSeat(monitor.Work.Left+monitor.Work.Width*.43,monitor.Work.Top+monitor.Work.Height*.6);
   yield return new WaitForSecondsRealtime(.4f);
   string[] codes={"zh","ja","en"},titles={"薄荷的小屋","ミントのおうち","Mint's cottage"};
   for(int i=0;i<codes.Length;i++){
    desktop.OpenMenu();pet.menu.SelectLanguage(codes[i]);yield return new WaitForSecondsRealtime(.2f);
    check(pet.Language==codes[i]&&pet.menu.MenuTitle==titles[i],"Language control updates the complete menu: "+codes[i]);
    string path=Path.Combine(folder,"menu-language-"+codes[i]+".xml");pet.settings.Save(path);check(Settings.Load(path).UiLanguage==codes[i],"Selected menu language survives settings reload: "+codes[i]);
    double size=desktop.Size;check(pet.menu.ScrollLimit>100,"Fixed menu has scrollable content");
    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,"menu-"+codes[i]+"-top.png"));yield return null;
    var original=desktop.MenuBounds;
    check(desktop.ScrollMenuAt(new Native.Point((original.Left+original.Right)/2,(original.Top+original.Bottom)/2),-120),"Native wheel over menu is consumed: "+codes[i]);
    yield return new WaitForSecondsRealtime(.4f);check(pet.menu.ScrollPosition>45&&desktop.Size==size,"Native wheel queue scrolls settings without zooming Mint: "+codes[i]);
    check(!desktop.ScrollMenuAt(new Native.Point(original.Left-1,original.Top),-120),"Wheel outside menu remains available to the desktop: "+codes[i]);
    pet.menu.ScrollBy(10000);yield return new WaitForSecondsRealtime(.7f);
    check(Mathf.Abs(pet.menu.ScrollPosition-pet.menu.ScrollLimit)<1,"Wheel scroll reaches the last setting: "+codes[i]);
    var current=desktop.MenuBounds;check(current.Left==original.Left&&current.Top==original.Top&&current.Width==original.Width&&current.Height==original.Height,"Scrolling never enlarges or moves the panel: "+codes[i]);
    check(!SeatPlanner.Overlaps(current,desktop.CurrentFigureBounds),"Menu remains clear of the current animated character silhouette: "+codes[i]);
    check(desktop.Size==size,"Menu scroll never zooms the character: "+codes[i]);
    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,"menu-"+codes[i]+"-bottom.png"));yield return null;
    pet.menu.ScrollBy(-10000);yield return new WaitForSecondsRealtime(.7f);check(pet.menu.ScrollPosition<1,"Wheel scroll returns to interval fields: "+codes[i]+" position="+pet.menu.ScrollPosition+" target="+pet.menu.ScrollTarget+" open="+pet.menu.IsOpen);
    desktop.CloseMenu();desktop.OpenMenu();check(pet.Language==codes[i]&&pet.menu.ScrollPosition==0,"Reopening preserves language with a fresh scroll position: "+codes[i]);desktop.CloseMenu();
   }
   pet.manualMotion=null;desktop.Dock(false);pet.ApplySupportPolicy();pet.ChoosePose(4);
   foreach(int special in new[]{MotionLibraryV2.FrontCrossSeatPose,MotionLibraryV2.SideCrossSeatPose,MotionLibraryV2.WSeatPose}){
    pet.ChoosePose(special);
    check(pet.Motion2.DesiredPose==4&&pet.settings.SupportedPosture==4,"Manual requests preserve the ordinary seat when given an automatic-only pose: "+special);
   }
   foreach(string code in codes){
    desktop.OpenMenu();pet.menu.SelectLanguage(code);pet.menu.ScrollBy(10000);yield return new WaitForSecondsRealtime(.8f);
    check(Mathf.Abs(pet.menu.BodyHeight+pet.menu.ScrollLimit-676)<1,"Docked menu ends immediately after the language selector: "+code);
    yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,"menu-"+code+"-docked-bottom.png"));yield return null;
    desktop.CloseMenu();
   }
   pet.SetLanguage(previousLanguage);desktop.Resize(previousSize);pet.manualMotion=null;pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=60;
  }
 }
}
