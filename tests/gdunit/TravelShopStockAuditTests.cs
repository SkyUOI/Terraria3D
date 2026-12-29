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
/// ITEM-STUB-TRAVEL-SHOP-SOURCES: verifies 56 remaining registered_stub items sold by the
/// vanilla Traveling Merchant dynamic stock (TravelingMerchantShop.GenerateStock), including
/// condition-gated items and their registration/icons/localized names/prices.
/// </summary>
[TestSuite]
public partial class TravelShopStockAuditTests
{
    // IconId -1: DynastyWood is a block item whose icon is resolved via the block/placed-item path.
    private static readonly (string Id, int IconId)[] Batch =
    [
        ("ActuationAccessory", 3624), ("BennyWarhol", 5229), ("BouncingShield", 4760),
        ("BrickLayer", 2214), ("CelestialWand", 4365), ("ChefHat", 4555), ("Code1", 3262),
        ("Code2", 3284), ("CozyWindow", 5531), ("DiamondRing", 2276),
        ("DoNotEattheVileMushroom", 5241), ("Duality", 5232), ("DynastyWood", -1),
        ("ExtendoGrip", 2215), ("Gatligator", 2270), ("Gi", 2277), ("GypsyRobe", 2279),
        ("HeroesFromAnotherWorld", 5487), ("HoplitePizza", 5389), ("KargohsSummon", 5225),
        ("Katana", 2273), ("LeopardSkin", 2282), ("MagicHat", 2275),
        ("MoonLordPainting", 3596), ("MoonmanandCompany", 5243), ("MysteriousCape", 2285),
        ("PaintSprayer", 2216), ("PaintingAcorns", 3055), ("PaintingCastleMarsberg", 2865),
        ("PaintingColdSnap", 3056), ("PaintingCursedSaint", 3057), ("PaintingGermanBeer", 5636),
        ("PaintingGermanZenith", 5633), ("PaintingMartiaLisa", 2866), ("PaintingSnowfellas", 3058),
        ("PaintingTheSeason", 3059), ("PaintingTheTruthIsUpThere", 2867), ("PaintingWendy", 5123),
        ("PaintingWillow", 5122), ("PaintingWilson", 5121), ("PaintingWolfgang", 5124),
        ("ParsecPals", 5233), ("PortableCementMixer", 2217), ("PulseBow", 2223),
        ("RedCape", 2286), ("Revolver", 2269), ("SittingDucksFishingRod", 2296),
        ("StickmanVsTerrTerr", 5530), ("SunshineofIsrapony", 5244), ("TigerSkin", 2281),
        ("UnicornHornHat", 4563), ("WinterCape", 2287), ("YuumaTheBlueTiger", 5242),
        ("ZapinatorGray", 4347), ("ZapinatorOrange", 4348), ("ZebraSkin", 2283),
    ];

