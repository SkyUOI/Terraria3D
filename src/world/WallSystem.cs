using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Terraria-style background walls: non-colliding wallpapered faces mounted on the air-facing
/// side of solid voxels. Every supported wall item maps through <see cref="WallCatalog"/> to
/// its original vanilla Wall_&lt;n&gt; texture sheet. Faces sample a single 32x32 drawable
/// region from a 36x36 frame selected by the vanilla <see cref="WallAtlas"/> framing tables,
/// persist with the world, satisfy housing background-wall requirements and can be hammered down.
/// Visuals are batched into 16x16x16 chunks (one MeshInstance3D per active WallId + at most one
/// outline mesh per chunk) and distance-culled outside camera render distance.
/// </summary>
public partial class WallSystem : Node3D
{
    public const int VisualChunkSize = NaturalJungleWallStreamer.ChunkSize;
    private const int VisualRadiusChunks = 9; // 144 voxels (beyond VoxelViewer view_distance = 128)
    private const int VisualUnloadRadiusChunks = 10; // 1-chunk hysteresis to prevent boundary thrashing
    private const double EchoPollIntervalSeconds = 0.2;
    private const double CameraCullIntervalSeconds = 0.2;

    public sealed class WallEntry
    {
        public Vector3I SolidCell;
        public Vector3I Normal;
        public string WallId = "WoodWall";
        internal int WallType;
        internal int BlendGroup;
        internal bool IsAnimated;
        internal bool IsEchoWall;
        internal bool IsVisible = true;
        public int FrameColumn;
        public int FrameRow;
        public int FrameVariant;
        public int StoredVariant;
        public int NeighborMask;
        public int OutlineMask;
        public int AnimationFrame;
    }

    private sealed class WallChunk
    {
        public readonly Vector3I Coord;
        public readonly HashSet<WallEntry> Entries = new();
        public readonly Dictionary<string, MeshInstance3D> MaterialMeshes = new();
        public MeshInstance3D? OutlineMesh;
        public bool VisualsActive;

        public WallChunk(Vector3I coord, bool visualsActive)
        {
            Coord = coord;
            VisualsActive = visualsActive;
        }
    }

    private sealed class ChunkMeshBuilder
    {
        public readonly List<Vector3> Positions = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<int> Indices = new();

        public void Clear()
        {
            Positions.Clear();
            Normals.Clear();
            Uvs.Clear();
            Indices.Clear();
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int idx = Positions.Count;
            Positions.Add(a);
            Positions.Add(b);
            Positions.Add(c);
            Positions.Add(d);
            Normals.Add(normal);
            Normals.Add(normal);
            Normals.Add(normal);
            Normals.Add(normal);
            Uvs.Add(ua);
            Uvs.Add(ub);
            Uvs.Add(uc);
            Uvs.Add(ud);
            Indices.Add(idx);
            Indices.Add(idx + 1);
            Indices.Add(idx + 2);
            Indices.Add(idx);
            Indices.Add(idx + 2);
            Indices.Add(idx + 3);
        }

        public ArrayMesh Build()
        {
            var mesh = new ArrayMesh();
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = Positions.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = Normals.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = Uvs.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = Indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }

    private readonly record struct WallKey(Vector3I SolidCell, Vector3I Normal);

    private readonly record struct EdgeKey(int Axis, int A, int B, int Start);

    private readonly record struct FaceEdge(int Bit, EdgeKey Key);

    private readonly record struct FourEdges(FaceEdge E0, FaceEdge E1, FaceEdge E2, FaceEdge E3);

    private readonly record struct FaceOrientation(Vector3 Right, Vector3 Up, Vector3 Normal);

    private sealed class MaterialEntry
    {
        public Material Material = null!;
        public int Width = WallAtlas.SheetWidth;
        public int Height = WallAtlas.SheetHeight;
    }

    private readonly Dictionary<(Vector3I Cell, Vector3I Normal), WallEntry> _walls = new();
    private readonly Dictionary<EdgeKey, HashSet<WallKey>> _edgeWalls = new();
    private readonly Dictionary<Vector3I, WallChunk> _chunks = new();
    private readonly HashSet<Vector3I> _dirtyChunks = new();
    private readonly HashSet<WallKey> _animatedWalls = new();
    private readonly HashSet<WallKey> _echoWalls = new();
    private readonly HashSet<WallKey> _echoCoatedWalls = new();
    private readonly HashSet<WallKey> _batchDirtyEntries = new();
    private readonly List<WallKey> _neighborScratch = new(16);
    private readonly HashSet<WallKey> _seenScratch = new();
    private readonly List<Vector3I> _dirtyChunkScratch = new();
    private readonly List<string> _staleMaterialScratch = new();
    private readonly List<WallKey> _echoKeyScratch = new();
    private readonly Dictionary<string, ChunkMeshBuilder> _materialBuilders = new();
    private readonly Stack<ChunkMeshBuilder> _builderPool = new();
    private readonly ChunkMeshBuilder _outlineBuilder = new();

    private static readonly Dictionary<string, MaterialEntry> MaterialCache = new();
    private static StandardMaterial3D? _outlineMaterial;
    private static readonly Vector3I[] AllUnitNormals =
        [Vector3I.Back, Vector3I.Forward, Vector3I.Right, Vector3I.Left, Vector3I.Up, Vector3I.Down];
    private static readonly FaceOrientation[] Orientations = BuildOrientations();

    private double _wallTicks;
    private long _animationTick;
    private bool _echoShow;
    private bool _echoInitialized;
    private double _echoPollTimer;
    private double _cameraCullTimer;
    private Vector3I _lastVisualCameraChunk = new(int.MinValue, int.MinValue, int.MinValue);
    private int _batchDepth;
    private bool _flushScheduled;

