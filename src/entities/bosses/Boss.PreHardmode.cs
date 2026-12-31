using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

// Vanilla-faithful pre-Hardmode boss AI (NPC.cs aiStyle 4 / 11 / 12 / 15 / 27 / 28 / 29 /
// 43 / 54 / 55) mounted on the shared Boss partial class. Each boss keeps its vanilla
// Classic/Expert/Master timings, speeds, counts and damage steps; 2D pixel velocities
// are mapped to 3D with 1 px = 0.03125 m (32 px per block) and 60 ticks per second.
public partial class Boss
{
    private const float PreHardPixelMeters = 0.03125f;
    private const float PreHardPxPerTickToMetersPerSecond = 0.03125f * 60f; // 1.875 m/s per px/tick

    private int _preHardBaseContact;
    private int _preHardBaseDefense;

    // ===== Eye of Cthulhu (NPC 4, aiStyle 4) =====
    private float _eyeAi0;
    private float _eyeAi1;
    private float _eyeAi2;
    private float _eyeAi3;
    private Vector3 _eyeVelPx;
    private int _eyeLastServantStep = -1;
    private int _eyeDespawnTicks;
    public bool EyeDespawning { get; private set; }
    public int EyeState => (int)_eyeAi0;
    public int EyeSubState => (int)_eyeAi1;
    public float EyeStateTimer => _eyeAi2;
    public bool EyePhase2 { get; private set; }
    public int EyeDashes { get; private set; }
    public int EyeServantsSpawned { get; private set; }

    // ===== King Slime (NPC 50, aiStyle 1015 / AI_015_KingSlime) =====
    private float _slimeAi0 = -100f;
    private float _slimeAi1;
    private float _slimeAi2;
    private float _slimeAi3;
    private float _slimeLocalAi0;
    private Vector3 _slimeTeleportTarget;
    private Vector3 _slimeFlatDir = Vector3.Forward;
    private Vector3 _slimeBaseModelScale = Vector3.One;
    private float _slimeBaseColliderRadius = 2.4f;
    private bool _slimeHide;
    private float _slimeScale = 1f;
    public int KingSlimeState => (int)_slimeAi1;
    public float KingSlimeCharge => _slimeAi0;
    public float KingSlimeScale => _slimeScale;
    public int KingSlimeJumps { get; private set; }
    public int KingSlimeTeleports { get; private set; }
    public int KingSlimeSlimesSpawned { get; private set; }
    public bool KingSlimeHidden => _slimeHide;

    // ===== Brain of Cthulhu (NPC 266, aiStyle 54) =====
    private float _brainAi0;
    private float _brainAlpha0;
    private float _brainLocal1;
    private int _brainLocal2;
    private float _brainLocal3;
    private Vector3 _brainVelPx = Vector3.Zero;
    private float _brainClock;
    private float _brainNextTeleportTicks = 120f;
    private bool _brainHitFlag;
    private Vector3 _brainTeleportTarget;
    private bool _brainPhase2Entered;
    private readonly List<Node3D> _brainIllusionNodes = [];
    private readonly List<Hd2dSprite> _brainIllusionSprites = [];
    public int BrainAiState => (int)_brainAi0;
    public int BrainFadeAlpha => Mathf.Clamp((int)_brainAlpha0, 0, 255);
    public bool BrainPhase2 => _brainPhase2Entered;
    public int BrainTeleports { get; private set; }
    public int BrainIllusionCount => _brainIllusionSprites.Count;
    public float BrainIllusionOpacity { get; private set; }

    // ===== Skeletron (NPC 35, aiStyle 11) + Dungeon Guardian (NPC 68) =====
    private int _skelState;
    private float _skelStateTimer;
    private Vector3 _skelVelPx;
    private float _skelSpinClock;
    private bool _skelSpawnedHands;
    private float _skelNextSkullTick = 80f;
    private bool _redHatSkeletronMode;
    public int SkeletronState => _skelState;
    public bool RedHatSkeletronMode => _redHatSkeletronMode;
    public int RedHatTauntRollOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla NPC ai[3] == 1: Red Hat Skeletron (1.3x damage/speed and taunts).</summary>
    public void EnableRedHatSkeletronMode()
    {
        if (TypeId == "Skeletron") _redHatSkeletronMode = true;
    }
    public int DungeonGuardianState => TypeId == "DungeonGuardian" ? _skelState : 0;
    public float SkeletronStateTimer => _skelStateTimer;
    public int SkeletronSpins { get; private set; }
    public int SkeletronSkullProjectilesSpawned { get; private set; }
    public int SkeletronHandsSpawned { get; private set; }
    public int SkeletronHandsAlive => CountBossParts("SkeletronHand");
    public int DungeonGuardianRushes { get; private set; }

    // ===== Wall of Flesh (NPC 113, aiStyle 27) + Eyes 114 / Hungry 115 =====
    private Vector3 _wofDirection = Vector3.Forward;
    private float _wofVerticalSpan = 9.8f;
    private float _wofTravelMeters;
    private float _wofDeathTimer;
    private bool _wofPartsSpawned;
    private float _wofStateTimer;
    private int _wofExtraHungrySpawned;
    private readonly List<float> _wofExtraHungrySlots = [];
    public Vector3 WallOfFleshDirection => _wofDirection;
    public Vector3 WallOfFleshCenter => GlobalPosition;
    public float WallOfFleshVerticalSpan => _wofVerticalSpan;
    public float WallOfFleshTravelMeters => _wofTravelMeters;
    public float WallOfFleshSpeedMeters { get; private set; }
    public int WallOfFleshEyesSpawned { get; private set; }
    public int WallOfFleshHungrySpawned { get; private set; }
    public int WallOfFleshEyesAlive => CountBossParts("WallOfFleshEye");
    public int WallOfFleshHungryAlive => CountBossParts("WallOfFleshHungry");
    public int WallOfFleshExtraHungrySpawned => _wofExtraHungrySpawned;
    public int WallOfFleshHungryIISpawned { get; private set; }
    public int WallOfFleshTongueApplications { get; private set; }
    public int WallOfFleshHorrifiedApplications { get; private set; }
    internal void NotifyWallOfFleshHungryII() => WallOfFleshHungryIISpawned++;
    public float WallOfFleshHealthFraction =>
        Health != null && Health.MaxHealth > 0 ? Health.CurrentHealth / (float)Health.MaxHealth : 1f;
    public bool IsWallOfFleshBelow(float fraction) => WallOfFleshHealthFraction < fraction;

    // ===== Queen Bee (NPC 222, aiStyle 43) =====
    private float _beeAi0;
    private float _beeAi1;
    private float _beeAi2;
    private Vector3 _beeVelPx;
    private bool _beeChargeStarted;
    private int _beeBurstsDone;
    private int _beeEnemySpawnCooldown;
    private float _beeClock;
    public int QueenBeeState => (int)_beeAi0;
    public float QueenBeeStateTimer => _beeAi1;
    public float QueenBeeEnrageScore { get; private set; }
    public bool QueenBeeEnraged => QueenBeeEnrageScore > 0.5f;
    public int QueenBeeStingersFired { get; private set; }
    public int QueenBeeBeesSpawned { get; private set; }
    public int QueenBeeAttacksStarted { get; private set; }
    public int QueenBeeDefense { get; private set; }
    public float QueenBeeVelocityPixels => _beeVelPx.Length();

    internal bool PreHardExpertMode =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    internal bool PreHardMasterMode =>
        BossCatalog.IsMasterOrHigher(MainScene?.WorldDifficulty);

    private static bool IsPreHardmodeVanillaBossType(string? typeId) =>
        typeId is "EyeOfCthulhu" or "KingSlime" or "EaterOfWorlds" or "BrainOfCthulhu" or
            "WallOfFlesh" or "Skeletron" or "QueenBee" or "DungeonGuardian";

    private bool IsPreHardmodeVanillaBoss => IsPreHardmodeVanillaBossType(TypeId);

    private static float PreHardTickDelta(float dt) => Mathf.Min(dt * 60f, 4f);

    private float PreHardClassicDamageMultiplier =>
        BossCatalog.ClassicDamageMultiplier(MainScene?.WorldDifficulty);

