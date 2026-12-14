using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MintUnityFull;
using UnityEngine;
using UnityEditor;
using Layer = MintUnityFull.LacrimosaOutfit.Layer;

// Author the missing covered surfaces in the FBX's rest space and transfer the
// original clothing/limb weights. The generated meshes follow the same skeleton.
internal sealed partial class BuildOutfit
{
    const string Folder = "Assets/V2/Lacrimosa/Outfit";
    readonly SkinnedMeshRenderer skin;
    readonly Mesh source;
    readonly Material[] materials;
    readonly Matrix4x4 toMesh, toSource;
    readonly Vector3[] positions;
    readonly BoneWeight[] weights;
    readonly Dictionary<int,int> slot = new();
    readonly List<Vector3> points = new();
    readonly List<BoneWeight> skinning = new();
    readonly List<int> triangles = new();
    int[] candidates;

    BuildOutfit(GameObject model, SkinnedMeshRenderer renderer, Material[] surfaces)
    {
        skin=renderer; source=skin.sharedMesh; materials=surfaces;
        positions=source.vertices; weights=source.boneWeights;
        for (int i=0;i<surfaces.Length;i++)
            slot[int.Parse(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(surfaces[i])).Substring("LacrimosaMat".Length))]=i;
        var bones=model.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t.name);
        Vector3 Local(string name) => skin.transform.InverseTransformPoint(bones[name].position);
        var authored=Frame(new Vector3(.08855756f,.01731761f,1.16376567f),
            new Vector3(-.08855756f,.01731761f,1.16376567f),new Vector3(0,-.03102504f,.98220718f),
            new Vector3(.05366336f,-.10622751f,.00380066f));
        toMesh=Frame(Local("左腕"),Local("右腕"),Local("下半身"),Local("左つま先"))*authored.inverse;
        toSource=toMesh.inverse;
    }
    static Matrix4x4 Frame(Vector3 origin, Vector3 a, Vector3 b, Vector3 c)
    {
        var matrix=Matrix4x4.identity;
        matrix.SetColumn(0,a-origin);matrix.SetColumn(1,b-origin);matrix.SetColumn(2,c-origin);
        matrix.SetColumn(3,new Vector4(origin.x,origin.y,origin.z,1));return matrix;
    }
    public static void Attach(GameObject model, SkinnedMeshRenderer skin, Material[] materials)
    {
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/V2/Lacrimosa","Outfit");
        var bake=new BuildOutfit(model,skin,materials);
        var outfit=model.AddComponent<LacrimosaOutfit>();outfit.original=skin;
        bake.AssignLayers(outfit);
        foreach(int side in new[]{-1,1})bake.Sleeve(side,true);
        outfit.cuffs=bake.Finish("ShirtCuffs",new Color32(216,214,218,255));
        bake.Bodice();
        foreach(int side in new[]{-1,1})bake.Sleeve(side,false);
        outfit.innerTop=bake.Finish("BaseTop",new Color32(49,45,53,255));
        bake.BuildWaistInserts(outfit);
        foreach(int side in new[]{-1,1})bake.Foot(side);
        outfit.stockingFeet=bake.Finish("StockingFeet",new Color32(35,29,31,255));
    }
    void AssignLayers(LacrimosaOutfit outfit)
    {
        var layers=new Layer[source.subMeshCount];
        void Group(Layer layer,params int[] ids){foreach(int id in ids)layers[slot[id]]=layer;}
        Group(Layer.Coat,38,48,49,50,51,52,53,54);
        Group(Layer.Shirt,21,22,23,24,25,26,27);
        Group(Layer.Skirt1,33,46);Group(Layer.Skirt2,34);
        Group(Layer.Skirt3,28,29,30,35,36,37,47);Group(Layer.Boots,39);
        // Slot 38 shares the three shirt buttons with badges on the jacket.
        var indices=source.GetTriangles(slot[38]);
        var buttonIndices=new List<int>();
        for(int i=0;i<indices.Length;i+=3){
            var p=toSource.MultiplyPoint3x4(positions[indices[i]]);
            if(Mathf.Abs(p.x)<.02f && p.z>1f)
                buttonIndices.AddRange(new[]{indices[i],indices[i+1],indices[i+2]});
        }
        if(buttonIndices.Count==0||buttonIndices.Count==indices.Length)
            throw new InvalidDataException("Mixed outfit accessory slot did not split.");
        var used=buttonIndices.Distinct().ToArray();
        var remap=used.Select((vertex,index)=>(vertex,index)).ToDictionary(k=>k.vertex,k=>k.index);
        var uv=source.uv;var normals=source.normals;
        var mesh=new Mesh{name="ShirtButtons",vertices=used.Select(i=>positions[i]).ToArray(),
            normals=used.Select(i=>normals[i]).ToArray(),uv=used.Select(i=>uv[i]).ToArray(),
            bindposes=source.bindposes,boneWeights=used.Select(i=>weights[i]).ToArray(),
            triangles=buttonIndices.Select(i=>remap[i]).ToArray()};
        outfit.shirtButtons=RendererFor(mesh,materials[slot[38]]);
        outfit.slots=layers;
    }
    void UseWeights(params int[] ids)
    {
        candidates=ids.SelectMany(id=>source.GetTriangles(slot[id])).Distinct().ToArray();
    }
    void Vertex(Vector3 sourcePoint)
    {
        var p=toMesh.MultiplyPoint3x4(sourcePoint);points.Add(p);
        float best=float.PositiveInfinity;int nearest=0;
        foreach(int v in candidates){float d=(positions[v]-p).sqrMagnitude;if(d<best){nearest=v;best=d;}}
        skinning.Add(weights[nearest]);
    }
    const int Sides=32;
    void Ring(Vector3 center,Vector3 a,Vector3 b,bool first)
    {
        int start=points.Count;
        for(int j=0;j<Sides;j++){
            float t=2f*Mathf.PI*j/Sides;
            Vertex(center+a*Mathf.Cos(t)+b*Mathf.Sin(t));
        }
        if(first)return;
        var middle=toMesh.MultiplyPoint3x4(center);
        for(int j=0;j<Sides;j++){
            int v=start+j,next=start+(j+1)%Sides;
            bool flip=Vector3.Dot(Vector3.Cross(points[next]-points[v],points[v-Sides]-points[v]),points[v]-middle)<0;
            if(flip){triangles.AddRange(new[]{v,v-Sides,next,next,v-Sides,next-Sides});}
            else{triangles.AddRange(new[]{v,next,v-Sides,next,next-Sides,v-Sides});}
        }
    }
    void Bodice()
    {
        // The dark fitted top overlaps the existing waist band and neck.
        UseWeights(21,28);
        void At(float z,float y,float width,float depth,bool first=false) =>
            Ring(new Vector3(0,y,z),Vector3.right*width,Vector3.up*depth,first);
        At(.989f,-.029f,.072f,.052f,true);At(1.025f,-.029f,.084f,.062f);
        At(1.052f,-.024f,.089f,.066f);At(1.088f,-.020f,.095f,.073f);
        At(1.12f,-.012f,.101f,.073f);At(1.15f,-.002f,.104f,.061f);
        UseWeights(21,41);
        At(1.173f,.002f,.112f,.052f);At(1.185f,.004f,.091f,.050f);
        At(1.196f,.009f,.055f,.044f);At(1.211f,.01f,.039f,.036f);
        At(1.219f,.011f,.034f,.032f);
    }
    void Sleeve(int side,bool cuff)
    {
        var shoulder=new Vector3(side*.089f,.0173f,1.164f);
        var elbow=new Vector3(side*.241f,.029f,1.047f);
        var wrist=new Vector3(side*.383f,.0173f,.9602f);
        var normal=Vector3.Cross((elbow-shoulder).normalized,Vector3.up).normalized;
        void At(float t,float radius,float depth,bool first=false){
            var center=t<=1?Vector3.LerpUnclamped(shoulder,elbow,t):Vector3.LerpUnclamped(elbow,wrist,t-1);
            Ring(center,normal*radius,Vector3.up*depth,first);
        }
        UseWeights(22);
        if(!cuff){At(-.16f,.039f,.041f,true);At(.03f,.044f,.044f);At(.29f,.043f,.043f);}
        At(.52f,.040f,.039f,cuff);At(.72f,.036f,.036f);
        UseWeights(22,42);
        At(.92f,.032f,.033f);At(1.07f,.031f,.031f);
        UseWeights(42);At(1.18f,.030f,.029f);At(1.22f,.027f,.026f);
    }
    void Foot(int side)
    {
        void At(float z,float y,float rx,float ry,float x=.064f,bool first=false) =>
            Ring(new Vector3(side*x,y,z),Vector3.right*rx,Vector3.up*ry,first);
        // Use the original boot/ankle deformation, with a sole at the same support height.
        UseWeights(39);
        At(.0005f,-.016f,.0004f,.0004f,.059f,true);
        At(.002f,-.013f,.026f,.065f,.06f);At(.007f,-.012f,.035f,.082f,.060f);
        At(.019f,-.012f,.039f,.085f,.060f);At(.032f,-.010f,.037f,.080f,.061f);
        At(.046f,-.001f,.033f,.070f,.062f);At(.060f,.009f,.030f,.057f);
        At(.079f,.020f,.026f,.044f);At(.099f,.030f,.023f,.033f);
        UseWeights(31,39);At(.115f,.033f,.024f,.031f);
        UseWeights(31);At(.132f,.033f,.025f,.027f);At(.144f,.033f,.019f,.022f);
    }
    SkinnedMeshRenderer Finish(string name,Color32 color)
    {
        var mesh=new Mesh{name=name};
        mesh.SetVertices(points);mesh.SetTriangles(triangles,0);
        mesh.bindposes=source.bindposes;mesh.boneWeights=skinning.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
        var mat=new Material(materials[slot[21]].shader){name=name};
        mat.SetColor("_FabricTint",color);mat.SetFloat("_Shade",.15f);
        var r=RendererFor(mesh,BuildKeqing.Save(mat,Folder+"/"+name+".mat"));
        points.Clear();skinning.Clear();triangles.Clear();return r;
    }
    SkinnedMeshRenderer RendererFor(Mesh mesh,Material material)
    {
        string name=mesh.name;
        var child=new GameObject(name);child.layer=skin.gameObject.layer;child.transform.SetParent(skin.transform,false);
        var r=child.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh=BuildKeqing.Save(mesh,Folder+"/"+name+".asset");r.sharedMaterial=material;
        r.bones=skin.bones;r.rootBone=skin.rootBone;r.localBounds=skin.localBounds;
        r.updateWhenOffscreen=true;r.shadowCastingMode=skin.shadowCastingMode;r.receiveShadows=false;r.enabled=false;return r;
    }
}