    public Main? MainScene { get; set; }

    // Vanilla Main.wallHouse (1.4.6.2 Main.cs Initialize): walls valid for housing and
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

    /// <summary>True if any wall face at the voxel cell uses vanilla unbreakable WallID 350.</summary>
    public bool HasUnbreakableWallAt(Vector3I cell)
    {
        foreach (Vector3I normal in AllUnitNormals)
        {
            if (!HasWall(cell, normal)) continue;
            string wallId = GetWallId(cell, normal);
            if (WallCatalog.TryGetWallId(wallId, out int wallType) &&
                IsUnbreakableWallType(wallType))
                return true;
        }
        return false;
    }

    /// <summary>
    /// 3D mapping of vanilla Player.CanPlayerSmashWall: the 2D tile 3x3 neighbourhood maps to
    /// the same-plane 3x3 wall faces (solid cells shifted along the wall face's two tangents).
    /// Perpendicular walls around a 3D corner are separate planes and do not expose each other.
    /// </summary>
    public bool CanPlayerSmashWall(Vector3I solidCell, Vector3I normal)
    {
        if (!_walls.TryGetValue((solidCell, normal), out var entry)) return false;
        int wallType = entry.WallType;
        if (wallType <= 0 || wallType == UnbreakableWallType) return false;
        if (HouseWallTypes.Contains(wallType)) return true;
        var (up, right) = PlaneTangents(normal);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector3I neighbor = solidCell + right * dx + up * dy;
                if (!_walls.TryGetValue((neighbor, normal), out var other) || HouseWallTypes.Contains(other.WallType))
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
            _echoPollTimer += delta;
            if (!_echoInitialized || _echoPollTimer >= EchoPollIntervalSeconds)
            {
                _echoPollTimer = 0.0;
                bool echoShow = EchoVisibility.ShouldShowInvisibleBlocksAndWalls(MainScene);
                if (!_echoInitialized || echoShow != _echoShow)
                {
                    _echoInitialized = true;
                    RefreshEchoVisibility(echoShow);
                }
            }

            _cameraCullTimer += delta;
            if (_chunks.Count > 0 && (_lastVisualCameraChunk.X == int.MinValue || _cameraCullTimer >= CameraCullIntervalSeconds))
            {
                _cameraCullTimer = 0.0;
                UpdateChunkVisualCulling();
            }
        }

        if (MainScene?.WorldEvents is { } events)
        {
            float speed = Mathf.Clamp((Mathf.Abs(events.WindSpeedCurrent) - 0.08f) / (1.2f - 0.08f), 0, 1);
            BannerPhase = (BannerPhase + (float)delta * Mathf.Tau * (1 + speed * 5) / 7) % Mathf.Tau;
        }

        _wallTicks += delta * 60.0;
        long tick = (long)Math.Floor(_wallTicks);
        if (tick != _animationTick) SetAnimationTick(tick);

        if (_dirtyChunks.Count > 0 && _batchDepth == 0)
            FlushDirtyChunks();
    }

    public int WallCount => _walls.Count;

    public void BeginBatch() => _batchDepth++;

    public void EndBatch()
    {
        if (_batchDepth <= 0) return;
        _batchDepth--;
        if (_batchDepth == 0)
        {
            FlushBatchDirtyEntries();
            ScheduleFlush();
        }
    }

    public static bool IsUnitAxis(Vector3I v) =>
        (v.X != 0 && v.Y == 0 && v.Z == 0 && Mathf.Abs(v.X) == 1) ||
        (v.Y != 0 && v.X == 0 && v.Z == 0 && Mathf.Abs(v.Y) == 1) ||
        (v.Z != 0 && v.X == 0 && v.Y == 0 && Mathf.Abs(v.Z) == 1);

    private static Vector3I ChunkOf(Vector3I cell) => new(
        NaturalJungleWallStreamer.FloorDiv(cell.X, VisualChunkSize),
        NaturalJungleWallStreamer.FloorDiv(cell.Y, VisualChunkSize),
        NaturalJungleWallStreamer.FloorDiv(cell.Z, VisualChunkSize));

