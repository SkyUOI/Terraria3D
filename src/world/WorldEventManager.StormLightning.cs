using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.SpawnStormLightning + LightningGenerator.StormLightning mapping.
/// The 2D tile search rectangle (121x75 around the player) is mapped to the local X/Y plane
/// at the player's Z; pixel coordinates use 16 px = 1 voxel, with local Y increasing upward
/// mapped to vanilla pixel Y = -localY * 16. ZoneRain/ZoneSnow and held-fishing-pole state
/// are read from the local player/weather simulation (server-authoritative in multiplayer).
/// Parity gap: Projectile 1091 AI_203 damage, NPC/player homing, and dust/light updates are
/// not ported yet; this file covers seed gating, target search, bolt path, 240-tick strike
/// lifetime and 3D overlay visuals.
/// </summary>
public partial class WorldEventManager
{
    private const int StormLightningLifetimeTicks = 240;
    private const float StormLightningRangePixels = 800f;
    private const int StormLightningSearchHalfX = 60; // Main.MaxWorldViewSize.X / 32
    private const int StormLightningSearchHalfY = 37; // Main.MaxWorldViewSize.Y / 32 (1200 / 32)
    private const int StormLightningMaxAttempts = 400;
    private const int StormLightningAttractorAttempts = 350;
    private const int StormLightningAfkLimit = 10800; // Player.AFKTimeNeededForNoLuckyStars
    private const int StormLightningBaseDenominator = 150;
    private const int StormLightningMaxSpread = 16777216;

    // LightningGenerator.StormLightning constants (1.4.6.2).
    private const float LightningSourceRotationLimit = MathF.PI / 9f;
    private const float LightningLength = 1000f;
    private const float LightningRotationStrength = 0.9f;
    private const int LightningStepSize = 8;
    private const int LightningLayers = 4;
    private const float LightningLayerStrengthFactor = 1.5f;
    private const float LightningPerpendicularDeviationFactor = 5f;
    private const float LightningReduceRandomnessAfter = 0.8f;
    private const float LightningForkGenerationThresholdAngleFraction = 0.65f;
    private const float LightningForkReflectAngleMultiplier = 0.4f;
    private const float LightningForkRotationStrengthMultiplier = 0.9f;
    private const float LightningForkStepSizeMultiplier = 0.8f;
    private const float LightningForkLengthMultiplier = 0.8f;
    private const int LightningMaxForksPerBolt = 2;
    private const int LightningMaxForkDepth = 2;
    private const float LightningForkProgressMin = 0.3f;
    private const float LightningForkProgressMax = 0.8f;

    public sealed class StormLightningStrike
    {
        public uint Seed { get; init; }
        public Vector3I Cell { get; init; }
        public Vector3 ImpactWorld { get; init; }
        public Vector2 ImpactPixel { get; init; }
        public Vector3[] WorldPath { get; init; } = [];
        public bool CollidedWithTile { get; init; }
        public bool InLiquid { get; init; }
        public int LifetimeTicks { get; init; } = StormLightningLifetimeTicks;
        public float AgeTicks { get; set; }
        public bool IsActive => AgeTicks < LifetimeTicks;
        public float Age01 => Mathf.Clamp(AgeTicks / Mathf.Max(1f, LifetimeTicks), 0f, 1f);
    }

    private readonly List<StormLightningStrike> _stormLightningStrikes = new();
    private static readonly HashSet<int> StormLightningLeafTiles =
    [
        5, 323, 72, 583, 584, 585, 586, 587, 588, 589, 596, 616, 634
    ];
    private static readonly HashSet<int> StormLightningAttractTiles =
    [
        6, 7, 8, 9, 16, 22, 37, 45, 46, 47, 48, 49, 58, 76, 92, 96, 97, 99, 102,
        107, 108, 111, 121, 122, 132, 133, 134, 136, 139, 140, 142, 143, 144, 149,
        150, 166, 167, 168, 169, 173, 174, 175, 176, 177, 202, 204, 210, 211, 214,
        221, 222, 223, 235, 239, 247, 248, 249, 250, 272, 283, 284, 287, 301, 305,
        306, 307, 314, 315, 325, 330, 331, 332, 333, 346, 347, 348, 350, 356, 370,
        372, 390, 406, 408, 409, 411, 415, 416, 417, 418, 419, 420, 423, 424, 425,
        429, 445, 462, 463, 472, 473, 489, 490, 493, 499, 506, 546, 557, 560, 564,
        565, 571, 617, 642, 646, 657, 658, 663, 669, 670, 671, 672, 673, 674, 675,
        676, 680, 681, 682, 684, 685, 686, 706, 720, 721, 722, 725, 726, 733, 735,
        739, 753
    ];

