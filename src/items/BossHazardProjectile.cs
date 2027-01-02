using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Hostile 3D boss projectile (Twins lasers/flames, Queen Bee stingers, Destroyer probes,
/// Plantera seeds, Golem fireballs, Cultist phantasmal bolts, Moon Lord projectiles).
/// Damages the target player once and bursts on terrain contact. When <see cref="SpriteName"/>
/// is set it renders the authentic vertical-sheet vanilla projectile sprite instead of a sphere.
/// SpriteName "Projectile_658"/"Projectile_657" also selects the vanilla AI_128 Sandnado
/// marker and AI_127 vertical Sandnado column state machines from Sand Elemental AI_102.
/// </summary>
public partial class BossHazardProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 20;
    /// <summary>Damage type passed to Player.TakeDamage (Cold for Icy Merman Icewater Spit).</summary>
    public DamageType HitDamageType { get; set; } = DamageType.Contact;
    /// <summary>Guaranteed/chance on-hit debuff (vanilla Projectile.StatusPlayer style).</summary>
    public string HitBuffId { get; set; } = "";
    public float HitBuffDurationSeconds { get; set; }
    public float HitBuffChance { get; set; } = 1f;
    public string SecondaryHitBuffId { get; set; } = "";
    public float SecondaryHitBuffDurationSeconds { get; set; }
    public float SecondaryHitBuffChance { get; set; } = 1f;
    /// <summary>Spiked Jungle Slime Projectile 176 rolls the weaker poison only if the primary roll failed.</summary>
    public bool SecondaryHitBuffOnlyIfPrimaryMissed { get; set; }
    public float Radius { get; set; } = 0.35f;
    public float LifeSeconds { get; set; } = 5f;
    public Color BoltColor { get; set; } = new(1f, 0.32f, 0.22f);
    /// <summary>Banner family inherited along the parent-child spawn chain (vanilla
    /// Projectile.bannerIdToRespondTo / FindBannerToAssociateTo). Empty means untagged hazards
    /// such as traps must never receive banner damage reduction.</summary>
    public string BannerSource { get; set; } = "";
    public Player? TargetPlayer { get; set; }
    /// <summary>Owning NPC node for vanilla parent-follow projectiles (AI_102 539).</summary>
    public Node? ParentEntity { get; set; }
    /// <summary>Host-assigned network id for multiplayer mirroring (0 = not networked).</summary>
    public long NetId { get; set; }
    /// <summary>True on clients for display-only mirrors spawned by the host snapshot/RPC.</summary>
    public bool IsNetworkProxy { get; set; }
    /// <summary>Host-side impact metadata replicated with the removal RPC (vanilla projectile hit sync).</summary>
    public bool HasImpact { get; private set; }
    public Vector3 ImpactPosition { get; private set; }
    public bool ImpactHitPlayer { get; private set; }

    public void OnTargetPlayerDied(Player deadPlayer)
    {
        if (TargetPlayer == deadPlayer)
            TargetPlayer = null;
    }

    public void RecordImpact(Vector3 position, bool hitPlayer)
    {
        if (HasImpact) return;
        HasImpact = true;
        ImpactPosition = position;
        ImpactHitPlayer = hitPlayer;
    }

    // Optional authentic sprite presentation (vanilla Projectile_*.png vertical strips).
    public string SpriteName { get; set; } = "";
    /// <summary>Explicit vanilla ProjectileName key/suffix for generic hazards whose sprite is not
    /// rendered from a Projectile_NNN sheet (e.g. CultistBossFireBall, Shadowflames).</summary>
    public string VanillaProjectileName { get; set; } = "";
    /// <summary>Explicit vanilla NPC name when this hazard models an NPC-like entity (Ancient Light/Doom).</summary>
    public string VanillaNpcName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 8f;
    /// <summary>Vanilla first-tick projectile spawn cue resolved from SpriteName.</summary>
    public string SpawnSoundName { get; set; } = "";
    /// <summary>Vanilla first-tick tracked SoundID field name (675 DD2_DarkMageAttack).</summary>
    public string SpawnTrackedSoundName { get; set; } = "";
    public bool SpawnSoundPlayed { get; private set; }
    public Vector3 SpawnSoundPosition { get; private set; }
    /// <summary>Vanilla Projectile.Kill_Inner cue resolved from SpriteName.</summary>
    public string KillCueName { get; set; } = "";
    public bool KillCuePlayed { get; private set; }
    public Vector3 KillCuePosition { get; private set; }

    // Optional custom motion / collision controls used by Phantasmal Spheres and Moon Leech Clot.
    public float DragPerSecond { get; set; }
    /// <summary>Seconds before DragPerSecond starts (Javelin Hostile slows after 60 ticks).</summary>
    public float DragStartSeconds { get; set; }
    public bool Armed { get; set; } = true;
    public bool DisableTerrainCollision { get; set; }

    // Vanilla Tree Shake projectile hazards (TrapBomb 1136 / HappyBomb 75 / BeeHive 655).
    // 0 = ordinary BossHazardProjectile; otherwise the vanilla Projectile type id.
    public int TreeShakeProjectileId { get; private set; }
    public int TreeShakeTimeLeftTicks { get; private set; }
    public int TreeShakeTicksProcessed { get; private set; }
    public bool TreeShakeExploded { get; private set; }
    public bool TreeShakeHiveBroken { get; private set; }
    public bool TreeShakeHiveGrounded { get; private set; }
    public int TreeShakeSpawnedBees { get; private set; }
    public int TreeShakeDroppedHiveCount { get; private set; }
    public int TreeShakeLastExplosionBaseDamage { get; private set; }
    public int TreeShakeLastExplosionRadiusTiles { get; private set; }
    private int _treeShakeBombBaseDamageOverride;
    /// <summary>Base explosion damage currently configured for a Tree Shake/Clown HappyBomb.</summary>
    public int TreeShakeConfiguredBaseDamage =>
        TreeShakeProjectileId == TreeShakeRules.TrapBombProjectileId
            ? TreeShakeRules.TrapBombDamage
            : _treeShakeBombBaseDamageOverride > 0
                ? _treeShakeBombBaseDamageOverride
                : TreeShakeRules.HappyBombDamage;

    /// <summary>
    /// Override HappyBomb 75 fuse (Clown sets 300 ticks vs tree-shake 180) and
    /// base explosion damage (Clown 80 raw vs tree-shake 60).
    /// </summary>
    public void ConfigureTreeShakeBomb(int fuseTicks, int baseDamageOverride)
    {
        if (TreeShakeProjectileId == 0) return;
        TreeShakeTimeLeftTicks = Math.Max(1, fuseTicks);
        _treeShakeBombBaseDamageOverride = Math.Max(0, baseDamageOverride);
    }
    // Optional homing used by the Martian Saucer missile (Projectile 448).
    public float HomingDelaySeconds { get; set; }
    public float HomingTurnRatePerSecond { get; set; }
    public float HomingTargetSpeed { get; set; }
    /// <summary>Optional minimum target distance before homing applies (vanilla Projectile 575 uses 40 px).</summary>
    public float HomingMinDistance { get; set; }
    /// <summary>When true runs the vanilla Projectile 538 (Stardust Twinkle) AI_014 fade/grow path.</summary>
    public bool VanillaProjectile538 { get; set; }
    public float Vanilla538Ai0 => _vanilla538Ai0;
    public float Vanilla538Alpha => _vanilla538Alpha;
    /// <summary>Vanilla Projectile 836 Dandelion Seed AI_112 motion mode.</summary>
    public bool VanillaProjectile836 { get; set; }
    public bool VanillaProjectile539 { get; set; }
    public bool VanillaProjectile574 { get; set; }
    public bool Vanilla576Marker { get; set; }
    public float Vanilla574Ai0 => _vanilla574State.Ai0;
    public float Vanilla574VelocityXPx => _vanilla574State.VelocityXPx;
    public float Vanilla574VelocityYScreenPx => _vanilla574State.VelocityYScreenPx;
    public float Vanilla574Rotation => _vanilla574State.Rotation;
    public int Vanilla574Frame => _vanilla574State.Frame;
    public bool Vanilla574ParentKilled => _vanilla574ParentKilled;
    public int Vanilla574ShotsFired => _vanilla574ShotsFired;
    public float Vanilla539Ai0 => _vanilla539State.Ai0;
    public float Vanilla539VelocityXPx => _vanilla539State.VelocityXPx;
    public float Vanilla539VelocityYScreenPx => _vanilla539State.VelocityYScreenPx;
    public float Vanilla539Rotation => _vanilla539State.Rotation;
    public int Vanilla539Frame => _vanilla539State.Frame;
    public bool Vanilla539Launched => _vanilla539Launched;
    public bool Vanilla539ParentLost => _vanilla539ParentLost;
    public float Vanilla836VelocityXPx => _vanilla836State.VelocityXPx;
    public float Vanilla836VelocityYScreenPx => _vanilla836State.VelocityYScreenPx;
    public float Vanilla836Rotation => _vanilla836State.Rotation;
    public int Vanilla836Frame => _vanilla836State.Frame;
    public int Vanilla836SpriteDirection => _vanilla836State.SpriteDirection;
    public int Vanilla836Direction => _vanilla836State.Direction;
    public bool Vanilla836FirstTickDust => _vanilla836FirstTickDust;
    /// <summary>Headless Horseman Projectile 1001 AI_194 component-wise homing pumpkin.</summary>
    public bool VanillaProjectile1001 { get; set; }
    public float Vanilla1001Rotation =>
        _vanilla1001Initialized ? _horsemanPumpkinState.Rotation : 0f;
    public float Vanilla1001Opacity =>
        _vanilla1001Initialized ? _horsemanPumpkinState.Opacity : 0f;
    public int Vanilla1001TimeLeftTicks => _vanilla1001Initialized
        ? _horsemanPumpkinState.TimeLeftTicks
        : Math.Max(1, (int)Math.Round(LifeSeconds * 60f));
    public HorsemanPumpkinState Vanilla1001Snapshot => _vanilla1001Initialized
        ? _horsemanPumpkinState
        : new HorsemanPumpkinState
        {
            VelocityXPx = Velocity.X / ((SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f) * 60f),
            VelocityYPx = -Velocity.Y / ((SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f) * 60f),
            TimeLeftTicks = Math.Max(1, (int)Math.Round(LifeSeconds * 60f)),
            Opacity = 0f,
        };

    public struct HorsemanPumpkinState
    {
        public float VelocityXPx;
        public float VelocityYPx; // screen Y-down pixels/tick
        public float Rotation;
        public float Opacity;
        public int TimeLeftTicks;
    }

    /// <summary>One fixed 60 Hz tick of vanilla Projectile.AI_194_HorsemanPumpkin.</summary>
    public static HorsemanPumpkinState StepHorsemanPumpkinState(HorsemanPumpkinState state,
        float toTargetXPx, float toTargetScreenYPx)
    {
        if (toTargetScreenYPx >= 30f || toTargetScreenYPx <= -30f)
        {
            state.VelocityYPx = Math.Clamp(
                state.VelocityYPx + Math.Sign(toTargetScreenYPx) * 0.4f, -5f, 5f);
        }
        state.VelocityXPx = Math.Clamp(
            state.VelocityXPx + Math.Sign(toTargetXPx) * 0.4f, -4f, 4f);
        state.Rotation = (float)Math.Atan2(state.VelocityYPx, state.VelocityXPx);
        if (state.TimeLeftTicks < 6)
            state.Opacity -= 0.1f;
        else
            state.Opacity += 1f / 30f;
        state.Opacity = Math.Clamp(state.Opacity, 0f, 1f);
        if (state.TimeLeftTicks > 0)
            state.TimeLeftTicks--;
        return state;
    }
    /// <summary>Vanilla Projectile 264 Rain Nimbus AI_45 rotation/shimmer/penetrate/dust mode.</summary>
    public bool VanillaProjectile264 { get; set; }
    public struct Projectile264State
    {
        public float VelocityXPx;
        public float VelocityYScreenPx; // Terraria Y-down pixels/tick after shimmer flip
        public float RotationRadians;
        public bool ShimmerFlippedThisTick;
    }
    private Projectile264State _vanilla264State;
    private float _vanilla264Accumulator;
    private int _vanilla264DustTicks;
    private int _vanilla264ShimmerFlips;
    public float Vanilla264Rotation => _vanilla264State.RotationRadians;
    public int Vanilla264DustTicks => _vanilla264DustTicks;
    public int Vanilla264ShimmerFlips => _vanilla264ShimmerFlips;

    /// <summary>
    /// Projectile.cs 3048-3058/24012-24026: AI_45 projectile 264 rotation =
    /// atan2(vy_screen, vx) + pi/2 every update; full Shimmer at the bottom
    /// tile reverses downward velocity.Y.
    /// </summary>
    public static Projectile264State StepProjectile264State(Projectile264State state,
        float velocityXPx, float velocityYScreenPx, bool shimmerFullAtBottom)
    {
        state.ShimmerFlippedThisTick = false;
        if (velocityYScreenPx > 0f && shimmerFullAtBottom)
        {
            velocityYScreenPx = -velocityYScreenPx;
            state.ShimmerFlippedThisTick = true;
        }
        state.VelocityXPx = velocityXPx;
        state.VelocityYScreenPx = velocityYScreenPx;
        state.RotationRadians = Mathf.Atan2(velocityYScreenPx, velocityXPx) + Mathf.Pi / 2f;
        return state;
    }

    /// <summary>Optional downward acceleration in units/s^2 (Flying Dutchman cannonballs).</summary>
    public float ArcGravity { get; set; }
    /// <summary>Seconds before ArcGravity starts (Wooden Arrow Hostile after 20 ticks).</summary>
    public float ArcGravityDelaySeconds { get; set; }
    /// <summary>Per-tick velocity multiplier during the optional speed-growth window (Demon Sickle 1.06).</summary>
    public float SpeedGrowthFactorPerTick { get; set; } = 1f;
    public float SpeedGrowthStartSeconds { get; set; }
    public float SpeedGrowthEndSeconds { get; set; } = float.PositiveInfinity;

    // Vanilla Duke Fishron Sharknado (Projectile 384/our 385) and Cthulhunado (386)
    // AI_64 minion chain: spawns Sharkron / Sharkron2 using the AI_071 state machine.
    public int DukeTornadoKind { get; private set; }
    public DukeTornadoState DukeTornadoSnapshot => _dukeTornadoState;
    public int DukeTornadoAi0 => _dukeTornadoState.Ai0;
    public int DukeTornadoAi1 => _dukeTornadoState.Ai1;
    public int DukeTornadoTicksProcessed { get; private set; }
    public int DukeTornadoMinionsSpawned { get; private set; }

    public struct DukeTornadoState
    {
        public int Kind; // 1 = Sharknado, 2 = Cthulhunado
        public int Ai0;
        public int Ai1;
        public int SpawnedMinionCount;
        public bool SpawnMinionThisTick;
        public float MinionWidthPx;
        public float MinionVerticalOffsetPx;
    }

    private DukeTornadoState _dukeTornadoState;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _dukeTornadoAccumulator;

    /// <summary>One fixed 60 Hz tick of vanilla Projectile AI_64's 384/386 child chain.</summary>
    public static DukeTornadoState StepDukeTornadoState(DukeTornadoState state)
    {
        state.SpawnMinionThisTick = false;
        if (state.Kind is not (1 or 2) || state.Ai1 <= 0) return state;
        if (state.Ai0 > 0)
            state.Ai0--;
        if (state.Ai0 == 1)
        {
            bool cthulhu = state.Kind == 2;
            int num506 = cthulhu ? 16 : 10;
            int num507 = cthulhu ? 16 : 15;
            float num508 = cthulhu ? 1.5f : 1f;
            int total = num506 + num507;
            float parentScale = (total - state.Ai1) * num508 / total;
            int divisor = cthulhu ? 2 : 4;
            if (state.Ai1 % divisor == 0)
            {
                int childAi1 = state.Ai1 - 1;
                float childScale = (total - childAi1) * num508 / total;
                state.SpawnMinionThisTick = true;
                state.MinionWidthPx = 150f * parentScale;
                state.MinionVerticalOffsetPx =
                    42f * parentScale * 0.5f + 42f * childScale * 0.5f - 2f;
                state.SpawnedMinionCount++;
            }
            state.Ai1 -= 1;
            state.Ai0 = state.Ai1 > 0 ? 10 : 0;
        }
        return state;
    }

    public void ConfigureDukeTornado(int kind, int initialAi0, int initialAi1)
    {
        DukeTornadoKind = kind is 1 or 2 ? kind : 0;
        _dukeTornadoState = new DukeTornadoState
        {
            Kind = DukeTornadoKind,
            Ai0 = initialAi0,
            Ai1 = initialAi1,
        };
        _dukeTornadoAccumulator = 0f;
        DukeTornadoTicksProcessed = 0;
        DukeTornadoMinionsSpawned = 0;
    }

    private void StepDukeTornadoRuntimeTicks(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (_dukeTornadoState.Ai1 <= 0) break;
            _dukeTornadoState = StepDukeTornadoState(_dukeTornadoState);
            DukeTornadoTicksProcessed++;
            if (_dukeTornadoState.SpawnMinionThisTick)
                SpawnDukeTornadoMinion();
        }
    }

    public void AdvanceDukeTornadoForTest(int ticks)
    {
        if (DukeTornadoKind <= 0) return;
        StepDukeTornadoRuntimeTicks(Mathf.Max(0, ticks));
    }

    private void SpawnDukeTornadoMinion()
    {
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null || main.Network?.IsClient == true) return;
        string typeId = _dukeTornadoState.Kind == 2 ? "Sharkron2" : "Sharkron";
        Vector3 spawnPos = GlobalPosition + Vector3.Up *
            (_dukeTornadoState.MinionVerticalOffsetPx * entities.enemies.Enemy.SharkronPixel);
        var before = new HashSet<ulong>();
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            if (node is entities.enemies.Enemy existing)
                before.Add(existing.GetInstanceId());
        spawner.SpawnMinion(typeId, spawnPos);
        entities.enemies.Enemy? spawned = null;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is entities.enemies.Enemy candidate && candidate.TypeId == typeId &&
                !before.Contains(candidate.GetInstanceId()))
            {
                spawned = candidate;
                break;
            }
        }
        if (spawned == null) return;
        float ai3 = _dukeTornadoState.Kind == 2 ? -1.5f : 0f;
        // Projectile.cs 25289-25291: children inherit the parent 384/386
        // projectile velocity (repo hazard Velocity is world units/s).
        Vector3 inheritedVelocityPx = Velocity /
            (entities.enemies.Enemy.SharkronPixel * 60f);
        spawned.ConfigureSharkronSpawnContext(_dukeTornadoState.MinionWidthPx, ai3,
            inheritedVelocityPx);
        DukeTornadoMinionsSpawned++;
    }

    internal static Vector3 ApplySpeedGrowthForFrame(Vector3 velocity, float factorPerTick, float dt) =>
        factorPerTick == 1f ? velocity : velocity * Mathf.Pow(factorPerTick, dt * 60f);

    private bool _sandnadoMarker;
    private bool _sandnadoColumn;
    private SandnadoProjectileState.MarkerState _sandnadoMarkerState;
    private SandnadoProjectileState.SandnadoState _sandnadoColumnState;
    private float _sandnadoAccumulator;
    private bool _sandnadoMarkerSnapped;
    private bool _sandnadoColumnLayoutReady;
    private float _sandnadoColumnMinY;
    private float _sandnadoColumnMaxY;
    private float _sandnadoColumnWidthWorld;
    private float _sandnadoColumnHeightWorld;
    private float _sandnadoVisualPhase;
    private readonly List<SandnadoLayerVisual> _sandnadoLayers = new();

    private sealed class SandnadoLayerVisual
    {
        public required MeshInstance3D Mesh;
        public required StandardMaterial3D Material;
        public float VerticalT;
    }

    public bool IsSandnadoMarker => _sandnadoMarker;
    public bool IsSandnadoColumn => _sandnadoColumn;
    public int SandnadoMarkerTicks => _sandnadoMarkerState.Ticks;
    public int SandnadoColumnTicks => _sandnadoColumnState.Ticks;
    public int SandnadoColumnDamage => Damage;
    public float SandnadoColumnWidthWorld => _sandnadoColumnWidthWorld;
    public float SandnadoColumnHeightWorld => _sandnadoColumnHeightWorld;
    public float SandnadoColumnMinY => _sandnadoColumnMinY;
    public float SandnadoColumnMaxY => _sandnadoColumnMaxY;
    public bool SandnadoColumnLayoutReady => _sandnadoColumnLayoutReady;

    private float _age;
    private float _treeShakeAccumulator;
    private Vector3 _treeShakeVelocityPx;
    private bool _treeShakeInitialized;
    private float _treeShakeAi0;
    private bool _treeShakeGrounded;
    private float _vanilla538Accumulator;
    private float _vanilla538Ai0;
    private float _vanilla538Alpha = 255f;
    private bool _vanilla1001Initialized;
    private float _vanilla1001Accumulator;
    private HorsemanPumpkinState _horsemanPumpkinState;
    private bool _vanilla836Initialized;
    private float _vanilla836Accumulator;
    private DandelionSeedAi112.State _vanilla836State;
    private bool _vanilla836FirstTickDust;
    private bool _vanilla539Initialized;
    private float _vanilla539Accumulator;
    private StardustSeedAi102.State _vanilla539State;
    private readonly StardustSeedAi102.Events _vanilla539Events = new();
    private bool _vanilla539HasParentPos;
    private Vector3 _vanilla539LastParentPos;
    private bool _vanilla539Launched;
    private bool _vanilla539ParentLost;
    private bool _vanilla574Initialized;
    private float _vanilla574Accumulator;
    private NebulaOrbAi102.State _vanilla574State;
    private readonly NebulaOrbAi102.Events _vanilla574Events = new();
    private bool _vanilla574HasParentPos;
    private Vector3 _vanilla574LastParentPos;
    private bool _vanilla574ParentKilled;
    private int _vanilla574ShotsFired;
    private OmniLight3D? _light;
    private Hd2dSprite? _sprite;
    private Node3D? _model3d;

    /// <summary>
    /// Vanilla Projectile.AI first-tick spawn cues for hostile projectiles split across the
    /// shared aiStyle setup and per-type first-tick blocks (Projectile.cs 1.4.6.2):
    /// aiStyle 1/2/8/12/14/16/18/27/28/86/88 and Moon/Blood Moon/Queen Slime branches.
    /// </summary>
    public static string ResolveFirstTickSpawnSound(string spriteName) => spriteName switch
    {
        "Projectile_44" or "Projectile_115" or "Projectile_270" or "Projectile_348" => "Item_8",
        "Projectile_81" or "Projectile_82" => "Item_5",
        "Projectile_83" or "Projectile_100" or "Projectile_259" => "Item_33",
        "Projectile_84" or "Projectile_257" => "Item_12",
        "Projectile_96" or "Projectile_258" => "Item_20",
        "Projectile_102" => "Item_10",
        "Projectile_128" or "Projectile_129" or "Projectile_177" => "Item_28",
        "Projectile_174" or "Projectile_176" or "Projectile_275" or "Projectile_276" or
            "Projectile_288" or "Projectile_472" or "Projectile_498" or "Projectile_572" or
            "Projectile_581" or "Projectile_676" or "Projectile_811" => "Item_17",
        "Projectile_577" => "Item_36",
        "Projectile_682" => "DD2_LightningBugZap",
        "Projectile_180" or "Projectile_302" => "Item_11",
        "Projectile_240" => "Item_14",
        "Projectile_300" or "Projectile_345" or "Projectile_346" => "Item_1",
        "Projectile_325" or "Projectile_350" => "Item_42",
        "Projectile_464" => "Item_120",
        "Projectile_465" => "Item_121",
        "Projectile_467" or "Projectile_468" => "Item_34",
        "Projectile_593" => "Item_11",
        "Projectile_450" => "Item_13",
        "Projectile_538" => "NPC_Killed_7",
        "Projectile_605" or "Projectile_920" or "Projectile_921" => "Item_154",
        "Projectile_814" => "Item_171",
        "Projectile_926" => "Item_155",
        _ => string.Empty,
    };

    /// <summary>
    /// Vanilla first-tick cue pool: 462 Phantasmal Bolt rolls 50/50 Item_124/Item_125;
    /// every other mapped sprite resolves to a single cue.
    /// </summary>
    public static string[] ResolveFirstTickSpawnSoundChoices(string spriteName)
    {
        if (spriteName == "Projectile_462") return new[] { "Item_124", "Item_125" };
        string cue = ResolveFirstTickSpawnSound(spriteName);
        return string.IsNullOrEmpty(cue) ? Array.Empty<string>() : new[] { cue };
    }

    /// <summary>Vanilla first-tick tracked SoundID field cues (675 DD2_DarkMageAttack).</summary>
    public static string ResolveFirstTickTrackedSound(string spriteName) => spriteName switch
    {
        "Projectile_675" => "DD2_DarkMageAttack",
        _ => string.Empty,
    };

    /// <summary>
    /// Vanilla Projectile.Kill_Inner cues for hostile projectiles: shared type branches
    /// (Item_10, Item_14, Item_27, Dig_0..2) plus legacy numeric cues such as
    /// 385 NPC_Killed_19 / 452 Zombie_103 / 454 NPC_Killed_6 / 501 Shatter / 539 NPC_Killed_7.
    /// </summary>
    public static string ResolveKillCue(string spriteName) => spriteName switch
    {
        "Projectile_1" or "Projectile_31" or "Projectile_81" or "Projectile_82" or
            "Projectile_270" or "Projectile_275" or "Projectile_276" or "Projectile_471" or
            "Projectile_508" or "Projectile_662" or "Projectile_685" => "Dig_0",
        "Projectile_44" or "Projectile_83" or "Projectile_84" or "Projectile_96" or
            "Projectile_100" or "Projectile_115" or "Projectile_180" or "Projectile_257" or
            "Projectile_259" or "Projectile_302" or "Projectile_577" => "Item_10",
        "Projectile_102" or "Projectile_240" or "Projectile_303" or "Projectile_448" or
            "Projectile_467" or "Projectile_468" or "Projectile_596" => "Item_14",
        "Projectile_128" or "Projectile_346" or "Projectile_349" => "Item_27",
        "Projectile_385" => "NPC_Killed_19",
        "Projectile_452" => "Zombie_103",
        "Projectile_454" => "NPC_Killed_6",
        "Projectile_501" => "Shatter",
        "Projectile_539" => "NPC_Killed_7",
        "Projectile_681" => "DD2_GoblinBomb",
        _ => string.Empty,
    };

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        AddToGroup("hostile_projectile");
        if (string.IsNullOrEmpty(SpawnSoundName))
        {
            string[] choices = ResolveFirstTickSpawnSoundChoices(SpriteName);
            if (choices.Length == 1)
                SpawnSoundName = choices[0];
            else if (choices.Length > 1)
                SpawnSoundName = choices[Random.Shared.Next(choices.Length)];
        }
        if (string.IsNullOrEmpty(SpawnTrackedSoundName))
            SpawnTrackedSoundName = ResolveFirstTickTrackedSound(SpriteName);
        if (string.IsNullOrEmpty(KillCueName))
            KillCueName = ResolveKillCue(SpriteName);
        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, Mathf.Max(1, SpriteFrames));
                _sprite = new Hd2dSprite
                {
                    Name = "HazardSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = count > 1 ? count : 0,
                    AnimationFps = SpriteFps,
                    PixelWorldSize = SpritePixelWorldSize,
                    BottomOffsetY = -frames[0].Height * SpritePixelWorldSize * 0.5f,
                    AlwaysAnimate = count > 1,
                };
                AddChild(_sprite);
                string? npcModel = entities.enemies.EnemyModel3D.ResolveNpcSpriteToModelId(SpriteName);
                if (!string.IsNullOrEmpty(npcModel))
                    _model3d = entities.enemies.EnemyModel3D.TryAttachCenteredModel(_sprite, npcModel);
            }
        }
        if (_sprite == null)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = Radius, Height = Radius * 2f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 2.8f,
                    Roughness = 0.2f,
                },
            });
        }
        _light = new OmniLight3D
        {
            LightColor = BoltColor,
            LightEnergy = _sprite != null ? 1.35f : 1.6f,
            OmniRange = 4.0f + Radius * 2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        if (SpriteName == "Projectile_658")
            ConfigureSandnadoMarker();
        else if (SpriteName == "Projectile_657")
            ConfigureSandnadoColumn();
        if (TreeShakeProjectileId == 0)
        {
            TreeShakeProjectileId = SpriteName switch
            {
                "Projectile_1136" => TreeShakeRules.TrapBombProjectileId,
                "Projectile_75" => TreeShakeRules.HappyBombProjectileId,
                "Projectile_655" => TreeShakeRules.BeeHiveProjectileId,
                _ => 0,
            };
        }
        if (TreeShakeProjectileId != 0)
        {
            TreeShakeTimeLeftTicks = TreeShakeProjectileId == TreeShakeRules.BeeHiveProjectileId
                ? 3600
                : TreeShakeRules.TreeShakeBombFuseTicks;
        }
    }

    private void ConfigureSandnadoMarker()
    {
        _sandnadoMarker = true;
        _sandnadoColumn = false;
        _sandnadoMarkerState = default;
        _sandnadoAccumulator = 0f;
        _sandnadoMarkerSnapped = false;
        Armed = false;
        DisableTerrainCollision = true;
        Velocity = Vector3.Zero;
        Damage = 0;
        LifeSeconds = SandnadoProjectileState.MarkerDurationSeconds;
        BoltColor = new Color(0.96f, 0.82f, 0.43f);
        if (_sprite != null)
        {
            _sprite.Visible = false;
        }
        if (_light != null)
        {
            _light.LightColor = BoltColor;
            _light.LightEnergy = 0f;
            _light.OmniRange = 4.5f;
        }
    }

    private void ConfigureSandnadoColumn()
    {
        _sandnadoMarker = false;
        _sandnadoColumn = true;
        _sandnadoColumnState = default;
        _sandnadoAccumulator = 0f;
        _sandnadoColumnLayoutReady = false;
        Armed = false;
        DisableTerrainCollision = true;
        Velocity = Vector3.Zero;
        LifeSeconds = SandnadoProjectileState.SandnadoDurationSeconds;
        BoltColor = new Color(0.84f, 0.72f, 0.39f);
        if (_sprite != null)
            _sprite.Visible = false;
        if (_light != null)
        {
            _light.LightColor = BoltColor;
            _light.LightEnergy = 1.2f;
            _light.OmniRange = 9f;
        }
    }

    private void SnapSandnadoMarkerToCellCenter()
    {
        Vector3I cell = FluidSystem.WorldToCell(GlobalPosition);
        float cellSize = FluidSystem.CellSize;
        GlobalPosition = new Vector3(
            (cell.X + 0.5f) * cellSize,
            (cell.Y + 0.5f) * cellSize,
            (cell.Z + 0.5f) * cellSize);
    }

    private bool SandnadoCellSolid(VoxelTool tool, int cellX, int row, int cellZ)
    {
        int model = (int)tool.GetVoxel(new Vector3I(cellX, -row, cellZ));
        return model > 0 && Blocks.IsSolidModel(model);
    }

    private void SandnadoExpandVertically(VoxelTool tool, int cellX, int cellZ,
        int startRow, int maxExpandUp, int maxExpandDown,
        out int topRow, out int bottomRow)
    {
        topRow = startRow;
        bottomRow = startRow;
        for (int i = 0; i < maxExpandUp; i++)
        {
            if (SandnadoCellSolid(tool, cellX, topRow, cellZ))
                break;
            topRow--;
        }
        for (int i = 0; i < maxExpandDown; i++)
        {
            if (SandnadoCellSolid(tool, cellX, bottomRow, cellZ))
                break;
            bottomRow++;
        }
    }

    private void InitializeSandnadoColumnLayout()
    {
        _sandnadoColumnLayoutReady = true;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        float cellSize = FluidSystem.CellSize;
        Vector3I centerCell = FluidSystem.WorldToCell(GlobalPosition);
        int topRow;
        int bottomRow;
        if (main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            int centerRow = -centerCell.Y;
            SandnadoExpandVertically(tool, centerCell.X, centerCell.Z,
                centerRow, 15, 15, out topRow, out bottomRow);
        }
        else
        {
            int centerRow = -centerCell.Y;
            topRow = centerRow - 15;
            bottomRow = centerRow + 15;
        }
        topRow++;
        bottomRow--;
        if (bottomRow <= topRow)
            bottomRow = topRow + 1;
        float topWorldY = (-topRow + 0.5f) * cellSize;
        float bottomWorldY = (-bottomRow + 0.5f) * cellSize;
        _sandnadoColumnMinY = Mathf.Min(topWorldY, bottomWorldY);
        _sandnadoColumnMaxY = Mathf.Max(topWorldY, bottomWorldY);
        _sandnadoColumnHeightWorld = _sandnadoColumnMaxY - _sandnadoColumnMinY;
        _sandnadoColumnWidthWorld = _sandnadoColumnHeightWorld * 0.13f;
        float centerY = (_sandnadoColumnMinY + _sandnadoColumnMaxY) * 0.5f;
        GlobalPosition = new Vector3(
            (centerCell.X + 0.5f) * cellSize,
            centerY,
            (centerCell.Z + 0.5f) * cellSize);
        _sandnadoColumnMinY = centerY - _sandnadoColumnHeightWorld * 0.5f;
        _sandnadoColumnMaxY = centerY + _sandnadoColumnHeightWorld * 0.5f;
        BuildSandnadoColumnVisuals();
    }

    private void BuildSandnadoColumnVisuals()
    {
        foreach (var old in _sandnadoLayers)
        {
            if (GodotObject.IsInstanceValid(old.Mesh))
                old.Mesh.QueueFree();
        }
        _sandnadoLayers.Clear();
        if (_light != null)
            _light.OmniRange = Mathf.Max(5f, _sandnadoColumnHeightWorld * 0.65f);
        int layers = Mathf.Clamp(
            Mathf.CeilToInt(_sandnadoColumnHeightWorld / 0.42f), 6, 32);
        const float layerPixel = 0.03125f;
        float spriteWorldSize = 60f * layerPixel;
        Texture2D? tornadoTexture = LocalAssets.Image("Projectile_657");
        for (int i = 0; i < layers; i++)
        {
            float t = (i + 0.5f) / layers;
            float y = -_sandnadoColumnHeightWorld * 0.5f +
                t * _sandnadoColumnHeightWorld;
            var material = new StandardMaterial3D
            {
                AlbedoTexture = tornadoTexture,
                AlbedoColor = new Color(1.0f, 0.76f, 0.30f, 0f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            var mesh = new MeshInstance3D
            {
                Name = $"SandnadoLayer_{i}",
                Mesh = new QuadMesh { Size = new Vector2(spriteWorldSize, spriteWorldSize) },
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, y, 0f),
                Scale = Vector3.One * 0.85f,
                Visible = false,
            };
            AddChild(mesh);
            _sandnadoLayers.Add(new SandnadoLayerVisual
            {
                Mesh = mesh,
                Material = material,
                VerticalT = t,
            });
        }
    }

    private void StepSandnadoMarkerTick()
    {
        if (!_sandnadoMarkerSnapped)
        {
            _sandnadoMarkerSnapped = true;
            SnapSandnadoMarkerToCellCenter();
        }
        _sandnadoMarkerState = SandnadoProjectileState.StepMarker(
            _sandnadoMarkerState);
        float opacity = SandnadoProjectileState.MarkerOpacity(
            _sandnadoMarkerState.Ticks);
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Visible = opacity > 0.015f && !_sandnadoMarkerState.Finished;
            _sprite.Scale = Vector3.One * (0.85f + opacity * 0.25f);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.LightEnergy = opacity * 1.8f;
            _light.OmniRange = 3.5f;
        }
        if (_sandnadoMarkerState.SpawnColumn)
            SpawnSandnadoColumnChild();
        if (_sandnadoMarkerState.Finished)
        {
            RecordImpact(GlobalPosition, false);
            QueueFree();
        }
    }

    private void SpawnSandnadoColumnChild()
    {
        if (IsNetworkProxy) return;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null || main.Network?.IsClient == true)
            return;
        int columnDamage = SandnadoProjectileState.ColumnDamage(
            main.IsExpertOrMaster);
        spawner.SpawnHostileProjectile(
            GlobalPosition, Vector3.Zero, BoltColor, columnDamage,
            Mathf.Max(0.75f, _sandnadoColumnWidthWorld * 0.5f),
            SandnadoProjectileState.SandnadoDurationSeconds,
            TargetPlayer, "Projectile_657", 1,
            SandnadoProjectileState.SnapPixelSize, 1f, true,
            BannerSource, this);
    }

    private void StepSandnadoColumnTick()
    {
        if (!_sandnadoColumnLayoutReady)
            InitializeSandnadoColumnLayout();
        _sandnadoColumnState = SandnadoProjectileState.StepSandnado(
            _sandnadoColumnState);
        float opacity = SandnadoProjectileState.SandnadoOpacity(
            _sandnadoColumnState.Ticks);
        UpdateSandnadoColumnVisuals(opacity);
        ApplySandnadoColumnDamage();
        if (_sandnadoColumnState.Finished)
        {
            RecordImpact(GlobalPosition, false);
            QueueFree();
        }
    }

    private void UpdateSandnadoColumnVisuals(float opacity)
    {
        _sandnadoVisualPhase += 0.17f;
        float radius = _sandnadoColumnWidthWorld * 0.16f + 0.05f;
        int count = _sandnadoLayers.Count;
        for (int i = 0; i < count; i++)
        {
            var layer = _sandnadoLayers[i];
            if (!GodotObject.IsInstanceValid(layer.Mesh)) continue;
            float t = layer.VerticalT;
            float y = -_sandnadoColumnHeightWorld * 0.5f +
                t * _sandnadoColumnHeightWorld;
            float angle = _sandnadoVisualPhase + i * 0.85f;
            float taper = 1f - Mathf.Abs(t - 0.5f) * 0.55f;
            layer.Mesh.Position = new Vector3(
                Mathf.Cos(angle) * radius * taper, y,
                Mathf.Sin(angle) * radius * taper);
            float profile = t <= 0.5f ? t * 2f : 2f - t * 2f;
            float scale = 0.85f + (t - 0.15f) * 0.4f;
            layer.Mesh.Scale = Vector3.One * Mathf.Clamp(scale, 0.75f, 1.25f);
            float layerOpacity = (0.35f + 0.65f * profile) * opacity;
            layer.Material.AlbedoColor = new Color(
                1.0f, 0.76f, 0.30f, layerOpacity);
            layer.Mesh.Visible = opacity > 0.02f;
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 1.3f * opacity;
    }

    private void ApplySandnadoColumnDamage()
    {
        if (IsNetworkProxy || Damage <= 0 || TargetPlayer == null ||
            !GodotObject.IsInstanceValid(TargetPlayer) || TargetPlayer.IsDead)
            return;
        Vector3 playerCenter = TargetPlayer.GlobalPosition + Vector3.Up * 0.8f;
        if (playerCenter.Y < _sandnadoColumnMinY ||
            playerCenter.Y > _sandnadoColumnMaxY)
            return;
        Vector2 horizontal = new(
            playerCenter.X - GlobalPosition.X,
            playerCenter.Z - GlobalPosition.Z);
        float hitRadius = _sandnadoColumnWidthWorld * 0.5f + 0.35f;
        if (horizontal.LengthSquared() > hitRadius * hitRadius) return;
        Vector3 knockback = horizontal.LengthSquared() > 0.0001f
            ? new Vector3(horizontal.X, 0f, horizontal.Y).Normalized()
            : Vector3.Right;
        TargetPlayer.TakeDamage(
            TargetPlayer.BannerDamage(BannerSource, Damage, incoming: true),
            knockback, SandnadoProjectileState.Knockback, DamageType.Contact,
            VanillaDeathMessages.ForHazardProjectile(this));
    }

    /// <summary>Deterministic test hook: advance AI_127/128 ticks directly.</summary>
    public void AdvanceSandnadoForTest(int ticks)
    {
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (_sandnadoMarker)
                StepSandnadoMarkerTick();
            else if (_sandnadoColumn)
                StepSandnadoColumnTick();
            else
                return;
        }
    }

    /// <summary>Resolve the banner family from a vanilla-style parent source: child projectiles
    /// inherit their parent projectile's family, and projectiles fired by an entity use its TypeId.</summary>
    public static string InheritBannerSource(Node? source, string explicitSource = "")
    {
        if (!string.IsNullOrEmpty(explicitSource)) return explicitSource;
        return source switch
        {
            BossHazardProjectile projectile => projectile.BannerSource,
            Entity entity => entity.TypeId,
            _ => string.Empty,
        };
    }

    /// <summary>Spawn a secondary hostile projectile that inherits this projectile's banner family.</summary>
    public BossHazardProjectile? SpawnChild(Vector3 origin, Vector3 velocity, Color color, int damage,
        float radius = 0.35f, float lifeSeconds = 5f, string spriteName = "", int spriteFrames = 1,
        float spritePixel = 0.03f, float spriteFps = 8f, bool disableTerrainCollision = false)
    {
        Main? main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        return main.SpawnManager?.SpawnHostileProjectile(origin, velocity, color, damage, radius, lifeSeconds,
            TargetPlayer, spriteName, spriteFrames, spritePixel, spriteFps, disableTerrainCollision,
            BannerSource, this);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (!IsNetworkProxy && NetId > 0 && GetTree()?.CurrentScene is Main main)
            main.Network?.NotifyBossProjectileRemoved(this);
    }

    private static void PlayResolvedCue(string cueName, Vector3 position)
    {
        if (SoundManager.TryPlayLegacyNamedCue(cueName, position)) return;
        SoundManager.PlaySoundIdStyle(cueName, position);
    }

    private void PlayKillCueOnce()
    {
        if (KillCuePlayed || string.IsNullOrEmpty(KillCueName)) return;
        KillCuePlayed = true;
        KillCuePosition = GlobalPosition;
        PlayResolvedCue(KillCueName, KillCuePosition);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!SpawnSoundPlayed &&
            (!string.IsNullOrEmpty(SpawnSoundName) || !string.IsNullOrEmpty(SpawnTrackedSoundName)))
        {
            SpawnSoundPlayed = true;
            SpawnSoundPosition = GlobalPosition;
            if (!string.IsNullOrEmpty(SpawnTrackedSoundName))
                SoundManager.PlayTrackedSoundIdStyle(SpawnTrackedSoundName, SpawnSoundPosition);
            else
                PlayResolvedCue(SpawnSoundName, SpawnSoundPosition);
        }
        if (VanillaNpc522 || SpriteName == "NPC_522")
        {
            if (!VanillaNpc522)
                ConfigureVanillaNpc522FromCurrentVelocity();
            StepVanillaNpc522Runtime(dt);
            return;
        }
        if (VanillaNpc523 || SpriteName == "NPC_523")
        {
            if (!VanillaNpc523)
                ConfigureVanillaNpc523(null);
            StepVanillaNpc523Runtime(dt);
            return;
        }
        if (VanillaNpc371 || SpriteName == "NPC_371")
        {
            if (!VanillaNpc371)
                ConfigureVanillaNpc371();
            StepVanillaNpc371Runtime(dt);
            return;
        }
        if (TreeShakeProjectileId != 0)
        {
            StepTreeShakePhysics(dt);
            return;
        }
        if (VanillaProjectile537)
        {
            StepVanillaProjectile537Runtime(dt);
            return;
        }
        bool is264 = VanillaProjectile264 || SpriteName == "Projectile_264";
        if (is264)
            VanillaProjectile264 = true;
        if (_sandnadoMarker || _sandnadoColumn)
        {
            _sandnadoAccumulator += dt * 60f;
            int steps = (int)_sandnadoAccumulator;
            if (steps <= 0) return;
            _sandnadoAccumulator -= steps;
            if (steps > 10) steps = 10;
            for (int i = 0; i < steps; i++)
            {
                if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
                    return;
                if (_sandnadoMarker)
                    StepSandnadoMarkerTick();
                else if (_sandnadoColumn)
                    StepSandnadoColumnTick();
            }
            return;
        }
        if (is264)
            StepVanillaProjectile264(dt);
        _age += dt;
        if (_age >= LifeSeconds)
        {
            RecordImpact(GlobalPosition, false);
            PlayKillCueOnce();
            QueueFree();
            return;
        }
        if (DukeTornadoKind > 0 && _dukeTornadoState.Ai1 > 0)
        {
            _dukeTornadoAccumulator += dt * 60f;
            int steps = (int)_dukeTornadoAccumulator;
            if (steps > 0)
            {
                _dukeTornadoAccumulator -= steps;
                if (steps > 10) steps = 10;
                StepDukeTornadoRuntimeTicks(steps);
            }
        }
        if (VanillaProjectile1001)
            StepVanillaProjectile1001(dt);
        if (VanillaProjectile836)
            StepVanillaProjectile836(dt);
        if (VanillaProjectile539)
            StepVanillaProjectile539(dt);
        if (VanillaProjectile574)
            StepVanillaProjectile574(dt);
        if (VanillaProjectile538 && !StepVanillaProjectile538(dt))
            return;
        if (VanillaProjectile573)
            StepVanillaProjectile573Runtime(dt);
        if (ArcGravity > 0f && _age >= ArcGravityDelaySeconds)
            Velocity += Vector3.Down * ArcGravity * dt;
        if (DragPerSecond > 0f && _age >= DragStartSeconds)
            Velocity *= Mathf.Exp(-DragPerSecond * dt);
        if (SpeedGrowthFactorPerTick != 1f &&
            _age >= SpeedGrowthStartSeconds && _age < SpeedGrowthEndSeconds)
            Velocity = ApplySpeedGrowthForFrame(Velocity, SpeedGrowthFactorPerTick, dt);
        if (HomingTurnRatePerSecond > 0f && _age >= HomingDelaySeconds && TargetPlayer != null &&
            GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 targetPoint = TargetPlayer.GlobalPosition + Vector3.Up * 0.75f;
            Vector3 toTarget = targetPoint - GlobalPosition;
            if (toTarget.LengthSquared() > 0.0001f &&
                (HomingMinDistance <= 0f || toTarget.Length() > HomingMinDistance))
            {
                float speed = HomingTargetSpeed > 0f ? HomingTargetSpeed : Velocity.Length();
                Vector3 desired = toTarget.Normalized() * speed;
                Velocity = Velocity.Lerp(desired, Mathf.Clamp(HomingTurnRatePerSecond * dt, 0f, 1f));
            }
        }
        Vector3 next = GlobalPosition + Velocity * dt;

        // Terrain collision (avoid passing through solid voxels): use short physics ray on layer 1.
        if (!DisableTerrainCollision)
        {
            var space = GetWorld3D()?.DirectSpaceState;
            if (space != null)
            {
                _excludeRids.Clear();
                if (TargetPlayer != null) _excludeRids.Add(TargetPlayer.GetRid());
                _rayQuery.From = GlobalPosition;
                _rayQuery.To = next;
                _rayQuery.Exclude = _excludeRids;
                var hit = space.IntersectRay(_rayQuery);
                if (hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity)
                {
                    RecordImpact(next, false);
                    PlayKillCueOnce();
                    QueueFree();
                    return;
                }
            }
        }
        GlobalPosition = next;
        if (!VanillaProjectile836 && !VanillaProjectile539 &&
            !VanillaProjectile574 && !Vanilla576Marker && !VanillaProjectile264 &&
            _model3d != null && GodotObject.IsInstanceValid(_model3d))
            _model3d.RotateY(dt * 2.2f);

        if (Armed && TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Player hitPlayer = TargetPlayer;
            Vector3 center = hitPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= Radius + 0.75f)
            {
                Vector3 dir = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                if (Damage > 0)
                    hitPlayer.TakeDamage(hitPlayer.BannerDamage(BannerSource, Damage, incoming: true),
                        dir, 3.5f, HitDamageType, VanillaDeathMessages.ForHazardProjectile(this));
                if (GodotObject.IsInstanceValid(hitPlayer) && !hitPlayer.IsDead)
                    ApplyHitBuffs(hitPlayer);
                // Projectile 264 has vanilla penetrate=-1: it persists through a hit.
                if (!is264)
                {
                    RecordImpact(GlobalPosition, true);
                    PlayKillCueOnce();
                    QueueFree();
                }
            }
        }
    }

    private bool IsFullShimmerAtProjectile264Bottom(float px)
    {
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        var fluids = main?.FluidSystem;
        if (fluids == null) return false;
        // Projectile.cs 24013-24015 samples Center.X and position.Y + height.
        Vector3 bottom = GlobalPosition + Vector3.Down * (20f * px);
        if (fluids.GetFluidAt(bottom) != FluidType.Shimmer) return false;
        int level = fluids.GetSimulationLevelAt(bottom);
        return level == 0 || level >= FluidSystem.MaxCellLevel;
    }

    private void StepVanillaProjectile264(float dt)
    {
        _vanilla264Accumulator += dt * 60f;
        int steps = (int)_vanilla264Accumulator;
        if (steps <= 0) return;
        _vanilla264Accumulator -= steps;
        if (steps > 10) steps = 10;
        float px = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        for (int i = 0; i < steps; i++)
        {
            float vxPx = Velocity.X / (px * 60f);
            float vyScreenPx = -Velocity.Y / (px * 60f);
            bool shimmer = vyScreenPx > 0f && IsFullShimmerAtProjectile264Bottom(px);
            _vanilla264State = StepProjectile264State(_vanilla264State, vxPx,
                vyScreenPx, shimmer);
            if (_vanilla264State.ShimmerFlippedThisTick)
            {
                Velocity = new Vector3(Velocity.X, -Velocity.Y, Velocity.Z);
                _vanilla264ShimmerFlips++;
            }
            float finalVyScreenPx = -Velocity.Y / (px * 60f);
            if (finalVyScreenPx > 0f)
            {
                _vanilla264DustTicks++;
                if (main != null && main.Network?.IsClient != true)
                {
                    // Projectile.cs 64108-64119: Dust 54 at bottom, noGravity,
                    // alpha 38, scale 0.95, velocity damped 0.1 + -old*0.25.
                    Vector3 bottom = GlobalPosition + Vector3.Down * (18f * px);
                    VanillaDustBurst.Spawn(main, bottom, 54, 1, 0.25f, 0.12f,
                        0.35f, 0.95f, "rain_nimbus_trail_dust", noGravity: true);
                }
            }
            if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
                _sprite.Rotation = new Vector3(0f, 0f, -_vanilla264State.RotationRadians);
        }
    }

    private void InitializeTreeShakePhysics()
    {
        if (_treeShakeInitialized) return;
        _treeShakeInitialized = true;
        float pxToWorld = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        // Velocity is stored in world units/s; AI_016/AI_25 work in pixels/tick,
        // with Godot +Y up and vanilla screen +Y down (so vanilla Y is negated).
        _treeShakeVelocityPx = Velocity / (pxToWorld * 60f);
    }

    private void StepTreeShakePhysics(float dt)
    {
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main?.Terrain == null) return;
        _treeShakeAccumulator += dt * 60f;
        int steps = (int)_treeShakeAccumulator;
        if (steps <= 0) return;
        _treeShakeAccumulator -= steps;
        steps = Math.Min(steps, 10);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        float pxToWorld = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        InitializeTreeShakePhysics();
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepTreeShakeTick(main, tool, pxToWorld)) return;
        }
        Velocity = _treeShakeVelocityPx * (pxToWorld * 60f);
    }

    /// <summary>Deterministic test hook: advance exactly N vanilla fixed 60Hz projectile ticks.</summary>
    public void AdvanceTreeShakeForTest(int ticks)
    {
        if (TreeShakeProjectileId == 0) return;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main?.Terrain == null) return;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        float pxToWorld = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        InitializeTreeShakePhysics();
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (!StepTreeShakeTick(main, tool, pxToWorld)) return;
        }
        Velocity = _treeShakeVelocityPx * (pxToWorld * 60f);
    }

    private bool StepTreeShakeTick(Main main, VoxelTool tool, float pxToWorld)
    {
        TreeShakeTicksProcessed++;
        if (TreeShakeProjectileId == TreeShakeRules.BeeHiveProjectileId)
            return StepTreeShakeBeeHiveTick(main, tool, pxToWorld);
        return StepTreeShakeBombTick(main, tool, pxToWorld);
    }

    private bool StepTreeShakeBombTick(Main main, VoxelTool tool, float pxToWorld)
    {
        if (TreeShakeTimeLeftTicks <= 3)
        {
            ExplodeTreeShakeBomb(main, pxToWorld);
            return false;
        }

        // AI_016_Bombs: ai[0] increments before the 5-tick idle window. After it,
        // gravity is +0.2 px/tick^2 (down) and grounded horizontal speed decays 0.97.
        _treeShakeAi0 += 1f;
        if (_treeShakeAi0 > 5f)
        {
            if (_treeShakeGrounded)
            {
                _treeShakeVelocityPx.X *= 0.97f;
                _treeShakeVelocityPx.Z *= 0.97f;
            }
            _treeShakeVelocityPx.Y -= 0.2f;
        }
        _treeShakeAi0 = Math.Min(_treeShakeAi0, 10f);

        float lastVx = _treeShakeVelocityPx.X;
        float lastVy = _treeShakeVelocityPx.Y;
        float lastVz = _treeShakeVelocityPx.Z;
        Vector3 pos = GlobalPosition;
        Vector3 delta = _treeShakeVelocityPx * pxToWorld;
        float half = 7f * pxToWorld;
        bool hitX = false, hitY = false, hitZ = false;

        if (MathF.Abs(delta.X) > 0.00001f)
        {
            pos.X += delta.X;
            if (BoxHitsSolid(main, tool, pos, half)) { pos.X -= delta.X; hitX = true; }
        }
        if (MathF.Abs(delta.Z) > 0.00001f)
        {
            pos.Z += delta.Z;
            if (BoxHitsSolid(main, tool, pos, half)) { pos.Z -= delta.Z; hitZ = true; }
        }
        bool landed = false;
        if (MathF.Abs(delta.Y) > 0.00001f)
        {
            pos.Y += delta.Y;
            if (BoxHitsSolid(main, tool, pos, half))
            {
                if (lastVy < 0f && TrySnapAboveFloor(main, tool, pos, half, out Vector3 snapped))
                {
                    pos = snapped;
                    landed = true;
                }
                else
                {
                    pos.Y -= delta.Y;
                }
                hitY = true;
            }
        }
        if (hitX) _treeShakeVelocityPx.X = lastVx * -0.4f;
        if (hitZ) _treeShakeVelocityPx.Z = lastVz * -0.4f;
        if (hitY)
        {
            if (lastVy > 0f)
                _treeShakeVelocityPx.Y = 0f;
            else if (lastVy < -0.7f)
                _treeShakeVelocityPx.Y = -lastVy * 0.4f;
            else
                _treeShakeVelocityPx.Y = 0f;
        }
        _treeShakeGrounded = landed && _treeShakeVelocityPx.Y <= 0f;
        GlobalPosition = pos;

        TreeShakeTimeLeftTicks--;
        if (WorldPlan.GetGoodWorld && WorldPlan.NoTrapsWorld && !WorldPlan.TenthAnniversaryWorld)
            TreeShakeTimeLeftTicks--;
        TreeShakeTimeLeftTicks = Math.Max(0, TreeShakeTimeLeftTicks);
        if (TreeShakeTimeLeftTicks <= 0)
        {
            ExplodeTreeShakeBomb(main, pxToWorld);
            return false;
        }
        return true;
    }

    private bool StepTreeShakeBeeHiveTick(Main main, VoxelTool tool, float pxToWorld)
    {
        if (TreeShakeTimeLeftTicks <= 0)
        {
            BreakTreeShakeBeeHive(main, wet: false);
            return false;
        }
        // Vanilla AI_25: once landed (not moving down), velocity.X == 0 picks a roll
        // direction; then horizontal speed accelerates by 0.05 px/tick up to 7 px/tick
        // and gravity is +0.3 px/tick^2.
        if (_treeShakeAi0 != 0f && _treeShakeVelocityPx.Y >= 0f &&
            _treeShakeVelocityPx.X == 0f)
        {
            ChooseTreeShakeHiveDirection(main, tool);
        }
        _treeShakeAi0 = 1f;
        _treeShakeVelocityPx.Y = Math.Max(_treeShakeVelocityPx.Y, -16f);
        if (_treeShakeVelocityPx.Y >= -6f)
        {
            if (_treeShakeVelocityPx.X > 0f && _treeShakeVelocityPx.X < 7f)
                _treeShakeVelocityPx.X += 0.05f;
            if (_treeShakeVelocityPx.X < 0f && _treeShakeVelocityPx.X > -7f)
                _treeShakeVelocityPx.X -= 0.05f;
        }
        _treeShakeVelocityPx.Y -= 0.3f;

        float lastVy = _treeShakeVelocityPx.Y;
        Vector3 pos = GlobalPosition;
        Vector3 delta = _treeShakeVelocityPx * pxToWorld;
        float half = 15.5f * pxToWorld;
        if (MathF.Abs(delta.X) > 0.00001f)
        {
            pos.X += delta.X;
            if (BoxHitsSolid(main, tool, pos, half))
            {
                // Vanilla type 655 dies on any horizontal tile collision.
                BreakTreeShakeBeeHive(main, wet: IsWet(main, GlobalPosition));
                return false;
            }
        }
        if (MathF.Abs(delta.Z) > 0.00001f)
        {
            pos.Z += delta.Z;
            if (BoxHitsSolid(main, tool, pos, half))
            {
                BreakTreeShakeBeeHive(main, wet: IsWet(main, GlobalPosition));
                return false;
            }
        }
        bool landed = false;
        if (MathF.Abs(delta.Y) > 0.00001f)
        {
            pos.Y += delta.Y;
            if (BoxHitsSolid(main, tool, pos, half))
            {
                if (lastVy < 0f && TrySnapAboveFloor(main, tool, pos, half, out Vector3 snapped))
                {
                    pos = snapped;
                    landed = true;
                }
                else
                {
                    pos.Y -= delta.Y;
                }
                if (lastVy < -5f)
                    _treeShakeVelocityPx.Y = -lastVy * 0.2f;
                else
                    _treeShakeVelocityPx.Y = 0f;
            }
        }
        _treeShakeGrounded = landed && _treeShakeVelocityPx.Y >= 0f;
        TreeShakeHiveGrounded = _treeShakeGrounded;
        GlobalPosition = pos;

        if (IsWet(main, GlobalPosition))
        {
            BreakTreeShakeBeeHive(main, wet: true);
            return false;
        }
        TreeShakeTimeLeftTicks--;
        if (TreeShakeTimeLeftTicks <= 0)
        {
            BreakTreeShakeBeeHive(main, wet: false);
            return false;
        }
        return true;
    }

    private void ChooseTreeShakeHiveDirection(Main main, VoxelTool tool)
    {
        if (main.Terrain == null) return;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        bool SolidColumn(float offsetX)
        {
            int cx = Mathf.FloorToInt(local.X + offsetX);
            int cz = Mathf.FloorToInt(local.Z);
            int cy0 = Mathf.FloorToInt(local.Y - 15.5f / 16f);
            for (int dy = 0; dy <= 1; dy++)
            {
                int model = (int)tool.GetVoxel(new Vector3I(cx, cy0 + dy, cz));
                if (Blocks.IsSolidModel(model)) return true;
            }
            return false;
        }
        bool left = SolidColumn(-1.47f) || SolidColumn(-2.47f) || SolidColumn(-3.47f);
        bool right = SolidColumn(1.47f) || SolidColumn(2.47f) || SolidColumn(3.47f);
        if (!left && !right)
        {
            if (Mathf.FloorToInt(local.X) % 2 == 0)
                left = true;
            else
                right = true;
        }
        _treeShakeVelocityPx.X = left ? 0.5f : -0.5f;
    }

    private static bool IsWet(Main main, Vector3 worldPos)
    {
        FluidType fluid = main.FluidSystem?.GetFluidAt(worldPos) ?? FluidType.None;
        return fluid is FluidType.Water or FluidType.Honey;
    }

    private void BreakTreeShakeBeeHive(Main main, bool wet)
    {
        if (TreeShakeHiveBroken) return;
        TreeShakeHiveBroken = true;
        TreeShakeHiveGrounded = false;
        var player = TargetPlayer ?? main.Player;
        if (player != null && GodotObject.IsInstanceValid(player))
        {
            TreeShakeSpawnedBees = player.BreakTreeShakeHive(GlobalPosition, wet);
            TreeShakeDroppedHiveCount = player.LastTreeShakeHiveDropCount;
        }
        RecordImpact(GlobalPosition, false);
        QueueFree();
    }

    private static bool TrySnapAboveFloor(Main main, VoxelTool tool, Vector3 candidateWorld,
        float halfWorld, out Vector3 snapped)
    {
        snapped = candidateWorld;
        if (main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(candidateWorld);
        float halfLocal = halfWorld / Constants.BlockSize;
        int floorY = Mathf.FloorToInt(local.Y - halfLocal + 0.0001f);
        int minX = Mathf.FloorToInt(local.X - halfLocal + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfLocal - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - halfLocal + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + halfLocal - 0.0001f);
        bool solidFloor = false;
        for (int z = minZ; z <= maxZ && !solidFloor; z++)
            for (int x = minX; x <= maxX && !solidFloor; x++)
                if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, floorY, z))))
                    solidFloor = true;
        if (!solidFloor) return false;
        local.Y = floorY + 1f + halfLocal + 0.0005f;
        snapped = main.Terrain.ToGlobal(local);
        return true;
    }

    private static bool BoxHitsSolid(Main main, VoxelTool tool, Vector3 worldCenter, float halfWorld)
    {
        if (main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldCenter);
        float halfLocal = halfWorld / Constants.BlockSize;
        const float epsilon = 0.0001f;
        int minX = Mathf.FloorToInt(local.X - halfLocal + epsilon);
        int maxX = Mathf.FloorToInt(local.X + halfLocal - epsilon);
        int minY = Mathf.FloorToInt(local.Y - halfLocal + epsilon);
        int maxY = Mathf.FloorToInt(local.Y + halfLocal - epsilon);
        int minZ = Mathf.FloorToInt(local.Z - halfLocal + epsilon);
        int maxZ = Mathf.FloorToInt(local.Z + halfLocal - epsilon);
        for (int z = minZ; z <= maxZ; z++)
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (Blocks.IsSolidModel(model)) return true;
                }
        return false;
    }

    private void ExplodeTreeShakeBomb(Main main, float pxToWorld)
    {
        if (TreeShakeExploded) return;
        TreeShakeExploded = true;
        TreeShakeHiveGrounded = false;
        Vector3 center = GlobalPosition;
        bool trapBomb = TreeShakeProjectileId == TreeShakeRules.TrapBombProjectileId;
        int baseDamage = TreeShakeConfiguredBaseDamage;
        TreeShakeLastExplosionBaseDamage = baseDamage;
        TreeShakeLastExplosionRadiusTiles = trapBomb ? TreeShakeRules.TrapBombExplosionRadiusTiles : 0;
        SoundManager.PlayLegacyNamedCue("Item_14");
        SpawnTreeShakeBombFlash(main, center, BoltColor, trapBomb ? 1f : 0.82f);

        float explosionRadius = TreeShakeRules.BombExplosionBoxPx * 0.5f * pxToWorld;
        var player = TargetPlayer ?? main.Player;
        if (player != null && GodotObject.IsInstanceValid(player) && !player.IsDead)
        {
            Vector3 playerCenter = player.GlobalPosition + Vector3.Up * 0.75f;
            if (playerCenter.DistanceTo(center) <= explosionRadius + 0.55f)
            {
                // Player.TakeDamage applies vanilla Main.DamageVar centrally for Contact damage.
                Vector3 dir = playerCenter - center;
                dir.Y = 0f;
                if (dir.LengthSquared() < 0.0001f) dir = Vector3.Right;
                player.TakeDamage(baseDamage, dir.Normalized(), 8f, DamageType.Contact,
                    VanillaDeathMessages.ForHazardProjectile(this));
            }
        }
        // TrapBomb is friendly+hostile in vanilla and damages hostile NPCs too;
        // HappyBomb (friendly=false) does not hit hostile enemies.
        if (trapBomb && GetTree() != null)
        {
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not IDamageable target || node is not Node3D targetNode ||
                    target.IsDead || !GodotObject.IsInstanceValid(targetNode))
                    continue;
                Vector3 targetCenter = targetNode.GlobalPosition + Vector3.Up * 0.6f;
                float distance = targetCenter.DistanceTo(center);
                if (distance > explosionRadius + 0.55f) continue;
                Vector3 dir = targetCenter - center;
                dir.Y = 0f;
                if (dir.LengthSquared() < 0.0001f) dir = Vector3.Right;
                target.TakeDamage(RollTreeShakeDamage(baseDamage), dir.Normalized(), 8f, DamageType.Contact);
            }
        }
        if (trapBomb && player != null && GodotObject.IsInstanceValid(player))
            player.ExplodeTreeShakeArea(center, TreeShakeRules.TrapBombExplosionRadiusTiles);
        RecordImpact(center, false);
        QueueFree();
    }

    private static int RollTreeShakeDamage(int baseDamage)
    {
        float variance = 1f + GD.RandRange(-15, 15) * 0.01f;
        return Math.Max(1, (int)Math.Round(baseDamage * variance));
    }

    private static void SpawnTreeShakeBombFlash(Main main, Vector3 center, Color color, float scale)
    {
        var parent = (Node?)main ?? main.GetParent();
        if (parent == null || !GodotObject.IsInstanceValid(parent)) return;
        Color flashColor = color.Lerp(new Color(1f, 0.92f, 0.68f), 0.55f);
        var flash = new MeshInstance3D
        {
            Name = "TreeShakeBombFlash",
            Mesh = new SphereMesh { Radius = 0.55f * scale, Height = 1.1f * scale },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(flashColor.R, flashColor.G, flashColor.B, 0.55f),
                EmissionEnabled = true,
                Emission = flashColor,
                EmissionEnergyMultiplier = 3f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(flash);
        flash.GlobalPosition = center;
        var timer = new Timer { WaitTime = 0.24f, OneShot = true, Autostart = true };
        flash.AddChild(timer);
        timer.Timeout += flash.QueueFree;
    }

    private bool HasTerrainLineOfSight(Vector3 from, Vector3 to)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return true;
        _excludeRids.Clear();
        if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer))
            _excludeRids.Add(TargetPlayer.GetRid());
        _rayQuery.From = from;
        _rayQuery.To = to;
        _rayQuery.Exclude = _excludeRids;
        var hit = space.IntersectRay(_rayQuery);
        return hit.Count == 0 ||
            hit["collider"].AsGodotObject() is Entity;
    }

    /// <summary>Vanilla Projectile 574 AI_102 parent-follow and cyclic 576 firing.</summary>
    private void StepVanillaProjectile574(float dt)
    {
        if (_vanilla574ParentKilled) return;
        float pixel = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        if (!_vanilla574Initialized)
        {
            _vanilla574Initialized = true;
            _vanilla574State = new NebulaOrbAi102.State
            {
                VelocityXPx = Velocity.X / (pixel * 60f),
                VelocityYScreenPx = -Velocity.Y / (pixel * 60f),
            };
        }
        _vanilla574Accumulator += dt * 60f;
        int steps = (int)_vanilla574Accumulator;
        if (steps <= 0) return;
        _vanilla574Accumulator -= steps;
        if (steps > 8) steps = 8;
        var parent = ParentEntity as entities.enemies.LunarEnemy;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        for (int step = 0; step < steps; step++)
        {
            bool parentActive = parent != null &&
                GodotObject.IsInstanceValid(parent) &&
                !parent.IsQueuedForDeletion() &&
                !parent.IsDead &&
                parent.TypeId == "NebulaBrain";
            Vector3 parentPos = parentActive && parent != null
                ? parent.GlobalPosition
                : GlobalPosition;
            float parentMoveX = 0f;
            float parentMoveY = 0f;
            if (parentActive)
            {
                if (!_vanilla574HasParentPos)
                {
                    _vanilla574HasParentPos = true;
                    _vanilla574LastParentPos = parentPos;
                }
                else if (step == 0)
                {
                    Vector3 delta = parentPos - _vanilla574LastParentPos;
                    parentMoveX = delta.X / pixel;
                    parentMoveY = -delta.Y / pixel;
                    _vanilla574LastParentPos = parentPos;
                }
            }
            bool targetActive = TargetPlayer != null &&
                GodotObject.IsInstanceValid(TargetPlayer);
            Vector3 targetCenter = targetActive && TargetPlayer != null
                ? TargetPlayer.GlobalPosition + Vector3.Up * 0.7f
                : GlobalPosition;
            bool canHit = targetActive && TargetPlayer != null &&
                !TargetPlayer.IsDead &&
                HasTerrainLineOfSight(GlobalPosition, targetCenter);
            var ctx = new NebulaOrbAi102.Context
            {
                ParentActive = parentActive,
                ParentCenterXPx = parentPos.X / pixel,
                ParentCenterYScreenPx = -parentPos.Y / pixel,
                ParentMoveXPx = parentMoveX,
                ParentMoveYScreenPx = parentMoveY,
                SelfCenterXPx = GlobalPosition.X / pixel,
                SelfCenterYScreenPx = -GlobalPosition.Y / pixel,
                TargetAvailable = targetActive,
                TargetCenterXPx = targetCenter.X / pixel,
                TargetCenterYScreenPx = -targetCenter.Y / pixel,
                CanHitTarget = canHit,
            };
            _vanilla574State = NebulaOrbAi102.Step(
                _vanilla574State, ctx, _vanilla574Events,
                (min, max) => GD.RandRange(min, max - 1));
            if (_vanilla574Events.ParentKilled)
            {
                _vanilla574ParentKilled = true;
                QueueFree();
                return;
            }
            if (_vanilla574Events.FollowShiftXPx != 0f ||
                _vanilla574Events.FollowShiftYScreenPx != 0f)
            {
                GlobalPosition += new Vector3(
                    _vanilla574Events.FollowShiftXPx * pixel,
                    -_vanilla574Events.FollowShiftYScreenPx * pixel, 0f);
            }
            if (_vanilla574Events.Fire576)
                SpawnVanilla576(main, pixel, _vanilla574Events.LaunchVelocityXPx,
                    _vanilla574Events.LaunchVelocityYScreenPx);
        }
        Velocity = new Vector3(
            _vanilla574State.VelocityXPx * pixel * 60f,
            -_vanilla574State.VelocityYScreenPx * pixel * 60f, 0f);
    }

    private void SpawnVanilla576(Main? main, float pixel, float vxPx, float vyScreenPx)
    {
        if (main?.SpawnManager == null) return;
        string diff = main.WorldDifficulty ?? "Classic";
        int damage = diff is "Expert" or "Master" or "Legendary"
            ? NebulaOrbAi102.ExpertDamage
            : NebulaOrbAi102.ClassicDamage;
        int updateSteps = NebulaOrbAi102.SpawnedExtraUpdates + 1;
        Vector3 worldVelocity = new(
            vxPx * updateSteps * pixel * 60f,
            -vyScreenPx * updateSteps * pixel * 60f, 0f);
        var projectile = main.SpawnManager.SpawnHostileProjectile(
            GlobalPosition, worldVelocity, new Color(0.7f, 0.3f, 0.9f),
            damage, 0.18f, NebulaOrbAi102.SpawnedLifeTicks / 60f,
            TargetPlayer, "", 1, pixel, 0f, false, "NebulaBrain", this);
        if (projectile == null) return;
        projectile.Vanilla576Marker = true;
        projectile.ArcGravity = 0f;
        projectile.DragPerSecond = 0f;
        _vanilla574ShotsFired++;
    }

    /// <summary>Vanilla Projectile 539 AI_102 parent-follow then launch steering.</summary>
    private void StepVanillaProjectile539(float dt)
    {
        float pixel = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        if (!_vanilla539Initialized)
        {
            _vanilla539Initialized = true;
            _vanilla539State = new StardustSeedAi102.State
            {
                VelocityXPx = Velocity.X / (pixel * 60f),
                VelocityYScreenPx = -Velocity.Y / (pixel * 60f),
            };
        }
        _vanilla539Accumulator += dt * 60f;
        int steps = (int)_vanilla539Accumulator;
        if (steps <= 0) return;
        _vanilla539Accumulator -= steps;
        if (steps > 8) steps = 8;
        var parent = ParentEntity as entities.enemies.LunarEnemy;
        for (int step = 0; step < steps; step++)
        {
            bool parentActive = parent != null &&
                GodotObject.IsInstanceValid(parent) &&
                !parent.IsQueuedForDeletion() &&
                parent.TypeId == "StardustFlowInvader";
            Vector3 parentPos = parentActive && parent != null
                ? parent.GlobalPosition
                : GlobalPosition;
            float parentMoveX = 0f;
            float parentMoveY = 0f;
            if (parentActive)
            {
                if (!_vanilla539HasParentPos)
                {
                    _vanilla539HasParentPos = true;
                    _vanilla539LastParentPos = parentPos;
                }
                else if (step == 0)
                {
                    Vector3 delta = parentPos - _vanilla539LastParentPos;
                    parentMoveX = delta.X / pixel;
                    parentMoveY = -delta.Y / pixel;
                    _vanilla539LastParentPos = parentPos;
                }
            }
            bool targetActive = TargetPlayer != null &&
                GodotObject.IsInstanceValid(TargetPlayer);
            Vector3 targetCenter = targetActive && TargetPlayer != null
                ? TargetPlayer.GlobalPosition + Vector3.Up * 0.7f
                : parentPos;
            var ctx = new StardustSeedAi102.Context
            {
                ParentActive = parentActive,
                ParentCenterXPx = parentPos.X / pixel,
                ParentCenterYScreenPx = -parentPos.Y / pixel,
                ParentMoveXPx = parentMoveX,
                ParentMoveYScreenPx = parentMoveY,
                SelfCenterXPx = GlobalPosition.X / pixel,
                SelfCenterYScreenPx = -GlobalPosition.Y / pixel,
                TargetCenterXPx = targetCenter.X / pixel,
                TargetCenterYScreenPx = -targetCenter.Y / pixel,
            };
            _vanilla539State = StardustSeedAi102.Step(
                _vanilla539State, ctx, _vanilla539Events,
                (min, max) => GD.RandRange(min, max - 1));
            if (_vanilla539Events.FollowShiftXPx != 0f ||
                _vanilla539Events.FollowShiftYScreenPx != 0f)
            {
                GlobalPosition += new Vector3(
                    _vanilla539Events.FollowShiftXPx * pixel,
                    -_vanilla539Events.FollowShiftYScreenPx * pixel, 0f);
            }
            if (_vanilla539Events.ParentLost)
                _vanilla539ParentLost = true;
            if (_vanilla539Events.Launched)
                _vanilla539Launched = true;
        }
        Velocity = new Vector3(
            _vanilla539State.VelocityXPx * pixel * 60f,
            -_vanilla539State.VelocityYScreenPx * pixel * 60f, 0f);
    }

    /// <summary>Vanilla Projectile 836 AI_112 wind/target steering.</summary>
    private void StepVanillaProjectile836(float dt)
    {
        float pixel = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        if (!_vanilla836Initialized)
        {
            _vanilla836Initialized = true;
            _vanilla836State = new DandelionSeedAi112.State
            {
                VelocityXPx = Velocity.X / (pixel * 60f),
                VelocityYScreenPx = -Velocity.Y / (pixel * 60f),
                SpriteDirection = 1,
                Direction = 1,
            };
        }
        _vanilla836Accumulator += dt * 60f;
        int steps = (int)_vanilla836Accumulator;
        if (steps <= 0) return;
        _vanilla836Accumulator -= steps;
        if (steps > 8) steps = 8;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        float wind = main?.WorldEvents?.WindSpeedCurrent ?? 0f;
        for (int i = 0; i < steps; i++)
        {
            bool targetActive = TargetPlayer != null &&
                GodotObject.IsInstanceValid(TargetPlayer);
            bool targetAlive = targetActive && TargetPlayer != null &&
                !TargetPlayer.IsDead;
            float targetCenterX = targetActive && TargetPlayer != null
                ? TargetPlayer.GlobalPosition.X / pixel
                : GlobalPosition.X / pixel;
            float targetCenterYScreen = targetActive && TargetPlayer != null
                ? -(TargetPlayer.GlobalPosition.Y + 0.7f) / pixel
                : -GlobalPosition.Y / pixel;
            var ctx = new DandelionSeedAi112.Context
            {
                TargetActive = targetActive,
                TargetAlive = targetAlive,
                WindForVisuals = wind,
                SeedCenterXPx = GlobalPosition.X / pixel,
                SeedCenterYScreenPx = -GlobalPosition.Y / pixel,
                TargetCenterXPx = targetCenterX,
                TargetCenterYScreenPx = targetCenterYScreen,
                TargetTopYScreenPx = targetCenterYScreen - 21f,
            };
            _vanilla836State = DandelionSeedAi112.Step(_vanilla836State, ctx);
            if (_vanilla836State.FirstTickDust)
                _vanilla836FirstTickDust = true;
        }
        Velocity = new Vector3(
            _vanilla836State.VelocityXPx * pixel * 60f,
            -_vanilla836State.VelocityYScreenPx * pixel * 60f, 0f);
    }

    /// <summary>Vanilla Projectile 538 AI_014 branch: tick-based grow/fade and gravity.</summary>
    private void StepVanillaProjectile1001(float dt)
    {
        float pixel = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;
        if (!_vanilla1001Initialized)
        {
            _vanilla1001Initialized = true;
            _horsemanPumpkinState = new HorsemanPumpkinState
            {
                VelocityXPx = Velocity.X / (pixel * 60f),
                VelocityYPx = -Velocity.Y / (pixel * 60f),
                TimeLeftTicks = Math.Max(1, (int)Math.Round(LifeSeconds * 60f)),
                Opacity = 0f,
            };
        }
        _vanilla1001Accumulator += dt * 60f;
        int steps = (int)_vanilla1001Accumulator;
        if (steps <= 0) return;
        _vanilla1001Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            Vector3 target = TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) &&
                !TargetPlayer.IsDead
                ? TargetPlayer.GlobalPosition + Vector3.Up * 0.75f
                : GlobalPosition;
            float dxPx = (target.X - GlobalPosition.X) / pixel;
            float dyScreenPx = -(target.Y - GlobalPosition.Y) / pixel;
            _horsemanPumpkinState = StepHorsemanPumpkinState(
                _horsemanPumpkinState, dxPx, dyScreenPx);
            Velocity = new Vector3(
                _horsemanPumpkinState.VelocityXPx * pixel * 60f,
                -_horsemanPumpkinState.VelocityYPx * pixel * 60f, 0f);
        }
    }

    private bool StepVanillaProjectile538(float dt)
    {
        _vanilla538Accumulator += dt * 60f;
        int steps = (int)_vanilla538Accumulator;
        if (steps <= 0) return true;
        _vanilla538Accumulator -= steps;
        if (steps > 8) steps = 8;
        float pixel = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 0.03125f;
        float gravityPerTick = 0.1f * pixel * 60f;
        for (int i = 0; i < steps; i++)
        {
            _vanilla538Ai0 += 1f;
            if (_vanilla538Ai0 > 60f || Velocity.Y <= 0f)
            {
                _vanilla538Alpha += 6f;
                Velocity *= 0.5f;
                if (_vanilla538Alpha >= 255f && _vanilla538Ai0 > 5f)
                {
                    RecordImpact(GlobalPosition, false);
                    QueueFree();
                    return false;
                }
            }
            else if (_vanilla538Ai0 > 5f)
            {
                Velocity += Vector3.Down * gravityPerTick;
                Velocity = new Vector3(Velocity.X * 1.025f, Velocity.Y, Velocity.Z * 1.025f);
                _vanilla538Alpha -= 23f;
                if (_vanilla538Alpha < 0f) _vanilla538Alpha = 0f;
                float scale = 0.8f * (255f - _vanilla538Alpha) / 255f;
                if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
                    _sprite.Scale = Vector3.One * scale;
            }
        }
        return true;
    }

    private void ApplyHitBuffs(Player player)
    {
        bool primaryApplied = TryApplyHitBuff(player, HitBuffId, HitBuffDurationSeconds, HitBuffChance);
        if (!SecondaryHitBuffOnlyIfPrimaryMissed || !primaryApplied)
            TryApplyHitBuff(player, SecondaryHitBuffId, SecondaryHitBuffDurationSeconds,
                SecondaryHitBuffChance);
    }

    private static bool TryApplyHitBuff(Player player, string buffId, float durationSeconds, float chance)
    {
        if (string.IsNullOrEmpty(buffId) || durationSeconds <= 0f || chance <= 0f) return false;
        if (chance < 1f && GD.Randf() >= chance) return false;
        if (buffId == "Frozen" && player.HasBuff("Frozen")) return false;
        player.ApplyBuff(buffId, durationSeconds);
        return true;
    }
}
