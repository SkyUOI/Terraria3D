using Godot;
using Terraria3D.audio;

namespace Terraria3D;

public partial class PlacedHouseItem
{
    // Tile 10 is 1×3 in side view. Give the panel the two-cell width
    // of tile 11 along X. The hinge stays at the original voxel centre.
    internal static bool IsPanel(string id) =>
        id.EndsWith("Door", System.StringComparison.Ordinal) && HasModel(id);

    internal Aabb DoorBounds => new(
        GlobalPosition - new Vector3(0.5f, 0, 0.5f) * Constants.BlockSize,
        (IsOpen ? new Vector3(1, 3, 2) : new Vector3(2, 3, 1)) * Constants.BlockSize);

    private void SetupDoor(MeshInstance3D visual)
    {
        AddToGroup("placed_doors");
        var hinge = new StaticBody3D { Name = "DoorHinge" };
        _doorPivot = hinge;
        AddChild(hinge);
        visual.Position = Vector3.Right * (Constants.BlockSize / 2);
        hinge.AddChild(visual);
        var bounds = visual.Mesh.GetAabb();
        hinge.AddChild(new CollisionShape3D
        {
            Position = visual.Position + bounds.GetCenter() * visual.Scale,
            Shape = new BoxShape3D { Size = bounds.Size * visual.Scale },
        });
    }

    internal static PlacedHouseItem? DoorAt(Main main, Vector3I cell, bool support = false)
    {
        foreach (var node in main.GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.IsQueuedForDeletion() || door.GetParent() != main) continue;
            var d = cell - door.VoxelPos;
            if (support)
            {
                if (d.X == 0 && d.Z == 0 && d.Y is -1 or 3) return door;
            }
            else if ((uint)d.Y < 3 && (d.X == 0 && d.Z == 0 ||
                (door.IsOpen ? d.X == 0 && d.Z == 1 : d.X == 1 && d.Z == 0)))
                return door;
        }
        return null;
    }

    private static bool ColumnClear(Main main, Vector3I bottom)
    {
        for (int y = 0; y < 3; y++)
        {
            var cell = bottom + Vector3I.Up * y;
            if (main.GetVoxelModel(cell) != 0 || FloorAt(main, cell) != null || DoorAt(main, cell) != null ||
                CrateAt(main, cell) != null || BannerAt(main, cell) != null ||
                PlacedChest.At(main, cell) != null || main.Walls.MountedAt(cell) != null) return false;
        }
        foreach (var node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || item.IsQueuedForDeletion() || item.GetParent() != main) continue;
            var delta = item.VoxelPos - bottom;
            if (delta.X == 0 && delta.Z == 0 && (uint)delta.Y < 3) return false;
        }
        return true;
    }

    internal static bool CanPlaceDoor(Main main, Vector3I bottom) =>
        Blocks.IsSolidModel(main.GetVoxelModel(bottom + Vector3I.Down)) &&
        Blocks.IsSolidModel(main.GetVoxelModel(bottom + Vector3I.Up * 3)) &&
        ColumnClear(main, bottom) && ColumnClear(main, bottom + Vector3I.Right);

    internal bool UseDoor(Main main)
    {
        var next = VoxelPos + (IsOpen ? Vector3I.Right : Vector3I.Back);
        if (!ColumnClear(main, next)) return false;
        ToggleDoor();
        SoundManager.PlayDoor(IsOpen);
        return true;
    }

    internal bool TakeDoor(Main main)
    {
        if (IsQueuedForDeletion() || main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, DoorBounds.GetCenter()) == null)
            return false;
        QueueFree();
        return true;
    }
}
