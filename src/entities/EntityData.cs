using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.entities;

/// <summary>Broad entity classification used by spawn tables and save data.</summary>
public enum EntityCategory
{
    Enemy,
    Npc,
    Boss,
    Critter,
}

/// <summary>
/// Data-driven entity definition — one record per entity type. The runtime
/// creates entities from these definitions rather than requiring a unique C#
/// class for each mob. Mirrors the <c>BlockInfo</c> pattern in Blocks.cs.
/// </summary>
public record EntityType(
    string DisplayName,
    EntityCategory Category,
    int BaseHealth,
    int Defense,
    float MoveSpeed,
    float KnockbackResistance,
    bool IsFlying,
    int ContactDamage,
    float AggroRange,
    string[] SpawnBiomes,
    int MinSpawnDepth,
    int MaxSpawnDepth,
    int MaxSpawnCount
);

/// <summary>
/// Single entry point for entity type queries. Delegates to
/// <see cref="ModLoader.Content"/> after mod loading.
/// </summary>
public static class EntityRegistry
{
    private static IReadOnlyDictionary<string, EntityType>? _types;

    /// <summary>Set by ModLoader after mod loading completes.</summary>
    internal static void SetRegistry(IReadOnlyDictionary<string, EntityType> registry)
    {
        _types = registry;
    }

    /// <summary>Look up entity metadata by its string ID.</summary>
    public static EntityType Get(string id)
    {
        if (_types != null && _types.TryGetValue(id, out var type))
            return type;
        return new EntityType(
            "Unknown", EntityCategory.Enemy,
            BaseHealth: 1, Defense: 0, MoveSpeed: 1f,
            KnockbackResistance: 0f, IsFlying: false, ContactDamage: 0,
            AggroRange: 0f, SpawnBiomes: [], MinSpawnDepth: 0,
            MaxSpawnDepth: 0, MaxSpawnCount: 0);
    }

    /// <summary>Check whether a type ID is registered.</summary>
    public static bool Exists(string id) =>
        _types?.ContainsKey(id) ?? false;
}
