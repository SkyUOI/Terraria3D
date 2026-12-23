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
/// ITEM-STUB-TOWN-SHOP-DEFAULT-STOCK: verifies 61 remaining registered_stub items that are
/// default stock of 14 vanilla town shops (TownNpcSystem.Build*Stock with no world conditions),
/// including registration, ItemIcons/vanilla Item_*.png icons, localized names and buy prices.
/// Conditional shop branches are covered by the existing town-shop gdUnit suites.
/// </summary>
[TestSuite]
public partial class TownShopStockAuditTests
{
    private static readonly (string Shop, string[] Items)[] ShopExpectations =
    [
        ("Merchant", ["PiggyBank", "Rope", "Sickle"]),
        ("Dryad", ["Acorn", "GrassSeeds", "DirtRod", "PumpkinSeed"]),
        ("GoblinTinkerer", ["TinkerersWorkshop"]),
        ("Mechanic", [
            "Wrench", "WireCutter", "Lever", "RedPressurePlate", "GreenPressurePlate",
            "GrayPressurePlate", "BrownPressurePlate", "BluePressurePlate", "YellowPressurePlate",
            "ProjectilePressurePad", "BoosterTrack", "Actuator", "WirePipe", "EngineeringHelmet",
            "WireBulb",
        ]),
        ("Clothier", [
            "BlackThread", "PinkThread", "SummerHat", "PlumbersShirt", "PlumbersPants",
            "FamiliarShirt", "FamiliarPants", "FamiliarWig", "PlacePainting", "PaintingRPlace2023",
        ]),
        ("Wizard", ["Bell", "IceRod", "Harp", "SpellTome"]),
        ("Steampunker", ["SteampunkHat", "SteampunkShirt", "SteampunkPants"]),
        ("Golfer", ["GolfHat"]),
        ("PartyGirl", ["Confetti", "BubbleWand", "PartyHat", "SmokeBomb"]),
        ("Truffle", ["MySon"]),
        ("Pirate", ["PirateHat", "PirateShirt", "PiratePants"]),
        ("Princess", [
            "PrinceCape", "Princess64", "PaintingOfALass", "DarkSideHallow", "PrincessStyle",
            "SuspiciouslySparkly", "TerraBladeChronicles",
        ]),
        ("SantaClaus", ["SantaHat", "SantaShirt", "SantaPants"]),
        ("SkeletonMerchant", ["WoodenBoomerang", "BoneArrow"]),
    ];

    private static readonly (string Id, int IconId)[] Batch =
    [
        ("PiggyBank", 87), ("Rope", 965), ("Sickle", 1786),
        ("Acorn", 27), ("GrassSeeds", 62), ("DirtRod", 114), ("PumpkinSeed", 1828),
        ("TinkerersWorkshop", 398),
        ("Wrench", 509), ("WireCutter", 510), ("Lever", 513), ("RedPressurePlate", 529),
        ("GreenPressurePlate", 541), ("GrayPressurePlate", 542), ("BrownPressurePlate", 543),
        ("BluePressurePlate", 852), ("YellowPressurePlate", 853), ("ProjectilePressurePad", 3707),
        ("BoosterTrack", 2739), ("Actuator", 849), ("WirePipe", 3616), ("EngineeringHelmet", 3627),
        ("WireBulb", 3629),
        ("BlackThread", 254), ("PinkThread", 981), ("SummerHat", 242), ("PlumbersShirt", 245),
        ("PlumbersPants", 246), ("FamiliarShirt", 269), ("FamiliarPants", 270), ("FamiliarWig", 271),
        ("PlacePainting", 5308), ("PaintingRPlace2023", 5630),
        ("Bell", 507), ("IceRod", 496), ("Harp", 508), ("SpellTome", 531),
        ("SteampunkHat", 839), ("SteampunkShirt", 840), ("SteampunkPants", 841),
        ("GolfHat", 4135),
        ("Confetti", 1345), ("BubbleWand", 1450), ("PartyHat", 3732), ("SmokeBomb", 1168),
        ("MySon", 5231),
        ("PirateHat", 876), ("PirateShirt", 877), ("PiratePants", 878),
        ("PrinceCape", 5080), ("Princess64", 5085), ("PaintingOfALass", 5086),
        ("DarkSideHallow", 5087), ("PrincessStyle", 5310), ("SuspiciouslySparkly", 5222),
        ("TerraBladeChronicles", 5228),
        ("SantaHat", 588), ("SantaShirt", 589), ("SantaPants", 590),
        ("WoodenBoomerang", 284), ("BoneArrow", 3003),
    ];

    private static Dictionary<string, List<string>> DefaultStocks() => new()
    {
        ["Merchant"] = TownNpcSystem.BuildMerchantStock(null),
        ["Dryad"] = TownNpcSystem.BuildDryadStock(null),
        ["GoblinTinkerer"] = TownNpcSystem.BuildGoblinTinkererStock(null),
        ["Mechanic"] = TownNpcSystem.BuildMechanicStock(null),
        ["Clothier"] = TownNpcSystem.BuildClothierStock(null),
        ["Wizard"] = TownNpcSystem.BuildWizardStock(null),
        ["Steampunker"] = TownNpcSystem.BuildSteampunkerStock(null),
        ["Golfer"] = TownNpcSystem.BuildGolferStock(null),
        ["PartyGirl"] = TownNpcSystem.BuildPartyGirlStock(null),
        ["Truffle"] = TownNpcSystem.BuildTruffleStock(null),
        ["Pirate"] = TownNpcSystem.BuildPirateStock(null),
        ["Princess"] = TownNpcSystem.BuildPrincessStock(null),
        ["SantaClaus"] = TownNpcSystem.BuildSantaClausStock(null),
        ["SkeletonMerchant"] = TownNpcSystem.BuildSkeletonMerchantStock(null),
    };

    [TestCase]
    [RequireGodotRuntime]
    public void DefaultTownShopStockItemsHaveVerifiedSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        var stocks = DefaultStocks();
        var expectedIds = ShopExpectations.SelectMany(s => s.Items).ToHashSet(StringComparer.Ordinal);
        AssertInt(ShopExpectations.Length).IsEqual(14);
        AssertInt(ShopExpectations.Sum(s => s.Items.Length)).IsEqual(61);
        AssertInt(expectedIds.Count).IsEqual(61);
        AssertInt(Batch.Length).IsEqual(61);
        AssertInt(Batch.Select(b => b.Id).Distinct().Count()).IsEqual(61);

        foreach (var (shop, expected) in ShopExpectations)
        {
            AssertBool(stocks.ContainsKey(shop)).OverrideFailureMessage($"Missing default stock for {shop}").IsTrue();
            if (!stocks.TryGetValue(shop, out var stock)) continue;
            foreach (string id in expected)
            {
                AssertBool(stock.Contains(id))
                    .OverrideFailureMessage($"Default {shop} stock missing {id}").IsTrue();
            }
        }

        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            AssertBool(expectedIds.Contains(id))
                .OverrideFailureMessage($"Batch item {id} missing from shop expectations").IsTrue();
            AssertBool(Trade.BuyPrice(id) > 0).OverrideFailureMessage($"Shop item {id} has no buy price").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }
    }
}
