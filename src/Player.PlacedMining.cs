using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Consolidated pickaxe/hammer mining and targeting rules for all placed 3D objects
/// (chests, doors, crates, banners, floor furniture, hammer replicas, stations, pylons,
/// Eternia Crystal Stands, Master Relics, and wall-mounted decorations).
/// Replaces 10 fragmented micro-partials and removes the dead VisualCrackBounds tree walk.
/// </summary>
public partial class Player
{
    private enum FloorFurnitureMiningOutcome
    {
        NotHandled,
        InProgress,
        Removed,
        ContentDropped,
        Occupied,
    }

    private enum PlaceableMiningOutcome
    {
        NotHandled,
        InProgress,
        Removed,
    }

    private bool TryStrikePlacedFurnitureNode(Vector3I pos, string id, Node3D node,
        string? toolId, out bool broke, bool playDigSound = true)
    {
        broke = false;
        if (!GodotObject.IsInstanceValid(node) || _main?.Terrain == null || _main.MiningSystem == null)
            return false;
        int pick = MiningSystem.GetPickaxePower(toolId);
        if (pick <= 0) return false;
        bool hit = _main.MiningSystem.StrikePlacedFurniture(
            _main.Terrain, pos, id, pick, out broke, out _, bounds: null, source: node);
        if (!hit) return false;
        if (playDigSound) SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
        if (broke) _main.MiningSystem.ClearFurnitureDamage(pos, id);
        return true;
    }

    // ── Chests & Dressers ────────────────────────────────────────────────

    /// <summary>
    /// Vanilla pickaxe damage accumulation for placed chests, dressers and fake/trapped
    /// chests (tiles 21/88/441/467/468). Returns false while damaged (!broke).
    /// </summary>
    private bool TryMinePlacedChest(PlacedChest? chest, string? toolId)
    {
        if (chest == null) return false;
        if (!TryStrikePlacedFurnitureNode(chest.VoxelPos, chest.ChestKey, chest, toolId, out bool broke))
            return false;
        return broke && chest.TryRemove(_main!);
    }

    // ── Panel Doors ──────────────────────────────────────────────────────

    /// <summary>
    /// Vanilla pickaxe damage accumulation for placed panel doors (tiles 10/11).
    /// </summary>
    private bool TryMinePlacedDoor(PlacedHouseItem? door, string? toolId)
    {
        if (door == null || !GodotObject.IsInstanceValid(door) || _main?.Terrain == null ||
            _main.MiningSystem == null)
            return false;
        if (!MiningSystem.CanKillTileForDoor(_main, door)) return false;
        if (!TryStrikePlacedFurnitureNode(door.VoxelPos, door.FurnitureId, door, toolId, out bool broke))
            return false;
        return broke ? door.TakeDoor(_main) : true;
    }

    // ── Fishing Crates & Hanging Banners ─────────────────────────────────

    private PlaceableMiningOutcome MinePlaceable(PlacedHouseItem? item, string? toolId, bool crate)
    {
        if (item == null) return PlaceableMiningOutcome.NotHandled;
        if (!TryStrikePlacedFurnitureNode(item.VoxelPos, item.FurnitureId, item, toolId, out bool broke))
            return PlaceableMiningOutcome.NotHandled;
        if (!broke) return PlaceableMiningOutcome.InProgress;
        bool removed = crate ? item.TakeCrate(_main!) : item.TakeBanner(_main!);
        return removed ? PlaceableMiningOutcome.Removed : PlaceableMiningOutcome.NotHandled;
    }

    private bool TryMinePlacedCrate(PlacedHouseItem? crate, string? toolId) =>
        MinePlaceable(crate, toolId, crate: true) == PlaceableMiningOutcome.Removed;

    private bool TryMinePlacedBanner(PlacedHouseItem? banner, string? toolId) =>
        MinePlaceable(banner, toolId, crate: false) == PlaceableMiningOutcome.Removed;

    // ── Vanilla Pots (TileID 28) ─────────────────────────────────────────

