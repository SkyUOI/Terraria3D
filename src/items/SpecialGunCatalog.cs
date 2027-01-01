using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>Vanilla 1.4.6.2 special gun projectile metadata (Projectile.SetDefaults).</summary>
public sealed class SpecialGunProjectileSpec
{
    public int ProjectileId { get; init; }
    public int ExtraUpdates { get; init; }
    public int TimeLeftUpdates { get; init; } = 3600;
    public int Pierce { get; init; } = 1;
    public int GravityDelayUpdates { get; init; } = -1;
    public float GravityPxPerUpdateSquared { get; init; }
    public float GravityHorizontalDragPerUpdate { get; init; } = 1f;
    public bool TileCollide { get; init; } = true;
    public bool SticksToTiles { get; init; }
    public float CollisionRadius { get; init; } = 0.4f;
    public string SpriteName { get; init; } = "";
    public int SpriteFrames { get; init; } = 1;
    public float PixelWorldSize { get; init; } = 0.045f;
    public Color Color { get; init; } = new(1f, 0.86f, 0.35f);
    public Color ExplosionColor { get; init; } = new(1f, 0.62f, 0.2f);
    /// <summary>Explosion width in pixels; half is the 3D sphere radius.</summary>
    public float ExplosionWidthPx { get; init; }
    public float ExplosionRadiusWorld => ExplosionWidthPx * 0.5f * SpecialGunCatalog.WorldUnitsPerPixel;
    public int MaxUpdates => Math.Max(1, ExtraUpdates + 1);
    public float LifeSeconds => TimeLeftUpdates / ((ExtraUpdates + 1) * SpecialGunCatalog.TicksPerSecond);
}

public sealed class SpecialGunAmmoInfo
{
    public string ItemId { get; init; } = "";
    public string Kind { get; init; } = "";
    public int Damage { get; init; }
    public float Knockback { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public int ProjectileId { get; init; }
    public bool Consumable { get; init; } = true;
}

public enum SpecialGunFirePattern
{
    Single,
    /// <summary>Boomstick: rand(3,5) pellets with ±35*0.04 px/tick spread.</summary>
    MultiPellets,
    /// <summary>Gatligator: pre ±50*0.03 + post ±40*0.05 spread, 1/3 chance ±40% speed jitter.</summary>
    Gatligator,
    /// <summary>Fireworks Launcher: two random Projectile 167-170 fireworks per shot.</summary>
    Fireworks,
    /// <summary>Clockwork Assault Rifle: three-round burst with escalating spread/speed.</summary>
    ClockworkBurst,
}

public sealed class SpecialGunWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ItemNumericId { get; init; }
    /// <summary>Empty for Piranha Gun (channeled, no ammo).</summary>
    public string AmmoKind { get; init; } = "";
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; }
    public int UseAnimationTicks { get; init; }
    public int ReuseDelayTicks { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public int CritBonus { get; init; }
    public bool AutoReuse { get; init; }
    public bool Channel { get; init; }
    public int ProjectileId { get; init; }
    public int SpreadRange { get; init; }
    public float SpreadFactor { get; init; }
    public float WeaponAmmoSaveChance { get; init; }
    public SpecialGunFirePattern Pattern { get; init; } = SpecialGunFirePattern.Single;
    public int MinProjectiles { get; init; } = 1;
    public int MaxProjectiles { get; init; } = 1;
    public float SpawnOffsetXRangePx { get; init; }
    public float SpawnOffsetYMinPx { get; init; }
    public float SpawnOffsetYMaxPx { get; init; }
}

