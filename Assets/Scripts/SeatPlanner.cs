using System;
using System.Collections.Generic;
namespace MintUnityFull {
 internal sealed class SeatLocation {
  internal IntPtr Window;internal double X,Y,Ratio;internal bool Taskbar;
 }
 internal static class SeatPlanner {
  internal static bool Overlaps(Native.Rect a,Native.Rect b){return a.Left<b.Right&&a.Right>b.Left&&a.Top<b.Bottom&&a.Bottom>b.Top;}
  internal static List<SeatLocation> Collect(List<Native.Surface> windows,Native.MonitorInfo monitor,double pixels,bool includeTaskbar=true){
   var result=new List<SeatLocation>();var work=monitor.Work;
   int half=(int)Math.Ceiling(pixels*.65),headroom=(int)Math.Ceiling(pixels*1.05);
   for(int i=0;i<windows.Count;i++){
    var surface=windows[i];var r=surface.Bounds;
    int left=Math.Max(work.Left+half+8,r.Left+half+8),right=Math.Min(work.Right-half-8,r.Right-half-8);
    if(left>right||r.Top-headroom<work.Top||r.Top>=work.Bottom-12)continue;
    foreach(double fraction in new[]{.2,.5,.8}){
     int x=(int)Math.Round(left+(right-left)*fraction);var clearance=new Native.Rect{Left=x-half,Right=x+half,Top=r.Top-headroom,Bottom=r.Top+10};bool covered=false;
     for(int j=0;j<i;j++)if(Overlaps(clearance,windows[j].Bounds)){covered=true;break;}
     if(!covered)result.Add(new SeatLocation{Window=surface.Handle,X=x,Y=r.Top,Ratio=(x-r.Left)/(double)r.Width});
    }
   }
   if(includeTaskbar){
    foreach(double fraction in new[]{.2,.5,.8}){
     var bar=TaskbarSeat(monitor,pixels,fraction);if(bar!=null)result.Add(bar);
    }
   }
   return result;
  }
  internal static double TaskbarMoveDistance(Native.MonitorInfo monitor,double pixels){
   double span=monitor.Work.Width-2*(Math.Ceiling(pixels*.65)+8);
   return Math.Min(Math.Max(80,pixels*.4),span*.30);
  }
  internal static SeatLocation TaskbarSeat(Native.MonitorInfo monitor,double pixels,double ratio){
   var work=monitor.Work;double margin=Math.Ceiling(pixels*.65)+8;
   if(monitor.Monitor.Bottom-work.Bottom<3||work.Height<Math.Ceiling(pixels*1.05)||work.Width<2*margin+16)return null;
   return new SeatLocation{Taskbar=true,X=work.Left+margin+(work.Width-2*margin)*ratio,Y=work.Bottom,Ratio=ratio};
  }
  internal static SeatLocation RandomTaskbarSeat(Native.MonitorInfo monitor,double pixels,double x,double y,Random random){
   var left=TaskbarSeat(monitor,pixels,0);if(left==null)return null;
   var right=TaskbarSeat(monitor,pixels,1);
   double span=right.X-left.X,at=random.NextDouble();
   if(Math.Abs(left.Y-y)<30){
    double gap=TaskbarMoveDistance(monitor,pixels);
    double before=Math.Max(0,Math.Min(span,x-gap-left.X));
    double after=Math.Max(0,Math.Min(span,right.X-x-gap));
    if(before+after<=0)return null;
    double offset=at*(before+after);
    at=(offset<before?offset:span-after+(offset-before))/span;
   }
   return TaskbarSeat(monitor,pixels,at);
  }

 }
}
