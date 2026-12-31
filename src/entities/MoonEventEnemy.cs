using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Generic Pumpkin Moon / Frost Moon invasion enemy (vanilla NPC 305-315/326/329/330/
/// 338-343/347-352, including all Scarecrow and Zombie Elf variant stat lines).
/// Classic stats, frame grids, scale, hit/death sound hooks and frame counts come from
/// NPC.SetDefaults / Main.npcFrameCount. 3D AI adapts vanilla AI_003 (ground pursuit +
/// jumps), AI_022 (spectral hover), AI_025 (Present Mimic alternating jumps), AI_026
/// (Hellhound/Horseman charge), AI_062 (Elf Copter arrow hover), AI_063 (Flocko swoop)
/// and the Nutcracker 348 -> 349 spinning transform at 55% life.
/// </summary>
public partial class MoonEventEnemy : Entity
{
    public enum MoonBehavior
    {
        GroundMelee,
        FlyingMelee,
        FlyingRanged,
        GroundRanged,
    }

    public readonly record struct MoonEnemyInfo(
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int Damage,
        float Speed,
        MoonBehavior Behavior,
        float PointValue,
        float WidthPx = 18f,
        float HeightPx = 40f,
        string Projectile = "",
        string NameKey = "",
        float Scale = 1f,
        string HitSound = "NPC_Hit_1",
        string DeathSound = "NPC_Killed_1");

    public static readonly Dictionary<int, MoonEnemyInfo> Info = new()
    {
        // Pumpkin Moon auxiliary roster: ten Scarecrow palette/stat variants (NPC 305-314).
        [305] = new("NPC_305", 6, 500, 18, 60, 4.0f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow1", 1.0f, "NPC_Hit_1", "NPC_Killed_6"),
        [306] = new("NPC_306", 6, 400, 14, 52, 3.8f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow2", 1.05f, "NPC_Hit_1", "NPC_Killed_6"),
        [307] = new("NPC_307", 6, 600, 16, 78, 4.1f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow3", 0.9f, "NPC_Hit_1", "NPC_Killed_6"),
        [308] = new("NPC_308", 6, 650, 14, 66, 4.2f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow4", 0.95f, "NPC_Hit_1", "NPC_Killed_6"),
        [309] = new("NPC_309", 6, 450, 26, 52, 4.0f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow5", 1.1f, "NPC_Hit_1", "NPC_Killed_6"),
        [310] = new("NPC_310", 15, 500, 18, 60, 4.0f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow6", 1.0f, "NPC_Hit_1", "NPC_Killed_6"),
        [311] = new("NPC_311", 15, 400, 14, 52, 3.8f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow7", 1.05f, "NPC_Hit_1", "NPC_Killed_6"),
        [312] = new("NPC_312", 15, 600, 16, 78, 4.1f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow8", 0.9f, "NPC_Hit_1", "NPC_Killed_6"),
        [313] = new("NPC_313", 15, 650, 14, 66, 4.2f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow9", 0.95f, "NPC_Hit_1", "NPC_Killed_6"),
        [314] = new("NPC_314", 15, 450, 26, 52, 4.0f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow10", 1.1f, "NPC_Hit_1", "NPC_Killed_6"),
        [315] = new("NPC_315", 11, 5000, 40, 130, 5.5f, MoonBehavior.FlyingMelee, 50f, 74f, 70f, "", "HeadlessHorseman", 1.0f, "NPC_Hit_12", "NPC_Killed_18"),
        [326] = new("NPC_326", 14, 1200, 32, 100, 4.4f, MoonBehavior.GroundMelee, 2f, 18f, 40f, "", "Splinterling", 1.0f, "NPC_Hit_7", "NPC_Killed_6"),
        [329] = new("NPC_329", 10, 1800, 38, 80, 5.0f, MoonBehavior.GroundMelee, 5f, 46f, 30f, "", "Hellhound", 1.0f, "NPC_Hit_1", "NPC_Killed_5"),
        [330] = new("NPC_330", 8, 1250, 44, 90, 4.5f, MoonBehavior.FlyingMelee, 10f, 24f, 44f, "", "Poltergeist", 1.0f, "NPC_Hit_1", "NPC_Killed_6"),
        // Frost Moon auxiliary roster: Zombie Elf variants (338-340), Present Mimic, etc.
        [338] = new("NPC_338", 15, 600, 18, 65, 4.2f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "ZombieElf", 1.0f, "NPC_Hit_1", "NPC_Killed_1"),
        [339] = new("NPC_339", 15, 700, 24, 52, 3.8f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "ZombieElfBeard", 1.05f, "NPC_Hit_1", "NPC_Killed_1"),
        [340] = new("NPC_340", 15, 500, 14, 78, 4.6f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "ZombieElfGirl", 0.9f, "NPC_Hit_1", "NPC_Killed_1"),
        [341] = new("NPC_341", 6, 900, 32, 100, 4.8f, MoonBehavior.GroundMelee, 20f, 24f, 24f, "", "PresentMimic", 1.0f, "NPC_Hit_4", "NPC_Killed_6"),
        [342] = new("NPC_342", 3, 750, 26, 90, 4.2f, MoonBehavior.GroundMelee, 2f, 18f, 40f, "", "GingerbreadMan", 1.0f, "NPC_Hit_7", "NPC_Killed_6"),
        [343] = new("NPC_343", 10, 3500, 50, 140, 4.0f, MoonBehavior.GroundMelee, 18f, 38f, 78f, "", "Yeti", 1.0f, "NPC_Hit_1", "NPC_Killed_1"),
        [347] = new("NPC_347", 8, 1200, 28, 60, 4.8f, MoonBehavior.FlyingRanged, 8f, 50f, 50f, "Projectile_180", "ElfCopter", 1.0f, "NPC_Hit_4", "NPC_Killed_14"),
        [348] = new("NPC_348", 9, 1800, 26, 80, 4.2f, MoonBehavior.GroundMelee, 4f, 28f, 76f, "", "Nutcracker", 1.0f, "NPC_Hit_1", "NPC_Killed_1"),
        [349] = new("NPC_349", 8, 1800, 42, 100, 4.6f, MoonBehavior.GroundMelee, 4f, 28f, 76f, "", "NutcrackerSpinning", 1.0f, "NPC_Hit_1", "NPC_Killed_1"),
        [350] = new("NPC_350", 20, 900, 30, 70, 3.8f, MoonBehavior.GroundRanged, 3f, 18f, 40f, "Projectile_180", "ElfArcher", 1.0f, "NPC_Hit_1", "NPC_Killed_1"),
        [351] = new("NPC_351", 10, 2500, 40, 100, 3.6f, MoonBehavior.GroundMelee, 10f, 18f, 90f, "", "Krampus", 1.0f, "NPC_Hit_1", "NPC_Killed_1"),
        [352] = new("NPC_352", 6, 450, 8, 75, 5.5f, MoonBehavior.FlyingMelee, 5f, 54f, 54f, "", "Flocko", 1.0f, "NPC_Hit_1", "NPC_Killed_6"),
    };

    public int NpcId { get; set; }
    public MoonEnemyInfo Data { get; private set; }
    public int AttackDamage { get; private set; }
    public float PointValue => Data.PointValue;

    // Test/showcase telemetry (COM-19 parity).
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int AttackSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int AttackCount { get; private set; }
    public string LastAttackName { get; private set; } = string.Empty;
    public int AIStateCode => _state;
    public bool IsSpinningPhase => NpcId == 349;
    public bool IsNutcrackerTransformed { get; private set; }
    public int JumpCount => _jumpCount;
    public bool IsDormant => NpcId == 341 && !_hasAggro;
    public bool HasMoonEnemyAudio => HurtSoundCount > 0 || DeathSoundCount > 0 || AttackSoundCount > 0;

    private float _attackTimer = 1.4f;
    private float _retargetTimer;
    private Node3D? _target;
    private float _stateTimer;
    private float _chargeCooldown = 0.8f;
    private float _jumpCooldown;
    private float _spawnFxTimer = 0.05f;
    private float _trailTimer;
    private float _orbitAngle;
    private int _state;
    private int _jumpCount;
    private bool _hasAggro;
    private bool _nutcrackerTransformed;
    private float _damageMultiplier = 1f;
    private Vector3 _dashVelocity;
    private Vector3 _orbitSide = Vector3.Right;
    private enemies.EnemyModel3D? _model3d;

    public static bool IsFlyingNpc(int npcId) =>
        Info.TryGetValue(npcId, out var info) &&
        info.Behavior is MoonBehavior.FlyingMelee or MoonBehavior.FlyingRanged;

    private static Color FactionDustColor(int npcId) => npcId switch
    {
        >= 305 and <= 314 => new Color(0.86f, 0.62f, 0.30f),
        315 or 326 or 329 or 330 => new Color(0.94f, 0.50f, 0.20f),
        342 => new Color(0.82f, 0.60f, 0.34f),
        341 => new Color(0.88f, 0.32f, 0.32f),
        _ => new Color(0.68f, 0.88f, 1.0f),
    };

    public static MoonEventEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
    {
        if (main == null || main.Network?.IsClient == true || !Info.TryGetValue(npcId, out var data))
            return null;
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float lifeMult = 1f;
        float damageMult = 1f;
        if (difficulty == "Expert")
        {
            lifeMult = 2f * 0.75f;
            damageMult = 2f * 0.75f;
        }
        else if (difficulty is "Master" or "Legendary")
        {
            lifeMult = 3f * 0.75f * 0.85f;
            damageMult = 3f * 0.75f;
        }
        else if (difficulty == "Journey")
        {
            lifeMult = 0.5f;
            damageMult = 0.5f;
        }
        int maxLife = System.Math.Max(1, (int)System.Math.Round(data.Life * lifeMult));
        int damage = System.Math.Max(1, (int)System.Math.Round(data.Damage * damageMult));
        bool flying = data.Behavior is MoonBehavior.FlyingMelee or MoonBehavior.FlyingRanged;
        var enemy = new MoonEventEnemy
        {
            Name = $"MoonEnemy_{npcId}",
            TypeId = $"MoonEnemy_{npcId}",
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = damage,
            AttackDamage = damage,
            AggroRange = 120f,
            IsFlying = flying,
            _damageMultiplier = damageMult,
        };
        if (Mathf.Abs(data.Scale - 1f) > 0.001f)
            enemy.Scale = Vector3.One * data.Scale;
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = data.Defense,
            KnockbackResistance = flying ? 0.25f : 0.2f,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        enemy.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = Mathf.Max(0.35f, data.WidthPx * 0.03125f * 0.4f),
                Height = Mathf.Max(1.0f, data.HeightPx * 0.03125f),
            },
        });
        var raw = LocalAssets.RawImage(data.Sprite);
        float frameH = raw == null ? data.HeightPx : raw.GetHeight() / (float)Mathf.Max(1, data.Frames);
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = data.Sprite,
            TotalFrames = data.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = data.Frames,
            AnimationFps = 11f,
            PixelWorldSize = 0.03125f,
            BottomOffsetY = -frameH * 0.03125f * 0.5f,
            AlwaysAnimate = true,
        };
        enemy.AddChild(sprite);
        enemy.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        parent.AddChild(enemy);
        enemy.GlobalPosition = worldPos;
        if (flying)
            enemy.CollisionMask = 0;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("moon_event_enemy");
        AddToGroup("enemy");
        _orbitAngle = (float)GD.RandRange(0.0, Mathf.Tau);
        _orbitSide = new Vector3(Mathf.Cos(_orbitAngle), 0f, Mathf.Sin(_orbitAngle));
        _model3d = enemies.EnemyModel3D.TryAttach(this, Data.NameKey);
    }

    private void RefreshTarget()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
        {
            _target = Player;
            return;
        }
        // Fall back to the closest player node in the scene.
        var players = GetTree()?.GetNodesInGroup("player");
        _target = players != null && players.Count > 0 ? players[0] as Node3D : null;
    }

    private void PlayEnemySound(string sound, float volumeDb, float pitchJitter = 0.04f)
    {
        if (string.IsNullOrEmpty(sound)) return;
        if (SoundManager.TryPlayNpcLegacySoundName(sound, GlobalPosition)) return;
        if (LocalAssets.Sound(sound) == null) return;
        SoundManager.Play(sound, volumeDb, pitchJitter);
    }

    private void SpawnDust(int count, Color? color = null, float speed = 1.4f, float scale = 0.1f)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.35f, count,
            color ?? FactionDustColor(NpcId), speed, 0.85f, 0.42f, scale, "moon_enemy_dust");
        DustBurstsSpawned++;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _model3d?.Update(dt);
        if (NpcId == 348 && !_nutcrackerTransformed && Health != null &&
            Health.CurrentHealth <= Health.MaxHealth * 0.55f)
            TransformIntoSpinningNutcracker();
        if (_spawnFxTimer > 0f)
        {
            _spawnFxTimer -= dt;
            if (_spawnFxTimer <= 0f)
                SpawnDust(5, FactionDustColor(NpcId), 1.05f, 0.085f);
        }
        _retargetTimer -= dt;
        if (_retargetTimer <= 1e-5f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 1.86f;
            RefreshTarget();
        }
        if (_target == null) return;

        Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - GlobalPosition;
        float dist = to.Length();
        if (_target is Player playerTarget)
            targetCenter = playerTarget.GlobalPosition + Vector3.Up * 0.85f;

        if (Data.Behavior is MoonBehavior.FlyingMelee or MoonBehavior.FlyingRanged)
        {
            TickFlying(dt, targetCenter, to, dist);
            return;
        }
        TickGround(dt, targetCenter, to, dist);
    }

    private void TickGround(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 moveDir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;

        if (NpcId == 341)
        {
            TickPresentMimic(dt, moveDir, flatDist);
            return;
        }

        if (Data.Behavior == MoonBehavior.GroundRanged)
        {
            if (flatDist > 8.5f)
                Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            else if (flatDist < 4.5f)
                Velocity = new Vector3(-moveDir.X * MoveSpeed * 0.65f, Velocity.Y, -moveDir.Z * MoveSpeed * 0.65f);
            else
                Velocity = new Vector3(0f, Velocity.Y, 0f);
            TickElfArcher(dt, dist, targetCenter, moveDir);
        }
        else if (NpcId == 329)
        {
            TickHellhound(dt, moveDir, dist, targetCenter);
        }
        else
        {
            Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            // AI_003 obstacle handling: pass through walkers hop over low blocks / pursue
            // elevated players instead of standing still against terrain.
            _jumpCooldown = Mathf.Max(0f, _jumpCooldown - dt);
            if (IsOnFloor() && _jumpCooldown <= 0f && (IsOnWall() || to.Y > 0.9f && flatDist < 5f))
            {
                Velocity = new Vector3(Velocity.X, 5.1f, Velocity.Z);
                _jumpCooldown = 0.55f;
            }
            if (NpcId == 349)
            {
                _trailTimer -= dt;
                if (_trailTimer <= 0f)
                {
                    _trailTimer = 0.32f;
                    SpawnDust(2, FactionDustColor(NpcId), 1.0f, 0.075f);
                }
            }
        }
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
    }

    private void TickPresentMimic(float dt, Vector3 moveDir, float flatDist)
    {
        // AI_025: dormant until the player gets close (or damaged), then alternating
        // short (-4 / 3.162 px/tick) and high (-8 / 2.5 px/tick) jumps after ground pauses.
        if (!_hasAggro)
        {
            if (flatDist <= 9.0f || Health != null && Health.CurrentHealth < Health.MaxHealth)
                _hasAggro = true;
            else
            {
                Velocity = new Vector3(0f, Velocity.Y, 0f);
                if (!IsOnFloor()) Velocity += GetGravity() * dt;
                MoveAndSlide();
                return;
            }
        }
        if (IsOnFloor())
        {
            if (_state != 1)
            {
                _state = 1;
                _stateTimer = _jumpCount == 0 ? 0.2f : (_jumpCount % 2 == 1 ? 0.34f : 0.67f);
            }
            Velocity = new Vector3(0f, 0f, 0f);
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                bool highJump = _jumpCount % 2 == 0;
                float dirX = moveDir.X;
                float dirZ = moveDir.Z;
                if (Mathf.Abs(dirX) + Mathf.Abs(dirZ) < 0.01f)
                {
                    Vector3 facing = _target != null ? _target.GlobalPosition - GlobalPosition : Vector3.Forward;
                    facing.Y = 0f;
                    if (facing.LengthSquared() > 0.001f) facing = facing.Normalized();
                    dirX = facing.X; dirZ = facing.Z;
                }
                // World scale: 1 px/tick = 0.03125 m/tick = 1.875 m/s.
                float speed = (highJump ? 2.5f : 3.162f) * 0.03125f * 60f;
                float lift = (highJump ? 8f : 4f) * 0.03125f * 60f;
                Velocity = new Vector3(dirX * speed, lift, dirZ * speed);
                _jumpCount++;
                _state = 2;
                AttackCount++;
                AttackSoundCount++;
                LastAttackName = "PresentMimicJump";
                PlayEnemySound("Item_1", -8f, 0.08f);
                SpawnDust(4, FactionDustColor(NpcId), 1.2f, 0.08f);
            }
        }
        else
        {
            if (_state == 2)
                _state = 2;
            Velocity += GetGravity() * dt;
        }
        MoveAndSlide();
    }

    private void TickHellhound(float dt, Vector3 moveDir, float dist, Vector3 targetCenter)
    {
        _chargeCooldown = Mathf.Max(0f, _chargeCooldown - dt);
        if (_state == 1)
        {
            _stateTimer -= dt;
            Velocity = new Vector3(_dashVelocity.X, Velocity.Y, _dashVelocity.Z);
            if (_stateTimer <= 0f)
            {
                _state = 0;
                _chargeCooldown = 3.4f;
            }
        }
        else
        {
            Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            if (dist < 10f && _chargeCooldown <= 0f && IsOnFloor())
            {
                Vector3 flatDir = targetCenter - GlobalPosition;
                flatDir.Y = 0f;
                if (flatDir.LengthSquared() > 0.001f) flatDir = flatDir.Normalized();
                _state = 1;
                _stateTimer = 0.38f;
                _dashVelocity = flatDir * (MoveSpeed * 2.1f);
                Velocity = _dashVelocity + Vector3.Up * 4.6f; // vanilla 4 px/tick leap
                AttackCount++;
                AttackSoundCount++;
                LastAttackName = "HellhoundLeap";
                PlayEnemySound("Roar_0", -12f, 0.05f);
                SpawnDust(5, FactionDustColor(NpcId), 1.6f, 0.09f);
            }
        }
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (_state != 1 && Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
    }

    private void TickElfArcher(float dt, float dist, Vector3 targetCenter, Vector3 moveDir)
    {
        if (string.IsNullOrEmpty(Data.Projectile) || dist > 20f) return;
        _attackTimer -= dt;
        if (_attackTimer > 0f) return;
        _attackTimer = 110f / 60f; // vanilla type 350 num162 = 110 ticks
        ShootArrow("ElfArcherArrow", targetCenter, 10f, 0.35f, 0.28f, 0.65f);
    }

    private void TickFlying(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        if (NpcId == 330)
        {
            TickPoltergeist(dt, targetCenter);
            return;
        }
        if (NpcId == 315)
        {
            TickHeadlessHorseman(dt, targetCenter, to, dist);
            return;
        }
        if (NpcId == 347)
        {
            TickElfCopter(dt, targetCenter, to, dist);
            return;
        }
        if (NpcId == 352)
        {
            TickFlocko(dt, targetCenter, to, dist);
            return;
        }
        Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
        Velocity = dir * MoveSpeed;
        MoveAndSlide();
        if (Data.Behavior == MoonBehavior.FlyingRanged)
            TickRanged(dt, dist, targetCenter, Vector3.Up * 0.5f);
    }

    private void TickPoltergeist(float dt, Vector3 targetCenter)
    {
        // AI_022 spectral float: drift in a slow orbit around the target, periodically
        // reorienting and phasing through terrain with a ghostly dust cue.
        _stateTimer += dt;
        _orbitAngle += dt * 0.9f;
        Vector3 orbitDir = new Vector3(Mathf.Cos(_orbitAngle), 0f, Mathf.Sin(_orbitAngle));
        Vector3 desiredPos = targetCenter + orbitDir * 2.3f +
            Vector3.Up * (1.0f + Mathf.Sin(_stateTimer * 2.2f) * 0.35f);
        Vector3 toDesired = desiredPos - GlobalPosition;
        Vector3 desiredVel = toDesired.LengthSquared() > 0.0004f
            ? toDesired.Normalized() * Mathf.Min(MoveSpeed * 1.35f, toDesired.Length() * 2.4f)
            : Vector3.Zero;
        Velocity = Velocity.Lerp(desiredVel, 1f - Mathf.Exp(-dt * 4f));
        MoveAndSlide();
        _attackTimer -= dt;
        if (_attackTimer <= 0f)
        {
            _attackTimer = 2.6f;
            AttackCount++;
            AttackSoundCount++;
            LastAttackName = "SpectralShift";
            PlayEnemySound("Roar_0", -16f, 0.08f);
            SpawnDust(4, FactionDustColor(NpcId), 1.2f, 0.075f);
        }
    }

    private void TickHeadlessHorseman(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        _chargeCooldown = Mathf.Max(0f, _chargeCooldown - dt);
        if (_state == 1)
        {
            _stateTimer -= dt;
            Velocity = _dashVelocity;
            if (_stateTimer <= 0f)
            {
                _state = 0;
                _chargeCooldown = 4.2f;
            }
        }
        else
        {
            Vector3 hover = targetCenter + new Vector3(
                Mathf.Sin(_stateTimer * 0.7f + 1.2f) * 4.2f, 1.8f + Mathf.Sin(_stateTimer * 1.6f) * 0.4f,
                Mathf.Cos(_stateTimer * 0.7f + 1.2f) * 3.2f);
            Vector3 desiredDir = hover - GlobalPosition;
            if (desiredDir.LengthSquared() > 0.0004f)
                desiredDir = desiredDir.Normalized();
            Velocity = Velocity.Lerp(desiredDir * MoveSpeed, 1f - Mathf.Exp(-dt * 2.2f));
            _stateTimer += dt;
            if (dist < 14f && _chargeCooldown <= 0f)
            {
                _state = 1;
                _stateTimer = 0.85f;
                Vector3 flatTarget = targetCenter - GlobalPosition;
                if (flatTarget.LengthSquared() < 0.001f) flatTarget = Vector3.Forward;
                _dashVelocity = flatTarget.Normalized() * (MoveSpeed * 2.15f);
                Velocity = _dashVelocity;
                _trailTimer = 0.16f;
                AttackCount++;
                AttackSoundCount++;
                LastAttackName = "HorsemanCharge";
                PlayEnemySound("Roar_0", -10f, 0.05f);
                SpawnDust(8, FactionDustColor(NpcId), 2.2f, 0.11f);
            }
        }
        _trailTimer -= dt;
        if (_state == 1 && _trailTimer <= 0f)
        {
            _trailTimer = 0.18f;
            SpawnDust(2, FactionDustColor(NpcId), 1.4f, 0.08f);
        }
        MoveAndSlide();
    }

    private void TickElfCopter(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        // AI_062: keep distance / line of sight, slow-hover and fire Projectile 180
        // every 15 ticks while aimed at the target.
        Vector3 away = GlobalPosition - targetCenter;
        away.Y = 0f;
        if (away.LengthSquared() < 0.001f) away = Vector3.Back;
        away = away.Normalized();
        Vector3 hoverPos = targetCenter + away * 5.8f + Vector3.Up * 3.1f;
        Vector3 toHover = hoverPos - GlobalPosition;
        float speed = dist > 13f ? MoveSpeed * 1.35f : dist > 8f ? MoveSpeed : MoveSpeed * 0.45f;
        Vector3 desired = toHover.LengthSquared() > 0.0004f
            ? toHover.Normalized() * Mathf.Min(speed, toHover.Length() * 2.2f)
            : Vector3.Zero;
        Velocity = Velocity.Lerp(desired, 1f - Mathf.Exp(-dt * 3.2f));
        MoveAndSlide();
        if (dist > 20f) return;
        _attackTimer -= dt;
        if (_attackTimer <= 0f)
        {
            _attackTimer = 0.72f;
            ShootArrow("ElfCopterArrow", targetCenter, 10f, 0.35f, 0.32f, 0.65f);
        }
    }

    private void TickFlocko(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        // AI_063: normal chase builds velocity toward the player; at close range starts a
        // 20-tick spinning swoop where velocity damps and the sprite spins.
        if (_state == 1)
        {
            _stateTimer -= dt;
            Velocity *= Mathf.Exp(-dt * 4.5f);
            var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
            if (sprite != null)
                sprite.RotateZ(dt * 14f);
            if (_stateTimer <= 0f)
            {
                _state = 0;
                _chargeCooldown = 0.6f;
            }
            MoveAndSlide();
            return;
        }
        _chargeCooldown = Mathf.Max(0f, _chargeCooldown - dt);
        Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
        Velocity = Velocity.Lerp(dir * MoveSpeed, 1f - Mathf.Exp(-dt * 5f));
        MoveAndSlide();
        if (dist < 3.4f && _chargeCooldown <= 0f)
        {
            _state = 1;
            _stateTimer = 20f / 60f;
            AttackCount++;
            AttackSoundCount++;
            LastAttackName = "FlockoSpin";
            PlayEnemySound("Roar_0", -14f, 0.07f);
            SpawnDust(4, FactionDustColor(NpcId), 1.4f, 0.075f);
        }
    }

    private void ShootArrow(string name, Vector3 targetCenter, float pxPerTick, float spreadRadians,
        float radius, float lifeSeconds)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.55f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        if (spreadRadians > 0f)
            aim = aim.Rotated(Vector3.Up, (float)GD.RandRange(-spreadRadians, spreadRadians));
        var proj = new BossHazardProjectile
        {
            Name = name,
            Velocity = aim * (pxPerTick * 0.03125f * 60f),
            Damage = AttackDamage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = new Color(1f, 0.82f, 0.42f),
            SpriteName = Data.Projectile,
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.06f,
            DisableTerrainCollision = true,
        };
        proj.AddToGroup("moon_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        AttackCount++;
        AttackSoundCount++;
        LastAttackName = string.IsNullOrEmpty(Data.Projectile) ? name : "Arrow";
        PlayEnemySound("Item_5", -7f, 0.08f);
        SpawnDust(2, FactionDustColor(NpcId), 1.1f, 0.07f);
    }

    private void TickRanged(float dt, float dist, Vector3 targetCenter, Vector3 muzzleOffset)
    {
        if (string.IsNullOrEmpty(Data.Projectile) || dist > 22f) return;
        _attackTimer -= dt;
        if (_attackTimer > 0f) return;
        _attackTimer = 2.4f;
        _ = muzzleOffset;
        ShootArrow("MoonEnemyBolt", targetCenter, 14f, 0.05f, 0.28f, 4.0f);
    }

    private void TransformIntoSpinningNutcracker()
    {
        if (NpcId != 348 || _nutcrackerTransformed || !Info.TryGetValue(349, out var next))
            return;
        _nutcrackerTransformed = true;
        IsNutcrackerTransformed = true;
        NpcId = 349;
        TypeId = "MoonEnemy_349";
        Name = "MoonEnemy_349";
        Data = next;
        MoveSpeed = next.Speed;
        int damage = System.Math.Max(1, (int)System.Math.Round(next.Damage * _damageMultiplier));
        ContactDamage = damage;
        AttackDamage = damage;
        if (Health != null) Health.Defense = next.Defense;
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
        {
            sprite.SpriteName = next.Sprite;
            sprite.TotalFrames = next.Frames;
            sprite.SheetRows = 0;
            sprite.IdleFrame = 0;
            sprite.WalkStartFrame = 0;
            sprite.WalkFrameCount = next.Frames;
            sprite.Rebuild();
            sprite.ShowFrame(0);
        }
        AttackCount++;
        AttackSoundCount++;
        LastAttackName = "NutcrackerTransform";
        PlayEnemySound("Item_1", -8f, 0.08f);
        SpawnDust(10, new Color(0.95f, 0.84f, 0.46f), 2.0f, 0.11f);
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        PlayEnemySound(Data.HitSound, -8f, 0.04f);
        HurtSoundCount++;
        SpawnDust(2, FactionDustColor(NpcId), 1.0f, 0.075f);
        if (NpcId == 348 && Health != null && Health.CurrentHealth <= Health.MaxHealth * 0.55f)
            TransformIntoSpinningNutcracker();
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        PlayEnemySound(Data.DeathSound, -3f, 0.04f);
        DeathSoundCount++;
        SpawnDust(8, FactionDustColor(NpcId), 1.8f, 0.105f);
        var events = main?.WorldEvents;
        events?.NotifyMoonEventEnemyKilled(NpcId);
        if (main?.SpawnManager != null && main.Network?.IsClient != true)
        {
            string difficulty = main.WorldDifficulty ?? "Classic";
            if (NpcId == 326)
            {
                int amount = difficulty switch
                {
                    "Master" or "Legendary" => GD.RandRange(1, 3),
                    "Expert" => GD.RandRange(1, 4),
                    _ => GD.RandRange(2, 4),
                };
                main.SpawnManager.SpawnDroppedItem("SpookyWood", amount, GlobalPosition + Vector3.Up * 0.4f);
            }
            if (events != null)
            {
                int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
                var drops = MoonBossDropCatalog.RollEnemyDrops(NpcId, difficulty, events.MoonEventWave,
                    events.PumpkinMoonActive, events.FrostMoonActive, NextRoll, main.Player?.Luck ?? 0f);
                foreach (var drop in drops)
                    main.SpawnManager.SpawnDroppedItem(drop.ItemId, drop.Amount, GlobalPosition + Vector3.Up * 0.4f);
            }
        }
        base.OnDeath();
    }
}
