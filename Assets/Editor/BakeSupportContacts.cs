using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using MintUnityFull;
public static class BakeSupportContacts {
 public static void Run(){
  var skin=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V2/MintModel.prefab").GetComponentInChildren<SkinnedMeshRenderer>();
  Bake(skin,new[]{7},"Assets/Resources/MintSupportContact.asset");
 }
 internal static SupportContactData Bake(SkinnedMeshRenderer skin,int[] submeshes,string path){
  var mesh=skin.sharedMesh;
  var bones=skin.bones;var points=mesh.vertices;var weights=mesh.boneWeights;var vertices=new List<int>();var groups=new List<int>();
  foreach(int index in new HashSet<int>(submeshes.SelectMany(i=>mesh.GetTriangles(i)))){string name=bones[weights[index].boneIndex0].name;int mask=name=="下半身"?7:name=="上半身"||name=="左ひじ"||name=="右ひじ"?2:name=="左足"||name=="右足"||name=="左足D"||name=="右足D"?4:0;if(mask==0)continue;vertices.Add(index);groups.Add(mask);}
  if(vertices.Count<100||vertices.Count>5000)throw new Exception("Unexpected support mesh probe count: "+vertices.Count);
  var data=ScriptableObject.CreateInstance<SupportContactData>();data.points=vertices.Select(i=>points[i]).ToArray();data.weights=vertices.Select(i=>new Vector4(weights[i].weight0,weights[i].weight1,weights[i].weight2,weights[i].weight3)).ToArray();data.boneIndices=vertices.SelectMany(i=>new[]{weights[i].boneIndex0,weights[i].boneIndex1,weights[i].boneIndex2,weights[i].boneIndex3}).ToArray();data.groups=groups.ToArray();data.vertexIndices=vertices.ToArray();data.bindposes=mesh.bindposes;data.boneNames=bones.Select(t=>t.name).ToArray();
  var existing=AssetDatabase.LoadAssetAtPath<SupportContactData>(path);if(existing){EditorUtility.CopySerialized(data,existing);UnityEngine.Object.DestroyImmediate(data);EditorUtility.SetDirty(existing);data=existing;}else AssetDatabase.CreateAsset(data,path);AssetDatabase.SaveAssets();Debug.Log("SUPPORT_CONTACTS_BAKED "+path+" "+vertices.Count);
  return data;
 }
}
