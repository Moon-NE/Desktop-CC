using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.SceneManagement;
using MintUnityFull;
public static class FullAssetValidation {
 [Serializable] class Sample {public int asset;public float frame;public Vector3[] points;public Vector3 camera;}
 [Serializable] class Reference {public Sample[] samples;}
 [Serializable] class Result {public int asset;public float frame,maxVertexError,cameraError;}
 [Serializable] class Report {public int samples,vertices;public float maxVertexError,maxCameraError;public List<Result> results=new List<Result>();}
 public static void Run(){
  EditorSceneManager.OpenScene("Assets/Generated/MintFull.unity");
  var pet=UnityEngine.Object.FindFirstObjectByType<FullPet>();
  var reference=JsonUtility.FromJson<Reference>(File.ReadAllText("Evidence/full-reference.json"));
  var report=new Report();var mesh=new Mesh();
  foreach(var sample in reference.samples){
   for(int i=0;i<pet.skin.sharedMesh.blendShapeCount;i++)pet.skin.SetBlendShapeWeight(i,0);
   pet.modelCamera.transform.localPosition=pet.cameraPositions[sample.asset];pet.modelCamera.transform.localRotation=pet.cameraRotations[sample.asset];
   pet.clips[sample.asset].SampleAnimation(pet.model,sample.frame/30f);
   pet.skin.BakeMesh(mesh);var vertices=mesh.vertices;
   for(int i=0;i<vertices.Length;i++)vertices[i]=pet.skin.transform.TransformPoint(vertices[i]);
   float maximum=0;
   foreach(var point in sample.points){float nearest=float.PositiveInfinity;foreach(var vertex in vertices)nearest=Mathf.Min(nearest,(point-vertex).sqrMagnitude);maximum=Mathf.Max(maximum,Mathf.Sqrt(nearest));}
   float cameraError=Vector3.Distance(sample.camera,pet.modelCamera.transform.position);
   report.results.Add(new Result{asset=sample.asset,frame=sample.frame,maxVertexError=maximum,cameraError=cameraError});
   report.samples++;report.vertices+=sample.points.Length;report.maxVertexError=Mathf.Max(report.maxVertexError,maximum);report.maxCameraError=Mathf.Max(report.maxCameraError,cameraError);
  }
  UnityEngine.Object.DestroyImmediate(mesh);
  File.WriteAllText("Evidence/geometry-validation.json",JsonUtility.ToJson(report,true));
  if(report.samples!=111||report.maxVertexError>.002f||report.maxCameraError>.001f)throw new Exception("Blender/Unity deformation mismatch: vertex="+report.maxVertexError+" camera="+report.maxCameraError);
  Debug.Log("FULL_GEOMETRY_PASS samples="+report.samples+" points="+report.vertices+" vertex="+report.maxVertexError+" camera="+report.maxCameraError);
 }
}
