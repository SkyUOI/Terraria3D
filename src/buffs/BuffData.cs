using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.buffs;

/// <summary>Positive or negative effect.</summary>
public enum BuffCategory
{
    Buff,
    Debuff,
}

/// <summary>
/// Stat modifiers a buff can apply. All values default to 0 (no effect).
/// Negative values reduce stats (used by debuffs).
/// </summary>
public record BuffEffect(
    float HealthRegenPerSec = 0f,
    float ManaRegenPerSec = 0f,
    int DefenseBonus = 0,
    float SpeedMultiplier = 0f,
    float DamageMultiplier = 0f,
    int MaxHealthBonus = 0,
    int MaxManaBonus = 0,
    float DamagePerSec = 0f,
    int CritBonus = 0,
    float MeleeSpeedBonus = 0f,
    float MinionKnockbackBonus = 0f,
    float PickSpeedReduction = 0f,
    float MeleeDamageBonus = 0f,
    int MeleeCritBonus = 0,
    float MagicDamageBonus = 0f,
    int MaxMinionsBonus = 0,
    float AmmoSaveChance = 0f,
    float MaxHealthPercentBonus = 0f,
    float DamageReduction = 0f,
    float ArrowDamageBonus = 0f,
    int FishingPowerBonus = 0,
    float SummonDamageBonus = 0f
)
{
    /// <summary>Whether this effect does nothing.</summary>
    public bool IsEmpty =>
        HealthRegenPerSec == 0f
        && ManaRegenPerSec == 0f
        && DefenseBonus == 0
        && SpeedMultiplier == 0f
        && DamageMultiplier == 0f
        && MaxHealthBonus == 0
        && MaxManaBonus == 0
        && DamagePerSec == 0f
        && CritBonus == 0
        && MeleeSpeedBonus == 0f
        && MinionKnockbackBonus == 0f
        && PickSpeedReduction == 0f
        && MeleeDamageBonus == 0f
        && MeleeCritBonus == 0
        && MagicDamageBonus == 0f
        && MaxMinionsBonus == 0
        && AmmoSaveChance == 0f
        && MaxHealthPercentBonus == 0f
        && DamageReduction == 0f
        && ArrowDamageBonus == 0f
        && FishingPowerBonus == 0
        && SummonDamageBonus == 0f;

    /// <summary>Combine two effects additively.</summary>
    public static BuffEffect operator +(BuffEffect a, BuffEffect b) => new(
        HealthRegenPerSec: a.HealthRegenPerSec + b.HealthRegenPerSec,
        ManaRegenPerSec: a.ManaRegenPerSec + b.ManaRegenPerSec,
        DefenseBonus: a.DefenseBonus + b.DefenseBonus,
        SpeedMultiplier: a.SpeedMultiplier + b.SpeedMultiplier,
        DamageMultiplier: a.DamageMultiplier + b.DamageMultiplier,
        MaxHealthBonus: a.MaxHealthBonus + b.MaxHealthBonus,
        MaxManaBonus: a.MaxManaBonus + b.MaxManaBonus,
        DamagePerSec: a.DamagePerSec + b.DamagePerSec,
        CritBonus: a.CritBonus + b.CritBonus,
        MeleeSpeedBonus: a.MeleeSpeedBonus + b.MeleeSpeedBonus,
        MinionKnockbackBonus: a.MinionKnockbackBonus + b.MinionKnockbackBonus,
        PickSpeedReduction: a.PickSpeedReduction + b.PickSpeedReduction,
        MeleeDamageBonus: a.MeleeDamageBonus + b.MeleeDamageBonus,
        MeleeCritBonus: a.MeleeCritBonus + b.MeleeCritBonus,
        MagicDamageBonus: a.MagicDamageBonus + b.MagicDamageBonus,
        MaxMinionsBonus: a.MaxMinionsBonus + b.MaxMinionsBonus,
        AmmoSaveChance: a.AmmoSaveChance + b.AmmoSaveChance,
        MaxHealthPercentBonus: a.MaxHealthPercentBonus + b.MaxHealthPercentBonus,
        DamageReduction: a.DamageReduction + b.DamageReduction,
        ArrowDamageBonus: a.ArrowDamageBonus + b.ArrowDamageBonus,
        FishingPowerBonus: a.FishingPowerBonus + b.FishingPowerBonus,
        SummonDamageBonus: a.SummonDamageBonus + b.SummonDamageBonus
    );
}

/// <summary>
/// Data-driven buff definition. One entry per buff type.
/// Follows the same registry pattern as ItemRegistry, BlockRegistry, etc.
/// </summary>
public record BuffData(
    string Name,
    BuffCategory Category,
    float DefaultDuration,     // seconds, 0 = permanent
    BuffEffect? Effects = null,
    string Group = "",
    bool Cancelable = true,
    string? DowngradeTo = null   // e.g. Nebula level 3 -> 2 -> 1 on expiry (vanilla behavior)
);

/// <summary>
/// Central buff registry — delegates to <see cref="ModLoader.Content"/>
/// after mod loading.
/// </summary>
public static class BuffRegistry
{
    private static IReadOnlyDictionary<string, BuffData>? _data;

    /// <summary>Set by ModLoader after mod loading completes.</summary>
    internal static void SetRegistry(IReadOnlyDictionary<string, BuffData> registry)
    {
        _data = registry;
    }

    /// <summary>Look up buff data by ID.</summary>
    public static BuffData Get(string id)
    {
        if (_data != null && _data.TryGetValue(id, out var buff))
            return buff;
        return new BuffData("Unknown", BuffCategory.Buff, 0f);
    }

    /// <summary>Check if a buff ID is registered.</summary>
    public static bool Exists(string id) =>
        _data?.ContainsKey(id) ?? false;
}
