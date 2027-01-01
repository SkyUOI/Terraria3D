using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>Vanilla Terraria 1.4.6.2 boomerang / chakram weapon definition (Item.cs + Projectile.cs aiStyle 3).</summary>
public sealed class BoomerangWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ProjectileId { get; init; }
    public Color Color { get; init; } = new(0.8f, 0.8f, 0.8f);
    public int UseTimeTicks { get; init; } = 20;
    public float Knockback { get; init; } = 5f;

    /// <summary>Vanilla Item.shootSpeed in pixels per projectile update.</summary>
    public float ShootSpeedPxPerTick { get; init; } = 10f;
    public int ExtraUpdates { get; init; }
    /// <summary>Effective 60 Hz ticks before the return phase begins (vanilla ai[1] threshold / updates per tick).</summary>
    public float OutboundTicks { get; init; } = 30f;
    /// <summary>Vanilla return steering speed (px/update, AI_003 num28).</summary>
    public float ReturnSpeedPxPerTick { get; init; } = 9f;
    /// <summary>Vanilla return acceleration (px/update^2, AI_003 num29).</summary>
    public float ReturnAccelPxPerTick { get; init; } = 0.4f;
    /// <summary>AI_003 type 182 (Possessed Hatchet): outbound homing toward the nearest
    /// visible hostile during ai[1] in (HomingStartUpdates, HomingExpireUpdates).</summary>
    public bool DoesOutboundHoming { get; init; }
    public float HomingRangePx { get; init; } = 800f;
    public float HomingSpeedPxPerUpdate { get; init; } = 12f;
    public float HomingAccelPxPerUpdate2 { get; init; } = 0.25f;
    public int HomingStartUpdates { get; init; } = 10;
    public int HomingExpireUpdates { get; init; } = 360;
    public bool ZeroVelocityOnReturn { get; init; }
    public bool ReflectOutboundOnTerrain { get; init; }
    public bool UsesLocalImmunity { get; init; }
    public float LocalHitCooldownSeconds { get; init; }
    public float KillDistanceWorld { get; init; } = 3000f * (0.5f / 16f);
    public float CollisionRadius { get; init; } = 0.65f;

    public string SpriteName { get; init; } = "";
    public int SpriteFrames { get; init; } = 1;
    public int SpriteColumns { get; init; } = 1;
    public int SpriteRows { get; init; } = 1;
    public float SpritePixelWorldSize { get; init; } = 0.04f;
    public float SpriteFps { get; init; } = 10f;

    public string HitBuffId { get; init; } = "";
    public float HitBuffSeconds { get; init; }
    public float HitBuffChance { get; init; } = 1f;
}

