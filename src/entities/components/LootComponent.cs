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
    bool HardmodeOnly = false,
    bool NotHardmodeOnly = false,
    bool NotExpertOnly = false,
    string? BossDefeated = null,
    // ItemDropRule.NormalvsExpert: when set, Expert/Master/Legendary use this chance
    // instead of DropChance. DropChance remains the Classic/Journey value.
    float? ExpertChance = null,
    // Conditions.WindyEnoughForKiteDrops: Kite drops require a windy day.
    bool WindyOnly = false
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

    /// <summary>Main.expertMode equivalent: Expert, Master and Legendary; Journey is not expert.</summary>
    public static bool IsExpertDifficulty(string? difficulty) =>
        difficulty is "Expert" or "Master" or "Legendary";

    /// <summary>Drop chance for the current world difficulty (ItemDropRule.NormalvsExpert).</summary>
    public static float EffectiveDropChance(LootEntry entry, string? difficulty) =>
        entry.ExpertChance is { } expertChance && IsExpertDifficulty(difficulty)
            ? expertChance
            : entry.DropChance;

    /// <summary>
    /// Vanilla condition gates for one table entry. Expert+ includes Expert, Master and
    /// Legendary (Main.expertMode = Difficulty &gt;= Expert); Journey counts as non-expert.
    /// </summary>
    public static bool IsEntryEligible(LootEntry entry, Main? main) =>
        IsEntryEligible(entry, main?.IsHardmode == true, main?.WorldDifficulty ?? "Classic", BiomeDetector.WorldEvil,
            id => main?.IsBossDefeated(id) == true) &&
        (!entry.WindyOnly || main?.WorldEvents?.IsWindyDay == true);

    public static bool IsEntryEligible(LootEntry entry, bool hardmode, string difficulty, string? worldEvil,
        Func<string, bool>? isBossDefeated = null)
    {
        if (entry.HardmodeOnly && !hardmode) return false;
        if (entry.NotHardmodeOnly && hardmode) return false;
        if (entry.NotExpertOnly && IsExpertDifficulty(difficulty)) return false;
        if (!string.IsNullOrEmpty(entry.BossDefeated) && isBossDefeated?.Invoke(entry.BossDefeated) != true)
            return false;
        if (!string.IsNullOrEmpty(entry.WorldEvil) &&
            !string.Equals(entry.WorldEvil, worldEvil, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    /// <summary>Regression/showcase hook: forces the Roll() random value (-1 = random).</summary>
    public float RollOverrideForTest { get; set; } = -1f;

    /// <summary>
    /// Roll the drop table and return the IDs of items that dropped.
    /// Each entry is rolled independently.
    /// </summary>
    public List<(string ItemId, int Amount)> Roll() => Roll(LootTable);

    public List<(string ItemId, int Amount)> Roll(IEnumerable<LootEntry> entries)
    {
        var drops = new List<(string, int)>();
        Main? main = GetTree()?.CurrentScene as Main;
        string difficulty = main?.WorldDifficulty ?? "Classic";
        foreach (var entry in entries)
        {
            if (!IsEntryEligible(entry, main)) continue;
            float roll = RollOverrideForTest >= 0f ? RollOverrideForTest : GD.Randf();
            if (roll < EffectiveDropChance(entry, difficulty))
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
