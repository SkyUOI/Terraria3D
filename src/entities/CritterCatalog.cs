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
    int Weight = 10)
{
    public float WorldWidth => WidthPx * CritterCatalog.Pixel;
    public float WorldHeight => HeightPx * CritterCatalog.Pixel;

    public bool Matches(string biome, bool night, DepthLayer depth)
    {
        if (!Biomes.Contains(biome) || !Depths.Contains(depth)) return false;
        if (NightOnly && !night) return false;
        if (DayOnly && night) return false;
        return true;
    }
}

/// <summary>
/// ITEM-STUB-CRITTER-BUGNET-SOURCES: vanilla NPC sheet/frame/size/catchItem data
/// for the 34 remaining critter item IDs (NPC.cs DefaultToCapturedCritter and
/// Main.npcFrameCount). Spawn biome/time/depth pools are a deterministic 3D
/// mapping of vanilla critter spawn zones, verified reachable in this world.
/// </summary>
public static class CritterCatalog
{
    public const float Pixel = Constants.BlockSize / 16f;

    private static CritterInfo C(string item, string type, int sheet, int frames, int w, int h,
        bool flies, string[] biomes, DepthLayer[] depths, bool night = false, bool day = false, int weight = 10) =>
        new(item, type, sheet, frames, w, h, flies, biomes, depths, night, day, weight);

    private static readonly DepthLayer[] Surface = [DepthLayer.Surface];
    private static readonly DepthLayer[] SurfaceUnderground = [DepthLayer.Surface, DepthLayer.Underground];
    private static readonly DepthLayer[] SurfaceUndergroundCavern =
        [DepthLayer.Surface, DepthLayer.Underground, DepthLayer.Cavern];

    public static readonly CritterInfo[] All =
    [
        C("Goldfish", "Goldfish", 55, 6, 20, 18, false, ["Ocean", "Forest"], Surface, weight: 10),
        C("Firefly", "Firefly", 355, 4, 10, 10, true, ["Forest", "Jungle"], Surface, night: true, weight: 12),
        C("Mouse", "Mouse", 300, 6, 14, 12, false,
            ["Forest", "Snow", "Desert", "Jungle", "Hallow", "Ocean"], SurfaceUndergroundCavern, weight: 8),
        C("LightningBug", "LightningBug", 358, 4, 12, 12, true, ["Hallow"], Surface, night: true, weight: 12),
        C("Snail", "Snail", 359, 6, 12, 12, false,
            ["Forest", "Jungle", "Snow", "Mushroom"], SurfaceUnderground, weight: 8),
        C("GlowingSnail", "GlowingSnail", 360, 6, 14, 14, false,
            ["Mushroom"], SurfaceUndergroundCavern, weight: 10),
        C("Bird", "Bird", 74, 5, 14, 14, true, ["Forest", "Snow", "Hallow"], Surface, day: true, weight: 10),
        C("Squirrel", "Squirrel", 299, 6, 18, 20, false, ["Forest"], Surface, day: true, weight: 10),
        C("Bunny", "Bunny", 46, 7, 18, 20, false, ["Forest"], Surface, day: true, weight: 12),
        C("Frog", "Frog", 361, 13, 12, 10, false, ["Forest", "Jungle"], Surface, weight: 10),
        C("Duck", "Duck", 362, 15, 22, 26, false, ["Forest", "Snow"], Surface, day: true, weight: 8),
        C("Scorpion", "Scorpion", 367, 4, 26, 18, false, ["Desert"], Surface, weight: 10),
        C("Penguin", "Penguin", 148, 12, 16, 34, false, ["Snow"], Surface, weight: 10),
        C("Grasshopper", "Grasshopper", 377, 2, 14, 10, false, ["Forest"], Surface, day: true, weight: 10),
        C("Grubby", "Grubby", 485, 4, 10, 4, false, ["Jungle"], SurfaceUndergroundCavern, weight: 8),
        C("Sluggy", "Sluggy", 486, 4, 10, 4, false, ["Jungle"], SurfaceUndergroundCavern, weight: 8),
        C("Buggy", "Buggy", 487, 4, 10, 4, false, ["Jungle", "Mushroom"], SurfaceUndergroundCavern, weight: 8),
        C("SquirrelRed", "SquirrelRed", 538, 6, 18, 20, false, ["Forest"], Surface, day: true, weight: 4),
        C("BlackDragonfly", "BlackDragonfly", 595, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5),
        C("BlueDragonfly", "BlueDragonfly", 596, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5),
        C("GreenDragonfly", "GreenDragonfly", 597, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5),
        C("OrangeDragonfly", "OrangeDragonfly", 598, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5),
        C("RedDragonfly", "RedDragonfly", 599, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5),
        C("YellowDragonfly", "YellowDragonfly", 600, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 5),
        C("GoldDragonfly", "GoldDragonfly", 601, 4, 10, 10, true, ["Forest", "Hallow"], Surface, day: true, weight: 1),
        C("Seagull", "Seagull", 602, 15, 22, 26, false, ["Ocean"], Surface, day: true, weight: 10),
        C("Owl", "Owl", 611, 13, 18, 34, true, ["Forest", "Snow"], Surface, night: true, weight: 8),
        C("Turtle", "Turtle", 616, 14, 22, 20, false, ["Ocean"], Surface, day: true, weight: 8),
        C("TurtleJungle", "TurtleJungle", 617, 14, 22, 20, false, ["Jungle"], Surface, day: true, weight: 8),
        C("ScarletMacaw", "ScarletMacaw", 671, 6, 14, 14, true, ["Jungle"], Surface, day: true, weight: 6),
        C("BlueMacaw", "BlueMacaw", 672, 6, 14, 14, true, ["Jungle"], Surface, day: true, weight: 6),
        C("Toucan", "Toucan", 673, 6, 14, 14, true, ["Jungle"], Surface, day: true, weight: 6),
        C("YellowCockatiel", "YellowCockatiel", 674, 6, 14, 14, true, ["Desert"], Surface, day: true, weight: 6),
        C("GrayCockatiel", "GrayCockatiel", 675, 6, 14, 14, true, ["Desert"], Surface, day: true, weight: 6),
    ];

    public static readonly string[] AllItemIds = [.. All.Select(c => c.ItemId)];

    private static readonly Dictionary<string, CritterInfo> ByType =
        All.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
    private static readonly Dictionary<string, CritterInfo> ByItem =
        All.ToDictionary(c => c.ItemId, StringComparer.Ordinal);

    public static bool TryGetByType(string? typeId, out CritterInfo info)
    {
        if (!string.IsNullOrEmpty(typeId) && ByType.TryGetValue(typeId, out info)) return true;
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
        string? requiredType = null)
    {
        List<CritterInfo> pool = [];
        foreach (var info in All)
        {
            if (requiredType != null && info.TypeId != requiredType) continue;
            if (info.Matches(biome, night, depth)) pool.Add(info);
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
