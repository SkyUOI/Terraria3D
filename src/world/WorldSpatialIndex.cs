using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;

namespace Terraria3D.world;

/// <summary>
/// Lightweight per-<see cref="Main"/> spatial and active-entity index.
/// Mirrors placed objects and live bosses by cell/list so hot paths avoid O(N)
/// <c>SceneTree.GetNodesInGroup</c> scans while keeping existing Godot groups intact.
/// </summary>
public sealed class WorldSpatialIndex
{
    private readonly Dictionary<Vector3I, PlacedStation> _stationsByAnchor = new();
    private readonly Dictionary<Vector3I, PlacedChest> _chestsByAnchor = new();
    private readonly Dictionary<Vector3I, PlacedHouseItem> _furnitureByAnchor = new();
    private readonly Dictionary<Vector3I, PlacedTorch> _torchesByCell = new();
    private readonly Dictionary<Vector3I, PlacedPylon> _pylonsByCell = new();
    private readonly Dictionary<Vector3I, PlacedEterniaCrystalStand> _standsByCell = new();
    private readonly Dictionary<Vector3I, PlacedMoonBossTrophy> _trophiesByCell = new();

    private readonly List<PlacedHouseItem> _floorModels = new();
    private readonly List<PlacedHouseItem> _creatureBanners = new();
    private readonly List<PlacedHouseItem> _crates = new();
    private readonly List<PlacedHouseItem> _doors = new();
    private readonly List<PlacedHouseItem> _banners = new();
    private readonly List<Boss> _activeBosses = new();

    private readonly HashSet<PlacedHouseItem> _floorModelSet = new();
    private readonly HashSet<PlacedHouseItem> _creatureBannerSet = new();
    private readonly HashSet<PlacedHouseItem> _crateSet = new();
    private readonly HashSet<PlacedHouseItem> _doorSet = new();
    private readonly HashSet<PlacedHouseItem> _bannerSet = new();
    private readonly HashSet<Boss> _activeBossSet = new();

    public IReadOnlyList<PlacedHouseItem> FloorModels => _floorModels;
    public IReadOnlyList<PlacedHouseItem> CreatureBanners => _creatureBanners;
    public IReadOnlyList<PlacedHouseItem> Crates => _crates;
    public IReadOnlyList<PlacedHouseItem> Doors => _doors;
    public IReadOnlyList<PlacedHouseItem> Banners => _banners;
    public IReadOnlyList<Boss> ActiveBosses => _activeBosses;

    public int StationCount => _stationsByAnchor.Count;
    public int ChestCount => _chestsByAnchor.Count;
    public int FurnitureCount => _furnitureByAnchor.Count;
    public int TorchCount => _torchesByCell.Count;
    public int PylonCount => _pylonsByCell.Count;
    public int StandCount => _standsByCell.Count;
    public int TrophyCount => _trophiesByCell.Count;

    public void RegisterStation(PlacedStation station)
    {
        if (!IsLive(station)) return;
        _stationsByAnchor[station.VoxelPos] = station;
    }

    public void UnregisterStation(PlacedStation station)
    {
        if (_stationsByAnchor.TryGetValue(station.VoxelPos, out var existing) && existing == station)
            _stationsByAnchor.Remove(station.VoxelPos);
    }

    public void RegisterChest(PlacedChest chest)
    {
        if (!IsLive(chest)) return;
        _chestsByAnchor[chest.VoxelPos] = chest;
    }

    public void UnregisterChest(PlacedChest chest)
    {
        if (_chestsByAnchor.TryGetValue(chest.VoxelPos, out var existing) && existing == chest)
            _chestsByAnchor.Remove(chest.VoxelPos);
    }

    public void RegisterFurniture(PlacedHouseItem item)
    {
        if (!IsLive(item)) return;
        _furnitureByAnchor[item.VoxelPos] = item;
    }

    public void UnregisterFurniture(PlacedHouseItem item)
    {
        if (_furnitureByAnchor.TryGetValue(item.VoxelPos, out var existing) && existing == item)
            _furnitureByAnchor.Remove(item.VoxelPos);
        if (_floorModelSet.Remove(item)) _floorModels.Remove(item);
        if (_creatureBannerSet.Remove(item)) _creatureBanners.Remove(item);
        if (_crateSet.Remove(item)) _crates.Remove(item);
        if (_doorSet.Remove(item)) _doors.Remove(item);
        if (_bannerSet.Remove(item)) _banners.Remove(item);
    }

    public void RegisterFloorModel(PlacedHouseItem item)
    {
        if (!IsLive(item)) return;
        _furnitureByAnchor[item.VoxelPos] = item;
        if (_floorModelSet.Add(item)) _floorModels.Add(item);
    }

    public void RegisterBanner(PlacedHouseItem item, bool isCreatureBanner)
    {
        if (!IsLive(item)) return;
        _furnitureByAnchor[item.VoxelPos] = item;
        if (_bannerSet.Add(item)) _banners.Add(item);
        if (isCreatureBanner && _creatureBannerSet.Add(item)) _creatureBanners.Add(item);
    }

    public void RegisterCrate(PlacedHouseItem item)
    {
        if (!IsLive(item)) return;
        _furnitureByAnchor[item.VoxelPos] = item;
        if (_crateSet.Add(item)) _crates.Add(item);
    }

