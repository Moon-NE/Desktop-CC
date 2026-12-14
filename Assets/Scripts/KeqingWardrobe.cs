using UnityEngine;

namespace MintUnityFull
{
    public sealed class KeqingWardrobe : MonoBehaviour
    {
        public enum Layer { Always, Drape, Cuffs, Panels, Shoes }
        public SkinnedMeshRenderer original, stockingFeet, wristSkin;
        public Layer[] slots;

        internal void Apply(Settings settings)
        {
            var hidden = new MaterialPropertyBlock();
            hidden.SetFloat("_Cutoff", 2);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == Layer.Always) continue;
                bool off = slots[i] switch
                {
                    Layer.Drape => settings.KeqingTopStage >= 1,
                    Layer.Cuffs => settings.KeqingTopStage == 2,
                    Layer.Panels => settings.KeqingShortSkirt,
                    _ => settings.KeqingShoesOff
                };
                original.SetPropertyBlock(off ? hidden : null, i);
            }
            wristSkin.enabled = settings.KeqingTopStage == 2;
            stockingFeet.enabled = settings.KeqingShoesOff;
        }
    }
}
