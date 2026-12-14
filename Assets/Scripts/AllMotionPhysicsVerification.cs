using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
 internal static class AllMotionPhysicsVerification {
  const int Fps=30;
  const float Step=1f/Fps;

  // Compare the same posed mesh with and without the two final spring offsets.
  // Only the vertices referenced by rendered submeshes count, including wardrobe variants.
  internal sealed class SurfaceProbe : IDisposable {
   readonly SkinnedMeshRenderer skin;
   readonly Mesh mesh=new Mesh();
   readonly List<Vector3> active=new List<Vector3>(), neutral=new List<Vector3>();
   readonly int[] indices;
   readonly float[] distances;
   public SurfaceProbe(SkinnedMeshRenderer skin){
    this.skin=skin;
    skin.BakeMesh(mesh);
    var materials=skin.sharedMaterials;
    var used=new HashSet<int>();
    var properties=new MaterialPropertyBlock();
    for(int i=0;i<mesh.subMeshCount&&i<materials.Length;i++){
     skin.GetPropertyBlock(properties,i);
     if(!materials[i]||properties.GetFloat("_Cutoff")>1)continue;
     used.UnionWith(mesh.GetIndices(i));
    }
    indices=used.ToArray();
    if(indices.Length<32)throw new InvalidDataException("No measurable skinned surface on "+skin.name);
    distances=new float[indices.Length];
   }
   public float Measure(MintRigV2 rig,Quaternion camera){
    skin.BakeMesh(mesh);mesh.GetVertices(active);
    rig.RestoreChestPose();
    skin.BakeMesh(mesh);mesh.GetVertices(neutral);
    var matrix=Matrix4x4.Rotate(Quaternion.Inverse(camera))*skin.transform.localToWorldMatrix;
    for(int i=0;i<indices.Length;i++){
     int v=indices[i];
     Vector3 delta=matrix.MultiplyVector(active[v]-neutral[v]);
     distances[i]=delta.x*delta.x+delta.y*delta.y;
    }
    Array.Sort(distances);
    return Mathf.Sqrt(distances[distances.Length-32])*1000;
   }
   public void Dispose(){UnityEngine.Object.Destroy(mesh);}
  }
  internal static IEnumerable<string> Catalog(MotionLibraryV2 lib){
   lib.EnsureLoaded();
   return new[]{lib.clips,lib.mintClips,lib.restoredClips,lib.seatedClips,lib.standingGestures}
    .Where(group=>group!=null).SelectMany(group=>group).Where(clip=>clip).Select(clip=>clip.name)
    .Concat(new[]{MotionLibraryV2.AngledProneClip,MotionLibraryV2.RearProneClip,MotionLibraryV2.WSeatClip,
                  MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip}).Distinct();
  }
  static void Sample(FullPet pet,SurfaceProbe surface,StreamWriter csv,Action<bool,string> check,
                     string route,string name,double start,float duration,bool tick){
   var motion=pet.Motion2;
   int frames=Mathf.Max(3,Mathf.CeilToInt(duration*Fps));
   float peak=0,projected=0,lastMeasured=0;
   for(int f=1;f<=frames;f++){
    double now=start+f/(double)Fps;
    if(tick)motion.Tick(now,false);
    motion.Evaluate(now,Step,Vector2.zero);
    float shift=motion.Rig.ChestDisplacement*1000;
    if(!(shift>=0&&shift<=26.01f))throw new InvalidDataException(pet.Actor+"/"+name+" displacement "+shift);
    peak=Mathf.Max(peak,shift);
    if(shift>lastMeasured*1.45f+.16f||f==frames/2||f==frames){
     pet.UpdateCamera();pet.ApplySeatGaze();
     projected=Mathf.Max(projected,surface.Measure(motion.Rig,motion.CameraRotation));
     lastMeasured=Mathf.Max(shift,lastMeasured);
    }
   }
   csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4:F3},{5:F3}",pet.Actor,route,name,frames,peak,projected));
   csv.Flush();
   check(peak>.12f&&projected>.04f,pet.Actor+" "+route+" "+name+" chest moves the skinned surface");
  }
  internal static IEnumerator Run(FullPet pet,string folder,Action<bool,string> check){
   yield return null;
   pet.VerificationOwnsMotion=true;pet.enabled=false;
   try{
    using(var csv=new StreamWriter(Path.Combine(folder,"all-motion-physics.csv"))){
     csv.WriteLine("actor,route,clip,frames,peakBoneMm,sampledScreen32ndVertexMm");
     foreach(string actor in new[]{"mint","keqing","lacrimosa","dafeiyu","columbina"}){
      pet.SelectCharacter(actor);
      check(pet.Actor==actor&&pet.Motion2.Rig.ChestSpringCount==2,actor+" both auxiliary chest bones bound");
      if(actor=="mint"&&!pet.settings.MintCoatOff)pet.CycleOutfit(OutfitPart.Top);
      using(var surface=new SurfaceProbe(pet.skin)){
       var lib=pet.motionLibrary;var motion=pet.Motion2;
       foreach(string name in Catalog(lib)){
        int pose=FullPet.PoseForClip(name);
        float duration=MotionLibraryV2.IsCrossSeat(name)?4:name==MotionLibraryV2.WSeatClip?3:lib.Find(name).length;
        motion.SampleForTest(name,0,pose);
        Sample(pet,surface,csv,check,"clip",name,0,duration,false);
        yield return null;
       }
       double clock=100;
       motion.SampleForTest("A3",0,0);
       for(int i=0;i<7;i++){
        check(motion.RandomAction(clock),actor+" standing action started");
        string name=motion.ClipName;
        float duration=lib.Find(name).length+1;
        Sample(pet,surface,csv,check,"standing-click",name,clock,duration,true);
        clock+=duration+.03;
       }
       foreach(string name in new[]{MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip,MotionLibraryV2.WSeatClip}){
        motion.SampleForTest(name,0,FullPet.PoseForClip(name));
        check(motion.Stroke(0),actor+" stroke "+name);
        Sample(pet,surface,csv,check,"seated-touch",name,0,1,true);
        check(motion.Rig.ChestDeflection<10,actor+" touch rebounds in "+name);
       }
       motion.SampleForTest("B1",0,1);clock=0;
       foreach(int pose in new[]{6,7,1,8,1,0}){
        motion.ChangePose(pose,clock);
        Sample(pet,surface,csv,check,"transition","to-"+pose,clock,10,true);
        check(motion.Pose==pose&&!motion.Busy,actor+" reached requested seat/standing pose "+pose);
        clock+=10;
       }
      }
     }
    }
   }finally{pet.enabled=true;}
  }
 }
}
