using System;
using UnityEngine;

namespace MintUnityFull {
    public sealed class DafeiyuOutfit : MonoBehaviour {
        [SerializeField] SkinnedMeshRenderer skin;
        [SerializeField] string[] slots;
        MaterialPropertyBlock hidden;
        public Mesh handSupport;
        internal bool ApronVisible {get;private set;}=true;
        internal bool Garters {get;private set;}
        internal bool MainSkirtVisible { get; private set; } = true;
        public void Configure(SkinnedMeshRenderer renderer,string[] names) {
            skin=renderer;
            slots=names;
            foreach(var required in new[]{"DS_M_Upper","DS_M_Skirt","DS_M_Sleeve","LeftSleeve","LeftArmFill","RightArmFill","WaistFill","SkirtBows","DS_M_Apron","DS_M_Shoes","DS_M_Body","DS_M_Pantyhose","DS_M_Stocking","DS_M_StockingBody"})
                if(Array.IndexOf(names,required)<0)throw new InvalidOperationException("Missing wardrobe surface "+required);
        }
        internal void Express(string expression,double now)=>GetComponent<LacrimosaRig>().Express(expression,now);
        internal int IndexOf(string surface)=>Array.IndexOf(slots,surface);
        internal void Apply(Settings settings) {
            MainSkirtVisible=settings.FishSkirtStage<2;
            ApronVisible=!settings.FishApronOff;Garters=settings.FishStockings;
            if(hidden==null){hidden=new MaterialPropertyBlock();hidden.SetFloat("_Cutoff",2);}
            for(int i=0;i<slots.Length;i++){
                bool off;
                switch(slots[i]){
                    case "LeftArmFill":off=settings.FishSleeveStage<1;break;
                    case "RightArmFill":off=settings.FishSleeveStage<2;break;
                    case "LeftSleeve":off=settings.FishSleeveStage>=1;break;
                    case "DS_M_Sleeve":off=settings.FishSleeveStage>=2;break;
                    case "DS_M_Skirt":case "SkirtBows":off=!MainSkirtVisible;break;
                    case "WaistFill":off=MainSkirtVisible || settings.FishStockings;break;
                    case "DS_M_Apron":off=settings.FishApronOff;break;
                    case "DS_M_Shoes":off=settings.FishShoesOff;break;
                    case "DS_M_Body":case "DS_M_Pantyhose":off=settings.FishStockings;break;
                    case "DS_M_StockingBody":case "DS_M_Stocking":off=!settings.FishStockings;break;
                    default:continue;
                }
                skin.SetPropertyBlock(off?hidden:null,i);
            }
        }
    }
}