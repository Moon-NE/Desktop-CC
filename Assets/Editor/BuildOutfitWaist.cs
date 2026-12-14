using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MintUnityFull;
using UnityEngine;

internal sealed partial class BuildOutfit
{
    // The belt covers two open mesh borders. Copy each border's exact vertices
    // and original weights so the extension follows the adjoining animated mesh.
    struct RimVertex
    {
        public Vector3 point;
        public BoneWeight weight;
        public float angle;
    }

    void BuildWaistInserts(LacrimosaOutfit outfit)
    {
        var waist=OriginalBorder(31,.93f,1f);
        var shirt=OriginalBorder(21,1.015f,1.041f);
        AddWaist(waist,shirt);
        outfit.shirtWaist=Finish("ShirtWaist",new Color32(209,204,209,255));

        var bodice=outfit.innerTop.sharedMesh;
        var v=bodice.vertices;var w=bodice.boneWeights;
        var hem=Enumerable.Range(0,Sides).Select(i=>Rim(v[i],w[i])).OrderBy(p=>p.angle).ToArray();
        AddWaist(waist,hem);
        outfit.innerWaist=Finish("BaseTopWaist",new Color32(49,45,53,255));
    }

    RimVertex Rim(Vector3 point,BoneWeight weight)
    {
        var p=toSource.MultiplyPoint3x4(point);
        return new RimVertex{point=point,weight=weight,angle=Mathf.Repeat(Mathf.Atan2(p.y+.025f,p.x),2*Mathf.PI)};
    }

    RimVertex[] OriginalBorder(int materialId,float minZ,float maxZ)
    {
        var corners=new Dictionary<Vector3Int,int>();
        var uses=new Dictionary<(int,int),int>();
        int Weld(int i){
            var p=toSource.MultiplyPoint3x4(positions[i]);
            var key=Vector3Int.RoundToInt(p*100000f);
            if(corners.TryGetValue(key,out var id))return id;
            corners.Add(key,i);return i;
        }
        var tris=source.GetTriangles(slot[materialId]);
        for(int t=0;t<tris.Length;t+=3){
            for(int j=0;j<3;j++){
                int a=Weld(tris[t+j]),b=Weld(tris[t+(j+1)%3]);
                if(a==b)continue;
                var edge=a<b?(a,b):(b,a);
                uses.TryGetValue(edge,out int n);uses[edge]=n+1;
            }
        }
        bool InBand(int i){
            float z=toSource.MultiplyPoint3x4(positions[i]).z;
            return z>minZ&&z<maxZ;
        }
        var border=uses.Where(e=>e.Value==1&&InBand(e.Key.Item1)&&InBand(e.Key.Item2)).Select(e=>e.Key).ToHashSet();
        var loop=border.SelectMany(e=>new[]{e.Item1,e.Item2}).Distinct()
            .OrderBy(i=>Rim(positions[i],weights[i]).angle).ToArray();
        if(loop.Length<16||loop.Length!=border.Count)throw new InvalidDataException("Open or missing waist rim on material "+materialId);
        for(int i=0;i<loop.Length;i++){
            int a=loop[i],b=loop[(i+1)%loop.Length];
            if(!border.Contains(a<b?(a,b):(b,a)))throw new InvalidDataException("Disconnected waist rim on material "+materialId);
        }
        return loop.Select(i=>Rim(positions[i],weights[i])).ToArray();
    }

    void AddWaist(RimVertex[] lower,RimVertex[] upper)
    {
        int split=lower.Length;
        foreach(var v in lower.Concat(upper)){points.Add(v.point);skinning.Add(v.weight);}
        void Triangle(int a,int b,int c){
            var center=toSource.MultiplyPoint3x4((points[a]+points[b]+points[c])/3f);
            var radial=toMesh.MultiplyVector(new Vector3(center.x,center.y+.025f,0));
            bool outward=Vector3.Dot(Vector3.Cross(points[b]-points[a],points[c]-points[a]),radial)>=0;
            triangles.Add(a);triangles.Add(outward?b:c);triangles.Add(outward?c:b);
        }
        int i=0,j=0;
        while(i<lower.Length||j<upper.Length){
            float nextLower=i+1<lower.Length?lower[i+1].angle:lower[0].angle+2*Mathf.PI;
            float nextUpper=j+1<upper.Length?upper[j+1].angle:upper[0].angle+2*Mathf.PI;
            int bottom=i%lower.Length,top=split+j%upper.Length;
            if(j==upper.Length||(i<lower.Length&&nextLower<=nextUpper)){
                Triangle(bottom,(i+1)%lower.Length,top);i++;
            }else{
                Triangle(bottom,split+(j+1)%upper.Length,top);j++;
            }
        }
    }
}
