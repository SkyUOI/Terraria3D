using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Regression for COM-TOWN-TRAVELLINGMERCHANT-DYNAMIC-SHOP-BATCH:
/// vanilla Chest.SetupTravelShop deterministic stock, condition-gated items, paired extras
/// (2260/5680/4555/4321/4323/5390/4666/3637), rarity minimums in Hardmode, painting roll
/// and the Shop(368, 19) Palworld armor bonus item registrations.
/// </summary>
[TestSuite]
public partial class TravelingMerchantTests
{
    private static readonly HashSet<string> PaintingPool = new(StringComparer.Ordinal)
    {
        "PaintingWilson", "PaintingWillow", "PaintingWolfgang", "PaintingWendy",
        "MoonLordPainting", "PaintingCastleMarsberg", "PaintingMartiaLisa", "PaintingTheTruthIsUpThere",
        "PaintingAcorns", "PaintingColdSnap", "PaintingCursedSaint", "PaintingSnowfellas", "PaintingTheSeason",
        "MoonmanandCompany", "StickmanVsTerrTerr", "PaintingGermanZenith", "PaintingGermanBeer",
        "KargohsSummon", "BennyWarhol", "Duality", "HoplitePizza", "ParsecPals",
        "DoNotEattheVileMushroom", "SunshineofIsrapony", "HeroesFromAnotherWorld", "YuumaTheBlueTiger", "CozyWindow",
    };

    private static List<string> Gen(int seed, bool hardmode = false, bool expert = false, bool peddler = false) =>
        TravelingMerchantShop.GenerateStock(seed, new TravelShopContext
        {
            Hardmode = hardmode,
            ExpertMode = expert,
            PeddlersSatchelUsed = peddler,
        });

    private static List<string> GenWith(int seed, TravelShopContext context) =>
        TravelingMerchantShop.GenerateStock(seed, context);

    private static void AssertStock(IReadOnlyList<string> actual, string[] expected, string label)
    {
        AssertInt(actual.Count).OverrideFailureMessage($"{label}: count").IsEqual(expected.Length);
        for (int i = 0; i < Math.Min(actual.Count, expected.Length); i++)
            AssertBool(actual[i] == expected[i])
                .OverrideFailureMessage($"{label}: slot {i} expected {expected[i]}, got {actual[i]}")
                .IsTrue();
    }

    [TestCase]
    public void SeededTravelStockMatchesVanillaAlgorithm()
    {
        AssertStock(Gen(777), new[]
        {
            "SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer", "KargohsSummon",
        }, "seed 777 default");

        // Hardmode guarantees the first base item comes from the minimumRarity=2 pool.
        AssertStock(Gen(777, hardmode: true), new[]
        {
            "CrimsonCloak", "BirdieRattle", "DynastyWood", "RedDynastyShingles", "BlueDynastyShingles",
            "Stopwatch", "StickmanVsTerrTerr",
        }, "seed 777 hardmode with DynastyWood shingles pair");

        AssertStock(Gen(777, expert: true), new[]
        {
            "SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer",
            "BlueEgg", "HeroesFromAnotherWorld",
        }, "seed 777 expert extra slot");

        AssertStock(Gen(777, peddler: true), new[]
        {
            "SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer",
            "BlueEgg", "HeroesFromAnotherWorld",
        }, "seed 777 Peddler's Satchel extra slot");

        // PrettyPinkRibbon -> skirt/pants, LincolnsHood -> hoodie/pants, skin roll.
        AssertStock(Gen(12345), new[]
        {
            "Sake", "DiamondRing", "PrettyPinkRibbon", "PrettyPinkDressSkirt", "PrettyPinkDressPants",
            "LincolnsHood", "LincolnsHoodie", "LincolnsPants", "WaterGun", "TigerSkin", "SunshineofIsrapony",
        }, "seed 12345 paired costume extras");

        AssertStock(Gen(42, hardmode: true), new[]
        {
            "BambooLeaf", "GoblorcEar", "TeamBlockPink", "TeamBlockPinkPlatform", "DiamondRing",
            "YuumaTheBlueTiger",
        }, "seed 42 hardmode team block roll");

        // Deterministic repeat.
        AssertStock(Gen(12345), Gen(12345).ToArray(), "seed 12345 deterministic repeat");
    }

