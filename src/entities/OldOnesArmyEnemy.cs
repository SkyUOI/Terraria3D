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
/// Generic Old One's Army invasion enemy driven by a data table of vanilla NPC 552-578
/// stats/sprites. 3D adaptations follow AI_107 (improved walkers: goblins, bombers,
/// javelin throwers, Drakin, wither beasts, skeleton/ranged casters, Kobold suicide
/// bombers), AI_108 (diving Etherian Wyverns / Kobold Flyers) and AI_111 (Lightning Bug)
/// with authentic DD2 hurt/death/attack WAVs and portal/dust effects.
/// </summary>
public partial class OldOnesArmyEnemy : Entity
{
    public readonly record struct Dd2EnemyInfo(
        string Sprite,
        int Frames,
        int Life,
        int Defense,
        int Damage,
        float Speed,
        bool Flying,
        bool Ranged,
        string Projectile = "",
        float WidthPx = 18f,
        float HeightPx = 40f);

    public static readonly Dictionary<int, Dd2EnemyInfo> Info = new()
    {
        // Tier 1 (NPC 552-563): Goblin, Bomber (681), Javelin Thrower (662), Wyvern, DD2 Skeleton.
        [552] = new("NPC_552", 14, 30, 14, 18, 4.4f, false, false, "", 18f, 40f),
        [555] = new("NPC_555", 17, 50, 16, 26, 3.8f, false, true, "Projectile_681", 18f, 40f),
        [561] = new("NPC_561", 14, 60, 18, 30, 4.0f, false, true, "Projectile_662", 26f, 52f),
        [558] = new("NPC_558", 5, 60, 4, 30, 6.6f, true, false, "", 38f, 38f),
        [566] = new("NPC_566", 9, 25, 12, 18, 3.8f, false, false, "", 18f, 40f),
        // Tier 2 (NPC 553-575).
        [553] = new("NPC_553", 14, 170, 20, 46, 4.7f, false, false, "", 18f, 40f),
        [556] = new("NPC_556", 17, 200, 26, 55, 4.0f, false, true, "Projectile_681", 18f, 40f),
        [562] = new("NPC_562", 14, 300, 28, 60, 4.2f, false, true, "Projectile_662", 26f, 52f),
        [559] = new("NPC_559", 5, 180, 16, 75, 7.0f, true, false, "", 38f, 38f),
        [572] = new("NPC_572", 18, 260, 26, 60, 5.2f, false, false, "", 18f, 40f),
        [570] = new("NPC_570", 16, 900, 30, 60, 3.6f, false, true, "Projectile_671", 42f, 58f),
        [574] = new("NPC_574", 10, 170, 16, 50, 6.0f, true, false, "", 38f, 38f),
        [568] = new("NPC_568", 17, 500, 30, 50, 2.8f, false, false, "", 18f, 40f),
        // Tier 3 (NPC 554-578 on the wave road).
        [554] = new("NPC_554", 14, 560, 28, 70, 5.0f, false, false, "", 18f, 40f),
        [557] = new("NPC_557", 17, 700, 34, 75, 4.4f, false, true, "Projectile_681", 18f, 40f),
        [563] = new("NPC_563", 14, 1000, 38, 80, 4.6f, false, true, "Projectile_685", 26f, 52f),
        [560] = new("NPC_560", 5, 600, 30, 100, 7.2f, true, false, "", 38f, 38f),
        [573] = new("NPC_573", 18, 800, 32, 80, 5.6f, false, false, "", 18f, 40f),
        [578] = new("NPC_578", 4, 500, 36, 80, 6.2f, true, true, "Projectile_682", 30f, 24f),
        [571] = new("NPC_571", 16, 3000, 40, 90, 4.0f, false, true, "Projectile_671", 42f, 58f),
        [575] = new("NPC_575", 10, 580, 32, 80, 6.6f, true, false, "", 38f, 38f),
        [569] = new("NPC_569", 17, 1400, 40, 80, 5.4f, false, false, "", 18f, 40f),
    };

