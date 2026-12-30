using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.KillTile_ShouldDropSeeds / KillTile_GetItemDrops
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
    public const string SkyBlueFlowerBlockId = "SkyBlueFlower";
    public const string SkyBlueFlowerItemId = "SkyBlueFlower";
    public const string JungleRoseBlockId = "JungleRose";
    public const string JungleRoseItemId = "JungleRose";
    public const string VinesBlockId = "Vines";
    public const string JungleVinesBlockId = "JungleVines";
    public const string VineRopeItemId = "VineRope";
    public const string CordageGuideItemId = "CordageGuide";
    public const string HallowedPlantsBlockId = "HallowedPlants";
    public const string LuckyCloverItemId = "LuckyClover";
    public const string MushroomPlantsBlockId = "MushroomPlants";
    public const string MushroomGrassSeedsItemId = "MushroomGrassSeeds";
    public const string GlowingMushroomItemId = "GlowingMushroom";
    public const string AshPlantsBlockId = "AshPlants";
    public const string CorruptPlantsBlockId = "CorruptPlants";
    public const string CrimsonPlantsBlockId = "CrimsonPlants";
    public const string AshGrassSeedsItemId = "AshGrassSeeds";
    public const int AshPlantsSeedDropDenominator = 100;
    /// <summary>WorldGen.KillTile_GetItemDrops tile 61: Main.rand.Next(20) == 0.</summary>
    public const int JungleRoseDropDenominator = 20;

    public static bool IsSeedDroppingPlant(string? blockId) =>
        blockId is "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or HallowedPlantsBlockId;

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
    /// Project's cutout plants map to that group; tile 61 JungleRose is included while
    /// staying out of the tile 3/73 seed-dropping set; CobwebBlock is excluded.
    /// </summary>
    public static bool IsHayDroppingPlant(string? blockId) =>
        IsSeedDroppingPlant(blockId) || blockId == JungleRoseBlockId || blockId == MushroomPlantsBlockId ||
        blockId == AshPlantsBlockId || blockId == CorruptPlantsBlockId || blockId == CrimsonPlantsBlockId;

    /// <summary>Vanilla WorldGen.KillTile_GetItemDrops case 227: dye flower drops its own item.</summary>
    public static int SkyBlueFlowerDropCount(string? blockId) =>
        blockId == SkyBlueFlowerBlockId ? 1 : 0;

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 61 (frameX 108..126): 1/20 Jungle Rose.
    /// rollOverride -1 uses randomized Next(20); deterministic tests pass 0..19.
    /// </summary>
    public static int JungleRoseDropCount(string? blockId, int rollOverride = -1)
    {
        if (blockId != JungleRoseBlockId) return 0;
        int roll = rollOverride >= 0 ? rollOverride : GD.RandRange(0, JungleRoseDropDenominator - 1);
        return roll == 0 ? 1 : 0;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 52/62/382: Main.rand.Next(2) == 0
    /// drops VineRope 2996 only when the closest player has Player.cordage
    /// (CordageGuide 3068 equipped).
    /// </summary>
    public static int VineRopeDropCount(string? blockId, int rollOverride, bool hasCordageGuide)
    {
        if (blockId != VinesBlockId && blockId != JungleVinesBlockId || !hasCordageGuide) return 0;
        int roll = rollOverride >= 0 ? rollOverride : GD.RandRange(0, 1);
        return roll == 0 ? 1 : 0;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_DropBait tile 73 frameX<108: Main.rand.Next(1000)==0
    /// drops Lucky Clover 5574 (Lucky Clover shimmers to Wilted Clover 5575).
    /// </summary>
    public const int LuckyCloverDropDenominator = 1000;

    public static int LuckyCloverDropCount(string? blockId, int rollOverride = -1, bool flowerFrame = false)
    {
        if (blockId != HallowedPlantsBlockId || flowerFrame) return 0;
        int roll = rollOverride >= 0 ? rollOverride : GD.RandRange(0, LuckyCloverDropDenominator - 1);
        return roll == 0 ? 1 : 0;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 71/72 (MushroomPlants / GlowingMushroomBlock):
    /// 1/40 chance MushroomGrassSeeds (194), else 1/2 chance GlowingMushroom (183).
    /// seedRollOverride/mushroomRollOverride &lt; 0 use random rolls; deterministic tests
    /// pass 0..39 and 0..1.
    /// </summary>
    public static (int Seeds, int Mushrooms) MushroomPlantDrops(string? blockId,
        int seedRollOverride = -1, int mushroomRollOverride = -1)
    {
        if (blockId != MushroomPlantsBlockId) return (0, 0);
        int seedRoll = seedRollOverride >= 0 ? seedRollOverride : GD.RandRange(0, 39);
        if (seedRoll % 40 == 0) return (1, 0);
        int mushroomRoll = mushroomRollOverride >= 0 ? mushroomRollOverride : GD.RandRange(0, 1);
        return mushroomRoll % 2 == 0 ? (0, 1) : (0, 0);
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 637 (AshPlants): Main.rand.Next(100)==0
    /// drops AshGrassSeeds 5214; otherwise no item. rollOverride &lt; 0 uses randomized
    /// Next(100); deterministic tests pass 0..99.
    /// </summary>
    public static int AshPlantsSeedDropCount(string? blockId, int rollOverride = -1)
    {
        if (blockId != AshPlantsBlockId) return 0;
        int roll = rollOverride >= 0 ? rollOverride : GD.RandRange(0, AshPlantsSeedDropDenominator - 1);
        return roll == 0 ? 1 : 0;
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_CutTiles Sickle branch: tile 3/24/61/110/201/529/637
    /// yield Hay Next(1,3) (1..2); tile 73/74/113 yield Hay Next(2,5) (2..4).
    /// </summary>
    public static int SickleHayDropCount(string? blockId, int roll)
    {
        if (!IsHayDroppingPlant(blockId)) return 0;
        if (blockId == HallowedPlantsBlockId)
        {
            int clamped = roll < 0 ? 0 : roll > 2 ? 2 : roll;
            return 2 + clamped;
        }
        return roll <= 0 ? 1 : 2;
    }
}
