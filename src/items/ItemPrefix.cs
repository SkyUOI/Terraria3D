using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Item.TryGetPrefixStatMultipliersForItem / Player.GrantPrefixBenefits values.
/// IDs and key names match Terraria 1.4.6.2 PrefixID exactly.
/// </summary>
public record PrefixInfo(
    int Id,
    string VanillaKey,
    float DamageMult = 1f,
    float KnockbackMult = 1f,
    float UseSpeedMult = 1f,
    float ShootSpeedMult = 1f,
    float ManaCostMult = 1f,
    float SizeMult = 1f,
    int CritBonus = 0,
    int ArmorPenetration = 0,
    int TagDamageBonus = 0,
    int DefenseBonus = 0,
    int ManaBonus = 0,
    int AllCritBonus = 0,
    float MoveSpeedBonus = 0f,
    float MeleeSpeedBonus = 0f,
    float ValueMult = 1f)
{
    /// <summary>
    /// Legacy player-facing speed fraction used by the weapon animation/cooldown code:
    /// positive values mean a faster (shorter) use time. Accessory movement-speed prefixes
    /// expose their flat speed bonus here for tooltip display.
    /// </summary>
    public float SpeedBonus => MoveSpeedBonus != 0f
        ? MoveSpeedBonus
        : UseSpeedMult > 0f && UseSpeedMult != 1f ? 1f / UseSpeedMult - 1f : 0f;
}

/// <summary>
/// Classic Terraria item modifier / prefix system (Reforging).
/// Display names reuse vanilla <c>Items.Prefix.*</c> translations.
/// </summary>
public static class ItemPrefix
{
    public const int None = 0;
    public const int ReforgeCostCopper = 50;