    // Deterministic hooks (negative = live vanilla-style RNG/state).
    public float StormLightningRollOverrideForTest { get; set; } = -1f;
    public long StormLightningSeedOverrideForTest { get; set; } = -1;
    public bool StormLightningHasForcedTargetCellForTest { get; set; }
    public Vector3I StormLightningForcedTargetCellForTest { get; set; }
    public int StormLightningZoneRainOverrideForTest { get; set; } = -1;
    public int StormLightningZoneSnowOverrideForTest { get; set; } = -1;
    public int StormLightningAfkCounterOverrideForTest { get; set; } = -1;
    public int StormLightningSleepingOverrideForTest { get; set; } = -1;
    public int StormLightningFishingPoleOverrideForTest { get; set; } = -1;
    public int StormLightningAnyDangerOverrideForTest { get; set; } = -1;

    private static bool StormLightningBoolOverride(int value, bool fallback) =>
        value < 0 ? fallback : value != 0;

    public IReadOnlyList<StormLightningStrike> ActiveStormLightningStrikes => _stormLightningStrikes;
    public int ActiveStormLightningCount => _stormLightningStrikes.Count;
    public int StormLightningStrikeCount { get; private set; }
    public int StormLightningAttemptCount { get; private set; }
    public int StormLightningTargetAttemptCount { get; private set; }
    public uint LastStormLightningSeed { get; private set; }
    public Vector3I LastStormLightningCell { get; private set; }
    public Vector3 LastStormLightningImpactWorld { get; private set; }
    public Vector3 LastStormLightningPathStart { get; private set; }
    public Vector3 LastStormLightningPathEnd { get; private set; }
    public int LastStormLightningPathPointCount { get; private set; }
    public bool LastStormLightningInLiquid { get; private set; }
    public bool LastStormLightningExpired { get; private set; }

    private struct StormLightningRng
    {
        private uint _state;
        public StormLightningRng(uint seed) => _state = seed;
        public void Advance() => _state = unchecked(_state * 0x915F77F5u + 1u);
        public uint Next(uint maxValue)
        {
            Advance();
            return (uint)(((ulong)_state * maxValue) >> 32);
        }
        public int Next(int minValue, int maxValue) =>
            maxValue <= minValue ? minValue : minValue + (int)Next((uint)(maxValue - minValue));
        public double NextDouble()
        {
            Advance();
            return _state / 4294967296.0;
        }
        public float NextFloat() => (float)NextDouble();
    }

    private sealed class StormLightningBoltResult
    {
        public Vector2[] Positions = [];
        public bool CollidedWithTile;
    }

    public static bool IsStormLightningAttractorTileIdForTest(int tileId) =>
        StormLightningLeafTiles.Contains(tileId) || StormLightningAttractTiles.Contains(tileId);

    public bool IsStormLightningAttractorForTest(int x, int y, int z) =>
        IsStormLightningAttractor(x, y, z);

    public bool IsStormLightningSafeFromRainAtCellForTest(int x, int y, int z) =>
        IsStormLightningSafeFromRain(x, y, z);

    public string ProbeStormLightningBoltForTest(uint seed, int x, int y, int z)
    {
        var main = MainScene;
        if (main?.Terrain == null) return "missing";
        int liquid = GetStormLightningLiquidLevel(x, y, z);
        Vector2 targetPixel = StormLightningTargetPixel(x, y, liquid);
        var bolt = GenerateStormLightningBolt(seed, targetPixel, z, main);
        return $"{(bolt.CollidedWithTile ? 1 : 0)}:{bolt.Positions.Length}";
    }

    public int StormLightningDenominatorForTest(bool dangerous, bool sleeping, bool fishingPole) =>
        ComputeStormLightningDenominator(dangerous,
            WorldPlan.MoreLightningWorld && !WorldPlan.NoLightningWorld, sleeping, fishingPole);

