using System;
using System.Globalization;
using Terraria3D.entities;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Bestiary unlock rules (BestiaryEntry / CommonEnemyUICollectionInfoProvider /
/// TownNPCUICollectionInfoProvider / UIBestiaryTest.GetUnlockProgress) adapted to the
/// EntityRegistry keys. Kill counts use the vanilla default banner threshold of 50
/// (ItemID.Sets.DefaultKillsForBannerNeeded) because the per-banner table is not
/// implemented; boss entries use vanilla quickUnlock (1 kill fully unlocks).
/// </summary>
public static class BestiaryTracker
{
    public const int DefaultKillsForBannerNeeded = 50;
    public const int MaxKillCount = 999999999;

    /// <summary>Map runtime entity TypeIds (e.g. PirateEnemy_212) to Bestiary registry keys.</summary>
    public static string ResolveKey(string typeId)
    {
        if (string.IsNullOrEmpty(typeId))
            return string.Empty;
        if (EntityRegistry.Exists(typeId))
            return typeId;
        if (typeId.StartsWith("PirateEnemy_", StringComparison.Ordinal) &&
            int.TryParse(typeId["PirateEnemy_".Length..], out int pirateId) &&
            PirateEnemy.Info.TryGetValue(pirateId, out var pirate))
        {
            return EntityRegistry.Exists(pirate.NameKey) ? pirate.NameKey : string.Empty;
        }
        if (typeId.StartsWith("MartianEnemy_", StringComparison.Ordinal) &&
            int.TryParse(typeId["MartianEnemy_".Length..], out int martianId))
        {
            if (martianId == 384)
                return "ForceBubble";
            if (martianId == 399)
                return "MartianProbe";
            if (MartianEnemy.Info.TryGetValue(martianId, out var martian) &&
                EntityRegistry.Exists(martian.NameKey))
                return martian.NameKey;
        }
        if (typeId.StartsWith("MoonEnemy_", StringComparison.Ordinal) &&
            int.TryParse(typeId["MoonEnemy_".Length..], out int moonId) &&
            MoonEventEnemy.Info.TryGetValue(moonId, out var moon) &&
            EntityRegistry.Exists(moon.NameKey))
            return moon.NameKey;
        if (typeId.StartsWith("BloodMoonEnemy_", StringComparison.Ordinal) &&
            int.TryParse(typeId["BloodMoonEnemy_".Length..], out int bloodId))
        {
            string key = bloodId switch
            {
                586 => "ZombieMerman",
                587 => "EyeballFlyingFish",
                619 => "BloodSquid",
                620 => "GoblinShark",
                621 or 622 or 623 => "BloodEelHead",
                618 => "BloodNautilus",
                _ => string.Empty,
            };
            return !string.IsNullOrEmpty(key) && EntityRegistry.Exists(key) ? key : string.Empty;
        }
        return string.Empty;
    }

    /// <summary>Vanilla CommonEnemyUICollectionInfoProvider.GetUnlockStateByKillCount.</summary>
    public static int GetUnlockStateByKillCount(int killCount, bool quickUnlock,
        int fullKillCountNeeded = DefaultKillsForBannerNeeded)
    {
        if (quickUnlock && killCount > 0)
            return 4;
        if (killCount >= fullKillCountNeeded)
            return 4;
        if (killCount >= fullKillCountNeeded / 2)
            return 3;
        if (killCount >= fullKillCountNeeded / 5)
            return 2;
        if (killCount >= 1)
            return 1;
        return 0;
    }

    public static int GetUnlockState(EntityCategory category, int killCount, bool chatted)
    {
        if (category == EntityCategory.Npc)
            return chatted ? 4 : 0;
        if (category == EntityCategory.Critter)
            return killCount > 0 ? 4 : 0;
        return GetUnlockStateByKillCount(killCount, category == EntityCategory.Boss);
    }

    /// <summary>Vanilla Utils.PrettifyPercentDisplay for drop rates ("P" or "P4" under 0.1%).</summary>
    public static string FormatDropPercent(float fraction)
    {
        if (fraction <= 0f) return "0%";
        if (fraction >= 1f) return "100%";
        string format = fraction < 0.001f ? "P4" : "P";
        string formatted = fraction.ToString(format, CultureInfo.InvariantCulture)
            .TrimEnd('0', '%', ' ')
            .TrimEnd('.', ' ')
            .TrimStart('0', ' ');
        return string.IsNullOrEmpty(formatted) ? "0%" : formatted + "%";
    }

    /// <summary>Vanilla Utils.PrettifyPercentDisplay(fraction, "P2") equivalent.</summary>
    public static string FormatPercent(float fraction)
    {
        if (fraction <= 0f)
            return "0%";
        if (fraction >= 1f)
            return "100%";
        string formatted = fraction.ToString("P2", CultureInfo.InvariantCulture)
            .TrimEnd('0', '%', ' ')
            .TrimEnd('.', ' ')
            .TrimStart('0', ' ');
        return string.IsNullOrEmpty(formatted) ? "0%" : formatted + "%";
    }
}
