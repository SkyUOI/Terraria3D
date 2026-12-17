using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Extra item sprites used by newer vanilla content modules. Falls back to ItemArt
/// for all existing item IDs without modifying the shared ItemArt icon table.
/// </summary>
public static class ItemIcons
{
    private static readonly Dictionary<string, string> Extra = new()
    {
        ["Meteorite"] = "Item_116",
        ["MeteoriteBar"] = "Item_117",
        ["MeteoriteBrick"] = "Item_3100",
        ["MeteorHelmet"] = "Item_123",
        ["MeteorSuit"] = "Item_124",
        ["MeteorLeggings"] = "Item_125",
        ["MeteorHamaxe"] = "Item_204",
        ["CobaltHat"] = "Item_371",
        ["CobaltHelmet"] = "Item_372",
        ["CobaltMask"] = "Item_373",
        ["CobaltBreastplate"] = "Item_374",
        ["CobaltLeggings"] = "Item_375",
        ["PalladiumMask"] = "Item_1205",
        ["PalladiumHelmet"] = "Item_1206",
        ["PalladiumHeadgear"] = "Item_1207",
        ["PalladiumBreastplate"] = "Item_1208",
        ["PalladiumLeggings"] = "Item_1209",
        ["MythrilHood"] = "Item_376",
        ["MythrilHelmet"] = "Item_377",
        ["MythrilHat"] = "Item_378",
        ["MythrilChainmail"] = "Item_379",
        ["MythrilGreaves"] = "Item_380",
        ["OrichalcumMask"] = "Item_1210",
        ["OrichalcumHelmet"] = "Item_1211",
        ["OrichalcumHeadgear"] = "Item_1212",
        ["OrichalcumBreastplate"] = "Item_1213",
        ["OrichalcumLeggings"] = "Item_1214",
        ["AdamantiteHeadgear"] = "Item_400",
        ["AdamantiteHelmet"] = "Item_401",
        ["AdamantiteMask"] = "Item_402",
        ["AdamantiteBreastplate"] = "Item_403",
        ["AdamantiteLeggings"] = "Item_404",
        ["TitaniumMask"] = "Item_1215",
        ["TitaniumHelmet"] = "Item_1216",
        ["TitaniumHeadgear"] = "Item_1217",
        ["TitaniumBreastplate"] = "Item_1218",
        ["TitaniumLeggings"] = "Item_1219",
    };

    private static Texture2D? _fallenStarIcon;

    public static Texture2D? Icon(string id)
    {
        // Vanilla Item_75 is an 8-frame vertical sheet (22x208); UI slots show frame 0.
        if (id == "FallenStar")
            return _fallenStarIcon ??= CropVerticalFrame("Item_75", 0, 8);
        return Extra.TryGetValue(id, out string? sprite) ? LocalAssets.Image(sprite) : ItemArt.Icon(id);
    }

    private static Texture2D? CropVerticalFrame(string sprite, int frame, int frames)
    {
        var sheet = LocalAssets.Image(sprite)?.GetImage();
        if (sheet == null || sheet.IsEmpty() || frames <= 0) return null;
        int height = sheet.GetHeight() / frames;
        if (height <= 0) return null;
        var crop = sheet.GetRegion(new Rect2I(0, frame * height, sheet.GetWidth(), height));
        return ImageTexture.CreateFromImage(crop);
    }
}
