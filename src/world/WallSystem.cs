using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Terraria-style background walls: non-colliding wallpapered faces mounted on the air-facing
/// side of solid voxels. Every supported wall item maps through <see cref="WallCatalog"/> to
/// its original vanilla Wall_&lt;n&gt; texture sheet. Faces sample a single 32x32 drawable
/// region from a 36x36 frame selected by the vanilla <see cref="WallAtlas"/> framing tables,
/// persist with the world, satisfy housing background-wall requirements and can be hammered down.
/// </summary>
public partial class WallSystem : Node3D
{
    public sealed class WallEntry
    {
        public Vector3I SolidCell;
        public Vector3I Normal;
        public string WallId = "WoodWall";
        public MeshInstance3D? Visual;
        public MeshInstance3D? Overdraw;
        public int FrameColumn;
        public int FrameRow;
        public int FrameVariant;
        public int NeighborMask;
        public int AnimationFrame;
    }

    private sealed class MaterialEntry
    {
        public Material Material = null!;
        public int Width = WallAtlas.SheetWidth;
        public int Height = WallAtlas.SheetHeight;
    }

    private readonly Dictionary<(Vector3I Cell, Vector3I Normal), WallEntry> _walls = new();
    private static readonly Dictionary<string, MaterialEntry> MaterialCache = new();
    private static readonly Dictionary<(int Width, int Height, int FrameX, int FrameY, bool Center), ArrayMesh> MeshCache = new();
    private double _wallTicks;
    private long _animationTick;

    public Main? MainScene { get; set; }
    // Shared TileDrawing._sunflowerWindCounter, 60 updates per second.
    internal float BannerPhase { get; private set; }
    public override void _Process(double delta)
    {
        if (MainScene?.WorldEvents is { } events)
        {
            float speed = Mathf.Clamp((Mathf.Abs(events.WindSpeedCurrent) - 0.08f) / (1.2f - 0.08f), 0, 1);
            BannerPhase = (BannerPhase + (float)delta * Mathf.Tau * (1 + speed * 5) / 7) % Mathf.Tau;
        }
        _wallTicks += delta * 60.0;
        long tick = (long)System.Math.Floor(_wallTicks);
        if (tick != _animationTick) SetAnimationTick(tick);
    }

    public int WallCount => _walls.Count;

    public static bool IsUnitAxis(Vector3I v) =>
        (v.X != 0 && v.Y == 0 && v.Z == 0 && Mathf.Abs(v.X) == 1) ||
        (v.Y != 0 && v.X == 0 && v.Z == 0 && Mathf.Abs(v.Y) == 1) ||
        (v.Z != 0 && v.X == 0 && v.Y == 0 && Mathf.Abs(v.Z) == 1);

