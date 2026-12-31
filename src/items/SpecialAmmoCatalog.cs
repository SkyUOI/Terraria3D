using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>Vanilla StatusNPC buff application for a special bullet/arrow projectile.</summary>
public sealed class SpecialAmmoBuffSpec
{
    public string BuffId { get; init; } = "";
    public float Seconds { get; init; }
    /// <summary>Probability in [0,1]; 1 = always.</summary>
    public float Chance { get; init; } = 1f;
    /// <summary>When &gt;= 0, applied instead when the chance roll fails (NanoBullet 60 ticks).</summary>
    public float FallbackSeconds { get; init; } = -1f;
}

/// <summary>
/// Vanilla 1.4.6.2 special ammo projectile metadata extracted from
/// Projectile.SetDefaults, StatusNPC, Damage and Kill for bullet projectile IDs
/// 14, 36, 981, 89, 90, 104, 207, 242, 279, 283-287 and 638.
/// </summary>
public sealed class SpecialAmmoProjectileSpec
{
    public int ProjectileId { get; init; }
    public int ExtraUpdates { get; init; }
    public int TimeLeftUpdates { get; init; } = 600;
    /// <summary>Projectile.SetDefaults penetrate; -1 means infinite piercing.</summary>
    public int Pierce { get; init; } = 1;
    /// <summary>Local NPC immunity cooldown in ticks; -1 = permanent once-hit (usesLocalNPCImmunity -1).</summary>
    public int LocalNpcHitCooldownTicks { get; init; } = -1;
    public float WidthPx { get; init; } = 4f;
    public float HeightPx { get; init; } = 4f;
    public float Scale { get; init; } = 1.2f;
    public bool IgnoreWater { get; init; }
    public bool TileCollide { get; init; } = true;
    public string SpriteName { get; init; } = "";
    public Color Color { get; init; } = new(1f, 0.86f, 0.35f);
    public Color ExplosionColor { get; init; } = new(1f, 0.62f, 0.2f);
    public float CollisionRadius { get; init; } = 0.28f;

    /// <summary>Damage multiplier applied after each enemy hit (MoonlordBullet 0.96).</summary>
    public float HitDamageDecay { get; init; } = 1f;
    public bool BounceOnTerrain { get; init; }
    public int MaxTerrainBounces { get; init; }
    public float BounceDamageDecay { get; init; } = 1f;
    public bool BounceConsumesPierce { get; init; }
    public bool RequirePierceAboveOneForBounce { get; init; }
    public bool RetargetOnBounce { get; init; }

    public bool Homing { get; init; }
    public float HomingRangePx { get; init; } = 300f;
    public float HomingHoldRangePx { get; init; } = 1000f;
    public int HomingBlend { get; init; } = 8;

    public bool ExplodeOnDeath { get; init; }
    public float ExplosionWidthPx { get; init; }
    public bool SpawnShardsOnDeath { get; init; }
    public int ShardProjectileId { get; init; } = 90;
    public int ShardCount { get; init; } = 2;
    public float ShardDamageMultiplier { get; init; } = 0.5f;

    /// <summary>Werewolf (NPC 104) takes 3x damage from Silver Bullet 981.</summary>
    public string NpcTypeDamageBonusTypeId { get; init; } = "";
    public int NpcTypeDamageBonusMultiplier { get; init; } = 1;

    /// <summary>PickAmmo applies 1.25x total damage for NanoBullet 285.</summary>
    public float PickAmmoDamageMultiplier { get; init; } = 1f;

    /// <summary>CrystalShard 90 aiStyle 24 slowdown per update and scale shrink after 15 updates.</summary>
    public float SlowPerUpdate { get; init; } = 1f;
    public int ShrinkAfterUpdates { get; init; } = -1;
    public float ShrinkStep { get; init; }
    public float MinScale { get; init; }
    public bool EmitsConfettiOnDeath { get; init; }

    public IReadOnlyList<SpecialAmmoBuffSpec> OnHitBuffs { get; init; } =
        Array.Empty<SpecialAmmoBuffSpec>();

    public int MaxUpdates => Math.Max(1, ExtraUpdates + 1);
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * SpecialAmmoCatalog.TicksPerSecond);
    public float PixelWorldSize => SpecialAmmoCatalog.WorldUnitsPerPixel * Scale;
    public float ExplosionRadiusWorld =>
        ExplosionWidthPx * 0.5f * SpecialAmmoCatalog.WorldUnitsPerPixel;
}