public static class SpecialGunCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    // Star Cannon (197) / Super Star Cannon (4060) / Fallen Star (75).
    public const int StarCannonProjectileId = 955;
    public const int SuperStarProjectileId = 728;
    public const int SuperStarSlashProjectileId = 729;
    public const float SuperStarSlashDamageMultiplier = 0.75f;
    public const float SuperStarSlashSpeedPxPerTick = 6f;
    public const int SuperStarSlashExtraUpdates = 2;
    public const int SuperStarSlashTimeLeftUpdates = 30; // 10 * MaxUpdates
    public const float SuperStarSlashSpawnOffsetPx = 120f; // vector * 20 at 6 px/tick

    // Piranha Gun (1156) / Projectile 190.
    public const int PiranhaProjectileId = 190;
    public const int PiranhaMaxActive = 3;
    public const float PiranhaInitialSpeedPxPerTick = 14f;
    public const float PiranhaHomingSpeedPxPerTick = 16f;
    public const float PiranhaReturnSpeedPxPerTick = 20f;
    public const float PiranhaAttachDistancePx = 16f;
    public const float PiranhaTargetRangePx = 1500f;
    public const float PiranhaKillDistancePx = 2000f;
    public const float PiranhaSeekRangePx = 3000f;
    public const float PiranhaReturnKillDistancePx = 70f;
    public const int PiranhaLocalImmunityTicks = 14;
    public const int PiranhaTimeLeftUpdates = 3600;
    public const int PiranhaSpreadRange = 40;
    public const float PiranhaSpreadFactor = 0.05f;
    public const float PiranhaBuffMinSeconds = 4f;
    public const float PiranhaBuffMaxSeconds = 6f;

    // Dart Pistol (3007) / Dart Rifle (3008) and darts (1310/3009/3010/3011).
    public const int PoisonDartProjectileId = 267;
    public const int CrystalDartProjectileId = 477;
    public const int CursedDartProjectileId = 478;
    public const int IchorDartProjectileId = 479;
    public const int CursedDartFlameProjectileId = 480;
    public const int DartGravityDelayUpdates = 20;
    public const float DartGravityPxPerUpdateSquared = 0.075f;
    public const float CursedDartTrailDamageMultiplier = 0.8f;
    public const float CursedDartTrailKnockbackMultiplier = 0.5f;
    public const int CursedDartTrailTimeLeftPenalty = 20;
    public const int CursedDartTrailMinTimeLeft = 40;
    public const int CursedInfernoBuffMinSeconds = 3;
    public const int CursedInfernoBuffMaxSeconds = 6;
    public const int IchorBuffMinSeconds = 7;
    public const int IchorBuffMaxSeconds = 14;
    public const int IchorSplitThresholdMin = 5;
    public const int IchorSplitThresholdMax = 29;
    public const float IchorSplitDamageMultiplier = 0.9f;
    public const int IchorSplitMinChildren = 2;
    public const int IchorSplitMaxBaseChildren = 3;
    public const float IchorSplitExtraChildChance = 0.25f;
    public const int IchorChildSplitState = -1000;
    public const float CrystalRetargetMinPx = 20f;
    public const float CrystalRetargetMaxPx = 700f;
    public const int PoisonedBuffMinSeconds = 30;
    public const int PoisonedBuffMaxSeconds = 60;

    // Nail Gun (3107) / Nail (3108) / Projectile 514.
    public const int NailProjectileId = 514;
    public const float NailHitDamageMultiplier = 0.15f;
    public const float NailExplosionDamageMultiplier = 1.35f;
    public const float NailExplosionWidthPx = 112f;
    public const int NailFallExplosionDelayTicks = 90;
    public const float NailFallSpeedPxPerTick = 3f;
    public const float NailFallDecayPerTick = 0.6f;
    public const int NailGravityDelayTicks = 20;
    public const float NailGravityPxPerUpdateSquared = 0.1f;
    public const float NailHorizontalDragPerTick = 0.992f;

    // Stynger (1258) / Stynger Bolt (1261) / Projectile 246 + 249.
    public const int StyngerProjectileId = 246;
    public const int StyngerShrapnelProjectileId = 249;
    public const float StyngerExplosionWidthPx = 150f;
    public const float StyngerShrapnelExplosionWidthPx = 100f;
    public const int StyngerShrapnelMinCount = 2;
    public const int StyngerShrapnelMaxCount = 5;
    public const float StyngerShrapnelSpeedPxPerTick = 8f;
    public const int StyngerGravityDelayUpdates = 60;
    public const float StyngerGravityPxPerUpdateSquared = 0.15f;
    public const float StyngerShrapnelGravityPxPerUpdateSquared = 0.25f;
    public const int StyngerSpreadRange = 40;
    public const float StyngerSpreadFactor = 0.01f;
    public const float StyngerSpawnOffsetXFactor = 0.05f;
    public const int StyngerSpawnOffsetXRandMin = -40;
    public const int StyngerSpawnOffsetXRandMax = 40;
    public const float StyngerSpawnOffsetYFactor = 0.05f;
    public const int StyngerSpawnOffsetYRandMin = -45;
    public const int StyngerSpawnOffsetYRandMax = 35;

    // Blowpipe (281) / Blowgun (986) / Seed (283) / Projectile 51.
    public const int SeedProjectileId = 51;
    // Snowball Cannon (1319) / Snowball (949) / Projectile 166.
    public const int SnowballProjectileId = 166;
    public const int SnowballGravityDelayUpdates = 20;
    public const float SnowballGravityPxPerUpdateSquared = 0.3f;
    public const float SnowballGravityHorizontalDrag = 0.98f;
    // Classic bullet guns.
    public const int BulletProjectileId = 14;
    // Clockwork Assault Rifle (434): Item.cs useAnimation 12, useTime 4, reuseDelay 14;
    // Player.cs 40249 burst branches use absolute itemAnimation thresholds <10 and <5.
    public const int ClockworkBurstShotCount = 3;
    public const int ClockworkUseTimeTicks = 4;
    public const int ClockworkUseAnimationTicks = 12;
    public const int ClockworkReuseDelayTicks = 14;
    public const int ClockworkSecondBranchAnimationThreshold = 10;
    public const int ClockworkThirdBranchAnimationThreshold = 5;
    public const int ClockworkSecondSpreadRange = 20;
    public const int ClockworkThirdSpreadRange = 40;
    public const float ClockworkSpreadFactor = 0.01f;
    public const float ClockworkSecondSpeedMultiplier = 1.05f;
    public const float ClockworkThirdSpeedMultiplier = 1.1f;
    public const int BoomstickSpreadRange = 35;
    public const float BoomstickSpreadFactor = 0.04f;
    public const int BoomstickMinPellets = 3;
    public const int BoomstickMaxPellets = 4;
    public const int GatligatorPreSpreadRange = 50;
    public const float GatligatorPreSpreadFactor = 0.03f;
    public const int GatligatorPostSpreadRange = 40;
    public const float GatligatorPostSpreadFactor = 0.05f;
    public const int GatligatorSpeedJitterRange = 30;
    public const float GatligatorSpeedJitterFactor = 0.02f;
    // Flare Gun (930) / flares / Projectile 163/310/1008-1011 (aiStyle33).
    public const int FlareProjectileId = 163;
    public const int BlueFlareProjectileId = 310;
    public const int FlareTimeLeftUpdates = 36000;
    public const int FlareGravityDelayUpdates = 30;
    public const float FlareGravityPxPerUpdateSquared = 0.09f;
    public const float FlareDebuffSeconds = 25f;
    // Fireworks Launcher (3546) / Projectile 167-170 (aiStyle34).
    public const int FireworksFirstProjectileId = 167;
    public const int FireworksLastProjectileId = 170;
    public const int FireworksTimeLeftUpdates = 45;
    public const int FireworksMinProjectiles = 2;
    public const int FireworksMaxProjectiles = 2;
    public const int FireworksSpreadRange = 40;
    public const float FireworksSpreadFactor = 0.05f;
    // Painter Paintball Gun (3350) / Projectile 587.
    public const int PaintballProjectileId = 587;
    // Water Gun (2272) / Projectile 358 and Shimmer Gun (5495) / Projectile 1042 (aiStyle60).
    public const int WaterProjectileId = 358;
    public const int ShimmerProjectileId = 1042;
    public const int WaterStreamTimeLeftUpdates = 67; // scale 1.0 - 0.015/update reaches 0
    public const int ShimmerGravityDelayUpdates = 30;
    public const float ShimmerGravityPxPerUpdateSquared = 0.1f;
    public const float WetBuffSeconds = 25f;
    public const float ShimmerBuffSeconds = 100f / 60f;

    private static readonly Dictionary<int, SpecialGunProjectileSpec> ProjectileSpecs = BuildSpecs();
    private static readonly Dictionary<string, SpecialGunAmmoInfo> Ammo = BuildAmmo();
    private static readonly Dictionary<string, SpecialGunWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SpecialGunWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, SpecialGunWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out SpecialGunWeaponDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool TryGetAmmo(string? itemId, out SpecialGunAmmoInfo info)
    {
        info = null!;
        if (string.IsNullOrEmpty(itemId)) return false;
        if (Ammo.TryGetValue(itemId!, out var local))
        {
            info = local;
            return true;
        }
        // Classic bullet guns reuse the canonical bullet table (MusketBall etc).
        if (SpecialRangedWeaponCatalog.TryGetAmmo(itemId, out var ranged) && ranged.Kind == "bullet")
        {
            info = new SpecialGunAmmoInfo
            {
                ItemId = ranged.ItemId,
                Kind = "bullet",
                Damage = ranged.Damage,
                Knockback = ranged.Knockback,
                ShootSpeedPxPerTick = ranged.ShootSpeedPxPerTick,
                ProjectileId = ranged.ProjectileId > 0 ? ranged.ProjectileId : BulletProjectileId,
                Consumable = ranged.Consumable,
            };
            return true;
        }
        return false;
    }

    public static SpecialGunProjectileSpec GetProjectileSpec(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec) ? spec : ProjectileSpecs[955];

    public static float PxPerTickToWorldPerSec(float pxPerTick, int maxUpdates = 1) =>
        pxPerTick * Math.Max(1, maxUpdates) * WorldUnitsPerPixel * TicksPerSecond;

    private static Dictionary<int, SpecialGunProjectileSpec> BuildSpecs()
    {
        var specs = new[]
        {
            // Projectile 14 Bullet: width4, aiStyle1, penetrate1, light0.5, extraUpdates1,
            // scale1.2, timeLeft600, ranged.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 14, ExtraUpdates = 1, TimeLeftUpdates = 600, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.28f,
                SpriteName = "Projectile_14", PixelWorldSize = 0.0375f,
                Color = new Color(1f, 0.86f, 0.35f), ExplosionColor = new Color(1f, 0.62f, 0.2f),
            },
            // Projectile 242 BulletHighVelocity: width4, penetrate3, extraUpdates7,
            // timeLeft600, ignoreWater, local immunity.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 242, ExtraUpdates = 7, TimeLeftUpdates = 600, Pierce = 3,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.34f,
                SpriteName = "Projectile_242", PixelWorldSize = 0.036875f,
                Color = new Color(1f, 0.95f, 0.55f), ExplosionColor = new Color(1f, 0.85f, 0.35f),
            },
            // Projectile 51 Seed: width8 height8, aiStyle1, ranged, friendly, no gravity,
            // penetrate default 1, timeLeft default 3600.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 51, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_51", PixelWorldSize = 0.05f,
                Color = new Color(0.62f, 0.92f, 0.35f), ExplosionColor = new Color(0.62f, 0.92f, 0.35f),
            },
            // Projectile 166 Snowball: width14, aiStyle2, friendly ranged, coldDamage,
            // gravity +0.3 px/update^2 and horizontal drag 0.98 after 20 updates.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 166, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = SnowballGravityDelayUpdates,
                GravityPxPerUpdateSquared = SnowballGravityPxPerUpdateSquared,
                GravityHorizontalDragPerUpdate = SnowballGravityHorizontalDrag,
                TileCollide = true, CollisionRadius = 0.45f,
                SpriteName = "Projectile_166", PixelWorldSize = 0.05f,
                Color = new Color(0.75f, 0.92f, 1f), ExplosionColor = new Color(0.75f, 0.92f, 1f),
            },
            // Projectile 955 StarCannonStar: width18, aiStyle5, penetrate -1, light1, ranged,
            // timeLeft default 3600, tileCollide true, no gravity.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 955, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = -1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.45f,
                SpriteName = "Projectile_955", PixelWorldSize = 0.055f,
                Color = new Color(1f, 0.86f, 0.35f), ExplosionColor = new Color(1f, 0.82f, 0.3f),
            },
            // Projectile 728 SuperStar: width24, aiStyle151, penetrate -1, tileCollide true,
            // usesLocalNPCImmunity, timeLeft default 3600.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 728, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = -1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.5f,
                SpriteName = "Projectile_728", PixelWorldSize = 0.055f,
                Color = new Color(1f, 0.88f, 0.4f), ExplosionColor = new Color(1f, 0.82f, 0.3f),
            },
            // Projectile 729 SuperStarSlash: width20, aiStyle152, penetrate -1, tileCollide false,
            // ignoreWater true, extraUpdates2, timeLeft 10*MaxUpdates=30 updates.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 729, ExtraUpdates = 2, TimeLeftUpdates = 30, Pierce = -1,
                GravityDelayUpdates = -1, TileCollide = false, CollisionRadius = 0.75f,
                SpriteName = "Projectile_729", PixelWorldSize = 0.04f,
                Color = new Color(1f, 0.9f, 0.45f), ExplosionColor = new Color(1f, 0.82f, 0.3f),
            },
            // Projectile 267 PoisonDart: width14, aiStyle1, ranged, timeLeft 3600, gravity after 20.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 267, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = DartGravityDelayUpdates,
                GravityPxPerUpdateSquared = DartGravityPxPerUpdateSquared,
                TileCollide = true, CollisionRadius = 0.35f,
                SpriteName = "Projectile_267", PixelWorldSize = 0.045f,
                Color = new Color(0.55f, 0.95f, 0.35f), ExplosionColor = new Color(0.55f, 0.95f, 0.35f),
            },
            // Projectile 477 CrystalDart: width14, penetrate5, extraUpdates1, no gravity.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 477, ExtraUpdates = 1, TimeLeftUpdates = 3600, Pierce = 5,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.35f,
                SpriteName = "Projectile_477", PixelWorldSize = 0.045f,
                Color = new Color(0.85f, 0.65f, 1f), ExplosionColor = new Color(0.85f, 0.65f, 1f),
            },
            // Projectile 478 CursedDart: width14, penetrate3, timeLeft300, gravity after20.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 478, ExtraUpdates = 0, TimeLeftUpdates = 300, Pierce = 3,
                GravityDelayUpdates = DartGravityDelayUpdates,
                GravityPxPerUpdateSquared = DartGravityPxPerUpdateSquared,
                TileCollide = true, CollisionRadius = 0.35f,
                SpriteName = "Projectile_478", PixelWorldSize = 0.045f,
                Color = new Color(0.68f, 0.35f, 0.98f), ExplosionColor = new Color(0.68f, 0.35f, 0.98f),
            },
            // Projectile 479 IchorDart: width14, aiStyle1, timeLeft3600, gravity after20.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 479, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = DartGravityDelayUpdates,
                GravityPxPerUpdateSquared = DartGravityPxPerUpdateSquared,
                TileCollide = true, CollisionRadius = 0.35f,
                SpriteName = "Projectile_479", PixelWorldSize = 0.045f,
                Color = new Color(1f, 0.78f, 0.25f), ExplosionColor = new Color(1f, 0.78f, 0.25f),
            },
            // Projectile 480 CursedDartFlame: width12, aiStyle14, penetrate1, timeLeft180,
            // stationary lingering cursed flame (no gravity).
            new SpecialGunProjectileSpec
            {
                ProjectileId = 480, ExtraUpdates = 0, TimeLeftUpdates = 180, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = false, CollisionRadius = 0.55f,
                SpriteName = "Projectile_480", PixelWorldSize = 0.045f,
                Color = new Color(0.68f, 0.35f, 0.98f), ExplosionColor = new Color(0.68f, 0.35f, 0.98f),
            },
            // Projectile 514 NailFriendly: width10, aiStyle93, penetrate3, ranged,
            // timeLeft default 3600.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 514, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 3,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.32f,
                SpriteName = "Projectile_514", PixelWorldSize = 0.05f,
                Color = new Color(0.85f, 0.52f, 0.46f), ExplosionColor = new Color(1f, 0.35f, 0.2f),
                ExplosionWidthPx = NailExplosionWidthPx,
            },
            // Projectile 246 Stynger: width10, aiStyle1, ranged, extraUpdates1,
            // gravity +0.15 after 60 updates; death expands 150x150 and spawns 2-5 shrapnel.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 246, ExtraUpdates = 1, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = StyngerGravityDelayUpdates,
                GravityPxPerUpdateSquared = StyngerGravityPxPerUpdateSquared,
                TileCollide = true, CollisionRadius = 0.42f,
                SpriteName = "Projectile_246", PixelWorldSize = 0.045f,
                Color = new Color(1f, 0.58f, 0.22f), ExplosionColor = new Color(1f, 0.52f, 0.16f),
                ExplosionWidthPx = StyngerExplosionWidthPx,
            },
            // Projectile 249 StyngerShrapnel: width12, aiStyle2, ranged, gravity +0.25
            // immediately, 5-frame sprite; death expands 100x100.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 249, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = 0,
                GravityPxPerUpdateSquared = StyngerShrapnelGravityPxPerUpdateSquared,
                TileCollide = true, CollisionRadius = 0.35f,
                SpriteName = "Projectile_249", SpriteFrames = 5, PixelWorldSize = 0.045f,
                Color = new Color(1f, 0.62f, 0.24f), ExplosionColor = new Color(1f, 0.52f, 0.16f),
                ExplosionWidthPx = StyngerShrapnelExplosionWidthPx,
            },
            // Projectile 163/310/1008-1011 Flare variants: width6, aiStyle33, friendly,
            // penetrate -1, timeLeft36000, gravity +0.09 after 30 updates, sticks on tile.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 163, ExtraUpdates = 0, TimeLeftUpdates = FlareTimeLeftUpdates, Pierce = -1,
                GravityDelayUpdates = FlareGravityDelayUpdates,
                GravityPxPerUpdateSquared = FlareGravityPxPerUpdateSquared,
                TileCollide = true, SticksToTiles = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_163", PixelWorldSize = 0.05f,
                Color = new Color(1f, 0.28f, 0.22f), ExplosionColor = new Color(1f, 0.28f, 0.22f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 310, ExtraUpdates = 0, TimeLeftUpdates = FlareTimeLeftUpdates, Pierce = -1,
                GravityDelayUpdates = FlareGravityDelayUpdates,
                GravityPxPerUpdateSquared = FlareGravityPxPerUpdateSquared,
                TileCollide = true, SticksToTiles = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_310", PixelWorldSize = 0.05f,
                Color = new Color(0.3f, 0.58f, 1f), ExplosionColor = new Color(0.3f, 0.58f, 1f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 1008, ExtraUpdates = 0, TimeLeftUpdates = FlareTimeLeftUpdates, Pierce = -1,
                GravityDelayUpdates = FlareGravityDelayUpdates,
                GravityPxPerUpdateSquared = FlareGravityPxPerUpdateSquared,
                TileCollide = true, SticksToTiles = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_1008", PixelWorldSize = 0.05f,
                Color = new Color(1f, 0.88f, 0.35f), ExplosionColor = new Color(1f, 0.88f, 0.35f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 1009, ExtraUpdates = 0, TimeLeftUpdates = FlareTimeLeftUpdates, Pierce = -1,
                GravityDelayUpdates = FlareGravityDelayUpdates,
                GravityPxPerUpdateSquared = FlareGravityPxPerUpdateSquared,
                TileCollide = true, SticksToTiles = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_1009", PixelWorldSize = 0.05f,
                Color = new Color(0.55f, 1f, 0.3f), ExplosionColor = new Color(0.55f, 1f, 0.3f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 1010, ExtraUpdates = 0, TimeLeftUpdates = FlareTimeLeftUpdates, Pierce = -1,
                GravityDelayUpdates = FlareGravityDelayUpdates,
                GravityPxPerUpdateSquared = FlareGravityPxPerUpdateSquared,
                TileCollide = true, SticksToTiles = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_1010", PixelWorldSize = 0.05f,
                Color = new Color(1f, 0.45f, 0.95f), ExplosionColor = new Color(1f, 0.45f, 0.95f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 1011, ExtraUpdates = 0, TimeLeftUpdates = FlareTimeLeftUpdates, Pierce = -1,
                GravityDelayUpdates = FlareGravityDelayUpdates,
                GravityPxPerUpdateSquared = FlareGravityPxPerUpdateSquared,
                TileCollide = true, SticksToTiles = true, CollisionRadius = 0.25f,
                SpriteName = "Projectile_1011", PixelWorldSize = 0.05f,
                Color = new Color(0.95f, 0.55f, 1f), ExplosionColor = new Color(0.95f, 0.55f, 1f),
            },
            // Projectile 167-170 Fireworks: width14, aiStyle34, friendly ranged, timeLeft45=0.75s.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 167, ExtraUpdates = 0, TimeLeftUpdates = FireworksTimeLeftUpdates, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.4f,
                SpriteName = "Projectile_167", PixelWorldSize = 0.045f,
                Color = new Color(1f, 0.3f, 0.28f), ExplosionColor = new Color(1f, 0.3f, 0.28f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 168, ExtraUpdates = 0, TimeLeftUpdates = FireworksTimeLeftUpdates, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.4f,
                SpriteName = "Projectile_168", PixelWorldSize = 0.045f,
                Color = new Color(0.4f, 1f, 0.45f), ExplosionColor = new Color(0.4f, 1f, 0.45f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 169, ExtraUpdates = 0, TimeLeftUpdates = FireworksTimeLeftUpdates, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.4f,
                SpriteName = "Projectile_169", PixelWorldSize = 0.045f,
                Color = new Color(0.4f, 0.58f, 1f), ExplosionColor = new Color(0.4f, 0.58f, 1f),
            },
            new SpecialGunProjectileSpec
            {
                ProjectileId = 170, ExtraUpdates = 0, TimeLeftUpdates = FireworksTimeLeftUpdates, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.4f,
                SpriteName = "Projectile_170", PixelWorldSize = 0.045f,
                Color = new Color(1f, 0.9f, 0.35f), ExplosionColor = new Color(1f, 0.9f, 0.35f),
            },
            // Projectile 587 Paintball: width10, aiStyle1, friendly ranged, timeLeft default 3600.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 587, ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.3f,
                SpriteName = "Projectile_587", PixelWorldSize = 0.05f,
                Color = new Color(1f, 0.35f, 0.6f), ExplosionColor = new Color(1f, 0.35f, 0.6f),
            },
            // Projectile 358 Water stream: width18, aiStyle60, extraUpdates2, penetrate -1,
            // scale shrinks 0.015/update from 1 => 67 updates; 1x1 transparent vanilla sprite.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 358, ExtraUpdates = 2, TimeLeftUpdates = WaterStreamTimeLeftUpdates,
                Pierce = -1, GravityDelayUpdates = -1, TileCollide = true, CollisionRadius = 0.55f,
                SpriteName = "", PixelWorldSize = 0.05f,
                Color = new Color(0.35f, 0.72f, 1f), ExplosionColor = new Color(0.35f, 0.72f, 1f),
            },
            // Projectile 1042 Shimmer stream: width18, aiStyle60, extraUpdates2, penetrate -1,
            // gravity +0.1/update^2 after 30 updates (ai[1]=1), 1x1 transparent vanilla sprite.
            new SpecialGunProjectileSpec
            {
                ProjectileId = 1042, ExtraUpdates = 2, TimeLeftUpdates = WaterStreamTimeLeftUpdates,
                Pierce = -1, GravityDelayUpdates = ShimmerGravityDelayUpdates,
                GravityPxPerUpdateSquared = ShimmerGravityPxPerUpdateSquared,
                TileCollide = true, CollisionRadius = 0.55f,
                SpriteName = "", PixelWorldSize = 0.05f,
                Color = new Color(0.95f, 0.45f, 0.95f), ExplosionColor = new Color(0.95f, 0.45f, 0.95f),
            },
        };
        var map = new Dictionary<int, SpecialGunProjectileSpec>(specs.Length);
        foreach (var spec in specs)
            map[spec.ProjectileId] = spec;
        return map;
    }

    private static Dictionary<string, SpecialGunAmmoInfo> BuildAmmo()
    {
        var list = new List<SpecialGunAmmoInfo>
        {
            // Item 75 FallenStar: ammo FallenStar, no damage/shootSpeed/knockback fields.
            new() { ItemId = "FallenStar", Kind = "star", Damage = 0, Knockback = 0f, ShootSpeedPxPerTick = 0f },
            // Dart ammo: ItemID 1310/3009/3010/3011.
            new() { ItemId = "PoisonDart", Kind = "dart", Damage = 10, Knockback = 2f, ShootSpeedPxPerTick = 2f, ProjectileId = 267 },
            new() { ItemId = "CrystalDart", Kind = "dart", Damage = 14, Knockback = 3.5f, ShootSpeedPxPerTick = 1f, ProjectileId = 477 },
            new() { ItemId = "CursedDart", Kind = "dart", Damage = 9, Knockback = 2.2f, ShootSpeedPxPerTick = 3f, ProjectileId = 478 },
            new() { ItemId = "IchorDart", Kind = "dart", Damage = 10, Knockback = 2.5f, ShootSpeedPxPerTick = 3f, ProjectileId = 479 },
            // Item 3108 Nail: shootSpeed6, shoot514, damage30, knockBack3.
            new() { ItemId = "Nail", Kind = "nail", Damage = 30, Knockback = 3f, ShootSpeedPxPerTick = 6f, ProjectileId = 514 },
            // Item 1261 StyngerBolt: shootSpeed2, shoot246, damage17, knockBack1.
            new() { ItemId = "StyngerBolt", Kind = "stynger", Damage = 17, Knockback = 1f, ShootSpeedPxPerTick = 2f, ProjectileId = 246 },
            // Item 283 Seed: shoot51, ammo Dart, damage4, ranged, consumable, no kb/shootSpeed.
            new() { ItemId = "Seed", Kind = "dart", Damage = 4, Knockback = 0f, ShootSpeedPxPerTick = 0f, ProjectileId = 51 },
            // Item 949 Snowball: shootSpeed7, shoot166, ammo Snowball, damage8, knockBack5.75.
            new() { ItemId = "Snowball", Kind = "snowball", Damage = 8, Knockback = 5.75f, ShootSpeedPxPerTick = 7f, ProjectileId = 166 },
            // Flare ammo: items 931/1614/5377/5378/5379/5380, damage1, kb1.5, shootSpeed6.
            new() { ItemId = "Flare", Kind = "flare", Damage = 1, Knockback = 1.5f, ShootSpeedPxPerTick = 6f, ProjectileId = 163 },
            new() { ItemId = "BlueFlare", Kind = "flare", Damage = 1, Knockback = 1.5f, ShootSpeedPxPerTick = 6f, ProjectileId = 310 },
            new() { ItemId = "SpelunkerFlare", Kind = "flare", Damage = 1, Knockback = 1.5f, ShootSpeedPxPerTick = 6f, ProjectileId = 1008 },
            new() { ItemId = "CursedFlare", Kind = "flare", Damage = 1, Knockback = 1.5f, ShootSpeedPxPerTick = 6f, ProjectileId = 1009 },
            new() { ItemId = "RainbowFlare", Kind = "flare", Damage = 1, Knockback = 1.5f, ShootSpeedPxPerTick = 6f, ProjectileId = 1010 },
            new() { ItemId = "ShimmerFlare", Kind = "flare", Damage = 1, Knockback = 1.5f, ShootSpeedPxPerTick = 6f, ProjectileId = 1011 },
            // Rocket ammo (13 items with AmmoID.Rocket; damage/knockback from Item.cs).
            new() { ItemId = "RocketI", Kind = "rocket", Damage = 40, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "RocketII", Kind = "rocket", Damage = 40, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "RocketIII", Kind = "rocket", Damage = 65, Knockback = 6f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "RocketIV", Kind = "rocket", Damage = 65, Knockback = 6f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "ClusterRocketI", Kind = "rocket", Damage = 50, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "ClusterRocketII", Kind = "rocket", Damage = 50, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "WetRocket", Kind = "rocket", Damage = 40, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "LavaRocket", Kind = "rocket", Damage = 40, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "HoneyRocket", Kind = "rocket", Damage = 40, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "DryRocket", Kind = "rocket", Damage = 40, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "MiniNukeI", Kind = "rocket", Damage = 75, Knockback = 4f, ShootSpeedPxPerTick = 0f },
            new() { ItemId = "MiniNukeII", Kind = "rocket", Damage = 75, Knockback = 4f, ShootSpeedPxPerTick = 0f },
        };
        var map = new Dictionary<string, SpecialGunAmmoInfo>(list.Count);
        foreach (var info in list)
            map[info.ItemId] = info;
        return map;
    }

    private static Dictionary<string, SpecialGunWeaponDefinition> Build()
    {
        var list = new List<SpecialGunWeaponDefinition>
        {
            // Item 197 StarCannon: autoReuse true, useTime/Animation 12, shoot955,
            // useAmmo FallenStar, kb3, dmg55, shootSpeed14, UseSound Item9.
            new()
            {
                ItemId = "StarCannon", ItemNumericId = 197, AmmoKind = "star",
                BaseDamage = 55, Knockback = 3f, UseTimeTicks = 12, UseAnimationTicks = 12,
                ShootSpeedPxPerTick = 14f, AutoReuse = true, ProjectileId = StarCannonProjectileId,
            },
            // Item 4060 SuperStarCannon: DefaultToRangedWeapon(728, FallenStar, 18, 20f, autoReuse),
            // SetWeaponValues(60, 5f).
            new()
            {
                ItemId = "SuperStarCannon", ItemNumericId = 4060, AmmoKind = "star",
                BaseDamage = 60, Knockback = 5f, UseTimeTicks = 18, UseAnimationTicks = 18,
                ShootSpeedPxPerTick = 20f, AutoReuse = true, ProjectileId = SuperStarProjectileId,
            },
            // Item 1156 PiranhaGun: channel true, useTime/Animation30, kb1, dmg40,
            // shoot190, shootSpeed14, no ammo; spawns up to 3 active piranhas per use.
            new()
            {
                ItemId = "PiranhaGun", ItemNumericId = 1156, AmmoKind = "",
                BaseDamage = 40, Knockback = 1f, UseTimeTicks = 30, UseAnimationTicks = 30,
                ShootSpeedPxPerTick = PiranhaInitialSpeedPxPerTick, Channel = true,
                ProjectileId = PiranhaProjectileId,
                SpreadRange = PiranhaSpreadRange, SpreadFactor = PiranhaSpreadFactor,
            },
            // Item 3007 DartPistol: autoReuse true, useTime/Animation22, shoot10,
            // useAmmo Dart, dmg28, crit0, shootSpeed13, kb3.5, UseSound Item98.
            new()
            {
                ItemId = "DartPistol", ItemNumericId = 3007, AmmoKind = "dart",
                BaseDamage = 28, Knockback = 3.5f, UseTimeTicks = 22, UseAnimationTicks = 22,
                ShootSpeedPxPerTick = 13f, AutoReuse = true, ProjectileId = 0,
            },
            // Item 3008 DartRifle: autoReuse true, useTime/Animation38, shoot10,
            // useAmmo Dart, dmg52, shootSpeed14.5, kb5.5, UseSound Item99.
            new()
            {
                ItemId = "DartRifle", ItemNumericId = 3008, AmmoKind = "dart",
                BaseDamage = 52, Knockback = 5.5f, UseTimeTicks = 38, UseAnimationTicks = 38,
                ShootSpeedPxPerTick = 14.5f, AutoReuse = true, ProjectileId = 0,
            },
            // Item 3107 NailGun: autoReuse true, useTime/Animation15, shoot514,
            // useAmmo NailFriendly, dmg85, shootSpeed10, UseSound Item108,
            // ±rand(-40,41)*0.02 px/tick spread.
            new()
            {
                ItemId = "NailGun", ItemNumericId = 3107, AmmoKind = "nail",
                BaseDamage = 85, Knockback = 0f, UseTimeTicks = 15, UseAnimationTicks = 15,
                ShootSpeedPxPerTick = 10f, AutoReuse = true, ProjectileId = NailProjectileId,
                SpreadRange = 40, SpreadFactor = 0.02f,
            },
            // Item 1258 Stynger: autoReuse true, useTime/Animation22, shoot246,
            // useAmmo StyngerBolt, dmg45, kb5, shootSpeed9, UseSound Item11;
            // velocity ±rand(-40,41)*0.01, spawn offset X ±rand*0.05, Y rand(-45,36)*0.05.
            new()
            {
                ItemId = "Stynger", ItemNumericId = 1258, AmmoKind = "stynger",
                BaseDamage = 45, Knockback = 5f, UseTimeTicks = 22, UseAnimationTicks = 22,
                ShootSpeedPxPerTick = 9f, AutoReuse = true, ProjectileId = StyngerProjectileId,
                SpreadRange = StyngerSpreadRange, SpreadFactor = StyngerSpreadFactor,
                SpawnOffsetXRangePx = StyngerSpawnOffsetXRandMax * StyngerSpawnOffsetXFactor,
                SpawnOffsetYMinPx = StyngerSpawnOffsetYRandMin * StyngerSpawnOffsetYFactor,
                SpawnOffsetYMaxPx = StyngerSpawnOffsetYRandMax * StyngerSpawnOffsetYFactor,
            },
            // Item 281 Blowpipe: autoReuse, useTime/Animation25, dmg9, kb3.5, shootSpeed11,
            // useAmmo Dart (Seed 283 or Poison/Crystal/Cursed/Ichor darts).
            new()
            {
                ItemId = "Blowpipe", ItemNumericId = 281, AmmoKind = "dart",
                BaseDamage = 9, Knockback = 3.5f, UseTimeTicks = 25, UseAnimationTicks = 25,
                ShootSpeedPxPerTick = 11f, AutoReuse = true, ProjectileId = 0,
            },
            // Item 986 Blowgun: autoReuse, useTime/Animation35, dmg27, kb4, shootSpeed13,
            // useAmmo Dart.
            new()
            {
                ItemId = "Blowgun", ItemNumericId = 986, AmmoKind = "dart",
                BaseDamage = 27, Knockback = 4f, UseTimeTicks = 35, UseAnimationTicks = 35,
                ShootSpeedPxPerTick = 13f, AutoReuse = true, ProjectileId = 0,
            },
            // Item 1319 SnowballCannon: autoReuse, useTime/Animation19, shoot166,
            // damage10, shootSpeed11, kb1, useAmmo Snowball; ±rand(-40,41)*0.02 spread.
            new()
            {
                ItemId = "SnowballCannon", ItemNumericId = 1319, AmmoKind = "snowball",
                BaseDamage = 10, Knockback = 1f, UseTimeTicks = 19, UseAnimationTicks = 19,
                ShootSpeedPxPerTick = 11f, AutoReuse = true, ProjectileId = SnowballProjectileId,
                SpreadRange = 40, SpreadFactor = 0.02f,
            },
            // Item 95 FlintlockPistol: useTime/Animation16, shoot14, Bullet ammo,
            // dmg13, shootSpeed6, kb1, crit+6.
            new()
            {
                ItemId = "FlintlockPistol", ItemNumericId = 95, AmmoKind = "bullet",
                BaseDamage = 13, Knockback = 1f, UseTimeTicks = 16, UseAnimationTicks = 16,
                ShootSpeedPxPerTick = 6f, CritBonus = 6, ProjectileId = BulletProjectileId,
            },
            // Item 96 Musket: useTime/Animation32, shoot10, Bullet ammo, dmg31,
            // shootSpeed9, kb5.25, crit+8.
            new()
            {
                ItemId = "Musket", ItemNumericId = 96, AmmoKind = "bullet",
                BaseDamage = 31, Knockback = 5.25f, UseTimeTicks = 32, UseAnimationTicks = 32,
                ShootSpeedPxPerTick = 9f, CritBonus = 8, ProjectileId = BulletProjectileId,
            },
            // Item 164 Handgun: useTime/Animation15, shoot14, Bullet ammo, dmg26,
            // shootSpeed10, kb3.
            new()
            {
                ItemId = "Handgun", ItemNumericId = 164, AmmoKind = "bullet",
                BaseDamage = 26, Knockback = 3f, UseTimeTicks = 15, UseAnimationTicks = 15,
                ShootSpeedPxPerTick = 10f, ProjectileId = BulletProjectileId,
            },
            // Item 219 PhoenixBlaster: useTime/Animation14, shoot14, Bullet ammo,
            // dmg30, shootSpeed13, kb2.
            new()
            {
                ItemId = "PhoenixBlaster", ItemNumericId = 219, AmmoKind = "bullet",
                BaseDamage = 30, Knockback = 2f, UseTimeTicks = 14, UseAnimationTicks = 14,
                ShootSpeedPxPerTick = 13f, ProjectileId = BulletProjectileId,
            },
            // Item 964 Boomstick: useTime/Animation40, shoot10, Bullet ammo, dmg14,
            // shootSpeed5.35, kb5.75; spawns rand(3,5)=3-4 bullets with ±35*0.04 spread.
            new()
            {
                ItemId = "Boomstick", ItemNumericId = 964, AmmoKind = "bullet",
                BaseDamage = 14, Knockback = 5.75f, UseTimeTicks = 40, UseAnimationTicks = 40,
                ShootSpeedPxPerTick = 5.35f, Pattern = SpecialGunFirePattern.MultiPellets,
                MinProjectiles = BoomstickMinPellets, MaxProjectiles = BoomstickMaxPellets,
                ProjectileId = BulletProjectileId,
                SpreadRange = BoomstickSpreadRange, SpreadFactor = BoomstickSpreadFactor,
            },
            // Item 1870 RedRyder: autoReuse, useTime/Animation38, shoot10, Bullet ammo,
            // dmg20, shootSpeed8, kb3.75.
            new()
            {
                ItemId = "RedRyder", ItemNumericId = 1870, AmmoKind = "bullet",
                BaseDamage = 20, Knockback = 3.75f, UseTimeTicks = 38, UseAnimationTicks = 38,
                ShootSpeedPxPerTick = 8f, AutoReuse = true, ProjectileId = BulletProjectileId,
            },
            // Item 2269 Revolver: useTime/Animation22, shoot14, Bullet ammo, dmg20,
            // shootSpeed16, kb4.5.
            new()
            {
                ItemId = "Revolver", ItemNumericId = 2269, AmmoKind = "bullet",
                BaseDamage = 20, Knockback = 4.5f, UseTimeTicks = 22, UseAnimationTicks = 22,
                ShootSpeedPxPerTick = 16f, ProjectileId = BulletProjectileId,
            },
            // Item 2270 Gatligator: autoReuse, useTime/Animation7, shoot10, Bullet ammo,
            // dmg21, shootSpeed8, kb1.5, 1/2 ammo save; pre ±50*0.03 + post ±40*0.05
            // spread and 1/3 chance ±40% velocity jitter.
            new()
            {
                ItemId = "Gatligator", ItemNumericId = 2270, AmmoKind = "bullet",
                BaseDamage = 21, Knockback = 1.5f, UseTimeTicks = 7, UseAnimationTicks = 7,
                ShootSpeedPxPerTick = 8f, AutoReuse = true, WeaponAmmoSaveChance = 0.5f,
                Pattern = SpecialGunFirePattern.Gatligator, ProjectileId = BulletProjectileId,
            },
            // Item 434 ClockworkAssaultRifle: autoReuse, useStyle5, useAnimation12,
            // useTime4, reuseDelay14, shoot10, Bullet ammo, dmg17, KB0, shootSpeed7.75,
            // noMelee, ranged. Player.cs 40249: three-round burst; only the first shot
            // (ItemAnimationJustStarted) consumes ammo (Player.cs 44792).
            new()
            {
                ItemId = "ClockworkAssaultRifle", ItemNumericId = 434, AmmoKind = "bullet",
                BaseDamage = 17, Knockback = 0f, UseTimeTicks = ClockworkUseTimeTicks,
                UseAnimationTicks = ClockworkUseAnimationTicks,
                ReuseDelayTicks = ClockworkReuseDelayTicks, ShootSpeedPxPerTick = 7.75f,
                AutoReuse = true, Pattern = SpecialGunFirePattern.ClockworkBurst,
                ProjectileId = BulletProjectileId,
            },
            // Item 930 FlareGun: useTime/Animation18, shoot163, Flare ammo, dmg2,
            // shootSpeed6, no knockback, scale0.9.
            new()
            {
                ItemId = "FlareGun", ItemNumericId = 930, AmmoKind = "flare",
                BaseDamage = 2, Knockback = 0f, UseTimeTicks = 18, UseAnimationTicks = 18,
                ShootSpeedPxPerTick = 6f, ProjectileId = 0,
            },
            // Item 3546 FireworksLauncher: autoReuse, useTime/Animation30, useAmmo Rocket,
            // shoot134 (overridden to 2x Projectile 167-170), dmg25, shootSpeed15, kb4;
            // each firework ±rand(-40,41)*0.05 spread.
            new()
            {
                ItemId = "FireworksLauncher", ItemNumericId = 3546, AmmoKind = "rocket",
                BaseDamage = 25, Knockback = 4f, UseTimeTicks = 30, UseAnimationTicks = 30,
                ShootSpeedPxPerTick = 15f, AutoReuse = true,
                Pattern = SpecialGunFirePattern.Fireworks,
                MinProjectiles = FireworksMinProjectiles, MaxProjectiles = FireworksMaxProjectiles,
                ProjectileId = FireworksFirstProjectileId,
                SpreadRange = FireworksSpreadRange, SpreadFactor = FireworksSpreadFactor,
            },
            // Item 3350 PainterPaintballGun: useTime9, useAnimation24, shoot587, dmg12,
            // crit+7, kb1.25, shootSpeed10, scale0.85; velocity ±0.5 px/tick per axis.
            new()
            {
                ItemId = "PainterPaintballGun", ItemNumericId = 3350, AmmoKind = "",
                BaseDamage = 12, Knockback = 1.25f, UseTimeTicks = 9, UseAnimationTicks = 24,
                ShootSpeedPxPerTick = 10f, CritBonus = 7, ProjectileId = PaintballProjectileId,
                SpreadRange = 1, SpreadFactor = 0.5f,
            },
            // Item 2272 WaterGun: autoReuse, useTime/Animation20, shoot358, dmg0,
            // shootSpeed11, scale0.9.
            new()
            {
                ItemId = "WaterGun", ItemNumericId = 2272, AmmoKind = "",
                BaseDamage = 0, Knockback = 0f, UseTimeTicks = 20, UseAnimationTicks = 20,
                ShootSpeedPxPerTick = 11f, AutoReuse = true, ProjectileId = WaterProjectileId,
            },
            // Item 5495 ShimmerGun: autoReuse, useTime/Animation20, shoot1042, dmg0,
            // shootSpeed10.
            new()
            {
                ItemId = "ShimmerGun", ItemNumericId = 5495, AmmoKind = "",
                BaseDamage = 0, Knockback = 0f, UseTimeTicks = 20, UseAnimationTicks = 20,
                ShootSpeedPxPerTick = 10f, AutoReuse = true, ProjectileId = ShimmerProjectileId,
            },
        };
        var map = new Dictionary<string, SpecialGunWeaponDefinition>(list.Count);
        foreach (var def in list)
            map[def.ItemId] = def;
        return map;
    }
}
