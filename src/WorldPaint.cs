using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>Optional color and coating applied to one voxel block or background wall.</summary>
public readonly record struct PaintCellData(int Color, int Coating);

/// <summary>
/// Per-world block/wall paint state. Color IDs and RGB values follow vanilla
/// <c>WorldGen.paintColor</c> (1..30) and <c>Item.paint/paintCoating</c>; coatings are
/// 1 = Illuminant (GlowPaint) and 2 = Echo (EchoCoating). Blocks/walls are stored per Main
/// and persist through <see cref="WorldPersistence"/>, with visual tinting via
/// <see cref="WorldPaintOverlay"/>.
/// </summary>
public static class WorldPaint
{
    private sealed class Store
    {
        public readonly Dictionary<Vector3I, PaintCellData> Blocks = new();
        public readonly Dictionary<(Vector3I Solid, Vector3I Normal), PaintCellData> Walls = new();
        public readonly Dictionary<Vector3I, bool> PendingEchoModels = new();
    }

    private static readonly ConditionalWeakTable<Main, Store> Stores = new();

    private static readonly Dictionary<string, (int Color, int Coating)> PaintItems = new()
    {
        ["RedPaint"] = (1, 0),
        ["OrangePaint"] = (2, 0),
        ["YellowPaint"] = (3, 0),
        ["LimePaint"] = (4, 0),
        ["GreenPaint"] = (5, 0),
        ["TealPaint"] = (6, 0),
        ["CyanPaint"] = (7, 0),
        ["SkyBluePaint"] = (8, 0),
        ["BluePaint"] = (9, 0),
        ["PurplePaint"] = (10, 0),
        ["VioletPaint"] = (11, 0),
        ["PinkPaint"] = (12, 0),
        ["DeepRedPaint"] = (13, 0),
        ["DeepOrangePaint"] = (14, 0),
        ["DeepYellowPaint"] = (15, 0),
        ["DeepLimePaint"] = (16, 0),
        ["DeepGreenPaint"] = (17, 0),
        ["DeepTealPaint"] = (18, 0),
        ["DeepCyanPaint"] = (19, 0),
        ["DeepSkyBluePaint"] = (20, 0),
        ["DeepBluePaint"] = (21, 0),
        ["DeepPurplePaint"] = (22, 0),
        ["DeepVioletPaint"] = (23, 0),
        ["DeepPinkPaint"] = (24, 0),
        ["BlackPaint"] = (25, 0),
        ["WhitePaint"] = (26, 0),
        ["GrayPaint"] = (27, 0),
        ["BrownPaint"] = (28, 0),
        ["ShadowPaint"] = (29, 0),
        ["NegativePaint"] = (30, 0),
        ["GlowPaint"] = (0, 1),
        ["EchoCoating"] = (0, 2),
    };

    private static Store For(Main main) => Stores.GetOrCreateValue(main);

