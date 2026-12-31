using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 thrown Weapon-category consumables:
/// - Shuriken (42 / Projectile 3, aiStyle 2): damage 10, shootSpeed 9, useTime 15,
///   penetrate 4, timeLeft 3600; spin then gravity +0.4 px/tick^2 and 0.97 drag after 20 ticks.
/// - Throwing Knife (279 / Projectile 48, aiStyle 2): damage 12, KB 2, speed 10,
///   useTime 15, penetrate 2; faces velocity for 20 ticks then gravity/drag.
/// - Spiky Ball (161 / Projectile 24, aiStyle 14): damage 16, KB 1, speed 5,
///   useTime 15 autoReuse, penetrate 7, timeLeft 4800; gravity +0.2 after 5 ticks,
///   bounces off terrain at 0.5 damping with 0.97 ground drag.
/// - Grenade (168 / Projectile 30), Sticky Grenade (2586 / Projectile 397),
///   Bouncy Grenade (3116 / Projectile 517), aiStyle 16 bombs: fuse 180 ticks (3 s),
///   gravity +0.2 after 10 ticks, 0.4 terrain bounce (sticky halts on contact),
///   128x128 px explosion (2.0 world radius) at fuse end, Item_14 + dust 31 x20.
/// </summary>
public partial class Player
{
    private const float ThrownPxWorld = 0.5f / 16f;
    private const float ThrownPxPerTickToWorldPerSec = ThrownPxWorld * 60f;
    private const float ThrownMaxFallPx = 16f;

    public int ThrownConsumableShotsForTest { get; private set; }
    public int MolotovBurstsForTest { get; private set; }
    public int MolotovFireSpawnedForTest { get; private set; }
    public int WaterFlaskConversionsForTest { get; private set; }
    public int LastWaterFlaskConvertedCells { get; private set; }
    public int ShadowFlameKnivesThrownForTest { get; private set; }

    public void ResetThrownConsumablesForTest()
    {
        ThrownConsumableShotsForTest = 0;
        MolotovBurstsForTest = 0;
        MolotovFireSpawnedForTest = 0;
        WaterFlaskConversionsForTest = 0;
        LastWaterFlaskConvertedCells = 0;
        ShadowFlameKnivesThrownForTest = 0;
    }

    private sealed class ThrownConsumableSpec
    {
        public string SpriteName = "";
        public int SpriteFrames = 1;
        public float PixelWorld = ThrownPxWorld;
        public float SpeedPxPerTick = 5f;
        public float UseTimeTicks = 15f;
        public int Pierce = 1;
        public float LifeSeconds = 60f;
        public float GravityPxPerTickSquared;
        public float GravityDelayTicks;
        public float AirDragPerTick = 1f;
        public float MaxFallSpeedPx = ThrownMaxFallPx;
        public bool DieOnTerrain = true;
        public bool BounceOnTerrain;
        public float TerrainBounceDamping = 0.4f;
        public float TerrainBounceMinSpeedPx = 1f;
        public bool StickOnTerrain;
        public float GroundFrictionPerTick = 1f;
        public bool Explosive;
        public float ExplosionRadius;
        public bool IgnoreEntityHits;
        public float CollisionRadius = 0.4f;
        public int FinishDustId = -1;
        public int FinishDustCount;
        public string FinishSoundName = "";
        public Color Color = new(0.92f, 0.88f, 0.78f);
        public string HitBuffId = "";
        public float HitBuffSecondsMin;
        public float HitBuffSecondsMax;
        public float HitBuffChance = 1f;
        public bool AttachOnHit;
        public float AttachDurationSeconds = 15f;
        public float AttachDamagePerSecond;
        public int AttachMaxPerTarget = 6;
        public string AttachDebuffId = "";
        public float AttachDebuffSeconds = 15f;
    }

