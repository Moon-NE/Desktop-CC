using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull {
    internal static class DafeiyuFitVerification {
        internal static IEnumerator Run(FullPet pet,string folder,Action<bool,string> check){
            pet.VerificationOwnsMotion=true;
            pet.SelectCharacter("dafeiyu");
            pet.CycleOutfit(OutfitPart.Skirt);
            pet.CycleOutfit(OutfitPart.Skirt);
            var outfit=pet.FishOutfit;
            var skin=pet.skin;
            var mesh=skin.sharedMesh;
            string output=Path.Combine(folder,"WhaleFit");
            Directory.CreateDirectory(output);
            string[] surfaces={"DS_M_Upper","DS_M_Skirt","DS_M_Apron","DS_M_Accssory","DS_M_Pantyhose","DS_M_Stocking","DS_M_Body","DS_M_StockingBody","WaistFill"};
            void Vertices(BinaryWriter file,Vector3[] vertices){
                file.Write(vertices.Length);
                foreach(var p in vertices){file.Write(p.x);file.Write(p.y);file.Write(p.z);}
            }
            using(var file=new BinaryWriter(File.Create(Path.Combine(output,"topology.bin")))){
                Vertices(file,mesh.vertices);
                foreach(var slot in surfaces){
                    var faces=mesh.GetTriangles(outfit.IndexOf(slot));
                    file.Write(faces.Length);
                    foreach(int v in faces)file.Write(v);
                }
                var bones=skin.bones;
                // Level zero is the tail attachment. Later links and the flukes need independent clearance.
                int Level(int i){
                    string name=bones[i].name;
                    if(name.StartsWith("tail_a."))return 7;
                    if(name.StartsWith("tail.")&&int.TryParse(name.Substring(5),out int n))return n;
                    return -1;
                }
                foreach(var w in mesh.boneWeights){
                    int lv=-1;
                    void Include(int i,float weight){if(weight>.10f)lv=Math.Max(lv,Level(i));}
                    Include(w.boneIndex0,w.weight0);Include(w.boneIndex1,w.weight1);
                    Include(w.boneIndex2,w.weight2);Include(w.boneIndex3,w.weight3);
                    file.Write((sbyte)lv);
                }
            }
            var baked=new Mesh();
            var snapshot=new GameObject("Posed wardrobe inspection");
            snapshot.layer=skin.gameObject.layer;
            snapshot.transform.SetParent(skin.transform,false);
            snapshot.AddComponent<MeshFilter>().sharedMesh=baked;
            var frozen=snapshot.AddComponent<MeshRenderer>();
            frozen.sharedMaterials=skin.sharedMaterials;
            frozen.enabled=false;
            var block=new MaterialPropertyBlock();
            var camera=pet.modelCamera;
            var buffer=RenderTexture.GetTemporary(680,680,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(680,680,TextureFormat.RGBA32,false);
            var oldTarget=camera.targetTexture;
            var oldActive=RenderTexture.active;
            try{
                foreach(bool stockings in new[]{false,true}){
                    if(stockings)pet.CycleOutfit(OutfitPart.Hosiery);
                    string style=stockings?"garters":"tights";
                    foreach(string pose in new[]{"A3","LeanIn","B1","M_00","CrossSeatFront","CrossSeatSide","WSeat","HeelSit","HandsTogether","LegUp"}){
                        float duration=MotionLibraryV2.IsCrossSeat(pose)?4:pose=="WSeat"?3:pet.motionLibrary.Find(pose).length;
                        int posture=FullPet.PoseForClip(pose);
                        pet.Motion2.SampleForTest(pose,0,posture);
                        int count=Math.Max(1,Mathf.CeilToInt(duration*30f));
                        int next=0;
                        for(int frame=0;frame<=count;frame++){
                            float t=duration*frame/count;
                            pet.Motion2.Evaluate(t,1f/30f,Vector2.zero);
                            if(frame!=Mathf.RoundToInt(count*next/8f))continue;
                            skin.BakeMesh(baked);
                            var verts=baked.vertices;
                            if(!stockings){
                                using(var file=new BinaryWriter(File.Create(Path.Combine(output,pose+"-"+next+".bin"))))
                                    Vertices(file,verts);
                            }
                            if(next==4){
                                pet.UpdateCamera();
                                var original=camera.transform.rotation;
                                // The GPU palette updates at frame boundaries. Render this exact sampled frame.
                                for(int i=0;i<mesh.subMeshCount;i++){
                                    skin.GetPropertyBlock(block,i);
                                    frozen.SetPropertyBlock(block,i);
                                }
                                skin.enabled=false;frozen.enabled=true;
                                // Frame the whole posed actor, including the tail, from three directions.
                                var bounds=new Bounds(skin.transform.TransformPoint(verts[0]),Vector3.zero);
                                foreach(var v in verts)bounds.Encapsulate(skin.transform.TransformPoint(v));
                                foreach(int angle in new[]{0,85,150}){
                                    var rot=Quaternion.AngleAxis(angle,Vector3.up)*original;
                                    camera.transform.SetPositionAndRotation(bounds.center-rot*Vector3.forward*4,rot);
                                    camera.orthographicSize=Mathf.Max(bounds.extents.y,Mathf.Max(bounds.extents.x,bounds.extents.z))*1.19f;
                                    camera.aspect=1;camera.targetTexture=buffer;camera.Render();
                                    RenderTexture.active=buffer;image.ReadPixels(new Rect(0,0,680,680),0,0);image.Apply();
                                    File.WriteAllBytes(Path.Combine(output,style+"-"+pose+"-"+angle+".png"),image.EncodeToPNG());
                                }
                                frozen.enabled=false;skin.enabled=true;
                                camera.targetTexture=oldTarget;RenderTexture.active=oldActive;pet.UpdateCamera();
                            }
                            next++;
                        }
                        check(next==9 && !outfit.MainSkirtVisible,style+" sampled nine posed meshes with shirt on and skirt off: "+pose);
                        yield return null;
                    }
                }
            }finally{
                camera.targetTexture=oldTarget;RenderTexture.active=oldActive;pet.UpdateCamera();
                skin.enabled=true;frozen.enabled=false;UnityEngine.Object.Destroy(snapshot);
                RenderTexture.ReleaseTemporary(buffer);UnityEngine.Object.Destroy(image);UnityEngine.Object.Destroy(baked);
            }
        }
    }
}

