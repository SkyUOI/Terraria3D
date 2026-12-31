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
}

/// <summary>
/// Runtime caller for vanilla <c>Main.Ambience()</c> legacy liquid ambience:
/// every 15 frames, converts nearby falling simulated Water/Lava columns into
/// <c>ambientWaterfallStrength/LavafallStrength</c> and plays legacy SoundID
/// 34/35. 3D mapping: WaterfallManager's 2D tile walk and screen-space falloff
/// are replaced with a 3D distance falloff from the listener using the same
/// vanilla MaxWorldViewSize (1920x1200 at 32 px/world unit) and 0.75*width radius.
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
    public const float ViewWidthWorld = MaxWorldViewWidthPixels / PixelsPerWorldUnit;
    public const float ViewHeightWorld = MaxWorldViewHeightPixels / PixelsPerWorldUnit;
    public const float StrengthFalloffRadius = ViewWidthWorld * 0.75f;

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
        EvaluateAndApply(ResolveListenerPosition(), emitAudio: true);
    }

    public void TickFramesForTest(int frames)
    {
        if (frames <= 0) return;
        _frameCounter += frames;
        if (_frameCounter < AmbientIntervalFrames) return;
        _frameCounter = 0f;
        EvaluateAndApply(ResolveListenerPosition(), emitAudio: true);
    }

    public void EvaluateNowForTest(Vector3 listenerWorld) =>
        EvaluateNowForTest(listenerWorld, true);

    public void EvaluateNowForTest(Vector3 listenerWorld, bool emitAudio)
    {
        _frameCounter = 0f;
        EvaluateAndApply(listenerWorld, emitAudio);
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

    private LiquidAmbienceSample EvaluateAndApply(Vector3 listenerWorld, bool emitAudio)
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
            VoxelTool? tool = main?.Terrain?.GetVoxelTool();
            try
            {
                sample = EvaluateCellStreams(
                    cells,
                    cell => tool != null && tool.GetVoxel(cell) != 0,
                    listenerWorld,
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
    /// Pure stream detector for deterministic tests. Groups contiguous same-type
    /// cells down each voxel column; a group whose bottom has no solid support is
    /// a falling stream. Each covered cell contributes the WaterfallManager-style
    /// 1 - distance/(0.75*screenWidth) factor to its liquid's ambient strength.
    /// </summary>
    public static LiquidAmbienceSample EvaluateCellStreams(
        IReadOnlyDictionary<Vector3I, FluidType> cells,
        Func<Vector3I, bool> isSolid,
        Vector3 listenerWorld,
        Func<Vector3I, Vector3> cellToWorld)
    {
        float waterStrength = 0f;
        float lavaStrength = 0f;
        Vector3 waterPos = Vector3.Zero;
        Vector3 lavaPos = Vector3.Zero;
        float lavaAmbientStrength = 0f;
        Vector3 lavaAmbientPos = Vector3.Zero;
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
            // Vanilla DrawLiquid sums every visible lava tile into ambientLavaStrength
            // independently of the WaterfallManager lavafall strength.
            if (type == FluidType.Lava)
            {
                Vector3 topWorld = cellToWorld(top);
                float topDistance = topWorld.DistanceTo(listenerWorld);
                float lavaFactor = 1f - topDistance / StrengthFalloffRadius;
                if (lavaFactor > 0f)
                {
                    lavaAmbientStrength += lavaFactor;
                    lavaAmbientCells++;
                    if (!hasLavaAmbient || topDistance < lavaAmbientBestDistance)
                    {
                        lavaAmbientBestDistance = topDistance;
                        lavaAmbientPos = topWorld;
                        hasLavaAmbient = true;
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
                float distance = world.DistanceTo(listenerWorld);
                float factor = 1f - distance / StrengthFalloffRadius;
                if (factor > 0f)
                {
                    if (type == FluidType.Water)
                    {
                        waterStrength += factor;
                        waterCells++;
                        if (!hasWater || distance < waterBestDistance)
                        {
                            waterBestDistance = distance;
                            waterPos = world;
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
                            hasLava = true;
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
            // position prefers ambientLava when it is closer to the screen center than the lavafall.
            float combinedStrength = sample.LavafallStrength + sample.AmbientLavaStrength;
            Vector3 position = sample.LavafallPosition;
            if (sample.AmbientLavaCells > 0 &&
                sample.AmbientLavaPosition.DistanceSquaredTo(listenerWorld) <
                sample.LavafallPosition.DistanceSquaredTo(listenerWorld))
                position = sample.AmbientLavaPosition;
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
