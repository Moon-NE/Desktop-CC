using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;

public static class KeqingJpgSequenceExport {
    const int Width = 1440, Height = 1800, Fps = 15, Count = 150;
    const double TurnStart = 1.65, Touch = 5.4, Exit = 7.75;
    static float Ease(float t) {
        t = Mathf.Clamp01(t);
        return t*t*t*(t*(t*6-15)+10);
    }
    static Texture2D Heart() {
        const int n = 96;
        var texture = new Texture2D(n,n,TextureFormat.RGBA32,false);
        var data = new Color32[n*n];
        for (int y=0;y<n;y++) for (int x=0;x<n;x++) {
            int coverage=0;
            for(int sy=0;sy<4;sy++) for(int sx=0;sx<4;sx++) {
                float px=((x+(sx+.5f)/4)/n*2-1)*1.25f, py=((y+(sy+.5f)/4)/n*2-1)*1.25f;
                float q=px*px+py*py-1;
                if(q*q*q<=px*px*py*py*py) coverage++;
            }
            data[y*n+x]=new Color32(246,100,159,(byte)(coverage*255/16));
        }
        texture.SetPixels32(data); texture.Apply();
        return texture;
    }
    static void Composite(Texture2D pixels, Color32[] heart, Vector3 anchor, double time) {
        float fade=Ease((float)(time-9.08)/.53f);
        float age=(float)(time-Touch);
        if (fade<=0 && (age<0 || age>=1.72f)) return;
        var data=pixels.GetRawTextureData<Color32>();
        if(fade>0) {
            for(int i=0;i<data.Length;i++) data[i]=Color32.Lerp(data[i],new Color32(255,255,255,255),fade);
            return;
        }
        for(int i=0;i<3;i++) {
            float u=(age-.12f-i*.16f)/1.18f;
            if (u<=0 || u>=1) continue;
            const float scale=Height/1024f;
            int size=Mathf.RoundToInt((68+i*8)*scale*(1+.19f*Mathf.Sin(u*Mathf.PI)));
            float opacity=.94f*Mathf.Sin(u*Mathf.PI);
            int x0=Mathf.RoundToInt(anchor.x+((i-1)*(78+35*u)+Mathf.Sin(u*4+i)*13)*scale-size*.5f);
            int y0=Mathf.Min(Height-size-32,Mathf.RoundToInt(anchor.y+size*.58f+(118*u+(i==1?31:0))*scale));
            for(int y=0;y<size;y++) for(int x=0;x<size;x++) {
                int px=x+x0,py=y+y0;
                if(px<0||px>=Width||py<0||py>=Height)continue;
                var h=heart[(y*96/size)*96+x*96/size];
                if(h.a==0)continue;
                int index=py*Width+px;
                data[index]=Color32.Lerp(data[index],new Color32(h.r,h.g,h.b,255),h.a*opacity/255f);
            }
        }
    }
    public static void Run() {
        string dest=Path.GetFullPath("../outputs/keqing-jpg-150-original-turn/jpg");
        Directory.CreateDirectory(dest);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        const string root="Assets/V2/Keqing/";
        var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+"KeqingModel.prefab"));
        var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+"KeqingMotions.asset");
        var head=model.GetComponentsInChildren<Transform>().First(t=>t.name=="頭");
        var display=new GameObject("Offline render");
        display.transform.SetParent(skin.transform,false);
        var mesh=new Mesh();
        display.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=display.AddComponent<MeshRenderer>();
        var camera=new GameObject("Sequence camera").AddComponent<Camera>();
        camera.orthographic=true; camera.allowHDR=false; camera.allowMSAA=true;
        camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=Color.white;
        var rt=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
        camera.targetTexture=rt;
        var pixels=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        var heart=Heart().GetPixels32();
        var change=typeof(MotionPlayerV2).GetMethod("Switch",BindingFlags.NonPublic|BindingFlags.Instance);
        var playbackSpeed=typeof(MotionPlayerV2).GetField("playbackSpeed",BindingFlags.NonPublic|BindingFlags.Instance);
        using(var motion=new MotionPlayerV2(model,skin,library,0,0,false))
        using(var log=new StreamWriter(Path.Combine(Path.GetDirectoryName(dest),"timeline.csv"))) {
            renderer.sharedMaterials=skin.sharedMaterials;
            skin.enabled=false;
            motion.SampleForTest("A3",0,0);
            log.WriteLine("frame,clip,clipTime,visible,minX,maxX,minY,maxY");
            for(int step=0;step<=596;step++) {
                double time=step/60.0;
                if(step==99) {
                    change.Invoke(motion,new object[]{"A5",time,.42f,"changing",0});
                    playbackSpeed.SetValue(motion,library.Find("A5").length/(float)(Touch-TurnStart));
                }
                if(step==324 && !motion.Stroke(time)) throw new Exception("Could not start stroke response");
                if(step==465) motion.Exit(time);
                motion.Tick(time,false);
                motion.Evaluate(time,1f/60,Vector2.zero);
                if(step%4!=0)continue;
                int frame=1+step/4;
                float jump=Ease((float)(time-Exit)/.65f);
                var target=new Vector3(0,Mathf.Lerp(.92f,1.12f,jump),0);
                var direction=Vector3.forward;
                camera.transform.SetPositionAndRotation(target+direction*5,Quaternion.LookRotation(-direction));
                camera.orthographicSize=Mathf.Lerp(1.03f,1.50f,jump);
                display.SetActive(!motion.ExitFinished);
                skin.BakeMesh(mesh);
                float minX=float.PositiveInfinity,maxX=float.NegativeInfinity;
                float minY=float.PositiveInfinity,maxY=float.NegativeInfinity;
                foreach(var v in mesh.vertices) {
                    var point=camera.WorldToViewportPoint(display.transform.TransformPoint(v));
                    minX=Mathf.Min(minX,point.x); maxX=Mathf.Max(maxX,point.x);
                    minY=Mathf.Min(minY,point.y); maxY=Mathf.Max(maxY,point.y);
                }
                camera.Render();
                RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
                Composite(pixels,heart,camera.WorldToScreenPoint(head.position),time);
                File.WriteAllBytes(Path.Combine(dest,$"keqing_{frame:D4}.jpg"),pixels.EncodeToJPG(95));
                log.WriteLine(FormattableString.Invariant($"{frame},{motion.ClipName},{motion.SampleTime:F4},{display.activeSelf},{minX:F4},{maxX:F4},{minY:F4},{maxY:F4}"));
            }
        }
        RenderTexture.active=null; rt.Release();
        var files=Directory.GetFiles(dest,"keqing_*.jpg");
        long bytes=files.Sum(f=>new FileInfo(f).Length);
        if(files.Length!=Count||bytes>=30000000)throw new Exception($"Invalid sequence {files.Length} {bytes}");
        Debug.Log($"KEQING_JPG_COMPLETE {files.Length} {bytes} {Fps} fps");
    }
}
