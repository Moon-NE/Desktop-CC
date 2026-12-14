using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MintUnityFull;
using Object=UnityEngine.Object;

internal static class LacrimosaMotionReview
{
    public static void PrepareAndReview()
    {
        BuildLacrimosa.Prepare();
        Run();
    }
    public static void Run()
    {
        const string root="Assets/V2/Lacrimosa/", dest="Evidence/lacrimosa/poses";
        Directory.CreateDirectory(dest);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(root+"LacrimosaModel.prefab"));
        var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>(root+"LacrimosaMotions.asset");
        var cam=new GameObject("Motion review").AddComponent<Camera>();
        cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.79f,.79f,.79f);
        const int size=300;var rt=new RenderTexture(size,size,24);cam.targetTexture=rt;
        var previous=RenderTexture.active;
        var mesh=new Mesh();
        var snapshot=new GameObject("Sampled skin");
        snapshot.transform.SetParent(skin.transform,false);
        snapshot.AddComponent<MeshFilter>().sharedMesh=mesh;
        snapshot.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
        int clips=0;
        using(var player=new MotionPlayerV2(model,skin,library,0,0,false))
        {
            var names=library.clips.Concat(library.mintClips).Select(c=>c.name)
                .Concat(new[]{MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip,MotionLibraryV2.WSeatClip}).ToArray();
            foreach(var name in names)
            {
                float duration=name=="WSeat"?5:name.StartsWith("CrossSeat")?4:library.Find(name).length;
                var sheet=new Texture2D(size*4,size*2,TextureFormat.RGB24,false);
                for(int f=0;f<4;f++)
                {
                    player.SampleForTest(name,.001f+(duration-.004f)*f/3f,FullPet.PoseForClip(name));
                    skin.BakeMesh(mesh);
                    var pts=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                    var bounds=new Bounds(pts[0],Vector3.zero);
                    foreach(var point in pts)bounds.Encapsulate(point);
                    if(!(bounds.size.magnitude<4 && bounds.size.magnitude>.35f))
                        throw new InvalidDataException(name+" invalid deformed bounds "+bounds);
                    for(int side=0;side<2;side++)
                    {
                        var dir=Quaternion.Euler(-4,side==0?0:55,0)*Vector3.forward;
                        cam.transform.SetPositionAndRotation(bounds.center+dir*4,Quaternion.LookRotation(-dir));
                        cam.orthographicSize=pts.Max(p=>{var v=cam.transform.InverseTransformVector(p-bounds.center);return Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y));})*1.045f;
                        cam.Render();RenderTexture.active=rt;sheet.ReadPixels(new Rect(0,0,size,size),f*size,(1-side)*size);
                    }
                }
                sheet.Apply();File.WriteAllBytes(dest+"/"+name+".jpg",sheet.EncodeToJPG(92));Object.DestroyImmediate(sheet);clips++;
            }
        }
        RenderTexture.active=previous;cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(mesh);
        Debug.Log("LACRIMOSA_REVIEW_OK motions="+clips+" views="+clips*8);
    }
}