using System;
using System.IO;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
 internal static class RestoredMotionVerification {
  static void Advance(MotionPlayerV2 motion,ref double now,float seconds){
   for(int i=0;i<Mathf.CeilToInt(seconds*20);i++){now+=.05;motion.Tick(now,false);motion.Evaluate(now,.05f,Vector2.zero);}
  }
  static void Capture(FullPet pet,string folder,string name){
   pet.UpdateCamera();
   pet.modelCamera.Render();
   var prior=RenderTexture.active;RenderTexture.active=pet.Picture;
   var pixels=new Texture2D(pet.Picture.width,pet.Picture.height,TextureFormat.RGBA32,false);
   pixels.ReadPixels(new Rect(0,0,pixels.width,pixels.height),0,0);pixels.Apply();
   File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());
   RenderTexture.active=prior;UnityEngine.Object.Destroy(pixels);
  }
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check){
   yield return new WaitForSecondsRealtime(.6f);
   pet.VerificationOwnsMotion=true;desktop.Dock(false);pet.SetActions(false,60);
   string pictures=Path.Combine(folder,"restored");Directory.CreateDirectory(pictures);
   foreach(string actor in new[]{"mint","keqing","lacrimosa"}){
    pet.SelectCharacter(actor);
    var m=pet.Motion2;double now=pet.Now;
    var nodes=pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);
    var ankle=nodes["左足首"];var wrist=nodes["右手首"];var left=nodes["左手首"];
    check(pet.motionLibrary.restoredClips.Length==20,actor+" has the full restored library");
    foreach(int pose in new[]{9,10,11,3,4,5}){
     pet.ChoosePose(pose);Advance(m,ref now,14);
     check(m.Pose==pose&&!m.Busy&&m.DesiredPose==pose,actor+" reaches supported pose "+pose);
     if(pose>=9){
      string expected=pose==9?"FrontProne":pose==10?"AngledProne":"RearProne";
      check(m.ClipName==expected,actor+" plays "+expected);
      check(Mathf.Abs(m.CameraPitch-(pose==10?14:pose==11?3:0))<.15f,actor+" camera "+expected);
      var start=ankle.position;float distance=0;
      for(int i=0;i<12;i++){Advance(m,ref now,.2f);distance=Mathf.Max(distance,Vector3.Distance(start,ankle.position));}
      check(distance>.035f,actor+" moving legs "+expected+" "+distance);
      yield return null;yield return new WaitForEndOfFrame();
      Capture(pet,pictures,actor+"-"+expected);
      m.Tick(now,true);m.Evaluate(now,.016f,Vector2.zero);now+=.2;m.Tick(now,false);Advance(m,ref now,3);
      check(m.Pose==pose&&m.ClipName==expected,actor+" restores "+expected+" after drag");
     }else{
      int count=MotionLibraryV2.InteractionCount(pose);
      var choices=Enumerable.Range(0,count).Select(i=>MotionLibraryV2.InteractionClip(pose,i)).ToArray();
      var seen=new System.Collections.Generic.HashSet<string>();
      string previous=null;
      for(int draw=0;draw<256&&seen.Count<count;draw++){
       var prev=wrist.position;
       check(m.RandomAction(now),actor+" starts a random gesture "+pose);
       int i=Array.IndexOf(choices,m.ClipName);
       check(i>=0&&m.ClipName!=previous,actor+" draws a matching gesture without immediate repetition: "+m.ClipName);
       previous=m.ClipName;
       if(!seen.Add(previous)){
        now+=pet.motionLibrary.Find(previous).length;m.Tick(now,false);
        Advance(m,ref now,.5f);continue;
       }
       m.Evaluate(now,0,Vector2.zero);
       check(Vector3.Distance(prev,wrist.position)<.12f,actor+" blends into "+m.ClipName);
       var baseRight=wrist.position;var baseLeft=left.position;var baseFoot=ankle.position;
       float peak=0;
       for(int t=0;t<9;t++){
        Advance(m,ref now,.45f);
        peak=Mathf.Max(peak,(wrist.position-baseRight).magnitude,(left.position-baseLeft).magnitude,(ankle.position-baseFoot).magnitude);
        check(wrist.position.sqrMagnitude<16&&ankle.position.sqrMagnitude<16,actor+" bounded limbs "+m.ClipName+" sample "+t);
        if(t==1||t==3||t==6){
         if(t==3&&m.Rig.MouthGestureWeight>.75f){
          var mouth=m.Rig.MouthContactPoint;
          float distance=Mathf.Min(Vector3.Distance(nodes["左中指３"].position,mouth),Vector3.Distance(nodes["右中指３"].position,mouth));
          check(distance<.095f,actor+" fingertips reach the mouth without burying the hand "+m.ClipName+" "+distance);
         }
         yield return null;yield return new WaitForEndOfFrame();
         Capture(pet,pictures,actor+"-"+MotionLibraryV2.InteractionClip(pose,i)+(t==3?"":"-"+t));
        }
       }
       check(peak>.009f,actor+" animated gesture "+m.ClipName+" "+peak);
       Advance(m,ref now,2);
       check(!m.Busy&&m.Pose==pose,actor+" returns to idle "+pose+"/"+i);
      }
      check(seen.Count==count,actor+" randomly plays every gesture in pose "+pose);
     }
     yield return null;
    }
   }
  }
 }
}
