using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla TileID 12 / TileObjectData Style2x2 footprint in the 3D voxel grid:
/// bottom-left anchor cell (0,0,0) plus right (1,0,0), top (0,1,0) and top-right (1,1,0)
/// companion cells in the same Z layer. Anchor renders the 2x2x1 heart mesh; companions use
/// appended empty-mesh part models so the four solid cells collapse, mine and drop as one object.
/// </summary>
internal static class WildLifeCrystalBlockRules
{
    public const string BlockId = "LifeCrystalBlock";

    public static readonly Vector3I[] CellOffsets =
    [
        new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 0),
    ];

    public static bool IsModel(int model) => WildLifeCrystalVisual.IsCrystalModel(model);

    public static void CollectNearbyCrystalCells(VoxelTool tool, Vector3I cell, List<Vector3I> result)
    {
        result.Clear();
        for (int dx = 0; dx <= 1; dx++)
        {
            for (int dy = 0; dy <= 1; dy++)
            {
                var anchor = new Vector3I(cell.X - dx, cell.Y - dy, cell.Z);
                foreach (Vector3I offset in CellOffsets)
                {
                    Vector3I c = anchor + offset;
                    if (!IsModel((int)tool.GetVoxel(c))) continue;
                    if (!result.Contains(c)) result.Add(c);
                }
            }
        }
    }

    /// <summary>Anchor cell of the crystal containing <paramref name="cell"/> (survives a removed hit cell).</summary>
    public static Vector3I FindAnchor(VoxelTool tool, Vector3I cell, List<Vector3I>? collected = null)
    {
        var cells = collected ?? new List<Vector3I>();
        CollectNearbyCrystalCells(tool, cell, cells);
        foreach (Vector3I c in cells)
        {
            if (WildLifeCrystalVisual.IsAnchorModel((int)tool.GetVoxel(c)))
                return c;
        }
        if (cells.Count > 0)
        {
            int minX = int.MaxValue, minY = int.MaxValue;
            foreach (Vector3I c in cells)
            {
                minX = Math.Min(minX, c.X);
                minY = Math.Min(minY, c.Y);
            }
            return new Vector3I(minX, minY, cell.Z);
        }
        return cell;
    }
}