    [TestCase]
    public void AllGeneratedTravelStockIsRegisteredPricedAndPaired()
    {
        ModLoader.Initialize();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var pairBlocks = new HashSet<string>(StringComparer.Ordinal)
        {
            "TeamBlockWhite", "TeamBlockRed", "TeamBlockBlue", "TeamBlockGreen", "TeamBlockYellow", "TeamBlockPink",
        };
        var pairPlatforms = new HashSet<string>(StringComparer.Ordinal)
        {
            "TeamBlockWhitePlatform", "TeamBlockRedPlatform", "TeamBlockBluePlatform",
            "TeamBlockGreenPlatform", "TeamBlockYellowPlatform", "TeamBlockPinkPlatform",
        };
        var pairHeads = new Dictionary<string, string[]>
        {
            ["DynastyWood"] = ["RedDynastyShingles", "BlueDynastyShingles"],
            ["LilacDuskHead"] = ["LilacDuskBody", "LilacDuskLegs"],
            ["ChefHat"] = ["ChefShirt", "ChefPants"],
            ["GameMasterShirt"] = ["GameMasterPants"],
            ["StarPrincessCrown"] = ["StarPrincessDress", "CelestialWand"],
            ["LincolnsHood"] = ["LincolnsHoodie", "LincolnsPants"],
            ["PrettyPinkRibbon"] = ["PrettyPinkDressSkirt", "PrettyPinkDressPants"],
        };
        foreach (int seed in Enumerable.Range(1, 120))
        {
            foreach (var stock in new[]
            {
                Gen(seed), Gen(seed, hardmode: true), Gen(seed, expert: true), Gen(seed, peddler: true),
            })
            {
                AssertInt(stock.Count).OverrideFailureMessage($"seed {seed}: stock count {stock.Count}")
                    .IsEqual(stock.Distinct().Count());
                AssertBool(stock.Count >= 5).OverrideFailureMessage($"seed {seed}: stock too small").IsTrue();
                AssertInt(stock.Count(PaintingPool.Contains))
                    .OverrideFailureMessage($"seed {seed}: expected exactly one painting").IsEqual(1);
                foreach (string id in stock)
                {
                    names.Add(id);
                    AssertBool(ModLoader.Content.Items.ContainsKey(id))
                        .OverrideFailureMessage($"Unregistered travel shop item {id}").IsTrue();
                    AssertBool(Trade.BuyPrice(id) > 0)
                        .OverrideFailureMessage($"Unpriced travel shop item {id}").IsTrue();
                }
                foreach (var (head, extras) in pairHeads)
                {
                    int at = stock.IndexOf(head);
                    if (at < 0) continue;
                    for (int i = 0; i < extras.Length; i++)
                        AssertBool(at + 1 + i < stock.Count && stock[at + 1 + i] == extras[i])
                            .OverrideFailureMessage($"seed {seed}: {head} missing paired {extras[i]}")
                            .IsTrue();
                }
                for (int i = 0; i < stock.Count; i++)
                {
                    if (!pairBlocks.Contains(stock[i])) continue;
                    AssertBool(i + 1 < stock.Count && pairPlatforms.Contains(stock[i + 1]))
                        .OverrideFailureMessage($"seed {seed}: {stock[i]} missing paired team platform").IsTrue();
                }
            }
        }
        AssertBool(names.Count > 40).OverrideFailureMessage("Travel shop seed sweep should cover many items").IsTrue();

        foreach (string id in TravelingMerchantShop.PalworldBonusCarriedItems
                     .Concat(TravelingMerchantShop.PalworldBonusStock))
        {
            AssertBool(ModLoader.Content.Items.ContainsKey(id))
                .OverrideFailureMessage($"Missing Palworld case-19 item {id}").IsTrue();
        }
        foreach (string id in TravelingMerchantShop.PalworldBonusStock)
        {
            AssertBool(Trade.BuyPrice(id) > 0)
                .OverrideFailureMessage($"Unpriced Palworld case-19 shop item {id}").IsTrue();
        }
    }

