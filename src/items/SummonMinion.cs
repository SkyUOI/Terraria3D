using System;
using System.Collections.Generic;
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
    /// <summary>Vanilla minionSlots consumed by this summon (Desert Tiger equals its gem count).</summary>
    public int MinionSlotCost { get; set; } = 1;
    public int StormTigerStacks { get; private set; } = 1;
    public int StormTigerRank => StormTigerStacks >= 7 ? 3 : StormTigerStacks >= 4 ? 2 : 1;
    public string StormTigerRankSpriteName => StormTigerRank switch
    {
        3 => "Projectile_835",
        2 => "Projectile_834",
        _ => "Projectile_833",
    };
    public int StormTigerScaledDamage => Mathf.Max(1,
        (int)(BaseDamage * (1f + Mathf.Max(0, StormTigerStacks - 1) * 0.4f)));
    public int StormTigerPounceDamage => Mathf.Max(1,
        (int)(BaseDamage * (1.5f + Mathf.Max(0, StormTigerStacks - 1) * 0.4f)));
    public int StormTigerPounceIntervalTicks => StormTigerRank switch
    {
        3 => 240,
        2 => 300,
        _ => 360,
    };
    public float StormTigerPounceCooldown => _tigerPounceCooldown;
    public int StormTigerPounceCount { get; private set; }
    public void SetStormTigerPounceCooldownForTest(float seconds) => _tigerPounceCooldown = seconds;
    public int AbigailStacks { get; private set; } = 1;
    public int AbigailScaledDamage
    {
        get
        {
            float perGem = GetTree()?.CurrentScene is Main main && main.IsHardmode ? 1.3f : 0.55f;
            return Mathf.Max(1, (int)(BaseDamage *
                (1f + Mathf.Max(0, AbigailStacks - 1) * perGem)));
        }
    }
    public void AddAbigailStack(int newCastDamage)
    {
        if (MinionKind != "Abigail") return;
        AbigailStacks++;
        MinionSlotCost = AbigailStacks;
        if (newCastDamage > BaseDamage)
            BaseDamage = Mathf.Max(1, newCastDamage);
    }
    public string ActiveSpriteName { get; private set; } = string.Empty;
    public int XenoShotCount { get; private set; }
    public int HitsDealt { get; private set; }
    public int RangedShotsFired { get; private set; }
    public int DashCount { get; private set; }
    public int TeleportToOwnerCount { get; private set; }
    public int WhipTagBonusApplied { get; private set; }
    public int WhipTagCritProcs { get; private set; }
    public string LastAiAction { get; private set; } = string.Empty;
    public int StardustCellCounterShotsFired { get; private set; }
    public float StardustCellCounterCooldown => _stardustCounterCooldown;
    /// <summary>Test hook for the vanilla 1/2 Player.OnHit counter-shot roll: 0 procs, 1 fails, -1 random.</summary>
    public int StardustCellCounterRollForTest { get; set; } = -1;
    public void ResetStardustCooldownsForTest()
    {
        _stardustCounterCooldown = 0f;
        _stardustDashCooldown = 0f;
        _attackCooldown = 0f;
    }
    public Vector3 GetStardustDragonSegmentPositionForTest(int index) =>
        index >= 0 && index < _dragonSegments.Count ? _dragonSegments[index].Position : Vector3.Zero;
    public int StardustDragonSegmentCount => _dragonSegments.Count;
    public float StardustDragonScale =>
        1f + Mathf.Min(50f, Mathf.Max(0, _dragonSegments.Count - 1)) * 0.01f;
    public int StardustDragonScaledDamage => Mathf.Max(1, (int)(BaseDamage *
        (1f + Mathf.Min(50f, (StardustDragonScale - 1f) * 100f) * 0.23f)));
    public string AiProfile => MinionKind switch
    {
        "Imp" => "RangedFireball",
        "Hornet" => "RangedStinger",
        "Pygmy" => "RangedSpear",
        "MiniTwin" => "RangedLaser",
        "Retanimini" => "RetinaLaser",
        "Spazmamini" => "SpazmaCharge",
        "SanguineBat" => "BatOfLightSwoop",
        "Xeno" => "RangedHomingLaser",
        "Raven" => "SwoopMelee",
        "Terraprisma" => "DashMelee",
        "Sharknado" => "VortexMelee",
        "EnchantedDagger" => "FastStab",
        "Pirate" => "CutlassMelee",
        "Spider" => "VenomChase",
        "Flinx" => "BounceMelee",
        "DeadlySphere" => "ChargeMelee",
        "StardustCell" => "RangedDashCell",
        "StardustDragon" => "ChainDragon",
        "Finch" => "BirdPeck",
        "VampireFrog" => "FrogLeap",
        "DesertTiger" => "TigerPounce",
        "Abigail" => "AbigailChaseAttack",
        "MushroomBoi" => "MushroomBoiLeapExplode",
        "ClayPot" => "ClayPotBuddyAttack",
        "ForbiddenMinion" => "ForbiddenRuinBarrage",
        _ => "HopMelee",
    };
    /// <summary>Last Hornet stinger interval in ticks: 90 normally, 70 with Hive Pack strongBees.</summary>
    public int LastRangedCooldownTicks { get; private set; }
    public string CurrentTargetTypeId { get; private set; } = string.Empty;
    public int LastAttackDamage { get; private set; }

    private float _attackCooldown;
    private float _orbitClock;
    private float _xenoFireCooldown;
    private float _stardustCounterCooldown;
    private float _stardustDashCooldown;
    private float _stardustDashTimer;
    private float _stardustDashDuration;
    private Vector3 _stardustDashFrom;
    private Vector3 _stardustDashTarget;
    private sealed class DragonSegment
    {
        public Hd2dSprite? Sprite;
        public Vector3 Position;
    }
    private readonly List<DragonSegment> _dragonSegments = new();
    private Vector3 _dragonVelocity;
    private int _dragonSpriteSerial;
    private const int MaxStardustDragonSegments = 100;
    private float _tigerPounceCooldown;
    private readonly List<Hd2dSprite> _tigerRankSprites = new();
    private float _abigailAttackTimer;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("summon_minion");

        if (IsClassicStaffMinion)
        {
            BuildClassicStaffVisual();
            return;
        }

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
        if (MinionKind == "Finch")
        {
            // Vanilla BabyBirdStaff (item 4281) summons Projectile 759
            // (projFrames 5, 30x24 per frame vertical sheet).
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_759", 5);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_759";
                AddChild(new Hd2dSprite
                {
                    Name = "FinchMinionSprite",
                    SpriteName = "Projectile_759",
                    TotalFrames = 5,
                    SheetColumns = 1,
                    SheetRows = 5,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 5,
                    AnimationFps = 10f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "VampireFrog")
        {
            // Vanilla VampireFrogStaff (item 4273) summons Projectile 758
            // (projFrames 24, 136x54 per frame vertical sheet).
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_758", 24);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_758";
                AddChild(new Hd2dSprite
                {
                    Name = "VampireFrogMinionSprite",
                    SpriteName = "Projectile_758",
                    TotalFrames = 24,
                    SheetColumns = 1,
                    SheetRows = 24,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 24,
                    AnimationFps = 12f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "DesertTiger")
        {
            BuildDesertTigerVisuals();
            return;
        }
        if (MinionKind == "Abigail")
        {
            // Vanilla Abigail's Flower (item 5114) summons Projectile 963:
            // Main.cs uses 4x13 grid frames and draws column 0 ghost frames (0..12).
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_963", 13, 4, 13, columnMajor: true);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_963";
                AddChild(new Hd2dSprite
                {
                    Name = "AbigailMinionSprite",
                    SpriteName = "Projectile_963",
                    TotalFrames = 13,
                    SheetColumns = 4,
                    SheetRows = 13,
                    ColumnMajorFrames = true,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 13,
                    AnimationFps = 10f,
                    PixelWorldSize = 0.03f,
                    BottomOffsetY = -frames[0].Height * 0.03f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "StardustCell")
        {
            // Vanilla Stardust Cell Staff (item 3474) summons Projectile 613
            // (projFrames 4, 24x26 per frame vertical sheet).
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_613", 4);
            if (frames.Length > 0)
            {
                ActiveSpriteName = "Projectile_613";
                AddChild(new Hd2dSprite
                {
                    Name = "StardustCellMinionSprite",
                    SpriteName = "Projectile_613",
                    TotalFrames = 4,
                    SheetColumns = 1,
                    SheetRows = 4,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 4,
                    AnimationFps = 10f,
                    PixelWorldSize = 0.035f,
                    BottomOffsetY = -frames[0].Height * 0.035f * 0.5f,
                    AlwaysAnimate = true,
                });
                return;
            }
        }
        if (MinionKind == "StardustDragon")
        {
            BuildStardustDragon();
            return;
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
        if (IsClassicStaffMinion)
        {
            AdvanceClassicStaffPhysics(delta);
            return;
        }
        _orbitClock += dt;
        if (_attackCooldown > 0f) _attackCooldown -= dt;
        if (_stardustCounterCooldown > 0f) _stardustCounterCooldown -= dt;
        if (_stardustDashCooldown > 0f) _stardustDashCooldown -= dt;
        if (_tigerPounceCooldown > 0f) _tigerPounceCooldown -= dt;
        if (_abigailAttackTimer > 0f)
            _abigailAttackTimer = Mathf.Max(0f, _abigailAttackTimer - dt);

        if (MinionKind == "StardustDragon")
        {
            UpdateStardustDragon(dt);
            return;
        }
        if (MinionKind == "Xeno")
        {
            UpdateXenoMinion(dt);
            return;
        }
        // Avoid getting left behind after teleports / long falls (vanilla minion catch-up).
        float catchupRange = MinionKind is "StardustCell" or "Finch" or "VampireFrog" or "DesertTiger" or "Abigail"
            ? 62.5f : 24f;
        if (OwnerPlayer.GlobalPosition.DistanceTo(GlobalPosition) > catchupRange)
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
            // Stardust Cell (613 AI_062) and Abigail (963 AI_062): 2000 px scan from owner.
            "StardustCell" or "Abigail" => 2000f * 0.03125f,
            // Finch (759 AI_158), Vampire Frog (758 AI_067), Desert Tiger (833-835 AI_067): 800 px.
            "Finch" or "VampireFrog" or "DesertTiger" => 800f * 0.03125f,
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
            case "StardustCell":
                UpdateStardustCellMinion(dt, target, targetCenter);
                break;
            case "Finch":
                UpdateFinchMinion(dt, target, targetCenter);
                break;
            case "VampireFrog":
                UpdateVampireFrogMinion(dt, target, targetCenter);
                break;
            case "DesertTiger":
                UpdateDesertTigerMinion(dt, target, targetCenter);
                break;
            case "Abigail":
                UpdateAbigailMinion(dt, target, targetCenter);
                break;
            default:
                UpdateMeleeMinion(dt, target, targetCenter);
                break;
        }
    }

    private void UpdateAbigailMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla Projectile 963 AI_062:
        // - damage = highest cast damage * (1 + (gems-1) * 0.55 classic / 1.3 hardmode)
        // - far speed 6 + 1.4*(gems-1) px/tick; near speed 4 + 1.4*(gems-1) px/tick
        // - <=50px enters attack state for max(5, 40 - 4*(gems-1)) ticks, velocity *= num5
        // - contact damage uses 20-tick local NPC immunity.
        const float pxWorld = 0.5f / 16f;
        float extra = Mathf.Max(0, AbigailStacks - 1);
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        Vector3 dir = dist > 0.0001f ? toTarget / dist : Vector3.Forward;
        float attackTrigger = 50f * pxWorld;
        if (_abigailAttackTimer <= 0f)
        {
            if (dist <= attackTrigger)
            {
                _abigailAttackTimer = Mathf.Max(5, 40 - extra * 4) / 60f;
                LastAiAction = "AbigailAttack";
            }
            else
            {
                float speedPx = (dist > 200f * pxWorld ? 6f : 4f) + extra * 1.4f;
                float moveSpeed = speedPx * pxWorld * 60f;
                GlobalPosition += dir * Mathf.Min(Mathf.Max(0f, dist - 1.0f), moveSpeed * dt);
            }
        }
        if (dist <= 1.75f && _attackCooldown <= 0f)
        {
            _attackCooldown = 20f / 60f;
            LastAiAction = "AbigailHit";
            DealMinionHit(target, dir, AbigailScaledDamage, 20f / 60f, out _);
        }
    }

    private void UpdateFinchMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla AI_158_BabyBird Projectile 759: 800 px owner-range target scan,
        // 6 px/tick approach, 8 px/tick near target, 15-tick local NPC immunity.
        const float pxWorld = 0.5f / 16f;
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        Vector3 dir = dist > 0.0001f ? toTarget / dist : Vector3.Forward;
        float speed = (dist > 150f * pxWorld ? 6f : 8f) * pxWorld * 60f;
        if (dist > 0.75f)
            GlobalPosition += dir * Mathf.Min(dist - 0.65f, speed * dt);
        if (dist <= 1.4f && _attackCooldown <= 0f)
        {
            _attackCooldown = 15f / 60f;
            LastAiAction = "FinchPeck";
            DealMinionHit(target, dir, BaseDamage, 15f / 60f, out _);
        }
    }

    private void UpdateVampireFrogMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla AI_067 flag2 Projectile 758: 800 px target scan, 6 px/tick chase,
        // static 10-tick NPC immunity (usesIDStaticNPCImmunity idStaticNPCHitCooldown 10).
        const float pxWorld = 0.5f / 16f;
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        Vector3 dir = dist > 0.0001f ? toTarget / dist : Vector3.Forward;
        float speed = 6f * pxWorld * 60f;
        if (dist > 0.85f)
            GlobalPosition += dir * Mathf.Min(dist - 0.75f, speed * dt);
        if (dist <= 1.6f && _attackCooldown <= 0f)
        {
            _attackCooldown = 10f / 60f;
            LastAiAction = "VampireFrogLeap";
            if (WeaponHitImmunity.AllowStatic(target.GetInstanceId(), "Projectile_758", 10f / 60f))
                DealMinionHit(target, dir, BaseDamage, 0.02f, out _);
        }
    }

    private void UpdateDesertTigerMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla Desert Tiger (Projectiles 833/834/835, AI_067 flag3):
        // - 800 px target scan; chase speed 8 px/tick; 10-tick local NPC immunity.
        // - Every 360/300/240 ticks (rank 1/2/3) pounces up to gems+1 targets in the
        //   1600x800 owner rectangle for 1.5 + 0.4*(gems-1) damage multiplier.
        const float pxWorld = 0.5f / 16f;
        if (_tigerPounceCooldown <= 0f)
        {
            if (TryDesertTigerPounce())
                _tigerPounceCooldown = StormTigerPounceIntervalTicks / 60f;
            else
                _tigerPounceCooldown = 10f / 60f;
            if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
            targetCenter = target.GlobalPosition + Vector3.Up * 0.6f;
        }
        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        Vector3 dir = dist > 0.0001f ? toTarget / dist : Vector3.Forward;
        float speed = 8f * pxWorld * 60f;
        if (dist > 1.1f)
            GlobalPosition += dir * Mathf.Min(dist - 1.0f, speed * dt);
        if (dist <= 1.8f && _attackCooldown <= 0f)
        {
            _attackCooldown = 10f / 60f;
            LastAiAction = "DesertTigerMaul";
            DealMinionHit(target, dir, StormTigerScaledDamage, 10f / 60f, out _);
        }
    }

    private bool TryDesertTigerPounce()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return false;
        const float pxWorld = 0.5f / 16f;
        var candidates = new List<Entity>();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(OwnerPlayer, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 delta = hostile.GlobalPosition - OwnerPlayer.GlobalPosition;
            if (Mathf.Abs(delta.X) > 800f * pxWorld || Mathf.Abs(delta.Z) > 800f * pxWorld ||
                Mathf.Abs(delta.Y) > 400f * pxWorld)
                continue;
            candidates.Add(hostile);
        }
        if (candidates.Count == 0) return false;
        Vector3 ownerPos = OwnerPlayer.GlobalPosition;
        candidates.Sort((a, b) => a.GlobalPosition.DistanceSquaredTo(ownerPos)
            .CompareTo(b.GlobalPosition.DistanceSquaredTo(ownerPos)));
        int maxTargets = Mathf.Min(candidates.Count, StormTigerStacks + 1);
        ulong pounceSource = GetInstanceId() ^ 0x9E3779B97F4A7C15UL;
        Entity finalTarget = candidates[0];
        for (int i = 0; i < maxTargets; i++)
        {
            Entity victim = candidates[i];
            Vector3 hitPos = victim.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 dir = hitPos - GlobalPosition;
            if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
            DealMinionHitCore(victim, dir, StormTigerPounceDamage, 0.2f, out _,
                pounceSource, 0);
            if (i == 0) finalTarget = victim;
        }
        GlobalPosition = finalTarget.GlobalPosition + Vector3.Up * 0.6f;
        StormTigerPounceCount++;
        LastAiAction = "DesertTigerPounce";
        return true;
    }

    private void BuildDesertTigerVisuals()
    {
        _tigerRankSprites.Clear();
        (string spriteName, int frames, float pixel)[] specs =
        [
            ("Projectile_833", 10, 0.034f),
            ("Projectile_834", 12, 0.034f),
            ("Projectile_835", 12, 0.034f),
        ];
        foreach (var spec in specs)
        {
            var frames = Hd2dSprite.GetOrBuildSheet(spec.spriteName, spec.frames);
            Hd2dSprite? sprite = null;
            if (frames.Length > 0)
            {
                sprite = new Hd2dSprite
                {
                    Name = "DesertTiger" + spec.spriteName,
                    SpriteName = spec.spriteName,
                    TotalFrames = spec.frames,
                    SheetColumns = 1,
                    SheetRows = spec.frames,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = spec.frames,
                    AnimationFps = 12f,
                    PixelWorldSize = spec.pixel,
                    BottomOffsetY = -frames[0].Height * spec.pixel * 0.5f,
                    AlwaysAnimate = true,
                };
                AddChild(sprite);
            }
            _tigerRankSprites.Add(sprite!);
        }
        _tigerPounceCooldown = 60f / 60f;
        RefreshDesertTigerVisuals();
    }

    private void RefreshDesertTigerVisuals()
    {
        int activeRank = StormTigerRank - 1;
        ActiveSpriteName = StormTigerRankSpriteName;
        for (int i = 0; i < _tigerRankSprites.Count; i++)
        {
            var sprite = _tigerRankSprites[i];
            if (sprite == null || !GodotObject.IsInstanceValid(sprite)) continue;
            sprite.Visible = i == activeRank;
            float scale = 1f + i * 0.10f;
            sprite.Scale = Vector3.One * scale;
        }
    }

    public void AddStormTigerStack(int newCastDamage)
    {
        if (MinionKind != "DesertTiger") return;
        int oldRank = StormTigerRank;
        StormTigerStacks++;
        MinionSlotCost = StormTigerStacks;
        BaseDamage = Mathf.Max(1, newCastDamage);
        RefreshDesertTigerVisuals();
        if (StormTigerRank != oldRank)
            _tigerPounceCooldown = 60f / 60f;
    }

    private void UpdateStardustCellMinion(float dt, Entity target, Vector3 targetCenter)
    {
        // Vanilla AI_062 Projectile 613:
        // - 2000 px owner-centred target scan, 1350 px recall when hostile present.
        // - 400-800 px dash toward a point 60 px in front of the target (localAI cooldown 60).
        // - Hover/approach around 70-130 px, fire Projectile 614 (14 px/tick) at <=500 px,
        //   then run the ai[1] firing animation timer (~60 ticks at +1..+2 per tick).
        if (_stardustDashTimer > 0f)
        {
            _stardustDashTimer -= dt;
            float t = _stardustDashDuration > 0f
                ? Mathf.Clamp(1f - _stardustDashTimer / _stardustDashDuration, 0f, 1f)
                : 1f;
            GlobalPosition = _stardustDashFrom.Lerp(_stardustDashTarget, t);
            if (_stardustDashTimer <= 0f)
                GlobalPosition = _stardustDashTarget;
            return;
        }

        Vector3 toTarget = targetCenter - GlobalPosition;
        float dist = toTarget.Length();
        Vector3 dir = dist > 0.0001f ? toTarget / dist : Vector3.Forward;
        const float pxWorld = 0.5f / 16f;
        Vector3 attackPoint = targetCenter - dir * (60f * pxWorld);
        float attackDist = GlobalPosition.DistanceTo(attackPoint);
        if (_stardustDashCooldown <= 0f && attackDist > 400f * pxWorld &&
            attackDist <= 800f * pxWorld)
        {
            _stardustDashCooldown = 60f / 60f;
            _stardustDashFrom = GlobalPosition;
            _stardustDashTarget = attackPoint;
            _stardustDashDuration = 0.12f;
            _stardustDashTimer = _stardustDashDuration;
            DashCount++;
            LastAiAction = "StardustCellDash";
            return;
        }

        if (dist > 5.0f)
            GlobalPosition += dir * Mathf.Min(dist - 4.0f, 6f * pxWorld * 60f * dt);
        else if (dist < 3.0f)
            GlobalPosition -= dir * Mathf.Min(3.0f - dist, 3f * pxWorld * 60f * dt);
        if (dist > 500f * pxWorld || _attackCooldown > 0f) return;
        if (GetTree()?.CurrentScene is not Main main) return;
        _attackCooldown = 36f / 60f;
        int tagBonus = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.ReadWhipTagBonusForMinion(target, out _)
            : 0;
        int shotDamage = Mathf.Max(1, BaseDamage + tagBonus);
        float knockback = 2f + (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.MinionKnockbackBonus : 0f);
        CreateStardustCellShot(main, OwnerPlayer, GlobalPosition, dir, shotDamage, 14f,
            knockback, "StardustCellShot");
        RangedShotsFired++;
        LastAiAction = "StardustCellShot";
    }

    public bool TryStardustCellCounterShot(Entity victim)
    {
        if (MinionKind != "StardustCell" || victim == null ||
            !GodotObject.IsInstanceValid(victim) || victim.IsDead ||
            _stardustCounterCooldown > 0f)
            return false;
        bool proc = StardustCellCounterRollForTest >= 0
            ? StardustCellCounterRollForTest % 2 == 0
            : GD.RandRange(0, 1) == 0;
        if (!proc) return false;
        if (GetTree()?.CurrentScene is not Main main) return false;
        _stardustCounterCooldown = (30 + GD.RandRange(0, 3) * 10) / 60f;
        Vector3 targetPos = victim.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 dir = targetPos - GlobalPosition;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        // Vanilla Player.OnHit: Projectile.NewProjectile(614, projectile.damage / 3,
        // knockBack 0f, speed 20 px/tick).
        int counterDamage = Mathf.Max(1, BaseDamage / 3);
        CreateStardustCellShot(main, OwnerPlayer, GlobalPosition, dir, counterDamage, 20f,
            0f, "StardustCellCounterShot");
        StardustCellCounterShotsFired++;
        RangedShotsFired++;
        LastAiAction = "StardustCellCounterShot";
        return true;
    }

    private static MagicProjectile CreateStardustCellShot(Main main, Player? owner,
        Vector3 origin, Vector3 direction, int damage, float speedPx, float knockback, string name)
    {
        const float pxWorld = 0.5f / 16f;
        float speed = speedPx * pxWorld * 60f;
        var shot = new MagicProjectile
        {
            Name = name,
            OwnerPlayer = owner,
            Velocity = direction.Normalized() * speed,
            Damage = damage,
            ApplyDamageVariance = true,
            PierceRemaining = 1,
            Knockback = knockback,
            Kind = DamageType.Summon,
            SpriteName = "Projectile_614",
            SpriteFrames = 4,
            SpriteColumns = 1,
            SpriteRows = 4,
            SpritePixelWorldSize = pxWorld,
            SpriteFps = 12f,
            LifeSeconds = 300f / 60f,
            CollisionRadius = 0.32f,
            HomingRange = 62.5f,
            HomingSpeed = 14f * pxWorld * 60f,
            HomingTurn = 0.2f,
            DieOnTerrain = true,
            HitBuffId = "StardustCellBleed",
            HitBuffSeconds = 15f,
            SourceItemId = "StardustCellShot",
            SkipLegacySpecDefaults = true,
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        return shot;
    }

    private void BuildStardustDragon()
    {
        _dragonSegments.Clear();
        ActiveSpriteName = "Projectile_625";
        Vector3 head = GlobalPosition;
        float spacing = 16f * 0.03125f * StardustDragonScale;
        Vector3[] initialPositions =
        [
            head,
            head + Vector3.Back * spacing,
            head + Vector3.Back * spacing * 2f,
            head + Vector3.Back * spacing * 3f,
        ];
        int[] initialSprites = [625, 626, 627, 628];
        for (int i = 0; i < initialSprites.Length; i++)
            AddDragonSegment(initialSprites[i], initialPositions[i]);
        UpdateDragonSegmentSprites();
    }

    private void AddDragonSegment(int spriteId, Vector3 position)
    {
        var frames = Hd2dSprite.GetOrBuildSheet($"Projectile_{spriteId}", 1);
        Hd2dSprite? sprite = null;
        if (frames.Length > 0)
        {
            const float pixelWorld = 0.024f;
            sprite = new Hd2dSprite
            {
                Name = $"DragonSegment_{_dragonSpriteSerial++}",
                SpriteName = $"Projectile_{spriteId}",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = pixelWorld,
                BottomOffsetY = -frames[0].Height * pixelWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(sprite);
            sprite.GlobalPosition = position;
        }
        _dragonSegments.Add(new DragonSegment { Sprite = sprite, Position = position });
    }

    public void StageStardustDragonForShowcase(Vector3 head, Vector3 backDirection)
    {
        if (MinionKind != "StardustDragon" || _dragonSegments.Count == 0) return;
        if (backDirection.LengthSquared() < 0.0001f) backDirection = Vector3.Back;
        backDirection = backDirection.Normalized();
        float spacing = 16f * 0.03125f * StardustDragonScale;
        GlobalPosition = head;
        _dragonSegments[0].Position = head;
        for (int i = 1; i < _dragonSegments.Count; i++)
            _dragonSegments[i].Position = head + backDirection * spacing * i;
        _dragonVelocity = Vector3.Zero;
        UpdateDragonSegmentSprites();
    }

    public void ExtendStardustDragon(int newCastDamage)
    {
        if (MinionKind != "StardustDragon" || _dragonSegments.Count == 0) return;
        if (_dragonSegments.Count + 2 > MaxStardustDragonSegments) return;
        BaseDamage = Mathf.Max(1, newCastDamage);
        // Vanilla Player.cs 40369-40385 inserts one 626 + one 627 before the 628 tail.
        int tailIndex = _dragonSegments.Count - 1;
        Vector3 tailPos = _dragonSegments[tailIndex].Position;
        Vector3 prevPos = _dragonSegments[tailIndex - 1].Position;
        Vector3 backDir = tailPos - prevPos;
        if (backDir.LengthSquared() < 0.0001f) backDir = Vector3.Back;
        backDir = backDir.Normalized();
        float spacing = 16f * 0.03125f * StardustDragonScale;
        Vector3 bodyPos = tailPos + backDir * spacing * 0.5f;
        Vector3 midPos = tailPos + backDir * spacing * 1.1f;
        AddDragonSegmentAt(tailIndex, 626, bodyPos);
        AddDragonSegmentAt(tailIndex + 1, 627, midPos);
        UpdateDragonSegmentSprites();
    }

    private void AddDragonSegmentAt(int index, int spriteId, Vector3 position)
    {
        var frames = Hd2dSprite.GetOrBuildSheet($"Projectile_{spriteId}", 1);
        Hd2dSprite? sprite = null;
        if (frames.Length > 0)
        {
            const float pixelWorld = 0.024f;
            sprite = new Hd2dSprite
            {
                Name = $"DragonSegment_{_dragonSpriteSerial++}",
                SpriteName = $"Projectile_{spriteId}",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = pixelWorld,
                BottomOffsetY = -frames[0].Height * pixelWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(sprite);
            sprite.GlobalPosition = position;
        }
        _dragonSegments.Insert(index, new DragonSegment { Sprite = sprite, Position = position });
    }

    private void UpdateStardustDragon(float dt)
    {
        if (_dragonSegments.Count == 0) return;
        // Vanilla AI_121 Stardust Dragon:
        // - Head scans targets within 1000 px of the owner (700 px of head unless ordered).
        // - Head chase acceleration 0.4..0.8 px/tick^2, max 30 px/tick; idle max 15 px/tick.
        // - Every segment trails the previous by 16 * scale px.
        // - Scale grows 1% per segment up to +50%; damage scales 1 + clamp*0.23.
        // - All segments share 7-tick local NPC immunity.
        const float pxWorld = 0.5f / 16f;
        Entity? target = FindNearestHostile(1000f * pxWorld);
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;
        Vector3 headPos = _dragonSegments[0].Position;
        Vector3 desiredVel;
        if (target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 toTarget = targetCenter - headPos;
            float dist = toTarget.Length();
            float maxSpeed = 30f * pxWorld * 60f;
            desiredVel = dist > 0.25f
                ? toTarget / dist * Mathf.Min(maxSpeed, dist / Mathf.Max(dt, 0.0001f))
                : Vector3.Zero;
            _dragonVelocity = _dragonVelocity.Lerp(desiredVel, Mathf.Clamp(dt * 10f, 0f, 1f));
            LastAiAction = "StardustDragonChase";
        }
        else
        {
            float angle = _orbitClock * 1.6f + SlotIndex * 2.1f;
            Vector3 desired = OwnerPlayer.GlobalPosition + new Vector3(
                Mathf.Cos(angle) * 1.8f,
                1.25f + Mathf.Sin(_orbitClock * 2f) * 0.18f,
                Mathf.Sin(angle) * 1.8f);
            Vector3 toDesired = desired - headPos;
            float dist = toDesired.Length();
            float maxSpeed = 15f * pxWorld * 60f;
            desiredVel = dist > 0.25f
                ? toDesired / dist * Mathf.Min(maxSpeed, dist / Mathf.Max(dt, 0.0001f))
                : Vector3.Zero;
            _dragonVelocity = _dragonVelocity.Lerp(desiredVel, Mathf.Clamp(dt * 8f, 0f, 1f));
        }
        headPos += _dragonVelocity * dt;
        if (headPos.DistanceTo(OwnerPlayer.GlobalPosition) > 2000f * pxWorld)
        {
            headPos = OwnerPlayer.GlobalPosition + Vector3.Up * 1.2f;
            _dragonVelocity = Vector3.Zero;
            TeleportToOwnerCount++;
            LastAiAction = "TeleportToOwner";
        }
        GlobalPosition = headPos;
        _dragonSegments[0].Position = headPos;

        float scale = StardustDragonScale;
        float spacing = 16f * pxWorld * scale;
        for (int i = 1; i < _dragonSegments.Count; i++)
        {
            Vector3 prev = _dragonSegments[i - 1].Position;
            Vector3 cur = _dragonSegments[i].Position;
            Vector3 delta = cur - prev;
            float len = delta.Length();
            Vector3 back = len > 0.0001f ? delta / len : Vector3.Back;
            _dragonSegments[i].Position = prev + back * spacing;
        }
        UpdateDragonSegmentSprites();

        int scaledDamage = StardustDragonScaledDamage;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(OwnerPlayer, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            for (int i = 0; i < _dragonSegments.Count; i++)
            {
                Vector3 segmentPos = _dragonSegments[i].Position;
                Vector3 delta = targetCenter - segmentPos;
                float dist = delta.Length();
                if (dist > 0.75f * scale) continue;
                Vector3 dir = dist > 0.0001f ? delta / dist : Vector3.Forward;
                if (DealMinionHit(hostile, dir, scaledDamage, 7f / 60f, out _))
                {
                    LastAiAction = "StardustDragonHit";
                    break;
                }
            }
        }
    }

    private void UpdateDragonSegmentSprites()
    {
        float scale = StardustDragonScale;
        for (int i = 0; i < _dragonSegments.Count; i++)
        {
            var segment = _dragonSegments[i];
            if (segment.Sprite == null || !GodotObject.IsInstanceValid(segment.Sprite))
                continue;
            segment.Sprite.GlobalPosition = segment.Position;
            segment.Sprite.Scale = Vector3.One * scale;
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
        out int tagBonus, int armorPenetration = 0) =>
        DealMinionHitCore(target, direction, baseDamage, localCooldown, out tagBonus,
            GetInstanceId(), armorPenetration);

    private bool DealMinionHitCore(Entity target, Vector3 direction, int baseDamage, float localCooldown,
        out int tagBonus, ulong immunitySourceId, int armorPenetration = 0,
        bool checkImmunity = true, float baseKnockback = 3.5f)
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
        bool immunityAllowed = !checkImmunity ||
            WeaponHitImmunity.AllowLocal(target.GetInstanceId(), immunitySourceId, localCooldown);
        if (immunityAllowed)
        {
            if (crit) WhipTagCritProcs++;
            target.ReceiveDamage(damage, direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector3.Forward,
                baseKnockback + (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) ? OwnerPlayer.MinionKnockbackBonus : 0f),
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
