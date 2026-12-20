using Godot;

namespace Terraria3D;

public partial class PlacedHouseItem
{
    // Tile 376 uses Style2x2, origin (0,1) in Terraria's downward Y.
    // Extend the two-cell width along Z. VoxelPos is the bottom minimum corner.
    public static bool IsFishingCrate(string id) =>
        (id.EndsWith("Crate") || id.EndsWith("CrateHard")) && MeshFor(id)?.HasMeta("fishing_crate") == true;

    internal Aabb CrateBounds => new(GlobalPosition - new Vector3(1, 0, 1) * Constants.BlockSize,
        Vector3.One * (2 * Constants.BlockSize));

    private void SetupCrate(MeshInstance3D visual)
    {
        AddToGroup("fishing_crates");
        // The last two texels in CoordinateHeights [16,18] overlap the floor.
        visual.Position = Vector3.Down * (Constants.BlockSize / 8);
        float side = 2 * Constants.BlockSize;
        float thickness = Constants.BlockSize / 8;
        var top = new StaticBody3D { Name = "CrateTop", Position = Vector3.Up * (side - thickness / 2) };
        top.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(side, thickness, side) },
        });
        AddChild(top);
    }

    internal static PlacedHouseItem? CrateAt(Main main, Vector3I cell)
    {
        foreach (var node in main.GetTree().GetNodesInGroup("fishing_crates"))
        {
            if (node is not PlacedHouseItem crate || crate.GetParent() != main || crate.IsQueuedForDeletion()) continue;
            var offset = cell - crate.VoxelPos;
            if ((uint)offset.X < 2 && (uint)offset.Y < 2 && (uint)offset.Z < 2) return crate;
        }
        return null;
    }

    private static bool Supported(Main main, Vector3I cell)
    {
        int model = main.GetVoxelModel(cell);
        return SupportsBanner(model) || CrateAt(main, cell) is { } below && below.VoxelPos.Y + 1 == cell.Y;
    }

    internal static bool CanPlaceCrate(Main main, Vector3I origin)
    {
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
            {
                var bottom = origin + new Vector3I(x, 0, z);
                if (!Supported(main, bottom + Vector3I.Down)) return false;
                for (int y = 0; y < 2; y++)
                {
                    var cell = bottom + Vector3I.Up * y;
                    if (main.GetVoxelModel(cell) != 0 || FloorAt(main, cell) != null || main.Walls.MountedAt(cell) != null ||
                        CrateAt(main, cell) != null || BannerAt(main, cell) != null) return false;
                }
            }
        foreach (var group in new[] { "placed_furniture", "placed_station", "placed_chest" })
            foreach (var obj in main.GetTree().GetNodesInGroup(group))
            {
                if (obj.GetParent() != main || obj.IsQueuedForDeletion()) continue;
                Vector3I? anchor = obj switch
                {
                    PlacedHouseItem f => f.VoxelPos,
                    PlacedStation s => s.VoxelPos,
                    PlacedChest c => c.VoxelPos,
                    _ => null,
                };
                if (anchor is { } pos && new Aabb(origin, Vector3.One * 2).HasPoint((Vector3)pos + Vector3.One * 0.5f))
                    return false;
            }
        return true;
    }

    internal bool TakeCrate(Main main)
    {
        if (IsQueuedForDeletion() || main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, CrateBounds.GetCenter()) == null)
            return false;
        QueueFree();
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
                CrateAt(main, VoxelPos + new Vector3I(x, 2, z))?.TakeCrate(main);
        return true;
    }

    internal static void CrateSupportChanged(Main main, Vector3I cell)
    {
        if (CrateAt(main, cell + Vector3I.Up) is { } crate && !Supported(main, cell))
            crate.TakeCrate(main);
    }
}
