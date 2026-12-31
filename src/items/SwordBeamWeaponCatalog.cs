using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 sword projectile weapon definition (Item.cs SetDefaults +
/// Projectile.cs aiStyle 27/28 beams, 18 sickles, 14 Seedler pod, 96 Bladetongue ichor).
/// </summary>
public sealed class SwordBeamWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ProjectileId { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; } = 30;
    public int UseAnimationTicks { get; init; } = 20;
    public float ShootSpeedPxPerTick { get; init; }
    public int CritChanceBonus { get; init; }
    public bool SpawnsProjectileOnUse { get; init; } = true;
    public bool SpawnsIchorOnHit { get; init; }

    // Projectile configuration.
    public int Pierce { get; init; } = 1;
    public float LifeSeconds { get; init; } = 1.6f;
    public float ProjectileWidthPx { get; init; } = 16f;
    public float ProjectileScale { get; init; } = 1f;
    public float CollisionRadius { get; init; } = 0.5f;
    public float VisualRadiusMultiplier { get; init; } = 1f;
    public bool OrientAlongVelocity { get; init; }
    public float SpinRadiansPerSecond { get; init; }
    public float VelocityDampingPerTick { get; init; } = 1f;
    public float GravityPxPerTickSquared { get; init; }
    public float GravityDelayTicks { get; init; }
    public float HorizontalDragPerTick { get; init; } = 1f;
    public bool TileCollide { get; init; } = true;
    public float StaticImmunitySeconds { get; init; } = 10f / 60f;
    public string HitBuffId { get; init; } = "";
    public float HitBuffMinSeconds { get; init; }
    public float HitBuffMaxSeconds { get; init; }
    public bool SpawnsSeedsOnDeath { get; init; }

    public string SpriteName { get; init; } = "";
    public Color Color { get; init; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; init; } = new(0.8f, 0.8f, 0.85f);

    public float SpritePixelWorldSize => SwordBeamWeaponCatalog.WorldUnitsPerPixel * ProjectileScale;
}

