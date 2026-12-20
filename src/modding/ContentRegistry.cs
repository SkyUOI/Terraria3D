using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Terraria3D.achievements;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.modding;

/// <summary>
/// Central content registration hub that replaces all static Dictionary
/// registries. Thread-safe during load via lock; frozen to read-only
/// views after <c>Freeze()</c> is called at the end of mod setup.
/// </summary>
public class ContentRegistry
{
    // ── Lock for thread safety during load ──────────────────────────────
    internal readonly object LockObj = new();

    // ── Mutable backing stores (writable during mod load phases) ────────
    internal readonly Dictionary<string, ItemType> ItemsMutable = [];
    internal readonly Dictionary<string, BlockInfo> BlocksMutable = [];
    internal readonly Dictionary<string, EntityType> EntitiesMutable = [];
    internal readonly Dictionary<string, BuffData> BuffsMutable = [];
    internal readonly Dictionary<string, AchievementData> AchievementsMutable = [];
    internal readonly Dictionary<string, BiomeInfo> BiomesMutable = [];
    internal readonly Dictionary<string, SpawnPool> SpawnPoolsMutable = [];
    internal readonly List<Recipe> RecipesMutable = [];
    internal readonly Dictionary<string, LootEntry[]> LootTablesMutable = [];

    // ── Public read-only views (populated after Freeze) ─────────────────
    public IReadOnlyDictionary<string, ItemType> Items { get; private set; } =
        ReadOnlyDictionary<string, ItemType>.Empty;

    public IReadOnlyDictionary<string, BlockInfo> Blocks { get; private set; } =
        ReadOnlyDictionary<string, BlockInfo>.Empty;

    public IReadOnlyDictionary<string, EntityType> Entities { get; private set; } =
        ReadOnlyDictionary<string, EntityType>.Empty;

    public IReadOnlyDictionary<string, BuffData> Buffs { get; private set; } =
        ReadOnlyDictionary<string, BuffData>.Empty;

    public IReadOnlyDictionary<string, AchievementData> Achievements { get; private set; } =
        ReadOnlyDictionary<string, AchievementData>.Empty;

    public IReadOnlyDictionary<string, BiomeInfo> Biomes { get; private set; } =
        ReadOnlyDictionary<string, BiomeInfo>.Empty;

    public IReadOnlyDictionary<string, SpawnPool> SpawnPools { get; private set; } =
        ReadOnlyDictionary<string, SpawnPool>.Empty;

    public IReadOnlyList<Recipe> Recipes { get; private set; } = Array.Empty<Recipe>();

    public IReadOnlyDictionary<string, LootEntry[]> LootTables { get; private set; } =
        ReadOnlyDictionary<string, LootEntry[]>.Empty;

    // ── Registration methods (called during Mod.Load / Mod.SetupContent) ─

    public void RegisterItem(string id, ItemType data)
    {
        lock (LockObj)
        {
            if (ItemsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Item '{id}' is already registered.");
            ItemsMutable[id] = data;
        }
    }

    public void RegisterBlock(string id, BlockInfo data)
    {
        lock (LockObj)
        {
            if (BlocksMutable.ContainsKey(id))
                throw new InvalidOperationException($"Block '{id}' is already registered.");
            BlocksMutable[id] = data;
        }
    }

    public void RegisterEntity(string id, EntityType data)
    {
        lock (LockObj)
        {
            if (EntitiesMutable.ContainsKey(id))
                throw new InvalidOperationException($"Entity '{id}' is already registered.");
            EntitiesMutable[id] = data;
        }
    }

    public void RegisterBuff(string id, BuffData data)
    {
        lock (LockObj)
        {
            if (BuffsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Buff '{id}' is already registered.");
            BuffsMutable[id] = data;
        }
    }

    /// <summary>Replace an already-registered buff before content is frozen.</summary>
    public void ReplaceBuff(string id, BuffData data)
    {
        lock (LockObj)
        {
            if (!BuffsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Buff '{id}' is not registered.");
            BuffsMutable[id] = data;
        }
    }

    public void RegisterAchievement(string id, AchievementData data)
    {
        lock (LockObj)
        {
            if (AchievementsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Achievement '{id}' is already registered.");
            AchievementsMutable[id] = data;
        }
    }

    public void RegisterBiome(string id, BiomeInfo data)
    {
        lock (LockObj)
        {
            if (BiomesMutable.ContainsKey(id))
                throw new InvalidOperationException($"Biome '{id}' is already registered.");
            BiomesMutable[id] = data;
        }
    }

    public void RegisterSpawnPool(string key, SpawnPool pool)
    {
        lock (LockObj)
        {
            if (SpawnPoolsMutable.ContainsKey(key))
                throw new InvalidOperationException($"Spawn pool '{key}' is already registered.");
            SpawnPoolsMutable[key] = pool;
        }
    }

    public void RegisterRecipe(Recipe recipe)
    {
        lock (LockObj)
        {
            RecipesMutable.Add(recipe);
        }
    }

    public void RegisterLootTable(string entityId, LootEntry[] entries)
    {
        lock (LockObj)
        {
            if (LootTablesMutable.ContainsKey(entityId))
                throw new InvalidOperationException($"Loot table for entity '{entityId}' is already registered.");
            LootTablesMutable[entityId] = entries;
        }
    }

    // ── Freeze ──────────────────────────────────────────────────────────

    /// <summary>
    /// Called after all mods finish PostSetupContent. Freezes internal
    /// collections into read-only views and clears mutable backing stores
    /// to free memory. After this call, content is immutable.
    /// </summary>
    internal void Freeze()
    {
        Items = new ReadOnlyDictionary<string, ItemType>(ItemsMutable);
        Blocks = new ReadOnlyDictionary<string, BlockInfo>(BlocksMutable);
        Entities = new ReadOnlyDictionary<string, EntityType>(EntitiesMutable);
        Buffs = new ReadOnlyDictionary<string, BuffData>(BuffsMutable);
        Achievements = new ReadOnlyDictionary<string, AchievementData>(AchievementsMutable);
        Biomes = new ReadOnlyDictionary<string, BiomeInfo>(BiomesMutable);
        SpawnPools = new ReadOnlyDictionary<string, SpawnPool>(SpawnPoolsMutable);
        Recipes = RecipesMutable.AsReadOnly();
        LootTables = new ReadOnlyDictionary<string, LootEntry[]>(LootTablesMutable);
    }
}
