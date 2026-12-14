using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace MintUnityFull {
 internal static class SupportVerification {
  // The cross-legged rig is calibrated to the bottoms of the actual shoes.
  // Legacy seated/prone clips use the body probes; their feet can dangle.
  static Vector3[] SeatSoles(FullPet pet){
   var data=Resources.Load<CrossSeatCalibration>("CrossSeatCalibration");
   var fit=pet.IsKeqing?data.keqing:data.mint;
   var bones=pet.skin.bones;
   var left=Array.Find(bones,b=>b.name=="左足首");var right=Array.Find(bones,b=>b.name=="右足首");
   return new[]{left.TransformPoint(fit.leftSole),right.TransformPoint(fit.rightSole)};
  }
  static float GroundGap(FullPet pet,Vector3 region){
   if(pet.Motion2.CrossSeatWeight>=.9999f){var soles=SeatSoles(pet);return Mathf.Min(soles[0].y,soles[1].y);}
   return Vector3.Dot(pet.Motion2.Contact.Measure(region),region);
  }
  static Vector3 Pelvis(FullPet pet){
   var calibration=Resources.Load<CrossSeatCalibration>("CrossSeatCalibration");
   var fit=pet.IsKeqing?calibration.keqing:calibration.mint;
   var lower=Array.Find(pet.skin.bones,b=>b.name=="下半身");
   return lower.TransformPoint(fit.pelvisSole);
  }
  internal static IEnumerator Run(FullPet pet,DesktopShell desktop,Action<bool,string> check){
   string[] names={"B1","B5","M_00","M_08","M_27",MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip};var mesh=new Mesh();var data=Resources.Load<SupportContactData>("MintSupportContact");
   var groups=new List<int>[] {new List<int>(),new List<int>(),new List<int>()};
   var calibration=Resources.Load<CrossSeatCalibration>("CrossSeatCalibration");
   var fit=pet.IsKeqing?calibration.keqing:calibration.mint;
   var leftHip=Array.Find(pet.skin.bones,b=>b.name=="左足");var rightHip=Array.Find(pet.skin.bones,b=>b.name=="右足");
   var shoulder=Array.Find(pet.skin.bones,b=>b.name=="左腕");var elbowJoint=Array.Find(pet.skin.bones,b=>b.name=="左ひじ");
   float radius=.14f*Vector3.Distance(shoulder.position,elbowJoint.position)/.215f;
   for(int i=0;i<data.vertexIndices.Length;i++)for(int group=0;group<3;group++)if((data.groups[i]&(1<<group))!=0)groups[group].Add(data.vertexIndices[i]);
   check(!pet.skin.sharedMesh.isReadable,"Full model stays GPU-only; only baked support points are retained");
   check(pet.Motion2.Contact.ProbeCount>100&&pet.Motion2.Contact.ProbeCount<2000,"Support uses a bounded body-only probe set: "+pet.Motion2.Contact.ProbeCount);
   foreach(string name in names){int pose=FullPet.PoseForClip(name);var region=SupportContact.Weights(pose);int group=pose==2?1:pose==5?2:0;float maxError=0,maxStep=0,previous=0;
    pet.Motion2.SampleForTest(name,0,pose);
    for(int frame=0;frame<=240;frame++){
     float t=(MotionLibraryV2.IsCrossSeat(pose)?4:pet.motionLibrary.Find(name).length)*frame/240;pet.Motion2.Evaluate(t,1f/60,Vector2.zero);float value=GroundGap(pet,region);maxError=Mathf.Max(maxError,Mathf.Abs(value));float y=pet.model.transform.position.y;if(frame>0)maxStep=Mathf.Max(maxStep,Mathf.Abs(y-previous));previous=y;
     if(frame%30==0){pet.skin.BakeMesh(mesh);var vertices=mesh.vertices;float minimum=float.PositiveInfinity;foreach(int index in groups[group])minimum=Mathf.Min(minimum,pet.skin.transform.TransformPoint(vertices[index]).y);if(MotionLibraryV2.IsCrossSeat(pose)){var soles=SeatSoles(pet);minimum=Mathf.Min(soles[0].y,soles[1].y);check(Mathf.Abs(soles[0].y-soles[1].y)<.005f,"Both calibrated shoe soles share the support plane: "+name);}check(Mathf.Abs(minimum)<.004f,"Rendered body touches the support plane: "+name+" phase="+(frame/240f).ToString("F3")+" gap="+minimum.ToString("F5"));}
    }
    check(maxError<.004f,"Support stays attached through a complete idle cycle: "+name+" error="+maxError.ToString("F5"));check(maxStep<.015f,"Leg swinging does not jerk the support height: "+name+" step="+maxStep.ToString("F5"));
   }
   var clips=RuntimeVerification.TestClips;
   check(clips.Length==MotionLibraryV2.PoseCount,"Every runtime pose has a verification clip");
   for(int i=0;i<clips.Length;i++)check(FullPet.PoseForClip(clips[i])==i,"Rest clip matches pose "+i);
   foreach(int seat in new[]{MotionLibraryV2.FrontCrossSeatPose,MotionLibraryV2.WSeatPose}){
    pet.Motion2.SampleForTest(MotionLibraryV2.AngledProneClip,.2f,MotionLibraryV2.AngledPronePose);
    check(pet.Motion2.TaskbarRestOffset>0,"Angled prone uses a raised taskbar ledge");
    pet.Motion2.SampleForTest(clips[seat],.2f,seat);
    check(pet.Motion2.TaskbarRestOffset==0,"A direct seated sample clears the previous ledge: "+seat);
   }
   var waist=Array.Find(pet.model.GetComponentsInChildren<Transform>(),b=>b.name=="腰");
   var rendered=new List<Vector3>();var near=new List<Vector3>();
   double now=5000;
   for(int from=0;from<clips.Length;from++)for(int target=0;target<clips.Length;target++){
    if(from==target)continue;
    pet.Motion2.SampleForTest(clips[from],.2f,from);
    pet.Motion2.ChangePose(target,now);
    bool supported=from!=0&&target!=0;
    string route=from+" to "+target;
    Quaternion lastRotation=waist.rotation;float jump=0;
    bool duck=from==MotionLibraryV2.WSeatPose||target==MotionLibraryV2.WSeatPose;
    var mark=duck||MotionLibraryV2.IsCrossSeat(from)||MotionLibraryV2.IsCrossSeat(target)?waist:pet.model.transform;
    float previous=mark.position.y,maxStep=0,maxGap=0;
    for(int frame=0;frame<=1080;frame++){
     double at=now+frame/60.0;
     pet.Motion2.Tick(at,false);pet.Motion2.Evaluate(at,1f/60,Vector2.zero);
     var rotation=waist.rotation;
     jump=Mathf.Max(jump,Quaternion.Angle(lastRotation,rotation));lastRotation=rotation;
     RuntimeVerification.CheckFinite(waist.position,route);
     if(!supported)continue;
     float y=mark.position.y;
     if(frame>0)maxStep=Mathf.Max(maxStep,Mathf.Abs(y-previous));
     previous=y;
     if(pet.Motion2.CrossSeatWeight<=0&&pet.Motion2.WSeatWeight<=0)
      maxGap=Mathf.Max(maxGap,Mathf.Abs(GroundGap(pet,pet.Motion2.ContactWeights)));
     else if(frame%6==0&&(pet.Motion2.CrossSeatWeight>=.25f||pet.Motion2.WSeatWeight>=.999f&&pet.Motion2.WSeatAmount>=.999f)){
      pet.UpdateCamera();pet.skin.BakeMesh(mesh);mesh.GetVertices(rendered);
      near.Clear();var hips=(leftHip.position+rightHip.position)*.5f;
      foreach(var site in fit.pelvisPatch){var p=pet.skin.transform.TransformPoint(rendered[site.sourceIndex]);var d=p-hips;if(d.x*d.x+d.z*d.z<radius*radius)near.Add(p);}
      var uv=pet.modelCamera.WorldToViewportPoint(CrossSeatSupportVerification.LowBand(near));
      float gap=(uv.y-(1-(float)pet.AnchorY))*2*pet.modelCamera.orthographicSize;
      maxGap=Mathf.Max(maxGap,Mathf.Abs(gap));}}
    check(pet.Motion2.Pose==target&&!pet.Motion2.Busy,"Posture transition completes "+route);
    check(jump<35,"No single-frame torso snap "+route+": "+jump.ToString("F2")+" degrees");
    if(supported){
     check(maxStep<.035f,"Supported transition has no vertical pop "+route+": "+maxStep.ToString("F5"));
     check(maxGap<.012f,"Support remains continuous during transition "+route+": "+maxGap.ToString("F5"));
    }
    now+=19;
    if(target==(from==clips.Length-1?from-1:clips.Length-1))Debug.Log("MINT_VERIFIED_ROUTES_FROM "+from);
    yield return null;
   }
   pet.Motion2.SampleForTest("B5",1,2);var timer=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<10000;i++)pet.Motion2.Contact.Measure(Vector3.one);timer.Stop();check(timer.Elapsed.TotalMilliseconds/10000<.8,"Support calculation stays below 0.8 ms per update: "+(timer.Elapsed.TotalMilliseconds/10000).ToString("F4")+" ms");
   double originalSize=desktop.Size;pet.SetQuiet(true);desktop.Dock(false);desktop.Align();
   foreach(int size in new[]{112,256,448,640}){
    desktop.Resize(size);yield return new WaitForSecondsRealtime(.7f);
    foreach(string name in names){pet.manualMotion=name;pet.manualFrame=60;yield return new WaitForSecondsRealtime(.15f);pet.UpdateCamera();desktop.Place();var bounds=desktop.PetBounds;bool measured=Native.GetWindowRect(desktop.Handle,out var actual);var monitor=Native.MonitorAt(bounds.Left,bounds.Top);float supportY=pet.modelCamera.WorldToViewportPoint(Vector3.zero).y;
     var draw=desktop.PetGuiRect;double screenY=actual.Top+draw.y+(1-supportY)*draw.height,expectedY=monitor.Work.Bottom;
     if(MotionLibraryV2.IsCrossSeat(FullPet.PoseForClip(name))){
      float low=pet.modelCamera.WorldToViewportPoint(Pelvis(pet)).y;
      screenY=actual.Top+draw.y+(1-low)*draw.height;
     }
     // The native surface now includes stable transparent motion margins. Use
     // the actual compositing rectangle within that surface, not the full HWND.
     check(measured&&actual.Left+draw.x==bounds.Left&&actual.Top+draw.y==bounds.Top&&draw.width==bounds.Width&&draw.height==bounds.Height&&Math.Abs(screenY-expectedY)<1.6,"Taskbar contact matches the intended resting depth: "+name+" size="+size+" error="+(screenY-expectedY).ToString("F3")+" px");
     check(Math.Abs(GroundGap(pet,SupportContact.Weights(FullPet.PoseForClip(name))))<.004f,"Live supported pose stays seated at size "+size+": "+name);
    }
   }
   pet.manualMotion=null;pet.manualAsset=Array.FindIndex(pet.motionLibrary.clips,c=>c.name=="A3");pet.manualFrame=60;desktop.Resize(originalSize);UnityEngine.Object.Destroy(mesh);
  }
 }
}