public static class SwordBeamWeaponCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;
    public const float MeleeGlobalImmunitySeconds = 10f / 60f;

    // Seedler Projectile 483 death spawns 4-7 Projectile 484 seeds (damage*0.7, kb*0.7,
    // random direction speed 8-14 px/tick, timeLeft 3600).
    public const int SeedMinCount = 4;
    public const int SeedMaxCount = 7;
    public const float SeedDamageMultiplier = 0.7f;
    public const float SeedKnockbackMultiplier = 0.7f;
    public const float SeedMinSpeedPxPerTick = 8f;
    public const float SeedMaxSpeedPxPerTick = 14f;
    public const float SeedLifeSeconds = 1.2f;
    public const float SeedPixelWorldSize = 0.03125f;
    public const float SeedCollisionRadius = 0.3f;

    // Bladetongue: on-hit Projectile 524 ichor spit, damage*0.5, kb*0.7, speed 3-4 px/tick
    // with extraUpdates 5, Ichor 3-8s, penetrate 5, static immunity 10 ticks.
    public const float IchorSpeedMinPxPerTick = 3f;
    public const float IchorSpeedMaxPxPerTick = 4f;
    public const int IchorExtraUpdates = 5;
    public const float IchorDamageMultiplier = 0.5f;
    public const float IchorKnockbackMultiplier = 0.7f;
    public const float IchorMinSeconds = 3f;
    public const float IchorMaxSeconds = 8f;
    public const float IchorLifeSeconds = 0.8f;
    public const int IchorPierce = 5;

    private static readonly Dictionary<string, SwordBeamWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SwordBeamWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, SwordBeamWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out SwordBeamWeaponDefinition definition)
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

    public static float ProjectileSpeedWorld(SwordBeamWeaponDefinition def) =>
        PxPerTickToWorldPerSec(def.ShootSpeedPxPerTick);

    public static float GravityWorldPerSecSquared(SwordBeamWeaponDefinition def) =>
        def.GravityPxPerTickSquared * WorldUnitsPerPixel * 3600f;

    private static Dictionary<string, SwordBeamWeaponDefinition> Build()
    {
        var list = new List<SwordBeamWeaponDefinition>
        {
            // Item 723 BeamSword -> Projectile 116: dmg52, kb6.5, useTime35, useAnim20,
            // shootSpeed11 (20.625 world/s), autoReuse; width16, penetrate2, light0.5.
            new()
            {
                ItemId = "BeamSword", ProjectileId = 116, BaseDamage = 52, Knockback = 6.5f,
                UseTimeTicks = 35, UseAnimationTicks = 20, ShootSpeedPxPerTick = 11f,
                Pierce = 2, LifeSeconds = 1.8f, ProjectileWidthPx = 16f,
                OrientAlongVelocity = true, CollisionRadius = 0.55f,
                SpriteName = "Projectile_116", Color = new Color(1f, 0.82f, 0.25f),
                LightColor = new Color(1f, 0.78f, 0.2f),
            },
            // Item 724 IceBlade -> Projectile 118: dmg17, crit+2, kb4.75, useTime55,
            // useAnim20, shootSpeed9.5; width10, penetrate1, coldDamage, aiStyle28.
            new()
            {
                ItemId = "IceBlade", ProjectileId = 118, BaseDamage = 17, Knockback = 4.75f,
                UseTimeTicks = 55, UseAnimationTicks = 20, ShootSpeedPxPerTick = 9.5f,
                CritChanceBonus = 2, Pierce = 1, LifeSeconds = 1.6f, ProjectileWidthPx = 10f,
                CollisionRadius = 0.45f, SpinRadiansPerSecond = 3.2f,
                SpriteName = "Projectile_118", Color = new Color(0.55f, 0.85f, 1f),
                LightColor = new Color(0.45f, 0.8f, 1f),
            },
            // Item 676 Frostbrand -> Projectile 119: dmg49, kb4.5, useTime30, useAnim23,
            // shootSpeed12; width14, penetrate3, static immunity 10 ticks, coldDamage,
            // applies Frostburn (vanilla buff 324 Frostburn2) for 240 ticks (4s).
            new()
            {
                ItemId = "Frostbrand", ProjectileId = 119, BaseDamage = 49, Knockback = 4.5f,
                UseTimeTicks = 30, UseAnimationTicks = 23, ShootSpeedPxPerTick = 12f,
                Pierce = 3, LifeSeconds = 1.6f, ProjectileWidthPx = 14f,
                CollisionRadius = 0.5f, SpinRadiansPerSecond = 3.2f,
                HitBuffId = "Frostburn", HitBuffMinSeconds = 4f, HitBuffMaxSeconds = 4f,
                SpriteName = "Projectile_119", Color = new Color(0.55f, 0.85f, 1f),
                LightColor = new Color(0.45f, 0.8f, 1f),
            },
            // Item 989 EnchantedSword -> Projectile 173: dmg23, kb4.25, useTime45,
            // useAnim21, shootSpeed9.5; width16, penetrate1, light0.2, aiStyle27.
            new()
            {
                ItemId = "EnchantedSword", ProjectileId = 173, BaseDamage = 23, Knockback = 4.25f,
                UseTimeTicks = 45, UseAnimationTicks = 21, ShootSpeedPxPerTick = 9.5f,
                Pierce = 1, LifeSeconds = 1.6f, ProjectileWidthPx = 16f,
                OrientAlongVelocity = true, CollisionRadius = 0.5f,
                SpriteName = "Projectile_173", Color = new Color(0.55f, 0.78f, 1f),
                LightColor = new Color(0.45f, 0.7f, 1f),
            },
            // Item 1306 IceSickle -> Projectile 263: dmg50, kb5.5, useTime25, shootSpeed12;
            // width34, penetrate4, static immunity 8 ticks, aiStyle18, timeLeft180,
            // velocity *=0.95/tick, tileCollide true, coldDamage.
            new()
            {
                ItemId = "IceSickle", ProjectileId = 263, BaseDamage = 50, Knockback = 5.5f,
                UseTimeTicks = 25, UseAnimationTicks = 25, ShootSpeedPxPerTick = 12f,
                Pierce = 4, LifeSeconds = 3f, ProjectileWidthPx = 34f,
                CollisionRadius = 0.75f, SpinRadiansPerSecond = 8f,
                VelocityDampingPerTick = 0.95f, StaticImmunitySeconds = 8f / 60f,
                TileCollide = true, SpriteName = "Projectile_263",
                Color = new Color(0.55f, 0.88f, 1f), LightColor = new Color(0.45f, 0.82f, 1f),
            },
            // Item 1327 DeathSickle -> Projectile 274: dmg57, kb5, useTime25, shootSpeed9,
            // autoReuse; width42, scale1.1, penetrate5, static immunity10, aiStyle18,
            // timeLeft180, velocity *=0.96/tick, tileCollide false.
            new()
            {
                ItemId = "DeathSickle", ProjectileId = 274, BaseDamage = 57, Knockback = 5f,
                UseTimeTicks = 25, UseAnimationTicks = 25, ShootSpeedPxPerTick = 9f,
                Pierce = 5, LifeSeconds = 3f, ProjectileWidthPx = 42f,
                ProjectileScale = 1.1f, CollisionRadius = 0.85f, SpinRadiansPerSecond = 8f,
                VelocityDampingPerTick = 0.96f, StaticImmunitySeconds = 10f / 60f,
                TileCollide = false, SpriteName = "Projectile_274",
                Color = new Color(0.78f, 0.5f, 1f), LightColor = new Color(0.7f, 0.4f, 1f),
            },
            // Item 3018 Seedler -> Projectile 483: dmg50, kb6, useTime23, shootSpeed12,
            // autoReuse; width14, aiStyle14, gravity after 5 ticks (Y +=0.3px/tick^2,
            // X *=0.99), penetrates 1 and spawns 4-7 seeds (Projectile 484).
            new()
            {
                ItemId = "Seedler", ProjectileId = 483, BaseDamage = 50, Knockback = 6f,
                UseTimeTicks = 23, UseAnimationTicks = 23, ShootSpeedPxPerTick = 12f,
                Pierce = 1, LifeSeconds = 2f, ProjectileWidthPx = 14f,
                CollisionRadius = 0.4f, SpinRadiansPerSecond = 4f,
                GravityPxPerTickSquared = 0.3f, GravityDelayTicks = 5f,
                HorizontalDragPerTick = 0.99f, SpawnsSeedsOnDeath = true,
                SpriteName = "Projectile_483", Color = new Color(0.9f, 0.58f, 0.38f),
                LightColor = new Color(0.85f, 0.5f, 0.3f),
            },
            // Item 3211 Bladetongue: dmg55, kb5.75, useTime28, useAnim28, autoReuse;
            // on-hit spawns Projectile 524 ichor spit (damage*0.5, kb*0.7, 5 pierce,
            // extraUpdates5, Ichor 3-8s, static immunity10).
            new()
            {
                ItemId = "Bladetongue", ProjectileId = 524, BaseDamage = 55, Knockback = 5.75f,
                UseTimeTicks = 28, UseAnimationTicks = 28, ShootSpeedPxPerTick = 3.5f,
                SpawnsProjectileOnUse = false, SpawnsIchorOnHit = true,
                Pierce = IchorPierce, LifeSeconds = IchorLifeSeconds, ProjectileWidthPx = 10f,
                CollisionRadius = 0.35f, TileCollide = true,
                StaticImmunitySeconds = 10f / 60f,
                HitBuffId = "Ichor", HitBuffMinSeconds = IchorMinSeconds,
                HitBuffMaxSeconds = IchorMaxSeconds,
                SpriteName = "Projectile_524", Color = new Color(1f, 0.55f, 0.25f),
                LightColor = new Color(1f, 0.48f, 0.18f),
            },
        };
        var result = new Dictionary<string, SwordBeamWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
