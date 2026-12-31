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
    /// <summary>Spider Staff cycles Projectiles 390/391/392 via 0..2 variant.</summary>
    public int SpriteVariant { get; set; }
    public string ActiveSpriteName { get; private set; } = string.Empty;
    public int XenoShotCount { get; private set; }
    public int HitsDealt { get; private set; }
    public int RangedShotsFired { get; private set; }
    public int DashCount { get; private set; }
    public int TeleportToOwnerCount { get; private set; }
    public int WhipTagBonusApplied { get; private set; }
    public int WhipTagCritProcs { get; private set; }
    public string LastAiAction { get; private set; } = string.Empty;
    public string AiProfile => MinionKind switch
    {
        "Imp" => "RangedFireball",
        "Hornet" => "RangedStinger",
        "Pygmy" => "RangedSpear",
        "MiniTwin" => "RangedLaser",
        "Xeno" => "RangedHomingLaser",
        "Raven" => "SwoopMelee",
        "Terraprisma" => "DashMelee",
        "Sharknado" => "VortexMelee",
        "EnchantedDagger" => "FastStab",
        "Pirate" => "CutlassMelee",
        "Spider" => "VenomChase",
        "Flinx" => "BounceMelee",
        "DeadlySphere" => "ChargeMelee",
        _ => "HopMelee",
    };
    /// <summary>Last Hornet stinger interval in ticks: 90 normally, 70 with Hive Pack strongBees.</summary>
    public int LastRangedCooldownTicks { get; private set; }
    public string CurrentTargetTypeId { get; private set; } = string.Empty;
    public int LastAttackDamage { get; private set; }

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
        if (MinionKind == "Hornet")
        {
            // Vanilla Hornet Staff (item 2364) summons Projectile 373 (44x114 sheet,
            // 3 frames of 44x38) which fires Projectile 374 stingers via AI_062.
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_373", 3);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_373";
                AddChild(new Hd2dSprite
                {
                    Name = "HornetMinionSprite",
                    SpriteName = "Projectile_373",
                    TotalFrames = 3,
                    SheetColumns = 1,
                    SheetRows = 3,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 3,
                    AnimationFps = 15f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "Spider")
        {
            // Vanilla Spider Staff (item 2551) cycles Projectiles 390/391/392, each an
            // 11-frame 30/32/28 x 34/34/32 sheet.
            string spiderSprite = $"Projectile_{390 + Mathf.PosMod(SpriteVariant, 3)}";
            var frames = Hd2dSprite.GetOrBuildSheet(spiderSprite, 11);
            if (frames.Length > 0)
            {
                ActiveSpriteName = spiderSprite;
                AddChild(new Hd2dSprite
                {
                    Name = "SpiderMinionSprite",
                    SpriteName = spiderSprite,
                    TotalFrames = 11,
                    SheetColumns = 1,
                    SheetRows = 11,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 11,
                    AnimationFps = 12f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "Flinx")
        {
            // Flinx Staff (item 5069) summons Projectile 951 (12-frame 42x42 sheet).
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_951", 12);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_951";
                AddChild(new Hd2dSprite
                {
                    Name = "FlinxMinionSprite",
                    SpriteName = "Projectile_951",
                    TotalFrames = 12,
                    SheetColumns = 1,
                    SheetRows = 12,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 12,
                    AnimationFps = 14f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "DeadlySphere")
        {
            // Deadly Sphere Staff (item 3249) summons Projectile 533 (21-frame 48x48 sheet).
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_533", 21);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_533";
                AddChild(new Hd2dSprite
                {
                    Name = "DeadlySphereMinionSprite",
                    SpriteName = "Projectile_533",
                    TotalFrames = 21,
                    SheetColumns = 1,
                    SheetRows = 21,
                    IdleFrame = 4,
                    WalkStartFrame = 0,
                    WalkFrameCount = 21,
                    AnimationFps = 18f,
                    PixelWorldSize = 0.03f,
                    BottomOffsetY = -frames[0].Height * 0.03f * 0.5f,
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
        // Avoid getting left behind after teleports / long falls (vanilla minion catch-up).
        if (OwnerPlayer.GlobalPosition.DistanceTo(GlobalPosition) > 24f)
        {
            Vector3 catchup = OwnerPlayer.GlobalPosition + Vector3.Up * 1.4f;
            catchup.X += Mathf.Cos(SlotIndex * 2.1f) * 1.8f;
            catchup.Z += Mathf.Sin(SlotIndex * 2.1f) * 1.8f;
            GlobalPosition = catchup;
            TeleportToOwnerCount++;
            LastAiAction = "TeleportToOwner";
        }

        float searchRange = MinionKind switch
        {
            // Deadly Sphere (Projectile 533 aiStyle 66): 2000 px target scan.
            "DeadlySphere" => 2000f * 0.03125f,
            // Spider (390-392 AI_026): 800 px + 40 px per minion slot.
            "Spider" => (800f + 40f * Mathf.Max(0, SlotIndex)) * 0.03125f,
            // Flinx (951 AI_067): num2 = 800 px.
            "Flinx" => 800f * 0.03125f,
            _ => 16f,
        };
        Entity? target = FindNearestHostile(searchRange);
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;
        if (target == null)
        {
            OrbitOwner(dt);
            return;
        }

        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.6f;
        switch (MinionKind)
        {
            case "Imp":
                UpdateRangedMinion(dt, target, targetCenter, 4.2f, 1.8f, 0.75f, "ImpFireball",
                    new Color(1f, 0.42f, 0.12f), 14f, 0.45f, 7.5f);
                break;
            case "Hornet":
                UpdateHornetMinion(dt, target, targetCenter);
                break;
            case "Pygmy":
                UpdateRangedMinion(dt, target, targetCenter, 5.0f, 1.4f, 0.90f, "PygmySpear",
                    new Color(0.55f, 0.95f, 0.35f), 16f, 0.40f, 5.20f);
                break;
            case "MiniTwin":
                UpdateOrbitLaserMinion(dt, target, targetCenter);
                break;
            case "Terraprisma":
                UpdateDashMinion(dt, target, targetCenter);
                break;
            case "Sharknado":
                UpdateVortexMinion(dt, target, targetCenter);
                break;
            case "Raven":
                UpdateSwoopMinion(dt, target, targetCenter);
                break;
            case "Spider":
                UpdateSpiderMinion(dt, target, targetCenter);
                break;
            case "Flinx":
                UpdateFlinxMinion(dt, target, targetCenter);
                break;
            case "DeadlySphere":
                UpdateDeadlySphereMinion(dt, target, targetCenter);
                break;
            default:
                UpdateMeleeMinion(dt, target, targetCenter);
                break;
        }
    }

    private void UpdateSpiderMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla AI_026 Projectiles 390-392: fast ground spider chases up to 800 px,
        // jumps at targets, shares 15-tick static NPC immunity and applies Venom 2-4s.
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        if (dist > 1.0f)
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist, 12.2f * dt);
        if (dist <= 1.9f && _attackCooldown <= 0f)
        {
            _attackCooldown = 15f / 60f;
            LastAiAction = "SpiderLunge";
            if (WeaponHitImmunity.AllowStatic(target.GetInstanceId(), "Minion_Spider", 15f / 60f))
            {
                if (DealMinionHit(target, toTarget.Normalized(), BaseDamage, 0.01f, out _))
                    target.ApplyEntityDebuff("Venom", GD.RandRange(2, 4));
            }
        }
    }

    private void UpdateFlinxMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla AI_067 type 951: ground/air flinx chases at 5.5 px/tick, bounces on hit,
        // shares 10-tick static NPC immunity (usesIDStaticNPCImmunity idStaticNPCHitCooldown 10).
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        if (dist > 0.85f)
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist, 10.3125f * dt);
        if (dist <= 1.6f && _attackCooldown <= 0f)
        {
            _attackCooldown = 10f / 60f;
            LastAiAction = "FlinxBounce";
            if (WeaponHitImmunity.AllowStatic(target.GetInstanceId(), "Projectile_951", 10f / 60f))
                DealMinionHit(target, toTarget.Normalized(), BaseDamage, 0.01f, out _);
        }
    }

    private void UpdateDeadlySphereMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla aiStyle 66 type 533: tracks targets within 1500 px, charges at 12 px/tick
        // and damages with 12-tick local NPC immunity.
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        if (dist > 1.1f)
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist, 22.5f * dt);
        if (dist <= 1.9f && _attackCooldown <= 0f)
        {
            _attackCooldown = 12f / 60f;
            DashCount++;
            LastAiAction = "DeadlySphereCharge";
            DealMinionHit(target, toTarget.Normalized(), BaseDamage, 12f / 60f, out _);
        }
    }

    private void OrbitOwner(float dt)
    {
        float radius = MinionKind switch
        {
            "Sharknado" => 2.5f,
            "DeadlySphere" => 2.4f,
            "Raven" => 2.2f,
            "Imp" or "Hornet" or "Pygmy" or "Flinx" => 2.0f,
            "Spider" => 1.8f,
            "Terraprisma" => 1.9f,
            _ => 1.6f,
        };
        float speed = MinionKind == "Imp" || MinionKind == "Hornet" ||
            MinionKind == "Pygmy" || MinionKind == "MiniTwin" ? 1.2f : 1.8f;
        float angle = _orbitClock * speed + SlotIndex * 2.1f;
        Vector3 desired = OwnerPlayer.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * radius,
            1.0f + Mathf.Sin(_orbitClock * 3f) * 0.22f,
            Mathf.Sin(angle) * radius);
        GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp(dt * 6f, 0f, 1f));
    }

    private void UpdateMeleeMinion(float dt, Entity target, Vector3 targetCenter)
    {
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        float moveSpeed = MinionKind switch
        {
            "EnchantedDagger" => 11f,
            "Pirate" => 8.5f,
            "BabySlime" => 6.0f,
            _ => 9.5f,
        };
        if (dist > 1.0f)
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist, moveSpeed * dt);
        float attackRange = MinionKind == "EnchantedDagger" ? 1.9f : 1.6f;
        float cooldown = MinionKind switch
        {
            "EnchantedDagger" => 0.22f,
            "Pirate" => 0.55f,
            "BabySlime" => 0.70f,
            _ => 0.65f,
        };
        if (dist <= attackRange && _attackCooldown <= 0f)
        {
            _attackCooldown = cooldown;
            LastAiAction = MinionKind switch
            {
                "EnchantedDagger" => "BladeStaffStab",
                "Pirate" => "PirateCutlass",
                "BabySlime" => "BabySlimeHop",
                _ => "MeleeHit",
            };
            int armorPenetration = MinionKind == "EnchantedDagger" ? 25 : 0;
            DealMinionHit(target, toTarget.Normalized(), BaseDamage, cooldown, out _,
                armorPenetration);
        }
    }

    private void UpdateSwoopMinion(float dt, Entity target, Vector3 targetCenter)
    {
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        if (dist > 0.8f)
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist, 12.5f * dt);
        if (dist <= 1.8f && _attackCooldown <= 0f)
        {
            _attackCooldown = 0.36f;
            LastAiAction = "RavenSwoop";
            DealMinionHit(target, toTarget.Normalized(), BaseDamage, 0.36f, out _);
        }
    }

    private void UpdateDashMinion(float dt, Entity target, Vector3 targetCenter)
    {
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        if (dist > 0.8f)
        {
            float dashSpeed = 14.5f;
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist, dashSpeed * dt);
            if (_attackCooldown <= 0f && dist > 2.5f)
            {
                DashCount++;
                LastAiAction = "TerraprismaDash";
            }
        }
        if (dist <= 2.0f && _attackCooldown <= 0f)
        {
            _attackCooldown = 0.20f;
            LastAiAction = "TerraprismaSlash";
            DealMinionHit(target, toTarget.Normalized(), BaseDamage, 0.20f, out _);
        }
    }

    private void UpdateVortexMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Tempest Staff Sharknado slowly tracks the target and shreds nearby enemies.
        Vector3 toTarget = targetCenter - GlobalPosition;
        toTarget.Y = 0f;
        float dist = toTarget.Length();
        if (dist > 3.0f)
            GlobalPosition += toTarget.Normalized() * Mathf.Min(dist - 3.0f, 4.2f * dt);
        if (GetChildCount() > 0 && GetChild(0) is Node3D visual)
            visual.Rotation = new Vector3(0f, _orbitClock * 9f, 0f);
        if (dist <= 2.6f && _attackCooldown <= 0f)
        {
            _attackCooldown = 0.20f;
            LastAiAction = "SharknadoSpin";
            DealMinionHit(target, toTarget.LengthSquared() > 0.001f ? toTarget.Normalized() : Vector3.Forward,
                BaseDamage, 0.20f, out _);
        }
    }

    private void UpdateRangedMinion(float dt, Entity target, Vector3 targetCenter,
        float preferredRange, float hoverHeight, float cooldown, string action,
        Color color, float speed, float radius, float damageScale)
    {
        Vector3 fromTarget = GlobalPosition - targetCenter;
        fromTarget.Y = 0f;
        if (fromTarget.LengthSquared() < 0.001f)
            fromTarget = Vector3.Back;
        Vector3 desired = target.GlobalPosition + fromTarget.Normalized() * preferredRange +
            Vector3.Up * hoverHeight;
        GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp(dt * 5f, 0f, 1f));
        if (_attackCooldown > 0f) return;
        _attackCooldown = cooldown;
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 origin = GlobalPosition;
        Vector3 dir = targetCenter - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        (string sprite, int frames, float pixel) = MinionKind switch
        {
            "Imp" => ("Projectile_376", 1, 0.045f),      // ImpFireball
            "Pygmy" => ("Projectile_195", 1, 0.035f),    // PygmySpear
            _ => ("", 1, 0.03125f),
        };
        var shot = new MagicProjectile
        {
            Name = MinionKind + "MinionShot",
            OwnerPlayer = OwnerPlayer,
            Velocity = dir * speed,
            Damage = Mathf.Max(1, Mathf.RoundToInt(BaseDamage * damageScale)),
            ApplyDamageVariance = true,
            PierceRemaining = 1,
            BoltColor = color,
            Kind = DamageType.Summon,
            LifeSeconds = 2.4f,
            CollisionRadius = radius,
            UsesStaticNPCImmunity = true,
            ImmunityKey = "Minion_" + MinionKind,
            StaticHitCooldownSeconds = 0.25f,
            SourceItemId = "Minion_" + MinionKind,
            SpriteName = sprite,
            SpriteFrames = frames,
            SpritePixelWorldSize = pixel,
            SpriteFps = 8f,
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        RangedShotsFired++;
        LastAiAction = action;
    }

    private void UpdateHornetMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla AI_062 Projectile 373: hovers near owner, fires Projectile 374 at the
        // nearest target using damage/knockback, 10 px/tick speed, timeLeft 300, normal
        // AI_001 gravity 0.1 after 15 updates, Poisoned 4-6s on hit. Firing interval is
        // 90 ticks, reduced to 70 ticks by Hive Pack strongBees (Projectile.cs 56236).
        Vector3 fromTarget = GlobalPosition - targetCenter;
        fromTarget.Y = 0f;
        if (fromTarget.LengthSquared() < 0.001f)
            fromTarget = Vector3.Back;
        Vector3 desired = target.GlobalPosition + fromTarget.Normalized() * 4.6f +
            Vector3.Up * 1.8f;
        GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp(dt * 5f, 0f, 1f));
        if (_attackCooldown > 0f) return;
        bool strongBees = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            OwnerPlayer.StrongBeesActive;
        int cooldownTicks = strongBees ? 70 : 90;
        _attackCooldown = cooldownTicks / 60f;
        LastRangedCooldownTicks = cooldownTicks;
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 origin = GlobalPosition;
        Vector3 dir = targetCenter - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        float knockback = 2f + (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.MinionKnockbackBonus : 0f);
        CreateHornetStinger(main, OwnerPlayer, origin, dir, BaseDamage, knockback);
        RangedShotsFired++;
        LastAiAction = "HornetSting";
    }

    internal static MagicProjectile CreateHornetStinger(Main main, Player? owner,
        Vector3 origin, Vector3 direction, int damage, float knockback)
    {
        const float pxWorld = 0.5f / 16f;
        float poisonSeconds = GD.RandRange(4, 6); // vanilla 60 * Next(4,7) ticks
        var shot = new MagicProjectile
        {
            Name = "HornetMinionShot",
            OwnerPlayer = owner,
            Velocity = direction.Normalized() * (10f * pxWorld * 60f),
            Damage = damage,
            ApplyDamageVariance = true,
            PierceRemaining = 1,
            Knockback = knockback,
            BoltColor = new Color(1f, 0.85f, 0.25f),
            Kind = DamageType.Summon,
            SpriteName = "Projectile_374",
            SpriteFrames = 1,
            SpritePixelWorldSize = pxWorld,
            SpriteFps = 8f,
            LifeSeconds = 300f / 60f,
            CollisionRadius = 0.35f,
            GravityScale = 0.1f * pxWorld * 3600f / 9.8f,
            GravityDelaySeconds = 15f / 60f,
            MaxFallSpeed = 16f * pxWorld * 60f,
            HitBuffId = "Poisoned",
            HitBuffSeconds = poisonSeconds,
            DieOnTerrain = true,
            SourceItemId = "Minion_Hornet",
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        return shot;
    }

    private void UpdateOrbitLaserMinion(float dt, Entity target, Vector3 targetCenter)
    {
        float angle = _orbitClock * 1.8f + SlotIndex * 2.1f;
        Vector3 desired = OwnerPlayer.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * 2.2f, 1.8f + Mathf.Sin(_orbitClock * 3f) * 0.2f, Mathf.Sin(angle) * 2.2f);
        GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp(dt * 6f, 0f, 1f));
        if (_attackCooldown > 0f) return;
        _attackCooldown = 1.10f;
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 origin = GlobalPosition;
        Vector3 dir = targetCenter - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        var shot = new MagicProjectile
        {
            Name = "MiniTwinLaser",
            OwnerPlayer = OwnerPlayer,
            Velocity = dir.Normalized() * 19f,
            Damage = Mathf.Max(1, Mathf.RoundToInt(BaseDamage * 0.75f)),
            ApplyDamageVariance = true,
            PierceRemaining = 1,
            BoltColor = new Color(0.72f, 0.86f, 1f),
            Kind = DamageType.Summon,
            SpriteName = "Projectile_389", // MiniRetinaLaser
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.035f,
            LifeSeconds = 2.0f,
            CollisionRadius = 0.35f,
            SourceItemId = "MiniTwinLaser",
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        RangedShotsFired++;
        LastAiAction = "MiniTwinLaser";
    }

    private bool DealMinionHit(Entity target, Vector3 direction, int baseDamage, float localCooldown,
        out int tagBonus, int armorPenetration = 0)
    {
        tagBonus = 0;
        bool hitLanded = false;
        bool crit = false;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            tagBonus = OwnerPlayer.ReadWhipTagBonusForMinion(target, out crit);
        else
        {
            tagBonus = ReadLegacyWhipTagBonus(target, out int legacyCrit);
            crit = legacyCrit > 0 && GD.Randf() * 100f < legacyCrit;
        }
        int damage = baseDamage + tagBonus;
        WhipTagBonusApplied = tagBonus;
        LastAttackDamage = damage;
        if (WeaponHitImmunity.AllowLocal(target.GetInstanceId(), GetInstanceId(), localCooldown))
        {
            if (crit) WhipTagCritProcs++;
            target.ReceiveDamage(damage, direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector3.Forward,
                3.5f + (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) ? OwnerPlayer.MinionKnockbackBonus : 0f),
                DamageType.Summon, playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true, armorPenetration: armorPenetration);
            HitsDealt++;
            hitLanded = true;
        }
        // Dark Harvest (ScytheWhip): minion hits on a Dark Harvest-tagged target proc
        // vanilla Projectile 916 black lightning (15 tag damage, 3 pierce, 50 armor penetration).
        if (HasActiveTag(target, "scythe_whip_tagged") && GetTree()?.CurrentScene is Main main)
        {
            int lashDamage = Mathf.Max(1, Mathf.RoundToInt(15f *
                (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
                    ? OwnerPlayer.SummonDamageMultiplier : 1f)));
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
                UsesStaticNPCImmunity = true,
                ImmunityKey = "DarkHarvestLash",
                StaticHitCooldownSeconds = 0.25f,
            };
            main.AddChild(lash);
            lash.GlobalPosition = lashPos;
        }
        return hitLanded;
    }

    private static bool HasActiveTag(Entity target, string metaKey)
    {
        if (!target.HasMeta(metaKey) || !target.GetMeta(metaKey).AsBool()) return false;
        if (target.HasMeta("whip_tag_expire"))
        {
            double expire = target.GetMeta("whip_tag_expire").AsDouble();
            if (Time.GetTicksMsec() * 0.001 > expire)
            {
                target.SetMeta(metaKey, false);
                return false;
            }
        }
        return true;
    }

    private static int ReadLegacyWhipTagBonus(Entity target, out int critChance)
    {
        critChance = 0;
        if (!HasActiveTag(target, "whip_tagged")) return 0;
        if (target.HasMeta("whip_tag_crit"))
            critChance = target.GetMeta("whip_tag_crit").AsInt32();
        return target.HasMeta("whip_tag_bonus") ? target.GetMeta("whip_tag_bonus").AsInt32() : 6;
    }

    private void UpdateXenoMinion(float dt)
    {
        if (_xenoFireCooldown > 0f) _xenoFireCooldown -= dt;
        float angle = _orbitClock * 1.5f + SlotIndex * 2.1f;
        Vector3 desired = OwnerPlayer.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * 2.3f,
            1.85f + Mathf.Sin(_orbitClock * 3f) * 0.22f,
            Mathf.Sin(angle) * 2.3f);
        GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp(dt * 5f, 0f, 1f));

        Entity? target = FindNearestHostile(16f);
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;
        if (target == null || _xenoFireCooldown > 0f) return;
        if (GetTree()?.CurrentScene is not Main main) return;
        _xenoFireCooldown = 45f / 60f; // vanilla AI_062 type 423: num46 = 45 ticks
        Vector3 origin = GlobalPosition;
        Vector3 dir = target.GlobalPosition + Vector3.Up * 0.7f - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        int bonus = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.ReadWhipTagBonusForMinion(target, out _)
            : ReadLegacyWhipTagBonus(target, out _);
        var shot = new MagicProjectile
        {
            Name = "XenoMinionLaser",
            OwnerPlayer = OwnerPlayer,
            Position = origin,
            Velocity = dir * 7.5f, // vanilla Projectile 433 speed 4 px/tick
            Damage = BaseDamage + bonus,
            ApplyDamageVariance = true,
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
        RangedShotsFired++;
        LastAiAction = "XenoLaser";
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
