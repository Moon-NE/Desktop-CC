using UnityEngine;
namespace MintUnityFull {
 // Layered neck/head and eye tracking after the body pose and camera framing. Cursor input
 // is reused from the desktop shell; no hook, raycast or physics worker is added.
 public sealed class MouseGaze {
  readonly Transform neck,head,left,right;readonly Vector3 headForward,headUp,leftForward,rightForward;
  readonly SkinnedMeshRenderer skin;readonly int blink=-1,smile=-1;
  Vector2 angles,velocity,headAngles,headVelocity;
  Quaternion baseLeft,baseRight,baseHead,baseNeck;bool applied;
  public bool Available {get{return head&&left&&right;}}
  public Vector2 Angles {get{return angles;}}
  public Vector2 HeadAngles {get{return headAngles;}}
  public bool NeckAvailable {get{return neck;}}
  public Vector3 HeadDirection {get{return head?head.TransformDirection(headForward):Vector3.forward;}}
  public Vector3 Center {get{return Available?(left.position+right.position)*.5f:Vector3.zero;}}
  public Vector3 LeftDirection {get{return left?left.TransformDirection(leftForward):Vector3.forward;}}
  public Vector3 RightDirection {get{return right?right.TransformDirection(rightForward):Vector3.forward;}}
  public MouseGaze(GameObject model,SkinnedMeshRenderer renderer){
   skin=renderer;
   foreach(var bone in model.GetComponentsInChildren<Transform>()){if(bone.name=="首")neck=bone;else if(bone.name=="頭")head=bone;else if(bone.name=="左目")left=bone;else if(bone.name=="右目")right=bone;}
   if(head){headForward=head.InverseTransformDirection(model.transform.forward);headUp=head.InverseTransformDirection(model.transform.up);}
   if(left)leftForward=left.InverseTransformDirection(model.transform.forward);if(right)rightForward=right.InverseTransformDirection(model.transform.forward);
   for(int i=0;i<skin.sharedMesh.blendShapeCount;i++){string name=skin.sharedMesh.GetBlendShapeName(i);if(name.EndsWith("まばたき"))blink=i;if(name.EndsWith("笑い"))smile=i;}
  }
  public static Vector2 ScreenToViewport(Rect bounds,Vector2 cursor){return new Vector2((cursor.x-bounds.x)/bounds.width,1-(cursor.y-bounds.y)/bounds.height);}
  public void Restore(){if(!applied)return;left.localRotation=baseLeft;right.localRotation=baseRight;head.localRotation=baseHead;if(neck)neck.localRotation=baseNeck;applied=false;}
  internal void ResumeFrom(MouseGaze previous){
   if(previous==null)return;
   angles=previous.angles;velocity=previous.velocity;
   headAngles=previous.headAngles;headVelocity=previous.headVelocity;
  }
  public void Apply(Camera camera,Rect screenBounds,Vector2 cursor,bool enabled,float dt,float headWeight=1){
   Apply(camera,screenBounds,cursor,enabled,dt,headWeight,0);
  }
  internal void Apply(Camera camera,Rect screenBounds,Vector2 cursor,bool enabled,float dt,float headWeight,float seatWeight){
   if(!Available||!camera)return;
   Restore();
   Vector3 forward=head.TransformDirection(headForward).normalized,up=head.TransformDirection(headUp).normalized;
   // Seated eyes already look back at the lens. Treat that gaze as their center,
   // including the authored head tilt in the three-quarter view.
   Vector3 seatForward=forward;
   if(seatWeight>0){
    seatForward=(LeftDirection+RightDirection).normalized;
    forward=Vector3.Slerp(forward,seatForward,seatWeight);
   }
   var basis=Quaternion.LookRotation(forward,up);Vector2 desired=Vector2.zero;Vector3 point=Center;bool hasTarget=false;
   if(enabled&&screenBounds.width>1&&screenBounds.height>1&&Finite(cursor.x)&&Finite(cursor.y)){
    Vector2 view=ScreenToViewport(screenBounds,cursor);
    float depth=camera.WorldToViewportPoint(Center).z;
    if(depth>camera.nearClipPlane){
     // A common target direction keeps the eyes parallel instead of converging
     // on a cursor placed close to the face. Depth gives an intuitive falloff.
     float targetDepth=Mathf.Max(camera.nearClipPlane,depth-1.25f);
     point=camera.ViewportToWorldPoint(new Vector3(view.x,view.y,targetDepth));hasTarget=true;
     if(seatWeight>0)point+=(seatForward+camera.transform.forward)*((depth-targetDepth)*seatWeight);
     desired=DirectionAngles(Quaternion.Inverse(basis)*(point-Center));
    }
   }
   float step=Mathf.Clamp(dt,0,.1f);headWeight=Mathf.Clamp01(headWeight);
   Vector2 headTarget=LimitEllipse(new Vector2(Mathf.Clamp(desired.x*.7f,-24,24),Mathf.Clamp(desired.y*.65f,-16,14)),24,14,16)*(headWeight*Mathf.Lerp(1,.5f,seatWeight));
   headAngles=Vector2.SmoothDamp(headAngles,headTarget,ref headVelocity,.28f,85,step);
   if(!hasTarget&&headAngles.sqrMagnitude<.0001f)headAngles=headVelocity=Vector2.zero;
   baseHead=head.localRotation;if(neck)baseNeck=neck.localRotation;baseLeft=left.localRotation;baseRight=right.localRotation;applied=true;
   Quaternion headWorld=head.rotation;
   Quaternion headOffset=basis*Quaternion.Euler(-headAngles.y,headAngles.x,0)*Quaternion.Inverse(basis);
   // Share the turn with the neck, while keeping the total head turn exact.
   if(neck)neck.rotation=Quaternion.Slerp(Quaternion.identity,headOffset,.3f)*neck.rotation;
   head.rotation=headOffset*headWorld;
   // Eyes respond faster and aim only for the remaining angle after the head
   // turns. Recompute in the new head frame to avoid adding two full turns.
   basis=headOffset*basis;
   Vector2 residual=hasTarget?DirectionAngles(Quaternion.Inverse(basis)*(point-Center)):Vector2.zero;
   float eyeYaw=Mathf.Lerp(18,12,seatWeight),eyeUp=Mathf.Lerp(10,7,seatWeight),eyeDown=Mathf.Lerp(12,8,seatWeight);
   Vector2 target=LimitEllipse(new Vector2(Mathf.Clamp(residual.x,-eyeYaw,eyeYaw),Mathf.Clamp(residual.y,-eyeDown,eyeUp)),eyeYaw,eyeUp,eyeDown);
   angles=Vector2.SmoothDamp(angles,target,ref velocity,.11f,140,step);
   if(!enabled&&angles.sqrMagnitude<.0001f){angles=velocity=Vector2.zero;}
   float lid=Mathf.Max(blink<0?0:skin.GetBlendShapeWeight(blink),smile<0?0:skin.GetBlendShapeWeight(smile));
   float visible=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((lid-45)/55));
   Quaternion offset=basis*Quaternion.Euler(-angles.y*visible,angles.x*visible,0)*Quaternion.Inverse(basis);
   left.rotation=offset*left.rotation;right.rotation=offset*right.rotation;
  }
  static Vector2 DirectionAngles(Vector3 direction){
   float horizontal=Mathf.Sqrt(direction.x*direction.x+direction.z*direction.z);
   var value=new Vector2(Mathf.Atan2(direction.x,Mathf.Max(.01f,direction.z))*Mathf.Rad2Deg,Mathf.Atan2(direction.y,Mathf.Max(.01f,horizontal))*Mathf.Rad2Deg);
   if(Mathf.Abs(value.x)<.2f)value.x=0;if(Mathf.Abs(value.y)<.2f)value.y=0;return value;
  }
  static Vector2 LimitEllipse(Vector2 value,float horizontal,float up,float down){float normalized=new Vector2(value.x/horizontal,value.y/(value.y>=0?up:down)).magnitude;return normalized>1?value/normalized:value;}
  static bool Finite(float value){return !float.IsNaN(value)&&!float.IsInfinity(value);}
 }
}
