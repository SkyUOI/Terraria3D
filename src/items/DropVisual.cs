using Godot;
using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>Shared world-drop art. The owner retains physics and pickup authority.</summary>
internal static class DropVisual
{
    private const string Directory = "res://src/items/models/";
    private static readonly HashSet<string> Models = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> ModelsByLower = new(StringComparer.OrdinalIgnoreCase);
    // Content item IDs that intentionally differ from their vanilla model stem.
    private static readonly Dictionary<string, string> ModelAliases = new(StringComparer.Ordinal)
    {
        ["LeatherWhip"] = "BlandWhip",
    };

    public static void Register(content.TerrariaMod mod)
    {
        Models.Clear();
        ModelsByLower.Clear();
        var existingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in mod.Registry.ItemsMutable.Keys)
            existingIds.Add(key);
        foreach (var (registeredId, modelId) in ModelAliases)
        {
            if (mod.Registry.ItemsMutable.ContainsKey(registeredId))
                existingIds.Add(modelId);
        }
        foreach (string pickup in new[] { "Heart", "Star" })
        {
            if (mod.Registry.ItemsMutable.ContainsKey(pickup)) continue;
            mod.AddItem(pickup, new ItemType(pickup, ItemCategory.Material, 1));
            existingIds.Add(pickup);
        }
        foreach (string file in ResourceLoader.ListDirectory(Directory))
        {
            if (!file.EndsWith(".res", StringComparison.Ordinal)) continue;
            string id = file[..^4];
            Models.Add(id);
            ModelsByLower.TryAdd(id, id);
            // Vanilla Item.SetDefaults turns deprecated IDs to air; icon-only/hidden IDs have
            // no acquisition path. Keep their .res art for audit/showcase but never register them.
            if (VanillaInternalOnlyItems.IsUnavailable(id)) continue;
            // Preserve explicitly registered items, including case-only aliases
            // (BandOfRegeneration/CloudInABottle/WandOfSparking) and LeatherWhip/BlandWhip.
            if (existingIds.Contains(id)) continue;
            if (PlayerAppearance.IsDyeItem(id))
                mod.AddItem(id, new ItemType(id, ItemCategory.Consumable, 99, IsConsumable: true,
                    Tooltip: "Applies a dye tint to equipped armor"));
            else
                mod.AddItem(id, new ItemType(id, ItemCategory.Material, 9999)); // Item.CommonMaxStack
            existingIds.Add(id);
        }
    }

    private static ArrayMesh? Model(string id)
    {
        string? key = ResolveModelKey(id);
        return key != null ? GD.Load<ArrayMesh>($"{Directory}{key}.res") : null;
    }

    private static string? ResolveModelKey(string id)
    {
        if (Models.Contains(id)) return id;
        if (ModelAliases.TryGetValue(id, out string? alias) && Models.Contains(alias)) return alias;
        return ModelsByLower.TryGetValue(id, out string? byLower) ? byLower : null;
    }

    internal static ArrayMesh? ModelFor(string id) => Model(id);

    public static Texture2D? Icon(string id) =>
        Model(id)?.GetMeta("inventory_icon").As<Texture2D>();

    private static bool TryResolveTerrainBlockId(string id, out string blockId)
    {
        blockId = string.Empty;
        if (string.IsNullOrEmpty(id) ||
            id.EndsWith("Ore", StringComparison.Ordinal) ||
            id is "Hellstone" or "Meteorite" or "Obsidian" or "Wood" or "Cactus" or "Cobweb" or "DontStarveShaderItem")
        {
            return false;
        }
        string? resolved = Blocks.BlockIdFromItem(id) ?? (id == "IceBlock" ? "Ice" : null);
        if (string.IsNullOrEmpty(resolved)) return false;
        blockId = resolved;
        return true;
    }

    private static Texture2D? ResolveDropIcon(string id) =>
        ItemArt.Icon(id) ?? Model(id)?.GetMeta("inventory_icon").As<Texture2D>();

    public static MeshInstance3D Create(string id)
    {
        var visual = new MeshInstance3D { Name = "DropVisual" };
        if (Model(id) is { } mesh)
        {
            var bounds = mesh.GetAabb();
            float longest = Mathf.Max(0.001f, bounds.Size[(int)bounds.Size.MaxAxisIndex()]);
            float maxExtent = mesh.HasMeta("terrain_block_drop")
                ? 0.30f
                : (mesh.HasMeta("terrain_platform_drop") ? 0.36f : 0.45f);
            float scale = Mathf.Min(0.0625f, maxExtent / longest);
            visual.Mesh = mesh;
            visual.Scale = Vector3.One * scale;
            BlockPalette.ApplyVoxelDropLighting(visual, mesh);
            return visual;
        }
        if (TryResolveTerrainBlockId(id, out string blockId) &&
            BlockPalette.GetOrCreateBlockDropMesh(blockId, id, ResolveDropIcon(id), out float blockScale) is { } blockMesh)
        {
            visual.Mesh = blockMesh;
            visual.Scale = Vector3.One * blockScale;
            return visual;
        }
        if (PlacedHouseItem.MeshFor(id) is { } placedMesh)
        {
            var bounds = placedMesh.GetAabb();
            float longest = Mathf.Max(0.001f, bounds.Size[(int)bounds.Size.MaxAxisIndex()]);
            float scale = Mathf.Min(0.0625f, 0.45f / longest);
            visual.Mesh = placedMesh;
            visual.Scale = Vector3.One * scale;
            BlockPalette.ApplyVoxelDropLighting(visual, placedMesh);
            return visual;
        }
        if (ItemArt.Icon(id) is not { } icon)
        {
            visual.Mesh = new BoxMesh { Size = Vector3.One * 0.25f };
            return visual;
        }
        visual.Mesh = new QuadMesh { Size = new Vector2(0.45f, 0.45f) };
        visual.MaterialOverride = new StandardMaterial3D
        {
            AlbedoTexture = icon,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        };
        return visual;
    }

    public static void Animate(MeshInstance3D visual, float time, float billboardHeight)
    {
        float height = billboardHeight;
        if (visual.Mesh is ArrayMesh mesh)
        {
            visual.Rotation = new Vector3(0, time, 0);
            height = 0.12f - mesh.GetAabb().GetCenter().Y * visual.Scale.Y;
        }
        visual.Position = Vector3.Up * (height + Mathf.Sin(time * 4f) * 0.06f);
    }
}
