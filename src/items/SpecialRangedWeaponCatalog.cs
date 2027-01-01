using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>Firing pattern recorded in vanilla Player.ItemCheck_Shoot.</summary>
public enum SpecialRangedFirePattern
{
    /// <summary>Single straight projectile (Sniper Rifle, Pulse Bow).</summary>
    None,
    /// <summary>4-5 or 6 pellets with per-axis ±40*0.05 px/tick spread (Shotgun/Tactical).</summary>
    Shotgun,
    /// <summary>Center bullet + 7 radial/random bullets (Quad-Barrel Shotgun).</summary>
    QuadBarrel,
    /// <summary>4 alternating ±PI/4 bullets + a 2x damage Black Bolt (Onyx Blaster).</summary>
    OnyxBlaster,
    /// <summary>±40*0.01 px/tick spread (Minishark/Megashark).</summary>
    MinisharkSpread,
    /// <summary>±30*0.03 px/tick spread (Uzi).</summary>
    UziSpread,
}

/// <summary>
/// Vanilla 1.4.6.2 projectile metadata from Projectile.SetDefaults for the special
/// ranged batch: Bullet 14, BulletHighVelocity 242, PulseBolt 357, BlackBolt 661.
/// </summary>
public sealed class SpecialRangedProjectileSpec
{
    public int ProjectileId { get; init; }
    public int ExtraUpdates { get; init; }
    public int TimeLeftTicks { get; init; }
    public int Pierce { get; init; } = 1;
    public float WidthPx { get; init; }
    public float HeightPx { get; init; }
    public float Scale { get; init; } = 1f;
    public bool LocalNpcImmunity { get; init; }
    public bool IgnoreWater { get; init; }
    /// <summary>Damage multiplier applied after each enemy hit (PulseBolt 0.8).</summary>
    public float HitDamageDecay { get; init; } = 1f;
    /// <summary>Damage multiplier applied after each solid-tile bounce (PulseBolt 0.9).</summary>
    public float BounceDamageDecay { get; init; } = 1f;
    public bool BounceOnTerrain { get; init; }
    public bool ExplodeOnDeath { get; init; }
    /// <summary>Vanilla explosion box width in pixels (BlackBolt 160).</summary>
    public float ExplosionWidthPx { get; init; }
    public string SpriteName { get; init; } = "";
    public float CollisionRadius { get; init; } = 0.3f;
    public Color Color { get; init; } = new(1f, 0.86f, 0.35f);
    public Color ExplosionColor { get; init; } = new(0.55f, 0.16f, 0.62f);

    public int MaxUpdates => ExtraUpdates + 1;
    // Projectile.Update decrements timeLeft once per extra-update step.
    public float LifeSeconds => TimeLeftTicks / ((ExtraUpdates + 1) * SpecialRangedWeaponCatalog.TicksPerSecond);
    public float ExplosionRadiusWorld => ExplosionWidthPx * 0.5f * SpecialRangedWeaponCatalog.WorldUnitsPerPixel;
    public float PixelWorldSize => SpecialRangedWeaponCatalog.WorldUnitsPerPixel * Scale;
}

/// <summary>Ammo stats from vanilla Item.SetDefaults + Player.PickAmmo.</summary>
public sealed class SpecialRangedAmmoInfo
{
    public string ItemId { get; init; } = "";
    public string Kind { get; init; } = "";
    public int Damage { get; init; }
    public float Knockback { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    /// <summary>Vanilla Item.shoot for this ammo item (e.g. SilverBullet -> 981).</summary>
    public int ProjectileId { get; init; }
    public bool Endless { get; init; }
    public bool Consumable { get; init; } = true;
}

/// <summary>Vanilla weapon definition from Item.SetDefaults + ItemCheck_Shoot.</summary>
public sealed class SpecialRangedWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ItemNumericId { get; init; }
    public string AmmoKind { get; init; } = "";
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; }
    public int UseAnimationTicks { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public int CritBonus { get; init; }
    public float WeaponAmmoSaveChance { get; init; }
    public bool AutoReuse { get; init; }
    public SpecialRangedFirePattern Pattern { get; init; }
    public int ProjectileId { get; init; }
    public int MinProjectiles { get; init; } = 1;
    public int MaxProjectiles { get; init; } = 1;
    public int SpreadRange { get; init; }
    public float SpreadFactor { get; init; }
    public int SecondaryProjectileId { get; init; }
    public float SecondaryDamageMultiplier { get; init; } = 1f;
    public float SecondarySpeedMultiplier { get; init; } = 1f;
}

