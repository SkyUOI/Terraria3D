using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla tile 442 ProjectilePressurePad neighbor framing:
/// WorldGen.CheckProjectilePressurePad runs when nearby tiles change and reorients
/// the pad to another supported face or kills/drops it when no support remains.
/// Hooked from MossConversionSystem.NotifyBlockChanged for all terrain edit paths.
/// </summary>
public static class PressurePadSupportSystem
{
    private static HammerRotationRules.PressurePadNeighborhood ReadNeighborhood(
        VoxelTool tool, Vector3I cell)
    {
        HammerRotationRules.PressurePadNeighbor N(Vector3I offset) =>
            HammerRotationRules.PressurePadNeighbor.FromModel((int)tool.GetVoxel(cell + offset));
        return new HammerRotationRules.PressurePadNeighborhood(
            Up: N(Vector3I.Up),
            Down: N(Vector3I.Down),
            Left: N(Vector3I.Left),
            Right: N(Vector3I.Right),
            LeftDown: N(Vector3I.Left + Vector3I.Down),
            RightDown: N(Vector3I.Right + Vector3I.Down),
            LeftUp: N(Vector3I.Left + Vector3I.Up),
            RightUp: N(Vector3I.Right + Vector3I.Up));
    }

    public static bool HasAreaForNeighborhood(VoxelTool tool, Vector3I cell)
    {
        var area = new Aabb((Vector3)cell + new Vector3(-1f, -1f, 0f),
            new Vector3(3f, 3f, 1f));
        return tool.IsAreaEditable(area);
    }

    /// <summary>Whether default tile-442 placement (alternate 0, down-facing) is supported.</summary>
    public static bool CanPlacePressurePad(VoxelTool tool, Vector3I cell)
    {
        if (!HasAreaForNeighborhood(tool, cell)) return false;
        return HammerRotationRules.CanPlaceProjectilePressurePad(
            ReadNeighborhood(tool, cell), alternate: 0);
    }

    /// <summary>Revalidate pads in the 3x3 X/Y plane at the same Z as a changed block.</summary>
    public static int NotifyBlockChanged(Main? main, Vector3I changedCell)
    {
        if (main?.Terrain == null || main.Wiring == null) return 0;
        if (main.Network is { SessionActive: true, IsClient: true }) return 0;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return 0;
        int changed = 0;
        // Copy references because removing devices mutates the WiringSystem dictionary.
        var pads = new System.Collections.Generic.List<WiringSystem.WiredDevice>();
        foreach (WiringSystem.WiredDevice dev in main.Wiring.Devices)
        {
            if (dev.DeviceType != "ProjectilePressurePad") continue;
            Vector3I d = dev.VoxelPos - changedCell;
            if (d.Z != 0 || d.X < -1 || d.X > 1 || d.Y < -1 || d.Y > 1) continue;
            pads.Add(dev);
        }
        foreach (WiringSystem.WiredDevice dev in pads)
        {
            if (!HasAreaForNeighborhood(tool, dev.VoxelPos)) continue;
            var neighborhood = ReadNeighborhood(tool, dev.VoxelPos);
            int next = HammerRotationRules.RevalidateProjectilePressurePadFrameX(
                dev.FrameX, neighborhood);
            if (next == dev.FrameX) continue;
            if (next >= 0)
            {
                main.Wiring.SetDeviceFrameForTest(dev.VoxelPos, next);
                changed++;
                continue;
            }
            string removed = main.Wiring.RemoveDeviceAt(dev.VoxelPos);
            if (string.IsNullOrEmpty(removed)) continue;
            main.MiningSystem?.ClearDeviceDamage(dev.VoxelPos);
            string dropId = MiningSystem.DropItemIdForWiringDevice(removed);
            if (!string.IsNullOrEmpty(dropId))
            {
                Vector3 worldPos = main.Terrain.ToGlobal((Vector3)dev.VoxelPos + Vector3.One * 0.5f);
                main.SpawnManager?.SpawnDroppedItem(dropId, 1, worldPos);
            }
            changed++;
        }
        if (changed > 0 && main.Network is { SessionActive: true, IsHosting: true })
            main.Network.NotifyHostWiringStateChanged();
        return changed;
    }
}
