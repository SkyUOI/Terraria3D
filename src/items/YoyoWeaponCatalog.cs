using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 yoyo weapon definition (Item.cs SetDefaults + Projectile.cs
/// DefaultToYoyo / AI_099_2_Yoyos + ProjectileID.Sets.Yoyos* tables).
/// </summary>
public sealed class YoyoWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ProjectileId { get; init; }
    public int BaseDamage { get; init; }
    public int UseTimeTicks { get; init; } = 25;
    /// <summary>Vanilla Item.shootSpeed in pixels per projectile update (all yoyos 16).</summary>
    public float ShootSpeedPxPerTick { get; init; } = 16f;
    public float Knockback { get; init; } = 4f;
    public int CritChanceBonus { get; init; }
    public float ProjectileScale { get; init; } = 1f;

    /// <summary>ProjectileID.Sets.YoyosMaximumRange (pixels).</summary>
    public float RangePx { get; init; } = 200f;
    /// <summary>ProjectileID.Sets.YoyosTopSpeed (pixels per update).</summary>
    public float TopSpeedPxPerTick { get; init; } = 10f;
    /// <summary>ProjectileID.Sets.YoyosLifeTimeMultiplier (seconds); negative means infinite.</summary>
    public float LifetimeMultiplierSeconds { get; init; } = -1f;

    public string SpriteName { get; init; } = "";
    public Color Color { get; init; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; init; } = new(0.8f, 0.8f, 0.85f);

    public bool ApplyOnFireOnHit { get; init; }
    public bool ApplyIchorOnHit { get; init; }
    public bool ApplyFrostburnOnHit { get; init; }
    public bool ApplyOnFire3OnHit { get; init; }
    public bool IsCascade { get; init; }
    public bool IsChik { get; init; }
    public bool IsEyeOfCthulhu { get; init; }
    public bool IsHiveFive { get; init; }

    public float SpritePixelWorldSize => YoyoWeaponCatalog.WorldUnitsPerPixel * ProjectileScale;
}

