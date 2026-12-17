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
        ["AvengerEmblem"] = "Item_935",
        ["DestroyerEmblem"] = "Item_1301",
        ["FeralClaws"] = "Item_211",
        ["TitanGlove"] = "Item_536",
        ["PowerGlove"] = "Item_897",
        ["MechanicalGlove"] = "Item_936",
        ["MagmaStone"] = "Item_1322",
        ["FireGauntlet"] = "Item_1343",
        ["BerserkerGlove"] = "Item_3992",
        ["CelestialStone"] = "Item_1865",
        ["PutridScent"] = "Item_3015",
        ["HerculesBeetle"] = "Item_1167",
        ["PapyrusScarab"] = "Item_1864",
        ["PygmyNecklace"] = "Item_1158",
        ["RifleScope"] = "Item_1300",
        ["SniperScope"] = "Item_1858",
        ["ReconScope"] = "Item_4005",
        ["MagicQuiver"] = "Item_1321",
        ["StalkersQuiver"] = "Item_4006",
        ["MoltenQuiver"] = "Item_4002",
        ["MoonStone"] = "Item_900",
        ["CobaltShield"] = "Item_156",
        ["ObsidianShield"] = "Item_397",
        ["ObsidianSkull"] = "Item_193",
        ["AnkhShield"] = "Item_1613",
        ["PaladinsShield"] = "Item_938",
        ["FrozenShield"] = "Item_3997",
        ["HeroShield"] = "Item_3998",
        ["FleshKnuckles"] = "Item_3016",
        ["Aglet"] = "Item_285",
        ["AnkletoftheWind"] = "Item_212",
        ["RocketBoots"] = "Item_128",
        ["SpectreBoots"] = "Item_405",
        ["IceSkates"] = "Item_950",
        ["LightningBoots"] = "Item_898",
        ["FrostsparkBoots"] = "Item_1862",
        ["NaturesGift"] = "Item_223",
        ["ManaFlower"] = "Item_555",
        ["MagnetFlower"] = "Item_4000",
        ["ManaCloak"] = "Item_4001",
        ["DivingHelmet"] = "Item_268",
        ["ShadowHelmet"] = "Item_102",
        ["ShadowScalemail"] = "Item_101",
        ["ShadowGreaves"] = "Item_100",
        ["CrimsonHelmet"] = "Item_792",
        ["CrimsonScalemail"] = "Item_793",
        ["CrimsonGreaves"] = "Item_794",
        ["JungleHat"] = "Item_228",
        ["JungleShirt"] = "Item_229",
        ["JunglePants"] = "Item_230",
        ["BeeHeadgear"] = "Item_2361",
        ["BeeBreastplate"] = "Item_2362",
        ["BeeGreaves"] = "Item_2363",
        ["NecroHelmet"] = "Item_151",
        ["NecroBreastplate"] = "Item_152",
        ["NecroGreaves"] = "Item_153",
        ["ObsidianHelm"] = "Item_3266",
        ["ObsidianShirt"] = "Item_3267",
        ["ObsidianPants"] = "Item_3268",
        ["SpookyHelmet"] = "Item_1832",
        ["SpookyBreastplate"] = "Item_1833",
        ["SpookyLeggings"] = "Item_1834",
        ["TikiMask"] = "Item_1159",
        ["TikiShirt"] = "Item_1160",
        ["TikiPants"] = "Item_1161",
        ["FossilHelm"] = "Item_3374",
        ["FossilShirt"] = "Item_3375",
        ["FossilPants"] = "Item_3376",
        ["DemoniteBar"] = "Item_57",
        ["CrimtaneBar"] = "Item_1257",
        ["JungleSpores"] = "Item_331",
        ["Vine"] = "Item_210",
        ["Cobweb"] = "Item_150",
        ["FossilOre"] = "Item_3380",
        ["AntlionMandible"] = "Item_323",
        ["FlinxFur"] = "Item_5070",
        ["TatteredCloth"] = "Item_362",
        ["Compass"] = "Item_393",
        ["CursedFlame"] = "Item_522",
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
