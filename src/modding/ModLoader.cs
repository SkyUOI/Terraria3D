using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;
using Terraria3D.commands;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.modding.assembly;
using Terraria3D.modding.hooks;

namespace Terraria3D.modding;

/// <summary>
/// Main modloader orchestrator. Called from Main._Ready() to initialize
/// the mod system before the game starts.
///
/// Handles discovery, dependency resolution, assembly loading, lifecycle
/// dispatch, and unloading.
/// </summary>
public static class ModLoader
{
    private const string ModsDir = "user://Mods";
    private const string EnabledFile = "user://Mods/enabled.json";

    /// <summary>All currently loaded mods in load order.</summary>
    public static IReadOnlyList<Mod> LoadedMods { get; private set; } = Array.Empty<Mod>();

    /// <summary>The merged ContentRegistry containing all mod content.</summary>
    public static ContentRegistry Content { get; private set; } = new();

    /// <summary>True after <see cref="Initialize"/> has frozen <see cref="Content"/>.</summary>
    public static bool IsContentFrozen => _initialized && Content.IsFrozen;

    /// <summary>Optional filesystem override for the Mods root directory (used by isolated tests).</summary>
    internal static string? ModsDirectoryOverride { get; set; }

    private static string GetModsRoot() =>
        !string.IsNullOrEmpty(ModsDirectoryOverride)
            ? ModsDirectoryOverride
            : ProjectSettings.GlobalizePath(ModsDir);

    private sealed class DataOnlyMod : Mod { }

    private static readonly List<Mod> Mods = [];
    private static bool _initialized;

    // ── Initialization ──────────────────────────────────────────────────

    /// <summary>
    /// Initialize the modloader. Call once from a bootstrapper before
    /// the game starts. Idempotent — subsequent calls are no-ops.
    /// </summary>
    public static void Initialize()
    {
        if (_initialized)
            return;

        _initialized = true;
        GD.Print("[ModLoader] Initializing...");

        // 1. Load the built-in Terraria mod (always first)
        LoadBuiltInMod();

        // 2. Load enabled.json to get user-configured load order
        var loadOrder = LoadEnabledList();

        // 3. Discover mod directories on disk
        var modDirs = DiscoverMods();

        // 4. Resolve dependencies and determine load order
        var orderedDirs = ResolveLoadOrder(modDirs, loadOrder);

        // 5. Load each mod's assembly, instantiate Mod class, call Load()
        foreach (var dir in orderedDirs)
            LoadMod(dir);

        // 6. Call SetupContent on all mods (cross-mod recipes, etc.)
        foreach (var mod in Mods)
        {
            try { mod.SetupContent(); }
            catch (Exception ex)
            {
                GD.PushError($"[ModLoader] Error in {mod.Manifest.Name}.SetupContent(): {ex}");
            }
        }

        // 7. Call PostSetupContent on all mods
        foreach (var mod in Mods)
        {
            try { mod.PostSetupContent(); }
            catch (Exception ex)
            {
                GD.PushError(
                    $"[ModLoader] Error in {mod.Manifest.Name}.PostSetupContent(): {ex}");
            }
        }

        // 8. Freeze ContentRegistry into read-only views
        Content.Freeze();

        // 8b. Refresh icon caches and wire pure-data static registries
        items.ItemIcons.ClearCaches();
        items.ItemRegistry.SetRegistry(Content.Items);
        EntityRegistry.SetRegistry(Content.Entities);
        buffs.BuffRegistry.SetRegistry(Content.Buffs);
        achievements.AchievementRegistry.SetRegistry(Content.Achievements);
        BiomeRegistry.SetRegistry(Content.Biomes);
        entities.spawning.SpawnTables.SetRegistry(Content.SpawnPools);

        // 9. Wire up global hook instances
        WireGlobalHooks();

        LoadedMods = Mods.AsReadOnly();
        GD.Print($"[ModLoader] Loaded {Mods.Count} mod(s) successfully.");
    }

    // ── Unloading ───────────────────────────────────────────────────────

