using UnityEngine;

namespace MintUnityFull
{
    internal enum OutfitPart { Top, Skirt, Shoes, Hosiery }

    public sealed class LacrimosaOutfit : MonoBehaviour
    {
        public enum Layer { Always, Coat, Shirt, Skirt1, Skirt2, Skirt3, Boots }
        public SkinnedMeshRenderer original, cuffs, shirtButtons, innerTop, stockingFeet, shirtWaist, innerWaist;
        public Layer[] slots;
        MaterialPropertyBlock hidden;
        static readonly int Cutoff = Shader.PropertyToID("_Cutoff");

        internal void Apply(Settings settings)
        {
            if (hidden == null) { hidden = new MaterialPropertyBlock(); hidden.SetFloat(Cutoff, 2f); }
            for (int i = 0; i < slots.Length; i++)
            {
                bool off = slots[i] switch {
                    Layer.Coat => settings.CoatStage >= 1,
                    Layer.Shirt => settings.CoatStage >= 2,
                    Layer.Skirt1 => settings.SkirtStage >= 1,
                    Layer.Skirt2 => settings.SkirtStage >= 2,
                    Layer.Skirt3 => settings.SkirtStage >= 3,
                    Layer.Boots => settings.ShoesOff,
                    _ => false
                };
                if (slots[i] != Layer.Always) original.SetPropertyBlock(off ? hidden : null, i);
            }
            cuffs.enabled = shirtButtons.enabled = settings.CoatStage == 1;
            innerTop.enabled = settings.CoatStage == 2;
            stockingFeet.enabled = settings.ShoesOff;
            shirtWaist.enabled = settings.SkirtStage == 3 && settings.CoatStage < 2;
            innerWaist.enabled = settings.SkirtStage == 3 && settings.CoatStage == 2;
        }
    }
}
