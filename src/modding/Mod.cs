using System;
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

    /// <summary>Register a new block type.</summary>
    protected internal void AddBlock(string id, BlockInfo data) => Registry.RegisterBlock(id, data);

    /// <summary>Register a new entity type.</summary>
    protected internal void AddEntity(string id, EntityType data) => Registry.RegisterEntity(id, data);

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

    /// <summary>Register loot table entries for an entity.</summary>
    protected internal void AddLootTable(string entityId, LootEntry[] entries) =>
        Registry.RegisterLootTable(entityId, entries);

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

    public virtual void Dispose() => Unload();
}