    /// <summary>
    /// Unload all mods. Called when returning to the main menu.
    /// Unloads in reverse load order.
    /// </summary>
    public static void UnloadAll()
    {
        GD.Print("[ModLoader] Unloading all mods...");

        HookManager.UnsubscribeAll("*");
        TShockCommandService.ClearModCommands();

        for (int i = Mods.Count - 1; i >= 0; i--)
        {
            try { Mods[i].Dispose(); }
            catch (Exception ex)
            {
                GD.PushError(
                    $"[ModLoader] Error unloading {Mods[i].Manifest.Name}: {ex}");
            }
        }

        foreach (var mod in Mods)
            mod.LoadContext?.Unload();

        Mods.Clear();
        Content = new ContentRegistry();
        _initialized = false;
        items.ItemIcons.ClearCaches();
        items.ItemRegistry.SetRegistry(Content.Items);
        EntityRegistry.SetRegistry(Content.Entities);
        buffs.BuffRegistry.SetRegistry(Content.Buffs);
        achievements.AchievementRegistry.SetRegistry(Content.Achievements);
        BiomeRegistry.SetRegistry(Content.Biomes);
        entities.spawning.SpawnTables.SetRegistry(Content.SpawnPools);

        GD.Print("[ModLoader] All mods unloaded.");
    }

    // ── Public helpers ──────────────────────────────────────────────────

    /// <summary>
    /// Discover all mod directories (not loaded, just on disk).
    /// </summary>
    public static List<string> DiscoverModDirectories()
    {
        var dirs = new List<string>();
        string modsRoot = GetModsRoot();
        if (!Directory.Exists(modsRoot))
            return dirs;

        foreach (var dir in Directory.GetDirectories(modsRoot))
        {
            if (File.Exists(Path.Combine(dir, "manifest.json")))
                dirs.Add(dir);
        }

        return dirs;
    }

    /// <summary>
    /// Parse a manifest.json from a mod directory without loading the mod.
    /// </summary>
    public static ModManifest? ReadManifest(string modDir)
    {
        string manifestPath = Path.Combine(modDir, "manifest.json");
        if (!File.Exists(manifestPath))
            return null;

        return JsonSerializer.Deserialize<ModManifest>(
            File.ReadAllText(manifestPath));
    }

    // ── Built-in mod ────────────────────────────────────────────────────

    private static void LoadBuiltInMod()
    {
        // The built-in mod is created directly (no DLL loading needed).
        // It is compiled into the game assembly and always loads first.
        var terrariaMod = new content.TerrariaMod();
        terrariaMod.Registry = Content;

        try { terrariaMod.Load(); }
        catch (Exception ex)
        {
            GD.PushError($"[ModLoader] Error in built-in mod Load(): {ex}");
            throw;
        }

        Mods.Add(terrariaMod);
        GD.Print("[ModLoader] Loaded built-in: Terraria3D");
    }

    // ── Mod discovery ───────────────────────────────────────────────────

    private static List<string> DiscoverMods()
    {
        var dirs = new List<string>();
        string modsRoot = GetModsRoot();
        if (!Directory.Exists(modsRoot))
        {
            GD.Print($"[ModLoader] Mods directory not found: {modsRoot}");
            return dirs;
        }

        foreach (var dir in Directory.GetDirectories(modsRoot))
        {
            if (File.Exists(Path.Combine(dir, "manifest.json")))
                dirs.Add(dir);
        }

        GD.Print($"[ModLoader] Discovered {dirs.Count} mod(s) on disk.");
        return dirs;
    }

    // ── Load a single mod ───────────────────────────────────────────────

    private static void LoadMod(string modDir)
    {
        string manifestPath = Path.Combine(modDir, "manifest.json");
        var manifest = JsonSerializer.Deserialize<ModManifest>(
            File.ReadAllText(manifestPath))
            ?? throw new InvalidOperationException(
                $"Failed to parse manifest.json in {modDir}");

        string dllPath = Path.Combine(modDir, $"{manifest.Name}.dll");
        string dataDir = Path.Combine(modDir, "Data");
        bool hasDll = File.Exists(dllPath);
        bool hasData = Directory.Exists(dataDir);

        if (!hasDll && !hasData)
            throw new FileNotFoundException(
                $"Mod '{manifest.Name}' has neither DLL ({dllPath}) nor Data directory ({dataDir}).");

        Mod mod;
        ModAssemblyLoadContext? context = null;
        if (hasDll)
        {
            // Create isolated AssemblyLoadContext for this mod
            context = new ModAssemblyLoadContext(modDir);
            var assembly = context.LoadFromAssemblyPath(dllPath);

            // Find class extending Mod
            var modType = assembly.GetExportedTypes()
                .FirstOrDefault(t => t.IsClass && !t.IsAbstract && typeof(Mod).IsAssignableFrom(t))
                ?? throw new InvalidOperationException(
                    $"No concrete class extending Mod found in {manifest.Name}. " +
                    "Create a class that inherits from Terraria3D.modding.Mod.");

            mod = (Mod)Activator.CreateInstance(modType)!;
        }
        else
        {
            mod = new DataOnlyMod();
        }

        mod.Manifest = manifest;
        mod.ModPath = modDir;
        mod.LoadContext = context;
        mod.Registry = Content;
        mod.Resources = new ModResourceLoader(modDir);

        if (hasData)
            DataPackLoader.LoadDirectory(Content, dataDir, mod);

        try { mod.Load(); }
        catch (Exception ex)
        {
            GD.PushError($"[ModLoader] Error in {manifest.Name}.Load(): {ex}");
            context?.Unload();
            throw;
        }

        Mods.Add(mod);
        GD.Print(hasDll
            ? $"[ModLoader] Loaded: {manifest.Name} v{manifest.Version}"
            : $"[ModLoader] Loaded data mod: {manifest.Name} v{manifest.Version}");
    }

