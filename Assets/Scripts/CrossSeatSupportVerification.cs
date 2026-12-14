using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
 internal static class CrossSeatSupportVerification {
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string title);
    static Native.Rect TaskbarBounds(Native.Rect monitor){
      int x=monitor.Left+monitor.Width/2;
      foreach(string name in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
        var handle=IntPtr.Zero;
        while((handle=FindWindowEx(IntPtr.Zero,handle,name,null))!=IntPtr.Zero)
          if(Native.GetWindowRect(handle,out var r)&&r.Left<=x&&r.Right>x&&r.Top<monitor.Bottom&&r.Bottom>=monitor.Bottom-5)return r;
      }
      throw new InvalidDataException("No physical Explorer taskbar on the selected monitor");
    }
    internal static Vector3 LowBand(List<Vector3> points){
        float lowest=points.Min(p=>p.y);
        var sum=Vector3.zero;int count=0;
        foreach(var p in points)if(p.y<=lowest+.004f){sum+=p;count++;}
        return sum/count;
    }
    const int Front=MotionLibraryV2.FrontCrossSeatPose, Side=MotionLibraryV2.SideCrossSeatPose;
    static string Arg(string name,string fallback){
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,name);
        return i>=0&&i+1<args.Length?args[i+1]:fallback;
    }
    sealed class ContactFrame {
      public Vector2 pelvis;public float left,right,bottom,legacy,kneeLeft,kneeRight;
    }
    static void CheckTransfer(List<Vector3> trace,string label,List<string> failures){
      float oldGap=trace.OrderBy(v=>v.x).First().y,crossGap=trace.OrderByDescending(v=>v.x).First().y;
      float low=Mathf.Min(oldGap,crossGap)-1.5f,high=Mathf.Max(oldGap,crossGap)+1.5f;
      for(int i=0;i<trace.Count;i++){
        var v=trace[i];float gap=v.x<=.02f?v.z:v.y;
        bool seated=v.x<=.02f||v.x>=.25f;
        if(seated?Mathf.Abs(gap)>2f:gap<low||gap>high){failures.Add(label+" support gap "+gap.ToString("F2")+"px at weight "+v.x.ToString("F3"));break;}
        if(i>0&&Mathf.Abs(v.y-trace[i-1].y)>3f){failures.Add(label+" support point moved over 3px within one frame at "+i);break;}
      }
    }
    static ContactFrame Sample(FullPet pet,DesktopShell desktop,Mesh baked,int[][] regions,int[] legacy,Dictionary<string,Transform> bones,float scale,Native.Rect bounds){
      var draw=desktop.PetGuiRect;
      Vector2 Pixel(Vector3 world){var v=pet.modelCamera.WorldToViewportPoint(world);return new Vector2(bounds.Left+draw.x+draw.width*v.x,bounds.Top+draw.y+draw.height*(1-v.y));}
      pet.skin.BakeMesh(baked);var vertices=baked.vertices;
      Vector3 W(int i)=>pet.skin.transform.TransformPoint(vertices[i]);
      var hip=(bones["左足"].position+bones["右足"].position)*.5f;
      var patch=regions[0].Select(W).Where(p=>new Vector2(p.x-hip.x,p.z-hip.z).sqrMagnitude<.0196f*scale*scale).ToList();
      var contact=LowBand(patch);
      float Knee(int index,string side){
        if(regions.Length<=index)return 0;
        var joint=bones[side+"ひざ"].position;
        var points=regions[index].Select(W).Where(p=>(p-joint).sqrMagnitude<.017f*scale*scale).ToList();
        return points.Count>0?Pixel(LowBand(points)).y:float.NaN;
      }
      return new ContactFrame{pelvis=Pixel(contact),bottom=patch.Where(p=>p.y<contact.y+.012f).Max(p=>Pixel(p).y),
        kneeLeft=Knee(3,"左"),kneeRight=Knee(4,"右"),
        left=regions[1].Max(i=>Pixel(W(i)).y),right=regions[2].Max(i=>Pixel(W(i)).y),
        legacy=legacy.Max(i=>Pixel(W(i)).y)};
    }
    static float DuckSupportGap(ContactFrame frame,float edgeY,float weight,float amount){
      float Smooth(float x){x=Mathf.Clamp01(x);return x*x*x*(x*(x*6-15)+10);}
      float glute=frame.pelvis.y-edgeY;
      float chair=Mathf.Lerp(frame.legacy-edgeY,glute,Smooth(weight/.13f));
      float knee=(frame.kneeLeft+frame.kneeRight)*.5f-edgeY;
      float upright=Mathf.Lerp(chair,knee,Smooth((weight-.18f)/.4f));
      return Mathf.Lerp(upright,glute,Smooth((amount-.65f)/.32f));
    }
    static IEnumerator Routine(FullPet pet,DesktopShell desktop,string output,string meta,List<string> failures){
      bool duck=Array.IndexOf(Environment.GetCommandLineArgs(),"--wseat-support-only")>=0;
      var baked=new Mesh();
      try{
       using(var log=new StreamWriter(Path.Combine(output,"edge.csv"))){
         log.WriteLine("role,pose,surface,size,phase,edgeY,pelvisY,leftShoeY,rightShoeY,pelvisBottomProjectedY,pelvisGap,pelvisX,nativeL,nativeT,nativeR,nativeB,compositeX,compositeY,compositeW,compositeH,workBottom,captureDepth,dpiScale,leftKneePx,rightKneePx");
         var saved=Settings.Load(Arg("--cross-position",Settings.FilePath));
         if(!double.IsNaN(saved.X)&&!double.IsNaN(saved.Y)){var preferred=Native.MonitorAt(saved.X,saved.Y).Work;desktop.MoveSeat(preferred.Left+preferred.Width*.5,preferred.Top+preferred.Height*.6);desktop.Dock(false);}
         foreach(bool keqing in new[]{false,true}){
          pet.SelectCharacter(keqing?"keqing":"mint");
          string role=keqing?"Keqing":"Mint";
          int[][] regions=new int[duck?5:3][];
          using(var r=new BinaryReader(File.OpenRead(Path.Combine(meta,role+".support"))))
            for(int i=0;i<regions.Length;i++){int n=r.ReadInt32();regions[i]=new int[n];for(int j=0;j<n;j++)regions[i][j]=r.ReadInt32();}
          var bones=pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
          var data=pet.motionLibrary.supportContacts?pet.motionLibrary.supportContacts:Resources.Load<SupportContactData>("MintSupportContact");
          var legacy=Enumerable.Range(0,data.vertexIndices.Length).Where(i=>(data.groups[i]&1)!=0).Select(i=>data.vertexIndices[i]).ToArray();
          float scale=Vector3.Distance(bones["左腕"].position,bones["左ひじ"].position)/.215f;
          foreach(bool window in new[]{false,true}){
           desktop.Dock(false);
           var monitor=Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top);
           var work=monitor.Work;
           var rect=new Native.Rect{Left=work.Left+work.Width/6,Right=work.Right-work.Width/6,Top=work.Top+work.Height/2,Bottom=work.Bottom-work.Height/6};
           using(var host=window?new TransparencyProof(rect,new Color32(184,201,219,255),true,true):null){
            Native.Rect surface=monitor.Monitor;surface.Top=work.Bottom;
            if(duck&&!window)surface=TaskbarBounds(monitor.Monitor);
            if(window){
             host.Raise(desktop.Handle);yield return null;
             if(!Native.Usable(host.Handle,desktop.Handle,out surface))throw new Exception("Could not measure the native test window");
             int mid=(surface.Left+surface.Right)/2;
             desktop.MoveSeat(mid,surface.Top);
             desktop.Snap(new Native.Point(mid,surface.Top));
             if(!desktop.OnWindow)throw new Exception("Could not snap to the native test window");
            }
            foreach(double size in new[]{112d,256d,saved.Size,448d}.Distinct()){
             desktop.Resize(size);yield return new WaitForSecondsRealtime(.55f);
             foreach(int pose in duck?new[]{MotionLibraryV2.WSeatPose}:new[]{MotionLibraryV2.FrontCrossSeatPose,MotionLibraryV2.SideCrossSeatPose}){
              string clip=duck?MotionLibraryV2.WSeatClip:pose==MotionLibraryV2.FrontCrossSeatPose?MotionLibraryV2.FrontCrossSeatClip:MotionLibraryV2.SideCrossSeatClip;
              pet.Motion2.ChangePose(pose,pet.Now);
              foreach(float phase in duck?new[]{0f,.75f,1.5f,2.25f}:new[]{0f,1f,2f,3f}){
               pet.Motion2.SampleForTest(clip,phase,pose);pet.UpdateCamera();pet.UpdateMouseGaze(0);
               desktop.Follow();yield return new WaitForEndOfFrame();
               if(window?!desktop.OnWindow:!desktop.OnTaskbar)throw new Exception("Native support changed while measuring");
               if(!Native.GetWindowRect(desktop.Handle,out var bounds))throw new Exception("No native player rectangle");
               var draw=desktop.PetGuiRect;
               var reading=Sample(pet,desktop,baked,regions,legacy,bones,scale,bounds);var pixel=reading.pelvis;
               float deep=reading.bottom,left=reading.left,right=reading.right;
               float gap=pixel.y-surface.Top;
               string kind=window?"window":"taskbar";
               log.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6:F2},{7:F2},{8:F2},{9:F2},{10:F2},{11:F2},{12},{13},{14},{15},{16},{17},{18},{19},{20},{21},{22:F2},{23:F2},{24:F2}",role,pose,kind,size,phase,surface.Top,pixel.y,left,right,deep,gap,pixel.x,bounds.Left,bounds.Top,bounds.Right,bounds.Bottom,draw.x,draw.y,draw.width,draw.height,work.Bottom,Math.Min(window?48:72,surface.Height),desktop.Dpi,reading.kneeLeft,reading.kneeRight));
               log.Flush();
               if(Math.Abs(gap)>2)failures.Add(role+" "+kind+" "+pose+"/"+size+" phase "+phase+" projected pelvis gap "+gap.ToString("F2")+"px");
               if(phase!=0||size!=448)continue;
               int half=Mathf.RoundToInt((float)desktop.Dpi*171),aboveHeight=Mathf.RoundToInt((float)desktop.Dpi*232);
               var capture=new Native.Rect{Left=Math.Max(surface.Left,(int)pixel.x-half),Right=Math.Min(surface.Right,(int)pixel.x+half),Top=surface.Top-aboveHeight,Bottom=surface.Top};
               using(var above=new TransparencyProof(capture,new Color32(232,238,244,255))){
                 above.Raise(desktop.Handle);yield return new WaitForSecondsRealtime(.18f);yield return new WaitForEndOfFrame();
                 string label=role+"-"+kind+"-"+pose;
                 try{above.CaptureSupportEdge(Path.Combine(output,label+".png"),surface,Math.Min(window?48:72,surface.Height));}
                 catch(Exception e){failures.Add(label+" native capture failed: "+e.Message);}
               }
              }
             }
            }
            if(!window){
             using(var trace=new StreamWriter(Path.Combine(output,role+"-transition-edge.csv"))){
              trace.WriteLine("route,frame,weight,edgeY,pelvisGapPx,legacyGluteGapPx,lowestPatchGapPx,leftShoePx,rightShoePx,leftKneePx,rightKneePx,seatAmount,clip");
              foreach(var route in duck?new[]{(1,MotionLibraryV2.WSeatPose),(MotionLibraryV2.WSeatPose,1)}:new[]{(1,Front),(Front,1),(Front,Side),(Side,Front)}){
               int from=route.Item1,to=route.Item2;
               var samples=new List<Vector3>();float worstDuckGap=0;int worstDuckFrame=0;
               string clip=from==1?"B1":from==MotionLibraryV2.WSeatPose?MotionLibraryV2.WSeatClip:from==Front?MotionLibraryV2.FrontCrossSeatClip:MotionLibraryV2.SideCrossSeatClip;
               pet.Motion2.SampleForTest(clip,.37f,from);pet.UpdateCamera();pet.Motion2.ChangePose(to,pet.Now);
               double start=pet.Now;
               for(int f=0;f<=(duck?1000:330);f++){
                double at=start+f/60d;pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);
                pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,600,600),new Vector2(300,300),false,1f/60);desktop.Follow();
                if(!Native.GetWindowRect(desktop.Handle,out var native))throw new Exception("Lost native support rectangle");
                var m=Sample(pet,desktop,baked,regions,legacy,bones,scale,native);
                float weight=duck?pet.Motion2.WSeatWeight:pet.Motion2.CrossSeatWeight;
                if(duck){
                 float gap=DuckSupportGap(m,surface.Top,weight,pet.Motion2.WSeatAmount);
                 if(float.IsNaN(gap)||float.IsInfinity(gap))throw new InvalidDataException(role+" missing native knee or pelvis");
                 if(Mathf.Abs(gap)>Mathf.Abs(worstDuckGap)){worstDuckGap=gap;worstDuckFrame=f;}
                }
                samples.Add(new Vector3(weight,m.pelvis.y-surface.Top,m.legacy-surface.Top));
                trace.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0}-{1},{2},{3:F4},{4},{5:F3},{6:F3},{7:F3},{8:F3},{9:F3},{10:F3},{11:F3},{12:F4},{13}",
                 from,to,f,weight,surface.Top,m.pelvis.y-surface.Top,m.legacy-surface.Top,m.bottom-surface.Top,m.left-surface.Top,m.right-surface.Top,m.kneeLeft-surface.Top,m.kneeRight-surface.Top,duck?pet.Motion2.WSeatAmount:0,pet.Motion2.ClipName));
                if((duck&&from==1||from==1&&to==Front||from==Front&&to==Side)&&(f==39||f==78||f==117)){
                 int half=Mathf.RoundToInt((float)desktop.Dpi*180),h=Mathf.RoundToInt((float)desktop.Dpi*245);
                 var region=new Native.Rect{Left=(int)m.pelvis.x-half,Right=(int)m.pelvis.x+half,Top=surface.Top-h,Bottom=surface.Top};
                 using(var back=new TransparencyProof(region,new Color32(232,238,244,255))){
                  back.Raise(desktop.Handle);yield return new WaitForSecondsRealtime(.15f);yield return new WaitForEndOfFrame();
                  try{back.CaptureSupportEdge(Path.Combine(output,role+"-move-"+from+"-"+to+"-"+f+".png"),surface,Math.Min(72,surface.Height));}
                  catch(Exception e){failures.Add(role+" transition native image "+e.Message);}
                 }
                }
                if(!pet.Busy&&pet.Motion2.Pose==to)break;
                if(f%10==9)yield return null;
               }
               if(!duck)CheckTransfer(samples,role+" "+from+"-"+to,failures);
               else{
                if(pet.Busy||pet.Motion2.Pose!=to)failures.Add(role+" native transition incomplete "+from+"-"+to);
                if(Mathf.Abs(worstDuckGap)>2.5f)failures.Add(role+" "+from+"-"+to+" native load-bearing patch "+worstDuckGap.ToString("F2")+"px at frame "+worstDuckFrame);
               }
              }
             }
            }
           }
          }
         }
       }
      } finally{UnityEngine.Object.Destroy(baked);}
    }
    internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
      yield return new WaitForSecondsRealtime(.8f);
      pet.VerificationOwnsMotion=true;pet.SetActions(false,30);pet.SetRelocation(false,5);
      string output=Path.GetFullPath(Arg("--cross-output",Path.Combine(folder,"CrossSeatSupport")));
      Directory.CreateDirectory(output);
      var failures=new List<string>();
      var inner=Routine(pet,desktop,output,Path.GetFullPath(Arg("--cross-metadata",output)),failures);
      while(inner.MoveNext())yield return inner.Current;
      File.WriteAllText(Path.Combine(output,"support-result.txt"),failures.Count==0?"PASS":string.Join("\n",failures));
      check(failures.Count==0,"Pelvis meets native taskbar and window edge at three sizes on both characters: "+string.Join(" | ",failures));
    }
 }
}
