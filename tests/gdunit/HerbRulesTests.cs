using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// TASK-0026 pure coverage for vanilla alchemy herbs TileIDs 82/83/84:
/// style/seed/herb/stage mappings, PlaceAlch/CheckAlch support rules,
/// GrowAlch growth/ blooming state machine, harvest time/weather/depth conditions,
/// seed drops and Staff of Regrowth bonus.
/// </summary>
[TestSuite]
public partial class HerbRulesTests
{
    private static HerbRules.HerbEnvironment Env(
        bool day = true, bool rain = false, bool blood = false, int moon = 4,
        double minutes = 600, int surfaceY = 50, bool underworld = false) =>
        new(day, rain, blood, moon, minutes, surfaceY, underworld);

    private static System.Func<int, int, int> Rolls(params int[] values)
    {
        int index = 0;
        return (min, max) =>
        {
            int offset = index < values.Length ? values[index++] : max - min - 1;
            return min + ((offset % (max - min)) + (max - min)) % (max - min);
        };
    }

    [TestCase]
    public void StylesSeedsStagesAndSupportMatchVanillaPlaceAlch()
    {
        string[] herbs =
        [
            "Daybloom", "Moonglow", "Blinkroot", "Deathweed",
            "Waterleaf", "Fireblossom", "Shiverthorn",
        ];
        string[] seeds =
        [
            "DaybloomSeeds", "MoonglowSeeds", "BlinkrootSeeds", "DeathweedSeeds",
            "WaterleafSeeds", "FireblossomSeeds", "ShiverthornSeeds",
        ];
        AssertInt(HerbRules.StyleCount).IsEqual(7);
        AssertInt(HerbRules.StageCount).IsEqual(3);
        AssertInt(HerbRules.ImmatureTileId).IsEqual(82);
        AssertInt(HerbRules.MatureTileId).IsEqual(83);
        AssertInt(HerbRules.BloomingTileId).IsEqual(84);

        for (int style = 0; style < 7; style++)
        {
            AssertString(HerbRules.HerbItemForStyle(style)).IsEqual(herbs[style]);
            AssertString(HerbRules.SeedItemForStyle(style)).IsEqual(seeds[style]);
            AssertBool(HerbRules.TryStyleForSeedItem(seeds[style], out int parsedStyle)).IsTrue();
            AssertInt(parsedStyle).IsEqual(style);
            AssertBool(HerbRules.IsSeedItem(seeds[style])).IsTrue();
            AssertInt(HerbRules.DustIdForStyle(style)).IsEqual(
                new[] { 3, 3, 7, 17, 289, 6, 224 }[style]);
            for (int stage = 0; stage < 3; stage++)
            {
                string id = HerbRules.BlockIdFor(style, stage);
                AssertString(id).IsEqual($"{herbs[style]}{new[] { "Immature", "Mature", "Blooming" }[stage]}");
                AssertBool(HerbRules.TryParseBlockId(id, out int s, out int g)).IsTrue();
                AssertInt(s).IsEqual(style);
                AssertInt(g).IsEqual(stage);
                AssertInt(HerbRules.TileIdForStage(stage)).IsEqual(82 + stage);
            }
        }
        AssertBool(HerbRules.IsSeedItem("Daybloom")).IsFalse();
        AssertBool(HerbRules.TryParseBlockId("Grass", out _, out _)).IsFalse();

        // PlaceAlch/CheckAlch ground restrictions (LivingWood/PlanterBox 78 -> 380 handled separately).
        AssertBool(HerbRules.IsSupportGroundAllowed(0, "Grass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(0, "HallowedGrass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(0, "Dirt", false)).IsFalse();
        AssertBool(HerbRules.IsSupportGroundAllowed(1, "JungleGrass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(1, "Mud", false)).IsFalse();
        AssertBool(HerbRules.IsSupportGroundAllowed(2, "Dirt", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(2, "Mud", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(2, "Grass", false)).IsFalse();
        AssertBool(HerbRules.IsSupportGroundAllowed(3, "CorruptGrass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(3, "CrimsonGrass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(3, "Ebonstone", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(3, "Crimstone", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(3, "Dirt", false)).IsFalse();
        AssertBool(HerbRules.IsSupportGroundAllowed(4, "Sand", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(4, "Pearlsand", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(4, "EbonsandBlock", false)).IsFalse();
        AssertBool(HerbRules.IsSupportGroundAllowed(5, "AshBlock", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(5, "AshGrass", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(5, "Stone", false)).IsFalse();
        AssertBool(HerbRules.IsSupportGroundAllowed(6, "Snow", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(6, "Ice", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(6, "PurpleIceBlock", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(6, "PinkIceBlock", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(6, "RedIceBlock", false)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(0, "Stone", true)).IsTrue();
        AssertBool(HerbRules.IsSupportGroundAllowed(5, "Dirt", true)).IsTrue();

        // PlaceAlch liquid gates and GrowAlch liquid survival.
        for (int style = 0; style < 7; style++)
            AssertBool(HerbRules.IsLiquidAllowedForPlanting(style, FluidType.None)).IsTrue();
        for (int style = 0; style < 7; style++)
        {
            bool plantWater = style is 4 or 6;
            bool plantLava = style == 5;
            AssertBool(HerbRules.IsLiquidAllowedForPlanting(style, FluidType.Water)).IsEqual(plantWater);
            AssertBool(HerbRules.IsLiquidAllowedForPlanting(style, FluidType.Lava)).IsEqual(plantLava);
            AssertBool(HerbRules.IsLiquidAllowedForPlanting(style, FluidType.Honey)).IsFalse();
            AssertBool(HerbRules.IsLiquidAllowedForPlanting(style, FluidType.Shimmer)).IsFalse();
            AssertBool(HerbRules.IsLiquidSurvivableForGrowth(style, FluidType.Water)).IsEqual(style is 1 or 4);
            AssertBool(HerbRules.IsLiquidSurvivableForGrowth(style, FluidType.Lava)).IsEqual(style == 5);
            AssertBool(HerbRules.IsLiquidSurvivableForGrowth(style, FluidType.Honey)).IsFalse();
        }
    }

    [TestCase]
    public void HarvestConditionsDropsAndStaffBonusMatchVanilla()
    {
        // IsAlchemyPlantHarvestable conditions.
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(0, Env(day: true), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(0, Env(day: false), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(1, Env(day: false), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(1, Env(day: true), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(2, Env(), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(3, Env(day: false, blood: true), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(3, Env(day: false, moon: 0), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(3, Env(day: false, moon: 1), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(3, Env(day: true, blood: true), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(4, Env(rain: true), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(4, Env(rain: false), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(5, Env(minutes: 946), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(5, Env(minutes: 945), 40)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(5, Env(minutes: 1170), 40)).IsFalse();
        // Rain blocks Fireblossom unless underground (cell Y below world surface Y).
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(5, Env(rain: true, minutes: 1000, surfaceY: 50), 60)).IsFalse();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(5, Env(rain: true, minutes: 1000, surfaceY: 50), 40)).IsTrue();
        AssertBool(HerbRules.IsAlchemyPlantHarvestable(6, Env(day: true), 40)).IsFalse();

        // IsHarvestableHerbWithSeed: stage 84 always, 83 conditional, 82 never.
        AssertBool(HerbRules.IsHarvestableWithSeed(0, 0, Env(day: true), 40)).IsFalse();
        AssertBool(HerbRules.IsHarvestableWithSeed(1, 0, Env(day: true), 40)).IsTrue();
        AssertBool(HerbRules.IsHarvestableWithSeed(1, 0, Env(day: false), 40)).IsFalse();
        AssertBool(HerbRules.IsHarvestableWithSeed(2, 0, Env(day: false), 40)).IsTrue();
        AssertBool(HerbRules.IsHarvestableWithSeed(2, 2, Env(day: true), 40)).IsTrue();
        AssertBool(HerbRules.IsHarvestableWithSeed(1, 2, Env(day: true), 40)).IsFalse();
        AssertBool(HerbRules.IsHarvestableWithSeed(1, 6, Env(day: true), 40)).IsFalse();
        AssertBool(HerbRules.IsHarvestableWithSeed(2, 6, Env(day: true), 40)).IsTrue();

        // Drops and stack ranges.
        var none = HerbRules.GetHarvest(0, 0, false, true, Rolls(1, 5));
        AssertBool(string.IsNullOrEmpty(none.HerbItemId)).IsTrue();
        AssertInt(none.HerbCount).IsEqual(0);
        AssertInt(none.SeedCount).IsEqual(0);

        var normal = HerbRules.GetHarvest(1, 5, true, false, Rolls(2, 5));
        AssertString(normal.HerbItemId).IsEqual("Fireblossom");
        AssertInt(normal.HerbCount).IsEqual(1);
        AssertString(normal.SeedItemId).IsEqual("FireblossomSeeds");
        AssertInt(normal.SeedCount).IsEqual(3);

        var noSeeds = HerbRules.GetHarvest(1, 6, false, false, Rolls(1, 5));
        AssertString(noSeeds.HerbItemId).IsEqual("Shiverthorn");
        AssertInt(noSeeds.HerbCount).IsEqual(1);
        AssertBool(string.IsNullOrEmpty(noSeeds.SeedItemId)).IsTrue();
        AssertInt(noSeeds.SeedCount).IsEqual(0);

        var staff = HerbRules.GetHarvest(1, 6, false, true, Rolls(1, 4));
        AssertString(staff.HerbItemId).IsEqual("Shiverthorn");
        AssertInt(staff.HerbCount).IsEqual(2);
        AssertString(staff.SeedItemId).IsEqual("ShiverthornSeeds");
        AssertInt(staff.SeedCount).IsEqual(5);
    }

    [TestCase]
    public void GrowAlchStateMachineMatchesVanilla()
    {
        // Universal 1/50 advance to Mature (83).
        AssertInt(HerbRules.AdvanceStage(0, 0, Env(day: false), 40, Rolls(0))).IsEqual(1);
        // Shiverthorn universal roll requires an extra 1/2 roll.
        AssertInt(HerbRules.AdvanceStage(0, 6, Env(), 40, Rolls(0, 1))).IsEqual(0);
        AssertInt(HerbRules.AdvanceStage(0, 6, Env(), 40, Rolls(0, 0))).IsEqual(1);
        // Daybloom day acceleration after universal failure.
        AssertInt(HerbRules.AdvanceStage(0, 0, Env(day: true), 40, Rolls(1, 0))).IsEqual(1);
        AssertInt(HerbRules.AdvanceStage(0, 0, Env(day: false), 40, Rolls(1, 0))).IsEqual(0);
        // Moonglow night acceleration.
        AssertInt(HerbRules.AdvanceStage(0, 1, Env(day: false), 40, Rolls(1, 0))).IsEqual(1);
        AssertInt(HerbRules.AdvanceStage(0, 1, Env(day: true), 40, Rolls(1, 0))).IsEqual(0);
        // Blinkroot underground acceleration (cell below world surface).
        AssertInt(HerbRules.AdvanceStage(0, 2, Env(surfaceY: 50), 40, Rolls(1, 0))).IsEqual(1);
        AssertInt(HerbRules.AdvanceStage(0, 2, Env(surfaceY: 50), 60, Rolls(1, 0))).IsEqual(0);
        // Waterleaf rain acceleration.
        AssertInt(HerbRules.AdvanceStage(0, 4, Env(rain: true), 40, Rolls(1, 0))).IsEqual(1);
        AssertInt(HerbRules.AdvanceStage(0, 4, Env(rain: false), 40, Rolls(1, 0))).IsEqual(0);
        // Fireblossom Underworld acceleration.
        AssertInt(HerbRules.AdvanceStage(0, 5, Env(underworld: true), 40, Rolls(1, 0))).IsEqual(1);
        AssertInt(HerbRules.AdvanceStage(0, 5, Env(underworld: false), 40, Rolls(1, 0))).IsEqual(0);
        // Deathweed has no extra time/weather branch.
        AssertInt(HerbRules.AdvanceStage(0, 3, Env(day: false, blood: true), 40, Rolls(1, 0))).IsEqual(0);

        // Blinkroot frameX 36 branch: Next(3)==0 skips update entirely.
        AssertInt(HerbRules.AdvanceStage(1, 2, Env(), 40, Rolls(0))).IsEqual(1);
        // Next(3)!=0: Mature -> Blooming on Next(2)==0, otherwise stays.
        AssertInt(HerbRules.AdvanceStage(1, 2, Env(), 40, Rolls(1, 0))).IsEqual(2);
        AssertInt(HerbRules.AdvanceStage(1, 2, Env(), 40, Rolls(1, 1))).IsEqual(1);
        // Blooming -> Mature always once Next(3)!=0; other stages use Next(5)==0.
        AssertInt(HerbRules.AdvanceStage(2, 2, Env(), 40, Rolls(1))).IsEqual(1);
        // Shiverthorn frameX 108: Mature -> Blooming 1/30.
        AssertInt(HerbRules.AdvanceStage(1, 6, Env(), 40, Rolls(0))).IsEqual(2);
        AssertInt(HerbRules.AdvanceStage(1, 6, Env(), 40, Rolls(1))).IsEqual(1);
        // Other styles' Mature/Blooming stages do not change in GrowAlch.
        AssertInt(HerbRules.AdvanceStage(1, 0, Env(), 40, Rolls(0))).IsEqual(1);
        AssertInt(HerbRules.AdvanceStage(2, 0, Env(), 40, Rolls(0))).IsEqual(2);

        // Herb dust ids are style-specific (Day/Moon 3, Blink 7, Death 17, Water 289, Fire 6, Shiver 224).
        AssertInt(MiningDust.GetDustId(83, "DaybloomMature", style: 0)).IsEqual(3);
        AssertInt(MiningDust.GetDustId(83, "MoonglowMature", style: 1)).IsEqual(3);
        AssertInt(MiningDust.GetDustId(83, "BlinkrootMature", style: 2)).IsEqual(7);
        AssertInt(MiningDust.GetDustId(84, "DeathweedBlooming", style: 3)).IsEqual(17);
        AssertInt(MiningDust.GetDustId(82, "WaterleafImmature", style: 4)).IsEqual(289);
        AssertInt(MiningDust.GetDustId(84, "FireblossomBlooming", style: 5)).IsEqual(6);
        AssertInt(MiningDust.GetDustId(83, "ShiverthornMature", style: 6)).IsEqual(224);
    }
}