    public void RegisterDoor(PlacedHouseItem item)
    {
        if (!IsLive(item)) return;
        _furnitureByAnchor[item.VoxelPos] = item;
        if (_doorSet.Add(item)) _doors.Add(item);
    }

    public void RegisterTorch(PlacedTorch torch)
    {
        if (!IsLive(torch)) return;
        _torchesByCell[torch.VoxelPos] = torch;
    }

    public void UnregisterTorch(PlacedTorch torch)
    {
        if (_torchesByCell.TryGetValue(torch.VoxelPos, out var existing) && existing == torch)
            _torchesByCell.Remove(torch.VoxelPos);
    }

    public void RegisterPylon(PlacedPylon pylon)
    {
        if (!IsLive(pylon)) return;
        _pylonsByCell[pylon.VoxelPos] = pylon;
    }

    public void UnregisterPylon(PlacedPylon pylon)
    {
        if (_pylonsByCell.TryGetValue(pylon.VoxelPos, out var existing) && existing == pylon)
            _pylonsByCell.Remove(pylon.VoxelPos);
    }

    public void RegisterEterniaStand(PlacedEterniaCrystalStand stand)
    {
        if (!IsLive(stand)) return;
        _standsByCell[stand.VoxelPos] = stand;
    }

    public void UnregisterEterniaStand(PlacedEterniaCrystalStand stand)
    {
        if (_standsByCell.TryGetValue(stand.VoxelPos, out var existing) && existing == stand)
            _standsByCell.Remove(stand.VoxelPos);
    }

    public void RegisterTrophy(PlacedMoonBossTrophy trophy)
    {
        if (!IsLive(trophy)) return;
        _trophiesByCell[trophy.VoxelPos] = trophy;
    }

    public void UnregisterTrophy(PlacedMoonBossTrophy trophy)
    {
        if (_trophiesByCell.TryGetValue(trophy.VoxelPos, out var existing) && existing == trophy)
            _trophiesByCell.Remove(trophy.VoxelPos);
    }

    public void RegisterBoss(Boss boss)
    {
        if (!IsLive(boss)) return;
        if (_activeBossSet.Add(boss)) _activeBosses.Add(boss);
    }

    public void UnregisterBoss(Boss boss)
    {
        if (_activeBossSet.Remove(boss)) _activeBosses.Remove(boss);
    }

    public bool HasAnyAnchorAt(Vector3I cell)
    {
        if (_furnitureByAnchor.TryGetValue(cell, out var item))
        {
            if (IsLive(item)) return true;
            UnregisterFurniture(item);
        }
        if (_stationsByAnchor.TryGetValue(cell, out var station))
        {
            if (IsLive(station)) return true;
            _stationsByAnchor.Remove(cell);
        }
        if (_chestsByAnchor.TryGetValue(cell, out var chest))
        {
            if (IsLive(chest)) return true;
            _chestsByAnchor.Remove(cell);
        }
        return false;
    }

    public bool HasAnyLiveBoss()
    {
        for (int i = _activeBosses.Count - 1; i >= 0; i--)
        {
            var boss = _activeBosses[i];
            if (!IsLive(boss))
            {
                _activeBosses.RemoveAt(i);
                _activeBossSet.Remove(boss);
                continue;
            }
            if (!boss.IsDead) return true;
        }
        return false;
    }

    public PlacedHouseItem? FindFloorModelAt(Vector3I cell)
    {
        for (int i = _floorModels.Count - 1; i >= 0; i--)
        {
            var item = _floorModels[i];
            if (!IsLive(item))
            {
                _floorModels.RemoveAt(i);
                _floorModelSet.Remove(item);
                continue;
            }
            if (PlacedHouseItem.IsCellInFloorFootprint(cell - item.VoxelPos, item.ModelCells))
                return item;
        }
        return null;
    }

    public PlacedHouseItem? FindCrateAt(Vector3I cell)
    {
        for (int i = _crates.Count - 1; i >= 0; i--)
        {
            var crate = _crates[i];
            if (!IsLive(crate))
            {
                _crates.RemoveAt(i);
                _crateSet.Remove(crate);
                continue;
            }
            var d = cell - crate.VoxelPos;
            if (d.X is >= 0 and <= 1 && d.Y is >= 0 and <= 1 && d.Z is >= 0 and <= 1)
                return crate;
        }
        return null;
    }

    public bool HasLiveCrates()
    {
        for (int i = _crates.Count - 1; i >= 0; i--)
        {
            if (IsLive(_crates[i])) return true;
            var stale = _crates[i];
            _crates.RemoveAt(i);
            _crateSet.Remove(stale);
        }
        return false;
    }

    public void PruneCreatureBanners()
    {
        for (int i = _creatureBanners.Count - 1; i >= 0; i--)
        {
            if (!IsLive(_creatureBanners[i]))
            {
                var stale = _creatureBanners[i];
                _creatureBanners.RemoveAt(i);
                _creatureBannerSet.Remove(stale);
            }
        }
    }

    public void PruneBosses()
    {
        for (int i = _activeBosses.Count - 1; i >= 0; i--)
        {
            if (!IsLive(_activeBosses[i]))
            {
                var stale = _activeBosses[i];
                _activeBosses.RemoveAt(i);
                _activeBossSet.Remove(stale);
            }
        }
    }

    private static bool IsLive(Node? node) =>
        node != null && GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion();
}
