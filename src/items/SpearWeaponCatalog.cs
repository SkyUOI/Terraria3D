using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 spear / jousting-lance weapon definition
/// (Item.cs SetDefaults + Projectile.cs DefaultToSpear / aiStyle 19).
/// </summary>
public sealed class SpearWeaponDefinition
{
    public string ItemId { get; init; } = "";
    public int ProjectileId { get; init; }
    public int BaseDamage { get; init; }
    public int UseTimeTicks { get; init; } = 31;
    /// <summary>Vanilla Item.shootSpeed in pixels per projectile update.</summary>
    public float ShootSpeedPxPerTick { get; init; } = 4f;
    public float Knockback { get; init; } = 6f;
    public int CritChanceBonus { get; init; }
    public bool IsLance { get; init; }
    public bool SpawnsMushrooms { get; init; }
    public bool SpawnsSporeCloud { get; init; }
    public bool SpawnsFish { get; init; }
    public bool SpawnsStormBolt { get; init; }

    /// <summary>Vanilla projectile draw scale (Projectile.SetDefaults scale).</summary>
    public float ProjectileScale { get; init; } = 1f;

    // AI_019_Spears_GetSpearOffsetRelativeToPlayer curve: base + extend * num9 - retract * num10.
    public float OffsetBase { get; init; }
    public float OffsetExtend { get; init; }
    public float OffsetRetract { get; init; }
    // AI_019_Spears_GetExtensionHitbox values (pixels).
    public float HitboxExtendPx { get; init; } = 30f;
    public float HitboxSizeBasePx { get; init; } = 10f;
    public float HitboxSizeGrowthPx { get; init; } = 10f;

    public string SpriteName { get; init; } = "";
    public Color Color { get; init; } = new(0.8f, 0.8f, 0.85f);
    public Color DustColor { get; init; } = new(0.8f, 0.8f, 0.85f);

    public float SpritePixelWorldSize => SpearWeaponCatalog.WorldUnitsPerPixel * ProjectileScale;
}

public static class SpearWeaponCatalog
{
    /// <summary>0.5 world units per 16-pixel Terraria tile.</summary>
    public const float WorldUnitsPerPixel = 0.5f / 16f;
    public const float TicksPerSecond = 60f;

    // Projectile 131 (MushroomSpear): spawns on localAI values 0,4,8,12,16,20,24.
    public const float MushroomIntervalTicks = 4f;
    public const float MushroomFirstTick = 0f;
    public const float MushroomLastTick = 24f;
    public const float MushroomLifeSeconds = 3600f / 60f;

    // Projectile 228 (Chlorophyte Partisan cloud): aiStyle 44, drag 0.96/tick, alpha +2/tick
    // until alpha > 200 (101 updates), static NPC immunity 10 ticks, penetrate -1.
    public const float SporeCloudDragPerTick = 0.96f;
    public const float SporeCloudLifeSeconds = 101f / 60f;
    public const float SporeCloudStaticImmunitySeconds = 10f / 60f;

    // Projectile 732 (Storm Spear): speed *4, damage *1.6, knockback *0.5, alpha +12/tick
    // until alpha > 255 (22 updates), penetrate 1, tileCollide true.
    public const float StormBoltSpeedMultiplier = 4f;
    public const float StormBoltDamageMultiplier = 1.6f;
    public const float StormBoltKnockbackMultiplier = 0.5f;
    public const float StormBoltLifeSeconds = 22f / 60f;

    // Projectiles 1107-1109 (Obsidian Swordfish): 1-3 fish, damage *0.5, knockback 0,
    // timeLeft 30-150 ticks, penetrate 3, OnFire3 3-6 s.
    public const float FishDamageMultiplier = 0.5f;
    public const int FishMinCount = 1;
    public const int FishMaxCount = 3;
    public const float FishMinLifeTicks = 30f;
    public const float FishMaxLifeTicks = 150f;
    public const int FishPenetrate = 3;
    public const float FishOnFireMinSeconds = 3f;
    public const float FishOnFireMaxSeconds = 6f;
    public const float FishGravityPxPerTickSquared = 0.2f;
    public const float FishGravityDelaySeconds = 5f / 60f;

    // Jousting lances (Projectiles 877-879): 95px-long, 23px-wide collision line from
    // projectile center; damage 0.1 + speed/7 * 0.9 (speed in px/tick), knockback * speed/7.
    public const float LanceLineLengthPx = 95f;
    public const float LanceLineWidthPx = 23f;
    public const float LanceSpeedReferencePxPerTick = 7f;

