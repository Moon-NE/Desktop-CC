using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    internal static class OriginalMintVerification
    {
        internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(1);
            pet.VerificationOwnsMotion=true;
            pet.manualMotion="A3";
            pet.manualFrame=60;
            desktop.OpenMenu();
            yield return OutfitVerification.Click(desktop,177,26);
            check(pet.OriginalVisible && pet.skin.forceRenderingOff && !pet.settings.LockPosition,"Header switches pajamas to original without pinning");
            yield return OutfitVerification.Click(desktop,215,26);
            check(pet.OriginalVisible && pet.settings.LockPosition,"Pin is still at its original position");
            yield return OutfitVerification.Click(desktop,215,26);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"mint-look-header.png"));
            var skin=pet.OriginalLook.Renderer;
            check(skin.sharedMesh.subMeshCount==20 && skin.sharedMesh.triangles.Length==68880*3 && skin.sharedMesh.blendShapeCount==53,"All source triangles, expressions and garment fit shapes are retained");
            void State(bool cape,int skirt,bool boots){
                var s=pet.settings;
                check(s.MintCapeOff==cape && s.MintSkirtStage==skirt && s.MintBootTrimOff==boots,"Original outfit state "+cape+"/"+skirt+"/"+boots);
                var block=new MaterialPropertyBlock();
                for(int i=16;i<20;i++){
                    skin.GetPropertyBlock(block,i);
                    bool expected=i==16?cape:i==17?skirt>0:i==19&&boots;
                    check((block.GetFloat("_Cutoff")>1)==expected,"Visibility of original slot "+i);
                    if(i==18)check((block.GetFloat("_HemCutHeight")>.9f)==(skirt==2),"Outer skirt keeps its waist panels");
                }
            }
            IEnumerator Capture(string file){
                for(int n=0;n<5;n++)yield return new WaitForEndOfFrame();
                OutfitVerification.Capture(pet.Picture,Path.Combine(folder,"change-"+file+".png"));
            }
            State(false,0,false);
            yield return Capture("full");
            yield return OutfitVerification.Click(desktop,50,65);State(true,0,false);yield return Capture("cape-off");
            yield return OutfitVerification.Click(desktop,135,65);State(true,1,false);yield return Capture("bag-off");
            yield return OutfitVerification.Click(desktop,135,65);State(true,2,false);yield return Capture("skirt-off");
            yield return OutfitVerification.Click(desktop,218,65);State(true,2,true);yield return Capture("trim-off");
            pet.manualMotion="M_00";yield return Capture("seated");
            pet.manualMotion="M_27";yield return Capture("reclining");
            pet.manualMotion="A3";
            string wardrobeFile=Path.Combine(folder,"original-clothes.xml");
            pet.settings.Save(wardrobeFile);
            var saved=Settings.Load(wardrobeFile);
            check(saved.MintOriginalLook && saved.MintCapeOff && saved.MintSkirtStage==2 && saved.MintBootTrimOff,"Original clothing choices persist");
            yield return OutfitVerification.Click(desktop,177,26);
            check(!pet.OriginalVisible && !pet.skin.forceRenderingOff && !pet.settings.MintCoatOff && !pet.settings.MintShoesOff,"Header restores pajamas and its independent clothing settings");
            yield return OutfitVerification.Click(desktop,177,26);State(true,2,true);
            yield return OutfitVerification.Click(desktop,50,65);
            yield return OutfitVerification.Click(desktop,135,65);
            yield return OutfitVerification.Click(desktop,218,65);State(false,0,false);yield return Capture("restored");
            desktop.CloseMenu();
            foreach (bool original in new[]{false,true})
            {
                pet.SetMintLook(original);
                foreach(string motion in new[]{"A3","M_00","M_27"})
                {
                    pet.manualMotion=motion;
                    foreach(int frame in new[]{12,42,78,126,166})
                    {
                        pet.manualFrame=frame;
                        // A skinned draw may still contain the preceding pose on
                        // the first frame after changing both clip and camera.
                        for(int settle=0;settle<5;settle++)yield return new WaitForEndOfFrame();
                        check(pet.Motion2.ClipName==motion && pet.OriginalVisible==original,"Captured "+motion+" "+frame+" original="+original);
                        string file=(original?"original":"classic")+"-"+motion+"-"+frame+".png";
                        OutfitVerification.Capture(pet.Picture,Path.Combine(folder,file));
                        if(original) SaveGeometry(pet.OriginalLook.Renderer,folder,motion+"-"+frame);
                    }
                }
            }
            var settingsPath=Path.Combine(folder,"look-settings.xml");
            pet.settings.Save(settingsPath);
            check(Settings.Load(settingsPath).MintOriginalLook,"Original look persists in saved settings");
            pet.SelectCharacter("keqing");
            check(!pet.OriginalVisible,"Original Mint hidden when another character is selected");
            pet.SelectCharacter("mint");
            check(pet.OriginalVisible,"Returning to Mint restores her wardrobe selection");
        }

        static void SaveGeometry(SkinnedMeshRenderer skin,string folder,string sample)
        {
            var mesh=new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                using(var writer=new BinaryWriter(File.Create(Path.Combine(folder,sample+".xyz"))))
                    foreach(var vertex in mesh.vertices)
                    {
                        var p=skin.transform.TransformPoint(vertex);
                        writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);
                    }
                using(var writer=new BinaryWriter(File.Create(Path.Combine(folder,sample+".norm"))))
                    foreach(var normal in mesh.normals)
                    {
                        var n=skin.transform.TransformDirection(normal).normalized;
                        writer.Write(n.x);writer.Write(n.y);writer.Write(n.z);
                    }
                var weights=skin.sharedMesh.boneWeights;
                var bones=skin.bones;
                var bind=skin.sharedMesh.bindposes;
                using(var writer=new BinaryWriter(File.Create(Path.Combine(folder,sample+".bones"))))
                    for(int k=0;k<bones.Length;k++)
                    {
                        var m=bones[k].localToWorldMatrix*bind[k];
                        for(int r=0;r<3;r++) for(int c=0;c<3;c++) writer.Write(m[r,c]);
                    }
                if(sample!="A3-12")return;
                using(var writer=new BinaryWriter(File.Create(Path.Combine(folder,"skin.weights"))))
                    foreach(var w in weights)
                    {
                        writer.Write(w.boneIndex0);writer.Write(w.boneIndex1);writer.Write(w.boneIndex2);writer.Write(w.boneIndex3);
                        writer.Write(w.weight0);writer.Write(w.weight1);writer.Write(w.weight2);writer.Write(w.weight3);
                    }
                var names=skin.sharedMaterials.Select(m=>m.name).ToArray();
                using var topology=new BinaryWriter(File.Create(Path.Combine(folder,"garment.tri")));
                for(int i=0;i<names.Length;i++)
                {
                    var vertices=mesh.GetTriangles(i);
                    for(int j=0;j<vertices.Length;j+=3)
                    {
                        int a=vertices[j],b=vertices[j+1],c=vertices[j+2];
                        string bone=bones[weights[a].boneIndex0].name;
                        int group=0;
                        if(bone.Contains("_xiu"))group=1;
                        else if(bone.Contains("_qun"))group=2;
                        else if(names[i]=="肌" && (bone.Contains("腕")||bone.Contains("ひじ")||bone.Contains("肩")))group=3;
                        else if((names[i]=="肌"||names[i]=="服1") && (bone.Contains("足D")||bone.Contains("ひざD")))group=4;
                        if(group==0)continue;
                        topology.Write(group);topology.Write(a);topology.Write(b);topology.Write(c);
                    }
                }
            }
            finally{UnityEngine.Object.Destroy(mesh);}
        }
    }
}
