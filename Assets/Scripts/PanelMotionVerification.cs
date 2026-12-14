using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        static readonly string[] PanelTestIdles = {"A3","B1","B5","M_00","M_08","M_27"};

        internal IEnumerator VerifyPanelMotions(string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.8f);
            pet.VerificationOwnsMotion = true;
            pet.SetQuiet(true);
            pet.SetMouseTracking(false);
            characterChatDirectory = Path.Combine(folder,"panel-motion-chats");
            desktop.Resize(220 / desktop.Dpi);
            var work = Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top).Work;
            desktop.MoveSeat(work.Right-190, work.Top+work.Height*.46);
            yield return new WaitForSecondsRealtime(1);
            var body = desktop.PetBounds;
            var area = new Native.Rect {Left=Math.Max(work.Left,desktop.WindowBounds.Left-64),Right=Math.Min(work.Right,body.Right+40),
                Top=Math.Max(work.Top,body.Top-body.Height/2-25),Bottom=Math.Min(work.Bottom,body.Bottom+body.Height/2+25)};
            bool quick=Array.IndexOf(Environment.GetCommandLineArgs(),"--panel-probe-quick")>=0;
            string[] clips=quick ? new[]{"M_00","M_08"} :
                new[]{"A1","A2","A3","A4","A5","B1","B2","B3","B4","B5","B6","C1","C2","D1","D2","E1","E2","F1","F2","H1","M_00","M_08","M_27"};
            var background=new Color32(73,125,81,255);
            var end=new WaitForEndOfFrame();
            var rows=new List<string>();
            var failures=new List<string>();
            var recent=new List<PanelPixels>(4);
            int sampled=-1;
            Action sample=()=>{
                if(sampled==Time.frameCount)return;
                if(recent.Count==4)recent.RemoveAt(0);
                recent.Add(PanelPixels.Read(pet.Picture,desktop.PetBounds,IsOpen?desktop.MenuBounds:default(Native.Rect)));
                sampled=Time.frameCount;
            };
            var sampler=StartCoroutine(SamplePresentedFrames(sample));
            using(var backdrop=new TransparencyProof(area,background))
            {
                backdrop.Raise(desktop.Handle);
                foreach(bool keqing in new[]{false,true})
                {
                    pet.SelectCharacter(keqing?"keqing":"mint");
                    for(int test=0;test<clips.Length+36;test++)
                    {
                        bool transition=test>=clips.Length;
                        int from=transition?(test-clips.Length)/6:0, to=transition?(test-clips.Length)%6:0;
                        if(transition&&(from==to||quick&&!(from==0&&to==1||from==4&&to==5)))continue;
                        foreach(bool codexPanel in new[]{false,true})
                        {
                            string name=(keqing?"Keqing":"Mint")+" "+(transition?from+"->"+to:clips[test])+" "+(codexPanel?"Codex":"ChatGPT");
                            var player=pet.Motion2;
                            string clip=transition?PanelTestIdles[from]:clips[test];
                            int pose=transition?from:FullPet.PoseForClip(clip);
                            player.SampleForTest(clip,.45f,pose);
                            double elapsed=0;
                            if(transition)player.ChangePose(to,0);
                            Action<double> advance=at=>{
                                if(!transition){player.SampleForTest(clip,.45f+(float)at,pose);return;}
                                while(elapsed+1e-6<at){
                                    double next=Math.Min(at,elapsed+1.0/30);
                                    player.Tick(next,false);player.Evaluate(next,(float)(next-elapsed),Vector2.zero);elapsed=next;
                                }
                            };
                            advance(.12);
                            for(int i=0;i<7;i++)yield return null;
                            string diag=quick&&!keqing&&!codexPanel ? Path.Combine(folder,"panel-diagnose-"+(transition?from+"-"+to:clip)) : null;
                            var before=backdrop.CaptureVisibleFrame(diag==null?null:diag+"-before.png");
                            var stableSurface=desktop.WindowBounds;
                            if(codexPanel){OpenCodex();projectPicker=codexList=activityOpen=false;}
                            else OpenCharacterChat();
                            var panel=desktop.MenuBounds;
                            int resizes=desktop.WindowBounds.Equals(stableSurface)?0:1;
                            int openDiff=0,closeDiff=0,ghost=0,currentLost=0,previousLost=0,activeFrames=0;
                            var visible=PanelPixels.Read(pet.Picture,desktop.PetBounds,IsOpen?desktop.MenuBounds:default(Native.Rect));
                            int covered=0;
                            var region=CreateRectRgn(0,0,0,0);
                            try{
                                for(int i=0;i<4;i++){
                                    var actual=backdrop.CaptureVisibleFrame();
                                    openDiff=Math.Max(openDiff,ChangedFigure(before,actual,area,panel,background));
                                    yield return null;
                                }
                                // Step the actual pose graph; capture the next rendered frame before present.
                                // For a transitioning surface the compositor may still be showing the previous one.
                                foreach(double at in new[]{.24,.39,.55}){
                                    advance(at);yield return null;yield return end;
                                    sample();var next=recent[recent.Count-1];
                                    covered+=next.Covered();
                                    if(GetWindowRgn(desktop.Handle,region)<=0)throw new Exception("Missing panel region: "+name);
                                    currentLost+=next.Clipped(region,desktop.WindowBounds);
                                    previousLost+=visible.Clipped(region,desktop.WindowBounds);
                                    var screen=backdrop.CaptureVisibleFrame(diag==null?null:diag+"-move"+at.ToString("F2")+".png");
                                    int extra=ExtraPixels(screen,area,background,recent);
                                    if(diag!=null)Debug.Log("PANEL_SAMPLE "+name+" t="+at+" extra="+extra+" body="+desktop.PetBounds.Left+","+desktop.PetBounds.Top+" area="+area.Left+","+area.Top+" screen="+Screen.width+"x"+Screen.height+" surface="+desktop.WindowBounds.Width+"x"+desktop.WindowBounds.Height);
                                    ghost=Math.Max(ghost,extra);
                                    visible=next;activeFrames++;
                                }
                                for(int i=0;i<4;i++)yield return null;
                                var opened=backdrop.CaptureVisibleFrame(diag==null?null:diag+"-open.png");panel=desktop.MenuBounds;
                                visible=PanelPixels.Read(pet.Picture,desktop.PetBounds,IsOpen?desktop.MenuBounds:default(Native.Rect));
                                desktop.CloseMenu();
                                if(!desktop.WindowBounds.Equals(stableSurface))resizes++;
                                for(int i=0;i<5;i++){
                                    var actual=backdrop.CaptureVisibleFrame(diag==null?null:diag+"-close"+i+".png");
                                    closeDiff=Math.Max(closeDiff,ChangedFigure(opened,actual,area,panel,background));
                                    if(i==4){
                                        int extra=ExtraPixels(actual,area,background,recent,true);
                                        if(diag!=null){Debug.Log("PANEL_CLOSED "+name+" extra="+extra);visible.Save(diag+"-reference.png",area);}
                                        ghost=Math.Max(ghost,extra);
                                    }
                                    yield return null;
                                }
                                if(transition){
                                    advance(.72);
                                    if(codexPanel)OpenCodex();else OpenCharacterChat();
                                    yield return null;yield return end;
                                    visible=PanelPixels.Read(pet.Picture,desktop.PetBounds,IsOpen?desktop.MenuBounds:default(Native.Rect));
                                    foreach(double at in new[]{1.0,1.3,2.2,3.48,3.55,3.85,4.9,6.3,7.9}){
                                        advance(at);yield return null;yield return end;
                                        sample();var next=recent[recent.Count-1];
                                        covered+=next.Covered();
                                        if(GetWindowRgn(desktop.Handle,region)<=0)throw new Exception("Missing transition region");
                                        currentLost+=next.Clipped(region,desktop.WindowBounds);
                                        previousLost+=visible.Clipped(region,desktop.WindowBounds);
                                        var actual=backdrop.CaptureVisibleFrame(diag==null?null:diag+"-late"+at.ToString("F2")+".png");
                                        int extra=ExtraPixels(actual,area,background,recent);
                                        if(diag!=null && extra>0){Debug.Log("PANEL_LATE "+name+" t="+at+" extra="+extra);next.Save(diag+"-next"+at.ToString("F2")+".png",area);visible.Save(diag+"-prior"+at.ToString("F2")+".png",area);}
                                        ghost=Math.Max(ghost,extra);
                                        visible=next;activeFrames++;
                                    }
                                    desktop.CloseMenu();
                                    if(player.Pose!=to||player.Busy)throw new Exception("Route did not reach its destination: "+name);
                                }
                            }finally{DeleteObject(region);}
                            string row=name+" frames="+activeFrames+" resized="+resizes+" openChanged="+openDiff+" closeChanged="+closeDiff+
                                " clipped="+currentLost+" priorClipped="+previousLost+" covered="+covered+" extra="+ghost;
                            rows.Add(row);
                            if(resizes!=0||openDiff>2||closeDiff>2||currentLost!=0||previousLost!=0||covered!=0||ghost>2)failures.Add(row);
                            if(rows.Count%10==0||quick)Debug.Log("MINT_PANEL_MOTION "+row);
                        }
                    }
                }
            }
            StopCoroutine(sampler);
            string report=Path.Combine(folder,"panel-motion-results.txt");
            File.WriteAllLines(report,rows);
            Debug.Log("MINT_PANEL_CASES "+rows.Count+" failed="+failures.Count);
            check(rows.Count>0 && failures.Count==0,"Panel motion cases "+rows.Count+"; failures "+failures.Count+
                (failures.Count==0?"":"; first "+failures[0]));
        }

        static bool NearPanel(Native.Rect panel,int x,int y){
            return panel.Width>0&&x>=panel.Left-3&&x<panel.Right+3&&y>=panel.Top-3&&y<panel.Bottom+3;
        }

        static int ChangedFigure(Color32[] a,Color32[] b,Native.Rect area,Native.Rect panel,Color32 background){
            int changed=0;
            for(int y=0;y<area.Height;y+=2)for(int x=0;x<area.Width;x+=2){
                if(NearPanel(panel,x+area.Left,y+area.Top))continue;
                int i=y*area.Width+x;
                if(FigurePixel(a[i],background)!=FigurePixel(b[i],background))changed++;
            }
            return changed;
        }

        static IEnumerator SamplePresentedFrames(Action sample){
            var end=new WaitForEndOfFrame();
            while(true){yield return end;sample();}
        }

        static int ExtraPixels(Color32[] screen,Native.Rect area,Color32 background,List<PanelPixels> recent,bool closedOnly=false){
            // Match the complete desktop image to a single presented frame,
            // even if Windows is displaying a frame behind the latest camera pass.
            int best=int.MaxValue;
            for(int i=recent.Count-1;i>=0&&best!=0;i--){
                var frame=recent[i];
                if(closedOnly&&frame.Panel.Width>0)continue;
                int extra=0;
                for(int y=6;y<area.Height-6&&extra<best;y+=3)for(int x=6;x<area.Width-6;x+=3){
                    int sx=x+area.Left,sy=y+area.Top;
                    if(FigurePixel(screen[y*area.Width+x],background)&&!NearPanel(frame.Panel,sx,sy)&&!frame.NearFigure(sx,sy))extra++;
                }
                best=Math.Min(best,extra);
            }
            return best;
        }

        sealed class PanelPixels
        {
            internal Native.Rect Panel;
            Native.Rect rect;
            Color32[] pixels;

            internal static PanelPixels Read(RenderTexture source,Native.Rect bounds,Native.Rect panel){
                var image=new PanelPixels{rect=bounds,Panel=panel};
                var buffer=RenderTexture.GetTemporary(bounds.Width,bounds.Height,0,RenderTextureFormat.ARGB32);
                var texture=new Texture2D(bounds.Width,bounds.Height,TextureFormat.RGBA32,false,true);
                var active=RenderTexture.active;
                try{
                    Graphics.Blit(source,buffer);
                    RenderTexture.active=buffer;
                    texture.ReadPixels(new Rect(0,0,bounds.Width,bounds.Height),0,0,false);
                    image.pixels=texture.GetPixels32();
                }finally{RenderTexture.active=active;RenderTexture.ReleaseTemporary(buffer);Destroy(texture);}
                return image;
            }

            internal int Clipped(IntPtr region,Native.Rect surface){
                int count=0;
                for(int y=0;y<rect.Height;y+=3)for(int x=0;x<rect.Width;x+=3){
                    if(pixels[(rect.Height-1-y)*rect.Width+x].a>=8&&!PtInRegion(region,rect.Left+x-surface.Left,rect.Top+y-surface.Top))count++;
                }
                return count;
            }

            internal int Covered(){
                int count=0;
                for(int y=Math.Max(rect.Top,Panel.Top);y<Math.Min(rect.Bottom,Panel.Bottom);y++)
                    for(int x=Math.Max(rect.Left,Panel.Left);x<Math.Min(rect.Right,Panel.Right);x++)
                        if(pixels[(rect.Bottom-1-y)*rect.Width+x-rect.Left].a>=8)count++;
                return count;
            }

            internal void Save(string path,Native.Rect area){
                var image=new Texture2D(area.Width,area.Height,TextureFormat.RGBA32,false);
                var result=new Color32[area.Width*area.Height];
                for(int y=0;y<area.Height;y++)for(int x=0;x<area.Width;x++){
                    int sx=area.Left+x,sy=area.Bottom-1-y;
                    if(rect.Contains(sx,sy))result[y*area.Width+x]=pixels[(rect.Bottom-1-sy)*rect.Width+sx-rect.Left];
                }
                image.SetPixels32(result);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());Destroy(image);
            }

            internal bool NearFigure(int sx,int sy){
                int x=sx-rect.Left,y=rect.Bottom-1-sy;
                for(int yy=Math.Max(0,y-2);yy<=Math.Min(rect.Height-1,y+2);yy++)
                    for(int xx=Math.Max(0,x-2);xx<=Math.Min(rect.Width-1,x+2);xx++)
                        if(pixels[yy*rect.Width+xx].a>1)return true;
                return false;
            }
        }
    }
}