    public int NpcId { get; set; }
    public Dd2EnemyInfo Data { get; private set; }
    public int KillsAwarded { get; private set; } = 1;
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int AttackSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int ProjectilesFired { get; private set; }
    public int AttacksPerformed { get; private set; }
    public int DiveCount { get; private set; }
    public int IgniteCount { get; private set; }
    public int ExplosionCount { get; private set; }
    public string LastAttackName { get; private set; } = string.Empty;
    public int LastProjectileDamage { get; private set; }
    public bool IsDiving => _diveState == 2;
    public bool IsIgniting => _ai107Active ? IsAi107IgnitingState : _igniting;

    private float _attackTimer = 1.2f;
    private float _retargetTimer;
    private Node3D? _target;
    private float _diveStateTimer = 1.4f;
    private int _diveState; // 0 hover, 1 charge windup, 2 dive, 3 recover
    private Vector3 _diveDirection;
    private bool _diveSoundPlayed;
    private bool _igniting;
    private float _igniteTimer;
    private bool _exploded;
    private float _dustTimer;
    private float _witherAuraTimer = 1.8f;
    private float _spawnPuffCooldown;
    private enemies.EnemyModel3D? _model3d;

    private bool IsKoboldWalker => NpcId is 572 or 573;
    private bool IsDivingFlyer => NpcId is 558 or 559 or 560 or 574 or 575;
    private bool IsLightningBug => NpcId == 578;
    private bool IsDrakin => NpcId is 570 or 571;
    private bool IsBomber => NpcId is 555 or 556 or 557;
    private bool IsJavelin => NpcId is 561 or 562 or 563;
    private bool IsWitherBeast => NpcId is 568 or 569;
    private bool IsSkeleton => NpcId is 566 or 567;

    private Color FactionDustColor => NpcId switch
    {
        570 or 571 => new Color(1.0f, 0.36f, 0.20f), // Drakin embers
        572 or 573 or 574 or 575 => new Color(1.0f, 0.68f, 0.24f), // Kobold ignite
        578 => new Color(0.62f, 0.86f, 1.0f), // Lightning bug static
        568 or 569 => new Color(0.55f, 0.42f, 0.95f),
        _ => new Color(0.64f, 0.34f, 1.0f), // Etherian portal violet
    };