    public bool TrySpawnStormLightningForTest()
    {
        float previous = StormLightningRollOverrideForTest;
        StormLightningRollOverrideForTest = 0f;
        int before = StormLightningStrikeCount;
        AdvanceStormLightning(1f);
        StormLightningRollOverrideForTest = previous;
        return StormLightningStrikeCount > before;
    }

    public void AdvanceStormLightningStrikesForTest(float seconds) =>
        UpdateStormLightningStrikes(seconds);

    public void ClearStormLightningForTest()
    {
        _stormLightningStrikes.Clear();
        StormLightningStrikeCount = 0;
        StormLightningAttemptCount = 0;
        StormLightningTargetAttemptCount = 0;
        LastStormLightningExpired = false;
        LastStormLightningPathPointCount = 0;
        _weatherOverlay?.QueueRedraw();
    }

    private int ComputeStormLightningDenominator(bool dangerous, bool moreLightning, bool sleeping, bool fishingPole)
    {
        // Vanilla WorldGen.SpawnStormLightning evaluates the moreLightning division
        // in single precision: (int)((float)num / num2). Keep float math so values
        // like 150 / (2f * 0.2f) truncate to 375 like the 1.4.6.2 float path.
        int num = StormLightningBaseDenominator;
        if (dangerous) num = (int)(1.5 * num);
        if (moreLightning)
        {
            float factor = 2f;
            if (!IsThunderstorm)
                factor *= CloudAlpha;
            if (factor <= 0f) return 0;
            num = (int)((float)num / factor);
        }
        if (num <= 0) return 0;
        if (sleeping) num *= 2;
        if (fishingPole) num *= 2;
        return num;
    }

    private bool StormLightningAnyDanger()
    {
        var main = MainScene;
        if (main == null) return false;
        if (MoonEventActive || !string.IsNullOrEmpty(ActiveInvasion)) return true;
        return main.SpatialIndex?.HasAnyLiveBoss() == true;
    }

    private void AdvanceStormLightning(float ticks)
    {
        if (ticks <= 0f) return;
        if (WorldPlan.NoLightningWorld && !WorldPlan.MoreLightningWorld) return;
        bool moreLightning = WorldPlan.MoreLightningWorld && !WorldPlan.NoLightningWorld;
        if (!IsThunderstorm && (!moreLightning || !IsItRaining)) return;
        var main = MainScene;
        if (main?.Player is not { } player || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        if (main.Network is { IsClient: true }) return;
        bool zoneRain = StormLightningBoolOverride(StormLightningZoneRainOverrideForTest,
            IsRaining && (Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface));
        if (!zoneRain) return;
        if (SandstormZoneVisible) return;
        bool zoneSnow = StormLightningBoolOverride(StormLightningZoneSnowOverrideForTest, _playerInSnowBiome);
        if (zoneSnow) return;
        int afk = StormLightningAfkCounterOverrideForTest >= 0 ? StormLightningAfkCounterOverrideForTest : 0;
        if (afk >= StormLightningAfkLimit) return;
        bool sleeping = StormLightningBoolOverride(StormLightningSleepingOverrideForTest, false);
        bool fishingPole = StormLightningBoolOverride(StormLightningFishingPoleOverrideForTest,
            FishingLoot.GetPolePower(player.Inventory?.SelectedItem?.ItemId) > 0);
        bool dangerous = StormLightningBoolOverride(StormLightningAnyDangerOverrideForTest, StormLightningAnyDanger());
        int denominator = ComputeStormLightningDenominator(dangerous, moreLightning, sleeping, fishingPole);
        if (denominator <= 0) return;
        StormLightningAttemptCount++;
        float chance = 1f - Mathf.Pow(1f - 1f / denominator, ticks);
        float roll = StormLightningRollOverrideForTest >= 0f
            ? StormLightningRollOverrideForTest
            : GD.Randf();
        if (roll >= chance) return;
        SpawnStormLightningNearPlayer(player);
    }

    private bool SpawnStormLightningNearPlayer(Player player)
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return false;
        var safeSpots = BuildStormLightningSafeSpots(main);
        if (StormLightningHasForcedTargetCellForTest)
        {
            var forced = StormLightningForcedTargetCellForTest;
            return TrySpawnLightningBoltAt(safeSpots, forced.X, forced.Y, forced.Z, out _);
        }
        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        int centerX = Mathf.FloorToInt(local.X);
        int centerY = Mathf.FloorToInt(local.Y);
        int centerZ = Mathf.FloorToInt(local.Z);
        int halfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX;
        int left = Mathf.Clamp(centerX - StormLightningSearchHalfX, -halfX + 10, halfX - 10);
        int right = Mathf.Clamp(centerX + StormLightningSearchHalfX, -halfX + 10, halfX - 10);
        int minY = WorldPlan.MinWorldY + 10;
        int maxY = WorldPlan.SkyCeilingY - 10;
        int bottom = Mathf.Clamp(centerY - StormLightningSearchHalfY, minY, maxY);
        int top = Mathf.Clamp(centerY + StormLightningSearchHalfY, minY, maxY);
        if (left > right || bottom > top) return false;
        for (int i = 0; i < StormLightningMaxAttempts; i++)
        {
            StormLightningTargetAttemptCount++;
            int tx = GD.RandRange(left, right);
            int ty = GD.RandRange(bottom, top);
            while (ty < maxY && IsStormLightningAttractor(tx, ty + 1, centerZ))
                ty++;
            if (i < StormLightningAttractorAttempts)
            {
                if (!IsStormLightningAttractor(tx, ty, centerZ)) continue;
            }
            else
            {
                if (GetStormLightningLiquidLevel(tx, ty, centerZ) == 0 &&
                    !IsStormSolidCell(tx, ty, centerZ)) continue;
            }
            if (ty >= maxY || GetStormLightningLiquidLevel(tx, ty + 1, centerZ) != 0) continue;
            if (TrySpawnLightningBoltAt(safeSpots, tx, ty, centerZ, out bool shouldSkip)) return true;
            if (shouldSkip) return false;
        }
        return false;
    }

