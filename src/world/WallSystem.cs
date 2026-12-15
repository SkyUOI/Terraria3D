using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Terraria-style background walls: non-colliding wallpapered faces mounted on the air-facing
/// side of solid voxels. Wood/Stone walls use vanilla Wall_4/Wall_1 pixel textures, persist
/// with the world, satisfy housing background-wall requirements and can be hammered down.
/// </summary>
public partial class WallSystem : Node3D
{
    public sealed class WallEntry
    {
        public Vector3I SolidCell;
        public Vector3I Normal;
        public string WallId = "WoodWall";
        public MeshInstance3D? Visual;
    }

    private readonly Dictionary<(Vector3I Cell, Vector3I Normal), WallEntry> _walls = new();
    private static readonly Dictionary<string, Material> MaterialCache = new();

    public Main? MainScene { get; set; }
    public int WallCount => _walls.Count;

    public static bool IsUnitAxis(Vector3I v) =>
        (v.X != 0 && v.Y == 0 && v.Z == 0 && Mathf.Abs(v.X) == 1) ||
        (v.Y != 0 && v.X == 0 && v.Z == 0 && Mathf.Abs(v.Y) == 1) ||
        (v.Z != 0 && v.X == 0 && v.Y == 0 && Mathf.Abs(v.Z) == 1);

    private static Material GetWallMaterial(string wallId)
    {
        if (MaterialCache.TryGetValue(wallId, out var cached)) return cached;
        string textureName = wallId == "StoneWall" ? "Wall_1" : "Wall_4";
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = LocalAssets.Image(textureName),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            AlbedoColor = new Color(0.84f, 0.84f, 0.88f),
            Roughness = 0.92f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        MaterialCache[wallId] = mat;
        return mat;
    }

    public bool PlaceWall(Vector3I solidCell, Vector3I normal, string wallId)
    {
        if (MainScene?.Terrain == null || !IsUnitAxis(normal)) return false;
        if (wallId is not ("WoodWall" or "StoneWall")) return false;
        var key = (solidCell, normal);
        if (_walls.ContainsKey(key)) return false;

        Vector3 normalWorld = MainScene.Terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f) -
            MainScene.Terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f - (Vector3)normal * 0.5f);
        normalWorld = normalWorld.Normalized();
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f) +
            normalWorld * (Constants.BlockSize * 0.5f + 0.012f);
        Vector3 size = Mathf.Abs(normalWorld.X) > 0.5f
            ? new Vector3(0.02f, Constants.BlockSize * 0.98f, Constants.BlockSize * 0.98f)
            : Mathf.Abs(normalWorld.Y) > 0.5f
                ? new Vector3(Constants.BlockSize * 0.98f, 0.02f, Constants.BlockSize * 0.98f)
                : new Vector3(Constants.BlockSize * 0.98f, Constants.BlockSize * 0.98f, 0.02f);
        var visual = new MeshInstance3D
        {
            Name = $"Wall_{wallId}_{solidCell.X}_{solidCell.Y}_{solidCell.Z}_{normal.X}_{normal.Y}_{normal.Z}",
            Position = center,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = GetWallMaterial(wallId),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(visual);
        visual.AddToGroup("placed_wall");
        _walls[key] = new WallEntry
        {
            SolidCell = solidCell,
            Normal = normal,
            WallId = wallId,
            Visual = visual,
        };
        return true;
    }

    /// <summary>Place a wall face on the air-facing side of a terrain voxel hit by a ray.</summary>
    public bool PlaceWallFromHit(Vector3I solidCell, Vector3I airSideCell, string wallId)
    {
        Vector3I normal = airSideCell - solidCell;
        if (!IsUnitAxis(normal)) return false;
        return PlaceWall(solidCell, normal, wallId);
    }

    public bool HasWall(Vector3I solidCell, Vector3I normal) => _walls.ContainsKey((solidCell, normal));

    public string GetWallId(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.WallId : string.Empty;

    public bool RemoveWall(Vector3I solidCell, Vector3I normal)
    {
        if (!_walls.Remove((solidCell, normal), out var entry)) return false;
        if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
            entry.Visual.QueueFree();
        return true;
    }

    public void ClearWalls()
    {
        foreach (var entry in _walls.Values)
            if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
                entry.Visual.QueueFree();
        _walls.Clear();
    }

    public IEnumerable<(Vector3I SolidCell, Vector3I Normal, string WallId)> ExportWalls()
    {
        foreach (var entry in _walls.Values)
            yield return (entry.SolidCell, entry.Normal, entry.WallId);
    }

    public bool HasWallFacing(HashSet<Vector3I> interiorCells)
    {
        foreach (var entry in _walls.Values)
            if (interiorCells.Contains(entry.SolidCell + entry.Normal))
                return true;
        return false;
    }
}
