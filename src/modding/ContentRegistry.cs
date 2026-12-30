using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;
using Terraria3D.achievements;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.modding;

/// <summary>
/// Unified item icon metadata registered through <see cref="ContentRegistry"/>.
/// Supports vanilla sprite sheets (e.g. <c>Item_353</c> with <c>VerticalFrames = 3</c>),
/// <c>res://</c> paths, or mod-supplied <see cref="Texture2D"/> instances.
/// </summary>
public readonly record struct ItemIconInfo(
    string Sprite,
    int NumericId = 0,
    int VerticalFrames = 1,
    Texture2D? DirectTexture = null
);

/// <summary>
/// Vanilla <c>Item.UseSound</c> metadata: flat runtime asset base name, the
/// number of vanilla variation files (<c>base_0</c> .. <c>base_{N-1}</c>), and
/// the LegacySoundStyle volume/pitch defaults from <c>SoundID.cs</c>.
/// </summary>
public readonly record struct ItemUseSoundInfo(
    string Sound,
    int Variants = 1,
    float Volume = 1f,
    float PitchVariance = 0f);

/// <summary>
/// Central content registration hub that replaces all static Dictionary
/// registries. Thread-safe during load via lock; frozen to read-only
/// views after <c>Freeze()</c> is called at the end of mod setup.
/// </summary>
public class ContentRegistry
{
    // ── Lock for thread safety during load ──────────────────────────────
    internal readonly object LockObj = new();
    private bool _frozen;

    /// <summary>True after <see cref="Freeze"/> has sealed this registry.</summary>
    public bool IsFrozen => _frozen;

    private void EnsureWritable()
    {
        if (_frozen)
            throw new InvalidOperationException("ContentRegistry is frozen and cannot be modified.");
    }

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

    // Unified item metadata & shimmer mutable stores
    internal readonly Dictionary<string, ItemIconInfo> ItemIconsMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, int> ItemPricesMutable = new(StringComparer.Ordinal);
    internal readonly HashSet<string> ItemAutoReuseMutable = new(StringComparer.Ordinal);
    internal readonly HashSet<string> ItemChannelMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, ItemUseSoundInfo> ItemUseSoundsMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, ToolStats> ItemToolStatsMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, int> ItemRaritiesMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, bool> ItemExpertFlagsMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, int> ItemResearchCountsMutable = new(StringComparer.Ordinal);
    internal sbyte[] VanillaRarityByNumericId = [];
    internal int[] VanillaExpertNumericIds = [];
    internal readonly Dictionary<string, string> ShimmerDirectMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, string> ShimmerCountsAsItemMutable = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, string> ShimmerCountsAsItemForDecraftMutable = new(StringComparer.Ordinal);
    internal readonly HashSet<string> ShimmerPostMoonlordMutable = new(StringComparer.Ordinal);
    internal readonly HashSet<string> ShimmerCommonCoinsMutable = new(StringComparer.Ordinal);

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

    public IReadOnlyDictionary<string, ItemIconInfo> ItemIcons { get; private set; } =
        FrozenDictionary<string, ItemIconInfo>.Empty;

    public IReadOnlyDictionary<string, int> ItemPrices { get; private set; } =
        FrozenDictionary<string, int>.Empty;

    public IReadOnlySet<string> ItemAutoReuse { get; private set; } =
        FrozenSet<string>.Empty;

    public IReadOnlySet<string> ItemChannelItems { get; private set; } =
        FrozenSet<string>.Empty;

    public IReadOnlyDictionary<string, ItemUseSoundInfo> ItemUseSounds { get; private set; } =
        FrozenDictionary<string, ItemUseSoundInfo>.Empty;

    public IReadOnlyDictionary<string, ToolStats> ItemToolStats { get; private set; } =
        FrozenDictionary<string, ToolStats>.Empty;

    public IReadOnlyDictionary<string, int> ItemRarities { get; private set; } =
        FrozenDictionary<string, int>.Empty;

    public IReadOnlyDictionary<string, bool> ItemExpertFlags { get; private set; } =
        FrozenDictionary<string, bool>.Empty;

