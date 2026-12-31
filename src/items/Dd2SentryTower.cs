using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Placeable Old One's Army sentry tower (vanilla Projectile 663/665/667 Flameburst,
/// 677/678/679 Ballista, 688/689/690 Lightning Aura, 691/692/693 Explosive Trap).
/// Uses authentic tower sprite sheets, 36000-tick lifetime (paused while the event is
/// active), Summon damage, and 3D-adapted AI timing from Projectile.cs AI_130/134/137/138.
/// </summary>
public partial class Dd2SentryTower : Node3D
{
    public sealed record TowerSpec(
        string Kind,
        int Tier,
        int Damage,
        int TowerSprite,
        int ProjectileSprite,
        int Frames,
        int FrameWidth,
        int FrameHeight,
        int Columns);

    public static readonly Dictionary<string, TowerSpec> ItemSpecs = new()
    {
        ["DD2FlameburstTowerT1Popper"] = new("Flameburst", 1, 17, 663, 664, 7, 74, 66, 2),
        ["DD2FlameburstTowerT2Popper"] = new("Flameburst", 2, 42, 665, 666, 9, 96, 66, 2),
        ["DD2FlameburstTowerT3Popper"] = new("Flameburst", 3, 88, 667, 668, 9, 92, 68, 2),
        ["DD2BallistraTowerT1Popper"] = new("Ballista", 1, 30, 677, 680, 6, 124, 56, 1),
        ["DD2BallistraTowerT2Popper"] = new("Ballista", 2, 74, 678, 680, 6, 140, 56, 1),
        ["DD2BallistraTowerT3Popper"] = new("Ballista", 3, 156, 679, 680, 6, 142, 56, 1),
        ["DD2LightningAuraT1Popper"] = new("LightningAura", 1, 4, 688, 0, 6, 22, 30, 1),
        ["DD2LightningAuraT2Popper"] = new("LightningAura", 2, 11, 689, 0, 6, 28, 32, 1),
        ["DD2LightningAuraT3Popper"] = new("LightningAura", 3, 34, 690, 0, 8, 34, 38, 1),
        ["DD2ExplosiveTrapT1Popper"] = new("ExplosiveTrap", 1, 24, 691, 694, 4, 26, 14, 1),
        ["DD2ExplosiveTrapT2Popper"] = new("ExplosiveTrap", 2, 59, 692, 695, 4, 34, 14, 1),
        ["DD2ExplosiveTrapT3Popper"] = new("ExplosiveTrap", 3, 126, 693, 696, 4, 46, 18, 1),
    };

    public const int VanillaLifetimeTicks = 36000;
    public const float VanillaLifetimeSeconds = VanillaLifetimeTicks / 60f;
    public const float PixelWorldSize = 0.03125f;
    public const float TargetingRange = 900f * PixelWorldSize;
    public const float AuraRadius = 2.5f;
    public const float TrapTriggerHalfExtent = 2.25f;
    public const float TowerCostMana = 10f;

