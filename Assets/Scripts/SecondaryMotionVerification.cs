using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace MintUnityFull {
 internal static class SecondaryMotionVerification {
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(1);bool enabled=pet.enabled;pet.enabled=false;pet.manualAsset=-1;pet.manualMotion=null;
   var hair=new List<Transform>();foreach(var t in pet.model.GetComponentsInChildren<Transform>())if((t.name.Contains("_hair")||t.name.Contains("辫髮_")||t.name.Contains("侧髪_"))&&!t.name.Contains("-")&&!t.name.EndsWith("先"))hair.Add(t);
   var previous=new Quaternion[hair.Count];var metrics=new System.Text.StringBuilder();
   try{
    foreach(int fps in new[]{20,30,60})foreach(string clip in new[]{"A1","A2","A3","A4"}){
     pet.Motion2.Enter(0,0);pet.Motion2.SampleForTest(clip,0,0);float step=1f/fps,peakStep=0;
     for(int i=0;i<hair.Count;i++)previous[i]=hair[i].localRotation;
     for(int f=0;f<fps*6;f++){
      pet.Motion2.Evaluate(f*step,step,Vector2.zero);
      for(int i=0;i<hair.Count;i++){if(f>fps)peakStep=Mathf.Max(peakStep,Quaternion.Angle(previous[i],hair[i].localRotation));previous[i]=hair[i].localRotation;}
     }
     check(peakStep<70f/fps+.05f,"Standing hair has no single-frame flick at "+fps+" FPS / "+clip+": "+peakStep.ToString("F3")+" deg");
     float restJitter=0;
     for(int f=0;f<fps*5;f++){
      pet.Motion2.Evaluate(8,step,Vector2.zero);
      for(int i=0;i<hair.Count;i++){if(f>fps*3)restJitter=Mathf.Max(restJitter,Quaternion.Angle(previous[i],hair[i].localRotation));previous[i]=hair[i].localRotation;}
     }
     check(restJitter<.12f,"Stationary hair settles instead of feeding collision oscillation: "+fps+" / "+clip+" = "+restJitter.ToString("F4"));
     check(pet.Motion2.Rig.FrontHairDeflection<3,"Standing bangs keep the natural silhouette: "+fps+" / "+clip);
     metrics.AppendLine(clip+" fps="+fps+" maxHairStep="+peakStep+" restJitter="+restJitter);yield return null;
    }
    foreach(int fps in new[]{20,30,60}){
     pet.Motion2.SampleForTest("A3",0,0);pet.Motion2.Tick(0,true,GrabKind.Body);float peak=0,displacement=0;
     for(int f=0;f<fps*6;f++){
      double now=f/(double)fps;bool dragging=now<1.5;pet.Motion2.Tick(now,dragging,GrabKind.Body);pet.Motion2.Evaluate(now,1f/fps,dragging?new Vector2(900,600):Vector2.zero);
      peak=Mathf.Max(peak,pet.Motion2.Rig.ChestDeflection);displacement=Mathf.Max(displacement,pet.Motion2.Rig.ChestDisplacement);
     }
     check(peak>20&&peak<=28.001f,"Motion produces a stronger bounded chest swing at "+fps+" FPS: "+peak.ToString("F2"));
     check(displacement>.015f&&displacement<=.02601f,"Chest surface displacement is visibly larger at "+fps+" FPS: "+displacement.ToString("F4")+" m");
     check(pet.Motion2.Rig.ChestDeflection<3,"Chest rebound settles after the body stops at "+fps+" FPS");
     metrics.AppendLine("chest fps="+fps+" angle="+peak+" displacement="+displacement);yield return null;
    }
    pet.Motion2.SampleForTest("A3",0,0);pet.Motion2.Tick(0,true,GrabKind.Body);
    for(int f=0;f<=27;f++)pet.Motion2.Evaluate(f/60.0,1f/60,new Vector2(900,600));
    var chestBones=new List<Transform>();foreach(var t in pet.model.GetComponentsInChildren<Transform>())if(t.name=="左胸上2"||t.name=="右胸上2")chestBones.Add(t);
    var before=new Vector3[chestBones.Count];for(int i=0;i<before.Length;i++)before[i]=chestBones[i].position;
    pet.Motion2.Tick(.45,false);pet.Motion2.Evaluate(.45,1f/60,Vector2.zero);
    for(int i=0;i<before.Length;i++)check(Vector3.Distance(before[i],chestBones[i].position)<.012f,"Release blend does not double the previous chest offset: "+chestBones[i].name);
    pet.Motion2.SampleForTest("A3",0,0);pet.Motion2.RandomAction(0);float gesture=0;
    for(int f=0;f<180;f++){pet.Motion2.Tick(f/60.0,false);pet.Motion2.Evaluate(f/60.0,1f/60,Vector2.zero);gesture=Mathf.Max(gesture,pet.Motion2.Rig.ChestDisplacement);}
    check(gesture>.008f,"A normal standing gesture produces visible chest follow-through without dragging: "+gesture.ToString("F4")+" m");metrics.AppendLine("gestureDisplacement="+gesture);
    File.WriteAllText(Path.Combine(folder,"secondary-motion-metrics.txt"),metrics.ToString());
    bool poses=Array.IndexOf(Environment.GetCommandLineArgs(),"--pose-preview")>=0;
    if(poses||Array.IndexOf(Environment.GetCommandLineArgs(),"--dynamics-preview")>=0){
     string frames=Path.Combine(folder,poses?"pose-frames":"dynamics-frames");Directory.CreateDirectory(frames);pet.modelCamera.backgroundColor=new Color(.92f,.95f,.96f,1);
     var texture=new Texture2D(pet.Picture.width,pet.Picture.height,TextureFormat.RGBA32,false);
     var samples=new[]{"B1","M_00","M_08","A3"};
     int framesPerPose=poses?180:90;
     for(int f=0;f<framesPerPose*4;f++){
      if(poses){
       string clip=samples[f/framesPerPose];
       if(f%framesPerPose==0)pet.Motion2.SampleForTest(clip,0,FullPet.PoseForClip(clip));
       pet.Motion2.Evaluate((f%framesPerPose)/30.0,1f/30,Vector2.zero);
      }else{
       double now=f/30.0;if(f==0)pet.Motion2.SampleForTest("A3",0,0);if(f==120)pet.Motion2.ChangeStandingIdle(now);if(f==180)pet.Motion2.RandomAction(now);
       bool dragging=f>=240&&f<285;pet.Motion2.Tick(now,dragging,GrabKind.Body);pet.Motion2.Evaluate(now,1f/30,dragging?new Vector2(Mathf.Sin(f*.13f)*950,Mathf.Cos(f*.13f)*650):Vector2.zero);
      }
      pet.UpdateCamera();pet.modelCamera.Render();var old=RenderTexture.active;RenderTexture.active=pet.Picture;texture.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);texture.Apply();RenderTexture.active=old;
      File.WriteAllBytes(Path.Combine(frames,f.ToString("D4")+".png"),texture.EncodeToPNG());if(f%30==0)yield return null;
     }
     UnityEngine.Object.Destroy(texture);pet.modelCamera.backgroundColor=Color.clear;
    }
   }finally{pet.Motion2.Enter(0,pet.Now);pet.Motion2.SampleForTest("A3",1,0);pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=60;pet.enabled=enabled;}
  }
 }
}
