using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Blood Moon fishing enemies (vanilla 1.4.6.2):
/// - NPC 586 Zombie Merman (AI_003 land fighter, 400 HP / 20 def / 40 damage, 14 frames)
/// - NPC 587 Eyeball Flying Fish / Wandering Eye Fish (AI_044 erratic flyer, 4 frames)
/// - NPC 619 Blood Squid (AI_005 spectral squid, fires Projectile 811)
/// - NPC 620 Hemogoblin Shark (AI_107 improved walker, leaps and fires Projectile 811)
/// - NPC 621-623 Blood Eel (AI_006 worm, 15 body + 1 tail visual chain, 6000 HP head)
/// - NPC 618 Dreadnautilus (AI_117 Blood Nautilus mini-boss: charge, Projectile 814
///   barrage and calls up to three Blood Squids)
/// Stats, sprites, frame counts, hit/death sound cues and drop tables are taken from
/// NPC.SetDefaults / Main.npcFrameCount / ItemDropDatabase.RegisterBloodMoonFishing.
/// </summary>
public partial class BloodMoonFishingEnemy : Entity
{
    public enum BloodMoonBehavior
    {
        Ground,
        FlyingFish,
        FlyingSquid,
        GroundShark,
        FlyingEel,
        Dreadnautilus,
    }

    public readonly record struct BloodMoonEnemyInfo(
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int Damage,
        int ShotDamage,
        float Speed,
        float WidthPx,
        float HeightPx,
        BloodMoonBehavior Behavior,
        string HitSound,
        string DeathSound,
        int SoundVariants = 1,
        float PixelSize = 0.03125f);

    public static readonly Dictionary<int, BloodMoonEnemyInfo> Info = new()
    {
        // NPC 586: width 18, height 40, aiStyle 3, NPCHit18/NPCDeath21, rarity 1, 10 silver.
        [586] = new("NPC_586", 14, 400, 20, 40, 0, 4.0f, 18f, 40f,
            BloodMoonBehavior.Ground, "NPC_Hit_18", "NPC_Killed_21"),
        // NPC 587: width 32, height 18, aiStyle 44, 4-frame hovering fish.
        [587] = new("NPC_587", 4, 300, 18, 35, 0, 4.8f, 32f, 18f,
            BloodMoonBehavior.FlyingFish, "NPC_Hit_1", "NPC_Killed_1"),
        // NPC 619: width/height 44, aiStyle 5, 750 HP, Projectile 811 (35 damage).
        [619] = new("NPC_619", 6, 750, 16, 60, 35, 6.0f, 44f, 44f,
            BloodMoonBehavior.FlyingSquid, "NPC_Hit_1", "NPC_Killed_1"),
        // NPC 620: width 34, height 58, aiStyle 107, 21 frames, DD2 Drakin hurt/death,
        // Projectile 811 (classic 40, expert 30 interpolation -> 40 classic base here).
        [620] = new("NPC_620", 21, 5000, 30, 70, 40, 4.4f, 34f, 58f,
            BloodMoonBehavior.GroundShark, "dd2_drakin_hurt", "dd2_drakin_death", 3),
        // NPC 621 Blood Eel head: 28x28, 6000 HP / 0 def / 90 damage; 15 body + 1 tail.
        [621] = new("NPC_621", 1, 6000, 0, 90, 0, 6.4f, 28f, 28f,
            BloodMoonBehavior.FlyingEel, "NPC_Hit_1", "NPC_Killed_1"),
        // NPC 618 Dreadnautilus: 100x100, 7000 HP / 24 def / 55 damage, 4 frames.
        [618] = new("NPC_618", 4, 7000, 24, 55, 30, 7.5f, 100f, 100f,
            BloodMoonBehavior.Dreadnautilus, "NPC_Hit_1", "NPC_Killed_1"),
    };

    public const int BloodEelBodySegments = 15;
    public const int BloodEelTailSegments = 1;
    public const int BloodEelSegmentCount = BloodEelBodySegments + BloodEelTailSegments;