    /// <summary>
    /// Vanilla WorldGen.CheckPot pots shatter on any pickaxe strike (min pick 0) and
    /// never drop themselves — SpawnThingsFromPot loot rolls instead (PlacedPot.TakePot).
    /// </summary>
    private bool TryMinePlacedPot(PlacedHouseItem? pot, string? toolId)
    {
        if (pot == null || !GodotObject.IsInstanceValid(pot) || _main == null) return false;
        if (MiningSystem.GetPickaxePower(toolId) <= 0) return false;
        return pot.TakePot(_main);
    }

    // ── Floor Furniture & Small Decor ────────────────────────────────────

    private FloorFurnitureMiningOutcome MineFurniture(PlacedHouseItem? item, string? toolId, bool smallDecor)
    {
        if (item == null || !GodotObject.IsInstanceValid(item) ||
            _main?.Terrain == null || _main.MiningSystem == null)
            return FloorFurnitureMiningOutcome.NotHandled;
        if (item.IsWorldShadowOrb)
        {
            if (!TryStrikePlacedFurnitureNode(item.VoxelPos, item.FurnitureId, item, toolId, out bool orbBroke))
                return FloorFurnitureMiningOutcome.NotHandled;
            if (!orbBroke) return FloorFurnitureMiningOutcome.InProgress;
            _main.MiningSystem.ClearFurnitureDamage(item.VoxelPos, item.FurnitureId);
            string orbKey = item.WorldOrbKey;
            bool crimson = item.WorldOrbCrimson;
            Vector3 orbPosition = item.GlobalPosition;
            item.QueueFree();
            _main.SmashWorldShadowOrb(orbKey, orbPosition, crimson);
            return FloorFurnitureMiningOutcome.Removed;
        }
        if (!smallDecor && MiningSystem.IsPlacedBoulderBlockedByAbove(_main, item))
            return FloorFurnitureMiningOutcome.NotHandled;
        bool occupiedMulti = item.IsMultiSlotDisplayFurniture && item.HasMultiSlotDisplayContent;
        bool hadDisplayContent = item.HasDisplayContent;
        if (!TryStrikePlacedFurnitureNode(item.VoxelPos, item.FurnitureId, item, toolId, out bool broke))
            return FloorFurnitureMiningOutcome.NotHandled;
        if (broke)
        {
            if (occupiedMulti) return FloorFurnitureMiningOutcome.Occupied;
            bool removed = smallDecor ? item.TakeSmallDecor(_main) : item.TakeFloorModel(_main);
            if (removed) return FloorFurnitureMiningOutcome.Removed;
            return hadDisplayContent
                ? FloorFurnitureMiningOutcome.ContentDropped
                : FloorFurnitureMiningOutcome.NotHandled;
        }
        // Vanilla PickTile non-breaking branch still calls WorldGen.KillTile(fail:true).
        if (hadDisplayContent)
            return item.HandleMiningDisplayContent(_main)
                ? FloorFurnitureMiningOutcome.ContentDropped
                : FloorFurnitureMiningOutcome.NotHandled;
        if (occupiedMulti) return FloorFurnitureMiningOutcome.Occupied;
        return FloorFurnitureMiningOutcome.InProgress;
    }

    // ── Hammer-Only Replica Furniture (Tile 695) ─────────────────────────

    private bool TryHammerPlacedFloorFurniture(PlacedHouseItem? floor, string? toolId)
    {
        if (floor == null || !GodotObject.IsInstanceValid(floor) ||
            _main?.Terrain == null || _main.MiningSystem == null)
            return false;
        int hammer = MiningSystem.GetHammerPower(toolId);
        if (hammer <= 0) return false;
        if (!MiningSystem.IsHammerOnlyFurniture(floor.FurnitureId)) return false;
        if (MiningSystem.IsPlacedBoulderBlockedByAbove(_main, floor)) return false;
        bool hit = _main.MiningSystem.StrikePlacedHammerFurniture(
            _main.Terrain, floor.VoxelPos, floor.FurnitureId, hammer,
            out bool broke, out _, bounds: null, source: floor);
        if (!hit) return false;
        SoundManager.PlayLegacyNamedCue("Dig_1", GlobalPosition);
        if (!broke) return true;
        _main.MiningSystem.ClearFurnitureDamage(floor.VoxelPos, floor.FurnitureId);
        return floor.TakeFloorModel(_main);
    }

