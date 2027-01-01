using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Vanilla Terraria.DataStructures.WingStats fields.</summary>
public readonly record struct WingDefinition(
    string ItemId,
    int WingSlot,
    int FlyTime,
    float AccRunSpeedOverride,
    float AccRunAccelerationMult,
    bool HasDownHoverStats,
    float DownHoverSpeedOverride,
    float DownHoverAccelerationMult)
{
    /// <summary>Vanilla ApplyEquipFunctional: wingSlot 26 FishronWings sets ignoreWater.</summary>
    public bool IgnoreWater => WingSlot == 26;
}

/// <summary>
/// Vanilla 1.4.6.2 wing item -> ArmorIDs.Wing slot and WingStatsInitializer values.
/// </summary>
public static class WingCatalog
{
    public const string EmpressFlightBoosterItemId = "EmpressFlightBooster";

    private static readonly Dictionary<string, WingDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, WingDefinition> All => Definitions;

    public static bool TryGet(string? itemId, out WingDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = default;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition);
    }

    private static Dictionary<string, WingDefinition> Build()
    {
        var map = new Dictionary<string, WingDefinition>(51, StringComparer.Ordinal);
        void Add(string itemId, int wingSlot, int flyTime, float speedOverride,
            float accelerationMult = 1f, bool hasDownHover = false,
            float downHoverSpeed = -1f, float downHoverAccel = 1f)
        {
            map[itemId] = new WingDefinition(itemId, wingSlot, flyTime, speedOverride,
                accelerationMult, hasDownHover, downHoverSpeed, downHoverAccel);
        }

        // WingStatsInitializer.cs FlyTime / AccRunSpeedOverride / AccRunAccelerationMult.
        Add("CreativeWings", 46, 25, 3f);
        Add("DemonWings", 1, 100, 6.25f);
        Add("AngelWings", 2, 100, 6.25f);
        Add("FinWings", 25, 130, 6.75f);
        Add("HarpyWings", 7, 130, 6.75f);
        Add("FairyWings", 6, 130, 6.75f);
        Add("FrozenWings", 10, 130, 6.75f);
        Add("Jetpack", 4, 150, 6.5f);
        Add("BeeWings", 15, 160, 7.5f);
        Add("ButterflyWings", 5, 160, 7.5f);
        Add("BatWings", 14, 160, 7.5f);
        Add("FlameWings", 9, 160, 7.5f);
        Add("LeafWings", 13, 160, 7.5f);
        Add("GhostWings", 11, 170, 7.5f);
        Add("BoneWings", 8, 170, 7.5f);
        Add("MothronWings", 27, 170, 7.5f);
        Add("BeetleWings", 24, 170, 7.5f);
        Add("Hoverboard", 22, 170, 6.5f, 1f, true, 10f, 10f);
        Add("SpookyWings", 21, 180, 7.5f);
        Add("TatteredFairyWings", 20, 180, 7.5f);
        Add("SteampunkWings", 12, 180, 7.5f);
        Add("FestiveWings", 23, 180, 7.5f);
        Add("FishronWings", 26, 180, 8f, 2f);
        Add("LongRainbowTrailWings", 45, 180, 8f, 4.5f, true, 16f, 16f);
        Add("BetsyWings", 37, 150, 7f, 2.5f, true, 12f, 12f);
        Add("RainbowWings", 44, 150, 8f, 2f);
        Add("WingsSolar", 29, 180, 9f, 2.5f);
        Add("WingsStardust", 32, 180, 9f, 2.5f);
        Add("WingsVortex", 30, 180, 6.5f, 1.5f, true, 12f, 12f);
        Add("WingsNebula", 31, 180, 6.5f, 1.5f, true, 12f, 12f);
        Add("ChippysWings", 48, 150, 7f);
        Add("HeroicisWings", 49, 150, 7f);

        // Shared default array assignment: 150-tick / 7 px/tick developer and event wings.
        foreach (string itemId in new[]
        {
            "RedsWings", "DTownsWings", "WillsWings", "CrownosWings", "CenxsWings",
            "BejeweledValkyrieWing", "Yoraiz0rWings", "JimsWings", "SkiphsWings",
            "LokisWings", "ArkhalisWings", "LeinforsWings", "GhostarsWings",
            "SafemanWings", "FoodBarbarianWings", "GroxTheGreatWings",
            "ChickenBonesWings", "KazzymodusWings", "LunasWings",
        })
        {
            Add(itemId, 0, 150, 7f);
        }

        // Assign the exact wing slots for the shared group above.
        int[] sharedSlots = [3, 16, 17, 18, 19, 28, 33, 34, 35, 36, 38, 39, 40, 41, 42, 43, 47, 50, 51];
        string[] sharedIds =
        [
            "RedsWings", "DTownsWings", "WillsWings", "CrownosWings", "CenxsWings",
            "BejeweledValkyrieWing", "Yoraiz0rWings", "JimsWings", "SkiphsWings",
            "LokisWings", "ArkhalisWings", "LeinforsWings", "GhostarsWings",
            "SafemanWings", "FoodBarbarianWings", "GroxTheGreatWings",
            "ChickenBonesWings", "KazzymodusWings", "LunasWings",
        ];
        for (int i = 0; i < sharedIds.Length; i++)
        {
            var def = map[sharedIds[i]];
            map[sharedIds[i]] = def with { WingSlot = sharedSlots[i] };
        }
        return map;
    }
}
