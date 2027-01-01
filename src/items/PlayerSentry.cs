using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla summon sentry: MoonlordTurretStaff's Lunar Portal (Projectile 641),
/// RainbowCrystalStaff's Rainbow Crystal (Projectile 643), or HoundiusShootius
/// (Projectile 966, firing Projectile 967 optic blasts). Sentries use dedicated
/// sentry slots (base 1 + Stardust Helmet's +1), not minion slots, attack nearby
/// enemies with Summon damage, and expire after vanilla's 36000-tick (10 minute)
/// projectile lifetime. In multiplayer the host simulates the authoritative sentry
/// (including attacks) and broadcasts spawn/attack/remove events to client mirrors.
/// </summary>
public partial class PlayerSentry : Node3D
{
    public const float TargetingRange = 24f;
    public const float PortalAttackInterval = 0.45f;
    public const float RainbowAttackInterval = 0.55f;
    public const float HoundiusAttackInterval = 90f / 60f;
    public const float HoundiusInitialDelay = 120f / 60f;
    public const float HoundiusTargetingRange = 1000f * 0.03125f;
    public const float QueenSpiderAttackInterval = 60f / 60f;
    public const float QueenSpiderInitialDelay = 120f / 60f;
    public const float QueenSpiderTargetingRange = 1000f * 0.03125f;
    public const float FrostHydraAttackInterval = 60f / 60f;
    public const float FrostHydraInitialDelay = 120f / 60f;
    public const float FrostHydraTargetingRange = 1000f * 0.03125f;
    /// <summary>Vanilla Projectile 641/643 spawn with timeLeft = 36000 ticks (600 s at 60 ticks/s).</summary>
    public const int VanillaLifetimeTicks = 36000;
    public const float VanillaLifetimeSeconds = VanillaLifetimeTicks / 60f;

    public Player? OwnerPlayer { get; set; }
    /// <summary>"LunarPortal" (641), "RainbowCrystal" (643), "HoundiusShootius" (966), "QueenSpider" (377) or "FrostHydra" (308).</summary>
    public string SentryKind { get; set; } = "LunarPortal";
    public int BaseDamage { get; set; } = 100;
    public long NetId { get; set; }
    public long OwnerPeerId { get; set; } = 1;
    /// <summary>Client visual mirror: spawn/attack/remove events come from the host.</summary>
    public bool IsNetworkProxy { get; set; }
    public float RemainingLifetime { get; set; } = VanillaLifetimeSeconds;
    public int LifetimeTicksRemaining => Mathf.Max(0, Mathf.CeilToInt(RemainingLifetime * 60f));
    public int AttacksPerformed { get; private set; }
    public int HoundiusBlastsFired { get; private set; }
    public int HoundiusDustBurstsSpawned { get; private set; }
    public int HoundiusSoundCount { get; private set; }
    public bool IsCarriedBySentryBackpack { get; private set; }
    public int BackpackPickupCount { get; private set; }
    public int BackpackDropCount { get; private set; }
    public float BackpackGrabCooldown { get; set; }
    public Vector3 HoundiusOrbWorldPosition => _houndiusOrb != null
        ? _houndiusOrb.GlobalPosition
        : GlobalPosition + Vector3.Up * 1.72f;
    public Vector3 HoundiusPupilWorldPosition => _houndiusPupil != null
        ? _houndiusPupil.GlobalPosition
        : GlobalPosition + Vector3.Up * 1.72f;
    public string ItemId => SentryKind switch
    {
        "RainbowCrystal" => "RainbowCrystalStaff",
        "HoundiusShootius" => "HoundiusShootius",
        "QueenSpider" => "QueenSpiderStaff",
        "FrostHydra" => "StaffoftheFrostHydra",
        "Barnacle" => "DeadCellsBarnacleSummonItem",
        _ => "MoonlordTurretStaff",
    };

    public static string NormalizeKind(string? kind) => kind switch
    {
        "RainbowCrystal" => "RainbowCrystal",
        "HoundiusShootius" => "HoundiusShootius",
        "QueenSpider" => "QueenSpider",
        "FrostHydra" => "FrostHydra",
        "Barnacle" => "Barnacle",
        _ => "LunarPortal",
    };

