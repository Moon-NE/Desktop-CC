using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;

// Offline image delivery only; does not build or modify the released application.
public static class MintJpgSequenceExport {
    static float Ease(float u) { u = Mathf.Clamp01(u); return u*u*u*(u*(u*6-15)+10); }
    public static void Run() {
        string folder = Path.GetFullPath("../outputs/mint-jpg-150-20261117");
        string frames = Path.Combine(folder, "jpg");
        var cameraLayout = File.ReadAllLines(Path.Combine(folder,"camera-layout.csv"));
        Directory.CreateDirectory(frames);
        if (Directory.GetFiles(frames, "*.jpg").Length != 0) throw new Exception("Export folder already contains JPGs.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var library = AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset");
        library.EnsureLoaded();
        var motion = new MotionPlayerV2(model, skin, library, 2, 0, true);
        var displayed = new GameObject("Offline evaluated Mint");
        var filter = displayed.AddComponent<MeshFilter>();
        displayed.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
        skin.enabled = false;
        var camera = new GameObject("JPG export camera").AddComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.white;
        camera.allowHDR = false;
        camera.allowMSAA = true;
        camera.transform.rotation = Quaternion.Euler(0,180,0);
        const int width = 2048, height = 1024;
        var rt = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32) { antiAliasing=4 };
        camera.targetTexture = rt;
        var pixels = new Texture2D(width,height,TextureFormat.RGB24,false);
        var mesh = new Mesh();
        // The entry/exit emerge through the support edge, as in the desktop app.
        var mask = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mask.name = "White entry and exit occluder";
        mask.transform.position = new Vector3(0,-5,3);
        mask.transform.localScale = new Vector3(30,10,.01f);
        var maskMaterial = new Material(Shader.Find("Unlit/Color"));
        maskMaterial.color = Color.white;
        mask.GetComponent<Renderer>().sharedMaterial = maskMaterial;
        var log = new StringBuilder("frame,seconds,source_seconds,clip,pose,exit_finished,viewport_min_x,viewport_max_x,viewport_min_y,viewport_max_y\n");
        int simulationStep = 0;
        const double dt = 1.0/60;
        try {
            for (int frame=0; frame<150; frame++) {
                int targetStep = frame*6;
                while (simulationStep<=targetStep) {
                    double time = simulationStep*dt;
                    if (simulationStep==612) motion.Exit(time);
                    motion.Tick(time,false);
                    motion.Evaluate(time,(float)dt,Vector2.zero);
                    simulationStep++;
                }
                double now = frame*.1;
                var layout = cameraLayout[frame].Split(',');
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                camera.orthographicSize = float.Parse(layout[3],culture);
                camera.transform.position = new Vector3(float.Parse(layout[1],culture),float.Parse(layout[2],culture),4);
                displayed.SetActive(frame!=0&&!motion.ExitFinished);
                displayed.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);
                displayed.transform.localScale = skin.transform.lossyScale;
                skin.BakeMesh(mesh);
                filter.sharedMesh = mesh;
                mask.SetActive(motion.ClipName=="F2"||motion.ClipName=="F1");
                var vertices = mesh.vertices;
                // Keep breathing room and fit the current evaluated mesh as well as
                // the smoothed camera path, including secondary-bone displacement.
                float required = camera.orthographicSize*1.12f;
                foreach(var vertex in vertices) {
                    Vector3 world = displayed.transform.TransformPoint(vertex);
                    if(mask.activeSelf && world.y<0) continue;
                    required = Mathf.Max(required,world.y-camera.transform.position.y+.12f);
                    required = Mathf.Max(required,camera.transform.position.y-world.y+.12f);
                    required = Mathf.Max(required,(Mathf.Abs(world.x-camera.transform.position.x)+.12f)/2f);
                }
                camera.orthographicSize = required;
                camera.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0,0,width,height),0,0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(frames,"mint_"+(frame+1).ToString("D4")+".jpg"),pixels.EncodeToJPG(95));
                Vector3 lo = new Vector3(float.PositiveInfinity,float.PositiveInfinity,0), hi = new Vector3(float.NegativeInfinity,float.NegativeInfinity,0);
                foreach (var vertex in vertices) {
                    Vector3 p = camera.WorldToViewportPoint(displayed.transform.TransformPoint(vertex));
                    lo.x=Mathf.Min(lo.x,p.x);lo.y=Mathf.Min(lo.y,p.y);hi.x=Mathf.Max(hi.x,p.x);hi.y=Mathf.Max(hi.y,p.y);
                }
                log.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"{0},{1:F6},{2:F6},{3},{4},{5},{6:F5},{7:F5},{8:F5},{9:F5}\n",frame+1,frame/15.0,now,motion.ClipName,motion.Pose,motion.ExitFinished,lo.x,hi.x,lo.y,hi.y);
                if(frame%15==0) Debug.Log("MINT_JPG_FRAME "+(frame+1)+"/150 "+motion.ClipName);
            }
            File.WriteAllText(Path.Combine(folder,"timeline.csv"),log.ToString());
            long total = Directory.GetFiles(frames,"*.jpg").Sum(p=>new FileInfo(p).Length);
            File.WriteAllText(Path.Combine(folder,"export-result.json"),"{\"count\":150,\"width\":2048,\"height\":1024,\"fps\":15,\"duration_seconds\":10,\"jpeg_quality\":95,\"bytes\":"+total+",\"limit_bytes\":30000000,\"white_background\":true}");
            if(total>=30000000) throw new Exception("JPG delivery exceeds 30 MB: "+total);
            Debug.Log("MINT_JPG_EXPORT_COMPLETE count=150 bytes="+total);
        } finally {
            RenderTexture.active=null;
            motion.Dispose();
            rt.Release();
        }
    }
}
