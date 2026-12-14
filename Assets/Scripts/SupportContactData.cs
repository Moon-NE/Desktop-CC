using UnityEngine;
namespace MintUnityFull {
 public sealed class SupportContactData:ScriptableObject {
  public Vector3[] points;public Vector4[] weights;public int[] boneIndices,groups,vertexIndices;
  public Matrix4x4[] bindposes;public string[] boneNames;
 }
}
