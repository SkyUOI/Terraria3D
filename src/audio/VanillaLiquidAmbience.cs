using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.audio;

/// <summary>Snapshot of the vanilla Main.ambientWaterfall/Lavafall fields (3D mapping).</summary>
public sealed class LiquidAmbienceSample
{
    public float WaterfallStrength { get; init; }
    public float LavafallStrength { get; init; }
    public Vector3 WaterfallPosition { get; init; }
    public Vector3 LavafallPosition { get; init; }
    /// <summary>Vanilla Main.ambientLavaStrength: visible lava body contribution added to type 35 Style.</summary>
    public float AmbientLavaStrength { get; init; }
    public Vector3 AmbientLavaPosition { get; init; }
    public int AmbientLavaCells { get; init; }
    public int WaterfallStreams { get; init; }
    public int LavafallStreams { get; init; }
    public int WaterfallCells { get; init; }
    public int LavafallCells { get; init; }
    public Vector2 WaterfallScreenPosition { get; init; }
    public Vector2 LavafallScreenPosition { get; init; }
    public Vector2 AmbientLavaScreenPosition { get; init; }
    public Vector2 ViewportSize { get; init; }
}

/// <summary>
/// Runtime caller for vanilla <c>Main.Ambience()</c> legacy liquid ambience:
/// every 15 frames, converts nearby falling simulated Water/Lava columns into
/// <c>ambientWaterfallStrength/LavafallStrength</c> and plays legacy SoundID
/// 34/35. The 3D runtime projects each liquid cell through the active Camera3D
/// (<c>UnprojectPosition</c>, excluding cells behind the camera) and applies the
/// vanilla WaterfallManager / oldDrawWater screen-space falloff:
/// <c>1 - sqrt(dx^2 + dy^2) / (viewportWidth * 0.75)</c> with
/// <c>|dx| &lt; 2*width</c> and <c>|dy| &lt; 2*height</c>.
/// Only unsupported vertical liquid runs (no solid block below their bottom cell)
/// are waterfalls; supported pools are ignored for waterfall strength but still
/// contribute to vanilla ambientLavaStrength (combined into type 35 style and
/// considered for its position preference when a lavafall exists). Honey/Shimmer
/// waterfall styles are not part of legacy ambient types 34/35 and are excluded.
/// </summary>
public partial class VanillaLiquidAmbience : Node
{
    public const int AmbientIntervalFrames = 15;
    public const float AmbientFramesPerSecond = 60f;
    public const float MaxWorldViewWidthPixels = 1920f;
    public const float MaxWorldViewHeightPixels = 1200f;
    public const float PixelsPerWorldUnit = 32f;
    public const float ScreenFalloffWidthFraction = 0.75f;
    public const float ScreenInfluenceWidthMultiplier = 2f;
    public const float ScreenInfluenceHeightMultiplier = 2f;

    private readonly record struct ScreenView(
        Vector2 ViewportSize, Func<Vector3, Vector2?> ProjectToScreen);

    private float _frameCounter;
    private bool _waterfallLoopRequested;
    private bool _lavafallLoopRequested;

    public LiquidAmbienceSample LastSample { get; private set; } = new();
    public int EvaluateCount { get; private set; }
    public bool WaterfallLoopRequested => _waterfallLoopRequested;
    public bool LavafallLoopRequested => _lavafallLoopRequested;
    public float LastWaterfallStrength => LastSample.WaterfallStrength;
    public float LastLavafallStrength => LastSample.LavafallStrength;
    public Vector3 LastWaterfallPosition => LastSample.WaterfallPosition;
    public Vector3 LastLavafallPosition => LastSample.LavafallPosition;
    public float LastAmbientLavaStrength => LastSample.AmbientLavaStrength;
    public Vector3 LastAmbientLavaPosition => LastSample.AmbientLavaPosition;
    public int LastAmbientLavaCells => LastSample.AmbientLavaCells;
    public int LastWaterfallStreams => LastSample.WaterfallStreams;
    public int LastLavafallStreams => LastSample.LavafallStreams;
    public int LastWaterfallCells => LastSample.WaterfallCells;
    public int LastLavafallCells => LastSample.LavafallCells;

    public override void _Process(double delta) => Advance((float)delta);

    public override void _ExitTree()
    {
        _waterfallLoopRequested = false;
        _lavafallLoopRequested = false;
        base._ExitTree();
    }

    public void Advance(float delta)
    {
        if (delta <= 0f) return;
        _frameCounter += delta * AmbientFramesPerSecond;
        if (_frameCounter < AmbientIntervalFrames) return;
        _frameCounter = 0f;
        EvaluateAndApply(ResolveListenerPosition(), emitAudio: true, useActiveCamera: true);
    }