    private static readonly string[] ConditionalDefaultAbsent =
    [
        "Revolver", "Gatligator", "ZapinatorGray", "ZapinatorOrange", "PulseBow", "Code1",
        "Code2", "SittingDucksFishingRod", "PaintingAcorns", "PaintingColdSnap",
        "PaintingCursedSaint", "PaintingSnowfellas", "PaintingTheSeason",
        "PaintingCastleMarsberg", "PaintingMartiaLisa", "PaintingTheTruthIsUpThere",
        "MoonLordPainting", "MoonmanandCompany",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void TravelingMerchantStubItemsHaveVerifiedStockAndAssets()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(56);
        AssertInt(Batch.Select(b => b.Id).Distinct().Count()).IsEqual(56);
        AssertInt(ConditionalDefaultAbsent.Length).IsEqual(18);

        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            if (iconId >= 0)
            {
                AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                    .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            }
            AssertBool(Trade.BuyPrice(id) > 0).OverrideFailureMessage($"Travel shop item {id} has no buy price").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        var defaultSeen = new HashSet<string>(StringComparer.Ordinal);
        var flagSeen = new HashSet<string>(StringComparer.Ordinal);
        var hardSeen = new HashSet<string>(StringComparer.Ordinal);
        var flagContext = new TravelShopContext
        {
            ShadowOrbSmashed = true,
            DownedFrost = true,
            DownedBoss1 = true,
            DownedBoss3 = true,
            DownedQueenBee = true,
            DownedMechBoss1 = true,
        };
        var hardContext = new TravelShopContext
        {
            Hardmode = true,
            DownedMartians = true,
            DownedMoonLord = true,
            DownedMechBoss1 = true,
            DownedMechBoss2 = true,
            DownedMechBoss3 = true,
        };
        foreach (int seed in Enumerable.Range(1, 400))
        {
            defaultSeen.UnionWith(TravelingMerchantShop.GenerateStock(seed, new TravelShopContext()));
            flagSeen.UnionWith(TravelingMerchantShop.GenerateStock(seed, flagContext));
            hardSeen.UnionWith(TravelingMerchantShop.GenerateStock(seed, hardContext));
        }

        var allSeen = new HashSet<string>(defaultSeen, StringComparer.Ordinal);
        allSeen.UnionWith(flagSeen);
        allSeen.UnionWith(hardSeen);
        foreach (var (id, _) in Batch)
        {
            AssertBool(allSeen.Contains(id))
                .OverrideFailureMessage($"Traveling merchant 400-seed sweep never generated {id}").IsTrue();
        }

        // Condition-gated stub items stay out of default stock and unlock with vanilla flags.
        foreach (string id in ConditionalDefaultAbsent)
        {
            AssertBool(!defaultSeen.Contains(id))
                .OverrideFailureMessage($"{id} must be absent from default Traveling Merchant stock").IsTrue();
        }
        AssertBool(flagSeen.Contains("Revolver")).OverrideFailureMessage("ShadowOrbSmashed should unlock Revolver").IsTrue();
        foreach (string paint in new[] { "PaintingAcorns", "PaintingColdSnap", "PaintingCursedSaint", "PaintingSnowfellas", "PaintingTheSeason" })
            AssertBool(flagSeen.Contains(paint)).OverrideFailureMessage($"DownedFrost should unlock {paint}").IsTrue();
        AssertBool(flagSeen.Contains("Code1")).OverrideFailureMessage("DownedBoss1 should unlock Code1").IsTrue();
        AssertBool(flagSeen.Contains("Code2")).OverrideFailureMessage("DownedMechBossAny should unlock Code2").IsTrue();
        AssertBool(flagSeen.Contains("SittingDucksFishingRod")).OverrideFailureMessage("DownedBoss3 should unlock SittingDucksFishingRod").IsTrue();
        AssertBool(flagSeen.Contains("ZapinatorGray")).OverrideFailureMessage("Boss/Queen Bee condition should unlock ZapinatorGray").IsTrue();
        AssertBool(!flagSeen.Contains("PulseBow")).OverrideFailureMessage("PulseBow requires Hardmode + all mechs").IsTrue();

        AssertBool(hardSeen.Contains("Gatligator")).OverrideFailureMessage("Hardmode should unlock Gatligator").IsTrue();
        AssertBool(hardSeen.Contains("ZapinatorOrange")).OverrideFailureMessage("Hardmode progression should unlock ZapinatorOrange").IsTrue();
        AssertBool(hardSeen.Contains("PulseBow")).OverrideFailureMessage("Hardmode + all mechs should unlock PulseBow").IsTrue();
        foreach (string paint in new[] { "PaintingCastleMarsberg", "PaintingMartiaLisa", "PaintingTheTruthIsUpThere" })
            AssertBool(hardSeen.Contains(paint)).OverrideFailureMessage($"Hardmode + DownedMartians should unlock {paint}").IsTrue();
        foreach (string paint in new[] { "MoonLordPainting", "MoonmanandCompany" })
            AssertBool(hardSeen.Contains(paint)).OverrideFailureMessage($"Hardmode + DownedMoonLord should unlock {paint}").IsTrue();
    }
}
