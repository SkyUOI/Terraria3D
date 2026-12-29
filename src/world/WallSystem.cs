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
        public MeshInstance3D? Outline;
        public int FrameColumn;
        public int FrameRow;
        public int FrameVariant;
        public int StoredVariant;
        public int NeighborMask;
        public int OutlineMask;
        public int AnimationFrame;
    }

    private readonly record struct WallKey(Vector3I SolidCell, Vector3I Normal);

    private readonly record struct EdgeKey(int Axis, int A, int B, int Start);

    private readonly record struct FaceEdge(int Bit, EdgeKey Key);

    private sealed class MaterialEntry
    {
        public Material Material = null!;
        public int Width = WallAtlas.SheetWidth;
        public int Height = WallAtlas.SheetHeight;
    }

    private readonly Dictionary<(Vector3I Cell, Vector3I Normal), WallEntry> _walls = new();
    private readonly Dictionary<EdgeKey, HashSet<WallKey>> _edgeWalls = new();
    private static readonly Dictionary<string, MaterialEntry> MaterialCache = new();
    private static readonly Dictionary<(int Width, int Height, int FrameX, int FrameY, bool Center), ArrayMesh> MeshCache = new();
    private static readonly Dictionary<int, ArrayMesh> OutlineMeshCache = new();
    private static StandardMaterial3D? _outlineMaterial;
    private double _wallTicks;
    private long _animationTick;
    private bool _echoShow;
    private bool _echoInitialized;

    public Main? MainScene { get; set; }

    // Vanilla Main.wallHouse (1.4.8.5 Main.cs Initialize): walls valid for housing and
    // therefore always smashable by a hammer (except UnbreakableBlockWall 350).
    private static readonly HashSet<int> HouseWallTypes =
    [
        1, 4, 5, 6, 10, 11, 12, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 29,
        30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 41, 42, 43, 44, 45, 46, 47, 60, 66, 67,
        68, 72, 73, 74, 75, 76, 77, 78, 82, 84, 85, 88, 89, 90, 91, 92, 93, 100, 101, 102,
        103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 121, 122,
        123, 124, 125, 126, 127, 128, 129, 130, 131, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142,
        143, 144, 145, 146, 147, 148, 149, 150, 151, 152, 167, 168, 169, 172, 173, 174, 175, 176, 177, 179,
        181, 182, 183, 184, 186, 224, 225, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238,
        239, 240, 241, 242, 243, 245, 246, 247, 248, 249, 250, 251, 252, 253, 254, 255, 256, 257, 258, 259,
        260, 261, 262, 263, 264, 265, 266, 267, 268, 269, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279,
        280, 281, 282, 283, 284, 285, 286, 287, 288, 289, 290, 291, 292, 293, 294, 295, 296, 297, 298, 299,
        300, 301, 302, 303, 304, 305, 306, 307, 308, 309, 310, 311, 312, 313, 314, 315, 316, 317, 318, 319,
        320, 321, 322, 323, 324, 325, 326, 327, 328, 329, 330, 331, 332, 333, 334, 335, 336, 337, 338, 339,
        340, 341, 342, 343, 344, 345, 346, 347, 348, 351, 352, 353, 354, 355, 356, 357, 358, 359, 360, 361,
        362, 363, 364, 365, 366,
    ];

    // Vanilla Main.wallDungeon (7/8/9/94..99) and LihzahrdWallUnsafe 87 are boss-gated in
    // WorldGen.KillWall_CheckFailure. UnbreakableBlockWall 350 is never smashable.
    private static readonly HashSet<int> DungeonWallTypes = [7, 8, 9, 94, 95, 96, 97, 98, 99];

    public const int UnbreakableWallType = 350;

    public static bool IsHouseWallType(int wallType) => HouseWallTypes.Contains(wallType);
    public static bool IsHouseWall(string? wallId) =>
        WallCatalog.TryGetWallId(wallId, out int wallType) && HouseWallTypes.Contains(wallType);
    public static bool IsDungeonWallType(int wallType) => DungeonWallTypes.Contains(wallType);
    public static bool IsUnbreakableWallType(int wallType) => wallType == UnbreakableWallType;

    /// <summary>
    /// Vanilla Player.CanPlayerSmashWall(type) decision, ignoring the 3x3 neighbourhood query:
    /// wall 350 is always protected; house walls are always smashable; non-house walls require
    /// at least one open (no wall) or house-wall cell in the surrounding 3x3 grid.
    /// </summary>
    public static bool CanSmashWallType(int wallType, bool hasOpenOrHouseNeighbor)
    {
        if (wallType <= 0 || wallType == UnbreakableWallType) return false;
        if (HouseWallTypes.Contains(wallType)) return true;
        return hasOpenOrHouseNeighbor;
    }

    /// <summary>
    /// 3D mapping of vanilla Player.CanPlayerSmashWall: the 2D tile 3x3 neighbourhood maps to
    /// the same-plane 3x3 wall faces (solid cells shifted along the wall face's two tangents).
    /// Perpendicular walls around a 3D corner are separate planes and do not expose each other.
    /// </summary>
    public bool CanPlayerSmashWall(Vector3I solidCell, Vector3I normal)
    {
        if (!_walls.TryGetValue((solidCell, normal), out var entry)) return false;
        if (!WallCatalog.TryGetWallId(entry.WallId, out int wallType)) return false;
        if (wallType <= 0 || wallType == UnbreakableWallType) return false;
        if (HouseWallTypes.Contains(wallType)) return true;
        var (up, right) = PlaneTangents(normal);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector3I neighbor = solidCell + right * dx + up * dy;
                if (!_walls.TryGetValue((neighbor, normal), out var other) || IsHouseWall(other.WallId))
                    return CanSmashWallType(wallType, hasOpenOrHouseNeighbor: true);
            }
        }
        return CanSmashWallType(wallType, hasOpenOrHouseNeighbor: false);
    }

    // Shared TileDrawing._sunflowerWindCounter, 60 updates per second.
    internal float BannerPhase { get; private set; }
    public override void _Process(double delta)
    {
        if (MainScene != null)
        {
            bool echoShow = EchoVisibility.ShouldShowInvisibleBlocksAndWalls(MainScene);
            if (!_echoInitialized || echoShow != _echoShow)
            {
                _echoInitialized = true;
                RefreshEchoVisibility(echoShow);
            }
        }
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

    internal static Basis WallBasis(Vector3I normal)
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

    private static Material OutlineMaterial => _outlineMaterial ??= new StandardMaterial3D
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color(0f, 0f, 0f, 71f / 255f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
    };

    // Vanilla WallDrawing draws a 2x16 strip from Wall_Outline (black alpha 71) on each
    // differing wallBlend edge. The 3D strip is 2/16 of a block wide on that face.
    private static ArrayMesh GetOutlineMesh(int mask)
    {
        if (OutlineMeshCache.TryGetValue(mask, out var cached)) return cached;
        float half = Constants.BlockSize * 0.5f;
        float w = Constants.BlockSize * (2f / 16f);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Quad(float x0, float y0, float x1, float y1)
        {
            Vector3 a = new(x0, y1, 0f);
            Vector3 b = new(x1, y1, 0f);
            Vector3 c = new(x1, y0, 0f);
            Vector3 d = new(x0, y0, 0f);
            AddOutlineVertex(st, a);
            AddOutlineVertex(st, b);
            AddOutlineVertex(st, c);
            AddOutlineVertex(st, a);
            AddOutlineVertex(st, c);
            AddOutlineVertex(st, d);
        }
        if ((mask & 1) != 0) Quad(-half, half - w, half, half);
        if ((mask & 2) != 0) Quad(-half, -half, -half + w, half);
        if ((mask & 4) != 0) Quad(half - w, -half, half, half);
        if ((mask & 8) != 0) Quad(-half, -half, half, -half + w);
        var mesh = st.Commit();
        OutlineMeshCache[mask] = mesh;
        return mesh;
    }

    private static void AddOutlineVertex(SurfaceTool st, Vector3 position)
    {
        st.SetNormal(Vector3.Back);
        st.SetUV(Vector2.Zero);
        st.AddVertex(position);
    }

    private static int AxisIndex(Vector3I v) => v.X != 0 ? 0 : v.Y != 0 ? 1 : 2;

    private static int AxisComponent(Vector3I v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    private static EdgeKey EdgeFromPoints(Vector3I a, Vector3I b)
    {
        if (a.X != b.X) return new EdgeKey(0, a.Y, a.Z, System.Math.Min(a.X, b.X));
        if (a.Y != b.Y) return new EdgeKey(1, a.X, a.Z, System.Math.Min(a.Y, b.Y));
        return new EdgeKey(2, a.X, a.Y, System.Math.Min(a.Z, b.Z));
    }

    /// <summary>
    /// Face edges in doubled cell coordinates. Matching the same geometric edge connects both
    /// coplanar neighbors and perpendicular wall faces around 3D corners.
    /// </summary>
    private static FaceEdge[] FaceEdges(Vector3I solidCell, Vector3I normal)
    {
        var (up, right) = PlaneTangents(normal);
        int normalAxis = AxisIndex(normal);
        int rightAxis = AxisIndex(right);
        int upAxis = AxisIndex(up);
        int[] lo = [solidCell.X * 2, solidCell.Y * 2, solidCell.Z * 2];
        int[] hi = [lo[0] + 2, lo[1] + 2, lo[2] + 2];
        int plane = AxisComponent(normal, normalAxis) > 0 ? hi[normalAxis] : lo[normalAxis];
        int rightPos = AxisComponent(right, rightAxis) > 0 ? hi[rightAxis] : lo[rightAxis];
        int leftPos = AxisComponent(right, rightAxis) > 0 ? lo[rightAxis] : hi[rightAxis];
        int upPos = AxisComponent(up, upAxis) > 0 ? hi[upAxis] : lo[upAxis];
        int downPos = AxisComponent(up, upAxis) > 0 ? lo[upAxis] : hi[upAxis];
        Vector3I Point(int r, int u)
        {
            int[] c = new int[3];
            c[normalAxis] = plane;
            c[rightAxis] = r;
            c[upAxis] = u;
            return new Vector3I(c[0], c[1], c[2]);
        }
        Vector3I topLeft = Point(leftPos, upPos);
        Vector3I topRight = Point(rightPos, upPos);
        Vector3I bottomLeft = Point(leftPos, downPos);
        Vector3I bottomRight = Point(rightPos, downPos);
        return
        [
            new FaceEdge(1, EdgeFromPoints(topLeft, topRight)),
            new FaceEdge(2, EdgeFromPoints(topLeft, bottomLeft)),
            new FaceEdge(4, EdgeFromPoints(topRight, bottomRight)),
            new FaceEdge(8, EdgeFromPoints(bottomLeft, bottomRight)),
        ];
    }

    private void RegisterWallEdges(WallEntry entry, List<WallKey> neighbors)
    {
        var self = new WallKey(entry.SolidCell, entry.Normal);
        foreach (var edge in FaceEdges(entry.SolidCell, entry.Normal))
        {
            if (!_edgeWalls.TryGetValue(edge.Key, out var set))
            {
                set = new HashSet<WallKey>();
                _edgeWalls[edge.Key] = set;
            }
            foreach (var other in set)
                if (other != self) neighbors.Add(other);
            set.Add(self);
        }
    }

    private void UnregisterWallEdges(Vector3I solidCell, Vector3I normal, List<WallKey> neighbors)
    {
        var self = new WallKey(solidCell, normal);
        foreach (var edge in FaceEdges(solidCell, normal))
        {
            if (!_edgeWalls.TryGetValue(edge.Key, out var set)) continue;
            set.Remove(self);
            foreach (var other in set) neighbors.Add(other);
            if (set.Count == 0) _edgeWalls.Remove(edge.Key);
        }
    }

    private void RefreshWallKeys(List<WallKey> neighbors)
    {
        if (neighbors.Count == 0) return;
        var seen = new HashSet<WallKey>();
        foreach (var neighbor in neighbors)
            if (seen.Add(neighbor) && _walls.TryGetValue((neighbor.SolidCell, neighbor.Normal), out var entry))
                UpdateWallVisual(entry);
    }

    private void UpdateWallVisual(WallEntry entry)
    {
        if (entry.Visual == null || !GodotObject.IsInstanceValid(entry.Visual)) return;
        int wallType = WallCatalog.TryGetWallId(entry.WallId, out int parsedWallId) ? parsedWallId : 0;
        var (up, right) = PlaneTangents(entry.Normal);
        var self = new WallKey(entry.SolidCell, entry.Normal);
        int ownBlend = WallAtlas.BlendGroup(wallType);
        int mask = 0;
        int outlineMask = 0;
        foreach (var edge in FaceEdges(entry.SolidCell, entry.Normal))
        {
            if (!_edgeWalls.TryGetValue(edge.Key, out var set)) continue;
            bool connects = false;
            bool outline = false;
            foreach (var other in set)
            {
                if (other == self) continue;
                connects = true;
                if (!outline && _walls.TryGetValue((other.SolidCell, other.Normal), out var otherEntry))
                {
                    int otherType = WallCatalog.TryGetWallId(otherEntry.WallId, out int parsedOther) ? parsedOther : 0;
                    if (WallAtlas.BlendGroup(otherType) != ownBlend) outline = true;
                }
            }
            if (connects) mask |= edge.Bit;
            if (outline) outlineMask |= edge.Bit;
        }
        int i = Dot(entry.SolidCell, right);
        int j = Dot(entry.SolidCell, up);
        int variant = WallAtlas.Variation(wallType, i, j, entry.StoredVariant);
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
            if (entry.Outline != null && GodotObject.IsInstanceValid(entry.Outline))
            {
                entry.Outline.Mesh = outlineMask != 0 ? GetOutlineMesh(outlineMask) : null;
                entry.Outline.Position = basePosition + normalWorld * (Constants.BlockSize * 0.5f + 0.017f);
            }
        }
        entry.FrameColumn = column;
        entry.FrameRow = row;
        entry.FrameVariant = variant;
        entry.NeighborMask = mask;
        entry.OutlineMask = outlineMask;
        entry.AnimationFrame = animationFrame;
        UpdateWallVisibility(entry);
    }

    /// <summary>
    /// Local echo sight hides Echo Wall (WallID 318) and Echo Coated walls without removing
    /// them from physics/housing/framing state, mirroring vanilla WallDrawing's skip check.
    /// </summary>
    public void RefreshEchoVisibility(bool show)
    {
        _echoShow = show;
        _echoInitialized = true;
        foreach (var entry in _walls.Values)
            UpdateWallVisibility(entry);
    }

    /// <summary>Refresh one wall after its Echo coating changed (or sight changed).</summary>
    public void RefreshWallEchoVisibility(Vector3I solidCell, Vector3I normal)
    {
        if (MainScene != null)
        {
            bool show = EchoVisibility.ShouldShowInvisibleBlocksAndWalls(MainScene);
            if (show != _echoShow)
            {
                RefreshEchoVisibility(show);
                return;
            }
        }
        if (_walls.TryGetValue((solidCell, normal), out var entry))
            UpdateWallVisibility(entry);
    }

    private void UpdateWallVisibility(WallEntry entry)
    {
        bool hidden = false;
        if (!_echoShow)
        {
            if (EchoVisibility.IsEchoWall(entry.WallId))
                hidden = true;
            else if (MainScene != null &&
                EchoVisibility.IsEchoCoated(WorldPaint.GetWall(MainScene, entry.SolidCell, entry.Normal)))
                hidden = true;
        }
        bool visible = !hidden;
        if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
            entry.Visual.Visible = visible;
        if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
            entry.Overdraw.Visible = visible;
        if (entry.Outline != null && GodotObject.IsInstanceValid(entry.Outline))
            entry.Outline.Visible = visible && entry.Outline.Mesh != null;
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

    public bool PlaceWall(Vector3I solidCell, Vector3I normal, string wallId) =>
        PlaceWallWithVariant(solidCell, normal, wallId, -1);

    /// <summary>
    /// Place a wall face. Normal walls store a persistent random 0..2 frame variant
    /// (vanilla tile.wallFrameNumber); explicit variant is used for saves and tests.
    /// </summary>
    public bool PlaceWallWithVariant(Vector3I solidCell, Vector3I normal, string wallId, int variant)
    {
        if (MainScene?.Terrain == null || !IsUnitAxis(normal)) return false;
        if (!WallCatalog.IsKnownWall(wallId)) return false;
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
        var outline = new MeshInstance3D
        {
            Name = $"WallOutline_{wallId}_{solidCell.X}_{solidCell.Y}_{solidCell.Z}_{normal.X}_{normal.Y}_{normal.Z}",
            Transform = new Transform3D(basis, center),
            MaterialOverride = OutlineMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(outline);
        int storedVariant = variant >= 0 ? WallAtlas.PositiveMod(variant, 3) : (int)(GD.Randi() % 3u);
        var entry = new WallEntry
        {
            SolidCell = solidCell,
            Normal = normal,
            WallId = wallId,
            Visual = visual,
            Overdraw = overdraw,
            Outline = outline,
            StoredVariant = storedVariant,
        };
        _walls[key] = entry;
        var neighbors = new List<WallKey>();
        RegisterWallEdges(entry, neighbors);
        UpdateWallVisual(entry);
        RefreshWallKeys(neighbors);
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

    /// <summary>Host-side support check for network placement: solid backing voxel with air in front.</summary>
    public bool HasSolidBacking(Vector3I solidCell, Vector3I normal)
    {
        if (MainScene?.Terrain == null || !IsUnitAxis(normal)) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return tool.GetVoxel(solidCell) != 0 && tool.GetVoxel(solidCell + normal) == 0;
    }

    public int GetWallStoredVariant(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.StoredVariant : -1;

    /// <summary>Update a wall's persisted frame variant in place (client authoritative-state apply).</summary>
    public bool SetWallStoredVariant(Vector3I solidCell, Vector3I normal, int variant)
    {
        if (!_walls.TryGetValue((solidCell, normal), out var entry)) return false;
        if (variant < 0) variant = 0;
        variant = WallAtlas.PositiveMod(variant, 3);
        if (entry.StoredVariant == variant) return true;
        entry.StoredVariant = variant;
        UpdateWallVisual(entry);
        return true;
    }

    public string GetWallId(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.WallId : string.Empty;

    /// <summary>
    /// Change an existing wall face's type/variant in place without changing its solid
    /// backing or normal; used by worldgen conversion (FinishRemixWorld Cloud/Disc walls)
    /// and preserves stored variant/framing.
    /// </summary>
    public bool SetWallType(Vector3I solidCell, Vector3I normal, string wallId, int variant = -1)
    {
        if (!WallCatalog.IsKnownWall(wallId)) return false;
        if (!_walls.TryGetValue((solidCell, normal), out var entry)) return false;
        bool changed = entry.WallId != wallId;
        entry.WallId = wallId;
        if (variant >= 0)
        {
            int stored = WallAtlas.PositiveMod(variant, 3);
            if (entry.StoredVariant != stored)
            {
                entry.StoredVariant = stored;
                changed = true;
            }
        }
        if (!changed) return true;
        MainScene?.MiningSystem?.ClearWallDamage(solidCell, normal);
        var material = GetWallMaterial(wallId);
        if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
            entry.Visual.MaterialOverride = material.Material;
        if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
            entry.Overdraw.MaterialOverride = material.Material;
        var self = new WallKey(entry.SolidCell, entry.Normal);
        var neighbors = new List<WallKey>();
        foreach (var edge in FaceEdges(entry.SolidCell, entry.Normal))
        {
            if (!_edgeWalls.TryGetValue(edge.Key, out var set)) continue;
            foreach (var other in set)
                if (other != self) neighbors.Add(other);
        }
        UpdateWallVisual(entry);
        RefreshWallKeys(neighbors);
        return true;
    }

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

    public int GetWallOutlineMaskForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.OutlineMask : -1;

    public int GetWallStoredVariantForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.StoredVariant : -1;

    public bool HasWallOutlineVisibleForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) && entry.Outline?.Mesh != null;

    /// <summary>Whether both the tile-face and 32px overdraw wall meshes are currently visible.</summary>
    public bool IsWallVisualVisibleForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) &&
        entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual) && entry.Visual.Visible &&
        entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw) && entry.Overdraw.Visible;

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

    internal List<(Vector3I Solid, Vector3I Normal)> RemoveBacking(Vector3I cell)
    {
        var removed = new List<(Vector3I Solid, Vector3I Normal)>();
        foreach (var n in HorizontalNormals)
            if (RemoveWall(cell, n)) removed.Add((cell, n));
        if (RemoveWall(cell, Vector3I.Up)) removed.Add((cell, Vector3I.Up));
        if (RemoveWall(cell, Vector3I.Down)) removed.Add((cell, Vector3I.Down));
        return removed;
    }

    public bool RemoveWall(Vector3I solidCell, Vector3I normal)
    {
        if (!_walls.Remove((solidCell, normal), out var entry)) return false;
        MainScene?.MiningSystem?.ClearWallDamage(solidCell, normal);
        var neighbors = new List<WallKey>();
        UnregisterWallEdges(solidCell, normal, neighbors);
        if (MainScene != null)
        {
            bool hadWallPaint = WorldPaint.GetWall(MainScene, solidCell, normal) != default;
            WorldPaint.ClearWall(MainScene, solidCell, normal);
            if (hadWallPaint && MainScene.Network is { IsHosting: true } paintNet)
                paintNet.NotifyHostPaintWallChanged(solidCell, normal);
        }
        DetachAt(solidCell, normal);
        if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
            entry.Visual.QueueFree();
        if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
            entry.Overdraw.QueueFree();
        if (entry.Outline != null && GodotObject.IsInstanceValid(entry.Outline))
            entry.Outline.QueueFree();
        RefreshWallKeys(neighbors);
        return true;
    }

    /// <summary>
    /// Player/host-authoritative wall destruction: remove the wall and spawn the vanilla
    /// WorldGen.KillWall_GetItemDrops item (if any) as a dropped item at the wall face.
    /// Callers must already have passed CanPlayerSmashWall and the boss-break gate.
    /// Direct worldgen/backing removal must call RemoveWall so it never drops an item.
    /// </summary>
    public bool RemoveWallAndDrop(Vector3I solidCell, Vector3I normal)
    {
        string wallId = GetWallId(solidCell, normal);
        if (string.IsNullOrEmpty(wallId) || !RemoveWall(solidCell, normal)) return false;
        SpawnBreakDrop(solidCell, normal, wallId);
        return true;
    }

    /// <summary>Spawn the KillWall_GetItemDrops item for a broken wall, if the wall has one.</summary>
    public void SpawnBreakDrop(Vector3I solidCell, Vector3I normal, string? wallId)
    {
        if (MainScene?.Terrain == null || string.IsNullOrEmpty(wallId)) return;
        string? itemId = WallDropRules.DropItemIdForWallId(wallId);
        if (string.IsNullOrEmpty(itemId)) return;
        Vector3 pos = MiningSystem.WallFaceCenterWorld(MainScene.Terrain, solidCell, normal);
        MainScene.SpawnManager?.SpawnDroppedItem(itemId, 1, pos);
    }

    public void ClearWalls()
    {
        foreach (var entry in _walls.Values)
        {
            if (entry.Visual != null && GodotObject.IsInstanceValid(entry.Visual))
                entry.Visual.QueueFree();
            if (entry.Overdraw != null && GodotObject.IsInstanceValid(entry.Overdraw))
                entry.Overdraw.QueueFree();
            if (entry.Outline != null && GodotObject.IsInstanceValid(entry.Outline))
                entry.Outline.QueueFree();
        }
        _walls.Clear();
        _edgeWalls.Clear();
        MainScene?.MiningSystem?.ClearAllWallDamage();
    }

    public IEnumerable<(Vector3I SolidCell, Vector3I Normal, string WallId)> ExportWalls()
    {
        foreach (var entry in _walls.Values)
            yield return (entry.SolidCell, entry.Normal, entry.WallId);
    }

    public IEnumerable<(Vector3I SolidCell, Vector3I Normal, string WallId, int Variant)> ExportWallsWithVariant()
    {
        foreach (var entry in _walls.Values)
            yield return (entry.SolidCell, entry.Normal, entry.WallId, entry.StoredVariant);
    }

    public bool HasWallFacing(HashSet<Vector3I> interiorCells)
    {
        foreach (var entry in _walls.Values)
            if (interiorCells.Contains(entry.SolidCell + entry.Normal))
                return true;
        return false;
    }
}