    public static string NodeNameForKind(string kind) => NormalizeKind(kind) switch
    {
        "RainbowCrystal" => "RainbowCrystalSentry",
        "HoundiusShootius" => "HoundiusShootiusSentry",
        "QueenSpider" => "QueenSpiderSentry",
        "FrostHydra" => "FrostHydraSentry",
        "Barnacle" => "BarnacleSentry",
        _ => "LunarPortalSentry",
    };

    private Hd2dSprite? _sprite;
    private Node3D? _houndiusRoot;
    private MeshInstance3D? _houndiusOrb;
    private MeshInstance3D? _houndiusPupil;
    private Vector3? _houndiusAimTarget;
    private float _attackCooldown = 0.15f;
    private float _clock;

    public override void _Ready()
    {
        AddToGroup("player_sentry");
        SentryKind = NormalizeKind(SentryKind);
        if (SentryKind == "Barnacle")
        {
            SetupBarnacleSentry();
            return;
        }
        if (SentryKind == "HoundiusShootius")
        {
            BuildHoundiusVisual();
            _attackCooldown = HoundiusInitialDelay;
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                Position = new Vector3(0f, 1.7f, 0f),
                LightColor = new Color(1.0f, 0.62f, 0.6f),
                LightEnergy = 1.8f,
                OmniRange = 7.0f,
                ShadowEnabled = false,
            });
            return;
        }
        if (SentryKind == "FrostHydra")
        {
            // Main.projFrames[308] = 10; texture 188x780 with two 94x78 columns
            // (Main.cs 29889 divides width by 2); draw column 0 rows 0..9.
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_308", 10, 2, 10, columnMajor: true);
            if (frames.Length > 0)
            {
                _sprite = new Hd2dSprite
                {
                    Name = "SentrySprite",
                    SpriteName = "Projectile_308",
                    TotalFrames = 10,
                    SheetColumns = 2,
                    SheetRows = 10,
                    ColumnMajorFrames = true,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = 2,
                    AnimationFps = 4f,
                    PixelWorldSize = 0.028f,
                    BottomOffsetY = -frames[0].Height * 0.028f * 0.5f,
                    AlwaysAnimate = true,
                };
                AddChild(_sprite);
            }
            _attackCooldown = FrostHydraInitialDelay;
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                LightColor = new Color(0.55f, 0.85f, 1.0f),
                LightEnergy = 1.9f,
                OmniRange = 7.0f,
                ShadowEnabled = false,
            });
            return;
        }
        if (SentryKind == "QueenSpider")
        {
            // Main.projFrames[377] = 9; texture 132x450 has two 66x50 columns
            // (Main.cs 29889 divides width by 2); draw column 0 rows 0..8.
            var frames = Hd2dSprite.GetOrBuildSheet("Projectile_377", 9, 2, 9, columnMajor: true);
            if (frames.Length > 0)
            {
                _sprite = new Hd2dSprite
                {
                    Name = "SentrySprite",
                    SpriteName = "Projectile_377",
                    TotalFrames = 9,
                    SheetColumns = 2,
                    SheetRows = 9,
                    ColumnMajorFrames = true,
                    IdleFrame = 4,
                    WalkStartFrame = 0,
                    WalkFrameCount = 0,
                    AnimationFps = 4f,
                    PixelWorldSize = 0.03f,
                    BottomOffsetY = -frames[0].Height * 0.03f * 0.5f,
                    AlwaysAnimate = false,
                };
                AddChild(_sprite);
            }
            _attackCooldown = QueenSpiderInitialDelay;
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                LightColor = new Color(0.55f, 0.95f, 0.35f),
                LightEnergy = 1.8f,
                OmniRange = 6.5f,
                ShadowEnabled = false,
            });
            return;
        }
        if (SentryKind == "RainbowCrystal")
        {
            _sprite = new Hd2dSprite
            {
                Name = "SentrySprite",
                SpriteName = "Projectile_643",
                TotalFrames = 8,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 8,
                AnimationFps = 20f,
                PixelWorldSize = 0.041f,
                BottomOffsetY = -50f * 0.041f * 0.5f,
                AlwaysAnimate = true,
            };
            AddChild(_sprite);
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                LightColor = new Color(0.85f, 0.62f, 1.0f),
                LightEnergy = 2.3f,
                OmniRange = 7.5f,
                ShadowEnabled = false,
            });
        }
        else
        {
            _sprite = new Hd2dSprite
            {
                Name = "SentrySprite",
                SpriteName = "Projectile_641",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.040f,
                BottomOffsetY = -60f * 0.040f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            AddChild(new OmniLight3D
            {
                Name = "SentryLight",
                LightColor = new Color(0.35f, 1.0f, 0.78f),
                LightEnergy = 2.4f,
                OmniRange = 8.0f,
                ShadowEnabled = false,
            });
        }
    }

    private void BuildHoundiusVisual()
    {
        // Vanilla Projectile 966 draws three stacked sprites from its 30x120 sheet:
        // frame 0 = arcane base, frame 1 = floating eyeball (-30 px), frame 2 = pupil
        // looking toward the current target. Recreate all three as HD billboards.
        _houndiusRoot = new Node3D { Name = "HoundiusVisual" };
        AddChild(_houndiusRoot);
        const float pixel = 0.032f;
        const float width = 30f * pixel;
        const float height = 40f * pixel;
        MeshInstance3D? basePiece = MakeProjectileBillboard("HoundiusBase", new Rect2I(0, 0, 30, 40),
            new Vector2(width, height), new Color(1f, 1f, 1f), new Vector3(0f, height * 0.5f, 0f));
        if (basePiece != null)
            _houndiusRoot.AddChild(basePiece);
        _houndiusOrb = MakeProjectileBillboard("HoundiusOrb", new Rect2I(0, 40, 30, 40),
            new Vector2(width, height), new Color(1f, 1f, 1f), new Vector3(0f, 1.72f, 0f));
        if (_houndiusOrb != null)
            _houndiusRoot.AddChild(_houndiusOrb);
        _houndiusPupil = MakeProjectileBillboard("HoundiusPupil", new Rect2I(0, 80, 30, 40),
            new Vector2(width, height), new Color(1f, 1f, 1f), new Vector3(0f, 1.72f, 0f));
        if (_houndiusPupil != null)
            _houndiusRoot.AddChild(_houndiusPupil);
    }

    private static MeshInstance3D? MakeProjectileBillboard(string nodeName, Rect2I region,
        Vector2 size, Color tint, Vector3 localPosition)
    {
        var raw = LocalAssets.RawImage("Projectile_966");
        if (raw == null || region.Position.X < 0 || region.Position.Y < 0 ||
            region.Position.X + region.Size.X > raw.GetWidth() ||
            region.Position.Y + region.Size.Y > raw.GetHeight())
            return null;
        var texture = ImageTexture.CreateFromImage(raw.GetRegion(region));
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = tint,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            EmissionEnabled = true,
            Emission = new Color(0.45f, 0.3f, 0.12f),
            EmissionEnergyMultiplier = 0.35f,
        };
        return new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new QuadMesh { Size = size },
            MaterialOverride = material,
            Position = localPosition,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>Vanilla sentry backpack (Heavy Sling family): lift this sentry off its resting spot to carry it.</summary>
    public bool BeginBackpackCarry(Player carrier)
    {
        if (IsNetworkProxy || IsCarriedBySentryBackpack || IsQueuedForDeletion() || carrier == null) return false;
        OwnerPlayer = carrier;
        IsCarriedBySentryBackpack = true;
        BackpackPickupCount++;
        BackpackGrabCooldown = 0.15f;
        return true;
    }

    /// <summary>Set the carried sentry down at the given relocation point.</summary>
    public bool DropBackpackCarry(Vector3 position)
    {
        if (IsNetworkProxy || !IsCarriedBySentryBackpack) return false;
        IsCarriedBySentryBackpack = false;
        GlobalPosition = position;
        BackpackDropCount++;
        BackpackGrabCooldown = 0.75f;
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsNetworkProxy && OwnerPlayer != null &&
            (!GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead))
        {
            Despawn();
            return;
        }
        float dt = (float)delta;
        RemainingLifetime -= dt;
        if (RemainingLifetime <= 0f)
        {
            Despawn();
            return;
        }
        _clock += dt;
        if (SentryKind == "Barnacle")
        {
            TickBarnaclePhysics(dt);
            return;
        }
        // Gentle hover bob around the placed position.
        if (_sprite != null)
            _sprite.Position = new Vector3(0f, Mathf.Sin(_clock * 2.4f) * 0.14f, 0f);
        if (_houndiusRoot != null)
        {
            float bob = Mathf.Sin(_clock * 2.4f) * 0.06f;
            if (_houndiusOrb != null)
                _houndiusOrb.Position = new Vector3(0f, 1.72f + bob, 0f);
            if (_houndiusPupil != null)
            {
                Vector3 orbCenter = GlobalPosition + Vector3.Up * (1.72f + bob);
                Vector2 look = new(0.2f, 0f);
                if (_houndiusAimTarget.HasValue && GetViewport()?.GetCamera3D() is { } cam)
                {
                    Vector3 to = _houndiusAimTarget.Value - orbCenter;
                    Vector3 right = cam.GlobalBasis.X.Normalized();
                    Vector3 up = cam.GlobalBasis.Y.Normalized();
                    Vector2 projected = new(to.Dot(right), to.Dot(up));
                    if (projected.LengthSquared() > 0.0001f)
                        look = projected.Normalized() * 0.11f;
                }
                _houndiusPupil.Position = new Vector3(look.X, 1.72f + bob + look.Y, 0f);
            }
        }

        if (IsNetworkProxy) return; // client visual mirror: attacks arrive via RPC
        if (_attackCooldown > 0f)
        {
            _attackCooldown -= dt;
            return;
        }
        float range = SentryKind switch
        {
            "HoundiusShootius" => HoundiusTargetingRange,
            "QueenSpider" => QueenSpiderTargetingRange,
            "FrostHydra" => FrostHydraTargetingRange,
            _ => TargetingRange,
        };
        var target = FindNearestHostile(this, OwnerPlayer, range);
        if (target == null)
        {
            _houndiusAimTarget = null;
            return;
        }
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        _houndiusAimTarget = targetCenter;
        if (SentryKind == "RainbowCrystal")
        {
            FireRainbowBolts(targetCenter, false);
            _attackCooldown = RainbowAttackInterval;
        }
        else if (SentryKind == "HoundiusShootius")
        {
            FireHoundiusBlast(targetCenter, false);
            _attackCooldown = HoundiusAttackInterval;
        }
        else if (SentryKind == "QueenSpider")
        {
            FireQueenSpiderEgg(targetCenter, false);
            _attackCooldown = QueenSpiderAttackInterval;
        }
        else if (SentryKind == "FrostHydra")
        {
            FireFrostHydraBlast(targetCenter, false);
            _attackCooldown = FrostHydraAttackInterval;
        }
        else
        {
            FirePortalLaser(targetCenter, false);
            _attackCooldown = PortalAttackInterval;
        }
        (GetTree()?.CurrentScene as Main)?.Network?.NotifyHostSentryAttack(this, targetCenter);
    }

    /// <summary>Play a host-broadcast attack as a visual-only mirror on a network proxy.</summary>
    public void PlayNetworkAttack(Vector3 targetCenter)
    {
        if (!IsNetworkProxy) return;
        _houndiusAimTarget = targetCenter;
        if (SentryKind == "Barnacle")
        {
            FireBarnacleShotAt(targetCenter, visualOnly: true);
            return;
        }
        if (SentryKind == "RainbowCrystal")
            FireRainbowBolts(targetCenter, true);
        else if (SentryKind == "HoundiusShootius")
            FireHoundiusBlast(targetCenter, true);
        else if (SentryKind == "QueenSpider")
            FireQueenSpiderEgg(targetCenter, true);
        else if (SentryKind == "FrostHydra")
            FireFrostHydraBlast(targetCenter, true);
        else
            FirePortalLaser(targetCenter, true);
    }

    private void FireFrostHydraBlast(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.9f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        const float pxWorld = 0.5f / 16f;
        // Vanilla Projectile 309: aiStyle28, 9 px/tick with extraUpdates=3 (36 px/tick),
        // penetrate 3, local NPC immunity 10 ticks, Frostburn (324) 300 ticks.
        var blast = new MagicProjectile
        {
            Name = "FrostHydraBlast",
            Position = origin,
            Velocity = aim * (9f * pxWorld * 60f * 4f),
            Damage = visualOnly ? 0 : BaseDamage,
            CritChance = visualOnly ? 0 : SentryCritChancePercent,
            ApplyDamageVariance = !visualOnly,
            OwnerPlayer = visualOnly ? null : OwnerPlayer,
            Kind = DamageType.Summon,
            BoltColor = new Color(0.55f, 0.86f, 1.0f),
            LifeSeconds = 1.5f,
            CollisionRadius = 0.32f,
            PierceRemaining = 3,
            UsesLocalNPCImmunity = true,
            LocalHitCooldownSeconds = 10f / 60f,
            HitBuffId = "Frostburn",
            HitBuffSeconds = 300f / 60f,
            Knockback = 7.5f,
            DieOnTerrain = true,
            SourceItemId = "FrostHydraBlast",
            SkipLegacySpecDefaults = true,
        };
        main.AddChild(blast);
        blast.GlobalPosition = origin;
        AttacksPerformed++;
    }

    private void FireQueenSpiderEgg(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 1.05f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        const float pxWorld = 0.5f / 16f;
        var egg = new MagicProjectile
        {
            Name = "QueenSpiderEgg",
            Position = origin,
            Velocity = aim * (9f * pxWorld * 60f),
            Damage = visualOnly ? 0 : BaseDamage,
            CritChance = 0,
            ApplyDamageVariance = !visualOnly,
            OwnerPlayer = visualOnly ? null : OwnerPlayer,
            Kind = DamageType.Summon,
            SpriteName = "Projectile_378",
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = pxWorld,
            SpriteFps = 8f,
            InitialScale = 0.9f,
            LifeSeconds = 60f / 60f,
            CollisionRadius = 0.4f,
            PierceRemaining = 9999,
            IgnoreEntityHits = false,
            KillOnEntityContact = true,
            Knockback = 7.5f,
            GravityScale = 0.2f * pxWorld * 3600f / 9.8f,
            GravityDelaySeconds = 5f / 60f,
            MaxFallSpeed = 16f * pxWorld * 60f,
            BounceOnTerrain = true,
            MaxTerrainBounces = -1,
            TerrainBounceDamping = 0.5f,
            TerrainBounceMinSpeedPx = 1f,
            TerrainGroundFrictionPerTick = 0.97f,
            DieOnTerrain = true,
            SourceItemId = "QueenSpiderEgg",
            SkipLegacySpecDefaults = true,
        };
        main.AddChild(egg);
        egg.GlobalPosition = origin;
        AttacksPerformed++;
    }

    private void Despawn()
    {
        if (!IsNetworkProxy && NetId > 0)
            (GetTree()?.CurrentScene as Main)?.Network?.NotifyHostSentryRemoved(this);
        QueueFree();
    }

    private int SentryCritChancePercent =>
        OwnerPlayer?.Equipment.HasGolemSentryBackpack == true ? 10 : 0;

    private void FirePortalLaser(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 aim = targetCenter - GlobalPosition;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        // Start 60 degrees to one side so the beam sweeps across the target like
        // vanilla projectile 642's +-pi/3 arc over its 50-tick lifetime.
        Vector3 startDir = aim.Rotated(Vector3.Up, Mathf.DegToRad(-60f));
        if (Mathf.Abs(startDir.Dot(Vector3.Up)) > 0.98f)
            startDir = aim;
        var laser = new SentryLaser
        {
            Name = "SentryLaser",
            OwnerPlayer = OwnerPlayer,
            Damage = BaseDamage,
            CritChance = visualOnly ? 0 : SentryCritChancePercent,
            ApplyDamageVariance = !visualOnly,
            VisualOnly = visualOnly,
            StartDirection = startDir,
            SweepRadians = Mathf.DegToRad(120f),
            Range = 19f,
            Lifetime = 0.8f,
            HitInterval = 0.2f,
            HitRadius = 0.9f,
            BeamColor = new Color(0.35f, 1.0f, 0.78f),
        };
        main.AddChild(laser);
        laser.GlobalPosition = GlobalPosition;
        AttacksPerformed++;
    }

    private void FireRainbowBolts(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        for (int i = 0; i < 3; i++)
        {
            Vector3 spread = new(
                (GD.Randf() - 0.5f) * 1.7f,
                (GD.Randf() - 0.5f) * 1.3f,
                (GD.Randf() - 0.5f) * 1.7f);
            var bolt = new RainbowCrystalBolt
            {
                Name = "RainbowCrystalBolt",
                OwnerPlayer = OwnerPlayer,
                Damage = BaseDamage,
                CritChance = visualOnly ? 0 : SentryCritChancePercent,
                ApplyDamageVariance = !visualOnly,
                VisualOnly = visualOnly,
                StartPosition = GlobalPosition,
                TargetPosition = targetCenter + spread,
                TravelSeconds = 0.34f + i * 0.04f,
                ExplosionRadius = 2.2f,
                BoltColor = i switch
                {
                    0 => new Color(1.0f, 0.45f, 0.9f),
                    1 => new Color(0.4f, 0.95f, 1.0f),
                    _ => new Color(0.95f, 0.9f, 0.45f),
                },
            };
            main.AddChild(bolt);
            bolt.GlobalPosition = GlobalPosition;
        }
        AttacksPerformed++;
    }

    private void FireHoundiusBlast(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 1.72f;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        // Vanilla Projectile 967: 12.5 px/tick optic blast, collides 10 px larger, plays
        // Item60 on launch (10 dust 219) and Item45 + 20 dust 219 on impact.
        SoundManager.PlayLegacyNamedCue("Item_60");
        HoundiusSoundCount++;
        if (main != null)
        {
            global::Terraria3D.entities.bosses.DeerclopsDustBurst.Spawn(main, origin, 10,
                new Color(1.0f, 0.84f, 0.52f), 1.6f, 0.35f, 0.28f, 0.075f, "houndius_dust");
            HoundiusDustBurstsSpawned++;
        }
        var blast = new MagicProjectile
        {
            Name = "HoundiusBlast",
            Position = origin,
            Velocity = aim * (12.5f * 0.03125f * 60f),
            Damage = visualOnly ? 0 : BaseDamage,
            CritChance = visualOnly ? 0 : SentryCritChancePercent,
            ApplyDamageVariance = !visualOnly,
            PierceRemaining = 1,
            BoltColor = new Color(1f, 0.55f, 0.55f),
            Kind = DamageType.Summon,
            OwnerPlayer = visualOnly ? null : OwnerPlayer,
            SpriteName = "Projectile_967",
            SpriteFrames = 8,
            SpritePixelWorldSize = 0.03125f,
            SpriteFps = 8.6f,
            LifeSeconds = 2.5f,
            CollisionRadius = 0.7f,
            TrailColor = new Color(1.0f, 0.82f, 0.46f, 0.85f),
            TrailIntervalSeconds = 0.035f,
            ImpactDustCount = 12,
            ImpactDustColor = new Color(1.0f, 0.84f, 0.52f),
            ImpactSoundName = "Item_45",
            DustGroupName = "houndius_dust",
        };
        main.AddChild(blast);
        blast.GlobalPosition = origin;
        HoundiusBlastsFired++;
        AttacksPerformed++;
    }

    internal static Entity? FindNearestHostile(Node3D origin, Player? owner, float range)
    {
        var tree = origin.GetTree();
        if (tree == null) return null;
        Entity? best = null;
        float bestDistSq = range * range;
        foreach (string group in new[] { "boss", "enemy", "lunar_enemy", "boss_part", "boss_minion" })
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsDead || entity.IsQueuedForDeletion())
                    continue;
                float distSq = entity.GlobalPosition.DistanceSquaredTo(origin.GlobalPosition);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = entity;
                }
            }
        }
        return best;
    }

    internal static IEnumerable<Entity> EnumerateHostiles(Node3D origin, Player? owner)
    {
        var seen = new HashSet<ulong>();
        var tree = origin.GetTree();
        if (tree == null) yield break;
        foreach (string group in new[] { "boss", "enemy", "lunar_enemy", "boss_part", "boss_minion" })
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                    entity.IsDead || entity.IsQueuedForDeletion())
                    continue;
                if (seen.Add(entity.GetInstanceId()))
                    yield return entity;
            }
        }
    }
}
