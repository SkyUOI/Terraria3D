using System;
using System.Collections.Generic;

namespace Terraria3D.achievements;

/// <summary>
/// Vanilla 1.4.6.2 AchievementInitializer conditions that are driven by shared
/// Terraria3D systems (item acquisition, crafting, dawn, boss defeat).
/// Item IDs are the vanilla <c>ItemID</c> values from the achievement's
/// ItemPickupCondition / ItemCraftCondition, mapped to Terraria3D item IDs.
/// </summary>
public static class VanillaAchievementTriggers
{
    public const string TimberId = "TIMBER";
    public const string BenchedId = "BENCHED";
    public const string YouCanDoItId = "YOU_CAN_DO_IT";
    public const string EyeOnYouId = "EYE_ON_YOU";
    public const string PetThePetId = "PET_THE_PET";

    // AchievementInitializer: ItemPickupCondition.Create(9, 619, 2504, 620, 2503,
    // 2260, 621, 911, 1729, 5215) — Wood, Ebonwood, PalmWood, RichMahogany,
    // BorealWood, DynastyWood, Pearlwood, Shadewood, SpookyWood, AshWood.
    private static readonly HashSet<string> TimberWoodItemIds = new(StringComparer.Ordinal)
    {
        "Wood",
        "Ebonwood",
        "PalmWood",
        "RichMahogany",
        "BorealWood",
        "DynastyWood",
        "Pearlwood",
        "Shadewood",
        "SpookyWood",
        "AshWood",
    };

    // AchievementInitializer: ItemCraftCondition.Create(ItemID.Sets.Workbenches),
    // the 44 vanilla workbench item IDs from ItemID.cs.
    private static readonly HashSet<string> WorkbenchItemIds = new(StringComparer.Ordinal)
    {
        "WorkBench",
        "EbonwoodWorkBench",
        "RichMahoganyWorkBench",
        "PearlwoodWorkBench",
        "BorealWoodWorkBench",
        "BoneWorkBench",
        "CactusWorkBench",
        "FleshWorkBench",
        "MushroomWorkBench",
        "SlimeWorkBench",
        "ShadewoodWorkBench",
        "LihzahrdWorkBench",
        "BlueDungeonWorkBench",
        "GreenDungeonWorkBench",
        "PinkDungeonWorkBench",
        "ObsidianWorkBench",
        "GothicWorkBench",
        "PumpkinWorkBench",
        "SpookyWorkBench",
        "DynastyWorkBench",
        "HoneyWorkBench",
        "FrozenWorkBench",
        "SteampunkWorkBench",
        "PalmWoodWorkBench",
        "SkywareWorkbench",
        "GlassWorkBench",
        "LivingWoodWorkBench",
        "MartianWorkBench",
        "MeteoriteWorkBench",
        "MarbleWorkBench",
        "GraniteWorkBench",
        "CrystalWorkbench",
        "GoldenWorkbench",
        "SpiderWorkbench",
        "LesionWorkbench",
        "SolarWorkbench",
        "VortexWorkbench",
        "NebulaWorkbench",
        "StardustWorkbench",
        "SandstoneWorkbench",
        "BambooWorkbench",
        "CoralWorkbench",
        "BalloonWorkbench",
        "AshWoodWorkbench",
    };

    public static IReadOnlySet<string> TimberWoodItems => TimberWoodItemIds;
    public static IReadOnlySet<string> WorkbenchItems => WorkbenchItemIds;

    public static bool IsTimberWood(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && TimberWoodItemIds.Contains(itemId);

    public static bool IsWorkbenchItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && WorkbenchItemIds.Contains(itemId);

    /// <summary>Vanilla TIMBER: acquire any vanilla wood item for the first time.</summary>
    public static bool NotifyItemAcquired(string? itemId)
    {
        if (!IsTimberWood(itemId)) return false;
        return AchievementManager.Unlock(TimberId);
    }

    /// <summary>Vanilla BENCHED: craft any workbench item.</summary>
    public static bool NotifyItemCrafted(string? itemId)
    {
        if (!IsWorkbenchItem(itemId)) return false;
        return AchievementManager.Unlock(BenchedId);
    }

    /// <summary>
    /// Vanilla YOU_CAN_DO_IT: ProgressionEvent 1 fires from Main.StartDay when the
    /// night ends at 4:30 AM while the player is alive.
    /// </summary>
    public static bool NotifyDawn(bool survivedNight)
    {
        if (!survivedNight) return false;
        return AchievementManager.Unlock(YouCanDoItId);
    }

    /// <summary>Vanilla EYE_ON_YOU: NPCKilledCondition 4 (Eye of Cthulhu).</summary>
    public static bool NotifyNpcDefeated(string? npcTypeId)
    {
        if (npcTypeId != "EyeOfCthulhu") return false;
        return AchievementManager.Unlock(EyeOnYouId);
    }

    /// <summary>Vanilla PET_THE_PET: AchievementsHelper special event 21 (Do).</summary>
    public static bool NotifyPetThePet() => AchievementManager.Unlock(PetThePetId);
}
