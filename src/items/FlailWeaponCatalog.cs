using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 channeled flail weapon definition (Item.cs SetDefaults +
/// Projectile.cs DefaultToFlail / AI_015_Flails).
/// </summary>
public sealed class FlailWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ProjectileId { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; } = 5f;
    public int UseTimeTicks { get; init; } = 45;
    public int CritChanceBonus { get; init; }

    /// <summary>AI_015_Flails throw speed (num2, pixels per update).</summary>
    public float ThrowSpeedPxPerTick { get; init; } = 14f;
    /// <summary>AI_015_Flails return speed (num5, pixels per update).</summary>
    public float RetractSpeedPxPerTick { get; init; } = 10f;
    /// <summary>AI_015_Flails outbound timeout (num, updates).</summary>
    public int TimeoutTicks { get; init; } = 15;
    /// <summary>AI_015_Flails return kill distance (num7, pixels).</summary>
    public float ReturnKillDistancePx { get; init; } = 15f;
    /// <summary>AI_015_Flails idle spin orbit radius (num15, pixels).</summary>
    public float SpinRadiusPx { get; init; } = 30f;

    public float ProjectileWidthPx { get; init; } = 22f;
    public float ProjectileScale { get; init; } = 1f;
    public string SpriteName { get; init; } = "";
    public Color Color { get; init; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; init; } = new(0.8f, 0.8f, 0.85f);

    public bool ApplyOnFire { get; init; }
    public float OnFireChance { get; init; } = 1f;
    public float OnFireMinSeconds { get; init; }
    public float OnFireMaxSeconds { get; init; }
    public bool ApplyConfused { get; init; }
    public float ConfusedChance { get; init; } = 1f;
    public float ConfusedMinSeconds { get; init; }
    public float ConfusedMaxSeconds { get; init; }
    public bool EmitsPetals { get; init; }
    public bool EmitsBloodShots { get; init; }

    public float SpritePixelWorldSize => FlailWeaponCatalog.WorldUnitsPerPixel * ProjectileScale;
}

public static class FlailWeaponCatalog
{
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;
    public const float LocalHitCooldownSeconds = 10f / 60f;

    // FlowerPow: every 20 ticks spawns Projectile 248 at the nearest attackable NPC within
    // 600px Manhattan distance, aimed at it; damage / 1.5, knockBack / 2, speed 14px/tick.
    public const float FlowerPowPetalIntervalTicks = 20f;
    public const float FlowerPowTargetRangePx = 600f;
    public const float FlowerPowPetalSpeedPxPerTick = 14f;
    public const float FlowerPowPetalLifeSeconds = 1.5f;

    // DripplerFlail: throw/return spawns Projectile 928 (blood shot) with velocity * 0.3 * 1.3.
    public const float DripplerBloodVelocityFactor = 0.3f * 1.3f;
    public const float DripplerBloodLifeSeconds = 250f / 60f;
    public const int DripplerBloodPierce = 2;