    public int NpcId { get; set; }
    public BloodMoonEnemyInfo Data { get; private set; }
    public int AttackDamage { get; private set; }
    public int ShotDamage { get; private set; }

    // Test/showcase telemetry.
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int AttackSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int AttackCount { get; private set; }
    public string LastAttackName { get; private set; } = string.Empty;
    public int BloodShotsFiredCount { get; private set; }
    public int DreadnautilusSquidsSummoned { get; private set; }
    public int AIStateCode => _state;
    public bool HasBloodMoonAudio => HurtSoundCount > 0 || DeathSoundCount > 0 || AttackSoundCount > 0;
    public bool IsDreadnautilus => NpcId == 618;
    public bool IsBloodEelHead => NpcId == 621;
    public int EelSegmentCount => _eelSegments.Count;

    /// <summary>Test hook: -1 = random drops, 0 = force every drop to pass, 1 = force none.</summary>
    public int DropRollOverrideForTest { get; set; } = -1;

    private readonly List<Hd2dSprite> _eelSegments = [];
    private readonly List<Node3D?> _eelSegmentModels = [];
    private readonly List<Vector3> _eelTrail = [];
    private float _attackCooldown = 0.9f;
    private float _retargetTimer;
    private Node3D? _target;
    private float _animClock;
    private float _stateTimer;
    private float _trailTimer;
    private bool _shotPending;
    private int _state;

    // Dreadnautilus AI_117 state.
    private float _stateTicks;
    private float _hoverAngle;
    private int _attackCycle;
    private float _nextBarrageTick = 90f;
    private bool _chargeInitiated;
    private bool _chargeCuePlayed;
    private Vector3 _chargeDirection = Vector3.Forward;
    private int _summonsDone;
    private bool _emergenceDustSpawned;

    private static Color DustColor(int npcId) => npcId switch
    {
        586 => new Color(0.86f, 0.22f, 0.25f),
        587 => new Color(0.92f, 0.28f, 0.30f),
        619 => new Color(0.96f, 0.16f, 0.24f),
        620 => new Color(0.90f, 0.20f, 0.25f),
        621 => new Color(0.82f, 0.16f, 0.22f),
        618 => new Color(0.98f, 0.18f, 0.28f),
        _ => new Color(0.9f, 0.2f, 0.25f),
    };

    public static bool IsFlyingNpc(int npcId) =>
        Info.TryGetValue(npcId, out var info) &&
        info.Behavior is BloodMoonBehavior.FlyingFish or BloodMoonBehavior.FlyingSquid or
            BloodMoonBehavior.FlyingEel or BloodMoonBehavior.Dreadnautilus;

