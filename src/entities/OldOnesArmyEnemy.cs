using System.Collections.Generic;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Generic Old One's Army invasion enemy driven by a data table of vanilla NPC 552-578
/// stats/sprites. Supports Tier 1 (Goblin, Goblin Bomber, Javelin Thrower, Etherian
/// Wyvern, DD2 Skeleton) and Tier 2 (T2 variants, Drakin, Kobold Walker/Flyer,
/// Wither Beast). AI is a compact 3D pursuit + ranged approximation of AI_107/108.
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
        [552] = new("NPC_552", 14, 30, 14, 18, 4.4f, false, false, "", 18f, 40f),
        [555] = new("NPC_555", 17, 50, 16, 26, 3.8f, false, true, "Projectile_675", 18f, 40f),
        [561] = new("NPC_561", 14, 60, 18, 30, 4.0f, false, true, "Projectile_671", 26f, 52f),
        [558] = new("NPC_558", 5, 60, 4, 30, 6.6f, true, false, "", 38f, 38f),
        [566] = new("NPC_566", 9, 25, 12, 18, 3.8f, false, false, "", 18f, 40f),
        [553] = new("NPC_553", 14, 170, 20, 46, 4.7f, false, false, "", 18f, 40f),
        [556] = new("NPC_556", 17, 200, 26, 55, 4.0f, false, true, "Projectile_675", 18f, 40f),
        [562] = new("NPC_562", 14, 300, 28, 60, 4.2f, false, true, "Projectile_671", 26f, 52f),
        [559] = new("NPC_559", 5, 180, 16, 75, 7.0f, true, false, "", 38f, 38f),
        [572] = new("NPC_572", 18, 260, 26, 60, 5.2f, false, false, "", 18f, 40f),
        [570] = new("NPC_570", 16, 900, 30, 60, 3.6f, false, true, "Projectile_671", 42f, 58f),
        [574] = new("NPC_574", 10, 170, 16, 50, 6.0f, true, false, "", 38f, 38f),
        [568] = new("NPC_568", 17, 500, 30, 50, 2.8f, false, false, "", 18f, 40f),
        [554] = new("NPC_554", 14, 560, 28, 70, 5.0f, false, false, "", 18f, 40f),
        [557] = new("NPC_557", 17, 700, 34, 75, 4.4f, false, true, "Projectile_675", 18f, 40f),
        [563] = new("NPC_563", 14, 1000, 38, 80, 4.6f, false, true, "Projectile_671", 26f, 52f),
        [560] = new("NPC_560", 5, 600, 30, 100, 7.2f, true, false, "", 38f, 38f),
        [573] = new("NPC_573", 18, 800, 32, 80, 5.6f, false, false, "", 18f, 40f),
        [578] = new("NPC_578", 4, 500, 36, 80, 6.2f, true, false, "", 30f, 24f),
        [571] = new("NPC_571", 16, 3000, 40, 90, 4.0f, false, true, "Projectile_671", 42f, 58f),
        [575] = new("NPC_575", 10, 580, 32, 80, 6.6f, true, false, "", 38f, 38f),
        [569] = new("NPC_569", 17, 1400, 40, 80, 5.4f, false, false, "", 18f, 40f),
    };

    public int NpcId { get; set; }
    public Dd2EnemyInfo Data { get; private set; }
    public int KillsAwarded { get; private set; } = 1;

    private float _attackTimer = 1.2f;
    private float _retargetTimer;
    private Node3D? _target;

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
        if (data.Flying)
            enemy.CollisionMask = 0;
        main.Network?.TrackHostEntity(enemy);
        return enemy;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_enemy");
        AddToGroup("enemy");
    }

    private Node3D? FindCrystal()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("eternia_crystal"))
            if (node is Node3D crystal && GodotObject.IsInstanceValid(crystal))
                return crystal;
        return null;
    }

    private void RefreshTarget()
    {
        if (Data.Flying || Data.Ranged)
            _target = FindCrystal() ?? Player;
        else
            _target = FindCrystal() ?? Player;
        if (_target == null && Player != null) _target = Player;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        float dt = (float)delta;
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
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
            Velocity = dir * MoveSpeed;
            MoveAndSlide();
            return;
        }

        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 moveDir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;
        if (Data.Ranged)
        {
            if (flatDist > 9f)
                Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            else if (flatDist < 4.5f)
                Velocity = new Vector3(-moveDir.X * MoveSpeed * 0.8f, Velocity.Y, -moveDir.Z * MoveSpeed * 0.8f);
            else
                Velocity = new Vector3(0f, Velocity.Y, 0f);
            _attackTimer -= dt;
            if (_attackTimer <= 0f && flatDist <= 16f && Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead)
            {
                _attackTimer = 2.6f;
                Vector3 aim = Player.GlobalPosition + Vector3.Up * 0.85f - (GlobalPosition + Vector3.Up * 0.4f);
                if (aim.LengthSquared() > 0.001f) aim = aim.Normalized();
                SpawnBolt(aim * 11f);
            }
        }
        else
        {
            Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
        }
        if (!IsOnFloor())
            Velocity += GetGravity() * dt;
        else if (Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        MoveAndSlide();
    }

    private void SpawnBolt(Vector3 velocity)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || string.IsNullOrEmpty(Data.Projectile)) return;
        var proj = new BossHazardProjectile
        {
            Name = "Dd2EnemyBolt",
            Velocity = velocity,
            Damage = Data.Damage,
            Radius = 0.35f,
            LifeSeconds = 4.5f,
            TargetPlayer = Player,
            BoltColor = new Color(0.72f, 0.35f, 1f),
            SpriteName = Data.Projectile,
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.035f,
            DisableTerrainCollision = true,
        };
        proj.AddToGroup("dd2_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = GlobalPosition + Vector3.Up * 0.4f;
        main.Network?.TrackHostBossProjectile(proj);
    }

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
        main?.WorldEvents?.NotifyOldOnesArmyEnemyKilled(this);
        base.OnDeath();
    }
}
