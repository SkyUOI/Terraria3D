using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Unified 2D weather-plane tile/rect mapping. Logical rain/snow/sand coordinates are
/// screen pixels (+X right, +Y down). The mapping projects them onto the camera-facing
/// weather plane 4 world units ahead of the active Camera3D (same plane used by every
/// weather subsystem) and exposes exact affine rectangle/tile overlap tests in local
/// voxel space and world AABB space. 3D voxel/fluid queries stay the collision backend.
/// </summary>
public sealed class WeatherPlaneMapping
{
    private const float PolygonAreaEpsilon = 1e-8f;
    private readonly Node3D _terrain;

    private List<Vector2> _polyA = new(8);
    private List<Vector2> _polyB = new(8);
    private List<Vector2I> _tileScratch = new(6);

    public const float VanillaTilePixels = 16f;

    private Vector2 _worldPixelOrigin;
    private Vector2 _worldPixelBasisX;
    private Vector2 _worldPixelBasisY;
    private float _worldPixelDet;

    public Camera3D Camera { get; }
    public Vector2 ScreenSize { get; }
    public float Depth { get; }
    public Vector3 OriginWorld { get; }
    public Vector3 ScreenXWorld { get; }
    public Vector3 ScreenYWorld { get; }
    public Vector3 OriginLocal { get; }
    public Vector3 ScreenXLocal { get; }
    public Vector3 ScreenYLocal { get; }

    private WeatherPlaneMapping(Camera3D camera, Node3D terrain, Vector2 screenSize,
        float depth, Vector3 originWorld, Vector3 screenXWorld, Vector3 screenYWorld,
        Vector3 originLocal, Vector3 screenXLocal, Vector3 screenYLocal)
    {
        Camera = camera;
        _terrain = terrain;
        ScreenSize = screenSize;
        Depth = depth;
        OriginWorld = originWorld;
        ScreenXWorld = screenXWorld;
        ScreenYWorld = screenYWorld;
        OriginLocal = originLocal;
        ScreenXLocal = screenXLocal;
        ScreenYLocal = screenYLocal;

        // Explicit vanilla 16px tile-index grid reconciled to the 3D weather plane:
        // local X maps linearly to vanilla tile columns 0..maxTilesX-1, local Y maps
        // through the shared compacted row mapping to tile rows 0..maxTilesY-1, and
        // world pixels are tile coordinate * 16 (+Y down). Both mappings are affine
        // in screen space, so a screen rect maps to an exact world-pixel parallelogram
        // and the 16x16 tile rectangle maps back to an exact screen-space polygon.
        float tilePxPerLocalX = VanillaTilePixels * VanillaMaxTilesX() /
            (float)(WorldPlan.MaxWorldX - WorldPlan.MinWorldX);
        float tilePxPerLocalY = VanillaTilePixels * VanillaMaxTilesY() /
            VerticalSpanVoxels();
        _worldPixelOrigin = new Vector2(
            (OriginLocal.X - WorldPlan.MinWorldX) * tilePxPerLocalX,
            (WorldPlan.SkyCeilingY - OriginLocal.Y) * tilePxPerLocalY);
        _worldPixelBasisX = new Vector2(
            ScreenXLocal.X * tilePxPerLocalX,
            -ScreenXLocal.Y * tilePxPerLocalY);
        _worldPixelBasisY = new Vector2(
            ScreenYLocal.X * tilePxPerLocalX,
            -ScreenYLocal.Y * tilePxPerLocalY);
        _worldPixelDet = _worldPixelBasisX.X * _worldPixelBasisY.Y -
            _worldPixelBasisY.X * _worldPixelBasisX.Y;
    }

    public static int VanillaMaxTilesX() => WorldPlan.WorldSize switch
    {
        "Small" => 4200,
        "Large" => 8400,
        _ => 6400,
    };

    public static int VanillaMaxTilesY() => WorldPlan.WorldSize switch
    {
        "Small" => 1200,
        "Large" => 2400,
        _ => 1800,
    };

