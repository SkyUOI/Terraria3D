using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;
using Terraria3D.buffs;
using Terraria3D.commands;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;
using Terraria3D.modding.assembly;
using Terraria3D.modding.hooks;

namespace Terraria3D.modding;

/// <summary>
/// Base class every mod derives from. The modloader discovers this class
/// via assembly reflection, instantiates it, and calls lifecycle hooks
/// in order. One instance per loaded mod.
///
/// Content registration methods (AddItem, AddBlock, etc.) are only valid
/// during <see cref="Load"/> and <see cref="SetupContent"/>.
/// </summary>
public abstract class Mod : IDisposable
{
    /// <summary>Manifest parsed from the mod's manifest.json.</summary>
    public ModManifest Manifest { get; internal set; } = null!;

    /// <summary>Absolute path to the mod's directory on disk.</summary>
    public string ModPath { get; internal set; } = "";

    /// <summary>The AssemblyLoadContext this mod lives in.</summary>
    internal ModAssemblyLoadContext? LoadContext { get; set; }

    /// <summary>The shared ContentRegistry. Writable during Load/SetupContent.</summary>
    internal ContentRegistry Registry { get; set; } = null!;

    /// <summary>
    /// Resource loader for this mod's Resources/ directory.
    /// Available after the mod is loaded.
    /// </summary>
    public ModResourceLoader? Resources { get; internal set; }

    // ── Lifecycle hooks (override in subclass) ──────────────────────────

    /// <summary>
    /// Called after the mod assembly is loaded. Use for one-time
    /// initialization and content registration. Other mods may not
    /// be loaded yet — do not reference cross-mod content here.
    /// </summary>
    public virtual void Load() { }

    /// <summary>
    /// Called after ALL mods have finished Load(). Use for cross-mod
    /// content: recipes referencing other mods' items, loot tables,
    /// spawn pools referencing other mods' entities.
    /// </summary>
    public virtual void SetupContent() { }

    /// <summary>
    /// Called after ALL mods have finished SetupContent(). Use for
    /// final validation or post-setup initialization.
    /// </summary>
    public virtual void PostSetupContent() { }

    /// <summary>
    /// Called when the mod is about to be unloaded (return to main menu,
    /// disable mod, etc.). Release resources, unsubscribe from hooks,
    /// unpatch Harmony patches.
    /// </summary>
    public virtual void Unload() { }

    // ── Content registration helpers (call in Load / SetupContent) ──────
    //
    // protected internal keeps the normal derived-mod API while letting the
    // built-in vanilla mod's content modules (same assembly) compose these
    // registrations without routing everything through one giant Mod class.

    /// <summary>Register a new item type.</summary>
    protected internal void AddItem(string id, ItemType data) => Registry.RegisterItem(id, data);

    /// <summary>Replace an already-registered item definition before content freezes.</summary>
    protected internal void ReplaceItem(string id, ItemType data) => Registry.ReplaceItem(id, data);

    /// <summary>Modify an already-registered item definition before content freezes.</summary>
    protected internal void ModifyItem(string id, Func<ItemType, ItemType> modifier) =>
        Registry.ModifyItem(id, modifier);

    /// <summary>Register or override an item's sprite icon metadata.</summary>
    protected internal void SetItemIcon(string id, string sprite, int verticalFrames = 1, int numericId = 0) =>
        Registry.SetItemIcon(id, new ItemIconInfo(sprite, numericId, verticalFrames));

    /// <summary>Register or override an item's direct texture icon.</summary>
    protected internal void SetItemIcon(string id, Texture2D texture, int numericId = 0) =>
        Registry.SetItemIcon(id, new ItemIconInfo("", numericId, 1, texture));

    /// <summary>Set or clear an item's base copper buy price (0 or negative removes).</summary>
    protected internal void SetItemPrice(string id, int copper) => Registry.SetItemPrice(id, copper);

    /// <summary>Set whether an item has intrinsic vanilla auto-reuse.</summary>
    protected internal void SetItemAutoReuse(string id, bool enabled = true) =>
        Registry.SetItemAutoReuse(id, enabled);

    /// <summary>Set whether an item is channeled.</summary>
    protected internal void SetItemChannel(string id, bool enabled = true) =>
        Registry.SetItemChannel(id, enabled);

    /// <summary>Set or clear pickaxe/axe/hammer tool stats for an item.</summary>
    protected internal void SetItemToolStats(string id, ToolStats stats) =>
        Registry.SetItemToolStats(id, stats);

    /// <summary>Set an item's tooltip rarity (and optional Expert rainbow override).</summary>
    protected internal void SetItemRarity(string id, int rarity, bool? isExpert = null) =>
        Registry.SetItemRarity(id, rarity, isExpert);

    /// <summary>Set or clear an item's Journey mode research requirement.</summary>
    protected internal void SetItemResearchCount(string id, int count) =>
        Registry.SetItemResearchCount(id, count);

    /// <summary>Set or clear a direct Shimmer transform mapping.</summary>
    protected internal void SetShimmerTransform(string fromId, string? toId, bool? postMoonlord = null) =>
        Registry.SetShimmerDirect(fromId, toId, postMoonlord);

    /// <summary>Set or clear a Shimmer equivalence mapping (optionally decraft-only).</summary>
    protected internal void SetShimmerCountsAs(string itemId, string? equivalentId, bool forDecraft = false) =>
        Registry.SetShimmerCountsAs(itemId, equivalentId, forDecraft);

    /// <summary>Set or clear whether an item counts as a Shimmer common coin.</summary>
    protected internal void SetShimmerCommonCoin(string itemId, bool enabled = true) =>
        Registry.SetShimmerCommonCoin(itemId, enabled);