    private static readonly Dictionary<int, PrefixInfo> Prefixes = new()
    {
        [1] = new(Id: 1, VanillaKey: "Large", SizeMult: 1.12f, ValueMult: 1.12f),
        [2] = new(Id: 2, VanillaKey: "Massive", SizeMult: 1.18f, ValueMult: 1.18f),
        [3] = new(Id: 3, VanillaKey: "Dangerous", DamageMult: 1.05f, SizeMult: 1.05f, CritBonus: 2, ValueMult: 1.1466f),
        [4] = new(Id: 4, VanillaKey: "Savage", DamageMult: 1.1f, KnockbackMult: 1.1f, SizeMult: 1.1f, ValueMult: 1.331f),
        [5] = new(Id: 5, VanillaKey: "Sharp", DamageMult: 1.15f, ValueMult: 1.15f),
        [6] = new(Id: 6, VanillaKey: "Pointy", DamageMult: 1.1f, ValueMult: 1.1f),
        [7] = new(Id: 7, VanillaKey: "Tiny", SizeMult: 0.82f, ValueMult: 0.82f),
        [8] = new(Id: 8, VanillaKey: "Terrible", DamageMult: 0.85f, KnockbackMult: 0.85f, SizeMult: 0.87f, ValueMult: 0.628575f),
        [9] = new(Id: 9, VanillaKey: "Small", SizeMult: 0.9f, ValueMult: 0.9f),
        [10] = new(Id: 10, VanillaKey: "Dull", DamageMult: 0.85f, ValueMult: 0.85f),
        [11] = new(Id: 11, VanillaKey: "Unhappy", KnockbackMult: 0.9f, UseSpeedMult: 1.1f, SizeMult: 0.9f, ValueMult: 0.729f),
        [12] = new(Id: 12, VanillaKey: "Bulky", DamageMult: 1.05f, KnockbackMult: 1.1f, UseSpeedMult: 1.15f, SizeMult: 1.1f, ValueMult: 1.07993f),
        [13] = new(Id: 13, VanillaKey: "Shameful", DamageMult: 0.9f, KnockbackMult: 0.8f, SizeMult: 1.1f, ValueMult: 0.792f),
        [14] = new(Id: 14, VanillaKey: "Heavy", KnockbackMult: 1.15f, UseSpeedMult: 1.1f, ValueMult: 1.035f),
        [15] = new(Id: 15, VanillaKey: "Light", KnockbackMult: 0.9f, UseSpeedMult: 0.85f, ValueMult: 1.035f),
        [16] = new(Id: 16, VanillaKey: "Sighted", DamageMult: 1.1f, CritBonus: 3, ValueMult: 1.166f),
        [17] = new(Id: 17, VanillaKey: "Rapid", UseSpeedMult: 0.85f, ShootSpeedMult: 1.1f, ValueMult: 1.265f),
        [18] = new(Id: 18, VanillaKey: "Hasty", UseSpeedMult: 0.9f, ShootSpeedMult: 1.15f, ValueMult: 1.265f),
        [19] = new(Id: 19, VanillaKey: "Intimidating", KnockbackMult: 1.15f, ShootSpeedMult: 1.05f, ValueMult: 1.2075f),
        [20] = new(Id: 20, VanillaKey: "Deadly", DamageMult: 1.1f, KnockbackMult: 1.05f, UseSpeedMult: 0.95f, ShootSpeedMult: 1.05f, CritBonus: 2, ValueMult: 1.32432f),
        [21] = new(Id: 21, VanillaKey: "Staunch", DamageMult: 1.1f, KnockbackMult: 1.15f, ValueMult: 1.265f),
        [22] = new(Id: 22, VanillaKey: "Awful", DamageMult: 0.85f, KnockbackMult: 0.9f, ShootSpeedMult: 0.9f, ValueMult: 0.6885f),
        [23] = new(Id: 23, VanillaKey: "Lethargic", UseSpeedMult: 1.15f, ShootSpeedMult: 0.9f, ValueMult: 0.765f),
        [24] = new(Id: 24, VanillaKey: "Awkward", KnockbackMult: 0.8f, UseSpeedMult: 1.1f, ValueMult: 0.72f),
        [25] = new(Id: 25, VanillaKey: "Powerful", DamageMult: 1.15f, UseSpeedMult: 1.1f, CritBonus: 1, ValueMult: 1.0557f),
        [26] = new(Id: 26, VanillaKey: "Mystic", DamageMult: 1.1f, ManaCostMult: 0.85f, ValueMult: 1.265f),
        [27] = new(Id: 27, VanillaKey: "Adept", ManaCostMult: 0.85f, ValueMult: 1.15f),
        [28] = new(Id: 28, VanillaKey: "Masterful", DamageMult: 1.15f, KnockbackMult: 1.05f, ManaCostMult: 0.85f, ValueMult: 1.38862f),
        [29] = new(Id: 29, VanillaKey: "Inept", ManaCostMult: 1.1f, ValueMult: 0.9f),
        [30] = new(Id: 30, VanillaKey: "Ignorant", DamageMult: 0.9f, ManaCostMult: 1.2f, ValueMult: 0.72f),
        [31] = new(Id: 31, VanillaKey: "Deranged", DamageMult: 0.9f, KnockbackMult: 0.9f, ValueMult: 0.81f),
        [32] = new(Id: 32, VanillaKey: "Intense", DamageMult: 1.1f, ManaCostMult: 1.15f, ValueMult: 0.935f),
        [33] = new(Id: 33, VanillaKey: "Taboo", KnockbackMult: 1.1f, UseSpeedMult: 0.9f, ManaCostMult: 1.1f, ValueMult: 1.089f),
        [34] = new(Id: 34, VanillaKey: "Celestial", DamageMult: 1.1f, KnockbackMult: 1.1f, UseSpeedMult: 1.1f, ManaCostMult: 0.9f, ValueMult: 1.1979f),
        [35] = new(Id: 35, VanillaKey: "Furious", DamageMult: 1.15f, KnockbackMult: 1.15f, ManaCostMult: 1.2f, ValueMult: 1.058f),
        [36] = new(Id: 36, VanillaKey: "Keen", CritBonus: 3, ValueMult: 1.06f),
        [37] = new(Id: 37, VanillaKey: "Superior", DamageMult: 1.1f, KnockbackMult: 1.1f, CritBonus: 3, ValueMult: 1.2826f),
        [38] = new(Id: 38, VanillaKey: "Forceful", KnockbackMult: 1.15f, ValueMult: 1.15f),
        [39] = new(Id: 39, VanillaKey: "Broken", DamageMult: 0.7f, KnockbackMult: 0.8f, ValueMult: 0.56f),
        [40] = new(Id: 40, VanillaKey: "Damaged", DamageMult: 0.85f, ValueMult: 0.85f),
        [41] = new(Id: 41, VanillaKey: "Shoddy", DamageMult: 0.9f, KnockbackMult: 0.85f, ValueMult: 0.765f),
        [42] = new(Id: 42, VanillaKey: "Quick", UseSpeedMult: 0.9f, ValueMult: 1.1f),
        [43] = new(Id: 43, VanillaKey: "Deadly2", DamageMult: 1.1f, UseSpeedMult: 0.9f, ValueMult: 1.21f),
        [44] = new(Id: 44, VanillaKey: "Agile", UseSpeedMult: 0.9f, CritBonus: 3, ValueMult: 1.166f),
        [45] = new(Id: 45, VanillaKey: "Nimble", UseSpeedMult: 0.95f, ValueMult: 1.05f),
        [46] = new(Id: 46, VanillaKey: "Murderous", DamageMult: 1.07f, UseSpeedMult: 0.94f, CritBonus: 3, ValueMult: 1.20225f),
        [47] = new(Id: 47, VanillaKey: "Slow", UseSpeedMult: 1.15f, ValueMult: 0.85f),
        [48] = new(Id: 48, VanillaKey: "Sluggish", UseSpeedMult: 1.2f, ValueMult: 0.8f),
        [49] = new(Id: 49, VanillaKey: "Lazy", UseSpeedMult: 1.08f, ValueMult: 0.92f),
        [50] = new(Id: 50, VanillaKey: "Annoying", DamageMult: 0.8f, UseSpeedMult: 1.15f, ValueMult: 0.68f),
        [51] = new(Id: 51, VanillaKey: "Nasty", DamageMult: 1.05f, KnockbackMult: 0.9f, UseSpeedMult: 0.9f, CritBonus: 2, ValueMult: 1.08108f),
        [52] = new(Id: 52, VanillaKey: "Manic", DamageMult: 0.9f, UseSpeedMult: 0.9f, ManaCostMult: 0.9f, ValueMult: 1.089f),
        [53] = new(Id: 53, VanillaKey: "Hurtful", DamageMult: 1.1f, ValueMult: 1.1f),
        [54] = new(Id: 54, VanillaKey: "Strong", KnockbackMult: 1.15f, ValueMult: 1.15f),
        [55] = new(Id: 55, VanillaKey: "Unpleasant", DamageMult: 1.05f, KnockbackMult: 1.15f, ValueMult: 1.2075f),
        [56] = new(Id: 56, VanillaKey: "Weak", KnockbackMult: 0.8f, ValueMult: 0.8f),
        [57] = new(Id: 57, VanillaKey: "Ruthless", DamageMult: 1.18f, KnockbackMult: 0.9f, ValueMult: 1.062f),
        [58] = new(Id: 58, VanillaKey: "Frenzying", DamageMult: 0.85f, UseSpeedMult: 0.85f, ValueMult: 0.9775f),
        [59] = new(Id: 59, VanillaKey: "Godly", DamageMult: 1.15f, KnockbackMult: 1.15f, CritBonus: 5, ValueMult: 1.45475f),
        [60] = new(Id: 60, VanillaKey: "Demonic", DamageMult: 1.15f, CritBonus: 5, ValueMult: 1.265f),
        [61] = new(Id: 61, VanillaKey: "Zealous", CritBonus: 5, ValueMult: 1.1f),
        [62] = new(Id: 62, VanillaKey: "Hard", DefenseBonus: 1, ValueMult: 1.05f),
        [63] = new(Id: 63, VanillaKey: "Guarding", DefenseBonus: 2, ValueMult: 1.1f),
        [64] = new(Id: 64, VanillaKey: "Armored", DefenseBonus: 3, ValueMult: 1.15f),
        [65] = new(Id: 65, VanillaKey: "Warding", DefenseBonus: 4, ValueMult: 1.2f),
        [66] = new(Id: 66, VanillaKey: "Arcane", ManaBonus: 20, ValueMult: 1.15f),
        [67] = new(Id: 67, VanillaKey: "Precise", AllCritBonus: 2, ValueMult: 1.1f),
        [68] = new(Id: 68, VanillaKey: "Lucky", AllCritBonus: 4, ValueMult: 1.2f),
        [69] = new(Id: 69, VanillaKey: "Jagged", DamageMult: 1.01f, ValueMult: 1.05f),
        [70] = new(Id: 70, VanillaKey: "Spiked", DamageMult: 1.02f, ValueMult: 1.1f),
        [71] = new(Id: 71, VanillaKey: "Angry", DamageMult: 1.03f, ValueMult: 1.15f),
        [72] = new(Id: 72, VanillaKey: "Menacing", DamageMult: 1.04f, ValueMult: 1.2f),
        [73] = new(Id: 73, VanillaKey: "Brisk", MoveSpeedBonus: 0.01f, ValueMult: 1.05f),
        [74] = new(Id: 74, VanillaKey: "Fleeting", MoveSpeedBonus: 0.02f, ValueMult: 1.1f),
        [75] = new(Id: 75, VanillaKey: "Hasty2", MoveSpeedBonus: 0.03f, ValueMult: 1.15f),
        [76] = new(Id: 76, VanillaKey: "Quick2", MoveSpeedBonus: 0.04f, ValueMult: 1.2f),
        [77] = new(Id: 77, VanillaKey: "Wild", MeleeSpeedBonus: 0.01f, ValueMult: 1.05f),
        [78] = new(Id: 78, VanillaKey: "Rash", MeleeSpeedBonus: 0.02f, ValueMult: 1.1f),
        [79] = new(Id: 79, VanillaKey: "Intrepid", MeleeSpeedBonus: 0.03f, ValueMult: 1.15f),
        [80] = new(Id: 80, VanillaKey: "Violent", MeleeSpeedBonus: 0.04f, ValueMult: 1.2f),
        [81] = new(Id: 81, VanillaKey: "Legendary", DamageMult: 1.15f, KnockbackMult: 1.15f, UseSpeedMult: 0.9f, SizeMult: 1.1f, CritBonus: 5, ValueMult: 1.76025f),
        [82] = new(Id: 82, VanillaKey: "Unreal", DamageMult: 1.15f, KnockbackMult: 1.15f, UseSpeedMult: 0.9f, ShootSpeedMult: 1.1f, CritBonus: 5, ValueMult: 1.76025f),
        [83] = new(Id: 83, VanillaKey: "Mythical", DamageMult: 1.15f, KnockbackMult: 1.15f, UseSpeedMult: 0.9f, ManaCostMult: 0.9f, CritBonus: 5, ValueMult: 1.76025f),
        [84] = new(Id: 84, VanillaKey: "Legendary2", DamageMult: 1.17f, KnockbackMult: 1.17f, CritBonus: 8, ValueMult: 1.58792f),
        [85] = new(Id: 85, VanillaKey: "Fabled", DamageMult: 1.15f, KnockbackMult: 1.15f, ArmorPenetration: 10, TagDamageBonus: 3, ValueMult: 1.65775f),
        [86] = new(Id: 86, VanillaKey: "Loyal", DamageMult: 1.1f, KnockbackMult: 1.05f, ArmorPenetration: 5, TagDamageBonus: 3, ValueMult: 1.35337f),
        [87] = new(Id: 87, VanillaKey: "Worthy", DamageMult: 1.15f, ArmorPenetration: 8, ValueMult: 1.288f),
        [88] = new(Id: 88, VanillaKey: "Focused", DamageMult: 1.1f, TagDamageBonus: 3, ValueMult: 1.199f),
        [89] = new(Id: 89, VanillaKey: "Patient", DamageMult: 0.95f, TagDamageBonus: 3, ValueMult: 1.0355f),
        [90] = new(Id: 90, VanillaKey: "Rabid", DamageMult: 1.1f, KnockbackMult: 0.9f, ValueMult: 0.99f),
        [91] = new(Id: 91, VanillaKey: "IllTempered", DamageMult: 0.95f, ArmorPenetration: 10, ValueMult: 1.0925f),
        [92] = new(Id: 92, VanillaKey: "Petty", DamageMult: 0.7f, ValueMult: 0.7f),
        [93] = new(Id: 93, VanillaKey: "Feeble", KnockbackMult: 0.75f, ValueMult: 0.75f),
        [94] = new(Id: 94, VanillaKey: "Skittish", DamageMult: 0.85f, KnockbackMult: 0.9f, ValueMult: 0.765f),
        [95] = new(Id: 95, VanillaKey: "Eager", ArmorPenetration: 25, ValueMult: 1.375f),
        [96] = new(Id: 96, VanillaKey: "Ballistic", TagDamageBonus: 5, ValueMult: 1.15f),
        [97] = new(Id: 97, VanillaKey: "Scraggling", KnockbackMult: 1.25f, ValueMult: 1.25f),
    };

