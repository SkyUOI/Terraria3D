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
    public int AIStateCode => IsDreadnautilus ? (int)_ai117State.Ai0 : _state;
    public bool HasBloodMoonAudio => HurtSoundCount > 0 || DeathSoundCount > 0 || AttackSoundCount > 0;
    public bool IsDreadnautilus => NpcId == 618;
    public bool IsBloodEelHead => NpcId == 621;
    public int EelSegmentCount => _eelSegments.Count;

    /// <summary>Test hook: -1 = random drops, 0 = force every drop to pass, 1 = force none.</summary>
    public int DropRollOverrideForTest { get; set; } = -1;

    private readonly List<Hd2dSprite> _eelSegments = [];
    private readonly List<Node3D?> _eelSegmentModels = [];
    private float _attackCooldown = 0.9f;
    private float _retargetTimer;
    private Node3D? _target;
    private float _animClock;
    private float _stateTimer;
    private float _trailTimer;
    private bool _shotPending;
    private int _state;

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
        if (npcId == 618)
            enemy.InitializeAi117(worldPos);
        if (npcId == 619)
            enemy.InitializeAi005Squid(worldPos);
        if (npcId == 621)
        {
            enemy.InitializeAi006BloodEel(worldPos);
            enemy.InitializeBloodEelTrail(worldPos);
        }
        if (npcId == 620)
            enemy.InitializeAi107Shark(worldPos);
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

    public override void OnTargetPlayerDied(Player deadPlayer, bool anyAlivePlayerRemains)
    {
        base.OnTargetPlayerDied(deadPlayer, anyAlivePlayerRemains);
        if (_target == deadPlayer)
            _target = null;
        if (anyAlivePlayerRemains)
            RefreshTarget();
    }

    public override void OnRemotePlayerDied(long peerId, bool anyAlivePlayerRemains)
    {
        base.OnRemotePlayerDied(peerId, anyAlivePlayerRemains);
        _target = null;
        if (anyAlivePlayerRemains)
            RefreshTarget();
    }

    private void RefreshTarget()
    {
        AggroTarget target = ResolveAggroTarget(hasOldTarget: true);
        _target = target.Found ? (target.LocalPlayer ?? (Node3D?)target.RemotePlayer) : null;
    }

    private void PlaySoundVariant(string sound)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (SoundManager.TryPlayTrackedSoundBySoundName(sound, GlobalPosition)) return;
        if (SoundManager.TryPlayLegacyNamedCue(sound, GlobalPosition)) return;
        string chosen = Data.SoundVariants > 1
            ? $"{sound}_{GD.RandRange(0, Data.SoundVariants - 1)}"
            : sound;
        SoundManager.Play(chosen, 0f, 0.04f);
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
        if (NpcId == 620)
        {
            if (!_ai107SharkActive)
                InitializeAi107Shark(GlobalPosition);
            TickAi107Shark(dt);
            return;
        }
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
                TickAi005BloodSquid(dt);
                break;
            case BloodMoonBehavior.GroundShark:
                TickHemogoblinShark(dt, targetCenter, to, dist);
                break;
            case BloodMoonBehavior.FlyingEel:
                TickAi006BloodEel(dt);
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
        PlaySoundVariant(Data.HitSound);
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

    // ── NPC 619 Blood Squid (exact AI_005 special branch in Ai005Squid partial) ──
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
            PlaySoundVariant("dd2_drakin_breath_in");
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
        PlaySoundVariant("dd2_drakin_shot");
        SpawnDust(3, DustColor(NpcId), 1.6f, 0.085f);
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

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlaySoundVariant(Data.HitSound);
        HurtSoundCount++;
        SpawnDust(2, DustColor(NpcId), 1.0f, 0.075f);
        if (NpcId == 619)
            _ai005SquidJustHit = true;
        if (NpcId == 620)
            _ai107SharkJustHit = true;
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        PlaySoundVariant(Data.DeathSound);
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
