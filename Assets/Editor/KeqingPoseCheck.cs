using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MintUnityFull;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class KeqingPoseCheck {
    public static void Run(){
        bool baseline=Environment.GetCommandLineArgs().Contains("--baseline");
        string folder=baseline?"Evidence/v2/keqing-poses/before":"Evidence/v2/motion-fixes/contacts/pose-regression";
        Directory.CreateDirectory(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/Keqing/KeqingModel.prefab"));
        var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var library=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/Keqing/KeqingMotions.asset");
        var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
        var mint=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab"));
        mint.GetComponentInChildren<SkinnedMeshRenderer>().enabled=false;
        var refBones=mint.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
        var refClip=AssetDatabase.LoadAssetAtPath<MotionLibraryV2>("Assets/V2/MotionLibrary.asset").Find("M_27");
        var mesh=new Mesh();var display=new GameObject("Posed surface");
        display.transform.SetParent(skin.transform,false);display.AddComponent<MeshFilter>().sharedMesh=mesh;
        var surface=display.AddComponent<MeshRenderer>();
        var cam=new GameObject("Desktop viewing direction").AddComponent<Camera>();
        cam.orthographic=true;cam.transform.rotation=Quaternion.Euler(0,180,0);
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.90f,.91f,.94f);
        var rt=new RenderTexture(800,544,24);cam.targetTexture=rt;
        var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var report=new StringBuilder("clip,phase,handBelowLeft,handBelowRight,sleeveOnThigh,thighSamples,kneeGapXY,ankleGapXY,leftDepthMM,rightDepthMM,leftGapMM,rightGapMM,leftHandLegGapMM\n");
        var positions=new StringBuilder();var failures=new List<string>();
        var weights=skin.sharedMesh.boneWeights;
        var skinBones=skin.bones;var names=weights.Select(w=>skinBones[w.boneIndex0].name).ToArray();
        var colors=skin.sharedMesh.colors32;
        int[] all=skin.sharedMesh.triangles;
        int[] Faces(Func<int,bool> include){
            var ids=new List<int>();for(int i=0;i<all.Length;i+=3)if(include(all[i])||include(all[i+1])||include(all[i+2]))ids.AddRange(new[]{all[i],all[i+1],all[i+2]});return ids.ToArray();
        }
        var skirt=Faces(i=>colors[i].g>40);
        var sleeve=Faces(i=>names[i].Contains("袖_"));
        bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
        using(var motion=new MotionPlayerV2(model,skin,library,0,0,false)){
            surface.sharedMaterials=skin.sharedMaterials;
            int legs=Array.FindIndex(surface.sharedMaterials,m=>m.name.Replace(" (Instance)","")=="腿");
            int[] legFaces=skin.sharedMesh.GetTriangles(legs);
            foreach(string clip in new[]{"A3","B1","M_00","M_08","B5","M_27","M_28","M_29","M_30","M_31","D2","B2","B3","B4","B6","E2","C1","D1"}){
                motion.SampleForTest(clip,0,FullPet.PoseForClip(clip));
                double time=0;float duration=library.Find(clip).length;
                foreach(float phase in Enumerable.Range(1,24).Select(i=>i/24f)){
                    double stop=duration*phase;
                    while(time<stop){float dt=(float)Math.Min(1d/30,stop-time);time+=dt;motion.Evaluate(time,dt,Vector2.zero);}
                    skin.BakeMesh(mesh);mesh.RecalculateBounds();
                    var raw=mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                    var points=KeqingClothCheck.GarmentVertices(mesh,raw,skin.transform,motion.Rig);
                    MeshCollider Collider(int[] triangles){
                        var obj=new GameObject("Contact surface");var c=obj.AddComponent<MeshCollider>();
                        c.sharedMesh=new Mesh{vertices=points,triangles=triangles};return c;
                    }
                    var hem=Collider(skirt);var silk=Collider(sleeve);
                    var tights=Collider(legFaces);
                    float legGap=1;
                    int[] buried=new int[2];float[] depth=new float[2],gap={1,1};int blocked=0,count=0;
                    bool restsBesideSkirt=clip=="B1"||clip.StartsWith("M_");
                    Vector3[] outward={motion.Rig.RestContactNormal(true),motion.Rig.RestContactNormal(false)};
                    for(int i=0;i<names.Length;i++){
                        string n=names[i];var p=points[i];
                        if(n.Contains("指")||n.EndsWith("手首")){
                            if(n.StartsWith("左")&&tights.Raycast(new Ray(p+Vector3.up*.31f,Vector3.down),out var legHit,.56f))legGap=Mathf.Min(legGap,p.y-legHit.point.y);
                            int side=n.StartsWith("左")?0:1;
                            var normal=restsBesideSkirt?outward[side]:Vector3.up;
                            if(hem.Raycast(new Ray(p+normal*.31f,-normal),out var h,.56f)){
                                float d=Vector3.Dot(p-h.point,normal);gap[side]=Mathf.Min(gap[side],d);
                                if(d<-.001f){buried[side]++;depth[side]=Mathf.Max(depth[side],-d);}
                            }
                        }
                        if(clip!="B5"&&(n=="左足D"||n=="右足D")){
                            var hip=bones[n.Substring(0,1)+"足"].position;var axis=bones[n.Substring(0,1)+"ひざ"].position-hip;
                            float u=Vector3.Dot(p-hip,axis)/axis.sqrMagnitude;
                            if(u<.18f||u>.93f||p.z<(hip+axis*u).z)continue;
                            count++;if(silk.Raycast(new Ray(p+Vector3.forward,Vector3.back),out _,.999f))blocked++;
                        }
                    }
                    if(clip=="B5"){
                        // Test the interior of the posed tights triangles as well
                        // as their corners, along the actual orthographic view.
                        for(int j=0;j<legFaces.Length;j+=3){
                            int v=legFaces[j];string n=names[v];
                            if(n!="左足D"&&n!="右足D")continue;
                            var hip=bones[n.Substring(0,1)+"足"].position;var axis=bones[n.Substring(0,1)+"ひざ"].position-hip;
                            for(int a=0;a<=4;a++)for(int b=0;b<=4-a;b++){
                                var p=points[v]+(points[legFaces[j+1]]-points[v])*(a*.25f)+(points[legFaces[j+2]]-points[v])*(b*.25f);
                                float u=Vector3.Dot(p-hip,axis)/axis.sqrMagnitude;
                                if(u<0||u>1||p.z<(hip+axis*u).z)continue;
                                count++;if(silk.Raycast(new Ray(p+Vector3.forward,Vector3.back),out _,.999f))blocked++;
                            }
                        }
                    }
                    float Gap(string n){return ((Vector2)(bones["左"+n].position-bones["右"+n].position)).magnitude;}
                    float referenceError=0;
                    if(clip=="M_27"){
                        refClip.SampleAnimation(mint,(float)time%refClip.length);
                        foreach(var side in new[]{"左","右"})foreach(var link in new[]{("足","ひざ"),("ひざ","足首")}){
                            var a=side+link.Item1;var b=side+link.Item2;
                            referenceError=Mathf.Max(referenceError,Vector3.Angle(bones[b].position-bones[a].position,refBones[b].position-refBones[a].position));
                        }
                    }
                    bool sitting=FullPet.PoseForClip(clip)==1||clip.StartsWith("M_")&&clip!="M_27";
                    if(!baseline&&((sitting&&(buried[0]+buried[1]>0))||
                       (clip=="B5"&&(blocked!=0||count<100))||
                       (clip=="M_27"&&(legGap<-.001f||legGap>.020f||referenceError>.5f))))
                        failures.Add($"{clip} at {phase:F3}");
                    report.AppendLine($"{clip},{phase:F2},{buried[0]},{buried[1]},{blocked},{count},{Gap("ひざ"):F3},{Gap("足首"):F3},{depth[0]*1000:F1},{depth[1]*1000:F1},{gap[0]*1000:F1},{gap[1]*1000:F1},{legGap*1000:F1}");
                    foreach(var c in new[]{hem,silk,tights}){var shape=c.sharedMesh;Object.DestroyImmediate(c.gameObject);Object.DestroyImmediate(shape);}
                    if(phase!=.5f&&Mathf.Abs(phase-.08f)>.005f)continue;
                    foreach(string n in new[]{"左足","左ひざ","左足首","左つま先","右足","右ひざ","右足首","右つま先","左腕","右腕","左手首","右手首","左中指１","右中指１","左中指３","右中指３","左袖_0_1","左袖_18_1","右袖_0_1","右袖_18_1"})
                        if(bones.TryGetValue(n,out var t))positions.AppendLine($"{clip} {phase:F2} {n} {t.position.ToString("F4")}");
                    var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);
                    skin.enabled=false;
                    void Capture(string suffix,Vector3 center,float size){
                        cam.transform.position=center+Vector3.forward*4;cam.orthographicSize=size;
                        cam.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                        File.WriteAllBytes($"{folder}/{clip}-{phase:F2}{suffix}.png",pixels.EncodeToPNG());
                    }
                    Capture("",bounds.center,Mathf.Max(bounds.extents.y,bounds.extents.x/cam.aspect)*1.07f);
                    var eyes=(bones["左目"].position+bones["右目"].position)*.5f;
                    Capture("-face",eyes-Vector3.up*.022f,.163f);
                    skin.enabled=true;
                }
            }
        }
        File.WriteAllText(folder+"/contacts.csv",report.ToString());File.WriteAllText(folder+"/pose.txt",positions.ToString());
        Physics.queriesHitBackfaces=old;RenderTexture.active=null;
        foreach(var item in new Object[]{display,mesh,cam.gameObject,rt,pixels,model,mint})Object.DestroyImmediate(item);
        if(failures.Count>0)throw new InvalidOperationException("Pose regression: "+string.Join(", ",failures));
    }
}
