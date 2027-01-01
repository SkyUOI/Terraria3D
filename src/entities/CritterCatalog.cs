using System;
using System.Collections.Generic;
using System.Linq;

namespace Terraria3D.entities;

/// <summary>Vanilla critter sprite/catch-item metadata and simplified natural spawn conditions.</summary>
public readonly record struct CritterInfo(
    string ItemId,
    string TypeId,
    int Sheet,
    int Frames,
    int WidthPx,
    int HeightPx,
    bool Flies,
    string[] Biomes,
    DepthLayer[] Depths,
    bool NightOnly,
    bool DayOnly,
    int Weight = 10,
    bool Catchable = true,
    bool RainOnly = false,
    float MaxWindAbs = float.PositiveInfinity,
    string SpriteSheet = "",
    int SheetFrames = 0)
{
    public float WorldWidth => WidthPx * CritterCatalog.Pixel;
    public float WorldHeight => HeightPx * CritterCatalog.Pixel;

    public bool Matches(string biome, bool night, DepthLayer depth, bool raining = false, float windAbs = 0f)
    {
        if (!Biomes.Contains(biome) || !Depths.Contains(depth)) return false;
        if (NightOnly && !night) return false;
        if (DayOnly && night) return false;
        if (RainOnly && !raining) return false;
        if (windAbs >= MaxWindAbs) return false;
        return true;
    }
}

/// <summary>
/// ITEM-STUB-CRITTER-BUGNET-SOURCES + remaining critter NPCs: vanilla NPC
/// sheet/frame/size/catchItem data (NPC.cs DefaultToCapturedCritter and
/// Main.npcFrameCount). Spawn biome/time/depth/rain pools are a deterministic
/// 3D mapping of vanilla critter spawn zones, verified reachable in this world.
/// </summary>
public static class CritterCatalog
{
    public const float Pixel = Constants.BlockSize / 16f;
    /// <summary>Vanilla NPC.TooWindyForButterflies: Math.Abs(Main.windSpeedTarget) >= 0.4f.</summary>
    public const float TooWindyForButterfliesThreshold = 0.4f;

    /// <summary>Vanilla butterfly catch items 1994..2001 indexed by style ai[2] 1..8.</summary>
    public static readonly string[] ButterflyCatchItems =
    [
        "MonarchButterfly", "PurpleEmperorButterfly", "RedAdmiralButterfly", "UlyssesButterfly",
        "SulphurButterfly", "TreeNymphButterfly", "ZebraSwallowtailButterfly", "JuliaButterfly",
    ];

    public static string ButterflyCatchItemForStyle(int style) =>
        ButterflyCatchItems[Math.Clamp(style, 1, ButterflyCatchItems.Length) - 1];

    /// <summary>
    /// Vanilla NPC.AI_065_Butterflies ai[2] style roll: Main.rand.Next(100) mapped through
    /// the nested ternary (styles 1..8 with probabilities 25,2,6,15,22,1,19,10 percent).
    /// </summary>
    public static int ButterflyStyleForRoll(int roll)
    {
        int r = ((roll % 100) + 100) % 100;
        return r switch
        {
            0 => 6,
            < 3 => 2,
            < 9 => 3,
            < 19 => 8,
            < 34 => 4,
            < 53 => 7,
            < 75 => 5,
            _ => 1,
        };
    }

    private static CritterInfo C(string item, string type, int sheet, int frames, int w, int h,
        bool flies, string[] biomes, DepthLayer[] depths, bool night = false, bool day = false,
        int weight = 10, bool catchable = true, bool rainOnly = false,
        float maxWindAbs = float.PositiveInfinity, string spriteSheet = "", int sheetFrames = 0) =>
        new(item, type, sheet, frames, w, h, flies, biomes, depths, night, day, weight, catchable,
            rainOnly, maxWindAbs, spriteSheet, sheetFrames);