    private static readonly Dictionary<string, SpearWeaponDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SpearWeaponDefinition> All { get; } =
        new ReadOnlyDictionary<string, SpearWeaponDefinition>(Definitions);

    public static bool TryGet(string? itemId, out SpearWeaponDefinition definition)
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

    /// <summary>AI_019_Spears_GetSpearOffsetRelativeToPlayer scalar multiplier for velocity.</summary>
    public static float ComputeOffsetScalar(SpearWeaponDefinition def, float itemAnimation, float itemAnimationMax)
    {
        itemAnimationMax = MathF.Max(itemAnimationMax, 1f);
        float num3 = itemAnimationMax / 3f;
        float num4 = MathF.Min(itemAnimation, num3);
        float num5 = itemAnimation - num4;
        float num9 = (itemAnimationMax - num3) - num5;
        float num10 = num3 - num4;
        return def.OffsetBase + def.OffsetExtend * num9 - def.OffsetRetract * num10;
    }

    /// <summary>Distance from the player's mounted center to the projectile sprite center.</summary>
    public static float ComputeSpriteCenterDistanceWorld(SpearWeaponDefinition def, float itemAnimation, float itemAnimationMax) =>
        def.ShootSpeedPxPerTick * ComputeOffsetScalar(def, itemAnimation, itemAnimationMax) * WorldUnitsPerPixel;

    public static float NormalizedExtension(SpearWeaponDefinition def, float itemAnimation, float itemAnimationMax)
    {
        float num3 = itemAnimationMax / 3f;
        float span = MathF.Max(0.001f, itemAnimationMax - num3);
        return Mathf.Clamp((itemAnimationMax - itemAnimation) / span, 0f, 1f);
    }

    /// <summary>Whether the spear tip hitbox is active at the given item animation time.</summary>
    public static bool IsHitboxActive(SpearWeaponDefinition def, float itemAnimation, float itemAnimationMax) =>
        def.IsLance || itemAnimation >= itemAnimationMax / 3f;

    /// <summary>
    /// World distance from the player's mounted center to the center of the vanilla
    /// extension hitbox (AI_019_Spears_GetExtensionHitbox). For lances this is the start
    /// of the 95px collision line (projectile center).
    /// </summary>
    public static float ComputeHitboxCenterDistanceWorld(SpearWeaponDefinition def, float itemAnimation,
        float itemAnimationMax, float meleeSpeed)
    {
        float spriteDistance = ComputeSpriteCenterDistanceWorld(def, itemAnimation, itemAnimationMax);
        if (def.IsLance) return spriteDistance;
        float num2 = NormalizedExtension(def, itemAnimation, itemAnimationMax);
        float extend = def.HitboxExtendPx / MathF.Max(0.25f, meleeSpeed);
        return spriteDistance + (10f + extend * num2) * WorldUnitsPerPixel;
    }

    /// <summary>Vanilla extension hitbox side length in world units.</summary>
    public static float ComputeHitboxSizeWorld(SpearWeaponDefinition def, float itemAnimation, float itemAnimationMax)
    {
        float num2 = NormalizedExtension(def, itemAnimation, itemAnimationMax);
        return (def.HitboxSizeBasePx + def.HitboxSizeGrowthPx * num2) * WorldUnitsPerPixel;
    }

    public static float LanceDamageMultiplier(float ownerSpeedPxPerTick) =>
        0.1f + ownerSpeedPxPerTick / LanceSpeedReferencePxPerTick * 0.9f;

    public static float LanceKnockbackMultiplier(float ownerSpeedPxPerTick) =>
        ownerSpeedPxPerTick / LanceSpeedReferencePxPerTick;

    public static int MushroomDamage(int spearDamage) => spearDamage / 3;

    public static int StormBoltDamage(int spearDamage) => (int)(spearDamage * StormBoltDamageMultiplier);

    public static int FishDamage(int spearDamage) => (int)(spearDamage * FishDamageMultiplier);

