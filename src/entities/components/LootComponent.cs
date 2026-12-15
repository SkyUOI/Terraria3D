using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.entities.components;

/// <summary>One entry in a drop table.</summary>
public record LootEntry(
    string ItemId,
    float DropChance,
    int MinAmount = 1,
    int MaxAmount = 1,
    string? WorldEvil = null,
    bool HardmodeOnly = false
);

/// <summary>
/// Drop table attached to an entity. When the entity dies, <c>Roll</c>
/// returns the list of items that should be spawned.
/// </summary>
public partial class LootComponent : Node
{
    /// <summary>Drop table. Set programmatically or via JSON data.</summary>
    public LootEntry[] LootTable { get; set; } = [];

    /// <summary>
    /// Default loot table for known entity types. Delegates to the
    /// ContentRegistry loot tables set up during mod loading.
    /// Called by SpawnManager to populate the loot table when an entity is spawned.
    /// </summary>
    public static LootEntry[] GetDefaultTable(string entityId)
    {
        var tables = ModLoader.Content.LootTables;
        if (tables.TryGetValue(entityId, out var entries))
            return entries;
        return [];
    }

    /// <summary>
    /// Roll the drop table and return the IDs of items that dropped.
    /// Each entry is rolled independently.
    /// </summary>
    public List<(string ItemId, int Amount)> Roll()
    {
        var drops = new List<(string, int)>();
        Main? main = GetTree()?.CurrentScene as Main;
        foreach (var entry in LootTable)
        {
            if (entry.HardmodeOnly && main?.IsHardmode != true) continue;
            if (!string.IsNullOrEmpty(entry.WorldEvil) &&
                !string.Equals(entry.WorldEvil, BiomeDetector.WorldEvil, StringComparison.OrdinalIgnoreCase))
                continue;
            if (GD.Randf() < entry.DropChance)
            {
                int amount = entry.MinAmount == entry.MaxAmount
                    ? entry.MinAmount
                    : GD.RandRange(entry.MinAmount, entry.MaxAmount);
                drops.Add((entry.ItemId, amount));
            }
        }
        return drops;
    }
}
