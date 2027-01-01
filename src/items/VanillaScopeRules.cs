using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 scope / pan / spawn-area rules for Rifle Scope (1300),
/// Sniper Scope (1858), Recon Scope (4005) and held Binoculars (1299).
/// </summary>
public static class VanillaScopeRules
{
    public const string RifleScopeItemId = "RifleScope";
    public const string SniperScopeItemId = "SniperScope";
    public const string ReconScopeItemId = "ReconScope";
    public const string BinocularsItemId = "Binoculars";
    public const string SniperRifleItemId = "SniperRifle";

    // Vanilla screens: NPC.sWidth = 1920, NPC.sHeight = 1200, while the project's
    // base spawn ranges (42 / 23.5 / 31 world units) were calibrated to a 1080p view.
    public const float ReferenceScreenWidth = 1920f;
    public const float ReferenceScreenHeight = 1080f;
    public const float ReferenceHalfWidthTiles = ReferenceScreenWidth / 16f / 2f; // 60 tiles
    public const float ReferenceHalfHeightTiles = ReferenceScreenHeight / 16f / 2f; // 33.75 tiles

    // Main.UpdateCameraPan: maxPanSpeed = 36 px per 60 Hz tick.
    public const float TicksPerSecond = 60f;
    public const float MaxPanSpeedPixelsPerTick = 36f;
    public const float MaxPanSpeedPixelsPerSecond = MaxPanSpeedPixelsPerTick * TicksPerSecond;
    public const float PanReferenceHalfWidth = ReferenceScreenWidth * 0.5f; // 960 px
    public const float PanReferenceHalfHeight = ReferenceScreenHeight * 0.5f; // 540 px

    public const float ScopePanFactor = 0.5f;
    public const float SniperRiflePanFactor = 2f / 3f;
    public const float SniperRifleWithScopePanFactor = 0.8f;
    public const float BinocularsPanFactor = 2f / 3f;

    /// <summary>
    /// Vanilla Item.useAmmo = AmmoID.Bullet / CandyCorn / Stake / Gel (23) / Solution.
    /// Item 23 is AmmoID.Gel: Flamethrower and Elf Melter qualify for the scope flag.
    /// </summary>
    private static readonly HashSet<string> ScopeAmmoWeaponIds = new(StringComparer.Ordinal)
    {
        // Bullet
        "FlintlockPistol", "Musket", "Minishark", "Handgun", "PhoenixBlaster",
        "ClockworkAssaultRifle", "Megashark", "Shotgun", "TacticalShotgun",
        "TheUndertaker", "Boomstick", "SniperRifle", "VenusMagnum", "Uzi",
        "SnowballCannon", "SDMG", "RedRyder", "ChainGun", "Revolver", "Gatligator",
        "Xenopopper", "VortexBeater", "OnyxBlaster", "QuadBarrelShotgun", "PewMaticHorn",
        // CandyCorn / Stake
        "CandyCornRifle", "StakeLauncher",
        // Gel (AmmoID 23)
        "Flamethrower", "ElfMelter",
        // Solution
        "Clentaminator", "Clentaminator2",
    };

    public static bool IsScopeAccessory(string? itemId) =>
        itemId is RifleScopeItemId or SniperScopeItemId or ReconScopeItemId;

    public static bool HeldItemUsesScopeAmmo(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && ScopeAmmoWeaponIds.Contains(itemId!);

    /// <summary>Vanilla Player.GetPanControlValues (Player.cs 4375-4390).</summary>
    public static void GetPanControlValues(bool scopeActive, string? heldItemId,
        out float panFactor, out bool needsMouseRight)
    {
        panFactor = -1f;
        needsMouseRight = true;
        if (scopeActive) panFactor = ScopePanFactor;
        if (heldItemId == SniperRifleItemId) panFactor = SniperRiflePanFactor;
        if (heldItemId == SniperRifleItemId && scopeActive) panFactor = SniperRifleWithScopePanFactor;
        if (heldItemId == BinocularsItemId)
        {
            panFactor = BinocularsPanFactor;
            needsMouseRight = false;
        }
    }

    /// <summary>
    /// Vanilla NPC.Spawner.GetSpawnArea num3 (NPC.cs 749-772). Returns 0 when the
    /// selected item / scope does not expand the spawn and safe areas.
    /// </summary>
    public static float GetSpawnAreaDivisor(bool scopeActive, string? heldItemId)
    {
        if (heldItemId != SniperRifleItemId && heldItemId != BinocularsItemId && !scopeActive)
            return 0f;
        if (heldItemId == SniperRifleItemId && scopeActive) return 1.25f;
        if (heldItemId == SniperRifleItemId) return 1.5f;
        if (heldItemId == BinocularsItemId) return 1.5f;
        return scopeActive ? 2f : 0f;
    }

    /// <summary>Horizontal spawn extent increase in world units: (int)(60 tiles / divisor) * 0.5.</summary>
    public static float GetSpawnHorizontalIncrease(float divisor) =>
        divisor > 0f ? (int)(ReferenceHalfWidthTiles / divisor) * 0.5f : 0f;

    /// <summary>Vertical spawn extent increase in world units: (int)(33.75 tiles / divisor) * 0.5.</summary>
    public static float GetSpawnVerticalIncrease(float divisor) =>
        divisor > 0f ? (int)(ReferenceHalfHeightTiles / divisor) * 0.5f : 0f;
}
