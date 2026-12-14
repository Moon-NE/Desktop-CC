using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    internal static class MintLookPhysicsVerification
    {
        sealed class Surface
        {
            public SkinnedMeshRenderer skin;
            public Transform chest,neck,left,right;
            public List<(int slot,int[] ids)> regions=new List<(int,int[])>();

            public Surface(SkinnedMeshRenderer renderer)
            {
                skin=renderer;
                var bones=skin.bones;
                var nodes=renderer.transform.root.GetComponentsInChildren<Transform>(true);
                chest=bones.First(b=>b.name=="上半身2");
                neck=bones.FirstOrDefault(b=>b.name=="首")??nodes.First(b=>b.name=="首");
                left=bones.First(b=>b.name=="左腕");
                right=bones.First(b=>b.name=="右腕");
                var springs=new[]{bones.First(b=>b.name=="左胸上2"),bones.First(b=>b.name=="右胸上2")};
                var local=springs.Select(b=>b.localPosition).ToArray();
                var baked=new Mesh();
                try
                {
                    var rest=Bake(baked);
                    foreach(var spring in springs)spring.position+=Vector3.up*.01f;
                    var shifted=Bake(baked);
                    for(int s=0;s<baked.subMeshCount;s++)
                    {
                        var ids=baked.GetTriangles(s).Distinct().Where(i=>shifted[i].y-rest[i].y>.0025f).ToArray();
                        if(ids.Length>10)regions.Add((s,ids));
                    }
                }
                finally{for(int i=0;i<springs.Length;i++)springs[i].localPosition=local[i];UnityEngine.Object.Destroy(baked);}
            }

            public Vector3[] Bake(Mesh mesh)
            {
                skin.BakeMesh(mesh);
                return mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
            }

            public void Compare(string look,Vector3[] moving,Vector3[] rest,TextWriter csv)
            {
                Vector3 up=(neck.position-chest.position).normalized;
                Vector3 forward=Vector3.Cross(left.position-right.position,up).normalized;
                if(Vector3.Dot(forward,(skin.bones.First(b=>b.name=="左胸上2").position-chest.position))<0)forward=-forward;
                foreach(var region in regions)
                {
                    float[] depth=region.ids.Select(i=>1000*Vector3.Dot(rest[i]-chest.position,forward)).OrderBy(x=>x).ToArray();
                    float mean=region.ids.Average(i=>1000*Vector3.Distance(moving[i],rest[i]));
                    csv.WriteLine(FormattableString.Invariant($"{look},{region.slot},{skin.sharedMaterials[region.slot].name},{depth.Length},{depth[(int)(.95f*(depth.Length-1))]:F2},{depth[depth.Length-1]:F2},{mean:F2}"));
                }
            }
        }

        static Transform[] Chain(Transform root)
        {
            var chain=new List<Transform>();
            Transform node=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Bn_m_tail_001");
            while(node!=null)
            {
                chain.Add(node);
                Transform next=null;
                for(int i=0;i<node.childCount;i++)
                    if(node.GetChild(i).name.StartsWith("Bn_m_tail_",StringComparison.Ordinal)){next=node.GetChild(i);break;}
                node=next;
            }
            return chain.ToArray();
        }

        static void Capture(FullPet pet,string path,float orbit=0)
        {
            pet.UpdateCamera();
            var camera=pet.modelCamera.transform;
            var pivot=camera.position+camera.forward*4;
            camera.RotateAround(pivot,Vector3.up,orbit);
            // Two samples may be taken in the same engine frame. Explicitly bake
            // this sample so the render thread cannot reuse the previous skinning pass.
            var skin=pet.OriginalVisible?pet.OriginalLook.Renderer:pet.skin;
            var mesh=new Mesh();
            var snapshot=new GameObject("Physics verification snapshot");
            bool off=skin.forceRenderingOff;
            try
            {
                skin.BakeMesh(mesh);
                snapshot.transform.SetParent(skin.transform,false);
                snapshot.layer=skin.gameObject.layer;
                snapshot.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=snapshot.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=skin.sharedMaterials;
                var block=new MaterialPropertyBlock();
                for(int i=0;i<mesh.subMeshCount;i++){skin.GetPropertyBlock(block,i);renderer.SetPropertyBlock(block,i);}
                skin.forceRenderingOff=true;
                pet.modelCamera.Render();
                OutfitVerification.Capture(pet.Picture,path);
            }
            finally
            {
                snapshot.SetActive(false);skin.forceRenderingOff=off;
                UnityEngine.Object.Destroy(snapshot);UnityEngine.Object.Destroy(mesh);
                pet.UpdateCamera();
            }
        }

        internal static IEnumerator Run(FullPet pet,string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(.5f);
            var motion=pet.Motion2;
            pet.VerificationOwnsMotion=true;
            pet.enabled=false;
            check(pet.OriginalLook == null, "Original model deferred until first use");
            pet.SetMintLook(true);
            var o=pet.OriginalLook;
            var source=Chain(pet.model.transform);
            // Both actors share a scene root. Walk from a known original bone for its own chain.
            var target=Chain(o.Renderer.bones.First(t=>t.name=="Bn_m_tail_001"));
            var mesh=new Mesh();
            try
            {
                var pajama=new Surface(pet.skin);
                var orig=new Surface(o.Renderer);
                check(pajama.regions.Count>=2 && orig.regions.Count>=2,"Both outfits have weighted skin and clothing samples");
                using(var csv=new StreamWriter(Path.Combine(folder,"mint-chest.csv")))
                {
                    csv.WriteLine("look,slot,material,weighted_vertices,front_p95_mm,front_max_mm,mean_spring_motion_mm");
                    motion.SampleForTest("A3",.7f,0);
                    motion.Tick(1,true,GrabKind.Body);
                    for(int f=0;f<24;f++)motion.Evaluate(1+f/60.0,1f/60,new Vector2(820,620));
                    o.Sample(motion);
                    var a=pajama.Bake(mesh);var b=orig.Bake(mesh);
                    motion.Rig.RestoreChestPose();o.Sample(motion);
                    pajama.Compare("pajamas",a,pajama.Bake(mesh),csv);orig.Compare("original",b,orig.Bake(mesh),csv);
                    motion.Tick(2,false);
                    motion.SampleForTest("A3",.7f,0);
                    o.Sample(motion);
                    a=pajama.Bake(mesh);b=orig.Bake(mesh);
                    pajama.Compare("standing-pajamas",a,a,csv);orig.Compare("standing-original",b,b,csv);
                }
                foreach(bool original in new[]{false,true}){
                    pet.SetMintLook(original);
                    Capture(pet,Path.Combine(folder,original?"standing-original.png":"standing-pajamas.png"));
                    Capture(pet,Path.Combine(folder,original?"profile-original.png":"profile-pajamas.png"),75);
                }
                var anchors=new[]{ "左胸上2","右胸上2" };
                var from=anchors.Select(n=>pet.skin.bones.First(t=>t.name==n)).ToArray();
                var to=anchors.Select(n=>o.Renderer.bones.First(t=>t.name==n)).ToArray();
                using(var csv=new StreamWriter(Path.Combine(folder,"mint-spring.csv"))){
                    csv.WriteLine("fps,peak_mm,transfer_error_mm,settled_mm");
                    foreach(int fps in new[]{20,30,60}){
                        motion.SampleForTest("A3",0,0);motion.Tick(0,true,GrabKind.Body);
                        float peak=0,error=0,settled=0;
                        for(int f=0;f<fps*7;f++){
                            double time=f/(double)fps;
                            if(f==fps)motion.Tick(time,false);
                            motion.Evaluate(f<fps?time:2.0,1f/fps,f<fps?new Vector2(820,620):Vector2.zero);
                            o.Sample(motion);
                            var a=from.Select(t=>t.position).ToArray();
                            var b=to.Select(t=>t.position).ToArray();
                            motion.Rig.RestoreChestPose();o.Sample(motion);
                            for(int i=0;i<a.Length;i++){
                                var move=a[i]-from[i].position;
                                var copy=b[i]-to[i].position;
                                peak=Mathf.Max(peak,1000*copy.magnitude);
                                error=Mathf.Max(error,1000*(move-copy).magnitude);
                                if(f>=6*fps)settled=Mathf.Max(settled,1000*copy.magnitude);
                            }
                        }
                        csv.WriteLine(FormattableString.Invariant($"{fps},{peak:F3},{error:F3},{settled:F3}"));
                        check(peak>15 && peak<26.1f && error<.1f && settled<3,"Chest transfer and settling at "+fps+" FPS / "+peak+" / "+error+" / "+settled);
                    }
                }
                string preview=Path.Combine(folder,"mint-tail-preview");Directory.CreateDirectory(preview);
                using var tailCsv=new StreamWriter(Path.Combine(folder,"mint-tail.csv"));
                tailCsv.WriteLine("clip,fps,frames,max_tangent_mismatch_deg,max_bend_deg,max_local_step_deg,max_driver_bend_deg,max_tip_distance_mm");
                foreach(int fps in new[]{20,60})
                foreach(string clip in new[]{"A3","ShoulderLook","M_00","M_27","M_34","HeelSit","LegUp","FrontProne","CrossSeatFront","WSeat","transition"})
                {
                    string start=clip=="transition"?"A3":clip;
                    motion.SampleForTest(start,0,FullPet.PoseForClip(start));
                    o.Sample(motion);
                    var previous=target.Select(t=>t.localRotation).ToArray();
                    int frames=fps*(clip=="transition"?12:3);
                    float error=0,bend=0,step=0,driverBend=0,tipError=0;
                    for(int f=0;f<frames;f++)
                    {
                        double now=f/(double)fps;
                        if(clip=="transition"){
                            if(f==fps)motion.ChangePose(3,now);
                            if(f==5*fps)motion.ChangePose(5,now);
                            if(f==9*fps)motion.ChangePose(0,now);
                            motion.Tick(now,false);
                        }
                        motion.Evaluate(now,1f/fps,Vector2.zero);
                        o.Sample(motion);
                        Vector3 last=Vector3.zero,driverLast=Vector3.zero;
                        for(int i=0;i<target.Length-1;i++){
                            var dir=target[i+1].position-target[i].position;
                            var wanted=source[i+1].position-source[i].position;
                            error=Mathf.Max(error,Vector3.Angle(dir,wanted));
                            if(i>0){bend=Mathf.Max(bend,Vector3.Angle(dir,last));driverBend=Mathf.Max(driverBend,Vector3.Angle(wanted,driverLast));}
                            if(f>0)step=Mathf.Max(step,Quaternion.Angle(target[i].localRotation,previous[i]));
                            last=dir;driverLast=wanted;previous[i]=target[i].localRotation;
                        }
                        var end=target.Length-1;
                        if(f>0)step=Mathf.Max(step,Quaternion.Angle(target[end].localRotation,previous[end]));
                        previous[end]=target[end].localRotation;
                        tipError=Mathf.Max(tipError,1000*((target[end].position-target[0].position)-(source[end].position-source[0].position)).magnitude);
                        if(fps==20 && f%2==0 && (clip=="LegUp"||clip=="M_27"||clip=="M_34"))
                            Capture(pet,Path.Combine(preview,clip+"-"+f.ToString("D3")+".png"),115);
                    }
                    tailCsv.WriteLine(FormattableString.Invariant($"{clip},{fps},{frames},{error:F2},{bend:F2},{step:F2},{driverBend:F2},{tipError:F2}"));
                    tailCsv.Flush();
                    check(error<.3f && tipError<2,"All tail segments follow their matching direction and length in "+clip+" at "+fps+" FPS / "+error+" / "+tipError);
                    check(bend<66 && step<240f/fps+.3f,"Tail curvature and per-frame rotation stay bounded in "+clip+" at "+fps+" FPS / "+bend+" / "+step);
                    yield return null;
                }
                check(target.Length==17 && source.Length>=17,"Checked the complete original tail against the matching pajama links");
            }
            finally{UnityEngine.Object.Destroy(mesh);pet.enabled=true;}
        }
    }
}
