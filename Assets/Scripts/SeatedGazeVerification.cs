using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MintUnityFull {
 internal static class SeatedGazeVerification {
    const float Step=1f/60;
    static readonly string[] Clips={"B1",MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip,MotionLibraryV2.WSeatClip};
    static readonly int[] Poses={1,MotionLibraryV2.FrontCrossSeatPose,MotionLibraryV2.SideCrossSeatPose,MotionLibraryV2.WSeatPose};
    static readonly string[] Names={"chair","front","side","w"};
    static readonly string[] Directions={"center","left","right","up","down","off"};
    static readonly Vector2[] Offsets={Vector2.zero,Vector2.left,Vector2.right,Vector2.down,Vector2.up,Vector2.right};
    static readonly Rect SampleBounds=new Rect(-850,220,840,600);

    static Vector3 Sight(FullPet pet)=>(pet.Gaze.LeftDirection+pet.Gaze.RightDirection).normalized;
    static Vector3 Lens(FullPet pet)=>(pet.modelCamera.transform.position-pet.Gaze.Center).normalized;
    static Vector2 Orientation(FullPet pet,Vector3 direction) {
        var camera=pet.modelCamera.transform;
        var lens=Lens(pet);
        Vector3 right=Vector3.ProjectOnPlane(camera.right,lens).normalized;
        Vector3 up=Vector3.Cross(right,lens).normalized;
        if(Vector3.Dot(up,camera.up)<0)up=-up;
        return new Vector2(Mathf.Atan2(Vector3.Dot(right,direction),Vector3.Dot(lens,direction)),
            Mathf.Asin(Mathf.Clamp(Vector3.Dot(up,direction),-1,1)))*Mathf.Rad2Deg;
    }
    static Vector2 FacePoint(FullPet pet,Rect bounds) {
        var viewport=pet.modelCamera.WorldToViewportPoint(pet.Gaze.Center);
        return new Vector2(bounds.x+viewport.x*bounds.width,bounds.y+(1-viewport.y)*bounds.height);
    }
    static float Lids(FullPet pet) {
        float value=0;var mesh=pet.skin.sharedMesh;
        for(int i=0;i<mesh.blendShapeCount;i++){
            string name=mesh.GetBlendShapeName(i);
            if(name.EndsWith("まばたき")||name.EndsWith("笑い"))value=Mathf.Max(value,pet.skin.GetBlendShapeWeight(i));
        }
        return value;
    }
    static void Frame(FullPet pet,double time,Rect bounds,Vector2 cursor,bool enabled) {
        pet.Motion2.Evaluate(time,Step,Vector2.zero);
        pet.UpdateCamera();
        pet.ApplyMouseGaze(bounds,cursor,enabled,Step);
    }
    static Color32[] Portrait(FullPet pet,string filename,StreamWriter rows,string role,string pose,string target,float phase,float lid) {
        var camera=pet.modelCamera;
        var previous=camera.targetTexture;var active=RenderTexture.active;
        const int width=1536;
        int height=Mathf.RoundToInt(width*(float)previous.height/previous.width);
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,previous.antiAliasing);
        var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
        try {
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
            File.WriteAllBytes(filename,image.EncodeToPNG());
            Vector3 eye=camera.WorldToViewportPoint(pet.Gaze.Center);
            Vector2 aim=Orientation(pet,Sight(pet)),head=Orientation(pet,pet.Gaze.HeadDirection);
            rows.WriteLine(FormattableString.Invariant($"{role},{pose},{target},{width},{height},{eye.x*width:F3},{(1-eye.y)*height:F3},{phase:F3},{lid:F3},{aim.x:F4},{aim.y:F4},{head.x:F4},{head.y:F4}"));
            const int side=140;
            int x=Mathf.Clamp(Mathf.RoundToInt(eye.x*width)-side/2,0,width-side);
            int y=Mathf.Clamp(Mathf.RoundToInt(eye.y*height)-side/2,0,height-side);
            var pixels=new Color32[side*side];var colors=image.GetPixels(x,y,side,side);
            for(int i=0;i<colors.Length;i++)pixels[i]=colors[i];
            return pixels;
        }finally {
            camera.targetTexture=previous;RenderTexture.active=active;
            UnityEngine.Object.Destroy(image);RenderTexture.ReleaseTemporary(rt);
        }
    }
    static int ChangedPixels(Color32[] a,Color32[] b) {
        int count=0;
        for(int i=0;i<a.Length;i++) {
            var x=a[i];var y=b[i];
            if(x.a>96&&y.a>96&&(Math.Abs(x.r-y.r)+Math.Abs(x.g-y.g)+Math.Abs(x.b-y.b)>26))count++;
        }
        return count;
    }
    static IEnumerator Grid(FullPet pet,DesktopShell desktop,string role,int pose,string output,StreamWriter rows,Action<bool,string> check) {
        string label=role+" "+Names[pose];
        pet.Motion2.SampleForTest(Clips[pose],0,Poses[pose]);
        float phase=.55f;
        for(int i=0;i<90;i++){
            pet.Motion2.Evaluate(phase,Step,Vector2.zero);
            if(Lids(pet)<5)break;
            phase+=Step;
        }
        check(Lids(pet)<5,label+" eyes are open at the fixed capture time");
        pet.UpdateCamera();
        Vector2 face=FacePoint(pet,SampleBounds);
        var measured=new Vector2[Directions.Length];
        var separations=new float[Directions.Length];
        Color32[] neutral=null,left=null;
        float maxStep=0;
        for(int direction=0;direction<Directions.Length;direction++){
            bool enabled=Directions[direction]!="off";
            pet.SetMouseTracking(enabled);
            Vector2 cursor=face+Vector2.Scale(Offsets[direction],new Vector2(SampleBounds.width*.6f,SampleBounds.height*.55f));
            for(int frame=0;frame<100;frame++){
                Vector3 before=Sight(pet);Frame(pet,phase,SampleBounds,cursor,pet.settings.MouseTracking);
                if(direction>0)maxStep=Mathf.Max(maxStep,Vector3.Angle(before,Sight(pet)));
            }
            measured[direction]=Orientation(pet,Sight(pet));
            separations[direction]=Vector3.Angle(pet.Gaze.LeftDirection,pet.Gaze.RightDirection);
            // Skinning is submitted once per engine frame even for a manually rendered camera.
            // Hold the exact sampled pose through the next submission. FullPet normally reads
            // the native pointer in LateUpdate, which must not overwrite this fixed input.
            pet.enabled=false;
            Color32[] facePixels;
            try {
                yield return null;
                yield return new WaitForEndOfFrame();
                facePixels=Portrait(pet,Path.Combine(output,role+"-"+Names[pose]+"-"+Directions[direction]+".png"),rows,role,Names[pose],Directions[direction],phase,Lids(pet));
            }finally{pet.enabled=true;}
            if(direction==0)neutral=facePixels;
            if(direction>=1&&direction<=4)check(ChangedPixels(neutral,facePixels)>140,label+" distinct rendered face pixels toward "+Directions[direction]);
            if(direction==1)left=facePixels;
            if(direction==2)check(ChangedPixels(left,facePixels)>280,label+" opposite cursor targets give distinct rendered portraits");
        }
        rows.Flush();
        foreach(int direction in new[]{1,2,3,4})
            check(Mathf.Abs(separations[direction]-separations[5])<1.1f,label+" eye alignment at "+Directions[direction]);
        check(measured[1].x<measured[0].x-4&&measured[2].x>measured[0].x+4,label+" tracks left and right in camera space");
        check(measured[3].y>measured[0].y+3&&measured[4].y<measured[0].y-3,label+" tracks above and below the face in camera space");
        check(measured[5].magnitude<3,label+" disabling tracking restores camera-facing eyes");
        check(Vector2.Distance(measured[0],measured[5])<3,label+" cursor over the face retains eye contact");
        check(maxStep<5,label+" largest gaze step under abrupt pointer and toggle changes: "+maxStep.ToString("F3",CultureInfo.InvariantCulture)+" degrees");

        // Compare the real window's cached Win32 cursor with an equivalent direct sample.
        var b=desktop.PetBounds;var physical=new Rect(b.Left,b.Top,b.Width,b.Height);
        pet.SetMouseTracking(true);
        for(int i=0;i<100;i++){
            pet.Motion2.Evaluate(phase,Step,Vector2.zero);pet.UpdateCamera();pet.UpdateMouseGaze(Step);
        }
        Vector3 native=Sight(pet);
        for(int i=0;i<100;i++)Frame(pet,phase,physical,desktop.PointerPosition,true);
        check(desktop.PointerAvailable&&Vector3.Angle(native,Sight(pet))<.25f,label+" production Win32 pointer and equivalent desktop coordinates give the same direction");
    }
    static void SwitchTracking(FullPet pet,string role,int pose,Action<bool,string> check) {
        pet.Motion2.SampleForTest(Clips[pose],.55f,Poses[pose]);pet.UpdateCamera();
        var cursor=FacePoint(pet,SampleBounds)+new Vector2(460,0);
        double now=pet.Now;
        for(int i=0;i<100;i++)Frame(pet,now,SampleBounds,cursor,true);
        var eyes=pet.Gaze.Angles;var head=pet.Gaze.HeadAngles;bool oldRole=pet.IsKeqing;
        pet.SelectCharacter(oldRole?"mint":"keqing");
        check(pet.IsKeqing!=oldRole&&pet.Motion2.Pose==Poses[pose]&&Vector2.Distance(eyes,pet.Gaze.Angles)<.02f&&
            Vector2.Distance(head,pet.Gaze.HeadAngles)<.02f,role+" "+Names[pose]+" eye and head follow offsets survive character switch");
        Frame(pet,now,SampleBounds,cursor,true);
        check(Orientation(pet,Sight(pet)).x>8,role+" "+Names[pose]+" new character's first visible gaze stays on the same side");
        pet.SelectCharacter(oldRole?"keqing":"mint");
    }
    static IEnumerator Routes(FullPet pet,string role,StreamWriter rows,Action<bool,string> check) {
        int[][] routes={new[]{0,1},new[]{1,2},new[]{2,3},new[]{3,1},new[]{1,3},new[]{3,2},new[]{2,0}};
        foreach(var route in routes){
            int from=route[0],to=route[1];float maxStep=0;
            pet.Motion2.SampleForTest(Clips[from],.55f,Poses[from]);
            pet.UpdateCamera();
            Vector2 cursor=FacePoint(pet,SampleBounds)+new Vector2(330,-125);
            for(int frame=0;frame<100;frame++)Frame(pet,.55,SampleBounds,cursor,true);
            Vector3 previous=Sight(pet);float previousLid=Lids(pet);
            double start=pet.Now;pet.Motion2.ChangePose(Poses[to],start);
            int count=0,settled=0;
            for(;count<1500&&settled<30;count++){
                double at=start+count/60d;
                pet.Motion2.Tick(at,false);Frame(pet,at,SampleBounds,cursor,true);
                Vector3 sight=Sight(pet);float lid=Lids(pet);
                if(lid<35&&previousLid<35)maxStep=Mathf.Max(maxStep,Vector3.Angle(previous,sight));
                previous=sight;previousLid=lid;
                if(pet.Motion2.Pose==Poses[to]&&!pet.Busy)settled++;
            }
            rows.WriteLine(FormattableString.Invariant($"{role},{Names[from]},{Names[to]},{count},{maxStep:F4},{settled}"));rows.Flush();
            check(settled>=30,role+" "+Names[from]+" to "+Names[to]+" reaches the target while following the pointer");
            check(maxStep<8,role+" "+Names[from]+" to "+Names[to]+" visible-eye frame continuity: "+maxStep.ToString("F3",CultureInfo.InvariantCulture)+" degrees");
            yield return null;
        }
    }
    internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check) {
        yield return new WaitForSecondsRealtime(1);
        var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--seated-gaze-output");
        string output=index>=0&&index+1<args.Length?Path.GetFullPath(args[index+1]):Path.Combine(folder,"SeatedGaze");
        Directory.CreateDirectory(output);pet.VerificationOwnsMotion=true;
        pet.SetActions(false,30);pet.SetRelocation(false,5);desktop.Dock(false);pet.RefreshSupportAfterRelocation();
        check(desktop.Ready&&Native.GetCursorPos(out var cursor)&&desktop.PointerAvailable,"Windows cursor available through desktop input");
        using(var rows=new StreamWriter(Path.Combine(output,"portraits.csv")))
        using(var routes=new StreamWriter(Path.Combine(output,"transitions.csv"))){
            rows.WriteLine("role,pose,target,width,height,eyeCenterX,eyeCenterY,fixedPhase,lids,eyeYaw,eyePitch,headYaw,headPitch");
            routes.WriteLine("role,from,to,frames,visibleEyeMaxStepDeg,settledFrames");
            foreach(bool keqing in new[]{false,true}){
                pet.SelectCharacter(keqing?"keqing":"mint");
                string role=keqing?"Keqing":"Mint";
                for(int pose=1;pose<4;pose++){
                    var grid=Grid(pet,desktop,role,pose,output,rows,check);
                    while(grid.MoveNext())yield return grid.Current;
                    SwitchTracking(pet,role,pose,check);yield return null;
                }
                var motion=Routes(pet,role,routes,check);while(motion.MoveNext())yield return motion.Current;
            }
        }
    }
 }
}