public static class BoomerangWeaponCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float StandardGravityWorldPerSecSquared = 9.8f;
    public const float TicksPerSecond = 60f;

    private static readonly Dictionary<string, BoomerangWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, BoomerangWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, BoomerangWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out BoomerangWeaponDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool Exists(string? itemId) => !string.IsNullOrEmpty(itemId) && Definitions.ContainsKey(itemId!);

    public static float UpdatesPerTick(BoomerangWeaponDefinition def) => def.ExtraUpdates + 1;

    public static float InitialSpeedWorld(BoomerangWeaponDefinition def) =>
        def.ShootSpeedPxPerTick * UpdatesPerTick(def) * WorldUnitsPerPixel * TicksPerSecond;

    public static float ReturnSpeedWorld(BoomerangWeaponDefinition def) =>
        def.ReturnSpeedPxPerTick * UpdatesPerTick(def) * WorldUnitsPerPixel * TicksPerSecond;

    public static float ReturnAccelWorldPerTick(BoomerangWeaponDefinition def)
    {
        float updates = UpdatesPerTick(def);
        return def.ReturnAccelPxPerTick * updates * updates * WorldUnitsPerPixel * TicksPerSecond;
    }

    public static float ReturnAccelWorldPerSecSquared(BoomerangWeaponDefinition def) =>
        ReturnAccelWorldPerTick(def) * TicksPerSecond;

    public static float HomingRangeWorld(BoomerangWeaponDefinition def) =>
        def.HomingRangePx * WorldUnitsPerPixel;

    public static float HomingTargetSpeedWorld(BoomerangWeaponDefinition def) =>
        def.HomingSpeedPxPerUpdate * UpdatesPerTick(def) * WorldUnitsPerPixel * TicksPerSecond;

    public static float HomingAccelWorldPerTick(BoomerangWeaponDefinition def)
    {
        float updates = UpdatesPerTick(def);
        return def.HomingAccelPxPerUpdate2 * updates * updates * WorldUnitsPerPixel * TicksPerSecond;
    }

    public static float HomingStartTicks(BoomerangWeaponDefinition def) =>
        def.HomingStartUpdates / UpdatesPerTick(def);

    public static float HomingExpireTicks(BoomerangWeaponDefinition def) =>
        def.HomingExpireUpdates / UpdatesPerTick(def);

    private static Dictionary<string, BoomerangWeaponDefinition> Build()
    {
        var list = new List<BoomerangWeaponDefinition>
        {
            // Item 284 / Projectile 52: speed 6.5, useTime 20, 30-tick outbound, return 9 px/tick +0.4.
            new()
            {
                ItemId = "WoodenBoomerang", ProjectileId = 52, Color = new Color(0.72f, 0.52f, 0.28f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 6.5f, Knockback = 5f,
                SpriteName = "Projectile_52", SpritePixelWorldSize = 0.04f,
            },
            // Item 55 / Projectile 6: speed 10, useTime 20, light 0.4, return 9/0.4.
            new()
            {
                ItemId = "EnchantedBoomerang", ProjectileId = 6, Color = new Color(0.45f, 0.72f, 1.0f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 10f, Knockback = 8f,
                SpriteName = "Projectile_6", SpritePixelWorldSize = 0.04f,
            },
            // Item 670 / Projectile 113: speed 11.5, useTime 20, cold; 50% Frostburn 180 ticks.
            new()
            {
                ItemId = "IceBoomerang", ProjectileId = 113, Color = new Color(0.62f, 0.9f, 1.0f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 11.5f, Knockback = 8.5f,
                HitBuffId = "Frostburn", HitBuffSeconds = 3f, HitBuffChance = 0.5f,
                SpriteName = "Projectile_113", SpritePixelWorldSize = 0.04f,
            },
            // Item 4764 / Projectile 867: speed 10.5, useTime 20, light 0.6, return 9/0.4.
            new()
            {
                ItemId = "Shroomerang", ProjectileId = 867, Color = new Color(0.92f, 0.48f, 0.42f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 10.5f, Knockback = 7f,
                SpriteName = "Projectile_867", SpritePixelWorldSize = 0.04f,
            },
            // Item 119 / Projectile 19: speed 14, useTime 20, return 20 px/tick +1.5, 50% OnFire 360 ticks.
            new()
            {
                ItemId = "Flamarang", ProjectileId = 19, Color = new Color(1.0f, 0.45f, 0.12f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 14f, Knockback = 8f,
                ReturnSpeedPxPerTick = 20f, ReturnAccelPxPerTick = 1.5f,
                HitBuffId = "OnFire", HitBuffSeconds = 6f, HitBuffChance = 0.5f,
                SpriteName = "Projectile_19", SpritePixelWorldSize = 0.04f,
            },
            // Item 191 / Projectile 33: speed 14, useTime 15, reflects outbound, return 18/1.2,
            // 50% Poisoned 420 ticks.
            new()
            {
                ItemId = "ThornChakram", ProjectileId = 33, Color = new Color(0.45f, 0.9f, 0.35f),
                UseTimeTicks = 15, ShootSpeedPxPerTick = 14f, Knockback = 8f,
                ReturnSpeedPxPerTick = 18f, ReturnAccelPxPerTick = 1.2f,
                ReflectOutboundOnTerrain = true, CollisionRadius = 0.85f,
                HitBuffId = "Poisoned", HitBuffSeconds = 7f, HitBuffChance = 0.5f,
                SpriteName = "Projectile_33", SpritePixelWorldSize = 0.04f,
            },
            // Item 1918 / Projectile 333: speed 11, useTime 15, return 12/0.6.
            new()
            {
                ItemId = "FruitcakeChakram", ProjectileId = 333, Color = new Color(0.9f, 0.32f, 0.3f),
                UseTimeTicks = 15, ShootSpeedPxPerTick = 11f, Knockback = 8f,
                ReturnSpeedPxPerTick = 12f, ReturnAccelPxPerTick = 0.6f,
                CollisionRadius = 0.85f,
                SpriteName = "Projectile_333", SpritePixelWorldSize = 0.04f,
            },
            // Item 5298 / Projectile 1000: speed 11.5, useTime 20, autoReuse, return 9.5/0.4.
            new()
            {
                ItemId = "Trimarang", ProjectileId = 1000, Color = new Color(0.95f, 0.82f, 0.32f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 11.5f, Knockback = 4.5f,
                ReturnSpeedPxPerTick = 9.5f, ReturnAccelPxPerTick = 0.4f,
                CollisionRadius = 0.8f,
                SpriteName = "Projectile_1000", SpritePixelWorldSize = 0.036f,
            },
            // Item 1324 / Projectile 272: speed 16, useTime 11, autoReuse, return 20/1.5.
            new()
            {
                ItemId = "Bananarang", ProjectileId = 272, Color = new Color(1.0f, 0.92f, 0.35f),
                UseTimeTicks = 11, ShootSpeedPxPerTick = 16f, Knockback = 6.5f,
                ReturnSpeedPxPerTick = 20f, ReturnAccelPxPerTick = 1.5f,
                CollisionRadius = 0.6f,
                SpriteName = "Projectile_272", SpritePixelWorldSize = 0.04f,
            },
            // Item 561 / Projectile 106: speed 16, useTime 14, outbound 45 ticks, reflects outbound,
            // return 16 px/tick +1.2.
            new()
            {
                ItemId = "LightDisc", ProjectileId = 106, Color = new Color(0.35f, 0.85f, 1.0f),
                UseTimeTicks = 14, ShootSpeedPxPerTick = 16f, Knockback = 8f,
                OutboundTicks = 45f, ReturnSpeedPxPerTick = 16f, ReturnAccelPxPerTick = 1.2f,
                ReflectOutboundOnTerrain = true, CollisionRadius = 0.8f,
                SpriteName = "Projectile_106", SpritePixelWorldSize = 0.045f,
            },
            // Item 1513 / Projectile 301: speed 14 with extraUpdates 2 (3 updates/tick),
            // useTime 15, outbound 60 updates (=20 ticks), return 15 px/tick +3, local immunity
            // 10 ticks, BrokenArmor 90 ticks, 6000px despawn range, bigger hitbox.
            new()
            {
                ItemId = "PaladinsHammer", ProjectileId = 301, Color = new Color(0.7f, 0.72f, 0.92f),
                UseTimeTicks = 15, ShootSpeedPxPerTick = 14f, ExtraUpdates = 2,
                OutboundTicks = 20f, ReturnSpeedPxPerTick = 15f, ReturnAccelPxPerTick = 3f,
                ZeroVelocityOnReturn = true, UsesLocalImmunity = true,
                LocalHitCooldownSeconds = 10f / 60f,
                KillDistanceWorld = 6000f * WorldUnitsPerPixel, CollisionRadius = 1.3f,
                HitBuffId = "BrokenArmor", HitBuffSeconds = 90f / 60f,
                SpriteName = "Projectile_301", SpritePixelWorldSize = 0.055f,
            },
            // Item 5519 / Projectile 1052: speed 10.5, useTime 20, return 9/0.4.
            new()
            {
                ItemId = "Axearang", ProjectileId = 1052, Color = new Color(0.68f, 0.7f, 0.74f),
                UseTimeTicks = 20, ShootSpeedPxPerTick = 10.5f, Knockback = 5f,
                SpriteName = "Projectile_1052", SpritePixelWorldSize = 0.04f,
            },
            // Item 1122 / Projectile 182 (Possessed Hatchet): damage 80, KB 5,
            // useTime/Animation 14, autoReuse, shootSpeed 12, extraUpdates 1 (2 updates/tick),
            // aiStyle 3. AI_003 type 182: ai[1] searches nearest visible NPC within
            // 800 px during 10 < ai[1] < 360, steering toward a 12 px/update target at
            // 0.25 px/update^2; without a target it returns at ai[1] >= 30. Return uses
            // 16 px/update, 1.2 px/update^2, no tile collision, 3000 px kill range.
            new()
            {
                ItemId = "PossessedHatchet", ProjectileId = 182, Color = new Color(0.68f, 0.50f, 1.0f),
                UseTimeTicks = 14, ShootSpeedPxPerTick = 12f, ExtraUpdates = 1, Knockback = 5f,
                OutboundTicks = 15f, ReturnSpeedPxPerTick = 16f, ReturnAccelPxPerTick = 1.2f,
                DoesOutboundHoming = true, HomingRangePx = 800f,
                HomingSpeedPxPerUpdate = 12f, HomingAccelPxPerUpdate2 = 0.25f,
                HomingStartUpdates = 10, HomingExpireUpdates = 360,
                SpriteName = "Projectile_182", SpritePixelWorldSize = 0.04f,
            },
        };
        var result = new Dictionary<string, BoomerangWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
