using Godot;
using Terraria3D.world;

namespace Terraria3D;

public partial class PlacedStation
{
    public const int WorkBenchTileId = 18;
    public const int FurnaceTileId = 17;
    public const int AnvilTileId = 16;
    public const int MythrilAnvilTileId = 134;
    public const int AdamantiteForgeTileId = 133;
    public const int HellforgeTileId = 77;
    public const int LunarCraftingStationTileId = 412;
    public const int WarTableTileId = 464;
    public const int WarTableBannerTileId = 465;
    public const int LihzahrdAltarTileId = 237;
    public const int DemonAltarTileId = 26;

    /// <summary>Vanilla TileID corresponding to a placed station (0 for unknown).</summary>
    public static int MiningTileId(string? stationId) =>
        MiningSystem.GetPlacedStationTileType(stationId);

    /// <summary>Vanilla tile 26 altars (DemonAltar/CrimsonAltar) share hammer-only rules.</summary>
    public static bool IsAltarStation(string? stationId) =>
        stationId is "DemonAltar" or "CrimsonAltar";

    /// <summary>
    /// Vanilla Main.tileHammer tiles (26 altars) are hammer-only and must not be removed by
    /// pickaxes; all other placed crafting stations are pick-mineable furniture.
    /// </summary>
    public static bool IsPickMineableStation(string? stationId) =>
        !string.IsNullOrEmpty(stationId) && !IsAltarStation(stationId);

    /// <summary>
    /// Vanilla Player.GetPickaxeDamage for a placed station tile: ordinary furniture uses
    /// the default pickPower damage, Hellforge (77) keeps its Underworld 65-power gate and
    /// LihzahrdAltar (237) keeps its 210-power gate.
    /// </summary>
    public static int GetPickaxeDamageForStation(string? stationId, int pickPower,
        in MiningSystem.MiningHitContext context)
    {
        if (!IsPickMineableStation(stationId)) return 0;
        int tileId = MiningTileId(stationId);
        return tileId > 0
            ? MiningSystem.GetPickaxeDamage(tileId, pickPower, context)
            : pickPower > 0 ? pickPower : 0;
    }

    /// <summary>
    /// Drop/remove any floor-anchored placed station whose bottom support cell lost valid
    /// support after a terrain edit (matching furniture support loss behavior).
    /// </summary>
    internal static void SupportChanged(Main main, Vector3I cell)
    {
        if (main?.Terrain == null) return;
        var tree = main.GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != main ||
                !IsFloorAnchoredStation(station.StationId)) continue;
            Vector2I size = FloorSize(station.StationId);
            int left = -(size.X - 1) / 2;
            bool affected = false;
            for (int dx = 0; dx < size.X; dx++)
            {
                Vector3I supportCell = station.VoxelPos + new Vector3I(left + dx, -1, 0);
                if (supportCell != cell) continue;
                if (!PlacedHouseItem.SupportsFloorAnchor(main, supportCell)) affected = true;
                break;
            }
            if (!affected) continue;
            if (main.Network is { SessionActive: true, IsClient: true }) continue;
            main.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
            string dropId = station.StationId;
            Vector3 center = station.GlobalPosition + Vector3.Up * 0.5f;
            station.RemoveFromGroup("placed_station");
            station.QueueFree();
            if (main.Network is { SessionActive: true, IsHosting: true })
                main.Network.NotifyHostStationRemoved(station.VoxelPos, dropId);
            main.SpawnManager?.SpawnDroppedItem(dropId, 1, center);
        }
    }

    /// <summary>World-space mining/ray/impact bounds covering the placed station footprint.</summary>
    public Aabb MiningBounds(Main main)
    {
        Vector2I size = FloorSize(StationId);
        int left = -(size.X - 1) / 2;
        Vector3 min = main.Terrain.ToGlobal(
            new Vector3(VoxelPos.X + left, VoxelPos.Y, VoxelPos.Z));
        Vector3 max = main.Terrain.ToGlobal(
            new Vector3(VoxelPos.X + left + size.X, VoxelPos.Y + size.Y, VoxelPos.Z + 1));
        return new Aabb(min, max - min);
    }
}