    private bool TryHammerTargetedReplicaFurniture(string? toolId, float reachBlocks)
    {
        if (_camera3D == null || _main?.Terrain == null) return false;
        var from = _camera3D.GlobalPosition;
        var end = from - _camera3D.GlobalBasis.Z * (reachBlocks * Constants.BlockSize);
        PlacedHouseItem? nearest = null;
        float best = float.PositiveInfinity;
        var floorModels = _main.SpatialIndex.FloorModels;
        for (int i = 0; i < floorModels.Count; i++)
        {
            var item = floorModels[i];
            if (!GodotObject.IsInstanceValid(item) || item.GetParent() != _main ||
                item.IsQueuedForDeletion() ||
                !MiningSystem.IsHammerOnlyFurniture(item.FurnitureId) ||
                !item.ModelBounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(item.ModelBounds.GetCenter());
            if (d >= best) continue;
            best = d;
            nearest = item;
        }
        return TryHammerPlacedFloorFurniture(nearest, toolId);
    }

    // ── Crafting Stations ────────────────────────────────────────────────

    private PlacedStation? TargetPlacedStation(Vector3 from, Vector3 end, ref float best)
    {
        var tree = GetTree();
        if (tree == null || _main?.Terrain == null) return null;
        PlacedStation? nearest = null;
        foreach (Node node in tree.GetNodesInGroup("placed_station"))
        {
            // All stations occupy the aimed tile and must block the mining ray even when
            // the held tool cannot damage them (e.g. tile 26 altars or pick-power gates).
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.GetParent() != _main) continue;
            Aabb bounds = station.MiningBounds(_main);
            if (!bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(bounds.GetCenter());
            if (distance >= best) continue;
            nearest = station;
            best = distance;
        }
        return nearest;
    }

    private bool TryMinePlacedStation(PlacedStation? station, string? toolId)
    {
        if (station == null || !GodotObject.IsInstanceValid(station) ||
            _main?.Terrain == null || _main.MiningSystem == null) return false;
        if (!PlacedStation.IsPickMineableStation(station.StationId)) return false;
        int pick = MiningSystem.GetPickaxePower(toolId);
        if (station.StationId == "LihzahrdAltar")
            return pick > 0 && TryTakeLihzahrdAltarStation(station, VanillaToolStats.Get(toolId));
        if (pick <= 0) return false;
        bool hit = _main.MiningSystem.StrikePlacedStation(
            _main.Terrain, station.VoxelPos, station.StationId, pick,
            out bool broke, out _, bounds: null, source: station);
        int tileId = PlacedStation.MiningTileId(station.StationId);
        Vector3 center = _main.Terrain.ToGlobal(
            (Vector3)station.VoxelPos + new Vector3(0.5f, 0.75f, 0.5f));
        if (!hit)
        {
            if (tileId > 0) SoundManager.PlayTileImpact(tileId, false, center);
            return false;
        }
        if (tileId > 0)
        {
            SoundManager.PlayTileImpact(tileId, broke, center);
            MiningDust.Spawn(_main, center, tileId, broke);
        }
        if (!broke) return true;

        string dropId = station.StationId;
        var net = _main.Network;
        if (net is { SessionActive: true, IsClient: true })
            return net.RequestStationRemove(station.VoxelPos, station.StationId);
        station.RemoveFromGroup("placed_station");
        station.QueueFree();
        if (net is { SessionActive: true, IsHosting: true })
            net.NotifyHostStationRemoved(station.VoxelPos, station.StationId);
        SpawnWorldDrop(dropId, 1, center);
        return true;
    }

    // ── Teleportation Pylons (Tile 597) ──────────────────────────────────

    private PlacedPylon? PylonAt(Vector3I voxelPos)
    {
        if (_main?.GetTree() == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon) ||
                pylon.IsQueuedForDeletion() || pylon.GetParent() != _main) continue;
            var d = voxelPos - pylon.VoxelPos;
            if (d.X == 0 && d.Z == 0 && d.Y is 0 or 1) return pylon;
        }
        return null;
    }

    private PlacedPylon? TargetPylon(Vector3 from, Vector3 end, ref float best)
    {
        if (_main?.GetTree() == null) return null;
        PlacedPylon? nearest = null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_pylon"))
        {
            if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon) ||
                pylon.IsQueuedForDeletion() || pylon.GetParent() != _main) continue;
            var bounds = new Aabb(
                pylon.GlobalPosition + new Vector3(-0.45f, 0f, -0.45f),
                new Vector3(0.9f, 1.75f, 0.9f));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(pylon.GlobalPosition + Vector3.Up * 0.75f);
            if (d >= best) continue;
            best = d;
            nearest = pylon;
        }
        return nearest;
    }

    private bool TryMinePlacedPylon(PlacedPylon? pylon, string? toolId)
    {
        if (pylon == null) return false;
        if (!TryStrikePlacedFurnitureNode(pylon.VoxelPos, pylon.ItemId, pylon, toolId, out bool broke))
            return false;
        return broke ? pylon.TakePylon(_main!) : true;
    }

    // ── Eternia Crystal Stand (Tile 466) ─────────────────────────────────

    private PlacedEterniaCrystalStand? TargetEterniaStand(Vector3 from, Vector3 end, ref float best)
    {
        if (_main?.GetTree() == null) return null;
        PlacedEterniaCrystalStand? nearest = null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_eternia_stand"))
        {
            if (node is not PlacedEterniaCrystalStand stand || !GodotObject.IsInstanceValid(stand) ||
                stand.IsQueuedForDeletion() || stand.GetParent() != _main) continue;
            var bounds = new Aabb(
                stand.GlobalPosition + new Vector3(-1.2f, 0f, -1.2f),
                new Vector3(2.4f, PlacedEterniaCrystalStand.SpriteHeightPx *
                    PlacedEterniaCrystalStand.PixelWorldSize, 2.4f));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(stand.GlobalPosition + Vector3.Up * 1.1f);
            if (distance >= best) continue;
            nearest = stand;
            best = distance;
        }
        return nearest;
    }

    private bool TryMinePlacedEterniaStand(PlacedEterniaCrystalStand? stand, string? toolId)
    {
        if (stand == null || GetTree().GetNodesInGroup("eternia_crystal").Count > 0)
            return false;
        if (!TryStrikePlacedFurnitureNode(stand.VoxelPos, "DD2ElderCrystalStand", stand, toolId, out bool broke))
            return false;
        if (!broke) return true;
        stand.QueueFree();
        SpawnTileDrop("DD2ElderCrystalStand", 1, stand.VoxelPos);
        return true;
    }

    // ── Floor Master Relics (Tile 617) ───────────────────────────────────

    private PlacedMoonBossTrophy? FloorRelicAt(Vector3I voxelPos)
    {
        foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
        {
            if (node is PlacedMoonBossTrophy relic && relic.IsRelic &&
                !relic.IsQueuedForDeletion() && relic.GetParent() == _main &&
                relic.VoxelPos == voxelPos)
                return relic;
        }
        return null;
    }

    private bool TryMinePlacedRelic(PlacedMoonBossTrophy? relic, string? toolId)
    {
        if (relic == null || !relic.IsRelic) return false;
        if (!TryStrikePlacedFurnitureNode(relic.VoxelPos, relic.ItemId, relic, toolId, out bool broke))
            return false;
        return broke ? relic.TakeRelic(_main!) : true;
    }

    // ── Wall Decorations & Gem Locks (Tiles 240-246 / 440) ───────────────

    public bool TryMineWallDecoration(Vector3I solid, Vector3I normal, string? toolId)
    {
        if (_main?.Walls == null || _main.Terrain == null || _main.MiningSystem == null)
            return false;
        if (_main.Walls.MountedAt(solid + normal) is not { IsRelic: false } trophy ||
            trophy.WallNormal != normal) return false;
        if (!TryStrikePlacedFurnitureNode(trophy.VoxelPos, trophy.ItemId, trophy, toolId,
                out bool broke, playDigSound: false))
            return false;
        return broke ? TryDetachWallDecoration(solid, normal) : true;
    }
}
