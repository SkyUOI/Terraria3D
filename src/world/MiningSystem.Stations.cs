using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

public partial class MiningSystem
{
    private readonly record struct StationKey(Vector3I Pos, string Id);

    private readonly Dictionary<StationKey, BlockDamageState> _stationDamaged = new();

    private static FurnitureKey StationCrackKey(Vector3I pos, string stationId) =>
        new(pos, $"station:{stationId}");

    /// <summary>
    /// Apply one pickaxe strike to a placed crafting station using vanilla GetPickaxeDamage
    /// damage accumulation (TTL 60 + per-strike decay). Returns true when the strike dealt
    /// damage; <paramref name="broke"/> is true once accumulated damage reaches 100.
    /// </summary>
    public bool StrikePlacedStation(VoxelTerrain? terrain, Vector3I pos, string stationId,
        int pickPower, out bool broke, out bool insufficientPower, Aabb? bounds = null,
        Node3D? source = null)
    {
        broke = false;
        insufficientPower = false;
        if (string.IsNullOrEmpty(stationId) || !PlacedStation.IsPickMineableStation(stationId))
            return false;
        var context = MiningHitContext.ForVoxel(pos);
        int damage = PlacedStation.GetPickaxeDamageForStation(stationId, pickPower, context);
        if (damage <= 0)
        {
            insufficientPower = pickPower > 0;
            return false;
        }
        return ApplyStationDamage(terrain, pos, stationId, damage, out broke, bounds, source);
    }

    /// <summary>
    /// Apply one hammer strike to a Demon/Crimson altar station (tile 26, Main.tileHammer)
    /// using vanilla hammerPower damage with 100-point HitTile accumulation and the same
    /// TTL 60 / per-strike decay as blocks and furniture.
    /// </summary>
    public bool StrikePlacedStationHammer(VoxelTerrain? terrain, Vector3I pos, string stationId,
        int hammerPower, out bool broke, out bool insufficientPower, Aabb? bounds = null,
        Node3D? source = null)
    {
        broke = false;
        insufficientPower = false;
        if (string.IsNullOrEmpty(stationId) || hammerPower <= 0) return false;
        if (!PlacedStation.IsAltarStation(stationId)) return false;
        return ApplyStationDamage(terrain, pos, stationId, hammerPower, out broke, bounds, source);
    }

    private bool ApplyStationDamage(VoxelTerrain? terrain, Vector3I pos, string stationId,
        int damage, out bool broke, Aabb? bounds, Node3D? source)
    {
        broke = false;
        if (damage <= 0) return false;
        var key = new StationKey(pos, stationId);
        if (!_stationDamaged.TryGetValue(key, out BlockDamageState? state))
        {
            state = new BlockDamageState
            {
                CrackStyle = NextCrackStyle(),
                Crackable = true,
            };
            _stationDamaged[key] = state;
        }
        state.Damage += damage;
        state.TimeToLive = 60;
        broke = state.Damage >= 100;
        if (broke)
        {
            _stationDamaged.Remove(key);
            RemoveFurnitureCrackOverlay(StationCrackKey(pos, stationId));
        }
        else
        {
            SyncFurnitureCrackOverlay(terrain, StationCrackKey(pos, stationId), state,
                bounds, source);
        }
        if (terrain != null) PruneAfterStrike(terrain);
        else PruneStationAfterStrike(null);
        if (!broke && _stationDamaged.TryGetValue(key, out state))
            SyncFurnitureCrackOverlay(terrain, StationCrackKey(pos, stationId), state,
                null, source);
        return true;
    }

    private void PruneStationAfterStrike(VoxelTerrain? terrain)
    {
        if (_stationDamaged.Count == 0) return;
        List<StationKey>? expired = null;
        foreach (var (key, state) in _stationDamaged)
        {
            if (state.TimeToLive <= 1)
            {
                (expired ??= new()).Add(key);
                continue;
            }
            state.TimeToLive--;
            ApplyStrikeDecay(state);
            if (state.Damage < 0)
            {
                (expired ??= new()).Add(key);
                continue;
            }
            SyncFurnitureCrackOverlay(terrain, StationCrackKey(key.Pos, key.Id), state,
                null, null);
        }
        if (expired == null) return;
        foreach (StationKey key in expired)
        {
            _stationDamaged.Remove(key);
            RemoveFurnitureCrackOverlay(StationCrackKey(key.Pos, key.Id));
        }
    }

    public int GetStationDamage(Vector3I pos, string stationId) =>
        _stationDamaged.TryGetValue(new StationKey(pos, stationId), out var state)
            ? state.Damage
            : 0;

    public int GetStationTimeToLive(Vector3I pos, string stationId) =>
        _stationDamaged.TryGetValue(new StationKey(pos, stationId), out var state)
            ? state.TimeToLive
            : 0;

    public int GetStationCrackStage(Vector3I pos, string stationId) =>
        _stationDamaged.TryGetValue(new StationKey(pos, stationId), out var state)
            ? state.CrackStage
            : -1;

    public bool HasStationCrackOverlay(Vector3I pos, string stationId) =>
        _furnitureCrackMeshes.ContainsKey(StationCrackKey(pos, stationId));

    public void ClearStationDamage(Vector3I pos, string stationId)
    {
        _stationDamaged.Remove(new StationKey(pos, stationId));
        RemoveFurnitureCrackOverlay(StationCrackKey(pos, stationId));
    }

    public void ClearAllStationHits()
    {
        if (_stationDamaged.Count > 0)
        {
            var keys = new List<StationKey>(_stationDamaged.Keys);
            foreach (StationKey key in keys)
                RemoveFurnitureCrackOverlay(StationCrackKey(key.Pos, key.Id));
        }
        _stationDamaged.Clear();
    }
}
