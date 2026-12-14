using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static class BakeKeqingFeet
{
    // Sections in the FBX renderer's bind space. The cross section rotates from
    // a horizontal ankle to a vertical toe box. Rear vertices become the sole.
    readonly struct Section
    {
        public readonly float x,y,z,width,depth,drop,arch,asymmetry;
        public Section(float x,float y,float z,float width,float depth,float drop,float arch=0,float asymmetry=0)
        { this.x=x;this.y=y;this.z=z;this.width=width;this.depth=depth;this.drop=drop;this.arch=arch;this.asymmetry=asymmetry; }
    }
    static readonly Section[] sections = {
        new(.0320f,.0020f,.1600f,.0190f,.0275f,.0006f),
        new(.0307f,.0040f,.1320f,.0186f,.0255f,.0010f),
        new(.0310f,.0060f,.1010f,.0210f,.0275f,.0050f),
        new(.0320f,.0060f,.0770f,.0230f,.0320f,.0130f),
        new(.0340f,.0020f,.0520f,.0240f,.0400f,.0260f),
        new(.0345f,-.007f,.0410f,.0235f,.0470f,.0290f),
        new(.0350f,-.016f,.0355f,.0230f,.0470f,.0305f),
        new(.0355f,-.024f,.0335f,.0235f,.0440f,.0290f,.003f),
        new(.0365f,-.037f,.0325f,.0245f,.0390f,.0250f,.008f),
        new(.0380f,-.055f,.0270f,.0280f,.0270f,.0180f,.013f),
        new(.0390f,-.067f,.0230f,.0310f,.0195f,.0180f,.007f),
        new(.0400f,-.080f,.0205f,.0330f,.0140f,.0180f,.003f),
        new(.0410f,-.100f,.0175f,.0315f,.0070f,.0150f,0,.0035f),
        new(.0395f,-.114f,.0150f,.0260f,.0040f,.0120f,0,.0055f),
        new(.0365f,-.122f,.0137f,.0170f,.0010f,.0090f,0,.0040f),
        new(.0330f,-.126f,.0130f,.0080f,.0004f,.0050f,0,.0010f)
    };

    internal static SkinnedMeshRenderer Create(SkinnedMeshRenderer skin,int legSlot)
    {
        var source=skin.sharedMesh;
        var rest=source.vertices;var weights=source.boneWeights;var uv=source.uv;var normals=source.normals;
        var leg=source.GetTriangles(legSlot);
        var anchors=leg.Distinct().Where(i=>rest[i].z<.27f).ToArray();
        var points=new List<Vector3>();var tex=new List<Vector2>();var fitted=new List<BoneWeight>();
        var tris=new List<int>();var seamNormals=new Dictionary<int,Vector3>();
        BoneWeight SampleWeights(Vector3 p) => BakeKeqingWardrobe.BlendWeights(
            anchors.Where(v=>rest[v].x*p.x>0).OrderBy(v=>(rest[v]-p).sqrMagnitude).Take(4),p,rest,weights);
        int Vertex(Vector3 p,Vector2 coord,BoneWeight weight)
        {int idx=points.Count;points.Add(p);tex.Add(coord);fitted.Add(weight);return idx;}

        foreach(int side in new[]{-1,1})
        {
            var edges=new List<(int a,int b)>();
            bool Rim(int i)=>rest[i].x*side>0 && rest[i].z>.25f && rest[i].z<.26f;
            for(int i=0;i<leg.Length;i+=3)
                for(int j=0;j<3;j++){
                    int a=leg[i+j],b=leg[i+(j+1)%3],outside=leg[i+(j+2)%3];
                    if(Rim(a)&&Rim(b)&&rest[outside].z>.26f)edges.Add((a,b));
                }
            if(edges.Count!=11)throw new InvalidOperationException($"Keqing stocking seam has {edges.Count} edges.");
            var strips=new Dictionary<int,int[]>();
            var lowerAnkle=new Dictionary<int,int>();
            int[] Strip(int anchor)
            {
                if(strips.TryGetValue(anchor,out var strip))return strip;
                strip=new int[sections.Length+1];strips.Add(anchor,strip);
                Vector3 rim=rest[anchor];
                strip[0]=Vertex(rim,uv[anchor],weights[anchor]);seamNormals[strip[0]]=normals[anchor];
                float angle=Mathf.Atan2((rim.y-.0018f)/.0322f,(rim.x-side*.0387f)/.0266f);
                float lateral=Mathf.Cos(angle),back=Mathf.Sin(angle);
                float atlasCentre=uv[anchor].x<.5f ? .137f : .867f;
                for(int j=0;j<sections.Length;j++)
                {
                    var s=sections[j];
                    float medial=Mathf.Clamp01(-side*lateral);
                    var p=new Vector3(side*s.x+s.width*lateral,s.y+s.depth*back+s.asymmetry*side*lateral,
                        s.z-s.drop*back+s.arch*medial*Mathf.Clamp01(back+.35f));
                    // Keep the printed shin to the ankle, then unwrap the foot onto the opaque
                    // foot swatch. A UV seam keeps the calf motif from stretching over the toes.
                    float around=Mathf.Clamp01(.5f+(uv[anchor].x-atlasCentre)/.151f);
                    var fabric=new Vector2(Mathf.Lerp(.692f,.733f,around),Mathf.Lerp(.657f,.635f,(float)j/(sections.Length-1)));
                    var weight=SampleWeights(p);
                    if(j==0){
                        var shin=new Vector2(atlasCentre+(around-.5f)*.114f,.4185f+(uv[anchor].y-.469f)*.42f);
                        strip[j+1]=Vertex(p,shin,weight);
                        lowerAnkle[anchor]=Vertex(p,fabric,weight);
                    }else strip[j+1]=Vertex(p,fabric,weight);
                }
                return strip;
            }
            var end=new Vector3(side*.0315f,-.129f,.013f);
            int tip=Vertex(end,new Vector2(.712f,.634f),SampleWeights(end));
            foreach(var (a,b) in edges)
            {
                var l=Strip(a);var r=Strip(b);
                for(int j=1;j<l.Length;j++){
                    int prevL=j==2?lowerAnkle[a]:l[j-1],prevR=j==2?lowerAnkle[b]:r[j-1];
                    tris.AddRange(new[]{prevR,prevL,l[j],prevR,l[j],r[j]});
                }
                tris.AddRange(new[]{r[r.Length-1],l[l.Length-1],tip});
            }
        }
        var mesh=new Mesh{name="KeqingStockingFeet"};
        mesh.SetVertices(points);mesh.SetUVs(0,tex);mesh.SetTriangles(tris,0);
        mesh.bindposes=source.bindposes;mesh.boneWeights=fitted.ToArray();
        mesh.colors32=Enumerable.Repeat(new Color32(0,0,128,128),points.Count).ToArray();
        mesh.RecalculateNormals();var n=mesh.normals;
        foreach(var group in Enumerable.Range(0,points.Count).GroupBy(i=>Vector3Int.RoundToInt(points[i]*100000f))){
            var normal=group.Aggregate(Vector3.zero,(sum,i)=>sum+n[i]).normalized;
            foreach(int i in group)n[i]=seamNormals.TryGetValue(i,out var original)?original:normal;
        }
        mesh.normals=n;mesh.RecalculateBounds();
        return BakeKeqingWardrobe.Attach(skin,mesh,legSlot,"StockingFeet");
    }
}
