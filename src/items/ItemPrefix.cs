using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

public record PrefixInfo(
    int Id,
    string VanillaKey,
    float DamageMult = 1f,
    float SpeedBonus = 0f,
    int DefenseBonus = 0,
    int ManaBonus = 0,
    float ValueMult = 1f
);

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
        [1] = new(1, "Legendary", DamageMult: 1.15f, SpeedBonus: 0.10f, ValueMult: 2.10f),
        [2] = new(2, "Unreal", DamageMult: 1.15f, SpeedBonus: 0.10f, ValueMult: 2.10f),
        [3] = new(3, "Mythical", DamageMult: 1.15f, SpeedBonus: 0.10f, ValueMult: 2.10f),
        [4] = new(4, "Godly", DamageMult: 1.15f, ValueMult: 1.75f),
        [5] = new(5, "Demonic", DamageMult: 1.15f, ValueMult: 1.60f),
        [6] = new(6, "Ruthless", DamageMult: 1.18f, ValueMult: 1.35f),
        [7] = new(7, "Sharp", DamageMult: 1.15f, ValueMult: 1.30f),
        [8] = new(8, "Light", DamageMult: 1.00f, SpeedBonus: 0.15f, ValueMult: 1.25f),
        [9] = new(9, "Broken", DamageMult: 0.70f, ValueMult: 0.50f),
        [20] = new(20, "Warding", DefenseBonus: 4, ValueMult: 1.45f),
        [21] = new(21, "Armored", DefenseBonus: 3, ValueMult: 1.32f),
        [22] = new(22, "Menacing", DamageMult: 1.04f, ValueMult: 1.45f),
        [23] = new(23, "Quick", SpeedBonus: 0.04f, ValueMult: 1.35f),
        [24] = new(24, "Arcane", ManaBonus: 20, ValueMult: 1.35f),
    };

    private static readonly int[] WeaponPool = [1, 2, 3, 4, 5, 6, 7, 8, 9];
    private static readonly int[] AccessoryPool = [20, 21, 22, 23, 24];

    public static PrefixInfo? Get(int prefixId) =>
        prefixId > 0 && Prefixes.TryGetValue(prefixId, out var info) ? info : null;

    public static bool CanReforge(ItemCategory category) =>
        category is ItemCategory.Weapon or ItemCategory.Tool or ItemCategory.Accessory;

    public static bool CanReforge(ItemType type) =>
        CanReforge(type.Category) && (type.Category == ItemCategory.Accessory || type.Damage > 0);

    public static int RollRandom(ItemCategory category)
    {
        int[] pool = category == ItemCategory.Accessory ? AccessoryPool : WeaponPool;
        return pool[GD.RandRange(0, pool.Length - 1)];
    }

    public static int RollDifferent(ItemCategory category, int previousId)
    {
        int[] pool = category == ItemCategory.Accessory ? AccessoryPool : WeaponPool;
        if (pool.Length == 1) return pool[0];
        for (int attempt = 0; attempt < 16; attempt++)
        {
            int rolled = RollRandom(category);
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