    private static readonly Dictionary<string, ThrownConsumableSpec> ThrownConsumables = new()
    {
        ["Shuriken"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_3",
            SpeedPxPerTick = 9f,
            UseTimeTicks = 15f,
            Pierce = 4,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.4f,
            GravityDelayTicks = 20f,
            AirDragPerTick = 0.97f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            CollisionRadius = 0.38f,
            FinishDustId = 1,
            FinishDustCount = 10,
            FinishSoundName = "Dig_0",
            Color = new Color(0.82f, 0.86f, 0.92f),
        },
        ["ThrowingKnife"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_48",
            SpeedPxPerTick = 10f,
            UseTimeTicks = 15f,
            Pierce = 2,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.4f,
            GravityDelayTicks = 20f,
            AirDragPerTick = 0.97f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            CollisionRadius = 0.36f,
            FinishDustId = 1,
            FinishDustCount = 10,
            FinishSoundName = "Dig_0",
            Color = new Color(0.86f, 0.88f, 0.92f),
        },
        ["PoisonedKnife"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_54",
            SpeedPxPerTick = 12f,
            UseTimeTicks = 15f,
            Pierce = 2,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.4f,
            GravityDelayTicks = 20f,
            AirDragPerTick = 0.97f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            CollisionRadius = 0.36f,
            FinishDustId = 1,
            FinishDustCount = 10,
            FinishSoundName = "Dig_0",
            Color = new Color(0.62f, 0.88f, 0.55f),
            HitBuffId = "Poisoned",
            HitBuffSecondsMin = 10f,
            HitBuffSecondsMax = 10f,
            HitBuffChance = 0.5f,
        },
        ["BoneDagger"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_599",
            SpeedPxPerTick = 10f,
            UseTimeTicks = 14f,
            Pierce = 6,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.4f,
            GravityDelayTicks = 20f,
            AirDragPerTick = 0.97f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            CollisionRadius = 0.42f,
            FinishDustId = 1,
            FinishDustCount = 10,
            FinishSoundName = "Dig_0",
            Color = new Color(0.90f, 0.88f, 0.80f),
        },
        ["SpikyBall"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_24",
            SpeedPxPerTick = 5f,
            UseTimeTicks = 15f,
            Pierce = 7,
            LifeSeconds = 80f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 5f,
            DieOnTerrain = true,
            BounceOnTerrain = true,
            TerrainBounceDamping = 0.5f,
            TerrainBounceMinSpeedPx = 1f,
            GroundFrictionPerTick = 0.97f,
            CollisionRadius = 0.4f,
            Color = new Color(0.86f, 0.78f, 0.6f),
        },
        ["Grenade"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_30",
            SpeedPxPerTick = 5.5f,
            UseTimeTicks = 45f,
            Pierce = 9999,
            LifeSeconds = 180f / 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 10f,
            DieOnTerrain = true,
            BounceOnTerrain = true,
            TerrainBounceDamping = 0.4f,
            TerrainBounceMinSpeedPx = 1f,
            GroundFrictionPerTick = 0.97f,
            Explosive = true,
            ExplosionRadius = 2.0f,
            IgnoreEntityHits = true,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            Color = new Color(1f, 0.72f, 0.32f),
        },
        ["StickyGrenade"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_397",
            SpeedPxPerTick = 5.5f,
            UseTimeTicks = 45f,
            Pierce = 9999,
            LifeSeconds = 180f / 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 10f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            StickOnTerrain = true,
            GroundFrictionPerTick = 0.97f,
            Explosive = true,
            ExplosionRadius = 2.0f,
            IgnoreEntityHits = true,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            Color = new Color(1f, 0.72f, 0.32f),
        },
        ["BouncyGrenade"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_517",
            SpeedPxPerTick = 6.5f,
            UseTimeTicks = 40f,
            Pierce = 9999,
            LifeSeconds = 180f / 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 10f,
            DieOnTerrain = true,
            BounceOnTerrain = true,
            TerrainBounceDamping = 0.4f,
            TerrainBounceMinSpeedPx = 1f,
            GroundFrictionPerTick = 0.97f,
            Explosive = true,
            ExplosionRadius = 2.0f,
            IgnoreEntityHits = true,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 20,
            FinishSoundName = "Item_14",
            Color = new Color(1f, 0.72f, 0.32f),
        },
        ["MolotovCocktail"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_399",
            SpeedPxPerTick = 6.5f,
            UseTimeTicks = 40f,
            Pierce = 1,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.2f,
            GravityDelayTicks = 15f,
            AirDragPerTick = 0.99f,
            MaxFallSpeedPx = 16f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            CollisionRadius = 0.38f,
            FinishDustId = 31,
            FinishDustCount = 10,
            FinishSoundName = "Item_14",
            HitBuffId = "OnFire",
            HitBuffSecondsMin = 3f,
            HitBuffSecondsMax = 6f,
            Color = new Color(1f, 0.62f, 0.22f),
        },
        ["Javelin"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_507",
            SpeedPxPerTick = 11.5f,
            UseTimeTicks = 24f,
            Pierce = 3,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.3f,
            GravityDelayTicks = 60f,
            AirDragPerTick = 0.98f,
            MaxFallSpeedPx = 16f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            CollisionRadius = 0.4f,
            FinishDustId = 81,
            FinishDustCount = 20,
            FinishSoundName = "Dig_0",
            Color = new Color(0.86f, 0.88f, 0.94f),
        },
        ["BoneJavelin"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_598",
            SpeedPxPerTick = 10f,
            UseTimeTicks = 25f,
            Pierce = 9999,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.35f,
            GravityDelayTicks = 45f,
            AirDragPerTick = 0.98f,
            MaxFallSpeedPx = 16f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            CollisionRadius = 0.4f,
            FinishDustId = 81,
            FinishDustCount = 20,
            FinishSoundName = "Dig_0",
            AttachOnHit = true,
            AttachDurationSeconds = 15f,
            AttachDamagePerSecond = 3f,
            AttachMaxPerTarget = 6,
            AttachDebuffId = "BoneJavelin",
            AttachDebuffSeconds = 15f,
            Color = new Color(0.9f, 0.88f, 0.82f),
        },
        ["HolyWater"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_69",
            SpeedPxPerTick = 9f,
            UseTimeTicks = 15f,
            Pierce = 1,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.25f,
            GravityDelayTicks = 10f,
            AirDragPerTick = 0.99f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            CollisionRadius = 0.36f,
            FinishDustId = 13,
            FinishDustCount = 5,
            FinishSoundName = "Shatter",
            Color = new Color(0.68f, 0.86f, 1f),
        },
        ["UnholyWater"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_70",
            SpeedPxPerTick = 9f,
            UseTimeTicks = 15f,
            Pierce = 1,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.25f,
            GravityDelayTicks = 10f,
            AirDragPerTick = 0.99f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            CollisionRadius = 0.36f,
            FinishDustId = 13,
            FinishDustCount = 5,
            FinishSoundName = "Shatter",
            Color = new Color(0.64f, 0.48f, 0.86f),
        },
        ["BloodWater"] = new ThrownConsumableSpec
        {
            SpriteName = "Projectile_621",
            SpeedPxPerTick = 9f,
            UseTimeTicks = 15f,
            Pierce = 1,
            LifeSeconds = 60f,
            GravityPxPerTickSquared = 0.25f,
            GravityDelayTicks = 10f,
            AirDragPerTick = 0.99f,
            MaxFallSpeedPx = 32f,
            DieOnTerrain = true,
            BounceOnTerrain = false,
            CollisionRadius = 0.36f,
            FinishDustId = 13,
            FinishDustCount = 5,
            FinishSoundName = "Shatter",
            Color = new Color(0.92f, 0.32f, 0.36f),
        },
    };

