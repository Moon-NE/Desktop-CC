using UnityEngine;

namespace MintUnityFull
{
    public static class MintWardrobe
    {
        public const int Coat = 8, CoatTrim = 10, Sandals = 11;
        internal static void Apply(SkinnedMeshRenderer skin, Settings settings)
        {
            var hidden = new MaterialPropertyBlock();
            hidden.SetFloat("_Cutoff", 2f);
            skin.SetPropertyBlock(settings.MintCoatOff ? hidden : null, Coat);
            skin.SetPropertyBlock(settings.MintCoatOff ? hidden : null, CoatTrim);
            skin.SetPropertyBlock(settings.MintShoesOff ? hidden : null, Sandals);
        }
    }
}