    private static Dictionary<string, SpearWeaponDefinition> Build()
    {
        var list = new List<SpearWeaponDefinition>
        {
            // Item 274 / Projectile 46: use22, speed6, dmg34, kb5, scale1.1; offset 3/1.4/1.6;
            // hitbox extend 50, size 10->25; purple dust + wet dust.
            new()
            {
                ItemId = "DarkLance", ProjectileId = 46, BaseDamage = 34, UseTimeTicks = 22,
                ShootSpeedPxPerTick = 6f, Knockback = 5f, ProjectileScale = 1.1f,
                OffsetBase = 3f, OffsetExtend = 1.4f, OffsetRetract = 1.6f,
                HitboxExtendPx = 50f, HitboxSizeBasePx = 10f, HitboxSizeGrowthPx = 15f,
                SpriteName = "Projectile_46", Color = new Color(0.7f, 0.4f, 0.95f),
                DustColor = new Color(0.72f, 0.35f, 0.95f),
            },
            // Item 277 / Projectile 47: use31, speed4, dmg14, kb6, scale1.1; offset 4/0.9/1.2.
            new()
            {
                ItemId = "Trident", ProjectileId = 47, BaseDamage = 14, UseTimeTicks = 31,
                ShootSpeedPxPerTick = 4f, Knockback = 6f, ProjectileScale = 1.1f,
                OffsetBase = 4f, OffsetExtend = 0.9f, OffsetRetract = 1.2f,
                SpriteName = "Projectile_47", Color = new Color(0.95f, 0.82f, 0.35f),
                DustColor = new Color(0.9f, 0.78f, 0.35f),
            },
            // Item 280 / Projectile 49: use31, speed3.7, dmg8, kb6.5, scale1.2; offset 4/0.85/1.1.
            new()
            {
                ItemId = "Spear", ProjectileId = 49, BaseDamage = 8, UseTimeTicks = 31,
                ShootSpeedPxPerTick = 3.7f, Knockback = 6.5f, ProjectileScale = 1.2f,
                OffsetBase = 4f, OffsetExtend = 0.85f, OffsetRetract = 1.1f,
                SpriteName = "Projectile_49", Color = new Color(0.85f, 0.82f, 0.72f),
                DustColor = new Color(0.82f, 0.78f, 0.62f),
            },
            // Item 390 / Projectile 64: use26, speed4.5, dmg45, kb5, scale1.25; offset 3/1.7/1.9.
            new()
            {
                ItemId = "MythrilHalberd", ProjectileId = 64, BaseDamage = 45, UseTimeTicks = 26,
                ShootSpeedPxPerTick = 4.5f, Knockback = 5f, ProjectileScale = 1.25f,
                OffsetBase = 3f, OffsetExtend = 1.7f, OffsetRetract = 1.9f,
                SpriteName = "Projectile_64", Color = new Color(0.45f, 0.9f, 0.82f),
                DustColor = new Color(0.35f, 0.9f, 0.78f),
            },
            // Item 406 / Projectile 66: use25, speed5, dmg49, kb6, scale1.27; offset 3/1.9/2.1.
            new()
            {
                ItemId = "AdamantiteGlaive", ProjectileId = 66, BaseDamage = 49, UseTimeTicks = 25,
                ShootSpeedPxPerTick = 5f, Knockback = 6f, ProjectileScale = 1.27f,
                OffsetBase = 3f, OffsetExtend = 1.9f, OffsetRetract = 2.1f,
                SpriteName = "Projectile_66", Color = new Color(0.95f, 0.42f, 0.42f),
                DustColor = new Color(0.95f, 0.35f, 0.35f),
            },
            // Item 537 / Projectile 97: use28, speed4.3, dmg44, kb4, scale1.1; offset 3/1.9/2.1.
            new()
            {
                ItemId = "CobaltNaginata", ProjectileId = 97, BaseDamage = 44, UseTimeTicks = 28,
                ShootSpeedPxPerTick = 4.3f, Knockback = 4f, ProjectileScale = 1.1f,
                OffsetBase = 3f, OffsetExtend = 1.9f, OffsetRetract = 2.1f,
                SpriteName = "Projectile_97", Color = new Color(0.4f, 0.7f, 1f),
                DustColor = new Color(0.35f, 0.65f, 1f),
            },
            // Item 550 / Projectile 105: use22, speed5.6, dmg61, kb6.4, scale1.3;
            // offset 3/2.1/2.4; hitbox extend 50, size 10->30; blue dust.
            new()
            {
                ItemId = "Gungnir", ProjectileId = 105, BaseDamage = 61, UseTimeTicks = 22,
                ShootSpeedPxPerTick = 5.6f, Knockback = 6.4f, ProjectileScale = 1.3f,
                OffsetBase = 3f, OffsetExtend = 2.1f, OffsetRetract = 2.4f,
                HitboxExtendPx = 50f, HitboxSizeBasePx = 10f, HitboxSizeGrowthPx = 20f,
                SpriteName = "Projectile_105", Color = new Color(0.65f, 0.85f, 1f),
                DustColor = new Color(0.45f, 0.8f, 1f),
            },
            // Item 756 / Projectile 130: use40, speed5.5, dmg60, kb6.2, scale1.2;
            // offset 3/1.0/1.3; spawns Projectile 131 (damage / 3) every 6 updates.
            new()
            {
                ItemId = "MushroomSpear", ProjectileId = 130, BaseDamage = 60, UseTimeTicks = 40,
                ShootSpeedPxPerTick = 5.5f, Knockback = 6.2f, ProjectileScale = 1.2f,
                OffsetBase = 3f, OffsetExtend = 1f, OffsetRetract = 1.3f, SpawnsMushrooms = true,
                SpriteName = "Projectile_130", Color = new Color(0.55f, 0.6f, 0.95f),
                DustColor = new Color(0.45f, 0.55f, 1f),
            },
            // Item 802 / Projectile 153: use31, speed4, dmg17, kb5, scale1.1;
            // offset 4/1.3/1.5; hitbox extend 40; corruption dust.
            new()
            {
                ItemId = "TheRottedFork", ProjectileId = 153, BaseDamage = 17, UseTimeTicks = 31,
                ShootSpeedPxPerTick = 4f, Knockback = 5f, ProjectileScale = 1.1f,
                OffsetBase = 4f, OffsetExtend = 1.3f, OffsetRetract = 1.5f,
                HitboxExtendPx = 40f,
                SpriteName = "Projectile_153", Color = new Color(0.72f, 0.45f, 0.9f),
                DustColor = new Color(0.72f, 0.4f, 0.95f),
            },
            // Item 1186 / Projectile 212: use27, speed4.4, dmg44, kb4.5, scale1.12; offset 3/1.9/2.1.
            new()
            {
                ItemId = "PalladiumPike", ProjectileId = 212, BaseDamage = 44, UseTimeTicks = 27,
                ShootSpeedPxPerTick = 4.4f, Knockback = 4.5f, ProjectileScale = 1.12f,
                OffsetBase = 3f, OffsetExtend = 1.9f, OffsetRetract = 2.1f,
                SpriteName = "Projectile_212", Color = new Color(1f, 0.62f, 0.32f),
                DustColor = new Color(1f, 0.55f, 0.25f),
            },
            // Item 1193 / Projectile 215: use25, speed4.5, dmg46, kb5.5, scale1.27; offset 3/1.7/1.9.
            new()
            {
                ItemId = "OrichalcumHalberd", ProjectileId = 215, BaseDamage = 46, UseTimeTicks = 25,
                ShootSpeedPxPerTick = 4.5f, Knockback = 5.5f, ProjectileScale = 1.27f,
                OffsetBase = 3f, OffsetExtend = 1.7f, OffsetRetract = 1.9f,
                SpriteName = "Projectile_215", Color = new Color(0.95f, 0.5f, 1f),
                DustColor = new Color(0.9f, 0.4f, 1f),
            },
            // Item 1200 / Projectile 218: use23, speed5, dmg48, kb6.2, scale1.28; offset 3/1.9/2.1.
            new()
            {
                ItemId = "TitaniumTrident", ProjectileId = 218, BaseDamage = 48, UseTimeTicks = 23,
                ShootSpeedPxPerTick = 5f, Knockback = 6.2f, ProjectileScale = 1.28f,
                OffsetBase = 3f, OffsetExtend = 1.9f, OffsetRetract = 2.1f,
                SpriteName = "Projectile_218", Color = new Color(0.82f, 0.88f, 0.95f),
                DustColor = new Color(0.75f, 0.85f, 1f),
            },
            // Item 1228 / Projectile 222: use23, speed5, dmg49, kb6.2, scale1.3;
            // offset 3/2.1/2.4; spawns Projectile 228 once on retraction.
            new()
            {
                ItemId = "ChlorophytePartisan", ProjectileId = 222, BaseDamage = 49, UseTimeTicks = 23,
                ShootSpeedPxPerTick = 5f, Knockback = 6.2f, ProjectileScale = 1.3f,
                OffsetBase = 3f, OffsetExtend = 2.1f, OffsetRetract = 2.4f, SpawnsSporeCloud = true,
                SpriteName = "Projectile_222", Color = new Color(0.45f, 0.95f, 0.4f),
                DustColor = new Color(0.4f, 0.95f, 0.35f),
            },
            // Item 2331 / Projectile 367: use20, speed4, dmg70, crit+20, kb6.5, scale1.1;
            // offset 3/1.5/1.6; spawns 1-3 fish 1107-1109 at half damage.
            new()
            {
                ItemId = "ObsidianSwordfish", ProjectileId = 367, BaseDamage = 70, UseTimeTicks = 20,
                ShootSpeedPxPerTick = 4f, Knockback = 6.5f, CritChanceBonus = 20, ProjectileScale = 1.1f,
                OffsetBase = 3f, OffsetExtend = 1.5f, OffsetRetract = 1.6f, SpawnsFish = true,
                SpriteName = "Projectile_367", Color = new Color(0.58f, 0.35f, 0.75f),
                DustColor = new Color(0.55f, 0.3f, 0.7f),
            },
            // Item 2332 / Projectile 368: use20, speed4, dmg19, kb4.25, scale1;
            // offset 3/1.4/1.5.
            new()
            {
                ItemId = "Swordfish", ProjectileId = 368, BaseDamage = 19, UseTimeTicks = 20,
                ShootSpeedPxPerTick = 4f, Knockback = 4.25f, ProjectileScale = 1f,
                OffsetBase = 3f, OffsetExtend = 1.4f, OffsetRetract = 1.5f,
                SpriteName = "Projectile_368", Color = new Color(0.45f, 0.68f, 0.95f),
                DustColor = new Color(0.4f, 0.65f, 0.95f),
            },
            // Item 4061 / Projectile 730 (Storm Spear): DefaultToSpear(730, 3.5, 28),
            // damage 14, knockback 6; offset 8/1.2/1.5; spawns Projectile 732.
            new()
            {
                ItemId = "ThunderSpear", ProjectileId = 730, BaseDamage = 14, UseTimeTicks = 28,
                ShootSpeedPxPerTick = 3.5f, Knockback = 6f, ProjectileScale = 1f,
                OffsetBase = 8f, OffsetExtend = 1.2f, OffsetRetract = 1.5f, SpawnsStormBolt = true,
                SpriteName = "Projectile_730", Color = new Color(0.45f, 0.78f, 1f),
                DustColor = new Color(0.4f, 0.72f, 1f),
            },
            // Item 4788 / Projectile 877 Jousting Lance: DefaultToSpear(877, 3.5, 24),
            // damage 60, knockback 12, channeled; offset 28/0.4/0.4; 95px lance line.
            new()
            {
                ItemId = "JoustingLance", ProjectileId = 877, BaseDamage = 60, UseTimeTicks = 24,
                ShootSpeedPxPerTick = 3.5f, Knockback = 12f, ProjectileScale = 1f,
                OffsetBase = 28f, OffsetExtend = 0.4f, OffsetRetract = 0.4f, IsLance = true,
                SpriteName = "Projectile_877", Color = new Color(0.82f, 0.82f, 0.88f),
                DustColor = new Color(0.78f, 0.8f, 0.86f),
            },
            // Item 4789 / Projectile 878 Shadow Jousting Lance: damage 130, knockback 14.
            new()
            {
                ItemId = "ShadowJoustingLance", ProjectileId = 878, BaseDamage = 130, UseTimeTicks = 24,
                ShootSpeedPxPerTick = 3.5f, Knockback = 14f, ProjectileScale = 1f,
                OffsetBase = 28f, OffsetExtend = 0.4f, OffsetRetract = 0.4f, IsLance = true,
                SpriteName = "Projectile_878", Color = new Color(0.68f, 0.48f, 0.98f),
                DustColor = new Color(0.62f, 0.42f, 0.95f),
            },
            // Item 4790 / Projectile 879 Hallowed Jousting Lance: damage 90, knockback 13.
            new()
            {
                ItemId = "HallowJoustingLance", ProjectileId = 879, BaseDamage = 90, UseTimeTicks = 24,
                ShootSpeedPxPerTick = 3.5f, Knockback = 13f, ProjectileScale = 1f,
                OffsetBase = 28f, OffsetExtend = 0.4f, OffsetRetract = 0.4f, IsLance = true,
                SpriteName = "Projectile_879", Color = new Color(0.98f, 0.82f, 0.48f),
                DustColor = new Color(0.95f, 0.82f, 0.42f),
            },
            // Item 5687 / Projectile 1103 Slime Spear: use24, speed5.5, dmg12, kb6.5, scale1.2;
            // offset 4/0.85/1.1; alpha 90; blue slime dust.
            new()
            {
                ItemId = "SlimeSpear", ProjectileId = 1103, BaseDamage = 12, UseTimeTicks = 24,
                ShootSpeedPxPerTick = 5.5f, Knockback = 6.5f, ProjectileScale = 1.2f,
                OffsetBase = 4f, OffsetExtend = 0.85f, OffsetRetract = 1.1f,
                SpriteName = "Projectile_1103", Color = new Color(0.38f, 0.68f, 1f),
                DustColor = new Color(0.35f, 0.62f, 1f),
            },
        };
        var result = new Dictionary<string, SpearWeaponDefinition>(list.Count);
        foreach (var def in list)
            result[def.ItemId] = def;
        return result;
    }
}
