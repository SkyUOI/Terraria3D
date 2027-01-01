using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Glowing 3D Terraria magic / sword-beam projectile (Wand of Sparking, Gem Staffs,
/// Water Bolt, Starfury, Terra Blade beam, Meowmere). Deals <see cref="DamageType.Magic"/>
/// or <see cref="DamageType.Melee"/> damage with optional piercing and light trail.
/// </summary>
public partial class MagicProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 16;
    /// <summary>Vanilla critical-strike flag; applied after defense by Entity.ReceiveDamage.</summary>
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    /// <summary>Roll Main.DamageVar ±15% at hit time (real player weapon attacks).</summary>
    public bool ApplyDamageVariance { get; set; }
    public int PierceRemaining { get; set; } = 1;
    public float GravityScale { get; set; } = 0f;
    /// <summary>Delay before gravity begins (vanilla Aerial Bane Projectile 710 waits 20 updates).</summary>
    public float GravityDelaySeconds { get; set; }
    public Color BoltColor { get; set; } = new(0.35f, 0.72f, 1.0f);
    public DamageType Kind { get; set; } = DamageType.Magic;
    public Player? OwnerPlayer { get; set; }
    /// <summary>Client-side visual mirror of a host trap projectile; never collides or deals damage.</summary>
    public bool NetworkVisualOnly { get; set; }
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    /// <summary>Horizontal sprite-sheet columns (1 = vertical strip, 14 = Sky Fracture strip).</summary>
    public int SpriteColumns { get; set; } = 1;
    public int SpriteRows { get; set; } = 1;
    /// <summary>Read multi-column sheets column-major (Projectile_1047 5x20 sheet).</summary>
    public bool SpriteColumnMajor { get; set; }
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 8f;
    public float LifeSeconds { get; set; } = 3.5f;
    public float RemainingLifeSeconds => Mathf.Max(0f, LifeSeconds - _age);
    public float HomingRange { get; set; }
    public float HomingSpeed { get; set; } = 15f;
    public float HomingTurn { get; set; } = 0.075f;
    public float RepeatHitCooldownSeconds { get; set; }
    /// <summary>Vanilla Projectile.usesLocalNPCImmunity: per projectile+target hit cooldown,
    /// allowing repeat hits without the target's global 0.66s i-frame blocking them.</summary>
    public bool UsesLocalNPCImmunity { get; set; }
    /// <summary>Vanilla Projectile.usesIDStaticNPCImmunity: shared cooldown per shooter/projectile type.</summary>
    public bool UsesStaticNPCImmunity { get; set; }
    public string ImmunityKey { get; set; } = "";
    public float LocalHitCooldownSeconds { get; set; }
    public float StaticHitCooldownSeconds { get; set; } = 0.5f;
    /// <summary>Player-guided projectile (Magic Missile / Rainbow Rod / Flamelash): steers toward
    /// the owner's current aim direction while alive (vanilla channeled projectile control).</summary>
    public bool GuidedByOwner { get; set; }
    public float GuidedSpeed { get; set; }
    public float GuidedTurnRate { get; set; } = 0.25f;
    public string SourceItemId { get; set; } = "";
    /// <summary>False for tag-proc children (e.g. Dark Harvest Projectile 916) so they cannot recursively trigger whip tag procs.</summary>
    public bool AppliesWhipTagOnHit { get; set; } = true;
    /// <summary>Vanilla localNPCImmunity[victim] = -1 exclusion for tag proc children (Dark Harvest 916). 0 = none.</summary>
    public ulong ExcludedTargetId { get; set; }
    /// <summary>Vanilla Projectile.cs 12535: projectile 916 emits BlackLightningHit particles on hit.</summary>
    public bool SpawnsBlackLightningHitParticles { get; set; }
    public int LastWhipTagBonusApplied { get; private set; }
    public bool LastWhipTagProcTriggered { get; private set; }
    /// <summary>Bee weapon spawn helper preconfigures stats; skip ApplyLegacySpecWeaponDefaults switch.</summary>
    public bool SkipLegacySpecDefaults { get; set; }
    public int LocalImmunityHits { get; private set; }
    public int StaticImmunityHits { get; private set; }
    public int GuidedSteeringTicks { get; private set; }
    public int RepeatHits { get; private set; }
    public bool LastHitBypassedGlobalIFrame { get; private set; }
    public int ArmorPenetration { get; set; }
    public float CollisionRadius { get; set; } = 0.55f;
    public float AirborneDamageMultiplier { get; set; } = 1f;
    public int SplitOnHitCount { get; set; }
    public int SplitDamage { get; set; }
    public float SplitSpreadRadians { get; set; } = Mathf.Pi / 2f;
    public float SplitSpeed { get; set; } = 11.25f;
    public string SplitSpriteName { get; set; } = "";
    public int SplitSpriteFrames { get; set; } = 1;
    public float SplitPixelWorldSize { get; set; } = 0.03125f;
    public float SplitGravityScale { get; set; }
    public float SplitLifeSeconds { get; set; } = 3.5f;
    /// <summary>Weather Pain (Projectile 969) solid-tile bounce: reflect axis * -0.75 like vanilla.</summary>
    // Optional sentry/blast trail + impact dust (Houndius Projectile_967).
    public Color TrailColor { get; set; } = Colors.Transparent;
    public float TrailIntervalSeconds { get; set; } = 0.04f;
    public int TrailDustParticlesSpawned { get; private set; }
    public int SplitShardsSpawned { get; private set; }
    public bool SpawnSoundPlayed { get; private set; }
    public bool IsAerialBaneShrapnel { get; private set; }
    /// <summary>Vanilla Projectile.arrow=true on legacy MagicProjectile arrows (Eventide 932, Aerial Bane 710).</summary>
    public bool TriggersPhantasmEcho { get; set; }
    /// <summary>Vanilla HarpyCharm/Seraph/Phoenix mark for MagicProjectile 710 arrows.</summary>
    public bool HarpyCharmed { get; private set; }
    public bool HarpyCharmConsumed { get; private set; }
    public bool PhoenixQuivered { get; private set; }
    public bool SeraphNecklaced { get; private set; }
    public int HarpyCharmItemId { get; private set; }
    /// <summary>Projectile 710 is the only MagicProjectile arrow with aiStyle1/arrow=true.</summary>
    public bool HarpyCharmEligible => SpriteName == "Projectile_710";
    public bool Finished => _finished;
    public int ImpactSoundCount { get; private set; }
    public int AirborneBonusHits { get; private set; }
    public int LastAppliedDamage { get; private set; }
    public int ImpactDustCount { get; set; }
    public Color ImpactDustColor { get; set; } = new(0.95f, 0.80f, 0.45f);
    public string ImpactSoundName { get; set; } = "";
    public string TerrainBounceSoundName { get; set; } = "";
    /// <summary>Bounce sound only plays when the pre-impact axis speed is at least this many px/tick (Rainbow Boulder: 5).</summary>
    public float TerrainBounceSoundMinSpeedPx { get; set; }
    public int TerrainBounceSoundCount { get; private set; }
    /// <summary>Rainbow Boulder smart bounce: on terrain impact redirect toward enemy, else treasure, else player.</summary>
    public bool RainbowBoulderSmartBounce { get; set; }
    public float SmartBounceEnemyRange { get; set; } = 24f;
    public float SmartBounceTreasureRange { get; set; } = 24f;
    public float SmartBouncePlayerRange { get; set; } = 93.75f;
    public int SmartBounceCount { get; private set; }
    public string LastSmartBounceTarget { get; private set; } = string.Empty;
    /// <summary>Vanilla playArea half extents: 1920x1080 px at 0.03125 world units/px.</summary>
    public float SmartBounceViewHalfWidth { get; set; } = 30f;
    public float SmartBounceViewHalfHeight { get; set; } = 16.875f;
    /// <summary>Vanilla AI_025 checks offscreen smart bounce every 4 ticks (4/60 s).</summary>
    public float SmartBounceCheckIntervalSeconds { get; set; } = 4f / 60f;
    /// <summary>Vanilla MaxWorldViewSize 1920x1080 px = 120x67.5 tiles = 60x34 voxel half extents.</summary>
    public int SmartBounceOreScanRadiusXZ { get; set; } = 60;
    public int SmartBounceOreScanRadiusY { get; set; } = 34;
    public int SmartBouncePeriodicCount { get; private set; }
    /// <summary>Deterministic roll hook for AI_025's 1/180 per-tick random smart bounce; -1 uses GD.RandRange.</summary>
    public int SmartBounceRandomRollForTest { get; set; } = -1;
    public int SmartBounceRandomPeriodicCount { get; private set; }
    public string LastTreasureOreBlockId { get; private set; } = string.Empty;
    /// <summary>Vanilla GetTreasureCoords Rectangle.Inflate(-40,-40) world-edge inset.</summary>
    public const int SmartBounceWorldEdgeInsetTiles = 40;
    /// <summary>
    /// Scale vanilla tile-space inset into compressed 3D voxels using the same project
    /// compression as ocean bands/FishingLoot (width 360 voxels vs 4200 tiles at Medium)
    /// and TerrariaSkyBackdrop (maxTilesY / vertical voxel span).
    /// </summary>
    public static int ScaleVanillaTilesToVoxels(int tiles, float voxelsPerTile) =>
        Math.Max(1, Mathf.RoundToInt(tiles * voxelsPerTile));
    public static int ComputeWorldEdgeInsetXZVoxels() =>
        ScaleVanillaTilesToVoxels(SmartBounceWorldEdgeInsetTiles,
            WorldPlan.MacroHalfX * 2f / WorldPlan.VanillaOceanMapWidthTiles);
    public static int ComputeWorldEdgeInsetYVoxels()
    {
        float maxTilesY = WorldPlan.WorldSize switch
        {
            "Small" => 1200f,
            "Large" => 2400f,
            _ => 1800f,
        };
        float verticalSpan = Math.Max(1f, WorldPlan.SkyCeilingY - WorldPlan.MinWorldY);
        return ScaleVanillaTilesToVoxels(SmartBounceWorldEdgeInsetTiles, verticalSpan / maxTilesY);
    }
    public int OreScanWorldEdgeInsetXZ => ComputeWorldEdgeInsetXZVoxels();
    public int OreScanWorldEdgeInsetY => ComputeWorldEdgeInsetYVoxels();
    public float TreasureOreScanCacheSeconds { get; set; } = 0.5f;
    public int TreasureOreScanCount { get; private set; }
    public int TreasureOreIncrementalUpdateCount { get; private set; }
    public int TreasureOreResidentSelectionCount { get; private set; }
    public int TreasureOreResidentOreCount => _oreResidentOres.Count;
    public Vector3I OreScanBoundsMin { get; private set; }
    public Vector3I OreScanBoundsMax { get; private set; }
    private float _smartBounceCheckTimer;
    private double _smartBounceRandomTickCarry;
    private bool _oreScanCacheValid;
    private Vector3I _oreScanCacheCenter;
    private int _oreScanCacheRadiusXZ;
    private int _oreScanCacheRadiusY;
    private Vector3 _oreScanCacheProjectilePosition;
    private Vector3 _oreScanCacheTarget;
    private string _oreScanCacheBlock = string.Empty;
    private ulong _oreScanCacheStampMs;
    private ulong _oreScanCacheTerrainVersion;
    private readonly Dictionary<Vector3I, (int Model, int Priority)> _oreResidentOres = new();
    private readonly List<(Vector3I Cell, int Model)> _oreChangeScratch = new();
    private bool _oreResidentValid;
    private Vector3I _oreResidentCenter;
    private int _oreResidentRadiusXZ;
    private int _oreResidentRadiusY;
    private Vector3I _oreResidentBoundsMin;
    private Vector3I _oreResidentBoundsMax;
    private ulong _oreResidentTerrainVersion;
    public string DustGroupName { get; set; } = "deerclops_dust";
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new();
    private float _trailTimer;
    public bool BounceOnTerrain { get; set; }
    /// <summary>Kill (or explode) on solid voxel terrain when no bounce remains.</summary>
    public bool DieOnTerrain { get; set; }
    /// <summary>Sticky Grenade (Projectile 397): stop on terrain contact and keep the fuse burning.</summary>
    public bool StickOnTerrain { get; set; }
    public bool StuckOnTerrain => _stuckOnTerrain;
    private bool _stuckOnTerrain;
    /// <summary>Horizontal drag per 60 Hz tick while resting on terrain during a bounce contact.</summary>
    public float TerrainGroundFrictionPerTick { get; set; } = 1f;
    /// <summary>Bombs/grenades only damage via their fuse explosion, not entity contact.</summary>
    public bool IgnoreEntityHits { get; set; }
    /// <summary>Queen Spider egg (Projectile 378): dies on hostile contact without dealing damage.</summary>
    public bool KillOnEntityContact { get; set; }
    /// <summary>Shadowflame Knife (Projectile 497): reflect velocity * -0.9 on entity hit.</summary>
    public bool ReflectOnEntityHit { get; set; }
    public float EntityHitVelocityScale { get; set; } = 0.9f;
    /// <summary>Reset the gravity delay ramp on entity hit (vanilla ai[0] = 25).</summary>
    public bool ResetGravityDelayOnEntityHit { get; set; }
    public float EntityHitGravityDelayTicks { get; set; } = 25f;
    private float _gravityDelayStartAge;
    /// <summary>Bone Javelin (Projectile 598 AI_113): stick into a struck entity for a duration.</summary>
    public bool AttachOnHit { get; set; }
    public float AttachDurationSeconds { get; set; } = 15f;
    public float AttachDamagePerSecond { get; set; }
    public int AttachMaxPerTarget { get; set; } = 6;
    public string AttachDebuffId { get; set; } = "";
    public float AttachDebuffSeconds { get; set; } = 15f;
    public bool IsAttached => _attachedTarget != null &&
        GodotObject.IsInstanceValid(_attachedTarget) && !_attachedTarget.IsDead;
    public float AttachedElapsedSeconds => _attachedElapsed;
    public int AttachedTotalDamage { get; private set; }
    public int AttachOrder => _attachOrder;
    private Entity? _attachedTarget;
    private Vector3 _attachedOffset;
    private float _attachedElapsed;
    private float _attachedDamageAccumulator;
    private int _attachOrder;
    private static int _nextAttachOrder;
    /// <summary>Maximum successful terrain bounces; -1 is unlimited (legacy Weather Pain behavior).</summary>
    public int MaxTerrainBounces { get; set; } = -1;
    public float TerrainBounceDamping { get; set; } = 0.75f;
    public bool TerrainBounceConsumesPierce { get; set; }
    /// <summary>Minimum terrain impact speed in px/tick before a bounce/finish is triggered.</summary>
    public float TerrainBounceMinSpeedPx { get; set; } = 1f;
    /// <summary>When true, sub-threshold floor contacts settle to zero without bounce sound/counter/dust (AI_025 boulders).</summary>
    public bool TerrainBounceStrictThreshold { get; set; }
    /// <summary>Kill on horizontal (X/Z) terrain collision instead of bouncing (AI_025 boulders).</summary>
    public bool KillOnSideTerrainHit { get; set; }
    /// <summary>Vanilla AI_025 rolling boulder horizontal acceleration in px/tick² (0 disables).</summary>
    public float HorizontalRollAccelerationPx { get; set; }
    public float HorizontalRollMaxSpeedPx { get; set; }
    public float HorizontalRollMaxYVelocityPx { get; set; } = 6f;
    /// <summary>Knockback passed to damage targets (vanilla projectile.knockBack).</summary>
    public float Knockback { get; set; } = 4.5f;
    /// <summary>Optional vanilla Dust ID spawned when this projectile finishes.</summary>
    public int FinishDustId { get; set; } = -1;
    public int FinishDustCount { get; set; }
    public string FinishSoundName { get; set; } = "";
    public string FinishDropItemId { get; set; } = "";
    /// <summary>Horizontal velocity drag applied per 60 Hz tick after <see cref="GravityDelaySeconds"/> (thrown potions use 0.98 after 15 ticks).</summary>
    public float AirDragPerTick { get; set; } = 1f;
    public float MaxFallSpeed { get; set; }

    // ── Vanilla magic weapon kinematic/status extensions ────────────────
    public float InitialScale { get; set; } = 1f;
    public float CurrentScale { get; private set; } = 1f;
    public int AgeTicks { get; private set; }
    public float AccelerationStartTicks { get; set; }
    public float AccelerationEndTicks { get; set; }
    public float AccelerationPerTick { get; set; } = 1f;
    public float DecelerationStartTicks { get; set; }
    public float DecelerationPerTick { get; set; } = 1f;
    /// <summary>Magical Harp aiStyle 21 linear speed loss per 60 Hz tick (world units/sec).</summary>
    public float LinearDecelerationPerTick { get; set; }
    /// <summary>Minimum speed maintained by linear deceleration (Magical Harp target speed).</summary>
    public float LinearDecelerationFloor { get; set; }
    /// <summary>Kill once speed falls below this world-units/sec threshold (0 disables).</summary>
    public float KillSpeed { get; set; }
    public float SpinRadiansPerTick { get; set; }
    public float SpinRadians { get; private set; }
    public float ShrinkAfterTicks { get; set; }
    public float ShrinkPerTick { get; set; }

    public float SwirlAmplitude { get; set; }
    public float SwirlPeriodTicks { get; set; } = 20f;
    public float SwirlPhase { get; set; }
    public float SwirlOffset { get; private set; }

    public float CurveAccelerationMin { get; set; }
    public float CurveAccelerationMax { get; set; }
    public float CurveGrowthPerTick { get; set; } = 1.05f;
    public float CurveSpeedCap { get; set; }
    public float CurveAccelerationMagnitude { get; private set; }
    private Vector3 _curveAcceleration;

    public string HitBuffId { get; set; } = "";
    public float HitBuffSeconds { get; set; }
    public float HitBuffSecondsMax { get; set; }
    public float HitBuffChance { get; set; } = 1f;
    public string LastAppliedBuffId { get; private set; } = "";

    public bool ExplodeOnDeath { get; set; }
    public float ExplosionRadius { get; set; }
    public float ExplosionKnockback { get; set; } = 4.5f;
    public int ExplosionDamage { get; set; }
    public Color ExplosionColor { get; set; } = new(1f, 0.55f, 0.2f);
    public string ExplosionBuffId { get; set; } = "";
    public float ExplosionBuffSeconds { get; set; }
    public float ExplosionBuffSecondsMax { get; set; }
    public bool HasExploded { get; private set; }
    public int ExplosionHits { get; private set; }
    public int ExplosionsTriggered { get; private set; }
    public int InfernoFieldsSpawned { get; private set; }
    public int StaticSpriteFrame { get; private set; } = -1;
    public int SkyFractureBurstDustParticlesSpawned { get; private set; }
    public int FirstUpdateSoundCount { get; private set; }
    private bool _skyFractureFirstUpdateApplied;
    public int ToxicCloudsSpawned { get; private set; }
    private bool _toxicCloudsSpawned;

    private Vector3 _swirlBaseVelocity;
    private Vector3 _swirlPerp;
    private float _swirlClock;
    private bool _swirlInitialized;
    private bool _finished;
    private float _ageTicksExact;
    private RandomNumberGenerator? _rng;
    /// <summary>When non-empty, the projectile bursts as a thrown Love/Stink potion and applies this status to players/entities in radius.</summary>
    public string ShatterStatusBuffId { get; set; } = "";
    public bool ShatterOnTerrain { get; set; }
    public float ShatterRadius { get; set; } = 2.5f;
    public float ShatterDuration { get; set; } = 30f;
    public bool StatusPotionShattered => _statusPotionShattered;
    public int StatusPotionBursts { get; private set; }
    private bool _statusPotionShattered;
    public int TerrainBounceCount { get; private set; }
    public Vector3 LastTerrainBounceNormal { get; private set; }
    public bool HasWindLoop => _windLoopHandle > 0 &&
        SoundManager.IsTrackedSoundActiveStatic(_windLoopHandle);
    public bool WindLoopActive => _windLoopHandle > 0 &&
        SoundManager.IsTrackedSoundPlayingStatic(_windLoopHandle);
    private int _windLoopHandle = -1;

    // On-hit child projectiles (Horseman's Blade pumpkins 321, North Pole snowflakes 344, etc.).
    public int SpawnOnHitCount { get; set; }
    public string SpawnOnHitSprite { get; set; } = "";
    public int SpawnOnHitFrames { get; set; } = 1;
    public float SpawnOnHitPixel { get; set; } = 0.032f;
    public float SpawnOnHitFps { get; set; } = 10f;
    public int SpawnOnHitDamage { get; set; }
    public DamageType SpawnOnHitKind { get; set; } = DamageType.Melee;
    public float SpawnOnHitSpeed { get; set; } = 8f;
    public float SpawnOnHitGravity { get; set; }
    public float SpawnOnHitLife { get; set; } = 3.5f;
    public int SpawnOnHitPierce { get; set; } = 1;
    public float SpawnOnHitHomingRange { get; set; }
    public float SpawnOnHitHomingSpeed { get; set; } = 15f;
    public float SpawnOnHitHomingTurn { get; set; } = 0.08f;
    public float SpawnOnHitCollisionRadius { get; set; } = 0.55f;
    public bool SpawnOnHitAroundOwner { get; set; }
    public float SpawnOnHitOwnerRadius { get; set; } = 3.5f;
    public float SpawnOnHitSpreadRadians { get; set; } = 0.5f;

    // Periodic side-projectiles (Christmas Tree Sword OrnamentStar 907 fires Projectile 335 shards).
    public string PeriodicChildSprite { get; set; } = "";
    public int PeriodicChildFrames { get; set; } = 1;
    public float PeriodicChildPixel { get; set; } = 0.032f;
    public float PeriodicChildInterval { get; set; } = 10f / 60f;
    public int PeriodicChildDamage { get; set; }
    public float PeriodicChildSpeed { get; set; } = 8f;
    public float PeriodicChildGravity { get; set; } = 0.5f;
    public float PeriodicChildLife { get; set; } = 2.5f;
    public float PeriodicChildMaxAge { get; set; } = 50f / 60f;
    public float PeriodicChildSideAngle { get; set; } = Mathf.Pi / 2f;

    private float _age;
    private int _harpyCharmTrailTick;
    private readonly HashSet<ulong> _hitIds = new();
    private float _periodicSpawnTimer;
    private int _periodicIndex;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("magic_projectile");
        _periodicSpawnTimer = PeriodicChildInterval;
        CurrentScale = InitialScale > 0f ? InitialScale : 1f;
        if (!Mathf.IsEqualApprox(CurrentScale, 1f))
            Scale = Vector3.One * CurrentScale;
        _ageTicksExact = 0f;
        if (SwirlAmplitude > 0f && SwirlPeriodTicks > 0f && Velocity.LengthSquared() > 0.0001f)
        {
            _swirlBaseVelocity = Velocity;
            Vector3 dir = Velocity.Normalized();
            Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
            _swirlPerp = dir.Cross(up).Normalized();
            if (_swirlPerp.LengthSquared() < 0.0001f) _swirlPerp = Vector3.Right;
            _swirlClock = SwirlPhase;
            _swirlInitialized = true;
        }
        if (CurveAccelerationMax > 0f && Velocity.LengthSquared() > 0.0001f)
        {
            _rng = new RandomNumberGenerator { Seed = (ulong)(GetInstanceId() ^ 0x9E3779B97F4A7C15UL) };
            Vector3 dir = Velocity.Normalized();
            Vector3 side = dir.Cross(Vector3.Up);
            if (side.LengthSquared() < 0.001f) side = Vector3.Right;
            side = side.Normalized();
            float angle = _rng.RandfRange(0f, Mathf.Tau);
            Vector3 perp = side.Rotated(dir, angle);
            float magnitudePx = _rng.RandfRange(CurveAccelerationMin, Mathf.Max(CurveAccelerationMin, CurveAccelerationMax));
            _curveAcceleration = perp * magnitudePx * 112.5f; // px/tick^2 -> world/s^2
            CurveAccelerationMagnitude = _curveAcceleration.Length();
        }

        // COM-22 authentic Flying Dragon / Aerial Bane presentation and tuning.
        if (SpriteName == "Projectile_684")
        {
            // Vanilla Projectile 684: timeLeft = 60 ticks (1.0 s), piercing 5, white arc dust.
            LifeSeconds = Mathf.Min(LifeSeconds, 1.0f);
            CollisionRadius = Mathf.Max(CollisionRadius, 0.95f);
            if (TrailColor.A <= 0f)
                TrailColor = new Color(1f, 0.86f, 0.9f, 0.9f);
            TrailIntervalSeconds = 0.08f;
            SoundManager.PlayTrackedSoundIdStyle("DD2_SonicBoomBladeSlash");
            SpawnSoundPlayed = true;
        }
        else if (SpriteName == "Projectile_710")
        {
            // Vanilla Projectile 710: extraUpdates arrow; gravity after 20 updates.
            if (GravityDelaySeconds <= 0f && GravityScale > 0f)
                GravityDelaySeconds = 0.17f;
            if (TrailColor.A <= 0f)
                TrailColor = new Color(1f, 0.68f, 0.32f, 0.85f);
            TrailIntervalSeconds = 0.12f;
            if (ImpactDustCount <= 0)
            {
                ImpactDustCount = 10;
                ImpactDustColor = new Color(1f, 0.62f, 0.28f);
                ImpactSoundName = "Item_14";
            }
        }

        ApplyLegacySpecWeaponDefaults();

        if (!string.IsNullOrEmpty(SpriteName))
        {
            int totalFrames = Mathf.Max(1, SpriteFrames);
            int columns = Mathf.Max(1, SpriteColumns);
            int rows = SpriteRows > 0 ? SpriteRows : totalFrames;
            if (columns == 1 && rows == 1 && totalFrames > 1)
                rows = totalFrames;
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, totalFrames, columns, rows, SpriteColumnMajor);
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, totalFrames);
                bool staticSkyFracture = SpriteName == "Projectile_660";
                int idleFrame = staticSkyFracture ? GD.RandRange(0, count - 1) : 0;
                if (staticSkyFracture) StaticSpriteFrame = idleFrame;
                AddChild(new Hd2dSprite
                {
                    Name = "ProjectileSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    SheetColumns = columns,
                    SheetRows = rows,
                    ColumnMajorFrames = SpriteColumnMajor,
                    IdleFrame = idleFrame,
                    WalkStartFrame = 0,
                    WalkFrameCount = staticSkyFracture ? 0 : (count > 1 ? count : 0),
                    AnimationFps = SpriteFps,
                    PixelWorldSize = SpritePixelWorldSize,
                    BottomOffsetY = -frames[0].Height * SpritePixelWorldSize * 0.5f,
                    AlwaysAnimate = !staticSkyFracture && count > 1,
                });
            }
        }
        if (GetChildCount() == 0 && SourceItemId != "InfernoFork")
        {
            var mesh = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 2.6f,
                    Roughness = 0.2f,
                },
            };
            AddChild(mesh);
        }

        AddChild(new OmniLight3D
        {
            LightColor = BoltColor,
            LightEnergy = 2.0f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        });
        if (SpriteName == "Projectile_969")
        {
            BounceOnTerrain = true;
            // Vanilla AI_177: PlayTrackedSound(SoundID.DD2_BookStaffTwisterLoop)
            // and then update the ActiveSound handle position/volume per tick.
            _windLoopHandle = SoundManager.PlayTrackedSoundIdStyleHandle(
                "DD2_BookStaffTwisterLoop", GlobalPosition);
        }
    }

    private void UpdateWeatherPainWindSound()
    {
        if (SpriteName != "Projectile_969" || _windLoopHandle <= 0) return;
        if (!SoundManager.IsTrackedSoundActiveStatic(_windLoopHandle)) return;
        // Vanilla ai[1] > 555 fades volume 1 -> 0 over 15 ticks (kills at >= 570).
        var soundManager = SoundManager.Instance;
        if (soundManager == null || !GodotObject.IsInstanceValid(soundManager)) return;
        float volume = 1f - Math.Max(_ageTicksExact - 555f, 0f) / 15f;
        soundManager.SetTrackedSoundPosition(_windLoopHandle, GlobalPosition);
        soundManager.SetTrackedSoundVolumeScale(
            _windLoopHandle, Mathf.Clamp(volume, 0f, 1f));
    }

    /// <summary>
    /// Vanilla 1.4.6.2 tuning for magic weapons that Player.cs already dispatches through
    /// MagicWeaponSpec but whose projectile data (sprite/bounces/homing/pierce) was missing.
    /// </summary>
    private void ApplyLegacySpecWeaponDefaults()
    {
        if (!SkipLegacySpecDefaults)
            switch (SourceItemId)
            {
                case "WaterBolt":
                    // Item 165 shoots Projectile 27 (aiStyle 8): speed 4.5 px/tick, timeLeft 1800,
                    // penetrate 10, 5 tile bounces, gravity 0.2 px/tick^2 after 20 ticks.
                    SpriteName = "Projectile_27";
                    SpriteFrames = 1;
                    SpriteColumns = 1;
                    SpriteRows = 1;
                    SpritePixelWorldSize = 0.04f;
                    SpriteFps = 10f;
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (4.5f * (0.5f / 16f) * 60f);
                    PierceRemaining = 10;
                    LifeSeconds = 30f;
                    CollisionRadius = 0.45f;
                    GravityScale = 0.2f * (0.5f / 16f) * 3600f / 9.8f;
                    GravityDelaySeconds = 20f / 60f;
                    BounceOnTerrain = true;
                    MaxTerrainBounces = 5;
                    TerrainBounceDamping = 1f;
                    DieOnTerrain = true;
                    break;
                case "BeeGun":
                    // Item 1121 shoots Projectile 181 (aiStyle 36): penetrate 3, timeLeft 600,
                    // homing at 6 px/tick within 800 px, shared static immunity 10 ticks.
                    SpriteName = "Projectile_181";
                    SpriteFrames = 4;
                    SpriteColumns = 1;
                    SpriteRows = 4;
                    SpritePixelWorldSize = 0.04f;
                    SpriteFps = 14f;
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (6f * (0.5f / 16f) * 60f);
                    PierceRemaining = 3;
                    LifeSeconds = 10f;
                    CollisionRadius = 0.4f;
                    HomingRange = 800f * (0.5f / 16f);
                    HomingSpeed = 6f * (0.5f / 16f) * 60f;
                    HomingTurn = 0.10f;
                    UsesStaticNPCImmunity = true;
                    ImmunityKey = "Projectile_181";
                    StaticHitCooldownSeconds = 10f / 60f;
                    DieOnTerrain = true;
                    break;
                case "LeafBlower":
                    // Item 1178 shoots Projectile 206 (aiStyle 40): speed 15 px/tick, penetrate 1,
                    // timeLeft 360 (6s), 5-frame leaf sprite.
                    SpriteName = "Projectile_206";
                    SpriteFrames = 5;
                    SpriteColumns = 1;
                    SpriteRows = 5;
                    SpritePixelWorldSize = 0.032f;
                    SpriteFps = 16f;
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (15f * (0.5f / 16f) * 60f);
                    PierceRemaining = 1;
                    LifeSeconds = 6f;
                    CollisionRadius = 0.4f;
                    DieOnTerrain = true;
                    break;
                case "WandOfSparking":
                    // Item 3069 shoots Projectile 954: magic spark, speed 7 px/tick, penetrate 2.
                    SpriteName = "Projectile_954";
                    SpriteFrames = 1;
                    SpriteColumns = 1;
                    SpriteRows = 1;
                    SpritePixelWorldSize = 0.03f;
                    SpriteFps = 10f;
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (7f * (0.5f / 16f) * 60f);
                    PierceRemaining = 2;
                    LifeSeconds = 60f;
                    CollisionRadius = 0.4f;
                    DieOnTerrain = true;
                    break;
                case "BubbleGun":
                    // Item 2623 shoots Projectile 410 (aiStyle 72): speed 15 px/tick,
                    // liquid drag 0.96/tick, timeLeft 100 ticks, penetrate 1.
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (15f * (0.5f / 16f) * 60f);
                    AirDragPerTick = 0.96f;
                    LifeSeconds = 100f / 60f;
                    PierceRemaining = 1;
                    CollisionRadius = 0.45f;
                    DieOnTerrain = true;
                    break;
                case "BookStaff":
                    // Item 3852 shoots Projectile 712: speed 11 px/tick with extraUpdates 1,
                    // timeLeft 600 updates (5s), penetrate 1, 8-frame sprite.
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (11f * 2f * (0.5f / 16f) * 60f);
                    LifeSeconds = 5f;
                    PierceRemaining = 1;
                    CollisionRadius = 0.45f;
                    DieOnTerrain = true;
                    break;
                case "RazorbladeTyphoon":
                    // Item 2622 shoots Projectile 409: penetrate -1, timeLeft 300 with
                    // extraUpdates 2 (1.667s), unlimited tile bounces at full speed.
                    PierceRemaining = int.MaxValue;
                    LifeSeconds = 300f / (3f * 60f);
                    BounceOnTerrain = true;
                    MaxTerrainBounces = -1;
                    TerrainBounceDamping = 1f;
                    DieOnTerrain = true;
                    CollisionRadius = 0.75f;
                    break;
                case "WaspGun":
                    // Item 1155 shoots Projectile 189 (aiStyle 36): penetrate 3, timeLeft 600,
                    // homing at 9 px/tick, armor penetration 10, static immunity 10 ticks.
                    SpriteName = "Projectile_189";
                    SpriteFrames = 4;
                    SpriteColumns = 1;
                    SpriteRows = 4;
                    SpritePixelWorldSize = 0.04f;
                    SpriteFps = 14f;
                    if (Velocity.LengthSquared() > 0.0001f)
                        Velocity = Velocity.Normalized() * (9f * (0.5f / 16f) * 60f);
                    PierceRemaining = 3;
                    LifeSeconds = 10f;
                    CollisionRadius = 0.4f;
                    ArmorPenetration = 10;
                    HomingRange = 800f * (0.5f / 16f);
                    HomingSpeed = 9f * (0.5f / 16f) * 60f;
                    HomingTurn = 0.14f;
                    UsesStaticNPCImmunity = true;
                    ImmunityKey = "Projectile_189";
                    StaticHitCooldownSeconds = 10f / 60f;
                    DieOnTerrain = true;
                    break;
            }
        if (!NetworkVisualOnly && OwnerPlayer != null && OwnerPlayer.MainScene?.Network is { SessionActive: true } net &&
            ReferenceEquals(OwnerPlayer, OwnerPlayer.MainScene.Player) && GetTree() != null)
            net.NotifyLocalPlayerProjectile(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        _age += dt;
        _ageTicksExact += dt * 60f;
        AgeTicks = (int)_ageTicksExact;
        if (!_skyFractureFirstUpdateApplied && SpriteName == "Projectile_660")
        {
            _skyFractureFirstUpdateApplied = true;
            ApplySkyFractureFirstUpdate();
        }
        UpdateWeatherPainWindSound();
        if (_attachedTarget != null)
        {
            UpdateAttachedProjectile(dt);
            return;
        }
        if (_age >= LifeSeconds)
        {
            FinishProjectile();
            return;
        }
        // Sticky Grenade (Projectile 397): after sticking to a wall/floor, the fuse
        // continues to tick while gravity/movement are frozen until the explosion.
        if (_stuckOnTerrain)
            return;
        if (NetworkVisualOnly)
        {
            if (_age - _gravityDelayStartAge >= GravityDelaySeconds && GravityScale > 0f)
                Velocity += Vector3.Down * (9.8f * GravityScale * dt);
            GlobalPosition += Velocity * dt;
            return;
        }

        if (HarpyCharmEligible && OwnerPlayer != null &&
            GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.TryApplyHarpyCharmProc();

        AdvanceRainbowBoulderPeriodicSmartBounce(dt);
        AdvanceRainbowBoulderRandomSmartBounce(dt * 60f);

        // Crystal Storm (Projectile 94): scale shrinks 0.05/tick after 130 ticks and dies at 0.2.
        if (ShrinkAfterTicks > 0f && ShrinkPerTick > 0f && _ageTicksExact >= ShrinkAfterTicks)
        {
            CurrentScale = Mathf.Max(0.05f, CurrentScale - ShrinkPerTick * dt * 60f);
            Scale = Vector3.One * CurrentScale;
            if (CurrentScale <= 0.2001f)
            {
                FinishProjectile();
                return;
            }
        }

        // Demon Scythe (Projectile 45 aiStyle 18): x1.06/tick after 30 ticks up to tick 100.
        if (AccelerationPerTick != 1f && _ageTicksExact >= AccelerationStartTicks &&
            (AccelerationEndTicks <= 0f || _ageTicksExact < AccelerationEndTicks))
        {
            Velocity *= Mathf.Pow(AccelerationPerTick, dt * 60f);
        }
        // Unholy Trident (114) / Emerald Bolt (124) exponential drag once delay elapses.
        if (DecelerationPerTick != 1f && _ageTicksExact >= DecelerationStartTicks)
            Velocity *= Mathf.Pow(DecelerationPerTick, dt * 60f);
        if (LinearDecelerationPerTick > 0f)
        {
            float speed = Velocity.Length();
            if (speed > LinearDecelerationFloor + 0.0001f)
            {
                float reduced = Mathf.Max(LinearDecelerationFloor,
                    speed - LinearDecelerationPerTick * dt * 60f);
                Velocity = speed > 0.0001f ? Velocity.Normalized() * reduced : Vector3.Zero;
            }
        }
        if (KillSpeed > 0f && Velocity.Length() < KillSpeed)
        {
            FinishProjectile();
            return;
        }
        if (SpinRadiansPerTick != 0f)
            SpinRadians += SpinRadiansPerTick * dt * 60f;

        // Shadowflame Hex Doll (496 aiStyle 91): lateral acceleration grows x1.05/tick, speed cap 16 px/tick.
        if (CurveAccelerationMax > 0f && _curveAcceleration.LengthSquared() > 0.0001f)
        {
            Velocity += _curveAcceleration * dt;
            if (CurveSpeedCap > 0f && Velocity.Length() > CurveSpeedCap)
                Velocity = Velocity.Normalized() * CurveSpeedCap;
            _curveAcceleration *= Mathf.Pow(CurveGrowthPerTick, dt * 60f);
            CurveAccelerationMagnitude = _curveAcceleration.Length();
        }

        // Sapphire Staff (123 aiStyle 29 SwirlTwins): perpendicular sinusoidal weave.
        if (_swirlInitialized)
        {
            _swirlClock += Mathf.Tau * dt * 60f / SwirlPeriodTicks;
            float omega = Mathf.Tau * 60f / SwirlPeriodTicks;
            SwirlOffset = SwirlAmplitude * Mathf.Sin(_swirlClock);
            Velocity = _swirlBaseVelocity + _swirlPerp * (SwirlAmplitude * Mathf.Cos(_swirlClock) * omega);
        }

        if (_age - _gravityDelayStartAge >= GravityDelaySeconds)
        {
            if (GravityScale > 0f)
                Velocity += Vector3.Down * (9.8f * GravityScale * dt);
            if (AirDragPerTick < 1f)
            {
                float drag = Mathf.Pow(Mathf.Max(0f, AirDragPerTick), dt * 60f);
                Velocity = new Vector3(Velocity.X * drag, Velocity.Y, Velocity.Z * drag);
            }
        }
        if (MaxFallSpeed > 0f && Velocity.Y < -MaxFallSpeed)
            Velocity = new Vector3(Velocity.X, -MaxFallSpeed, Velocity.Z);
        if (HorizontalRollAccelerationPx > 0f && Mathf.Abs(Velocity.X) > 0.001f)
        {
            // Vanilla AI_025 accelerates a rolling boulder horizontally up to 7 px/tick while
            // its downward speed is <= 6 px/tick (0.05 px/tick²).
            const float vanillaPixelWorld = 0.5f / 16f;
            float fallPxPerTick = -Velocity.Y / (vanillaPixelWorld * 60f);
            if (fallPxPerTick <= HorizontalRollMaxYVelocityPx)
            {
                float speedPxPerTick = Mathf.Abs(Velocity.X) / (vanillaPixelWorld * 60f);
                if (speedPxPerTick < HorizontalRollMaxSpeedPx)
                {
                    speedPxPerTick = Mathf.Min(HorizontalRollMaxSpeedPx,
                        speedPxPerTick + HorizontalRollAccelerationPx * dt * 60f);
                    Velocity = new Vector3(
                        Mathf.Sign(Velocity.X) * speedPxPerTick * vanillaPixelWorld * 60f,
                        Velocity.Y, Velocity.Z);
                }
            }
        }

        if (TrailColor.A > 0f && TrailIntervalSeconds > 0f)
        {
            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = TrailIntervalSeconds;
                if (GetTree()?.CurrentScene is Main trailMain && trailMain.Network?.IsClient != true)
                {
                    entities.bosses.DeerclopsDustBurst.Spawn(trailMain, GlobalPosition, 1,
                        TrailColor, 1.0f, 0.24f, 0.28f, 0.052f, "magic_projectile_trail");
                    TrailDustParticlesSpawned++;
                }
            }
        }

        if (GuidedByOwner && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            if (GuidedSpeed <= 0f)
                GuidedSpeed = Mathf.Max(1f, Velocity.Length());
            Vector3 aim = OwnerPlayer.AimDirection;
            if (aim.LengthSquared() > 0.0001f)
            {
                aim = aim.Normalized();
                Vector3 desired = aim * GuidedSpeed;
                float alpha = 1f - Mathf.Pow(1f - Mathf.Clamp(GuidedTurnRate, 0f, 1f), dt * 60f);
                Velocity = Velocity.Lerp(desired, Mathf.Clamp(alpha, 0f, 1f));
                GuidedSteeringTicks++;
            }
        }
        if (HomingRange > 0f && !GuidedByOwner)
        {
            Entity? homingTarget = null;
            float bestDistance = HomingRange;
            foreach (var candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            {
                if (ExcludedTargetId != 0UL && candidate.GetInstanceId() == ExcludedTargetId)
                    continue;
                float d = candidate.GlobalPosition.DistanceTo(GlobalPosition);
                if (d < bestDistance && d > 0.05f)
                {
                    bestDistance = d;
                    homingTarget = candidate;
                }
            }
            if (homingTarget != null)
            {
                Vector3 toTarget = homingTarget.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
                float dist = toTarget.Length();
                if (dist > 0.75f)
                {
                    Vector3 desired = toTarget / dist * HomingSpeed;
                    float alpha = 1f - Mathf.Pow(1f - Mathf.Clamp(HomingTurn, 0f, 1f), dt * 60f);
                    Velocity = Velocity.Lerp(desired, Mathf.Clamp(alpha, 0f, 1f));
                }
            }
        }

        if (!string.IsNullOrEmpty(PeriodicChildSprite) && PeriodicChildInterval > 0f &&
            PeriodicChildDamage > 0 && _age <= PeriodicChildMaxAge)
        {
            _periodicSpawnTimer -= dt;
            int guard = 0;
            while (_periodicSpawnTimer <= 0f && guard++ < 4)
            {
                _periodicSpawnTimer += PeriodicChildInterval;
                SpawnPeriodicChild();
            }
        }

        if (HarpyCharmed && !HarpyCharmConsumed)
            TickHarpyCharmHoming();

        Vector3 moveDelta = Velocity * dt;
        bool boulderMoved = false;
        if ((BounceOnTerrain || DieOnTerrain) && moveDelta.LengthSquared() > 0.000001f &&
            GetTree()?.CurrentScene is Main bounceMain && bounceMain.Terrain != null)
        {
            using var tool = bounceMain.Terrain.GetVoxelTool();
            float moveDist = moveDelta.Length();
            Vector3 rayDir = moveDelta / moveDist;
            if (tool != null && moveDist > 0.0001f && HorizontalRollAccelerationPx > 0f)
            {
                if (!MoveRollingBoulder(bounceMain, tool, dt)) return;
                boulderMoved = true;
            }
            else if (tool != null && moveDist > 0.0001f)
            {
                // VoxelToolTerrain.Raycast takes world-space origin/direction/distance and
                // returns a world-space normal plus terrain-local hit voxel coordinates.
                var hit = tool.Raycast(GlobalPosition, rayDir, moveDist + 0.05f);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                        ? hit.Normal.Normalized()
                        : -Velocity.Normalized();
                    bool canBounce = BounceOnTerrain &&
                        (MaxTerrainBounces < 0 || TerrainBounceCount < MaxTerrainBounces) &&
                        (!TerrainBounceConsumesPierce || PierceRemaining > 0);
                    float advance = Mathf.Max(0f, hit.Distance - 0.04f);
                    Vector3 hitWorld = GlobalPosition + rayDir * hit.Distance;
                    GlobalPosition += rayDir * advance;
                    if (StickOnTerrain)
                    {
                        // Projectile 397 AI_016: stop on solid tiles and stay pinned until fuse.
                        Velocity = Vector3.Zero;
                        _stuckOnTerrain = true;
                        GlobalPosition = hitWorld - rayDir * 0.05f;
                        return;
                    }
                    if (!canBounce)
                    {
                        FinishProjectile();
                        return;
                    }
                    bool xFace = Mathf.Abs(normal.X) >= Mathf.Abs(normal.Y) &&
                        Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z);
                    bool yFace = !xFace && Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z);
                    if (KillOnSideTerrainHit && !yFace)
                    {
                        // Vanilla Projectile 99/1014/1053/1057: horizontal wall collision kills the boulder.
                        FinishProjectile();
                        return;
                    }
                    Vector3 preImpactVelocity = Velocity;
                    Vector3 bounced = Velocity;
                    float minPxTick = Mathf.Max(0f, TerrainBounceMinSpeedPx) * 0.03125f * 60f;
                    float damping = Mathf.Max(0f, TerrainBounceDamping);
                    bool didRebound = true;
                    if (xFace)
                    {
                        didRebound = Mathf.Abs(Velocity.X) > minPxTick;
                        bounced.X = didRebound ? -Velocity.X * damping : 0f;
                    }
                    else if (yFace)
                    {
                        didRebound = Mathf.Abs(Velocity.Y) > minPxTick;
                        bounced.Y = didRebound ? -Velocity.Y * damping : 0f;
                    }
                    else
                    {
                        didRebound = Mathf.Abs(Velocity.Z) > minPxTick;
                        bounced.Z = didRebound ? -Velocity.Z * damping : 0f;
                    }
                    LastTerrainBounceNormal = normal;
                    Velocity = bounced;
                    if (yFace && TerrainGroundFrictionPerTick < 1f)
                    {
                        // AI_016 / AI_014 ground drag: velocity.X *= 0.97 while resting.
                        float drag = Mathf.Pow(Mathf.Max(0f, TerrainGroundFrictionPerTick), dt * 60f);
                        Velocity = new Vector3(Velocity.X * drag, Velocity.Y, Velocity.Z * drag);
                    }
                    if (!TerrainBounceStrictThreshold || didRebound)
                    {
                        TerrainBounceCount++;
                        float impactMaxPx = Mathf.Max(Mathf.Abs(preImpactVelocity.X),
                            Mathf.Max(Mathf.Abs(preImpactVelocity.Y), Mathf.Abs(preImpactVelocity.Z))) / (0.03125f * 60f);
                        if (!string.IsNullOrEmpty(TerrainBounceSoundName) &&
                            impactMaxPx >= TerrainBounceSoundMinSpeedPx)
                        {
                            SoundManager.PlayLegacyNamedCue(TerrainBounceSoundName, hitWorld);
                            TerrainBounceSoundCount++;
                        }
                        if (TerrainBounceConsumesPierce)
                            PierceRemaining--;
                        entities.bosses.DeerclopsDustBurst.Spawn(bounceMain, hitWorld, 5,
                            TrailColor.A > 0f ? TrailColor : new Color(0.86f, 0.92f, 1f),
                            1.4f, 0.45f, 0.32f, 0.075f);
                        if (RainbowBoulderSmartBounce)
                            PerformRainbowBoulderSmartBounce(bounceMain);
                    }
                    return;
                }
            }
        }
        if (ShatterOnTerrain && !string.IsNullOrEmpty(ShatterStatusBuffId) &&
            moveDelta.LengthSquared() > 0.000001f &&
            GetTree()?.CurrentScene is Main shatterMain && shatterMain.Terrain != null)
        {
            using var tool = shatterMain.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float moveDist = moveDelta.Length();
                Vector3 rayDir = moveDelta / moveDist;
                var hit = tool.Raycast(GlobalPosition, rayDir, moveDist + 0.05f);
                if (hit != null)
                {
                    GlobalPosition += rayDir * Mathf.Max(0f, hit.Distance - 0.04f);
                    ShatterStatusPotion();
                    return;
                }
            }
        }
        Vector3 nextPos = boulderMoved ? GlobalPosition : GlobalPosition + Velocity * dt;
        if (IgnoreEntityHits)
        {
            GlobalPosition = nextPos;
            return;
        }
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            _sphereShape.Radius = CollisionRadius;
            _shapeQuery.Shape = _sphereShape;
            _shapeQuery.Transform = new Transform3D(Basis.Identity, nextPos);
            foreach (var hit in space.IntersectShape(_shapeQuery))
            {
                var collider = hit["collider"].As<Node>();
                if (collider == OwnerPlayer || collider is not IDamageable target || target.IsDead)
                    continue;
                if (ExcludedTargetId != 0UL && collider.GetInstanceId() == ExcludedTargetId)
                    continue;
                if (collider is entities.npcs.Npc)
                {
                    if (!string.IsNullOrEmpty(ShatterStatusBuffId))
                    {
                        GlobalPosition = nextPos;
                        ShatterStatusPotion();
                        return;
                    }
                    continue;
                }
                if (collider is entities.bosses.Boss reflectingBoss &&
                    reflectingBoss.TryReflectPlayerProjectile(this, nextPos))
                    return;
                if (KillOnEntityContact)
                {
                    GlobalPosition = nextPos;
                    FinishProjectile();
                    return;
                }
                ulong id = collider.GetInstanceId();
                bool localImmunity = UsesLocalNPCImmunity || RepeatHitCooldownSeconds > 0f;
                bool repeatHit = false;
                if (UsesStaticNPCImmunity)
                {
                    string staticKey = !string.IsNullOrEmpty(ImmunityKey)
                        ? ImmunityKey
                        : !string.IsNullOrEmpty(SourceItemId) ? SourceItemId
                        : !string.IsNullOrEmpty(SpriteName) ? SpriteName : Name;
                    if (!WeaponHitImmunity.AllowStatic(id, staticKey, StaticHitCooldownSeconds))
                        continue;
                    StaticImmunityHits++;
                }
                else if (localImmunity)
                {
                    float cooldown = UsesLocalNPCImmunity
                        ? Mathf.Max(0f, LocalHitCooldownSeconds)
                        : RepeatHitCooldownSeconds;
                    if (!WeaponHitImmunity.AllowLocal(id, GetInstanceId(), cooldown))
                        continue;
                    LocalImmunityHits++;
                    if (!_hitIds.Add(id)) repeatHit = true;
                }
                else
                {
                    if (!_hitIds.Add(id))
                        continue;
                }
                if (repeatHit) RepeatHits++;
                bool bypassGlobalIFrame = UsesLocalNPCImmunity || UsesStaticNPCImmunity || RepeatHitCooldownSeconds > 0f;
                LastHitBypassedGlobalIFrame = bypassGlobalIFrame;

                Vector3 kb = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                int appliedDamage = Damage;
                if (appliedDamage > 0 && AirborneDamageMultiplier > 1f &&
                    collider is Node3D airborneBody && IsAirborneEnemyForAerialBane(airborneBody))
                {
                    appliedDamage = (int)System.Math.Round(appliedDamage * AirborneDamageMultiplier);
                    AirborneBonusHits++;
                }
                int baseDamageBeforeTagProcs = appliedDamage;
                WhipTagProcPlan? whipTagPlan = null;
                if (appliedDamage > 0 && target is Entity summonVictim &&
                    Kind == DamageType.Summon && OwnerPlayer != null &&
                    GodotObject.IsInstanceValid(OwnerPlayer) && AppliesWhipTagOnHit)
                {
                    bool tagCrit = false;
                    int tagBonus = 0;
                    appliedDamage = OwnerPlayer.PrepareWhipTagHit(summonVictim, appliedDamage,
                        this, out tagBonus, out tagCrit, out whipTagPlan);
                    LastWhipTagBonusApplied = tagBonus;
                    LastWhipTagProcTriggered = whipTagPlan != null &&
                        (whipTagPlan.DarkHarvest || whipTagPlan.Rainbow ||
                         whipTagPlan.Firecracker || whipTagPlan.Flower ||
                         whipTagPlan.Possession || whipTagPlan.Eel);
                    if (tagCrit && whipTagPlan != null) whipTagPlan.Crit = true;
                }
                LastAppliedDamage = appliedDamage;
                if (appliedDamage > 0)
                {
                    // Unowned darts fired by mechanisms do not establish player participation.
                    if (target is Entity victim)
                    {
                        bool hitCrit = DamageCalculator.RollHitCrit(Crit, CritChance);
                        if (whipTagPlan?.Crit == true) hitCrit = true;
                        if (OwnerPlayer == null)
                            victim.ReceiveDamage(appliedDamage, kb, Knockback, Kind, playerAttack: false,
                                respectInvincibility: !bypassGlobalIFrame, crit: hitCrit,
                                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                        else
                        {
                            // Vanilla TryDoingOnHitEffects excludes Projectile 614
                            // (Stardust Cell counter shot) from Player.OnHit.
                            victim.ReceiveDamage(appliedDamage, kb, Knockback, Kind, playerAttack: true,
                                respectInvincibility: !bypassGlobalIFrame, crit: hitCrit,
                                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration,
                                triggerOnHit: SpriteName != "Projectile_614");
                            if (whipTagPlan != null)
                                OwnerPlayer!.ApplyWhipTagHitEffects(victim, this,
                                    baseDamageBeforeTagProcs, whipTagPlan);
                        }
                    }
                    else if (target is Player playerTarget)
                    {
                        bool playerHitCrit = DamageCalculator.RollHitCrit(Crit, CritChance);
                        playerTarget.TakeDamage(playerHitCrit ? appliedDamage * 2 : appliedDamage,
                            kb, Knockback, Kind, ResolvePlayerDeathSource());
                    }
                    else
                    {
                        target.TakeDamage(appliedDamage, kb, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                    }
                }
                if (appliedDamage > 0 && target is Entity statusVictim)
                    ApplyHitStatus(statusVictim);
                if (appliedDamage > 0 && SpawnsBlackLightningHitParticles &&
                    target is Entity lashVictim && GetTree()?.CurrentScene is Main lashMain)
                {
                    entities.bosses.DeerclopsDustBurst.Spawn(lashMain,
                        lashVictim.GlobalPosition + Vector3.Up * 0.7f, 7,
                        new Color(0.42f, 0.34f, 0.9f), 1.8f, 0.45f, 0.35f, 0.055f,
                        "whip_tag_dark_harvest_proc");
                }
                if (AttachOnHit && target is Entity attachTarget &&
                    !attachTarget.IsDead && !attachTarget.IsQueuedForDeletion())
                {
                    AttachToEntity(attachTarget, nextPos);
                    GlobalPosition = nextPos;
                    return;
                }
                if (TriggersPhantasmEcho && target is Entity arrowVictim &&
                    OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                    OwnerPlayer.ApplyArrowAccessoryOnHit(arrowVictim, Damage, nextPos);
                if (HarpyCharmEligible)
                {
                    HarpyCharmed = true;
                    HarpyCharmConsumed = true;
                }
                if (TriggersPhantasmEcho && target is Entity echoVictim &&
                    OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                    OwnerPlayer.SpawnPhantasmEchoesForLegacyArrowHit(Damage,
                        ArmorPenetration, echoVictim, kb);
                if (SpawnOnHitCount > 0 && !string.IsNullOrEmpty(SpawnOnHitSprite) && SpawnOnHitDamage > 0)
                {
                    Vector3 childOrigin = collider is Node3D hitNode
                        ? hitNode.GlobalPosition + Vector3.Up * 0.8f
                        : nextPos;
                    SpawnOnHitChildren(childOrigin);
                }
                if (SplitOnHitCount > 0 && SplitDamage > 0)
                    SpawnSplitShards(nextPos, kb);
                if (Kind == DamageType.Magic && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                {
                    Vector3 hitPos = collider is Node3D node ? node.GlobalPosition + Vector3.Up * 0.8f : nextPos;
                    OwnerPlayer.OnMagicProjectileHit(hitPos);
                    if (target is Entity && appliedDamage > 0)
                        OwnerPlayer.TrySpawnManaCloakStarProc(hitPos);
                }
                if (ImpactDustCount > 0 && GetTree()?.CurrentScene is Main impactMain)
                {
                    Vector3 impactPos = collider is Node3D hitNode
                        ? hitNode.GlobalPosition + Vector3.Up * 0.8f
                        : nextPos;
                    entities.bosses.DeerclopsDustBurst.Spawn(impactMain, impactPos, ImpactDustCount,
                        ImpactDustColor, 2.2f, 0.55f, 0.35f, 0.09f, DustGroupName);
                    if (!string.IsNullOrEmpty(ImpactSoundName))
                    {
                        SoundManager.PlayLegacyNamedCue(ImpactSoundName, nextPos);
                        ImpactSoundCount++;
                    }
                }
                if (ReflectOnEntityHit && PierceRemaining > 1)
                {
                    Vector3 incoming = Velocity.LengthSquared() > 0.0001f
                        ? Velocity.Normalized() : kb;
                    Velocity = -incoming * (Velocity.Length() * EntityHitVelocityScale);
                    if (ResetGravityDelayOnEntityHit)
                        _gravityDelayStartAge = _age - EntityHitGravityDelayTicks / 60f;
                }
                PierceRemaining--;
                if (PierceRemaining <= 0)
                {
                    GlobalPosition = nextPos;
                    FinishProjectile();
                    return;
                }
            }
        }

        GlobalPosition = nextPos;
    }

    /// <summary>Vanilla Projectile.ApplyHarpyCharm for MagicProjectile 710 arrows.</summary>
    public void ApplyHarpyCharm(Entity target, int itemId)
    {
        if (!HarpyCharmEligible || target == null ||
            !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        Vector3 targetCenter = target.GlobalPosition;
        Vector3 delta = targetCenter - GlobalPosition;
        if (delta.LengthSquared() < 0.000001f)
            delta = Velocity.LengthSquared() > 0.000001f ? Velocity : Vector3.Forward;
        Vector3 dir = delta.Normalized();
        float speed = Velocity.Length();
        if (speed < 0.0001f)
            speed = SpecialArrowCatalog.WorldUnitsPerPixel * SpecialArrowCatalog.TicksPerSecond;
        Velocity = dir * speed;
        HarpyCharmed = true;
        HarpyCharmConsumed = false;
        PhoenixQuivered = itemId == Player.PhoenixQuiverItemId;
        SeraphNecklaced = itemId == Player.SeraphNecklaceItemId;
        HarpyCharmItemId = itemId;
        // Projectile 710 has extraUpdates=1; 300 updates = 2.5 s real time.
        LifeSeconds = Math.Min(LifeSeconds, _age + Player.HarpyCharmTimeLeftCapUpdates / 120f);
    }

    public void ConfigureHarpyCharmForShowcase(int itemId, Vector3 velocity)
    {
        HarpyCharmed = true;
        HarpyCharmConsumed = false;
        PhoenixQuivered = itemId == Player.PhoenixQuiverItemId;
        SeraphNecklaced = itemId == Player.SeraphNecklaceItemId;
        HarpyCharmItemId = itemId;
        Velocity = velocity;
        LifeSeconds = Math.Min(LifeSeconds, _age + Player.HarpyCharmTimeLeftCapUpdates / 120f);
    }

    private void TickHarpyCharmHoming()
    {
        Entity? target = OwnerPlayer?.FindHarpyCharmTarget(GlobalPosition);
        if (target == null)
        {
            HarpyCharmConsumed = true;
            return;
        }
        Vector3 delta = target.GlobalPosition - GlobalPosition;
        if (delta.LengthSquared() < 0.000001f) return;
        Vector3 dir = delta.Normalized();
        float speed = Velocity.Length();
        float unitSpeed = SpecialArrowCatalog.WorldUnitsPerPixel *
            SpecialArrowCatalog.TicksPerSecond;
        float pxPerUpdate = speed / unitSpeed;
        if (pxPerUpdate < 1f)
        {
            pxPerUpdate = 1f;
            speed = unitSpeed;
        }
        Velocity = dir * speed;
        if (pxPerUpdate < Player.HarpyCharmMinSpeedPxPerUpdate)
            Velocity *= Player.HarpyCharmSpeedAcceleration;
        _harpyCharmTrailTick++;
        if (_harpyCharmTrailTick % 2 == 0 && HarpyCharmItemId > 0 &&
            GetTree()?.CurrentScene is Node parent)
        {
            entities.bosses.DeerclopsDustBurst.Spawn(parent, GlobalPosition, 1,
                Player.HarpyCharmParticleColor(HarpyCharmItemId),
                0.35f, 0.15f, 0.28f, 0.04f, "harpy_charm_dust");
        }
    }

    private float RollStatusDuration(float minSeconds, float maxSeconds)
    {
        if (maxSeconds <= minSeconds) return minSeconds;
        _rng ??= new RandomNumberGenerator { Seed = (ulong)(GetInstanceId() ^ 0xA5A5A5A5UL) };
        return _rng.RandfRange(minSeconds, maxSeconds);
    }

    private void ApplyHitStatus(Entity victim)
    {
        if (string.IsNullOrEmpty(HitBuffId) || HitBuffSeconds <= 0f) return;
        if (HitBuffChance < 1f && GD.Randf() > HitBuffChance) return;
        float seconds = RollStatusDuration(HitBuffSeconds, HitBuffSecondsMax);
        victim.ApplyEntityDebuff(HitBuffId, seconds);
        LastAppliedBuffId = HitBuffId;
    }

    /// <summary>
    /// Vanilla AI_025 rolling boulder terrain movement. Vertical and horizontal axes are
    /// resolved separately with the projectile's 31 px collision radius so a boulder rests
    /// on the floor while continuing to roll; floor impacts above 5 px/tick rebound at
    /// 0.2x and any side wall hit kills the projectile.
    /// </summary>
    private bool MoveRollingBoulder(Main main, VoxelTool tool, float dt)
    {
        const float skin = 0.005f;
        float radius = Mathf.Max(0.05f, CollisionRadius);
        float minPxTick = Mathf.Max(0f, TerrainBounceMinSpeedPx) * 0.03125f * 60f;
        float damping = Mathf.Max(0f, TerrainBounceDamping);

        float dy = Velocity.Y * dt;
        if (Mathf.Abs(dy) > 0.000001f)
        {
            Vector3 dirY = dy < 0f ? Vector3.Down : Vector3.Up;
            float distY = Mathf.Abs(dy);
            var hitY = tool.Raycast(GlobalPosition, dirY, distY + radius + 0.05f);
            if (hitY != null)
            {
                Vector3 normal = hitY.Normal.LengthSquared() > 0.01f
                    ? hitY.Normal.Normalized()
                    : -dirY;
                bool yFace = Mathf.Abs(normal.Y) >= Mathf.Abs(normal.X) &&
                    Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z);
                if (yFace)
                {
                    float advance = Mathf.Clamp(hitY.Distance - radius - skin, 0f, distY);
                    GlobalPosition += dirY * advance;
                    Vector3 hitWorld = GlobalPosition + dirY * radius;
                    bool falling = Velocity.Y < 0f;
                    bool rebound = falling && Mathf.Abs(Velocity.Y) > minPxTick;
                    if (rebound)
                    {
                        float preImpactMaxPx = Mathf.Abs(Velocity.Y) / (0.03125f * 60f);
                        Velocity = new Vector3(Velocity.X, -Velocity.Y * damping, Velocity.Z);
                        TerrainBounceCount++;
                        LastTerrainBounceNormal = normal;
                        if (!string.IsNullOrEmpty(TerrainBounceSoundName) &&
                            preImpactMaxPx >= TerrainBounceSoundMinSpeedPx)
                        {
                            SoundManager.PlayLegacyNamedCue(TerrainBounceSoundName, hitWorld);
                            TerrainBounceSoundCount++;
                        }
                        entities.bosses.DeerclopsDustBurst.Spawn(main, hitWorld, 5,
                            TrailColor.A > 0f ? TrailColor : new Color(0.86f, 0.92f, 1f),
                            1.4f, 0.45f, 0.32f, 0.075f);
                        if (RainbowBoulderSmartBounce)
                            PerformRainbowBoulderSmartBounce(main);
                    }
                    else
                    {
                        Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
                    }
                }
                else
                {
                    GlobalPosition += new Vector3(0f, dy, 0f);
                }
            }
            else
            {
                GlobalPosition += new Vector3(0f, dy, 0f);
            }
        }

        Vector3 horizontal = new(Velocity.X, 0f, Velocity.Z);
        float hdist = horizontal.Length() * dt;
        if (hdist <= 0.000001f) return true;
        Vector3 hdir = horizontal.Normalized();
        var hitH = tool.Raycast(GlobalPosition, hdir, hdist + radius + 0.05f);
        if (hitH != null)
        {
            Vector3 normal = hitH.Normal.LengthSquared() > 0.01f
                ? hitH.Normal.Normalized()
                : -hdir;
            bool sideFace = Mathf.Abs(normal.Y) < Mathf.Max(Mathf.Abs(normal.X), Mathf.Abs(normal.Z));
            if (sideFace)
            {
                float advance = Mathf.Clamp(hitH.Distance - radius - skin, 0f, hdist);
                GlobalPosition += hdir * advance;
                FinishProjectile();
                return false;
            }
        }
        GlobalPosition += hdir * hdist;
        return true;
    }

    /// <summary>
    /// Vanilla Projectile.RainbowBoulder_PerformSmartBounce/JumpToPosition: after a bounce,
    /// redirect toward the nearest valid enemy; if none, the nearest treasure (placed chest);
    /// if none, the owner/player when within 3000 px. Speed follows vanilla Remap(distance,
    /// 0..200 px, 4..32 px/tick).
    /// </summary>
    private void PerformRainbowBoulderSmartBounce(Main main)
    {
        Entity? bestEnemy = null;
        float bestDistance = SmartBounceEnemyRange;
        foreach (var candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            float distance = candidate.GlobalPosition.DistanceTo(GlobalPosition);
            if (distance < 0.2f || distance >= bestDistance) continue;
            bestDistance = distance;
            bestEnemy = candidate;
        }
        if (bestEnemy != null)
        {
            JumpToSmartBounceTarget(bestEnemy.GlobalPosition + Vector3.Up * 0.7f);
            LastSmartBounceTarget = "enemy";
            SmartBounceCount++;
            return;
        }

        if (TryFindNearestTreasure(main, out Vector3 treasure))
        {
            JumpToSmartBounceTarget(treasure);
            LastSmartBounceTarget = "treasure";
            SmartBounceCount++;
            return;
        }

        var player = OwnerPlayer ?? main.Player;
        if (player != null && GodotObject.IsInstanceValid(player) &&
            player.GlobalPosition.DistanceTo(GlobalPosition) <= SmartBouncePlayerRange)
        {
            JumpToSmartBounceTarget(player.GlobalPosition + Vector3.Up * 0.9f);
            LastSmartBounceTarget = "player";
            SmartBounceCount++;
        }
    }

    private void JumpToSmartBounceTarget(Vector3 target)
    {
        const float pxPerTickWorld = 0.03125f * 60f;
        Vector3 toTarget = target - GlobalPosition;
        float distance = toTarget.Length();
        if (distance < 0.0001f) return;
        float speedPx = Mathf.Lerp(4f, 32f,
            Mathf.Clamp(distance / (200f * 0.03125f), 0f, 1f));
        Velocity = toTarget / distance * (speedPx * pxPerTickWorld);
    }

    private bool TryFindNearestTreasure(Main main, out Vector3 treasurePosition)
    {
        // Vanilla RainbowBoulder_GetTreasureCoords prefers high ore-finder priority
        // tiles; placed chests remain a fallback when no ore is in range.
        if (TryFindNearestTreasureOre(main, out treasurePosition)) return true;
        treasurePosition = default;
        if (main.GetTree() == null) return false;
        float bestDistance = SmartBounceTreasureRange;
        bool found = false;
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_chest"))
        {
            if (node is not Node3D chest || !GodotObject.IsInstanceValid(chest) ||
                chest.IsQueuedForDeletion() || chest.GetParent() != main) continue;
            Vector3 target = chest.GlobalPosition + Vector3.Up * 0.5f;
            float distance = target.DistanceTo(GlobalPosition);
            if (distance < 0.2f || distance >= bestDistance) continue;
            bestDistance = distance;
            treasurePosition = target;
            found = true;
        }
        return found;
    }

    private static int OreTreasurePriority(string blockId) => blockId switch
    {
        "TitaniumOre" => 16,
        "AdamantiteOre" => 15,
        "OrichalcumOre" => 14,
        "MythrilOre" => 13,
        "PalladiumOre" => 12,
        "CobaltOre" => 11,
        "GoldOre" => 10,
        "SilverOre" => 9,
        "Meteorite" => 8,
        "IronOre" => 7,
        "CopperOre" => 6,
        _ => 0,
    };

    private bool TryFindNearestTreasureOre(Main main, out Vector3 treasurePosition)
    {
        treasurePosition = default;
        int radiusXZ = SmartBounceOreScanRadiusXZ;
        int radiusY = SmartBounceOreScanRadiusY;
        if (radiusXZ <= 0 || radiusY <= 0 || main.Terrain == null) return false;
        // Vanilla playArea is centered on the closest player (Utils.CenteredRectangle
        // closestPlayer.Center, Main.MaxWorldViewSize), not on the projectile.
        var player = OwnerPlayer ?? main.Player;
        Vector3 scanCenterWorld = player != null && GodotObject.IsInstanceValid(player)
            ? player.GlobalPosition : GlobalPosition;
        var center = (Vector3I)main.Terrain.ToLocal(scanCenterWorld).Floor();
        ulong nowMs = Godot.Time.GetTicksMsec();
        ulong terrainVersion = main.MossSystem?.BlockChangeVersion ?? 0UL;
        float cacheSeconds = Mathf.Max(0f, TreasureOreScanCacheSeconds);
        bool withinTtl = _oreScanCacheValid &&
            nowMs - _oreScanCacheStampMs <= (ulong)(cacheSeconds * 1000f);
        bool cacheHit = withinTtl &&
            _oreScanCacheCenter == center &&
            _oreScanCacheRadiusXZ == radiusXZ &&
            _oreScanCacheRadiusY == radiusY &&
            _oreScanCacheTerrainVersion == terrainVersion &&
            GlobalPosition.DistanceSquaredTo(_oreScanCacheProjectilePosition) <= 12.25f;
        if (cacheHit)
        {
            LastTreasureOreBlockId = _oreScanCacheBlock;
            if (_oreScanCacheBlock.Length == 0) return false;
            treasurePosition = _oreScanCacheTarget;
            return true;
        }

        // Vanilla GetTreasureCoords: intersect playArea with the world bounds inset by
        // 40 tiles on every side (Rectangle.Inflate(-40, -40)).
        if (!TryComputeOreScanBounds(center, radiusXZ, radiusY, out Vector3I minCorner, out Vector3I maxCorner))
            return false;
        bool usedResident = false;
        if (withinTtl && _oreResidentValid &&
            _oreResidentCenter == center &&
            _oreResidentRadiusXZ == radiusXZ &&
            _oreResidentRadiusY == radiusY)
        {
            if (_oreResidentTerrainVersion != terrainVersion)
            {
                if (TryApplyIncrementalOreChanges(main, minCorner, maxCorner, _oreResidentTerrainVersion))
                {
                    _oreResidentTerrainVersion = terrainVersion;
                    TreasureOreIncrementalUpdateCount++;
                    usedResident = true;
                }
            }
            else
            {
                // Same terrain, but the projectile moved outside the small cache radius:
                // re-select the nearest resident ore without copying the VoxelBuffer again.
                TreasureOreResidentSelectionCount++;
                usedResident = true;
            }
        }
        if (!usedResident &&
            !FullScanResidentOres(main, minCorner, maxCorner, center, radiusXZ, radiusY, terrainVersion))
            return false;
        bool found = SelectNearestResidentOre(main, out treasurePosition, out string bestBlock);
        _oreScanCacheValid = true;
        _oreScanCacheCenter = center;
        _oreScanCacheRadiusXZ = radiusXZ;
        _oreScanCacheRadiusY = radiusY;
        _oreScanCacheProjectilePosition = GlobalPosition;
        _oreScanCacheTarget = treasurePosition;
        _oreScanCacheBlock = bestBlock;
        _oreScanCacheStampMs = nowMs;
        _oreScanCacheTerrainVersion = terrainVersion;
        LastTreasureOreBlockId = bestBlock;
        return found;
    }

    private bool FullScanResidentOres(
        Main main, Vector3I minCorner, Vector3I maxCorner,
        Vector3I center, int radiusXZ, int radiusY, ulong terrainVersion)
    {
        int sx = maxCorner.X - minCorner.X + 1;
        int sy = maxCorner.Y - minCorner.Y + 1;
        int sz = maxCorner.Z - minCorner.Z + 1;
        _oreResidentOres.Clear();
        using (var tool = main.Terrain!.GetVoxelTool())
        {
            if (tool == null)
            {
                _oreResidentValid = false;
                return false;
            }
            using var buffer = new VoxelBuffer();
            buffer.Create(sx, sy, sz);
            tool.Copy(minCorner, buffer, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
            uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
            for (int z = 0; z < sz; z++)
            {
                for (int y = 0; y < sy; y++)
                {
                    for (int x = 0; x < sx; x++)
                    {
                        int model = (int)buffer.GetVoxel(x, y, z, channel);
                        if (model == 0) continue;
                        int priority = OreTreasurePriority(Blocks.Id(model));
                        if (priority <= 0) continue;
                        _oreResidentOres[minCorner + new Vector3I(x, y, z)] = (model, priority);
                    }
                }
            }
        }
        _oreResidentValid = true;
        _oreResidentCenter = center;
        _oreResidentRadiusXZ = radiusXZ;
        _oreResidentRadiusY = radiusY;
        _oreResidentBoundsMin = minCorner;
        _oreResidentBoundsMax = maxCorner;
        _oreResidentTerrainVersion = terrainVersion;
        TreasureOreScanCount++;
        return true;
    }

    private bool TryApplyIncrementalOreChanges(
        Main main, Vector3I minCorner, Vector3I maxCorner, ulong fromVersion)
    {
        var moss = main.MossSystem;
        if (moss == null) return false;
        if (!moss.TryGetBlockChangesSince(fromVersion, _oreChangeScratch)) return false;
        foreach (var change in _oreChangeScratch)
        {
            Vector3I cell = change.Cell;
            if (cell.X < minCorner.X || cell.X > maxCorner.X ||
                cell.Y < minCorner.Y || cell.Y > maxCorner.Y ||
                cell.Z < minCorner.Z || cell.Z > maxCorner.Z)
                continue;
            int priority = change.Model > 0 ? OreTreasurePriority(Blocks.Id(change.Model)) : 0;
            if (priority > 0)
                _oreResidentOres[cell] = (change.Model, priority);
            else
                _oreResidentOres.Remove(cell);
        }
        return true;
    }

    private bool SelectNearestResidentOre(Main main, out Vector3 treasurePosition, out string bestBlock)
    {
        treasurePosition = default;
        bestBlock = string.Empty;
        if (main.Terrain == null) return false;
        int bestPriority = 0;
        float bestDistance = float.MaxValue;
        Vector3I bestCell = default;
        int bestModel = 0;
        foreach (var pair in _oreResidentOres)
        {
            Vector3I cell = pair.Key;
            int priority = pair.Value.Priority;
            if (priority < bestPriority) continue;
            Vector3 cellWorld = main.Terrain.ToGlobal(
                (Vector3)cell + new Vector3(0.5f, 0.5f, 0.5f));
            float distance = cellWorld.DistanceTo(GlobalPosition);
            if (priority == bestPriority)
            {
                if (distance > bestDistance) continue;
                if (Mathf.IsEqualApprox(distance, bestDistance) &&
                    CompareOreCell(cell, bestCell) >= 0) continue;
            }
            bestPriority = priority;
            bestDistance = distance;
            bestCell = cell;
            bestModel = pair.Value.Model;
            treasurePosition = cellWorld;
        }
        if (bestPriority <= 0) return false;
        bestBlock = Blocks.Id(bestModel);
        return true;
    }

    private static int CompareOreCell(Vector3I a, Vector3I b)
    {
        int compare = a.Z.CompareTo(b.Z);
        if (compare != 0) return compare;
        compare = a.Y.CompareTo(b.Y);
        if (compare != 0) return compare;
        return a.X.CompareTo(b.X);
    }

    /// <summary>Deterministic test hook: drop cached ore scan result and resident index.</summary>
    public void InvalidateTreasureOreScanCacheForTest()
    {
        _oreScanCacheValid = false;
        _oreResidentValid = false;
        _oreResidentOres.Clear();
    }

    private static bool TryComputeOreScanBounds(
        Vector3I center, int radiusXZ, int radiusY,
        out Vector3I minCorner, out Vector3I maxCorner)
    {
        int minX = center.X - radiusXZ;
        int maxX = center.X + radiusXZ;
        int minY = center.Y - radiusY;
        int maxY = center.Y + radiusY;
        int minZ = center.Z - radiusXZ;
        int maxZ = center.Z + radiusXZ;
        if (WorldPlan.IsBounded)
        {
            int insetXZ = ComputeWorldEdgeInsetXZVoxels();
            int insetY = ComputeWorldEdgeInsetYVoxels();
            minX = Math.Max(minX, WorldPlan.MinWorldX + insetXZ);
            maxX = Math.Min(maxX, WorldPlan.MaxWorldX - insetXZ);
            minY = Math.Max(minY, WorldPlan.MinWorldY + insetY);
            maxY = Math.Min(maxY, WorldPlan.SkyCeilingY - insetY);
            minZ = Math.Max(minZ, WorldPlan.MinWorldZ + insetXZ);
            maxZ = Math.Min(maxZ, WorldPlan.MaxWorldZ - insetXZ);
            if (minX > maxX || minY > maxY || minZ > maxZ)
            {
                minCorner = default;
                maxCorner = default;
                return false;
            }
        }
        minCorner = new Vector3I(minX, minY, minZ);
        maxCorner = new Vector3I(maxX, maxY, maxZ);
        return true;
    }

    /// <summary>Deterministic test hook: evaluate the world-edge-clamped ore scan bounds.</summary>
    public bool ComputeOreScanBoundsForTest(Vector3I center, int radiusXZ, int radiusY)
    {
        bool valid = TryComputeOreScanBounds(center, radiusXZ, radiusY, out Vector3I min, out Vector3I max);
        OreScanBoundsMin = min;
        OreScanBoundsMax = max;
        return valid;
    }

    /// <summary>
    /// Vanilla AI_025 offscreen smart bounce: every 4 ticks, if the projectile is outside
    /// the closest player's view area (1920x1080 px), retarget via PerformSmartBounce.
    /// </summary>
    private void AdvanceRainbowBoulderPeriodicSmartBounce(float dt)
    {
        if (!RainbowBoulderSmartBounce || dt <= 0f) return;
        _smartBounceCheckTimer -= dt;
        if (_smartBounceCheckTimer > 0f) return;
        _smartBounceCheckTimer = Mathf.Max(0.001f, SmartBounceCheckIntervalSeconds);
        if (GetTree()?.CurrentScene is not Main main) return;
        var player = OwnerPlayer ?? main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        Vector3 offset = GlobalPosition - player.GlobalPosition;
        bool outsideView = Mathf.Abs(offset.X) > SmartBounceViewHalfWidth ||
            Mathf.Abs(offset.Z) > SmartBounceViewHalfWidth ||
            Mathf.Abs(offset.Y) > SmartBounceViewHalfHeight;
        if (!outsideView) return;
        int before = SmartBounceCount;
        PerformRainbowBoulderSmartBounce(main);
        if (SmartBounceCount != before) SmartBouncePeriodicCount++;
    }

    /// <summary>Deterministic test hook: evaluate the Rainbow Boulder smart-bounce target selection.</summary>
    public void PerformSmartBounceForTest(Main main) => PerformRainbowBoulderSmartBounce(main);

    /// <summary>
    /// Vanilla AI_025 owner-only random smart bounce: each tick Main.rand.Next(180) == 0
    /// triggers PerformSmartBounce regardless of screen position.
    /// </summary>
    private void AdvanceRainbowBoulderRandomSmartBounce(double ticks)
    {
        if (!RainbowBoulderSmartBounce || ticks <= 0.0) return;
        _smartBounceRandomTickCarry += ticks;
        int steps = (int)_smartBounceRandomTickCarry;
        if (steps <= 0) return;
        _smartBounceRandomTickCarry -= steps;
        if (GetTree()?.CurrentScene is not Main main) return;
        var player = OwnerPlayer ?? main.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) ||
            !ReferenceEquals(player, main.Player)) return;
        for (int i = 0; i < steps; i++)
        {
            int roll = SmartBounceRandomRollForTest >= 0
                ? Mathf.Abs(SmartBounceRandomRollForTest) % 180
                : GD.RandRange(0, 179);
            if (roll != 0) continue;
            int before = SmartBounceCount;
            PerformRainbowBoulderSmartBounce(main);
            if (SmartBounceCount != before)
            {
                SmartBounceRandomPeriodicCount++;
                break;
            }
        }
    }

    /// <summary>Deterministic test hook: advance the 1/180 per-tick random smart-bounce roll.</summary>
    public void AdvanceRandomSmartBounceForTest(float ticks) =>
        AdvanceRainbowBoulderRandomSmartBounce(ticks);

    /// <summary>Deterministic test hook: advance the 4-tick offscreen periodic smart-bounce check.</summary>
    public void AdvancePeriodicSmartBounceForTest(float delta) =>
        AdvanceRainbowBoulderPeriodicSmartBounce(delta);

    private void AttachToEntity(Entity target, Vector3 hitPosition)
    {
        _attachedTarget = target;
        _attachedOffset = hitPosition - target.GlobalPosition;
        if (_attachedOffset.LengthSquared() < 0.0004f)
            _attachedOffset = Vector3.Up * 0.7f;
        _attachedElapsed = 0f;
        _attachedDamageAccumulator = 0f;
        _attachOrder = ++_nextAttachOrder;
        Velocity = Vector3.Zero;
        PierceRemaining = int.MaxValue;
        GlobalPosition = target.GlobalPosition + _attachedOffset;
        if (!string.IsNullOrEmpty(AttachDebuffId) && AttachDebuffSeconds > 0f)
            target.ApplyEntityDebuff(AttachDebuffId, AttachDebuffSeconds);
        EnforceAttachedLimit(target);
    }

    private void EnforceAttachedLimit(Entity target)
    {
        if (AttachMaxPerTarget <= 0 || GetTree() == null) return;
        var attached = new List<MagicProjectile>();
        foreach (Node node in GetTree().GetNodesInGroup("magic_projectile"))
        {
            if (node is not MagicProjectile p || p == this ||
                !GodotObject.IsInstanceValid(p) || p.IsQueuedForDeletion() ||
                p._attachedTarget != target || p._attachedTarget == null ||
                !GodotObject.IsInstanceValid(p._attachedTarget)) continue;
            attached.Add(p);
        }
        attached.Sort((a, b) => a._attachOrder.CompareTo(b._attachOrder));
        while (attached.Count >= AttachMaxPerTarget)
        {
            var oldest = attached[0];
            attached.RemoveAt(0);
            oldest.FinishProjectile();
        }
    }

    private void UpdateAttachedProjectile(float dt)
    {
        if (_attachedTarget == null || !GodotObject.IsInstanceValid(_attachedTarget) ||
            _attachedTarget.IsDead || _attachedTarget.IsQueuedForDeletion())
        {
            FinishProjectile();
            return;
        }
        _attachedElapsed += dt;
        GlobalPosition = _attachedTarget.GlobalPosition + _attachedOffset;
        if (AttachDamagePerSecond > 0f && _attachedTarget.Health != null)
        {
            _attachedDamageAccumulator += AttachDamagePerSecond * dt;
            int damage = (int)_attachedDamageAccumulator;
            if (damage > 0)
            {
                _attachedDamageAccumulator -= damage;
                int before = _attachedTarget.Health.CurrentHealth;
                _attachedTarget.Health.ApplyTrueDamage(damage);
                int dealt = Math.Max(0, before - _attachedTarget.Health.CurrentHealth);
                if (dealt > 0)
                {
                    AttachedTotalDamage += dealt;
                    entities.bosses.BossDamageTracker.RecordDamage(_attachedTarget, dealt, null,
                        playerAttack: true);
                }
            }
        }
        if (_attachedElapsed >= AttachDurationSeconds)
            FinishProjectile();
    }

    /// <summary>Finish a projectile, firing its configured on-death explosion once and freeing it.</summary>
    public void FinishProjectile()
    {
        if (_finished) return;
        _finished = true;
        if (!string.IsNullOrEmpty(ShatterStatusBuffId))
        {
            ShatterStatusPotion();
            return;
        }
        if (SourceItemId == "ToxicFlask" && !_toxicCloudsSpawned)
            SpawnToxicFlaskClouds();
        if (SourceItemId == "Beenade" && OwnerPlayer != null &&
            GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.SpawnBeenadeBees(GlobalPosition, Damage, ArmorPenetration);
        if (SourceItemId == "MolotovCocktail" && OwnerPlayer != null &&
            GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.SpawnMolotovFire(GlobalPosition, Velocity, Damage, ArmorPenetration);
        if (SourceItemId is "HolyWater" or "UnholyWater" or "BloodWater" &&
            OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.ConvertWaterFlaskAt(SourceItemId!, GlobalPosition);
        if (SourceItemId == "QueenSpiderEgg" && OwnerPlayer != null &&
            GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.SpawnQueenSpiderlings(GlobalPosition, Velocity, Damage, Knockback,
                ArmorPenetration);
        if (SourceItemId == "DayBreak" && OwnerPlayer != null &&
            GodotObject.IsInstanceValid(OwnerPlayer))
            OwnerPlayer.SpawnDaybreakExplosion(GlobalPosition, Damage, 10f, ArmorPenetration);
        if (SourceItemId == "InfernoFork")
            SpawnInfernoForkField();
        else if (ExplodeOnDeath)
            TriggerExplosion();
        ApplyFinishEffects();
        QueueFree();
    }

    /// <summary>Vanilla Projectile 295 Kill spawns the lingering Projectile 296 field.</summary>
    private void SpawnInfernoForkField()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        if (main.Network?.IsClient == true) return;
        var field = new InfernoForkField
        {
            Name = "InfernoForkField296",
            OwnerPlayer = OwnerPlayer!,
            Damage = Mathf.Max(1, ExplosionDamage),
            Knockback = Knockback,
            CritChance = CritChance,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            Radius = ExplosionRadius > 0f ? ExplosionRadius : InfernoForkField.DefaultRadius,
            BuffId = string.IsNullOrEmpty(ExplosionBuffId) ? "OnFire3" : ExplosionBuffId,
            BuffSecondsMin = ExplosionBuffSeconds > 0f ? ExplosionBuffSeconds : 8f,
            BuffSecondsMax = ExplosionBuffSecondsMax > 0f ? ExplosionBuffSecondsMax : 16f,
            DustColor = ExplosionColor,
        };
        main.AddChild(field);
        field.GlobalPosition = GlobalPosition;
        InfernoFieldsSpawned++;
    }

    /// <summary>
    /// Vanilla Projectile 660 first update: alpha 255 -> 0, SoundID.Item9, scale 1.1,
    /// random static frame 0..13, and a 16-Dust-180 ring around the projectile.
    /// </summary>
    private void ApplySkyFractureFirstUpdate()
    {
        CurrentScale = 1.1f;
        Scale = Vector3.One * CurrentScale;
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient != true)
        {
            var burst = entities.VanillaDustBurst.Spawn(main, GlobalPosition, 180, 16,
                1.0f, 0.35f, 0.35f, 1.0f, "sky_fracture_spawn", noGravity: true);
            if (burst != null) SkyFractureBurstDustParticlesSpawned = 16;
        }
        if (SoundManager.PlaySoundIdStyle("Item9", GlobalPosition) ||
            SoundManager.TryPlayLegacyNamedCue("Item_9", GlobalPosition))
        {
            SpawnSoundPlayed = true;
            FirstUpdateSoundCount++;
        }
    }

    private void ApplyFinishEffects()
    {
        if (GetTree()?.CurrentScene is not Main finishMain) return;
        if (FinishDustId >= 0 && FinishDustCount > 0)
        {
            entities.VanillaDustBurst.Spawn(finishMain, GlobalPosition, FinishDustId, FinishDustCount,
                1.5f, 0.6f, 0.55f, 1f, "magic_projectile_finish");
        }
        if (!string.IsNullOrEmpty(FinishSoundName))
            SoundManager.PlayLegacyNamedCue(FinishSoundName, GlobalPosition);
        if (!string.IsNullOrEmpty(FinishDropItemId) && finishMain.Network?.IsClient != true)
            finishMain.SpawnManager?.SpawnDroppedItem(FinishDropItemId, 1, GlobalPosition);
    }

    /// <summary>
    /// Vanilla Projectile 510 Kill: shatter into 20-30 gas clouds (Projectiles 511-513)
    /// with random 0.1..2 px/tick radial drift, drag 0.96/tick, 260-update life, pierce -1
    /// and shared static immunity cooldown 10 ticks.
    /// </summary>
    private void SpawnToxicFlaskClouds()
    {
        _toxicCloudsSpawned = true;
        if (GetTree()?.CurrentScene is not Main main) return;
        if (main.Network?.IsClient == true) return;
        int count = GD.RandRange(20, 30);
        Vector3 center = GlobalPosition;
        for (int i = 0; i < count; i++)
        {
            float angle = GD.Randf() * Mathf.Tau;
            float vertical = (GD.Randf() - 0.35f) * 0.7f;
            Vector3 dir = new Vector3(Mathf.Cos(angle), vertical, Mathf.Sin(angle)).Normalized();
            float speedPx = Mathf.Lerp(0.1f, 2.0f, GD.Randf());
            int spriteId = 511 + GD.RandRange(0, 2);
            float radius = spriteId switch
            {
                512 => 0.72f,
                513 => 0.55f,
                _ => 0.62f,
            };
            Vector3 origin = center + dir * 0.15f;
            var cloud = new MagicProjectile
            {
                Name = "ToxicFlaskGasCloud",
                Position = origin,
                Velocity = dir * (speedPx * (0.5f / 16f) * 60f),
                Damage = Damage,
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                PierceRemaining = int.MaxValue,
                BoltColor = new Color(0.55f, 0.95f, 0.3f),
                Kind = Kind,
                OwnerPlayer = OwnerPlayer,
                SpriteName = $"Projectile_{spriteId}",
                SpriteFrames = 1,
                SpriteColumns = 1,
                SpriteRows = 1,
                SpritePixelWorldSize = 0.04f,
                SpriteFps = 8f,
                LifeSeconds = 260f / 60f,
                CollisionRadius = radius,
                AirDragPerTick = 0.96f,
                BounceOnTerrain = true,
                MaxTerrainBounces = -1,
                TerrainBounceDamping = 0.85f,
                DieOnTerrain = true,
                UsesStaticNPCImmunity = true,
                ImmunityKey = "Projectile_511",
                StaticHitCooldownSeconds = 10f / 60f,
                TrailColor = new Color(0.55f, 0.95f, 0.3f, 0.35f),
                TrailIntervalSeconds = 0.09f,
                SourceItemId = "ToxicFlaskCloud",
            };
            cloud.SourceItemId = "ToxicFlaskCloud";
            main.AddChild(cloud);
            cloud.GlobalPosition = origin;
            ToxicCloudsSpawned++;
        }
    }

    /// <summary>Trigger the configured explosion immediately (Projectiles 612/953 explode on tick 1).</summary>
    public void TriggerExplosionNow() => TriggerExplosion();

    private void TriggerExplosion()
    {
        if (HasExploded) return;
        HasExploded = true;
        ExplosionsTriggered++;
        Vector3 center = GlobalPosition;
        Color dustColor = ExplosionColor;
        if (GetTree()?.CurrentScene is Main main)
        {
            entities.bosses.DeerclopsDustBurst.Spawn(main, center, 22, dustColor,
                3.2f, 0.8f, 0.55f, 0.09f, "magic_weapon_explosion");
        }
        if (ExplosionRadius <= 0f || ExplosionDamage <= 0) return;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        var sphere = new SphereShape3D { Radius = ExplosionRadius };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = sphere,
            Transform = new Transform3D(Basis.Identity, center),
            CollisionMask = 1,
        };
        var hitOnce = new HashSet<ulong>();
        foreach (var hit in space.IntersectShape(query))
        {
            var collider = hit["collider"].As<Node>();
            if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                collider is not IDamageable target || target.IsDead)
                continue;
            if (!hitOnce.Add(collider.GetInstanceId()))
                continue;
            if (collider is entities.bosses.Boss reflectingBoss &&
                reflectingBoss.TryReflectPlayerProjectile(this, center))
                continue;
            Vector3 kb = (collider is Node3D node3 && node3.GlobalPosition != center
                ? (node3.GlobalPosition + Vector3.Up * 0.7f - center).Normalized()
                : Vector3.Up);
            int dmg = Mathf.Max(1, ExplosionDamage);
            bool hitSomething = false;
            if (target is Entity victim)
            {
                int before = victim.Health?.CurrentHealth ?? 0;
                if (OwnerPlayer == null)
                    victim.ReceiveDamage(dmg, kb, ExplosionKnockback, Kind, playerAttack: false, respectInvincibility: true,
                        crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                else
                    victim.ReceiveDamage(dmg, kb, ExplosionKnockback, Kind, playerAttack: true, respectInvincibility: true,
                        crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
                hitSomething = (victim.Health?.CurrentHealth ?? 0) != before;
                if (hitSomething && !string.IsNullOrEmpty(ExplosionBuffId) && ExplosionBuffSeconds > 0f)
                {
                    float seconds = RollStatusDuration(ExplosionBuffSeconds, ExplosionBuffSecondsMax);
                    victim.ApplyEntityDebuff(ExplosionBuffId, seconds);
                    LastAppliedBuffId = ExplosionBuffId;
                }
            }
            else if (target is Player playerTarget)
            {
                bool playerHitCrit = DamageCalculator.RollHitCrit(Crit, CritChance);
                playerTarget.TakeDamage(playerHitCrit ? dmg * 2 : dmg, kb, ExplosionKnockback, Kind, ResolvePlayerDeathSource());
                hitSomething = true;
            }
            else
            {
                target.TakeDamage(dmg, kb, ExplosionKnockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
                hitSomething = true;
            }
            if (hitSomething) ExplosionHits++;
        }
    }

    /// <summary>
    /// Vanilla PlayerDeathReason for a projectile striking a player: player-owned projectiles use
    /// DeathSource.Player; unowned mechanism traps use their vanilla ProjectileName (DartTrap
    /// PoisonDart/PoisonDartTrap etc).
    /// </summary>
    private PlayerDeathSource ResolvePlayerDeathSource()
    {
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            string projectileName = VanillaChat.ProjectileNameFromSprite(SpriteName);
            if (string.IsNullOrEmpty(projectileName) && !string.IsNullOrEmpty(SourceItemId))
                projectileName = VanillaChat.Text("Items.ItemName." + SourceItemId);
            return PlayerDeathSource.ByPlayer(OwnerPlayer.PlayerName, projectileName);
        }
        string typeName = Name;
        const string trapPrefix = "TrapProjectile_";
        if (typeName.StartsWith(trapPrefix, StringComparison.Ordinal))
        {
            string trapKey = typeName[trapPrefix.Length..] switch
            {
                "DartTrap" => "PoisonDart",
                "SuperDartTrap" => "PoisonDartTrap",
                "FlameTrap" => "FlamethrowerTrap",
                "SpikyBallTrap" => "SpikyBallTrap",
                "SpearTrap" => "SpearTrap",
                "VenomDartTrap" => "VenomDartTrap",
                "SnowballLauncher" => "SnowBallHostile",
                "GeyserTrap" => "GeyserTrap",
                "LandMine" => "Landmine",
                "Explosives" => "Explosives",
                _ => string.Empty,
            };
            if (trapKey.Length > 0)
                return VanillaDeathMessages.ForProjectileKey(trapKey);
        }
        if (!string.IsNullOrEmpty(SpriteName))
            return VanillaDeathMessages.ForProjectileSprite(SpriteName);
        return PlayerDeathSource.ByOther(Player.VanillaDeathOtherSlain);
    }

    /// <summary>Burst a thrown Love/Stink potion (vanilla Projectile 370/371 Kill): 1800-tick status to the owner and entities within 80px.</summary>
    public void ShatterStatusPotion()
    {
        if (_statusPotionShattered) return;
        _statusPotionShattered = true;
        _finished = true;
        string buffId = ShatterStatusBuffId;
        if (string.IsNullOrEmpty(buffId))
        {
            QueueFree();
            return;
        }
        bool love = buffId == "Lovestruck";
        Vector3 center = GlobalPosition;
        var main = GetTree()?.CurrentScene as Main;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            OwnerPlayer.GlobalPosition.DistanceTo(center) <= ShatterRadius)
            OwnerPlayer.ApplyBuff(buffId, ShatterDuration);
        if (main != null)
        {
            var affected = new HashSet<ulong>();
            foreach (string group in new[] { "enemy", "npc", "boss" })
            {
                foreach (Node node in main.GetTree().GetNodesInGroup(group))
                {
                    if (node is not Entity entity || entity.IsDead) continue;
                    if (!affected.Add(entity.GetInstanceId())) continue;
                    if (entity.GlobalPosition.DistanceTo(center) > ShatterRadius) continue;
                    entity.ApplyEntityDebuff(buffId, ShatterDuration);
                }
            }
            entities.bosses.DeerclopsDustBurst.Spawn(main, center,
                love ? 16 : 14,
                love ? new Color(1f, 0.35f, 0.55f) : new Color(0.45f, 0.78f, 0.25f),
                love ? 2.2f : 1.8f, 0.75f, 0.55f, 0.07f,
                love ? "love_potion_burst" : "stink_potion_burst");
        }
        // Vanilla Projectile.Kill: 370 plays SoundID.Item4 at the shatter position;
        // 371 plays legacy type 13 (Shatter) then SoundID.Item16 at the position.
        if (love)
        {
            SoundManager.PlayLegacyNamedCue("Item_4", center);
        }
        else
        {
            SoundManager.PlayLegacyNamedCue("Shatter", center);
            SoundManager.PlayLegacyNamedCue("Item_16", center);
        }
        StatusPotionBursts++;
        QueueFree();
    }

    private void SpawnOnHitChildren(Vector3 hitPos)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 ownerPos = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition
            : hitPos;
        for (int i = 0; i < SpawnOnHitCount; i++)
        {
            Vector3 origin;
            Vector3 dir;
            if (SpawnOnHitAroundOwner)
            {
                float angle = i * Mathf.Tau / Mathf.Max(1, SpawnOnHitCount) + (float)GD.RandRange(0.0, 0.6f);
                origin = ownerPos + new Vector3(Mathf.Cos(angle) * SpawnOnHitOwnerRadius,
                    1.3f + (i % 2) * 1.0f, Mathf.Sin(angle) * SpawnOnHitOwnerRadius);
                Vector3 toTarget = hitPos - origin;
                dir = toTarget.LengthSquared() > 0.001f ? toTarget.Normalized() : Vector3.Forward;
                dir = dir.Rotated(Vector3.Up, (float)GD.RandRange(-0.15f, 0.15f));
            }
            else
            {
                float angle = i * Mathf.Tau / Mathf.Max(1, SpawnOnHitCount) + (float)GD.RandRange(-0.3f, 0.3f);
                origin = hitPos + new Vector3(Mathf.Cos(angle) * 0.35f, 0.2f + (GD.Randf() - 0.5f) * 0.3f,
                    Mathf.Sin(angle) * 0.35f);
                dir = new Vector3(Mathf.Cos(angle), 0.35f, Mathf.Sin(angle)).Normalized();
            }
            var child = new MagicProjectile
            {
                Name = "MoonEventChildProjectile",
                Velocity = dir * SpawnOnHitSpeed,
                Damage = SpawnOnHitDamage,
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                PierceRemaining = Math.Max(1, SpawnOnHitPierce),
                GravityScale = SpawnOnHitGravity,
                BoltColor = BoltColor,
                Kind = SpawnOnHitKind,
                OwnerPlayer = OwnerPlayer,
                SpriteName = SpawnOnHitSprite,
                SpriteFrames = SpawnOnHitFrames,
                SpritePixelWorldSize = SpawnOnHitPixel,
                SpriteFps = SpawnOnHitFps,
                LifeSeconds = SpawnOnHitLife,
                HomingRange = SpawnOnHitHomingRange,
                HomingSpeed = SpawnOnHitHomingSpeed,
                HomingTurn = SpawnOnHitHomingTurn,
                CollisionRadius = SpawnOnHitCollisionRadius,
            };
            main.AddChild(child);
            child.GlobalPosition = origin;
        }
    }

    private void SpawnPeriodicChild()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 dir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        float side = (_periodicIndex++ % 2 == 0) ? 1f : -1f;
        float angle = side * PeriodicChildSideAngle + (GD.Randf() - 0.5f) * 0.22f;
        Vector3 childDir = dir.Rotated(Vector3.Up, angle);
        var child = new MagicProjectile
        {
            Name = "MoonEventPeriodicChild",
            Velocity = childDir * PeriodicChildSpeed,
            Damage = PeriodicChildDamage,
            Crit = Crit,
            CritChance = CritChance,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 1,
            GravityScale = PeriodicChildGravity,
            BoltColor = BoltColor,
            Kind = Kind,
            OwnerPlayer = OwnerPlayer,
            SpriteName = PeriodicChildSprite,
            SpriteFrames = PeriodicChildFrames,
            SpritePixelWorldSize = PeriodicChildPixel,
            SpriteFps = 12f,
            LifeSeconds = PeriodicChildLife,
            CollisionRadius = 0.45f,
        };
        main.AddChild(child);
        child.GlobalPosition = GlobalPosition;
    }

    private bool IsAirborneEnemyForAerialBane(Node3D target)
    {
        // Vanilla Projectile 710: dmg *= 1.5 when there is no solid tile within 12 tiles
        // directly below the struck enemy. In 3D, raycast 6 world units (12 tiles) down
        // through the voxel terrain from the enemy center.
        if (GetTree()?.CurrentScene is Main main && main.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 probe = target.GlobalPosition + Vector3.Up * 0.45f;
                var hit = tool.Raycast(probe, Vector3.Down, 6.0f);
                if (hit == null)
                    return true;
                return false;
            }
        }
        return OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            target.GlobalPosition.Y > OwnerPlayer.GlobalPosition.Y + 1.0f;
    }

    private void SpawnSplitShards(Vector3 origin, Vector3 forward)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        // Vanilla BetsySharpnel spawns 5 Projectile 710 arrows in a 90-degree downward fan
        // (Vector2(0,6).RotatedBy(pi/4 .. -pi/4)). In 3D, rotate Down around the travel
        // forward axis so the fan spreads left/right while all shards fall downward.
        Vector3 flatForward = new(forward.X, 0f, forward.Z);
        if (flatForward.LengthSquared() < 0.0001f) flatForward = Vector3.Forward;
        flatForward = flatForward.Normalized();
        int count = SplitOnHitCount;
        for (int i = 0; i < count; i++)
        {
            float t = count <= 1 ? 0f : i / (float)(count - 1) - 0.5f;
            float angle = t * SplitSpreadRadians;
            Vector3 dir = Vector3.Down.Rotated(flatForward, angle).Normalized();
            var shard = new MagicProjectile
            {
                Name = "AerialBaneShrapnel",
                Position = origin,
                Velocity = dir * SplitSpeed,
                Damage = SplitDamage,
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                TriggersPhantasmEcho = TriggersPhantasmEcho,
                ArmorPenetration = ArmorPenetration,
                PierceRemaining = 1,
                GravityScale = SplitGravityScale,
                GravityDelaySeconds = 0.17f,
                BoltColor = BoltColor,
                Kind = Kind,
                OwnerPlayer = OwnerPlayer,
                SpriteName = SplitSpriteName,
                SpriteFrames = SplitSpriteFrames,
                SpritePixelWorldSize = SplitPixelWorldSize,
                SpriteFps = SpriteFps,
                LifeSeconds = SplitLifeSeconds,
                CollisionRadius = 0.5f,
                TrailColor = new Color(1f, 0.68f, 0.32f, 0.85f),
                TrailIntervalSeconds = 0.14f,
                ImpactDustCount = 8,
                ImpactDustColor = new Color(1f, 0.62f, 0.28f),
                ImpactSoundName = "Item_14",
                IsAerialBaneShrapnel = true,
            };
            main.AddChild(shard);
            shard.GlobalPosition = origin;
            SplitShardsSpawned++;
        }
    }
}
