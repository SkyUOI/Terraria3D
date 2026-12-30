using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Terraria3D.net;

/// <summary>Host-authoritative placement and snapshot sync for placed stations,
/// teleportation pylons and player-placed torches.</summary>
public partial class MultiplayerManager
{
    public int StationPlaceRequestsSent { get; private set; }
    public int StationPlaceRequestsReceived { get; private set; }
    public int StationPlaceRejectionsSent { get; private set; }
    public int StationPlaceRejectionsReceived { get; private set; }
    public int StationSpawnPacketsSent { get; private set; }
    public int StationSpawnPacketsReceived { get; private set; }
    public int StationRemoveRequestsSent { get; private set; }
    public int StationRemoveRequestsReceived { get; private set; }
    public int StationRemoveRejectionsSent { get; private set; }
    public int StationRemoveRejectionsReceived { get; private set; }
    public int StationRemovePacketsSent { get; private set; }
    public int StationRemovePacketsReceived { get; private set; }
    public int StationRemoveGrantsReceived { get; private set; }
    public int StationSnapshotPacketsSent { get; private set; }
    public int StationSnapshotPacketsReceived { get; private set; }
    public int StationSnapshotRemovals { get; private set; }
    public int AltarHammerRequestsSent { get; private set; }
    public int AltarHammerRequestsReceived { get; private set; }
    public int AltarHammerAcceptedSent { get; private set; }
    public int AltarHammerAcceptedReceived { get; private set; }
    public int AltarHammerRejectionsSent { get; private set; }
    public int AltarHammerRejectionsReceived { get; private set; }
    public int PylonPlaceRequestsSent { get; private set; }
    public int PylonPlaceRequestsReceived { get; private set; }
    public int PylonPlaceRejectionsSent { get; private set; }
    public int PylonPlaceRejectionsReceived { get; private set; }
    public int PylonSpawnPacketsSent { get; private set; }
    public int PylonSpawnPacketsReceived { get; private set; }
    public int PylonSnapshotPacketsSent { get; private set; }
    public int PylonSnapshotPacketsReceived { get; private set; }
    public int PylonSnapshotRemovals { get; private set; }
    public int PylonRemoveRequestsSent { get; private set; }
    public int PylonRemoveRequestsReceived { get; private set; }
    public int PylonRemoveRejectionsSent { get; private set; }
    public int PylonRemoveRejectionsReceived { get; private set; }
    public int PylonRemovePacketsSent { get; private set; }
    public int PylonRemovePacketsReceived { get; private set; }
    public int TorchPlaceRequestsSent { get; private set; }
    public int TorchPlaceRequestsReceived { get; private set; }
    public int TorchPlaceRejectionsSent { get; private set; }
    public int TorchPlaceRejectionsReceived { get; private set; }
    public int TorchSpawnPacketsSent { get; private set; }
    public int TorchSpawnPacketsReceived { get; private set; }
    public int TorchSnapshotPacketsSent { get; private set; }
    public int TorchSnapshotPacketsReceived { get; private set; }
    public int TorchSnapshotRemovals { get; private set; }
    public int TorchStatePacketsSent { get; private set; }
    public int TorchStatePacketsReceived { get; private set; }
    public int TorchStateRequestsSent { get; private set; }
    public int TorchStateRequestsReceived { get; private set; }
    public int TorchStateRejectionsSent { get; private set; }
    public int TorchStateRejectionsReceived { get; private set; }

