namespace Terraria3D.world;

/// <summary>One regular compressed-dungeon chest slot (vanilla tile 21 regular chest styles).</summary>
public readonly record struct DungeonRegularChestSite(
    int Style, string Key, int Dx, int Dy, int Dz, bool UnlockedKeyChest);

/// <summary>
/// Vanilla WorldGen.GetDungeonLootAndChestStyle / DungeonUtils.GenerateDungeonRegularChest
/// 0..7 dungeonLootStyle cycle. The compressed 3D dungeon keeps its 3 catacomb wings and
/// expands the regular chest anchors to eight slots so every style primary appears:
/// 0 Muramasa, 1 CobaltShield, 2 AquaScepter (BubbleGun in Remix), 3 BlueMoon,
/// 4 MagicMissile, 5 Valor, 6 GoldenKey (chestStyle 0 = unlocked Gold Chest),
/// 7 Handgun.
/// </summary>
public static class DungeonRegularChestRules
{
    public const int StyleCount = 8;

    public static string PrimaryItemForStyle(int style, bool remix) => style switch
    {
        0 => "Muramasa",
        1 => "CobaltShield",
        2 => remix ? "BubbleGun" : "AquaScepter",
        3 => "BlueMoon",
        4 => "MagicMissile",
        5 => "Valor",
        6 => "GoldenKey",
        7 => "Handgun",
        _ => string.Empty,
    };

    /// <summary>Offsets from (DungeonCenterX, DungeonTopY, DungeonCenterZ); shared by core and outer sites.</summary>
    public static DungeonRegularChestSite[] Sites =>
    [
        new(0, "Dungeon", 3, -17, 2, false),
        new(1, "DungeonStyle1", -5, -17, -4, false),
        new(2, "DungeonStyle2", 3, -17, -4, false),
        new(3, "DungeonPink", -8, -37, 6, false),
        new(4, "DungeonGreen", 8, -59, -6, false),
        new(5, "DungeonStyle5", -9, -37, 2, false),
        // Vanilla style 6 sets chestStyle = 0: an unlocked Gold Chest supplying GoldenKey.
        new(6, "DungeonKeyChest", -14, -37, 9, true),
        new(7, "DungeonStyle7", 11, -59, -7, false),
    ];
}