    public static float VerticalSpanVoxels() =>
        Mathf.Max(1f, WorldPlan.SkyCeilingY - WorldPlan.MinWorldY);

    public static float WorldRowAtLocalY(float localY) =>
        (WorldPlan.SkyCeilingY - localY) * VanillaMaxTilesY() / VerticalSpanVoxels();

    public static float LocalYAtWorldRow(float row) =>
        WorldPlan.SkyCeilingY - row * VerticalSpanVoxels() / VanillaMaxTilesY();

    public static float VanillaTileXAtLocalX(float localX) =>
        (localX - WorldPlan.MinWorldX) * VanillaMaxTilesX() /
        (float)(WorldPlan.MaxWorldX - WorldPlan.MinWorldX);

    public static float LocalXAtVanillaTileX(float tileX) =>
        WorldPlan.MinWorldX + tileX * (WorldPlan.MaxWorldX - WorldPlan.MinWorldX) /
        VanillaMaxTilesX();

    /// <summary>Vanilla world pixel coordinate (+X right, +Y down, 16 px per tile) for a
    /// logical weather-plane screen point.</summary>
    public Vector2 ScreenToVanillaWorldPixel(Vector2 screenPoint) =>
        _worldPixelOrigin + _worldPixelBasisX * screenPoint.X +
        _worldPixelBasisY * screenPoint.Y;

    public bool VanillaWorldPixelToScreen(Vector2 worldPixel, out Vector2 screenPoint)
    {
        screenPoint = default;
        if (Mathf.Abs(_worldPixelDet) <= 1e-12f) return false;
        Vector2 d = worldPixel - _worldPixelOrigin;
        float sx = (d.X * _worldPixelBasisY.Y - d.Y * _worldPixelBasisY.X) / _worldPixelDet;
        float sy = (_worldPixelBasisX.X * d.Y - _worldPixelBasisX.Y * d.X) / _worldPixelDet;
        screenPoint = new Vector2(sx, sy);
        return true;
    }

    public bool TryScreenPointToVanillaTile(Vector2 screenPoint, out Vector2I tile)
    {
        Vector2 px = ScreenToVanillaWorldPixel(screenPoint);
        tile = new Vector2I(
            Mathf.FloorToInt(px.X / VanillaTilePixels),
            Mathf.FloorToInt(px.Y / VanillaTilePixels));
        return true;
    }

    /// <summary>Map a vanilla 2D tile index to the 3D voxel cell containing the tile
    /// centre on the current camera weather plane. Explicitly reconciles the 16px
    /// tile grid with the compacted 3D voxel world.</summary>
    public bool TryVanillaTileToLocalCenter(Vector2I tile, out Vector3 local)
    {
        local = default;
        Vector2 px = new((tile.X + 0.5f) * VanillaTilePixels,
            (tile.Y + 0.5f) * VanillaTilePixels);
        if (!VanillaWorldPixelToScreen(px, out Vector2 screen)) return false;
        return TryScreenToLocal(screen, out local);
    }

    public bool TryVanillaTileToCell(Vector2I tile, out Vector3I cell)
    {
        cell = default;
        if (!TryVanillaTileToLocalCenter(tile, out Vector3 local)) return false;
        cell = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return true;
    }

    public bool TryScreenPointToTileCell(Vector2 screenPoint, out Vector3I cell)
    {
        cell = default;
        if (!TryScreenPointToVanillaTile(screenPoint, out Vector2I tile)) return false;
        return TryVanillaTileToCell(tile, out cell);
    }

