using System;
using UnityEngine;
namespace MintUnityFull {
 // Movement is measured in character-size units, independent of FPS and display DPI.
 // Stationary hover, one-way crossings and movement while holding a button do not pet.
 internal sealed class StrokeGesture {
  Vector2 previous,direction;double last,lastMove,started,nextAt;float distance;int reversals;bool tracking;
  internal int Count {get;private set;}
  internal void Reset(){tracking=false;distance=0;reversals=0;direction=Vector2.zero;}
  internal bool Sample(Vector2 point,float scale,bool eligible,double now){
   if(!eligible||scale<=0){Reset();return false;}
   if(!tracking||now-last>.15||now<last){previous=point;last=lastMove=started=now;tracking=true;distance=0;reversals=0;direction=Vector2.zero;return false;}
   float dt=(float)(now-last);Vector2 delta=(point-previous)/scale;previous=point;last=now;
   if(dt<=0)return false;
   float length=delta.magnitude;
   if(length>6*dt||now-lastMove>.28){distance=0;reversals=0;direction=Vector2.zero;started=now;}
   if(length>6*dt)return false;
   if(length<.001f)return false;
   lastMove=now;
   if(direction.sqrMagnitude>0&&Vector2.Dot(direction,delta.normalized)<-.35f)reversals++;
   direction=delta.normalized;distance+=length;
   if(now<nextAt||now-started<.22||distance<.22f||reversals<1)return false;
   Count++;nextAt=now+2.8;Reset();return true;
  }
 }
 internal sealed class MouseTouch:IDisposable {
  readonly FullPet pet;readonly DesktopShell desktop;readonly StrokeGesture gesture=new StrokeGesture();
  Texture2D heart;double effectAt=-100;Vector2 effectPoint;Native.Rect lastBounds;
  internal int Count {get;private set;}
  internal MouseTouch(FullPet pet,DesktopShell desktop){this.pet=pet;this.desktop=desktop;}
  internal void Reset(){gesture.Reset();effectAt=-100;}
  internal bool Eligible {get{return desktop.Ready&&desktop.PointerAvailable&&!desktop.RevealPending&&!pet.CharacterHidden&&!desktop.Pressed&&!pet.menu.IsOpen&&!pet.settings.QuietMode&&!pet.Busy&&!pet.Motion2.IsExiting&&!pet.Roaming.Active&&!pet.Catalog&&!pet.Verify&&!pet.Benchmark&&pet.manualAsset<0&&pet.manualMotion==null;}}
  internal void Tick(double now){
   var bounds=desktop.PetBounds;var pointer=desktop.PointerPosition;
   // Never interpret a moving/resizing character under a still pointer as a stroke.
   bool stable=Math.Abs(bounds.Left-lastBounds.Left)<3&&Math.Abs(bounds.Top-lastBounds.Top)<3&&Math.Abs(bounds.Width-lastBounds.Width)<3;lastBounds=bounds;
   bool buttons=(Native.GetAsyncKeyState(1)&0x8000)!=0||(Native.GetAsyncKeyState(2)&0x8000)!=0||(Native.GetAsyncKeyState(4)&0x8000)!=0;
   bool hit=Eligible&&stable&&!buttons&&desktop.HitScreen((int)pointer.x,(int)pointer.y);
   if(gesture.Sample(pointer,bounds.Width/1.4f,hit,now))Respond(pointer,now);
  }
  internal bool Respond(Vector2 screenPoint,double now){
   if(!pet.Motion2.Stroke(now))return false;
   var bounds=desktop.PetBounds;effectPoint=new Vector2(Mathf.Clamp01((screenPoint.x-bounds.Left)/Math.Max(1,bounds.Width)),Mathf.Clamp01((screenPoint.y-bounds.Top)/Math.Max(1,bounds.Height)));
   effectAt=now;Count++;pet.Voice.Play(VoiceCue.Stroke);pet.RestartTimers();return true;
  }
  internal void Draw(Rect area,float opacity){
   float age=(float)(pet.Now-effectAt);if(age<0||age>1.25f||pet.menu.IsOpen||desktop.Pressed||pet.Motion2.IsExiting)return;
   if(!heart)CreateHeart();
   var color=GUI.color;GUI.BeginGroup(area);
   for(int i=0;i<3;i++){
    float t=age-i*.12f;if(t<0||t>1)continue;
    float size=Mathf.Clamp(area.width*.026f,9,20)*(1+.18f*Mathf.Sin(t*Mathf.PI));
    float x=effectPoint.x*area.width+(i-1)*size*1.4f+Mathf.Sin(t*3+i)*4;
    float y=effectPoint.y*area.height-size*1.7f-t*area.height*.11f;
    GUI.color=new Color(1,1,1,Mathf.Sin(t*Mathf.PI)*opacity*.88f);GUI.DrawTexture(new Rect(x-size*.5f,y-size*.5f,size,size),heart);
   }
   GUI.EndGroup();GUI.color=color;
  }
  void CreateHeart(){
   const int n=48;heart=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Mint touch hearts",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
   var pixels=new Color32[n*n];
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
    int inside=0;for(int sy=0;sy<4;sy++)for(int sx=0;sx<4;sx++){
     float px=((x+(sx+.5f)/4)/n*2-1)*1.25f,py=((y+(sy+.5f)/4)/n*2-1)*1.25f;
     float q=px*px+py*py-1;if(q*q*q-px*px*py*py*py<=0)inside++;
    }
    pixels[y*n+x]=new Color32(255,151,190,(byte)(inside*255/16));
   }
   heart.SetPixels32(pixels);heart.Apply(false,true);
  }
  public void Dispose(){if(heart)UnityEngine.Object.Destroy(heart);}
 }
}