    private void ResetStationPylonTorchSyncCounters()
    {
        StationPlaceRequestsSent = 0;
        StationPlaceRequestsReceived = 0;
        StationPlaceRejectionsSent = 0;
        StationPlaceRejectionsReceived = 0;
        StationSpawnPacketsSent = 0;
        StationSpawnPacketsReceived = 0;
        StationRemoveRequestsSent = 0;
        StationRemoveRequestsReceived = 0;
        StationRemoveRejectionsSent = 0;
        StationRemoveRejectionsReceived = 0;
        StationRemovePacketsSent = 0;
        StationRemovePacketsReceived = 0;
        StationRemoveGrantsReceived = 0;
        StationSnapshotPacketsSent = 0;
        StationSnapshotPacketsReceived = 0;
        StationSnapshotRemovals = 0;
        AltarHammerRequestsSent = 0;
        AltarHammerRequestsReceived = 0;
        AltarHammerAcceptedSent = 0;
        AltarHammerAcceptedReceived = 0;
        AltarHammerRejectionsSent = 0;
        AltarHammerRejectionsReceived = 0;
        PylonPlaceRequestsSent = 0;
        PylonPlaceRequestsReceived = 0;
        PylonPlaceRejectionsSent = 0;
        PylonPlaceRejectionsReceived = 0;
        PylonSpawnPacketsSent = 0;
        PylonSpawnPacketsReceived = 0;
        PylonSnapshotPacketsSent = 0;
        PylonSnapshotPacketsReceived = 0;
        PylonSnapshotRemovals = 0;
        PylonRemoveRequestsSent = 0;
        PylonRemoveRequestsReceived = 0;
        PylonRemoveRejectionsSent = 0;
        PylonRemoveRejectionsReceived = 0;
        PylonRemovePacketsSent = 0;
        PylonRemovePacketsReceived = 0;
        TorchPlaceRequestsSent = 0;
        TorchPlaceRequestsReceived = 0;
        TorchPlaceRejectionsSent = 0;
        TorchPlaceRejectionsReceived = 0;
        TorchSpawnPacketsSent = 0;
        TorchSpawnPacketsReceived = 0;
        TorchSnapshotPacketsSent = 0;
        TorchSnapshotPacketsReceived = 0;
        TorchSnapshotRemovals = 0;
        TorchStatePacketsSent = 0;
        TorchStatePacketsReceived = 0;
        TorchStateRequestsSent = 0;
        TorchStateRequestsReceived = 0;
        TorchStateRejectionsSent = 0;
        TorchStateRejectionsReceived = 0;
    }

    private void SendStationPylonTorchSnapshotsToPeer(long peerId)
    {
        SendStationSnapshotToPeer(peerId);
        SendPylonSnapshotToPeer(peerId);
        SendTorchSnapshotToPeer(peerId);
    }

    // ── Placeable crafting stations (PlacedStation) ────────────────────