    // Vanilla PrefixLegacy.Prefixes pools (Terraria 1.4.6.2).
    private static readonly int[] SwordPool =
        [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 36, 37, 38, 53, 54, 55,
         39, 40, 56, 41, 57, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 59, 60, 61, 81];
    private static readonly int[] SpearPool =
        [36, 37, 38, 53, 54, 55, 39, 40, 56, 41, 57, 59, 60, 61];
    private static readonly int[] GunsBowsPool =
        [16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 58, 36, 37, 38, 53, 54, 55,
         39, 40, 56, 41, 57, 42, 44, 45, 46, 47, 48, 49, 50, 51, 59, 60, 61, 82];
    private static readonly int[] MagicPool =
        [26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 52, 36, 37, 38, 53, 54, 55,
         39, 40, 56, 41, 57, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 59, 60, 61, 83];
    private static readonly int[] SummonPool =
        [85, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97,
         55, 38, 54, 53, 57, 40, 56, 41, 39];
    private static readonly int[] BoomerangPool =
        [36, 37, 38, 53, 54, 55, 39, 40, 56, 41, 57, 59, 60, 61];
    private static readonly int[] TerrarianYoyoPool =
        [36, 37, 38, 53, 54, 55, 39, 40, 56, 41, 57, 59, 60, 61, 84];
    private static readonly int[] AccessoryPool =
        [62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80];