    [TestCase]
    public void ConditionalTravelStockFollowsVanillaFlags()
    {
        var defaultSeen = new HashSet<string>();
        var shadowSeen = new HashSet<string>();
        var frostSeen = new HashSet<string>();
        var martianSeen = new HashSet<string>();
        var moonSeen = new HashSet<string>();
        var mechSeen = new HashSet<string>();
        var boss1Seen = new HashSet<string>();
        var boss3Seen = new HashSet<string>();
        var queenSeen = new HashSet<string>();
        var hardSeen = new HashSet<string>();
        foreach (int seed in Enumerable.Range(1, 400))
        {
            defaultSeen.UnionWith(Gen(seed));
            shadowSeen.UnionWith(GenWith(seed, new TravelShopContext { ShadowOrbSmashed = true }));
            frostSeen.UnionWith(GenWith(seed, new TravelShopContext { DownedFrost = true }));
            martianSeen.UnionWith(GenWith(seed, new TravelShopContext { Hardmode = true, DownedMartians = true }));
            moonSeen.UnionWith(GenWith(seed, new TravelShopContext { Hardmode = true, DownedMoonLord = true }));
            mechSeen.UnionWith(GenWith(seed, new TravelShopContext
            {
                Hardmode = true,
                DownedMechBoss1 = true,
                DownedMechBoss2 = true,
                DownedMechBoss3 = true,
            }));
            boss1Seen.UnionWith(GenWith(seed, new TravelShopContext { DownedBoss1 = true }));
            boss3Seen.UnionWith(GenWith(seed, new TravelShopContext { DownedBoss3 = true }));
            queenSeen.UnionWith(GenWith(seed, new TravelShopContext { DownedQueenBee = true }));
            hardSeen.UnionWith(Gen(seed, hardmode: true));
        }

        AssertBool(!defaultSeen.Contains("Revolver")).OverrideFailureMessage("Revolver requires shadowOrbSmashed").IsTrue();
        AssertBool(shadowSeen.Contains("Revolver")).OverrideFailureMessage("shadowOrbSmashed should unlock Revolver").IsTrue();

        AssertBool(!defaultSeen.Contains("PaintingAcorns")).OverrideFailureMessage("Frost paintings require downedFrost").IsTrue();
        AssertBool(frostSeen.Contains("PaintingAcorns")).OverrideFailureMessage("downedFrost should unlock Frost paintings").IsTrue();

        AssertBool(!defaultSeen.Contains("PaintingCastleMarsberg")).OverrideFailureMessage("Martian paintings require hardmode+downedMartians").IsTrue();
        AssertBool(martianSeen.Contains("PaintingCastleMarsberg")).OverrideFailureMessage("downedMartians should unlock Martian paintings").IsTrue();

        AssertBool(!defaultSeen.Contains("MoonLordPainting")).OverrideFailureMessage("Moon Lord paintings require hardmode+downedMoonLord").IsTrue();
        AssertBool(moonSeen.Contains("MoonLordPainting")).OverrideFailureMessage("downedMoonLord should unlock Moon Lord paintings").IsTrue();

        AssertBool(!defaultSeen.Contains("PulseBow")).OverrideFailureMessage("PulseBow requires hardmode+all mechs").IsTrue();
        AssertBool(mechSeen.Contains("PulseBow")).OverrideFailureMessage("All mechs should unlock PulseBow").IsTrue();

        AssertBool(!defaultSeen.Contains("Code1")).OverrideFailureMessage("Code1 requires downedBoss1").IsTrue();
        AssertBool(boss1Seen.Contains("Code1")).OverrideFailureMessage("downedBoss1 should unlock Code1").IsTrue();

        AssertBool(!defaultSeen.Contains("SittingDucksFishingRod")).OverrideFailureMessage("Sitting Ducks Rod requires downedBoss3").IsTrue();
        AssertBool(boss3Seen.Contains("SittingDucksFishingRod")).OverrideFailureMessage("downedBoss3 should unlock Sitting Ducks Rod").IsTrue();

        AssertBool(!defaultSeen.Contains("ZapinatorGray")).OverrideFailureMessage("ZapinatorGray requires a downed boss or Queen Bee").IsTrue();
        AssertBool(queenSeen.Contains("ZapinatorGray")).OverrideFailureMessage("downedQueenBee should unlock ZapinatorGray").IsTrue();

        AssertBool(!defaultSeen.Contains("Gatligator")).OverrideFailureMessage("Gatligator requires hardmode").IsTrue();
        AssertBool(hardSeen.Contains("Gatligator")).OverrideFailureMessage("Hardmode should unlock Gatligator").IsTrue();
        AssertBool(!defaultSeen.Contains("ZapinatorOrange")).OverrideFailureMessage("ZapinatorOrange requires hardmode progression").IsTrue();
        AssertBool(hardSeen.Contains("ZapinatorOrange")).OverrideFailureMessage("Hardmode should unlock ZapinatorOrange").IsTrue();

        // Tenth Anniversary adds two extra base slots when not For the Worthy.
        int normalCount = Gen(777).Count;
        int anniversaryCount = GenWith(777, new TravelShopContext { TenthAnniversaryWorld = true }).Count;
        AssertBool(anniversaryCount >= normalCount + 2)
            .OverrideFailureMessage($"Tenth Anniversary should add two slots ({normalCount} -> {anniversaryCount})").IsTrue();
    }
}