    private static MaterialEntry GetWallMaterial(string wallId)
    {
        if (MaterialCache.TryGetValue(wallId, out var cached)) return cached;
        string textureName = WallCatalog.TextureName(wallId);
        if (string.IsNullOrEmpty(textureName)) textureName = "Wall_4";
        int wallType = WallCatalog.TryGetWallId(wallId, out int parsedWallId) ? parsedWallId : 0;
        Texture2D? texture = LocalAssets.Image(textureName);
        var entry = new MaterialEntry
        {
            Width = texture?.GetWidth() ?? WallAtlas.SheetWidth,
            Height = texture?.GetHeight() ?? WallAtlas.SheetHeight,
            Material = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                AlbedoColor = new Color(0.84f, 0.84f, 0.88f),
                Roughness = 0.92f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Transparency = WallAtlas.IsTranslucent(wallType)
                    ? BaseMaterial3D.TransparencyEnum.Alpha
                    : BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
            },
        };
        MaterialCache[wallId] = entry;
        return entry;
    }

    /// <summary>Local-facing tangents for a wall plane: bit 1=up, 2=left, 4=right, 8=down.</summary>
    private static (Vector3I Up, Vector3I Right) PlaneTangents(Vector3I normal)
    {
        if (normal.Y != 0)
        {
            Vector3I up = normal.Y > 0 ? new Vector3I(0, 0, -1) : new Vector3I(0, 0, 1);
            return (up, new Vector3I(1, 0, 0));
        }
        Vector3I verticalUp = new(0, 1, 0);
        // right = up x normal (matches the viewer facing the wall face).
        Vector3I right = new(
            verticalUp.Y * normal.Z - verticalUp.Z * normal.Y,
            verticalUp.Z * normal.X - verticalUp.X * normal.Z,
            verticalUp.X * normal.Y - verticalUp.Y * normal.X);
        return (verticalUp, right);
    }

    private static int Dot(Vector3I cell, Vector3I axis) => cell.X * axis.X + cell.Y * axis.Y + cell.Z * axis.Z;

    private static int CellSeed(Vector3I cell, Vector3I normal) =>
        cell.X * 31 + cell.Y * 17 + cell.Z * 13 + normal.X * 7 + normal.Y * 5 + normal.Z * 3;

    private static Basis WallBasis(Vector3I normal)
    {
        if (normal == new Vector3I(0, 0, -1)) return Basis.Identity.Rotated(Vector3.Up, Mathf.Pi);
        if (normal == new Vector3I(1, 0, 0)) return Basis.Identity.Rotated(Vector3.Up, Mathf.Pi / 2f);
        if (normal == new Vector3I(-1, 0, 0)) return Basis.Identity.Rotated(Vector3.Up, -Mathf.Pi / 2f);
        if (normal == new Vector3I(0, 1, 0)) return Basis.Identity.Rotated(Vector3.Right, -Mathf.Pi / 2f);
        if (normal == new Vector3I(0, -1, 0)) return Basis.Identity.Rotated(Vector3.Right, Mathf.Pi / 2f);
        return Basis.Identity;
    }

    private static ArrayMesh GetWallMesh(int textureWidth, int textureHeight, int frameX, int frameY, bool center)
    {
        var key = (textureWidth, textureHeight, frameX, frameY, center);
        if (MeshCache.TryGetValue(key, out var cached)) return cached;
        // Vanilla draws the full 32x32 source frame centered on a 16x16 wall cell: the middle
        // 16x16 is the tile face and the 8px ring is border overdraw into adjacent cells.
        // The 3D center mesh covers exactly one block face; the overdraw mesh is one block wider.
        int pixelOffset = center ? 8 : 0;
        int drawSize = center ? 16 : WallAtlas.DrawSize;
        float half = center ? Constants.BlockSize * 0.5f : Constants.BlockSize;
        float u0 = (frameX + pixelOffset) / (float)textureWidth;
        float u1 = (frameX + pixelOffset + drawSize) / (float)textureWidth;
        float v0 = (frameY + pixelOffset) / (float)textureHeight;
        float v1 = (frameY + pixelOffset + drawSize) / (float)textureHeight;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 a = new(-half, half, 0);
        Vector3 b = new(half, half, 0);
        Vector3 c = new(half, -half, 0);
        Vector3 d = new(-half, -half, 0);
        Vector2 ua = new(u0, v0);
        Vector2 ub = new(u1, v0);
        Vector2 uc = new(u1, v1);
        Vector2 ud = new(u0, v1);
        AddWallVertex(st, a, ua);
        AddWallVertex(st, b, ub);
        AddWallVertex(st, c, uc);
        AddWallVertex(st, a, ua);
        AddWallVertex(st, c, uc);
        AddWallVertex(st, d, ud);
        var mesh = st.Commit();
        MeshCache[key] = mesh;
        return mesh;
    }

    private static void AddWallVertex(SurfaceTool st, Vector3 position, Vector2 uv)
    {
        st.SetNormal(Vector3.Back);
        st.SetUV(uv);
        st.AddVertex(position);
    }

    private void UpdateWallVisual(WallEntry entry)
    {
        if (entry.Visual == null || !GodotObject.IsInstanceValid(entry.Visual)) return;
        int wallType = WallCatalog.TryGetWallId(entry.WallId, out int parsedWallId) ? parsedWallId : 0;
        var (up, right) = PlaneTangents(entry.Normal);
        int mask = 0;
        if (_walls.ContainsKey((entry.SolidCell + up, entry.Normal))) mask |= 1;
        if (_walls.ContainsKey((entry.SolidCell - right, entry.Normal))) mask |= 2;
        if (_walls.ContainsKey((entry.SolidCell + right, entry.Normal))) mask |= 4;
        if (_walls.ContainsKey((entry.SolidCell - up, entry.Normal))) mask |= 8;
        int i = Dot(entry.SolidCell, right);
        int j = Dot(entry.SolidCell, up);
        int variant = WallAtlas.Variation(wallType, i, j, CellSeed(entry.SolidCell, entry.Normal));
        var (column, row) = WallAtlas.FrameCell(mask, variant, i, j);
        int animationFrame = WallAtlas.AnimationFrame(wallType, _animationTick, i, j);
        var material = GetWallMaterial(entry.WallId);
        int frameX = column * WallAtlas.FrameSize;
        int frameY = row * WallAtlas.FrameSize + animationFrame * WallAtlas.AnimationStride;
        entry.Visual.Mesh = GetWallMesh(material.Width, material.Height, frameX, frameY, true);
        if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
            entry.Overdraw.Mesh = GetWallMesh(material.Width, material.Height, frameX, frameY, false);
        if (MainScene?.Terrain is { } terrain)
        {
            Vector3 localCenter = (Vector3)entry.SolidCell + Vector3.One * 0.5f;
            Vector3 basePosition = terrain.ToGlobal(localCenter);
            Vector3 normalWorld = (basePosition - terrain.ToGlobal(localCenter - (Vector3)entry.Normal * 0.5f)).Normalized();
            entry.Visual.Position = basePosition + normalWorld * (Constants.BlockSize * 0.5f + 0.014f);
            if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
            {
                float stagger = 0.0012f * (WallAtlas.PositiveMod(CellSeed(entry.SolidCell, entry.Normal), 5) / 4f);
                entry.Overdraw.Position = basePosition + normalWorld * (Constants.BlockSize * 0.5f + 0.010f + stagger);
            }
        }
        entry.FrameColumn = column;
        entry.FrameRow = row;
        entry.FrameVariant = variant;
        entry.NeighborMask = mask;
        entry.AnimationFrame = animationFrame;
    }

    private void RefreshNeighbors(Vector3I cell, Vector3I normal)
    {
        var (up, right) = PlaneTangents(normal);
        RefreshWall(cell + up, normal);
        RefreshWall(cell - up, normal);
        RefreshWall(cell + right, normal);
        RefreshWall(cell - right, normal);
    }

    private void RefreshWall(Vector3I cell, Vector3I normal)
    {
        if (_walls.TryGetValue((cell, normal), out var entry)) UpdateWallVisual(entry);
    }

    private void SetAnimationTick(long tick)
    {
        if (tick == _animationTick) return;
        _animationTick = tick;
        foreach (var entry in _walls.Values)
            if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual) &&
                WallCatalog.TryGetWallId(entry.WallId, out int wallType) && WallAtlas.IsAnimated(wallType))
                UpdateWallVisual(entry);
    }

    public void SetWallAnimationTickForTest(int tick)
    {
        if (tick < 0) tick = 0;
        bool changed = tick != _animationTick;
        _animationTick = tick;
        _wallTicks = tick;
        if (!changed) return;
        foreach (var entry in _walls.Values)
            if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual) &&
                WallCatalog.TryGetWallId(entry.WallId, out int wallType) && WallAtlas.IsAnimated(wallType))
                UpdateWallVisual(entry);
    }

    public void AdvanceWallAnimationForTest(int ticks)
    {
        if (ticks < 0) ticks = 0;
        SetWallAnimationTickForTest((int)_animationTick + ticks);
    }

    public bool PlaceWall(Vector3I solidCell, Vector3I normal, string wallId)
    {
        if (MainScene?.Terrain == null || !IsUnitAxis(normal)) return false;
        if (!WallCatalog.IsWallItem(wallId)) return false;
        var key = (solidCell, normal);
        if (_walls.ContainsKey(key)) return false;

        Vector3 normalWorld = MainScene.Terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f) -
            MainScene.Terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f - (Vector3)normal * 0.5f);
        normalWorld = normalWorld.Normalized();
        Vector3 center = MainScene.Terrain.ToGlobal((Vector3)solidCell + Vector3.One * 0.5f) +
            normalWorld * (Constants.BlockSize * 0.5f + 0.012f);
        var material = GetWallMaterial(wallId);
        var basis = WallBasis(normal);
        var visual = new MeshInstance3D
        {
            Name = $"Wall_{wallId}_{solidCell.X}_{solidCell.Y}_{solidCell.Z}_{normal.X}_{normal.Y}_{normal.Z}",
            Transform = new Transform3D(basis, center),
            MaterialOverride = material.Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(visual);
        visual.AddToGroup("placed_wall");
        var overdraw = new MeshInstance3D
        {
            Name = $"WallOverdraw_{wallId}_{solidCell.X}_{solidCell.Y}_{solidCell.Z}_{normal.X}_{normal.Y}_{normal.Z}",
            Transform = new Transform3D(basis, center),
            MaterialOverride = material.Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(overdraw);
        var entry = new WallEntry
        {
            SolidCell = solidCell,
            Normal = normal,
            WallId = wallId,
            Visual = visual,
            Overdraw = overdraw,
        };
        _walls[key] = entry;
        UpdateWallVisual(entry);
        RefreshNeighbors(solidCell, normal);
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

    public string GetWallTexturePathForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) &&
        entry.Visual?.MaterialOverride is StandardMaterial3D mat && mat.AlbedoTexture != null
            ? mat.AlbedoTexture.ResourcePath
            : string.Empty;

    /// <summary>Returns (frame column 0..12, frame row 0..6, variation 0..3) for tests.</summary>
    public Vector3I GetWallFrameForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry)
            ? new Vector3I(entry.FrameColumn, entry.FrameRow, entry.FrameVariant)
            : new Vector3I(-1, -1, -1);

    public int GetWallMaskForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.NeighborMask : -1;

    public int GetWallAnimationFrameForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.AnimationFrame : -1;

    /// <summary>Normalized UV rectangle of the full 32x32 frame overdraw mesh for tests.</summary>
    public Rect2 GetWallUvRectForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry)
            ? MeshUvRect(entry.Overdraw ?? entry.Visual)
            : new Rect2();

    /// <summary>Normalized UV rectangle of the 16x16 tile-face center mesh for tests.</summary>
    public Rect2 GetWallCenterUvRectForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? MeshUvRect(entry.Visual) : new Rect2();

    private static Rect2 MeshUvRect(MeshInstance3D? visual)
    {
        if (visual?.Mesh is not ArrayMesh mesh) return new Rect2();
        var arrays = mesh.SurfaceGetArrays(0);
        var uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        if (uvs.Length == 0) return new Rect2();
        Vector2 min = uvs[0];
        Vector2 max = uvs[0];
        foreach (var uv in uvs)
        {
            min = new Vector2(Mathf.Min(min.X, uv.X), Mathf.Min(min.Y, uv.Y));
            max = new Vector2(Mathf.Max(max.X, uv.X), Mathf.Max(max.Y, uv.Y));
        }
        return new Rect2(min, max - min);
    }

    internal static readonly Vector3I[] HorizontalNormals =
        [Vector3I.Back, Vector3I.Forward, Vector3I.Left, Vector3I.Right];

    internal PlacedMoonBossTrophy? MountedAt(Vector3I air)
    {
        foreach (var node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy t && t.GetParent() == MainScene && !t.IsQueuedForDeletion() &&
                t.WallNormal != Vector3I.Zero && t.CoversCell(air))
                return t;
        return null;
    }

    internal bool CanMount(Vector3I solid, Vector3I normal, Rect2I bounds)
    {
        if (MainScene == null || normal.Y != 0 || !IsUnitAxis(normal) || !HasWall(solid, normal)) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        var across = new Vector3I(normal.Z, 0, -normal.X);
        var trophies = GetTree().GetNodesInGroup("placed_moon_boss_trophy");
        var furniture = GetTree().GetNodesInGroup("placed_furniture");
        for (int x = bounds.Position.X; x < bounds.End.X; x++)
            for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
            {
                var backing = solid + across * x + Vector3I.Up * y;
                var air = backing + normal;
                if (PlacedHouseItem.BannerAt(MainScene, air) != null || !HasWall(backing, normal) || tool.GetVoxel(backing) == 0 || tool.GetVoxel(air) != 0)
                    return false;
                foreach (var node in trophies)
                    if (node is PlacedMoonBossTrophy t && t.GetParent() == MainScene &&
                        !t.IsQueuedForDeletion() && t.CoversCell(air)) return false;
                foreach (var node in furniture)
                    if (node is PlacedHouseItem f && f.GetParent() == MainScene &&
                        !f.IsQueuedForDeletion() && f.VoxelPos == air) return false;
            }
        return true;
    }

    internal bool DetachAt(Vector3I solid, Vector3I normal)
    {
        if (MountedAt(solid + normal) is not { } trophy || trophy.WallNormal != normal) return false;
        trophy.QueueFree();
        MainScene!.SpawnManager.SpawnDroppedItem(trophy.ItemId, 1, trophy.DropPosition);
        if (trophy.GemInserted)
            MainScene.SpawnManager.SpawnDroppedItem(trophy.GemId, 1, trophy.DropPosition);
        return true;
    }

    internal void RemoveBacking(Vector3I cell)
    {
        foreach (var n in HorizontalNormals) RemoveWall(cell, n);
        RemoveWall(cell, Vector3I.Up);
        RemoveWall(cell, Vector3I.Down);
    }

    public bool RemoveWall(Vector3I solidCell, Vector3I normal)
    {
        if (!_walls.Remove((solidCell, normal), out var entry)) return false;
        if (MainScene != null) WorldPaint.ClearWall(MainScene, solidCell, normal);
        DetachAt(solidCell, normal);
        if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
            entry.Visual.QueueFree();
        if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
            entry.Overdraw.QueueFree();
        RefreshNeighbors(solidCell, normal);
        return true;
    }

    public void ClearWalls()
    {
        foreach (var entry in _walls.Values)
        {
            if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
                entry.Visual.QueueFree();
            if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
                entry.Overdraw.QueueFree();
        }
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
