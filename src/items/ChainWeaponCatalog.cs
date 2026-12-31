using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 special chain weapon definition (Golem Fist, KO Cannon,
/// Chain Knife, Anchor, Chain Guillotines) from Item.cs SetDefaults and
/// Projectile.cs aiStyle 13 / aiStyle 3.
/// </summary>
public sealed class ChainWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ProjectileId { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; } = 20;
    public int CritChanceBonus { get; init; }

    /// <summary>Item.shootSpeed in pixels per projectile update.</summary>
    public float ShootSpeedPxPerTick { get; init; } = 12f;
    public int ExtraUpdatesOutbound { get; init; }
    public int ExtraUpdatesReturn { get; init; }
    public float ReturnSpeedPxPerTick { get; init; } = 20f;
    public float ReturnThresholdPx { get; init; } = 150f;
    public float ProjectileWidthPx { get; init; } = 22f;
    public float ProjectileScale { get; init; } = 1f;

    public bool IsAnchor { get; init; }
    public bool IsGolemFist { get; init; }
    public bool AppliesConfusedOnHit { get; init; }

    public string SpriteName { get; init; } = "";
    public Color Color { get; init; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; init; } = new(0.8f, 0.8f, 0.85f);

    public float SpritePixelWorldSize => ChainWeaponCatalog.WorldUnitsPerPixel * ProjectileScale;
}

