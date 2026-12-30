using System.Collections.Generic;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 DungeonGlobalBiomeChests + DungeonGenerationStyles biome chest
/// weapons: Jungle chest -> PiranhaGun 1156, Corruption chest -> ScourgeoftheCorruptor
/// 1571 (Crimson chest -> VampireKnives 1569), Hallow chest -> RainbowGun 1260,
/// Frozen chest -> StaffoftheFrostHydra 1572, Desert chest -> StormTigerStaff 4607.
/// </summary>
public static class DungeonBiomeChestRules
{
    public readonly record struct BiomeChestSpec(string ChestKey, string WeaponItemId);

    public const string JungleChestKey = "JungleChest";
    public const string CorruptionChestKey = "CorruptionChest";
    public const string CrimsonChestKey = "CrimsonChest";
    public const string HallowChestKey = "HallowedChest";
    public const string FrozenChestKey = "FrozenChest";
    public const string DesertChestKey = "DungeonDesertChest";

    public static string EvilChestKey(string worldEvil) =>
        worldEvil == "Crimson" ? CrimsonChestKey : CorruptionChestKey;

    public static string EvilWeaponItemId(string worldEvil) =>
        worldEvil == "Crimson" ? "VampireKnives" : "ScourgeoftheCorruptor";

    /// <summary>Order matches the five dungeon vault sites in Main.EnsureStructureDecorations.</summary>
    public static IReadOnlyList<BiomeChestSpec> WorldChests(string worldEvil) =>
    [
        new(JungleChestKey, "PiranhaGun"),
        new(EvilChestKey(worldEvil), EvilWeaponItemId(worldEvil)),
        new(HallowChestKey, "RainbowGun"),
        new(FrozenChestKey, "StaffoftheFrostHydra"),
        new(DesertChestKey, "StormTigerStaff"),
    ];
}
