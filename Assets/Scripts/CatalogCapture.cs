using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MintUnityFull {
 public sealed class CatalogCapture:MonoBehaviour {
  IEnumerator Start(){
   var pet=GetComponent<FullPet>();if(!pet.Catalog)yield break;
   yield return new WaitForSecondsRealtime(1);
   string folder=Path.Combine(Path.GetDirectoryName(Application.dataPath),pet.IsColumbina?"CatalogColumbina":pet.IsLacrimosa?"CatalogLacrimosa":pet.IsKeqing?"CatalogKeqing":"Catalog");Directory.CreateDirectory(folder);
   var clips=pet.Actor!="mint"?pet.motionLibrary.clips.Concat(pet.motionLibrary.mintClips).ToArray():pet.motionLibrary.clips;
   var names=clips.Select(c=>c.name).Concat(new[]{MotionLibraryV2.FrontCrossSeatClip,MotionLibraryV2.SideCrossSeatClip,MotionLibraryV2.WSeatClip}).ToArray();
   Texture2D tex=null;
   for(int asset=0;asset<names.Length;asset++){
    pet.manualMotion=names[asset];
    float duration=asset<clips.Length?clips[asset].length:names[asset]==MotionLibraryV2.WSeatClip?3f:4f;
    int frames=Mathf.CeilToInt(duration*60);
    foreach(float at in new[]{0f,frames*.5f,frames-1f}){
     // Let the skinned renderer upload the newly sampled pose before reading the target.
     pet.manualFrame=Mathf.Max(.06f,at);yield return null;yield return null;yield return new WaitForEndOfFrame();
     if(tex==null||tex.width!=pet.Picture.width||tex.height!=pet.Picture.height){if(tex)Destroy(tex);tex=new Texture2D(pet.Picture.width,pet.Picture.height,TextureFormat.RGBA32,false);}
     var previous=RenderTexture.active;RenderTexture.active=pet.Picture;tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);tex.Apply();RenderTexture.active=previous;
     File.WriteAllBytes(Path.Combine(folder,string.Format("{0:D2}_{1:D3}.png",asset,(int)at)),tex.EncodeToPNG());
    }
   }
   Destroy(tex);File.WriteAllText(Path.Combine(folder,"complete.txt"),names.Length+" motions, three rendered views each.");Application.Quit();
  }
 }
}
