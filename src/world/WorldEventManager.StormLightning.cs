using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.SpawnStormLightning + LightningGenerator.StormLightning and
/// Projectile 1091 AI_203 mapping.
/// The 2D tile search rectangle (121x75 around the player) and the bolt are mapped to the
/// local X/Y plane at the player's Z; pixel coordinates use 16 px = 1 voxel, with local Y
/// increasing upward mapped to vanilla pixel Y = -localY * 16. ZoneRain/ZoneSnow and
/// held-fishing-pole state are read from the local player/weather simulation
/// (server-authoritative in multiplayer).
/// Approximations: 3D path hit tests use a radial distance around bolt points instead of
/// the 2D MultiPointHitbox rectangle; entity hit i-frames use the project's 0.66 s
/// HealthComponent invincibility instead of vanilla's per-target 10-tick projectile immunity.
/// StormlightningWindup dust particles, lighting, sound and leafy-tree-top leaf projectiles
/// are not ported yet; the 3D overlay renders the regenerated main bolt and its lightning color.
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
    private const float StormLightningPixelWorldSize = 0.03125f; // Constants.BlockSize / 16f
    private const float StormLightningBaseDamage = 500f;
    private const float StormLightningMoveSpeedPixelsPerTick = 32f;
    private const float StormLightningNpcTargetRadiusPixels = 32f;
    private const float StormLightningTooFarPixels = 600f;
    private const float StormLightningPlayerTargetRadiusPixels = 14f;
    private const float StormLightningPlayerTargetRadiusLegendaryPixels = 32f;
    private const int StormLightningPlayerTargetDelayTicks = 5;
    private const float StormLightningPlayerHeal = 80f;
    private const float StormLightningExplosionHalfSizePixels = 32f; // 64x64 explosion rect
    private const float StormLightningLiquidRangePixels = 500f;
    private const float StormLightningHitInflatePixels = 8f; // MultiPointHitbox Point(16, 16)
    private const int StormLightningWindupSoundAgeTicks = 36; // (int)(240 * 0.15)
    private const int StormLightningWindupFrames = 6; // Main.projFrames[916]
    private const int StormLightningLeafLifetimeTicks = 120; // 360 / 3
    private const int StormLightningLeafPierce = 3;
    private const int StormLightningLeafDamage = 10;
    private const int StormLightningNpcImmunityTicks = 10;
    private const float StormLightningNpcImmunitySeconds = StormLightningNpcImmunityTicks / 60f;
    public int StormLightningNpcImmunityTicksForTest => StormLightningNpcImmunityTicks;

    public void SetVoxelFrameForTest(int x, int y, int z, int frameX, int frameY) =>
        MainScene?.Persistence?.SetVoxelFrameForTest(x, y, z, frameX, frameY);

    public bool HasVoxelFrameForTest(int x, int y, int z) =>
        MainScene?.Persistence?.HasVoxelFrameForTest(x, y, z) ?? false;

    public int VoxelFrameXForTest(int x, int y, int z) =>
        MainScene?.Persistence?.VoxelFrameXForTest(x, y, z) ?? 0;

    public int VoxelFrameYForTest(int x, int y, int z) =>
        MainScene?.Persistence?.VoxelFrameYForTest(x, y, z) ?? 0;

    public void SaveWorldStateForTest()
    {
        if (MainScene != null)
            MainScene.Persistence.Save(MainScene.WorldName, MainScene);
    }

    private static Vector3I StormChunkOf(int x, int y, int z)
    {
        static int FloorDiv(int value, int divisor) =>
            value >= 0 ? value / divisor : -(((-value) + divisor - 1) / divisor);
        return new Vector3I(FloorDiv(x, 16), FloorDiv(y, 16), FloorDiv(z, 16));
    }

    public string SaveChunkFramesForTest(int x, int y, int z)
    {
        string worldName = MainScene?.WorldName ?? "Test";
        var chunk = StormChunkOf(x, y, z);
        using var saver = new WorldSaver { WorldName = worldName };
        saver.SaveChunkFramesForChunk(chunk);
        return WorldSaver.GetChunkFramesPath(worldName, chunk);
    }

    public void ClearAndLoadChunkFramesForTest(int x, int y, int z)
    {
        VoxelFrameStore.Clear();
        string worldName = MainScene?.WorldName ?? "Test";
        using var saver = new WorldSaver { WorldName = worldName };
        saver.LoadChunkFramesForChunk(StormChunkOf(x, y, z));
    }
    private const int StormLightningVisualSnapshotVersion = 1;
    private const float StormLightningLightEnergyScale = 10f; // maps vanilla num9 <= 0.3 to OmniLight energy 3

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

    public enum StormLightningTargetKind
    {
        None,
        Entity,
        Player,
    }

    public sealed class StormLightningStrike
    {
        public uint Seed { get; init; }
        public Vector3I Cell { get; set; }
        public int Z { get; init; }
        public Vector3 ImpactWorld { get; set; }
        public Vector2 ImpactPixel { get; set; }
        public Vector2 CenterPixel { get; set; }
        public Vector3 CenterWorld { get; set; }
        public Vector2 TargetPixel { get; set; }
        public Vector3[] WorldPath { get; set; } = [];
        public bool CollidedWithTile { get; set; }
        public bool InLiquid { get; set; }
        public int LocalAI0 { get; set; } = 1;
        public int PlayerTargetDelayTicks { get; set; }
        public StormLightningTargetKind TargetKind { get; set; }
        public Entity? TargetEntity { get; set; }
        public Player? TargetPlayer { get; set; }
        public Color LightningColor { get; set; } = Colors.White;
        public bool VisualOnly { get; init; }
        public OmniLight3D? LightNode { get; set; }
        public int LifetimeTicks { get; init; } = StormLightningLifetimeTicks;
        public float AgeTicks { get; set; }
        public bool IsActive => AgeTicks < LifetimeTicks;
        public float Age01 => Mathf.Clamp(AgeTicks / Mathf.Max(1f, LifetimeTicks), 0f, 1f);
    }

    public sealed class StormLightningWindupParticle
    {
        public Vector3 WorldPosition { get; set; }
        public Vector3 WorldVelocityPerSecond { get; set; }
        public int LifetimeTicks { get; init; } = 8;
        public float AgeTicks { get; set; }
        public int Frame { get; set; }
        public int FrameCounter { get; set; }
        public float Scale { get; set; } = 1f;
        public Color Tint { get; set; } = Colors.White;
        public bool WhiteClone { get; init; }
        public bool IsAlive => AgeTicks < LifetimeTicks;
        public float NormalizedAge => Mathf.Clamp(AgeTicks / Mathf.Max(1f, LifetimeTicks), 0f, 1f);
    }

    private readonly List<StormLightningStrike> _stormLightningStrikes = new();
    private readonly List<StormLightningWindupParticle> _stormLightningWindupParticles = new();
    private readonly List<StormLightningLeafProjectile> _stormLightningLeafProjectiles = new();
    private float _stormLightningTickAccumulator;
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
    public Vector2 LastStormLightningCenterPixel { get; private set; }
    public string LastStormLightningTargetKind { get; private set; } = "None";
    public Color LastStormLightningLightningColor { get; private set; } = Colors.Transparent;
    public int StormLightningDamageEvents { get; private set; }
    public int StormLightningHealEvents { get; private set; }
    public int StormLightningHomingMoves { get; private set; }
    public int LastStormLightningDamageToPlayer { get; private set; }
    public int StormLightningWindupSoundCount { get; private set; }
    public float LastStormLightningWindupVolumeScale { get; private set; }
    public int StormLightningWindupParticlesSpawned { get; private set; }
    public int ActiveStormLightningWindupParticleCount => _stormLightningWindupParticles.Count;
    public IReadOnlyList<StormLightningWindupParticle> ActiveStormLightningWindupParticles =>
        _stormLightningWindupParticles;
    public int StormLightningDust306Spawned { get; private set; }
    public int StormLightningDust226Spawned { get; private set; }
    public int StormLightningLightUpdates { get; private set; }
    public float LastStormLightningLightEnergy { get; private set; }
    public Color LastStormLightningLightingColor { get; private set; }
    public int StormLightningLeafProjectilesSpawned { get; private set; }
    public int ActiveStormLightningLeafProjectileCount
    {
        get
        {
            PruneStormLightningLeafProjectiles();
            return _stormLightningLeafProjectiles.Count;
        }
    }
    public float StormLightningEffectRollOverrideForTest { get; set; } = -1f;
    public static Color StormLightningCurrentColor => WorldPlan.MoreLightningWorld && WorldPlan.NoLightningWorld
        ? new Color(80f / 255f, 220f / 255f, 80f / 255f)
        : new Color(80f / 255f, 220f / 255f, 220f / 255f);
    public Color StormLightningColorForTest => StormLightningCurrentColor;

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

    /// <summary>Direct projectile spawn bypassing player safespot for AI_203 regression tests.</summary>
    public bool SpawnStormLightningStrikeAtForTest(int x, int y, int z)
    {
        var main = MainScene;
        if (main?.Terrain == null) return false;
        int liquid = GetStormLightningLiquidLevel(x, y, z);
        Vector2 targetPixel = StormLightningTargetPixel(x, y, liquid);
        return TrySpawnLightningBolt(x, y, z, liquid, targetPixel);
    }

    public void AdvanceStormLightningStrikesForTest(float seconds) =>
        UpdateStormLightningStrikes(seconds);

    public static float StormLightningPlayerDamageScalingForTest(string difficulty) =>
        StormLightningPlayerDamageScaling(difficulty);

    public static int StormLightningPlayerTargetRadiusForTest(string difficulty) =>
        StormLightningIsLegendary(difficulty)
            ? (int)StormLightningPlayerTargetRadiusLegendaryPixels
            : (int)StormLightningPlayerTargetRadiusPixels;

    public static int StormLightningPlayerTargetDelayForTest(string difficulty) =>
        StormLightningIsLegendary(difficulty) ? 0 : StormLightningPlayerTargetDelayTicks;

    public void ClearStormLightningForTest()
    {
        ClearStormLightningStrikes();
        _stormLightningWindupParticles.Clear();
        foreach (var leaf in _stormLightningLeafProjectiles)
            if (leaf != null && GodotObject.IsInstanceValid(leaf)) leaf.QueueFree();
        _stormLightningLeafProjectiles.Clear();
        _stormLightningTickAccumulator = 0f;
        StormLightningStrikeCount = 0;
        StormLightningAttemptCount = 0;
        StormLightningTargetAttemptCount = 0;
        StormLightningDamageEvents = 0;
        StormLightningHealEvents = 0;
        StormLightningHomingMoves = 0;
        StormLightningWindupSoundCount = 0;
        LastStormLightningWindupVolumeScale = 0f;
        StormLightningWindupParticlesSpawned = 0;
        StormLightningDust306Spawned = 0;
        StormLightningDust226Spawned = 0;
        StormLightningLightUpdates = 0;
        LastStormLightningLightEnergy = 0f;
        LastStormLightningLightingColor = Colors.Transparent;
        StormLightningLeafProjectilesSpawned = 0;
        LastStormLightningExpired = false;
        LastStormLightningPathPointCount = 0;
        LastStormLightningCenterPixel = default;
        LastStormLightningTargetKind = "None";
        LastStormLightningLightningColor = Colors.Transparent;
        LastStormLightningDamageToPlayer = 0;
        _weatherOverlay?.QueueRedraw();
    }

    private void ClearStormLightningStrikes()
    {
        foreach (var strike in _stormLightningStrikes)
            DestroyStormLightningLight(strike);
        _stormLightningStrikes.Clear();
    }

    /// <summary>Host-authoritative active strike visual snapshot (seed, center pixel, Z, age).</summary>
    public byte[] SerializeStormLightningVisuals()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(StormLightningVisualSnapshotVersion);
        int count = 0;
        foreach (var strike in _stormLightningStrikes)
            if (strike.IsActive) count++;
        writer.Write(count);
        foreach (var strike in _stormLightningStrikes)
        {
            if (!strike.IsActive) continue;
            writer.Write(strike.Seed);
            writer.Write(strike.CenterPixel.X);
            writer.Write(strike.CenterPixel.Y);
            writer.Write(strike.Z);
            writer.Write(strike.AgeTicks);
        }
        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Apply host strike visuals on a client without running gameplay damage/targeting.</summary>
    public void ApplyStormLightningVisuals(byte[]? data)
    {
        ClearStormLightningStrikes();
        var main = MainScene;
        var terrain = main?.Terrain;
        if (data == null || data.Length < 8 || main == null || terrain == null)
        {
            _weatherOverlay?.QueueRedraw();
            return;
        }
        try
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream);
            int version = reader.ReadInt32();
            if (version != StormLightningVisualSnapshotVersion) return;
            int count = reader.ReadInt32();
            if (count < 0 || count > 256) return;
            for (int i = 0; i < count; i++)
            {
                uint seed = reader.ReadUInt32();
                float px = reader.ReadSingle();
                float py = reader.ReadSingle();
                int z = reader.ReadInt32();
                float age = reader.ReadSingle();
                Vector2 centerPixel = new(px, py);
                if (!StormLightningInBounds(0, 0, z)) continue;
                var strike = new StormLightningStrike
                {
                    Seed = seed,
                    Z = z,
                    CenterPixel = centerPixel,
                    TargetPixel = centerPixel,
                    ImpactPixel = centerPixel,
                    CenterWorld = terrain.ToGlobal(new Vector3(px / 16f, -py / 16f, z + 0.5f)),
                    LightningColor = StormLightningCurrentColor,
                    VisualOnly = true,
                    LifetimeTicks = StormLightningLifetimeTicks,
                    AgeTicks = Mathf.Clamp(age, 0f, StormLightningLifetimeTicks - 0.01f),
                };
                strike.Cell = new Vector3I(
                    Mathf.FloorToInt(centerPixel.X / 16f), Mathf.FloorToInt(-centerPixel.Y / 16f), z);
                strike.ImpactWorld = strike.CenterWorld;
                var bolt = GenerateStormLightningBolt(seed, centerPixel, z, main);
                strike.LocalAI0 = bolt.CollidedWithTile ? 2 : 1;
                if (strike.LocalAI0 == 1)
                {
                    Vector2I cell = StormPixelToCell(centerPixel);
                    if (GetStormLightningLiquidLevel(cell.X, cell.Y, z) > 0) strike.LocalAI0 = 3;
                }
                strike.CollidedWithTile = bolt.CollidedWithTile;
                strike.InLiquid = strike.LocalAI0 == 3;
                var path = new Vector3[bolt.Positions.Length];
                for (int j = 0; j < bolt.Positions.Length; j++)
                {
                    Vector2 p = bolt.Positions[j];
                    path[j] = terrain.ToGlobal(new Vector3(p.X / 16f, -p.Y / 16f, z + 0.5f));
                }
                strike.WorldPath = path;
                _stormLightningStrikes.Add(strike);
                LastStormLightningSeed = seed;
                LastStormLightningCell = strike.Cell;
                LastStormLightningCenterPixel = centerPixel;
                LastStormLightningImpactWorld = strike.CenterWorld;
                LastStormLightningPathPointCount = path.Length;
                LastStormLightningPathStart = path.Length > 0 ? path[0] : strike.CenterWorld;
                LastStormLightningPathEnd = path.Length > 0 ? path[^1] : strike.CenterWorld;
                LastStormLightningLightningColor = strike.LightningColor;
                LastStormLightningTargetKind = StormLightningTargetKind.None.ToString();
                LastStormLightningInLiquid = strike.InLiquid;
                LastStormLightningExpired = false;
            }
        }
        catch (EndOfStreamException)
        {
            // Ignore truncated datagrams; the next weather snapshot retransmits active strikes.
        }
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
            Z = tz,
            ImpactWorld = impactWorld,
            ImpactPixel = targetPixel,
            CenterPixel = targetPixel,
            CenterWorld = impactWorld,
            TargetPixel = targetPixel,
            WorldPath = worldPath,
            CollidedWithTile = false,
            InLiquid = liquid > 0,
            LocalAI0 = 1,
            LightningColor = StormLightningCurrentColor,
            LifetimeTicks = StormLightningLifetimeTicks,
        };
        _stormLightningStrikes.Add(strike);
        StormLightningStrikeCount++;
        LastStormLightningSeed = seed;
        LastStormLightningCell = strike.Cell;
        LastStormLightningImpactWorld = impactWorld;
        LastStormLightningCenterPixel = targetPixel;
        LastStormLightningTargetKind = StormLightningTargetKind.None.ToString();
        LastStormLightningLightningColor = strike.LightningColor;
        LastStormLightningDamageToPlayer = 0;
        LastStormLightningPathPointCount = worldPath.Length;
        LastStormLightningPathStart = worldPath.Length > 0 ? worldPath[0] : impactWorld;
        LastStormLightningPathEnd = worldPath.Length > 0 ? worldPath[^1] : impactWorld;
        LastStormLightningInLiquid = strike.InLiquid;
        LastStormLightningExpired = false;
        _weatherOverlay?.QueueRedraw();
        if (main.Network is { IsHosting: true })
            main.Network.BroadcastStormLightningVisuals();
        return true;
    }

    private void UpdateStormLightningStrikes(float dt)
    {
        if (dt > 0f)
            AdvanceStormLightningWindupParticles(dt);
        if (_stormLightningStrikes.Count == 0)
        {
            _stormLightningTickAccumulator = 0f;
            return;
        }
        if (dt <= 0f) return;
        _stormLightningTickAccumulator += dt * 60f;
        int steps = Mathf.FloorToInt(_stormLightningTickAccumulator);
        if (steps <= 0) return;
        _stormLightningTickAccumulator -= steps;
        bool removed = false;
        for (int i = _stormLightningStrikes.Count - 1; i >= 0; i--)
        {
            var strike = _stormLightningStrikes[i];
            bool alive = true;
            for (int step = 0; step < steps; step++)
            {
                if (!AdvanceStormLightningStrikeTick(strike))
                {
                    alive = false;
                    break;
                }
                strike.AgeTicks += 1f;
                if (strike.AgeTicks < strike.LifetimeTicks) continue;
                alive = false;
                break;
            }
            if (alive) continue;
            DestroyStormLightningLight(strike);
            _stormLightningStrikes.RemoveAt(i);
            removed = true;
        }
        if (removed)
        {
            LastStormLightningExpired = true;
            _weatherOverlay?.QueueRedraw();
        }
    }

    /// <summary>
    /// Vanilla Projectile.AI() AI_203 hooks for projectile 1091:
    /// AI_203_StormLightning target/movement + type-1091 bolt regeneration and Damage().
    /// Returns false when vanilla Kill() is requested (lost target).
    /// </summary>
    private bool AdvanceStormLightningStrikeTick(StormLightningStrike strike)
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return true;
        if (strike.VisualOnly)
        {
            EmitStormLightningAmbientEffects(strike, Mathf.FloorToInt(strike.AgeTicks) + 1);
            return true;
        }

        bool hadTarget = strike.TargetKind != StormLightningTargetKind.None;
        if (strike.TargetKind == StormLightningTargetKind.Entity &&
            !IsStormLightningEntityTargetValid(strike.TargetEntity, strike))
        {
            ClearStormLightningTarget(strike);
        }
        else if (strike.TargetKind == StormLightningTargetKind.Player &&
            !IsStormLightningPlayerTargetValid(strike.TargetPlayer, strike))
        {
            ClearStormLightningTarget(strike);
        }
        if (hadTarget && strike.TargetKind == StormLightningTargetKind.None)
            return false;

        if (strike.TargetKind == StormLightningTargetKind.None)
            AcquireStormLightningTarget(strike, main, terrain);

        if (strike.TargetKind != StormLightningTargetKind.None)
        {
            Vector3 targetCenter = strike.TargetKind == StormLightningTargetKind.Player
                ? strike.TargetPlayer!.GlobalPosition
                : StormLightningEntityCenter(strike.TargetEntity!);
            Vector2 targetPixel = StormLightningPixelFromWorld(terrain, targetCenter);
            strike.TargetPixel = targetPixel;
            Vector2 delta = targetPixel - strike.CenterPixel;
            float distance = delta.Length();
            if (distance > 0.0001f)
            {
                float move = Math.Min(distance, StormLightningMoveSpeedPixelsPerTick);
                strike.CenterPixel += delta / distance * move;
                StormLightningHomingMoves++;
            }
        }

        strike.CenterWorld = terrain.ToGlobal(new Vector3(
            strike.CenterPixel.X / 16f, -strike.CenterPixel.Y / 16f, strike.Z + 0.5f));
        var bolt = GenerateStormLightningBolt(strike.Seed, strike.CenterPixel, strike.Z, main);
        strike.LocalAI0 = 1;
        if (bolt.CollidedWithTile && bolt.Positions.Length > 0)
        {
            strike.LocalAI0 = 2;
            Vector2 end = bolt.Positions[^1];
            strike.CenterPixel = end;
            strike.CenterWorld = terrain.ToGlobal(new Vector3(end.X / 16f, -end.Y / 16f, strike.Z + 0.5f));
        }
        else
        {
            Vector2I centerCell = StormPixelToCell(strike.CenterPixel);
            if (GetStormLightningLiquidLevel(centerCell.X, centerCell.Y, strike.Z) > 0)
                strike.LocalAI0 = 3;
        }
        var worldPath = new Vector3[bolt.Positions.Length];
        for (int i = 0; i < bolt.Positions.Length; i++)
        {
            Vector2 p = bolt.Positions[i];
            worldPath[i] = terrain.ToGlobal(new Vector3(p.X / 16f, -p.Y / 16f, strike.Z + 0.5f));
        }
        strike.WorldPath = worldPath;
        strike.CollidedWithTile = bolt.CollidedWithTile;
        strike.InLiquid = strike.LocalAI0 == 3;
        strike.ImpactPixel = strike.CenterPixel;
        strike.ImpactWorld = strike.CenterWorld;
        strike.LightningColor = StormLightningCurrentColor;

        LastStormLightningCenterPixel = strike.CenterPixel;
        LastStormLightningTargetKind = strike.TargetKind.ToString();
        LastStormLightningLightningColor = strike.LightningColor;
        LastStormLightningPathPointCount = worldPath.Length;
        LastStormLightningPathStart = worldPath.Length > 0 ? worldPath[0] : strike.CenterWorld;
        LastStormLightningPathEnd = worldPath.Length > 0 ? worldPath[^1] : strike.CenterWorld;
        LastStormLightningImpactWorld = strike.CenterWorld;
        LastStormLightningInLiquid = strike.InLiquid;

        int nextAgeTicks = Mathf.FloorToInt(strike.AgeTicks) + 1;
        EmitStormLightningAmbientEffects(strike, nextAgeTicks);
        ApplyStormLightningHits(strike, main, terrain);
        Vector2I leafCell = StormPixelToCell(strike.CenterPixel);
        if (strike.LocalAI0 != 2 && IsStormLightningLeafyTreeTop(leafCell.X, leafCell.Y, strike.Z) &&
            main.Network is not { IsClient: true })
            SpawnStormLightningLeafBurst(strike, terrain, main);
        return true;
    }

    private void DestroyStormLightningLight(StormLightningStrike strike)
    {
        if (strike.LightNode != null && GodotObject.IsInstanceValid(strike.LightNode))
            strike.LightNode.QueueFree();
        strike.LightNode = null;
    }

    private void EmitStormLightningAmbientEffects(StormLightningStrike strike, int newAgeTicks)
    {
        var main = MainScene;
        var terrain = main?.Terrain;
        if (main == null || terrain == null) return;
        float ageNorm = Mathf.Clamp(newAgeTicks / (float)strike.LifetimeTicks, 0f, 1f);
        UpdateStormLightningLight(strike, ageNorm);
        if (newAgeTicks == StormLightningWindupSoundAgeTicks)
        {
            float volumeScale = Mathf.Lerp(0.4f, 1f, OutsideWeatherEffectIntensity);
            StormLightningWindupSoundCount++;
            LastStormLightningWindupVolumeScale = volumeScale;
            SoundManager.Instance?.PlayLegacyWithRoll(3, 34, strike.CenterWorld, volumeScale, 0f, -4f, null);
            for (int k = 0; k < 5; k++)
                SpawnStormLightningWindupParticleBurst(strike, terrain);
        }
        float num8 = Mathf.Clamp(ageNorm / 0.5f, 0f, 1f);
        if (StormLightningEffectRoll(ageNorm * 0.2f))
            SpawnStormLightningWindupParticleBurst(strike, terrain);
        for (int l = 0; l < 3; l++)
        {
            if (!StormLightningEffectNext4() || !StormLightningEffectRoll(num8 * num8 * 0.13f)) continue;
            SpawnStormLightningDust306(strike);
        }
        float num10 = Mathf.Clamp((ageNorm - 0.7f) / 0.3f, 0f, 1f);
        for (int m = -1; m <= 1; m += 2)
        {
            if (!StormLightningEffectNext4() || !StormLightningEffectRoll(num10 * 0.2f)) continue;
            SpawnStormLightningDust306(strike);
        }
        for (int n = 0; n < 2; n++)
        {
            if (!StormLightningEffectNext4() || !StormLightningEffectRoll(0.2f)) continue;
            SpawnStormLightningDust226(strike);
        }
    }

    private void UpdateStormLightningLight(StormLightningStrike strike, float ageNorm)
    {
        float num8 = Mathf.Clamp(ageNorm / 0.5f, 0f, 1f);
        float num9 = MathF.Sqrt(Math.Max(0f, 1f - (num8 - 1f) * (num8 - 1f))) * 0.3f;
        Color rgb = new(
            strike.LightningColor.R * num9,
            strike.LightningColor.G * num9,
            strike.LightningColor.B * num9,
            1f);
        LastStormLightningLightingColor = rgb;
        LastStormLightningLightEnergy = num9;
        StormLightningLightUpdates++;
        if (strike.LightNode == null || !GodotObject.IsInstanceValid(strike.LightNode))
        {
            strike.LightNode = new OmniLight3D
            {
                Name = $"StormLightningLight_{strike.Seed}",
                LightColor = strike.LightningColor,
                OmniRange = 12f,
                ShadowEnabled = false,
            };
            if (IsInsideTree()) AddChild(strike.LightNode);
        }
        strike.LightNode.GlobalPosition = strike.CenterWorld;
        strike.LightNode.LightColor = strike.LightningColor;
        strike.LightNode.LightEnergy = num9 * StormLightningLightEnergyScale;
    }

    private bool StormLightningEffectNext4() =>
        StormLightningEffectRollOverrideForTest >= 0f
            ? StormLightningEffectRollOverrideForTest <= 0.25f
            : GD.RandRange(0, 3) == 0;

    private bool StormLightningEffectRoll(float chance) =>
        StormLightningEffectRollOverrideForTest >= 0f
            ? StormLightningEffectRollOverrideForTest <= chance
            : GD.Randf() <= chance;

    private void SpawnStormLightningDust306(StormLightningStrike strike)
    {
        StormLightningDust306Spawned++;
        VanillaDustBurst.Spawn(this, strike.CenterWorld, 306, 1, 1f, 0.5f, 0.5f, 1.8f,
            "storm_lightning_dust", noGravity: true);
    }

    private void SpawnStormLightningDust226(StormLightningStrike strike)
    {
        StormLightningDust226Spawned++;
        // Vanilla DustID 226 + HackFrame(278): HackFrame(278) resolves to the Dust
        // atlas band/column of DustID 278 (column 78, band 2 with three subframes).
        VanillaDustBurst.Spawn(this, strike.CenterWorld, 278, 1, 1f, 0.5f, 0.5f, 0.9f,
            "storm_lightning_dust", noGravity: true);
    }

    private void SpawnStormLightningWindupParticleBurst(StormLightningStrike strike, Node3D terrain)
    {
        float num = GD.Randf() * Mathf.Tau;
        int num2 = GD.RandRange(1, 2);
        for (float num5 = 0f; num5 < 1f; num5 += 1f / num2)
        {
            int num6 = GD.RandRange(7, 10);
            float f = Mathf.Tau * num5 + num + (GD.Randf() * 2f - 1f) * 0.25f;
            float num7 = GD.Randf() * 3f + 0.1f;
            Vector2 vector = StormLightningRandomCircular(6f, 6f) * 0.7f;
            Vector2 velPx = new Vector2(MathF.Cos(f), MathF.Sin(f)) * num7 * new Vector2(1f, 0.5f);
            Vector2 pixel = strike.CenterPixel + vector;
            Vector3 world = terrain.ToGlobal(new Vector3(pixel.X / 16f, -pixel.Y / 16f, strike.Z + 0.5f));
            Vector3 worldVel = terrain.GlobalTransform.Basis *
                new Vector3(velPx.X / 16f, -velPx.Y / 16f, 0f) * 60f;
            if (GD.RandRange(0, 2) == 0)
            {
                world += worldVel * ((num6 - 1) / 60f);
                worldVel *= -0.5f;
            }
            int startFrame = GD.RandRange(0, StormLightningWindupFrames - 1);
            Color tint = new(strike.LightningColor.R, strike.LightningColor.G, strike.LightningColor.B, 1f);
            _stormLightningWindupParticles.Add(new StormLightningWindupParticle
            {
                WorldPosition = world,
                WorldVelocityPerSecond = worldVel,
                LifetimeTicks = num6,
                Frame = startFrame,
                FrameCounter = 0,
                Scale = 1f,
                Tint = tint,
            });
            _stormLightningWindupParticles.Add(new StormLightningWindupParticle
            {
                WorldPosition = world,
                WorldVelocityPerSecond = worldVel,
                LifetimeTicks = num6,
                Frame = startFrame,
                FrameCounter = 0,
                Scale = 0.5f,
                Tint = Colors.White,
                WhiteClone = true,
            });
            StormLightningWindupParticlesSpawned += 2;
        }
    }

    private void AdvanceStormLightningWindupParticles(float dt)
    {
        if (_stormLightningWindupParticles.Count == 0) return;
        float ticks = dt * 60f;
        bool changed = false;
        for (int i = _stormLightningWindupParticles.Count - 1; i >= 0; i--)
        {
            var particle = _stormLightningWindupParticles[i];
            particle.AgeTicks += ticks;
            particle.WorldPosition += particle.WorldVelocityPerSecond * dt;
            particle.Scale += 0.025f * ticks;
            int frameCounter = (int)(particle.AgeTicks / 2f);
            if (frameCounter > particle.FrameCounter)
            {
                particle.FrameCounter = frameCounter;
                particle.Frame = GD.RandRange(0, StormLightningWindupFrames - 1);
            }
            if (particle.IsAlive) continue;
            _stormLightningWindupParticles.RemoveAt(i);
            changed = true;
        }
        if (changed || _stormLightningWindupParticles.Count > 0)
            _weatherOverlay?.QueueRedraw();
    }

    private static Vector2 StormLightningRandomCircular(float halfWidth, float halfHeight)
    {
        float angle = GD.Randf() * Mathf.Tau;
        float radius = GD.Randf();
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) *
            new Vector2(halfWidth, halfHeight) * radius;
    }

    public bool IsStormLightningLeafyTreeTopForTest(int x, int y, int z) =>
        IsStormLightningLeafyTreeTop(x, y, z);

    public bool IsStormLightningFoliageCellForTest(int x, int y, int z) =>
        IsStormLightningFoliageCell(x, y, z);

    public float StormLightningExplosionHalfSizePixelsForTest => StormLightningExplosionHalfSizePixels;
    public float StormLightningLiquidRangePixelsForTest => StormLightningLiquidRangePixels;
    public float StormLightningHitInflatePixelsForTest => StormLightningHitInflatePixels;

    private bool IsStormLightningLeafyTreeTop(int x, int y, int z)
    {
        if (!IsStormLightningFoliageCell(x, y, z)) return false;
        var main = MainScene;
        if (main?.Persistence != null &&
            main.Persistence.TryGetVoxelFrame(new Vector3I(x, y, z), out int frameX, out int frameY))
        {
            // Vanilla WorldGen.IsTileALeafyTreeTop frame rules.
            int model = main.GetVoxelModel(new Vector3I(x, y, z));
            int tileId = model != 0 ? Blocks.TileId(Blocks.Id(model)) : 0;
            if (tileId == 323 && frameX >= 88) return true;
            return frameX == 22 && frameY >= 198 && frameY <= 242;
        }
        // Legacy/natural voxel foliage without persisted frame metadata: topmost canopy cell.
        if (IsStormLightningFoliageCell(x, y + 1, z) || IsStormSolidCell(x, y + 1, z))
            return false;
        int leafModel = main?.GetVoxelModel(new Vector3I(x, y, z)) ?? 0;
        int leafTileId = leafModel != 0 ? Blocks.TileId(Blocks.Id(leafModel)) : 0;
        int derivedFrameX = leafTileId == 323 ? 88 : 22;
        int derivedFrameY = derivedFrameX == 22 ? 200 : 0;
        main?.Persistence?.SetVoxelFrame(new Vector3I(x, y, z), derivedFrameX, derivedFrameY);
        return true;
    }

    private bool IsStormLightningFoliageCell(int x, int y, int z)
    {
        var main = MainScene;
        if (main == null || !StormLightningInBounds(x, y, z)) return false;
        int model = main.GetVoxelModel(new Vector3I(x, y, z));
        if (model == 0) return false;
        string id = Blocks.Id(model);
        if (Blocks.IsTreeFoliage(id)) return true;
        int tileId = Blocks.TileId(id);
        return tileId >= 0 && StormLightningLeafTiles.Contains(tileId);
    }

    private void SpawnStormLightningLeafBurst(StormLightningStrike strike, Node3D terrain, Main main)
    {
        int count = GD.RandRange(2, 5); // Main.rand.Next(2, 6)
        for (int k = 0; k < count; k++)
        {
            int type = 400 + GD.RandRange(0, 2);
            Vector2 velPx = StormLightningRandomCircular(5f, 3f);
            Vector3 velWorld = terrain.GlobalTransform.Basis *
                new Vector3(velPx.X / 16f, -velPx.Y / 16f, 0f) * 60f;
            var leaf = new StormLightningLeafProjectile
            {
                Name = $"StormLeaf{type}",
                OwnerPlayer = main.Player,
                Velocity = velWorld,
                Damage = StormLightningLeafDamage,
                Kind = DamageType.Ranged,
                PierceRemaining = StormLightningLeafPierce,
                LifeSeconds = StormLightningLeafLifetimeTicks / 60f,
                ApplyDamageVariance = true,
                SpriteName = $"Projectile_{type}",
                SpriteFrames = 1,
                SpriteFps = 1f,
                SpritePixelWorldSize = StormLightningPixelWorldSize,
                CollisionRadius = StormLightningLeafWidthPixels(type) * StormLightningPixelWorldSize * 0.5f,
                BoltColor = StrikeLeafColor(type),
            };
            main.AddChild(leaf);
            leaf.GlobalPosition = strike.CenterWorld;
            _stormLightningLeafProjectiles.Add(leaf);
            StormLightningLeafProjectilesSpawned++;
        }
    }

    private static int StormLightningLeafWidthPixels(int type) => type switch
    {
        400 => 14,
        401 => 12,
        _ => 6,
    };

    private static Color StrikeLeafColor(int type) => type switch
    {
        400 => new Color(0.36f, 0.55f, 0.28f),
        401 => new Color(0.48f, 0.62f, 0.30f),
        _ => new Color(0.64f, 0.66f, 0.32f),
    };

    private void PruneStormLightningLeafProjectiles()
    {
        for (int i = _stormLightningLeafProjectiles.Count - 1; i >= 0; i--)
        {
            var leaf = _stormLightningLeafProjectiles[i];
            if (leaf != null && GodotObject.IsInstanceValid(leaf) && !leaf.IsQueuedForDeletion()) continue;
            _stormLightningLeafProjectiles.RemoveAt(i);
        }
    }

    private static void ClearStormLightningTarget(StormLightningStrike strike)
    {
        strike.TargetKind = StormLightningTargetKind.None;
        strike.TargetEntity = null;
        strike.TargetPlayer = null;
    }

    private static bool IsStormLightningEntityTargetValid(Entity? entity, StormLightningStrike strike)
    {
        if (entity == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead ||
            entity.IsQueuedForDeletion() || entity.DamageImmune)
            return false;
        return StormLightningCenterDistancePixels(strike, StormLightningEntityCenter(entity))
            <= StormLightningTooFarPixels;
    }

    private static bool IsStormLightningPlayerTargetValid(Player? player, StormLightningStrike strike)
    {
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead)
            return false;
        return StormLightningCenterDistancePixels(strike, player.GlobalPosition)
            <= StormLightningTooFarPixels;
    }

    private void AcquireStormLightningTarget(StormLightningStrike strike, Main main, Node3D terrain)
    {
        Entity? bestEntity = null;
        float bestDistance = float.MaxValue;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, main.Player))
        {
            if (entity == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead ||
                entity.IsQueuedForDeletion() || entity.DamageImmune)
                continue;
            Vector3 center = StormLightningEntityCenter(entity);
            float surface = Math.Max(0f,
                StormLightningCenterDistancePixels(strike, center) -
                StormLightningBodyRadiusWorld(entity) / StormLightningPixelWorldSize);
            if (surface > StormLightningNpcTargetRadiusPixels || surface >= bestDistance) continue;
            bestEntity = entity;
            bestDistance = surface;
        }
        if (bestEntity != null)
        {
            strike.TargetKind = StormLightningTargetKind.Entity;
            strike.TargetEntity = bestEntity;
            strike.TargetPlayer = null;
            strike.TargetPixel = StormLightningPixelFromWorld(terrain, StormLightningEntityCenter(bestEntity));
            return;
        }

        var player = main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        float playerSurface = Math.Max(0f,
            StormLightningCenterDistancePixels(strike, player.GlobalPosition) -
            StormLightningBodyRadiusWorld(player) / StormLightningPixelWorldSize);
        if (playerSurface > StormLightningPlayerTargetRadius(main.WorldDifficulty)) return;
        int delay = StormLightningPlayerTargetDelay(main.WorldDifficulty);
        if (strike.PlayerTargetDelayTicks < delay)
        {
            strike.PlayerTargetDelayTicks++;
            return;
        }
        strike.TargetKind = StormLightningTargetKind.Player;
        strike.TargetPlayer = player;
        strike.TargetEntity = null;
        strike.TargetPixel = StormLightningPixelFromWorld(terrain, player.GlobalPosition);
    }

    private static Vector3 StormLightningEntityCenter(Entity entity) =>
        entity.GlobalPosition + Vector3.Up * 0.7f;

    private static Vector2 StormLightningPixelFromWorld(Node3D terrain, Vector3 world)
    {
        Vector3 local = terrain.ToLocal(world);
        return new Vector2(local.X * 16f, -local.Y * 16f);
    }

    private static float StormLightningCenterDistancePixels(StormLightningStrike strike, Vector3 world) =>
        strike.CenterWorld.DistanceTo(world) / StormLightningPixelWorldSize;

    private static float StormLightningBodyRadiusWorld(Node3D node)
    {
        CollisionShape3D? collider = node switch
        {
            Player player => player.BodyShape,
            Entity entity => entity.HitCollider,
            _ => null,
        };
        return collider?.Shape switch
        {
            CapsuleShape3D capsule => capsule.Radius,
            SphereShape3D sphere => sphere.Radius,
            BoxShape3D box => Mathf.Max(box.Size.X, box.Size.Z) * 0.5f,
            _ => 0.35f,
        };
    }

    private static bool StormLightningIsLegendary(string? difficulty) =>
        string.Equals(difficulty, "Legendary", StringComparison.OrdinalIgnoreCase);

    private static float StormLightningPlayerTargetRadius(string? difficulty) =>
        StormLightningIsLegendary(difficulty)
            ? StormLightningPlayerTargetRadiusLegendaryPixels
            : StormLightningPlayerTargetRadiusPixels;

    private static int StormLightningPlayerTargetDelay(string? difficulty) =>
        StormLightningIsLegendary(difficulty) ? 0 : StormLightningPlayerTargetDelayTicks;

    /// <summary>GameDifficultyData.LightningPlayerDamageScaling LinearCurve sampled by world difficulty.</summary>
    private static float StormLightningPlayerDamageScaling(string? difficulty) =>
        (difficulty ?? "Classic").Trim().ToLowerInvariant() switch
        {
            "journey" or "creative" => 0.04f,
            "classic" => 0.08f,
            "expert" => 0.16f,
            "master" => 0.24f,
            "legendary" => 0.4f,
            _ => 0.08f,
        };

    private void ApplyStormLightningHits(StormLightningStrike strike, Main main, Node3D terrain)
    {
        bool greenHeal = WorldPlan.MoreLightningWorld && WorldPlan.NoLightningWorld;
        var seen = new HashSet<ulong>();
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, main.Player))
        {
            if (entity == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead ||
                entity.IsQueuedForDeletion() || entity.DamageImmune)
                continue;
            if (!seen.Add(entity.GetInstanceId())) continue;
            if (!StormLightningTouchesNode(strike, terrain, entity, StormLightningEntityCenter(entity))) continue;
            if (greenHeal)
            {
                if (entity.Health == null) continue;
                int heal = (int)Math.Max(StormLightningBaseDamage, entity.Health.MaxHealth * 0.1f);
                heal = Math.Min(heal, Math.Max(0, entity.Health.MaxHealth - entity.Health.CurrentHealth));
                if (heal <= 0) continue;
                entity.Health.Heal(heal);
                StormLightningHealEvents++;
                continue;
            }
            if (entity.Health != null && entity.Health.IsInvincible) continue;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = entity.GlobalPosition - strike.CenterWorld;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.0001f ? kb.Normalized() : Vector3.Forward;
            entity.TakeDamage((int)StormLightningBaseDamage, kb, 0f, DamageType.Magic, false,
                rollDamageVariance: true, armorPenetration: 0,
                invincibilitySeconds: StormLightningNpcImmunitySeconds);
            int after = entity.Health?.CurrentHealth ?? 0;
            if (after < before || entity.Immortal)
            {
                StormLightningDamageEvents++;
                main.Network?.NotifyStormLightningEntityDamage(entity);
            }
        }

        ApplyStormLightningRemotePlayerHits(strike, terrain, main, greenHeal);

        var player = main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        if (!StormLightningTouchesNode(strike, terrain, player, player.GlobalPosition)) return;
        if (player.InvincibilityTimeRemaining > 0f) return;
        if (greenHeal)
        {
            int heal = Math.Min((int)StormLightningPlayerHeal, Math.Max(0, player.EffectiveMaxHealth - player.Health));
            if (heal > 0)
            {
                player.Health += heal;
                StormLightningHealEvents++;
            }
            LastStormLightningDamageToPlayer = 0;
            return;
        }
        float scaling = StormLightningPlayerDamageScaling(main.WorldDifficulty);
        int raw = Math.Max(1, (int)(StormLightningBaseDamage * scaling * 2f));
        int hpBefore = player.Health;
        Vector3 knockback = player.GlobalPosition.X >= strike.CenterWorld.X ? Vector3.Right : Vector3.Left;
        player.TakeDamage(raw, knockback, 0f, DamageType.Contact);
        int dealt = hpBefore - player.Health;
        if (dealt <= 0) return;
        StormLightningDamageEvents++;
        LastStormLightningDamageToPlayer = dealt;
    }

    private void ApplyStormLightningRemotePlayerHits(StormLightningStrike strike, Node3D terrain,
        Main main, bool greenHeal)
    {
        var network = main.Network;
        if (network == null || network.IsClient || main.Player == null) return;
        var avatars = network.GetRemotePlayerAvatarPositions();
        if (avatars.Count == 0) return;
        float scaling = StormLightningPlayerDamageScaling(main.WorldDifficulty);
        float raw = Math.Max(1, (int)(StormLightningBaseDamage * scaling * 2f));
        foreach (var (peerId, position) in avatars)
        {
            if (!StormLightningTouchesCenter(strike, terrain, position, 0.45f)) continue;
            Vector3 knockback = position.X >= strike.CenterWorld.X ? Vector3.Right : Vector3.Left;
            network.SendStormLightningRemoteHit(peerId, raw, knockback, greenHeal);
        }
    }

    /// <summary>Test hook: whether the active strike volume touches a world-space player center.</summary>
    public bool StormLightningTouchesWorldPointForTest(Vector3 worldCenter)
    {
        if (_stormLightningStrikes.Count == 0) return false;
        var terrain = MainScene?.Terrain;
        if (terrain == null) return false;
        foreach (var strike in _stormLightningStrikes)
            if (StormLightningTouchesCenter(strike, terrain, worldCenter, 0.45f)) return true;
        return false;
    }

    private bool StormLightningTouchesNode(StormLightningStrike strike, Node3D terrain,
        Node3D node, Vector3 centerWorld)
    {
        var (halfWidth, halfHeight) = StormLightningBodyHalfExtentsWorld(node);
        return StormLightningTouchesRect(strike, terrain, centerWorld, halfWidth, halfHeight);
    }

    private bool StormLightningTouchesCenter(StormLightningStrike strike, Node3D terrain,
        Vector3 centerWorld, float bodyRadius) =>
        StormLightningTouchesRect(strike, terrain, centerWorld, bodyRadius, bodyRadius);

    /// <summary>
    /// Vanilla Projectile.MultiPointHitbox(new Point(16,16), bolt.positions).Intersects:
    /// inflate target rect by (8,8) pixels, then any bolt position point inside the rect.
    /// 3D mapping uses local X/Y pixels around the target center plus a Z slab tolerance.
    /// </summary>
    private bool StormLightningTouchesRect(StormLightningStrike strike, Node3D terrain,
        Vector3 centerWorld, float halfWidthWorld, float halfHeightWorld)
    {
        Vector3 targetLocal = terrain.ToLocal(centerWorld);
        Vector2 targetPixel = new(targetLocal.X * 16f, -targetLocal.Y * 16f);
        float halfWpx = halfWidthWorld / StormLightningPixelWorldSize +
            StormLightningHitInflatePixels;
        float halfHpx = halfHeightWorld / StormLightningPixelWorldSize +
            StormLightningHitInflatePixels;
        bool zClose = Mathf.Abs(targetLocal.Z - (strike.Z + 0.5f)) <=
            halfWidthWorld / Constants.BlockSize + 0.5f;
        if (zClose)
        {
            foreach (var point in strike.WorldPath)
            {
                Vector3 local = terrain.ToLocal(point);
                Vector2 px = new(local.X * 16f, -local.Y * 16f);
                if (Mathf.Abs(px.X - targetPixel.X) <= halfWpx &&
                    Mathf.Abs(px.Y - targetPixel.Y) <= halfHpx)
                    return true;
            }
        }
        if (strike.LocalAI0 == 1)
        {
            Vector2 centerPixel = strike.CenterPixel;
            float explosionDepthCells =
                StormLightningExplosionHalfSizePixels * StormLightningPixelWorldSize / Constants.BlockSize;
            float targetDepthCells = halfWidthWorld / Constants.BlockSize;
            if (Mathf.Abs(targetPixel.X - centerPixel.X) <=
                    StormLightningExplosionHalfSizePixels + halfWidthWorld / StormLightningPixelWorldSize &&
                Mathf.Abs(targetPixel.Y - centerPixel.Y) <=
                    StormLightningExplosionHalfSizePixels + halfHeightWorld / StormLightningPixelWorldSize &&
                Mathf.Abs(targetLocal.Z - (strike.Z + 0.5f)) <= explosionDepthCells + targetDepthCells)
                return true;
        }
        if (strike.LocalAI0 == 3)
        {
            Vector3 centerLocal = terrain.ToLocal(strike.CenterWorld);
            float distPx = (targetLocal - centerLocal).Length() * 16f;
            if (distPx < StormLightningLiquidRangePixels)
            {
                var startCell = new Vector3I(
                    Mathf.FloorToInt(centerLocal.X), Mathf.FloorToInt(centerLocal.Y), strike.Z);
                var endCell = new Vector3I(
                    Mathf.FloorToInt(targetLocal.X), Mathf.FloorToInt(targetLocal.Y),
                    Mathf.FloorToInt(targetLocal.Z));
                if (StormLightningLineHitsLiquid3D(startCell, endCell))
                    return true;
            }
        }
        return false;
    }

    private static (float HalfWidth, float HalfHeight) StormLightningBodyHalfExtentsWorld(Node3D node)
    {
        CollisionShape3D? collider = node switch
        {
            Player player => player.BodyShape,
            Entity entity => entity.HitCollider,
            _ => null,
        };
        return collider?.Shape switch
        {
            CapsuleShape3D capsule => (capsule.Radius, capsule.Height * 0.5f),
            SphereShape3D sphere => (sphere.Radius, sphere.Radius),
            BoxShape3D box => (Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f),
            _ => (0.35f, 0.35f),
        };
    }

    /// <summary>True 3D voxel line liquid probe between strike center and target center.</summary>
    private bool StormLightningLineHitsLiquid3D(Vector3I a, Vector3I b)
    {
        int dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
        int steps = Math.Max(Math.Abs(dx), Math.Max(Math.Abs(dy), Math.Abs(dz)));
        if (steps == 0) return GetStormLightningLiquidLevel(a.X, a.Y, a.Z) > 0;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int x = (int)MathF.Round(a.X + dx * t);
            int y = (int)MathF.Round(a.Y + dy * t);
            int z = (int)MathF.Round(a.Z + dz * t);
            if (GetStormLightningLiquidLevel(x, y, z) > 0) return true;
        }
        return false;
    }

    public bool StormLightningLineHitsLiquid3DForTest(int ax, int ay, int az, int bx, int by, int bz) =>
        StormLightningLineHitsLiquid3D(new Vector3I(ax, ay, az), new Vector3I(bx, by, bz));

    private bool StormLightningLineHitsLiquid(int x0, int y0, int x1, int y1, int z)
    {
        bool hit = false;
        PlotStormTileLine(x0, y0, x1, y1, (x, y) =>
        {
            if (GetStormLightningLiquidLevel(x, y, z) == 0) return true;
            hit = true;
            return false;
        });
        return hit;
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
