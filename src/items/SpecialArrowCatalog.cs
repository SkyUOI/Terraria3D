using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 arrow projectile metadata extracted from Projectile.SetDefaults,
/// StatusNPC, AI_001, Damage and Kill_Inner for arrow projectile IDs
/// 1, 2, 4, 5, 41, 91, 92, 103, 172, 225, 278, 282, 469, 474, 639, 640 and 1006.
/// </summary>
public sealed class SpecialArrowProjectileSpec
{
    public int ProjectileId { get; init; }
    public string SpriteName { get; init; } = "";
    public int ExtraUpdates { get; init; }
    /// <summary>Vanilla timeLeft in update steps (default Projectile.SetDefaults 3600).</summary>
    public int TimeLeftUpdates { get; init; } = 3600;
    public int Pierce { get; init; } = 1;
    /// <summary>-1 = permanent once-hit; local immunity used by 639/640.</summary>
    public int LocalNpcHitCooldownTicks { get; init; } = -1;
    public bool TileCollide { get; init; } = true;
    public bool IgnoreWater { get; init; }
    public float Scale { get; init; } = 1f;
    public int SpriteFrames { get; init; } = 1;
    public float WidthPx { get; init; } = 10f;
    public float HeightPx { get; init; } = 10f;
    public float CollisionRadius { get; init; } = 0.38f;
    public Color Color { get; init; } = new(0.95f, 0.9f, 0.8f);
    public Color ExplosionColor { get; init; } = new(1f, 0.55f, 0.2f);

    /// <summary>Signed gravity in vanilla px/update^2 (+ = downward, - = upward); 0 = no gravity.</summary>
    public float GravityPxPerUpdateSquared { get; init; }
    /// <summary>AI_001 flag3/ai[0] delay in substeps; -1 = no gravity.</summary>
    public int GravityDelayUpdates { get; init; } = -1;
    /// <summary>When &gt; 0, gravity starts once RemainingUpdates &lt;= this (MoonlordArrow 639).</summary>
    public int GravityRemainingUpdatesThreshold { get; init; } = -1;

    public bool BounceOnTerrain { get; init; }
    public int MaxTerrainBounces { get; init; }
    public float FirstBounceDamageDecay { get; init; } = 1f;
    public bool RetargetOnBounce { get; init; }
    /// <summary>Projectile 469 Bee's Knees arrow: on death spawns 3-6 ranged bees.</summary>
    public bool SpawnBeesOnDeath { get; init; }

    public bool ExplodeOnDeath { get; init; }
    public float ExplosionWidthPx { get; init; }
    public bool SpawnHallowStarOnDeath { get; init; }
    public int HallowStarDamageDivisor { get; init; } = 1;
    public bool IsHallowStar { get; init; }
    public bool HallowStarSpawnsFollowup { get; init; }
    public float HallowStarSpeedPxPerTick { get; init; } = 22f;

    public bool SpawnMoonlordEchoOnDeath { get; init; }
    public int EchoProjectileId { get; init; } = 640;
    public bool EchoDelayFromRemainingUpdates { get; init; }

    /// <summary>Projectile 495 ShadowFlameArrow applies ShadowFlame for random [min,max] ticks.</summary>
    public int ShadowFlameTicksMin { get; init; }
    public int ShadowFlameTicksMax { get; init; }

    public float HitDamageDecay { get; init; } = 1f;
    public IReadOnlyList<SpecialAmmoBuffSpec> OnHitBuffs { get; init; } =
        Array.Empty<SpecialAmmoBuffSpec>();

    public int MaxUpdates => Math.Max(1, ExtraUpdates + 1);
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * SpecialArrowCatalog.TicksPerSecond);
    public float PixelWorldSize => SpecialArrowCatalog.WorldUnitsPerPixel * Scale;
    public float ExplosionRadiusWorld =>
        ExplosionWidthPx * 0.5f * SpecialArrowCatalog.WorldUnitsPerPixel;
}