    public void TickFramesForTest(int frames)
    {
        if (frames <= 0) return;
        _frameCounter += frames;
        if (_frameCounter < AmbientIntervalFrames) return;
        _frameCounter = 0f;
        EvaluateAndApply(ResolveListenerPosition(), emitAudio: true, useActiveCamera: true);
    }

    public void EvaluateNowForTest(Vector3 listenerWorld) =>
        EvaluateNowForTest(listenerWorld, true);

    public void EvaluateNowForTest(Vector3 listenerWorld, bool emitAudio)
    {
        _frameCounter = 0f;
        EvaluateAndApply(listenerWorld, emitAudio, useActiveCamera: false);
    }

    public void ResetForTest()
    {
        _frameCounter = 0f;
        _waterfallLoopRequested = false;
        _lavafallLoopRequested = false;
        LastSample = new LiquidAmbienceSample();
        EvaluateCount = 0;
    }

    private Main? ResolveMain() => GetTree()?.CurrentScene as Main ?? GetParent()?.GetParent() as Main;

    private Vector3 ResolveListenerPosition()
    {
        var camera = GetViewport()?.GetCamera3D();
        if (camera != null && GodotObject.IsInstanceValid(camera))
            return camera.GlobalPosition;
        var main = ResolveMain();
        if (main?.Player != null && GodotObject.IsInstanceValid(main.Player))
            return main.Player.GlobalPosition;
        return Vector3.Zero;
    }

    /// <summary>Vanilla WaterfallManager screen-space factor for one projected tile center.</summary>
    public static float ComputeScreenFalloff(Vector2 screenPosition, Vector2 viewportSize)
    {
        if (viewportSize.X <= 0f || viewportSize.Y <= 0f) return 0f;
        float dx = screenPosition.X - viewportSize.X * 0.5f;
        float dy = screenPosition.Y - viewportSize.Y * 0.5f;
        if (Mathf.Abs(dx) >= viewportSize.X * ScreenInfluenceWidthMultiplier ||
            Mathf.Abs(dy) >= viewportSize.Y * ScreenInfluenceHeightMultiplier)
            return 0f;
        float distance = Mathf.Sqrt(dx * dx + dy * dy);
        float factor = 1f - distance / (viewportSize.X * ScreenFalloffWidthFraction);
        return factor > 0f ? factor : 0f;
    }

