using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        Texture2D coatIcon, skirtIcon, shoeIcon, maskIcon, capeIcon, shawlIcon;

        void LoadWardrobeIcons()
        {
            coatIcon=Resources.Load<Texture2D>("Wardrobe/coat");
            skirtIcon=Resources.Load<Texture2D>("Wardrobe/skirt");
            shoeIcon=Resources.Load<Texture2D>("Wardrobe/shoe");
            maskIcon=Resources.Load<Texture2D>("Wardrobe/mask");
            capeIcon=Resources.Load<Texture2D>("Wardrobe/cape");
            shawlIcon=Resources.Load<Texture2D>("Wardrobe/shawl");
        }

        Rect MintLookRect => new Rect(Width-72-(pet.Language=="zh"?40:50),13,pet.Language=="zh"?40:50,26);

        void DrawMintLookSwitch()
        {
            if(pet.Actor!="mint")return;
            bool original=pet.settings.MintOriginalLook;
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&!pet.SwitchingCharacter;
            string name=original?T("原皮","原衣装","Original"):T("睡衣","パジャマ","PJs");
            if(GUI.Button(MintLookRect,name,original?selected:button))pet.SetMintLook(!original);
            GUI.enabled=enabled;
        }

        string WardrobeHint(Vector2 pointer)
        {
            var s=pet.settings;
            if(pet.IsColumbina){
                if(ColumbinaWardrobeButton(0).Contains(pointer))
                    return s.MoonMaskOff?T("戴回眼罩","目隠しを着ける","Put on mask"):T("取下眼罩","目隠しを外す","Remove mask");
                if(ColumbinaWardrobeButton(1).Contains(pointer))
                    return s.MoonCloakStage==0?T("收起披风","マントを外す","Remove cape"):
                        s.MoonCloakStage==1?T("收起披肩","肩掛けを外す","Remove shawl"):T("穿回披风和披肩","マントと肩掛けを戻す","Restore cape and shawl");
                if(ColumbinaWardrobeButton(2).Contains(pointer))
                    return s.MoonShoesOff?T("穿回鞋子","靴を履く","Put on shoes"):T("脱下鞋子","靴を脱ぐ","Remove shoes");
                return null;
            }
            if(pet.Actor!="mint")return null;
            if(MintLookRect.Contains(pointer))
                return s.MintOriginalLook?T("点击换睡衣","パジャマに着替える","Switch to pajamas"):T("点击换原皮","原衣装に着替える","Switch to original");
            if(!s.MintOriginalLook)return null;
            float cell=(Width-32f)/3f;
            if(new Rect(12,52,cell,26).Contains(pointer))
                return s.MintCapeOff?T("穿回短披肩","ケープを着ける","Put on cape"):T("取下短披肩","ケープを外す","Take off cape");
            if(new Rect(16+cell,52,cell,26).Contains(pointer))
                return s.MintSkirtStage==0?T("取下腰包和腰带","ベルトポーチを外す","Remove belt and bag"):s.MintSkirtStage==1?T("收起外裙，保留短裤","外スカートを外す","Remove outer skirt"):T("穿回外裙和腰包","元の腰まわりに戻す","Restore skirt and bag");
            if(new Rect(20+cell*2,52,cell,26).Contains(pointer))
                return s.MintBootTrimOff?T("装回靴饰","ブーツ飾りを付ける","Restore boot trim"):T("取下靴扣和挂饰","ブーツ飾りを外す","Remove boot trim");
            return null;
        }

        Rect ColumbinaWardrobeButton(int index)
        {
            float cell=(Width-32f)/3f;
            return new Rect(12+index*(cell+4),52,cell,26);
        }

        void DrawOutfitButtons()
        {
            bool wasEnabled=GUI.enabled;
            if(pet.IsColumbina){
                var s=pet.settings;
                DrawOutfitButton(ColumbinaWardrobeButton(0),maskIcon,OutfitPart.Top,s.MoonMaskOff);
                var cloakIcon=s.MoonCloakStage==1?shawlIcon:capeIcon;
                DrawOutfitButton(ColumbinaWardrobeButton(1),cloakIcon,OutfitPart.Skirt,s.MoonCloakStage>0);
                DrawOutfitButton(ColumbinaWardrobeButton(2),shoeIcon,OutfitPart.Shoes,s.MoonShoesOff);
                return;
            }
            bool whale=pet.IsDafeiyu;
            bool mint=pet.Actor=="mint";
            bool keqing=pet.KeqingOutfit;
            var settings=pet.settings;
            bool original=mint&&settings.MintOriginalLook;
            bool top=whale ? settings.FishSleeveStage>0 : mint ? settings.MintCoatOff : keqing ? settings.KeqingTopStage>0 : settings.CoatStage>0;
            bool skirt=whale ? settings.FishSkirtStage>0 : keqing ? settings.KeqingShortSkirt : !mint && settings.SkirtStage>0;
            bool shoes=whale ? settings.FishShoesOff : mint ? settings.MintShoesOff : keqing ? settings.KeqingShoesOff : settings.ShoesOff;
            if(original){top=settings.MintCapeOff;skirt=settings.MintSkirtStage>0;shoes=settings.MintBootTrimOff;}
            float cell=whale ? (Width-36f)/4f : (Width-32f)/3f;
            GUI.enabled=wasEnabled && (whale || mint || keqing || pet.Outfit);
            DrawOutfitButton(new Rect(12,52,cell,26),coatIcon,OutfitPart.Top,top);
            GUI.enabled=wasEnabled && (whale || original || keqing || pet.Outfit);
            DrawOutfitButton(new Rect(16+cell,52,cell,26),skirtIcon,OutfitPart.Skirt,skirt);
            GUI.enabled=wasEnabled && (whale || mint || keqing || pet.Outfit);
            DrawOutfitButton(new Rect(20+cell*2,52,cell,26),shoeIcon,OutfitPart.Shoes,shoes);
            GUI.enabled=wasEnabled;
            if(whale){
                string label=settings.FishStockings ? T("吊带袜","ガーター","Garters") : T("连裤袜","タイツ","Tights");
                if(GUI.Button(new Rect(24+cell*3,52,cell,26),label,button))pet.CycleOutfit(OutfitPart.Hosiery);
            }
        }

        void DrawOutfitButton(Rect rect,Texture2D icon,OutfitPart part,bool active)
        {
            if(GUI.Button(rect,GUIContent.none,GUI.enabled && active ? selected : button))
                pet.CycleOutfit(part);
            var bounds=new Rect(rect.center.x-14.4f,rect.center.y-12f,28.8f,24f);
            GUI.DrawTexture(bounds,icon,ScaleMode.ScaleToFit,true,0,
                GUI.enabled ? Color.white : new Color(1,1,1,.46f),0,0);
        }
    }
}
