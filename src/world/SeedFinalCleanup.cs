using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.FinalSeedCleanup mapped to generated LOD0 voxel chunks.
/// Scans each column top-to-bottom. A falling block without a full solid block below is
/// repaired by replacing itself or the cell below it with its hardened conversion target:
/// Sand -> HardenedSand, Ebonsand -> CorruptHardenedSand, Crimsand -> CrimsonHardenedSand,
/// Pearlsand -> HallowHardenedSand, Silt -> Stone, Slush -> Snow.
/// The 2D vertical rule only inspects the same column, so X/Z chunk seams are independent.
/// Apply() skips its y=0 row because the below-neighbor lives in another span; Generator
/// supplies one extra row above each LOD0 chunk (height sy+1), so a falling block just
/// above the chunk is processed and hardens the original chunk's top row before discard.
/// Old saved chunks generated before this pass are not retroactively migrated.
/// </summary>
public static class SeedFinalCleanup
{
    /// <summary>Vanilla FinalSeedCleanup num2 switch for the six registered falling blocks.</summary>
    public static string HardenedBlockIdFor(string? fallingBlockId) => fallingBlockId switch
    {
        "Sand" => "HardenedSand",
        "EbonsandBlock" => "CorruptHardenedSand",
        "CrimsandBlock" => "CrimsonHardenedSand",
        "Pearlsand" => "HallowHardenedSand",
        "SiltBlock" => "Stone",
        "SlushBlock" => "Snow",
        _ => string.Empty,
    };

    /// <summary>
    /// Apply FinalSeedCleanup to one generated chunk data span (Z-X-Y layout with Y ascending).
    /// Returns the number of cells rewritten.
    /// </summary>
    public static int Apply(Span<ushort> data, Vector3I size)
    {
        if (size.X <= 0 || size.Y <= 1 || size.Z <= 0) return 0;
        long required = (long)size.X * size.Y * size.Z;
        if (required > data.Length) return 0;

        int sx = size.X;
        int sy = size.Y;
        int sz = size.Z;
        int converted = 0;
        for (int z = 0; z < sz; z++)
        {
            for (int x = 0; x < sx; x++)
            {
                int column = (z * sx + x) * sy;
                // Terraria scans j (Y) top-to-bottom, i.e. descending Y in the 3D voxel grid.
                // y = 0 has its below-neighbor outside this span; Generator's extra top
                // row (size.Y+1) handles the previous boundary via the chunk above.
                for (int y = sy - 1; y >= 1; y--)
                {
                    int index = column + y;
                    ushort model = data[index];
                    if (model == 0) continue;

                    string id = Blocks.Id(model);
                    if (!FallingBlockSystem.IsFallingBlockId(id)) continue;

                    ushort belowModel = data[index - 1];
                    // Vanilla SolidTile3: active solid block that is not solid-top/platform.
                    if (belowModel != 0 && Blocks.IsSolidModel(belowModel) &&
                        !Blocks.IsPlatformModel(belowModel))
                        continue;

                    string targetId = HardenedBlockIdFor(id);
                    if (string.IsNullOrEmpty(targetId)) continue;
                    int target = Blocks.Model(targetId);
                    if (target <= 0) continue;

                    // Top row's above-neighbor lives in the chunk above; treat as air.
                    ushort aboveModel = y + 1 < sy ? data[index + 1] : (ushort)0;
                    bool aboveOk = aboveModel == 0 || IsKillable(aboveModel, 0);
                    bool belowActive = belowModel != 0;
                    bool belowNotKillable = belowActive && !IsKillable(belowModel, model);
                    if (aboveOk && belowActive && belowNotKillable)
                        data[index] = (ushort)target;
                    else
                        data[index - 1] = (ushort)target;
                    converted++;
                }
            }
        }
        return converted;
    }

    /// <summary>
    /// One-time old-save migration over an already loaded live VoxelTool grid. Uses the same
    /// vanilla above/below rule as Apply() on cells inside [min,max] while skipping cells
    /// recorded as player edits; target writes require IsAreaEditable and invoke onConverted.
    /// </summary>
    public static int MigrateLiveGrid(VoxelTool? tool, Vector3I min, Vector3I max,
        Func<Vector3I, bool> skip, Action<Vector3I, int>? onConverted = null)
    {
        if (tool == null) return 0;
        if (max.X < min.X || max.Y <= min.Y || max.Z < min.Z) return 0;
        int converted = 0;
        for (int x = min.X; x <= max.X; x++)
        {
            for (int z = min.Z; z <= max.Z; z++)
            {
                for (int y = max.Y; y > min.Y; y--)
                {
                    var cell = new Vector3I(x, y, z);
                    if (skip(cell)) continue;
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    if (!FallingBlockSystem.IsFallingBlockId(id)) continue;

                    var belowCell = cell + Vector3I.Down;
                    if (belowCell.Y < min.Y) continue;
                    if (skip(belowCell)) continue;
                    int belowModel = (int)tool.GetVoxel(belowCell);
                    if (belowModel > 0 && Blocks.IsSolidModel(belowModel) &&
                        !Blocks.IsPlatformModel(belowModel))
                        continue;

                    string targetId = HardenedBlockIdFor(id);
                    if (string.IsNullOrEmpty(targetId)) continue;
                    int target = Blocks.Model(targetId);
                    if (target <= 0) continue;

                    int aboveModel = y + 1 <= max.Y ? (int)tool.GetVoxel(cell + Vector3I.Up) : 0;
                    bool aboveOk = aboveModel == 0 || IsKillable((ushort)aboveModel, 0);
                    bool belowActive = belowModel != 0;
                    bool belowNotKillable = belowActive && !IsKillable((ushort)belowModel, (ushort)model);
                    Vector3I targetCell = aboveOk && belowActive && belowNotKillable ? cell : belowCell;
                    if (targetCell.X < min.X || targetCell.X > max.X ||
                        targetCell.Y < min.Y || targetCell.Y > max.Y ||
                        targetCell.Z < min.Z || targetCell.Z > max.Z)
                        continue;
                    if (skip(targetCell)) continue;
                    if (!tool.IsAreaEditable(new Aabb((Vector3)targetCell, Vector3.One)))
                        continue;
                    tool.SetVoxel(targetCell, (ulong)target);
                    onConverted?.Invoke(targetCell, target);
                    converted++;
                }
            }
        }
        return converted;
    }

    /// <summary>
    /// 3D mapping of WorldGen.CanKillTile for the plain terrain block registry:
    /// every active block is killable unless a different vanilla tile above blocks it
    /// (tree trunks / cactus / blocking frame tiles), using per-species vanilla tree
    /// TileIDs instead of the texture placeholder 191.
    /// </summary>
    private static bool IsKillable(ushort model, ushort aboveModel)
    {
        if (model == 0) return false;
        if (aboveModel == model) return true;
        string id = Blocks.Id(model);
        if (aboveModel == 0) return true;
        string aboveId = Blocks.Id(aboveModel);
        int targetTile = MiningSystem.VanillaTileIdForBlock(id);
        int aboveTile = MiningSystem.VanillaTileIdForBlock(aboveId);
        if (aboveTile != targetTile)
        {
            TileFrameKind aboveFrame = Blocks.FrameKindOf(aboveModel);
            if (Blocks.IsTreeTrunk(aboveId) && aboveFrame != TileFrameKind.TreeBranchOrRoot)
                return false;
            if (Blocks.IsCactusBlock(aboveId) && aboveFrame != TileFrameKind.CactusArm)
                return false;
            if (MiningSystem.IsCanKillTileBlockingAboveType(aboveTile))
                return false;
        }
        return true;
    }
}
