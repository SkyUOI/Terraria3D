using Godot;
using Terraria3D.world;

namespace Terraria3D;

public partial class PlacedHouseItem
{
    // Tile 376 uses Style2x2, origin (0,1) in Terraria's downward Y.
    // Extend the two-cell width along Z. VoxelPos is the bottom minimum corner.
    public static bool IsFishingCrate(string id) =>
        (id.EndsWith("Crate") || id.EndsWith("CrateHard")) && MeshFor(id)?.HasMeta("fishing_crate") == true;

    internal Aabb CrateBounds => new(GlobalPosition - new Vector3(1, 0, 1) * Constants.BlockSize,
        Vector3.One * (2 * Constants.BlockSize));

    private CollisionShape3D? _crateTopShape;
    private bool _crateTopDisabled;

    /// <summary>True while the crate top collision is ignored for a rising player (solid-top traversal).</summary>
    public bool CrateTopPassThroughActive => _crateTopDisabled;

    private void SetupCrate(MeshInstance3D visual)
    {
        AddToGroup("fishing_crates");
        if (GetParent() is Main crateMain)
            crateMain.SpatialIndex.RegisterCrate(this);
        // The last two texels in CoordinateHeights [16,18] overlap the floor.
        visual.Position = Vector3.Down * (Constants.BlockSize / 8);
        float side = 2 * Constants.BlockSize;
        float thickness = Constants.BlockSize / 8;
        var top = new StaticBody3D { Name = "CrateTop", Position = Vector3.Up * (side - thickness / 2) };
        _crateTopShape = new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(side, thickness, side) },
        };
        top.AddChild(_crateTopShape);
        AddChild(top);
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (!IsQueuedForDeletion() && IsDoorFurniture(FurnitureId) && GetParent() is Main doorMain)
            UpdateDoorAuto(doorMain, (float)delta);
        if (IsQueuedForDeletion() || _crateTopShape == null || !GodotObject.IsInstanceValid(_crateTopShape)) return;
        var main = GetParent() as Main;
        var player = main?.Player;
        bool disable = _crateTopDisabled;
        if (player != null && GodotObject.IsInstanceValid(player) && player.Enable)
        {
            float feetOffset = player.BodyShape?.Shape is CapsuleShape3D capsule ? capsule.Height * 0.5f : 1.0f;
            float feetY = player.GlobalPosition.Y - feetOffset;
            float headY = player.GlobalPosition.Y + feetOffset;
            float topY = GlobalPosition.Y + 2 * Constants.BlockSize;
            float slabBottom = topY - Constants.BlockSize / 8;
            if (_crateTopDisabled)
            {
                bool clearedTop = feetY >= topY - 0.02f;
                bool fellBelow = headY <= slabBottom - 0.02f && player.Velocity.Y <= 0.02f;
                if (clearedTop || fellBelow) disable = false;
            }
            else if (player.Velocity.Y > 0.02f && feetY < topY - 0.03f && headY >= slabBottom - 0.08f)
            {
                // Main.tileSolidTop[376]: a body rising from below passes through the top slab.
                disable = true;
            }
        }
        else
        {
            disable = false;
        }
        if (disable == _crateTopDisabled) return;
        _crateTopDisabled = disable;
        _crateTopShape.SetDeferred("disabled", disable);
    }

    internal static PlacedHouseItem? SpawnCrateNode(Main main, Vector3I voxelPos, string crateItemId)
    {
        if (!IsFishingCrate(crateItemId) || main.Terrain == null) return null;
        if (CrateAt(main, voxelPos) != null) return null;
        Vector3 worldPos = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(1, 0, 1));
        var crate = new PlacedHouseItem
        {
            FurnitureId = crateItemId,
            Position = worldPos,
            VoxelPos = voxelPos,
        };
        main.AddChild(crate);
        return crate;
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

    internal static bool HasTableTopSurface(string id) =>
        id.EndsWith("Platform", System.StringComparison.Ordinal) ||
        id.EndsWith("Shelf", System.StringComparison.Ordinal) ||
        (IsTableSurfaceFurniture(id) && !id.EndsWith("Bathtub", System.StringComparison.Ordinal));

    private static bool TableTopAt(Main main, Vector3I cell)
    {
        foreach (var node in main.GetTree().GetNodesInGroup(FloorModels))
        {
            if (node is not PlacedHouseItem item || item.GetParent() != main || item.IsQueuedForDeletion()) continue;
            if (item.ModelCells == Vector2I.Zero || !HasTableTopSurface(item.FurnitureId)) continue;
            if (item.VoxelPos.Y + item.ModelCells.Y != cell.Y + 1) continue;
            if (cell.Z != item.VoxelPos.Z) continue;
            int baseX = item.VoxelPos.X - (item.ModelCells.X - 1) / 2;
            if ((uint)(cell.X - baseX) < item.ModelCells.X) return true;
        }
        return false;
    }

    internal static bool Supported(Main main, Vector3I cell)
    {
        int model = main.GetVoxelModel(cell);
        return SupportsBanner(model) ||
            (CrateAt(main, cell) is { } below && below.VoxelPos.Y + 1 == cell.Y) ||
            TableTopAt(main, cell);
    }

    internal static bool SupportsFloorAnchor(Main main, Vector3I cell) =>
        SupportsBanner(main.GetVoxelModel(cell)) ||
        (CrateAt(main, cell) is { } crate && crate.VoxelPos.Y + 1 == cell.Y);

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
                        PlacedStation.OccupiesCell(main, cell) ||
                        DoorReservesCell(main, cell) || CrateAt(main, cell) != null ||
                        BannerAt(main, cell) != null || PlacedChest.At(main, cell) != null) return false;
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
        if (IsQueuedForDeletion()) return false;
        main.MiningSystem?.ClearFurnitureDamage(VoxelPos, FurnitureId);
        if (main.Network?.IsClient == true)
        {
            QueueFree();
            main.Network.RequestCrateRemove(VoxelPos);
            return true;
        }
        if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, CrateBounds.GetCenter()) == null)
            return false;
        var origin = VoxelPos;
        QueueFree();
        main.Network?.NotifyHostCrateRemoved(origin);
        // Chain retrieval: crates stacked on top lose support and drop recursively.
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
                CrateAt(main, origin + new Vector3I(x, 2, z))?.TakeCrate(main);
        // Main.tileTable[376]: floor models placed on this crate top lose their table support.
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 2; z++)
                FloorSupportChanged(main, origin + new Vector3I(x, 1, z));
        return true;
    }

    /// <summary>Remove a mirrored crate on a client without dropping a local (untrusted) item.</summary>
    internal void RemoveFromNetwork()
    {
        if (IsQueuedForDeletion()) return;
        QueueFree();
    }

    internal static void CrateSupportChanged(Main main, Vector3I cell)
    {
        if (CrateAt(main, cell + Vector3I.Up) is { } crate && !Supported(main, cell))
            crate.TakeCrate(main);
    }

    /// <summary>After a table floor model leaves the world, drop crates it was supporting.</summary>
    internal static void CrateSupportChangedForRemovedFloor(Main main, PlacedHouseItem table)
    {
        if (table.ModelCells == Vector2I.Zero || !HasTableTopSurface(table.FurnitureId)) return;
        int baseX = table.VoxelPos.X - (table.ModelCells.X - 1) / 2;
        int topCellY = table.VoxelPos.Y + table.ModelCells.Y - 1;
        for (int dx = 0; dx < table.ModelCells.X; dx++)
            CrateSupportChanged(main, new Vector3I(baseX + dx, topCellY, table.VoxelPos.Z));
    }

    private static bool TouchedByLava(Main main, PlacedHouseItem crate)
    {
        if (main?.FluidSystem == null || main.Terrain == null) return false;
        if (main.FluidSystem.GetFluidAt(crate.GlobalPosition + Vector3.Up * (Constants.BlockSize)) == FluidType.Lava)
            return true;
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                for (int z = 0; z < 2; z++)
                {
                    Vector3 world = main.Terrain.ToGlobal(
                        (Vector3)(crate.VoxelPos + new Vector3I(x, y, z)) + new Vector3(0.5f, 0.5f, 0.5f));
                    if (main.FluidSystem.GetFluidAt(world) == FluidType.Lava) return true;
                }
        return false;
    }

    /// <summary>
    /// TileObjectData for tile 376 inherits Style2x2 LavaDeath = true. Lava touching
    /// any crate cell destroys the placed crate (dropping it like a broken furniture
    /// object, matching WorldGen.WaterCheck/KillTile/CheckSuper behavior).
    /// </summary>
    internal static void CheckLavaDamage(Main main)
    {
        if (main?.FluidSystem == null || main.GetTree() == null || !main.GetTree().HasGroup("fishing_crates"))
            return;
        foreach (Node node in main.GetTree().GetNodesInGroup("fishing_crates"))
        {
            if (node is not PlacedHouseItem crate || crate.GetParent() != main || crate.IsQueuedForDeletion()) continue;
            if (!TouchedByLava(main, crate)) continue;
            crate.TakeCrate(main);
        }
    }
}