    public void CollectVanillaTilesForScreenRect(Rect2 rect, List<Vector2I> tiles,
        bool clampToSolidCollisionRange = false)
    {
        tiles.Clear();
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f) return;
        if (!TryScreenRectToVanillaPixelAabb(rect, out Vector2 minPx, out Vector2 maxPx))
            return;
        int minTx = Mathf.FloorToInt(minPx.X / VanillaTilePixels);
        int maxTx = Mathf.FloorToInt(maxPx.X / VanillaTilePixels);
        int minTy = Mathf.FloorToInt(minPx.Y / VanillaTilePixels);
        int maxTy = Mathf.FloorToInt(maxPx.Y / VanillaTilePixels);
        for (int tx = minTx; tx <= maxTx; tx++)
        {
            for (int ty = minTy; ty <= maxTy; ty++)
            {
                int useTx = tx;
                int useTy = ty;
                if (clampToSolidCollisionRange)
                {
                    useTx = Math.Clamp(useTx, 0, VanillaMaxTilesX() - 1);
                    useTy = Math.Clamp(useTy, 0, VanillaMaxTilesY() - 41);
                }
                if (!RectOverlapsVanillaTile(rect, useTx, useTy)) continue;
                var tile = new Vector2I(useTx, useTy);
                if (!tiles.Contains(tile)) tiles.Add(tile);
            }
        }
    }

    public bool TryScreenRectToVanillaPixelAabb(Rect2 rect, out Vector2 min,
        out Vector2 max)
    {
        min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        Vector2 a = ScreenToVanillaWorldPixel(rect.Position);
        Vector2 b = ScreenToVanillaWorldPixel(rect.Position + new Vector2(rect.Size.X, 0f));
        Vector2 c = ScreenToVanillaWorldPixel(rect.Position + new Vector2(0f, rect.Size.Y));
        Vector2 d = ScreenToVanillaWorldPixel(rect.End);
        foreach (Vector2 p in new[] { a, b, c, d })
        {
            min = min.Min(p);
            max = max.Max(p);
        }
        return !float.IsInfinity(min.X);
    }

    private void InitRectPolygonInA(Rect2 rect)
    {
        _polyA.Clear();
        _polyA.Add(rect.Position);
        _polyA.Add(rect.Position + new Vector2(rect.Size.X, 0f));
        _polyA.Add(rect.End);
        _polyA.Add(rect.Position + new Vector2(0f, rect.Size.Y));
    }

    private bool ClipInPlaceToVanillaTile(int tx, int ty)
    {
        float px0 = tx * VanillaTilePixels;
        float px1 = (tx + 1) * VanillaTilePixels;
        float py0 = ty * VanillaTilePixels;
        float py1 = (ty + 1) * VanillaTilePixels;
        // worldPx.X >= px0
        ClipHalfPlane(_polyA, _polyB, _worldPixelBasisX.X, _worldPixelBasisY.X,
            _worldPixelOrigin.X - px0);
        (_polyA, _polyB) = (_polyB, _polyA);
        if (_polyA.Count < 3) return false;
        // worldPx.X <= px1
        ClipHalfPlane(_polyA, _polyB, -_worldPixelBasisX.X, -_worldPixelBasisY.X,
            px1 - _worldPixelOrigin.X);
        (_polyA, _polyB) = (_polyB, _polyA);
        if (_polyA.Count < 3) return false;
        // worldPx.Y >= py0
        ClipHalfPlane(_polyA, _polyB, _worldPixelBasisX.Y, _worldPixelBasisY.Y,
            _worldPixelOrigin.Y - py0);
        (_polyA, _polyB) = (_polyB, _polyA);
        if (_polyA.Count < 3) return false;
        // worldPx.Y <= py1
        ClipHalfPlane(_polyA, _polyB, -_worldPixelBasisX.Y, -_worldPixelBasisY.Y,
            py1 - _worldPixelOrigin.Y);
        (_polyA, _polyB) = (_polyB, _polyA);
        return _polyA.Count >= 3 && PolygonArea(_polyA) > PolygonAreaEpsilon;
    }

    private bool RectOverlapsVanillaTile(Rect2 rect, int tx, int ty)
    {
        InitRectPolygonInA(rect);
        return ClipInPlaceToVanillaTile(tx, ty);
    }

    private bool TryInitVanillaTilePolygonInA(Vector2I tile)
    {
        _polyA.Clear();
        Vector2[] px =
        {
            new(tile.X * VanillaTilePixels, tile.Y * VanillaTilePixels),
            new((tile.X + 1) * VanillaTilePixels, tile.Y * VanillaTilePixels),
            new((tile.X + 1) * VanillaTilePixels, (tile.Y + 1) * VanillaTilePixels),
            new(tile.X * VanillaTilePixels, (tile.Y + 1) * VanillaTilePixels),
        };
        foreach (Vector2 p in px)
        {
            if (!VanillaWorldPixelToScreen(p, out Vector2 screen)) return false;
            _polyA.Add(screen);
        }
        return true;
    }

    private bool TryGetScreenPolygonLocalBounds(List<Vector2> polygon,
        out Vector3 minLocal, out Vector3 maxLocal)
    {
        minLocal = new Vector3(float.PositiveInfinity, float.PositiveInfinity,
            float.PositiveInfinity);
        maxLocal = new Vector3(float.NegativeInfinity, float.NegativeInfinity,
            float.NegativeInfinity);
        foreach (Vector2 p in polygon)
        {
            if (!TryScreenToLocal(p, out Vector3 local)) return false;
            minLocal = minLocal.Min(local);
            maxLocal = maxLocal.Max(local);
        }
        return !float.IsInfinity(minLocal.X);
    }

    private bool TileIntersectsCell(Vector2I tile, Vector3I cell)
    {
        if (!TryInitVanillaTilePolygonInA(tile)) return false;
        Vector3 min = new(cell.X, cell.Y, cell.Z);
        Vector3 max = new(cell.X + 1f, cell.Y + 1f, cell.Z + 1f);
        for (int axis = 0; axis < 3; axis++)
        {
            float bx = axis == 0 ? ScreenXLocal.X : axis == 1 ? ScreenXLocal.Y : ScreenXLocal.Z;
            float by = axis == 0 ? ScreenYLocal.X : axis == 1 ? ScreenYLocal.Y : ScreenYLocal.Z;
            float origin = axis == 0 ? OriginLocal.X : axis == 1 ? OriginLocal.Y : OriginLocal.Z;
            float lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
            float hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
            ClipHalfPlane(_polyA, _polyB, bx, by, origin - lo);
            (_polyA, _polyB) = (_polyB, _polyA);
            if (_polyA.Count < 3) return false;
            ClipHalfPlane(_polyA, _polyB, -bx, -by, hi - origin);
            (_polyA, _polyB) = (_polyB, _polyA);
            if (_polyA.Count < 3) return false;
        }
        return PolygonArea(_polyA) > PolygonAreaEpsilon;
    }

    /// <summary>Enumerate every 3D voxel cell overlapped by the vanilla 16px tiles
    /// overlapped by the screen rectangle. This is the explicit 2D tile-grid
    /// reconciliation used by Rain/Snow/Sand (initial tile-index lookup follows
    /// vanilla Collision.SolidCollision's clamped band, then each 16x16 tile footprint
    /// is projected back to the camera weather plane and clipped against local voxel
    /// cells).</summary>
    public void CollectIntersectingCellsByTile(Rect2 rect, List<Vector3I> cells)
    {
        cells.Clear();
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f) return;
        CollectVanillaTilesForScreenRect(rect, _tileScratch, clampToSolidCollisionRange: true);
        foreach (Vector2I tile in _tileScratch)
        {
            if (!TryInitVanillaTilePolygonInA(tile)) continue;
            if (!TryGetScreenPolygonLocalBounds(_polyA, out Vector3 minLocal,
                    out Vector3 maxLocal)) continue;
            int minX = Mathf.FloorToInt(minLocal.X);
            int maxX = Mathf.FloorToInt(maxLocal.X);
            int minY = Mathf.FloorToInt(minLocal.Y);
            int maxY = Mathf.FloorToInt(maxLocal.Y);
            int minZ = Mathf.FloorToInt(minLocal.Z);
            int maxZ = Mathf.FloorToInt(maxLocal.Z);
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        var cell = new Vector3I(x, y, z);
                        if (cells.Contains(cell)) continue;
                        if (TileIntersectsCell(tile, cell)) cells.Add(cell);
                    }
        }
    }

    public void CollectCellsForVanillaTile(Vector2I tile, List<Vector3I> cells)
    {
        cells.Clear();
        if (!TryInitVanillaTilePolygonInA(tile)) return;
        if (!TryGetScreenPolygonLocalBounds(_polyA, out Vector3 minLocal,
                out Vector3 maxLocal)) return;
        int minX = Mathf.FloorToInt(minLocal.X);
        int maxX = Mathf.FloorToInt(maxLocal.X);
        int minY = Mathf.FloorToInt(minLocal.Y);
        int maxY = Mathf.FloorToInt(maxLocal.Y);
        int minZ = Mathf.FloorToInt(minLocal.Z);
        int maxZ = Mathf.FloorToInt(maxLocal.Z);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (TileIntersectsCell(tile, cell)) cells.Add(cell);
                }
    }

    public static WeatherPlaneMapping? TryCreate(Camera3D? camera, Node3D? terrain,
        Vector2 screenSize, float depth = WeatherOverlay.WeatherProjectionDepth)
    {
        if (camera == null || !GodotObject.IsInstanceValid(camera) ||
            terrain == null || !GodotObject.IsInstanceValid(terrain) ||
            screenSize.X <= 0f || screenSize.Y <= 0f)
            return null;
        float halfH = depth * Mathf.Tan(Mathf.DegToRad(camera.Fov) * 0.5f);
        float halfW = halfH * (screenSize.X / screenSize.Y);
        Transform3D xform = camera.GlobalTransform;
        Vector3 originWorld = xform * new Vector3(-halfW, halfH, -depth);
        Vector3 screenXWorld = xform.Basis * new Vector3(2f * halfW / screenSize.X, 0f, 0f);
        Vector3 screenYWorld = xform.Basis * new Vector3(0f, -2f * halfH / screenSize.Y, 0f);
        Vector3 originLocal = terrain.ToLocal(originWorld);
        Vector3 screenXLocal = terrain.ToLocal(originWorld + screenXWorld) - originLocal;
        Vector3 screenYLocal = terrain.ToLocal(originWorld + screenYWorld) - originLocal;
        return new WeatherPlaneMapping(camera, terrain, screenSize, depth,
            originWorld, screenXWorld, screenYWorld,
            originLocal, screenXLocal, screenYLocal);
    }

    /// <summary>Stateless projection shared by hooks/renderers that only need a point.</summary>
    public static bool TryProjectScreenPoint(Camera3D? camera, Vector2 screenSize,
        Vector2 screenPoint, float depth, out Vector3 world)
    {
        world = default;
        if (camera == null || !GodotObject.IsInstanceValid(camera) ||
            screenSize.X <= 0f || screenSize.Y <= 0f)
            return false;
        float halfH = depth * Mathf.Tan(Mathf.DegToRad(camera.Fov) * 0.5f);
        float halfW = halfH * (screenSize.X / screenSize.Y);
        float ndcX = (screenPoint.X / screenSize.X) * 2f - 1f;
        float ndcY = 1f - (screenPoint.Y / screenSize.Y) * 2f;
        world = camera.GlobalTransform * new Vector3(ndcX * halfW, ndcY * halfH, -depth);
        return true;
    }

    public bool TryScreenToWorld(Vector2 screenPoint, out Vector3 world)
    {
        world = OriginWorld + ScreenXWorld * screenPoint.X + ScreenYWorld * screenPoint.Y;
        return true;
    }

    public bool TryScreenToLocal(Vector2 screenPoint, out Vector3 local)
    {
        local = OriginLocal + ScreenXLocal * screenPoint.X + ScreenYLocal * screenPoint.Y;
        return true;
    }

    public bool TryScreenPointToCell(Vector2 screenPoint, out Vector3I cell)
    {
        if (!TryScreenToLocal(screenPoint, out Vector3 local))
        {
            cell = default;
            return false;
        }
        cell = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return true;
    }

    public bool TryScreenToWorldPoint(Vector2 screenPoint, out Vector3 world) =>
        TryScreenToWorld(screenPoint, out world);

    public bool TryScreenRectToLocalAabb(Rect2 rect, out Vector3 min, out Vector3 max)
    {
        Vector2[] corners =
        [
            rect.Position,
            rect.Position + new Vector2(rect.Size.X, 0f),
            rect.Position + new Vector2(0f, rect.Size.Y),
            rect.Position + rect.Size,
        ];
        min = new Vector3(float.PositiveInfinity, float.PositiveInfinity,
            float.PositiveInfinity);
        max = new Vector3(float.NegativeInfinity, float.NegativeInfinity,
            float.NegativeInfinity);
        foreach (Vector2 corner in corners)
        {
            TryScreenToLocal(corner, out Vector3 local);
            min = min.Min(local);
            max = max.Max(local);
        }
        return !float.IsInfinity(min.X);
    }

    /// <summary>Exact intersection of the projected screen rectangle with every actual
    /// voxel cell. Uses convex polygon clipping in screen space against the six local
    /// cell planes instead of a conservative projected-corner AABB, so camera-plane
    /// rotated rectangles never include non-overlapping neighbor cells.</summary>
    public void CollectIntersectingCells(Rect2 rect, List<Vector3I> cells)
    {
        cells.Clear();
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f) return;
        if (!TryScreenRectToLocalAabb(rect, out Vector3 min, out Vector3 max)) return;
        int minX = Mathf.FloorToInt(min.X);
        int maxX = Mathf.FloorToInt(max.X);
        int minY = Mathf.FloorToInt(min.Y);
        int maxY = Mathf.FloorToInt(max.Y);
        int minZ = Mathf.FloorToInt(min.Z);
        int maxZ = Mathf.FloorToInt(max.Z);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (TryIntersectRectWithLocalBounds(rect, new Vector3(x, y, z),
                            new Vector3(x + 1f, y + 1f, z + 1f)))
                        cells.Add(cell);
                }
    }

    public bool TryIntersectRectWithLocalBounds(Rect2 rect, Vector3 minLocal,
        Vector3 maxLocal)
    {
        InitRectPolygon(rect, _polyA);
        for (int axis = 0; axis < 3; axis++)
        {
            float bx = axis == 0 ? ScreenXLocal.X : axis == 1 ? ScreenXLocal.Y : ScreenXLocal.Z;
            float by = axis == 0 ? ScreenYLocal.X : axis == 1 ? ScreenYLocal.Y : ScreenYLocal.Z;
            float origin = axis == 0 ? OriginLocal.X : axis == 1 ? OriginLocal.Y : OriginLocal.Z;
            float lo = axis == 0 ? minLocal.X : axis == 1 ? minLocal.Y : minLocal.Z;
            float hi = axis == 0 ? maxLocal.X : axis == 1 ? maxLocal.Y : maxLocal.Z;
            // coord >= lo  ->  bx*x + by*y + (origin - lo) >= 0
            ClipHalfPlane(_polyA, _polyB, bx, by, origin - lo);
            (_polyA, _polyB) = (_polyB, _polyA);
            // coord <= hi  ->  -bx*x - by*y + (hi - origin) >= 0
            ClipHalfPlane(_polyA, _polyB, -bx, -by, hi - origin);
            (_polyA, _polyB) = (_polyB, _polyA);
            if (_polyA.Count < 3) return false;
        }
        return PolygonArea(_polyA) > PolygonAreaEpsilon;
    }

    /// <summary>Exact screen-rect intersection with an arbitrary world-space AABB
    /// (used for FluidSystem static volumes). Returns a world point inside both.</summary>
    public bool TryIntersectRectWithWorldBounds(Rect2 rect, Aabb bounds, out Vector3 world)
    {
        world = default;
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f) return false;
        InitRectPolygon(rect, _polyA);
        Vector3 min = bounds.Position;
        Vector3 max = bounds.Position + bounds.Size;
        for (int axis = 0; axis < 3; axis++)
        {
            float bx = axis == 0 ? ScreenXWorld.X : axis == 1 ? ScreenXWorld.Y : ScreenXWorld.Z;
            float by = axis == 0 ? ScreenYWorld.X : axis == 1 ? ScreenYWorld.Y : ScreenYWorld.Z;
            float origin = axis == 0 ? OriginWorld.X : axis == 1 ? OriginWorld.Y : OriginWorld.Z;
            float lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
            float hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
            ClipHalfPlane(_polyA, _polyB, bx, by, origin - lo);
            (_polyA, _polyB) = (_polyB, _polyA);
            ClipHalfPlane(_polyA, _polyB, -bx, -by, hi - origin);
            (_polyA, _polyB) = (_polyB, _polyA);
            if (_polyA.Count < 3) return false;
        }
        if (PolygonArea(_polyA) <= PolygonAreaEpsilon) return false;
        world = PolygonCentroidWorld(_polyA);
        return true;
    }

    /// <summary>Clip the screen rectangle against world Y &lt;= maxY (global lava sea
    /// fallback in FluidSystem.GetFluidAt).</summary>
    public bool TryIntersectRectWithWorldMaxY(Rect2 rect, float maxY, out Vector3 world)
    {
        world = default;
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f) return false;
        InitRectPolygon(rect, _polyA);
        ClipHalfPlane(_polyA, _polyB, -ScreenXWorld.Y, -ScreenYWorld.Y,
            maxY - OriginWorld.Y);
        (_polyA, _polyB) = (_polyB, _polyA);
        if (_polyA.Count < 3 || PolygonArea(_polyA) <= PolygonAreaEpsilon) return false;
        world = PolygonCentroidWorld(_polyA);
        return true;
    }

    private static void InitRectPolygon(Rect2 rect, List<Vector2> poly)
    {
        poly.Clear();
        poly.Add(rect.Position);
        poly.Add(rect.Position + new Vector2(rect.Size.X, 0f));
        poly.Add(rect.Position + rect.Size);
        poly.Add(rect.Position + new Vector2(0f, rect.Size.Y));
    }

    private static void ClipHalfPlane(List<Vector2> src, List<Vector2> dst,
        float nx, float ny, float c)
    {
        dst.Clear();
        int count = src.Count;
        if (count == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector2 s = src[i];
            Vector2 e = src[(i + 1) % count];
            float fs = nx * s.X + ny * s.Y + c;
            float fe = nx * e.X + ny * e.Y + c;
            bool insideS = fs >= 0f;
            bool insideE = fe >= 0f;
            if (insideS && insideE)
            {
                dst.Add(e);
            }
            else if (insideS && !insideE)
            {
                float t = fs / (fs - fe);
                dst.Add(s + (e - s) * Mathf.Clamp(t, 0f, 1f));
            }
            else if (!insideS && insideE)
            {
                float t = fs / (fs - fe);
                dst.Add(s + (e - s) * Mathf.Clamp(t, 0f, 1f));
                dst.Add(e);
            }
        }
    }

    private static float PolygonArea(List<Vector2> polygon)
    {
        if (polygon.Count < 3) return 0f;
        float twice = 0f;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[(i + 1) % polygon.Count];
            twice += a.X * b.Y - b.X * a.Y;
        }
        return Mathf.Abs(twice) * 0.5f;
    }

    private Vector3 PolygonCentroidWorld(List<Vector2> polygon)
    {
        Vector2 sum = Vector2.Zero;
        foreach (Vector2 p in polygon) sum += p;
        Vector2 centroid = polygon.Count > 0 ? sum / polygon.Count : Vector2.Zero;
        TryScreenToLocal(centroid, out Vector3 local);
        return _terrain.ToGlobal(local);
    }
}