/// <summary>
/// Bullet ammo item -> vanilla projectile mapping and special bullet behavior specs.
/// Item.shoot values extracted from Item.cs SetDefaults (usingAmmo Bullet).
/// </summary>
public static class SpecialAmmoCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    public const int BulletProjectileId = 14;
    public const int MeteorShotProjectileId = 36;
    public const int SilverBulletProjectileId = 981;
    public const int CrystalBulletProjectileId = 89;
    public const int CrystalShardProjectileId = 90;
    public const int CursedBulletProjectileId = 104;
    public const int ChlorophyteBulletProjectileId = 207;
    public const int HighVelocityBulletProjectileId = 242;
    public const int IchorBulletProjectileId = 279;
    public const int VenomBulletProjectileId = 283;
    public const int PartyBulletProjectileId = 284;
    public const int NanoBulletProjectileId = 285;
    public const int ExplodingBulletProjectileId = 286;
    public const int GoldenBulletProjectileId = 287;
    public const int MoonlordBulletProjectileId = 638;

    // Projectile.cs SetDefaults / StatusNPC / Damage / Kill constants.
    public const int MeteorShotPierce = 2;
    public const int MeteorShotLocalHitCooldownTicks = 7;
    public const int CrystalShardCount = 2;
    public const float CrystalShardDamageMultiplier = 0.5f;
    public const float CrystalShardSlowPerUpdate = 0.96f;
    public const int CrystalShardShrinkAfterUpdates = 15;
    public const float CrystalShardShrinkStep = 0.05f;
    public const float CrystalShardMinScale = 0.2f;
    public const float CursedBulletBuffSeconds = 420f / 60f;
    public const float ChlorophyteHomingRangePx = 300f;
    public const float ChlorophyteHomingHoldRangePx = 1000f;
    public const int ChlorophyteHomingBlend = 8;
    public const float IchorBulletBuffSeconds = 600f / 60f;
    public const float VenomBulletBuffSeconds = 600f / 60f;
    public const float VenomBulletAcidSeconds = 120f / 60f;
    public const int PartyBulletConfettiCount = 10;
    public const float NanoBulletPickAmmoDamageMultiplier = 1.25f;
    public const float NanoBulletConfusedShortSeconds = 60f / 60f;
    public const float NanoBulletConfusedLongSeconds = 180f / 60f;
    public const float NanoBulletBounceDamageMultiplier = 0.66f;
    public const int NanoBulletMaxTerrainBounces = 1;
    public const float ExplodingBulletWidthPx = 80f;
    public const int ExplodingBulletStaticHitCooldownTicks = 60;
    public const float GoldenBulletMidasSeconds = 120f / 60f;
    public const float MoonlordBulletHitDamageDecay = 0.96f;
    public const string SilverBulletBonusNpcTypeId = "Werewolf";
    public const int SilverBulletBonusDamageMultiplier = 3;

    private static readonly Dictionary<int, SpecialAmmoProjectileSpec> ProjectileSpecs = BuildSpecs();

    /// <summary>Item.shoot for the 16 Bullet-ammo items (Item.cs SetDefaults).</summary>
    public static int ResolveBulletProjectileId(string? itemId) => itemId switch
    {
        "MusketBall" or "EndlessMusketPouch" or "TungstenBullet" => BulletProjectileId,
        "MeteorShot" => MeteorShotProjectileId,
        "SilverBullet" => SilverBulletProjectileId,
        "CrystalBullet" => CrystalBulletProjectileId,
        "CursedBullet" => CursedBulletProjectileId,
        "ChlorophyteBullet" => ChlorophyteBulletProjectileId,
        "HighVelocityBullet" => HighVelocityBulletProjectileId,
        "IchorBullet" => IchorBulletProjectileId,
        "VenomBullet" => VenomBulletProjectileId,
        "PartyBullet" => PartyBulletProjectileId,
        "NanoBullet" => NanoBulletProjectileId,
        "ExplodingBullet" => ExplodingBulletProjectileId,
        "GoldenBullet" => GoldenBulletProjectileId,
        "MoonlordBullet" => MoonlordBulletProjectileId,
        _ => 0,
    };

    public static bool IsBulletProjectile(int projectileId) => ProjectileSpecs.ContainsKey(projectileId);

    public static bool TryGetProjectileSpec(int projectileId, out SpecialAmmoProjectileSpec spec) =>
        ProjectileSpecs.TryGetValue(projectileId, out spec!);

    public static SpecialAmmoProjectileSpec GetProjectileSpec(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec)
            ? spec
            : ProjectileSpecs[BulletProjectileId];

    /// <summary>
    /// Vanilla Player.PickAmmo adds ammo damage to weapon damage, then multiplies the
    /// combined value by 1.25 when projToShoot == 285 (Nano Bullet).
    /// </summary>
    public static int ApplyPickAmmoDamageMultiplier(int projectileId, int combinedDamage)
    {
        if (!ProjectileSpecs.TryGetValue(projectileId, out var spec)) return combinedDamage;
        if (spec.PickAmmoDamageMultiplier <= 0f || Mathf.IsEqualApprox(spec.PickAmmoDamageMultiplier, 1f))
            return combinedDamage;
        return (int)(combinedDamage * spec.PickAmmoDamageMultiplier);
    }

    private static Dictionary<int, SpecialAmmoProjectileSpec> BuildSpecs()
    {
        var list = new List<SpecialAmmoProjectileSpec>
        {
            // Projectile 14 Bullet: width/height 4, penetrate 1, scale 1.2, extraUpdates 1,
            // timeLeft 600; flag3 false in AI_001 (no arrow gravity).
            new()
            {
                ProjectileId = BulletProjectileId,
                ExtraUpdates = 1, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.2f,
                SpriteName = "Projectile_14", CollisionRadius = 0.28f,
                Color = new Color(1f, 0.86f, 0.35f),
                ExplosionColor = new Color(1f, 0.62f, 0.2f),
            },
            // Projectile 36 MeteorShot: width/height 4, penetrate 2, scale 1.4, timeLeft 600,
            // extraUpdates 1, usesLocalNPCImmunity, localNPCHitCooldown 7. Tile hits while
            // penetrate > 1 decrement penetrate and reflect both axes.
            new()
            {
                ProjectileId = MeteorShotProjectileId,
                ExtraUpdates = 1, TimeLeftUpdates = 600, Pierce = MeteorShotPierce,
                LocalNpcHitCooldownTicks = MeteorShotLocalHitCooldownTicks,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.4f,
                SpriteName = "Projectile_36", CollisionRadius = 0.32f,
                Color = new Color(1f, 0.62f, 0.28f),
                ExplosionColor = new Color(1f, 0.6f, 0.25f),
                BounceOnTerrain = true, MaxTerrainBounces = 1,
                BounceConsumesPierce = true, RequirePierceAboveOneForBounce = true,
            },
            // Projectile 981 SilverBullet: width/height 4, penetrate 1, scale 1.2,
            // timeLeft 600, extraUpdates 1; Damage() line 11636 dmg *= 3 vs NPC 104 Werewolf.
            new()
            {
                ProjectileId = SilverBulletProjectileId,
                ExtraUpdates = 1, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.2f,
                SpriteName = "Projectile_981", CollisionRadius = 0.28f,
                Color = new Color(0.86f, 0.92f, 1f),
                ExplosionColor = new Color(0.86f, 0.92f, 1f),
                NpcTypeDamageBonusTypeId = SilverBulletBonusNpcTypeId,
                NpcTypeDamageBonusMultiplier = SilverBulletBonusDamageMultiplier,
            },
            // Projectile 89 CrystalBullet: width/height 4, penetrate 1, scale 1.2,
            // timeLeft 600, extraUpdates 1. Kill spawns two Projectile 90 CrystalShards at
            // half damage with velocity = -velocity * rand(40..69)% + rand(-20,21)*0.4.
            new()
            {
                ProjectileId = CrystalBulletProjectileId,
                ExtraUpdates = 1, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.2f,
                SpriteName = "Projectile_89", CollisionRadius = 0.28f,
                Color = new Color(0.62f, 0.95f, 1f),
                ExplosionColor = new Color(0.62f, 0.95f, 1f),
                SpawnShardsOnDeath = true,
                ShardProjectileId = CrystalShardProjectileId,
                ShardCount = CrystalShardCount,
                ShardDamageMultiplier = CrystalShardDamageMultiplier,
            },
            // Projectile 90 CrystalShard: width/height 6, aiStyle 24, penetrate 1, scale 1.2,
            // timeLeft 600, tileCollide false, extraUpdates 0, alpha 50, light 0.5.
            // AI 24: velocity *= 0.96 each update; after 15 updates scale -= 0.05 until <= 0.2.
            new()
            {
                ProjectileId = CrystalShardProjectileId,
                ExtraUpdates = 0, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 6f, HeightPx = 6f, Scale = 1.2f, TileCollide = false,
                SpriteName = "Projectile_90", CollisionRadius = 0.25f,
                Color = new Color(0.72f, 0.95f, 1f),
                ExplosionColor = new Color(0.72f, 0.95f, 1f),
                SlowPerUpdate = CrystalShardSlowPerUpdate,
                ShrinkAfterUpdates = CrystalShardShrinkAfterUpdates,
                ShrinkStep = CrystalShardShrinkStep,
                MinScale = CrystalShardMinScale,
            },
            // Projectile 104 CursedBullet: width/height 4, penetrate 1, scale 1.2,
            // timeLeft 600, extraUpdates 2; StatusNPC adds buff 39 (CursedInferno) 420 ticks.
            new()
            {
                ProjectileId = CursedBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.2f,
                SpriteName = "Projectile_104", CollisionRadius = 0.29f,
                Color = new Color(0.55f, 1f, 0.35f),
                ExplosionColor = new Color(0.55f, 1f, 0.35f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec { BuffId = "CursedInferno", Seconds = CursedBulletBuffSeconds },
                },
            },
            // Projectile 207 ChlorophyteBullet: width/height 4, penetrate 1, scale 1.2,
            // timeLeft 600, extraUpdates 2. AI_001 homing: nearest target within 300 px
            // Manhattan + line of sight, held until > 1000 px; velocity blends with
            // desired direction at original speed using (v*7 + desired)/8.
            new()
            {
                ProjectileId = ChlorophyteBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.2f,
                SpriteName = "Projectile_207", CollisionRadius = 0.29f,
                Color = new Color(0.45f, 1f, 0.4f),
                ExplosionColor = new Color(0.45f, 1f, 0.4f),
                Homing = true,
                HomingRangePx = ChlorophyteHomingRangePx,
                HomingHoldRangePx = ChlorophyteHomingHoldRangePx,
                HomingBlend = ChlorophyteHomingBlend,
            },
            // Projectile 242 BulletHighVelocity: width/height 4, penetrate 3, scale 1.18,
            // timeLeft 600, extraUpdates 7, ignoreWater, localNPCHitCooldown -1.
            new()
            {
                ProjectileId = HighVelocityBulletProjectileId,
                ExtraUpdates = 7, TimeLeftUpdates = 600, Pierce = 3,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.18f,
                IgnoreWater = true,
                SpriteName = "Projectile_242", CollisionRadius = 0.34f,
                Color = new Color(1f, 0.95f, 0.55f),
                ExplosionColor = new Color(1f, 0.85f, 0.35f),
            },
            // Projectile 279 IchorBullet: width/height 4, penetrate 1, scale 1.25,
            // timeLeft 600, extraUpdates 2; StatusNPC adds buff 69 (Ichor) 600 ticks.
            new()
            {
                ProjectileId = IchorBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.25f,
                SpriteName = "Projectile_279", CollisionRadius = 0.29f,
                Color = new Color(1f, 0.72f, 0.25f),
                ExplosionColor = new Color(1f, 0.72f, 0.25f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec { BuffId = "Ichor", Seconds = IchorBulletBuffSeconds },
                },
            },
            // Projectile 283 VenomBullet: width/height 4, penetrate 1, scale 1.25,
            // timeLeft 600, extraUpdates 2; StatusNPC adds buff 70 Venom 600t + buff 395
            // PotentAcid 120t.
            new()
            {
                ProjectileId = VenomBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.25f,
                SpriteName = "Projectile_283", CollisionRadius = 0.29f,
                Color = new Color(0.5f, 1f, 0.35f),
                ExplosionColor = new Color(0.5f, 1f, 0.35f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec { BuffId = "Venom", Seconds = VenomBulletBuffSeconds },
                    new SpecialAmmoBuffSpec { BuffId = "PotentAcid", Seconds = VenomBulletAcidSeconds },
                },
            },
            // Projectile 284 PartyBullet: width/height 4, penetrate 1, scale 1.3,
            // timeLeft 600, extraUpdates 2. Kill emits 10 confetti dusts 139..142.
            new()
            {
                ProjectileId = PartyBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.3f,
                SpriteName = "Projectile_284", CollisionRadius = 0.3f,
                Color = new Color(1f, 0.5f, 0.85f),
                ExplosionColor = new Color(1f, 0.5f, 0.85f),
                EmitsConfettiOnDeath = true,
            },
            // Projectile 285 NanoBullet: width/height 4, penetrate 1, scale 1.3,
            // timeLeft 600, extraUpdates 2; StatusNPC 1/3 Confused 180t else 60t. PickAmmo
            // multiplies total damage x1.25. On tile bounce (ai[1] < 2): damage *= 0.66,
            // reflect, FindTargetWithLineOfSight and aim at target; second bounce kills.
            new()
            {
                ProjectileId = NanoBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.3f,
                SpriteName = "Projectile_285", CollisionRadius = 0.3f,
                Color = new Color(0.5f, 0.9f, 1f),
                ExplosionColor = new Color(0.5f, 0.9f, 1f),
                PickAmmoDamageMultiplier = NanoBulletPickAmmoDamageMultiplier,
                BounceOnTerrain = true, MaxTerrainBounces = NanoBulletMaxTerrainBounces,
                BounceConsumesPierce = false,
                BounceDamageDecay = NanoBulletBounceDamageMultiplier,
                RetargetOnBounce = true,
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "Confused",
                        Seconds = NanoBulletConfusedLongSeconds,
                        Chance = 1f / 3f,
                        FallbackSeconds = NanoBulletConfusedShortSeconds,
                    },
                },
            },
            // Projectile 286 ExplosiveBullet: width/height 4, penetrate 1, scale 1.3,
            // timeLeft 600, extraUpdates 2; Kill expands to 80x80 px and calls Damage()
            // with static NPC immunity 60 ticks.
            new()
            {
                ProjectileId = ExplodingBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.3f,
                SpriteName = "Projectile_286", CollisionRadius = 0.3f,
                Color = new Color(1f, 0.45f, 0.2f),
                ExplosionColor = new Color(1f, 0.55f, 0.2f),
                ExplodeOnDeath = true,
                ExplosionWidthPx = ExplodingBulletWidthPx,
            },
            // Projectile 287 GoldenBullet: width/height 4, penetrate 1, scale 1.3,
            // timeLeft 600, extraUpdates 2; StatusNPC adds buff 72 (Midas) 120 ticks.
            new()
            {
                ProjectileId = GoldenBulletProjectileId,
                ExtraUpdates = 2, TimeLeftUpdates = 600, Pierce = 1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.3f,
                SpriteName = "Projectile_287", CollisionRadius = 0.3f,
                Color = new Color(1f, 0.85f, 0.25f),
                ExplosionColor = new Color(1f, 0.85f, 0.25f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec { BuffId = "Midas", Seconds = GoldenBulletMidasSeconds },
                },
            },
            // Projectile 638 MoonlordBullet: width/height 4, penetrate -1, extraUpdates 5,
            // timeLeft 600, ignoreWater, localNPCHitCooldown -1; Damage() line 12345
            // multiplies damage by 0.96 after each hit.
            new()
            {
                ProjectileId = MoonlordBulletProjectileId,
                ExtraUpdates = 5, TimeLeftUpdates = 600, Pierce = -1,
                WidthPx = 4f, HeightPx = 4f, Scale = 1.2f,
                IgnoreWater = true,
                SpriteName = "Projectile_638", CollisionRadius = 0.32f,
                Color = new Color(0.9f, 0.95f, 1f),
                ExplosionColor = new Color(0.9f, 0.95f, 1f),
                HitDamageDecay = MoonlordBulletHitDamageDecay,
            },
        };
        var map = new Dictionary<int, SpecialAmmoProjectileSpec>(list.Count);
        foreach (var spec in list)
            map[spec.ProjectileId] = spec;
        return map;
    }
}
