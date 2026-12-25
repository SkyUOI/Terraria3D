using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Renders translucent color overlays for <see cref="WorldPaint"/> blocks and walls.
/// Blocks keep their underlying voxel atlas texture visible through a thin tinted shell;
/// painted walls receive a matching thin box just in front of the wall face.
/// </summary>
public partial class WorldPaintOverlay : Node3D
{
    private readonly Dictionary<Vector3I, MeshInstance3D> _blocks = new();
    private readonly Dictionary<Vector3I, PaintCellData> _blockData = new();
    private readonly Dictionary<(Vector3I Solid, Vector3I Normal), MeshInstance3D> _walls = new();
    private readonly Dictionary<(Vector3I Solid, Vector3I Normal), PaintCellData> _wallData = new();
    private static readonly Dictionary<int, StandardMaterial3D> MaterialCache = new();
    private static readonly BoxMesh BlockOverlayMesh = new()
    {
        Size = Vector3.One * (Constants.BlockSize * 1.008f),
    };
    private Main? _main;
    private bool _echoShow;
    private bool _echoInitialized;

    public int BlockOverlayCount => _blocks.Count;
    public int WallOverlayCount => _walls.Count;
    public int TotalOverlayCount => _blocks.Count + _walls.Count;

    public override void _Ready()
    {
        _main = GetParent() as Main;
        EchoVisibility.Refresh(_main);
    }

    public override void _Process(double delta)
    {
        if (_main == null || !GodotObject.IsInstanceValid(_main)) return;
        bool show = EchoVisibility.ShouldShowInvisibleBlocksAndWalls(_main);
        if (!_echoInitialized || show != _echoShow)
        {
            _echoInitialized = true;
            EchoVisibility.Refresh(_main);
        }
    }

    /// <summary>
    /// Echo-coated overlays and overlays in front of Echo Wall / Echo Block are hidden unless
    /// echo sight is active. Overlay records stay alive so toggling sight restores them.
    /// </summary>
    public void RefreshEchoVisibility(bool show)
    {
        _echoShow = show;
        _echoInitialized = true;
        foreach (var (cell, visual) in _blocks)
        {
            if (!GodotObject.IsInstanceValid(visual)) continue;
            _blockData.TryGetValue(cell, out var data);
            visual.Visible = IsBlockOverlayVisible(_main, cell, data, show);
        }
        foreach (var (key, visual) in _walls)
        {
            if (!GodotObject.IsInstanceValid(visual)) continue;
            _wallData.TryGetValue(key, out var data);
            visual.Visible = IsWallOverlayVisible(_main, key.Solid, key.Normal, data, show);
        }
    }

    private static bool IsBlockOverlayVisible(Main? main, Vector3I cell, PaintCellData data, bool show)
    {
        if (show) return true;
        if (EchoVisibility.IsEchoCoated(data)) return false;
        return main == null || main.GetVoxelBlockId(cell) != "EchoBlock";
    }

    private static bool IsWallOverlayVisible(Main? main, Vector3I solid, Vector3I normal, PaintCellData data, bool show)
    {
        if (show) return true;
        if (EchoVisibility.IsEchoCoated(data)) return false;
        string wallId = main?.Walls?.GetWallId(solid, normal) ?? string.Empty;
        return !EchoVisibility.IsEchoWall(wallId);
    }

    public bool IsBlockOverlayVisibleForTest(Vector3I cell) =>
        _blocks.TryGetValue(cell, out var visual) && GodotObject.IsInstanceValid(visual) && visual.Visible;

    public bool IsWallOverlayVisibleForTest(Vector3I solid, Vector3I normal) =>
        _walls.TryGetValue((solid, normal), out var visual) && GodotObject.IsInstanceValid(visual) && visual.Visible;

    private static StandardMaterial3D MaterialFor(int paintColor)
    {
        if (MaterialCache.TryGetValue(paintColor, out var cached)) return cached;
        Color color = WorldPaint.PaintColor(paintColor);
        float alpha = paintColor == 30 ? 0.50f : paintColor is 25 or 29 ? 0.55f : 0.38f;
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 1f,
            CullMode = BaseMaterial3D.CullModeEnum.Back,
            NoDepthTest = false,
        };
        MaterialCache[paintColor] = mat;
        return mat;
    }

    public void OnBlockChanged(Main main, Vector3I cell, PaintCellData data)
    {
        _main ??= main;
        _blockData.Remove(cell);
        if (_blocks.Remove(cell, out var old) && GodotObject.IsInstanceValid(old))
            old.QueueFree();
        if (data.Color == 0) return;

        var visual = new MeshInstance3D
        {
            Name = $"PaintBlock_{cell.X}_{cell.Y}_{cell.Z}",
            Mesh = BlockOverlayMesh,
            MaterialOverride = MaterialFor(data.Color),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(visual);
        visual.GlobalPosition = main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        _blocks[cell] = visual;
        _blockData[cell] = data;
        visual.Visible = IsBlockOverlayVisible(main, cell, data,
            EchoVisibility.ShouldShowInvisibleBlocksAndWalls(main));
    }

    public void OnWallChanged(Main main, Vector3I solid, Vector3I normal, PaintCellData data)
    {
        _main ??= main;
        var key = (solid, normal);
        _wallData.Remove(key);
        if (_walls.Remove(key, out var old) && GodotObject.IsInstanceValid(old))
            old.QueueFree();
        if (data.Color == 0) return;

        Vector3 normalWorld = main.Terrain.ToGlobal((Vector3)solid + Vector3.One * 0.5f) -
            main.Terrain.ToGlobal((Vector3)solid + Vector3.One * 0.5f - (Vector3)normal * 0.5f);
        if (normalWorld.LengthSquared() < 0.0001f) return;
        normalWorld = normalWorld.Normalized();
        Vector3 size = Mathf.Abs(normalWorld.X) > 0.5f
            ? new Vector3(0.008f, Constants.BlockSize * 0.96f, Constants.BlockSize * 0.96f)
            : Mathf.Abs(normalWorld.Y) > 0.5f
                ? new Vector3(Constants.BlockSize * 0.96f, 0.008f, Constants.BlockSize * 0.96f)
                : new Vector3(Constants.BlockSize * 0.96f, Constants.BlockSize * 0.96f, 0.008f);
        var visual = new MeshInstance3D
        {
            Name = $"PaintWall_{solid.X}_{solid.Y}_{solid.Z}_{normal.X}_{normal.Y}_{normal.Z}",
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = MaterialFor(data.Color),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(visual);
        Vector3 center = main.Terrain.ToGlobal((Vector3)solid + Vector3.One * 0.5f) +
            normalWorld * (Constants.BlockSize * 0.5f + 0.026f);
        visual.GlobalPosition = center;
        _walls[key] = visual;
        _wallData[key] = data;
        visual.Visible = IsWallOverlayVisible(main, solid, normal, data,
            EchoVisibility.ShouldShowInvisibleBlocksAndWalls(main));
    }

    public void ClearAll()
    {
        foreach (var visual in _blocks.Values)
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        foreach (var visual in _walls.Values)
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        _blocks.Clear();
        _blockData.Clear();
        _walls.Clear();
        _wallData.Clear();
    }
}
