using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Generic Pumpkin Moon / Frost Moon invasion enemy (vanilla NPC 305/315/326/329/330 and
/// 338/341/342/343/347/348/350/351/352). Classic stats and frame grids come from
/// NPC.SetDefaults / Main.npcFrameCount; AI is a compact 3D pursuit/ranged approximation of
/// AI_003/AI_022/AI_025/AI_026/AI_062/AI_063.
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
        string NameKey = "");

    public static readonly Dictionary<int, MoonEnemyInfo> Info = new()
    {
        // Pumpkin Moon auxiliary roster.
        [305] = new("NPC_305", 6, 500, 18, 60, 4.0f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "Scarecrow1"),
        [315] = new("NPC_315", 11, 5000, 40, 130, 5.5f, MoonBehavior.FlyingMelee, 50f, 74f, 70f, "", "HeadlessHorseman"),
        [326] = new("NPC_326", 14, 1200, 32, 100, 4.4f, MoonBehavior.GroundMelee, 2f, 18f, 40f, "", "Splinterling"),
        [329] = new("NPC_329", 10, 1800, 38, 80, 5.0f, MoonBehavior.GroundMelee, 5f, 46f, 30f, "", "Hellhound"),
        [330] = new("NPC_330", 8, 1250, 44, 90, 4.5f, MoonBehavior.FlyingMelee, 10f, 24f, 44f, "", "Poltergeist"),
        // Frost Moon auxiliary roster.
        [338] = new("NPC_338", 15, 600, 18, 65, 4.2f, MoonBehavior.GroundMelee, 1f, 18f, 40f, "", "ZombieElf"),
        [341] = new("NPC_341", 6, 900, 32, 100, 4.8f, MoonBehavior.GroundMelee, 20f, 24f, 24f, "", "PresentMimic"),
        [342] = new("NPC_342", 3, 750, 26, 90, 4.2f, MoonBehavior.GroundMelee, 2f, 18f, 40f, "", "GingerbreadMan"),
        [343] = new("NPC_343", 10, 3500, 50, 140, 4.0f, MoonBehavior.GroundMelee, 18f, 38f, 78f, "", "Yeti"),
        [347] = new("NPC_347", 8, 1200, 28, 60, 4.8f, MoonBehavior.FlyingRanged, 8f, 50f, 50f, "Projectile_180", "ElfCopter"),
        [348] = new("NPC_348", 9, 1800, 26, 80, 4.2f, MoonBehavior.GroundMelee, 4f, 28f, 76f, "", "Nutcracker"),
        [350] = new("NPC_350", 20, 900, 30, 70, 3.8f, MoonBehavior.GroundRanged, 3f, 18f, 40f, "Projectile_180", "ElfArcher"),
        [351] = new("NPC_351", 10, 2500, 40, 100, 3.6f, MoonBehavior.GroundMelee, 10f, 18f, 90f, "", "Krampus"),
        [352] = new("NPC_352", 6, 450, 8, 75, 5.5f, MoonBehavior.FlyingMelee, 5f, 54f, 54f, "", "Flocko"),
    };

    public int NpcId { get; set; }
    public MoonEnemyInfo Data { get; private set; }
    public int AttackDamage { get; private set; }
    public float PointValue => Data.PointValue;

    private float _attackTimer = 1.4f;
    private float _retargetTimer;
    private Node3D? _target;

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
        };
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
        bool flying = Data.Behavior is MoonBehavior.FlyingMelee or MoonBehavior.FlyingRanged;
        if (flying)
        {
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.Zero;
            Velocity = dir * MoveSpeed;
            MoveAndSlide();
            if (Data.Behavior == MoonBehavior.FlyingRanged)
                TickRanged(dt, dist, targetCenter, Vector3.Up * 0.5f);
            return;
        }

        Vector3 flat = new(to.X, 0f, to.Z);
        float flatDist = flat.Length();
        Vector3 moveDir = flatDist > 0.01f ? flat / flatDist : Vector3.Zero;
        if (Data.Behavior == MoonBehavior.GroundRanged)
        {
            if (flatDist > 10f)
                Velocity = new Vector3(moveDir.X * MoveSpeed, Velocity.Y, moveDir.Z * MoveSpeed);
            else if (flatDist < 5f)
                Velocity = new Vector3(-moveDir.X * MoveSpeed * 0.7f, Velocity.Y, -moveDir.Z * MoveSpeed * 0.7f);
            else
                Velocity = new Vector3(0f, Velocity.Y, 0f);
            TickRanged(dt, dist, targetCenter, Vector3.Up * 0.6f);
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

    private void TickRanged(float dt, float dist, Vector3 targetCenter, Vector3 muzzleOffset)
    {
        if (string.IsNullOrEmpty(Data.Projectile) || dist > 22f) return;
        _attackTimer -= dt;
        if (_attackTimer > 0f) return;
        _attackTimer = 2.4f;
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + muzzleOffset;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        var proj = new BossHazardProjectile
        {
            Name = "MoonEnemyBolt",
            Velocity = aim * (14f * 0.03125f * 60f),
            Damage = AttackDamage,
            Radius = 0.28f,
            LifeSeconds = 4.0f,
            TargetPlayer = Player,
            BoltColor = new Color(1f, 0.72f, 0.25f),
            SpriteName = Data.Projectile,
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.06f,
            DisableTerrainCollision = true,
        };
        proj.AddToGroup("moon_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
    }

    public override void OnDeath()
    {
        var main = GetTree()?.CurrentScene as Main;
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
                    events.PumpkinMoonActive, events.FrostMoonActive, NextRoll);
                foreach (var drop in drops)
                    main.SpawnManager.SpawnDroppedItem(drop.ItemId, drop.Amount, GlobalPosition + Vector3.Up * 0.4f);
            }
        }
        base.OnDeath();
    }
}