public static class SpecialRangedWeaponCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    // Shotgun/TacticalShotgun/QuadBarrel/Onyx Blaster per-axis spread: Main.rand.Next(-40,41)*0.05 px/tick.
    public const int Spread40Range = 40;
    public const float Spread40Factor = 0.05f;
    // Quad-Barrel radial spread: RotatedBy(PI/2 * rand) * randFloatDirection * 5 px/tick.
    public const float QuadRadialAngle = MathF.PI / 2f;
    public const float QuadRadialSpeedPx = 5f;
    public const int QuadRadialExtraProjectiles = 7;
    // Onyx Blaster black bolt: speed * 1.3, Damage * 2, Projectile 661.
    public const float OnyxBlackBoltSpeedMultiplier = 1.3f;
    public const float OnyxBlackBoltDamageMultiplier = 2f;
    public const int OnyxBlackBoltCount = 4;
    // Minishark/Megashark: Main.rand.Next(-40,41)*0.01 px/tick.
    public const int MinisharkSpreadRange = 40;
    public const float MinisharkSpreadFactor = 0.01f;
    // Uzi: Main.rand.Next(-30,31)*0.03 px/tick.
    public const int UziSpreadRange = 30;
    public const float UziSpreadFactor = 0.03f;

    public static readonly SpecialRangedProjectileSpec Bullet = new()
    {
        // Projectile 14: width/height 4, aiStyle 1, penetrate 1, scale 1.2, timeLeft 600, extraUpdates 1.
        ProjectileId = 14,
        ExtraUpdates = 1,
        TimeLeftTicks = 600,
        Pierce = 1,
        WidthPx = 4f,
        HeightPx = 4f,
        Scale = 1.2f,
        SpriteName = "Projectile_14",
        CollisionRadius = 0.28f,
        Color = new Color(1f, 0.86f, 0.35f),
        ExplosionColor = new Color(1f, 0.62f, 0.2f),
    };

    public static readonly SpecialRangedProjectileSpec BulletHighVelocity = new()
    {
        // Projectile 242: width/height 4, penetrate 3, light 0.5, alpha 255, extraUpdates 7,
        // scale 1.18, timeLeft 600, ignoreWater, usesLocalNPCImmunity, localNPCHitCooldown -1.
        ProjectileId = 242,
        ExtraUpdates = 7,
        TimeLeftTicks = 600,
        Pierce = 3,
        WidthPx = 4f,
        HeightPx = 4f,
        Scale = 1.18f,
        LocalNpcImmunity = true,
        IgnoreWater = true,
        SpriteName = "Projectile_242",
        CollisionRadius = 0.34f,
        Color = new Color(1f, 0.95f, 0.55f),
        ExplosionColor = new Color(1f, 0.85f, 0.35f),
    };

    public static readonly SpecialRangedProjectileSpec PulseBolt = new()
    {
        // Projectile 357: width/height 4, penetrate 6, extraUpdates 2, scale 1.2,
        // timeLeft 600. On NPC hit damage *=0.8; on tile hit damage *=0.9 and bounce
        // (each consumes one penetrate point).
        ProjectileId = 357,
        ExtraUpdates = 2,
        TimeLeftTicks = 600,
        Pierce = 6,
        WidthPx = 4f,
        HeightPx = 4f,
        Scale = 1.2f,
        HitDamageDecay = 0.8f,
        BounceDamageDecay = 0.9f,
        BounceOnTerrain = true,
        SpriteName = "Projectile_357",
        CollisionRadius = 0.3f,
        Color = new Color(0.55f, 0.95f, 1f),
        ExplosionColor = new Color(0.55f, 0.95f, 1f),
    };

    public static readonly SpecialRangedProjectileSpec BlackBolt = new()
    {
        // Projectile 661: width/height 10, penetrate 1, timeLeft 40, extraUpdates 1,
        // ignoreWater, usesLocalNPCImmunity, localNPCHitCooldown -1. On death expands
        // to 160x160 px and calls Damage() on every enemy in that box.
        ProjectileId = 661,
        ExtraUpdates = 1,
        TimeLeftTicks = 40,
        Pierce = 1,
        WidthPx = 10f,
        HeightPx = 10f,
        Scale = 1.3f,
        LocalNpcImmunity = true,
        IgnoreWater = true,
        ExplodeOnDeath = true,
        ExplosionWidthPx = 160f,
        SpriteName = "Projectile_661",
        CollisionRadius = 0.38f,
        Color = new Color(0.55f, 0.2f, 0.65f),
        ExplosionColor = new Color(0.55f, 0.16f, 0.62f),
    };

    private static readonly Dictionary<int, SpecialRangedProjectileSpec> ProjectileSpecs = new()
    {
        [14] = Bullet,
        [242] = BulletHighVelocity,
        [357] = PulseBolt,
        [661] = BlackBolt,
    };

    private static readonly Dictionary<string, SpecialRangedAmmoInfo> Ammo = BuildAmmo();

    private static readonly Dictionary<string, SpecialRangedWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SpecialRangedWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, SpecialRangedWeaponDefinition>(Definitions);

    public static bool TryGetProjectileSpec(int projectileId, out SpecialRangedProjectileSpec spec) =>
        ProjectileSpecs.TryGetValue(projectileId, out spec!);

    public static SpecialRangedProjectileSpec GetProjectileSpec(int projectileId) =>
        ProjectileSpecs.TryGetValue(projectileId, out var spec) ? spec : Bullet;

    public static bool TryGet(string? itemId, out SpecialRangedWeaponDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool Exists(string? itemId) => !string.IsNullOrEmpty(itemId) && Definitions.ContainsKey(itemId!);

    public static bool TryGetAmmo(string? itemId, out SpecialRangedAmmoInfo info)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            info = null!;
            return false;
        }
        return Ammo.TryGetValue(itemId!, out info!);
    }

    public static bool IsAmmoOfKind(string? itemId, string kind) =>
        TryGetAmmo(itemId, out var info) && info.Kind == kind;

    public static float PxPerTickToWorldPerSec(float pxPerTick, int maxUpdates = 1) =>
        pxPerTick * Math.Max(1, maxUpdates) * WorldUnitsPerPixel * TicksPerSecond;

    public static float SpreadWorldPerPxTick(int maxUpdates) =>
        Math.Max(1, maxUpdates) * WorldUnitsPerPixel * TicksPerSecond;

    private static Dictionary<string, SpecialRangedAmmoInfo> BuildAmmo()
    {
        // Vanilla ItemID.AmmoID values extracted from Item.cs SetDefaults.
        // Bullets (16): ItemID 97,234,278,515,546,1179,1302,1335,1342,1349,1350,1351,1352,3104,3567,4915.
        var list = new List<SpecialRangedAmmoInfo>
        {
            new() { ItemId = "MusketBall", Kind = "bullet", Damage = 7, Knockback = 2f, ShootSpeedPxPerTick = 4f, ProjectileId = 14 },
            new() { ItemId = "MeteorShot", Kind = "bullet", Damage = 8, Knockback = 1f, ShootSpeedPxPerTick = 3f, ProjectileId = 36 },
            new() { ItemId = "SilverBullet", Kind = "bullet", Damage = 9, Knockback = 3f, ShootSpeedPxPerTick = 4.5f, ProjectileId = 981 },
            new() { ItemId = "CrystalBullet", Kind = "bullet", Damage = 9, Knockback = 1f, ShootSpeedPxPerTick = 5f, ProjectileId = 89 },
            new() { ItemId = "CursedBullet", Kind = "bullet", Damage = 15, Knockback = 4f, ShootSpeedPxPerTick = 5f, ProjectileId = 104 },
            new() { ItemId = "ChlorophyteBullet", Kind = "bullet", Damage = 9, Knockback = 4.5f, ShootSpeedPxPerTick = 5f, ProjectileId = 207 },
            new() { ItemId = "HighVelocityBullet", Kind = "bullet", Damage = 11, Knockback = 4f, ShootSpeedPxPerTick = 4f, ProjectileId = 242 },
            new() { ItemId = "IchorBullet", Kind = "bullet", Damage = 13, Knockback = 4f, ShootSpeedPxPerTick = 5.25f, ProjectileId = 279 },
            new() { ItemId = "VenomBullet", Kind = "bullet", Damage = 15, Knockback = 4.1f, ShootSpeedPxPerTick = 5.3f, ProjectileId = 283 },
            new() { ItemId = "PartyBullet", Kind = "bullet", Damage = 10, Knockback = 5f, ShootSpeedPxPerTick = 5.1f, ProjectileId = 284 },
            new() { ItemId = "NanoBullet", Kind = "bullet", Damage = 10, Knockback = 3.6f, ShootSpeedPxPerTick = 4.6f, ProjectileId = 285 },
            new() { ItemId = "ExplodingBullet", Kind = "bullet", Damage = 10, Knockback = 6.6f, ShootSpeedPxPerTick = 4.7f, ProjectileId = 286 },
            new() { ItemId = "GoldenBullet", Kind = "bullet", Damage = 10, Knockback = 3.6f, ShootSpeedPxPerTick = 4.6f, ProjectileId = 287 },
            new()
            {
                ItemId = "EndlessMusketPouch", Kind = "bullet", Damage = 7, Knockback = 2f,
                ShootSpeedPxPerTick = 4f, ProjectileId = 14, Endless = true, Consumable = false,
            },
            new() { ItemId = "MoonlordBullet", Kind = "bullet", Damage = 20, Knockback = 3f, ShootSpeedPxPerTick = 2f, ProjectileId = 638 },
            new() { ItemId = "TungstenBullet", Kind = "bullet", Damage = 9, Knockback = 4f, ShootSpeedPxPerTick = 4.5f, ProjectileId = 14 },

            // Arrows (15): ItemID 40,41,47,51,265,516,545,988,1235,1334,1341,3003,3103,3568,5348.
            new() { ItemId = "WoodenArrow", Kind = "arrow", Damage = 5, Knockback = 2f, ShootSpeedPxPerTick = 3f, ProjectileId = 1 },
            new() { ItemId = "FlamingArrow", Kind = "arrow", Damage = 7, Knockback = 2f, ShootSpeedPxPerTick = 3.5f, ProjectileId = 2 },
            new() { ItemId = "UnholyArrow", Kind = "arrow", Damage = 12, Knockback = 3f, ShootSpeedPxPerTick = 3.4f, ProjectileId = 4 },
            new() { ItemId = "JestersArrow", Kind = "arrow", Damage = 10, Knockback = 4f, ShootSpeedPxPerTick = 0.5f, ProjectileId = 5 },
            new() { ItemId = "HellfireArrow", Kind = "arrow", Damage = 13, Knockback = 8f, ShootSpeedPxPerTick = 6.5f, ProjectileId = 41 },
            new() { ItemId = "HolyArrow", Kind = "arrow", Damage = 13, Knockback = 2f, ShootSpeedPxPerTick = 3.5f, ProjectileId = 91 },
            new() { ItemId = "CursedArrow", Kind = "arrow", Damage = 17, Knockback = 3f, ShootSpeedPxPerTick = 4f, ProjectileId = 103 },
            new() { ItemId = "FrostburnArrow", Kind = "arrow", Damage = 9, Knockback = 2.2f, ShootSpeedPxPerTick = 3.75f, ProjectileId = 172 },
            new() { ItemId = "ChlorophyteArrow", Kind = "arrow", Damage = 16, Knockback = 3.5f, ShootSpeedPxPerTick = 4.5f, ProjectileId = 225 },
            new() { ItemId = "IchorArrow", Kind = "arrow", Damage = 16, Knockback = 3f, ShootSpeedPxPerTick = 4.25f, ProjectileId = 278 },
            new() { ItemId = "VenomArrow", Kind = "arrow", Damage = 19, Knockback = 4.2f, ShootSpeedPxPerTick = 4.3f, ProjectileId = 282 },
            new() { ItemId = "BoneArrow", Kind = "arrow", Damage = 8, Knockback = 2.5f, ShootSpeedPxPerTick = 3.5f, ProjectileId = 474 },
            new()
            {
                ItemId = "EndlessQuiver", Kind = "arrow", Damage = 5, Knockback = 2f,
                ShootSpeedPxPerTick = 3f, ProjectileId = 1, Endless = true, Consumable = false,
            },
            new() { ItemId = "MoonlordArrow", Kind = "arrow", Damage = 15, Knockback = 3.5f, ShootSpeedPxPerTick = 3f, ProjectileId = 639 },
            new() { ItemId = "ShimmerArrow", Kind = "arrow", Damage = 12, Knockback = 2f, ShootSpeedPxPerTick = 3f, ProjectileId = 1006 },
        };
        var map = new Dictionary<string, SpecialRangedAmmoInfo>(list.Count);
        foreach (var info in list)
            map[info.ItemId] = info;
        return map;
    }

    private static Dictionary<string, SpecialRangedWeaponDefinition> Build()
    {
        var list = new List<SpecialRangedWeaponDefinition>
        {
            // Item 534 Shotgun: damage 24, knockback 6.5, useTime/Animation 45, shootSpeed 7,
            // useAmmo Bullet, no autoReuse. ItemCheck_Shoot spawns rand(4,6) = 4-5 bullets
            // with per-axis rand(-40,41)*0.05 spread.
            new()
            {
                ItemId = "Shotgun", ItemNumericId = 534, AmmoKind = "bullet",
                BaseDamage = 24, Knockback = 6.5f, UseTimeTicks = 45, UseAnimationTicks = 45,
                ShootSpeedPxPerTick = 7f, Pattern = SpecialRangedFirePattern.Shotgun,
                ProjectileId = 14, MinProjectiles = 4, MaxProjectiles = 5,
                SpreadRange = Spread40Range, SpreadFactor = Spread40Factor,
            },
            // Item 679 TacticalShotgun: damage 36, knockback 7, use 34, shootSpeed 6,
            // autoReuse, Bullet ammo. Always spawns 6 bullets with ±40*0.05 spread.
            new()
            {
                ItemId = "TacticalShotgun", ItemNumericId = 679, AmmoKind = "bullet",
                BaseDamage = 36, Knockback = 7f, UseTimeTicks = 34, UseAnimationTicks = 34,
                ShootSpeedPxPerTick = 6f, AutoReuse = true, Pattern = SpecialRangedFirePattern.Shotgun,
                ProjectileId = 14, MinProjectiles = 6, MaxProjectiles = 6,
                SpreadRange = Spread40Range, SpreadFactor = Spread40Factor,
            },
            // Item 4703 QuadBarrelShotgun: DefaultToRangedWeapon(14, Bullet, 55, 7f),
            // damage 14, knockback 6.5. Spawns 1 center bullet + 7 radial/random bullets.
            new()
            {
                ItemId = "QuadBarrelShotgun", ItemNumericId = 4703, AmmoKind = "bullet",
                BaseDamage = 14, Knockback = 6.5f, UseTimeTicks = 55, UseAnimationTicks = 55,
                ShootSpeedPxPerTick = 7f, Pattern = SpecialRangedFirePattern.QuadBarrel,
                ProjectileId = 14, MinProjectiles = 1, MaxProjectiles = 1,
                SpreadRange = Spread40Range, SpreadFactor = Spread40Factor,
            },
            // Item 3788 OnyxBlaster: damage 24, knockback 6.5, use 48, shootSpeed 7, Bullet ammo.
            // Spawns 4 bullets (two ±PI/4 pairs) plus one Projectile 661 Black Bolt with
            // 2x Damage and speed*1.3.
            new()
            {
                ItemId = "OnyxBlaster", ItemNumericId = 3788, AmmoKind = "bullet",
                BaseDamage = 24, Knockback = 6.5f, UseTimeTicks = 48, UseAnimationTicks = 48,
                ShootSpeedPxPerTick = 7f, Pattern = SpecialRangedFirePattern.OnyxBlaster,
                ProjectileId = 14, SecondaryProjectileId = 661,
                SecondaryDamageMultiplier = OnyxBlackBoltDamageMultiplier,
                SecondarySpeedMultiplier = OnyxBlackBoltSpeedMultiplier,
            },
            // Item 98 Minishark: damage 6, knockback 0, useTime 8, shootSpeed 7,
            // autoReuse, Bullet ammo, 1/3 chance not to consume ammo. ±40*0.01 spread.
            new()
            {
                ItemId = "Minishark", ItemNumericId = 98, AmmoKind = "bullet",
                BaseDamage = 6, Knockback = 0f, UseTimeTicks = 8, UseAnimationTicks = 8,
                ShootSpeedPxPerTick = 7f, WeaponAmmoSaveChance = 1f / 3f,
                AutoReuse = true, Pattern = SpecialRangedFirePattern.MinisharkSpread,
                ProjectileId = 14, SpreadRange = MinisharkSpreadRange, SpreadFactor = MinisharkSpreadFactor,
            },
            // Item 533 Megashark: damage 25, knockback 1, useTime 7, shootSpeed 10,
            // autoReuse, Bullet ammo, 1/2 chance not to consume ammo. ±40*0.01 spread.
            new()
            {
                ItemId = "Megashark", ItemNumericId = 533, AmmoKind = "bullet",
                BaseDamage = 25, Knockback = 1f, UseTimeTicks = 7, UseAnimationTicks = 7,
                ShootSpeedPxPerTick = 10f, WeaponAmmoSaveChance = 0.5f,
                AutoReuse = true, Pattern = SpecialRangedFirePattern.MinisharkSpread,
                ProjectileId = 14, SpreadRange = MinisharkSpreadRange, SpreadFactor = MinisharkSpreadFactor,
            },
            // Item 1254 SniperRifle: damage 200, crit +25, knockback 8, useTime 36,
            // shootSpeed 16, Bullet ammo. Item.shoot 10 is converted to Projectile 242
            // when firing the default projectile 14 (Player.cs line 38984).
            new()
            {
                ItemId = "SniperRifle", ItemNumericId = 1254, AmmoKind = "bullet",
                BaseDamage = 200, Knockback = 8f, UseTimeTicks = 36, UseAnimationTicks = 36,
                ShootSpeedPxPerTick = 16f, CritBonus = 25,
                Pattern = SpecialRangedFirePattern.None, ProjectileId = 242,
            },
            // Item 1265 Uzi: damage 30, knockback 3.5, useTime 9, shootSpeed 13, autoReuse,
            // Bullet ammo. Item.shoot 14 is converted to Projectile 242; ±30*0.03 spread.
            new()
            {
                ItemId = "Uzi", ItemNumericId = 1265, AmmoKind = "bullet",
                BaseDamage = 30, Knockback = 3.5f, UseTimeTicks = 9, UseAnimationTicks = 9,
                ShootSpeedPxPerTick = 13f, AutoReuse = true,
                Pattern = SpecialRangedFirePattern.UziSpread, ProjectileId = 242,
                SpreadRange = UziSpreadRange, SpreadFactor = UziSpreadFactor,
            },
            // Item 800 TheUndertaker: useStyle 5, useAnimation/useTime 20, shoot 14,
            // Bullet ammo, Item11, damage 19, shootSpeed 6, knockback 2, scale 0.9, no autoReuse.
            new()
            {
                ItemId = "TheUndertaker", ItemNumericId = 800, AmmoKind = "bullet",
                BaseDamage = 19, Knockback = 2f, UseTimeTicks = 20, UseAnimationTicks = 20,
                ShootSpeedPxPerTick = 6f, Pattern = SpecialRangedFirePattern.None,
                ProjectileId = 14,
            },
            // Item 1255 VenusMagnum: useAnimation/useTime 9, shoot 14, Bullet ammo,
            // Item41, damage 50, shootSpeed 13.5, knockback 5.5, scale 0.85, autoReuse.
            new()
            {
                ItemId = "VenusMagnum", ItemNumericId = 1255, AmmoKind = "bullet",
                BaseDamage = 50, Knockback = 5.5f, UseTimeTicks = 9, UseAnimationTicks = 9,
                ShootSpeedPxPerTick = 13.5f, AutoReuse = true,
                Pattern = SpecialRangedFirePattern.None, ProjectileId = 14,
            },
            // Item 2223 PulseBow: damage 80, crit +7, knockback 3, useTime 20,
            // shootSpeed 7.75, Arrow ammo, autoReuse. ItemCheck_Shoot forces Projectile 357.
            new()
            {
                ItemId = "PulseBow", ItemNumericId = 2223, AmmoKind = "arrow",
                BaseDamage = 80, Knockback = 3f, UseTimeTicks = 20, UseAnimationTicks = 20,
                ShootSpeedPxPerTick = 7.75f, CritBonus = 7, AutoReuse = true,
                Pattern = SpecialRangedFirePattern.None, ProjectileId = 357,
            },
        };
        var map = new Dictionary<string, SpecialRangedWeaponDefinition>(list.Count);
        foreach (var def in list)
            map[def.ItemId] = def;
        return map;
    }
}
