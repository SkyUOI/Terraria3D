using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>Broad item category for inventory grouping.</summary>
public enum ItemCategory
{
    Material,
    Weapon,
    Armor,
    Accessory,
    Consumable,
    Tool,
    Block,
    Ammo,
    Vanity,
}

/// <summary>
/// Data-driven item definition. Mirrors the same record + registry pattern
/// used by <c>BlockInfo</c> and <c>EntityType</c>.
/// </summary>
public record ItemType(
    string DisplayName,
    ItemCategory Category,
    int MaxStack,
    bool IsConsumable = false,
    string Tooltip = "",
    int Damage = 0,
    int Defense = 0,
    float DamageBonus = 0f,
    float SpeedBonus = 0f,
    int ManaBonus = 0,
    int HealthBonus = 0,
    string? BuffOnUse = null,
    float? BuffDuration = null,
    float RangedDamageBonus = 0f,
    int RangedCritBonus = 0,
    float MagicDamageBonus = 0f,
    int MagicCritBonus = 0,
    float SummonDamageBonus = 0f,
    int MaxMinionsBonus = 0,
    int MaxTurretsBonus = 0,
    float WhipRangeBonus = 0f,
    float ManaCostReduction = 0f,
    float AmmoSaveChance = 0f,
    int CritBonus = 0,
    float MeleeDamageBonus = 0f,
    int MeleeCritBonus = 0,
    float MeleeSpeedBonus = 0f,
    float LifeRegenBonus = 0f,
    int HealAmount = 0,
    int ManaAmount = 0,
    int TileBoost = 0,
    float? KnockBack = null
);

/// <summary>
/// Central item registry. Delegates to <see cref="ModLoader.Content"/>
/// after mod loading completes. One line per item — mods add items
/// via <c>AddItem()</c> in <see cref="Mod.Load"/>.
/// </summary>
public static class ItemRegistry
{
    private static IReadOnlyDictionary<string, ItemType>? _types;

    /// <summary>Set by ModLoader after mod loading completes.</summary>
    internal static void SetRegistry(IReadOnlyDictionary<string, ItemType> registry)
    {
        _types = registry;
    }

    /// <summary>Look up item metadata by string ID.</summary>
    public static ItemType Get(string id)
    {
        if (_types != null && _types.TryGetValue(id, out var type))
            return type;
        // Fallback for pre-initialization
        return new ItemType("Unknown", ItemCategory.Material, 1);
    }

    /// <summary>Check whether an item ID is registered.</summary>
    public static bool Exists(string id) =>
        _types?.ContainsKey(id) ?? false;
}
