using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.5.8 WorldGen.TryGrowingAbigailsFlower / NoNearbyAbigailsFlower /
/// HasValidGroundForAbigailsFlowerBelowSpot (tile 85 update) and
/// KillTile_GetItemDrops case 624 (always drops ItemID.AbogailsFlower 5114).
/// </summary>
public static class AbigailFlowerRules
{
    public const string PlantBlockId = "AbigailsFlower";
    public const string FlowerItemId = "AbigailsFlower";
    /// <summary>TryGrowingAbigailsFlower: Main.rand.Next(30) == 0.</summary>
    public const int GrowthChanceDenominator = 30;
    /// <summary>genRand.Next(max(10, i - 10), min(max - 10, i + 10)) = offsets -10..+9.</summary>
    public const int MinOffset = -10;
    public const int MaxOffset = 9;
    /// <summary>NoNearbyAbigailsFlower scans i +/- 120 and j +/- 120.</summary>
    public const int NearbyRadius = 120;
    /// <summary>
    /// 3D adaptation: the horizontal search stays at 241x241 cells, while the
    /// vertical band is limited to +/- 10 cells around the candidate because a
    /// full 241x241x241 scan is prohibitive. Vanilla tile 624 grows within
    /// +/- 10 tiles of its tombstone, so the band covers that growth envelope.
    /// </summary>
    public const int NearbyVerticalRadius = 10;

    /// <summary>TileID.Sets.Conversion.Grass plus tile 70 MushroomGrass and 633 AshGrass.</summary>
    public static bool IsValidGroundBlock(string? blockId) => blockId is
        "Grass" or "CorruptGrass" or "CrimsonGrass" or "HallowedGrass" or "MushroomGrass" or "AshGrass";

    public static bool ShouldAttemptGrowth(int roll) => roll == 0;

    public static bool IsValidOffset(int offset) => offset >= MinOffset && offset <= MaxOffset;

    public static bool CanPlaceAt(VoxelTool tool, Vector3I cell)
    {
        if (tool.GetVoxel(cell) != 0) return false;
        int below = (int)tool.GetVoxel(cell + Vector3I.Down);
        return below > 0 && Blocks.IsFullSolidModel(below) && IsValidGroundBlock(Blocks.Id(below));
    }

    public static bool HasNearbyFlower(VoxelTool tool, Vector3I center, out Vector3I found)
    {
        found = default;
        int model = Blocks.Model(PlantBlockId);
        if (model <= 0) return false;
        for (int x = -NearbyRadius; x <= NearbyRadius; x++)
            for (int z = -NearbyRadius; z <= NearbyRadius; z++)
                for (int y = -NearbyVerticalRadius; y <= NearbyVerticalRadius; y++)
                {
                    var cell = center + new Vector3I(x, y, z);
                    if ((int)tool.GetVoxel(cell) == model)
                    {
                        found = cell;
                        return true;
                    }
                }
        return false;
    }
}