    // ── Dependency resolution ───────────────────────────────────────────

    private static List<string> ResolveLoadOrder(
        List<string> modDirs,
        List<(string Name, int Priority)> loadOrder)
    {
        if (modDirs.Count == 0)
            return [];

        // Parse all manifests
        var manifests = new Dictionary<string, ModManifest>();
        foreach (var dir in modDirs)
        {
            var manifest = ReadManifest(dir);
            if (manifest != null)
                manifests[Path.GetFileName(dir)] = manifest;
        }

        // Validate dependencies
        foreach (var (dirName, manifest) in manifests)
        {
            foreach (var dep in manifest.Dependencies ?? [])
            {
                if (!manifests.ContainsKey(dep.Name))
                    throw new InvalidOperationException(
                        $"Mod '{manifest.Name}' depends on '{dep.Name}' " +
                        "which is not installed.");
                if (dep.Version != null &&
                    !SemVerSatisfies(manifests[dep.Name].Version, dep.Version))
                    throw new InvalidOperationException(
                        $"Mod '{manifest.Name}' requires {dep.Name} {dep.Version}, " +
                        $"but {manifests[dep.Name].Version} is installed.");
            }

            // Check conflicts
            foreach (var conflict in manifest.Conflicts ?? [])
            {
                if (manifests.ContainsKey(conflict.Name))
                    throw new InvalidOperationException(
                        $"Mod '{manifest.Name}' conflicts with '{conflict.Name}' " +
                        "which is also installed.");
            }
        }

        // Build user priority lookup from enabled.json (name or directory name -> priority)
        var userPriorities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, priority) in loadOrder)
            userPriorities[name] = priority;

        // Topological sort: Kahn's algorithm, honoring enabled.json order within each tier
        var sorted = TopologicalSort(manifests, userPriorities);

        // Within same tier, sort by user priority then manifest loadPriority
        return sorted.Select(name =>
            modDirs.First(d => Path.GetFileName(d) == name)).ToList();
    }

    private static List<string> TopologicalSort(
        Dictionary<string, ModManifest> manifests,
        Dictionary<string, int> userPriorities)
    {
        // Build adjacency: A depends on B → edge B→A (B must load first)
        var inDegree = new Dictionary<string, int>();
        var adj = new Dictionary<string, List<string>>();

        foreach (var name in manifests.Keys)
        {
            inDegree[name] = 0;
            adj[name] = [];
        }

        foreach (var (name, manifest) in manifests)
        {
            foreach (var dep in manifest.Dependencies ?? [])
            {
                if (manifests.ContainsKey(dep.Name))
                {
                    adj[dep.Name].Add(name);
                    inDegree[name]++;
                }
            }
        }

        // Start with nodes that have no unsatisfied dependencies
        var queue = new Queue<string>(
            inDegree.Where(kv => kv.Value == 0).Select(kv => kv.Key));

        var sorted = new List<string>();
        while (queue.Count > 0)
        {
            // Within the same topological tier, sort by enabled.json priority (if configured),
            // falling back to manifest LoadPriority and then deterministic name order.
            var tier = queue
                .OrderBy(n =>
                    userPriorities.TryGetValue(manifests[n].Name, out int byModName)
                        ? byModName
                        : userPriorities.TryGetValue(n, out int byDirName)
                            ? byDirName
                            : manifests[n].LoadPriority)
                .ThenBy(n => n, StringComparer.Ordinal)
                .ToList();
            queue.Clear();

            foreach (var node in tier)
            {
                sorted.Add(node);
                foreach (var neighbor in adj[node])
                {
                    inDegree[neighbor]--;
                    if (inDegree[neighbor] == 0)
                        queue.Enqueue(neighbor);
                }
            }
        }

        if (sorted.Count != manifests.Count)
        {
            var remaining = manifests.Keys.Except(sorted).ToList();
            throw new InvalidOperationException(
                "Circular dependency detected among mods: " +
                string.Join(", ", remaining));
        }

        return sorted;
    }

    // ── Global hook wiring ──────────────────────────────────────────────

    private static void WireGlobalHooks()
    {
        foreach (var mod in Mods)
        {
            if (mod.GlobalItemInstance != null)
            {
                var gi = mod.GlobalItemInstance;
                HookManager.Subscribe(
                    "ModifyItemDamage",
                    (Func<string, int, DamageType, int>)gi.ModifyDamage,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnUseItem",
                    (Func<string, Player, bool>)gi.OnUseItem,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnHitEntity",
                    (Action<string, IDamageable, int, DamageType>)gi.OnHitEntity,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnHoldItem",
                    (Action<string, Player, double>)gi.OnHoldItem,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "ModifyTooltip",
                    (Action<string, List<string>>)gi.ModifyTooltip,
                    mod.Manifest.Name);
            }

            if (mod.GlobalEntityInstance != null)
            {
                var ge = mod.GlobalEntityInstance;
                HookManager.Subscribe(
                    "OnSpawn",
                    (Action<Entity>)ge.OnSpawn,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "ModifyEntityDamage",
                    (Func<Entity, int, DamageType, int>)ge.ModifyDamage,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnPreKill",
                    (Action<Entity>)ge.OnPreKill,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnKill",
                    (Action<Entity>)ge.OnKill,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "ModifyLoot",
                    (Action<Entity, List<LootEntry>>)ge.ModifyLoot,
                    mod.Manifest.Name);
            }

            if (mod.GlobalWorldInstance != null)
            {
                var gw = mod.GlobalWorldInstance;
                HookManager.Subscribe(
                    "ModifyChunk",
                    (Action<VoxelBuffer, Vector3I, int>)gw.ModifyChunk,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnBlockPlaced",
                    (Action<string, Vector3I, Player>)gw.OnBlockPlaced,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "OnBlockBroken",
                    (Action<string, Vector3I, Player>)gw.OnBlockBroken,
                    mod.Manifest.Name);
                HookManager.Subscribe(
                    "CanPlaceBlock",
                    (Func<string, Vector3I, Player, bool>)gw.CanPlaceBlock,
                    mod.Manifest.Name);
            }
        }
    }

    // ── Enabled list persistence ────────────────────────────────────────

    private static List<(string Name, int Priority)> LoadEnabledList()
    {
        string path = !string.IsNullOrEmpty(ModsDirectoryOverride)
            ? Path.Combine(ModsDirectoryOverride, "enabled.json")
            : ProjectSettings.GlobalizePath(EnabledFile);
        if (!File.Exists(path))
            return [];

        try
        {
            var entries = JsonSerializer.Deserialize<List<EnabledModEntry>>(
                File.ReadAllText(path));
            return entries?.Select(e => (e.Name, e.Priority)).ToList() ?? [];
        }
        catch (Exception ex)
        {
            GD.PushError($"[ModLoader] Failed to parse enabled.json: {ex}");
            return [];
        }
    }

    private record EnabledModEntry(string Name, int Priority, bool Enabled);

    // ── SemVer utilities ────────────────────────────────────────────────

    /// <summary>
    /// Check if an installed version satisfies a version constraint.
    /// Supports: &gt;=, &lt;=, &gt;, &lt;, =, and ^ (compatible).
    /// </summary>
    private static bool SemVerSatisfies(string installed, string constraint)
    {
        if (string.IsNullOrEmpty(constraint))
            return true;

        var installedParts = installed.Split('-')[0]
            .Split('.').Select(p => int.TryParse(p, out var v) ? v : 0).ToArray();
        var installedVer = new Version(
            installedParts.Length > 0 ? installedParts[0] : 0,
            installedParts.Length > 1 ? installedParts[1] : 0,
            installedParts.Length > 2 ? installedParts[2] : 0);

        string range = constraint.Trim();

        if (range.StartsWith(">="))
            return installedVer >= ParseVersion(range[2..]);
        if (range.StartsWith("<="))
            return installedVer <= ParseVersion(range[2..]);
        if (range.StartsWith(">"))
            return installedVer > ParseVersion(range[1..]);
        if (range.StartsWith("<"))
            return installedVer < ParseVersion(range[1..]);
        if (range.StartsWith("^"))
        {
            var min = ParseVersion(range[1..]);
            // ^X.Y.Z means >= X.Y.Z and < (X+1).0.0
            var max = new Version(min.Major + 1, 0, 0);
            return installedVer >= min && installedVer < max;
        }
        if (range.StartsWith("="))
            return installedVer == ParseVersion(range[1..]);

        // Exact match
        return installedVer == ParseVersion(range);
    }

    private static Version ParseVersion(string v)
    {
        var parts = v.Trim().Split('.')
            .Select(p => int.TryParse(p, out var val) ? val : 0).ToArray();
        return new Version(
            parts.Length > 0 ? parts[0] : 0,
            parts.Length > 1 ? parts[1] : 0,
            parts.Length > 2 ? parts[2] : 0);
    }

    // ── .tmod installation ──────────────────────────────────────────────

    /// <summary>
    /// Install a mod from a .tmod archive. Extracts the contents to
    /// <c>Mods/&lt;ModName&gt;/</c> and returns the mod directory path.
    /// </summary>
    /// <param name="tmodPath">Absolute path to the .tmod file.</param>
    /// <returns>The path to the extracted mod directory.</returns>
    public static string InstallMod(string tmodPath)
    {
        if (!File.Exists(tmodPath))
            throw new FileNotFoundException($"Mod archive not found: {tmodPath}");

        string modsRoot = ProjectSettings.GlobalizePath(ModsDir);
        Directory.CreateDirectory(modsRoot);

        // Extract to a temp directory first, then move to final location
        string tempDir = Path.Combine(modsRoot, "_extract_temp");
        if (Directory.Exists(tempDir))
            Directory.Delete(tempDir, true);

        System.IO.Compression.ZipFile.ExtractToDirectory(tmodPath, tempDir);

        // Read manifest to get mod name
        string manifestPath = Path.Combine(tempDir, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            Directory.Delete(tempDir, true);
            throw new InvalidOperationException(
                "Invalid .tmod: manifest.json not found in archive.");
        }

        var manifest = JsonSerializer.Deserialize<ModManifest>(
            File.ReadAllText(manifestPath));
        if (manifest == null)
        {
            Directory.Delete(tempDir, true);
            throw new InvalidOperationException("Invalid .tmod: failed to parse manifest.json.");
        }

        // Move to final directory (overwrite if exists)
        string destDir = Path.Combine(modsRoot, manifest.Name);
        if (Directory.Exists(destDir))
            Directory.Delete(destDir, true);

        Directory.Move(tempDir, destDir);

        GD.Print($"[ModLoader] Installed mod: {manifest.Name} to {destDir}");
        return destDir;
    }

    /// <summary>
    /// Install a mod from a raw .dll file and an optional manifest.json.
    /// Creates a minimal mod directory structure.
    /// </summary>
    public static string InstallModFromDll(
        string dllPath, string? manifestPath = null)
    {
        if (!File.Exists(dllPath))
            throw new FileNotFoundException($"DLL not found: {dllPath}");

        string modsRoot = ProjectSettings.GlobalizePath(ModsDir);
        Directory.CreateDirectory(modsRoot);

        string modName = Path.GetFileNameWithoutExtension(dllPath);

        ModManifest manifest;
        if (manifestPath != null && File.Exists(manifestPath))
        {
            manifest = JsonSerializer.Deserialize<ModManifest>(
                File.ReadAllText(manifestPath))!;
        }
        else
        {
            manifest = new ModManifest(
                Name: modName,
                DisplayName: modName,
                Version: "1.0.0",
                Author: "Unknown");
        }

        string destDir = Path.Combine(modsRoot, manifest.Name);
        if (Directory.Exists(destDir))
            Directory.Delete(destDir, true);
        Directory.CreateDirectory(destDir);

        // Copy DLL
        File.Copy(dllPath, Path.Combine(destDir, $"{manifest.Name}.dll"), overwrite: true);

        // Write manifest
        File.WriteAllText(
            Path.Combine(destDir, "manifest.json"),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions
            {
                WriteIndented = true,
            }));

        GD.Print($"[ModLoader] Installed mod from DLL: {manifest.Name} to {destDir}");
        return destDir;
    }
}
