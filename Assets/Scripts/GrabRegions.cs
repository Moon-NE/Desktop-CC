using UnityEngine;
namespace MintUnityFull {
 public enum GrabKind { Head, Body }
 // Hit regions and pickup landmarks follow the displayed skeleton.
 public sealed class GrabRegions {
  readonly Transform head,leftEye,rightEye,leftEar,rightEar;
  readonly Transform rightShoulder,rightArm,rightElbow,rightWrist,rightKnuckle;
  readonly System.Collections.Generic.List<Transform> feet=new System.Collections.Generic.List<Transform>();
  readonly Vector3 forward,up;
  public GrabRegions(GameObject model){
   foreach(var t in model.GetComponentsInChildren<Transform>()){
    if(t.name=="頭")head=t;else if(t.name=="左目")leftEye=t;else if(t.name=="右目")rightEye=t;
    else if(t.name=="Bn_l_ear_001")leftEar=t;else if(t.name=="Bn_r_ear_001")rightEar=t;
    else if(t.name=="右肩")rightShoulder=t;else if(t.name=="右腕")rightArm=t;else if(t.name=="右ひじ")rightElbow=t;
    else if(t.name=="右手首")rightWrist=t;else if(t.name=="右中指１")rightKnuckle=t;
    if(t.name=="左足首"||t.name=="右足首"||t.name=="左つま先"||t.name=="右つま先")feet.Add(t);
   }
   if(head){forward=head.InverseTransformDirection(model.transform.forward);up=head.InverseTransformDirection(model.transform.up);}
  }
  public Vector3 HeadCenter {get{return (leftEye.position+rightEye.position)*.5f-head.TransformDirection(forward)*.025f+head.TransformDirection(up)*.025f;}}
  internal bool HasPickupHand=>rightArm&&rightElbow&&rightWrist&&rightKnuckle;
  internal Vector3 PickupPalm=>Vector3.Lerp(rightWrist.position,rightKnuckle.position,.65f);
  internal Quaternion PalmRotation=>rightWrist.rotation;
  internal void PlacePickupPalm(Vector3 target,Quaternion rotation){
   rightWrist.rotation=rotation;
   var wristTarget=rightWrist.position+(target-PickupPalm);
   // Let the clavicle lift when the hanging pose already has a straight elbow.
   float reach=Vector3.Distance(rightArm.position,rightElbow.position)+Vector3.Distance(rightElbow.position,rightWrist.position);
   if(rightShoulder&&Vector3.Distance(rightArm.position,wristTarget)>reach-.0002f)
    SeatTransitionIK.Place(rightShoulder,rightArm,rightWrist,wristTarget,Vector3.zero);
   SeatTransitionIK.Place(rightArm,rightElbow,rightWrist,wristTarget,Vector3.zero);
  }
  public float FootViewportY(Camera camera){float lowest=float.PositiveInfinity;foreach(var foot in feet)lowest=Mathf.Min(lowest,camera.WorldToViewportPoint(foot.position).y);return lowest;}
  public GrabKind Pick(Camera camera,Vector2 viewport){
   if(!head||!leftEye||!rightEye||!camera)return GrabKind.Body;
   var ray=camera.ViewportPointToRay(viewport);float scale=head.lossyScale.x;
   if(Intersects(ray,HeadCenter,.145f*scale)||leftEar&&Intersects(ray,leftEar.position,.085f*scale)||rightEar&&Intersects(ray,rightEar.position,.085f*scale))return GrabKind.Head;
   return GrabKind.Body;
  }
  static bool Intersects(Ray ray,Vector3 center,float radius){var delta=center-ray.origin;float distance=Vector3.Dot(delta,ray.direction);return distance>=0&&(delta-ray.direction*distance).sqrMagnitude<=radius*radius;}
 }
}
