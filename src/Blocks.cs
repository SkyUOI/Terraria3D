using System.Collections.Generic;
using System.Collections.Frozen;
using System.Linq;
using Godot;

namespace Terraria3D;

/// <summary>Per-block gameplay properties, independent of the voxel model.</summary>
public record BlockInfo(
    string Name,
    float Hardness = 1f,
    bool IsSolid = true,
    bool CanPlace = true,
    string? BiomeAffiliation = null
);

/// <summary>
/// Single entry point for all block-related queries — model indices, gameplay
/// metadata, and registration. Model indices are resolved automatically from
/// blocks_library.tres by converting the block ID to lowercase.
/// </summary>
public static class Blocks
{
    /// <summary>The loaded VoxelBlockyLibrary resource.</summary>
    public static VoxelBlockyLibrary Library { get; }

    /// <summary>
    /// Backing registry. Initialized from <see cref="modding.ModLoader.Content"/>
    /// after mod loading completes.
    /// </summary>
    private static System.Collections.Generic.IReadOnlyDictionary<string, BlockInfo>? _registry;

    private static FrozenDictionary<string, int> _models = FrozenDictionary<string, int>.Empty;
    private static FrozenDictionary<int, string> _ids = FrozenDictionary<int, string>.Empty;

    /// <summary>
    /// Set by <see cref="modding.ModLoader"/> after mod loading.
    /// Returns the frozen ContentRegistry block dictionary.
    /// </summary>
    internal static void SetRegistry(
        System.Collections.Generic.IReadOnlyDictionary<string, BlockInfo> registry)
    {
        // Read Godot resources on the main thread, before the generator workers start.
        BlockPalette.Install(Library);
        var models = new Dictionary<string, int>();
        var ids = new Dictionary<int, string>();
        foreach (var id in registry.Keys)
        {
            int model = Library.GetModelIndexFromResourceName(id.ToLowerInvariant());
            if (model < 0) continue;
            models[id] = model;
            ids[model] = id;
        }
        _registry = registry;
        _models = models.ToFrozenDictionary();
        _ids = ids.ToFrozenDictionary();
    }

    static Blocks()
    {
        Library = GD.Load<VoxelBlockyLibrary>("res://src/blocks_library.tres");
    }

    /// <summary>Get the voxel model index for a block ID.</summary>
    public static int Model(string id) => _models.GetValueOrDefault(id, 0);

    public static string Id(int model) => _ids.GetValueOrDefault(model, "Air");

    /// <summary>Get gameplay metadata for a block ID.</summary>
    public static BlockInfo Info(string id)
    {
        if (_registry != null && _registry.TryGetValue(id, out var info))
            return info;
        // Fallback for pre-initialization: return Air
        return new BlockInfo("Air", Hardness: 0f, IsSolid: false, CanPlace: false);
    }

    /// <summary>Check whether a block ID is registered.</summary>
    public static bool Exists(string id) =>
        _registry?.ContainsKey(id) ?? false;

    public static IEnumerable<string> AllIds =>
        _registry?.Keys ?? Enumerable.Empty<string>();

    /// <summary>Map a broken block ID to the item ID it drops (null if no drop).</summary>
    public static string? DropItemId(string blockId) => blockId switch
    {
        "Dirt" or "Grass" => "DirtBlock",
        "Stone" => "StoneBlock",
        "Sand" or "Sandstone" => "SandBlock",
        "Snow" or "Ice" => "SnowBlock",
        "Mud" => "MudBlock",
        "Trunk" or "Wood" => "Wood",
        "CopperOre" => "CopperOre",
        "IronOre" => "IronOre",
        "SilverOre" => "SilverOre",
        "GoldOre" => "GoldOre",
        "Obsidian" => "Obsidian",
        "HoneyBlock" => "HoneyBlock",
        "CrispyHoneyBlock" => "CrispyHoneyBlock",
        _ => null
    };

    /// <summary>Map a placeable item ID to its voxel block ID (null if not placeable).</summary>
    public static string? BlockIdFromItem(string itemId) => itemId switch
    {
        "DirtBlock" => "Dirt",
        "StoneBlock" => "Stone",
        "SandBlock" => "Sand",
        "SnowBlock" => "Snow",
        "MudBlock" => "Mud",
        "Wood" => "Wood",
        "CopperOre" => "CopperOre",
        "IronOre" => "IronOre",
        "SilverOre" => "SilverOre",
        "GoldOre" => "GoldOre",
        "Obsidian" => "Obsidian",
        "HoneyBlock" => "HoneyBlock",
        "CrispyHoneyBlock" => "CrispyHoneyBlock",
        _ => null
    };
}