    public IReadOnlyDictionary<string, int> ItemResearchCounts { get; private set; } =
        FrozenDictionary<string, int>.Empty;

    public ReadOnlyMemory<sbyte> RarityByNumericId => VanillaRarityByNumericId;

    internal int[] ExpertNumericIds => VanillaExpertNumericIds;

    public IReadOnlyDictionary<string, string> ShimmerDirect { get; private set; } =
        FrozenDictionary<string, string>.Empty;

    public IReadOnlyDictionary<string, string> ShimmerCountsAsItem { get; private set; } =
        FrozenDictionary<string, string>.Empty;

    public IReadOnlyDictionary<string, string> ShimmerCountsAsItemForDecraft { get; private set; } =
        FrozenDictionary<string, string>.Empty;

    public IReadOnlySet<string> ShimmerPostMoonlord { get; private set; } =
        FrozenSet<string>.Empty;

    public IReadOnlySet<string> ShimmerCommonCoins { get; private set; } =
        FrozenSet<string>.Empty;

    // ── Numeric rarity table helpers ────────────────────────────────────

    public int GetVanillaNumericRarity(int itemId) =>
        itemId >= 0 && itemId < VanillaRarityByNumericId.Length
            ? VanillaRarityByNumericId[itemId]
            : 0;

    public bool IsVanillaExpertNumericId(int itemId) =>
        itemId > 0 && Array.BinarySearch(VanillaExpertNumericIds, itemId) >= 0;

    // ── Registration methods (called during Mod.Load / Mod.SetupContent) ─

    public void RegisterItem(string id, ItemType data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (ItemsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Item '{id}' is already registered.");
            ItemsMutable[id] = data;
        }
    }

    /// <summary>Replace an already-registered item definition before content is frozen.</summary>
    public void ReplaceItem(string id, ItemType data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (!ItemsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Item '{id}' is not registered.");
            ItemsMutable[id] = data;
        }
    }