public static class ChainWeaponCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;
    public const float LocalHitCooldownSeconds = 10f / 60f;
    public const float ReturnKillDistancePx = 50f;
    public const float MaxRangeKillPx = 2000f;

    // Golem Fist (262): on return starts a 200px AoE explosion when >150px from owner;
    // StatusNPC applies 1/3 Confused for 1-2s.
    public const float GolemExplosionDiameterPx = 200f;
    public const float GolemExplosionRadiusWorld = GolemExplosionDiameterPx * 0.5f * WorldUnitsPerPixel;
    public const float GolemExplosionMinDistancePx = 150f;
    public const float ConfusedChance = 1f / 3f;
    public const float ConfusedMinSeconds = 1f;
    public const float ConfusedMaxSeconds = 2f;

    // Anchor (383, aiStyle 3): gravity starts at ai[1] >= 10 ticks; return starts at
    // ai[1] >= 30 or distance > 800px; tile collision after 10 ticks triggers a 300px
    // explosion hitbox (0.6x damage, 1.5x knockback); return speed 16px/tick +4 accel.
    public const float AnchorGravityStartTicks = 10f;
    public const float AnchorReturnStartTicks = 30f;
    public const float AnchorGravityPxPerTickSquared = 0.5f;
    public const float AnchorUpwardExtraGravityPxPerTickSquared = 0.35f;
    public const float AnchorMaxFallSpeedPxPerTick = 16f;
    public const float AnchorHorizontalDragPerTick = 0.95f;
    public const float AnchorMaxRangePx = 800f;
    public const float AnchorReturnAccelPxPerTickSquared = 4f;
    public const float AnchorExplosionDiameterPx = 300f;
    public const float AnchorExplosionRadiusWorld = AnchorExplosionDiameterPx * 0.5f * WorldUnitsPerPixel;
    public const float AnchorExplosionDamageMultiplier = 0.6f;
    public const float AnchorExplosionKnockbackMultiplier = 1.5f;

    private static readonly Dictionary<string, ChainWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, ChainWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, ChainWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out ChainWeaponDefinition definition)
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

    public static float ThrowSpeedWorld(ChainWeaponDefinition def) =>
        PxPerTickToWorldPerSec(def.ShootSpeedPxPerTick * (def.ExtraUpdatesOutbound + 1));

    public static float ReturnSpeedWorld(ChainWeaponDefinition def) =>
        PxPerTickToWorldPerSec(def.ReturnSpeedPxPerTick * (def.ExtraUpdatesReturn + 1));

    public static float ReturnThresholdWorld(ChainWeaponDefinition def) =>
        def.ReturnThresholdPx * WorldUnitsPerPixel;

    public static float ReturnKillDistanceWorld => ReturnKillDistancePx * WorldUnitsPerPixel;

    public static float HitRangeWorld(ChainWeaponDefinition def) =>
        def.ProjectileScale * def.ProjectileWidthPx * 0.5f * WorldUnitsPerPixel + 0.55f;

    public static int AnchorExplosionDamage(int baseDamage) =>
        Mathf.Max(1, (int)(baseDamage * AnchorExplosionDamageMultiplier));

    public static float AnchorExplosionKnockback(float knockback) =>
        knockback * AnchorExplosionKnockbackMultiplier;

    private static Dictionary<string, ChainWeaponDefinition> Build()
    {
        var list = new List<ChainWeaponDefinition>
        {
            // Item 1297 Golem Fist -> Projectile 262: dmg90, kb12, use24, shootSpeed14,
            // extraUpdates1, width30, aiStyle13 max row? threshold 500px, return speed30.
            new()
            {
                ItemId = "GolemFist", ProjectileId = 262, BaseDamage = 90, Knockback = 12f,
                UseTimeTicks = 24, ShootSpeedPxPerTick = 14f,
                ExtraUpdatesOutbound = 1, ExtraUpdatesReturn = 1,
                ReturnSpeedPxPerTick = 30f, ReturnThresholdPx = 500f,
                ProjectileWidthPx = 30f, ProjectileScale = 1f,
                IsGolemFist = true, AppliesConfusedOnHit = true,
                SpriteName = "Projectile_262", Color = new Color(0.75f, 0.65f, 0.45f),
                LightColor = new Color(0.7f, 0.55f, 0.35f),
            },
            // Item 1314 KO Cannon -> Projectile 271: dmg40, kb6.5, use28, shootSpeed15,
            // width20, scale1.2, threshold200px, return speed20.
            new()
            {
                ItemId = "KOCannon", ProjectileId = 271, BaseDamage = 40, Knockback = 6.5f,
                UseTimeTicks = 28, ShootSpeedPxPerTick = 15f,
                ReturnSpeedPxPerTick = 20f, ReturnThresholdPx = 200f,
                ProjectileWidthPx = 20f, ProjectileScale = 1.2f,
                SpriteName = "Projectile_271", Color = new Color(0.92f, 0.48f, 0.32f),
                LightColor = new Color(0.88f, 0.4f, 0.25f),
            },
            // Item 1325 Chain Knife -> Projectile 273: dmg12, kb3.5, use20, shootSpeed12,
            // width26, threshold150px, return speed20.
            new()
            {
                ItemId = "ChainKnife", ProjectileId = 273, BaseDamage = 12, Knockback = 3.5f,
                UseTimeTicks = 20, ShootSpeedPxPerTick = 12f,
                ReturnSpeedPxPerTick = 20f, ReturnThresholdPx = 150f,
                ProjectileWidthPx = 26f, ProjectileScale = 1f,
                SpriteName = "Projectile_273", Color = new Color(0.78f, 0.8f, 0.86f),
                LightColor = new Color(0.72f, 0.75f, 0.82f),
            },
            // Item 2424 Anchor -> Projectile 383: dmg70, kb8, use20, shootSpeed20,
            // width34, aiStyle3 boomerang with gravity/ai1=30 return and 300px tile
            // explosion (0.6x damage, 1.5x knockback), 1/3 Confused 1-2s.
            new()
            {
                ItemId = "Anchor", ProjectileId = 383, BaseDamage = 70, Knockback = 8f,
                UseTimeTicks = 20, ShootSpeedPxPerTick = 20f,
                ReturnSpeedPxPerTick = 16f, ReturnThresholdPx = AnchorMaxRangePx,
                ProjectileWidthPx = 34f, ProjectileScale = 1f,
                IsAnchor = true, AppliesConfusedOnHit = true,
                SpriteName = "Projectile_383", Color = new Color(0.65f, 0.72f, 0.85f),
                LightColor = new Color(0.6f, 0.68f, 0.82f),
            },
            // Item 3012 Chain Guillotines -> Projectile 481: dmg59, kb3.25, use14,
            // shootSpeed9, extraUpdates 1 outbound / 2 return, width22,
            // threshold525px, return speed20.
            new()
            {
                ItemId = "ChainGuillotines", ProjectileId = 481, BaseDamage = 59, Knockback = 3.25f,
                UseTimeTicks = 14, ShootSpeedPxPerTick = 9f,
                ExtraUpdatesOutbound = 1, ExtraUpdatesReturn = 2,
                ReturnSpeedPxPerTick = 20f, ReturnThresholdPx = 525f,
                ProjectileWidthPx = 22f, ProjectileScale = 1f,
                SpriteName = "Projectile_481", Color = new Color(0.82f, 0.76f, 0.72f),
                LightColor = new Color(0.78f, 0.7f, 0.66f),
            },
        };
        var result = new Dictionary<string, ChainWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
