using System.Linq;

namespace MintUnityFull {
 internal static class RandomMotions {
  internal static readonly string[] StandingIdles={"A1","A2","A3","A4"};
  // The array index is the runtime posture. Posture zero uses the current standing idle.
  internal static readonly string[] RestClips={
   null,"B1","B5","M_00","M_08","M_27",MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip,
   MotionLibraryV2.WSeatClip,MotionLibraryV2.FrontProneClip,MotionLibraryV2.AngledProneClip,MotionLibraryV2.RearProneClip,
   MotionLibraryV2.HeelSitClip,MotionLibraryV2.HandsTogetherClip,MotionLibraryV2.LegUpClip
  };
  internal static readonly string[][] Gestures=BuildGestures();
  static string[][] BuildGestures(){
   var result=new string[MotionLibraryV2.PoseCount][];
   for(int p=0;p<result.Length;p++){
    var clips=new string[MotionLibraryV2.InteractionCount(p)];
    for(int i=0;i<clips.Length;i++)clips[i]=MotionLibraryV2.InteractionClip(p,i);
    result[p]=clips;
   }
   result[0]=new[]{"A5","D1","E1","H1",MotionLibraryV2.HandBehindHead,MotionLibraryV2.LeanIn,MotionLibraryV2.ShoulderLook};
   result[1]=new[]{"B2","B3","B4","B6","D2","E2"};
   return result;
  }
  internal static readonly string[] Standing=StandingIdles.Concat(Gestures[0]).ToArray();
  internal static readonly string[] Seated=RestClips.Skip(1).Concat(Gestures.Skip(1).SelectMany(group=>group)).ToArray();
 }
}