public static class YoyoWeaponCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;
    public const float LocalHitCooldownSeconds = 10f / 60f;
    public const float RangeLeashFactor = 1.3f;
    public const float HoverReturnKillDistanceWorld = 0.9f;

    // Cascade (545): every 2nd hit spawns Projectile 1125 with 2x damage; 1/3 chance OnFire 1-4s.
    public const int CascadeHitInterval = 2;
    public const float CascadeDamageMultiplier = 2f;
    public const float CascadeLifeSeconds = 10f / 60f;
    public const int CascadePierce = 4;
    public const float CascadeOnFireMinSeconds = 1f;
    public const float CascadeOnFireMaxSeconds = 4f;

    // Chik (546): every 3rd hit deals 2x damage and spawns five Projectiles 1134.
    public const int ChikHitInterval = 3;
    public const float ChikDamageMultiplier = 2f;
    public const int ChikShardCount = 5;
    public const float ChikShardLifeSeconds = 0.8f;

    // The Eye of Cthulhu (555): every 7th hit deals 2x damage and spawns Projectile 1130
    // (100x100 hitbox, hidden sprite, 20-update life) with 2x damage.
    public const int EyeHitInterval = 7;
    public const float EyeDamageMultiplier = 2f;
    public const float EyeShockwaveLifeSeconds = 20f / 60f;
    public const float EyeShockwaveRadius = 100f * WorldUnitsPerPixel * 0.5f;

    // HiveFive (999): 1/3 chance on hit launches a homing bee (Projectile 566, damage/2).
    public const float HiveBeeDamageMultiplier = 0.5f;
    public const float HiveBeeLifeSeconds = 2.2f;
    public const float HiveBeeHomingRange = 400f * WorldUnitsPerPixel;
    public const float HiveBeeHomingSpeed = 6.8f * WorldUnitsPerPixel * TicksPerSecond;
    public const float HiveBeeStaticImmunitySeconds = 20f / 60f;

    // Yelets (549): Ichor 120 ticks (2s). HelFire (553): OnFire3 (Hellfire) 180-480 ticks
    // (3-8s). Amarok (552): 2/3 chance Frostburn2 120-320 ticks (2-5.33s; mapped to shared
    // Frostburn in this project).
    public const float YeletsIchorSeconds = 120f / 60f;
    public const float HelFireMinSeconds = 180f / 60f;
    public const float HelFireMaxSeconds = 480f / 60f;
    public const float AmarokMinSeconds = 120f / 60f;
    public const float AmarokMaxSeconds = 320f / 60f;

    private static readonly Dictionary<string, YoyoWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, YoyoWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, YoyoWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out YoyoWeaponDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool Exists(string? itemId) => !string.IsNullOrEmpty(itemId) && Definitions.ContainsKey(itemId!);

    public static float PxPerTickToWorldPerSec(float pxPerTick) =>
        pxPerTick * WorldUnitsPerPixel * TicksPerSecond;

    public static float WorldPerSecToPxPerTick(float worldPerSec) =>
        worldPerSec / (WorldUnitsPerPixel * TicksPerSecond);

    private static float MeleeSpeedDivisor(float meleeSpeed) => MathF.Max(0.25f, (1f + meleeSpeed * 3f) / 4f);

    public static float ComputeRangeWorld(YoyoWeaponDefinition def, float meleeSpeed) =>
        def.RangePx * WorldUnitsPerPixel / MeleeSpeedDivisor(meleeSpeed);

    public static float ComputeTopSpeedWorldPerSec(YoyoWeaponDefinition def, float meleeSpeed) =>
        PxPerTickToWorldPerSec(def.TopSpeedPxPerTick) / MeleeSpeedDivisor(meleeSpeed);

    /// <summary>Vanilla yoyo lifetime in seconds; negative means infinite (Code2, Eye, etc.).</summary>
    public static float ComputeLifetimeSeconds(YoyoWeaponDefinition def, float meleeSpeed) =>
        def.LifetimeMultiplierSeconds <= 0f ? -1f : def.LifetimeMultiplierSeconds * (1f + meleeSpeed) / 2f;

    public static int CascadeDamage(int yoyoDamage) => Mathf.Max(1, (int)(yoyoDamage * CascadeDamageMultiplier));

    public static int ChikDamage(int yoyoDamage) => Mathf.Max(1, (int)(yoyoDamage * ChikDamageMultiplier));

    public static int EyeDamage(int yoyoDamage) => Mathf.Max(1, (int)(yoyoDamage * EyeDamageMultiplier));

    public static int HiveBeeDamage(int yoyoDamage) => Mathf.Max(1, (int)(yoyoDamage * HiveBeeDamageMultiplier));

    private static Dictionary<string, YoyoWeaponDefinition> Build()
    {
        var list = new List<YoyoWeaponDefinition>
        {
            // Item 3262 Code1 -> Projectile 534: damage 21, kb 3.25, scale 1.0,
            // life 9s, range 215px, top speed 13 px/tick.
            new()
            {
                ItemId = "Code1", ProjectileId = 534, BaseDamage = 21, Knockback = 3.25f,
                RangePx = 215f, TopSpeedPxPerTick = 13f, LifetimeMultiplierSeconds = 9f,
                SpriteName = "Projectile_534", Color = new Color(0.42f, 0.68f, 1f),
                LightColor = new Color(0.4f, 0.65f, 1f),
            },
            // Item 3278 WoodYoyo -> Projectile 541: damage 9, kb 2.5, life 3s,
            // range 130px, top speed 9.
            new()
            {
                ItemId = "WoodYoyo", ProjectileId = 541, BaseDamage = 9, Knockback = 2.5f,
                RangePx = 130f, TopSpeedPxPerTick = 9f, LifetimeMultiplierSeconds = 3f,
                SpriteName = "Projectile_541", Color = new Color(0.78f, 0.58f, 0.36f),
                LightColor = new Color(0.72f, 0.52f, 0.3f),
            },
            // Item 3279 CorruptYoyo -> Projectile 542: damage 16, kb 4.5, life 7s,
            // range 195px, top speed 12.5.
            new()
            {
                ItemId = "CorruptYoyo", ProjectileId = 542, BaseDamage = 16, Knockback = 4.5f,
                RangePx = 195f, TopSpeedPxPerTick = 12.5f, LifetimeMultiplierSeconds = 7f,
                SpriteName = "Projectile_542", Color = new Color(0.68f, 0.44f, 0.92f),
                LightColor = new Color(0.62f, 0.38f, 0.9f),
            },
            // Item 3280 CrimsonYoyo -> Projectile 543: damage 17, kb 4, life 6s,
            // range 207px, top speed 12.
            new()
            {
                ItemId = "CrimsonYoyo", ProjectileId = 543, BaseDamage = 17, Knockback = 4f,
                RangePx = 207f, TopSpeedPxPerTick = 12f, LifetimeMultiplierSeconds = 6f,
                SpriteName = "Projectile_543", Color = new Color(0.95f, 0.32f, 0.35f),
                LightColor = new Color(0.9f, 0.28f, 0.3f),
            },
            // Item 3281 JungleYoyo -> Projectile 544: damage 18, kb 3.75, life 8s,
            // range 215px, top speed 13.
            new()
            {
                ItemId = "JungleYoyo", ProjectileId = 544, BaseDamage = 18, Knockback = 3.75f,
                RangePx = 215f, TopSpeedPxPerTick = 13f, LifetimeMultiplierSeconds = 8f,
                SpriteName = "Projectile_544", Color = new Color(0.55f, 0.92f, 0.35f),
                LightColor = new Color(0.45f, 0.9f, 0.3f),
            },
            // Item 3282 Cascade -> Projectile 545: damage 27, kb 4.3, life 13s,
            // range 235px, top speed 14; 1/3 OnFire 1-4s; every 2nd hit spawns
            // Projectile 1125 at 2x damage.
            new()
            {
                ItemId = "Cascade", ProjectileId = 545, BaseDamage = 27, Knockback = 4.3f,
                RangePx = 235f, TopSpeedPxPerTick = 14f, LifetimeMultiplierSeconds = 13f,
                ApplyOnFireOnHit = true, IsCascade = true,
                SpriteName = "Projectile_545", Color = new Color(1f, 0.52f, 0.22f),
                LightColor = new Color(1f, 0.45f, 0.15f),
            },
            // Item 3283 Chik -> Projectile 546: damage 34, kb 3.3, life 16s,
            // range 275px, top speed 15; every 3rd hit is 2x damage and fires 5
            // Projectiles 1134.
            new()
            {
                ItemId = "Chik", ProjectileId = 546, BaseDamage = 34, Knockback = 3.3f,
                RangePx = 275f, TopSpeedPxPerTick = 15f, LifetimeMultiplierSeconds = 16f,
                IsChik = true,
                SpriteName = "Projectile_546", Color = new Color(0.96f, 0.56f, 0.82f),
                LightColor = new Color(0.95f, 0.5f, 0.8f),
            },
            // Item 3284 Code2 -> Projectile 547: damage 54, kb 3.8, scale 1.1,
            // infinite lifetime, range 280px, top speed 17.
            new()
            {
                ItemId = "Code2", ProjectileId = 547, BaseDamage = 54, Knockback = 3.8f,
                ProjectileScale = 1.1f, RangePx = 280f, TopSpeedPxPerTick = 17f,
                LifetimeMultiplierSeconds = -1f, SpriteName = "Projectile_547",
                Color = new Color(0.45f, 0.95f, 0.88f), LightColor = new Color(0.35f, 0.92f, 0.85f),
            },
            // Item 3285 Rally -> Projectile 548: damage 14, kb 3.5, life 5s,
            // range 170px, top speed 11.
            new()
            {
                ItemId = "Rally", ProjectileId = 548, BaseDamage = 14, Knockback = 3.5f,
                RangePx = 170f, TopSpeedPxPerTick = 11f, LifetimeMultiplierSeconds = 5f,
                SpriteName = "Projectile_548", Color = new Color(1f, 0.72f, 0.32f),
                LightColor = new Color(0.98f, 0.68f, 0.28f),
            },
            // Item 3286 Yelets -> Projectile 549: damage 60, kb 3.1, life 14s,
            // range 290px, top speed 16; applies Ichor 120 ticks.
            new()
            {
                ItemId = "Yelets", ProjectileId = 549, BaseDamage = 60, Knockback = 3.1f,
                RangePx = 290f, TopSpeedPxPerTick = 16f, LifetimeMultiplierSeconds = 14f,
                ApplyIchorOnHit = true, SpriteName = "Projectile_549",
                Color = new Color(0.76f, 0.95f, 0.35f), LightColor = new Color(0.7f, 0.92f, 0.3f),
            },
            // Item 3289 Amarok -> Projectile 552: damage 47, kb 2.8, life 15s,
            // range 270px, top speed 14; 2/3 Frostburn2 120-320 ticks.
            new()
            {
                ItemId = "Amarok", ProjectileId = 552, BaseDamage = 47, Knockback = 2.8f,
                RangePx = 270f, TopSpeedPxPerTick = 14f, LifetimeMultiplierSeconds = 15f,
                ApplyFrostburnOnHit = true, SpriteName = "Projectile_552",
                Color = new Color(0.66f, 0.9f, 1f), LightColor = new Color(0.55f, 0.85f, 1f),
            },
            // Item 3290 HelFire -> Projectile 553: damage 43, kb 4.5, life 12s,
            // range 330px, top speed 15; OnFire3 (Hellfire) 180-480 ticks.
            new()
            {
                ItemId = "HelFire", ProjectileId = 553, BaseDamage = 43, Knockback = 4.5f,
                RangePx = 330f, TopSpeedPxPerTick = 15f, LifetimeMultiplierSeconds = 12f,
                ApplyOnFire3OnHit = true, SpriteName = "Projectile_553",
                Color = new Color(1f, 0.42f, 0.16f), LightColor = new Color(1f, 0.35f, 0.1f),
            },
            // Item 3292 TheEyeOfCthulhu -> Projectile 555: damage 115, kb 3.5, scale 1.15,
            // infinite lifetime, range 360px, top speed 16.5; every 7th hit is 2x damage
            // and spawns Projectile 1130 with 2x damage.
            new()
            {
                ItemId = "TheEyeOfCthulhu", ProjectileId = 555, BaseDamage = 115, Knockback = 3.5f,
                ProjectileScale = 1.15f, RangePx = 360f, TopSpeedPxPerTick = 16.5f,
                LifetimeMultiplierSeconds = -1f, IsEyeOfCthulhu = true,
                SpriteName = "Projectile_555", Color = new Color(0.95f, 0.88f, 0.88f),
                LightColor = new Color(0.95f, 0.75f, 0.72f),
            },
            // Item 3315 FormatC -> Projectile 562: damage 40, crit +20, kb 3.25,
            // life 16s, range 320px, top speed 17.
            new()
            {
                ItemId = "FormatC", ProjectileId = 562, BaseDamage = 40, Knockback = 3.25f,
                CritChanceBonus = 20, RangePx = 320f, TopSpeedPxPerTick = 17f,
                LifetimeMultiplierSeconds = 16f, SpriteName = "Projectile_562",
                Color = new Color(1f, 0.45f, 0.62f), LightColor = new Color(1f, 0.38f, 0.58f),
            },
            // Item 3316 Gradient -> Projectile 563: damage 53, kb 3.8, scale 1.05,
            // life 30s, range 250px, top speed 16.
            new()
            {
                ItemId = "Gradient", ProjectileId = 563, BaseDamage = 53, Knockback = 3.8f,
                ProjectileScale = 1.05f, RangePx = 250f, TopSpeedPxPerTick = 16f,
                LifetimeMultiplierSeconds = 30f, SpriteName = "Projectile_563",
                Color = new Color(0.78f, 0.5f, 1f), LightColor = new Color(0.72f, 0.42f, 1f),
            },
            // Item 3317 Valor -> Projectile 564: damage 28, kb 3.85, scale 1.075,
            // life 11s, range 225px, top speed 14.
            new()
            {
                ItemId = "Valor", ProjectileId = 564, BaseDamage = 28, Knockback = 3.85f,
                ProjectileScale = 1.075f, RangePx = 225f, TopSpeedPxPerTick = 14f,
                LifetimeMultiplierSeconds = 11f, SpriteName = "Projectile_564",
                Color = new Color(0.96f, 0.52f, 0.86f), LightColor = new Color(0.94f, 0.45f, 0.82f),
            },
            // Item 5294 HiveFive -> Projectile 999: damage 24, kb 3.75, life 11s,
            // range 225px, top speed 14; 1/3 chance spawns homing bee 566 (damage/2).
            new()
            {
                ItemId = "HiveFive", ProjectileId = 999, BaseDamage = 24, Knockback = 3.75f,
                RangePx = 225f, TopSpeedPxPerTick = 14f, LifetimeMultiplierSeconds = 11f,
                IsHiveFive = true, SpriteName = "Projectile_999",
                Color = new Color(1f, 0.82f, 0.32f), LightColor = new Color(1f, 0.78f, 0.25f),
            },
        };
        var result = new Dictionary<string, YoyoWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
