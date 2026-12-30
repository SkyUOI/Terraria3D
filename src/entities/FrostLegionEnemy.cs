using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Frost Legion enemies (vanilla NPC 143 Snowman Gangsta, 144 Mister Stabby,
/// 145 Snow Balla). Classic stats come from NPC.SetDefaults; AI adapts vanilla
/// AI_038 (hopping ground pursuit, 143 horizontal snowball every 120 ticks,
/// 144 post-hop 200-tick pause, 145 16-tick pause with aimed snowball at tick 8).
/// Projectile 109 values match NPC.AI_038 (143: damage 25, speed 12*dir;
/// 145: damage 35, speed 10 aimed; timeLeft 300, ai[0] 2, hostile).
/// </summary>
public partial class FrostLegionEnemy : Entity
{
    public readonly record struct FrostEnemyInfo(
        int NpcId,
        string NameKey,
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int Damage,
        float Speed,
        float PixelSize,
        float BottomOffset,
        float WidthPx,
        float HeightPx);

    public static readonly Dictionary<int, FrostEnemyInfo> Info = new()
    {
        // NPC 143 Snowman Gangsta: 200 HP / 20 DEF / 50 DMG, 4 frames, hits with NPC_Hit_11.
        [143] = new(143, "SnowmanGangsta", "NPC_143", 4, 200, 20, 50, 3.0f, 0.038f, -0.80f, 26f, 40f),
        // NPC 144 Mister Stabby: 240 HP / 26 DEF / 65 DMG, 5 frames.
        [144] = new(144, "MisterStabby", "NPC_144", 5, 240, 26, 65, 4.0f, 0.038f, -0.80f, 26f, 40f),
        // NPC 145 Snow Balla: 220 HP / 22 DEF / 55 DMG, 7 frames.
        [145] = new(145, "SnowBalla", "NPC_145", 7, 220, 22, 55, 3.5f, 0.038f, -0.80f, 26f, 40f),
    };

    public const float HorizontalSnowballSpeed = 12f;
    public const float AimedSnowballSpeed = 10f;
    public const float SnowballLifeSeconds = 5f; // Projectile.timeLeft = 300 ticks.
    public const int ShotIntervalTicks = 120;    // NPC 143 ai[2] >= 120.
    public const int StabbyPauseTicks = 200;     // NPC 144 ai[2] >= 200.
    public const int BallaPauseTicks = 16;       // NPC 145 ai[2] >= 16.
    public const int BallaFireTick = 8;          // NPC 145 ai[2] == 8.

    public int NpcId { get; set; }
    public FrostEnemyInfo Data { get; private set; }
    public int AttackDamage { get; private set; }
    public int Shot25Damage { get; private set; }
    public int Shot35Damage { get; private set; }

    // Test/showcase telemetry.
    public int AttackCount { get; private set; }
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int HopCount { get; private set; }
    public int PauseCount { get; private set; }
    public int Ai0 => _ai0;
    public int Ai1 => _ai1;
    public int Ai2 => _ai2;
    public bool IsInPauseState => _ai1 >= 3;
    public string LastProjectileSprite { get; private set; } = string.Empty;

    private Node3D? _target;
    private float _retargetTimer;
    private Vector3 _facing = Vector3.Forward;
    private int _ai0;
    private int _ai1;
    private int _ai2;
    private bool _jumpedThisFrame;
    private float _aiTickAccumulator;
    private enemies.EnemyModel3D? _model3d;

    private static int NpcIdForType(string typeId) => typeId switch
    {
        "SnowmanGangsta" => 143,
        "MisterStabby" => 144,
        "SnowBalla" => 145,
        _ => 0,
    };

    public static FrostLegionEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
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
        // Vanilla hostile projectile scaling (Projectile.hostileDamageScaling).
        float projMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        int maxLife = Math.Max(1, (int)Math.Round(data.Life * lifeMult));
        int damage = Math.Max(1, (int)Math.Round(data.Damage * damageMult));
        int shot25 = Math.Max(1, (int)(25 * projMult));
        int shot35 = Math.Max(1, (int)(35 * projMult));
        var enemy = new FrostLegionEnemy
        {
            Name = $"FrostLegionEnemy_{npcId}",
            // Registry key keeps Bestiary, banner and default loot tables wired to the
            // vanilla NPC; SkipRegistryDefaults preserves the scaled stats computed here.
            TypeId = data.NameKey,
            SkipRegistryDefaults = true,
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = damage,
            AttackDamage = damage,
            Shot25Damage = shot25,
            Shot35Damage = shot35,
            AggroRange = 120f,
            IsFlying = false,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            KnockbackResistance = 0.60f,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        enemy.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = 0.42f,
                Height = 1.8f,
            },
        });
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = data.Sprite,
            TotalFrames = data.Frames,
            IdleFrame = 0,
            WalkStartFrame = 1,
            WalkFrameCount = data.Frames - 1,
            AnimationFps = 12f,
            PixelWorldSize = data.PixelSize,
            BottomOffsetY = data.BottomOffset,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var loot = new LootComponent
        {
            Name = "Loot",
            LootTable = LootComponent.GetDefaultTable(data.NameKey),
        };
        enemy.AddChild(loot);
        enemy.Loot = loot;
        enemy.DroppedItemScene = main.SpawnManager?.DroppedItemScene;
        enemy.DropParent = main.SpawnManager?.EntitiesContainer as Node3D;
        parent.AddChild(enemy);
        enemy.GlobalPosition = worldPos;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    /// <summary>Map a registry type ID back to the vanilla NPC id for SpawnManager routing.</summary>
    public static int NpcIdForTypeId(string typeId) => NpcIdForType(typeId);

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("frost_enemy");
        AddToGroup("enemy");
        _model3d = enemies.EnemyModel3D.TryAttach(this, Data.NameKey);
    }

    private void PlayEnemySound(string sound, float volumeDb)
    {
        if (string.IsNullOrEmpty(sound)) return;
        SoundManager.Play(sound, volumeDb, 0.04f);
    }

    private void SpawnSnowDust(int count)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.45f, 76, count,
                1.5f, 0.8f, 0.6f, 1.0f, "frost_enemy_dust") != null)
            DustBurstsSpawned++;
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

    private void UpdateFacing()
    {
        if (_target == null || !GodotObject.IsInstanceValid(_target)) return;
        Vector3 to = _target.GlobalPosition - GlobalPosition;
        to.Y = 0f;
        if (to.LengthSquared() > 0.0004f)
            _facing = to.Normalized();
    }

    private float HorizontalSpeed => new Vector2(Velocity.X, Velocity.Z).Length();

    private void ClampHorizontalSpeed()
    {
        float max = Data.Speed;
        Vector2 h = new(Velocity.X, Velocity.Z);
        if (h.LengthSquared() > max * max)
        {
            h = h.Normalized() * max;
            Velocity = new Vector3(h.X, Velocity.Y, h.Y);
        }
    }

    private void HopTick()
    {
        _ai0++;
        if (_ai0 > 2)
        {
            _ai0 = 0;
            _ai1++;
            Velocity = new Vector3(Velocity.X + _facing.X * Data.Speed * 0.16f, -5.6f,
                Velocity.Z + _facing.Z * Data.Speed * 0.16f);
            _jumpedThisFrame = true;
            HopCount++;
            if (_ai1 == 3)
                PauseCount++;
        }
        else
        {
            Velocity = new Vector3(Velocity.X + _facing.X * Data.Speed * 0.12f, -4.2f,
                Velocity.Z + _facing.Z * Data.Speed * 0.12f);
            _jumpedThisFrame = true;
            HopCount++;
        }
        ClampHorizontalSpeed();
    }

    private void AirAccelerate()
    {
        Vector3 v = Velocity;
        v += new Vector3(_facing.X, 0f, _facing.Z) * Data.Speed * 1.6f * (1f / 60f);
        Velocity = v;
        ClampHorizontalSpeed();
    }

    private void TickAi60(bool grounded)
    {
        if (_target == null || !GodotObject.IsInstanceValid(_target)) return;
        UpdateFacing();

        // NPC 143 Snowman Gangsta: fires a horizontal Projectile 109 every 120 ticks.
        if (NpcId == 143)
        {
            _ai2++;
            if (_ai2 >= ShotIntervalTicks)
            {
                _ai2 = 0;
                FireHorizontalSnowball();
            }
        }

        if (NpcId == 144 && _ai1 >= 3)
        {
            // Mister Stabby skids to a stop for 200 ticks after hopping three times.
            if (grounded)
            {
                Vector2 h = new(Velocity.X * 0.9f, Velocity.Z * 0.9f);
                if (h.Length() < 0.3f) h = Vector2.Zero;
                Velocity = new Vector3(h.X, Velocity.Y, h.Y);
                _ai2++;
                if (_ai2 >= StabbyPauseTicks)
                {
                    _ai2 = 0;
                    _ai1 = 0;
                }
            }
            return;
        }

        if (NpcId == 145 && _ai1 >= 3)
        {
            // Snow Balla stops and winds up an aimed Projectile 109 at ai[2] == 8.
            if (_target is Entity targetEntity && targetEntity.IsDead)
            {
                if (grounded && _ai2 == 0)
                {
                    _ai1 = 0;
                }
            }
            else if (grounded)
            {
                Vector2 h = new(Velocity.X * 0.9f, Velocity.Z * 0.9f);
                if (h.Length() < 0.3f) h = Vector2.Zero;
                Velocity = new Vector3(h.X, Velocity.Y, h.Y);
                _ai2++;
                if (_ai2 == BallaFireTick)
                    FireAimedSnowball();
                if (_ai2 >= BallaPauseTicks)
                {
                    _ai2 = 0;
                    _ai1 = 0;
                }
            }
            return;
        }

        if (grounded)
        {
            HopTick();
        }
        else
        {
            AirAccelerate();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _retargetTimer -= dt;
        if (_retargetTimer <= 0f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 0.5f;
            RefreshTarget();
        }
        if (_target == null) return;
        UpdateFacing();
        // Fixed 60 Hz AI tick while keeping the physics move on the engine delta.
        _aiTickAccumulator += dt * 60f;
        int ticks = Math.Min(4, (int)_aiTickAccumulator);
        _aiTickAccumulator -= ticks;
        bool grounded = IsOnFloor();
        for (int i = 0; i < ticks; i++)
            TickAi60(grounded);
        FinishPhysicsStep(dt);
        _model3d?.Update(dt);
    }

    private void FinishPhysicsStep(float dt)
    {
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (!_jumpedThisFrame && Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        _jumpedThisFrame = false;
        MoveAndSlide();
    }

    private BossHazardProjectile? FireSnowballProjectile(Vector3 origin, Vector3 velocity, int damage)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || damage <= 0) return null;
        var proj = new BossHazardProjectile
        {
            Name = "FrostSnowball",
            Velocity = velocity,
            Damage = damage,
            Radius = 0.28f,
            LifeSeconds = SnowballLifeSeconds,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = new Color(0.82f, 0.93f, 1f),
            SpriteName = "Projectile_109",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.04f,
            SpriteFps = 12f,
            DisableTerrainCollision = false,
        };
        proj.AddToGroup("frost_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        AttackCount++;
        LastProjectileSprite = "Projectile_109";
        return proj;
    }

    private void FireHorizontalSnowball()
    {
        if (NpcId != 143 || Shot25Damage <= 0) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.85f;
        FireSnowballProjectile(origin, _facing * HorizontalSnowballSpeed, Shot25Damage);
    }

    private void FireAimedSnowball()
    {
        if (NpcId != 145 || Shot35Damage <= 0) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.85f;
        Vector3 targetPoint = _target != null && GodotObject.IsInstanceValid(_target)
            ? _target.GlobalPosition + Vector3.Up * 0.9f
            : origin + _facing * 4f;
        Vector3 aim = targetPoint - origin;
        if (aim.LengthSquared() < 0.0001f) aim = _facing;
        FireSnowballProjectile(origin, aim.Normalized() * AimedSnowballSpeed, Shot35Damage);
    }

    /// <summary>Test/showcase helper: fire the normal ranged snowball immediately.</summary>
    public void ForceAttackNowForTest()
    {
        if (NpcId == 143) FireHorizontalSnowball();
    }

    /// <summary>Test/showcase helper: fire the 145 aimed snowball immediately.</summary>
    public void ForceAimedAttackNowForTest()
    {
        if (NpcId == 145) FireAimedSnowball();
    }

    public void SetAiStateForTest(int ai0, int ai1, int ai2)
    {
        _ai0 = ai0;
        _ai1 = ai1;
        _ai2 = ai2;
    }

    /// <summary>
    /// Deterministic AI simulation for regression tests (physics process should be
    /// disabled by the test before calling this). Assumes grounded hop state so the
    /// vanilla 60 Hz tick counters and attack timings can be verified without physics.
    /// </summary>
    public void AdvanceForTest(float seconds)
    {
        if (seconds <= 0f) return;
        int steps = Math.Max(1, Mathf.RoundToInt(seconds * 60f));
        int airTicks = 0;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) break;
            RefreshTarget();
            if (_target == null) break;
            _jumpedThisFrame = false;
            bool grounded = airTicks <= 0;
            TickAi60(grounded);
            if (_jumpedThisFrame)
            {
                float jumpSpeed = Math.Max(0.1f, -Velocity.Y);
                airTicks = Math.Max(1, (int)MathF.Ceiling(2f * jumpSpeed / (9.8f / 60f)));
                _jumpedThisFrame = false;
            }
            else if (airTicks > 0)
            {
                airTicks--;
            }
        }
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlayEnemySound("NPC_Hit_11", -8f);
        HurtSoundCount++;
        int hp = Math.Max(1, Health?.MaxHealth ?? Data.Life);
        int count = Math.Max(1, (int)Math.Ceiling(amount / (double)hp * 100.0));
        SpawnSnowDust(Math.Min(count, 50));
    }

    public override void OnDeath()
    {
        PlayEnemySound("NPC_Killed_15", -3f);
        DeathSoundCount++;
        SpawnSnowDust(50);
        base.OnDeath();
    }
}
