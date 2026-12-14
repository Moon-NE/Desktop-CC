using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MintUnityFull {
    internal static class DafeiyuEarVerification {
        internal static IEnumerator Run(FullPet pet,string folder,Action<bool,string> check){
            pet.VerificationOwnsMotion=true;
            pet.SelectCharacter("dafeiyu");
            pet.enabled=false;
            var motion=pet.Motion2;
            var skin=pet.skin;
            var bones=pet.model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var roots=new[]{bones["ear.L.001"],bones["ear.R.001"]};
            var head=bones["頭"];
            var mesh=new Mesh();
            var vertices=new List<Vector3>(skin.sharedMesh.vertexCount);
            var image=new Texture2D(540,360,TextureFormat.RGB24,false);
            var shot=new GameObject("Ear motion verification").AddComponent<Camera>();
            var rt=RenderTexture.GetTemporary(image.width,image.height,24);
            var frames=Path.Combine(folder,"WhaleEars");
            Directory.CreateDirectory(frames);
            try{
                motion.SampleForTest("B1",2,1);
                var weights=skin.sharedMesh.boneWeights;
                var ids=new int[2];
                void Bake(){skin.BakeMesh(mesh);mesh.GetVertices(vertices);}
                Vector3 HeadPoint(int index)=>head.InverseTransformPoint(skin.transform.TransformPoint(vertices[index]));
                Bake();
                for(int i=0;i<2;i++){
                    string prefix=i==0?"ear.L.00":"ear.R.00";
                    for(int j=1;j<=3;j++){
                        var bone=bones[prefix+j];int index=Array.IndexOf(skin.bones,bone);
                        check(bone.parent==(j==1?head:bones[prefix+(j-1)])&&index>=0&&weights.Any(w=>w.boneIndex0==index&&w.weight0>.5f),prefix+j+" moves its own weighted ear vertices");
                    }
                    int tip=Array.IndexOf(skin.bones,bones[prefix+"3"]);
                    var outward=head.InverseTransformDirection(roots[i].position-roots[1-i].position).normalized;
                    ids[i]=Enumerable.Range(0,vertices.Count).Where(v=>weights[v].boneIndex0==tip&&weights[v].weight0>.8f).OrderByDescending(v=>Vector3.Dot(HeadPoint(v),outward)).First();
                }
                using(var csv=new StreamWriter(Path.Combine(frames,"displacement.csv"))){
                    csv.WriteLine("pose,leftTipMm,rightTipMm,maxRootDeg");
                    foreach(string clip in new[]{"A3","B1","B5","M_00","LeanIn","CrossSeatFront","CrossSeatSide","WSeat"}){
                        motion.SampleForTest(clip,4.16f,FullPet.PoseForClip(clip));Bake();
                        var start=new[]{HeadPoint(ids[0]),HeadPoint(ids[1])};
                        var rest=roots.Select(b=>b.localRotation).ToArray();
                        var peak=new float[2];float angle=0,difference=0;var turns=new float[2];
                        for(int f=1;f<=34;f++){
                            motion.Evaluate(4.16+f/24.0,1f/24,Vector2.zero);Bake();
                            for(int i=0;i<2;i++){
                                peak[i]=Mathf.Max(peak[i],Vector3.Distance(HeadPoint(ids[i]),start[i])*1000);
                                turns[i]=Quaternion.Angle(rest[i],roots[i].localRotation);angle=Mathf.Max(angle,turns[i]);
                            }
                            difference=Mathf.Max(difference,Mathf.Abs(turns[0]-turns[1]));
                        }
                        csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1:F2},{2:F2},{3:F2}",clip,peak[0],peak[1],angle));
                        check(peak.All(p=>p>12&&p<90)&&angle>7&&angle<20&&difference>4,clip+" both skinned ear tips move independently in head space: "+peak[0].ToString("F1")+"/"+peak[1].ToString("F1")+" mm");
                        yield return null;
                    }
                }
                foreach(string action in new[]{"tap","stroke","drag"}){
                    // Compare identical absolute phase with and without interaction; remove body/head motion.
                    double t=action=="tap"?13.7:action=="stroke"?20.5:27.3;
                    float delay=action=="drag"?2.1f:.9f;
                    motion.SampleForTest("B1",(float)t+delay,1);
                    var neutral=roots.Select(b=>b.localRotation).ToArray();
                    motion.SampleForTest("B1",(float)t,1);
                    bool accepted=true;
                    if(action=="tap")accepted=motion.RandomAction(t);
                    else if(action=="stroke")accepted=motion.Stroke(t);
                    else motion.Tick(t,true);
                    for(int n=1;n<=Mathf.RoundToInt(delay*30);n++){
                        double clock=t+n/30.0;motion.Tick(clock,action=="drag");motion.Evaluate(clock,1f/30,Vector2.zero);
                    }
                    check(accepted&&Enumerable.Range(0,2).All(i=>Quaternion.Angle(neutral[i],roots[i].localRotation)>4),action+" raises both ears");
                    if(action=="drag")motion.Tick(t+delay+.01,false);
                    for(int n=1;n<=90;n++){double clock=t+delay+n/30.0;motion.Tick(clock,false);motion.Evaluate(clock,1f/30,Vector2.zero);}
                    var relaxed=roots.Select(b=>b.localRotation).ToArray();
                    motion.SampleForTest("B1",(float)t+delay+3,1);
                    check(Enumerable.Range(0,2).All(i=>Quaternion.Angle(relaxed[i],roots[i].localRotation)<.5f),action+" settles back to idle");
                }
                // Capture real rendered frames after the skinning update. Follow the head to show the ears at desktop scale.
                motion.SampleForTest("CrossSeatFront",4.1f,6);pet.UpdateCamera();
                shot.CopyFrom(pet.modelCamera);shot.enabled=false;shot.targetTexture=rt;
                shot.clearFlags=CameraClearFlags.SolidColor;shot.backgroundColor=new Color(.87f,.92f,.96f);
                shot.orthographic=true;shot.orthographicSize=Vector3.Distance(roots[0].position,roots[1].position)*1.10f;
                shot.aspect=(float)rt.width/rt.height;
                var leftEye=bones["左目"];var rightEye=bones["右目"];
                for(int f=0;f<91;f++){
                    double clock=4.10+f/24.0;
                    if(f==46)check(motion.Stroke(clock),"stroked cross-legged pose accepts ear interaction");
                    motion.Evaluate(clock,1f/24,Vector2.zero);
                    pet.UpdateCamera();pet.ApplyMouseGaze(new Rect(0,0,540,360),Vector2.zero,false,1f/24);
                    var ears=(roots[0].position+roots[1].position)*.5f;
                    var eyes=(leftEye.position+rightEye.position)*.5f;
                    // Eye and ear origins straddle the head pivot in depth in the original PMX.
                    // This defines the frontal head view even while the seated rig is turning to the desktop lens.
                    var up=(Vector3.Lerp(eyes,ears,.375f)-head.position).normalized;
                    var front=Vector3.ProjectOnPlane(eyes-ears,up).normalized;
                    var q=Quaternion.LookRotation(-front,up);
                    shot.transform.SetPositionAndRotation(ears-up*.017f+front*2,q);
                    yield return new WaitForEndOfFrame();
                    shot.Render();
                    var old=RenderTexture.active;
                    try{RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();}
                    finally{RenderTexture.active=old;}
                    File.WriteAllBytes(Path.Combine(frames,f.ToString("000")+".png"),image.EncodeToPNG());
                }
            }finally{
                shot.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(shot.gameObject);Object.Destroy(image);Object.Destroy(mesh);pet.enabled=true;
            }
        }
    }
}