    private static readonly DepthLayer[] Surface = [DepthLayer.Surface];
    private static readonly DepthLayer[] SurfaceUnderground = [DepthLayer.Surface, DepthLayer.Underground];
    private static readonly DepthLayer[] SurfaceUndergroundCavern =
        [DepthLayer.Surface, DepthLayer.Underground, DepthLayer.Cavern];

    public static readonly CritterInfo[] All =
    [
        C("Goldfish", "Goldfish", 55, 6, 20, 18, false, ["Ocean", "Forest"], Surface, weight: 10),
        // Vanilla NPC.SpawnAnNPC: firefly spawns require !TooWindyForButterflies (windTarget < 0.4).
        C("Firefly", "Firefly", 355, 4, 10, 10, true, ["Forest", "Jungle"], Surface, night: true,
            weight: 12, maxWindAbs: TooWindyForButterfliesThreshold),
        C("Mouse", "Mouse", 300, 6, 14, 12, false,
            ["Forest", "Snow", "Desert", "Jungle", "Hallow", "Ocean"], SurfaceUndergroundCavern, weight: 8),
        C("LightningBug", "LightningBug", 358, 4, 12, 12, true, ["Hallow"], Surface, night: true,
            weight: 12, maxWindAbs: TooWindyForButterfliesThreshold),
        C("Snail", "Snail", 359, 6, 12, 12, false,
            ["Forest", "Jungle", "Snow", "Mushroom"], SurfaceUnderground, weight: 8),
        C("GlowingSnail", "GlowingSnail", 360, 6, 14, 14, false,
            ["Mushroom"], SurfaceUndergroundCavern, weight: 10),
        C("Bird", "Bird", 74, 5, 14, 14, true, ["Forest", "Snow", "Hallow"], Surface, day: true, weight: 10),
        C("Squirrel", "Squirrel", 299, 6, 18, 20, false, ["Forest"], Surface, day: true, weight: 10),
        C("Bunny", "Bunny", 46, 7, 18, 20, false, ["Forest"], Surface, day: true, weight: 12),
        C("Frog", "Frog", 361, 13, 12, 10, false, ["Forest", "Jungle"], Surface, weight: 10),
        C("Duck", "Duck", 362, 15, 22, 26, false, ["Forest", "Snow"], Surface, day: true, weight: 8),
        // Vanilla surface/snow critter pool picks 362/364 50/50; both are catch item Duck.
        C("Duck", "DuckWhite", 364, 15, 22, 26, false, ["Forest", "Snow"], Surface, day: true, weight: 8),
        C("Scorpion", "Scorpion", 367, 4, 26, 18, false, ["Desert"], Surface, weight: 10),
        C("Penguin", "Penguin", 148, 12, 16, 34, false, ["Snow"], Surface, weight: 10),
        // Vanilla snow critter pool spawns 148/149 50/50; both catch as Penguin (2205).
        C("Penguin", "PenguinBlack", 149, 12, 16, 34, false, ["Snow"], Surface, weight: 10),
        C("Grasshopper", "Grasshopper", 377, 2, 14, 10, false, ["Forest"], Surface, day: true, weight: 10),
        C("Grubby", "Grubby", 485, 4, 10, 4, false, ["Jungle"], SurfaceUndergroundCavern, weight: 8),
        C("Sluggy", "Sluggy", 486, 4, 10, 4, false, ["Jungle"], SurfaceUndergroundCavern, weight: 8),
        C("Buggy", "Buggy", 487, 4, 10, 4, false, ["Jungle", "Mushroom"], SurfaceUndergroundCavern, weight: 8),
        C("SquirrelRed", "SquirrelRed", 538, 6, 18, 20, false, ["Forest"], Surface, day: true, weight: 4),
        C("BlackDragonfly", "BlackDragonfly", 595, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("BlueDragonfly", "BlueDragonfly", 596, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("GreenDragonfly", "GreenDragonfly", 597, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("OrangeDragonfly", "OrangeDragonfly", 598, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("RedDragonfly", "RedDragonfly", 599, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("YellowDragonfly", "YellowDragonfly", 600, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("GoldDragonfly", "GoldDragonfly", 601, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 1, rainOnly: true, maxWindAbs: TooWindyForButterfliesThreshold),
        C("Seagull", "Seagull", 602, 15, 22, 26, false, ["Ocean"], Surface, day: true, weight: 10),
        C("Owl", "Owl", 611, 13, 18, 34, true, ["Forest", "Snow"], Surface, night: true, weight: 8),
        C("Turtle", "Turtle", 616, 14, 22, 20, false, ["Ocean"], Surface, day: true, weight: 8),
        C("TurtleJungle", "TurtleJungle", 617, 14, 22, 20, false, ["Jungle"], Surface, day: true, weight: 8),
        C("ScarletMacaw", "ScarletMacaw", 671, 6, 14, 14, true, ["Jungle"], Surface, day: true, weight: 6),
        C("BlueMacaw", "BlueMacaw", 672, 6, 14, 14, true, ["Jungle"], Surface, day: true, weight: 6),
        C("Toucan", "Toucan", 673, 6, 14, 14, true, ["Jungle"], Surface, day: true, weight: 6),
        C("YellowCockatiel", "YellowCockatiel", 674, 6, 14, 14, true, ["Desert"], Surface, day: true, weight: 6),
        C("GrayCockatiel", "GrayCockatiel", 675, 6, 14, 14, true, ["Desert"], Surface, day: true, weight: 6),
        // Remaining vanilla critters: rain-only Gold Goldfish walker, desert Grebe variant,
        // uncatchable ocean Dolphin/Sea Turtle and night Owl mimic, catchable Jungle Mystic Frog.
        C("GoldGoldfish", "GoldGoldfishWalker", 593, 6, 18, 20, false,
            ["Forest", "Snow", "Hallow"], Surface, weight: 1, rainOnly: true),
        C("Grebe", "Grebe", 608, 15, 22, 26, false, ["Desert"], Surface, day: true, weight: 8),
        C("", "Dolphin", 615, 5, 20, 18, false, ["Ocean"], Surface, weight: 6, catchable: false),
        C("", "SeaTurtle", 625, 12, 22, 20, false, ["Ocean"], Surface, weight: 5, catchable: false),
        C("Frog", "BoundTownSlimeYellow", 687, 13, 18, 20, false, ["Jungle"], Surface, weight: 1),
        C("", "OwlMimic", 689, 13, 18, 34, true, ["Forest", "Snow"], Surface,
            night: true, weight: 1, catchable: false),
    ];

    /// <summary>
    /// Vanilla alternate forms reached through NPC.FishTransformationDuringRain
    /// rather than natural critter pools: NPC 230 Goldfish Walker and NPC 592 Gold Goldfish.
    /// </summary>
    public static readonly CritterInfo[] AlternateForms =
    [
        C("Goldfish", "GoldfishWalker", 230, 6, 18, 20, false, ["Ocean", "Forest"], Surface, weight: 10),
        C("GoldGoldfish", "GoldGoldfish", 592, 6, 20, 18, false,
            ["Forest", "Snow", "Hallow"], Surface, weight: 1),
        // Vanilla AI_068 water-bird flight forms: Duck2(363)/DuckWhite2(365)/Seagull2(603)/
        // Grebe2(609) spawn when 362/364/602/608 fall fast or enter water and return to the
        // base form on landing after the 300-tick flight timer.
        C("MallardDuck", "Duck2", 363, 15, 28, 22, true, ["Forest", "Snow"], Surface,
            day: true, weight: 8),
        C("Duck", "DuckWhite2", 365, 15, 28, 22, true, ["Forest", "Snow"], Surface,
            day: true, weight: 8),
        C("Seagull", "Seagull2", 603, 15, 28, 22, true, ["Ocean"], Surface,
            day: true, weight: 10),
        C("Grebe", "Grebe2", 609, 15, 28, 22, true, ["Desert"], Surface,
            day: true, weight: 8),
        // Vanilla bird color variants rolled by AI_024 spawn branches (NPC.cs
        // 1888-1905/1958-1974/3141-3177: Next(4) 0=297 Blue Jay, 1=298 Cardinal,
        // default=74 Bird): catch items 2016 BlueJay / 2017 Cardinal.
        C("BlueJay", "BirdBlue", 297, 5, 14, 14, true, ["Forest", "Snow", "Hallow"], Surface,
            day: true, weight: 10),
        C("Cardinal", "BirdRed", 298, 5, 14, 14, true, ["Forest", "Snow", "Hallow"], Surface,
            day: true, weight: 10),
        // Vanilla golden critter alternate: NPC 442 GoldBird (AI_024, catch item 2889).
        C("GoldBird", "GoldBird", 442, 6, 14, 14, true, [], [],
            weight: 1),
        // Vanilla underground fairy critters NPC 583/584/585 (AI_112, catch items
        // 4068/4069/4070); natural spawn requires Mystic Log fairyLog event.
        C("FairyCritterPink", "FairyCritterPink", 583, 4, 18, 20, true, [], [],
            weight: 1),
        C("FairyCritterGreen", "FairyCritterGreen", 584, 4, 18, 20, true, [], [],
            weight: 1),
        C("FairyCritterBlue", "FairyCritterBlue", 585, 4, 18, 20, true, [], [],
            weight: 1),
        // Vanilla Aether critter: NPC 677 Shimmerfly (AI_064, catch item 5350).
        C("Shimmerfly", "Shimmerfly", 677, 4, 10, 10, true, [], [],
            weight: 1),
        // Vanilla Hallow critter: NPC 661 EmpressButterfly (AI_065, catch item 4961).
        C("EmpressButterfly", "EmpressButterfly", 661, 3, 10, 10, true, [], [],
            weight: 1),
        // Vanilla AI_066 ground worms/crawlers not in the natural pools.
        C("TruffleWorm", "TruffleWorm", 374, 4, 20, 10, false, [], [],
            weight: 1),
        C("EnchantedNightcrawler", "EnchantedNightcrawler", 484, 2, 10, 4,
            false, [], [], weight: 1),
        C("Maggot", "Maggot", 606, 2, 10, 4, false, [], [], weight: 1),
        // Vanilla AI_067 lava snail not in the natural pools.
        C("MagmaSnail", "MagmaSnail", 655, 6, 14, 14, false, [], [],
            weight: 1),
        // Vanilla aquatic AI_116/AI_118 critters not in the natural pools.
        C("WaterStrider", "WaterStrider", 612, 5, 10, 10, false, [], [],
            weight: 1),
        C("GoldWaterStrider", "GoldWaterStrider", 613, 5, 10, 10, false, [],
            [], weight: 1),
        C("Seahorse", "Seahorse", 626, 6, 16, 20, false, [], [], weight: 1),
        C("GoldSeahorse", "GoldSeahorse", 627, 6, 16, 20, false, [], [],
            weight: 1),
    ];

    /// <summary>
    /// WorldGen.KillTile_DropBait-only critters (Worm and gold variants plus
    /// HellButterfly/Lavafly). Kept out of All so natural ambient spawn pools,
    /// catalog counts and biome selection remain unchanged.
    /// </summary>
    internal static readonly CritterInfo[] BaitCritters =
    [
        C("Worm", "Worm", 357, 2, 10, 4, false, [], []),
        C("GoldWorm", "GoldWorm", 448, 2, 10, 4, false, [], []),
        C("GoldGrasshopper", "GoldGrasshopper", 446, 2, 14, 10, false, [], []),
        C("HellButterfly", "HellButterfly", 653, 3, 10, 10, true, [], []),
        C("Lavafly", "Lavafly", 654, 4, 10, 10, true, [], []),
    ];

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC windy-day grass branch (NPC 604 LadyBug / 605 GoldLadyBug):
    /// day, dry surface Forest/Hallow with TooWindyForButterflies (windTarget >= 0.4).
    /// Kept out of All like BaitCritters so natural calm-weather pools and the pinned
    /// 42-entry catalog counts stay unchanged; SpawnManager runs the windy branch.
    /// </summary>
    internal static readonly CritterInfo[] WindyCritters =
    [
        C("LadyBug", "LadyBug", 604, 8, 26, 20, true, ["Forest", "Hallow"], Surface,
            day: true, weight: 1),
        C("GoldLadyBug", "GoldLadyBug", 605, 8, 26, 20, true, ["Forest", "Hallow"], Surface,
            day: true, weight: 1),
    ];

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC calm daytime grass branch: day, dry surface Forest/Hallow
    /// with windTarget &lt; 0.4 spawns NPC 669 Stinkbug or NPC 356/Gold 444 Butterfly.
    /// Butterfly uses style 1 (Monarch, first 3 frames) from the 8-style NPC_356 sheet.
    /// Kept out of All so the pinned 42-entry calm catalog counts stay unchanged.
    /// </summary>
    internal static readonly CritterInfo[] CalmDayCritters =
    [
        // Full NPC_356 sheet has 8 styles x 3 frames (24 frames); each spawn selects a style.
        C("MonarchButterfly", "Butterfly", 356, 3, 24, 24, true, ["Forest", "Hallow"], Surface,
            day: true, weight: 1, sheetFrames: 24),
        C("GoldButterfly", "GoldButterfly", 444, 3, 24, 24, true, ["Forest", "Hallow"], Surface,
            day: true, weight: 1),
        C("Stinkbug", "Stinkbug", 669, 8, 26, 20, true, ["Forest", "Hallow"], Surface,
            day: true, weight: 1),
    ];

    /// <summary>
    /// Special water-bound critters not listed in the pinned 42-entry calm catalog:
    /// Pupfish (NPC 607, Desert/Oasis water, catch item 4373) and Pufferfish
    /// (NPC 688, Ocean water, catch item 5511). Both run vanilla AI_016 in
    /// AmbientCritter.Ai016.cs and can spawn from the generic biome pool.
    /// </summary>
    internal static readonly CritterInfo[] AquaticCritters =
    [
        C("Pupfish", "Pupfish", 607, 6, 20, 18, false, ["Desert"], Surface, weight: 2),
        C("Pufferfish", "Pufferfish", 688, 6, 32, 16, false, ["Ocean"], Surface, weight: 4),
    ];

    public static readonly string[] AllItemIds =
        [.. All.Where(c => !string.IsNullOrEmpty(c.ItemId)).Select(c => c.ItemId).Distinct(StringComparer.Ordinal)];

    private static readonly Dictionary<string, CritterInfo> ByType =
        All.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> AquaticByType =
        AquaticCritters.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> AlternateByType =
        AlternateForms.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> BaitByType =
        BaitCritters.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> WindyByType =
        WindyCritters.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> CalmDayByType =
        CalmDayCritters.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> ByItem = BuildByItem();

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC bird branch variant roll (NPC.cs 1888-1905,
    /// 1958-1974, 3141-3177): Main.rand.Next(4) -> 0 Blue Jay (297),
    /// 1 Cardinal (298), default Bird (74).
    /// </summary>
    public static string BirdVariantForRoll(int roll)
    {
        int r = ((roll % 4) + 4) % 4;
        return r switch
        {
            0 => "BirdBlue",
            1 => "BirdRed",
            _ => "Bird",
        };
    }

    /// <summary>
    /// Vanilla NPC.FishTransformationDuringRain:
    /// 55 Goldfish -> 230 GoldfishWalker when dry during rain, 230 -> 55 when wet;
    /// 592 GoldGoldfish -> 593 GoldGoldfishWalker when dry during rain, 593 -> 592 when wet.
    /// </summary>
    public static string? FishTransformationFor(string typeId, bool wet, bool raining) => typeId switch
    {
        "Goldfish" when !wet && raining => "GoldfishWalker",
        "GoldfishWalker" when wet => "Goldfish",
        "GoldGoldfish" when !wet && raining => "GoldGoldfishWalker",
        "GoldGoldfishWalker" when wet => "GoldGoldfish",
        _ => null,
    };

    /// <summary>
    /// Vanilla land/water bird transforms: 362 Duck -> 363 Duck2, 364 DuckWhite -> 365
    /// DuckWhite2, 602 Seagull -> 603 Seagull2 and 608 Grebe -> 609 Grebe2 when falling
    /// fast or wet; flight forms revert to their base form once dry/landed (AI_068).
    /// </summary>
    public static string? WaterBirdTransformationFor(string typeId, bool wet, bool falling) => typeId switch
    {
        "Duck" when wet || falling => "Duck2",
        "DuckWhite" when wet || falling => "DuckWhite2",
        "Seagull" when wet || falling => "Seagull2",
        "Grebe" when wet || falling => "Grebe2",
        "Duck2" when !wet => "Duck",
        "DuckWhite2" when !wet => "DuckWhite",
        "Seagull2" when !wet => "Seagull",
        "Grebe2" when !wet => "Grebe",
        _ => null,
    };

    private static Dictionary<string, CritterInfo> BuildByItem()
    {
        var byItem = new Dictionary<string, CritterInfo>(StringComparer.Ordinal);
        foreach (var info in All)
        {
            if (string.IsNullOrEmpty(info.ItemId)) continue;
            byItem.TryAdd(info.ItemId, info);
        }
        foreach (var info in WindyCritters)
        {
            if (string.IsNullOrEmpty(info.ItemId)) continue;
            byItem.TryAdd(info.ItemId, info);
        }
        foreach (var info in CalmDayCritters)
        {
            if (string.IsNullOrEmpty(info.ItemId)) continue;
            byItem.TryAdd(info.ItemId, info);
        }
        foreach (var info in AlternateForms)
        {
            if (string.IsNullOrEmpty(info.ItemId)) continue;
            byItem.TryAdd(info.ItemId, info);
        }
        foreach (var info in AquaticCritters)
        {
            if (string.IsNullOrEmpty(info.ItemId)) continue;
            byItem.TryAdd(info.ItemId, info);
        }
        if (byItem.TryGetValue("MonarchButterfly", out var butterflyInfo))
        {
            foreach (var butterflyItem in ButterflyCatchItems)
                byItem.TryAdd(butterflyItem, butterflyInfo);
        }
        return byItem;
    }

    public static bool TryGetByType(string? typeId, out CritterInfo info)
    {
        if (!string.IsNullOrEmpty(typeId) &&
            (ByType.TryGetValue(typeId, out info) || AlternateByType.TryGetValue(typeId, out info) ||
             BaitByType.TryGetValue(typeId, out info) || WindyByType.TryGetValue(typeId, out info) ||
             CalmDayByType.TryGetValue(typeId, out info) || AquaticByType.TryGetValue(typeId, out info)))
            return true;
        info = default;
        return false;
    }

    public static bool TryGetByItem(string? itemId, out CritterInfo info)
    {
        if (!string.IsNullOrEmpty(itemId) && ByItem.TryGetValue(itemId, out info)) return true;
        info = default;
        return false;
    }

    public static CritterInfo? PickNext(string biome, bool night, DepthLayer depth, Func<int, int> next,
        string? requiredType = null, bool raining = false, float windAbs = 0f,
        bool excludeFireFlies = false)
    {
        List<CritterInfo> pool = [];
        foreach (var info in All)
        {
            if (requiredType != null && info.TypeId != requiredType) continue;
            if (excludeFireFlies && info.TypeId is "Firefly" or "LightningBug") continue;
            if (info.Matches(biome, night, depth, raining, windAbs)) pool.Add(info);
        }
        foreach (var info in AquaticCritters)
        {
            if (requiredType != null && info.TypeId != requiredType) continue;
            if (info.Matches(biome, night, depth, raining, windAbs)) pool.Add(info);
        }
        if (pool.Count == 0) return null;
        int total = pool.Sum(c => Math.Max(1, c.Weight));
        int roll = next(Math.Max(1, total));
        foreach (var info in pool)
        {
            roll -= Math.Max(1, info.Weight);
            if (roll < 0) return info;
        }
        return pool[^1];
    }
}