    // Vanilla magic weapons (Item.cs / Player.cs ItemCheck_Shoot): staves that actually
    // cast spells must use PrefixesForMagic (Mythical/Mystic), not the summon pool.
    private static readonly HashSet<string> MagicItemIds = new(StringComparer.Ordinal)
    {
        "AmberStaff", "AmethystStaff", "ApprenticeStaffT3", "ArcSurge", "BatScepter", "BeeGun",
        "BejeweledStaff", "BlizzardStaff", "BookStaff", "BubbleGun", "ChargedBlasterCannon",
        "ClingerStaff", "CrystalStorm", "CrystalVileShard", "CursedFlames", "DaybloomStaff",
        "DemonScythe", "DiamondStaff", "EmeraldStaff", "FairyQueenMagicItem", "Flamelash",
        "FlowerofFrost", "FrostStaff", "GoldenShower", "HeatRay", "InfernoFork",
        "LaserMachinegun", "LaserRifle", "LastPrism", "LeafBlower", "LunarFlareBook",
        "MagicDagger", "MagicMissile", "MagicalHarp", "MagnetSphere", "MeteorStaff",
        "NebulaArcanum", "NebulaBlaze", "NettleBurst", "NimbusRod", "PoisonStaff",
        "RainbowRod", "RazorbladeTyphoon", "Razorpine", "RubyStaff", "SapphireStaff",
        "ShadowFlameHexDoll", "ShadowbeamStaff", "SkyFracture", "SoulDrain", "SpaceGun",
        "SparkleGuitar", "SpectreStaff", "SpiritFlame", "StaffofEarth", "ThunderStaff",
        "TopazStaff", "ToxicFlask", "UnholyTrident", "VenomStaff", "WandOfSparking",
        "WaspGun", "WaterBolt", "WeatherPain",
    };

