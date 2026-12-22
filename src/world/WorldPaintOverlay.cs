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
    private readonly Dictionary<(Vector3I Solid, Vector3I Normal), MeshInstance3D> _walls = new();
    private static readonly Dictionary<int, StandardMaterial3D> MaterialCache = new();

    public int BlockOverlayCount => _blocks.Count;
    public int WallOverlayCount => _walls.Count;
    public int TotalOverlayCount => _blocks.Count + _walls.Count;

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
        if (_blocks.Remove(cell, out var old) && GodotObject.IsInstanceValid(old))
            old.QueueFree();
        if (data.Color == 0) return;

        var visual = new MeshInstance3D
        {
            Name = $"PaintBlock_{cell.X}_{cell.Y}_{cell.Z}",
            Mesh = new BoxMesh { Size = Vector3.One * (Constants.BlockSize * 1.008f) },
            MaterialOverride = MaterialFor(data.Color),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(visual);
        visual.GlobalPosition = main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        _blocks[cell] = visual;
    }

    public void OnWallChanged(Main main, Vector3I solid, Vector3I normal, PaintCellData data)
    {
        var key = (solid, normal);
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
    }

    public void ClearAll()
    {
        foreach (var visual in _blocks.Values)
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        foreach (var visual in _walls.Values)
            if (GodotObject.IsInstanceValid(visual)) visual.QueueFree();
        _blocks.Clear();
        _walls.Clear();
    }
}
