using System;
namespace MintUnityFull {
 internal static class MenuPlacement {
  internal static Native.Rect ExpandedBeside(Native.Rect work, Native.Rect figure, double dpi){
   int margin=Math.Max(1,(int)Math.Round(6*dpi)), gap=Math.Max(1,(int)Math.Round(10*dpi));
   var area=new Native.Rect{Left=work.Left+margin,Right=work.Right-margin,Top=work.Top+margin,Bottom=work.Bottom-margin};
   int desiredW=Math.Max(1,(int)Math.Round(820*dpi)),desiredH=Math.Max(1,(int)Math.Round(620*dpi));
   Native.Rect best=default(Native.Rect);
   double bestScore=0;
   for(int side=0;side<4;side++){
    var space=area;
    switch(side){
     case 0: space.Left=Math.Max(space.Left,figure.Right+gap);break;
     case 1: space.Right=Math.Min(space.Right,figure.Left-gap);break;
     case 2: space.Bottom=Math.Min(space.Bottom,figure.Top-gap);break;
     case 3: space.Top=Math.Max(space.Top,figure.Bottom+gap);break;
    }
    int w=Math.Min(desiredW,space.Width),h=Math.Min(desiredH,space.Height);
    if(w<=0||h<=0)continue;
    double fit=Math.Min(w/(double)desiredW,h/(double)desiredH);
    // Choose the more readable shape, giving sides priority at similar sizes.
    double score=fit*(side<2?1.25:1.0)+.05*w/desiredW+.05*h/desiredH;
    if(score<=bestScore)continue;
    int x=side==0?space.Left:side==1?space.Right-w:Math.Max(space.Left,Math.Min((figure.Left+figure.Right-w)/2,space.Right-w));
    int y=side==2?space.Bottom-h:side==3?space.Top:Math.Max(space.Top,Math.Min((figure.Top+figure.Bottom-h)/2,space.Bottom-h));
    best=new Native.Rect{Left=x,Top=y,Right=x+w,Bottom=y+h};
    bestScore=score;
   }
   // Only a figure occupying almost the entire work area needs an overlapping fallback.
   if(best.Width<250*dpi||best.Height<205*dpi){
    int w=Math.Max(1,Math.Min(desiredW,area.Width)),h=Math.Max(1,Math.Min(desiredH,area.Height));
    int x=figure.Left+figure.Right<area.Left+area.Right?area.Right-w:area.Left;
    int y=Math.Max(area.Top,Math.Min(figure.Top,area.Bottom-h));
    best=new Native.Rect{Left=x,Top=y,Right=x+w,Bottom=y+h};
   }
   return best;
  }
  internal static Native.Rect WithPanelSpace(Native.Rect body,int seatY,double dpi){
   // DWM can display the previous image immediately after moving the window.
   // Give it the same character offset and surface size on both sides of the screen.
   int side=(int)Math.Ceiling((Math.Max(PetMenu.PanelWidth,PetMenu.CodexWidth)+8)*dpi);
   int vertical=(int)Math.Ceiling((Math.Max(PetMenu.PanelHeight,PetMenu.CodexHeight)+14)*dpi);
   return new Native.Rect{Left=body.Left-side,Right=body.Right+side,
    Top=Math.Min(body.Top,seatY-vertical),Bottom=Math.Max(body.Bottom,seatY+vertical)};
  }
  internal static Native.Rect Beside(Native.Rect work,Native.Rect figure,int width,int height,int gap,int margin){
   var area=new Native.Rect{Left=work.Left+margin,Top=work.Top+margin,Right=work.Right-margin,Bottom=work.Bottom-margin};
   var regions=new[]{new Native.Rect{Left=Math.Max(area.Left,figure.Right+gap),Top=area.Top,Right=area.Right,Bottom=area.Bottom},new Native.Rect{Left=area.Left,Top=area.Top,Right=Math.Min(area.Right,figure.Left-gap),Bottom=area.Bottom},new Native.Rect{Left=area.Left,Top=area.Top,Right=area.Right,Bottom=Math.Min(area.Bottom,figure.Top-gap)},new Native.Rect{Left=area.Left,Top=Math.Max(area.Top,figure.Bottom+gap),Right=area.Right,Bottom=area.Bottom}};
   int chosen=-1;double scale=0;
   // Prefer a full-width side card; above/below is the next choice. In small
   // work areas shrink into free space, never clamp the card over the figure.
   for(int i=0;i<regions.Length;i++)if(regions[i].Width>=width&&regions[i].Height>=Math.Min(height,180.0*width/270)){chosen=i;scale=1;break;}
   if(chosen<0)for(int i=0;i<regions.Length;i++){double fit=Math.Min(1,Math.Min(regions[i].Width/(double)width,regions[i].Height/(180.0*width/270)));if(fit>scale){scale=fit;chosen=i;}}
   if(chosen<0)return new Native.Rect{Left=area.Left,Right=area.Left,Top=area.Top,Bottom=area.Top};
   var region=regions[chosen];width=Math.Max(1,(int)Math.Floor(width*scale));height=Math.Max(1,Math.Min((int)Math.Floor(height*scale),region.Height));
   int x=chosen==1?region.Right-width:chosen==0?region.Left:Math.Max(region.Left,Math.Min(figure.Left,region.Right-width));
   int y=chosen==2?region.Bottom-height:chosen==3?region.Top:Math.Max(region.Top,Math.Min(figure.Top+Math.Min((int)(figure.Height*.1),gap*2),region.Bottom-height));
   return new Native.Rect{Left=x,Top=y,Right=x+width,Bottom=y+height};
  }
 }
}
