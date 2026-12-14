using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    internal static class OutfitVerification
    {
        internal static IEnumerator Run(FullPet pet,DesktopShell desktop,string folder,Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(1);
            pet.SelectCharacter("lacrimosa");pet.VerificationOwnsMotion=true;
            pet.manualMotion="A3";pet.manualFrame=48;
            var settings=pet.settings;
            check(pet.Outfit!=null,"Lacrimosa wardrobe installed");
            foreach(var name in new[]{"coat","skirt","shoe"}){
                var icon=Resources.Load<Texture2D>("Wardrobe/"+name);
                check(icon&&icon.width>=72&&icon.height>=60,"Packaged illustrated control: "+name);
            }
            for(int coat=0;coat<3;coat++){
                for(int skirt=0;skirt<4;skirt++){
                    for(int shoe=0;shoe<2;shoe++){
                        var o=pet.Outfit;
                        check(settings.CoatStage==coat&&settings.SkirtStage==skirt&&settings.ShoesOff==(shoe==1),
                            $"Independent clothing states {coat}/{skirt}/{shoe}");
                        var materials=o.original.sharedMaterials;
                        for(int i=0;i<materials.Length;i++){
                            string name=materials[i].name.Replace(" (Instance)","");
                            bool hidden=name switch{
                                "背饰" => coat>0,
                                "上衣" or "衣袖" or "衣领1" or "衣领2" or "衣领3" or "衣领3-饰" or "领带" => coat==2,
                                "衣饰" => coat>0,
                                "裙1" or "裙带" => skirt>=1,"裙2" => skirt>=2,
                                "裙3" or "裙饰" or "番茄酱包" or "番茄酱包-饰" or "腰布" or "腰饰1" or "腰饰2" => skirt>=3,
                                "靴" => shoe==1,_ => name.StartsWith("外套")&&coat>0
                            };
                            var block=new MaterialPropertyBlock();o.original.GetPropertyBlock(block,i);
                            check((block.GetFloat("_Cutoff")>1)==hidden,$"{coat}/{skirt}/{shoe} {name} slot {i}");
                        }
                        check(o.innerTop.enabled==(coat==2)&&o.cuffs.enabled==(coat==1)&&o.shirtButtons.enabled==(coat==1)&&o.stockingFeet.enabled==(shoe==1),
                              "Covered garment openings "+coat+"/"+skirt+"/"+shoe);
                        check(o.shirtWaist.enabled==(skirt==3&&coat<2)&&o.innerWaist.enabled==(skirt==3&&coat==2),"Waist coverage "+coat+"/"+skirt+"/"+shoe);
                        if((coat==2&&skirt==2&&shoe==0)||(skirt==3&&shoe==0)||(skirt==0&&shoe==0)||(coat==2&&skirt==3&&shoe==1)||(coat==0&&shoe==0)){
                            yield return new WaitForSecondsRealtime(.16f);yield return new WaitForEndOfFrame();
                            Capture(pet.Picture,Path.Combine(folder,$"outfit-{coat}-{skirt}-{shoe}.png"));
                        }
                        pet.CycleOutfit(OutfitPart.Shoes);
                    }
                    pet.CycleOutfit(OutfitPart.Skirt);
                }
                pet.CycleOutfit(OutfitPart.Top);
            }
            check(settings.CoatStage==0&&settings.SkirtStage==0&&!settings.ShoesOff,"All cycles restore original outfit");
            pet.CycleOutfit(OutfitPart.Top);pet.CycleOutfit(OutfitPart.Top);pet.CycleOutfit(OutfitPart.Skirt);pet.CycleOutfit(OutfitPart.Shoes);
            string save=Path.Combine(folder,"outfit-settings.xml");settings.Save(save);var saved=Settings.Load(save);
            check(saved.CoatStage==2&&saved.SkirtStage==1&&saved.ShoesOff,"Round-trip saved outfit");
            pet.SelectCharacter("mint");pet.CycleOutfit(OutfitPart.Top);
            check(settings.MintCoatOff&&settings.CoatStage==2,"Mint and Lacrimosa coat settings are independent");
            pet.CycleOutfit(OutfitPart.Top);
            pet.SelectCharacter("keqing");check(!pet.Outfit,"Keqing isolated");
            pet.SelectCharacter("lacrimosa");check(pet.Outfit.innerTop.enabled&&pet.Outfit.stockingFeet.enabled,"Character switch reapplies outfit");
            pet.CycleOutfit(OutfitPart.Skirt);pet.CycleOutfit(OutfitPart.Skirt);
            foreach(string clip in new[]{"A3","B5","M_27"}){
                pet.manualMotion=clip;pet.manualFrame=50;
                yield return new WaitForSecondsRealtime(.24f);yield return new WaitForEndOfFrame();
                Capture(pet.Picture,Path.Combine(folder,"outfit-pose-"+clip+".png"));
                CheckWaistSeams(pet.Outfit,clip,check);
                foreach(var renderer in new[]{pet.Outfit.innerTop,pet.Outfit.stockingFeet}){
                    var mesh=new Mesh();renderer.BakeMesh(mesh);
                    check(mesh.vertexCount>40&&mesh.vertices.All(p=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z)),clip+" skinned "+renderer.name);
                    UnityEngine.Object.Destroy(mesh);
                }
            }
            pet.CycleOutfit(OutfitPart.Skirt);pet.CycleOutfit(OutfitPart.Skirt);
            desktop.OpenMenu();yield return new WaitForSecondsRealtime(.3f);yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"outfit-menu-top.png"));yield return null;
            pet.menu.ScrollBy(10000);yield return new WaitForSecondsRealtime(1);yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"outfit-menu-bottom.png"));yield return null;
            // Drive the same Win32 mouse events delivered by the desktop menu.
            float languageY=pet.menu.CanvasHeight-44-16;
            yield return Click(desktop,214,languageY);
            check(pet.Language=="en","Bottom language button changes to English");
            yield return Click(desktop,49,languageY);
            check(pet.Language=="zh","Bottom language button returns to Chinese");
            yield return Click(desktop,50,65);
            check(settings.CoatStage==0&&!pet.Outfit.innerTop.enabled,"Header Clothes button restores both garments");
            yield return Click(desktop,135,65);
            check(settings.SkirtStage==2,"Header Skirt button advances one layer");
            yield return Click(desktop,135,65);
            var beltBlock=new MaterialPropertyBlock();
            int beltSlot=Array.FindIndex(pet.skin.sharedMaterials,m=>m.name.StartsWith("腰布"));
            pet.skin.GetPropertyBlock(beltBlock,beltSlot);
            check(settings.SkirtStage==3&&beltBlock.GetFloat("_Cutoff")>1&&pet.Outfit.shirtWaist.enabled,"Third skirt click hides belt and fills waist");
            yield return Click(desktop,135,65);pet.skin.GetPropertyBlock(beltBlock,beltSlot);
            check(settings.SkirtStage==0&&beltBlock.GetFloat("_Cutoff")<=1&&!pet.Outfit.shirtWaist.enabled,"Fourth skirt click restores all three layers and belt");
            yield return Click(desktop,218,65);
            check(!settings.ShoesOff&&!pet.Outfit.stockingFeet.enabled,"Header Shoes button restores boots");
            pet.SelectCharacter("mint");
            pet.manualMotion="A3";pet.manualFrame=48;
            var mintMesh=pet.skin.sharedMesh;
            check(mintMesh.subMeshCount==12 && mintMesh.GetIndexCount(MintWardrobe.CoatTrim)==2966*3 &&
                mintMesh.GetIndexCount(MintWardrobe.Sandals)==1442*3 && mintMesh.GetIndexCount(2)==8832*3,
                "Packaged Mint mesh separates six buttons, sleeve mascot and both sandals from the retained accessories");
            void MintState(bool coatOff,bool shoesOff,string label){
                check(settings.MintCoatOff==coatOff && settings.MintShoesOff==shoesOff,label+" saved toggles");
                for(int i=0;i<mintMesh.subMeshCount;i++){
                    var block=new MaterialPropertyBlock();pet.skin.GetPropertyBlock(block,i);
                    bool hidden=i==MintWardrobe.Coat||i==MintWardrobe.CoatTrim ? coatOff : i==MintWardrobe.Sandals&&shoesOff;
                    check((block.GetFloat("_Cutoff")>1)==hidden,label+" material slot "+i);
                }
            }
            MintState(false,false,"Mint default");
            yield return Click(desktop,50,65);
            MintState(true,false,"Coat icon removes coat and buttons");
            yield return Click(desktop,135,65);
            MintState(true,false,"Disabled pajama skirt leaves the outfit intact");
            yield return Click(desktop,218,65);
            MintState(true,true,"Shoe icon leaves feet and toes visible");
            foreach(var clip in new[]{"A3","B1","D1"}){
                pet.manualMotion=clip;yield return new WaitForSecondsRealtime(.2f);yield return new WaitForEndOfFrame();
                Capture(pet.Picture,Path.Combine(folder,"mint-wardrobe-off-"+clip+".png"));
            }
            settings.Save(save);
            saved=Settings.Load(save);
            check(saved.MintCoatOff && saved.MintShoesOff && !saved.ShoesOff && saved.CoatStage==0,"Independent Mint outfit survives settings reload");
            pet.SelectCharacter("lacrimosa");pet.SelectCharacter("mint");
            MintState(true,true,"Mint outfit restored after character switch");
            yield return Click(desktop,50,65);
            MintState(false,true,"Second coat click restores coat and all buttons");
            yield return Click(desktop,218,65);
            MintState(false,false,"Second shoe click restores both sandals");
            pet.manualMotion="A3";yield return new WaitForSecondsRealtime(.2f);yield return new WaitForEndOfFrame();
            Capture(pet.Picture,Path.Combine(folder,"mint-wardrobe-restored.png"));
            yield return CheckKeqing(pet,desktop,folder,save,check);
            desktop.CloseMenu();
        }

        static IEnumerator CheckKeqing(FullPet pet,DesktopShell desktop,string folder,string save,Action<bool,string> check)
        {
            pet.SelectCharacter("keqing");
            var outfit=pet.KeqingOutfit;
            check(outfit && outfit.original==pet.skin,"Keqing controls target the primary skin");
            var settings=pet.settings;
            void State(int top,bool skirt,bool shoes,string label)
            {
                check(settings.KeqingTopStage==top && settings.KeqingShortSkirt==skirt && settings.KeqingShoesOff==shoes,label+" settings");
                check(outfit.stockingFeet.enabled==shoes,label+" stocking feet");
                check(outfit.wristSkin.enabled==(top==2),label+" wrist coverage");
                for(int i=0;i<outfit.slots.Length;i++){
                    var block=new MaterialPropertyBlock();outfit.original.GetPropertyBlock(block,i);
                    bool off=outfit.slots[i] switch {
                        KeqingWardrobe.Layer.Drape=>top>0, KeqingWardrobe.Layer.Cuffs=>top==2,
                        KeqingWardrobe.Layer.Panels=>skirt, KeqingWardrobe.Layer.Shoes=>shoes, _=>false
                    };
                    check((block.GetFloat("_Cutoff")>1f)==off,label+" slot "+i);
                }
            }
            State(0,false,false,"Keqing default");
            yield return new WaitForSecondsRealtime(.3f);yield return new WaitForEndOfFrame();
            Capture(pet.Picture,Path.Combine(folder,"keqing-dressed.png"));
            yield return Click(desktop,50,65);State(1,false,false,"Only drape off");
            yield return Click(desktop,50,65);State(2,false,false,"Drape and cuffs off");
            yield return Click(desktop,135,65);State(2,true,false,"Short skirt");
            yield return Click(desktop,218,65);State(2,true,true,"Shoes and fittings off");
            var sock=outfit.stockingFeet;
            check(sock.sharedMaterial.mainTexture==pet.skin.sharedMaterials[Array.FindIndex(pet.skin.sharedMaterials,m=>m.name.StartsWith("腿"))].mainTexture,
                  "Feet sample Keqing's stocking atlas");
            foreach(string pose in new[]{"A3","B1","B5","M_27"}){
                pet.manualMotion=pose;pet.manualFrame=48;yield return new WaitForSecondsRealtime(.3f);yield return new WaitForEndOfFrame();
                Capture(pet.Picture,Path.Combine(folder,"keqing-wardrobe-"+pose+".png"));
                var body=new Mesh();var feet=new Mesh();pet.skin.BakeMesh(body);sock.BakeMesh(feet);
                var legSlot=Array.FindIndex(pet.skin.sharedMaterials,m=>m.name.StartsWith("腿"));
                var legPoints=body.vertices;
                var wrist=new Mesh();outfit.wristSkin.BakeMesh(wrist);
                var wristPoints=wrist.vertices;
                var baseArm=body.GetTriangles(Array.FindIndex(pet.skin.sharedMaterials,m=>m.name.StartsWith("体2"))).Distinct().ToArray();
                float wristGap=Enumerable.Range(0,36).Max(i=>{
                    var p=wristPoints[i<18?i:i+19];
                    return Mathf.Sqrt(baseArm.Min(v=>(legPoints[v]-p).sqrMagnitude));
                });
                check(wristGap<.0001f,pose+" both wrist openings close to original skinned edges "+wristGap);
                UnityEngine.Object.Destroy(wrist);
                var retained=body.GetTriangles(legSlot).Distinct().Select(i=>legPoints[i]).ToArray();
                var points=feet.vertices;
                var edges=new Dictionary<(Vector3Int,Vector3Int),int>();
                var tris=feet.triangles;
                Vector3Int Key(int i)=>Vector3Int.RoundToInt(points[i]*100000f);
                for(int i=0;i<tris.Length;i+=3)for(int j=0;j<3;j++){
                    var a=Key(tris[i+j]);var b=Key(tris[i+(j+1)%3]);
                    var order=(a.x,a.y,a.z).CompareTo((b.x,b.y,b.z));
                    var edge=order<=0?(a,b):(b,a);edges.TryGetValue(edge,out int hits);edges[edge]=hits+1;
                }
                var rim=edges.Where(pair=>pair.Value==1).SelectMany(pair=>new[]{pair.Key.Item1,pair.Key.Item2}).Distinct().ToArray();
                check(rim.Length==22 && edges.Values.All(n=>n==1||n==2),pose+" feet closed everywhere except two 11-edge stocking seams");
                float gap=rim.Max(v=>Mathf.Sqrt(retained.Min(p=>(p-(Vector3)v/100000f).sqrMagnitude)));
                check(gap<.0001f && points.All(p=>float.IsFinite(p.sqrMagnitude)),pose+" seamless animated feet gap "+gap);
                if(pose=="A3")CaptureFeet(pet,points.Select(p=>sock.transform.TransformPoint(p)).ToArray(),Path.Combine(folder,"keqing-stocking-feet.png"));
                UnityEngine.Object.Destroy(body);UnityEngine.Object.Destroy(feet);
            }
            settings.Save(save);var saved=Settings.Load(save);
            check(saved.KeqingTopStage==2 && saved.KeqingShortSkirt && saved.KeqingShoesOff && !saved.MintCoatOff && !saved.MintShoesOff && !saved.ShoesOff,
                  "Keqing outfit round-trips independently");
            pet.SelectCharacter("mint");pet.SelectCharacter("keqing");outfit=pet.KeqingOutfit;
            State(2,true,true,"Keqing outfit persisted across character switch");
            yield return Click(desktop,50,65);State(0,true,true,"Third top click restores both accessories only");
            yield return Click(desktop,135,65);State(0,false,true,"Second skirt click restores panels");
            yield return Click(desktop,218,65);State(0,false,false,"Second shoe click restores pumps and fittings");
        }

        static void CaptureFeet(FullPet pet,Vector3[] points,string file)
        {
            var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);
            var cam=new GameObject("Stocking detail camera").AddComponent<Camera>();
            cam.CopyFrom(pet.modelCamera);cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.52f,.54f,.58f,1);cam.orthographic=true;
            var target=new RenderTexture(576,440,24);
            cam.targetTexture=target;cam.aspect=576f/440f;
            var outward=(-pet.modelCamera.transform.forward+pet.modelCamera.transform.right*.65f+Vector3.up*.10f).normalized;
            cam.transform.position=bounds.center+outward*2;
            cam.transform.rotation=Quaternion.LookRotation(-outward,Vector3.up);
            cam.orthographicSize=points.Max(p=>Mathf.Max(Mathf.Abs(Vector3.Dot(p-bounds.center,cam.transform.up)),
                Mathf.Abs(Vector3.Dot(p-bounds.center,cam.transform.right))/cam.aspect))*1.20f;
            cam.Render();Capture(target,file);cam.targetTexture=null;
            UnityEngine.Object.Destroy(cam.gameObject);UnityEngine.Object.Destroy(target);
        }
        static void CheckWaistSeams(LacrimosaOutfit outfit,string pose,Action<bool,string> check)
        {
            // BakeMesh yields a readable snapshot even when the source FBX is GPU-only.
            var original=new Mesh();outfit.original.BakeMesh(original);
            var posed=original.vertices;var materials=outfit.original.sharedMaterials;
            List<Vector3> Surface(string materialName){
                int slot=Array.FindIndex(materials,m=>m.name.Replace(" (Instance)","")==materialName);
                return original.GetTriangles(slot).Distinct().Select(i=>outfit.original.transform.TransformPoint(posed[i])).ToList();
            }
            var lower=Surface("腰腿");var shirt=Surface("上衣");
            var top=new Mesh();outfit.innerTop.BakeMesh(top);
            var baseTop=top.vertices.Select(v=>outfit.innerTop.transform.TransformPoint(v)).ToList();
            foreach(var r in new[]{outfit.shirtWaist,outfit.innerWaist}){
                var reference=new List<Vector3>(lower);
                reference.AddRange(r==outfit.shirtWaist?shirt:baseTop);
                var baked=new Mesh();r.BakeMesh(baked);float maxGap=0;
                foreach(var local in baked.vertices){
                    var pt=r.transform.TransformPoint(local);float nearest=float.PositiveInfinity;
                    foreach(var point in reference)nearest=Mathf.Min(nearest,(pt-point).sqrMagnitude);
                    maxGap=Mathf.Max(maxGap,Mathf.Sqrt(nearest));
                }
                check(maxGap<.0005f,pose+" "+r.name+" waist edge gap "+maxGap);
                UnityEngine.Object.Destroy(baked);
            }
            UnityEngine.Object.Destroy(original);UnityEngine.Object.Destroy(top);
        }
        internal static IEnumerator Click(DesktopShell desktop,float x,float y)
        {
            // Opening the menu during a pose change can move it once the freshly
            // rendered silhouette arrives. Aim after the panel has settled.
            Rect rect=desktop.MenuGuiRect;
            float stableSince=Time.realtimeSinceStartup, deadline=stableSince+3f;
            do {
                yield return new WaitForEndOfFrame();
                var next=desktop.MenuGuiRect;
                if(next!=rect){rect=next;stableSince=Time.realtimeSinceStartup;}
            } while(Time.realtimeSinceStartup-stableSince<.35f && Time.realtimeSinceStartup<deadline);
            float scale=rect.width/PetMenu.PanelWidth;
            int cx=Mathf.RoundToInt(rect.x+x*scale),cy=Mathf.RoundToInt(rect.y+y*scale);
            var point=new IntPtr((cy<<16)|(cx&65535));var hwnd=desktop.Handle;
            SingleInstance.PostMessage(hwnd,0x200,IntPtr.Zero,point);
            yield return new WaitForSecondsRealtime(.1f);
            SingleInstance.PostMessage(hwnd,0x201,new IntPtr(1),point);
            yield return new WaitForSecondsRealtime(.12f);
            SingleInstance.PostMessage(hwnd,0x202,IntPtr.Zero,point);
            yield return new WaitForSecondsRealtime(.22f);
        }
        internal static void Capture(RenderTexture source,string file)
        {
            var previous=RenderTexture.active;RenderTexture.active=source;
            var tex=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);tex.Apply();
            File.WriteAllBytes(file,tex.EncodeToPNG());RenderTexture.active=previous;
            UnityEngine.Object.Destroy(tex);
        }
    }
}