    private bool TryUseThrownConsumableWeapon(string itemId, int baseDamage, int weaponCritBonus)
    {
        if (!ThrownConsumables.TryGetValue(itemId, out var spec)) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = Mathf.Max(_useCooldown, spec.UseTimeTicks / 60f * useSpeedMult);
        _swingDuration = spec.UseTimeTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_camera3D == null || _main == null) return true;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        int damage = ComputeRangedDamage(baseDamage);
        int crit = RangedCritChance + SelectedItemCriticalBonus + weaponCritBonus;
        float knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 0f);
        _ = CreateThrownConsumableProjectile(itemId, spec, origin, forward, damage, crit, knockback);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        ThrownConsumableShotsForTest++;
        PlayItemUseOrSound(itemId, "Item_1");
        return true;
    }

    private MagicProjectile CreateThrownConsumableProjectile(string itemId,
        ThrownConsumableSpec spec, Vector3 origin, Vector3 direction, int damage,
        int critChance, float knockback)
    {
        const float pxWorld = ThrownPxWorld;
        float hitBuffSeconds = spec.HitBuffSecondsMax > spec.HitBuffSecondsMin
            ? (float)GD.RandRange((int)spec.HitBuffSecondsMin, (int)spec.HitBuffSecondsMax)
            : spec.HitBuffSecondsMin;
        var projectile = new MagicProjectile
        {
            Name = itemId + "Projectile",
            Position = origin,
            Velocity = direction.Normalized() * (spec.SpeedPxPerTick * ThrownPxPerTickToWorldPerSec),
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            SpriteName = spec.SpriteName,
            SpriteFrames = spec.SpriteFrames,
            SpriteColumns = 1,
            SpriteRows = spec.SpriteFrames,
            SpritePixelWorldSize = spec.PixelWorld,
            SpriteFps = 8f,
            LifeSeconds = spec.LifeSeconds,
            CollisionRadius = spec.CollisionRadius,
            Knockback = knockback,
            BoltColor = spec.Color,
            PierceRemaining = spec.Pierce,
            GravityScale = spec.GravityPxPerTickSquared * pxWorld * 3600f / 9.8f,
            GravityDelaySeconds = spec.GravityDelayTicks / 60f,
            AirDragPerTick = spec.AirDragPerTick,
            MaxFallSpeed = spec.MaxFallSpeedPx * pxWorld * 60f,
            DieOnTerrain = spec.DieOnTerrain,
            BounceOnTerrain = spec.BounceOnTerrain,
            MaxTerrainBounces = spec.BounceOnTerrain ? -1 : 1,
            TerrainBounceDamping = spec.TerrainBounceDamping,
            TerrainBounceMinSpeedPx = spec.TerrainBounceMinSpeedPx,
            StickOnTerrain = spec.StickOnTerrain,
            TerrainGroundFrictionPerTick = spec.GroundFrictionPerTick,
            IgnoreEntityHits = spec.IgnoreEntityHits,
            ExplodeOnDeath = spec.Explosive,
            ExplosionRadius = spec.ExplosionRadius,
            ExplosionDamage = spec.Explosive ? damage : 0,
            ExplosionKnockback = knockback,
            ExplosionColor = new Color(1f, 0.62f, 0.28f),
            FinishDustId = spec.FinishDustId,
            FinishDustCount = spec.FinishDustCount,
            FinishSoundName = spec.FinishSoundName,
            HitBuffId = spec.HitBuffId,
            HitBuffSeconds = hitBuffSeconds,
            HitBuffChance = spec.HitBuffChance,
            AttachOnHit = spec.AttachOnHit,
            AttachDurationSeconds = spec.AttachDurationSeconds,
            AttachDamagePerSecond = spec.AttachDamagePerSecond,
            AttachMaxPerTarget = spec.AttachMaxPerTarget,
            AttachDebuffId = spec.AttachDebuffId,
            AttachDebuffSeconds = spec.AttachDebuffSeconds,
            SourceItemId = itemId,
            SkipLegacySpecDefaults = true,
        };
        _main!.AddChild(projectile);
        projectile.GlobalPosition = origin;
        return projectile;
    }

    /// <summary>
    /// Vanilla Projectile 399 Kill_Inner: 6 Projectiles 400-402 fire flakes with
    /// damage*0.5, aiStyle 14 (life 360=6s, pierce 3, gravity +0.2 after 5 ticks,
    /// terrain bounce 0.5 + 0.97 ground drag), OnFire 3-6s on hit.
    /// </summary>
    internal void SpawnMolotovFire(Vector3 position, Vector3 velocity, int damage,
        int armorPenetration)
    {
        if (_main == null || _main.Network?.IsClient == true) return;
        const float pxWorld = ThrownPxWorld;
        int fireDamage = Math.Max(1, damage / 2);
        Vector3 oldPx = velocity / ThrownPxPerTickToWorldPerSec;
        for (int i = 0; i < 6; i++)
        {
            int fireType = 400 + GD.RandRange(0, 2);
            float spreadX = -oldPx.X * (float)GD.RandRange(20, 49) * 0.01f +
                (float)GD.RandRange(-20, 20) * 0.4f;
            float spreadY = -Mathf.Abs(oldPx.Y) * (float)GD.RandRange(30, 49) * 0.01f +
                (float)GD.RandRange(-20, 4) * 0.4f;
            float spreadZ = -oldPx.Z * (float)GD.RandRange(20, 49) * 0.01f +
                (float)GD.RandRange(-20, 20) * 0.4f;
            Vector3 spread = new(spreadX, spreadY + 2f, spreadZ);
            float speedPx = spread.Length();
            if (speedPx < 0.05f)
            {
                spread = Vector3.Up;
                speedPx = 2f;
            }
            Vector3 dir = spread.Normalized();
            Vector3 origin = position + dir * (Mathf.Min(2f, speedPx) * pxWorld);
            var fire = new MagicProjectile
            {
                Name = "MolotovFire",
                OwnerPlayer = this,
                Velocity = dir * (speedPx * ThrownPxPerTickToWorldPerSec),
                Damage = fireDamage,
                CritChance = 0,
                ApplyDamageVariance = true,
                PierceRemaining = 3,
                Knockback = 0f,
                BoltColor = new Color(1f, 0.58f, 0.2f),
                Kind = DamageType.Ranged,
                SpriteName = $"Projectile_{fireType}",
                SpriteFrames = 1,
                SpritePixelWorldSize = pxWorld,
                SpriteFps = 8f,
                LifeSeconds = 360f / 60f,
                CollisionRadius = 0.35f,
                GravityScale = 0.2f * pxWorld * 3600f / 9.8f,
                GravityDelaySeconds = 5f / 60f,
                MaxFallSpeed = 30f,
                BounceOnTerrain = true,
                MaxTerrainBounces = -1,
                TerrainBounceDamping = 0.5f,
                TerrainBounceMinSpeedPx = 1f,
                TerrainGroundFrictionPerTick = 0.97f,
                DieOnTerrain = true,
                HitBuffId = "OnFire",
                HitBuffSeconds = (float)GD.RandRange(3, 6),
                ArmorPenetration = armorPenetration,
                SourceItemId = "MolotovFire",
                SkipLegacySpecDefaults = true,
            };
            _main.AddChild(fire);
            fire.GlobalPosition = origin;
            MolotovFireSpawnedForTest++;
        }
        MolotovBurstsForTest++;
    }

    /// <summary>
    /// Vanilla Projectile 69/70/621 Kill_Inner WorldGen.Convert: HolyWater spreads
    /// Hallow (type 2), UnholyWater spreads Corruption (type 1), BloodWater spreads
    /// Crimson (type 4), radius 4 around the shatter point.
    /// </summary>
    public int ConvertWaterFlaskAt(string itemId, Vector3 worldPosition)
    {
        if (_main?.Terrain == null) return 0;
        string mode = itemId switch
        {
            "HolyWater" => "Hallow",
            "UnholyWater" => "Corruption",
            "BloodWater" => "Crimson",
            _ => string.Empty,
        };
        if (string.IsNullOrEmpty(mode)) return 0;
        var progress = _main.GetNodeOrNull<WorldProgress>("WorldProgress");
        if (progress == null) return 0;
        Vector3I cell = (Vector3I)_main.Terrain.ToLocal(worldPosition).Floor();
        int converted = progress.ConvertArea(cell, 4, mode);
        LastWaterFlaskConvertedCells = converted;
        WaterFlaskConversionsForTest++;
        return converted;
    }

    /// <summary>
    /// Vanilla Shadowflame Knife (Item 3054 / Projectile 497): reusable thrown melee
    /// weapon, useTime 12, shootSpeed 13, damage 43, crit +3, KB 5.75; aiStyle2 knife
    /// with +0.5 gravity / 0.99 drag after 30 ticks, reflects *-0.9 on entity hit while
    /// penetrate != 1, resets ai[0]=25 and applies ShadowFlame 60-180 ticks (1-3s).
    /// </summary>
    private bool TryUseShadowFlameKnife(int baseDamage, int weaponCritBonus)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        _useCooldown = Mathf.Max(_useCooldown, 12f / 60f * useSpeedMult);
        _swingDuration = 12f / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_camera3D == null || _main == null) return true;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        int damage = ComputeMeleeDamage(baseDamage);
        int crit = MeleeCritChance + SelectedItemCriticalBonus + weaponCritBonus;
        float knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 5.75f);
        var knife = new MagicProjectile
        {
            Name = "ShadowFlameKnifeProjectile",
            Position = origin,
            Velocity = forward * (13f * ThrownPxPerTickToWorldPerSec),
            Damage = damage,
            CritChance = crit,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Melee,
            SpriteName = "Projectile_497",
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = ThrownPxWorld,
            SpriteFps = 8f,
            LifeSeconds = 60f,
            CollisionRadius = 0.45f,
            Knockback = knockback,
            BoltColor = new Color(0.62f, 0.30f, 0.85f),
            PierceRemaining = 3,
            GravityScale = 0.5f * ThrownPxWorld * 3600f / 9.8f,
            GravityDelaySeconds = 30f / 60f,
            AirDragPerTick = 0.99f,
            MaxFallSpeed = 32f * ThrownPxWorld * 60f,
            DieOnTerrain = true,
            ReflectOnEntityHit = true,
            EntityHitVelocityScale = 0.9f,
            ResetGravityDelayOnEntityHit = true,
            EntityHitGravityDelayTicks = 25f,
            HitBuffId = "ShadowFlame",
            HitBuffSeconds = 1f,
            HitBuffSecondsMax = 3f,
            SourceItemId = "ShadowFlameKnife",
            SkipLegacySpecDefaults = true,
        };
        _main.AddChild(knife);
        knife.GlobalPosition = origin;
        ShadowFlameKnivesThrownForTest++;
        PlayItemUseOrSound("ShadowFlameKnife", "Item_1");
        return true;
    }

    /// <summary>Deterministic test/showcase hook: spawn a configured thrown consumable projectile.</summary>
    public MagicProjectile? ThrowThrownConsumableForTest(string itemId, Vector3 origin,
        Vector3 direction, int baseDamage, int critChance)
    {
        if (_main == null || !ThrownConsumables.TryGetValue(itemId, out var spec)) return null;
        Vector3 dir = direction.LengthSquared() > 0.0001f
            ? direction.Normalized() : Vector3.Forward;
        float knockback = ItemRegistry.Exists(itemId)
            ? ItemRegistry.Get(itemId).KnockBack ?? 0f : 0f;
        return CreateThrownConsumableProjectile(itemId, spec, origin, dir,
            ComputeRangedDamage(baseDamage), critChance, knockback);
    }
}
