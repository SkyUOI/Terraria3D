using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Terraria3D.items;

public enum SpecialBowKind
{
    Standard,
    Hellwing,
    ShadowFlame,
    DaedalusStormbow,
    BloodRainBow,
    ChlorophyteShotbow,
}

/// <summary>
/// Vanilla 1.4.6.2 bow definition from Item.SetDefaults (Item 39, 44, 99, 655,
/// 658, 661, 725, 796, 923, 1229, 2515, 2747, 2888, 3019, 3029, 3052, 3480, 3486,
/// 3492, 3498, 3504, 3510, 3516, 4381, 5282). Phantasm 3540 is a channeled
/// held-projectile (630) special bow handled separately.
/// </summary>
public sealed class SpecialBowDefinition
{
    public string ItemId { get; init; } = "";
    public int ItemNumericId { get; init; }
    public int BaseDamage { get; init; }
    public float Knockback { get; init; }
    public int UseTimeTicks { get; init; }
    public int UseAnimationTicks { get; init; }
    public float ShootSpeedPxPerTick { get; init; }
    public int CritBonus { get; init; }
    public bool AutoReuse { get; init; }
    public SpecialBowKind Kind { get; init; } = SpecialBowKind.Standard;
    /// <summary>Forced projectile id for ShadowFlameBow (495) / BloodRainBow (819).</summary>
    public int ForcedProjectileId { get; init; }
}

public static class SpecialBowCatalog
{
    public const int HellwingProjectileId = 485;
    public const int ShadowFlameArrowProjectileId = 495;
    public const int BloodRainArrowProjectileId = 819;
    public const int WoodenArrowProjectileId = 1;

    // HellwingBow (3019): initial velocity ±0.19635 rad, steering target ±0.3927 rad.
    public const float HellwingInitialSpreadHalfRadians = 0.19634955f;
    public const float HellwingSteerSpreadHalfRadians = 0.3926991f;

    // Chlorophyte Shotbow (1229): 2 + 1/3 chance for 3 arrows; cumulative ±35*0.04.
    public const int ChlorophyteShotbowBaseCount = 2;
    public const float ChlorophyteShotbowExtraChance = 1f / 3f;
    public const int ChlorophyteShotbowSpreadRange = 35;
    public const float ChlorophyteShotbowSpreadFactor = 0.04f;

    // Daedalus Stormbow (3029): 3 arrows; 2 (1/3) for piercing arrows 91/4/5/41,
    // else +1 (1/3) extra for other arrows.
    public const int StormbowBaseCount = 3;
    public const float StormbowPiercingReduceChance = 1f / 3f;
    public const float StormbowExtraChance = 1f / 3f;
    public const int StormbowSpreadRange = 40;
    public const float StormbowSpreadFactor = 0.03f;
    public const int StormbowMinSpeedPercent = 75;
    public const int StormbowMaxSpeedPercent = 149;
    public const float StormbowSpawnAbovePx = 600f;
    public const float StormbowSpawnStepAbovePx = 150f;
    public const float StormbowSpawnLateralPx = 100f;
    public const float StormbowSpawnExtraLateralPx = 50f;
    public const float StormbowVerticalClampPx = 20f;

    // BloodRainBow (4381): 1-2 arrows with 1/3 +1; forced Projectile 819.
    public const int BloodRainSpawnMinCount = 1;
    public const int BloodRainSpawnMaxCount = 2;
    public const float BloodRainExtraChance = 1f / 3f;
    public const int BloodRainSpreadRangeX = 20;
    public const float BloodRainSpreadFactor = 0.03f;
    public const int BloodRainSpreadRangeY = 40;
    public const float BloodRainMinSpeedPercent = 55;
    public const float BloodRainMaxSpeedPercent = 79;
    public const float BloodRainSpawnAbovePx = 600f;
    public const float BloodRainSpawnStepAbovePx = 150f;
    public const float BloodRainSpawnLateralPx = 30f;
    public const float BloodRainSpawnExtraLateralPx = 50f;
    public const float BloodRainVerticalClampPx = 20f;

    public static readonly float[] StormbowPiercingProjectileIds = [91f, 4f, 5f, 41f];

    private static readonly Dictionary<string, SpecialBowDefinition> Definitions = Build();

    public static IReadOnlyDictionary<string, SpecialBowDefinition> All { get; } =
        new ReadOnlyDictionary<string, SpecialBowDefinition>(Definitions);

