using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Autonomous 3D Summoner Minion (Baby Slime / Imp / Mini Twin) that orbits the player
/// and hunts nearby hostile enemies &amp; bosses with <see cref="DamageType.Summon"/>.
/// </summary>
public partial class SummonMinion : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public string MinionKind { get; set; } = "BabySlime";
    public int BaseDamage { get; set; } = 12;
    public int SlotIndex { get; set; }
    public string ActiveSpriteName { get; private set; } = string.Empty;
    public int XenoShotCount { get; private set; }

    private float _attackCooldown;
    private float _orbitClock;
    private float _xenoFireCooldown;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("summon_minion");

        if (MinionKind == "EnchantedDagger")
        {
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_864", 1);
            if (frames.Length > 0)
            {
                AddChild(new Hd2dSprite
                {
                    Name = "BladeStaffMinionSprite",
                    SpriteName = "Projectile_864",
                    TotalFrames = 1,
                    SheetColumns = 1,
                    SheetRows = 1,
                    IdleFrame = 0,
                    WalkFrameCount = 0,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = false,
                });
                return;
            }
        }
        if (MinionKind == "Terraprisma")
        {
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_946", 1);
            if (frames.Length > 0)
            {
                AddChild(new Hd2dSprite
                {
                    Name = "TerraprismaMinionSprite",
                    SpriteName = "Projectile_946",
                    TotalFrames = 1,
                    SheetColumns = 1,
                    SheetRows = 1,
                    IdleFrame = 0,
                    WalkFrameCount = 0,
                    PixelWorldSize = 0.04f,
                    BottomOffsetY = -frames[0].Height * 0.04f * 0.5f,
                    AlwaysAnimate = false,
                });
                return;
            }
        }
        if (MinionKind == "Raven")
        {
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_317", 8);
            if (frames.Length > 0)
            {
                AddChild(new Hd2dSprite
                {
                    Name = "RavenMinionSprite",
                    SpriteName = "Projectile_317",
                    TotalFrames = 8,
                    SheetColumns = 1,
                    SheetRows = 8,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 8,
                    AnimationFps = 10f,
                    PixelWorldSize = 0.04f,
                    BottomOffsetY = -frames[0].Height * 0.04f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "Sharknado")
        {
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_407", 6);
            if (frames.Length > 0)
            {
                AddChild(new Hd2dSprite
                {
                    Name = "SharknadoMinionSprite",
                    SpriteName = "Projectile_407",
                    TotalFrames = 6,
                    SheetColumns = 1,
                    SheetRows = 6,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 6,
                    AnimationFps = 12f,
                    PixelWorldSize = 0.055f,
                    BottomOffsetY = -frames[0].Height * 0.055f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "Xeno")
        {
            // Vanilla Xeno Staff (item 2749) summons Projectile 423 (38x128 sheet, 4 frames of
            // 38x32) which fires Projectile 433 lasers at nearby enemies every 45 ticks.
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_423", 4);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_423";
                AddChild(new Hd2dSprite
                {
                    Name = "XenoMinionSprite",
                    SpriteName = "Projectile_423",
                    TotalFrames = 4,
                    SheetColumns = 1,
                    SheetRows = 4,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 4,
                    AnimationFps = 10f,
                    PixelWorldSize = 0.04f,
                    BottomOffsetY = -frames[0].Height * 0.04f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "Pirate")
        {
            // Vanilla Pirate Staff (item 2584) spawns one of Projectile 393/394/395, each a
            // 52x630 sheet with 15 frames (52x42 per frame); rotate the three variants by slot.
            string pirateSprite = $"Projectile_{393 + Mathf.PosMod(SlotIndex, 3)}";
            var frames = Hd2dSprite.GetOrBuildSheet(pirateSprite, 15);
            if (frames.Length > 0)
            {
                ActiveSpriteName = pirateSprite;
                AddChild(new Hd2dSprite
                {
                    Name = "PirateMinionSprite",
                    SpriteName = pirateSprite,
                    TotalFrames = 15,
                    SheetColumns = 1,
                    SheetRows = 15,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 15,
                    AnimationFps = 10f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }

        Color tint = MinionKind switch
        {
            "Imp" => new Color(1f, 0.36f, 0.14f, 0.95f),
            "MiniTwin" => new Color(0.86f, 0.92f, 1f, 0.95f),
            "Pygmy" => new Color(0.88f, 0.72f, 0.28f, 0.95f),
            _ => new Color(0.32f, 0.85f, 0.98f, 0.84f),
        };
        var body = new MeshInstance3D
        {
            Name = "MinionBody",
            Mesh = new SphereMesh { Radius = 0.34f, Height = 0.56f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = tint,
                EmissionEnabled = MinionKind == "Imp",
                Emission = tint,
                EmissionEnergyMultiplier = 1.3f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.25f,
            },
        };
        AddChild(body);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            QueueFree();
            return;
        }

        float dt = (float)delta;
        _orbitClock += dt;
        if (_attackCooldown > 0f) _attackCooldown -= dt;

        if (MinionKind == "Xeno")
        {
            UpdateXenoMinion(dt);
            return;
        }

        Entity? target = FindNearestHostile(16f);
        if (target != null)
        {
            Vector3 toTarget = (target.GlobalPosition + Vector3.Up * 0.6f) - GlobalPosition;
            float dist = toTarget.Length();
            if (dist > 1.0f)
                GlobalPosition += toTarget.Normalized() * Math.Min(dist, 9.5f * dt);

            float attackRange = MinionKind == "EnchantedDagger" ? 1.9f : 1.6f;
            if (dist <= attackRange && _attackCooldown <= 0f)
            {
                _attackCooldown = MinionKind == "EnchantedDagger" ? 0.22f : 0.65f;
                int bonus = 0;
                if (target.HasMeta("whip_tagged"))
                    bonus = target.HasMeta("whip_tag_bonus") ? target.GetMeta("whip_tag_bonus").AsInt32() : 6;
                int damage = BaseDamage + bonus;
                if (MinionKind == "EnchantedDagger" && target.Health != null)
                {
                    // Blade Staff ignores 25 enemy defense (vanilla armorPenetration = 25).
                    int ignored = Math.Min(25, Math.Max(0, target.Health.Defense));
                    damage += (int)Math.Ceiling(ignored * 0.5f);
                }
                target.TakeDamage(damage, toTarget.Normalized(),
                    3.5f + (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) ? OwnerPlayer.MinionKnockbackBonus : 0f),
                    DamageType.Summon);

                // Dark Harvest (ScytheWhip item 4680): tagged minion hits spawn vanilla Projectile
                // 916 black lightning with 3 pierce and 50 armor penetration (15 tag damage).
                if (target.HasMeta("scythe_whip_tagged") &&
                    GetTree()?.CurrentScene is Main main)
                {
                    int lashDamage = Mathf.Max(1, Mathf.RoundToInt(15f *
                        (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
                            ? OwnerPlayer.SummonDamageMultiplier
                            : 1f)));
                    Vector3 lashPos = target.GlobalPosition + Vector3.Up * 1.1f;
                    var lash = new MagicProjectile
                    {
                        Name = "DarkHarvestLightning",
                        OwnerPlayer = OwnerPlayer,
                        Velocity = Vector3.Up * 1.5f,
                        Damage = lashDamage,
                        PierceRemaining = 3,
                        Kind = DamageType.Summon,
                        BoltColor = new Color(0.62f, 0.25f, 0.5f),
                        SpriteName = "Projectile_916",
                        SpriteFrames = 6,
                        SpritePixelWorldSize = 0.032f,
                        SpriteFps = 12f,
                        HomingRange = 12.5f,
                        HomingSpeed = 18.75f,
                        HomingTurn = 0.2f,
                        ArmorPenetration = 50,
                        LifeSeconds = 0.6f,
                        CollisionRadius = 0.5f,
                    };
                    main.AddChild(lash);
                    lash.GlobalPosition = lashPos;
                }
            }
        }
        else
        {
            float angle = _orbitClock * 1.8f + SlotIndex * 2.1f;
            Vector3 desired = OwnerPlayer.GlobalPosition + new Vector3(Mathf.Cos(angle) * 1.6f, 1.0f + Mathf.Sin(_orbitClock * 3f) * 0.22f, Mathf.Sin(angle) * 1.6f);
            GlobalPosition = GlobalPosition.Lerp(desired, dt * 6f);
        }
    }

    private void UpdateXenoMinion(float dt)
    {
        if (_xenoFireCooldown > 0f) _xenoFireCooldown -= dt;
        float angle = _orbitClock * 1.5f + SlotIndex * 2.1f;
        Vector3 desired = OwnerPlayer.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * 2.3f,
            1.85f + Mathf.Sin(_orbitClock * 3f) * 0.22f,
            Mathf.Sin(angle) * 2.3f);
        GlobalPosition = GlobalPosition.Lerp(desired, dt * 5f);

        Entity? target = FindNearestHostile(16f);
        if (target == null || _xenoFireCooldown > 0f) return;
        if (GetTree()?.CurrentScene is not Main main) return;
        _xenoFireCooldown = 45f / 60f; // vanilla AI_062 type 423: num46 = 45 ticks
        Vector3 origin = GlobalPosition;
        Vector3 dir = target.GlobalPosition + Vector3.Up * 0.7f - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        int bonus = 0;
        if (target.HasMeta("whip_tagged"))
            bonus = target.HasMeta("whip_tag_bonus") ? target.GetMeta("whip_tag_bonus").AsInt32() : 6;
        var shot = new MagicProjectile
        {
            Name = "XenoMinionLaser",
            OwnerPlayer = OwnerPlayer,
            Position = origin,
            Velocity = dir * 7.5f, // vanilla Projectile 433 speed 4 px/tick
            Damage = BaseDamage + bonus,
            PierceRemaining = 1,
            BoltColor = new Color(0.62f, 1f, 0.46f),
            Kind = DamageType.Summon,
            SpriteName = "Projectile_433",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.05f,
            SpriteFps = 8f,
            LifeSeconds = 3.0f,
            CollisionRadius = 0.45f,
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        XenoShotCount++;
    }

    private Entity? FindNearestHostile(float maxRange)
    {
        var tree = GetTree();
        if (tree == null) return null;
        Entity? best = null;
        float bestDist = maxRange;

        foreach (string grp in new[] { "boss", "enemy" })
        {
            foreach (var node in tree.GetNodesInGroup(grp))
            {
                if (node is Entity e && GodotObject.IsInstanceValid(e) && !e.IsDead)
                {
                    float d = e.GlobalPosition.DistanceTo(OwnerPlayer.GlobalPosition);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = e;
                    }
                }
            }
        }
        return best;
    }
}
