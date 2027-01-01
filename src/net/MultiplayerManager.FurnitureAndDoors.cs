using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.net;

public partial class MultiplayerManager
{
    // ── Server-authoritative chest mutex lock ──────────────────────────

    public string ChestKeyFor(PlacedChest chest) => chest.NetworkKey;

    public long GetChestLockHolder(string key) => _chestLocks.GetValueOrDefault(key, 0L);

    public string GetChestLockHolderName(string key) => _chestLockNames.GetValueOrDefault(key, string.Empty);

    /// <summary>Host-side mutex acquisition. Grants when unlocked or already held by the same peer.</summary>
    public bool TryAcquireHostChestLock(string key, long requester, string? displayName = null)
    {
        if (!IsHosting || string.IsNullOrEmpty(key) || requester <= 0) return false;
        if (_chestLocks.TryGetValue(key, out long holder) && holder != requester)
        {
            ChestLockDeniedCount++;
            LastChestLockDeniedHolder = _chestLockNames.GetValueOrDefault(key, FormatPeerFallback(holder));
            return false;
        }
        _chestLocks[key] = requester;
        _chestLockNames[key] = string.IsNullOrWhiteSpace(displayName)
            ? _peerNames.GetValueOrDefault(requester, FormatPeerFallback(requester))
            : displayName!;
        ChestLockGrantedCount++;
        return true;
    }

    public void ReleaseHostChestLock(string key, long requester)
    {
        if (!IsHosting || string.IsNullOrEmpty(key)) return;
        if (!_chestLocks.TryGetValue(key, out long holder)) return;
        if (requester > 0 && holder != requester) return;
        _chestLocks.Remove(key);
        _chestLockNames.Remove(key);
        ChestLockReleasedCount++;
    }

    private void ReleaseAllChestLocksForPeer(long peerId)
    {
        if (!IsHosting || _chestLocks.Count == 0) return;
        List<string>? keys = null;
        foreach (var (key, holder) in _chestLocks)
        {
            if (holder != peerId) continue;
            keys ??= new List<string>();
            keys.Add(key);
        }
        if (keys == null) return;
        foreach (string key in keys)
        {
            _chestLocks.Remove(key);
            _chestLockNames.Remove(key);
            ChestLockReleasedCount++;
            if (ConnectedPeers.Count > 1) Rpc("ClientChestUnlocked", key);
            if (HostCloseChestForKey(key)) ChestDisconnectCloses++;
        }
    }