    private sealed class StationNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public string StationId { get; set; } = string.Empty;
    }

    private sealed class StationSnapshotPayload
    {
        public List<StationNetState> Stations { get; set; } = new();
    }

    private static bool IsKnownStationId(string? id) => id is
        "WorkBench" or "Furnace" or "IronAnvil" or "DemonAltar" or "MythrilAnvil" or
        "OrichalcumAnvil" or "LunarCraftingStation" or "AdamantiteForge" or "TitaniumForge" or
        "WarTable" or "WarTableBanner" or "Hellforge" or "LihzahrdAltar" or "CrimsonAltar";

    private static bool IsRemovableStationId(string? id) => id is "WarTable" or "WarTableBanner" or "LihzahrdAltar";

    private PlacedStation? FindStationAt(Vector3I voxelPos, string? stationId = null)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_station"))
            if (node is PlacedStation station && GodotObject.IsInstanceValid(station) &&
                !station.IsQueuedForDeletion() && station.GetParent() == MainScene &&
                station.VoxelPos == voxelPos &&
                (stationId == null || station.StationId == stationId))
                return station;
        return null;
    }

    private List<PlacedStation> EnumerateStations(bool skipProxies)
    {
        var list = new List<PlacedStation>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_station"))
            if (node is PlacedStation station && GodotObject.IsInstanceValid(station) &&
                !station.IsQueuedForDeletion() && station.GetParent() == MainScene &&
                IsKnownStationId(station.StationId) && (!skipProxies || !station.IsNetworkProxy))
                list.Add(station);
        return list;
    }

    private bool CanSpawnStation(string stationId, Vector3I voxelPos)
    {
        if (MainScene?.Terrain == null || !IsKnownStationId(stationId)) return false;
        if (FindStationAt(voxelPos) != null) return false;
        if (MainScene.GetVoxelModel(voxelPos) != 0) return false;
        if (stationId == "WarTableBanner")
        {
            if (MainScene.GetVoxelModel(voxelPos + Vector3I.Down) == 0) return false;
            return true;
        }
        return PlacedStation.CanPlaceAt(MainScene, stationId, voxelPos);
    }

    private PlacedStation? SpawnStationNode(string stationId, Vector3I voxelPos, bool isNetworkProxy)
    {
        if (MainScene?.Terrain == null || !IsKnownStationId(stationId)) return null;
        var station = new PlacedStation
        {
            StationId = stationId,
            VoxelPos = voxelPos,
            Position = PlacedStation.CanonicalWorldPosition(MainScene, stationId, voxelPos),
            IsNetworkProxy = isNetworkProxy,
        };
        MainScene.AddChild(station);
        return station;
    }

    private PlacedStation? ApplyStationNetState(Vector3I voxelPos, string stationId)
    {
        if (MainScene?.Terrain == null || !IsKnownStationId(stationId)) return null;
        var station = FindStationAt(voxelPos);
        if (station != null && station.StationId != stationId)
        {
            MainScene.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
            station.QueueFree();
            StationSnapshotRemovals++;
            station = null;
        }
        if (station == null)
            station = SpawnStationNode(stationId, voxelPos, true);
        if (station == null) return null;
        station.IsNetworkProxy = true;
        return station;
    }

    private void BroadcastStationSpawnState(PlacedStation station)
    {
        if (!IsHosting || station == null || !GodotObject.IsInstanceValid(station) ||
            !IsKnownStationId(station.StationId) || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientStationSyncState), station.VoxelPos, station.StationId);
        StationSpawnPacketsSent++;
    }

    public void NotifyStationPlaced(PlacedStation station)
    {
        if (!SessionActive || station == null || !GodotObject.IsInstanceValid(station) ||
            !IsKnownStationId(station.StationId)) return;
        if (IsHosting)
        {
            station.IsNetworkProxy = false;
            BroadcastStationSpawnState(station);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestStationPlace), station.StationId, station.VoxelPos);
        StationPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestStationPlace(string stationId, Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        StationPlaceRequestsReceived++;
        string id = stationId ?? string.Empty;
        if (!CanSpawnStation(id, voxelPos))
        {
            RpcId(sender, nameof(ClientStationPlaceRejected), voxelPos, id);
            StationPlaceRejectionsSent++;
            return;
        }
        var station = SpawnStationNode(id, voxelPos, false);
        if (station == null)
        {
            RpcId(sender, nameof(ClientStationPlaceRejected), voxelPos, id);
            StationPlaceRejectionsSent++;
            return;
        }
        BroadcastStationSpawnState(station);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStationSyncState(Vector3I voxelPos, string stationId)
    {
        if (IsHosting || MainScene == null) return;
        if (ApplyStationNetState(voxelPos, stationId ?? string.Empty) != null)
            StationSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStationPlaceRejected(Vector3I voxelPos, string stationId)
    {
        if (IsHosting) return;
        StationPlaceRejectionsReceived++;
        var station = FindStationAt(voxelPos, stationId);
        if (station != null && !station.IsNetworkProxy)
        {
            MainScene?.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
            station.QueueFree();
            if (!string.IsNullOrEmpty(stationId)) MainScene?.Player?.GiveItem(stationId, 1);
        }
    }

    public bool RequestStationRemove(Vector3I voxelPos, string stationId)
    {
        if (!SessionActive || IsHosting || string.IsNullOrEmpty(stationId)) return false;
        RpcId(1, nameof(ServerRequestStationRemove), voxelPos, stationId);
        StationRemoveRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestStationRemove(Vector3I voxelPos, string stationId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        StationRemoveRequestsReceived++;
        var station = FindStationAt(voxelPos, stationId);
        if (station == null || station.IsNetworkProxy || !IsRemovableStationId(stationId))
        {
            RpcId(sender, nameof(ClientStationRemoveRejected), voxelPos, stationId ?? string.Empty);
            StationRemoveRejectionsSent++;
            return;
        }
        MainScene.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
        station.RemoveFromGroup("placed_station");
        station.QueueFree();
        NotifyHostStationRemoved(voxelPos, stationId);
        RpcId(sender, nameof(ClientStationRemoveGrant), stationId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStationRemoveRejected(Vector3I voxelPos, string stationId)
    {
        if (IsHosting) return;
        StationRemoveRejectionsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStationRemoveGrant(string stationId)
    {
        if (IsHosting || string.IsNullOrEmpty(stationId)) return;
        StationRemoveGrantsReceived++;
        MainScene?.Player?.GiveItem(stationId, 1);
    }

    public void NotifyHostStationRemoved(Vector3I voxelPos, string stationId)
    {
        if (!IsHosting || string.IsNullOrEmpty(stationId) || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRemoveStation), voxelPos, stationId);
        StationRemovePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveStation(Vector3I voxelPos, string stationId)
    {
        if (IsHosting || MainScene == null) return;
        StationRemovePacketsReceived++;
        var station = FindStationAt(voxelPos, stationId);
        if (station == null) return;
        MainScene.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
        station.RemoveFromGroup("placed_station");
        station.QueueFree();
    }

    private void SendStationSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        var payload = new StationSnapshotPayload();
        foreach (var station in EnumerateStations(skipProxies: true))
            payload.Stations.Add(new StationNetState
            {
                X = station.VoxelPos.X,
                Y = station.VoxelPos.Y,
                Z = station.VoxelPos.Z,
                StationId = station.StationId,
            });
        RpcId(peerId, nameof(ClientStationSnapshot), JsonSerializer.Serialize(payload));
        StationSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStationSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        StationSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<StationSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        StationSnapshotPacketsReceived++;
        var keep = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in snapshot.Stations)
        {
            if (state == null || !IsKnownStationId(state.StationId)) continue;
            var pos = new Vector3I(state.X, state.Y, state.Z);
            keep.Add($"{pos.X},{pos.Y},{pos.Z}|{state.StationId}");
            ApplyStationNetState(pos, state.StationId);
        }
        foreach (var old in EnumerateStations(skipProxies: false))
        {
            string key = $"{old.VoxelPos.X},{old.VoxelPos.Y},{old.VoxelPos.Z}|{old.StationId}";
            if (keep.Contains(key)) continue;
            MainScene.MiningSystem?.ClearStationDamage(old.VoxelPos, old.StationId);
            old.QueueFree();
            StationSnapshotRemovals++;
        }
    }

    public bool RequestAltarHammer(Vector3I voxelPos, string toolId)
    {
        if (!SessionActive || IsHosting || string.IsNullOrEmpty(toolId)) return false;
        RpcId(1, nameof(ServerRequestAltarHammer), voxelPos, toolId);
        AltarHammerRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestAltarHammer(Vector3I voxelPos, string toolId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        AltarHammerRequestsReceived++;
        var altar = FindStationAt(voxelPos, "DemonAltar") ??
            FindStationAt(voxelPos, "CrimsonAltar");
        bool valid = altar != null && !altar.IsNetworkProxy &&
            PlacedStation.IsAltarStation(altar.StationId) &&
            MainScene.IsHardmode && world.MiningSystem.GetHammerPower(toolId) >= 80;
        if (!valid || !MainScene.HammerDemonAltar(altar, null, toolId))
        {
            RpcId(sender, nameof(ClientAltarHammerRejected), voxelPos);
            AltarHammerRejectionsSent++;
            return;
        }
        RpcId(sender, nameof(ClientAltarHammerAccepted), voxelPos);
        AltarHammerAcceptedSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientAltarHammerAccepted(Vector3I voxelPos)
    {
        if (IsHosting) return;
        AltarHammerAcceptedReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientAltarHammerRejected(Vector3I voxelPos)
    {
        if (IsHosting) return;
        AltarHammerRejectionsReceived++;
        audio.SoundManager.Play("Tink_0", -4f, 0.06f);
    }

    // ── Teleportation pylons (PlacedPylon) ─────────────────────────────

    private sealed class PylonNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public string PylonType { get; set; } = string.Empty;
    }

    private sealed class PylonSnapshotPayload
    {
        public List<PylonNetState> Pylons { get; set; } = new();
    }

    private static bool IsKnownPylonType(string? type)
    {
        if (string.IsNullOrEmpty(type)) return false;
        foreach (string known in PylonTypes.All)
            if (known == type) return true;
        return false;
    }

    private PlacedPylon? FindPylonAt(Vector3I voxelPos, string? pylonType = null)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_pylon"))
            if (node is PlacedPylon pylon && GodotObject.IsInstanceValid(pylon) &&
                !pylon.IsQueuedForDeletion() && pylon.GetParent() == MainScene &&
                pylon.VoxelPos == voxelPos &&
                (pylonType == null || pylon.PylonType == pylonType))
                return pylon;
        return null;
    }

    private List<PlacedPylon> EnumeratePylons(bool skipProxies)
    {
        var list = new List<PlacedPylon>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_pylon"))
            if (node is PlacedPylon pylon && GodotObject.IsInstanceValid(pylon) &&
                !pylon.IsQueuedForDeletion() && pylon.GetParent() == MainScene &&
                IsKnownPylonType(pylon.PylonType) && (!skipProxies || !pylon.IsNetworkProxy))
                list.Add(pylon);
        return list;
    }

    private bool CanSpawnPylon(string pylonType, Vector3I voxelPos)
    {
        if (MainScene?.Terrain == null || !IsKnownPylonType(pylonType)) return false;
        if (FindPylonAt(voxelPos) != null) return false;
        if (MainScene.GetVoxelModel(voxelPos) != 0) return false;
        return !PylonNetwork.HasPylonOfType(MainScene, pylonType);
    }

    private PlacedPylon? SpawnPylonNode(string pylonType, Vector3I voxelPos, bool isNetworkProxy)
    {
        if (MainScene?.Terrain == null || !IsKnownPylonType(pylonType)) return null;
        var pylon = new PlacedPylon
        {
            PylonType = pylonType,
            VoxelPos = voxelPos,
            Position = MainScene.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
            IsNetworkProxy = isNetworkProxy,
        };
        MainScene.AddChild(pylon);
        return pylon;
    }

    private PlacedPylon? ApplyPylonNetState(Vector3I voxelPos, string pylonType)
    {
        if (MainScene?.Terrain == null || !IsKnownPylonType(pylonType)) return null;
        var pylon = FindPylonAt(voxelPos);
        if (pylon != null && pylon.PylonType != pylonType)
        {
            pylon.QueueFree();
            PylonSnapshotRemovals++;
            pylon = null;
        }
        if (pylon == null) pylon = SpawnPylonNode(pylonType, voxelPos, true);
        if (pylon == null) return null;
        pylon.IsNetworkProxy = true;
        return pylon;
    }

    private void BroadcastPylonSpawnState(PlacedPylon pylon)
    {
        if (!IsHosting || pylon == null || !GodotObject.IsInstanceValid(pylon) ||
            !IsKnownPylonType(pylon.PylonType) || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientPylonSyncState), pylon.VoxelPos, pylon.PylonType);
        PylonSpawnPacketsSent++;
    }

    public void NotifyPylonPlaced(PlacedPylon pylon)
    {
        if (!SessionActive || pylon == null || !GodotObject.IsInstanceValid(pylon) ||
            !IsKnownPylonType(pylon.PylonType)) return;
        if (IsHosting)
        {
            pylon.IsNetworkProxy = false;
            BroadcastPylonSpawnState(pylon);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestPylonPlace), pylon.PylonType, pylon.VoxelPos);
        PylonPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPylonPlace(string pylonType, Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        PylonPlaceRequestsReceived++;
        string type = pylonType ?? string.Empty;
        if (!CanSpawnPylon(type, voxelPos))
        {
            RpcId(sender, nameof(ClientPylonPlaceRejected), voxelPos, type);
            PylonPlaceRejectionsSent++;
            return;
        }
        var pylon = SpawnPylonNode(type, voxelPos, false);
        if (pylon == null)
        {
            RpcId(sender, nameof(ClientPylonPlaceRejected), voxelPos, type);
            PylonPlaceRejectionsSent++;
            return;
        }
        BroadcastPylonSpawnState(pylon);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPylonSyncState(Vector3I voxelPos, string pylonType)
    {
        if (IsHosting || MainScene == null) return;
        if (ApplyPylonNetState(voxelPos, pylonType ?? string.Empty) != null)
            PylonSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPylonPlaceRejected(Vector3I voxelPos, string pylonType)
    {
        if (IsHosting) return;
        PylonPlaceRejectionsReceived++;
        var pylon = FindPylonAt(voxelPos, pylonType);
        if (pylon != null && !pylon.IsNetworkProxy)
        {
            pylon.QueueFree();
            if (IsKnownPylonType(pylonType)) MainScene?.Player?.GiveItem(PylonTypes.ItemIdFor(pylonType), 1);
        }
    }

    public bool RequestPylonRemove(Vector3I voxelPos)
    {
        if (!IsClient) return false;
        RpcId(1, nameof(ServerRequestPylonRemove), voxelPos);
        PylonRemoveRequestsSent++;
        return true;
    }

    public void NotifyHostPylonRemoved(Vector3I voxelPos)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientPylonRemoved), voxelPos);
        PylonRemovePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPylonRemove(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        PylonRemoveRequestsReceived++;
        var pylon = FindPylonAt(voxelPos);
        if (pylon == null || !pylon.TakePylon(MainScene))
        {
            RpcId(sender, nameof(ClientPylonRemoveRejected), voxelPos);
            PylonRemoveRejectionsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPylonRemoved(Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        PylonRemovePacketsReceived++;
        var pylon = FindPylonAt(voxelPos);
        if (pylon != null) pylon.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPylonRemoveRejected(Vector3I voxelPos)
    {
        if (IsHosting) return;
        PylonRemoveRejectionsReceived++;
    }

    private void SendPylonSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        var payload = new PylonSnapshotPayload();
        foreach (var pylon in EnumeratePylons(skipProxies: true))
            payload.Pylons.Add(new PylonNetState
            {
                X = pylon.VoxelPos.X,
                Y = pylon.VoxelPos.Y,
                Z = pylon.VoxelPos.Z,
                PylonType = pylon.PylonType,
            });
        RpcId(peerId, nameof(ClientPylonSnapshot), JsonSerializer.Serialize(payload));
        PylonSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPylonSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        PylonSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<PylonSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        PylonSnapshotPacketsReceived++;
        var keep = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in snapshot.Pylons)
        {
            if (state == null || !IsKnownPylonType(state.PylonType)) continue;
            var pos = new Vector3I(state.X, state.Y, state.Z);
            keep.Add($"{pos.X},{pos.Y},{pos.Z}|{state.PylonType}");
            ApplyPylonNetState(pos, state.PylonType);
        }
        foreach (var old in EnumeratePylons(skipProxies: false))
        {
            string key = $"{old.VoxelPos.X},{old.VoxelPos.Y},{old.VoxelPos.Z}|{old.PylonType}";
            if (keep.Contains(key)) continue;
            old.QueueFree();
            PylonSnapshotRemovals++;
        }
    }

    // ── Player-placed torches (PlacedTorch) ────────────────────────────

    private sealed class TorchNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Style { get; set; }
        public bool IsLit { get; set; } = true;
    }

    private sealed class TorchSnapshotPayload
    {
        public List<TorchNetState> Torches { get; set; } = new();
    }

    private Vector3I TorchCell(PlacedTorch torch) =>
        (Vector3I)MainScene!.Terrain.ToLocal(torch.Position).Floor();

    private PlacedTorch? FindTorchAt(Vector3I cell)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_torch"))
            if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch) &&
                !torch.IsQueuedForDeletion() && torch.GetParent() == MainScene &&
                TorchCell(torch) == cell)
                return torch;
        return null;
    }

    private List<PlacedTorch> EnumerateTorches(bool skipProxies)
    {
        var list = new List<PlacedTorch>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_torch"))
            if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch) &&
                !torch.IsQueuedForDeletion() && torch.GetParent() == MainScene &&
                (!skipProxies || !torch.IsNetworkProxy))
                list.Add(torch);
        return list;
    }

    private bool CanSpawnTorch(Vector3I cell, int style)
    {
        if (MainScene?.Terrain == null || style < 0 || style > 23) return false;
        if (MainScene.GetVoxelModel(cell) != 0) return false;
        return FindTorchAt(cell) == null;
    }

    private PlacedTorch? SpawnTorchNode(Vector3I cell, int style, bool isNetworkProxy)
    {
        if (MainScene?.Terrain == null) return null;
        var torch = new PlacedTorch
        {
            Position = MainScene.Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0f, 0.5f)),
            TorchStyle = style,
            IsNetworkProxy = isNetworkProxy,
        };
        torch.AddToGroup("placed_torch");
        MainScene.AddChild(torch);
        return torch;
    }

    private PlacedTorch? ApplyTorchNetState(Vector3I cell, int style, bool isLit = true)
    {
        if (MainScene?.Terrain == null) return null;
        var torch = FindTorchAt(cell);
        if (torch == null) torch = SpawnTorchNode(cell, style, true);
        if (torch == null) return null;
        torch.IsNetworkProxy = true;
        if (torch.TorchStyle != style) torch.SetTorchStyle(style);
        if (torch.IsLit != isLit) torch.SetLit(isLit);
        return torch;
    }

    private void BroadcastTorchSpawnState(PlacedTorch torch)
    {
        if (!IsHosting || torch == null || !GodotObject.IsInstanceValid(torch) ||
            ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientTorchSyncState), TorchCell(torch), torch.TorchStyle, torch.IsLit);
        TorchSpawnPacketsSent++;
    }

    public void NotifyHostTorchStateChanged(PlacedTorch torch)
    {
        if (!IsHosting || torch == null || !GodotObject.IsInstanceValid(torch) ||
            ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientTorchSyncState), TorchCell(torch), torch.TorchStyle, torch.IsLit);
        TorchStatePacketsSent++;
    }

    public void NotifyHostTorchRemoved(Vector3I cell)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientTorchRemoved), cell);
        TorchStatePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientTorchRemoved(Vector3I cell)
    {
        if (IsHosting || MainScene == null) return;
        var torch = FindTorchAt(cell);
        if (torch != null)
            torch.QueueFree();
        TorchStatePacketsReceived++;
    }

    public bool RequestTorchState(Vector3I cell, int style, bool isLit)
    {
        if (!SessionActive || IsHosting) return false;
        RpcId(1, nameof(ServerRequestTorchState), cell, style, isLit);
        TorchStateRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestTorchState(Vector3I cell, int style, bool isLit)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        TorchStateRequestsReceived++;
        var torch = FindTorchAt(cell);
        if (torch == null || torch.IsNetworkProxy || style < 0 || style > 23)
        {
            RpcId(sender, nameof(ClientTorchStateRejected), cell);
            TorchStateRejectionsSent++;
            return;
        }
        if (torch.TorchStyle != style) torch.SetTorchStyle(style);
        if (torch.IsLit != isLit) torch.SetLit(isLit);
        Rpc(nameof(ClientTorchSyncState), cell, torch.TorchStyle, torch.IsLit);
        TorchStatePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientTorchStateRejected(Vector3I cell)
    {
        if (IsHosting) return;
        TorchStateRejectionsReceived++;
    }

    public void NotifyTorchPlaced(Vector3I cell, int style)
    {
        if (!SessionActive) return;
        if (IsHosting)
        {
            var torch = FindTorchAt(cell);
            if (torch == null) return;
            torch.IsNetworkProxy = false;
            BroadcastTorchSpawnState(torch);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestTorchPlace), cell, style);
        TorchPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestTorchPlace(Vector3I cell, int style)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        TorchPlaceRequestsReceived++;
        if (!CanSpawnTorch(cell, style))
        {
            RpcId(sender, nameof(ClientTorchPlaceRejected), cell);
            TorchPlaceRejectionsSent++;
            return;
        }
        var torch = SpawnTorchNode(cell, style, false);
        if (torch == null)
        {
            RpcId(sender, nameof(ClientTorchPlaceRejected), cell);
            TorchPlaceRejectionsSent++;
            return;
        }
        BroadcastTorchSpawnState(torch);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientTorchSyncState(Vector3I cell, int style, bool isLit)
    {
        if (IsHosting || MainScene == null) return;
        if (ApplyTorchNetState(cell, style, isLit) != null)
        {
            TorchSpawnPacketsReceived++;
            TorchStatePacketsReceived++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientTorchPlaceRejected(Vector3I cell)
    {
        if (IsHosting) return;
        TorchPlaceRejectionsReceived++;
        var torch = FindTorchAt(cell);
        if (torch != null && !torch.IsNetworkProxy)
        {
            string refundId = torch.IconItemId;
            torch.QueueFree();
            MainScene?.Player?.GiveItem(refundId, 1);
        }
    }

    private void SendTorchSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        var payload = new TorchSnapshotPayload();
        foreach (var torch in EnumerateTorches(skipProxies: true))
        {
            var cell = TorchCell(torch);
            payload.Torches.Add(new TorchNetState
            {
                X = cell.X,
                Y = cell.Y,
                Z = cell.Z,
                Style = torch.TorchStyle,
                IsLit = torch.IsLit,
            });
        }
        RpcId(peerId, nameof(ClientTorchSnapshot), JsonSerializer.Serialize(payload));
        TorchSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientTorchSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        TorchSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<TorchSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        TorchSnapshotPacketsReceived++;
        var keep = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in snapshot.Torches)
        {
            if (state == null) continue;
            var cell = new Vector3I(state.X, state.Y, state.Z);
            keep.Add($"{cell.X},{cell.Y},{cell.Z}");
            ApplyTorchNetState(cell, state.Style, state.IsLit);
        }
        foreach (var old in EnumerateTorches(skipProxies: false))
        {
            var cell = TorchCell(old);
            if (keep.Contains($"{cell.X},{cell.Y},{cell.Z}")) continue;
            old.QueueFree();
            TorchSnapshotRemovals++;
        }
    }
}
