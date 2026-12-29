using System;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.8.5 alchemy herb rules (TileIDs 82 ImmatureHerbs / 83 MatureHerbs /
/// 84 BloomingHerbs). Seven styles are indexed by vanilla frameX / 18:
/// 0 Daybloom, 1 Moonglow, 2 Blinkroot, 3 Deathweed, 4 Waterleaf,
/// 5 Fireblossom, 6 Shiverthorn.
/// </summary>
public static class HerbRules
{
    public const int StyleCount = 7;
    public const int StageCount = 3;
    public const int ImmatureTileId = 82;
    public const int MatureTileId = 83;
    public const int BloomingTileId = 84;

    private static readonly string[] StyleNames =
    [
        "Daybloom", "Moonglow", "Blinkroot", "Deathweed", "Waterleaf", "Fireblossom", "Shiverthorn",
    ];

    private static readonly string[] SeedItems =
    [
        "DaybloomSeeds", "MoonglowSeeds", "BlinkrootSeeds", "DeathweedSeeds",
        "WaterleafSeeds", "FireblossomSeeds", "ShiverthornSeeds",
    ];

    private static readonly string[] StageSuffixes = ["Immature", "Mature", "Blooming"];

    // WorldGen.KillTile_MakeTileDust Main.tileAlch style -> DustID.
    private static readonly int[] DustIds = [3, 3, 7, 17, 289, 6, 224];

    /// <summary>Vanilla Main.dayTime, weather/event flags and clock mapped from project systems.</summary>
    public readonly record struct HerbEnvironment(
        bool DayTime,
        bool Raining,
        bool BloodMoon,
        int MoonPhase,
        double Minutes,
        int SurfaceY,
        bool Underworld)
    {
        public bool UndergroundAt(int y) => y < SurfaceY;
    }

    /// <summary>Full harvest roll result from WorldGen.KillTile_GetItemDrops case 83/84.</summary>
    public readonly record struct HerbHarvest(
        string? HerbItemId, int HerbCount, string? SeedItemId, int SeedCount);

    public static string StyleName(int style) =>
        style >= 0 && style < StyleCount ? StyleNames[style] : string.Empty;

    public static bool TryStyleForSeedItem(string? itemId, out int style)
    {
        style = Array.IndexOf(SeedItems, itemId ?? string.Empty);
        return style >= 0;
    }

    public static bool IsSeedItem(string? itemId) => TryStyleForSeedItem(itemId, out _);

    public static string SeedItemForStyle(int style) =>
        style >= 0 && style < StyleCount ? SeedItems[style] : string.Empty;

    public static string HerbItemForStyle(int style) =>
        style >= 0 && style < StyleCount ? StyleNames[style] : string.Empty;

    /// <summary>
    /// Vanilla WorldGen.PlaceAlch liquid placement gate. Styles 0..3 reject all liquid;
    /// Waterleaf (4) and Shiverthorn (6) allow water but not lava; Fireblossom (5) allows
    /// lava but not water. Honey/Shimmer are rejected for every style.
    /// </summary>
    public static bool IsLiquidAllowedForPlanting(int style, FluidType fluid) => fluid switch
    {
        FluidType.None => true,
        FluidType.Water => style is 4 or 6,
        FluidType.Lava => style == 5,
        _ => false,
    };

    /// <summary>
    /// Vanilla WorldGen.GrowAlch liquid survival: only Moonglow (1) and Waterleaf (4)
    /// survive water, and only Fireblossom (5) survives lava; all other liquid kills.
    /// </summary>
    public static bool IsLiquidSurvivableForGrowth(int style, FluidType fluid) => fluid switch
    {
        FluidType.None => true,
        FluidType.Water => style is 1 or 4,
        FluidType.Lava => style == 5,
        _ => false,
    };

    /// <summary>Block ID for a style/stage (e.g. DaybloomImmature / DaybloomMature / DaybloomBlooming).</summary>
    public static string BlockIdFor(int style, int stage)
    {
        if (style < 0 || style >= StyleCount || stage < 0 || stage >= StageCount)
            return string.Empty;
        return StyleNames[style] + StageSuffixes[stage];
    }

    public static bool TryParseBlockId(string? blockId, out int style, out int stage)
    {
        style = -1;
        stage = -1;
        if (string.IsNullOrEmpty(blockId)) return false;
        for (int s = 0; s < StyleCount; s++)
            for (int g = 0; g < StageCount; g++)
                if (blockId == StyleNames[s] + StageSuffixes[g])
                {
                    style = s;
                    stage = g;
                    return true;
                }
        return false;
    }

    public static int TileIdForStage(int stage) => stage switch
    {
        0 => ImmatureTileId,
        1 => MatureTileId,
        2 => BloomingTileId,
        _ => -1,
    };

    public static int DustIdForStyle(int style) =>
        style >= 0 && style < DustIds.Length ? DustIds[style] : 3;

    /// <summary>
    /// Vanilla WorldGen.PlaceAlch/CheckAlch ground support for each style. PlanterBox 380 and
    /// ClayPot 78 allow every herb style (LivingWood 78 is not a voxel terrain block here).
    /// </summary>
    public static bool IsSupportGroundAllowed(int style, string? groundBlockId, bool hasPlanterOrPot)
    {
        if (hasPlanterOrPot) return true;
        return style switch
        {
            0 => groundBlockId is "Grass" or "HallowedGrass" or "GolfGrass" or "GolfGrassHallowed",
            1 => groundBlockId == "JungleGrass",
            2 => groundBlockId is "Dirt" or "Mud",
            3 => groundBlockId is "CorruptGrass" or "CrimsonGrass" or
                "CorruptJungleGrass" or "CrimsonJungleGrass" or "Ebonstone" or "Crimstone",
            4 => groundBlockId is "Sand" or "Pearlsand",
            5 => groundBlockId is "AshBlock" or "AshGrass",
            6 => groundBlockId is "Snow" or "Ice" or "PurpleIceBlock" or "PinkIceBlock" or "RedIceBlock",
            _ => false,
        };
    }

    /// <summary>
    /// Vanilla WorldGen.IsAlchemyPlantHarvestable style/depth/time conditions.
    /// Fireblossom Main.time &gt; 40500 maps to DayCycle Minutes &gt; 945 and before 19:30 (1170).
    /// </summary>
    public static bool IsAlchemyPlantHarvestable(int style, in HerbEnvironment env, int cellY)
    {
        switch (style)
        {
            case 0:
                return env.DayTime;
            case 1:
                return !env.DayTime;
            case 3:
                return !env.DayTime && (env.BloodMoon || env.MoonPhase == 0);
            case 4:
                return env.Raining;
            case 5:
                return env.Minutes > 945.0 && env.Minutes < 1170.0 &&
                    (!env.Raining || env.UndergroundAt(cellY));
            default:
                return false;
        }
    }

    /// <summary>Vanilla WorldGen.IsHarvestableHerbWithSeed(type, style, y).</summary>
    public static bool IsHarvestableWithSeed(int stage, int style, in HerbEnvironment env, int cellY)
    {
        if (stage == 2) return true;
        if (stage != 1) return false;
        return IsAlchemyPlantHarvestable(style, env, cellY);
    }

    /// <summary>
    /// Vanilla WorldGen.GrowAlch state machine for one tile update. <paramref name="next"/>
    /// follows Main.rand.Next(min,max) exclusive-upper semantics and is injectable for tests.
    /// </summary>
    public static int AdvanceStage(int stage, int style, in HerbEnvironment env, int cellY,
        Func<int, int, int> next)
    {
        if (stage < 0 || stage >= StageCount || style < 0 || style >= StyleCount) return stage;
        if (stage == 0)
        {
            if (next(0, 50) == 0)
            {
                // frameX 108 (Shiverthorn) only advances on the universal roll half the time.
                if (style == 6)
                    return next(0, 2) == 0 ? 1 : 0;
                return 1;
            }
            if (env.DayTime && style == 0 && next(0, 50) == 0) return 1;
            if (!env.DayTime && style == 1 && next(0, 50) == 0) return 1;
            if (env.UndergroundAt(cellY) && style == 2 && next(0, 50) == 0) return 1;
            if (env.Raining && style == 4 && next(0, 50) == 0) return 1;
            if (env.Underworld && style == 5 && next(0, 50) == 0) return 1;
            return 0;
        }
        if (style == 2)
        {
            // frameX 36 branch: 2/3 of updates run Blinkroot bloom transitions.
            if (next(0, 3) == 0) return stage;
            if (stage == 1) return next(0, 2) == 0 ? 2 : 1;
            if (stage == 2 || next(0, 5) == 0) return 1;
            return stage;
        }
        if (style == 6 && stage == 1 && next(0, 30) == 0) return 2;
        return stage;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 83/84 herb/seeds drops.
    /// Staff of Regrowth / Axe of Regrowth always boosts herb 1..2 and seed 1..5;
    /// otherwise seed 1..3 only when the harvest-with-seed condition is met.
    /// </summary>
    public static HerbHarvest GetHarvest(int stage, int style, bool harvestableWithSeed,
        bool staffOfRegrowthBonus, Func<int, int, int> next)
    {
        if (stage <= 0 || style < 0 || style >= StyleCount) return default;
        string herb = HerbItemForStyle(style);
        string seed = SeedItemForStyle(style);
        int herbCount = 1;
        int seedCount = 0;
        if (staffOfRegrowthBonus)
        {
            herbCount = next(1, 3); // Main.rand.Next(1, 3) => 1..2
            seedCount = next(1, 6); // Main.rand.Next(1, 6) => 1..5
        }
        else if (harvestableWithSeed)
        {
            seedCount = next(1, 4); // Main.rand.Next(1, 4) => 1..3
        }
        return new HerbHarvest(herb, herbCount, seedCount > 0 ? seed : null, seedCount);
    }
}
