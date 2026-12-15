using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

public record PrefixInfo(
    int Id,
    string NameZh,
    string NameEn,
    float DamageMult = 1f,
    float SpeedBonus = 0f,
    int DefenseBonus = 0,
    int ManaBonus = 0,
    float ValueMult = 1f
);

/// <summary>
/// Classic Terraria item modifier / prefix system (Reforging).
/// Applied to weapons, tools, and accessories via <see cref="ItemStack.PrefixId"/>.
/// </summary>
public static class ItemPrefix
{
    public const int None = 0;

    private static readonly Dictionary<int, PrefixInfo> Prefixes = new()
    {
        // Weapon / Tool prefixes
        [1] = new(1, "传奇的", "Legendary", DamageMult: 1.15f, SpeedBonus: 0.10f, ValueMult: 2.10f),
        [2] = new(2, "虚幻的", "Unreal", DamageMult: 1.15f, SpeedBonus: 0.10f, ValueMult: 2.10f),
        [3] = new(3, "神话的", "Mythical", DamageMult: 1.15f, SpeedBonus: 0.10f, ValueMult: 2.10f),
        [4] = new(4, "神级的", "Godly", DamageMult: 1.15f, ValueMult: 1.75f),
        [5] = new(5, "恶魔的", "Demonic", DamageMult: 1.15f, ValueMult: 1.60f),
        [6] = new(6, "无情的", "Ruthless", DamageMult: 1.18f, ValueMult: 1.35f),
        [7] = new(7, "锋利的", "Sharp", DamageMult: 1.15f, ValueMult: 1.30f),
        [8] = new(8, "轻盈的", "Light", DamageMult: 1.00f, SpeedBonus: 0.15f, ValueMult: 1.25f),
        [9] = new(9, "破损的", "Broken", DamageMult: 0.70f, ValueMult: 0.50f),

        // Accessory prefixes
        [20] = new(20, "护佑的", "Warding", DefenseBonus: 4, ValueMult: 1.45f),
        [21] = new(21, "装甲的", "Armored", DefenseBonus: 3, ValueMult: 1.32f),
        [22] = new(22, "险恶的", "Menacing", DamageMult: 1.04f, ValueMult: 1.45f),
        [23] = new(23, "迅捷的", "Quick", SpeedBonus: 0.04f, ValueMult: 1.35f),
        [24] = new(24, "奥秘的", "Arcane", ManaBonus: 20, ValueMult: 1.35f),
    };

    private static readonly int[] WeaponPool = [1, 2, 3, 4, 5, 6, 7, 8, 9];
    private static readonly int[] AccessoryPool = [20, 21, 22, 23, 24];

    public static PrefixInfo? Get(int prefixId) =>
        prefixId > 0 && Prefixes.TryGetValue(prefixId, out var info) ? info : null;

    public static int RollRandom(ItemCategory category)
    {
        int[] pool = category == ItemCategory.Accessory ? AccessoryPool : WeaponPool;
        return pool[GD.RandRange(0, pool.Length - 1)];
    }

    public static string FormatItemName(string itemId, int prefixId)
    {
        string baseName = ItemArt.Name(itemId);
        var info = Get(prefixId);
        if (info == null) return baseName;
        bool zh = TranslationServer.GetLocale().StartsWith("zh", StringComparison.Ordinal);
        return zh ? $"{info.NameZh}{baseName}" : $"{info.NameEn} {baseName}";
    }
}