    private string FormatPeerFallback(long peerId) =>
        string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), peerId);

    public void RequestChestLockRemote(string key)
    {
        if (!SessionActive || IsHosting || string.IsNullOrEmpty(key)) return;
        RpcId(1, "ServerRequestChestLock", key);
    }

    public bool TryConsumeChestLockResult(out string key, out bool granted, out string holder)
    {
        if (_chestLockResults.Count == 0)
        {
            key = string.Empty;
            granted = false;
            holder = string.Empty;
            return false;
        }
        var entry = _chestLockResults.Dequeue();
        key = entry.Key;
        granted = entry.Granted;
        holder = entry.Holder;
        return true;
    }

    public void ReleaseChestLockKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (IsHosting)
        {
            if (!_chestLocks.TryGetValue(key, out long holder) || holder != 1) return;
            ReleaseHostChestLock(key, 1);
            if (ConnectedPeers.Count > 1) Rpc("ClientChestUnlocked", key);
            HostCloseChestForKey(key);
        }
        else if (SessionActive)
        {
            RpcId(1, "ServerReleaseChestLock", key);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestChestLock(string key)
    {
        if (!IsHosting || string.IsNullOrEmpty(key)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !ConnectedPeers.Contains(sender)) return;
        if (TryAcquireHostChestLock(key, sender, _peerNames.GetValueOrDefault(sender, FormatPeerFallback(sender))))
            RpcId(sender, "ClientChestLockResult", key, true, string.Empty);
        else
            RpcId(sender, "ClientChestLockResult", key, false, LastChestLockDeniedHolder);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerReleaseChestLock(string key)
    {
        if (!IsHosting || string.IsNullOrEmpty(key)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        bool held = _chestLocks.TryGetValue(key, out long holder) && holder == sender;
        ReleaseHostChestLock(key, sender);
        if (held) HostCloseChestForKey(key);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestLockResult(string key, bool granted, string holder)
    {
        if (IsHosting) return;
        if (granted)
        {
            ChestLockGrantedCount++;
        }
        else
        {
            ChestLockDeniedCount++;
            LastChestLockDeniedHolder = holder;
        }
        _chestLockResults.Enqueue((key, granted, holder));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestUnlocked(string key)
    {
        if (IsHosting) return;
    }

    // ── Host-authoritative storage chest placement / state / slot sync ──

    private sealed class ChestNetSlot
    {
        public int Slot { get; set; }
        public string ItemId { get; set; } = string.Empty;
        public int Amount { get; set; }
        public int PrefixId { get; set; }
    }

    private sealed class ChestNetState
    {
        public string Key { get; set; } = string.Empty;
        public string ChestKey { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Facing { get; set; }
        public bool IsOpen { get; set; }
        public string? LockedKey { get; set; }
        public List<ChestNetSlot> Slots { get; set; } = new();
    }

    private sealed class ChestSnapshotPayload
    {
        public List<ChestNetState> Chests { get; set; } = new();
    }

    private static List<ChestNetSlot> CaptureChestSlots(PlacedChest chest)
    {
        var list = new List<ChestNetSlot>();
        for (int i = 0; i < PlacedChest.SlotCount; i++)
        {
            var slot = chest.Slots[i];
            if (slot.IsEmpty || string.IsNullOrEmpty(slot.ItemId)) continue;
            list.Add(new ChestNetSlot { Slot = i, ItemId = slot.ItemId!, Amount = slot.Amount, PrefixId = slot.PrefixId });
        }
        return list;
    }

    private static ChestNetState CaptureChestState(PlacedChest chest) => new()
    {
        Key = chest.NetworkKey,
        ChestKey = chest.ChestKey,
        Name = chest.ChestName,
        X = chest.VoxelPos.X,
        Y = chest.VoxelPos.Y,
        Z = chest.VoxelPos.Z,
        Facing = chest.Facing,
        IsOpen = chest.IsOpen,
        LockedKey = chest.IsLocked ? chest.LockedKeyItemId : null,
        Slots = CaptureChestSlots(chest),
    };

    private static string SerializeChestState(PlacedChest chest) =>
        JsonSerializer.Serialize(CaptureChestState(chest));

    private static string SerializeChestSlots(PlacedChest chest) =>
        JsonSerializer.Serialize(CaptureChestSlots(chest));

    private static bool TryDeserializeChestState(string? payload, out ChestNetState? state)
    {
        state = null;
        if (string.IsNullOrEmpty(payload)) return false;
        try { state = JsonSerializer.Deserialize<ChestNetState>(payload); }
        catch (JsonException) { return false; }
        if (state == null || string.IsNullOrEmpty(state.ChestKey) || !PlacedChest.IsStorageChestKey(state.ChestKey)) return false;
        return true;
    }

    private static bool TryValidateChestSlots(string? payload, out List<ChestNetSlot> slots)
    {
        slots = new List<ChestNetSlot>();
        if (string.IsNullOrEmpty(payload)) return true;
        List<ChestNetSlot>? parsed;
        try { parsed = JsonSerializer.Deserialize<List<ChestNetSlot>>(payload); }
        catch (JsonException) { return false; }
        if (parsed == null || parsed.Count > PlacedChest.SlotCount) return false;
        bool[] used = new bool[PlacedChest.SlotCount];
        foreach (var s in parsed)
        {
            if (s == null) return false;
            if (s.Slot < 0 || s.Slot >= PlacedChest.SlotCount || used[s.Slot]) return false;
            if (string.IsNullOrEmpty(s.ItemId) || !ItemRegistry.Exists(s.ItemId)) return false;
            int max = ItemRegistry.Get(s.ItemId).MaxStack;
            if (s.Amount <= 0 || s.Amount > max) return false;
            if (s.PrefixId != 0 && ItemPrefix.Get(s.PrefixId) == null) return false;
            used[s.Slot] = true;
            slots.Add(s);
        }
        return true;
    }

    private static List<PlacedChest> EnumerateStorageChests(Main? main)
    {
        var list = new List<PlacedChest>();
        if (main?.GetTree() == null) return list;
        foreach (var node in main.GetTree().GetNodesInGroup("storage_chests"))
        {
            if (node is PlacedChest chest && GodotObject.IsInstanceValid(chest) &&
                !chest.IsQueuedForDeletion() && chest.GetParent() == main)
                list.Add(chest);
        }
        return list;
    }

    private PlacedChest? FindStorageChest(string key)
    {
        if (MainScene == null || string.IsNullOrEmpty(key)) return null;
        foreach (var chest in EnumerateStorageChests(MainScene))
            if (chest.NetworkKey == key) return chest;
        return null;
    }

    private PlacedChest? FindStorageChestAt(Vector3I voxelPos)
    {
        if (MainScene == null) return null;
        foreach (var chest in EnumerateStorageChests(MainScene))
            if (chest.VoxelPos == voxelPos) return chest;
        return null;
    }

    private static void ApplyChestStateToNode(PlacedChest chest, ChestNetState state, bool proxy)
    {
        chest.ChestKey = state.ChestKey;
        chest.ChestName = state.Name ?? string.Empty;
        for (int i = 0; i < PlacedChest.SlotCount; i++) chest.Slots[i] = ItemStack.Empty;
        if (state.Slots != null)
            foreach (var s in state.Slots)
                if (s != null && s.Slot >= 0 && s.Slot < PlacedChest.SlotCount &&
                    !string.IsNullOrEmpty(s.ItemId) && s.Amount > 0)
                    chest.Slots[s.Slot] = new ItemStack(s.ItemId!, s.Amount, s.PrefixId);
        chest.IsNetworkProxy = proxy;
        chest.SetFacing(state.Facing);
        chest.ApplyLockedKey(state.LockedKey);
        chest.SetOpen(state.IsOpen);
        chest.MarkNetworkSlotsSynced();
    }

    private static void ApplyChestSlotsToNode(PlacedChest chest, List<ChestNetSlot> slots)
    {
        for (int i = 0; i < PlacedChest.SlotCount; i++) chest.Slots[i] = ItemStack.Empty;
        foreach (var s in slots)
            chest.Slots[s.Slot] = new ItemStack(s.ItemId!, s.Amount, s.PrefixId);
        chest.MarkNetworkSlotsSynced();
    }

    private void BroadcastChestSpawnState(PlacedChest chest)
    {
        if (!IsHosting || chest == null || !GodotObject.IsInstanceValid(chest)) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientChestSyncState), SerializeChestState(chest));
        ChestSpawnPacketsSent++;
    }

    /// <summary>Host hook after unlocking a generated locked chest; mirrors the new unlocked state.</summary>
    public void NotifyChestLockStateChanged(PlacedChest chest)
    {
        if (!IsHosting || chest == null || !GodotObject.IsInstanceValid(chest)) return;
        if (ConnectedPeers.Count > 1)
            Rpc(nameof(ClientChestSyncState), SerializeChestState(chest));
    }

    public void RequestChestUnlockRemote(PlacedChest chest)
    {
        if (!SessionActive || IsHosting || chest == null) return;
        RpcId(1, nameof(ServerNotifyChestUnlocked), chest.NetworkKey);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerNotifyChestUnlocked(string key)
    {
        if (!IsHosting || MainScene == null || string.IsNullOrEmpty(key)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        var chest = FindStorageChest(key);
        if (chest == null || !chest.IsLocked) return;
        chest.ApplyLockedKey(string.Empty);
        if (ConnectedPeers.Count > 1)
            Rpc(nameof(ClientChestSyncState), SerializeChestState(chest));
    }

    private void SendChestSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var payload = new ChestSnapshotPayload();
        foreach (var chest in EnumerateStorageChests(MainScene))
            payload.Chests.Add(CaptureChestState(chest));
        RpcId(peerId, nameof(ClientChestSnapshot), JsonSerializer.Serialize(payload));
        ChestSnapshotPacketsSent++;
    }

    private void HostBroadcastChestOpen(string key, bool open)
    {
        if (!IsHosting || string.IsNullOrEmpty(key)) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientChestOpenState), key, open);
        ChestOpenPacketsSent++;
    }

    private bool HostCloseChestForKey(string key)
    {
        if (!IsHosting || string.IsNullOrEmpty(key)) return false;
        var chest = FindStorageChest(key);
        if (chest == null || !chest.IsOpen) return false;
        chest.SetOpen(false);
        HostBroadcastChestOpen(key, false);
        return true;
    }

    /// <summary>Local placement hook: host broadcasts, client asks the host to validate and spawn.</summary>
    public void NotifyChestPlaced(PlacedChest chest)
    {
        if (!SessionActive || chest == null || !GodotObject.IsInstanceValid(chest)) return;
        if (IsHosting)
        {
            chest.IsNetworkProxy = false;
            chest.MarkNetworkSlotsSynced();
            BroadcastChestSpawnState(chest);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestChestPlace), chest.ChestKey, chest.ChestName, chest.VoxelPos, chest.Facing);
        ChestPlaceRequestsSent++;
    }

    /// <summary>Called by PlacedChest after any local slot mutation (host broadcasts, client submits).</summary>
    public void NotifyChestContentsChanged(PlacedChest chest)
    {
        if (!SessionActive || chest == null || !GodotObject.IsInstanceValid(chest)) return;
        string key = chest.NetworkKey;
        string payload = SerializeChestSlots(chest);
        if (IsHosting)
        {
            if (ConnectedPeers.Count > 1)
            {
                Rpc(nameof(ClientChestSlots), key, payload);
                ChestSlotSyncPacketsSent++;
            }
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestChestSlots), key, payload);
        ChestSlotRequestsSent++;
    }

    /// <summary>Called on chest lid open/close after the local lock/UI state has been updated.</summary>
    public void NotifyChestOpen(PlacedChest chest, bool open)
    {
        if (!SessionActive || chest == null || !GodotObject.IsInstanceValid(chest)) return;
        if (IsHosting)
        {
            chest.SetOpen(open);
            HostBroadcastChestOpen(chest.NetworkKey, open);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestChestOpen), chest.NetworkKey, open);
        ChestOpenRequestsSent++;
    }

    /// <summary>Client requests host-authoritative reclaim/removal of a storage chest.</summary>
    public bool RequestChestRemove(string key)
    {
        if (!IsClient || string.IsNullOrEmpty(key)) return false;
        RpcId(1, nameof(ServerRequestChestRemove), key);
        ChestRemoveRequestsSent++;
        return true;
    }

    /// <summary>Host hook after spawning the reclaim drop for a chest it just removed.</summary>
    public void NotifyHostChestRemoved(PlacedChest chest)
    {
        if (!IsHosting || chest == null) return;
        string key = chest.NetworkKey;
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientRemoveChest), key);
            ChestRemovePacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestChestPlace(string chestKey, string chestName, Vector3I voxelPos, int facing = 0)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        ChestPlaceRequestsReceived++;
        if (!PlacedChest.IsStorage(chestKey) || !PlacedChest.CanPlaceStorage(MainScene, chestKey, voxelPos))
        {
            RpcId(sender, nameof(ClientChestPlaceRejected), voxelPos, chestKey);
            ChestPlaceRejectionsSent++;
            return;
        }
        var chest = PlacedChest.SpawnStorage(MainScene, chestKey, chestName ?? string.Empty, voxelPos, false, facing);
        if (chest == null)
        {
            RpcId(sender, nameof(ClientChestPlaceRejected), voxelPos, chestKey);
            ChestPlaceRejectionsSent++;
            return;
        }
        BroadcastChestSpawnState(chest);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestSyncState(string payload)
    {
        if (IsHosting || MainScene == null) return;
        if (!TryDeserializeChestState(payload, out var state) || state == null) return;
        var voxelPos = new Vector3I(state.X, state.Y, state.Z);
        var chest = FindStorageChestAt(voxelPos);
        if (chest != null && chest.ChestKey != state.ChestKey)
        {
            chest.QueueFree();
            chest = null;
        }
        if (chest == null)
            chest = PlacedChest.SpawnStorage(MainScene, state.ChestKey, state.Name ?? string.Empty, voxelPos, true, state.Facing);
        if (chest == null) return;
        ApplyChestStateToNode(chest, state, true);
        ChestSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestPlaceRejected(Vector3I voxelPos, string chestKey)
    {
        if (IsHosting) return;
        ChestPlaceRejectionsReceived++;
        var chest = FindStorageChestAt(voxelPos);
        if (chest != null && !chest.IsNetworkProxy)
        {
            chest.QueueFree();
            MainScene?.Player?.GiveItem(chestKey, 1);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        ChestSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<ChestSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        ChestSnapshotPacketsReceived++;
        foreach (var old in EnumerateStorageChests(MainScene))
            old.QueueFree();
        foreach (var state in snapshot.Chests)
        {
            if (state == null || string.IsNullOrEmpty(state.ChestKey) || !PlacedChest.IsStorageChestKey(state.ChestKey)) continue;
            var chest = PlacedChest.SpawnStorage(MainScene, state.ChestKey, state.Name ?? string.Empty,
                new Vector3I(state.X, state.Y, state.Z), true, state.Facing);
            if (chest != null) ApplyChestStateToNode(chest, state, true);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestChestSlots(string key, string payload)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        ChestSlotRequestsReceived++;
        var chest = FindStorageChest(key);
        bool allowed = false;
        List<ChestNetSlot>? slots = null;
        if (chest != null && TryValidateChestSlots(payload, out var parsedSlots) &&
            _chestLocks.TryGetValue(key, out long holder) && holder == sender)
        {
            slots = parsedSlots;
            allowed = true;
        }
        if (!allowed)
        {
            if (chest != null)
            {
                if (ConnectedPeers.Count > 1)
                {
                    RpcId(sender, nameof(ClientChestRollbackState), SerializeChestState(chest));
                    ChestSlotRejectionsSent++;
                }
            }
            return;
        }
        ApplyChestSlotsToNode(chest!, slots!);
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientChestSlots), key, SerializeChestSlots(chest!));
            ChestSlotSyncPacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestSlots(string key, string payload)
    {
        if (IsHosting || MainScene == null) return;
        if (!TryValidateChestSlots(payload, out var slots)) return;
        var chest = FindStorageChest(key);
        if (chest == null) return;
        ApplyChestSlotsToNode(chest, slots);
        ChestSlotSyncPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestRollbackState(string payload)
    {
        if (IsHosting || MainScene == null) return;
        if (!TryDeserializeChestState(payload, out var state) || state == null) return;
        var chest = FindStorageChestAt(new Vector3I(state.X, state.Y, state.Z));
        if (chest == null) return;
        ApplyChestStateToNode(chest, state, true);
        ChestSlotRejectionsReceived++;
        ChestSyncRollbacks++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestChestOpen(string key, bool open)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        ChestOpenRequestsReceived++;
        if (!_chestLocks.TryGetValue(key, out long holder) || holder != sender) return;
        var chest = FindStorageChest(key);
        if (chest == null || chest.IsLocked) return;
        chest.SetOpen(open);
        HostBroadcastChestOpen(key, open);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestOpenState(string key, bool open)
    {
        if (IsHosting) return;
        ChestOpenPacketsReceived++;
        var chest = FindStorageChest(key);
        if (chest != null) chest.SetOpen(open);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestChestRemove(string key)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        ChestRemoveRequestsReceived++;
        var chest = FindStorageChest(key);
        bool reject = chest == null ||
            (!chest.Animated && !chest.IsDresser) || chest.IsOpen || chest.IsLocked ||
            Array.Exists(chest.Slots, slot => !slot.IsEmpty) ||
            (_chestLocks.TryGetValue(key, out long holder) && holder != 0);
        if (!reject)
        {
            if (MainScene.SpawnManager.SpawnDroppedItem(PlacedChest.DropItemId(chest!.ChestKey), 1, chest.Bounds.GetCenter()) == null)
                reject = true;
        }
        if (reject)
        {
            RpcId(sender, nameof(ClientChestRemoveRejected), key);
            ChestRemoveRejectionsSent++;
            return;
        }
        chest!.MarkStructureChestRemoved(MainScene);
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientRemoveChest), key);
            ChestRemovePacketsSent++;
        }
        chest.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveChest(string key)
    {
        if (IsHosting || MainScene == null) return;
        ChestRemovePacketsReceived++;
        var chest = FindStorageChest(key);
        if (chest != null) chest.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientChestRemoveRejected(string key)
    {
        if (IsHosting) return;
        ChestRemoveRejectionsReceived++;
    }

    // ── Host-authoritative panel door placement / state / removal sync ──

    private sealed class DoorNetState
    {
        public string Key { get; set; } = string.Empty;
        public string FurnitureId { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Facing { get; set; }
        public bool IsOpen { get; set; }
        public int Direction { get; set; } = 1;
        public bool IsLocked { get; set; }
    }

    private sealed class DoorSnapshotPayload
    {
        public List<DoorNetState> Doors { get; set; } = new();
    }

    private static DoorNetState CaptureDoorState(PlacedHouseItem door) => new()
    {
        Key = door.DoorNetworkKey,
        FurnitureId = door.FurnitureId,
        X = door.VoxelPos.X,
        Y = door.VoxelPos.Y,
        Z = door.VoxelPos.Z,
        IsOpen = door.IsOpen,
        Direction = door.OpenDirection,
        IsLocked = door.IsDoorLocked,
    };

    private static string SerializeDoorState(PlacedHouseItem door) =>
        JsonSerializer.Serialize(CaptureDoorState(door));

    private static bool TryDeserializeDoorState(string? payload, out DoorNetState? state)
    {
        state = null;
        if (string.IsNullOrEmpty(payload)) return false;
        try { state = JsonSerializer.Deserialize<DoorNetState>(payload); }
        catch (JsonException) { return false; }
        if (state == null || string.IsNullOrEmpty(state.FurnitureId) ||
            !PlacedHouseItem.IsPanel(state.FurnitureId)) return false;
        return true;
    }

    private static List<PlacedHouseItem> EnumerateDoors(Main? main)
    {
        var list = new List<PlacedHouseItem>();
        if (main?.GetTree() == null) return list;
        foreach (var node in main.GetTree().GetNodesInGroup("placed_doors"))
            if (node is PlacedHouseItem door && GodotObject.IsInstanceValid(door) &&
                !door.IsQueuedForDeletion() && door.GetParent() == main &&
                PlacedHouseItem.IsPanel(door.FurnitureId))
                list.Add(door);
        return list;
    }

    private PlacedHouseItem? FindDoor(string key)
    {
        if (MainScene == null || string.IsNullOrEmpty(key)) return null;
        return PlacedHouseItem.DoorByNetworkKey(MainScene, key);
    }

    private PlacedHouseItem? FindDoorAt(Vector3I voxelPos)
    {
        if (MainScene == null) return null;
        foreach (var door in EnumerateDoors(MainScene))
            if (door.VoxelPos == voxelPos) return door;
        return null;
    }

    private static void ApplyNetDoorState(PlacedHouseItem door, DoorNetState state, bool proxy)
    {
        door.ApplyDoorState(state.IsOpen, state.Direction == 0 ? 1 : state.Direction, false);
        door.ApplyDoorLocked(state.IsLocked);
        door.IsNetworkProxy = proxy;
    }

    private void BroadcastDoorSpawnState(PlacedHouseItem door)
    {
        if (!IsHosting || door == null || !GodotObject.IsInstanceValid(door)) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientDoorSyncState), SerializeDoorState(door));
        DoorSpawnPacketsSent++;
    }

    private void SendDoorSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var payload = new DoorSnapshotPayload();
        foreach (var door in EnumerateDoors(MainScene))
            payload.Doors.Add(CaptureDoorState(door));
        RpcId(peerId, nameof(ClientDoorSnapshot), JsonSerializer.Serialize(payload));
        DoorSnapshotPacketsSent++;
    }

    /// <summary>Player placement hook: host broadcasts, client asks host to validate and spawn.</summary>
    public void NotifyDoorPlaced(PlacedHouseItem door)
    {
        if (!SessionActive || door == null || !GodotObject.IsInstanceValid(door)) return;
        if (IsHosting)
        {
            door.IsNetworkProxy = false;
            BroadcastDoorSpawnState(door);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestDoorPlace), door.FurnitureId, door.VoxelPos);
        DoorPlaceRequestsSent++;
    }

    public void NotifyHostDoorChanged(PlacedHouseItem door)
    {
        if (!IsHosting || door == null || !GodotObject.IsInstanceValid(door)) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientDoorSyncState), SerializeDoorState(door));
        DoorStatePacketsSent++;
    }

    public bool RequestDoorUse(PlacedHouseItem door, Vector3 actorPosition, bool unlockWithTempleKey = false)
    {
        if (!IsClient || door == null || !GodotObject.IsInstanceValid(door)) return false;
        RpcId(1, nameof(ServerRequestDoorUse), door.DoorNetworkKey, actorPosition, unlockWithTempleKey);
        DoorStateRequestsSent++;
        return true;
    }

    public bool RequestDoorWire(PlacedHouseItem door)
    {
        if (!IsClient || door == null || !GodotObject.IsInstanceValid(door)) return false;
        RpcId(1, nameof(ServerRequestDoorWire), door.DoorNetworkKey);
        DoorWireRequestsSent++;
        return true;
    }

    public bool RequestDoorRemove(string key)
    {
        if (!IsClient || string.IsNullOrEmpty(key)) return false;
        RpcId(1, nameof(ServerRequestDoorRemove), key);
        DoorRemoveRequestsSent++;
        return true;
    }

    public void NotifyHostDoorRemoved(PlacedHouseItem door)
    {
        if (!IsHosting || door == null || !GodotObject.IsInstanceValid(door)) return;
        string key = door.DoorNetworkKey;
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientRemoveDoor), key);
            DoorRemovePacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDoorPlace(string furnitureId, Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DoorPlaceRequestsReceived++;
        bool valid = PlacedHouseItem.IsPanel(furnitureId) &&
            PlacedHouseItem.DoorAt(MainScene, voxelPos) == null &&
            FindDoorAt(voxelPos) == null &&
            PlacedHouseItem.CanPlaceDoor(MainScene, voxelPos);
        if (!valid)
        {
            RpcId(sender, nameof(ClientDoorPlaceRejected), voxelPos, furnitureId);
            DoorPlaceRejectionsSent++;
            return;
        }
        var door = PlacedHouseItem.SpawnDoor(MainScene, furnitureId, voxelPos, false);
        if (door == null)
        {
            RpcId(sender, nameof(ClientDoorPlaceRejected), voxelPos, furnitureId);
            DoorPlaceRejectionsSent++;
            return;
        }
        BroadcastDoorSpawnState(door);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDoorSyncState(string payload)
    {
        if (IsHosting || MainScene == null) return;
        if (!TryDeserializeDoorState(payload, out var state) || state == null) return;
        var voxelPos = new Vector3I(state.X, state.Y, state.Z);
        var door = FindDoorAt(voxelPos);
        bool created = false;
        if (door != null && door.FurnitureId != state.FurnitureId)
        {
            door.QueueFree();
            door = null;
        }
        if (door == null)
        {
            door = PlacedHouseItem.SpawnDoor(MainScene, state.FurnitureId, voxelPos, true);
            created = door != null;
        }
        if (door == null) return;
        bool wasProxy = door.IsNetworkProxy;
        ApplyNetDoorState(door, state, true);
        DoorStatePacketsReceived++;
        if (created || !wasProxy) DoorSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDoorPlaceRejected(Vector3I voxelPos, string furnitureId)
    {
        if (IsHosting) return;
        DoorPlaceRejectionsReceived++;
        var door = FindDoorAt(voxelPos);
        if (door != null && !door.IsNetworkProxy)
        {
            door.QueueFree();
            MainScene?.Player?.GiveItem(furnitureId, 1);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDoorSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        DoorSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<DoorSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        DoorSnapshotPacketsReceived++;
        foreach (var old in EnumerateDoors(MainScene))
            old.QueueFree();
        foreach (var state in snapshot.Doors)
        {
            if (state == null || string.IsNullOrEmpty(state.FurnitureId) ||
                !PlacedHouseItem.IsPanel(state.FurnitureId)) continue;
            var door = PlacedHouseItem.SpawnDoor(MainScene, state.FurnitureId,
                new Vector3I(state.X, state.Y, state.Z), true);
            if (door != null)
            {
                ApplyNetDoorState(door, state, true);
                DoorSpawnPacketsReceived++;
            }
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDoorUse(string key, Vector3 actorPosition, bool unlockWithTempleKey = false)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DoorStateRequestsReceived++;
        var door = FindDoor(key);
        if (door == null) return;
        if (door.IsDoorLocked)
        {
            if (!unlockWithTempleKey) return;
            // The requesting client already consumed its local TempleKey; unlocking the
            // host-authoritative door must not consume the host player's inventory.
            door.ApplyDoorLocked(false);
            NotifyHostDoorChanged(door);
            return;
        }
        if (door.ApplyUseLocal(MainScene, actorPosition))
            NotifyHostDoorChanged(door);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDoorWire(string key)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DoorWireRequestsReceived++;
        var door = FindDoor(key);
        if (door == null) return;
        if (door.ApplyWireLocal(MainScene))
            NotifyHostDoorChanged(door);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDoorRemove(string key)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DoorRemoveRequestsReceived++;
        var door = FindDoor(key);
        bool reject = door == null || !MiningSystem.CanKillTileForDoor(MainScene, door);
        if (!reject && MainScene.SpawnManager.SpawnDroppedItem(door!.FurnitureId, 1, door.DoorBounds.GetCenter()) == null)
            reject = true;
        if (reject)
        {
            RpcId(sender, nameof(ClientDoorRemoveRejected), key);
            DoorRemoveRejectionsSent++;
            return;
        }
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientRemoveDoor), key);
            DoorRemovePacketsSent++;
        }
        door!.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveDoor(string key)
    {
        if (IsHosting || MainScene == null) return;
        DoorRemovePacketsReceived++;
        var door = FindDoor(key);
        if (door != null) door.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDoorRemoveRejected(string key)
    {
        if (IsHosting) return;
        DoorRemoveRejectionsReceived++;
    }

    // ── Host-authoritative wall-mounted decorations / Gem Locks sync ──

    private sealed class WallDecorNetState
    {
        public string ItemId { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Nx { get; set; }
        public int Ny { get; set; }
        public int Nz { get; set; }
        public int Variant { get; set; }
    }

    private sealed class WallDecorSnapshotPayload
    {
        public List<WallDecorNetState> Decorations { get; set; } = new();
    }

    private PlacedMoonBossTrophy? FindWallDecor(Vector3I voxelPos, Vector3I normal)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy decor && GodotObject.IsInstanceValid(decor) &&
                !decor.IsQueuedForDeletion() && decor.GetParent() == MainScene &&
                decor.WallNormal == normal && decor.VoxelPos == voxelPos)
                return decor;
        return null;
    }

    private List<PlacedMoonBossTrophy> EnumerateWallDecor()
    {
        var list = new List<PlacedMoonBossTrophy>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy decor && GodotObject.IsInstanceValid(decor) &&
                !decor.IsQueuedForDeletion() && decor.GetParent() == MainScene &&
                !decor.IsRelic && decor.WallNormal != Vector3I.Zero)
                list.Add(decor);
        return list;
    }

    private void BroadcastWallDecorState(PlacedMoonBossTrophy decor)
    {
        if (!IsHosting || decor == null || !GodotObject.IsInstanceValid(decor) ||
            decor.IsRelic || decor.WallNormal == Vector3I.Zero || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientWallDecorationSyncState), decor.ItemId, decor.VoxelPos, decor.WallNormal, decor.Variant);
        WallDecorStatePacketsSent++;
    }

    private void ApplyWallDecorState(string itemId, Vector3I voxelPos, Vector3I normal, int variant,
        bool isNetworkProxy)
    {
        if (MainScene == null || !MoonBossTrophyCatalog.TryGet(itemId, out var info) || info.IsRelic ||
            normal.Y != 0 || !WallSystem.IsUnitAxis(normal) ||
            !PlacedMoonBossTrophy.IsValidWallVariant(itemId, variant)) return;
        var decor = FindWallDecor(voxelPos, normal);
        if (decor != null && decor.ItemId != itemId)
        {
            decor.QueueFree();
            decor = null;
        }
        if (decor == null)
        {
            var spawned = PlacedMoonBossTrophy.SpawnWall(MainScene, itemId, voxelPos - normal, normal, variant,
                isNetworkProxy);
            if (spawned != null) WallDecorSpawnPacketsReceived++;
            return;
        }
        decor.IsNetworkProxy = isNetworkProxy;
        if (decor.Kind == "GemLock")
            decor.SetGemInserted(variant != 0);
        else
            decor.SetWallVariant(variant);
    }

    public void NotifyWallDecorationPlaced(PlacedMoonBossTrophy decor)
    {
        if (!SessionActive || decor == null || !GodotObject.IsInstanceValid(decor) ||
            decor.IsRelic || decor.WallNormal == Vector3I.Zero) return;
        if (IsHosting)
        {
            decor.IsNetworkProxy = false;
            BroadcastWallDecorState(decor);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestWallDecorationPlace), decor.ItemId,
            decor.VoxelPos - decor.WallNormal, decor.WallNormal);
        WallDecorPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWallDecorationPlace(string itemId, Vector3I solid, Vector3I normal)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WallDecorPlaceRequestsReceived++;
        if (!MoonBossTrophyCatalog.TryGet(itemId, out var info) || info.IsRelic ||
            normal.Y != 0 || !WallSystem.IsUnitAxis(normal) || MainScene.Walls == null ||
            !MainScene.Walls.CanMount(solid, normal, info.Footprint))
        {
            RejectWallDecorPlace(sender, itemId, solid, normal);
            return;
        }
        int variant = itemId == "StrangeGrowth" ? GD.RandRange(0, 3) : 0;
        var decor = PlacedMoonBossTrophy.SpawnWall(MainScene, itemId, solid, normal, variant, false);
        if (decor == null)
        {
            RejectWallDecorPlace(sender, itemId, solid, normal);
            return;
        }
        BroadcastWallDecorState(decor);
    }

    private void RejectWallDecorPlace(long sender, string itemId, Vector3I solid, Vector3I normal)
    {
        RpcId(sender, nameof(ClientWallDecorationPlaceRejected), itemId, solid, normal);
        WallDecorPlaceRejectionsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallDecorationSyncState(string itemId, Vector3I voxelPos, Vector3I normal, int variant)
    {
        if (IsHosting || MainScene == null) return;
        ApplyWallDecorState(itemId, voxelPos, normal, variant, true);
        WallDecorStatePacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallDecorationPlaceRejected(string itemId, Vector3I solid, Vector3I normal)
    {
        if (IsHosting || MainScene == null) return;
        WallDecorPlaceRejectionsReceived++;
        var decor = FindWallDecor(solid + normal, normal);
        if (decor == null || decor.IsNetworkProxy) return;
        decor.QueueFree();
        MainScene.Player?.GiveItem(itemId, 1);
    }

    public bool RequestWallDecorationRemove(Vector3I solid, Vector3I normal)
    {
        if (!IsClient || normal.Y != 0 || !WallSystem.IsUnitAxis(normal)) return false;
        RpcId(1, nameof(ServerRequestWallDecorationRemove), solid, normal);
        WallDecorRemoveRequestsSent++;
        return true;
    }

    public void NotifyHostWallDecorationRemoved(Vector3I voxelPos, Vector3I normal)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientWallDecorationRemoved), voxelPos, normal);
        WallDecorRemovePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWallDecorationRemove(Vector3I solid, Vector3I normal)
    {
        if (!IsHosting || MainScene?.Walls == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WallDecorRemoveRequestsReceived++;
        var origin = solid + normal;
        var decor = FindWallDecor(origin, normal);
        if (decor == null || decor.IsRelic || !MainScene.Walls.DetachAt(solid, normal))
        {
            RpcId(sender, nameof(ClientWallDecorationRemoveRejected), solid, normal);
            WallDecorRemoveRejectionsSent++;
            return;
        }
        NotifyHostWallDecorationRemoved(origin, normal);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallDecorationRemoved(Vector3I voxelPos, Vector3I normal)
    {
        if (IsHosting || MainScene == null) return;
        WallDecorRemovePacketsReceived++;
        var decor = FindWallDecor(voxelPos, normal);
        if (decor != null) decor.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallDecorationRemoveRejected(Vector3I solid, Vector3I normal)
    {
        if (IsHosting) return;
        WallDecorRemoveRejectionsReceived++;
    }

    public bool RequestGemLockToggle(PlacedMoonBossTrophy socket, bool inserting, string gemItemId)
    {
        if (!IsClient || socket == null || !GodotObject.IsInstanceValid(socket) || socket.Kind != "GemLock")
            return false;
        RpcId(1, nameof(ServerRequestGemLockToggle), socket.VoxelPos, socket.WallNormal, inserting,
            gemItemId ?? string.Empty);
        GemLockToggleRequestsSent++;
        return true;
    }

    public void NotifyHostGemLockChanged(PlacedMoonBossTrophy socket)
    {
        if (!IsHosting || socket == null || !GodotObject.IsInstanceValid(socket) || socket.Kind != "GemLock")
            return;
        BroadcastWallDecorState(socket);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestGemLockToggle(Vector3I voxelPos, Vector3I normal, bool inserting, string gemItemId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        GemLockToggleRequestsReceived++;
        var socket = FindWallDecor(voxelPos, normal);
        bool valid = socket != null && socket.Kind == "GemLock" && !socket.IsRelic &&
            socket.GemInserted != inserting &&
            (!inserting || gemItemId == socket.GemId);
        if (valid && !inserting &&
            MainScene.SpawnManager.SpawnDroppedItem(socket!.GemId, 1, socket.DropPosition) == null)
            valid = false;
        if (!valid)
        {
            RpcId(sender, nameof(ClientGemLockToggleRejected), voxelPos, normal, inserting, gemItemId ?? string.Empty);
            GemLockToggleRejectionsSent++;
            return;
        }
        socket!.SetGemInserted(inserting);
        MainScene.Wiring?.TriggerGemLock(socket.VoxelPos, socket.WallNormal);
        BroadcastWallDecorState(socket);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientGemLockToggleRejected(Vector3I voxelPos, Vector3I normal, bool inserting, string gemItemId)
    {
        if (IsHosting || MainScene == null) return;
        GemLockToggleRejectionsReceived++;
        if (inserting && !string.IsNullOrEmpty(gemItemId))
            MainScene.Player?.GiveItem(gemItemId, 1);
    }

    private void SendWallDecorationSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var payload = new WallDecorSnapshotPayload();
        foreach (var decor in EnumerateWallDecor())
        {
            if (decor.IsNetworkProxy) continue;
            payload.Decorations.Add(new WallDecorNetState
            {
                ItemId = decor.ItemId,
                X = decor.VoxelPos.X,
                Y = decor.VoxelPos.Y,
                Z = decor.VoxelPos.Z,
                Nx = decor.WallNormal.X,
                Ny = decor.WallNormal.Y,
                Nz = decor.WallNormal.Z,
                Variant = decor.Variant,
            });
        }
        RpcId(peerId, nameof(ClientWallDecorationSnapshot), JsonSerializer.Serialize(payload));
        WallDecorSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallDecorationSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        WallDecorSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<WallDecorSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        WallDecorSnapshotPacketsReceived++;
        foreach (var old in EnumerateWallDecor())
            old.QueueFree();
        foreach (var state in snapshot.Decorations)
        {
            if (state == null) continue;
            var voxelPos = new Vector3I(state.X, state.Y, state.Z);
            var normal = new Vector3I(state.Nx, state.Ny, state.Nz);
            if (normal.Y != 0 || !WallSystem.IsUnitAxis(normal)) continue;
            if (!MoonBossTrophyCatalog.TryGet(state.ItemId, out var info) || info.IsRelic ||
                !PlacedMoonBossTrophy.IsValidWallVariant(state.ItemId, state.Variant)) continue;
            if (PlacedMoonBossTrophy.SpawnWall(MainScene, state.ItemId, voxelPos - normal, normal,
                    state.Variant, true) != null)
                WallDecorSpawnPacketsReceived++;
        }
    }

    // ── Host-authoritative floor Master Relic placement / reclaim / snapshot ──

    private sealed class RelicNetState
    {
        public string ItemId { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
    }

    private sealed class RelicSnapshotPayload
    {
        public List<RelicNetState> Relics { get; set; } = new();
    }

    private PlacedMoonBossTrophy? FindRelic(Vector3I voxelPos)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy relic && GodotObject.IsInstanceValid(relic) &&
                !relic.IsQueuedForDeletion() && relic.GetParent() == MainScene &&
                relic.IsRelic && relic.VoxelPos == voxelPos)
                return relic;
        return null;
    }

    private bool TrophyOccupies(Vector3I voxelPos)
    {
        if (MainScene?.GetTree() == null) return false;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy trophy && GodotObject.IsInstanceValid(trophy) &&
                !trophy.IsQueuedForDeletion() && trophy.GetParent() == MainScene &&
                trophy.VoxelPos == voxelPos)
                return true;
        return false;
    }

    private List<PlacedMoonBossTrophy> EnumerateRelics()
    {
        var list = new List<PlacedMoonBossTrophy>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            if (node is PlacedMoonBossTrophy relic && GodotObject.IsInstanceValid(relic) &&
                !relic.IsQueuedForDeletion() && relic.GetParent() == MainScene && relic.IsRelic)
                list.Add(relic);
        return list;
    }

    private void BroadcastRelicState(PlacedMoonBossTrophy relic)
    {
        if (!IsHosting || relic == null || !GodotObject.IsInstanceValid(relic) || !relic.IsRelic ||
            ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRelicSyncState), relic.ItemId, relic.VoxelPos);
        RelicStatePacketsSent++;
    }

    private bool CanHostPlaceRelic(string itemId, Vector3I voxelPos)
    {
        if (MainScene?.Terrain == null || !MoonBossTrophyCatalog.TryGet(itemId, out var info) || !info.IsRelic)
            return false;
        if (FindRelic(voxelPos) != null || TrophyOccupies(voxelPos)) return false;
        using var tool = MainScene.Terrain.GetVoxelTool();
        return tool != null && tool.GetVoxel(voxelPos) == 0 && tool.GetVoxel(voxelPos + Vector3I.Down) != 0;
    }

    public void NotifyRelicPlaced(PlacedMoonBossTrophy relic)
    {
        if (!SessionActive || relic == null || !GodotObject.IsInstanceValid(relic) || !relic.IsRelic) return;
        if (IsHosting)
        {
            relic.IsNetworkProxy = false;
            BroadcastRelicState(relic);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestRelicPlace), relic.ItemId, relic.VoxelPos);
        RelicPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestRelicPlace(string itemId, Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        RelicPlaceRequestsReceived++;
        if (!CanHostPlaceRelic(itemId, voxelPos) ||
            PlacedMoonBossTrophy.SpawnRelic(MainScene, itemId, voxelPos, false) == null)
        {
            RpcId(sender, nameof(ClientRelicPlaceRejected), itemId, voxelPos);
            RelicPlaceRejectionsSent++;
            return;
        }
        BroadcastRelicState(FindRelic(voxelPos)!);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRelicSyncState(string itemId, Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        if (!MoonBossTrophyCatalog.TryGet(itemId, out var info) || !info.IsRelic) return;
        var relic = FindRelic(voxelPos);
        if (relic != null && relic.ItemId != itemId)
        {
            relic.QueueFree();
            relic = null;
        }
        if (relic == null)
        {
            var spawned = PlacedMoonBossTrophy.SpawnRelic(MainScene, itemId, voxelPos, true);
            if (spawned != null) RelicSpawnPacketsReceived++;
        }
        else
        {
            relic.IsNetworkProxy = true;
        }
        RelicStatePacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRelicPlaceRejected(string itemId, Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        RelicPlaceRejectionsReceived++;
        var relic = FindRelic(voxelPos);
        if (relic == null || relic.IsNetworkProxy) return;
        relic.QueueFree();
        MainScene.Player?.GiveItem(itemId, 1);
    }

    public bool RequestRelicRemove(Vector3I voxelPos)
    {
        if (!IsClient) return false;
        RpcId(1, nameof(ServerRequestRelicRemove), voxelPos);
        RelicRemoveRequestsSent++;
        return true;
    }

    public void NotifyHostRelicRemoved(Vector3I voxelPos)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRelicRemoved), voxelPos);
        RelicRemovePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestRelicRemove(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        RelicRemoveRequestsReceived++;
        var relic = FindRelic(voxelPos);
        if (relic == null || !relic.TakeRelic(MainScene))
        {
            RpcId(sender, nameof(ClientRelicRemoveRejected), voxelPos);
            RelicRemoveRejectionsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRelicRemoved(Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        RelicRemovePacketsReceived++;
        var relic = FindRelic(voxelPos);
        if (relic != null) relic.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRelicRemoveRejected(Vector3I voxelPos)
    {
        if (IsHosting) return;
        RelicRemoveRejectionsReceived++;
    }

    private void SendRelicSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var payload = new RelicSnapshotPayload();
        foreach (var relic in EnumerateRelics())
        {
            if (relic.IsNetworkProxy) continue;
            payload.Relics.Add(new RelicNetState
            {
                ItemId = relic.ItemId,
                X = relic.VoxelPos.X,
                Y = relic.VoxelPos.Y,
                Z = relic.VoxelPos.Z,
            });
        }
        RpcId(peerId, nameof(ClientRelicSnapshot), JsonSerializer.Serialize(payload));
        RelicSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRelicSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        RelicSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<RelicSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        RelicSnapshotPacketsReceived++;
        foreach (var old in EnumerateRelics())
            old.QueueFree();
        foreach (var state in snapshot.Relics)
        {
            if (state == null || !MoonBossTrophyCatalog.TryGet(state.ItemId, out var info) || !info.IsRelic)
                continue;
            if (PlacedMoonBossTrophy.SpawnRelic(MainScene, state.ItemId,
                    new Vector3I(state.X, state.Y, state.Z), true) != null)
                RelicSpawnPacketsReceived++;
        }
    }

    // ── Host-authoritative switchable furniture (lights / music boxes) ──

    private sealed class FixtureNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public string FurnitureId { get; set; } = string.Empty;
        public bool LightOff { get; set; }
        public bool MusicPlaying { get; set; }
    }

    private sealed class FixtureSnapshotPayload
    {
        public List<FixtureNetState> Fixtures { get; set; } = new();
    }

    private PlacedHouseItem? FindSwitchableFixtureAt(Vector3I voxelPos)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("switchable_furniture"))
            if (node is PlacedHouseItem fixture && GodotObject.IsInstanceValid(fixture) &&
                !fixture.IsQueuedForDeletion() && fixture.GetParent() == MainScene &&
                fixture.FurnitureId != "EchoMonolith" && fixture.VoxelPos == voxelPos)
                return fixture;
        return null;
    }

    private List<PlacedHouseItem> EnumerateSwitchableFixtures()
    {
        var list = new List<PlacedHouseItem>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("switchable_furniture"))
            if (node is PlacedHouseItem fixture && GodotObject.IsInstanceValid(fixture) &&
                !fixture.IsQueuedForDeletion() && fixture.GetParent() == MainScene &&
                fixture.FurnitureId != "EchoMonolith")
                list.Add(fixture);
        return list;
    }

    private void BroadcastFixtureState(PlacedHouseItem fixture)
    {
        if (!IsHosting || fixture == null || !GodotObject.IsInstanceValid(fixture) ||
            fixture.FurnitureId == "EchoMonolith" || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientFixtureState), fixture.VoxelPos, fixture.FurnitureId, fixture.LightOff, fixture.MusicPlaying);
        FixtureStatePacketsSent++;
    }

    public void NotifyHostFixtureStateChanged(PlacedHouseItem fixture)
    {
        if (!SessionActive || !IsHosting || fixture == null ||
            !GodotObject.IsInstanceValid(fixture) || fixture.FurnitureId == "EchoMonolith") return;
        BroadcastFixtureState(fixture);
    }

    public bool RequestFixtureState(PlacedHouseItem fixture, bool lightOff, bool musicPlaying)
    {
        if (!IsClient || fixture == null || !GodotObject.IsInstanceValid(fixture) ||
            fixture.FurnitureId == "EchoMonolith") return false;
        RpcId(1, nameof(ServerRequestFixtureState), fixture.VoxelPos, fixture.FurnitureId, lightOff, musicPlaying);
        FixtureStateRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestFixtureState(Vector3I voxelPos, string furnitureId, bool lightOff, bool musicPlaying)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        FixtureStateRequestsReceived++;
        var fixture = FindSwitchableFixtureAt(voxelPos);
        if (fixture == null || string.IsNullOrEmpty(furnitureId) || fixture.FurnitureId != furnitureId)
        {
            FixtureStateRejectionsSent++;
            SendFixtureSnapshotToPeer(sender);
            return;
        }
        fixture.ApplyFixtureState(lightOff, musicPlaying);
        BroadcastFixtureState(fixture);
    }

    private PlacedHouseItem? ApplyFixtureNetState(Vector3I voxelPos, string furnitureId, bool lightOff,
        bool musicPlaying)
    {
        if (MainScene?.Terrain == null || string.IsNullOrEmpty(furnitureId) || furnitureId == "EchoMonolith")
            return null;
        var fixture = FindSwitchableFixtureAt(voxelPos);
        if (fixture != null && fixture.FurnitureId != furnitureId)
        {
            fixture.QueueFree();
            FixtureSnapshotRemovals++;
            fixture = null;
        }
        if (fixture == null)
        {
            fixture = PlacedHouseItem.SpawnSwitchableFixture(MainScene, furnitureId, voxelPos, true);
            if (fixture != null) FixtureSpawnPacketsReceived++;
        }
        fixture?.ApplyFixtureState(lightOff, musicPlaying);
        return fixture;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientFixtureState(Vector3I voxelPos, string furnitureId, bool lightOff, bool musicPlaying)
    {
        if (IsHosting || MainScene == null) return;
        FixtureStatePacketsReceived++;
        ApplyFixtureNetState(voxelPos, furnitureId ?? string.Empty, lightOff, musicPlaying);
    }

    private void SendFixtureSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        var payload = new FixtureSnapshotPayload();
        foreach (var fixture in EnumerateSwitchableFixtures())
        {
            if (fixture.IsNetworkProxy) continue;
            payload.Fixtures.Add(new FixtureNetState
            {
                X = fixture.VoxelPos.X,
                Y = fixture.VoxelPos.Y,
                Z = fixture.VoxelPos.Z,
                FurnitureId = fixture.FurnitureId,
                LightOff = fixture.LightOff,
                MusicPlaying = fixture.MusicPlaying,
            });
        }
        RpcId(peerId, nameof(ClientFixtureSnapshot), JsonSerializer.Serialize(payload));
        FixtureSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientFixtureSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        FixtureSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<FixtureSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        FixtureSnapshotPacketsReceived++;
        var keep = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in snapshot.Fixtures)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.FurnitureId) ||
                state.FurnitureId.Length > 128) continue;
            var pos = new Vector3I(state.X, state.Y, state.Z);
            keep.Add($"{pos.X},{pos.Y},{pos.Z}|{state.FurnitureId}");
            ApplyFixtureNetState(pos, state.FurnitureId, state.LightOff, state.MusicPlaying);
        }
        // Host-authoritative fixture set: remove local switchable fixtures that the host
        // no longer has (including stale fixtures from before a rejoin).
        foreach (var fixture in EnumerateSwitchableFixtures())
        {
            string key = $"{fixture.VoxelPos.X},{fixture.VoxelPos.Y},{fixture.VoxelPos.Z}|{fixture.FurnitureId}";
            if (keep.Contains(key)) continue;
            fixture.QueueFree();
            FixtureSnapshotRemovals++;
        }
    }

    // ── Host-authoritative generic placed furniture / hanging banner sync ──

    private sealed class FurnitureNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public string FurnitureId { get; set; } = string.Empty;
        public bool LightOff { get; set; }
        public bool MusicPlaying { get; set; }
        public DisplayContentNetState? DisplayContent { get; set; }
    }

    private sealed class DisplayStoredSlotNetState
    {
        public int Slot { get; set; }
        public string ItemId { get; set; } = string.Empty;
        public int Prefix { get; set; }
        public int Amount { get; set; } = 1;
    }

    private sealed class DisplayContentNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public string FurnitureId { get; set; } = string.Empty;
        public string? DisplayItemId { get; set; }
        public int DisplayItemPrefix { get; set; }
        public int DisplayDollPose { get; set; }
        public List<DisplayStoredSlotNetState>? Slots { get; set; }
    }

    private sealed class FurnitureSnapshotPayload
    {
        public List<FurnitureNetState> Furniture { get; set; } = new();
    }

    private PlacedHouseItem? FindSyncedFurnitureAt(Vector3I voxelPos, string? furnitureId = null)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem item && GodotObject.IsInstanceValid(item) &&
                !item.IsQueuedForDeletion() && item.GetParent() == MainScene &&
                PlacedHouseItem.IsSyncedFurniture(item.FurnitureId) &&
                item.VoxelPos == voxelPos &&
                (furnitureId == null || item.FurnitureId == furnitureId))
                return item;
        return null;
    }

    private List<PlacedHouseItem> EnumerateGeneralFurniture(bool skipSwitchable, bool skipProxies)
    {
        var list = new List<PlacedHouseItem>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.GetParent() != MainScene ||
                !PlacedHouseItem.IsSyncedFurniture(item.FurnitureId)) continue;
            if (skipSwitchable && item.IsInGroup("switchable_furniture")) continue;
            if (skipProxies && item.IsNetworkProxy) continue;
            list.Add(item);
        }
        return list;
    }

    private PlacedHouseItem? ApplyFurnitureNetState(Vector3I voxelPos, string furnitureId,
        bool lightOff, bool musicPlaying)
    {
        if (MainScene?.Terrain == null || string.IsNullOrWhiteSpace(furnitureId) ||
            furnitureId.Length > 128 || !PlacedHouseItem.IsSyncedFurniture(furnitureId)) return null;
        var furn = FindSyncedFurnitureAt(voxelPos);
        if (furn != null && furn.FurnitureId != furnitureId)
        {
            furn.QueueFree();
            FurnitureSnapshotRemovals++;
            furn = null;
        }
        if (furn == null)
            furn = PlacedHouseItem.SpawnSyncedFurniture(MainScene, furnitureId, voxelPos, true);
        if (furn == null) return null;
        furn.IsNetworkProxy = true;
        furn.ApplyFixtureState(lightOff, musicPlaying);
        return furn;
    }

    private void BroadcastFurnitureSpawnState(PlacedHouseItem furn)
    {
        if (!IsHosting || furn == null || !GodotObject.IsInstanceValid(furn) ||
            !PlacedHouseItem.IsSyncedFurniture(furn.FurnitureId) || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientFurnitureSyncState), furn.VoxelPos, furn.FurnitureId, furn.LightOff, furn.MusicPlaying);
        FurnitureSpawnPacketsSent++;
    }

    /// <summary>Player furniture placement hook: host broadcasts; client asks host to validate/spawn.</summary>
    public void NotifyFurniturePlaced(PlacedHouseItem furn)
    {
        if (!SessionActive || furn == null || !GodotObject.IsInstanceValid(furn) ||
            !PlacedHouseItem.IsSyncedFurniture(furn.FurnitureId)) return;
        if (IsHosting)
        {
            furn.IsNetworkProxy = false;
            BroadcastFurnitureSpawnState(furn);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestFurniturePlace), furn.FurnitureId, furn.VoxelPos);
        FurniturePlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestFurniturePlace(string furnitureId, Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        FurniturePlaceRequestsReceived++;
        string id = furnitureId ?? string.Empty;
        if (!PlacedHouseItem.CanSpawnSyncedFurniture(MainScene, id, voxelPos))
        {
            RpcId(sender, nameof(ClientFurniturePlaceRejected), voxelPos, id);
            FurniturePlaceRejectionsSent++;
            return;
        }
        var furn = PlacedHouseItem.SpawnSyncedFurniture(MainScene, id, voxelPos, false);
        if (furn == null)
        {
            RpcId(sender, nameof(ClientFurniturePlaceRejected), voxelPos, id);
            FurniturePlaceRejectionsSent++;
            return;
        }
        BroadcastFurnitureSpawnState(furn);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientFurnitureSyncState(Vector3I voxelPos, string furnitureId, bool lightOff, bool musicPlaying)
    {
        if (IsHosting || MainScene == null) return;
        if (ApplyFurnitureNetState(voxelPos, furnitureId ?? string.Empty, lightOff, musicPlaying) != null)
            FurnitureSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientFurniturePlaceRejected(Vector3I voxelPos, string furnitureId)
    {
        if (IsHosting) return;
        FurniturePlaceRejectionsReceived++;
        var furn = FindSyncedFurnitureAt(voxelPos, furnitureId);
        if (furn != null && !furn.IsNetworkProxy)
        {
            furn.QueueFree();
            MainScene?.Player?.GiveItem(furnitureId, 1);
        }
    }

    /// <summary>Client asks the host to destroy a synced furniture piece and spawn its drop.</summary>
    public bool RequestFurnitureRemove(Vector3I voxelPos, string furnitureId)
    {
        if (!SessionActive || IsHosting || string.IsNullOrEmpty(furnitureId)) return false;
        RpcId(1, nameof(ServerRequestFurnitureRemove), voxelPos, furnitureId);
        FurnitureRemoveRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestFurnitureRemove(Vector3I voxelPos, string furnitureId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        FurnitureRemoveRequestsReceived++;
        var furn = FindSyncedFurnitureAt(voxelPos, furnitureId);
        if (furn == null || furn.IsNetworkProxy || !PlacedHouseItem.IsSyncedFurniture(furn.FurnitureId))
        {
            RpcId(sender, nameof(ClientFurnitureRemoveRejected), voxelPos, furnitureId ?? string.Empty);
            FurnitureRemoveRejectionsSent++;
            return;
        }
        bool removed = furn.ModelCells != Vector2I.Zero ? furn.TakeFloorModel(MainScene)
            : furn.IsBanner ? furn.TakeBanner(MainScene)
            : furn.TakeSmallDecor(MainScene);
        if (!removed)
        {
            RpcId(sender, nameof(ClientFurnitureRemoveRejected), voxelPos, furnitureId);
            FurnitureRemoveRejectionsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientFurnitureRemoveRejected(Vector3I voxelPos, string furnitureId)
    {
        if (IsHosting) return;
        FurnitureRemoveRejectionsReceived++;
    }

    public void NotifyHostFurnitureRemoved(Vector3I voxelPos, string furnitureId)
    {
        if (!IsHosting || string.IsNullOrEmpty(furnitureId) || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRemoveFurniture), voxelPos, furnitureId);
        FurnitureRemovePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveFurniture(Vector3I voxelPos, string furnitureId)
    {
        if (IsHosting || MainScene == null) return;
        FurnitureRemovePacketsReceived++;
        var furn = FindSyncedFurnitureAt(voxelPos, furnitureId);
        if (furn != null) furn.QueueFree();
    }

    private void SendFurnitureSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        var payload = new FurnitureSnapshotPayload();
        foreach (var furn in EnumerateGeneralFurniture(skipSwitchable: true, skipProxies: true))
            payload.Furniture.Add(new FurnitureNetState
            {
                X = furn.VoxelPos.X,
                Y = furn.VoxelPos.Y,
                Z = furn.VoxelPos.Z,
                FurnitureId = furn.FurnitureId,
                LightOff = furn.LightOff,
                MusicPlaying = furn.MusicPlaying,
                DisplayContent = BuildDisplayContentNetState(furn),
            });
        RpcId(peerId, nameof(ClientFurnitureSnapshot), JsonSerializer.Serialize(payload));
        FurnitureSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientFurnitureSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        FurnitureSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<FurnitureSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        FurnitureSnapshotPacketsReceived++;
        var keep = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in snapshot.Furniture)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.FurnitureId) ||
                state.FurnitureId.Length > 128 ||
                !PlacedHouseItem.IsSyncedFurniture(state.FurnitureId)) continue;
            var pos = new Vector3I(state.X, state.Y, state.Z);
            keep.Add($"{pos.X},{pos.Y},{pos.Z}|{state.FurnitureId}");
            var furn = ApplyFurnitureNetState(pos, state.FurnitureId, state.LightOff, state.MusicPlaying);
            if (furn != null)
                ApplyDisplayContentNetState(furn, state.DisplayContent);
        }
        // Switchable fixtures are authoritative through ClientFixtureSnapshot; generic
        // furniture and banners use this snapshot and remove host-absent stale nodes.
        foreach (var old in EnumerateGeneralFurniture(skipSwitchable: true, skipProxies: false))
        {
            string key = $"{old.VoxelPos.X},{old.VoxelPos.Y},{old.VoxelPos.Z}|{old.FurnitureId}";
            if (keep.Contains(key)) continue;
            old.QueueFree();
            FurnitureSnapshotRemovals++;
        }
    }

    // ── Host-authoritative single/multi-slot display furniture content ──

    private DisplayContentNetState? BuildDisplayContentNetState(PlacedHouseItem furn)
    {
        if (furn == null || !GodotObject.IsInstanceValid(furn)) return null;
        if (!(furn.IsDisplayFurniture || furn.IsMultiSlotDisplayFurniture)) return null;
        var state = new DisplayContentNetState
        {
            X = furn.VoxelPos.X,
            Y = furn.VoxelPos.Y,
            Z = furn.VoxelPos.Z,
            FurnitureId = furn.FurnitureId,
            DisplayDollPose = furn.DisplayDollPose,
        };
        if (furn.IsDisplayFurniture)
        {
            state.DisplayItemId = furn.HasDisplayContent ? furn.DisplayContentItemId : string.Empty;
            state.DisplayItemPrefix = furn.DisplayContentPrefixId;
            return state;
        }
        var slots = new List<DisplayStoredSlotNetState>();
        for (int slot = 0; slot < furn.MultiSlotCount; slot++)
        {
            string itemId = furn.MultiSlotItemId(slot);
            if (string.IsNullOrEmpty(itemId)) continue;
            slots.Add(new DisplayStoredSlotNetState
            {
                Slot = slot,
                ItemId = itemId,
                Prefix = furn.MultiSlotPrefixId(slot),
                Amount = furn.MultiSlotAmount(slot),
            });
        }
        state.Slots = slots;
        return state;
    }

    private static void ApplyDisplayContentNetState(PlacedHouseItem furn, DisplayContentNetState? state)
    {
        if (furn.IsDisplayFurniture)
        {
            string? itemId = state?.DisplayItemId;
            int prefix = Math.Clamp(state?.DisplayItemPrefix ?? 0, 0, 255);
            if (!string.IsNullOrEmpty(itemId) && (itemId.Length > 128 || !ItemRegistry.Exists(itemId)))
                itemId = null;
            furn.RestoreDisplayContent(itemId, prefix);
            return;
        }
        if (!furn.IsMultiSlotDisplayFurniture) return;
        furn.ClearMultiSlotContent();
        if (state?.Slots != null)
        {
            int guard = 0;
            foreach (var slot in state.Slots)
            {
                if (slot == null || guard++ >= 64) break;
                if (string.IsNullOrWhiteSpace(slot.ItemId) || slot.ItemId.Length > 128) continue;
                if (slot.Slot < 0 || slot.Slot >= furn.MultiSlotCount) continue;
                furn.RestoreMultiSlotItem(slot.Slot, slot.ItemId,
                    Math.Clamp(slot.Amount, 1, 999), Math.Clamp(slot.Prefix, 0, 255));
            }
        }
        if (furn.IsDisplayDollFurniture)
            furn.RestoreDisplayDollPose(Math.Clamp(state?.DisplayDollPose ?? 0, 0, 8));
        furn.RefreshDisplayVisual();
    }

    public bool RequestDisplayContentPlace(PlacedHouseItem furn, int slot, string itemId, int prefixId)
    {
        if (!SessionActive || IsHosting || furn == null || !GodotObject.IsInstanceValid(furn) ||
            string.IsNullOrEmpty(itemId)) return false;
        RpcId(1, nameof(ServerRequestDisplayContentPlace), furn.VoxelPos, furn.FurnitureId, slot, itemId, prefixId);
        DisplayContentPlaceRequestsSent++;
        return true;
    }

    public bool RequestDisplayContentClear(PlacedHouseItem furn)
    {
        if (!SessionActive || IsHosting || furn == null || !GodotObject.IsInstanceValid(furn)) return false;
        RpcId(1, nameof(ServerRequestDisplayContentClear), furn.VoxelPos, furn.FurnitureId);
        DisplayContentClearRequestsSent++;
        return true;
    }

    public bool RequestDisplayDollPose(PlacedHouseItem furn)
    {
        if (!SessionActive || IsHosting || furn == null || !GodotObject.IsInstanceValid(furn) ||
            !furn.IsDisplayDollFurniture) return false;
        RpcId(1, nameof(ServerRequestDisplayDollPose), furn.VoxelPos, furn.FurnitureId);
        DisplayPoseRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDisplayDollPose(Vector3I voxelPos, string furnitureId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DisplayPoseRequestsReceived++;
        var furn = FindSyncedFurnitureAt(voxelPos, furnitureId);
        if (furn != null && !furn.IsNetworkProxy && furn.IsDisplayDollFurniture)
            furn.ChangeDisplayDollPose();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDisplayContentPlace(Vector3I voxelPos, string furnitureId, int slot, string itemId, int prefixId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DisplayContentPlaceRequestsReceived++;
        string id = itemId ?? string.Empty;
        bool ok = false;
        var furn = FindSyncedFurnitureAt(voxelPos, furnitureId);
        if (furn != null && !furn.IsNetworkProxy &&
            (furn.IsDisplayFurniture || furn.IsMultiSlotDisplayFurniture) &&
            !string.IsNullOrEmpty(id) && id.Length <= 128 &&
            ItemRegistry.Exists(id) && prefixId >= 0 && prefixId <= 255)
        {
            if (furn.IsDisplayFurniture)
            {
                if (DisplayFurnitureRules.Fits(furn.FurnitureId, new ItemStack(id, 1, prefixId)))
                {
                    bool oldDropped = !furn.HasDisplayContent ||
                        furn.DropDisplayContent(MainScene, null, notify: false);
                    if (oldDropped)
                    {
                        furn.RestoreDisplayContent(id, prefixId);
                        furn.NotifyHostDisplayContentChanged();
                        ok = true;
                    }
                }
            }
            else
            {
                ok = furn.TryHostPlaceDisplayItem(slot, id, prefixId, out _);
            }
        }
        if (!ok)
        {
            RpcId(sender, nameof(ClientDisplayContentRejected), voxelPos,
                furnitureId ?? string.Empty, id, prefixId, true);
            DisplayContentRejectionsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDisplayContentClear(Vector3I voxelPos, string furnitureId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        DisplayContentClearRequestsReceived++;
        var furn = FindSyncedFurnitureAt(voxelPos, furnitureId);
        bool ok = false;
        if (furn != null && !furn.IsNetworkProxy)
        {
            if (furn.IsDisplayFurniture)
            {
                if (!furn.HasDisplayContent)
                {
                    furn.NotifyHostDisplayContentChanged();
                    ok = true;
                }
                else ok = furn.DropDisplayContent(MainScene);
            }
            else if (furn.IsMultiSlotDisplayFurniture)
            {
                if (!furn.HasMultiSlotDisplayContent)
                {
                    furn.NotifyHostDisplayContentChanged();
                    ok = true;
                }
                else ok = furn.HostDropAllMultiSlotContent();
            }
        }
        if (!ok)
        {
            RpcId(sender, nameof(ClientDisplayContentRejected), voxelPos,
                furnitureId ?? string.Empty, string.Empty, 0, false);
            DisplayContentRejectionsSent++;
        }
    }

    public void NotifyHostDisplayContentChanged(PlacedHouseItem furn)
    {
        if (!IsHosting || MainScene == null || furn == null || !GodotObject.IsInstanceValid(furn) ||
            furn.IsQueuedForDeletion() ||
            !(furn.IsDisplayFurniture || furn.IsMultiSlotDisplayFurniture) ||
            ConnectedPeers.Count <= 1) return;
        var state = BuildDisplayContentNetState(furn);
        if (state == null) return;
        Rpc(nameof(ClientDisplayContentState), JsonSerializer.Serialize(state));
        DisplayContentStatePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDisplayContentState(string payload)
    {
        if (IsHosting || MainScene == null) return;
        DisplayContentNetState? state;
        try { state = JsonSerializer.Deserialize<DisplayContentNetState>(payload); }
        catch (JsonException) { return; }
        if (state == null) return;
        DisplayContentStatePacketsReceived++;
        var pos = new Vector3I(state.X, state.Y, state.Z);
        var furn = FindSyncedFurnitureAt(pos, state.FurnitureId);
        if (furn == null) return;
        ApplyDisplayContentNetState(furn, state);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDisplayContentRejected(Vector3I voxelPos, string furnitureId, string itemId, int prefixId, bool refundItem)
    {
        if (IsHosting) return;
        DisplayContentRejectionsReceived++;
        if (refundItem && !string.IsNullOrEmpty(itemId) && MainScene?.Player != null)
            MainScene.Player.Inventory.AddItem(itemId, 1, Math.Clamp(prefixId, 0, 255));
    }

    // ── Host-authoritative fishing crate open/placement/removal sync ───

    /// <summary>Client asks the host to roll vanilla OpenFishingCrate loot for its crate slot.</summary>
    public bool RequestCrateOpen(int inventoryIndex, string crateItemId)
    {
        if (!SessionActive || IsHosting || !FishingCrateLoot.IsFishingCrate(crateItemId)) return false;
        RpcId(1, nameof(ServerRequestCrateOpen), inventoryIndex, crateItemId);
        CrateOpenRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestCrateOpen(int inventoryIndex, string crateItemId)
    {
        if (!IsHosting || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        CrateOpenRequestsReceived++;
        // Host rolls the authoritative loot; the client only removes its crate item after
        // receiving this reply, preventing local client rolls/duplication.
        var drops = MainScene?.Player != null
            ? FishingCrateLoot.Open(crateItemId, MainScene.Player.NextCrateRoll)
            : FishingCrateLoot.Open(crateItemId, FishingCrateLoot.DefaultNext);
        CrateLootRollsOnHost++;
        RpcId(sender, nameof(ClientReceiveCrateLoot), inventoryIndex, crateItemId,
            FishingCrateLoot.EncodeDrops(drops));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientReceiveCrateLoot(int inventoryIndex, string crateItemId, string lootPayload)
    {
        if (IsHosting || MainScene?.Player == null) return;
        var drops = FishingCrateLoot.DecodeDrops(lootPayload);
        if (!MainScene.Player.ApplyRemoteCrateOpen(inventoryIndex, crateItemId, drops)) return;
        CrateLootReceived++;
        if (drops.Count > 0) LastCrateLootItemId = drops[0].ItemId;
        GD.Print($"[Multiplayer] Received crate loot for {crateItemId} ({drops.Count} stacks)");
    }

    /// <summary>Broadcast a crate placed locally (host) or request host placement (client).</summary>
    public void NotifyCratePlaced(Vector3I voxelPos, string crateItemId)
    {
        if (!SessionActive || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        if (IsHosting)
        {
            BroadcastCrateSpawn(voxelPos, crateItemId);
        }
        else
        {
            RpcId(1, nameof(ServerRequestCratePlace), voxelPos, crateItemId);
            CratePlaceRequestsSent++;
        }
    }

    private void BroadcastCrateSpawn(Vector3I voxelPos, string crateItemId)
    {
        if (!IsHosting || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientSpawnCrate), voxelPos, crateItemId);
        CrateSpawnPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestCratePlace(Vector3I voxelPos, string crateItemId)
    {
        if (!IsHosting || MainScene == null || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        CratePlaceRequestsReceived++;
        if (PlacedHouseItem.CrateAt(MainScene, voxelPos) != null) return;
        if (!PlacedHouseItem.CanPlaceCrate(MainScene, voxelPos) ||
            PlacedHouseItem.SpawnCrateNode(MainScene, voxelPos, crateItemId) == null)
        {
            RpcId(sender, nameof(ClientRejectCratePlace), voxelPos, crateItemId);
            CratePlaceRejectionsSent++;
            return;
        }
        BroadcastCrateSpawn(voxelPos, crateItemId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnCrate(Vector3I voxelPos, string crateItemId)
    {
        if (IsHosting || MainScene == null || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        CrateSpawnPacketsReceived++;
        if (PlacedHouseItem.CrateAt(MainScene, voxelPos) != null) return;
        PlacedHouseItem.SpawnCrateNode(MainScene, voxelPos, crateItemId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRejectCratePlace(Vector3I voxelPos, string crateItemId)
    {
        if (IsHosting || MainScene == null) return;
        CratePlaceRejectionsReceived++;
        var crate = PlacedHouseItem.CrateAt(MainScene, voxelPos);
        if (crate != null && crate.FurnitureId == crateItemId)
            crate.RemoveFromNetwork();
        MainScene.Player?.ReturnCrateToInventory(crateItemId);
    }

    /// <summary>Host broadcasts authoritative crate removal (including chain removals).</summary>
    public void NotifyHostCrateRemoved(Vector3I voxelPos)
    {
        if (!IsHosting) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRemoveCrate), voxelPos);
        CrateRemovePacketsSent++;
    }

    /// <summary>Client optimistically removes its local crate and asks the host to destroy it.</summary>
    public void RequestCrateRemove(Vector3I voxelPos)
    {
        if (!SessionActive || IsHosting) return;
        RpcId(1, nameof(ServerRequestCrateRemove), voxelPos);
        CrateRemoveRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestCrateRemove(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        CrateRemoveRequestsReceived++;
        var crate = PlacedHouseItem.CrateAt(MainScene, voxelPos);
        if (crate == null || crate.IsQueuedForDeletion()) return;
        // Host destroys the authoritative crate and its stacked chain, spawning one
        // tracked drop per crate (broadcast through ClientRemoveCrate + ClientSpawnDrop).
        crate.TakeCrate(MainScene);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveCrate(Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        CrateRemovePacketsReceived++;
        PlacedHouseItem.CrateAt(MainScene, voxelPos)?.RemoveFromNetwork();
    }

    // ── Vanilla pots (TileID 28): host-authoritative CheckPot loot rolls ──

    /// <summary>Host broadcasts a shattered worldgen pot so clients drop their mirror.</summary>
    public void NotifyHostPotRemoved(Vector3I voxelPos)
    {
        if (!IsHosting) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRemovePot), voxelPos);
    }

    /// <summary>Client optimistically removes its local pot and asks the host to shatter it.</summary>
    public void RequestPotRemove(Vector3I voxelPos)
    {
        if (!SessionActive || IsHosting) return;
        RpcId(1, nameof(ServerRequestPotRemove), voxelPos);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPotRemove(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        var pot = PlacedHouseItem.PotAt(MainScene, voxelPos);
        if (pot == null || pot.IsQueuedForDeletion()) return;
        // Host shatters the authoritative pot, rolling SpawnThingsFromPot loot once.
        pot.TakePot(MainScene);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemovePot(Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        PlacedHouseItem.PotAt(MainScene, voxelPos)?.RemoveFromNetwork();
    }

    internal BannerProgress RemoteBanners { get; } = new();
    // Reliable, ordered responses. Only an unconsumed part of a real grant may become a drop.
    private readonly Dictionary<long, Queue<(string Item, int Amount)>> _bannerGrants = new();
    internal ItemStack BannerPreview { get; private set; } = ItemStack.Empty;

    internal void RequestBanners(string item, int amount)
    {
        if (!IsClient) return;
        if (BannerPreview.ItemId != item) BannerPreview = new ItemStack(item, amount);
        else BannerPreview.Amount += amount;
        RpcId(1, nameof(ServerClaimBanner), item, amount);
    }

    internal string? BannerAttacker { get; private set; }
    internal Vector3? BannerAttackPosition { get; private set; }

    internal void SyncBanner(string item, int count, int pending, string killer, bool milestone)
    {
        if (IsHosting && ConnectedPeers.Count > 1)
            Rpc(nameof(ClientBannerState), item, count, pending, killer, milestone);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientResetBanners()
    {
        if (!IsClient || MainScene == null) return;
        RemoteBanners.Clear();
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientBannerState(string item, int count, int pending, string killer, bool milestone)
    {
        if (IsClient) MainScene?.Player.SetBannerState(item, count, pending, killer, milestone);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerClaimBanner(string item, int requested)
    {
        long sender = Multiplayer.GetRemoteSenderId();
        if (!IsHosting || MainScene == null || sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        int granted = MainScene.Player.TakeBanners(item, requested);
        if (granted > 0)
        {
            if (!_bannerGrants.TryGetValue(sender, out var grants)) _bannerGrants[sender] = grants = new();
            grants.Enqueue((item, granted));
        }
        RpcId(sender, nameof(ClientReceiveBanners), item, granted, requested);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientReceiveBanners(string item, int amount, int requested)
    {
        if (!IsClient || MainScene == null) return;
        if (BannerPreview.ItemId == item && requested > 0) BannerPreview.Amount -= requested;
        if (amount <= 0) return;
        int overflow = MainScene.Player.ReceiveBanners(item, amount);
        RpcId(1, nameof(ServerBannerOverflow), overflow);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerBannerOverflow(int overflow)
    {
        long sender = Multiplayer.GetRemoteSenderId();
        if (!IsHosting || !_bannerGrants.TryGetValue(sender, out var queue) ||
            !queue.TryDequeue(out var grant) || overflow <= 0 || overflow > grant.Amount ||
            !_remotes.TryGetValue(sender, out var avatar)) return;
        MainScene?.SpawnManager.SpawnDroppedItem(grant.Item, overflow, avatar.TargetPosition);
    }

}