    /// <summary>Modify an already-registered item definition before content is frozen.</summary>
    public void ModifyItem(string id, Func<ItemType, ItemType> modifier)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (!ItemsMutable.TryGetValue(id, out var existing))
                throw new InvalidOperationException($"Item '{id}' is not registered.");
            ItemsMutable[id] = modifier(existing);
        }
    }

    /// <summary>Look up an item while loading (mutable) or after freezing (read-only).</summary>
    public bool TryGetItemMutable(string id, out ItemType? data)
    {
        lock (LockObj)
        {
            if (_frozen)
                return Items.TryGetValue(id, out data);
            return ItemsMutable.TryGetValue(id, out data);
        }
    }

    public void RegisterBlock(string id, BlockInfo data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (BlocksMutable.ContainsKey(id))
                throw new InvalidOperationException($"Block '{id}' is already registered.");
            BlocksMutable[id] = data;
        }
    }

    public void RegisterEntity(string id, EntityType data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (EntitiesMutable.ContainsKey(id))
                throw new InvalidOperationException($"Entity '{id}' is already registered.");
            EntitiesMutable[id] = data;
        }
    }

    /// <summary>Replace an already-registered entity definition before content is frozen.</summary>
    public void ReplaceEntity(string id, EntityType data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (!EntitiesMutable.ContainsKey(id))
                throw new InvalidOperationException($"Entity '{id}' is not registered.");
            EntitiesMutable[id] = data;
        }
    }

    /// <summary>Modify an already-registered entity definition before content is frozen.</summary>
    public void ModifyEntity(string id, Func<EntityType, EntityType> modifier)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (!EntitiesMutable.TryGetValue(id, out var existing))
                throw new InvalidOperationException($"Entity '{id}' is not registered.");
            EntitiesMutable[id] = modifier(existing);
        }
    }

    public void RegisterBuff(string id, BuffData data)
    {
        lock (LockObj)
        {
            EnsureWritable();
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
            EnsureWritable();
            if (!BuffsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Buff '{id}' is not registered.");
            BuffsMutable[id] = data;
        }
    }

    public void RegisterAchievement(string id, AchievementData data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (AchievementsMutable.ContainsKey(id))
                throw new InvalidOperationException($"Achievement '{id}' is already registered.");
            AchievementsMutable[id] = data;
        }
    }

    public void RegisterBiome(string id, BiomeInfo data)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (BiomesMutable.ContainsKey(id))
                throw new InvalidOperationException($"Biome '{id}' is already registered.");
            BiomesMutable[id] = data;
        }
    }

    public void RegisterSpawnPool(string key, SpawnPool pool)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (SpawnPoolsMutable.ContainsKey(key))
                throw new InvalidOperationException($"Spawn pool '{key}' is already registered.");
            SpawnPoolsMutable[key] = pool;
        }
    }

    public void RegisterRecipe(Recipe recipe)
    {
        lock (LockObj)
        {
            EnsureWritable();
            RecipesMutable.Add(recipe);
        }
    }

    /// <summary>Remove all matching recipes before content is frozen.</summary>
    public int RemoveRecipes(Predicate<Recipe> match)
    {
        lock (LockObj)
        {
            EnsureWritable();
            return RecipesMutable.RemoveAll(match);
        }
    }

    public void RegisterLootTable(string entityId, LootEntry[] entries)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (LootTablesMutable.ContainsKey(entityId))
                throw new InvalidOperationException($"Loot table for entity '{entityId}' is already registered.");
            LootTablesMutable[entityId] = entries;
        }
    }

    /// <summary>Replace or create the loot table for an entity before content is frozen.</summary>
    public void ReplaceLootTable(string entityId, LootEntry[] entries)
    {
        lock (LockObj)
        {
            EnsureWritable();
            LootTablesMutable[entityId] = entries;
        }
    }

    /// <summary>Append loot entries to an entity's loot table (creating it if absent).</summary>
    public void AppendLootTable(string entityId, LootEntry[] entries)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (LootTablesMutable.TryGetValue(entityId, out var existing) && existing.Length > 0)
            {
                var combined = new LootEntry[existing.Length + entries.Length];
                Array.Copy(existing, combined, existing.Length);
                Array.Copy(entries, 0, combined, existing.Length, entries.Length);
                LootTablesMutable[entityId] = combined;
            }
            else
            {
                LootTablesMutable[entityId] = entries;
            }
        }
    }

    // ── Unified item metadata & shimmer APIs ────────────────────────────

    public void SetItemIcon(string id, ItemIconInfo info)
    {
        lock (LockObj)
        {
            EnsureWritable();
            ItemIconsMutable[id] = info;
        }
    }

    public void SetItemPrice(string id, int copper)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (copper > 0)
                ItemPricesMutable[id] = copper;
            else
                ItemPricesMutable.Remove(id);
        }
    }

    public void SetItemAutoReuse(string id, bool enabled = true)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (enabled)
                ItemAutoReuseMutable.Add(id);
            else
                ItemAutoReuseMutable.Remove(id);
        }
    }

    public void SetItemChannel(string id, bool enabled = true)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (enabled)
                ItemChannelMutable.Add(id);
            else
                ItemChannelMutable.Remove(id);
        }
    }

    public void SetItemUseSound(string id, ItemUseSoundInfo info)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (!string.IsNullOrWhiteSpace(info.Sound))
                ItemUseSoundsMutable[id] = info with
                {
                    Variants = Math.Max(1, info.Variants),
                    Volume = Math.Clamp(info.Volume, 0f, 4f),
                    PitchVariance = Math.Clamp(info.PitchVariance, 0f, 1f),
                };
            else
                ItemUseSoundsMutable.Remove(id);
        }
    }

    public void SetItemToolStats(string id, ToolStats stats)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (stats.IsMiningTool)
                ItemToolStatsMutable[id] = stats;
            else
                ItemToolStatsMutable.Remove(id);
        }
    }

    public void SetItemRarity(string id, int rarity, bool? isExpert = null)
    {
        lock (LockObj)
        {
            EnsureWritable();
            ItemRaritiesMutable[id] = rarity;
            if (isExpert.HasValue)
                ItemExpertFlagsMutable[id] = isExpert.Value;
        }
    }

    public void SetItemResearchCount(string id, int count)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (count > 0)
                ItemResearchCountsMutable[id] = count;
            else
                ItemResearchCountsMutable.Remove(id);
        }
    }

    public void SetVanillaNumericRarityTable(sbyte[] rarityByNumericId, int[] expertNumericIds)
    {
        lock (LockObj)
        {
            EnsureWritable();
            VanillaRarityByNumericId = (sbyte[])rarityByNumericId.Clone();
            var sortedExpert = (int[])expertNumericIds.Clone();
            Array.Sort(sortedExpert);
            VanillaExpertNumericIds = sortedExpert;
        }
    }

    public void SetShimmerDirect(string fromId, string? toId, bool? postMoonlord = null)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (!string.IsNullOrEmpty(toId))
                ShimmerDirectMutable[fromId] = toId;
            else
                ShimmerDirectMutable.Remove(fromId);

            if (postMoonlord == true)
                ShimmerPostMoonlordMutable.Add(fromId);
            else if (postMoonlord == false)
                ShimmerPostMoonlordMutable.Remove(fromId);
        }
    }

    public void SetShimmerCountsAs(string itemId, string? equivalentId, bool forDecraft = false)
    {
        lock (LockObj)
        {
            EnsureWritable();
            var target = forDecraft ? ShimmerCountsAsItemForDecraftMutable : ShimmerCountsAsItemMutable;
            if (!string.IsNullOrEmpty(equivalentId))
                target[itemId] = equivalentId;
            else
                target.Remove(itemId);
        }
    }

    public void SetShimmerCommonCoin(string itemId, bool enabled = true)
    {
        lock (LockObj)
        {
            EnsureWritable();
            if (enabled)
                ShimmerCommonCoinsMutable.Add(itemId);
            else
                ShimmerCommonCoinsMutable.Remove(itemId);
        }
    }

    // ── Freeze ──────────────────────────────────────────────────────────

    /// <summary>
    /// Called after all mods finish PostSetupContent. Freezes internal
    /// collections into read-only views. After this call, content is immutable.
    /// </summary>
    internal void Freeze()
    {
        lock (LockObj)
        {
            _frozen = true;
            Items = new ReadOnlyDictionary<string, ItemType>(ItemsMutable);
            Blocks = new ReadOnlyDictionary<string, BlockInfo>(BlocksMutable);
            Entities = new ReadOnlyDictionary<string, EntityType>(EntitiesMutable);
            Buffs = new ReadOnlyDictionary<string, BuffData>(BuffsMutable);
            Achievements = new ReadOnlyDictionary<string, AchievementData>(AchievementsMutable);
            Biomes = new ReadOnlyDictionary<string, BiomeInfo>(BiomesMutable);
            SpawnPools = new ReadOnlyDictionary<string, SpawnPool>(SpawnPoolsMutable);
            Recipes = RecipesMutable.AsReadOnly();
            LootTables = new ReadOnlyDictionary<string, LootEntry[]>(LootTablesMutable);

            ItemIcons = ItemIconsMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ItemPrices = ItemPricesMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ItemAutoReuse = ItemAutoReuseMutable.ToFrozenSet(StringComparer.Ordinal);
            ItemChannelItems = ItemChannelMutable.ToFrozenSet(StringComparer.Ordinal);
            ItemUseSounds = ItemUseSoundsMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ItemToolStats = ItemToolStatsMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ItemRarities = ItemRaritiesMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ItemExpertFlags = ItemExpertFlagsMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ItemResearchCounts = ItemResearchCountsMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ShimmerDirect = ShimmerDirectMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ShimmerCountsAsItem = ShimmerCountsAsItemMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ShimmerCountsAsItemForDecraft = ShimmerCountsAsItemForDecraftMutable.ToFrozenDictionary(StringComparer.Ordinal);
            ShimmerPostMoonlord = ShimmerPostMoonlordMutable.ToFrozenSet(StringComparer.Ordinal);
            ShimmerCommonCoins = ShimmerCommonCoinsMutable.ToFrozenSet(StringComparer.Ordinal);
        }
    }
}