    public static bool IsPaintOrCoating(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && PaintItems.ContainsKey(itemId);

    public static bool TryGetPaintForItem(string? itemId, out int color, out int coating)
    {
        if (!string.IsNullOrEmpty(itemId) && PaintItems.TryGetValue(itemId, out var spec))
        {
            color = spec.Color;
            coating = spec.Coating;
            return true;
        }
        color = 0;
        coating = 0;
        return false;
    }

    /// <summary>Vanilla Item.FindPaintOrCoating order: ammo slots first, then main inventory.</summary>
    public static ItemStack? FindPaintOrCoating(Inventory inventory)
    {
        foreach (var slot in inventory.Ammo)
            if (!slot.IsEmpty && IsPaintOrCoating(slot.ItemId))
                return slot;
        foreach (var slot in inventory.Main)
            if (!slot.IsEmpty && IsPaintOrCoating(slot.ItemId))
                return slot;
        return null;
    }

    /// <summary>Vanilla WorldGen.paintColor palette for paint IDs 1..30.</summary>
    public static Color PaintColor(int color)
    {
        static Color Rgb(int r, int g, int b, int a = 255) => new(r / 255f, g / 255f, b / 255f, a / 255f);
        return color switch
        {
            1 or 13 => Rgb(255, 0, 0),
            2 or 14 => Rgb(255, 127, 0),
            3 or 15 => Rgb(255, 255, 0),
            4 or 16 => Rgb(127, 255, 0),
            5 or 17 => Rgb(0, 255, 0),
            6 or 18 => Rgb(0, 255, 127),
            7 or 19 => Rgb(0, 255, 255),
            8 or 20 => Rgb(0, 127, 255),
            9 or 21 => Rgb(0, 0, 255),
            10 or 22 => Rgb(127, 0, 255),
            11 or 23 => Rgb(255, 0, 255),
            12 or 24 => Rgb(255, 0, 127),
            25 => Rgb(75, 75, 75),
            26 => Rgb(255, 255, 255),
            27 => Rgb(175, 175, 175),
            28 => Rgb(255, 178, 125),
            29 => Rgb(25, 25, 25),
            30 => Rgb(200, 200, 200, 150),
            _ => Colors.White,
        };
    }

    public static PaintCellData GetBlock(Main main, Vector3I cell) =>
        For(main).Blocks.TryGetValue(cell, out var value) ? value : default;

    public static void SetBlock(Main main, Vector3I cell, PaintCellData value,
        bool syncCoating = true, bool replicate = true)
    {
        if (value.Color == 0 && value.Coating == 0)
        {
            ClearBlock(main, cell, syncCoating, replicate);
            return;
        }
        bool hadEcho = GetBlock(main, cell).Coating == 2;
        For(main).Blocks[cell] = value;
        NotifyBlockChanged(main, cell, value);
        bool hasEcho = value.Coating == 2;
        if (syncCoating && hadEcho != hasEcho)
            SyncEchoCoatingModel(main, cell, hasEcho, replicate);
    }

    public static void ClearBlock(Main main, Vector3I cell, bool syncCoating = true, bool replicate = true)
    {
        if (!For(main).Blocks.Remove(cell, out var old)) return;
        NotifyBlockChanged(main, cell, default);
        if (syncCoating && old.Coating == 2)
            SyncEchoCoatingModel(main, cell, false, replicate);
    }

    private static void SyncEchoCoatingModel(Main main, Vector3I cell, bool coated, bool replicate)
    {
        if (main?.Terrain == null) return;
        var store = For(main);
        if (!store.PendingEchoModels.TryAdd(cell, replicate))
            store.PendingEchoModels[cell] = replicate;
        PumpEchoCoatingSync(main);
    }

    /// <summary>Apply pending echo-coating model swaps once their terrain chunks are editable.</summary>
    public static void PumpEchoCoatingSync(Main main)
    {
        if (main?.Terrain == null) return;
        var pending = For(main).PendingEchoModels;
        if (pending.Count == 0) return;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        List<Vector3I>? done = null;
        foreach (var (cell, replicate) in pending)
        {
            if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
            bool coated = GetBlock(main, cell).Coating == 2;
            ApplyCoatingModel(main, tool, cell, coated, replicate);
            (done ??= new List<Vector3I>()).Add(cell);
        }
        if (done != null)
            foreach (var cell in done) pending.Remove(cell);
    }

    private static void ApplyCoatingModel(Main main, VoxelTool tool, Vector3I cell, bool coated, bool replicate)
    {
        int current = (int)tool.GetVoxel(cell);
        if (current <= 0) return;
        int baseModel = Blocks.BaseModel(current);
        int target = coated ? Blocks.CoatedModel(baseModel) : baseModel;
        if (target <= 0 || target == current) return;
        tool.SetVoxel(cell, (ulong)target);
        main.Persistence?.RecordVoxelEdit(cell, target);
        if (replicate && main.Network is { SessionActive: true, IsClient: false })
            main.Network.NotifyLocalVoxelEdit(cell, target);
    }

    public static PaintCellData GetWall(Main main, Vector3I solid, Vector3I normal) =>
        For(main).Walls.TryGetValue((solid, normal), out var value) ? value : default;

    public static void SetWall(Main main, Vector3I solid, Vector3I normal, PaintCellData value)
    {
        if (value.Color == 0 && value.Coating == 0)
        {
            ClearWall(main, solid, normal);
            return;
        }
        For(main).Walls[(solid, normal)] = value;
        NotifyWallChanged(main, solid, normal, value);
        main.Walls?.RefreshWallEchoVisibility(solid, normal);
    }

    public static void ClearWall(Main main, Vector3I solid, Vector3I normal)
    {
        if (!For(main).Walls.Remove((solid, normal))) return;
        NotifyWallChanged(main, solid, normal, default);
        main.Walls?.RefreshWallEchoVisibility(solid, normal);
    }

    public static void ClearAll(Main main)
    {
        var store = For(main);
        var previous = new List<Vector3I>();
        foreach (var (cell, data) in store.Blocks)
            if (data.Coating == 2) previous.Add(cell);
        store.Blocks.Clear();
        store.Walls.Clear();
        store.PendingEchoModels.Clear();
        foreach (var cell in previous)
            SyncEchoCoatingModel(main, cell, false, replicate: false);
        main.GetNodeOrNull<WorldPaintOverlay>("WorldPaintOverlay")?.ClearAll();
        EchoVisibility.Refresh(main);
    }

    public static IEnumerable<(Vector3I Cell, PaintCellData Data)> EnumerateBlocks(Main main)
    {
        foreach (var (cell, data) in For(main).Blocks)
            yield return (cell, data);
    }

    public static IEnumerable<(Vector3I Solid, Vector3I Normal, PaintCellData Data)> EnumerateWalls(Main main)
    {
        foreach (var ((solid, normal), data) in For(main).Walls)
            yield return (solid, normal, data);
    }

    private static void NotifyBlockChanged(Main main, Vector3I cell, PaintCellData value) =>
        main.GetNodeOrNull<WorldPaintOverlay>("WorldPaintOverlay")?.OnBlockChanged(main, cell, value);

    private static void NotifyWallChanged(Main main, Vector3I solid, Vector3I normal, PaintCellData value) =>
        main.GetNodeOrNull<WorldPaintOverlay>("WorldPaintOverlay")?.OnWallChanged(main, solid, normal, value);
}