    public Player? OwnerPlayer { get; set; }
    public string ItemId { get; set; } = "DD2FlameburstTowerT1Popper";
    public int BaseDamage { get; set; }
    public bool IsNetworkProxy { get; set; }
    public long OwnerPeerId { get; set; } = 1;
    public long NetId { get; set; }
    public bool IsCarriedBySentryBackpack { get; private set; }
    public int BackpackPickupCount { get; private set; }
    public int BackpackDropCount { get; private set; }
    public float BackpackGrabCooldown { get; set; }
    public float RemainingLifetime { get; set; } = VanillaLifetimeSeconds;
    public int LifetimeTicksRemaining => Mathf.Max(0, Mathf.CeilToInt(RemainingLifetime * 60f));
    public string Kind => Spec.Kind;
    public int Tier => Spec.Tier;
    public string SpriteName => $"Projectile_{Spec.TowerSprite}";
    public int TotalFrames => Spec.Frames;
    public int AttackCount { get; private set; }
    public int ProjectilesFired { get; private set; }
    public int CurrentFrame { get; private set; }
    public int CriticalHits { get; private set; }
    public int SoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }

    internal TowerSpec Spec => ItemSpecs.TryGetValue(ItemId, out var spec)
        ? spec
        : ItemSpecs["DD2FlameburstTowerT1Popper"];

    private readonly List<Texture2D> _textures = [];
    private StandardMaterial3D? _material;
    private MeshInstance3D? _mesh;
    private float _cooldown;
    private float _attackTimer;
    private float _attackElapsed;
    private bool _attacking;
    private bool _shotFired;
    private float _animClock;
    private Entity? _attackTarget;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_sentry");
        BuildVisual();
    }

    private void BuildVisual()
    {
        var raw = LocalAssets.RawImage(SpriteName);
        var spec = Spec;
        if (raw != null)
        {
            for (int i = 0; i < spec.Frames; i++)
            {
                int x = 0;
                int y = i * spec.FrameHeight;
                if (x + spec.FrameWidth > raw.GetWidth() || y + spec.FrameHeight > raw.GetHeight())
                    break;
                _textures.Add(ImageTexture.CreateFromImage(raw.GetRegion(new Rect2I(x, y, spec.FrameWidth, spec.FrameHeight))));
            }
        }
        if (_textures.Count > 0)
        {
            _material = CreateSpriteMaterial(_textures[0]);
            float height = spec.FrameHeight * PixelWorldSize;
            _mesh = new MeshInstance3D
            {
                Name = "TowerSprite",
                Mesh = new QuadMesh { Size = new Vector2(spec.FrameWidth * PixelWorldSize, height) },
                Position = new Vector3(0f, height * 0.5525f, 0f),
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_mesh);
        }

        Color lightColor = Kind switch
        {
            "Flameburst" => new Color(1f, 0.48f, 0.39f),
            "Ballista" => new Color(1f, 0.24f, 0.15f),
            "LightningAura" => new Color(0.25f, 0.72f, 1f),
            _ => new Color(1f, 0.72f, 0.35f),
        };
        AddChild(new OmniLight3D
        {
            Name = "TowerLight",
            Position = new Vector3(0f, 1.0f, 0f),
            LightColor = lightColor,
            LightEnergy = Kind == "LightningAura" ? 1.8f : 1.4f,
            OmniRange = Kind == "LightningAura" ? 6.5f : 5.5f,
            ShadowEnabled = false,
        });

        if (Kind == "LightningAura")
        {
            var ringMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.22f, 0.72f, 1f, 0.17f),
                EmissionEnabled = true,
                Emission = new Color(0.25f, 0.75f, 1f),
                EmissionEnergyMultiplier = 1.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            AddChild(new MeshInstance3D
            {
                Name = "AuraRing",
                Mesh = new CylinderMesh
                {
                    TopRadius = CurrentLightningAuraRadius,
                    BottomRadius = CurrentLightningAuraRadius,
                    Height = 0.04f,
                    RadialSegments = 40,
                    Rings = 1,
                },
                Position = new Vector3(0f, 0.05f, 0f),
                MaterialOverride = ringMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        // Flameburst/Ballista wait for a target; traps and auras pulse from frame 0.
        if (Kind is "LightningAura" or "ExplosiveTrap")
            _cooldown = Kind == "LightningAura" ? 0f : 0f;
        else
            _cooldown = Kind == "Ballista" ? BallistaShotDelaySeconds : 0f;
    }

    private static StandardMaterial3D CreateSpriteMaterial(Texture2D texture) => new()
    {
        AlbedoTexture = texture,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
        AlphaScissorThreshold = 0.5f,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
        EmissionEnabled = true,
        Emission = new Color(0.18f, 0.12f, 0.06f),
        EmissionEnergyMultiplier = 0.25f,
    };

    private float FlameburstDelay => Spec.Tier == 1 ? 80f / 60f : Spec.Tier == 2 ? 70f / 60f : 60f / 60f;
    private float FlameburstShotSpeed => (Spec.Tier == 1 ? 12f : Spec.Tier == 2 ? 15f : 18f) * PixelWorldSize * 60f *
        (OwnerPlayer?.HasApprenticeT2Set == true ? 1.4f : 1f);
    private float FlameburstRange => TargetingRange * (OwnerPlayer?.HasApprenticeT2Set == true ? 1.5f : 1f);
    public float CurrentBallistaDelayTicks
    {
        get
        {
            float ticks = 160f;
            bool panic = OwnerPlayer?.Buffs?.HasBuff("BallistaPanic") == true;
            if (OwnerPlayer?.HasSquireT3Set == true) ticks = 100f;
            if (panic) ticks = 60f;
            if (panic && OwnerPlayer?.HasSquireT3Set == true) ticks = 30f;
            return ticks;
        }
    }
    public float CurrentExplosiveTrapCooldownTicks => OwnerPlayer?.HasHuntressT3Set == true ? 30f :
        OwnerPlayer?.HasHuntressT2Set == true ? 60f : 90f;
    public float CurrentLightningAuraIntervalTicks => OwnerPlayer?.HasMonkT2Set == true ? 25f : 30f;
    public float CurrentFlameburstRange => FlameburstRange;
    public float CurrentFlameburstExplosionRadius => OwnerPlayer?.HasApprenticeT3Set == true ? 3.25f : 1.8f;
    public float CurrentLightningAuraRadius => OwnerPlayer?.HasMonkT3Set == true ? 3.5f : 2.5f;
    public float SentryCritChanceBonus => OwnerPlayer?.Equipment.HasGolemSentryBackpack == true ? 0.10f : 0f;
    public float LightningCritChance => (OwnerPlayer?.HasMonkT3Set == true ? 0.25f :
        OwnerPlayer?.HasMonkT2Set == true ? 1f / 6f : 0f) + SentryCritChanceBonus;
    private float BallistaShotDelaySeconds => CurrentBallistaDelayTicks / 60f;
    private float ExplosiveTrapCooldown => CurrentExplosiveTrapCooldownTicks / 60f;

    /// <summary>Vanilla sentry backpack (Heavy Sling family): lift this tower off its resting spot to carry it.</summary>
    public bool BeginBackpackCarry(Player carrier)
    {
        if (IsNetworkProxy || IsCarriedBySentryBackpack || IsQueuedForDeletion() || carrier == null) return false;
        OwnerPlayer = carrier;
        IsCarriedBySentryBackpack = true;
        BackpackPickupCount++;
        BackpackGrabCooldown = 0.15f;
        return true;
    }

    /// <summary>Set the carried tower down at the given relocation point.</summary>
    public bool DropBackpackCarry(Vector3 position)
    {
        if (IsNetworkProxy || !IsCarriedBySentryBackpack) return false;
        IsCarriedBySentryBackpack = false;
        GlobalPosition = position;
        BackpackDropCount++;
        BackpackGrabCooldown = 0.75f;
        return true;
    }

    private void PlayTowerSound(string prefix, int variants, float volumeDb)
    {
        string sound = variants <= 1 ? prefix : $"{prefix}_{GD.RandRange(0, variants - 1)}";
        if (LocalAssets.Sound(sound) == null && variants > 1)
            sound = $"{prefix}_0";
        SoundManager.Play(sound, volumeDb, 0.04f);
        SoundCount++;
    }

    private void SpawnTowerDust(Vector3 worldPos, int count, Color color)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        DeerclopsDustBurst.Spawn(main, worldPos, count, color, 1.5f, 0.45f, 0.32f, 0.085f, "dd2_sentry_dust");
        DustBurstsSpawned++;
    }

    private int SentryCritChancePercent =>
        SentryCritChanceBonus > 0f ? (int)System.Math.Round(SentryCritChanceBonus * 100f) : 0;

    public void PrimeForTest()
    {
        _cooldown = 0f;
    }

    public void ShowFrame(int frame)
    {
        if (_material == null || _textures.Count == 0) return;
        frame = Mathf.Clamp(frame, 0, _textures.Count - 1);
        if (frame == CurrentFrame) return;
        CurrentFrame = frame;
        _material.AlbedoTexture = _textures[frame];
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        var main = GetTree()?.CurrentScene as Main;
        bool eventOngoing = main?.WorldEvents?.ActiveInvasion == "OldOnesArmy";
        if (!eventOngoing)
        {
            RemainingLifetime -= dt;
            if (RemainingLifetime <= 0f)
            {
                QueueFree();
                return;
            }
        }
        if (IsNetworkProxy) return;

        switch (Kind)
        {
            case "Flameburst":
                TickFlameburst(dt);
                break;
            case "Ballista":
                TickBallista(dt);
                break;
            case "LightningAura":
                TickLightningAura(dt);
                break;
            default:
                TickExplosiveTrap(dt);
                break;
        }
    }

    private void TickFlameburst(float dt)
    {
        if (!_attacking)
        {
            ShowFrame(0);
            _cooldown -= dt;
            if (_cooldown > 0f) return;
            var target = PlayerSentry.FindNearestHostile(this, OwnerPlayer, FlameburstRange);
            if (target == null) return;
            _attacking = true;
            _attackElapsed = 0f;
            _shotFired = false;
            _attackTarget = target;
        }
        _attackElapsed += dt;
        int frame = 1 + Mathf.Clamp(Mathf.FloorToInt(_attackElapsed / (4f / 60f)), 0, 5);
        ShowFrame(frame);
        if (!_shotFired && _attackElapsed >= 12f / 60f)
        {
            _shotFired = true;
            FireFlameburst();
        }
        if (_attackElapsed >= 24f / 60f)
        {
            _attacking = false;
            _attackTimer = 0f;
            _cooldown = FlameburstDelay;
            _attackTarget = null;
        }
    }

    private void FireFlameburst()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        var target = _attackTarget != null && GodotObject.IsInstanceValid(_attackTarget) && !_attackTarget.IsDead
            ? _attackTarget
            : PlayerSentry.FindNearestHostile(this, OwnerPlayer, FlameburstRange);
        if (target == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 1.25f;
        Vector3 aim = target.GlobalPosition + Vector3.Up * 0.7f - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        var shot = new Dd2SentryProjectile
        {
            Name = "Dd2FlameburstShot",
            OwnerPlayer = OwnerPlayer,
            Kind = "Flameburst",
            SpriteName = $"Projectile_{Spec.ProjectileSprite}",
            Damage = BaseDamage,
            CritChance = SentryCritChancePercent,
            Velocity = aim * FlameburstShotSpeed,
            Radius = 0.4f,
            LifeSeconds = 2.2f,
            ExplosionRadius = CurrentFlameburstExplosionRadius,
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        PlayTowerSound("dd2_flameburst_tower_shot", 3, -6f);
        SpawnTowerDust(origin, 4, new Color(1f, 0.62f, 0.25f));
        ProjectilesFired++;
        AttackCount++;
    }

    private void TickBallista(float dt)
    {
        if (!_attacking)
        {
            ShowFrame(0);
            if (_cooldown > BallistaShotDelaySeconds)
                _cooldown = BallistaShotDelaySeconds;
            _cooldown -= dt;
            if (_cooldown > 0f) return;
            var target = PlayerSentry.FindNearestHostile(this, OwnerPlayer, TargetingRange);
            if (target == null)
            {
                _cooldown = 0f;
                return;
            }
            _attacking = true;
            _attackElapsed = 0f;
            _shotFired = false;
            _attackTarget = target;
        }
        _attackElapsed += dt;
        int frame = 1 + Mathf.Clamp(Mathf.FloorToInt(_attackElapsed / (5f / 60f)), 0, 4);
        ShowFrame(frame);
        if (!_shotFired && _attackElapsed >= 5f / 60f)
        {
            _shotFired = true;
            FireBallista();
        }
        if (_attackElapsed >= 25f / 60f)
        {
            _attacking = false;
            _cooldown = BallistaShotDelaySeconds;
            _attackTarget = null;
        }
    }

    private void FireBallista()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        var target = _attackTarget != null && GodotObject.IsInstanceValid(_attackTarget) && !_attackTarget.IsDead
            ? _attackTarget
            : PlayerSentry.FindNearestHostile(this, OwnerPlayer, TargetingRange);
        if (target == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 1.0f;
        Vector3 aim = target.GlobalPosition + Vector3.Up * 0.7f - origin;
        if (aim.LengthSquared() < 0.001f) aim = Vector3.Forward;
        aim = aim.Normalized();
        var bolt = new Dd2SentryProjectile
        {
            Name = "Dd2BallistaBolt",
            OwnerPlayer = OwnerPlayer,
            Kind = "Ballista",
            SpriteName = "Projectile_680",
            Damage = BaseDamage,
            CritChance = SentryCritChancePercent,
            Velocity = aim * (16f * PixelWorldSize * 60f),
            Radius = 0.35f,
            LifeSeconds = 1.5f,
            Pierce = OwnerPlayer?.HasSquireT2Set == true ? 7 : 4,
        };
        main.AddChild(bolt);
        bolt.GlobalPosition = origin;
        PlayTowerSound("dd2_ballista_tower_shot", 3, -6f);
        SpawnTowerDust(origin, 3, new Color(1f, 0.82f, 0.5f));
        ProjectilesFired++;
        AttackCount++;
    }

    private void TickLightningAura(float dt)
    {
        _animClock += dt * 7.5f;
        ShowFrame((int)_animClock % Mathf.Max(1, Spec.Frames));
        _cooldown -= dt;
        if (_cooldown > 0f) return;
        _cooldown = CurrentLightningAuraIntervalTicks / 60f;
        bool hitAny = false;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.8f;
        float auraRadius = CurrentLightningAuraRadius;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 delta = center - origin;
            if (Mathf.Abs(delta.Y) > auraRadius) continue;
            if (delta.X * delta.X + delta.Z * delta.Z > auraRadius * auraRadius) continue;
            // Vanilla DD2 Lightning Aura sets armorPenetrationPercent = 1f
            // (Projectile.Damage_PVE_Inner -> checkArmorPenetration): passing the target's
            // defense as flat penetration yields the same defense/2 bonus.
            int defense = entity.Health?.Defense ?? 0;
            int critChancePercent = LightningCritChance > 0f
                ? (int)System.Math.Round(LightningCritChance * 100f)
                : 0;
            bool crit = DamageCalculator.RollHitCrit(false, critChancePercent);
            Vector3 kb = new(delta.X, 0f, delta.Z);
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Vector3.Forward;
            int before = entity.Health?.CurrentHealth ?? 0;
            entity.TakeDamage(BaseDamage, kb, 0f, DamageType.Summon, crit,
                rollDamageVariance: true, armorPenetration: defense);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
            {
                hitAny = true;
                if (crit) CriticalHits++;
            }
        }
        if (hitAny)
        {
            PlayTowerSound("dd2_lightning_aura_zap", 4, -7f);
            AttackCount++;
        }
    }

    private void TickExplosiveTrap(float dt)
    {
        _animClock += dt * 5f;
        ShowFrame((int)_animClock % Mathf.Max(1, Spec.Frames));
        _cooldown -= dt;
        if (_cooldown > 0f) return;
        _cooldown = 3f / 60f;
        bool enemyInBox = false;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 delta = entity.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.X) <= TrapTriggerHalfExtent &&
                Mathf.Abs(delta.Z) <= TrapTriggerHalfExtent &&
                delta.Y >= -1.2f && delta.Y <= 3.2f)
            {
                enemyInBox = true;
                break;
            }
        }
        if (!enemyInBox) return;
        _cooldown = ExplosiveTrapCooldown;
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        var explosion = new Dd2SentryExplosion
        {
            Name = "Dd2TrapExplosion",
            OwnerPlayer = OwnerPlayer,
            Damage = BaseDamage,
            CritChance = SentryCritChancePercent,
            Radius = 2.25f,
            SpriteName = $"Projectile_{Spec.ProjectileSprite}",
            Frames = Spec.Tier == 3 ? 5 : 4,
            FlashColor = new Color(1f, 0.68f, 0.24f),
            ApplyOiled = true,
        };
        main.AddChild(explosion);
        explosion.GlobalPosition = GlobalPosition;
        PlayTowerSound("dd2_explosive_trap_explode", 3, -5f);
        SpawnTowerDust(GlobalPosition + Vector3.Up * 0.3f, 8, new Color(1f, 0.68f, 0.24f));
        AttackCount++;
        ProjectilesFired++;
    }
}