    private static int ChebyshevDistance(Vector3I a, Vector3I b) =>
        Math.Max(Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)), Math.Abs(a.Z - b.Z));

    private static FaceOrientation[] BuildOrientations()
    {
        var arr = new FaceOrientation[6];
        for (int i = 0; i < 6; i++)
        {
            Basis b = WallBasis(AllUnitNormals[i]);
            arr[i] = new FaceOrientation(b * Vector3.Right, b * Vector3.Up, b * Vector3.Back);
        }
        return arr;
    }

    private static FaceOrientation GetOrientation(Vector3I normal)
    {
        if (normal.Z > 0) return Orientations[0];
        if (normal.Z < 0) return Orientations[1];
        if (normal.X > 0) return Orientations[2];
        if (normal.X < 0) return Orientations[3];
        if (normal.Y > 0) return Orientations[4];
        return Orientations[5];
    }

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

    private static Rect2 ComputeWallUvRect(int textureWidth, int textureHeight, int frameX, int frameY, bool center)
    {
        int pixelOffset = center ? 8 : 0;
        int drawSize = center ? 16 : WallAtlas.DrawSize;
        float u0 = (frameX + pixelOffset) / (float)textureWidth;
        float u1 = (frameX + pixelOffset + drawSize) / (float)textureWidth;
        float v0 = (frameY + pixelOffset) / (float)textureHeight;
        float v1 = (frameY + pixelOffset + drawSize) / (float)textureHeight;
        return new Rect2(u0, v0, u1 - u0, v1 - v0);
    }

    private static Material OutlineMaterial => _outlineMaterial ??= new StandardMaterial3D
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color(0f, 0f, 0f, 71f / 255f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
    };

    private static int AxisIndex(Vector3I v) => v.X != 0 ? 0 : v.Y != 0 ? 1 : 2;

    private static int AxisComponent(Vector3I v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    private static EdgeKey EdgeFromPoints(Vector3I a, Vector3I b)
    {
        if (a.X != b.X) return new EdgeKey(0, a.Y, a.Z, Math.Min(a.X, b.X));
        if (a.Y != b.Y) return new EdgeKey(1, a.X, a.Z, Math.Min(a.Y, b.Y));
        return new EdgeKey(2, a.X, a.Y, Math.Min(a.Z, b.Z));
    }

    private static Vector3I MakeEdgePoint(int normalAxis, int plane, int rightAxis, int r, int upAxis, int u)
    {
        int x = 0, y = 0, z = 0;
        if (normalAxis == 0) x = plane; else if (normalAxis == 1) y = plane; else z = plane;
        if (rightAxis == 0) x = r; else if (rightAxis == 1) y = r; else z = r;
        if (upAxis == 0) x = u; else if (upAxis == 1) y = u; else z = u;
        return new Vector3I(x, y, z);
    }

    /// <summary>
    /// Face edges in doubled cell coordinates. Matching the same geometric edge connects both
    /// coplanar neighbors and perpendicular wall faces around 3D corners.
    /// </summary>
    private static FourEdges FaceEdges(Vector3I solidCell, Vector3I normal)
    {
        var (up, right) = PlaneTangents(normal);
        int normalAxis = AxisIndex(normal);
        int rightAxis = AxisIndex(right);
        int upAxis = AxisIndex(up);
        int loX = solidCell.X * 2, loY = solidCell.Y * 2, loZ = solidCell.Z * 2;
        int loN = normalAxis == 0 ? loX : normalAxis == 1 ? loY : loZ;
        int loR = rightAxis == 0 ? loX : rightAxis == 1 ? loY : loZ;
        int loU = upAxis == 0 ? loX : upAxis == 1 ? loY : loZ;
        int plane = AxisComponent(normal, normalAxis) > 0 ? loN + 2 : loN;
        int rightPos = AxisComponent(right, rightAxis) > 0 ? loR + 2 : loR;
        int leftPos = AxisComponent(right, rightAxis) > 0 ? loR : loR + 2;
        int upPos = AxisComponent(up, upAxis) > 0 ? loU + 2 : loU;
        int downPos = AxisComponent(up, upAxis) > 0 ? loU : loU + 2;

        Vector3I topLeft = MakeEdgePoint(normalAxis, plane, rightAxis, leftPos, upAxis, upPos);
        Vector3I topRight = MakeEdgePoint(normalAxis, plane, rightAxis, rightPos, upAxis, upPos);
        Vector3I bottomLeft = MakeEdgePoint(normalAxis, plane, rightAxis, leftPos, upAxis, downPos);
        Vector3I bottomRight = MakeEdgePoint(normalAxis, plane, rightAxis, rightPos, upAxis, downPos);
        return new FourEdges(
            new FaceEdge(1, EdgeFromPoints(topLeft, topRight)),
            new FaceEdge(2, EdgeFromPoints(topLeft, bottomLeft)),
            new FaceEdge(4, EdgeFromPoints(topRight, bottomRight)),
            new FaceEdge(8, EdgeFromPoints(bottomLeft, bottomRight)));
    }

    private void RegisterOneEdge(EdgeKey edgeKey, WallKey self, List<WallKey> neighbors)
    {
        if (!_edgeWalls.TryGetValue(edgeKey, out var set))
        {
            set = new HashSet<WallKey>();
            _edgeWalls[edgeKey] = set;
        }
        foreach (var other in set)
            if (other != self) neighbors.Add(other);
        set.Add(self);
    }

    private void RegisterWallEdges(WallEntry entry, List<WallKey> neighbors)
    {
        var self = new WallKey(entry.SolidCell, entry.Normal);
        var edges = FaceEdges(entry.SolidCell, entry.Normal);
        RegisterOneEdge(edges.E0.Key, self, neighbors);
        RegisterOneEdge(edges.E1.Key, self, neighbors);
        RegisterOneEdge(edges.E2.Key, self, neighbors);
        RegisterOneEdge(edges.E3.Key, self, neighbors);
    }

    private void UnregisterOneEdge(EdgeKey edgeKey, WallKey self, List<WallKey> neighbors)
    {
        if (!_edgeWalls.TryGetValue(edgeKey, out var set)) return;
        set.Remove(self);
        foreach (var other in set) neighbors.Add(other);
        if (set.Count == 0) _edgeWalls.Remove(edgeKey);
    }

    private void UnregisterWallEdges(Vector3I solidCell, Vector3I normal, List<WallKey> neighbors)
    {
        var self = new WallKey(solidCell, normal);
        var edges = FaceEdges(solidCell, normal);
        UnregisterOneEdge(edges.E0.Key, self, neighbors);
        UnregisterOneEdge(edges.E1.Key, self, neighbors);
        UnregisterOneEdge(edges.E2.Key, self, neighbors);
        UnregisterOneEdge(edges.E3.Key, self, neighbors);
    }

    private void CollectEdgeNeighbors(Vector3I solidCell, Vector3I normal, List<WallKey> neighbors)
    {
        var self = new WallKey(solidCell, normal);
        var edges = FaceEdges(solidCell, normal);
        CollectOneEdgeNeighbors(edges.E0.Key, self, neighbors);
        CollectOneEdgeNeighbors(edges.E1.Key, self, neighbors);
        CollectOneEdgeNeighbors(edges.E2.Key, self, neighbors);
        CollectOneEdgeNeighbors(edges.E3.Key, self, neighbors);
    }

    private void CollectOneEdgeNeighbors(EdgeKey edgeKey, WallKey self, List<WallKey> neighbors)
    {
        if (!_edgeWalls.TryGetValue(edgeKey, out var set)) return;
        foreach (var other in set)
            if (other != self) neighbors.Add(other);
    }

    private void EvaluateEdge(FaceEdge edge, WallKey self, int ownBlend, ref int mask, ref int outlineMask)
    {
        if (!_edgeWalls.TryGetValue(edge.Key, out var set)) return;
        bool connects = false;
        bool outline = false;
        foreach (var other in set)
        {
            if (other == self) continue;
            connects = true;
            if (!outline && _walls.TryGetValue((other.SolidCell, other.Normal), out var otherEntry) &&
                otherEntry.BlendGroup != ownBlend)
            {
                outline = true;
            }
        }
        if (connects) mask |= edge.Bit;
        if (outline) outlineMask |= edge.Bit;
    }

    private bool ComputeWallVisibility(WallEntry entry)
    {
        if (_echoShow) return true;
        if (entry.IsEchoWall) return false;
        var key = new WallKey(entry.SolidCell, entry.Normal);
        if (_echoCoatedWalls.Contains(key)) return false;
        return true;
    }

    private void RecomputeWallState(WallEntry entry)
    {
        int wallType = entry.WallType;
        var (up, right) = PlaneTangents(entry.Normal);
        var self = new WallKey(entry.SolidCell, entry.Normal);
        int ownBlend = entry.BlendGroup;
        int mask = 0;
        int outlineMask = 0;
        var edges = FaceEdges(entry.SolidCell, entry.Normal);
        EvaluateEdge(edges.E0, self, ownBlend, ref mask, ref outlineMask);
        EvaluateEdge(edges.E1, self, ownBlend, ref mask, ref outlineMask);
        EvaluateEdge(edges.E2, self, ownBlend, ref mask, ref outlineMask);
        EvaluateEdge(edges.E3, self, ownBlend, ref mask, ref outlineMask);

        int i = Dot(entry.SolidCell, right);
        int j = Dot(entry.SolidCell, up);
        int variant = WallAtlas.Variation(wallType, i, j, entry.StoredVariant);
        var (column, row) = WallAtlas.FrameCell(mask, variant, i, j);
        int animationFrame = entry.IsAnimated ? WallAtlas.AnimationFrame(wallType, _animationTick, i, j) : 0;

        entry.FrameColumn = column;
        entry.FrameRow = row;
        entry.FrameVariant = variant;
        entry.NeighborMask = mask;
        entry.OutlineMask = outlineMask;
        entry.AnimationFrame = animationFrame;
        entry.IsVisible = ComputeWallVisibility(entry);
        MarkChunkDirty(ChunkOf(entry.SolidCell));
    }

    private void RefreshWallKeys(List<WallKey> neighbors)
    {
        if (neighbors.Count == 0) return;
        _seenScratch.Clear();
        for (int idx = 0; idx < neighbors.Count; idx++)
        {
            var neighbor = neighbors[idx];
            if (_seenScratch.Add(neighbor) && _walls.TryGetValue((neighbor.SolidCell, neighbor.Normal), out var entry))
                RecomputeWallState(entry);
        }
    }

    private void FlushBatchDirtyEntries()
    {
        if (_batchDirtyEntries.Count == 0) return;
        foreach (var key in _batchDirtyEntries)
            if (_walls.TryGetValue((key.SolidCell, key.Normal), out var entry))
                RecomputeWallState(entry);
        _batchDirtyEntries.Clear();
    }

    private void MarkChunkDirty(Vector3I coord)
    {
        if (_chunks.TryGetValue(coord, out var chunk) && chunk.VisualsActive)
            _dirtyChunks.Add(coord);
    }

    private void ScheduleFlush()
    {
        if (_flushScheduled || _dirtyChunks.Count == 0 || !IsInsideTree()) return;
        _flushScheduled = true;
        CallDeferred(MethodName.FlushDirtyChunks);
    }

    public void FlushDirtyChunks()
    {
        _flushScheduled = false;
        if (!IsInsideTree() || IsQueuedForDeletion()) return;
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        if (_dirtyChunks.Count == 0) return;
        if (MainScene?.Terrain is not { } terrain || !GodotObject.IsInstanceValid(terrain)) return;

        _dirtyChunkScratch.Clear();
        foreach (var coord in _dirtyChunks) _dirtyChunkScratch.Add(coord);
        _dirtyChunks.Clear();

        Transform3D terrainTransform = terrain.GlobalTransform;
        for (int i = 0; i < _dirtyChunkScratch.Count; i++)
        {
            var coord = _dirtyChunkScratch[i];
            if (_chunks.TryGetValue(coord, out var chunk) && chunk.VisualsActive)
                RebuildChunkVisuals(chunk, terrainTransform);
        }
    }

    private ChunkMeshBuilder RentBuilder(string wallId)
    {
        if (_materialBuilders.TryGetValue(wallId, out var builder)) return builder;
        builder = _builderPool.Count > 0 ? _builderPool.Pop() : new ChunkMeshBuilder();
        builder.Clear();
        _materialBuilders[wallId] = builder;
        return builder;
    }

    private void ReturnBuilders()
    {
        foreach (var builder in _materialBuilders.Values)
        {
            builder.Clear();
            _builderPool.Push(builder);
        }
        _materialBuilders.Clear();
        _outlineBuilder.Clear();
    }

    private MeshInstance3D GetOrCreateMaterialMesh(WallChunk chunk, string wallId, Vector3 chunkOriginWorld)
    {
        if (chunk.MaterialMeshes.TryGetValue(wallId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.Position = chunkOriginWorld;
            existing.Visible = true;
            return existing;
        }
        var mat = GetWallMaterial(wallId);
        var mi = new MeshInstance3D
        {
            Name = $"WallChunk_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}_{wallId}",
            Position = chunkOriginWorld,
            MaterialOverride = mat.Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(mi);
        mi.AddToGroup("placed_wall");
        chunk.MaterialMeshes[wallId] = mi;
        return mi;
    }

    private void RebuildChunkVisuals(WallChunk chunk, Transform3D terrainTransform)
    {
        if (chunk.Entries.Count == 0)
        {
            UnloadChunkVisuals(chunk);
            return;
        }

        Vector3 chunkOriginWorld = terrainTransform * new Vector3(
            chunk.Coord.X * VisualChunkSize,
            chunk.Coord.Y * VisualChunkSize,
            chunk.Coord.Z * VisualChunkSize);
        float halfCenter = Constants.BlockSize * 0.5f;
        float halfOverdraw = Constants.BlockSize;
        float outlineWidth = Constants.BlockSize * (2f / 16f);

        ReturnBuilders();

        foreach (var entry in chunk.Entries)
        {
            if (!entry.IsVisible) continue;
            var matEntry = GetWallMaterial(entry.WallId);
            var builder = RentBuilder(entry.WallId);
            var orient = GetOrientation(entry.Normal);

            Vector3 localCenter = new(entry.SolidCell.X + 0.5f, entry.SolidCell.Y + 0.5f, entry.SolidCell.Z + 0.5f);
            Vector3 basePos = terrainTransform * localCenter;
            Vector3 normalWorld = (terrainTransform.Basis * (Vector3)entry.Normal).Normalized();
            Vector3 relBase = basePos - chunkOriginWorld;

            int frameX = entry.FrameColumn * WallAtlas.FrameSize;
            int frameY = entry.FrameRow * WallAtlas.FrameSize + entry.AnimationFrame * WallAtlas.AnimationStride;

            // Emit 32x32 overdraw quad first (slightly behind center) so even Alpha-blended walls
            // composite center over overdraw cleanly, matching the original 2-node depth offsets.
            float stagger = 0.0012f * (WallAtlas.PositiveMod(CellSeed(entry.SolidCell, entry.Normal), 5) / 4f);
            Vector3 overdrawPos = relBase + normalWorld * (halfCenter + 0.010f + stagger);
            EmitFaceQuad(builder, overdrawPos, orient, halfOverdraw,
                matEntry.Width, matEntry.Height, frameX, frameY, center: false);

            Vector3 centerPos = relBase + normalWorld * (halfCenter + 0.014f);
            EmitFaceQuad(builder, centerPos, orient, halfCenter,
                matEntry.Width, matEntry.Height, frameX, frameY, center: true);

            if (entry.OutlineMask != 0)
            {
                Vector3 outlinePos = relBase + normalWorld * (halfCenter + 0.017f);
                EmitOutlineQuads(_outlineBuilder, outlinePos, orient, halfCenter, outlineWidth, entry.OutlineMask);
            }
        }

        // Apply built meshes per WallId and remove materials no longer present in this chunk.
        _staleMaterialScratch.Clear();
        foreach (var wallId in chunk.MaterialMeshes.Keys)
            if (!_materialBuilders.ContainsKey(wallId))
                _staleMaterialScratch.Add(wallId);
        for (int i = 0; i < _staleMaterialScratch.Count; i++)
        {
            string staleId = _staleMaterialScratch[i];
            if (chunk.MaterialMeshes.Remove(staleId, out var staleMesh) && GodotObject.IsInstanceValid(staleMesh))
                staleMesh.QueueFree();
        }

        foreach (var (wallId, builder) in _materialBuilders)
        {
            var mi = GetOrCreateMaterialMesh(chunk, wallId, chunkOriginWorld);
            mi.Mesh = builder.Build();
        }

        // Apply outline mesh (only created when at least one differing-blend edge exists in chunk).
        if (_outlineBuilder.Positions.Count > 0)
        {
            if (chunk.OutlineMesh == null || !GodotObject.IsInstanceValid(chunk.OutlineMesh))
            {
                chunk.OutlineMesh = new MeshInstance3D
                {
                    Name = $"WallChunkOutline_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}",
                    Position = chunkOriginWorld,
                    MaterialOverride = OutlineMaterial,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(chunk.OutlineMesh);
            }
            else
            {
                chunk.OutlineMesh.Position = chunkOriginWorld;
                chunk.OutlineMesh.Visible = true;
            }
            chunk.OutlineMesh.Mesh = _outlineBuilder.Build();
        }
        else if (chunk.OutlineMesh != null)
        {
            if (GodotObject.IsInstanceValid(chunk.OutlineMesh))
                chunk.OutlineMesh.QueueFree();
            chunk.OutlineMesh = null;
        }

        ReturnBuilders();
    }

    private static void EmitFaceQuad(ChunkMeshBuilder builder, Vector3 pos, FaceOrientation orient,
        float half, int textureWidth, int textureHeight, int frameX, int frameY, bool center)
    {
        Rect2 uv = ComputeWallUvRect(textureWidth, textureHeight, frameX, frameY, center);
        Vector3 rx = orient.Right * half;
        Vector3 uy = orient.Up * half;
        Vector3 a = pos - rx + uy;
        Vector3 b = pos + rx + uy;
        Vector3 c = pos + rx - uy;
        Vector3 d = pos - rx - uy;
        float u0 = uv.Position.X;
        float v0 = uv.Position.Y;
        float u1 = u0 + uv.Size.X;
        float v1 = v0 + uv.Size.Y;
        builder.AddQuad(a, b, c, d, orient.Normal,
            new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
    }

    private static void EmitOutlineQuads(ChunkMeshBuilder builder, Vector3 pos, FaceOrientation orient,
        float half, float w, int mask)
    {
        if ((mask & 1) != 0) EmitOutlineStrip(builder, pos, orient, -half, half - w, half, half);
        if ((mask & 2) != 0) EmitOutlineStrip(builder, pos, orient, -half, -half, -half + w, half);
        if ((mask & 4) != 0) EmitOutlineStrip(builder, pos, orient, half - w, -half, half, half);
        if ((mask & 8) != 0) EmitOutlineStrip(builder, pos, orient, -half, -half, half, -half + w);
    }

    private static void EmitOutlineStrip(ChunkMeshBuilder builder, Vector3 pos, FaceOrientation orient,
        float x0, float y0, float x1, float y1)
    {
        Vector3 a = pos + orient.Right * x0 + orient.Up * y1;
        Vector3 b = pos + orient.Right * x1 + orient.Up * y1;
        Vector3 c = pos + orient.Right * x1 + orient.Up * y0;
        Vector3 d = pos + orient.Right * x0 + orient.Up * y0;
        builder.AddQuad(a, b, c, d, orient.Normal, Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero);
    }

    private void UnloadChunkVisuals(WallChunk chunk)
    {
        foreach (var mi in chunk.MaterialMeshes.Values)
            if (GodotObject.IsInstanceValid(mi)) mi.QueueFree();
        chunk.MaterialMeshes.Clear();
        if (chunk.OutlineMesh != null)
        {
            if (GodotObject.IsInstanceValid(chunk.OutlineMesh))
                chunk.OutlineMesh.QueueFree();
            chunk.OutlineMesh = null;
        }
        chunk.VisualsActive = false;
        _dirtyChunks.Remove(chunk.Coord);
    }

    private void UpdateChunkVisualCulling()
    {
        if (MainScene?.Terrain is not { } terrain || !GodotObject.IsInstanceValid(terrain)) return;
        Vector3? refPos = GetViewport()?.GetCamera3D()?.GlobalPosition ?? MainScene.Player?.GlobalPosition;
        if (refPos == null) return;
        var voxel = (Vector3I)terrain.ToLocal(refPos.Value).Floor();
        var camChunk = ChunkOf(voxel);
        if (camChunk == _lastVisualCameraChunk) return;
        _lastVisualCameraChunk = camChunk;

        foreach (var (coord, chunk) in _chunks)
        {
            int dist = ChebyshevDistance(coord, camChunk);
            if (dist <= VisualRadiusChunks)
            {
                if (!chunk.VisualsActive && chunk.Entries.Count > 0)
                {
                    chunk.VisualsActive = true;
                    _dirtyChunks.Add(coord);
                }
            }
            else if (dist > VisualUnloadRadiusChunks && chunk.VisualsActive)
            {
                UnloadChunkVisuals(chunk);
            }
        }
        if (_dirtyChunks.Count > 0) ScheduleFlush();
    }

    private WallChunk GetOrCreateChunk(Vector3I coord)
    {
        if (_chunks.TryGetValue(coord, out var chunk)) return chunk;
        bool active = _lastVisualCameraChunk.X == int.MinValue ||
            ChebyshevDistance(coord, _lastVisualCameraChunk) <= VisualRadiusChunks;
        chunk = new WallChunk(coord, active);
        _chunks[coord] = chunk;
        return chunk;
    }

    /// <summary>
    /// Local echo sight hides Echo Wall (WallID 318) and Echo Coated walls without removing
    /// them from physics/housing/framing state, mirroring vanilla WallDrawing's skip check.
    /// </summary>
    public void RefreshEchoVisibility(bool show)
    {
        _echoShow = show;
        _echoInitialized = true;
        if (_echoWalls.Count == 0 && _echoCoatedWalls.Count == 0) return;

        foreach (var key in _echoWalls)
            UpdateSingleEchoVisibility(key);

        if (_echoCoatedWalls.Count > 0)
        {
            _echoKeyScratch.Clear();
            foreach (var key in _echoCoatedWalls) _echoKeyScratch.Add(key);
            for (int i = 0; i < _echoKeyScratch.Count; i++)
            {
                var key = _echoKeyScratch[i];
                if (MainScene != null &&
                    !EchoVisibility.IsEchoCoated(WorldPaint.GetWall(MainScene, key.SolidCell, key.Normal)))
                {
                    _echoCoatedWalls.Remove(key);
                }
                UpdateSingleEchoVisibility(key);
            }
        }
        ScheduleFlush();
    }

    /// <summary>Refresh one wall after its Echo coating changed (or sight changed).</summary>
    public void RefreshWallEchoVisibility(Vector3I solidCell, Vector3I normal)
    {
        var key = new WallKey(solidCell, normal);
        bool coated = MainScene != null &&
            EchoVisibility.IsEchoCoated(WorldPaint.GetWall(MainScene, solidCell, normal));
        if (coated) _echoCoatedWalls.Add(key);
        else _echoCoatedWalls.Remove(key);

        if (MainScene != null)
        {
            bool show = EchoVisibility.ShouldShowInvisibleBlocksAndWalls(MainScene);
            if (!_echoInitialized || show != _echoShow)
            {
                RefreshEchoVisibility(show);
                return;
            }
        }
        if (UpdateSingleEchoVisibility(key))
            ScheduleFlush();
    }

    private bool UpdateSingleEchoVisibility(WallKey key)
    {
        if (!_walls.TryGetValue((key.SolidCell, key.Normal), out var entry)) return false;
        bool visible = ComputeWallVisibility(entry);
        if (entry.IsVisible == visible) return false;
        entry.IsVisible = visible;
        MarkChunkDirty(ChunkOf(entry.SolidCell));
        return true;
    }

    private void SetAnimationTick(long tick)
    {
        if (tick == _animationTick) return;
        _animationTick = tick;
        if (_animatedWalls.Count == 0) return;
        bool anyDirty = false;
        foreach (var key in _animatedWalls)
        {
            if (!_walls.TryGetValue((key.SolidCell, key.Normal), out var entry)) continue;
            var (up, right) = PlaneTangents(entry.Normal);
            int i = Dot(entry.SolidCell, right);
            int j = Dot(entry.SolidCell, up);
            int nextFrame = WallAtlas.AnimationFrame(entry.WallType, _animationTick, i, j);
            if (nextFrame == entry.AnimationFrame) continue;
            entry.AnimationFrame = nextFrame;
            MarkChunkDirty(ChunkOf(entry.SolidCell));
            anyDirty = true;
        }
        if (anyDirty) ScheduleFlush();
    }

    public void SetWallAnimationTickForTest(int tick)
    {
        if (tick < 0) tick = 0;
        bool changed = tick != _animationTick;
        _animationTick = tick;
        _wallTicks = tick;
        if (!changed || _animatedWalls.Count == 0) return;
        foreach (var key in _animatedWalls)
        {
            if (!_walls.TryGetValue((key.SolidCell, key.Normal), out var entry)) continue;
            var (up, right) = PlaneTangents(entry.Normal);
            int i = Dot(entry.SolidCell, right);
            int j = Dot(entry.SolidCell, up);
            int nextFrame = WallAtlas.AnimationFrame(entry.WallType, _animationTick, i, j);
            if (nextFrame == entry.AnimationFrame) continue;
            entry.AnimationFrame = nextFrame;
            MarkChunkDirty(ChunkOf(entry.SolidCell));
        }
        ScheduleFlush();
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

        int wallType = WallCatalog.TryGetWallId(wallId, out int parsedWallId) ? parsedWallId : 0;
        bool isAnimated = WallAtlas.IsAnimated(wallType);
        bool isEchoWall = EchoVisibility.IsEchoWall(wallId);
        int storedVariant = variant >= 0 ? WallAtlas.PositiveMod(variant, 3) : (int)(GD.Randi() % 3u);
        var entry = new WallEntry
        {
            SolidCell = solidCell,
            Normal = normal,
            WallId = wallId,
            WallType = wallType,
            BlendGroup = WallAtlas.BlendGroup(wallType),
            IsAnimated = isAnimated,
            IsEchoWall = isEchoWall,
            StoredVariant = storedVariant,
        };
        _walls[key] = entry;

        var wallKey = new WallKey(solidCell, normal);
        if (isAnimated) _animatedWalls.Add(wallKey);
        if (isEchoWall) _echoWalls.Add(wallKey);
        if (MainScene != null && EchoVisibility.IsEchoCoated(WorldPaint.GetWall(MainScene, solidCell, normal)))
            _echoCoatedWalls.Add(wallKey);

        Vector3I chunkCoord = ChunkOf(solidCell);
        var chunk = GetOrCreateChunk(chunkCoord);
        chunk.Entries.Add(entry);

        _neighborScratch.Clear();
        RegisterWallEdges(entry, _neighborScratch);

        if (_batchDepth > 0)
        {
            _batchDirtyEntries.Add(wallKey);
            for (int i = 0; i < _neighborScratch.Count; i++)
                _batchDirtyEntries.Add(_neighborScratch[i]);
            return true;
        }

        RecomputeWallState(entry);
        RefreshWallKeys(_neighborScratch);

        // Ensure an immediate "placed_wall" MeshInstance3D exists for synchronous test queries
        // when the chunk is active and this wall is visible.
        if (chunk.VisualsActive && entry.IsVisible && !chunk.MaterialMeshes.ContainsKey(wallId))
        {
            Vector3 chunkOriginWorld = MainScene.Terrain.GlobalTransform * new Vector3(
                chunkCoord.X * VisualChunkSize,
                chunkCoord.Y * VisualChunkSize,
                chunkCoord.Z * VisualChunkSize);
            GetOrCreateMaterialMesh(chunk, wallId, chunkOriginWorld);
        }
        ScheduleFlush();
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
        RecomputeWallState(entry);
        ScheduleFlush();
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
        int wallType = WallCatalog.TryGetWallId(wallId, out int parsedWallId) ? parsedWallId : 0;
        entry.WallType = wallType;
        entry.BlendGroup = WallAtlas.BlendGroup(wallType);
        entry.IsAnimated = WallAtlas.IsAnimated(wallType);
        entry.IsEchoWall = EchoVisibility.IsEchoWall(wallId);

        var wallKey = new WallKey(solidCell, normal);
        if (entry.IsAnimated) _animatedWalls.Add(wallKey);
        else _animatedWalls.Remove(wallKey);
        if (entry.IsEchoWall) _echoWalls.Add(wallKey);
        else _echoWalls.Remove(wallKey);

        _neighborScratch.Clear();
        CollectEdgeNeighbors(entry.SolidCell, entry.Normal, _neighborScratch);
        if (_batchDepth > 0)
        {
            _batchDirtyEntries.Add(wallKey);
            for (int i = 0; i < _neighborScratch.Count; i++)
                _batchDirtyEntries.Add(_neighborScratch[i]);
            return true;
        }

        RecomputeWallState(entry);
        RefreshWallKeys(_neighborScratch);
        ScheduleFlush();
        return true;
    }

    public string GetWallTexturePathForTest(Vector3I solidCell, Vector3I normal)
    {
        if (!_walls.TryGetValue((solidCell, normal), out var entry)) return string.Empty;
        return GetWallMaterial(entry.WallId).Material is StandardMaterial3D mat && mat.AlbedoTexture != null
            ? mat.AlbedoTexture.ResourcePath
            : string.Empty;
    }

    /// <summary>Returns (frame column 0..12, frame row 0..6, variation 0..3) for tests.</summary>
    public Vector3I GetWallFrameForTest(Vector3I solidCell, Vector3I normal)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        return _walls.TryGetValue((solidCell, normal), out var entry)
            ? new Vector3I(entry.FrameColumn, entry.FrameRow, entry.FrameVariant)
            : new Vector3I(-1, -1, -1);
    }

    public int GetWallMaskForTest(Vector3I solidCell, Vector3I normal)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        return _walls.TryGetValue((solidCell, normal), out var entry) ? entry.NeighborMask : -1;
    }

    public int GetWallOutlineMaskForTest(Vector3I solidCell, Vector3I normal)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        return _walls.TryGetValue((solidCell, normal), out var entry) ? entry.OutlineMask : -1;
    }

    public int GetWallStoredVariantForTest(Vector3I solidCell, Vector3I normal) =>
        _walls.TryGetValue((solidCell, normal), out var entry) ? entry.StoredVariant : -1;

    public bool HasWallOutlineVisibleForTest(Vector3I solidCell, Vector3I normal)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        return _walls.TryGetValue((solidCell, normal), out var entry) && entry.OutlineMask != 0;
    }

    /// <summary>Whether both the tile-face and 32px overdraw wall meshes are currently visible.</summary>
    public bool IsWallVisualVisibleForTest(Vector3I solidCell, Vector3I normal)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        return _walls.TryGetValue((solidCell, normal), out var entry) && entry.IsVisible;
    }

    public int GetWallAnimationFrameForTest(Vector3I solidCell, Vector3I normal)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        return _walls.TryGetValue((solidCell, normal), out var entry) ? entry.AnimationFrame : -1;
    }

    /// <summary>Normalized UV rectangle of the full 32x32 frame overdraw mesh for tests.</summary>
    public Rect2 GetWallUvRectForTest(Vector3I solidCell, Vector3I normal) =>
        GetWallUvRectInternal(solidCell, normal, center: false);

    /// <summary>Normalized UV rectangle of the 16x16 tile-face center mesh for tests.</summary>
    public Rect2 GetWallCenterUvRectForTest(Vector3I solidCell, Vector3I normal) =>
        GetWallUvRectInternal(solidCell, normal, center: true);

    private Rect2 GetWallUvRectInternal(Vector3I solidCell, Vector3I normal, bool center)
    {
        if (_batchDirtyEntries.Count > 0) FlushBatchDirtyEntries();
        if (!_walls.TryGetValue((solidCell, normal), out var entry)) return new Rect2();
        var mat = GetWallMaterial(entry.WallId);
        int frameX = entry.FrameColumn * WallAtlas.FrameSize;
        int frameY = entry.FrameRow * WallAtlas.FrameSize + entry.AnimationFrame * WallAtlas.AnimationStride;
        return ComputeWallUvRect(mat.Width, mat.Height, frameX, frameY, center);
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
        MainScene?.MiningSystem?.ClearFurnitureDamage(trophy.VoxelPos, trophy.ItemId);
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
        var wallKey = new WallKey(solidCell, normal);
        _animatedWalls.Remove(wallKey);
        _echoWalls.Remove(wallKey);
        _echoCoatedWalls.Remove(wallKey);
        _batchDirtyEntries.Remove(wallKey);

        MainScene?.MiningSystem?.ClearWallDamage(solidCell, normal);
        _neighborScratch.Clear();
        UnregisterWallEdges(solidCell, normal, _neighborScratch);

        if (MainScene != null)
        {
            bool hadWallPaint = WorldPaint.GetWall(MainScene, solidCell, normal) != default;
            WorldPaint.ClearWall(MainScene, solidCell, normal);
            if (hadWallPaint && MainScene.Network is { IsHosting: true } paintNet)
                paintNet.NotifyHostPaintWallChanged(solidCell, normal);
        }
        DetachAt(solidCell, normal);

        Vector3I chunkCoord = ChunkOf(solidCell);
        if (_chunks.TryGetValue(chunkCoord, out var chunk))
        {
            chunk.Entries.Remove(entry);
            if (chunk.Entries.Count == 0)
            {
                UnloadChunkVisuals(chunk);
                _chunks.Remove(chunkCoord);
            }
            else if (chunk.VisualsActive)
            {
                _dirtyChunks.Add(chunkCoord);
            }
        }

        if (_batchDepth > 0)
        {
            for (int i = 0; i < _neighborScratch.Count; i++)
                _batchDirtyEntries.Add(_neighborScratch[i]);
            return true;
        }

        RefreshWallKeys(_neighborScratch);
        ScheduleFlush();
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
        foreach (var chunk in _chunks.Values)
            UnloadChunkVisuals(chunk);
        _chunks.Clear();
        _dirtyChunks.Clear();
        _walls.Clear();
        _edgeWalls.Clear();
        _animatedWalls.Clear();
        _echoWalls.Clear();
        _echoCoatedWalls.Clear();
        _batchDirtyEntries.Clear();
        _lastVisualCameraChunk = new Vector3I(int.MinValue, int.MinValue, int.MinValue);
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
        if (interiorCells.Count == 0 || _walls.Count == 0) return false;
        if (interiorCells.Count * 6 < _walls.Count)
        {
            foreach (var cell in interiorCells)
            {
                for (int i = 0; i < AllUnitNormals.Length; i++)
                {
                    var normal = AllUnitNormals[i];
                    if (_walls.ContainsKey((cell - normal, normal)))
                        return true;
                }
            }
            return false;
        }
        foreach (var entry in _walls.Values)
            if (interiorCells.Contains(entry.SolidCell + entry.Normal))
                return true;
        return false;
    }
}
