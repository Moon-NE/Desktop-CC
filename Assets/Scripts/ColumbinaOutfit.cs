using System;
using UnityEngine;

namespace MintUnityFull
{
    public sealed class ColumbinaOutfit : MonoBehaviour
    {
        [SerializeField] SkinnedMeshRenderer skin;
        [SerializeField] string[] slots;
        MaterialPropertyBlock hidden;

        public void Configure(SkinnedMeshRenderer renderer, string[] names)
        {
            foreach (string name in new[] { "眼罩", "鞋", "披肩", "披肩饰", "披风", "披风饰" })
                if (Array.IndexOf(names, name) < 0) throw new InvalidOperationException("Missing Columbina surface " + name);
            skin = renderer;
            slots = names;
        }

        internal void Cycle(Settings settings, OutfitPart part)
        {
            switch (part)
            {
                case OutfitPart.Top: settings.MoonMaskOff = !settings.MoonMaskOff; break;
                case OutfitPart.Skirt: settings.MoonCloakStage = (settings.MoonCloakStage + 1) % 3; break;
                case OutfitPart.Shoes: settings.MoonShoesOff = !settings.MoonShoesOff; break;
                default: return;
            }
            Apply(settings);
        }

        internal int IndexOf(string name) => Array.IndexOf(slots,name);

        internal void Apply(Settings settings)
        {
            if (hidden == null)
            {
                hidden = new MaterialPropertyBlock();
                hidden.SetFloat("_Cutoff", 2);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                bool off;
                switch (slots[i])
                {
                    case "眼罩": off = settings.MoonMaskOff; break;
                    case "鞋": off = settings.MoonShoesOff; break;
                    case "披风": case "披风饰": off = settings.MoonCloakStage >= 1; break;
                    case "披肩": case "披肩饰": off = settings.MoonCloakStage == 2; break;
                    default: continue;
                }
                skin.SetPropertyBlock(off ? hidden : null, i);
            }
        }
    }
}
