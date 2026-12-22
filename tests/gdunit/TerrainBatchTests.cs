using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-TERRAIN audit: 113 terrain stubs, 96 recipe-backed walls/blocks plus
/// Cloud/Marble worldgen drops and TeamBlock Travelling Merchant stock (101 obtainable).
/// </summary>
[TestSuite]
public partial class TerrainBatchTests
{
    private static readonly (string Id, int VanillaItemId)[] Batch =
    [
        ("DirtWall", 30),
        ("GrayBrickWall", 130),
        ("RedBrickWall", 132),
        ("BlueBrickWall", 135),
        ("GreenBrickWall", 138),
        ("PinkBrickWall", 140),
        ("GoldBrickWall", 142),
        ("SilverBrickWall", 144),
        ("CopperBrickWall", 146),
        ("ObsidianBrickWall", 330),
        ("EbonsandBlock", 370),
        ("GlassWall", 392),
        ("PearlstoneBrickWall", 417),
        ("IridescentBrickWall", 418),
        ("MudstoneBrickWall", 419),
        ("CobaltBrickWall", 420),
        ("MythrilBrickWall", 421),
        ("PlankedWall", 479),
        ("CandyCaneBlock", 586),
        ("CandyCaneWall", 587),
        ("GreenCandyCaneBlock", 591),
        ("GreenCandyCaneWall", 592),
        ("SnowBrickWall", 595),
        ("AdamantiteBeamWall", 605),
        ("DemoniteBrickWall", 606),
        ("SandstoneBrickWall", 608),
        ("EbonstoneBrickWall", 610),
        ("RedStuccoWall", 615),
        ("YellowStuccoWall", 616),
        ("GreenStuccoWall", 617),
        ("GrayStuccoWall", 618),
        ("EbonwoodWall", 622),
        ("RichMahoganyWall", 623),
        ("PearlwoodWall", 624),
        ("RainbowBrickWall", 663),
        ("TinBrickWall", 720),
        ("TungstenBrickWall", 721),
        ("PlatinumBrickWall", 722),
        ("CactusWall", 750),
        ("Cloud", 751),
        ("CloudWall", 752),
        ("MushroomWall", 764),
        ("BoneBlock", 766),
        ("BoneBlockWall", 768),
        ("SlimeBlockWall", 769),
        ("FleshBlockWall", 770),
        ("DiscWall", 825),
        ("PurpleIceBlock", 833),
        ("PinkIceBlock", 834),
        ("RedIceBlock", 835),
        ("IceBrickWall", 884),
        ("ShadewoodWall", 927),
        ("LihzahrdBrickWall", 1102),
        ("HiveWall", 1126),
        ("CrimsandBlock", 1246),
        ("BlueSlabWall", 1378),
        ("BlueTiledWall", 1379),
        ("PinkSlabWall", 1380),
        ("PinkTiledWall", 1381),
        ("GreenSlabWall", 1382),
        ("GreenTiledWall", 1383),
        ("PalladiumColumnWall", 1590),
        ("BubblegumBlockWall", 1592),
        ("TitanstoneBlockWall", 1594),
        ("LivingWoodWall", 1723),
        ("PumpkinWall", 1726),
        ("SpookyWoodWall", 1730),
        ("PineTreeBlock", 1872),
        ("WaterfallWall", 2169),
        ("LavafallWall", 2170),
        ("CopperPlatingWall", 2432),
        ("StoneSlabWall", 2433),
        ("BorealWoodWall", 2505),
        ("PalmWoodWall", 2506),
        ("TinPlatingWall", 2691),
        ("ConfettiWall", 2696),
        ("LivingFireBlock", 2701),
        ("HoneyfallWall", 2788),
        ("MartianConduitWall", 2861),
        ("HellstoneBrickWall", 3067),
        ("Marble", 3081),
        ("MarbleWall", 3082),
        ("MarbleBlockWall", 3083),
        ("GraniteWall", 3088),
        ("GraniteBlockWall", 3089),
        ("MeteoriteBrickWall", 3101),
        ("CrystalBlockWall", 3238),
        ("SandstoneWall", 3273),
        ("CorruptSandstone", 3276),
        ("CrimsonSandstone", 3277),
        ("HallowSandstone", 3339),
        ("HardenedSandWall", 3340),
        ("CorruptHardenedSandWall", 3341),
        ("CrimsonHardenedSandWall", 3342),
        ("HallowHardenedSandWall", 3343),
        ("CorruptSandstoneWall", 3344),
        ("CrimsonSandstoneWall", 3345),
        ("HallowSandstoneWall", 3346),
        ("LunarBrickWall", 3472),
        ("LivingLeafWall", 3584),
        ("TeamBlockRed", 3621),
        ("TeamBlockPink", 3636),
        ("TeamBlockWhite", 3637),
        ("CogWall", 3751),
        ("SandFallWall", 3752),
        ("SnowFallWall", 3753),
        ("IronBrickWall", 3952),
        ("LeadBrickWall", 3954),
        ("LesionBlockWall", 3956),
        ("SpiderWall", 4140),
        ("AshWoodWall", 5216),
        ("ShimmerWall", 5397),
        ("PineTreeBlockWall", 5919),
];