    /// <summary>Register a new block type.</summary>
    protected internal void AddBlock(string id, BlockInfo data) => Registry.RegisterBlock(id, data);

    /// <summary>Register a new entity type.</summary>
    protected internal void AddEntity(string id, EntityType data) => Registry.RegisterEntity(id, data);

    /// <summary>Replace an already-registered entity definition before content freezes.</summary>
    protected internal void ReplaceEntity(string id, EntityType data) => Registry.ReplaceEntity(id, data);

    /// <summary>Modify an already-registered entity definition before content freezes.</summary>
    protected internal void ModifyEntity(string id, Func<EntityType, EntityType> modifier) =>
        Registry.ModifyEntity(id, modifier);

    /// <summary>Register a new buff type.</summary>
    protected internal void AddBuff(string id, BuffData data) => Registry.RegisterBuff(id, data);

    /// <summary>Replace an already-registered buff definition before content freezes.</summary>
    protected internal void ReplaceBuff(string id, BuffData data) => Registry.ReplaceBuff(id, data);

    /// <summary>Register a new achievement.</summary>
    protected internal void AddAchievement(string id, AchievementData data) =>
        Registry.RegisterAchievement(id, data);

    /// <summary>Register a new biome type.</summary>
    protected internal void AddBiome(string id, BiomeInfo data) => Registry.RegisterBiome(id, data);

    /// <summary>Register a spawn pool.</summary>
    protected internal void AddSpawnPool(string key, SpawnPool pool) =>
        Registry.RegisterSpawnPool(key, pool);

    /// <summary>Register a crafting recipe.</summary>
    protected internal void AddRecipe(Recipe recipe) => Registry.RegisterRecipe(recipe);

    /// <summary>Remove matching crafting recipes before content freezes.</summary>
    protected internal int RemoveRecipes(Predicate<Recipe> match) => Registry.RemoveRecipes(match);

    /// <summary>Register loot table entries for an entity.</summary>
    protected internal void AddLootTable(string entityId, LootEntry[] entries) =>
        Registry.RegisterLootTable(entityId, entries);

    /// <summary>Replace or create loot table entries for an entity.</summary>
    protected internal void ReplaceLootTable(string entityId, LootEntry[] entries) =>
        Registry.ReplaceLootTable(entityId, entries);

    /// <summary>Append loot table entries to an entity's drop table.</summary>
    protected internal void AppendLootTable(string entityId, LootEntry[] entries) =>
        Registry.AppendLootTable(entityId, entries);

    /// <summary>Register a custom chat/console command contributed by this mod.</summary>
    protected internal void AddCommand(CommandDefinition command) =>
        TShockCommandService.RegisterModCommand(command);

    // ── Global hook instances ───────────────────────────────────────────

    /// <summary>
    /// Set in Load() to receive item-related game events for ALL items.
    /// The modloader discovers this automatically.
    /// </summary>
    protected GlobalItem? GlobalItem { get; set; }
    internal GlobalItem? GlobalItemInstance => GlobalItem;

    /// <summary>
    /// Set in Load() to receive entity-related game events for ALL entities.
    /// </summary>
    protected GlobalEntity? GlobalEntity { get; set; }
    internal GlobalEntity? GlobalEntityInstance => GlobalEntity;

    /// <summary>
    /// Set in Load() to receive world/block-related game events.
    /// </summary>
    protected GlobalWorld? GlobalWorld { get; set; }
    internal GlobalWorld? GlobalWorldInstance => GlobalWorld;

    // ── Utility shortcuts ───────────────────────────────────────────────

    /// <summary>
    /// Load a Godot resource from this mod's Resources/ directory.
    /// Example: <c>LoadResource&lt;Texture2D&gt;("Textures/MyIcon.png")</c>
    /// </summary>
    public T LoadResource<T>(string relativePath) where T : Resource
    {
        string fullPath = System.IO.Path.Combine(ModPath, "Resources", relativePath);
        return GD.Load<T>(ProjectSettings.LocalizePath(fullPath));
    }

    /// <summary>
    /// Load a PackedScene from this mod's Resources/Scenes/ directory.
    /// Example: <c>LoadScene("MyBoss.tscn")</c>
    /// </summary>
    public PackedScene LoadScene(string sceneName) =>
        LoadResource<PackedScene>($"Scenes/{sceneName}");

    /// <summary>
    /// Subscribe a delegate to a named game hook. Prefer using
    /// <see cref="GlobalItem"/>, <see cref="GlobalEntity"/>, or
    /// <see cref="GlobalWorld"/> for standard hooks — this is for
    /// custom hooks fired by other mods.
    /// </summary>
    protected void Subscribe(string hookName, Delegate handler) =>
        HookManager.Subscribe(hookName, handler, Manifest.Name);

    private readonly List<ModHarmony> _harmonies = [];

    /// <summary>
    /// Create a Harmony IL-patching wrapper scoped to this mod. All created instances are
    /// automatically unpatched when the mod is disposed/unloaded.
    /// </summary>
    protected ModHarmony CreateHarmony(string? id = null)
    {
        var harmony = new ModHarmony(id ?? Manifest?.Name ?? GetType().Name);
        _harmonies.Add(harmony);
        return harmony;
    }

    public virtual void Dispose()
    {
        try
        {
            Unload();
        }
        finally
        {
            for (int i = _harmonies.Count - 1; i >= 0; i--)
            {
                try { _harmonies[i].Dispose(); }
                catch (Exception ex)
                {
                    GD.PushError($"[Mod] Error unpatching Harmony for {Manifest?.Name}: {ex}");
                }
            }
            _harmonies.Clear();
        }
    }
}
