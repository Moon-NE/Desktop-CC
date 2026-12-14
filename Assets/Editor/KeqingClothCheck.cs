using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MintUnityFull;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class KeqingClothCheck
{
    const int Size = 448;
    public static void Run()
    {
        if(Environment.GetCommandLineArgs().Contains("--refresh-rig"))BuildKeqing.Prepare();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string folder = "Evidence/v2/keqing-cloth/" + (Environment.GetCommandLineArgs().Contains("--baseline") ? "before" : "after");
        if(Environment.GetCommandLineArgs().Contains("--pose-regression"))folder="Evidence/v2/motion-fixes/contacts/skirt-regression";
        Directory.CreateDirectory(folder);
        var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/Keqing/KeqingModel.prefab"));
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var library = AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/Keqing/KeqingMotions.asset");
        var report = new StringBuilder();
        var camera = new GameObject("Fabric inspection").AddComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.86f,.88f,.91f);
        var target = new RenderTexture(Size,Size,24);
        var sheet = new Texture2D(Size*3,Size,TextureFormat.RGB24,false);
        camera.targetTexture = target;
        var mesh = new Mesh();
        var surface = new GameObject("Sampled garment");
        surface.transform.SetParent(skin.transform,false);
        surface.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = surface.AddComponent<MeshRenderer>();
        using (var motion = new MotionPlayerV2(model,skin,library,0,0,false))
        {
            renderer.sharedMaterials = skin.sharedMaterials;
            int legs=Array.FindIndex(skin.sharedMaterials,m=>m.name.Replace(" (Instance)","")=="腿");
            if(legs<0)throw new InvalidOperationException("Missing leg surface");
            var hem=SelectEdges(skin);
            if(Environment.GetCommandLineArgs().Contains("--audit")){
                var audit=new StringBuilder("clip,phase,intersecting_skirt_edges\n");
                foreach(var item in library.clips.Concat(library.mintClips)){
                    motion.SampleForTest(item.name,0,FullPet.PoseForClip(item.name));
                    double time=0;
                    foreach(var phase in new[]{.03f,.12f,.25f,.375f,.5f,.625f,.75f,.86f,.97f}){
                        double until=phase*item.length;
                        while(time<until){float dt=(float)Math.Min(1d/30,until-time);time+=dt;motion.Evaluate(time,dt,Vector2.zero);}
                        skin.BakeMesh(mesh);
                        var points=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                        var detail=new StringBuilder();
                        int count=CountCrossings(mesh,legs,hem,points,motion.Rig,detail,skin);
                        if(count>0)report.AppendLine($"{item.name} {phase:F3}").Append(detail);
                        audit.AppendLine($"{item.name},{phase:F3},{count}");
                    }
                }
                File.WriteAllText(folder+"/motion-audit.csv",audit.ToString());
                var changes=new StringBuilder("seconds,clip,intersecting_skirt_edges\n");
                motion.SampleForTest("A3",0,0);
                for(int frame=0;frame<=30*13;frame++){
                    double now=frame/30d;
                    if(frame==12)motion.ChangePose(1,now);
                    if(frame==68)motion.ChangePose(2,now);
                    if(frame==130)motion.ChangePose(4,now);
                    if(frame==204)motion.ChangePose(5,now);
                    bool drag=frame>=330&&frame<348;
                    motion.Tick(now,drag,GrabKind.Body);motion.Evaluate(now,1f/30,drag?new Vector2(420,120):Vector2.zero);
                    if(frame%5!=0)continue;
                    skin.BakeMesh(mesh);
                    var points=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                    changes.AppendLine($"{now:F2},{motion.ClipName},{CountCrossings(mesh,legs,hem,points,motion.Rig,null,skin)}");
                }
                File.WriteAllText(folder+"/transition-audit.csv",changes.ToString());
            }
            foreach (string clip in new[]{"B1","M_00","M_08","B6","D2","E2","C1","A3","B5","M_27","M_28","M_29","M_30","M_31","F1","F2"})
            {
                motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));
                float time = clip.StartsWith("M_") && int.Parse(clip.Substring(2))>=28 ? library.Find(clip).length*.5f : .9f;
                if(clip=="B6"||clip=="F1"||clip=="F2")time=library.Find(clip).length*(clip=="B6"?.5f:clip=="F1"?.375f:.12f);
                for (int frame=1;frame<=Mathf.CeilToInt(60*time);frame++)
                    motion.Evaluate(Math.Min(frame/60f,time),1/60f,Vector2.zero);
                skin.BakeMesh(mesh);
                mesh.RecalculateBounds();
                skin.enabled=false;
                var points = mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                int crossings=CountCrossings(mesh,legs,hem,points,motion.Rig,report,skin);
                report.AppendLine($"{clip}  skirt edges crossing the leg mesh: {crossings} / {hem.Length}");
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var point in points) bounds.Encapsulate(point);
                int index=0;
                foreach(float yaw in new[]{0f,60f,155f})
                {
                    var dir=Quaternion.Euler(-5,yaw,0)*Vector3.forward;
                    camera.transform.position=bounds.center+dir*(4+bounds.extents.magnitude);
                    camera.farClipPlane=12+bounds.size.magnitude*2;
                    camera.transform.rotation=Quaternion.LookRotation(-dir);
                    camera.orthographicSize=points.Max(pt=>{var v=camera.transform.InverseTransformVector(pt-bounds.center);return Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y));})*1.06f;
                    camera.Render();RenderTexture.active=target;
                    sheet.ReadPixels(new Rect(0,0,Size,Size),index++*Size,0);
                }
                sheet.Apply();
                File.WriteAllBytes(folder+"/"+clip+".png",sheet.EncodeToPNG());
                skin.enabled=true;
            }
        }
        File.WriteAllText(folder+"/intersections.txt",report.ToString());
        RenderTexture.active=null;
        foreach(var obj in new Object[]{surface,mesh,camera.gameObject,target,sheet,model}) Object.DestroyImmediate(obj);
    }
    static Vector2Int[] SelectEdges(SkinnedMeshRenderer skin)
    {
        var skirt=skin.bones.Select(b=>b.name.StartsWith("裙_")).ToArray();
        var free=skin.sharedMesh.boneWeights.Select(w=>
            (skirt[w.boneIndex0]?w.weight0:0)+(skirt[w.boneIndex1]?w.weight1:0)+
            (skirt[w.boneIndex2]?w.weight2:0)+(skirt[w.boneIndex3]?w.weight3:0)>.12f).ToArray();
        var indices=skin.sharedMesh.triangles;
        var edges=new HashSet<Vector2Int>();
        for(int i=0;i<indices.Length;i+=3)for(int j=0;j<3;j++){
            int a=indices[i+j], b=indices[i+(j+1)%3];
            if(free[a]&&free[b])edges.Add(new Vector2Int(Math.Min(a,b),Math.Max(a,b)));
        }
        return edges.ToArray();
    }
    static int CountCrossings(Mesh mesh,int legs,Vector2Int[] edges,Vector3[] points,MintRigV2 rig,StringBuilder detail=null,SkinnedMeshRenderer skin=null)
    {
        var triangles=mesh.GetTriangles(legs);
        var shape=new Mesh{vertices=points,triangles=triangles};
        var weights=skin?skin.sharedMesh.boneWeights:null;
        var bones=skin?skin.bones:null;
        var obj=new GameObject("Posed tights");
        var tights=obj.AddComponent<MeshCollider>();tights.sharedMesh=shape;
        var surface=GarmentVertices(mesh,points,skin.transform,rig);
        int count=0;
        bool backfaces=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
        try{
            foreach(var edge in edges){
                var start=surface[edge.x];var delta=surface[edge.y]-start;
                if(delta.sqrMagnitude>1e-12f&&tights.Raycast(new Ray(start,delta.normalized),out var hit,delta.magnitude)){
                    if(detail!=null&&count%9==0){
                        var p=hit.point;
                        var distances=new Vector2[2];
                        for(int k=0;k<2;k++){
                            Vector3 a=rig.CapsulesA[3+k],b=rig.CapsulesB[3+k],axis=(b-a).normalized;
                            distances[k]=new Vector2(Vector3.Dot(p-a,axis),Vector3.Cross(p-a,axis).magnitude);
                        }
                        detail.AppendLine($"  {bones[weights[edge.x].boneIndex0].name} on {bones[weights[triangles[hit.triangleIndex*3]].boneIndex0].name} L/R along,radius {distances[0]:F3} {distances[1]:F3}");
                    }
                    count++;
                }
            }
        }
        finally{Physics.queriesHitBackfaces=backfaces;Object.DestroyImmediate(obj);Object.DestroyImmediate(shape);}
        return count;
    }
    struct Probe { public Vector3 point,normal; public Color color; }
    internal static Vector3[] GarmentVertices(Mesh mesh,Vector3[] points,Transform skin,MintRigV2 rig,int garment=3)
    {
        var shader=AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/KeqingClothProbe.compute");
        var colors=mesh.colors32;var normals=mesh.normals;
        var input=new Probe[points.Length];var result=new Vector3[points.Length];
        for(int i=0;i<input.Length;i++)
            input[i]=new Probe{point=points[i],normal=skin.TransformDirection(normals[i]).normalized,color=colors.Length==0?Color.white:(Color)colors[i]};
        using(var source=new ComputeBuffer(points.Length,40))
        using(var output=new ComputeBuffer(points.Length,12)){
            int kernel=shader.FindKernel("Fit");
            source.SetData(input);
            shader.SetBuffer(kernel,"Samples",source);shader.SetBuffer(kernel,"Fitted",output);
            shader.SetInt("PointCount",points.Length);shader.SetFloat("_Garment",garment);
            shader.SetFloat("_MintRaisedKnee",Shader.GetGlobalFloat("_MintRaisedKnee"));
            shader.SetFloat("_MintFloor",Shader.GetGlobalFloat("_MintFloor"));
            shader.SetVectorArray("_MintCapsuleA",rig.CapsulesA);shader.SetVectorArray("_MintCapsuleB",rig.CapsulesB);
            if(garment==3){
                shader.SetVector("_KeqingHipA",Shader.GetGlobalVector("_KeqingHipA"));
                shader.SetVector("_KeqingHipB",Shader.GetGlobalVector("_KeqingHipB"));
                shader.SetVectorArray("_KeqingClothBasis",Shader.GetGlobalVectorArray("_KeqingClothBasis"));
                shader.SetVectorArray("_KeqingLap",Shader.GetGlobalVectorArray("_KeqingLap"));
            }
            shader.Dispatch(kernel,(points.Length+63)/64,1,1);
            output.GetData(result);
            int fixedVertex=Array.FindIndex(colors,c=>c.r==0);
            if(garment==3&&(fixedVertex<0||!float.IsFinite(result[fixedVertex].sqrMagnitude)||
                Vector3.Distance(result[fixedVertex],points[fixedVertex])>.0001f))
                throw new InvalidOperationException("GPU garment probe failed its fixed-vertex control.");
        }
        return result;
    }
}