    private List<Rect2I> BuildStormLightningSafeSpots(Main main)
    {
        var result = new List<Rect2I>();
        var terrain = main.Terrain;
        var player = main.Player;
        if (terrain == null || player == null) return result;
        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        int centerX = Mathf.FloorToInt(local.X);
        int centerY = Mathf.FloorToInt(local.Y);
        var rect = new Rect2I(centerX - 12, centerY - 12, 24, 24);
        // Vanilla: Utils.Clamp(player.velocity.X, -5.75, 5.75) * 60 / 16 in tiles.
        float pixelsPerTick = Mathf.Clamp(
            player.Velocity.X / Constants.BlockSize * 16f / 60f, -5.75f, 5.75f);
        int offsetX = (int)(pixelsPerTick * 60f / 16f);
        rect = new Rect2I(rect.Position + new Vector2I(offsetX, 0), rect.Size);
        result.Add(rect);
        return result;
    }

    private bool TrySpawnLightningBoltAt(List<Rect2I> safeSpots, int tx, int ty, int tz, out bool shouldSkip)
    {
        shouldSkip = false;
        if (IsStormLightningSafeFromRain(tx, ty, tz)) return false;
        var point = new Vector2I(tx, ty);
        foreach (var rect in safeSpots)
            if (rect.HasPoint(point)) return false;
        int liquid = GetStormLightningLiquidLevel(tx, ty, tz);
        Vector2 targetPixel = StormLightningTargetPixel(tx, ty, liquid);
        foreach (var strike in _stormLightningStrikes)
        {
            if (!strike.IsActive) continue;
            if (strike.ImpactPixel.DistanceTo(targetPixel) < StormLightningRangePixels)
            {
                shouldSkip = true;
                return false;
            }
        }
        return TrySpawnLightningBolt(tx, ty, tz, liquid, targetPixel);
    }