    private static readonly Dictionary<string, FlailWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, FlailWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, FlailWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out FlailWeaponDefinition definition)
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

    public static float ThrowSpeedWorld(FlailWeaponDefinition def) =>
        PxPerTickToWorldPerSec(def.ThrowSpeedPxPerTick);

    public static float RetractSpeedWorld(FlailWeaponDefinition def) =>
        PxPerTickToWorldPerSec(def.RetractSpeedPxPerTick);

    public static float OutRangeWorld(FlailWeaponDefinition def) =>
        def.ThrowSpeedPxPerTick * def.TimeoutTicks * WorldUnitsPerPixel;

    public static float ReturnKillDistanceWorld(FlailWeaponDefinition def) =>
        def.ReturnKillDistancePx * WorldUnitsPerPixel;

    public static float HitRadiusWorld(FlailWeaponDefinition def) =>
        MathF.Max(0.45f, def.ProjectileWidthPx * 0.5f * WorldUnitsPerPixel * def.ProjectileScale + 0.28f);

    public static int FlowerPowPetalDamage(int flailDamage) =>
        Mathf.Max(1, (int)(flailDamage / 1.5f));

    public static float FlowerPowPetalKnockback(float flailKnockback) => flailKnockback * 0.5f;

    private static Dictionary<string, FlailWeaponDefinition> Build()
    {
        var list = new List<FlailWeaponDefinition>
        {
            // Item 162 BallOHurt -> Projectile 25: dmg15, kb5.5, use45, scale0.9,
            // AI_015 num15=15, num=15, num2=14, num5=10, num7=15.
            new()
            {
                ItemId = "BallOHurt", ProjectileId = 25, BaseDamage = 15, Knockback = 5.5f,
                UseTimeTicks = 45, ProjectileScale = 0.9f, ProjectileWidthPx = 22f,
                ThrowSpeedPxPerTick = 14f, RetractSpeedPxPerTick = 10f, TimeoutTicks = 15,
                ReturnKillDistancePx = 15f, SpinRadiusPx = 15f,
                SpriteName = "Projectile_25", Color = new Color(0.68f, 0.38f, 0.58f),
                LightColor = new Color(0.6f, 0.3f, 0.55f),
            },
            // Item 163 BlueMoon -> Projectile 26: dmg27, kb6, use45, scale0.8,
            // num15=32, num=15, num2=16, num5=13, num7=17.
            new()
            {
                ItemId = "BlueMoon", ProjectileId = 26, BaseDamage = 27, Knockback = 6f,
                UseTimeTicks = 45, ProjectileScale = 0.8f, ProjectileWidthPx = 22f,
                ThrowSpeedPxPerTick = 16f, RetractSpeedPxPerTick = 13f, TimeoutTicks = 15,
                ReturnKillDistancePx = 17f, SpinRadiusPx = 32f,
                SpriteName = "Projectile_26", Color = new Color(0.42f, 0.68f, 1f),
                LightColor = new Color(0.35f, 0.6f, 1f),
            },
            // Item 220 Sunfury -> Projectile 35: dmg32, crit+7, kb6.75, use45, scale0.8,
            // num15=37, num=15, num2=17, num5=14, num7=18; 50% OnFire 300 ticks (5s).
            new()
            {
                ItemId = "Sunfury", ProjectileId = 35, BaseDamage = 32, Knockback = 6.75f,
                UseTimeTicks = 45, CritChanceBonus = 7, ProjectileScale = 0.8f, ProjectileWidthPx = 22f,
                ThrowSpeedPxPerTick = 17f, RetractSpeedPxPerTick = 14f, TimeoutTicks = 15,
                ReturnKillDistancePx = 18f, SpinRadiusPx = 37f,
                ApplyOnFire = true, OnFireChance = 0.5f, OnFireMinSeconds = 5f, OnFireMaxSeconds = 5f,
                SpriteName = "Projectile_35", Color = new Color(1f, 0.55f, 0.18f),
                LightColor = new Color(1f, 0.45f, 0.1f),
            },
            // Item 389 DaoofPow -> Projectile 63: dmg50, kb6, use45, scale1,
            // num=13, num2=21, num5=20, num7=24; 80% Confused 2-4s.
            new()
            {
                ItemId = "DaoofPow", ProjectileId = 63, BaseDamage = 50, Knockback = 6f,
                UseTimeTicks = 45, ProjectileScale = 1f, ProjectileWidthPx = 22f,
                ThrowSpeedPxPerTick = 21f, RetractSpeedPxPerTick = 20f, TimeoutTicks = 13,
                ReturnKillDistancePx = 24f, SpinRadiusPx = 30f,
                ApplyConfused = true, ConfusedChance = 0.8f, ConfusedMinSeconds = 2f, ConfusedMaxSeconds = 4f,
                SpriteName = "Projectile_63", Color = new Color(0.88f, 0.5f, 0.88f),
                LightColor = new Color(0.82f, 0.42f, 0.85f),
            },
            // Item 801 TheMeatball -> Projectile 154: dmg17, kb5.5, use45, scale0.8,
            // num15=15, num=15, num2=15, num5=11, num7=16.
            new()
            {
                ItemId = "TheMeatball", ProjectileId = 154, BaseDamage = 17, Knockback = 5.5f,
                UseTimeTicks = 45, ProjectileScale = 0.8f, ProjectileWidthPx = 22f,
                ThrowSpeedPxPerTick = 15f, RetractSpeedPxPerTick = 11f, TimeoutTicks = 15,
                ReturnKillDistancePx = 16f, SpinRadiusPx = 15f,
                SpriteName = "Projectile_154", Color = new Color(0.85f, 0.32f, 0.32f),
                LightColor = new Color(0.8f, 0.25f, 0.25f),
            },
            // Item 1259 FlowerPow -> Projectile 247: dmg65, kb6.5, use40, scale1,
            // num15=40, num=13, num2=23, num5=16, num7=48; emits petal Projectile 248
            // every 20 ticks at nearest target within 600px.
            new()
            {
                ItemId = "FlowerPow", ProjectileId = 247, BaseDamage = 65, Knockback = 6.5f,
                UseTimeTicks = 40, ProjectileScale = 1f, ProjectileWidthPx = 34f,
                ThrowSpeedPxPerTick = 23f, RetractSpeedPxPerTick = 16f, TimeoutTicks = 13,
                ReturnKillDistancePx = 48f, SpinRadiusPx = 40f, EmitsPetals = true,
                SpriteName = "Projectile_247", Color = new Color(1f, 0.55f, 0.82f),
                LightColor = new Color(1f, 0.48f, 0.75f),
            },
            // Item 4272 DripplerFlail -> Projectile 757: dmg55, kb6.5, use40, scale1,
            // num15=35, num=13, num2=22, num5=22, num7=26; emits blood shot Projectile 928.
            new()
            {
                ItemId = "DripplerFlail", ProjectileId = 757, BaseDamage = 55, Knockback = 6.5f,
                UseTimeTicks = 40, ProjectileScale = 1f, ProjectileWidthPx = 34f,
                ThrowSpeedPxPerTick = 22f, RetractSpeedPxPerTick = 22f, TimeoutTicks = 13,
                ReturnKillDistancePx = 26f, SpinRadiusPx = 35f, EmitsBloodShots = true,
                SpriteName = "Projectile_757", Color = new Color(0.9f, 0.28f, 0.32f),
                LightColor = new Color(0.85f, 0.22f, 0.25f),
            },
            // Item 5011 Mace -> Projectile 947: dmg9, kb4.6, use45, scale1,
            // num=13, num2=12, num5=8, num7=13, num15=30 (default).
            new()
            {
                ItemId = "Mace", ProjectileId = 947, BaseDamage = 9, Knockback = 4.6f,
                UseTimeTicks = 45, ProjectileScale = 1f, ProjectileWidthPx = 20f,
                ThrowSpeedPxPerTick = 12f, RetractSpeedPxPerTick = 8f, TimeoutTicks = 13,
                ReturnKillDistancePx = 13f, SpinRadiusPx = 30f,
                SpriteName = "Projectile_947", Color = new Color(0.78f, 0.78f, 0.83f),
                LightColor = new Color(0.7f, 0.72f, 0.8f),
            },
            // Item 5012 FlamingMace -> Projectile 948: same as Mace; 1/6 chance OnFire 2-3s.
            // In water 948 downgrades to 947 in vanilla (wet-state parity not modeled).
            new()
            {
                ItemId = "FlamingMace", ProjectileId = 948, BaseDamage = 9, Knockback = 4.6f,
                UseTimeTicks = 45, ProjectileScale = 1f, ProjectileWidthPx = 20f,
                ThrowSpeedPxPerTick = 12f, RetractSpeedPxPerTick = 8f, TimeoutTicks = 13,
                ReturnKillDistancePx = 13f, SpinRadiusPx = 30f,
                ApplyOnFire = true, OnFireChance = 1f / 6f, OnFireMinSeconds = 2f, OnFireMaxSeconds = 3f,
                SpriteName = "Projectile_948", Color = new Color(1f, 0.55f, 0.2f),
                LightColor = new Color(1f, 0.45f, 0.12f),
            },
        };
        var result = new Dictionary<string, FlailWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
