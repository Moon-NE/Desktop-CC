using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;

public static class LacrimosaJpgExport {
    const int Frames=150, Fps=15, Width=1440, Height=1680;
    const int SitStep=182, ExitStep=469;
    static readonly int[] ChangeFrames={63,67,71,75,79,83,88,95,100,104,108,112,116,117};
    sealed class Snapshot {
        readonly SkinnedMeshRenderer source;
        readonly Mesh mesh=new Mesh();
        readonly MeshRenderer renderer;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        public Snapshot(SkinnedMeshRenderer source) {
            this.source=source;
            var display=new GameObject("Evaluated "+source.name);
            display.transform.SetParent(source.transform,false);
            display.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=display.AddComponent<MeshRenderer>();
        }
        public void Capture(bool visible) {
            renderer.enabled=visible&&source.enabled;
            if(renderer.enabled) {
                source.BakeMesh(mesh);
                var materials=source.sharedMaterials;
                renderer.sharedMaterials=materials;
                for(int i=0;i<materials.Length;i++) {
                    block.Clear();
                    source.GetPropertyBlock(block,i);
                    renderer.SetPropertyBlock(block.isEmpty?null:block,i);
                }
            }
            source.enabled=false;
        }
    }
    static readonly Quaternion Rotation=Quaternion.Euler(5,155,0);
    static float Smooth(float u){u=Mathf.Clamp01(u);return u*u*(3-2*u);}
    static float Opacity(int frame) {
        float t=frame/(float)Fps;
        return Smooth((t-.18f)/.56f)*(1-Smooth((t-9.28f)/.49f));
    }
    static int HiddenCount(int frame){
        int changes=ChangeFrames.Count(at=>frame>=at);
        return Math.Min(changes,ChangeFrames.Length-changes);
    }
    static void Sample(MotionPlayerV2 motion,Action<int> capture){
        for(int step=0;step<Frames*4;step++){
            double time=step/60.0;
            if(step==SitStep)motion.ChangePose(3,time);
            if(step==ExitStep)motion.Exit(time);
            motion.Tick(time,false);
            motion.Evaluate(time,1f/60,Vector2.zero);
            if(step%4==0)capture(step/4);
        }
    }
    public static void Run(){
        string output=Path.GetFullPath("../outputs/lacrimosa-jpg-150-original-wardrobe");
        string directory=Path.Combine(output,"jpg");
        Directory.CreateDirectory(directory);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        const string root="Assets/V2/Lacrimosa/";
        var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+"LacrimosaModel.prefab"));
        var outfit=model.GetComponent<LacrimosaOutfit>();
        var skin=outfit.original;
        var mesh=new Mesh();
        var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+"LacrimosaMotions.asset");
        var cam=new GameObject("Offline camera").AddComponent<Camera>();
        cam.orthographic=true;cam.aspect=(float)Width/Height;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.white;
        cam.allowHDR=false;cam.allowMSAA=true;
        var rt=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
        cam.targetTexture=rt;
        var tex=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        var bounds=new Bounds[Frames];
        var inverse=Quaternion.Inverse(Rotation);
        MotionPlayerV2 Player()=>new MotionPlayerV2(model,skin,library,0,0,true);
        using(var motion=Player())Sample(motion,frame=>{
            skin.BakeMesh(mesh);
            var vertices=mesh.vertices;
            var box=new Bounds(inverse*skin.transform.TransformPoint(vertices[0]),Vector3.zero);
            foreach(var v in vertices)box.Encapsulate(inverse*skin.transform.TransformPoint(v));
            bounds[frame]=box;
        });
        var centers=new Vector2[Frames];var sizes=new float[Frames];
        for(int f=0;f<Frames;f++){
            Vector2 sum=Vector2.zero;float zoom=0,weightSum=0;
            for(int k=-10;k<=10;k++){
                var b=bounds[Mathf.Clamp(f+k,0,Frames-1)];
                float weight=11-Mathf.Abs(k);
                sum+=(Vector2)b.center*weight;
                zoom+=Mathf.Max(b.extents.x/cam.aspect,b.extents.y)*weight;
                weightSum+=weight;
            }
            centers[f]=sum/weightSum;
            var offset=(Vector2)bounds[f].center-centers[f];
            sizes[f]=1.10f*Mathf.Max(zoom/weightSum,bounds[f].extents.y+Mathf.Abs(offset.y),(bounds[f].extents.x+Mathf.Abs(offset.x))/cam.aspect);
        }
        using(var motion=Player())
        using(var csv=new StreamWriter(Path.Combine(output,"timeline.csv"))){
            var snapshots=new[]{outfit.original,outfit.cuffs,outfit.shirtButtons,outfit.innerTop,outfit.stockingFeet,outfit.shirtWaist,outfit.innerWaist}
                .Select(source=>new Snapshot(source)).ToArray();
            var settingsType=outfit.GetType().Assembly.GetType("MintUnityFull.Settings",true);
            var settings=Activator.CreateInstance(settingsType,true);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var coat=settingsType.GetField("CoatStage",flags);
            var skirt=settingsType.GetField("SkirtStage",flags);
            var shoes=settingsType.GetField("ShoesOff",flags);
            var apply=outfit.GetType().GetMethod("Apply",flags);
            var block=new MaterialPropertyBlock();
            block.SetFloat("_Cutoff",2);
            var hair=skin.sharedMaterials.Select((m,i)=>(material:m.name,index:i))
                .Where(v=>v.material.StartsWith("髪饰",StringComparison.Ordinal)).Select(v=>v.index).ToArray();
            csv.WriteLine("frame,seconds,clip,pose,blend,hiddenGroups,opacity,quality");
            Sample(motion,frame=>{
                int hidden=HiddenCount(frame);
                coat.SetValue(settings,Mathf.Clamp(hidden-1,0,2));
                skirt.SetValue(settings,Mathf.Clamp(hidden-3,0,3));
                shoes.SetValue(settings,hidden==7);
                skin.enabled=true;
                apply.Invoke(outfit,new[]{settings});
                foreach(int slot in hair)skin.SetPropertyBlock(hidden>0?block:null,slot);
                var center=centers[frame];
                cam.transform.SetPositionAndRotation(Rotation*new Vector3(center.x,center.y,-4),Rotation);
                cam.orthographicSize=sizes[frame];
                foreach(var snapshot in snapshots)snapshot.Capture(!motion.ExitFinished);
                cam.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
                float opacity=Opacity(frame);
                if(opacity<1){
                    var pixels=tex.GetRawTextureData<Color32>();
                    var white=new Color32(255,255,255,255);
                    for(int i=0;i<pixels.Length;i++)pixels[i]=Color32.Lerp(white,pixels[i],opacity);
                }
                int quality=97;
                byte[] bytes=tex.EncodeToJPG(quality);
                while(bytes.Length>196000&&quality>85)bytes=tex.EncodeToJPG(--quality);
                if(bytes.Length>196000)throw new IOException("JPEG budget exceeded");
                File.WriteAllBytes(Path.Combine(directory,$"lacrimosa_{frame+1:D4}.jpg"),bytes);
                csv.WriteLine(FormattableString.Invariant($"{frame+1},{frame/(double)Fps:F5},{motion.ClipName},{motion.Pose},{motion.BlendAmount:F4},{hidden},{opacity:F4},{quality}"));
            });
        }
        RenderTexture.active=null;
        rt.Release();
        var files=Directory.GetFiles(directory,"lacrimosa_*.jpg");
        long size=files.Sum(f=>new FileInfo(f).Length);
        if(files.Length!=Frames||size>=30000000)throw new IOException("Invalid sequence");
        Debug.Log($"LACRIMOSA_JPG_COMPLETE {files.Length} {size} {Fps}");
    }
}