    private bool TrySpawnLightningBolt(int tx, int ty, int tz, int liquid, Vector2 targetPixel)
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return false;
        if (!StormLightningInBounds(tx, ty, tz)) return false;
        uint seed = StormLightningSeedOverrideForTest >= 0
            ? unchecked((uint)StormLightningSeedOverrideForTest)
            : (uint)(GD.Randi() % (uint)(StormLightningMaxSpread + 1));
        var bolt = GenerateStormLightningBolt(seed, targetPixel, tz, main);
        if (bolt.CollidedWithTile) return false;
        var worldPath = new Vector3[bolt.Positions.Length];
        for (int i = 0; i < bolt.Positions.Length; i++)
        {
            Vector2 p = bolt.Positions[i];
            worldPath[i] = terrain.ToGlobal(new Vector3(p.X / 16f, -p.Y / 16f, tz + 0.5f));
        }
        Vector3 impactWorld = terrain.ToGlobal(
            new Vector3(targetPixel.X / 16f, -targetPixel.Y / 16f, tz + 0.5f));
        var strike = new StormLightningStrike
        {
            Seed = seed,
            Cell = new Vector3I(tx, ty, tz),
            ImpactWorld = impactWorld,
            ImpactPixel = targetPixel,
            WorldPath = worldPath,
            CollidedWithTile = false,
            InLiquid = liquid > 0,
            LifetimeTicks = StormLightningLifetimeTicks,
        };
        _stormLightningStrikes.Add(strike);
        StormLightningStrikeCount++;
        LastStormLightningSeed = seed;
        LastStormLightningCell = strike.Cell;
        LastStormLightningImpactWorld = impactWorld;
        LastStormLightningPathPointCount = worldPath.Length;
        LastStormLightningPathStart = worldPath.Length > 0 ? worldPath[0] : impactWorld;
        LastStormLightningPathEnd = worldPath.Length > 0 ? worldPath[^1] : impactWorld;
        LastStormLightningInLiquid = strike.InLiquid;
        LastStormLightningExpired = false;
        _weatherOverlay?.QueueRedraw();
        return true;
    }

    private void UpdateStormLightningStrikes(float dt)
    {
        if (dt <= 0f || _stormLightningStrikes.Count == 0) return;
        float ticks = dt * 60f;
        bool removed = false;
        for (int i = _stormLightningStrikes.Count - 1; i >= 0; i--)
        {
            var strike = _stormLightningStrikes[i];
            strike.AgeTicks += ticks;
            if (strike.IsActive) continue;
            _stormLightningStrikes.RemoveAt(i);
            removed = true;
        }
        if (removed)
        {
            LastStormLightningExpired = true;
            _weatherOverlay?.QueueRedraw();
        }
    }

    private static Vector2 StormLightningTargetPixel(int tx, int ty, int liquid)
    {
        int offset = 2;
        if (liquid > 0) offset += 16 * (255 - liquid) / 255;
        return new Vector2(tx * 16 + 8, -(ty + 1) * 16f + offset);
    }

    private int GetStormLightningLiquidLevel(int x, int y, int z)
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        var fluids = main?.FluidSystem;
        if (terrain == null || fluids == null) return 0;
        var world = terrain.ToGlobal(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
        if (fluids.GetFluidAt(world) == FluidType.None) return 0;
        int level = fluids.GetSimulationLevelAt(world);
        if (level <= 0) return 255;
        return Mathf.Clamp(Mathf.RoundToInt(255f * level / FluidSystem.MaxCellLevel), 1, 255);
    }

    private bool IsStormSolidCell(int x, int y, int z)
    {
        var main = MainScene;
        if (main == null || !StormLightningInBounds(x, y, z)) return false;
        int model = main.GetVoxelModel(new Vector3I(x, y, z));
        return model != 0 && Blocks.IsSolidModel(model);
    }

    private bool IsStormLightningAttractor(int x, int y, int z)
    {
        var main = MainScene;
        if (main == null || !StormLightningInBounds(x, y, z)) return false;
        int model = main.GetVoxelModel(new Vector3I(x, y, z));
        if (model == 0) return false;
        int tileId = Blocks.TileId(Blocks.Id(model));
        if (tileId < 0) return false;
        return StormLightningLeafTiles.Contains(tileId) || StormLightningAttractTiles.Contains(tileId);
    }

    private bool IsStormLightningSafeFromRain(int x, int y, int z)
    {
        // Vanilla WorldGen.IsSafeFromRain(x, y - 1): plot an 85-tile line from the tile
        // above the target opposite Rain.GetRainFallVelocity() with width 4 pixels.
        Vector2 fallVelocity = new Vector2(WindSpeedCurrent * 18f, 14f);
        float length = fallVelocity.Length();
        Vector2 up = length > 0.0001f ? -fallVelocity / length : new Vector2(0f, -1f);
        // Local cell (x,y) maps to vanilla tile row -(y+1); start is vanilla (x, y-1).
        Vector2 start = new Vector2(x * 16f + 8f, -(y + 2) * 16f + 8f);
        Vector2 end = start + up * (16f * 85f);
        Vector2 line = end - start;
        float lineLength = line.Length();
        Vector2 perp = lineLength > 0.0001f ? new Vector2(-line.Y, line.X) / lineLength * 2f : Vector2.Zero;
        Vector2I startCell = StormPixelToCell(start);
        Vector2I endCell = StormPixelToCell(end);
        if (startCell == endCell)
            return IsStormSolidCell(startCell.X, startCell.Y, z);
        Vector2I minOffset = StormPixelToCell(start - perp) - startCell;
        Vector2I maxOffset = StormPixelToCell(start + perp) - startCell;
        bool hit = false;
        PlotStormTileLine(startCell.X, startCell.Y, endCell.X, endCell.Y, (cx, cy) =>
        {
            PlotStormTileLine(cx + minOffset.X, cy + minOffset.Y,
                cx + maxOffset.X, cy + maxOffset.Y, (cellX, cellY) =>
                {
                    if (!IsStormSolidCell(cellX, cellY, z)) return true;
                    hit = true;
                    return false;
                }, jump: false);
            return !hit;
        });
        return hit;
    }

    private static void PlotStormTileLine(int x0, int y0, int x1, int y1, Func<int, int, bool> plot, bool jump = true)
    {
        if (x0 == x1 && y0 == y1)
        {
            plot(x0, y0);
            return;
        }
        bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
        if (steep)
        {
            (x0, y0) = (y0, x0);
            (x1, y1) = (y1, x1);
        }
        int dx = Math.Abs(x1 - x0);
        int dy = Math.Abs(y1 - y0);
        int error = dx / 2;
        int y = y0;
        int stepX = x0 < x1 ? 1 : -1;
        int stepY = y0 < y1 ? 1 : -1;
        for (int x = x0; x != x1; x += stepX)
        {
            if (!(steep ? plot(y, x) : plot(x, y))) return;
            error -= dy;
            if (error >= 0) continue;
            y += stepY;
            if (!jump && !(steep ? plot(y, x) : plot(x, y))) return;
            error += dx;
        }
    }

    private static bool StormLightningInBounds(int x, int y, int z)
    {
        int halfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX;
        int halfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : WorldPlan.MacroHalfZ;
        return x >= -halfX && x <= halfX && z >= -halfZ && z <= halfZ &&
            y >= WorldPlan.MinWorldY && y <= WorldPlan.SkyCeilingY;
    }

    private static Vector2I StormPixelToCell(Vector2 pixel)
    {
        int x = Mathf.FloorToInt(pixel.X / 16f);
        int y = Mathf.FloorToInt(-pixel.Y / 16f);
        return new Vector2I(x, y);
    }

    private static Vector2 RotateVector(Vector2 v, float radians)
    {
        float c = MathF.Cos(radians);
        float s = MathF.Sin(radians);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    private static float Remap(float value, float fromMin, float fromMax, float toMin, float toMax) =>
        toMin + (value - fromMin) / (fromMax - fromMin) * (toMax - toMin);

    private static float RemapDouble(double value, double fromMin, double fromMax, float toMin, float toMax) =>
        (float)(toMin + (value - fromMin) / (fromMax - fromMin) * (toMax - toMin));

    private static bool PickLayerToReroll(double r, float chance, out int layer)
    {
        for (layer = 0; layer < LightningLayers; layer++)
        {
            if (r >= 1.0 - chance) return true;
            r /= chance;
        }
        return false;
    }

    private static bool PickHighLayerToReroll(double r, float chance, out int layer)
    {
        if (!PickLayerToReroll(r, chance, out layer)) return false;
        layer = LightningLayers - 1 - layer;
        return true;
    }

    private StormLightningBoltResult GenerateStormLightningBolt(
        uint seed, Vector2 targetPixel, int z, Main main)
    {
        var rng = new StormLightningRng(seed);
        float angle = (float)(rng.NextDouble() * 2.0 - 1.0) * LightningSourceRotationLimit;
        Vector2 direction = RotateVector(new Vector2(0f, 1f), angle) * LightningLength;
        Vector2 start = targetPixel - direction;
        Vector2I targetCell = StormPixelToCell(targetPixel);

        var positions = new List<Vector2>();
        var layers = new float[LightningLayers];
        float accumulatedRotation = 0f;
        Vector2 vector = start;
        Vector2 value = targetPixel - start;
        float distance = value.Length();
        if (distance <= 0f)
            return new StormLightningBoltResult { Positions = [targetPixel] };
        value /= distance;
        Vector2 normal = new Vector2(value.Y, -value.X);
        int maxSteps = (int)Math.Max(distance * 2f / LightningStepSize, 1f);
        var stepRng = new StormLightningRng(seed);
        bool collided = false;
        int step;
        for (step = 0; step < maxSteps; step++)
        {
            positions.Add(vector);
            Vector2 toTarget = targetPixel - vector;
            float remaining = toTarget.Dot(value);
            if (remaining < LightningStepSize) break;
            float progress = Mathf.Clamp(1f - remaining / distance, 0f, 1f);
            Vector2I cell = StormPixelToCell(vector);
            if (cell != targetCell && StormLightningTileCollision(vector, z, main))
            {
                collided = true;
                break;
            }
            toTarget /= toTarget.Length();
            float perpendicular = -toTarget.Dot(normal);
            float deviation = Math.Max(0.01f,
                Math.Min(progress, 1f - progress) * LightningPerpendicularDeviationFactor * 2f);
            float clamped = Mathf.Clamp(perpendicular / deviation, -1f, 1f);
            if (PickLayerToReroll(stepRng.NextDouble(), 0.5f, out int layer))
            {
                float strength = LightningRotationStrength;
                for (int i = LightningLayers - 1; i > layer; i--)
                    strength /= LightningLayerStrengthFactor;
                float random = (float)stepRng.NextDouble() * 2f - 1f;
                random += (clamped - random * Math.Abs(clamped)) / 2f;
                float nextRotation = random * strength;
                float previous = layers[layer];
                float delta = nextRotation - previous;
                accumulatedRotation += delta;
                layers[layer] = nextRotation;
                if (layer == LightningLayers - 1)
                {
                    _ = stepRng.NextFloat();
                    // Fork generation is skipped: GenerateMainBoltPath passes bolts=null.
                }
            }
            float reduceChance = RemapDouble(progress,
                LightningReduceRandomnessAfter, 1.0, 0f, 1f) +
                Remap(Math.Abs(clamped), 0.5f, 1f, 0f, 1f);
            if (PickHighLayerToReroll(stepRng.NextDouble(), reduceChance, out layer))
            {
                accumulatedRotation -= layers[layer];
                layers[layer] = 0f;
            }
            vector += RotateVector(toTarget, accumulatedRotation) * LightningStepSize;
        }
        return new StormLightningBoltResult
        {
            Positions = positions.ToArray(),
            CollidedWithTile = collided,
        };
    }

    private static bool StormLightningTileCollision(Vector2 pixel, int z, Main main)
    {
        var terrain = main.Terrain;
        if (terrain == null) return false;
        var cell = StormPixelToCell(pixel);
        if (!StormLightningInBounds(cell.X, cell.Y, z)) return false;
        int model = main.GetVoxelModel(new Vector3I(cell.X, cell.Y, z));
        if (model != 0 && Blocks.IsSolidModel(model)) return true;
        var fluids = main.FluidSystem;
        if (fluids == null) return false;
        var world = terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y + 0.5f, z + 0.5f));
        if (fluids.GetFluidAt(world) == FluidType.None) return false;
        int liquid = 255;
        if (fluids.GetSimulationLevelAt(world) is > 0 and var level)
            liquid = Mathf.Clamp(Mathf.RoundToInt(255f * level / FluidSystem.MaxCellLevel), 1, 255);
        int mod = Mathf.FloorToInt(pixel.Y) % 16;
        if (mod < 0) mod += 16;
        return mod > 16 * (255 - liquid) / 255;
    }
}