    private int PreHardScaledDamage(float classic, float expertBase = -1f)
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        if (expertBase < 0f)
            return System.Math.Max(1, (int)System.Math.Round(classic * PreHardClassicDamageMultiplier));
        return diff switch
        {
            "Expert" => System.Math.Max(1, (int)System.Math.Round(expertBase * 2f)),
            "Master" or "Legendary" => System.Math.Max(1, (int)System.Math.Round(expertBase * 3f)),
            "Journey" => System.Math.Max(1, (int)System.Math.Round(classic * 0.5f)),
            _ => System.Math.Max(1, (int)System.Math.Round(classic)),
        };
    }

    private static Vector3 SteerPreHardPx(Vector3 current, Vector3 delta, float accelPerTick,
        float maxSpeedPx, float tickDelta)
    {
        Vector3 desired = delta;
        float len = desired.Length();
        if (len > 0.0001f) desired = desired / len * maxSpeedPx;
        else desired = Vector3.Zero;
        Vector3 diff = desired - current;
        float maxStep = accelPerTick * tickDelta;
        if (diff.LengthSquared() <= maxStep * maxStep) return desired;
        return current + diff.Normalized() * maxStep;
    }

    private Vector3 FlatDirToPlayer()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return Vector3.Forward;
        Vector3 dir = Player.GlobalPosition - GlobalPosition;
        dir.Y = 0f;
        return dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
    }

    private static void SetSpriteMaterialAlpha(Hd2dSprite? sprite, float alpha, Color? tint = null)
    {
        if (sprite == null) return;
        var mesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (mesh?.MaterialOverride is not StandardMaterial3D mat) return;
        if (mat.Transparency != BaseMaterial3D.TransparencyEnum.Alpha)
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        Color c = tint ?? Colors.White;
        c.A = Mathf.Clamp(alpha, 0f, 1f);
        mat.AlbedoColor = c;
    }

    private void InitializePreHardmodeBoss()
    {
        if (!IsPreHardmodeVanillaBoss) return;
        _preHardBaseContact = ContactDamage;
        _preHardBaseDefense = Health?.Defense ?? 0;
        // Legacy boss scenes ship a generic AiController ("Chase"); disable it so the
        // vanilla state machines drive movement instead of AI-controller steering.
        Ai?.SetPhysicsProcess(false);
        if (TypeId != "KingSlime")
        {
            // Flying/kinematic bosses integrate 3D movement directly (no physics slide).
            CollisionMask = 0;
            CollisionLayer = 1;
        }
        MainSprite?.ShowFrame(0);
        switch (TypeId)
        {
            case "EyeOfCthulhu":
                _eyeAi0 = 0f; _eyeAi1 = 0f; _eyeAi2 = 0f; _eyeAi3 = 0f;
                _eyeVelPx = Vector3.Zero;
                _eyeDespawnTicks = 0;
                EyeDespawning = false;
                EyePhase2 = false;
                EyeDashes = 0;
                EyeServantsSpawned = 0;
                break;
            case "KingSlime":
                {
                    _slimeAi0 = -100f;
                    _slimeAi1 = 0f;
                    _slimeAi2 = 0f;
                    _slimeAi3 = Health?.MaxHealth ?? 2000;
                    _slimeLocalAi0 = 0f;
                    _slimeHide = false;
                    _slimeScale = 1f;
                    _slimeFlatDir = FlatDirToPlayer();
                    var model = GetNodeOrNull<Node3D>("Model");
                    if (model != null)
                    {
                        _slimeBaseModelScale = model.Scale;
                        // Keep King Slime's translucent outer gel from casting an opaque shadow
                        // over the 3D Ninja floating inside it.
                        foreach (var child in model.FindChildren("*", "MeshInstance3D", true, false))
                        {
                            if (child is MeshInstance3D mi && mi.Mesh != null)
                            {
                                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                                {
                                    if (mi.Mesh.SurfaceGetMaterial(s) is BaseMaterial3D mat &&
                                        mat.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
                                    {
                                        mat.SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled;
                                        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    if (HitCollider?.Shape is SphereShape3D sphere) _slimeBaseColliderRadius = sphere.Radius;
                    break;
                }
            case "BrainOfCthulhu":
                InitializeBrainOfCthulhu();
                break;
            case "Skeletron":
            case "DungeonGuardian":
                InitializeSkeletronOrGuardian();
                break;
            case "WallOfFlesh":
                InitializeWallOfFlesh();
                break;
            case "QueenBee":
                InitializeQueenBee();
                break;
        }
    }

    private void TickPreHardmodeBoss(float dt)
    {
        _preHardClock += dt; // shared per-boss clock on Boss partial field declared below
        SyncPreHardmodePhaseFromHealth();
        switch (TypeId)
        {
            case "EyeOfCthulhu": TickEyeOfCthulhu(dt); break;
            case "KingSlime": TickKingSlime(dt); break;
            case "BrainOfCthulhu": TickBrainOfCthulhu(dt); break;
            case "Skeletron":
            case "DungeonGuardian": TickSkeletronOrGuardian(dt); break;
            case "WallOfFlesh": TickWallOfFlesh(dt); break;
            case "QueenBee": TickQueenBee(dt); break;
        }
    }

    private float _preHardClock;

    private void SyncPreHardmodePhaseFromHealth()
    {
        if (Health == null || Phases.Length <= 1 || TypeId == "BrainOfCthulhu" || TypeId == "DungeonGuardian")
            return;
        int maxHp = Health.MaxHealth;
        if (maxHp <= 0) return;
        float hpFrac = Health.CurrentHealth / (float)maxHp;
        float threshold = TypeId == "EyeOfCthulhu"
            ? (PreHardExpertMode ? 0.65f : 0.5f)
            : Phases[1].HealthThreshold;
        if (CurrentPhaseIndex == 0 && hpFrac <= threshold)
            EnterPhase(1);
    }

    internal int BrainCreeperMaxHealthForDisplay()
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        float lifeMult = diff switch { "Expert" => 2f, "Master" or "Legendary" => 3f, "Journey" => 0.5f, _ => 1f };
        float tweak = diff switch { "Expert" => 0.85f, "Master" or "Legendary" => 0.85f * 0.85f, _ => 1f };
        return System.Math.Max(1, (int)System.Math.Round(100f * lifeMult * tweak,
            System.MidpointRounding.AwayFromZero));
    }

    // ===== Eye of Cthulhu (aiStyle 4) =====
    private void TickEyeOfCthulhu(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float td = PreHardTickDelta(dt);
        bool night = MainScene?.DayCycleNode?.IsNight ?? true;
        if (!night || Player.IsDead)
        {
            EyeDespawning = true;
            _eyeDespawnTicks++;
            _eyeVelPx = new Vector3(_eyeVelPx.X, _eyeVelPx.Y - 0.04f, _eyeVelPx.Z);
            GlobalPosition += _eyeVelPx * PreHardPxPerTickToMetersPerSecond * dt;
            Velocity = Vector3.Zero;
            MainSprite?.ShowFrame(0);
            return;
        }
        EyeDespawning = false;

        int currentHp = Health?.CurrentHealth ?? 0;
        int maxHp = Health?.MaxHealth ?? 1;
        float hpFrac = maxHp > 0 ? currentHp / (float)maxHp : 0f;
        bool expert = PreHardExpertMode;
        bool flag2 = expert && hpFrac < 0.12f; // Expert <12% HP phase
        bool flag3 = expert && hpFrac < 0.04f; // Expert <4% HP final frenzy
        float num4 = flag3 ? 10f : 20f;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.75f;
        Vector3 toPlayer = playerCenter - GlobalPosition;
        float distToPlayer = toPlayer.Length();

        if (_eyeAi0 == 0f)
        {
            // Phase 1: high hover and swooping dashes (800 ticks classic / 280 expert).
            if (_eyeAi1 == 0f)
            {
                float speed = expert ? 7f : 5f;
                float accel = expert ? 0.15f : 0.04f;
                Vector3 hover = Player.GlobalPosition + Vector3.Up * (200f * PreHardPixelMeters);
                _eyeVelPx = SteerPreHardPx(_eyeVelPx, hover - GlobalPosition, accel, speed, td);
                _eyeAi2 += td;
                float hoverCycle = 600f * (expert ? 0.35f : 1f);
                if (_eyeAi2 >= hoverCycle)
                {
                    _eyeAi1 = 1f;
                    _eyeAi2 = 0f;
                    _eyeAi3 = 0f;
                }
                else if (GlobalPosition.Y < Player.GlobalPosition.Y + 8f &&
                         GlobalPosition.DistanceTo(Player.GlobalPosition + Vector3.Up * (200f * PreHardPixelMeters)) < 500f * PreHardPixelMeters)
                {
                    _eyeAi3 += td;
                    float servantDelay = 110f * (expert ? 0.4f : 1f);
                    if (_eyeAi3 >= servantDelay)
                    {
                        _eyeAi3 = 0f;
                        SpawnEyeServant(true);
                    }
                }
            }
            else if (_eyeAi1 == 1f)
            {
                Vector3 dir = toPlayer.LengthSquared() > 0.0001f ? toPlayer.Normalized() : Vector3.Forward;
                _eyeVelPx = dir * (expert ? 7f : 6f);
                _eyeAi1 = 2f;
                EyeDashes++;
            }
            else if (_eyeAi1 == 2f)
            {
                _eyeAi2 += td;
                if (_eyeAi2 >= 40f)
                    _eyeVelPx *= Mathf.Pow(expert ? 0.985f : 0.98f, td);
                float dashDuration = expert ? 100f : 150f;
                if (_eyeAi2 >= dashDuration)
                {
                    _eyeAi3 += 1f;
                    _eyeAi2 = 0f;
                    if (_eyeAi3 >= 3f)
                    {
                        _eyeAi1 = 0f;
                        _eyeAi3 = 0f;
                    }
                    else
                    {
                        _eyeAi1 = 1f;
                    }
                }
            }

            // Vanilla phase transition threshold: <50% Classic, <65% Expert/Master.
            if (hpFrac < (expert ? 0.65f : 0.5f))
                StartEyePhaseTransition();
            GlobalPosition += _eyeVelPx * PreHardPxPerTickToMetersPerSecond * dt;
            Velocity = Vector3.Zero;
            UpdateEyeSprite();
            return;
        }

        if (_eyeAi0 == 1f || _eyeAi0 == 200f)
        {
            // 200 is an unreachable sentinel: keep vanilla states 1 and 2 explicit.
        }
        if (_eyeAi0 is 1f or 2f)
        {
            // Phase transition spin: ~100 ticks per half spin, servants on Expert.
            if (_eyeAi0 == 1f || _eyeAi3 == 1f)
                _eyeAi2 = Mathf.Min(0.5f, _eyeAi2 + 0.005f * td);
            else
                _eyeAi2 = Mathf.Max(0f, _eyeAi2 - 0.005f * td);
            _eyeAi1 += td;
            if (expert)
            {
                int step = (int)(_eyeAi1 / 20f);
                if (step != _eyeLastServantStep && step > 0)
                {
                    _eyeLastServantStep = step;
                    SpawnEyeServant(false);
                }
            }
            if (_eyeAi1 >= 100f)
            {
                if (_eyeAi3 == 1f)
                {
                    _eyeAi3 = 0f;
                    _eyeAi1 = 0f;
                }
                else
                {
                    _eyeAi0 += 1f;
                    _eyeAi1 = 0f;
                    if (_eyeAi0 == 3f)
                    {
                        _eyeAi2 = 0f;
                        _eyeAi3 = 0f;
                    }
                    else
                    {
                        SoundManager.PlayBossRoar();
                    }
                }
            }
            _eyeVelPx *= Mathf.Pow(0.98f, td);
            GlobalPosition += _eyeVelPx * PreHardPxPerTickToMetersPerSecond * dt;
            Velocity = Vector3.Zero;
            UpdateEyeSprite();
            return;
        }

        // Phase 2 motion (ai[0] == 3): vanilla defense/damage changes and dash patterns.
        EyePhase2 = true;
        Health!.Defense = expert ? (flag3 ? -30 : flag2 ? -15 : 0) : 0;
        ContactDamage = PreHardScaledDamage(23f, 18f);
        if (_eyeAi1 == 0f && flag2)
            _eyeAi1 = 5f;

        if (_eyeAi1 == 0f)
        {
            // Hover 120px over the player; Expert accelerates with distance and low life.
            Vector3 hover = Player.GlobalPosition + Vector3.Up * (120f * PreHardPixelMeters);
            Vector3 toHover = hover - GlobalPosition;
            float speed = 6f;
            float accel = 0.07f;
            if (expert && distToPlayer > 400f * PreHardPixelMeters)
            {
                speed += 1f; accel += 0.05f;
                if (distToPlayer > 600f * PreHardPixelMeters)
                {
                    speed += 1f; accel += 0.05f;
                    if (distToPlayer > 800f * PreHardPixelMeters)
                    {
                        speed += 1f; accel += 0.05f;
                    }
                }
            }
            _eyeVelPx = SteerPreHardPx(_eyeVelPx, toHover, accel, speed, td);
            _eyeAi2 += td;
            if (expert && flag3)
            {
                _eyeAi1 = 3f;
                _eyeAi2 = 0f;
                _eyeAi3 -= 1000f;
            }
            else if (_eyeAi2 >= 200f)
            {
                _eyeAi1 = expert && hpFrac < 0.35f ? 3f : 1f;
                _eyeAi2 = 0f;
                _eyeAi3 = 0f;
            }
        }
        else if (_eyeAi1 == 1f)
        {
            Vector3 dir = toPlayer.LengthSquared() > 0.0001f ? toPlayer.Normalized() : Vector3.Forward;
            float speed = 6.8f;
            if (expert && _eyeAi3 == 1f) speed *= 1.15f;
            if (expert && _eyeAi3 == 2f) speed *= 1.3f;
            _eyeVelPx = dir * speed;
            _eyeAi1 = 2f;
            EyeDashes++;
            SoundManager.PlaySwing();
        }
        else if (_eyeAi1 == 2f)
        {
            _eyeAi2 += td;
            float decelStart = expert ? 50f : 40f;
            if (_eyeAi2 >= decelStart)
                _eyeVelPx *= Mathf.Pow(expert ? 0.98f : 0.97f, td);
            float dashDuration = expert ? 90f : 130f;
            if (_eyeAi2 >= dashDuration)
            {
                _eyeAi3 += 1f;
                _eyeAi2 = 0f;
                if (_eyeAi3 >= 3f)
                {
                    _eyeAi1 = 0f;
                    _eyeAi3 = 0f;
                    if (expert && hpFrac < 0.5f)
                    {
                        _eyeAi1 = 3f;
                        _eyeAi3 += GD.RandRange(1, 3);
                    }
                }
                else
                {
                    _eyeAi1 = 1f;
                }
            }
        }
        else if (_eyeAi1 == 3f)
        {
            if (_eyeAi3 == 4f && flag2 && GlobalPosition.Y > Player.GlobalPosition.Y)
            {
                _eyeAi1 = 0f;
                _eyeAi2 = 0f;
                _eyeAi3 = 0f;
            }
            else
            {
                Vector3 target = playerCenter + Player.Velocity * (10f * PreHardPixelMeters);
                Vector3 dir = target - GlobalPosition;
                if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
                dir = dir.Normalized();
                if (flag3)
                    dir = new Vector3(dir.Z, dir.Y, -dir.X);
                float speed = 20f;
                if (flag3) speed *= 1.3f;
                _eyeVelPx = dir * speed + new Vector3(
                    (float)GD.RandRange(-2f, 2f), (float)GD.RandRange(-2f, 2f), (float)GD.RandRange(-2f, 2f)) * 0.1f;
                _eyeAi1 = 4f;
                EyeDashes++;
                SoundManager.PlaySwing();
            }
        }
        else if (_eyeAi1 == 4f)
        {
            _eyeAi2 += td;
            if (_eyeAi2 >= num4 && distToPlayer < 200f * PreHardPixelMeters)
                _eyeAi2 -= 1f;
            if (_eyeAi2 >= num4)
                _eyeVelPx *= Mathf.Pow(0.95f, td);
            if (_eyeAi2 >= num4 + 13f)
            {
                _eyeAi3 += 1f;
                _eyeAi2 = 0f;
                if (_eyeAi3 >= 5f)
                {
                    _eyeAi1 = 0f;
                    _eyeAi3 = 0f;
                }
                else
                {
                    _eyeAi1 = 3f;
                }
            }
        }
        else if (_eyeAi1 == 5f)
        {
            // Expert below 12% HP: retreat below the player then chain-dash.
            Vector3 below = Player.GlobalPosition - Vector3.Up * (600f * PreHardPixelMeters);
            _eyeVelPx = SteerPreHardPx(_eyeVelPx, below - GlobalPosition, 0.3f, 9f, td);
            _eyeAi2 += td;
            if (_eyeAi2 >= 70f)
            {
                _eyeAi1 = 3f;
                _eyeAi2 = -1f;
                _eyeAi3 = GD.RandRange(-3, 0);
            }
            if (flag3 && _eyeAi1 == 5f)
                _eyeAi1 = 3f;
        }

        if (flag3 && _eyeAi1 == 5f)
            _eyeAi1 = 3f;

        GlobalPosition += _eyeVelPx * PreHardPxPerTickToMetersPerSecond * dt;
        Velocity = Vector3.Zero;
        UpdateEyeSprite();
    }

    private void StartEyePhaseTransition()
    {
        if (_eyeAi0 != 0f) return;
        _eyeAi0 = 1f;
        _eyeAi1 = 0f;
        _eyeAi2 = 0f;
        _eyeAi3 = 0f;
        _eyeLastServantStep = -1;
        EyePhase2 = true;
        if (Phases.Length > 1) EnterPhase(1);
        SoundManager.PlayBossRoar();
    }

    private void SpawnEyeServant(bool aimed)
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null || MainScene?.Network?.IsClient == true || Player == null) return;
        Vector3 dir = aimed
            ? (Player.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition).Normalized()
            : new Vector3((float)GD.RandRange(-1f, 1f), (float)GD.RandRange(-1f, 1f), (float)GD.RandRange(-1f, 1f)).Normalized();
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
        Vector3 spawnPos = GlobalPosition + dir * (10f * PreHardPixelMeters);
        spawner.SpawnMinion("ServantofCthulhu", spawnPos);
        EyeServantsSpawned++;
    }

    private void UpdateEyeSprite()
    {
        var model = GetNodeOrNull<Node3D>("Model");
        if (model != null && Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 toPlayer = Player.GlobalPosition - GlobalPosition;
            toPlayer.Y = 0f;
            if (toPlayer.LengthSquared() > 0.001f)
                model.Rotation = new Vector3(model.Rotation.X, Mathf.Atan2(toPlayer.X, toPlayer.Z), model.Rotation.Z);
        }
        if (MainSprite != null)
        {
            int baseFrame = _eyeAi0 == 3f ? 3 : 0;
            int frame = baseFrame + (int)(_preHardClock * 8f) % 3;
            MainSprite.ShowFrame(Mathf.Clamp(frame, 0, 5));
        }
    }

    /// <summary>Force Eye of Cthulhu into its phase-2 spin transition (tests/showcase).</summary>
    public void ForceEyeOfCthulhuPhase2()
    {
        if (TypeId != "EyeOfCthulhu" || IsDead) return;
        StartEyePhaseTransition();
    }

    /// <summary>Force an Eye of Cthulhu AI state (tests/showcase).</summary>
    public void ForceEyeOfCthulhuAttack(string kind)
    {
        if (TypeId != "EyeOfCthulhu" || IsDead) return;
        switch (kind)
        {
            case "Hover":
                _eyeAi0 = 0f; _eyeAi1 = 0f; _eyeAi2 = 0f; _eyeAi3 = 0f;
                break;
            case "Dash":
                _eyeAi0 = 0f; _eyeAi1 = 1f; _eyeAi2 = 0f; _eyeAi3 = 0f;
                break;
            case "Phase2Dash":
                _eyeAi0 = 3f; _eyeAi1 = 1f; _eyeAi2 = 0f; _eyeAi3 = 0f;
                EyePhase2 = true;
                break;
            case "EnragedDash":
                _eyeAi0 = 3f; _eyeAi1 = 3f; _eyeAi2 = 0f; _eyeAi3 = 0f;
                EyePhase2 = true;
                break;
            case "Retreat":
                _eyeAi0 = 3f; _eyeAi1 = 5f; _eyeAi2 = 0f; _eyeAi3 = 0f;
                EyePhase2 = true;
                break;
        }
    }

    // ===== King Slime (AI_015_KingSlime) =====
    private void TickKingSlime(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float td = PreHardTickDelta(dt);
        bool expert = PreHardExpertMode;
        float maxHp = Health?.MaxHealth ?? 1;
        float hp = Health?.CurrentHealth ?? 0;
        float tickScale = 1f;

        if (_slimeAi1 == 5f)
        {
            // Shrink away, teleport near player, grow back.
            _slimeAi0 += td;
            tickScale = Mathf.Clamp((60f - _slimeAi0) / 60f, 0f, 1f) * 0.5f + 0.5f;
            if (_slimeAi0 >= 60f)
            {
                _slimeHide = true;
                GlobalPosition = _slimeTeleportTarget;
                Velocity = Vector3.Zero;
                _slimeAi1 = 6f;
                _slimeAi0 = 0f;
                KingSlimeTeleports++;
                SoundManager.PlayMagic();
            }
        }
        else if (_slimeAi1 == 6f)
        {
            _slimeAi0 += td;
            tickScale = Mathf.Clamp(_slimeAi0 / 30f, 0f, 1f) * 0.5f + 0.5f;
            if (_slimeAi0 >= 30f)
            {
                _slimeAi1 = 0f;
                _slimeAi0 = 0f;
            }
        }
        bool hidden = _slimeAi1 == 5f && _slimeAi0 >= 60f;
        _slimeHide = hidden;
        DamageImmune = hidden;
        if (!hidden && _slimeAi1 != 5f && _slimeAi1 != 6f)
            _slimeHide = false;

        bool flag2 = _slimeAi1 is 5f or 6f;
        if (IsOnFloor())
        {
            // Vanilla ground friction 0.8 per tick.
            Velocity = new Vector3(
                Velocity.X * Mathf.Pow(0.8f, td), Velocity.Y,
                Velocity.Z * Mathf.Pow(0.8f, td));
            if (Mathf.Abs(Velocity.X) < 0.1f) Velocity = new Vector3(0f, Velocity.Y, Velocity.Z);
            if (Mathf.Abs(Velocity.Z) < 0.1f) Velocity = new Vector3(Velocity.X, Velocity.Y, 0f);

            if (!flag2)
            {
                float chargeGain = 2f;
                if (hp < maxHp * 0.8f) chargeGain += 1f;
                if (hp < maxHp * 0.6f) chargeGain += 1f;
                if (hp < maxHp * 0.4f) chargeGain += 2f;
                if (hp < maxHp * 0.2f) chargeGain += 3f;
                if (hp < maxHp * 0.1f) chargeGain += 4f;
                _slimeAi0 += chargeGain * td;
                if (_slimeAi0 >= 0f)
                {
                    _slimeFlatDir = FlatDirToPlayer();
                    // Engine gravity is ~23.8 m/s^2; scale Terraria's px/tick jump arcs
                    // so the 8/6/13 px/tick jumps land at the same tile heights.
                    const float jumpGravityFit = 0.727f;
                    if (_slimeAi1 == 3f)
                    {
                        Velocity = new Vector3(_slimeFlatDir.X * (3.5f * PreHardPxPerTickToMetersPerSecond),
                            13f * PreHardPxPerTickToMetersPerSecond * jumpGravityFit,
                            _slimeFlatDir.Z * (3.5f * PreHardPxPerTickToMetersPerSecond));
                        _slimeAi0 = -200f;
                        _slimeAi1 = 0f;
                    }
                    else if (_slimeAi1 == 2f)
                    {
                        Velocity += new Vector3(_slimeFlatDir.X * (4.5f * PreHardPxPerTickToMetersPerSecond),
                            0f, _slimeFlatDir.Z * (4.5f * PreHardPxPerTickToMetersPerSecond));
                        Velocity = new Vector3(Velocity.X, 6f * PreHardPxPerTickToMetersPerSecond * jumpGravityFit, Velocity.Z);
                        _slimeAi0 = -120f;
                        _slimeAi1 += 1f;
                    }
                    else
                    {
                        Velocity += new Vector3(_slimeFlatDir.X * (4f * PreHardPxPerTickToMetersPerSecond),
                            0f, _slimeFlatDir.Z * (4f * PreHardPxPerTickToMetersPerSecond));
                        Velocity = new Vector3(Velocity.X, 8f * PreHardPxPerTickToMetersPerSecond * jumpGravityFit, Velocity.Z);
                        _slimeAi0 = -120f;
                        _slimeAi1 += 1f;
                    }
                    if (_slimeAi1 is not 5 and not 6) KingSlimeJumps++;
                }
            }
        }
        else
        {
            // Air steering toward the player (vanilla max 3 px/tick horizontal).
            Vector3 flat = FlatDirToPlayer();
            Vector3 horiz = new(Velocity.X, 0f, Velocity.Z);
            Vector3 desired = flat * (3f * PreHardPxPerTickToMetersPerSecond);
            Vector3 diff = desired - horiz;
            float maxStep = 0.2f * PreHardPxPerTickToMetersPerSecond * td;
            if (diff.LengthSquared() > 0.0001f)
            {
                horiz = horiz + diff.Normalized() * Mathf.Min(maxStep, diff.Length());
                Velocity = new Vector3(horiz.X, Velocity.Y, horiz.Z);
            }
        }

        // Teleport charge when blocked from reaching the player for 300 ticks.
        float dist = GlobalPosition.DistanceTo(Player.GlobalPosition);
        bool blocked = Mathf.Abs(GlobalPosition.Y - Player.GlobalPosition.Y) > 5f || dist > 20f;
        if (!Player.IsDead && blocked)
        {
            _slimeAi2 += td;
            _slimeLocalAi0 += td;
        }
        else
        {
            _slimeLocalAi0 = Mathf.Max(0f, _slimeLocalAi0 - td);
        }
        if (!Player.IsDead && _slimeAi2 >= 300f && _slimeAi1 < 5f && IsOnFloor())
        {
            _slimeAi2 = 0f;
            _slimeAi0 = 0f;
            _slimeAi1 = 5f;
            Vector3 flat = new Vector3((float)GD.RandRange(-1f, 1f), 0f, (float)GD.RandRange(-1f, 1f));
            if (flat.LengthSquared() < 0.01f) flat = Vector3.Forward;
            flat = flat.Normalized();
            float tdist = 6f + (float)GD.RandRange(0.0, 4.0);
            _slimeTeleportTarget = Player.GlobalPosition + flat * tdist + Vector3.Up * 0.5f;
        }
        if (KingSlimeDistanceTooFar(dist) && _slimeAi1 != 5f && _slimeAi1 != 6f)
        {
            _slimeAi1 = 5f;
            _slimeAi0 = 0f;
            _slimeTeleportTarget = Player.GlobalPosition + Vector3.Up * 0.5f + FlatDirToPlayer() * 7f;
        }

        // Vanilla shrink with missing life: scale = (life/lifeMax * 0.5 + 0.75) * num
        // (1.25 at full Classic life, 1.0 at 50%, 0.75 at 0%). Keep the imported model's
        // authored footprint as the full-life reference by dividing visual scale by 1.25.
        float lifeScale = (hp / maxHp) * 0.5f + 0.75f;
        _slimeScale = lifeScale * tickScale;
        float relativeScale = _slimeScale / 1.25f;
        var model = GetNodeOrNull<Node3D>("Model");
        if (model != null) model.Scale = _slimeBaseModelScale * relativeScale;
        if (HitCollider?.Shape is SphereShape3D sphere)
            sphere.Radius = _slimeBaseColliderRadius * relativeScale;

        // Vanilla: every 5% max life lost spawns 1-3 slimes (1/4 Spiked Slime on Expert).
        float threshold = maxHp * 0.05f;
        if (hp + threshold < _slimeAi3)
        {
            _slimeAi3 = hp;
            int count = GD.RandRange(1, 3);
            for (int i = 0; i < count; i++)
            {
                string slimeId = expert && GD.RandRange(0, 3) == 0 ? "SlimeSpiked" : "BlueSlime";
                if (!Terraria3D.entities.EntityRegistry.Exists(slimeId)) slimeId = "BlueSlime";
                Vector3 pos = GlobalPosition + new Vector3(
                    (float)GD.RandRange(-2f, 2f), (float)GD.RandRange(-1.5f, 0f), (float)GD.RandRange(-2f, 2f));
                MainScene?.SpawnManager?.SpawnMinion(slimeId, pos);
                KingSlimeSlimesSpawned++;
            }
        }
    }

    private static bool KingSlimeDistanceTooFar(float dist) => dist > 93.75f;

    /// <summary>Force a King Slime state (tests/showcase).</summary>
    public void ForceKingSlimeAttack(string kind)
    {
        if (TypeId != "KingSlime" || IsDead) return;
        switch (kind)
        {
            case "Jump":
                _slimeAi0 = 0f;
                _slimeAi1 = 0f;
                break;
            case "TripleJump":
                _slimeAi0 = 0f;
                _slimeAi1 = 2f;
                break;
            case "Teleport":
                _slimeAi0 = 0f;
                _slimeAi1 = 5f;
                _slimeTeleportTarget = Player != null
                    ? Player.GlobalPosition + FlatDirToPlayer() * 7f + Vector3.Up * 0.5f
                    : GlobalPosition;
                break;
        }
    }

    // ===== Brain of Cthulhu (aiStyle 54) =====
    private void InitializeBrainOfCthulhu()
    {
        _brainAi0 = 0f;
        _brainAlpha0 = 0f;
        _brainLocal1 = 0f;
        _brainLocal2 = 0;
        _brainLocal3 = 0f;
        _brainVelPx = Vector3.Zero;
        _brainClock = 0f;
        _brainHitFlag = false;
        _brainPhase2Entered = false;
        BrainTeleports = 0;
        _brainNextTeleportTicks = 120f + GD.RandRange(0, 299);
        DamageImmune = true;
        CreeperSpawnCount = 20; // vanilla GetBrainOfCthuluCreepersCount() = 20
        var spawner = MainScene?.SpawnManager;
        if (spawner != null && MainScene?.Network?.IsClient != true)
        {
            for (int i = 0; i < CreeperSpawnCount; i++)
            {
                Vector3 pos = GlobalPosition + new Vector3(
                    (float)GD.RandRange(-2.6f, 2.6f),
                    (float)GD.RandRange(-1.8f, 1.8f),
                    (float)GD.RandRange(-2.6f, 2.6f));
                var creeper = spawner.SpawnComCreeper(this, pos);
                if (creeper != null) _creepers.Add(creeper);
            }
        }
        if (PreHardExpertMode)
            CreateBrainIllusions();
    }

    private void CreateBrainIllusions()
    {
        if (_brainIllusionSprites.Count > 0) return;
        var parent = MainScene ?? (Node?)GetParent();
        if (parent == null) return;
        const int count = 4;
        for (int i = 0; i < count; i++)
        {
            var holder = new Node3D { Name = $"BrainIllusion_{i}" };
            parent.AddChild(holder);
            var sprite = new Hd2dSprite
            {
                Name = "Hd2dSprite",
                SpriteName = "NPC_266",
                TotalFrames = 8,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AlwaysAnimate = false,
                PixelWorldSize = 0.026f,
                BottomOffsetY = -182f * 0.026f * 0.5f,
            };
            holder.AddChild(sprite);
            if (BossModel3D.AttachPartModel(holder, "BrainOfCthulhu_P2", 0.82f) != null)
                sprite.SuppressMesh = true;
            _brainIllusionNodes.Add(holder);
            _brainIllusionSprites.Add(sprite);
        }
    }

    private void UpdateBrainIllusions()
    {
        bool show = TypeId == "BrainOfCthulhu" && !IsDead && PreHardExpertMode &&
            _brainIllusionSprites.Count > 0 && Player != null && GodotObject.IsInstanceValid(Player);
        if (!show)
        {
            BrainIllusionOpacity = 0f;
            foreach (var node in _brainIllusionNodes)
                if (node != null && GodotObject.IsInstanceValid(node)) node.Visible = false;
            return;
        }
        float maxHp = Health?.MaxHealth ?? 1;
        float hp = Health?.CurrentHealth ?? 0;
        float missing = maxHp > 0 ? 1f - hp / maxHp : 0f;
        float opacity = missing * 2f;
        opacity *= opacity;
        if (PreHardMasterMode) opacity = 1f;
        opacity = Mathf.Clamp(opacity, 0f, 1f);
        // Vanilla only draws the Expert mirrored Brain copies once missing life > 0.
        // Keep a faint showroom-visible tint when undamaged? No: match vanilla 0 alpha.
        opacity *= (1f - _brainAlpha0 / 255f);
        BrainIllusionOpacity = opacity;
        Vector3 bossOffset = GlobalPosition - Player.GlobalPosition;
        int idx = 0;
        int frame = 4 + ((int)(_brainClock * 7f) % 4);
        foreach (var holder in _brainIllusionNodes)
        {
            if (holder == null || !GodotObject.IsInstanceValid(holder)) continue;
            int sx = (idx & 1) == 0 ? 1 : -1;
            int sy = (idx & 2) == 0 ? 1 : -1;
            Vector3 pos = Player.GlobalPosition + new Vector3(
                sx * Mathf.Abs(bossOffset.X), sy * Mathf.Abs(bossOffset.Y), sx * Mathf.Abs(bossOffset.Z));
            holder.GlobalPosition = pos;
            holder.Visible = opacity > 0.01f;
            if (holder.GetChildCount() > 0 && holder.GetChild(0) is Hd2dSprite sprite)
            {
                sprite.ShowFrame(frame);
                SetSpriteMaterialAlpha(sprite, opacity * 0.7f, new Color(0.62f, 0.24f, 0.36f));
            }
            if (holder.GetNodeOrNull<Node3D>("Model3D") is { } illModel)
            {
                var toPlayer = Player.GlobalPosition - pos;
                toPlayer.Y = 0f;
                if (toPlayer.LengthSquared() > 0.01f)
                    illModel.Rotation = new Vector3(0f, Mathf.Atan2(toPlayer.X, toPlayer.Z), 0f);
                ApplyIllusionAlpha(illModel, opacity * 0.7f);
            }
            idx++;
        }
    }

    private static void ApplyIllusionAlpha(Node node, float alpha)
    {
        float clamped = Mathf.Clamp(alpha, 0f, 1f);
        if (node is MeshInstance3D mesh)
            mesh.Transparency = 1f - clamped;
        foreach (var child in node.GetChildren())
            ApplyIllusionAlpha(child, clamped);
    }

    private void CleanupBrainIllusions()
    {
        foreach (var node in _brainIllusionNodes)
            if (node != null && GodotObject.IsInstanceValid(node)) node.QueueFree();
        _brainIllusionNodes.Clear();
        _brainIllusionSprites.Clear();
    }

    private bool BrainCrimsonZone()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        try { return Player.GetPlayerBiome() == "Crimson"; }
        catch { return false; }
    }

    private void TickBrainOfCthulhu(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float td = PreHardTickDelta(dt);
        _brainClock += dt;
        bool expert = PreHardExpertMode;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.75f;

        // Enter phase 2 the moment the last Creeper dies.
        if (!_brainPhase2Entered && CreepersAlive == 0)
        {
            _brainPhase2Entered = true;
            _brainAi0 = -1f;
            _brainLocal1 = 0f;
            _brainLocal2 = 0;
            _brainAlpha0 = 0f;
            DamageImmune = false;
            if (CurrentPhaseIndex == 0 && Phases.Length > 1) EnterPhase(1);
            SoundManager.PlayBossRoar();
        }

        float missingAlphaFade = 0f;
        if (_brainAi0 >= 0f)
        {
            // Phase 1 invulnerability lasts only until every Creeper has died; the
            // out-of-Crimson fade state reuses ai[0]=2 without restoring immunity.
            DamageImmune = !_brainPhase2Entered;
            Vector3 dir = playerCenter - GlobalPosition;
            if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
            // Vanilla phase-1 drift speed: 1 px/tick.
            _brainVelPx = dir.Normalized() * 1f;

            if (_brainAi0 == 0f)
            {
                _brainLocal1 += td;
                if (_brainLocal1 >= _brainNextTeleportTicks)
                {
                    _brainLocal1 = 0f;
                    ChooseBrainTeleportTarget(false);
                    _brainAi0 = 1f;
                }
            }
            else if (_brainAi0 == 1f)
            {
                _brainAlpha0 += 5f * td;
                if (_brainAlpha0 >= 255f)
                {
                    _brainAlpha0 = 255f;
                    GlobalPosition = _brainTeleportTarget;
                    _brainAi0 = 2f;
                    SoundManager.PlayMagic();
                }
            }
            else if (_brainAi0 == 2f)
            {
                _brainAlpha0 -= 5f * td;
                if (_brainAlpha0 <= 0f)
                {
                    _brainAlpha0 = 0f;
                    _brainAi0 = 0f;
                    _brainNextTeleportTicks = 120f + GD.RandRange(0, 299);
                }
            }
        }
        else
        {
            DamageImmune = false;
            Vector3 dir = playerCenter - GlobalPosition;
            if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
            Vector3 desired = dir.Normalized() * 8f; // 8 px/tick phase 2 reel
            _brainVelPx = _brainVelPx.Lerp(desired, 1f - Mathf.Pow(50f / 51f, td));

            if (_brainAi0 == -1f)
            {
                _brainLocal1 += td;
                if (_brainHitFlag)
                {
                    _brainLocal1 -= GD.RandRange(0, 4);
                    _brainHitFlag = false;
                }
                if (_brainLocal1 >= _brainNextTeleportTicks)
                {
                    _brainLocal1 = 0f;
                    ChooseBrainTeleportTarget(true);
                    _brainAi0 = -2f;
                }
            }
            else if (_brainAi0 == -2f)
            {
                _brainVelPx *= Mathf.Pow(0.9f, td);
                _brainAlpha0 += 25f * td;
                if (_brainAlpha0 >= 255f)
                {
                    _brainAlpha0 = 255f;
                    GlobalPosition = _brainTeleportTarget;
                    _brainAi0 = -3f;
                    BrainTeleports++;
                    SoundManager.PlayMagic();
                }
            }
            else if (_brainAi0 == -3f)
            {
                _brainAlpha0 -= 25f * td;
                if (_brainAlpha0 <= 0f)
                {
                    _brainAlpha0 = 0f;
                    _brainAi0 = -1f;
                    _brainNextTeleportTicks = 60f + GD.RandRange(0, 119);
                }
            }
        }

        if (!BrainCrimsonZone())
        {
            if (_brainLocal3 < 120f) _brainLocal3 += td;
            if (_brainLocal3 > 60f)
                _brainVelPx = new Vector3(_brainVelPx.X, _brainVelPx.Y + (_brainLocal3 - 60f) * 0.25f * td, _brainVelPx.Z);
            _brainAi0 = 2f;
            _brainAlpha0 = 10f;
        }
        else if (_brainLocal3 > 0f)
        {
            _brainLocal3 = Mathf.Max(0f, _brainLocal3 - td);
        }

        GlobalPosition += _brainVelPx * PreHardPxPerTickToMetersPerSecond * dt;
        Velocity = Vector3.Zero;
        if (_brainAlpha0 > 0f) missingAlphaFade = _brainAlpha0;
        if (MainSprite != null)
        {
            int frame = _brainAi0 < 0f
                ? 4 + ((int)(_brainClock * 7f) % 4)
                : ((int)(_brainClock * 5f) % 4);
            MainSprite.ShowFrame(frame);
            SetSpriteMaterialAlpha(MainSprite, 1f - missingAlphaFade / 255f);
        }
        UpdateBrainIllusions();
    }

    private void ChooseBrainTeleportTarget(bool phase2)
    {
        Vector3 anchor = Player != null ? Player.GlobalPosition : GlobalPosition;
        if (phase2)
        {
            // Vanilla: 10..12 tiles (160..192 px = 5..6 m) in both axes around the player.
            float dx = GD.RandRange(160, 192) * PreHardPixelMeters * (GD.RandRange(0, 1) == 0 ? 1f : -1f);
            float dz = GD.RandRange(160, 192) * PreHardPixelMeters * (GD.RandRange(0, 1) == 0 ? 1f : -1f);
            float dy = GD.RandRange(-96, 128) * PreHardPixelMeters;
            _brainTeleportTarget = anchor + new Vector3(dx, dy, dz);
        }
        else
        {
            // Vanilla phase-1 teleport: 12..40 tiles (192..640 px = 6..20 m) offset.
            float dist = GD.RandRange(192, 640) * PreHardPixelMeters;
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            _brainTeleportTarget = anchor + dir * dist + Vector3.Up * (float)GD.RandRange(1.5f, 5.0f);
        }
        _brainLocal2 = 1;
    }

    /// <summary>Force Brain of Cthulhu to teleport now (tests/showcase).</summary>
    public void ForceBrainTeleport(bool phase2)
    {
        if (TypeId != "BrainOfCthulhu" || IsDead) return;
        if (phase2 && !_brainPhase2Entered)
        {
            foreach (var creeper in _creepers)
                if (creeper != null && GodotObject.IsInstanceValid(creeper) && !creeper.IsDead)
                    creeper.QueueFree();
            _creepers.Clear();
            _brainPhase2Entered = true;
            _brainAi0 = -1f;
            _brainLocal1 = 0f;
            _brainAlpha0 = 0f;
            DamageImmune = false;
            if (Phases.Length > 1) EnterPhase(1);
        }
        ChooseBrainTeleportTarget(phase2 || _brainPhase2Entered);
        if (_brainPhase2Entered)
        {
            _brainAi0 = -2f;
            _brainAlpha0 = 0f;
        }
        else
        {
            _brainAi0 = 1f;
            _brainAlpha0 = 0f;
        }
    }

    /// <summary>Force kill all living Creepers to enter Brain phase 2 (tests/showcase).</summary>
    public void ForceBrainPhase2()
    {
        if (TypeId != "BrainOfCthulhu" || IsDead) return;
        foreach (var creeper in _creepers)
            if (creeper != null && GodotObject.IsInstanceValid(creeper) && !creeper.IsDead)
                creeper.QueueFree();
        _creepers.Clear();
        if (!_brainPhase2Entered)
        {
            _brainPhase2Entered = true;
            _brainAi0 = -1f;
            _brainLocal1 = 0f;
            _brainAlpha0 = 0f;
            DamageImmune = false;
            if (Phases.Length > 1) EnterPhase(1);
            SoundManager.PlayBossRoar();
        }
    }

    private void CleanupPreHardmodeBoss()
    {
        CleanupBrainIllusions();
    }
    // ===== Shared pre-Hardmode hazard helper =====
    private BossHazardProjectile? SpawnPreHardHazardProjectile(Vector3 origin, Vector3 velocity,
        Color color, int damage, float radius, float lifeSeconds, string spriteName = "",
        int spriteFrames = 1, float spritePixel = 0.03125f, float spriteFps = 8f,
        bool disableTerrain = false, System.Action<BossHazardProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BossHazardProjectile
        {
            Name = $"PreHard{TypeId}Hazard",
            Velocity = velocity,
            BoltColor = color,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            SpritePixelWorldSize = spritePixel,
            SpriteFps = spriteFps,
            DisableTerrainCollision = disableTerrain,
        };
        configure?.Invoke(projectile);
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    // ===== Skeletron (NPC 35 / 36, aiStyle 11 / 12) and Dungeon Guardian (NPC 68) =====
    private float _skelSkullAccum;

    private void InitializeSkeletronOrGuardian()
    {
        _skelState = 0;
        _skelStateTimer = 0f;
        _skelSkullAccum = 0f;
        _skelVelPx = Vector3.Zero;
        _skelSpinClock = 0f;
        SkeletronSpins = 0;
        SkeletronSkullProjectilesSpawned = 0;
        SkeletronHandsSpawned = 0;
        DungeonGuardianRushes = 0;
        HideStaticSkeletronGlbHands(GetNodeOrNull<Node3D>("Model"));
        if (TypeId == "DungeonGuardian")
        {
            _skelState = 2;
            DungeonGuardianRushes = 1;
            ContactDamage = 9999;
            if (Health != null) Health.Defense = 9999;
        }
        else if (TypeId == "Skeletron" && !_skelSpawnedHands)
        {
            _skelSpawnedHands = true;
            SpawnSkeletronHand(-1);
            SpawnSkeletronHand(1);
        }
    }

    private static void HideStaticSkeletronGlbHands(Node? node)
    {
        if (node == null) return;
        if (node is Node3D n3d && (n3d.Name == "SkeletronHandL" || n3d.Name == "SkeletronHandR"))
            n3d.Visible = false;
        foreach (var child in node.GetChildren())
            HideStaticSkeletronGlbHands(child);
    }

    private void SpawnSkeletronHand(int side)
    {
        var container = GetParent();
        if (container == null) return;
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        float rightLen = 200f * PreHardPixelMeters * side;
        Vector3 toPlayer = FlatDirToPlayer();
        Vector3 right = toPlayer.Cross(Vector3.Up).Normalized();
        Vector3 pos = GlobalPosition + right * rightLen - Vector3.Up * (100f * PreHardPixelMeters);
        var hand = new SkeletronHand
        {
            Name = side < 0 ? "SkeletronHandLeft" : "SkeletronHandRight",
            TypeId = "SkeletronHand",
            OwnerBoss = this,
            PartKind = "SkeletronHand",
            Side = side,
            Player = Player,
            ContactDamage = PreHardScaledDamage(20f, 20f * 1.1f),
            MoveSpeed = 8f * PreHardPxPerTickToMetersPerSecond,
            IsFlying = true,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = BossPart.ScaleMaxHealth(600, diff, 1.3f, 0.85f),
            Defense = 14,
            KnockbackResistance = 1f,
        };
        hand.AddChild(health);
        hand.Health = health;
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.85f },
        };
        hand.AddChild(collider);
        hand.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_36",
            TotalFrames = 2,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AlwaysAnimate = false,
            PixelWorldSize = 0.037f,
            BottomOffsetY = -78f * 0.037f * 0.5f,
        };
        hand.AddChild(sprite);
        if (BossModel3D.AttachPartModel(hand, side < 0 ? "SkeletronHandLeft" : "SkeletronHand", 0.9f) is { } handModel)
        {
            handModel.Position = new Vector3(0f, -1.05f, 0f);
            sprite.SuppressMesh = true;
        }
        container.AddChild(hand);
        hand.GlobalPosition = pos;
        RegisterBossPart(hand);
        MainScene?.Network?.TrackHostEntity(hand);
        SkeletronHandsSpawned++;
    }

    private void TickSkeletronOrGuardian(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float td = PreHardTickDelta(dt);
        bool expert = PreHardExpertMode;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.75f;
        bool isGuardian = TypeId == "DungeonGuardian";
        int handsAlive = CountBossParts("SkeletronHand");
        int currentHp = Health?.CurrentHealth ?? 0;
        int maxHp = Health?.MaxHealth ?? 1;
        float hpFrac = maxHp > 0 ? currentHp / (float)maxHp : 0f;
        float dist = GlobalPosition.DistanceTo(Player.GlobalPosition);

        if (Player.IsDead || dist > 2000f * PreHardPixelMeters)
        {
            _skelState = 3;
        }
        if (!isGuardian && _skelState != 3 && MainScene?.DayCycleNode?.IsNight == false)
        {
            _skelState = 8; // 8 = daytime enraged rush (same behavior as ai[1] == 2)
            SoundManager.PlayBossRoar();
        }
        if (!isGuardian && CurrentPhaseIndex == 254) { /* keep explicit states below */ }

        if (_skelState != 1)
        {
            Health!.Defense = _preHardBaseDefense + (expert ? handsAlive * 25 : 0);
            if (_skelState == 0) ContactDamage = _preHardBaseContact;
        }

        switch (_skelState)
        {
            case 0: // Hover above player; curse spin begins after 800 ticks.
                {
                    if (!isGuardian)
                    {
                        _skelStateTimer += td;
                        if (_skelStateTimer >= 800f)
                        {
                            _skelState = 1;
                            _skelStateTimer = 0f;
                            SkeletronSpins++;
                            SoundManager.PlayBossRoar();
                            // Vanilla NPC.cs 18798: Red Hat Skeletron taunt 2..5 each spin cycle.
                            if (_redHatSkeletronMode)
                            {
                                int tauntNumber = RedHatTauntRollOverrideForTest >= 0
                                    ? Mathf.Clamp(RedHatTauntRollOverrideForTest, 2, 5)
                                    : GD.RandRange(2, 5);
                                VanillaChat.SaySkeletronTaunt(MainScene, tauntNumber);
                            }
                        }
                    }
                    Vector3 target = Player.GlobalPosition + Vector3.Up * (250f * PreHardPixelMeters);
                    float accelV = expert ? 0.03f : 0.02f;
                    float maxV = expert ? 4f : 2f;
                    float accelH = expert ? 0.07f : 0.05f;
                    float maxH = expert ? 9.5f : 8f;
                    float dy = target.Y - GlobalPosition.Y;
                    float desiredY = Mathf.Abs(dy) < 0.15f ? 0f : Mathf.Sign(dy) * maxV;
                    _skelVelPx.Y = MoveTowardScalar(_skelVelPx.Y, desiredY, accelV * td);
                    Vector3 flatDir = FlatDirToPlayer();
                    Vector3 horiz = new(_skelVelPx.X, 0f, _skelVelPx.Z);
                    Vector3 desiredH = flatDir * maxH;
                    float maxStepH = accelH * td;
                    Vector3 diffH = desiredH - horiz;
                    if (diffH.LengthSquared() <= maxStepH * maxStepH) horiz = desiredH;
                    else horiz += diffH.Normalized() * maxStepH;
                    _skelVelPx = new Vector3(horiz.X, _skelVelPx.Y, horiz.Z);

                    if (expert)
                    {
                        bool allowSkull = handsAlive < 2 || hpFrac < 0.75f;
                        if (allowSkull)
                        {
                            _skelSkullAccum += td;
                            float interval = handsAlive == 0 ? 40f : 80f;
                            if (_skelSkullAccum >= interval)
                            {
                                _skelSkullAccum = 0f;
                                FireSkeletronHomingSkull(handsAlive);
                            }
                        }
                    }
                    if (!isGuardian && hpFrac <= 0.5f && CurrentPhaseIndex == 0 && Phases.Length > 1)
                        EnterPhase(1);
                    break;
                }
            case 1: // 400-tick spinning charge; defense -10 and contact damage x1.3.
                {
                    _skelStateTimer += td;
                    if (_skelStateTimer >= 400f)
                    {
                        _skelState = 0;
                        _skelStateTimer = 0f;
                        _skelSkullAccum = 0f;
                    }
                    Health!.Defense = _preHardBaseDefense - 10 + (expert ? handsAlive * 25 : 0);
                    ContactDamage = Mathf.Max(1, Mathf.RoundToInt(_preHardBaseContact * 1.3f));
                    Vector3 dir = playerCenter - GlobalPosition;
                    if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
                    dir = dir.Normalized();
                    float speedPx = 1.5f;
                    if (expert)
                    {
                        speedPx = 3.5f;
                        float distPx = dir != Vector3.Zero ? GlobalPosition.DistanceTo(playerCenter) / PreHardPixelMeters : 0f;
                        foreach (float threshold in new[] { 150f, 200f, 250f, 300f, 350f, 400f, 450f, 500f, 550f, 600f })
                            if (distPx > threshold) speedPx *= 1.05f;
                        if (handsAlive == 0) speedPx *= 1.1f;
                        else if (handsAlive == 1) speedPx *= 1.05f;
                    }
                    _skelVelPx = dir * speedPx;
                    break;
                }
            case 2: // Dungeon Guardian / daytime Skeletron lethal rush.
            case 8:
                {
                    ContactDamage = 9999;
                    Health!.Defense = 9999;
                    Vector3 dir = playerCenter - GlobalPosition;
                    if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
                    _skelVelPx = dir.Normalized() * 8f;
                    break;
                }
            case 3: // Despawn drift (gravity-like fall and slow down).
                {
                    _skelVelPx.Y -= 0.1f * td;
                    _skelVelPx *= Mathf.Pow(0.95f, td);
                    break;
                }
        }

        GlobalPosition += _skelVelPx * PreHardPxPerTickToMetersPerSecond * dt;
        Velocity = Vector3.Zero;
        UpdateSkeletronVisual(td);
    }

    private static float MoveTowardScalar(float current, float target, float maxDelta)
    {
        if (Mathf.Abs(target - current) <= maxDelta) return target;
        return current + Mathf.Sign(target - current) * maxDelta;
    }

    private void FireSkeletronHomingSkull(int handsAlive)
    {
        var main = MainScene;
        if (main?.SpawnManager == null || Player == null || main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.35f;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.75f;
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        float speedPx = handsAlive == 0 ? 5f : 3f;
        float speedMps = speedPx * PreHardPxPerTickToMetersPerSecond;
        // Vanilla adds a small random spread and velocity inheritance.
        dir = dir.Rotated(Vector3.Up, (float)GD.RandRange(-0.12, 0.12)).Normalized();
        var projectile = SpawnPreHardHazardProjectile(origin, dir * speedMps + Velocity,
            new Color(0.78f, 0.82f, 1f), PreHardScaledDamage(17f), 0.42f, 300f / 60f,
            "Projectile_270", 3, 0.03125f, 10f, true, p =>
            {
                p.HomingDelaySeconds = 0f;
                p.HomingTurnRatePerSecond = 3.2f;
                p.HomingTargetSpeed = speedMps;
            });
        if (projectile != null) SkeletronSkullProjectilesSpawned++;
    }

    private void UpdateSkeletronVisual(float td)
    {
        var model = GetNodeOrNull<Node3D>("Model");
        if (model == null) return;
        if (_skelState is 1 or 2 or 8)
        {
            _skelSpinClock += 0.15f * td;
            model.Rotation = new Vector3(model.Rotation.X, model.Rotation.Y, _skelSpinClock);
        }
        else if (MainSprite != null)
        {
            MainSprite.ShowFrame((int)(_preHardClock * 6f) % 2);
        }
        else
        {
            model.Rotation = new Vector3(model.Rotation.X, model.Rotation.Y,
                Mathf.LerpAngle(model.Rotation.Z, 0f, 0.08f * td));
        }
    }

    /// <summary>Test hook: set the state-0 hover timer (ticks) to reach the 800-tick spin.</summary>
    public void SetSkeletronStateTimerForTest(float ticks)
    {
        if (TypeId == "Skeletron" && _skelState == 0)
            _skelStateTimer = ticks;
    }

    /// <summary>Force a Skeletron / Dungeon Guardian AI state (tests/showcase).</summary>
    public void ForceSkeletronAttack(string kind)
    {
        if (TypeId is not ("Skeletron" or "DungeonGuardian") || IsDead) return;
        switch (kind)
        {
            case "Hover":
                _skelState = 0; _skelStateTimer = 0f; _skelSkullAccum = 0f;
                break;
            case "Spin":
                _skelState = 1; _skelStateTimer = 0f;
                SkeletronSpins++;
                break;
            case "EnragedRush":
                _skelState = TypeId == "DungeonGuardian" ? 2 : 8;
                break;
        }
    }

    /// <summary>Fire one homing skull immediately (tests/showcase).</summary>
    public void ForceSkeletronSkullVolley()
    {
        if (TypeId != "Skeletron" || IsDead) return;
        FireSkeletronHomingSkull(CountBossParts("SkeletronHand"));
    }

    // ===== Wall of Flesh (NPC 113 / 114 / 115, aiStyle 27 / 28 / 29) =====
    private void InitializeWallOfFlesh()
    {
        _wofPartsSpawned = false;
        _wofTravelMeters = 0f;
        _wofDeathTimer = 0f;
        _wofStateTimer = 0f;
        _wofExtraHungrySpawned = 0;
        WallOfFleshHungryIISpawned = 0;
        _wofExtraHungrySlots.Clear();
        WallOfFleshEyesSpawned = 0;
        WallOfFleshHungrySpawned = 0;
        WallOfFleshSpeedMeters = 0f;
        Vector3 dir = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition - GlobalPosition
            : Vector3.Forward;
        dir.Y = 0f;
        _wofDirection = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        if (HitCollider?.Shape is BoxShape3D box)
            _wofVerticalSpan = box.Size.Y;
        else
            _wofVerticalSpan = 9.8f;
        float yaw = Mathf.Atan2(_wofDirection.X, _wofDirection.Z);
        var model = GetNodeOrNull<Node3D>("Model");
        if (model != null) model.Rotation = new Vector3(model.Rotation.X, yaw, model.Rotation.Z);
        if (HitCollider != null) HitCollider.Rotation = new Vector3(0f, yaw, 0f);
        SpawnWallOfFleshParts();
    }

    private void SpawnWallOfFleshParts()
    {
        if (_wofPartsSpawned) return;
        _wofPartsSpawned = true;
        SpawnWallOfFleshEye(1);
        SpawnWallOfFleshEye(-1);
        for (int i = 0; i < 11; i++)
            SpawnWallOfFleshHungry(i * 0.1f - 0.05f);
    }

    private void SpawnWallOfFleshEye(int slot)
    {
        var container = GetParent();
        if (container == null) return;
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        Vector3 pos = GlobalPosition + Vector3.Up * (_wofVerticalSpan * 0.25f * slot) + _wofDirection * 5.4f;
        var eye = new WallOfFleshEye
        {
            Name = slot > 0 ? "WallOfFleshEyeTop" : "WallOfFleshEyeBottom",
            TypeId = "WallOfFleshEye",
            OwnerBoss = this,
            PartKind = "WallOfFleshEye",
            EyeSlot = slot,
            Player = Player,
            ContactDamage = PreHardScaledDamage(50f, 50f * 1.5f),
            MoveSpeed = 5f * PreHardPxPerTickToMetersPerSecond,
            IsFlying = true,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = BossPart.ScaleMaxHealth(8000, diff, 0.7f, 0.85f),
            Defense = diff is "Expert" or "Master" or "Legendary" ? 6 : 0,
            KnockbackResistance = 1f,
        };
        eye.AddChild(health);
        eye.Health = health;
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 1.05f },
        };
        eye.AddChild(collider);
        eye.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_114",
            TotalFrames = 2,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AlwaysAnimate = false,
            PixelWorldSize = 0.03125f,
            BottomOffsetY = -106f * 0.03125f * 0.5f,
        };
        eye.AddChild(sprite);
        if (BossModel3D.AttachPartModel(eye, "WallOfFleshEye", 1.0f) is { } eyeModel)
        {
            eyeModel.Position = new Vector3(0f, -1.4f, 0f);
            sprite.SuppressMesh = true;
        }
        container.AddChild(eye);
        eye.GlobalPosition = pos;
        RegisterBossPart(eye);
        MainScene?.Network?.TrackHostEntity(eye);
        WallOfFleshEyesSpawned++;
    }

    private void SpawnWallOfFleshHungry(float slotOffset)
    {
        var container = GetParent();
        if (container == null) return;
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        Vector3 pos = GlobalPosition + Vector3.Up * ((slotOffset - 0.5f) * _wofVerticalSpan) + _wofDirection * 5.8f;
        var hungry = new WallOfFleshHungry
        {
            Name = "TheHungry",
            TypeId = "TheHungry",
            // Skip EntityRegistry default stats so vanilla Expert/Master scaling sticks.
            SpawnedFromStatue = true,
            OwnerBoss = this,
            PartKind = "WallOfFleshHungry",
            SlotOffset = slotOffset,
            Player = Player,
            ContactDamage = PreHardScaledDamage(30f),
            MoveSpeed = 4f * PreHardPxPerTickToMetersPerSecond,
            IsFlying = true,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = BossPart.ScaleMaxHealth(240, diff, 0.7f, 0.85f),
            Defense = diff is "Expert" or "Master" or "Legendary" ? 16 : 10,
            KnockbackResistance = 0.1f,
        };
        hungry.AddChild(health);
        hungry.Health = health;
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = 0.65f },
        };
        hungry.AddChild(collider);
        hungry.HitCollider = collider;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_115",
            TotalFrames = 3,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 3,
            AnimationFps = 9f,
            AlwaysAnimate = true,
            PixelWorldSize = 0.04f,
            BottomOffsetY = -38f * 0.04f * 0.5f,
        };
        hungry.AddChild(sprite);
        container.AddChild(hungry);
        hungry.GlobalPosition = pos;
        RegisterBossPart(hungry);
        MainScene?.Network?.TrackHostEntity(hungry);
        WallOfFleshHungrySpawned++;
        _wofExtraHungrySlots.Add(slotOffset);
    }

    private void TickWallOfFlesh(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float td = PreHardTickDelta(dt);
        float hpFrac = WallOfFleshHealthFraction;
        if (Player.IsDead)
        {
            _wofDeathTimer += td;
            if (_wofDeathTimer >= 180f)
            {
                Health?.Kill();
                return;
            }
        }
        else
        {
            _wofDeathTimer = Mathf.Max(0f, _wofDeathTimer - td * 2f);
        }

        if (Health != null)
            Health.Defense = _preHardBaseDefense;

        // Vanilla aiStyle 27 speed progression (px/tick).
        float speedPx = 1.5f;
        if (hpFrac < 0.75f) speedPx += 0.25f;
        if (hpFrac < 0.5f) speedPx += 0.4f;
        if (hpFrac < 0.25f) speedPx += 0.5f;
        if (hpFrac < 0.1f) speedPx += 0.6f;
        if (PreHardExpertMode)
        {
            if (hpFrac < 0.66f) speedPx += 0.3f;
            if (hpFrac < 0.33f) speedPx += 0.3f;
            if (hpFrac < 0.05f) speedPx += 0.6f;
            if (hpFrac < 0.035f) speedPx += 0.6f;
            if (hpFrac < 0.025f) speedPx += 0.6f;
            speedPx *= 1.35f;
            speedPx += 0.35f;
        }
        WallOfFleshSpeedMeters = speedPx * PreHardPxPerTickToMetersPerSecond;

        // 3D wall mapping: advance as a vertical plane along the fixed horizontal axis
        // chosen at spawn while following the player's altitude (vanilla draw-area center).
        Vector3 step = _wofDirection * (WallOfFleshSpeedMeters * dt);
        GlobalPosition += step;
        _wofTravelMeters += WallOfFleshSpeedMeters * dt;
        float targetY = Player.GlobalPosition.Y + 0.8f;
        GlobalPosition = new Vector3(GlobalPosition.X,
            Mathf.MoveToward(GlobalPosition.Y, targetY, 3.0f * dt), GlobalPosition.Z);

        TickWallOfFleshTongue();

        if (hpFrac <= 0.45f && CurrentPhaseIndex == 0 && Phases.Length > 1)
            EnterPhase(1);
        Velocity = Vector3.Zero;

        // Vanilla Expert: extra The Hungry can spawn up to 10 living at unique vertical slots.
        if (PreHardExpertMode && MainScene?.Network?.IsClient != true)
        {
            int aliveHungry = WallOfFleshHungryAlive;
            float threshold = 1f + hpFrac * 10f;
            threshold *= threshold;
            if (threshold < 400f) threshold = (threshold * 19f + 400f) / 20f;
            if (threshold < 60f) threshold = (threshold * 3f + 60f) / 4f;
            if (threshold < 20f) threshold = (threshold + 20f) / 2f;
            int denom = Mathf.Max(1, (int)(threshold * 0.7f));
            if (aliveHungry < 10 && GD.RandRange(0, denom - 1) == 0)
                TrySpawnWallOfFleshExtraHungry();
        }
    }

    private void TickWallOfFleshTongue()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return;
        bool inUnderworld = false;
        if (MainScene?.Terrain != null)
        {
            Vector3 local = MainScene.Terrain.ToLocal(Player.GlobalPosition);
            var cell = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
                Mathf.FloorToInt(local.Z));
            inUnderworld = BiomeDetector.GetDepthLayerAt(cell.X, cell.Y, cell.Z) == DepthLayer.Underworld;
        }

        // Vanilla Player.WOFTongue: in the Underworld near the wall, AddBuff(37, 10) Horrified;
        // while the Wall of Flesh is alive, UpdateBuffs keeps gross/Horrified active.
        if (inUnderworld || Player.Buffs.HasBuff("Horrified"))
        {
            if (!Player.Buffs.HasBuff("Horrified"))
                WallOfFleshHorrifiedApplications++;
            Player.Buffs.ApplyBuff("Horrified", 10f / 60f + 0.001f, log: false);
        }
        bool gross = inUnderworld || Player.Buffs.HasBuff("Horrified") ||
            Player.Buffs.HasBuff("TheTongue");
        if (!gross) return;

        // Vanilla gross branch: player.Y < UnderworldLayer*16 (mapped to not in Underworld)
        // or behind the wall center by more than 40 px -> AddBuff(38, 10) The Tongue.
        bool above = !inUnderworld;
        bool behind = (Player.GlobalPosition - GlobalPosition).Dot(_wofDirection) < -40f * PreHardPixelMeters;
        if (above || behind)
        {
            if (!Player.Buffs.HasBuff("TheTongue"))
                WallOfFleshTongueApplications++;
            Player.Buffs.ApplyBuff("TheTongue", 10f / 60f + 0.001f, log: false);
        }

        // Vanilla WOFTongue hit slab (140 px wide centered on the wall): 50 contact damage
        // scaled by difficulty with PlayerDeathReason.LegacyDefault() (ByOther 255).
        float planeOffset = Mathf.Abs((Player.GlobalPosition - GlobalPosition).Dot(_wofDirection));
        if (planeOffset <= 70f * PreHardPixelMeters)
        {
            int damage = PreHardScaledDamage(50f, 50f * 1.5f);
            Vector3 knockDir = Player.GlobalPosition - GlobalPosition;
            knockDir.Y = 0f;
            knockDir = knockDir.LengthSquared() > 0.001f ? knockDir.Normalized() : -_wofDirection;
            Player.TakeDamage(damage, knockDir, 6f, DamageType.Contact,
                PlayerDeathSource.ByOther(Player.VanillaDeathOtherLegacySlain));
        }
    }

    private float? PickFreeWallHungrySlot()
    {
        var used = new List<float>();
        foreach (Node node in GetTree().GetNodesInGroup("boss_part"))
        {
            if (node is WallOfFleshHungry hungry && GodotObject.IsInstanceValid(hungry) &&
                hungry.OwnerBoss == this && hungry.PartKind == "WallOfFleshHungry" && !hungry.IsDead)
                used.Add(hungry.SlotOffset);
        }
        var candidates = new List<float>();
        for (int i = 0; i < 10; i++)
        {
            float slot = i * 0.1f - 0.05f;
            bool taken = false;
            foreach (float u in used)
                if (Mathf.Abs(u - slot) < 0.001f) { taken = true; break; }
            if (!taken) candidates.Add(slot);
        }
        if (candidates.Count == 0) return null;
        return candidates[GD.RandRange(0, candidates.Count - 1)];
    }

    private bool TrySpawnWallOfFleshExtraHungry()
    {
        float? slot = PickFreeWallHungrySlot();
        if (!slot.HasValue) return false;
        SpawnWallOfFleshHungry(slot.Value);
        _wofExtraHungrySpawned++;
        return true;
    }

    /// <summary>Fire one EyeLaser burst from every living Wall of Flesh Eye (tests/showcase).</summary>
    public int ForceWallOfFleshEyeShot()
    {
        if (TypeId != "WallOfFlesh" || IsDead) return 0;
        int fired = 0;
        foreach (Node node in GetTree().GetNodesInGroup("boss_part"))
        {
            if (node is WallOfFleshEye eye && GodotObject.IsInstanceValid(eye) &&
                eye.OwnerBoss == this && eye.PartKind == "WallOfFleshEye" && !eye.IsDead)
            {
                eye.ForceFireBurst(1);
                fired += 1;
            }
        }
        return fired;
    }

    /// <summary>Force the Expert extra-Hungry spawn path (tests/showcase).</summary>
    public int ForceWallOfFleshSpawnExtraHungry()
    {
        if (TypeId != "WallOfFlesh" || IsDead) return 0;
        return TrySpawnWallOfFleshExtraHungry() ? 1 : 0;
    }

    // ===== Queen Bee (NPC 222, aiStyle 43) =====
    private float _beePrevAttack = -1f;
    private float _beeChargeCooldown;
    private int _beeChargesDone;
    private bool _beeChargingDecel;
    private float _beeSpawnAccum;

    private void InitializeQueenBee()
    {
        _beeAi0 = 0f;
        _beeAi1 = 0f;
        _beeAi2 = 0f;
        _beeVelPx = Vector3.Zero;
        _beePrevAttack = -1f;
        _beeChargeCooldown = 0f;
        _beeChargesDone = 0;
        _beeChargingDecel = false;
        _beeSpawnAccum = 0f;
        _beeEnemySpawnCooldown = 0;
        _beeClock = 0f;
        QueenBeeStingersFired = 0;
        QueenBeeBeesSpawned = 0;
        QueenBeeAttacksStarted = 0;
        QueenBeeDefense = _preHardBaseDefense;
    }

    private float QueenBeeEnrage()
    {
        float score = 0f;
        try
        {
            var terrain = MainScene?.Terrain;
            if (terrain != null)
            {
                Vector3I voxel = (Vector3I)terrain.ToLocal(GlobalPosition).Floor();
                int surface = BiomeDetector.GetPlayableSurfaceHeight(voxel.X, voxel.Z);
                if (voxel.Y > surface + 1) score += 1f;
            }
            if (Player != null && GodotObject.IsInstanceValid(Player) && Player.GetPlayerBiome() != "Jungle")
                score += 1f;
        }
        catch
        {
            // Test worlds without terrain grids: default to calm unless biome lookup succeeds.
        }
        return score;
    }

    private bool QueenBeePlayerAbove()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return false;
        return GlobalPosition.Y > Player.GlobalPosition.Y + 1.5f;
    }

    private static Vector3 HorizontalFlat(Vector3 v)
    {
        v.Y = 0f;
        return v;
    }

    private void FireQueenBeeStinger(Vector3 origin)
    {
        var main = MainScene;
        if (main == null || Player == null || main.Network?.IsClient == true) return;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.75f;
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Down;
        dir = dir.Normalized();
        float speedPx = 8f;
        if (PreHardExpertMode)
        {
            speedPx += 2f;
            if (Health != null && Health.CurrentHealth < Health.MaxHealth / 10) speedPx += 3f;
        }
        speedPx += 7f * QueenBeeEnrageScore;
        float spread = (80f - 39f * QueenBeeEnrageScore) * PreHardPixelMeters * 0.25f;
        Vector3 aim = origin + Vector3.Up * 0.2f;
        Vector3 jitter = new((float)GD.RandRange(-spread, spread), (float)GD.RandRange(-spread * 0.5f, spread * 0.5f),
            (float)GD.RandRange(-spread, spread));
        Vector3 shootDir = (target + jitter - aim);
        if (shootDir.LengthSquared() < 0.001f) shootDir = dir;
        shootDir = shootDir.Normalized();
        var projectile = SpawnPreHardHazardProjectile(aim, shootDir * (speedPx * PreHardPxPerTickToMetersPerSecond),
            new Color(1f, 0.78f, 0.18f), PreHardScaledDamage(11f), 0.28f, 300f / 60f,
            "Projectile_719", 1, 0.03125f, 8f, false);
        if (projectile != null) QueenBeeStingersFired++;
    }

    private void SpawnQueenBeeEnemy()
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null || MainScene?.Network?.IsClient == true || Player == null) return;
        bool hornet = GD.RandRange(0, 1) == 1 &&
            Terraria3D.entities.EntityRegistry.Exists("HornetFatty");
        string typeId = hornet ? "HornetFatty" : "Bee";
        if (!Terraria3D.entities.EntityRegistry.Exists(typeId)) typeId = "Bee";
        Vector3 origin = GlobalPosition + FlatDirToPlayer() * 1.2f + Vector3.Up * 0.2f;
        spawner.SpawnMinion(typeId, origin);
        QueenBeeBeesSpawned++;
    }

    private void EnterQueenBeeAttack(int state, float previous)
    {
        _beeAi0 = state;
        _beeAi1 = 0f;
        _beeAi2 = 0f;
        _beePrevAttack = previous;
        _beeChargesDone = 0;
        _beeChargingDecel = false;
        _beeChargeCooldown = 0f;
        _beeSpawnAccum = 0f;
        QueenBeeAttacksStarted++;
    }

    private void TickQueenBee(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float td = PreHardTickDelta(dt);
        _beeClock += dt;
        bool expert = PreHardExpertMode;
        int currentHp = Health?.CurrentHealth ?? 0;
        int maxHp = Health?.MaxHealth ?? 1;
        float hpFrac = maxHp > 0 ? currentHp / (float)maxHp : 0f;
        float num658 = QueenBeeEnrage();
        QueenBeeEnrageScore = num658;
        float dist = GlobalPosition.DistanceTo(Player.GlobalPosition);
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.75f;

        int defense = _preHardBaseDefense;
        if (expert)
            defense += (int)(20f * (1f - hpFrac));
        Health!.Defense = defense;
        QueenBeeDefense = defense;

        if (Player.IsDead)
        {
            _beeAi0 = 5f;
        }
        else if (_beeAi0 != 5f && dist > 3000f * PreHardPixelMeters)
        {
            _beeAi0 = 4f;
            _beeAi1 = 0f;
        }

        switch ((int)_beeAi0)
        {
            case 5: // Despawn
                {
                    Vector3 playerDir = HorizontalFlat(GlobalPosition - Player.GlobalPosition);
                    if (playerDir.LengthSquared() < 0.001f) playerDir = Vector3.Forward;
                    _beeVelPx += playerDir.Normalized() * (0.08f * td);
                    _beeVelPx *= Mathf.Pow(0.98f, td);
                    break;
                }
            case -1: // Select next attack: 0 (charge/hover), 2 (fly above), 3 (stinger barrage).
                {
                    int pick;
                    int guard = 0;
                    do
                    {
                        int roll = GD.RandRange(0, 2);
                        pick = roll switch { 1 => 2, 2 => 3, _ => 0 };
                        guard++;
                    } while (pick == (int)_beePrevAttack && guard < 16);
                    EnterQueenBeeAttack(pick, _beePrevAttack);
                    break;
                }
            case 0:
                {
                    // Vanilla num662: Expert scales cycle count with missing life; enrage adds 1.
                    int cycles = 2;
                    if (expert)
                    {
                        if (hpFrac < 0.5f) cycles++;
                        if (hpFrac < 1f / 3f) cycles++;
                        if (hpFrac < 0.2f) cycles++;
                    }
                    cycles += (int)num658;

                    float maxV = 12f;
                    float accelV = 0.15f;
                    if (expert)
                    {
                        if (hpFrac < 0.75f) { maxV += 1f; accelV += 0.05f; }
                        if (hpFrac < 0.5f) { maxV += 1f; accelV += 0.05f; }
                        if (hpFrac < 0.25f) { maxV += 2f; accelV += 0.05f; }
                        if (hpFrac < 0.1f) { maxV += 2f; accelV += 0.1f; }
                    }
                    maxV += 3f * num658;
                    accelV += 0.5f * num658;
                    float closeRange = (20f + 20f * num658) * PreHardPixelMeters;

                    if (!_beeChargingDecel && _beeChargeCooldown <= 0f &&
                        Mathf.Abs(GlobalPosition.Y - playerCenter.Y) < closeRange)
                    {
                        // Charge straight at the player (vanilla state 0 even-tick charge).
                        float chargeSpeed = expert ? 16f : 12f;
                        if (expert)
                        {
                            if (hpFrac < 0.75f) chargeSpeed += 2f;
                            if (hpFrac < 0.5f) chargeSpeed += 2f;
                            if (hpFrac < 0.25f) chargeSpeed += 2f;
                            if (hpFrac < 0.1f) chargeSpeed += 2f;
                        }
                        chargeSpeed += 7f * num658;
                        Vector3 dir = playerCenter - GlobalPosition;
                        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
                        _beeVelPx = dir.Normalized() * chargeSpeed;
                        _beeChargingDecel = true;
                        _beeChargeCooldown = 45f;
                        _beeChargesDone++;
                        SoundManager.PlaySwing();
                        if (_beeChargesDone >= cycles * 2)
                            EnterQueenBeeAttack(-1, 0f);
                    }
                    else if (_beeChargingDecel)
                    {
                        _beeChargingDecel = true;
                        _beeVelPx *= Mathf.Pow(0.9f, td);
                        if (hpFrac < 0.5f) _beeVelPx *= Mathf.Pow(0.9f, td);
                        if (hpFrac < 1f / 3f) _beeVelPx *= Mathf.Pow(0.9f, td);
                        if (hpFrac < 0.2f) _beeVelPx *= Mathf.Pow(0.9f, td);
                        if (num658 > 0f) _beeVelPx *= Mathf.Pow(0.7f, td);
                        float threshold = 0.1f;
                        if (expert)
                        {
                            if (hpFrac < 0.5f) threshold += 0.05f;
                            if (hpFrac < 1f / 3f) threshold += 0.05f;
                            if (hpFrac < 0.2f) threshold += 0.05f;
                        }
                        if (_beeVelPx.Length() < threshold)
                        {
                            _beeChargingDecel = false;
                            _beeChargeCooldown = 18f;
                            if (_beeChargesDone >= cycles * 2)
                                EnterQueenBeeAttack(-1, 0f);
                        }
                    }
                    else
                    {
                        _beeChargeCooldown = Mathf.Max(0f, _beeChargeCooldown - td);
                        // Hover around the player's vertical band.
                        float dy = playerCenter.Y - GlobalPosition.Y;
                        if (Mathf.Abs(dy) > 0.05f)
                            _beeVelPx.Y += Mathf.Sign(dy) * accelV * td;
                        _beeVelPx.Y = Mathf.Clamp(_beeVelPx.Y, -maxV, maxV);
                        float hd = HorizontalFlat(playerCenter - GlobalPosition).Length();
                        Vector3 flat = FlatDirToPlayer();
                        if (hd > 600f * PreHardPixelMeters)
                        {
                            _beeVelPx += flat * (0.15f * td);
                        }
                        else if (hd < 300f * PreHardPixelMeters)
                        {
                            _beeVelPx -= flat * (0.15f * td);
                        }
                        else
                        {
                            _beeVelPx.X *= Mathf.Pow(0.8f, td);
                            _beeVelPx.Z *= Mathf.Pow(0.8f, td);
                        }
                        _beeVelPx.X = Mathf.Clamp(_beeVelPx.X, -16f, 16f);
                        _beeVelPx.Z = Mathf.Clamp(_beeVelPx.Z, -16f, 16f);
                    }
                    break;
                }
            case 2: // Fly to 200 px above the player, then transition into chase/spit state 1.
                {
                    Vector3 target = Player.GlobalPosition + Vector3.Up * (200f * PreHardPixelMeters);
                    Vector3 delta = target - GlobalPosition;
                    if (delta.Length() < 200f * PreHardPixelMeters)
                    {
                        _beeAi0 = 1f;
                        _beeAi1 = 0f;
                        _beeAi2 = 0f;
                        _beeSpawnAccum = 0f;
                        break;
                    }
                    float accel = expert ? 0.1f : 0.07f;
                    _beeVelPx = SteerPreHardPx(_beeVelPx, delta, accel, 12f, td);
                    break;
                }
            case 1: // Chase/dive state entered from state 2; spits 6 groups of Bees/Hornets.
                {
                    _beeAi1 += td;
                    if (expert)
                    {
                        _beeAi1 += 0.5f * td;
                        if (hpFrac < 0.75f) _beeAi1 += 0.25f * td;
                        if (hpFrac < 0.5f) _beeAi1 += 0.25f * td;
                        if (hpFrac < 0.25f) _beeAi1 += 0.25f * td;
                        if (hpFrac < 0.1f) _beeAi1 += 0.25f * td;
                    }
                    float interval = Mathf.Max(4f, 40f - 18f * num658);
                    _beeSpawnAccum += td;
                    bool canHit = GlobalPosition.Y > Player.GlobalPosition.Y + 0.5f ||
                        HorizontalFlat(GlobalPosition - Player.GlobalPosition).Length() < 12f;
                    if (_beeSpawnAccum >= interval)
                    {
                        _beeSpawnAccum = 0f;
                        if (canHit) SpawnQueenBeeEnemy();
                        _beeAi2++;
                    }
                    float distToPlayer = GlobalPosition.DistanceTo(playerCenter);
                    bool blocked = distToPlayer > 400f * PreHardPixelMeters || !canHit;
                    if (blocked)
                    {
                        Vector3 flat = FlatDirToPlayer();
                        // Steer toward a point ahead of the player's center so it descends on target.
                        Vector3 target = playerCenter + flat * 2.0f - Vector3.Up * 0.5f;
                        _beeVelPx = SteerPreHardPx(_beeVelPx, target - GlobalPosition, 0.1f, 14f, td);
                    }
                    else
                    {
                        _beeVelPx *= Mathf.Pow(0.9f, td);
                    }
                    if (_beeAi2 > 5f)
                    {
                        EnterQueenBeeAttack(-1, 1f);
                    }
                    break;
                }
            case 3: // Hover 300 px above player and fire QueenBeeStinger volleys.
                {
                    float maxV = expert ? 6f : 4f;
                    float accel = expert ? 0.075f : 0.05f;
                    accel += 0.2f * num658;
                    maxV += 6f * num658;
                    Vector3 target = Player.GlobalPosition + Vector3.Up * (300f * PreHardPixelMeters);
                    Vector3 delta = target - GlobalPosition;
                    if (delta.Length() > 100f * PreHardPixelMeters)
                        _beeVelPx = SteerPreHardPx(_beeVelPx, delta, accel, maxV, td);
                    else
                        _beeVelPx *= Mathf.Pow(0.95f, td);
                    _beeAi1 += td;
                    float interval;
                    if (expert)
                    {
                        interval = hpFrac < 0.1f ? 15f : hpFrac < 1f / 3f ? 25f : hpFrac >= 0.5f ? 35f : 30f;
                    }
                    else
                    {
                        interval = 40f;
                    }
                    interval = Mathf.Max(4f, interval - 5f * num658);
                    int tickSlot = (int)(_beeAi1 / interval);
                    if (_beeAi1 >= interval - 1f && Mathf.Abs(_beeAi1 - Mathf.Round(_beeAi1)) < 0.75f &&
                        QueenBeePlayerAbove())
                    {
                        // Fire once per interval window.
                        float window = Mathf.Floor(_beeAi1 / interval);
                        if (Mathf.Abs(_beeSpawnAccum - window) > 0.1f)
                        {
                            _beeSpawnAccum = window;
                            FireQueenBeeStinger(GlobalPosition + Vector3.Down * 0.75f);
                        }
                    }
                    float total = interval * (20f - 5f * num658);
                    if (_beeAi1 > total)
                    {
                        EnterQueenBeeAttack(-1, 3f);
                    }
                    break;
                }
            case 4: // Return toward the player after being far away.
                {
                    Vector3 dir = (playerCenter - GlobalPosition);
                    if (dir.LengthSquared() > 0.001f) dir = dir.Normalized();
                    Vector3 desired = dir * (14f * 1f);
                    _beeVelPx = (_beeVelPx * 14f + desired) / 15f;
                    if (dist <= 2000f * PreHardPixelMeters)
                        EnterQueenBeeAttack(-1, 4f);
                    break;
                }
        }

        GlobalPosition += _beeVelPx * PreHardPxPerTickToMetersPerSecond * dt;
        Velocity = Vector3.Zero;
        if (MainSprite != null)
            MainSprite.ShowFrame((int)(_beeClock * 10f) % 12);
    }

    /// <summary>Force a Queen Bee AI state (tests/showcase).</summary>
    public void ForceQueenBeeAttack(string kind)
    {
        if (TypeId != "QueenBee" || IsDead) return;
        switch (kind)
        {
            case "Charge":
                EnterQueenBeeAttack(0, -1f);
                _beeChargeCooldown = 0f;
                _beeChargingDecel = false;
                break;
            case "FlyAbove":
                EnterQueenBeeAttack(2, -1f);
                break;
            case "ChaseSpit":
                EnterQueenBeeAttack(1, -1f);
                break;
            case "StingerBarrage":
                if (GlobalPosition.Y <= (Player?.GlobalPosition.Y ?? 0f) + 2f)
                    GlobalPosition += Vector3.Up * 4f;
                EnterQueenBeeAttack(3, -1f);
                break;
            case "Reposition":
                EnterQueenBeeAttack(4, -1f);
                break;
            case "Despawn":
                _beeAi0 = 5f;
                break;
        }
    }

    /// <summary>Fire one Queen Bee stinger immediately (tests/showcase).</summary>
    public void ForceQueenBeeStinger()
    {
        if (TypeId != "QueenBee" || IsDead) return;
        FireQueenBeeStinger(GlobalPosition + Vector3.Down * 0.75f);
    }

}