    public static OldOnesArmyEnemy? Spawn(Main? main, int npcId, Vector3 worldPos)
    {
        if (main == null || main.Network?.IsClient == true || !Info.TryGetValue(npcId, out var data))
            return null;
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        var enemy = new OldOnesArmyEnemy
        {
            Name = $"Dd2Enemy_{npcId}",
            TypeId = $"Dd2Enemy_{npcId}",
            NpcId = npcId,
            Data = data,
            Player = main.Player,
            MoveSpeed = data.Speed,
            ContactDamage = data.Damage,
            AggroRange = 100f,
            IsFlying = data.Flying,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = data.Life,
            CurrentHealth = data.Life,
            Defense = data.Defense,
            KnockbackResistance = data.Flying ? 0.25f : 0.2f,
        };
        enemy.AddChild(health);
        enemy.Health = health;
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new CapsuleShape3D
            {
                Radius = Mathf.Max(0.35f, data.WidthPx * 0.03125f * 0.4f),
                Height = Mathf.Max(1.0f, data.HeightPx * 0.03125f),
            },
        };
        enemy.AddChild(collider);
        enemy.HitCollider = collider;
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
        if (IsAi108Npc(npcId))
            enemy.InitializeAi108(worldPos);
        if (npcId == 578)
            enemy.ConfigureAi111LightningBug(worldPos);
        if (IsAi107GroundNpc(npcId))
            enemy.InitializeAi107Ground(worldPos);
        if (data.Flying)
            enemy.CollisionMask = 0;
        main.Network?.TrackHostEntity(enemy);
        enemy.PlaySpawnEffect(main);
        return enemy;
    }

    private void PlaySpawnEffect(Main? main)
    {
        if (main == null || NpcId == 578 || IsAi107GroundNpc(NpcId)) return;
        PlayProfileSound("spawn");
        if (main.Network?.IsClient == true) return;
        DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.35f, 6, FactionDustColor,
            1.1f, 0.45f, 0.38f, 0.1f, "dd2_enemy_dust");
        DustBurstsSpawned++;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_enemy");
        AddToGroup("enemy");
        string modelId = NpcId switch
        {
            552 => "DD2GoblinT1",
            553 => "DD2GoblinT2",
            554 => "DD2GoblinT3",
            555 => "DD2GoblinBomberT1",
            556 => "DD2GoblinBomberT2",
            557 => "DD2GoblinBomberT3",
            558 => "DD2WyvernT1",
            559 => "DD2WyvernT2",
            560 => "DD2WyvernT3",
            561 => "DD2JavelinstT1",
            562 => "DD2JavelinstT2",
            563 => "DD2JavelinstT3",
            566 => "DD2SkeletonT1",
            567 => "DD2SkeletonT3",
            568 => "DD2WitherBeastT2",
            569 => "DD2WitherBeastT3",
            570 => "DD2DrakinT2",
            571 => "DD2DrakinT3",
            572 => "DD2KoboldWalkerT2",
            573 => "DD2KoboldWalkerT3",
            574 => "DD2KoboldFlyerT2",
            575 => "DD2KoboldFlyerT3",
            578 => "DD2LightningBugT3",
            _ => TypeId,
        };
        _model3d = enemies.EnemyModel3D.TryAttach(this, modelId);
    }

    private Node3D? FindCrystal()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("eternia_crystal"))
            if (node is Node3D crystal && GodotObject.IsInstanceValid(crystal) && !crystal.IsQueuedForDeletion())
                return crystal;
        return null;
    }

    public override void OnTargetPlayerDied(Player deadPlayer, bool anyAlivePlayerRemains)
    {
        base.OnTargetPlayerDied(deadPlayer, anyAlivePlayerRemains);
        if (_target == deadPlayer)
            _target = FindCrystal();
        if (_target == null && anyAlivePlayerRemains)
            RefreshTarget();
    }

    public override void OnRemotePlayerDied(long peerId, bool anyAlivePlayerRemains)
    {
        base.OnRemotePlayerDied(peerId, anyAlivePlayerRemains);
        _target = FindCrystal();
        if (_target == null && anyAlivePlayerRemains)
            RefreshTarget();
    }

    private void RefreshTarget()
    {
        _target = FindCrystal();
        if (_target != null) return;
        AggroTarget target = ResolveAggroTarget(hasOldTarget: true);
        _target = target.Found ? (target.LocalPlayer ?? (Node3D?)target.RemotePlayer) : null;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        if (IsAi107GroundNpc(NpcId))
        {
            if (!_ai107Active)
                InitializeAi107Ground(GlobalPosition);
            TickAi107Ground(dt);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update(dt);
            Velocity = Vector3.Zero;
            return;
        }
        if (IsLightningBug)
        {
            if (!_ai111Active)
                ConfigureAi111LightningBug(GlobalPosition);
            TickAi111LightningBug(dt);
            if (!IsInsideTree() || IsQueuedForDeletion()) return;
            _model3d?.Update(dt);
            Velocity = Vector3.Zero;
            return;
        }
        _retargetTimer -= dt;
        if (_retargetTimer <= 0f || _target == null || !GodotObject.IsInstanceValid(_target))
        {
            _retargetTimer = 1.0f;
            RefreshTarget();
        }
        if (_target == null) return;
        Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.85f;
        Vector3 to = targetCenter - GlobalPosition;
        float dist = to.Length();

        if (Data.Flying)
        {
            if (IsDivingFlyer && IsAi108Npc(NpcId))
                TickAi108DivingFlyer(dt);
            else
                TickFlying(dt, targetCenter, to, dist);
            _model3d?.Update(dt);
            return;
        }

        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 moveDir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;

        if (IsKoboldWalker)
        {
            TickKoboldWalker(dt, targetCenter, moveDir, flatDist);
        }
        else if (Data.Ranged)
        {
            float preferredMin = IsBomber ? 5.5f : IsDrakin ? 7.0f : 8.5f;
            float preferredMax = IsBomber ? 11.0f : IsDrakin ? 15.0f : 16.0f;
            if (flatDist > preferredMax)
                Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            else if (flatDist < preferredMin)
                Velocity = new Vector3(-moveDir.X * MoveSpeed * 0.8f, Velocity.Y, -moveDir.Z * MoveSpeed * 0.8f);
            else
                Velocity = new Vector3(0f, Velocity.Y, 0f);
            _attackTimer -= dt;
            if (_attackTimer <= 0f && flatDist <= preferredMax + 2f && _target != null &&
                GodotObject.IsInstanceValid(_target))
            {
                TickRangedAttack(targetCenter);
            }
        }
        else
        {
            Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            if (IsWitherBeast)
            {
                _witherAuraTimer -= dt;
                if (_witherAuraTimer <= 0f)
                {
                    _witherAuraTimer = 2.4f;
                    PlayProfileSound("attack");
                    AttackSoundCount++;
                    LastAttackName = "WitherAura";
                    AttacksPerformed++;
                    SpawnEnemyDust(5, 1.2f);
                }
            }
        }
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
        _model3d?.Update(dt);
    }

    private void TickKoboldWalker(float dt, Vector3 targetCenter, Vector3 moveDir, float flatDist)
    {
        if (_igniting)
        {
            Velocity = new Vector3(moveDir.X * MoveSpeed * 1.7f, Velocity.Y, moveDir.Z * MoveSpeed * 1.7f);
            _igniteTimer -= dt;
            _dustTimer -= dt;
            if (_dustTimer <= 0f)
            {
                _dustTimer = 0.06f;
                SpawnEnemyDust(2, 0.8f);
            }
            if (_igniteTimer <= 0f && !_exploded)
                ExplodeKobold(targetCenter);
            return;
        }
        Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
        _attackTimer -= dt;
        if (flatDist <= 6.5f && _attackTimer <= 0f)
        {
            _igniting = true;
            _igniteTimer = 0.62f;
            _attackTimer = 2.4f;
            IgniteCount++;
            AttackSoundCount++;
            LastAttackName = "Ignite";
            AttacksPerformed++;
            PlayProfileSound("ignite");
            SpawnEnemyDust(5, 1.0f);
        }
    }

    private void ExplodeKobold(Vector3 targetCenter)
    {
        if (_exploded) return;
        _exploded = true;
        ExplosionCount++;
        LastAttackName = "KoboldExplosion";
        PlayProfileSound("explode");
        var main = GetTree()?.CurrentScene as Main;
        if (main != null && main.Network?.IsClient != true)
        {
            DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.4f, 16, FactionDustColor,
                2.6f, 0.9f, 0.45f, 0.16f, "dd2_enemy_dust");
            DustBurstsSpawned++;
            if (Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead &&
                Player.GlobalPosition.DistanceTo(GlobalPosition) < 2.5f)
                Player.TakeDamage(Player.BannerDamage(TypeId, Data.Damage, incoming: true),
                    (Player.GlobalPosition - GlobalPosition).Normalized(), 4f, DamageType.Contact,
                    VanillaDeathMessages.ForEntity(this));
            if (_target is IDamageable damageable && _target is Node3D node && !node.IsQueuedForDeletion() &&
                node.GlobalPosition.DistanceTo(GlobalPosition) < 2.5f)
                damageable.TakeDamage(Data.Damage, Vector3.Zero, 0f, DamageType.Contact);
        }
        if (Health != null && !Health.IsDead)
            Health.Kill();
        else
            QueueFree();
    }

    private void TickFlying(float dt, Vector3 targetCenter, Vector3 to, float dist)
    {
        if (!IsDivingFlyer)
        {
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
            Velocity = dir * MoveSpeed;
            MoveAndSlide();
            return;
        }

        _diveStateTimer -= dt;
        Vector3 destination;
        float speed = MoveSpeed;
        switch (_diveState)
        {
            case 0: // Hover/orbit above the target before charging a dive (AI_108 ai[0] == 0).
                Vector3 orbit = new(
                    Mathf.Cos(Time.GetTicksMsec() * 0.0014f) * 4.3f,
                    2.4f + Mathf.Sin(Time.GetTicksMsec() * 0.0021f) * 0.8f,
                    Mathf.Sin(Time.GetTicksMsec() * 0.0014f) * 4.3f);
                destination = targetCenter + orbit;
                if (_diveStateTimer <= 0f && dist < 18f)
                {
                    _diveState = 1;
                    _diveStateTimer = 0.42f;
                    _diveSoundPlayed = false;
                }
                break;
            case 1: // Charge windup + authentic dive/charge scream.
                destination = GlobalPosition + Vector3.Up * 0.6f;
                speed = MoveSpeed * 0.25f;
                if (!_diveSoundPlayed)
                {
                    _diveSoundPlayed = true;
                    PlayProfileSound("dive");
                    AttackSoundCount++;
                }
                if (_diveStateTimer <= 0f)
                {
                    Vector3 aim = targetCenter - GlobalPosition;
                    _diveDirection = aim.LengthSquared() > 0.001f ? aim.Normalized() : Vector3.Forward;
                    _diveState = 2;
                    _diveStateTimer = 0.55f;
                    DiveCount++;
                    LastAttackName = IsKoboldWalker ? "KoboldDivebomb" : "WyvernDive";
                    AttacksPerformed++;
                }
                break;
            case 2: // Dive through the target at 13-15 px/tick (AI_108 ai[1] >= num5).
                destination = GlobalPosition + _diveDirection * 8f;
                speed = 15f;
                if (_diveStateTimer <= 0f)
                {
                    _diveState = 3;
                    _diveStateTimer = 0.65f;
                }
                break;
            default: // Recover and climb back to orbit height.
                destination = targetCenter + new Vector3(0f, 4.2f, 0f);
                speed = MoveSpeed * 0.85f;
                if (_diveStateTimer <= 0f)
                {
                    _diveState = 0;
                    _diveStateTimer = 1.35f + (float)GD.RandRange(0.0, 0.9);
                }
                break;
        }
        Vector3 move = destination - GlobalPosition;
        Velocity = move.LengthSquared() > 0.0001f
            ? move.Normalized() * Mathf.Min(speed, move.Length() * 5f)
            : Vector3.Zero;
        MoveAndSlide();
    }

    private void TickRangedAttack(Vector3 targetCenter)
    {
        Vector3 origin = GlobalPosition + Vector3.Up * 0.55f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() > 0.001f) aim = aim.Normalized();
        float interval;
        if (IsBomber)
        {
            interval = NpcId == 555 ? 3.0f : NpcId == 556 ? 2.5f : 2.0f;
            _attackTimer = interval;
            LastAttackName = "BombeThrow";
            AttackSoundCount++;
            AttacksPerformed++;
            PlayProfileSound("attack");
            // Lob Projectile 681 with arc gravity toward the target (AI_107 ai[1] = 18).
            Vector3 aimPoint = _target?.GlobalPosition ?? targetCenter;
            float travel = 0.95f;
            const float gravity = 18f;
            Vector3 flatDelta = new(aimPoint.X - GlobalPosition.X, 0f, aimPoint.Z - GlobalPosition.Z);
            Vector3 lob = flatDelta / travel;
            lob.Y = ((aimPoint.Y + 0.6f) - origin.Y + 0.5f * gravity * travel * travel) / travel;
            SpawnBolt(lob, true, gravity, 1);
            return;
        }
        if (IsJavelin)
        {
            interval = NpcId == 561 ? 2.9f : NpcId == 562 ? 2.5f : 2.1f;
            _attackTimer = interval;
            LastAttackName = "JavelinThrow";
            AttackSoundCount++;
            AttacksPerformed++;
            PlayProfileSound("attack");
            float speed = NpcId == 561 ? 24.4f : 25.5f;
            SpawnBolt(aim * speed, false, 0f, 1);
            return;
        }
        if (IsDrakin)
        {
            interval = NpcId == 570 ? 2.9f : 2.4f;
            _attackTimer = interval;
            LastAttackName = "DrakinBreathShot";
            AttackSoundCount++;
            AttacksPerformed++;
            PlayProfileSound("attack");
            float speed = 13f * 0.03125f * 60f;
            int shots = NpcId == 571 ? 3 : 1;
            for (int i = 0; i < shots; i++)
            {
                float yaw = (i - (shots - 1) * 0.5f) * 0.16f;
                SpawnBolt(aim.Rotated(Vector3.Up, yaw) * speed, false, 0f, 1);
            }
            return;
        }
        _attackTimer = 2.8f;
        LastAttackName = "RangedBolt";
        AttackSoundCount++;
        AttacksPerformed++;
        PlayProfileSound("attack");
        SpawnBolt(aim * 12.5f, false, 0f, 1);
    }

    private int ProjectileDamage() => NpcId switch
    {
        555 => 20,
        556 => 30,
        557 => 40,
        561 => 15,
        562 => 30,
        563 => 45,
        570 => 35,
        571 => 60,
        578 => 50,
        _ => Mathf.Max(1, Data.Damage / 2),
    };

    private void SpawnBolt(Vector3 velocity, bool arcGravity, float gravity, int extraFrames = 0)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || string.IsNullOrEmpty(Data.Projectile)) return;
        int damage = ProjectileDamage();
        LastProjectileDamage = damage;
        float pixel = Data.Projectile switch
        {
            "Projectile_662" or "Projectile_685" => 0.042f,
            "Projectile_681" => 0.04f,
            "Projectile_682" => 0.03f,
            _ => 0.035f,
        };
        var proj = new BossHazardProjectile
        {
            Name = $"Dd2Enemy_{Data.Projectile}",
            Velocity = velocity,
            Damage = damage,
            Radius = IsBomber ? 0.45f : 0.35f,
            LifeSeconds = arcGravity ? 3.2f : 4.5f,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = FactionDustColor,
            SpriteName = Data.Projectile,
            SpriteFrames = 1,
            SpritePixelWorldSize = pixel,
            DisableTerrainCollision = false,
            ArcGravity = arcGravity ? gravity : 0f,
        };
        proj.AddToGroup("dd2_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = GlobalPosition + Vector3.Up * 0.45f;
        main.Network?.TrackHostBossProjectile(proj);
        ProjectilesFired++;
        SpawnEnemyDust(2, 0.7f);
    }

    private void PlayProfileSound(string kind)
    {
        string sound = kind switch
        {
            "hurt" => HurtProfile(),
            "death" => DeathProfile(),
            "attack" => AttackProfile(),
            "dive" => NpcId is 558 or 559 or 560
                ? "dd2_wyvern_dive_down" : "dd2_kobold_flyer_charge_scream",
            "ignite" => "dd2_kobold_ignite",
            "explode" => "dd2_kobold_explosion",
            "spawn" => IsSkeleton ? "dd2_skeleton_summoned" : "dd2_etherian_portal_spawn_enemy",
            _ => string.Empty,
        };
        if (string.IsNullOrEmpty(sound)) return;
        SoundManager.PlayTrackedSoundBySoundName(sound, GlobalPosition);
    }

    private string HurtProfile()
    {
        // AI_107 case 568/569 sets HitSound = DD2_WitherBeastCrystalImpact once
        // aura state ai0==1 starts and keeps it for the rest of the aura loop.
        if (NpcId is 568 or 569 && _ai107Active &&
            _ai107GroundState.Ai0 == 1f)
            return "dd2_wither_beast_crystal_impact";
        return NpcId switch
        {
            552 or 553 or 554 => "dd2_goblin_hurt",
            555 or 556 or 557 => "dd2_goblin_bomber_hurt",
            561 or 562 or 563 => "dd2_javelin_throwers_hurt",
            558 or 559 or 560 => "dd2_wyvern_hurt",
            566 or 567 => "dd2_skeleton_hurt",
            570 or 571 => "dd2_drakin_hurt",
            572 or 573 => "dd2_kobold_hurt",
            574 or 575 => "dd2_kobold_flyer_hurt",
            568 or 569 => "dd2_wither_beast_hurt",
            578 => "dd2_lightning_bug_hurt",
            _ => string.Empty,
        };
    }

    private string DeathProfile() => NpcId switch
    {
        552 or 553 or 554 => "dd2_goblin_death",
        555 or 556 or 557 => "dd2_goblin_bomber_death",
        561 or 562 or 563 => "dd2_javelin_throwers_death",
        558 or 559 or 560 => "dd2_wyvern_death",
        566 or 567 => "dd2_skeleton_death",
        570 or 571 => "dd2_drakin_death",
        572 or 573 => "dd2_kobold_death",
        574 or 575 => "dd2_kobold_flyer_death",
        568 or 569 => "dd2_wither_beast_death",
        578 => "dd2_lightning_bug_death",
        _ => string.Empty,
    };

    private string AttackProfile() => NpcId switch
    {
        552 or 553 or 554 => "dd2_goblin_scream",
        555 or 556 or 557 => "dd2_goblin_bomber_throw",
        561 or 562 or 563 => "dd2_javelin_throwers_attack",
        558 or 559 or 560 => "dd2_wyvern_scream",
        566 or 567 => "dd2_skeleton_hurt",
        570 or 571 => "dd2_drakin_shot",
        572 or 573 => "dd2_kobold_ignite",
        574 or 575 => "dd2_kobold_flyer_charge_scream",
        568 or 569 => "dd2_wither_beast_crystal_impact",
        578 => "dd2_lightning_bug_zap",
        _ => string.Empty,
    };

    private void SpawnEnemyDust(int count, float speed)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.45f, count, FactionDustColor,
            speed, 0.55f, 0.4f, 0.11f, "dd2_enemy_dust");
        DustBurstsSpawned++;
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead || _exploded) return;
        if (_ai107Active) _ai107JustHit = true;
        PlayProfileSound("hurt");
        HurtSoundCount++;
        SpawnEnemyDust(3, 0.9f);
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    // OnDeath plays the vanilla custom DeathSound; suppress Entity's generic NPC_Killed_1.
    protected override bool ShouldPlayDefaultNpcKillSound => false;

    public override void OnDeath()
    {
        if (!_exploded)
        {
            PlayProfileSound("death");
            DeathSoundCount++;
            SpawnEnemyDust(9, 1.8f);
        }
        var main = GetTree()?.CurrentScene as Main;
        if (NpcId is 552 or 553 or 554 &&
            main?.WorldEvents?.ActiveInvasion == "OldOnesArmy")
            Boss.AnnounceDd2GoblinDeath(GlobalPosition);
        main?.WorldEvents?.NotifyOldOnesArmyEnemyKilled(this);
        base.OnDeath();
    }
}
