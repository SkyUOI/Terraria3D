using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.8.5 WorldGen.KillTile_ShouldDropSeeds / KillTile_GetItemDrops
/// case 3/73: breaking wild grass/flower tiles has a 1/2 chance to drop one
/// Seed (283) when the player carries a Blowpipe (281) or Blowgun (986).
/// </summary>
public static class PlantDropRules
{
    public const string SeedItemId = "Seed";
    public const string BlowpipeItemId = "Blowpipe";
    public const string BlowgunItemId = "Blowgun";
    public const string HayItemId = "Hay";
    public const string SickleItemId = "Sickle";

    public static bool IsSeedDroppingPlant(string? blockId) =>
        blockId is "TallGrass" or "YellowMarigold" or "SkyBlueFlower";

    public static bool ShouldDropSeeds(string? blockId, bool hasBlowpipe, bool hasBlowgun)
    {
        if (!IsSeedDroppingPlant(blockId)) return false;
        return GD.RandRange(0, 1) == 0 && (hasBlowpipe || hasBlowgun);
    }

    public static bool ShouldDropSeeds(string? blockId, int forcedRoll, bool hasBlowpipe, bool hasBlowgun)
    {
        if (!IsSeedDroppingPlant(blockId)) return false;
        int roll = forcedRoll >= 0 ? forcedRoll : GD.RandRange(0, 1);
        return roll == 0 && (hasBlowpipe || hasBlowgun);
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_CutTiles Sickle (1786) branch: cutting plants in the
    /// tile 3/24/61/110/201/529/637 group yields Hay 1727 x Main.rand.Next(1, 3) (1..2).
    /// Project's cutout plants map to that group; CobwebBlock is excluded.
    /// </summary>
    public static bool IsHayDroppingPlant(string? blockId) => IsSeedDroppingPlant(blockId);

    public static int SickleHayDropCount(string? blockId, int roll)
    {
        if (!IsHayDroppingPlant(blockId)) return 0;
        return roll <= 0 ? 1 : 2;
    }
}