    private static readonly HashSet<string> NoSource = new(StringComparer.Ordinal)
    {
        "EbonsandBlock", "CrimsandBlock", "CandyCaneBlock", "GreenCandyCaneBlock",
        "BoneBlock", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock", "LivingFireBlock",
        "CorruptSandstone", "CrimsonSandstone", "HallowSandstone",
    };

    [TestCase]
    [RequireGodotRuntime]
    public void TerrainStubsHaveIconsRecipesAndVerifiedSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();

        AssertInt(Batch.Length).IsEqual(113);
        AssertInt(Batch.Count(entry => !NoSource.Contains(entry.Id))).IsEqual(101);
        foreach (var (id, vanillaId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing terrain item {id}").IsTrue();
            if (items.TryGetValue(id, out var type))
            {
                AssertBool(type.Category == ItemCategory.Block)
                    .OverrideFailureMessage($"{id} category should be Block").IsTrue();
                AssertInt(type.MaxStack).OverrideFailureMessage($"{id} max stack").IsEqual(999);
            }
            string nameKey = $"Items.ItemName.{id}";
            AssertString(TranslationServer.Translate(nameKey).ToString())
                .OverrideFailureMessage($"Missing localized terrain name {nameKey}").IsNotEqual(nameKey);
            string iconPath = $"res://resources/images/Item_{vanillaId}.png";
            AssertBool(ResourceLoader.Exists(iconPath))
                .OverrideFailureMessage($"Missing terrain icon {iconPath}").IsTrue();
            AssertObject(ItemIcons.Icon(id))
                .OverrideFailureMessage($"ItemIcons.Icon null for terrain {id}").IsNotNull();
        }

        int recipeCount = 0;
        foreach (var recipe in recipes.Where(r => Batch.Any(entry => entry.Id == r.ResultItemId)))
        {
            recipeCount++;
            AssertBool(!NoSource.Contains(recipe.ResultItemId))
                .OverrideFailureMessage($"{recipe.ResultItemId} must not be recipe-backed").IsTrue();
            foreach (var (ingredient, amount) in recipe.Ingredients)
            {
                AssertBool(items.ContainsKey(ingredient))
                    .OverrideFailureMessage($"{recipe.ResultItemId} missing ingredient {ingredient}").IsTrue();
                AssertInt(amount).OverrideFailureMessage($"{recipe.ResultItemId} ingredient amount").IsGreater(0);
            }
            if (!string.IsNullOrEmpty(recipe.RequiredStation))
                AssertBool(items.ContainsKey(recipe.RequiredStation))
                    .OverrideFailureMessage($"{recipe.ResultItemId} unknown station {recipe.RequiredStation}").IsTrue();
        }
        AssertInt(recipeCount).IsEqual(96);

        // Worldgen block drops (Cloud in Sky Islands/Sky Lakes, Marble in Marble Caves).
        foreach (string id in new[] { "Cloud", "Marble" })
        {
            AssertString(Blocks.BlockIdFromItem(id)).IsEqual(id);
            AssertString(Blocks.DropItemId(id)).IsEqual(id);
            AssertBool(recipes.Any(r => r.ResultItemId == id))
                .OverrideFailureMessage($"{id} should be a worldgen source rather than a recipe result").IsFalse();
        }

        // Team blocks drop from Travelling Merchant rotating stock in Hardmode.
        var foundTeam = new HashSet<string>(StringComparer.Ordinal);
        for (int seed = 1; seed <= 256; seed++)
        {
            var stock = TravelingMerchantShop.GenerateStock(seed, new TravelShopContext { Hardmode = true });
            foreach (string id in new[] { "TeamBlockRed", "TeamBlockPink", "TeamBlockWhite" })
                if (stock.Contains(id)) foundTeam.Add(id);
        }
        AssertInt(foundTeam.Count).IsEqual(3);
        AssertBool(Batch.Where(entry => NoSource.Contains(entry.Id))
                .All(entry => !recipes.Any(r => r.ResultItemId == entry.Id)))
            .OverrideFailureMessage("No-source terrain items must not be recipe results").IsTrue();
    }
}
