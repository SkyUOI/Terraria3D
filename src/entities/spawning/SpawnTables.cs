using System.Collections.Generic;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.entities.spawning;

/// <summary>Weighted entry in a spawn pool.</summary>
public record SpawnEntry(string EntityId, float Weight);

/// <summary>A collection of spawn entries that form a pool for a biome/time.</summary>
public record SpawnPool(List<SpawnEntry> Entries)
{
    public SpawnPool(params (string EntityId, float Weight)[] entries)
        : this(new List<SpawnEntry>())
    {
        foreach (var (id, weight) in entries)
            Entries.Add(new SpawnEntry(id, weight));
    }
}

/// <summary>
/// World progression flags that change the natural spawn pool. Mirrors vanilla
/// <c>Main.hardMode</c>, <c>NPC.downedPlantBoss</c>, and <c>NPC.downedMechBossAny</c>
/// conditions used by <c>NPC.SpawnAnNPC</c>.
/// </summary>
public readonly record struct SpawnProgression(
    bool Hardmode = false,
    bool PostPlantera = false,
    bool AnyMech = false,
    bool PostGolem = false,
    bool Skeletron = false,
    bool SavedTaxCollector = false);

/// <summary>
/// Spawn pools keyed by biome + time-of-day + depth layer and progression stage.
/// Delegates to <see cref="ModLoader.Content"/> after mod loading.
/// </summary>
public static class SpawnTables
{
    private static IReadOnlyDictionary<string, SpawnPool>? _pools;

    /// <summary>Set by ModLoader after mod loading completes.</summary>
    internal static void SetRegistry(IReadOnlyDictionary<string, SpawnPool> registry)
    {
        _pools = registry;
    }

    /// <summary>
    /// Returns the spawn pool for the current biome + time combination.
    /// The four-argument overload represents early Hardmode (Hardmode without Plantera).
    /// </summary>
    public static SpawnPool GetPool(string biome, bool isNight, int depth, bool hardmode = false) =>
        GetPool(biome, isNight, depth, new SpawnProgression(Hardmode: hardmode));

    /// <summary>
    /// Returns the progression-aware spawn pool for the current biome + time + depth.
    /// Vanilla stage gates enforced here:
    /// - Hardmode (and any-mech) Underworld adds Lava Bat/Red Devil only in UnderworldMech pools;
    /// - Dungeon uses its pre-Plantera roster until Plantera is defeated (hardDungeon).
    /// </summary>
    public static SpawnPool GetPool(string biome, bool isNight, int depth, SpawnProgression progression)
    {
        string time = isNight ? "Night" : "Day";
        string layer = depth switch
        {
            1 => "Underground",
            2 => "Cavern",
            >= 3 => "Underworld",
            _ => string.Empty,
        };
        if (_pools != null)
        {
            bool hard = progression.Hardmode;
            bool postPlantera = hard && progression.PostPlantera;
            bool anyMech = hard && progression.AnyMech;

            // Dungeon: vanilla hardDungeon = Hardmode && downedPlantBoss. Before Plantera
            // (including all pre-Hardmode play), use the regular Dungeon roster.
            if (biome == "Dungeon")
            {
                if (postPlantera && Try("DungeonCavernHardmode" + time, out var hardDungeon))
                    return hardDungeon;
                if (Try("DungeonCavern" + time, out var dungeon))
                    return dungeon;
            }

            // Underworld: Lava Bat (151) and Red Devil (156) require Hardmode + any mech.
            if (depth >= 3 || layer == "Underworld")
            {
                if (hard && anyMech && Try("UnderworldMech" + time, out var mechUnderworld))
                    return mechUnderworld;
                if (hard && Try("UnderworldHardmode" + time, out var hardUnderworld))
                    return hardUnderworld;
                if (Try("Underworld" + time, out var underworld))
                    return underworld;
            }

            if (hard)
            {
                string hardTime = "Hardmode" + time;
                if (layer.Length > 0)
                {
                    if (Try(biome + layer + hardTime, out var hardBiomeLayerPool))
                        return hardBiomeLayerPool;
                    if (Try(layer + hardTime, out var hardLayerPool))
                        return hardLayerPool;
                }
                if (Try(biome + hardTime, out var hardBiomePool))
                    return hardBiomePool;
            }

            if (layer.Length > 0)
            {
                if (Try(biome + layer + time, out var biomeLayerPool))
                    return biomeLayerPool;
                if (Try(layer + time, out var layerPool))
                    return layerPool;
            }
            if (Try(biome + time, out var pool))
                return pool;
            if (Try("Default", out var defaultPool))
                return defaultPool;
        }
        // Hard fallback (pre-initialization or missing Default)
        return new SpawnPool(("GreenSlime", 1.0f));
    }

    private static bool Try(string key, out SpawnPool pool)
    {
        if (_pools != null && _pools.TryGetValue(key, out pool!))
            return true;
        pool = null!;
        return false;
    }

    /// <summary>
    /// Pick a random entity ID from the pool, weighted by each entry's weight.
    /// </summary>
    public static string PickRandom(SpawnPool pool)
    {
        float totalWeight = 0f;
        foreach (var entry in pool.Entries)
            totalWeight += entry.Weight;

        float roll = (float)GD.RandRange(0, totalWeight);
        float cumulative = 0f;
        foreach (var entry in pool.Entries)
        {
            cumulative += entry.Weight;
            if (roll <= cumulative)
                return entry.EntityId;
        }

        // Fallback: return first entry
        return pool.Entries.Count > 0
            ? pool.Entries[0].EntityId
            : "GreenSlime";
    }
}