    public static float ComputeScreenDistance(Vector2 screenPosition, Vector2 viewportSize)
    {
        float dx = screenPosition.X - viewportSize.X * 0.5f;
        float dy = screenPosition.Y - viewportSize.Y * 0.5f;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Vanilla Main.Ambience lavafall/lava position preference metric.</summary>
    public static float ComputeScreenManhattanDistance(Vector2 screenPosition, Vector2 viewportSize)
    {
        return Mathf.Abs(screenPosition.X - viewportSize.X * 0.5f) +
            Mathf.Abs(screenPosition.Y - viewportSize.Y * 0.5f);
    }

    private static ScreenView BuildFallbackScreenView(Vector3 listenerWorld, Vector2 viewportSize)
    {
        Vector2 center = viewportSize * 0.5f;
        return new ScreenView(viewportSize, world =>
        {
            // 2D vanilla plane mapping when no rendering camera exists (headless/tests):
            // 32 px per world unit, 16 px per voxel, X right and world +Y up -> screen -Y.
            float dx = (world.X - listenerWorld.X) * PixelsPerWorldUnit;
            float dy = (listenerWorld.Y - world.Y) * PixelsPerWorldUnit;
            return center + new Vector2(dx, dy);
        });
    }

    private Vector2 ResolveViewportSize()
    {
        Vector2 size = IsInsideTree()
            ? GetViewport()?.GetVisibleRect().Size ?? Vector2.Zero
            : Vector2.Zero;
        if (size.X < 1f || size.Y < 1f)
            return new Vector2(MaxWorldViewWidthPixels, MaxWorldViewHeightPixels);
        return size;
    }

    private ScreenView ResolveScreenView(Vector3 listenerWorld, bool useActiveCamera)
    {
        var camera = useActiveCamera && IsInsideTree()
            ? GetViewport()?.GetCamera3D()
            : null;
        if (camera != null && GodotObject.IsInstanceValid(camera))
        {
            Vector2 viewportSize = ResolveViewportSize();
            return new ScreenView(viewportSize, world =>
                !GodotObject.IsInstanceValid(camera) || camera.IsPositionBehind(world)
                    ? null
                    : camera.UnprojectPosition(world));
        }
        // Headless/minimal test viewports can be tiny; without a rendering camera
        // use the deterministic vanilla max-view pixel canvas.
        return BuildFallbackScreenView(listenerWorld,
            new Vector2(MaxWorldViewWidthPixels, MaxWorldViewHeightPixels));
    }

    private LiquidAmbienceSample EvaluateAndApply(Vector3 listenerWorld, bool emitAudio,
        bool useActiveCamera)
    {
        var main = ResolveMain();
        var fluids = main?.FluidSystem;
        LiquidAmbienceSample sample;
        if (fluids == null)
        {
            sample = new LiquidAmbienceSample();
        }
        else
        {
            var cells = new Dictionary<Vector3I, FluidType>();
            foreach (var (cell, type, level) in fluids.ExportSimulationCells())
            {
                if (level > 0)
                    cells[cell] = (FluidType)type;
            }
            ScreenView view = ResolveScreenView(listenerWorld, useActiveCamera);
            VoxelTool? tool = main?.Terrain?.GetVoxelTool();
            try
            {
                sample = EvaluateCellStreams(
                    cells,
                    cell => tool != null && tool.GetVoxel(cell) != 0,
                    view.ProjectToScreen,
                    view.ViewportSize,
                    cell => CellToWorld(main, cell));
            }
            finally
            {
                tool?.Dispose();
            }
        }
        LastSample = sample;
        EvaluateCount++;
        if (emitAudio)
            EmitAmbience(sample, listenerWorld);
        return sample;
    }

    private static Vector3 CellToWorld(Main? main, Vector3I cell)
    {
        if (main?.Terrain != null)
            return main.Terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f));
        return new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f) * FluidSystem.CellSize;
    }

    /// <summary>
    /// Pure stream detector for deterministic tests using the listener-centered
    /// 2D fallback screen view. Prefer the projection overload for camera tests.
    /// </summary>
    public static LiquidAmbienceSample EvaluateCellStreams(
        IReadOnlyDictionary<Vector3I, FluidType> cells,
        Func<Vector3I, bool> isSolid,
        Vector3 listenerWorld,
        Func<Vector3I, Vector3> cellToWorld)
    {
        Vector2 viewportSize = new(MaxWorldViewWidthPixels, MaxWorldViewHeightPixels);
        ScreenView view = BuildFallbackScreenView(listenerWorld, viewportSize);
        return EvaluateCellStreams(cells, isSolid, view.ProjectToScreen, viewportSize, cellToWorld);
    }

    /// <summary>
    /// Pure screen-space stream detector. Groups contiguous same-type cells down
    /// each voxel column; a group whose bottom has no solid support is a falling
    /// stream. Each cell is projected to viewport pixels; its WaterfallManager /
    /// oldDrawWater factor is 1 - radialDistance/(0.75*viewportWidth) within the
    /// vanilla 2*width / 2*height influence box. Null projections (behind camera)
    /// contribute nothing. Positions select the lowest radial screen distance.
    /// </summary>
    public static LiquidAmbienceSample EvaluateCellStreams(
        IReadOnlyDictionary<Vector3I, FluidType> cells,
        Func<Vector3I, bool> isSolid,
        Func<Vector3, Vector2?> projectToScreen,
        Vector2 viewportSize,
        Func<Vector3I, Vector3> cellToWorld)
    {
        float waterStrength = 0f;
        float lavaStrength = 0f;
        Vector3 waterPos = Vector3.Zero;
        Vector3 lavaPos = Vector3.Zero;
        Vector2 waterScreenPos = Vector2.Zero;
        Vector2 lavaScreenPos = Vector2.Zero;
        float lavaAmbientStrength = 0f;
        Vector3 lavaAmbientPos = Vector3.Zero;
        Vector2 lavaAmbientScreenPos = Vector2.Zero;
        float lavaAmbientBestDistance = float.MaxValue;
        bool hasLavaAmbient = false;
        int lavaAmbientCells = 0;
        float waterBestDistance = float.MaxValue;
        float lavaBestDistance = float.MaxValue;
        bool hasWater = false;
        bool hasLava = false;
        int waterStreams = 0;
        int lavaStreams = 0;
        int waterCells = 0;
        int lavaCells = 0;

        foreach (var (top, type) in cells)
        {
            if (type is not (FluidType.Water or FluidType.Lava)) continue;
            // Vanilla oldDrawWater sums every visible lava tile into ambientLavaStrength
            // independently of the WaterfallManager lavafall strength.
            if (type == FluidType.Lava)
            {
                Vector3 topWorld = cellToWorld(top);
                if (projectToScreen(topWorld) is Vector2 topScreen)
                {
                    float lavaFactor = ComputeScreenFalloff(topScreen, viewportSize);
                    if (lavaFactor > 0f)
                    {
                        lavaAmbientStrength += lavaFactor;
                        lavaAmbientCells++;
                        float topDistance = ComputeScreenDistance(topScreen, viewportSize);
                        if (!hasLavaAmbient || topDistance < lavaAmbientBestDistance)
                        {
                            lavaAmbientBestDistance = topDistance;
                            lavaAmbientPos = topWorld;
                            lavaAmbientScreenPos = topScreen;
                            hasLavaAmbient = true;
                        }
                    }
                }
            }
            if (cells.TryGetValue(top + Vector3I.Up, out var above) && above == type)
                continue;

            Vector3I bottom = top;
            int length = 1;
            while (cells.TryGetValue(bottom + Vector3I.Down, out var belowType) &&
                belowType == type)
            {
                bottom += Vector3I.Down;
                length++;
            }
            // Supported liquid columns are pools, not waterfalls.
            if (isSolid(bottom + Vector3I.Down)) continue;

            if (type == FluidType.Water) waterStreams++;
            else lavaStreams++;

            Vector3I cursor = top;
            for (int step = 0; step < length; step++)
            {
                Vector3 world = cellToWorld(cursor);
                if (projectToScreen(world) is Vector2 screen)
                {
                    float factor = ComputeScreenFalloff(screen, viewportSize);
                    if (factor > 0f)
                    {
                        float distance = ComputeScreenDistance(screen, viewportSize);
                        if (type == FluidType.Water)
                        {
                            waterStrength += factor;
                            waterCells++;
                            if (!hasWater || distance < waterBestDistance)
                            {
                                waterBestDistance = distance;
                                waterPos = world;
                                waterScreenPos = screen;
                                hasWater = true;
                            }
                        }
                        else
                        {
                            lavaStrength += factor;
                            lavaCells++;
                            if (!hasLava || distance < lavaBestDistance)
                            {
                                lavaBestDistance = distance;
                                lavaPos = world;
                                lavaScreenPos = screen;
                                hasLava = true;
                            }
                        }
                    }
                }
                if (cursor == bottom) break;
                cursor += Vector3I.Down;
            }
        }

        return new LiquidAmbienceSample
        {
            WaterfallStrength = waterStrength,
            LavafallStrength = lavaStrength,
            WaterfallPosition = waterPos,
            LavafallPosition = lavaPos,
            AmbientLavaStrength = lavaAmbientStrength,
            AmbientLavaPosition = lavaAmbientPos,
            AmbientLavaCells = lavaAmbientCells,
            WaterfallStreams = waterStreams,
            LavafallStreams = lavaStreams,
            WaterfallCells = waterCells,
            LavafallCells = lavaCells,
            WaterfallScreenPosition = waterScreenPos,
            LavafallScreenPosition = lavaScreenPos,
            AmbientLavaScreenPosition = lavaAmbientScreenPos,
            ViewportSize = viewportSize,
        };
    }

    private void EmitAmbience(LiquidAmbienceSample sample, Vector3 listenerWorld)
    {
        var sm = SoundManager.Instance;
        if (sm == null || !GodotObject.IsInstanceValid(sm)) return;

        if (sample.WaterfallStrength > 0f)
        {
            // Vanilla Main.Ambience casts the float strength to int for Style.
            int style = (int)sample.WaterfallStrength;
            sm.PlayLegacy(34, style, sample.WaterfallPosition);
            _waterfallLoopRequested = true;
        }
        else
        {
            if (_waterfallLoopRequested)
                sm.PlayLegacy(34, 0, listenerWorld);
            _waterfallLoopRequested = false;
        }

        if (sample.LavafallStrength > 0f)
        {
            // Vanilla Main.Ambience: Style = (int)(ambientLavafallStrength + ambientLavaStrength);
            // position uses ambientLava when its Manhattan screen distance to center is
            // smaller than the lavafall's.
            float combinedStrength = sample.LavafallStrength + sample.AmbientLavaStrength;
            Vector3 position = sample.LavafallPosition;
            if (sample.AmbientLavaCells > 0)
            {
                bool useAmbientLava;
                if (sample.ViewportSize.X > 0f && sample.ViewportSize.Y > 0f)
                {
                    useAmbientLava =
                        ComputeScreenManhattanDistance(sample.AmbientLavaScreenPosition,
                            sample.ViewportSize) <
                        ComputeScreenManhattanDistance(sample.LavafallScreenPosition,
                            sample.ViewportSize);
                }
                else
                {
                    useAmbientLava =
                        sample.AmbientLavaPosition.DistanceSquaredTo(listenerWorld) <
                        sample.LavafallPosition.DistanceSquaredTo(listenerWorld);
                }
                if (useAmbientLava)
                    position = sample.AmbientLavaPosition;
            }
            int style = (int)combinedStrength;
            sm.PlayLegacy(35, style, position);
            _lavafallLoopRequested = true;
        }
        else
        {
            if (_lavafallLoopRequested)
                sm.PlayLegacy(35, 0, listenerWorld);
            _lavafallLoopRequested = false;
        }
    }
}
