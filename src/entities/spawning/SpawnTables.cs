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
/// Spawn pools keyed by biome + time-of-day. Delegates to
/// <see cref="ModLoader.Content"/> after mod loading.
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
    /// Falls back to "Default" if no specific pool is defined.
    /// </summary>
    public static SpawnPool GetPool(string biome, bool isNight, int depth)
    {
        string key = biome + (isNight ? "Night" : "Day");
        if (_pools != null && _pools.TryGetValue(key, out var pool))
            return pool;
        if (_pools != null && _pools.TryGetValue("Default", out var defaultPool))
            return defaultPool;
        // Hard fallback (pre-initialization or missing Default)
        return new SpawnPool(("GreenSlime", 1.0f));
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
