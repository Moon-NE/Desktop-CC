using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

// Close the two skin openings under the removable cuffs. The neighbouring
// wrist wraps, glove backs and fingers use their original faces and materials.
internal static class BakeKeqingCuffs
{
    internal static SkinnedMeshRenderer Create(SkinnedMeshRenderer skin,int skinSlot)
    {
        var source=skin.sharedMesh;
        var rest=source.vertices;var originalNormals=source.normals;var originalWeights=source.boneWeights;
        var candidates=source.GetTriangles(skinSlot).Distinct().Where(i=>Mathf.Abs(rest[i].x)>.34f).ToArray();
        var rim=File.ReadLines("Assets/Editor/KeqingCuffSeams.txt").Where(line=>line.Length>0 && line[0]!='#').Select(line=>{
            var xyz=line.Split(' ').Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray();
            var point=new Vector3(xyz[0],xyz[1],xyz[2]);
            int nearest=candidates.OrderBy(i=>(rest[i]-point).sqrMagnitude).First();
            if((rest[nearest]-point).sqrMagnitude>1e-9f)throw new InvalidDataException("Keqing cuff boundary moved.");
            return nearest;
        }).ToArray();
        if(rim.Length!=36)throw new InvalidDataException("Unexpected Keqing wrist openings.");
        var points=new List<Vector3>();var normals=new List<Vector3>();var weights=new List<BoneWeight>();var triangles=new List<int>();
        for(int start=0;start<rim.Length;start+=18)
        {
            int first=points.Count;
            var ids=rim.Skip(start).Take(18).ToArray();
            float side=Mathf.Sign(rest[ids[0]].x);
            var origin=new Vector3(side*.375f,.004f,1.014f);
            var axis=new Vector3(side*.752f,0,-.659f).normalized;
            var up=new Vector3(side*.659f,0,.752f).normalized;
            var polar=ids.Select(i=>{
                var d=rest[i]-origin;float height=Vector3.Dot(d,up);
                return new Vector3(Vector3.Dot(d,axis),Mathf.Atan2(d.y,height),Mathf.Sqrt(d.y*d.y+height*height));
            }).ToArray();
            var centre=polar.Aggregate(Vector3.zero,(sum,p)=>sum+p)/ids.Length;
            foreach(int i in ids){points.Add(rest[i]);normals.Add(originalNormals[i]);weights.Add(originalWeights[i]);}
            void Interior(Vector3 q)
            {
                var outward=up*Mathf.Cos(q.y)+Vector3.up*Mathf.Sin(q.y);
                var p=origin+q.x*axis+q.z*outward;
                weights.Add(BakeKeqingWardrobe.BlendWeights(ids,p,rest,originalWeights));
                points.Add(p);normals.Add(outward);
            }
            foreach(var q in polar)Interior((q+centre)*.5f);
            Interior(centre);
            void Face(int a,int b,int c){
                a+=first;b+=first;c+=first;
                if(Vector3.Dot(Vector3.Cross(points[b]-points[a],points[c]-points[a]),normals[c])<0)(a,b)=(b,a);
                triangles.Add(a);triangles.Add(b);triangles.Add(c);
            }
            for(int i=0;i<18;i++){int j=(i+1)%18;Face(i,j,18+i);Face(j,18+j,18+i);Face(18+i,18+j,36);}
        }
        var mesh=new Mesh{name="KeqingCuffLining"};
        mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetTriangles(triangles,0);
        mesh.uv=Enumerable.Repeat(new Vector2(.8395f,.9718f),points.Count).ToArray();
        mesh.colors32=Enumerable.Repeat(new Color32(0,0,128,128),points.Count).ToArray();
        mesh.bindposes=source.bindposes;mesh.boneWeights=weights.ToArray();mesh.RecalculateBounds();
        return BakeKeqingWardrobe.Attach(skin,mesh,skinSlot,"CuffLining");
    }
}