public static class SpecialArrowCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    public const int WoodenArrowProjectileId = 1;
    public const int FlamingArrowProjectileId = 2;
    public const int UnholyArrowProjectileId = 4;
    public const int JestersArrowProjectileId = 5;
    public const int HellfireArrowProjectileId = 41;
    public const int HolyArrowProjectileId = 91;
    public const int HallowStarProjectileId = 92;
    public const int CursedArrowProjectileId = 103;
    public const int FrostburnArrowProjectileId = 172;
    public const int ChlorophyteArrowProjectileId = 225;
    public const int IchorArrowProjectileId = 278;
    public const int VenomArrowProjectileId = 282;
    public const int BoneArrowProjectileId = 474;
    public const int MoonlordArrowProjectileId = 639;
    public const int MoonlordArrowEchoProjectileId = 640;
    public const int ShimmerArrowProjectileId = 1006;
    public const int BeesKneesProjectileId = 469;

    // Special bow projectiles (HellwingBow 3019, ShadowFlameBow 3052, BloodRainBow 4381).
    public const int HellwingProjectileId = 485;
    public const int ShadowFlameArrowProjectileId = 495;
    public const int BloodRainArrowProjectileId = 819;
    public const float ShadowFlameArrowGravityPx = 0.04f;
    public const int ShadowFlameArrowGravityDelay = 30;
    public const int ShadowFlameArrowBuffMinTicks = 120;
    public const int ShadowFlameArrowBuffMaxTicks = 299; // Main.rand.Next(120, 300)

    // AI_001 gravity constants.
    public const float DefaultArrowGravityPx = 0.1f;
    public const int DefaultArrowGravityDelay = 15;
    public const float FrostburnArrowGravityPx = 0.085f;
    public const int FrostburnArrowGravityDelay = 17;
    public const float HolyArrowGravityPx = 0.07f;
    public const int HolyArrowGravityDelay = 20;
    public const float ShimmerArrowGravityPx = -0.1f;
    public const int ShimmerArrowGravityDelay = 15;
    public const int MoonlordArrowGravityThreshold = 76; // MaxUpdates*45 - 14 = 90 - 14
    public const float MoonlordHitDamageDecay = 0.96f;
    public const int MoonlordArrowTimeLeft = 90;
    public const int MoonlordArrowEchoExtraUpdates = 2;
    public const int MoonlordArrowPierce = 4;

    // StatusNPC arrow debuffs.
    public const int FlamingArrowFireTicks = 180;
    public const float FlamingArrowFireChance = 1f / 3f;
    public const int FrostburnArrowTicks = 180;
    public const float FrostburnArrowChance = 1f / 3f;
    public const int CursedArrowInfernoTicks = 420;
    public const int IchorArrowIchorTicks = 600;
    public const int VenomArrowVenomTicks = 600;
    public const int VenomArrowAcidTicks = 120;

    // HellfireArrow 41 Kill_Inner 64x64 blast, HallowStar 92 spawn, Chlorophyte 225 bounce.
    public const float HellfireExplosionWidthPx = 64f;
    public const int ChlorophyteArrowMaxTerrainBounces = 3;
    public const float ChlorophyteArrowFirstBounceDecay = 0.66f;
    public const float ChlorophyteArrowRetargetRangePx = 800f;
    public const float HallowStarLateralSpreadPx = 400f;
    public const int HallowStarMinAbovePx = 600;
    public const int HallowStarMaxAbovePx = 900;

    private static readonly Dictionary<int, SpecialArrowProjectileSpec> ProjectileSpecs =
        BuildSpecs();

    public static bool IsArrowProjectile(int projectileId) =>
        ProjectileSpecs.ContainsKey(projectileId);

    public static bool TryGetProjectileSpec(int projectileId,
        out SpecialArrowProjectileSpec spec) =>
        ProjectileSpecs.TryGetValue(projectileId, out spec!);

    public static SpecialArrowProjectileSpec GetProjectileSpec(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec)
            ? spec
            : ProjectileSpecs[WoodenArrowProjectileId];

    public static float PxPerTickToWorldPerSec(float pxPerTick, int maxUpdates = 1) =>
        pxPerTick * Math.Max(1, maxUpdates) * WorldUnitsPerPixel * TicksPerSecond;

    private static Dictionary<int, SpecialArrowProjectileSpec> BuildSpecs()
    {
        var list = new List<SpecialArrowProjectileSpec>
        {
            // Projectile 1 WoodenArrow: width/height 10, aiStyle1, ranged, timeLeft1200;
            // AI_001 flag3=true -> generic +0.1 px/update^2 gravity from update 15.
            new()
            {
                ProjectileId = WoodenArrowProjectileId, SpriteName = "Projectile_1",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                WidthPx = 10f, HeightPx = 10f, Scale = 1f, CollisionRadius = 0.38f,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(0.95f, 0.82f, 0.58f),
            },
            // Projectile 2 FlamingArrow: light1, timeLeft1200; generic arrow gravity;
            // StatusNPC 1/3 chance buff 24 OnFire 180 ticks. Wet transforms to type 1 (omitted).
            new()
            {
                ProjectileId = FlamingArrowProjectileId, SpriteName = "Projectile_2",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(1f, 0.55f, 0.22f),
                ExplosionColor = new Color(1f, 0.55f, 0.22f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "OnFire",
                        Seconds = FlamingArrowFireTicks / TicksPerSecond,
                        Chance = FlamingArrowFireChance,
                    },
                },
            },
            // Projectile 4 UnholyArrow: light .35, penetrate 5, timeLeft1200; generic gravity.
            new()
            {
                ProjectileId = UnholyArrowProjectileId, SpriteName = "Projectile_4",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 5,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(0.78f, 0.55f, 1f),
            },
            // Projectile 5 JestersArrow: light .4, penetrate -1 infinite, alpha100,
            // ignoreWater, extraUpdates1, timeLeft120; flag3=false in AI_001 (no gravity).
            new()
            {
                ProjectileId = JestersArrowProjectileId, SpriteName = "Projectile_5",
                ExtraUpdates = 1, TimeLeftUpdates = 120, Pierce = -1,
                IgnoreWater = true,
                GravityDelayUpdates = -1,
                Color = new Color(1f, 0.78f, 0.35f),
            },
            // Projectile 41 HellfireArrow: penetrate -1, light .3, arrow gravity generic;
            // NPC hit sets timeLeft=1; Kill expands 64x64 px and calls Damage().
            new()
            {
                ProjectileId = HellfireArrowProjectileId, SpriteName = "Projectile_41",
                ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = -1,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                ExplodeOnDeath = true,
                ExplosionWidthPx = HellfireExplosionWidthPx,
                Color = new Color(1f, 0.42f, 0.16f),
                ExplosionColor = new Color(1f, 0.55f, 0.2f),
            },
            // Projectile 91 HolyArrow: timeLeft1200; gravity branch only +0.07 after
            // ai[0] >= 20; Kill spawns Projectile 92 HallowStar from sky at damage/3
            // (ai[0]=1 marked); marked star's death spawns one follow-up unmarked star.
            new()
            {
                ProjectileId = HolyArrowProjectileId, SpriteName = "Projectile_91",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = HolyArrowGravityPx,
                GravityDelayUpdates = HolyArrowGravityDelay,
                Color = new Color(1f, 0.95f, 0.65f),
                ExplosionColor = new Color(1f, 0.95f, 0.65f),
                SpawnHallowStarOnDeath = true,
                HallowStarDamageDivisor = 3,
            },
            // Projectile 92 HallowStar: width/height 24, aiStyle5, penetrate1, alpha50,
            // scale0.8, tileCollide=false, ranged, timeLeft default 3600; falls toward
            // target at 22 px/tick, tileCollide becomes true below target Y.
            new()
            {
                ProjectileId = HallowStarProjectileId, SpriteName = "Projectile_92",
                ExtraUpdates = 0, TimeLeftUpdates = 3600, Pierce = 1,
                WidthPx = 24f, HeightPx = 24f, Scale = 0.8f, CollisionRadius = 0.8f,
                TileCollide = false,
                GravityDelayUpdates = -1,
                Color = new Color(1f, 0.95f, 0.65f),
                ExplosionColor = new Color(1f, 0.95f, 0.65f),
                IsHallowStar = true, HallowStarSpawnsFollowup = true,
                HallowStarSpeedPxPerTick = 22f,
            },
            // Projectile 103 CursedArrow: light1, timeLeft1200; generic gravity;
            // StatusNPC buff 39 CursedInferno 420 ticks.
            new()
            {
                ProjectileId = CursedArrowProjectileId, SpriteName = "Projectile_103",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(0.55f, 1f, 0.35f),
                ExplosionColor = new Color(0.55f, 1f, 0.35f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "CursedInferno",
                        Seconds = CursedArrowInfernoTicks / TicksPerSecond,
                    },
                },
            },
            // Projectile 172 FrostburnArrow: coldDamage, light1, timeLeft1200; AI_001
            // branch only +0.085 after ai[0] >= 17 (no generic +0.1); StatusNPC 1/3
            // Frostburn buff 44 180 ticks.
            new()
            {
                ProjectileId = FrostburnArrowProjectileId, SpriteName = "Projectile_172",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = FrostburnArrowGravityPx,
                GravityDelayUpdates = FrostburnArrowGravityDelay,
                Color = new Color(0.65f, 0.9f, 1f),
                ExplosionColor = new Color(0.65f, 0.9f, 1f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "Frostburn",
                        Seconds = FrostburnArrowTicks / TicksPerSecond,
                        Chance = FrostburnArrowChance,
                    },
                },
            },
            // Projectile 225 ChlorophyteArrow: extraUpdates1, timeLeft1200; generic
            // gravity; tile bounce up to 3 times (4th kills): ai[1]++, first bounce
            // damage*=0.66, reflect velocity, FindTargetWithLineOfSight(800px) and aim
            // slightly above target center.
            new()
            {
                ProjectileId = ChlorophyteArrowProjectileId, SpriteName = "Projectile_225",
                ExtraUpdates = 1, TimeLeftUpdates = 1200, Pierce = 1,
                WidthPx = 10f, HeightPx = 10f, Scale = 1f, CollisionRadius = 0.4f,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                BounceOnTerrain = true,
                MaxTerrainBounces = ChlorophyteArrowMaxTerrainBounces,
                FirstBounceDamageDecay = ChlorophyteArrowFirstBounceDecay,
                RetargetOnBounce = true,
                Color = new Color(0.45f, 1f, 0.45f),
                ExplosionColor = new Color(0.45f, 1f, 0.45f),
            },
            // Projectile 278 IchorArrow: extraUpdates1, light1, timeLeft1200; generic
            // gravity; StatusNPC buff 69 Ichor 600 ticks.
            new()
            {
                ProjectileId = IchorArrowProjectileId, SpriteName = "Projectile_278",
                ExtraUpdates = 1, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(1f, 0.75f, 0.25f),
                ExplosionColor = new Color(1f, 0.75f, 0.25f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "Ichor", Seconds = IchorArrowIchorTicks / TicksPerSecond,
                    },
                },
            },
            // Projectile 282 VenomArrow: extraUpdates1, timeLeft1200; generic gravity;
            // StatusNPC buff 70 Venom 600 ticks + buff 395 PotentAcid 120 ticks.
            new()
            {
                ProjectileId = VenomArrowProjectileId, SpriteName = "Projectile_282",
                ExtraUpdates = 1, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(0.5f, 1f, 0.35f),
                ExplosionColor = new Color(0.5f, 1f, 0.35f),
                OnHitBuffs = new[]
                {
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "Venom", Seconds = VenomArrowVenomTicks / TicksPerSecond,
                    },
                    new SpecialAmmoBuffSpec
                    {
                        BuffId = "PotentAcid", Seconds = VenomArrowAcidTicks / TicksPerSecond,
                    },
                },
            },
            // Projectile 474 BoneArrowFromMerchant (Item 3003 BoneArrow shoot 474):
            // timeLeft1200, penetrate2; generic arrow gravity.
            new()
            {
                ProjectileId = BoneArrowProjectileId, SpriteName = "Projectile_474",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 2,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(0.92f, 0.9f, 0.82f),
            },
            // Projectile 639 MoonlordArrow: MaxUpdates2 (extraUpdates1), timeLeft=90,
            // ignoreWater, local immunity -1, penetrate4; gravity branch starts when
            // timeLeft <= 90-14=76; Damage() x0.96 per hit; Kill spawns Projectile 640
            // at original spawn position with original velocity after remaining+1 substeps.
            new()
            {
                ProjectileId = MoonlordArrowProjectileId, SpriteName = "Projectile_639",
                ExtraUpdates = 1, TimeLeftUpdates = MoonlordArrowTimeLeft,
                Pierce = MoonlordArrowPierce,
                IgnoreWater = true,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityRemainingUpdatesThreshold = MoonlordArrowGravityThreshold,
                HitDamageDecay = MoonlordHitDamageDecay,
                SpawnMoonlordEchoOnDeath = true,
                EchoProjectileId = MoonlordArrowEchoProjectileId,
                EchoDelayFromRemainingUpdates = true,
                Color = new Color(0.85f, 0.95f, 1f),
                ExplosionColor = new Color(0.85f, 0.95f, 1f),
            },
            // Projectile 640 MoonlordArrowTrail: MaxUpdates3 (extraUpdates2),
            // timeLeft90, penetrate4, ignoreWater, local immunity -1; waits ai[1]
            // updates before moving; generic ai[0]>=15 arrow gravity; x0.96 hit decay.
            new()
            {
                ProjectileId = MoonlordArrowEchoProjectileId, SpriteName = "Projectile_640",
                ExtraUpdates = MoonlordArrowEchoExtraUpdates,
                TimeLeftUpdates = MoonlordArrowTimeLeft,
                Pierce = MoonlordArrowPierce,
                IgnoreWater = true,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                HitDamageDecay = MoonlordHitDamageDecay,
                Color = new Color(0.7f, 0.95f, 1f),
                ExplosionColor = new Color(0.7f, 0.95f, 1f),
            },
            // Projectile 1006 ShimmerArrow: timeLeft1200; AI_001 flag4=true makes
            // gravity velocity.Y -= 0.1 after ai[0] >= 15 (upward arc).
            new()
            {
                ProjectileId = ShimmerArrowProjectileId, SpriteName = "Projectile_1006",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                GravityPxPerUpdateSquared = ShimmerArrowGravityPx,
                GravityDelayUpdates = ShimmerArrowGravityDelay,
                Color = new Color(0.98f, 0.75f, 1f),
                ExplosionColor = new Color(0.98f, 0.75f, 1f),
            },
            // Projectile 469 Bee's Knees arrow: width/height10, aiStyle1, arrow=true,
            // timeLeft1200; generic AI_001 gravity +0.1 after ai[0]>=15; Kill_Inner
            // spawns 3-6 Projectile 181/566 bees (ranged, penetrate 2).
            new()
            {
                ProjectileId = BeesKneesProjectileId, SpriteName = "Projectile_469",
                SpriteFrames = 5,
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 1,
                WidthPx = 10f, HeightPx = 10f, Scale = 1f, CollisionRadius = 0.38f,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                SpawnBeesOnDeath = true,
                Color = new Color(1f, 0.82f, 0.35f),
                ExplosionColor = new Color(1f, 0.82f, 0.35f),
            },
            // Projectile 485 Hellwing: arrow width/height 24, aiStyle1, penetrate -1,
            // timeLeft1200, 5-frame 24x150 sheet. AI blends velocity toward the stored
            // ai[0]/ai[1] target vector: velocity = (velocity*39 + target) / 40.
            new()
            {
                ProjectileId = HellwingProjectileId, SpriteName = "Projectile_485",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = -1,
                WidthPx = 24f, HeightPx = 24f, SpriteFrames = 5,
                CollisionRadius = 0.45f, GravityDelayUpdates = -1,
                Color = new Color(1f, 0.45f, 0.18f),
                ExplosionColor = new Color(1f, 0.55f, 0.2f),
            },
            // Projectile 495 ShadowFlameArrow: arrow width/height10, aiStyle1,
            // penetrate3, timeLeft1200; branch gravity +0.04 after ai[0]>=30;
            // StatusNPC adds buff 153 ShadowFlame for Main.rand.Next(120,300) ticks.
            new()
            {
                ProjectileId = ShadowFlameArrowProjectileId, SpriteName = "Projectile_495",
                ExtraUpdates = 0, TimeLeftUpdates = 1200, Pierce = 3,
                GravityPxPerUpdateSquared = ShadowFlameArrowGravityPx,
                GravityDelayUpdates = ShadowFlameArrowGravityDelay,
                ShadowFlameTicksMin = ShadowFlameArrowBuffMinTicks,
                ShadowFlameTicksMax = ShadowFlameArrowBuffMaxTicks,
                Color = new Color(0.78f, 0.45f, 1f),
                ExplosionColor = new Color(0.6f, 0.9f, 0.5f),
            },
            // Projectile 819 BloodRainArrow: arrow width/height10, aiStyle1, alpha255,
            // extraUpdates1, friendly ranged, hide=true; default timeLeft3600 and
            // generic arrow gravity +0.1 after ai[0]>=15.
            new()
            {
                ProjectileId = BloodRainArrowProjectileId, SpriteName = "Projectile_819",
                ExtraUpdates = 1, TimeLeftUpdates = 3600, Pierce = 1,
                GravityPxPerUpdateSquared = DefaultArrowGravityPx,
                GravityDelayUpdates = DefaultArrowGravityDelay,
                Color = new Color(0.9f, 0.25f, 0.3f),
                ExplosionColor = new Color(0.9f, 0.25f, 0.3f),
            },
        };
        var map = new Dictionary<int, SpecialArrowProjectileSpec>(list.Count);
        foreach (var spec in list)
            map[spec.ProjectileId] = spec;
        return map;
    }
}
