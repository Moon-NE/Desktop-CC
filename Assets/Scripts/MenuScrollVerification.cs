using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
namespace MintUnityFull {
 internal static class MenuScrollVerification {
  static bool Same(Native.Rect a,Native.Rect b){return a.Left==b.Left&&a.Top==b.Top&&a.Width==b.Width&&a.Height==b.Height;}
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(2);
   pet.SetActions(false,30);pet.SetRelocation(false,5);pet.manualMotion="A3";pet.manualFrame=60;
   var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);desktop.Resize(256);desktop.MoveSeat(monitor.Work.Left+monitor.Work.Width*.45,monitor.Work.Top+monitor.Work.Height*.6);
   yield return new WaitForSecondsRealtime(.5f);
   var menu=pet.menu;
   foreach(int fps in new[]{30,60}){
    desktop.OpenMenu();menu.enabled=false;
    menu.ScrollBy(54);float prior=0;
    for(int i=0;i<fps;i++){menu.AdvanceScroll(1f/fps);check(menu.ScrollPosition>=prior&&menu.ScrollPosition<=54,"Smooth wheel approaches target without reversing or overshooting at "+fps+" frame "+i);prior=menu.ScrollPosition;}
    check(menu.ScrollPosition==54&&menu.ScrollTarget==54,"Wheel settles exactly and stops subpixel drift at "+fps);
    menu.ScrollBy(54);menu.AdvanceScroll(1f/fps);prior=menu.ScrollPosition;menu.ScrollBy(-108);menu.AdvanceScroll(1f/fps);
    check(menu.ScrollPosition<prior,"Wheel reversal responds on the next update at "+fps);
    for(int i=0;i<fps;i++)menu.AdvanceScroll(1f/fps);
    check(menu.ScrollPosition==0,"Reverse wheel settles exactly at the top at "+fps);
    menu.ScrollBy(10000);for(int i=0;i<fps;i++)menu.AdvanceScroll(1f/fps);
    check(menu.ScrollPosition==menu.ScrollLimit,"Bottom clamp has no bounce at "+fps);
    menu.ScrollBy(10000);menu.AdvanceScroll(1f/fps);check(menu.ScrollPosition==menu.ScrollLimit,"Extra wheel at bottom does not jitter at "+fps);
    menu.AdvanceScroll(0);check(!float.IsNaN(menu.ScrollPosition)&&menu.ScrollPosition==menu.ScrollLimit,"Zero-time update preserves a settled scroll position at "+fps);
    menu.ScrollBy(-10000);for(int i=0;i<4;i++)menu.AdvanceScroll(.2f);check(menu.ScrollPosition==0,"Slow frames still finish UI easing using elapsed time at "+fps);
    menu.ScrollBy(10000);menu.AdvanceScroll(.7f);
    check(menu.ScrollPosition==menu.ScrollLimit,"A full-page scroll survives one long render frame at "+fps);
    menu.ScrollBy(-10000);menu.AdvanceScroll(.7f);
    check(menu.ScrollPosition==0,"A full-page reverse scroll survives one long render frame at "+fps);
    menu.enabled=true;desktop.CloseMenu();
   }
   var trace=new StringBuilder("fps,language,frame,scroll,target,painted,panelX,panelY,panelW,panelH\n");
   foreach(int fps in new[]{30,60})foreach(string language in new[]{"zh","ja","en"}){
    pet.SetFps(fps);pet.SetLanguage(language);desktop.OpenMenu();yield return new WaitForSecondsRealtime(.15f);
    var panel=desktop.MenuBounds;double size=desktop.Size;
    var center=new Native.Point((panel.Left+panel.Right)/2,(panel.Top+panel.Bottom)/2);
    check(desktop.ScrollMenuAt(center,-120),"Native menu wheel is consumed at "+fps+" / "+language);
    yield return null; // queued hook work is consumed by the next DesktopShell.Update
    float previous=menu.ScrollPosition;bool monotonic=true,stable=true,pixelAligned=true,targetStable=true;
    for(int i=0;i<30;i++){
     yield return new WaitForEndOfFrame();
     var b=desktop.MenuBounds;float scale=b.Width/menu.Width;
     monotonic&=menu.ScrollPosition>=previous-.001f;previous=menu.ScrollPosition;
     stable&=Same(panel,b);targetStable&=menu.ScrollTarget==54;
     pixelAligned&=Mathf.Abs(menu.PaintedScroll*scale-Mathf.Round(menu.PaintedScroll*scale))<.002f;
     trace.AppendLine(fps+","+language+","+i+","+menu.ScrollPosition+","+menu.ScrollTarget+","+menu.PaintedScroll+","+b.Left+","+b.Top+","+b.Width+","+b.Height);
    }
    check(monotonic&&targetStable,"Layout/Repaint never rewind or retarget a wheel movement: "+fps+" / "+language);
    check(stable&&desktop.Size==size,"Panel stays fixed and character never zooms while scrolling: "+fps+" / "+language);
    check(pixelAligned,"Scrolled text and cards render on whole physical pixels: "+fps+" / "+language);
    check(menu.ScrollPosition==54,"One native notch moves exactly 54 units, once: "+fps+" / "+language);
    menu.ScrollBy(-54);double until=pet.Now+.8;previous=menu.ScrollPosition;monotonic=true;
    while(pet.Now<until&&menu.ScrollPosition>0){yield return null;monotonic&=menu.ScrollPosition<=previous+.001f;previous=menu.ScrollPosition;}
    check(menu.ScrollPosition==0&&monotonic,"Live reverse scroll settles within 0.8 s without oscillation: "+fps+" / "+language);
    desktop.CloseMenu();
   }
   File.WriteAllText(Path.Combine(folder,"scroll-stability.csv"),trace.ToString());pet.SetFps(60);pet.SetLanguage("zh");pet.manualMotion=null;
  }
  internal static IEnumerator Observe(FullPet pet,DesktopShell desktop,string folder){
   var trace=new StringBuilder("time,frame,revision,scroll,target,painted,panelX,panelY,panelW,panelH\n");int frames=0;
   while(true){yield return new WaitForEndOfFrame();if(!pet.menu.IsOpen)continue;var b=desktop.MenuBounds;var menu=pet.menu;
    trace.AppendLine(pet.Now+","+Time.frameCount+","+menu.ScrollRevision+","+menu.ScrollPosition+","+menu.ScrollTarget+","+menu.PaintedScroll+","+b.Left+","+b.Top+","+b.Width+","+b.Height);
    if(++frames%10==0)File.WriteAllText(Path.Combine(folder,"scroll-ui.csv"),trace.ToString());
   }
  }
 }
}