    private static readonly HashSet<string> SummonItemIds = new(StringComparer.Ordinal)
    {
        "EmpressBlade", "Smolstar", "Terraprisma", "HoundiusShootius",
    };

    public static PrefixInfo? Get(int prefixId) =>
        prefixId > 0 && Prefixes.TryGetValue(prefixId, out var info) ? info : null;

    public static bool CanReforge(ItemCategory category) =>
        category is ItemCategory.Weapon or ItemCategory.Tool or ItemCategory.Accessory;

    public static bool CanReforge(ItemType type) =>
        CanReforge(type.Category) && (type.Category == ItemCategory.Accessory || type.Damage > 0);

    /// <summary>Vanilla Item.Prefix display damage rounding: Math.Round(damage * dmg).</summary>
    public static int ApplyWeaponDamage(int baseDamage, int prefixId, float equipmentDamageBonus = 0f)
    {
        if (baseDamage <= 0) return 0;
        float damageMult = Get(prefixId)?.DamageMult ?? 1f;
        int prefixed = (int)Math.Round((float)baseDamage * damageMult);
        return Math.Max(1, (int)(prefixed * (1f + equipmentDamageBonus) + 5e-6f));
    }

    private static int[] PoolFor(ItemCategory category, ItemType? type, string? itemId)
    {
        if (category == ItemCategory.Accessory) return AccessoryPool;
        if (category == ItemCategory.Tool) return SwordPool;
        string id = itemId ?? string.Empty;
        if (SummonItemIds.Contains(id) ||
            id.EndsWith("Whip", StringComparison.Ordinal) ||
            (id.EndsWith("Staff", StringComparison.Ordinal) && !MagicItemIds.Contains(id)))
            return SummonPool;
        if (MagicItemIds.Contains(id) || MagicWeaponCatalog.Exists(id) ||
            id.Contains("Wand", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Tome", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Book", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Scepter", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Magic", StringComparison.OrdinalIgnoreCase))
            return MagicPool;
        if (id.Contains("Bow", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Gun", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Launcher", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Cannon", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Rifle", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Repeater", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Blaster", StringComparison.OrdinalIgnoreCase))
            return GunsBowsPool;
        if (id.Contains("Boomerang", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Chakram", StringComparison.OrdinalIgnoreCase))
            return BoomerangPool;
        if (id == "Terrarian") return TerrarianYoyoPool;
        if (id.Contains("Spear", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Lance", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Glaive", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Halberd", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Trident", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Naginata", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Pike", StringComparison.OrdinalIgnoreCase))
            return SpearPool;
        return SwordPool;
    }

    public static int RollRandom(ItemCategory category, ItemType? type = null, string? itemId = null)
    {
        int[] pool = PoolFor(category, type, itemId);
        return pool[GD.RandRange(0, pool.Length - 1)];
    }

    public static int RollDifferent(ItemCategory category, int previousId, ItemType? type = null, string? itemId = null)
    {
        int[] pool = PoolFor(category, type, itemId);
        if (pool.Length == 1) return pool[0];
        for (int attempt = 0; attempt < 16; attempt++)
        {
            int rolled = RollRandom(category, type, itemId);
            if (rolled != previousId) return rolled;
        }
        int index = Array.IndexOf(pool, previousId);
        return pool[(Math.Max(0, index) + 1) % pool.Length];
    }

    public static string FormatItemName(string itemId, int prefixId)
    {
        string baseName = ItemArt.Name(itemId);
        var info = Get(prefixId);
        if (info == null) return baseName;
        string prefixKey = $"Items.Prefix.{info.VanillaKey}";
        string prefix = TranslationServer.Translate(prefixKey).ToString();
        if (prefix == prefixKey) prefix = info.VanillaKey;
        return string.IsNullOrEmpty(prefix) ? baseName : $"{prefix} {baseName}";
    }
}