    public static bool TryGet(string? itemId, out SpecialBowDefinition definition)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(itemId!, out definition!);
    }

    public static bool Exists(string? itemId) => !string.IsNullOrEmpty(itemId) && Definitions.ContainsKey(itemId!);

    private static SpecialBowDefinition Bow(string id, int numericId, int damage, float knockback,
        int useTicks, float shootSpeed, bool autoReuse = false, int crit = 0,
        SpecialBowKind kind = SpecialBowKind.Standard, int forcedProjectileId = 0) =>
        new()
        {
            ItemId = id,
            ItemNumericId = numericId,
            BaseDamage = damage,
            Knockback = knockback,
            UseTimeTicks = useTicks,
            UseAnimationTicks = useTicks,
            ShootSpeedPxPerTick = shootSpeed,
            AutoReuse = autoReuse,
            CritBonus = crit,
            Kind = kind,
            ForcedProjectileId = forcedProjectileId,
        };

    private static Dictionary<string, SpecialBowDefinition> Build()
    {
        var list = new List<SpecialBowDefinition>
        {
            // Item 39 WoodenBow: useTime/Animation 30, damage 4, shootSpeed 6.1.
            Bow("WoodenBow", 39, 4, 0f, 30, 6.1f),
            // Item 2888 BeesKnees: useTime/Animation 23, damage 23, KB 3, speed 8;
            // Wooden Arrow (Projectile 1) is replaced by Projectile 469 (bee arrow).
            Bow("BeesKnees", 2888, 23, 3f, 23, 8f),
            // Item 5282 AshWoodBow: 25, damage 10, speed 6.6.
            Bow("AshWoodBow", 5282, 10, 0f, 25, 6.6f),
            // Item 2747 BorealWoodBow: 29, damage 6, speed 6.6.
            Bow("BorealWoodBow", 2747, 6, 0f, 29, 6.6f),
            // Item 3504 CopperBow: SetDefaults1(99) 29, damage 6, speed 6.6.
            Bow("CopperBow", 3504, 6, 0f, 29, 6.6f),
            // Item 44 DemonBow: 25, damage 14, speed 6.7, KB 1.
            Bow("DemonBow", 44, 14, 1f, 25, 6.7f),
            // Item 655 EbonwoodBow: 28, damage 8, speed 6.6.
            Bow("EbonwoodBow", 655, 8, 0f, 28, 6.6f),
            // Item 3516 GoldBow: 26, damage 11, speed 6.6.
            Bow("GoldBow", 3516, 11, 0f, 26, 6.6f),
            // Item 3019 HellwingBow: autoReuse, 13, damage 22, KB 5.5, speed 6;
            // Wooden Arrow (Projectile 1) is replaced by Projectile 485.
            Bow("HellwingBow", 3019, 22, 5.5f, 13, 6f, autoReuse: true,
                kind: SpecialBowKind.Hellwing),
            // Item 725 IceBow: autoReuse, 14, damage 39, KB 4.5, speed 10.
            Bow("IceBow", 725, 39, 4.5f, 14, 10f, autoReuse: true),
            // Item 99 IronBow: SetDefaults1(99) 28, damage 8, speed 6.6.
            Bow("IronBow", 99, 8, 0f, 28, 6.6f),
            // Item 3492 LeadBow: 27, damage 9, speed 6.6.
            Bow("LeadBow", 3492, 9, 0f, 27, 6.6f),
            // Item 2515 PalmWoodBow: 29, damage 6, speed 6.6.
            Bow("PalmWoodBow", 2515, 6, 0f, 29, 6.6f),
            // Item 661 PearlwoodBow: 20, damage 12, speed 7.
            Bow("PearlwoodBow", 661, 12, 0f, 20, 7f),
            // Item 3480 PlatinumBow: 25, damage 13, speed 6.6.
            Bow("PlatinumBow", 3480, 13, 0f, 25, 6.6f),
            // Item 658 RichMahoganyBow: 29, damage 6, speed 6.6.
            Bow("RichMahoganyBow", 658, 6, 0f, 29, 6.6f),
            // Item 923 ShadewoodBow: 28, damage 8, speed 6.6.
            Bow("ShadewoodBow", 923, 8, 0f, 28, 6.6f),
            // Item 3052 ShadowFlameBow: autoReuse, 20, damage 47, speed 11,
            // KB 4.5, crit +3; forced Projectile 495.
            Bow("ShadowFlameBow", 3052, 47, 4.5f, 20, 11f, autoReuse: true, crit: 3,
                kind: SpecialBowKind.ShadowFlame,
                forcedProjectileId: ShadowFlameArrowProjectileId),
            // Item 3510 SilverBow: 27, damage 9, speed 6.6.
            Bow("SilverBow", 3510, 9, 0f, 27, 6.6f),
            // Item 796 TendonBow: 30, damage 19, speed 6.7, KB 1.
            Bow("TendonBow", 796, 19, 1f, 30, 6.7f),
            // Item 3498 TinBow: 28, damage 7, speed 6.6.
            Bow("TinBow", 3498, 7, 0f, 28, 6.6f),
            // Item 3486 TungstenBow: 26, damage 10, speed 6.6.
            Bow("TungstenBow", 3486, 10, 0f, 26, 6.6f),
            // Item 3029 DaedalusStormbow: autoReuse, 19, damage 38, speed 12.5,
            // KB 2.25; arrows rain from the sky.
            Bow("DaedalusStormbow", 3029, 38, 2.25f, 19, 12.5f, autoReuse: true,
                kind: SpecialBowKind.DaedalusStormbow),
            // Item 1229 ChlorophyteShotbow: autoReuse, 19, damage 34, speed 11.5,
            // KB 2.75; 2-3 arrows per shot with cumulative spread.
            Bow("ChlorophyteShotbow", 1229, 34, 2.75f, 19, 11.5f, autoReuse: true,
                kind: SpecialBowKind.ChlorophyteShotbow),
            // Item 4381 BloodRainBow: DefaultToBow(19, 9, autoReuse), damage 14,
            // KB 3; forced Projectile 819; 1-3 arrows rain from the sky.
            Bow("BloodRainBow", 4381, 14, 3f, 19, 9f, autoReuse: true,
                kind: SpecialBowKind.BloodRainBow,
                forcedProjectileId: BloodRainArrowProjectileId),
        };
        var map = new Dictionary<string, SpecialBowDefinition>(list.Count);
        foreach (var def in list)
            map[def.ItemId] = def;
        return map;
    }
}