    public static BloodMoonFishingEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
    {
        if (main == null || main.Network?.IsClient == true || !Info.TryGetValue(npcId, out var data))
            return null;
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float lifeMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        float damageMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        int maxLife = Math.Max(1, (int)Math.Round(data.Life * lifeMult));
        int damage = Math.Max(1, (int)Math.Round(data.Damage * damageMult));
        int shotDamage = data.ShotDamage > 0 ? Math.Max(1, (int)Math.Round(data.ShotDamage * damageMult)) : 0;
        bool flying = IsFlyingNpc(npcId);
        var enemy = new BloodMoonFishingEnemy
        {
            Name = $"BloodMoonEnemy_{npcId}",
            TypeId = $"BloodMoonEnemy_{npcId}",
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = damage,
            AttackDamage = damage,
            ShotDamage = shotDamage,
            AggroRange = npcId == 618 ? 150f : 120f,
            IsFlying = flying,
        };
        if (npcId == 618)
        {
            enemy._state = -1;
            enemy._stateTicks = 0f;
        }
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            KnockbackResistance = 0f,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        enemy.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = Mathf.Max(0.38f, data.WidthPx * data.PixelSize * 0.42f),
                Height = Mathf.Max(0.9f, data.HeightPx * data.PixelSize),
            },
        });
        var raw = LocalAssets.RawImage(data.Sprite);
        float frameH = raw == null
            ? data.HeightPx
            : raw.GetHeight() / (float)Mathf.Max(1, data.Frames);
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = data.Sprite,
            TotalFrames = data.Frames,
            SheetColumns = 1,
            SheetRows = data.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = data.Frames > 1 ? data.Frames : 0,
            AnimationFps = data.Frames > 1 ? 10f : 1f,
            PixelWorldSize = data.PixelSize,
            BottomOffsetY = -frameH * data.PixelSize * 0.5f,
            AlwaysAnimate = data.Frames > 1,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");

        if (npcId == 621)
            CreateBloodEelSegments(enemy);

        parent.AddChild(enemy);
        enemy.GlobalPosition = worldPos;
        if (npcId == 621)
            enemy.InitializeBloodEelTrail(worldPos);
        if (flying)
            enemy.CollisionMask = 0;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    private static void CreateBloodEelSegments(BloodMoonFishingEnemy head)
    {
        var raw = LocalAssets.RawImage("NPC_622");
        float segmentFrameH = raw == null ? 74f : raw.GetHeight();
        for (int i = 0; i < BloodEelSegmentCount; i++)
        {
            bool tail = i >= BloodEelBodySegments;
            var segment = new Hd2dSprite
            {
                Name = tail ? "EelTail" : $"EelBody_{i}",
                SpriteName = tail ? "NPC_623" : "NPC_622",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = 0.03125f,
                BottomOffsetY = -segmentFrameH * 0.03125f * 0.5f,
                AlwaysAnimate = false,
                Visible = true,
            };
            head.AddChild(segment);
            head._eelSegments.Add(segment);
            head._eelSegmentModels.Add(enemies.EnemyModel3D.TryAttachCenteredModel(
                segment, tail ? "BloodEelTail" : "BloodEelBody"));
        }
    }

    private enemies.EnemyModel3D? _model3d;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("blood_moon_enemy");
        AddToGroup("enemy");
        if (IsDreadnautilus)
            AddToGroup("blood_moon_boss");
        string modelId = NpcId switch
        {
            586 => "ZombieMerman",
            587 => "EyeballFlyingFish",
            618 => "BloodNautilus",
            619 => "BloodSquid",
            620 => "GoblinShark",
            621 => "BloodEelHead",
            _ => TypeId,
        };
        _model3d = enemies.EnemyModel3D.TryAttach(this, modelId);
    }

    private void RefreshTarget()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
        {
            _target = Player;
            return;
        }
        var players = GetTree()?.GetNodesInGroup("player");
        _target = players != null && players.Count > 0 ? players[0] as Node3D : null;
    }

    private void PlaySoundVariant(string sound, int variants, float volumeDb, float pitchJitter = 0.04f)
    {
        if (string.IsNullOrEmpty(sound)) return;
        string chosen = variants > 1 ? $"{sound}_{GD.RandRange(0, variants - 1)}" : sound;
        SoundManager.Play(chosen, volumeDb, pitchJitter);
    }

    private void SpawnDust(int count, Color? color = null, float speed = 1.6f, float scale = 0.09f)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.35f, count,
            color ?? DustColor(NpcId), speed, 0.8f, 0.42f, scale, "blood_moon_enemy_dust");
        DustBurstsSpawned++;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _animClock += dt;
        _model3d?.Update(dt);
        _retargetTimer -= dt;
        if (_retargetTimer <= 1e-5f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 1.7f;
            RefreshTarget();
        }
        if (_target == null) return;

        Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - GlobalPosition;
        float dist = to.Length();

        switch (Data.Behavior)
        {
            case BloodMoonBehavior.Ground:
                TickZombieMerman(dt, to, dist);
                break;
            case BloodMoonBehavior.FlyingFish:
                TickFlyingFish(dt, to, dist);
                break;
            case BloodMoonBehavior.FlyingSquid:
                TickBloodSquid(dt, targetCenter, dist);
                break;
            case BloodMoonBehavior.GroundShark:
                TickHemogoblinShark(dt, targetCenter, to, dist);
                break;
            case BloodMoonBehavior.FlyingEel:
                TickBloodEel(dt, to, dist);
                break;
            case BloodMoonBehavior.Dreadnautilus:
                TickDreadnautilus(dt, targetCenter, to, dist);
                break;
        }
    }

    // ── NPC 586 Zombie Merman (AI_003) ────────────────────────────────
    private void TickZombieMerman(float dt, Vector3 to, float dist)
    {
        _ = dist;
        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 dir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;
        Velocity = new Vector3(dir.X * MoveSpeed, Velocity.Y, dir.Z * MoveSpeed);
        _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);
        if (IsOnFloor() && _attackCooldown <= 0f && flatDist < 8.0f)
            LaunchZombieMermanLeap(dir, to.Y);
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
    }

    private void LaunchZombieMermanLeap(Vector3 dir, float targetHeightDelta)
    {
        _attackCooldown = 1.5f;
        float vertical = targetHeightDelta > 0.8f ? 8.0f : 5.5f;
        Velocity = new Vector3(dir.X * MoveSpeed * 1.65f, vertical, dir.Z * MoveSpeed * 1.65f);
        AttackCount++;
        AttackSoundCount++;
        LastAttackName = "ZombieMermanLeap";
        PlaySoundVariant(Data.HitSound, Data.SoundVariants, -12f, 0.08f);
        SpawnDust(4, DustColor(NpcId), 1.5f, 0.08f);
    }

    // ── NPC 587 Wandering Eye Fish (AI_044) ──────────────────────────
    private void TickFlyingFish(float dt, Vector3 to, float dist)
    {
        Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
        Vector3 wobble = new(
            Mathf.Sin(_animClock * 3.2f + NpcId) * 0.45f,
            Mathf.Sin(_animClock * 4.4f + 1.1f) * 0.35f,
            Mathf.Cos(_animClock * 2.7f) * 0.42f);
        Vector3 desired = (dir + wobble).Normalized() * MoveSpeed;
        Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-dt * 2.4f));
        MoveAndSlide();
        _trailTimer -= dt;
        if (_trailTimer <= 0f)
        {
            _trailTimer = 0.55f;
            SpawnDust(1, DustColor(NpcId), 0.9f, 0.065f);
        }
    }

    // ── NPC 619 Blood Squid (AI_005 special) ─────────────────────────
    private void TickBloodSquid(float dt, Vector3 targetCenter, float dist)
    {
        if (_state == 1)
        {
            _stateTimer -= dt;
            Velocity *= Mathf.Exp(-dt * 2.1f);
            if (_stateTimer <= 0f)
                _state = 0;
            MoveAndSlide();
            return;
        }
        Vector3 hover = targetCenter + new Vector3(
            Mathf.Cos(_animClock * 1.25f + 0.4f) * 3.2f,
            5.9f,
            Mathf.Sin(_animClock * 1.25f + 0.4f) * 3.2f);
        Vector3 toHover = hover - GlobalPosition;
        Vector3 desired = toHover.LengthSquared() > 0.0004f
            ? toHover.Normalized() * Mathf.Min(MoveSpeed, toHover.Length() * 2.4f)
            : Vector3.Zero;
        Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-dt * 3f));
        MoveAndSlide();
        _attackCooldown -= dt;
        if (_attackCooldown <= 0f)
        {
            _attackCooldown = 2.0f;
            if (dist < 12.5f)
            {
                FireBloodSquidShot(targetCenter);
                _state = 1;
                _stateTimer = 0.28f;
                Velocity = -toHover.Normalized() * 6f + Vector3.Up * 2.2f;
            }
        }
        _trailTimer -= dt;
        if (_trailTimer <= 0f)
        {
            _trailTimer = 0.42f;
            SpawnDust(1, DustColor(NpcId), 1.0f, 0.07f);
        }
    }

    private void FireBloodSquidShot(Vector3 targetCenter)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || ShotDamage <= 0) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.45f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized().Rotated(Vector3.Up, (float)GD.RandRange(-0.15, 0.15));
        var proj = SpawnBloodProjectile("BloodSquidShot", "Projectile_811", origin,
            aim * (15f * 0.03125f * 60f), ShotDamage, 0.34f, 4.0f,
            new Color(0.96f, 0.16f, 0.24f), 0.024f);
        if (proj == null) return;
        AttackCount++;
        LastAttackName = "BloodShot";
        BloodShotsFiredCount++;
        SpawnDust(3, DustColor(NpcId), 1.5f, 0.08f);
    }

    // ── NPC 620 Hemogoblin Shark (AI_107 improved walker) ────────────
    private void TickHemogoblinShark(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        _ = dist;
        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 dir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;
        if (_state == 1)
        {
            if (_shotPending)
            {
                _stateTimer -= dt;
                if (_stateTimer <= 0f)
                {
                    _shotPending = false;
                    FireHemogoblinShot(targetCenter);
                }
            }
            if (IsOnFloor() && !_shotPending && Velocity.Y <= 0.15f)
                _state = 0;
            if (!IsOnFloor())
            {
                Velocity += GetGravity() * dt;
                Velocity = new Vector3(Velocity.X + dir.X * 4.5f * dt, Velocity.Y, Velocity.Z + dir.Z * 4.5f * dt);
            }
            else if (Velocity.Y < 0f)
            {
                Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
            }
            MoveAndSlide();
            return;
        }
        Velocity = new Vector3(dir.X * MoveSpeed, Velocity.Y, dir.Z * MoveSpeed);
        _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);
        if (IsOnFloor() && _attackCooldown <= 0f && flatDist < 18f)
        {
            _attackCooldown = 2.6f;
            _state = 1;
            _stateTimer = 0.32f;
            _shotPending = true;
            float jumpSpeed = to.Y > 1.5f ? 10.2f : 7.4f;
            Velocity = new Vector3(dir.X * MoveSpeed * 2.0f, jumpSpeed, dir.Z * MoveSpeed * 2.0f);
            AttackCount++;
            AttackSoundCount++;
            LastAttackName = "HemogoblinLeap";
            PlaySoundVariant("dd2_drakin_breath_in", Data.SoundVariants, -10f, 0.06f);
            SpawnDust(5, DustColor(NpcId), 1.8f, 0.09f);
        }
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
    }

    private void FireHemogoblinShot(Vector3 targetCenter)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || ShotDamage <= 0) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.7f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        var proj = SpawnBloodProjectile("HemogoblinShot", "Projectile_811", origin,
            aim * (13f * 0.03125f * 60f), ShotDamage, 0.36f, 4.2f,
            new Color(0.96f, 0.18f, 0.26f), 0.024f);
        if (proj == null) return;
        BloodShotsFiredCount++;
        AttackCount++;
        AttackSoundCount++;
        LastAttackName = "HemogoblinShot";
        PlaySoundVariant("dd2_drakin_shot", Data.SoundVariants, -7f, 0.06f);
        SpawnDust(3, DustColor(NpcId), 1.6f, 0.085f);
    }

    // ── NPC 621-623 Blood Eel (AI_006 worm) ──────────────────────────
    private void TickBloodEel(float dt, Vector3 to, float dist)
    {
        _ = dist;
        Vector3 dir = to.LengthSquared() > 0.0001f ? to.Normalized() : Vector3.Zero;
        Vector3 desired = dir * MoveSpeed;
        Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-dt * 3.2f));
        MoveAndSlide();
        if (_eelTrail.Count == 0)
            InitializeBloodEelTrail(GlobalPosition);
        _eelTrail.Insert(0, GlobalPosition);
        while (_eelTrail.Count > 48)
            _eelTrail.RemoveAt(_eelTrail.Count - 1);
        UpdateBloodEelSegments();
    }

    private void InitializeBloodEelTrail(Vector3 origin)
    {
        if (_eelTrail.Count > 0) return;
        Vector3 back = _target != null ? origin - _target.GlobalPosition : Vector3.Back;
        back.Y = 0f;
        back = back.LengthSquared() > 0.001f ? back.Normalized() : Vector3.Back;
        for (int i = 0; i < 36; i++)
            _eelTrail.Add(origin + back * (i * 0.52f));
        UpdateBloodEelSegments();
    }

    private void UpdateBloodEelSegments()
    {
        if (_eelSegments.Count == 0 || _eelTrail.Count == 0) return;
        const float spacing = 0.52f;
        int segmentIndex = 0;
        float targetDistance = spacing;
        float travelled = 0f;
        Vector3 previous = _eelTrail[0];
        for (int t = 1; t < _eelTrail.Count && segmentIndex < _eelSegments.Count; t++)
        {
            Vector3 current = _eelTrail[t];
            float step = previous.DistanceTo(current);
            while (segmentIndex < _eelSegments.Count && travelled + step >= targetDistance)
            {
                float tAlpha = step <= 0.00001f ? 0f : (targetDistance - travelled) / step;
                Vector3 point = previous.Lerp(current, Mathf.Clamp(tAlpha, 0f, 1f));
                var segment = _eelSegments[segmentIndex];
                if (GodotObject.IsInstanceValid(segment))
                    segment.GlobalPosition = point + Vector3.Up * (Mathf.Sin(_animClock * 4.2f - segmentIndex * 0.62f) * 0.14f);
                segmentIndex++;
                targetDistance += spacing;
            }
            travelled += step;
            previous = current;
        }
        if (segmentIndex < _eelSegments.Count)
        {
            Vector3 tailPoint = _eelTrail[^1];
            for (; segmentIndex < _eelSegments.Count; segmentIndex++)
            {
                var segment = _eelSegments[segmentIndex];
                if (GodotObject.IsInstanceValid(segment))
                    segment.GlobalPosition = tailPoint;
            }
        }
        for (int i = 0; i < _eelSegments.Count && i < _eelSegmentModels.Count; i++)
        {
            var seg = _eelSegments[i];
            var model = _eelSegmentModels[i];
            if (model == null || !GodotObject.IsInstanceValid(seg)) continue;
            Vector3 lead = i == 0 ? GlobalPosition : _eelSegments[i - 1].GlobalPosition;
            enemies.EnemyModel3D.OrientForwardZ(model, lead - seg.GlobalPosition);
        }
    }

    // ── NPC 618 Dreadnautilus (AI_117) ───────────────────────────────
    private void TickDreadnautilus(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        _ = to;
        _ = dist;
        if (_state == -1)
        {
            if (!_emergenceDustSpawned)
            {
                _emergenceDustSpawned = true;
                SpawnDust(10, DustColor(NpcId), 2.2f, 0.12f);
            }
            Velocity *= Mathf.Exp(-dt * 3f);
            _stateTicks += dt * 60f;
            if (_stateTicks >= 50f)
                EnterDreadnautilusState(0);
            MoveAndSlide();
            return;
        }

        if (_state == 0)
        {
            _stateTicks += dt * 60f;
            _hoverAngle += dt * 0.35f;
            Vector3 hover = targetCenter + new Vector3(
                Mathf.Cos(_hoverAngle) * 9.4f,
                6.25f + Mathf.Sin(_animClock * 1.8f) * 0.35f,
                Mathf.Sin(_hoverAngle) * 9.4f);
            Vector3 toHover = hover - GlobalPosition;
            Vector3 desired = toHover.LengthSquared() > 0.0004f
                ? toHover.Normalized() * Mathf.Min(MoveSpeed * 1.4f, toHover.Length() * 2.2f)
                : Vector3.Zero;
            Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-dt * 2.1f));
            MoveAndSlide();
            if (_stateTicks >= 60f)
                ChooseNextDreadnautilusAttack(targetCenter);
            return;
        }

        if (_state == 1)
        {
            _stateTicks += dt * 60f;
            if (_stateTicks < 90f)
            {
                // AI_117 case 1: 90-tick charge windup, then 90-tick dash (Item 172 cue).
                Velocity *= Mathf.Exp(-dt * 3f);
                if (!_chargeInitiated)
                {
                    _chargeInitiated = true;
                    _chargeCuePlayed = false;
                    Vector3 aim = targetCenter - GlobalPosition;
                    if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
                    _chargeDirection = aim.Normalized();
                }
            }
            else if (_stateTicks < 180f)
            {
                if (!_chargeCuePlayed)
                {
                    _chargeCuePlayed = true;
                    PlaySoundVariant("Item_172", 1, -5f, 0.04f);
                    AttackSoundCount++;
                    SpawnDust(4, DustColor(NpcId), 1.9f, 0.10f);
                }
                Velocity = _chargeDirection * (16f * 0.03125f * 60f);
                _trailTimer -= dt;
                if (_trailTimer <= 0f)
                {
                    _trailTimer = 0.16f;
                    SpawnDust(2, DustColor(NpcId), 1.4f, 0.08f);
                }
            }
            else
            {
                EnterDreadnautilusState(0);
            }
            MoveAndSlide();
            return;
        }

        if (_state == 2)
        {
            _stateTicks += dt * 60f;
            Velocity *= Mathf.Exp(-dt * 2.5f);
            while (_stateTicks >= _nextBarrageTick && _nextBarrageTick < 180f)
            {
                FireDreadnautilusBarrage(targetCenter);
                _nextBarrageTick += 30f;
            }
            if (_stateTicks >= 180f)
                EnterDreadnautilusState(0);
            MoveAndSlide();
            return;
        }

        if (_state == 3)
        {
            _stateTicks += dt * 60f;
            Velocity *= Mathf.Exp(-dt * 2f);
            while (_summonsDone < 3 && _stateTicks >= 10f * (_summonsDone + 1))
            {
                _summonsDone++;
                CallBloodSquidForHelp();
            }
            if (_stateTicks >= 180f)
                EnterDreadnautilusState(0);
            MoveAndSlide();
            return;
        }

        MoveAndSlide();
    }

    private void EnterDreadnautilusState(int state)
    {
        _state = state;
        _stateTicks = 0f;
        if (state == 0)
        {
            _chargeInitiated = false;
            _hoverAngle += 0.8f;
        }
        else if (state == 1)
        {
            _chargeInitiated = false;
            _chargeCuePlayed = false;
        }
        else if (state == 2)
        {
            _nextBarrageTick = 90f;
        }
        else if (state == 3)
        {
            _summonsDone = 0;
        }
    }

    private void ChooseNextDreadnautilusAttack(Vector3 targetCenter)
    {
        _ = targetCenter;
        int cycle = _attackCycle++;
        int attack = cycle % 7 == 3 ? 3 : (cycle % 2 == 0 ? 2 : 1);
        AttackCount++;
        if (attack == 2)
        {
            LastAttackName = "BloodBarrage";
            PlaySoundVariant("Item_170", 1, -5f, 0.04f);
            AttackSoundCount++;
        }
        else if (attack == 1)
        {
            LastAttackName = "Charge";
            PlaySoundVariant("Item_170", 1, -5f, 0.04f);
            AttackSoundCount++;
        }
        else
        {
            LastAttackName = "CallForHelp";
        }
        EnterDreadnautilusState(attack);
    }

    private void FireDreadnautilusBarrage(Vector3 targetCenter)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || ShotDamage <= 0) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.75f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        int count = GD.RandRange(5, 10);
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = aim
                .Rotated(Vector3.Up, (float)GD.RandRange(-0.22, 0.22))
                .Rotated(Vector3.Right, (float)GD.RandRange(-0.13, 0.13))
                .Normalized();
            var proj = SpawnBloodProjectile($"DreadBarrage_{i}", "Projectile_814",
                origin + dir * 0.55f, dir * (10f * 0.03125f * 60f), ShotDamage,
                0.38f, 4.5f, new Color(0.97f, 0.16f, 0.24f), 0.028f);
            if (proj != null) BloodShotsFiredCount++;
        }
        SpawnDust(4, DustColor(NpcId), 1.6f, 0.09f);
    }

    private void CallBloodSquidForHelp()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        int existing = 0;
        foreach (var node in GetTree().GetNodesInGroup("blood_moon_enemy"))
        {
            if (node is BloodMoonFishingEnemy enemy && GodotObject.IsInstanceValid(enemy) &&
                !enemy.IsQueuedForDeletion() && !enemy.IsDead && enemy.NpcId == 619)
                existing++;
        }
        if (existing >= 3) return;
        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
        Vector3 pos = GlobalPosition + new Vector3(
            Mathf.Cos(angle) * 6.5f,
            (float)GD.RandRange(1.0, 3.5),
            Mathf.Sin(angle) * 6.5f);
        var squid = Spawn(main, 619, pos);
        if (squid != null)
        {
            DreadnautilusSquidsSummoned++;
            SpawnDust(5, DustColor(619), 1.9f, 0.1f);
        }
    }

    private BossHazardProjectile? SpawnBloodProjectile(string name, string sprite, Vector3 origin,
        Vector3 velocity, int damage, float radius, float lifeSeconds, Color color, float pixelSize)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || damage <= 0) return null;
        var proj = new BossHazardProjectile
        {
            Name = name,
            Velocity = velocity,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = color,
            SpriteName = sprite,
            SpriteFrames = 1,
            SpritePixelWorldSize = pixelSize,
            SpriteFps = 8f,
            DisableTerrainCollision = true,
        };
        proj.AddToGroup("blood_moon_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        return proj;
    }

    // ── Test / showcase helpers ──────────────────────────────────────
    public void ForceAttackNowForTest()
    {
        RefreshTarget();
        Vector3 targetCenter = _target != null && GodotObject.IsInstanceValid(_target)
            ? _target.GlobalPosition + Vector3.Up * 0.85f
            : GlobalPosition + Vector3.Forward * 5f;
        Vector3 to = targetCenter - GlobalPosition;
        Vector3 flat = new(to.X, 0f, to.Z);
        Vector3 dir = flat.LengthSquared() > 0.0001f ? flat.Normalized() : Vector3.Forward;
        if (NpcId == 586)
            LaunchZombieMermanLeap(dir, to.Y);
        else if (NpcId == 619)
            FireBloodSquidShot(targetCenter);
        else if (NpcId == 620)
        {
            FireHemogoblinShot(targetCenter);
            _shotPending = false;
        }
    }

    public void ForceDreadnautilusAttackForTest(string kind)
    {
        if (NpcId != 618) return;
        switch (kind)
        {
            case "Hover":
                _state = 0;
                _stateTicks = 0f;
                _attackCycle = 0;
                return;
            case "Charge":
                _state = 1;
                _stateTicks = 0f;
                _chargeInitiated = false;
                _chargeCuePlayed = false;
                AttackCount++;
                LastAttackName = "Charge";
                return;
            case "Barrage":
                _state = 2;
                _stateTicks = 0f;
                _nextBarrageTick = 90f;
                AttackCount++;
                LastAttackName = "BloodBarrage";
                PlaySoundVariant("Item_170", 1, -5f, 0.04f);
                AttackSoundCount++;
                return;
            case "Summon":
                _state = 3;
                _stateTicks = 0f;
                _summonsDone = 0;
                AttackCount++;
                LastAttackName = "CallForHelp";
                return;
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlaySoundVariant(Data.HitSound, Data.SoundVariants, -8f, 0.04f);
        HurtSoundCount++;
        SpawnDust(2, DustColor(NpcId), 1.0f, 0.075f);
    }

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        PlaySoundVariant(Data.DeathSound, Data.SoundVariants, -3f, 0.04f);
        DeathSoundCount++;
        SpawnDust(8, DustColor(NpcId), 1.8f, 0.105f);
        if (NpcId == 618)
            AchievementManager.Unlock("DEFEAT_DREADNAUTILUS");
        if (main?.SpawnManager != null && main.Network?.IsClient != true)
        {
            var drops = BloodMoonFishingDropCatalog.RollEnemyDrops(
                NpcId, main.WorldDifficulty ?? "Classic",
                maxExclusive =>
                {
                    int max = Math.Max(1, maxExclusive);
                    return DropRollOverrideForTest >= 0
                        ? Math.Min(DropRollOverrideForTest, max - 1)
                        : GD.RandRange(0, max - 1);
                });
            foreach (var drop in drops)
                main.SpawnManager.SpawnDroppedItem(drop.ItemId, drop.Amount, GlobalPosition + Vector3.Up * 0.4f);
        }
        base.OnDeath();
    }
}
