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
