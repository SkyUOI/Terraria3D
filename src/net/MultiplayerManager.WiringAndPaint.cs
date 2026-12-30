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
    // ── Host-authoritative background wall placement / removal sync ───

    private sealed class WallNetState
    {
        public string WallId { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Nx { get; set; }
        public int Ny { get; set; }
        public int Nz { get; set; }
        public int Variant { get; set; }
    }

    private sealed class WallSnapshotPayload
    {
        public List<WallNetState> Walls { get; set; } = new();
    }

    private static WallNetState CaptureWallState(Vector3I solid, Vector3I normal, string wallId, int variant) => new()
    {
        WallId = wallId,
        X = solid.X,
        Y = solid.Y,
        Z = solid.Z,
        Nx = normal.X,
        Ny = normal.Y,
        Nz = normal.Z,
        Variant = variant,
    };

    private static string SerializeWallState(Vector3I solid, Vector3I normal, string wallId, int variant) =>
        JsonSerializer.Serialize(CaptureWallState(solid, normal, wallId, variant));

    private static bool IsValidWallState(WallNetState? state) =>
        state != null && WallCatalog.IsKnownWall(state.WallId) &&
        WallSystem.IsUnitAxis(new Vector3I(state.Nx, state.Ny, state.Nz)) &&
        state.Variant >= 0 && state.Variant <= 2;

    private static bool TryDeserializeWallState(string? payload, out WallNetState? state)
    {
        state = null;
        if (string.IsNullOrEmpty(payload)) return false;
        try { state = JsonSerializer.Deserialize<WallNetState>(payload); }
        catch (JsonException) { return false; }
        return IsValidWallState(state);
    }

    private void BroadcastWallState(Vector3I solid, Vector3I normal, string wallId, int variant)
    {
        if (!IsHosting || MainScene?.Walls == null) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientWallSyncState), SerializeWallState(solid, normal, wallId, variant));
        WallSpawnPacketsSent++;
    }

    /// <summary>Host broadcasts, or client requests host validation for a locally placed wall.</summary>
    public void NotifyWallPlaced(Vector3I solid, Vector3I normal, string wallId)
    {
        if (!SessionActive || !WallCatalog.IsWallItem(wallId) || !WallSystem.IsUnitAxis(normal)) return;
        if (IsHosting)
        {
            if (MainScene?.Walls == null || !MainScene.Walls.HasWall(solid, normal)) return;
            string actual = MainScene.Walls.GetWallId(solid, normal);
            if (string.IsNullOrEmpty(actual)) return;
            _clientWallBreakAuthorized.Remove((solid, normal));
            BroadcastWallState(solid, normal, actual, MainScene.Walls.GetWallStoredVariant(solid, normal));
            return;
        }
        if (!IsClient) return;
        int localVariant = MainScene?.Walls?.GetWallStoredVariant(solid, normal) ?? 0;
        if (localVariant < 0 || localVariant > 2) localVariant = 0;
        RpcId(1, nameof(ServerRequestWallPlace), solid, normal, wallId, localVariant);
        WallPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWallPlace(Vector3I solid, Vector3I normal, string wallId, int variant)
    {
        if (!IsHosting || MainScene?.Walls == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WallPlaceRequestsReceived++;
        bool valid = WallCatalog.IsWallItem(wallId) && WallSystem.IsUnitAxis(normal) &&
            !MainScene.Walls.HasWall(solid, normal) && MainScene.Walls.HasSolidBacking(solid, normal);
        if (!valid || !MainScene.Walls.PlaceWallWithVariant(solid, normal, wallId, variant))
        {
            RpcId(sender, nameof(ClientWallPlaceRejected), solid, normal, wallId);
            WallPlaceRejectionsSent++;
            return;
        }
        _clientWallBreakAuthorized.Remove((solid, normal));
        BroadcastWallState(solid, normal, wallId, MainScene.Walls.GetWallStoredVariant(solid, normal));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallSyncState(string payload)
    {
        if (IsHosting || MainScene?.Walls == null) return;
        if (!TryDeserializeWallState(payload, out var state) || state == null) return;
        var solid = new Vector3I(state.X, state.Y, state.Z);
        var normal = new Vector3I(state.Nx, state.Ny, state.Nz);
        var walls = MainScene.Walls;
        if (walls.HasWall(solid, normal))
        {
            if (walls.GetWallId(solid, normal) == state.WallId)
            {
                walls.SetWallStoredVariant(solid, normal, state.Variant);
            }
            else
            {
                walls.RemoveWall(solid, normal);
                if (!walls.PlaceWallWithVariant(solid, normal, state.WallId, state.Variant)) return;
            }
        }
        else if (!walls.PlaceWallWithVariant(solid, normal, state.WallId, state.Variant))
        {
            return;
        }
        WallSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallPlaceRejected(Vector3I solid, Vector3I normal, string wallId)
    {
        if (IsHosting || MainScene?.Walls == null) return;
        WallPlaceRejectionsReceived++;
        if (MainScene.Walls.HasWall(solid, normal) && MainScene.Walls.GetWallId(solid, normal) == wallId)
        {
            MainScene.Walls.RemoveWall(solid, normal);
            MainScene.Player?.GiveItem(wallId, 1);
        }
    }

    private void SendWallSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene?.Walls == null) return;
        var payload = new WallSnapshotPayload();
        foreach (var (solid, normal, wallId, variant) in MainScene.Walls.ExportWallsWithVariant())
            payload.Walls.Add(CaptureWallState(solid, normal, wallId, variant));
        RpcId(peerId, nameof(ClientWallSnapshot), JsonSerializer.Serialize(payload));
        WallSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallSnapshot(string payload)
    {
        if (IsHosting || MainScene?.Walls == null) return;
        WallSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<WallSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        WallSnapshotPacketsReceived++;
        MainScene.Walls.ClearWalls();
        foreach (var state in snapshot.Walls)
        {
            if (!IsValidWallState(state)) continue;
            if (MainScene.Walls.PlaceWallWithVariant(new Vector3I(state!.X, state.Y, state.Z),
                    new Vector3I(state.Nx, state.Ny, state.Nz), state.WallId, state.Variant))
                WallSpawnPacketsReceived++;
        }
    }

    /// <summary>Host broadcasts a wall removal it performed locally or accepted from a client.</summary>
    public void NotifyHostWallRemoved(Vector3I solid, Vector3I normal)
    {
        if (!IsHosting || MainScene?.Walls == null || !WallSystem.IsUnitAxis(normal)) return;
        _clientWallBreakAuthorized.Remove((solid, normal));
        if (ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientRemoveWall), solid, normal);
        WallRemovePacketsSent++;
    }

    /// <summary>Client asks the host to remove an authoritative wall face.</summary>
    public bool RequestWallRemove(Vector3I solid, Vector3I normal)
    {
        if (!IsClient || !WallSystem.IsUnitAxis(normal)) return false;
        RpcId(1, nameof(ServerRequestWallRemove), solid, normal);
        WallRemoveRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWallRemove(Vector3I solid, Vector3I normal)
    {
        if (!IsHosting || MainScene?.Walls == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WallRemoveRequestsReceived++;
        string wallId = MainScene.Walls.HasWall(solid, normal)
            ? MainScene.Walls.GetWallId(solid, normal) : string.Empty;
        bool authorized = _clientWallBreakAuthorized.TryGetValue((solid, normal), out string? authorizedId) &&
            authorizedId == wallId;
        if (!WallSystem.IsUnitAxis(normal) || !MainScene.Walls.HasWall(solid, normal) ||
            !MainScene.Walls.CanPlayerSmashWall(solid, normal) || !authorized ||
            !CanHostBreakWallType(MainScene.Walls, wallId))
        {
            _clientWallBreakAuthorized.Remove((solid, normal));
            RpcId(sender, nameof(ClientWallRemoveRejected), solid, normal);
            WallRemoveRejectionsSent++;
            return;
        }
        MainScene.Walls.RemoveWallAndDrop(solid, normal);
        NotifyHostWallRemoved(solid, normal);
    }

    private static bool CanHostBreakWallType(WallSystem walls, string? wallId)
    {
        if (string.IsNullOrEmpty(wallId) || !WallCatalog.TryGetWallId(wallId, out int wallType)) return false;
        if (wallType == 87 && walls.MainScene is Main golemMain && !golemMain.IsBossDefeated("Golem"))
            return false;
        if (WallSystem.IsDungeonWallType(wallType) &&
            walls.MainScene is Main skeletonMain && !skeletonMain.IsBossDefeated("Skeletron"))
            return false;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveWall(Vector3I solid, Vector3I normal)
    {
        if (IsHosting || MainScene?.Walls == null) return;
        WallRemovePacketsReceived++;
        MainScene.Walls.RemoveWall(solid, normal);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWallRemoveRejected(Vector3I solid, Vector3I normal)
    {
        if (IsHosting) return;
        WallRemoveRejectionsReceived++;
    }

    // ── Host-authoritative block/wall paint + coating sync ─────────────

    private sealed class PaintBlockNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Color { get; set; }
        public int Coating { get; set; }
    }

    private sealed class PaintWallNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Nx { get; set; }
        public int Ny { get; set; }
        public int Nz { get; set; }
        public int Color { get; set; }
        public int Coating { get; set; }
    }

    private sealed class PaintSnapshotPayload
    {
        public List<PaintBlockNetState> Blocks { get; set; } = new();
        public List<PaintWallNetState> Walls { get; set; } = new();
    }

    private static bool IsValidPaintState(int color, int coating) =>
        color >= 0 && color <= 30 && coating >= 0 && coating <= 2;

    private static bool TryValidatePaintChange(PaintCellData before, int color, int coating, string? paintItemId)
    {
        if (!IsValidPaintState(color, coating)) return false;
        var after = new PaintCellData(color, coating);
        if (after == before) return false;
        if (string.IsNullOrEmpty(paintItemId))
            return color == 0 && coating == 0;
        if (!WorldPaint.TryGetPaintForItem(paintItemId, out int itemColor, out int itemCoating)) return false;
        PaintCellData expected = before;
        if (itemColor != 0) expected = expected with { Color = itemColor };
        if (itemCoating != 0) expected = expected with { Coating = itemCoating };
        return expected == after;
    }

    private void BroadcastPaintBlockState(Vector3I cell, PaintCellData data)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientPaintBlockState), cell, data.Color, data.Coating);
        PaintBlockStatePacketsSent++;
    }

    private void BroadcastPaintWallState(Vector3I solid, Vector3I normal, PaintCellData data)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientPaintWallState), solid, normal, data.Color, data.Coating);
        PaintWallStatePacketsSent++;
    }

    /// <summary>Host broadcasts its authoritative changed paint state (including clears).</summary>
    public void NotifyHostPaintBlockChanged(Vector3I cell)
    {
        if (!IsHosting || MainScene == null) return;
        BroadcastPaintBlockState(cell, WorldPaint.GetBlock(MainScene, cell));
    }

    public void NotifyHostPaintWallChanged(Vector3I solid, Vector3I normal)
    {
        if (!IsHosting || MainScene == null) return;
        BroadcastPaintWallState(solid, normal, WorldPaint.GetWall(MainScene, solid, normal));
    }

    /// <summary>Client submits an optimistic block paint/coating or scraper clear to the host.</summary>
    public bool RequestPaintBlockChange(Vector3I cell, int color, int coating, string paintItemId)
    {
        if (!IsClient) return false;
        RpcId(1, nameof(ServerRequestPaintBlock), cell, color, coating, paintItemId ?? string.Empty);
        PaintBlockRequestsSent++;
        return true;
    }

    public bool RequestPaintWallChange(Vector3I solid, Vector3I normal, int color, int coating, string paintItemId)
    {
        if (!IsClient || !WallSystem.IsUnitAxis(normal)) return false;
        RpcId(1, nameof(ServerRequestPaintWall), solid, normal, color, coating, paintItemId ?? string.Empty);
        PaintWallRequestsSent++;
        return true;
    }

    private void RejectPaintBlock(long sender, Vector3I cell, PaintCellData current, string? paintItemId)
    {
        string refund = WorldPaint.IsPaintOrCoating(paintItemId) ? paintItemId! : string.Empty;
        RpcId(sender, nameof(ClientPaintBlockRejected), cell, current.Color, current.Coating, refund);
        PaintBlockRejectionsSent++;
    }

    private void RejectPaintWall(long sender, Vector3I solid, Vector3I normal, PaintCellData current, string? paintItemId)
    {
        string refund = WorldPaint.IsPaintOrCoating(paintItemId) ? paintItemId! : string.Empty;
        RpcId(sender, nameof(ClientPaintWallRejected), solid, normal, current.Color, current.Coating, refund);
        PaintWallRejectionsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPaintBlock(Vector3I cell, int color, int coating, string paintItemId)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        PaintBlockRequestsReceived++;
        PaintCellData before = WorldPaint.GetBlock(MainScene, cell);
        string item = paintItemId ?? string.Empty;
        bool valid = MainScene.GetVoxelModel(cell) != 0 &&
            TryValidatePaintChange(before, color, coating, item);
        if (!valid)
        {
            RejectPaintBlock(sender, cell, before, item);
            return;
        }
        var updated = new PaintCellData(color, coating);
        WorldPaint.SetBlock(MainScene, cell, updated);
        BroadcastPaintBlockState(cell, updated);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPaintWall(Vector3I solid, Vector3I normal, int color, int coating, string paintItemId)
    {
        if (!IsHosting || MainScene?.Walls == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        PaintWallRequestsReceived++;
        PaintCellData before = WorldPaint.GetWall(MainScene, solid, normal);
        string item = paintItemId ?? string.Empty;
        bool valid = WallSystem.IsUnitAxis(normal) && MainScene.Walls.HasWall(solid, normal) &&
            TryValidatePaintChange(before, color, coating, item);
        if (!valid)
        {
            RejectPaintWall(sender, solid, normal, before, item);
            return;
        }
        var updated = new PaintCellData(color, coating);
        WorldPaint.SetWall(MainScene, solid, normal, updated);
        BroadcastPaintWallState(solid, normal, updated);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPaintBlockState(Vector3I cell, int color, int coating)
    {
        if (IsHosting || MainScene == null) return;
        if (!IsValidPaintState(color, coating)) return;
        var data = new PaintCellData(color, coating);
        if (WorldPaint.GetBlock(MainScene, cell) != data)
            WorldPaint.SetBlock(MainScene, cell, data, replicate: false);
        PaintBlockStatePacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPaintWallState(Vector3I solid, Vector3I normal, int color, int coating)
    {
        if (IsHosting || MainScene == null) return;
        if (!WallSystem.IsUnitAxis(normal) || !IsValidPaintState(color, coating)) return;
        var data = new PaintCellData(color, coating);
        if (WorldPaint.GetWall(MainScene, solid, normal) != data)
            WorldPaint.SetWall(MainScene, solid, normal, data);
        PaintWallStatePacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPaintBlockRejected(Vector3I cell, int color, int coating, string refundItemId)
    {
        if (IsHosting || MainScene == null) return;
        PaintBlockRejectionsReceived++;
        if (!IsValidPaintState(color, coating)) return;
        var data = new PaintCellData(color, coating);
        if (WorldPaint.GetBlock(MainScene, cell) != data)
            WorldPaint.SetBlock(MainScene, cell, data, replicate: false);
        if (!string.IsNullOrEmpty(refundItemId) && WorldPaint.IsPaintOrCoating(refundItemId))
            MainScene.Player?.GiveItem(refundItemId, 1);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPaintWallRejected(Vector3I solid, Vector3I normal, int color, int coating, string refundItemId)
    {
        if (IsHosting || MainScene == null) return;
        PaintWallRejectionsReceived++;
        if (!WallSystem.IsUnitAxis(normal) || !IsValidPaintState(color, coating)) return;
        var data = new PaintCellData(color, coating);
        if (WorldPaint.GetWall(MainScene, solid, normal) != data)
            WorldPaint.SetWall(MainScene, solid, normal, data);
        if (!string.IsNullOrEmpty(refundItemId) && WorldPaint.IsPaintOrCoating(refundItemId))
            MainScene.Player?.GiveItem(refundItemId, 1);
    }

    private void SendPaintSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var payload = new PaintSnapshotPayload();
        foreach (var (cell, data) in WorldPaint.EnumerateBlocks(MainScene))
            payload.Blocks.Add(new PaintBlockNetState
            {
                X = cell.X,
                Y = cell.Y,
                Z = cell.Z,
                Color = data.Color,
                Coating = data.Coating,
            });
        foreach (var (solid, normal, data) in WorldPaint.EnumerateWalls(MainScene))
            payload.Walls.Add(new PaintWallNetState
            {
                X = solid.X,
                Y = solid.Y,
                Z = solid.Z,
                Nx = normal.X,
                Ny = normal.Y,
                Nz = normal.Z,
                Color = data.Color,
                Coating = data.Coating,
            });
        RpcId(peerId, nameof(ClientPaintSnapshot), JsonSerializer.Serialize(payload));
        PaintSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPaintSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        PaintSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<PaintSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        PaintSnapshotPacketsReceived++;
        WorldPaint.ClearAll(MainScene);
        foreach (var state in snapshot.Blocks)
        {
            if (state == null || !IsValidPaintState(state.Color, state.Coating)) continue;
            WorldPaint.SetBlock(MainScene, new Vector3I(state.X, state.Y, state.Z),
                new PaintCellData(state.Color, state.Coating), replicate: false);
        }
        foreach (var state in snapshot.Walls)
        {
            if (state == null || !IsValidPaintState(state.Color, state.Coating)) continue;
            var normal = new Vector3I(state.Nx, state.Ny, state.Nz);
            if (!WallSystem.IsUnitAxis(normal)) continue;
            WorldPaint.SetWall(MainScene, new Vector3I(state.X, state.Y, state.Z), normal,
                new PaintCellData(state.Color, state.Coating));
        }
    }

    // ── Host-authoritative Echo Monolith placement / activation / snapshot sync ──

    private sealed class EchoMonolithNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public bool Active { get; set; }
    }

    private sealed class EchoMonolithSnapshotPayload
    {
        public List<EchoMonolithNetState> Monoliths { get; set; } = new();
    }

    private PlacedHouseItem? FindEchoMonolith(Vector3I voxelPos)
    {
        if (MainScene?.GetTree() == null) return null;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem item && GodotObject.IsInstanceValid(item) && !item.IsQueuedForDeletion() &&
                item.GetParent() == MainScene && item.FurnitureId == "EchoMonolith" &&
                item.VoxelPos == voxelPos)
                return item;
        return null;
    }

    private List<PlacedHouseItem> EnumerateEchoMonoliths()
    {
        var list = new List<PlacedHouseItem>();
        if (MainScene?.GetTree() == null) return list;
        foreach (Node node in MainScene.GetTree().GetNodesInGroup("placed_furniture"))
            if (node is PlacedHouseItem item && GodotObject.IsInstanceValid(item) && !item.IsQueuedForDeletion() &&
                item.GetParent() == MainScene && item.FurnitureId == "EchoMonolith")
                list.Add(item);
        return list;
    }

    private void BroadcastEchoMonolithState(Vector3I voxelPos, bool active)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientEchoMonolithSyncState), voxelPos, active);
        EchoMonolithStatePacketsSent++;
    }

    private void ApplyEchoMonolithState(Vector3I voxelPos, bool active, bool isNetworkProxy)
    {
        if (MainScene == null) return;
        var monolith = FindEchoMonolith(voxelPos);
        if (monolith == null)
        {
            monolith = PlacedHouseItem.SpawnEchoMonolith(MainScene, voxelPos, active, isNetworkProxy);
            if (monolith != null) EchoMonolithSpawnPacketsReceived++;
            return;
        }
        monolith.IsNetworkProxy = isNetworkProxy;
        if (monolith.EchoMonolithActive != active)
            monolith.SetEchoMonolithActive(active);
    }

    /// <summary>Host broadcasts its placement; a client submits the optimistic monolith for validation.</summary>
    public void NotifyEchoMonolithPlaced(PlacedHouseItem monolith)
    {
        if (!SessionActive || monolith == null || !GodotObject.IsInstanceValid(monolith) ||
            monolith.FurnitureId != "EchoMonolith") return;
        if (IsHosting)
        {
            monolith.IsNetworkProxy = false;
            BroadcastEchoMonolithState(monolith.VoxelPos, monolith.EchoMonolithActive);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestEchoMonolithPlace), monolith.VoxelPos);
        EchoMonolithPlaceRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestEchoMonolithPlace(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        EchoMonolithPlaceRequestsReceived++;
        bool valid = FindEchoMonolith(voxelPos) == null &&
            PlacedHouseItem.FloorFits(MainScene, voxelPos, PlacedHouseItem.FloorSize("EchoMonolith"));
        if (!valid || PlacedHouseItem.SpawnEchoMonolith(MainScene, voxelPos, false, false) == null)
        {
            RpcId(sender, nameof(ClientEchoMonolithPlaceRejected), voxelPos);
            EchoMonolithPlaceRejectionsSent++;
            return;
        }
        BroadcastEchoMonolithState(voxelPos, false);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientEchoMonolithSyncState(Vector3I voxelPos, bool active)
    {
        if (IsHosting || MainScene == null) return;
        ApplyEchoMonolithState(voxelPos, active, true);
        EchoMonolithStatePacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientEchoMonolithPlaceRejected(Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        EchoMonolithPlaceRejectionsReceived++;
        var monolith = FindEchoMonolith(voxelPos);
        if (monolith != null && !monolith.IsNetworkProxy)
        {
            monolith.QueueFree();
            MainScene.Player?.GiveItem("EchoMonolith", 1);
            EchoVisibility.Refresh(MainScene);
        }
    }

    public void NotifyHostEchoMonolithChanged(PlacedHouseItem monolith)
    {
        if (!IsHosting || monolith == null || !GodotObject.IsInstanceValid(monolith) ||
            monolith.IsNetworkProxy || monolith.FurnitureId != "EchoMonolith") return;
        BroadcastEchoMonolithState(monolith.VoxelPos, monolith.EchoMonolithActive);
    }

    public bool RequestEchoMonolithState(PlacedHouseItem monolith, bool active)
    {
        if (!IsClient || monolith == null || !GodotObject.IsInstanceValid(monolith) ||
            monolith.FurnitureId != "EchoMonolith") return false;
        RpcId(1, nameof(ServerRequestEchoMonolithState), monolith.VoxelPos, active);
        EchoMonolithStateRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestEchoMonolithState(Vector3I voxelPos, bool active)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        EchoMonolithStateRequestsReceived++;
        var monolith = FindEchoMonolith(voxelPos);
        if (monolith == null)
        {
            RpcId(sender, nameof(ClientEchoMonolithStateRejected), voxelPos);
            EchoMonolithStateRejectionsSent++;
            return;
        }
        if (monolith.EchoMonolithActive != active)
            monolith.SetEchoMonolithActive(active);
        BroadcastEchoMonolithState(voxelPos, monolith.EchoMonolithActive);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientEchoMonolithStateRejected(Vector3I voxelPos)
    {
        if (IsHosting || MainScene == null) return;
        EchoMonolithStateRejectionsReceived++;
        var monolith = FindEchoMonolith(voxelPos);
        if (monolith != null)
            monolith.SetEchoMonolithActive(false);
    }

    public bool RequestEchoMonolithRemove(Vector3I voxelPos)
    {
        if (!IsClient) return false;
        RpcId(1, nameof(ServerRequestEchoMonolithRemove), voxelPos);
        EchoMonolithRemoveRequestsSent++;
        return true;
    }

    public void NotifyHostEchoMonolithRemoved(Vector3I voxelPos)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientEchoMonolithRemoved), voxelPos);
        EchoMonolithRemovePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestEchoMonolithRemove(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        EchoMonolithRemoveRequestsReceived++;
        var monolith = FindEchoMonolith(voxelPos);
        if (monolith == null || monolith.IsNetworkProxy || !monolith.TakeFloorModel(MainScene))
        {
            RpcId(sender, nameof(ClientEchoMonolithRemoveRejected), voxelPos);
            EchoMonolithRemoveRejectionsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientEchoMonolithRemoved(Vector3I voxelPos)
    {
        if (IsHosting) return;
        EchoMonolithRemovePacketsReceived++;
        var monolith = FindEchoMonolith(voxelPos);
        if (monolith == null) return;
        monolith.QueueFree();
        if (MainScene != null) EchoVisibility.Refresh(MainScene);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientEchoMonolithRemoveRejected(Vector3I voxelPos)
    {
        if (IsHosting) return;
        EchoMonolithRemoveRejectionsReceived++;
    }

    private void SendEchoMonolithSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var payload = new EchoMonolithSnapshotPayload();
        foreach (var monolith in EnumerateEchoMonoliths())
        {
            if (monolith.IsNetworkProxy) continue;
            payload.Monoliths.Add(new EchoMonolithNetState
            {
                X = monolith.VoxelPos.X,
                Y = monolith.VoxelPos.Y,
                Z = monolith.VoxelPos.Z,
                Active = monolith.EchoMonolithActive,
            });
        }
        RpcId(peerId, nameof(ClientEchoMonolithSnapshot), JsonSerializer.Serialize(payload));
        EchoMonolithSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientEchoMonolithSnapshot(string payload)
    {
        if (IsHosting || MainScene == null) return;
        EchoMonolithSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<EchoMonolithSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        EchoMonolithSnapshotPacketsReceived++;
        foreach (var old in EnumerateEchoMonoliths())
            old.QueueFree();
        foreach (var state in snapshot.Monoliths)
        {
            if (state == null) continue;
            var voxelPos = new Vector3I(state.X, state.Y, state.Z);
            if (PlacedHouseItem.SpawnEchoMonolith(MainScene, voxelPos, state.Active, true) != null)
                EchoMonolithSpawnPacketsReceived++;
        }
        EchoVisibility.Refresh(MainScene);
    }

    // ── Host-authoritative wiring topology / pulse sync ───────────────

    private sealed class WiringWireNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Color { get; set; }
    }

    private sealed class WiringDeviceNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public string DeviceType { get; set; } = string.Empty;
        public bool State { get; set; }
        public bool Disabled { get; set; }
        public int PulseCount { get; set; }
        public int FireCount { get; set; }
        public int BulbMask { get; set; }
        public float TimerRemainingTicks { get; set; }
        public double CooldownUntilTick { get; set; }
        public int LogicLastOn { get; set; }
        public int LogicLastTotal { get; set; }
        public int FrameX { get; set; }
        public int FrameY { get; set; }
    }

    private sealed class WiringInactiveNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Model { get; set; }
    }

    private sealed class WiringFluidNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Type { get; set; }
        public int Level { get; set; }
    }

    private sealed class WiringDebrisNetState
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int SpawnX { get; set; }
        public int SpawnY { get; set; }
        public int SpawnZ { get; set; }
        public int TileId { get; set; }
        public float XPos { get; set; }
        public float YPos { get; set; }
        public float Velocity { get; set; }
        public float VelocityX { get; set; }
        public int Ticks { get; set; }
        public int LocalAITicks { get; set; }
        public int Frame { get; set; }
        public float Scale { get; set; }
        public float Rotation { get; set; }
        public bool Wet { get; set; }
        public int WetCount { get; set; }
        public int WetFluid { get; set; }
        public bool OnSlope { get; set; }
        public int SlopeX { get; set; }
        public int SlopeY { get; set; }
        public int SlopeZ { get; set; }
        public int SlopeShape { get; set; }
    }

    private sealed class WiringSnapshotPayload
    {
        public List<WiringWireNetState> Wires { get; set; } = new();
        public List<WiringDeviceNetState> Devices { get; set; } = new();
        public List<WiringInactiveNetState> InactiveBlocks { get; set; } = new();
        public List<WiringDebrisNetState> Debris { get; set; } = new();
        public List<WiringFluidNetState> FluidCells { get; set; } = new();
    }

    private static string EncodeWiringCells(IReadOnlyList<Vector3I> cells)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < cells.Count; i++)
        {
            if (i > 0) builder.Append(';');
            builder.Append(cells[i].X).Append(',').Append(cells[i].Y).Append(',').Append(cells[i].Z);
        }
        return builder.ToString();
    }

    private static List<Vector3I> DecodeWiringCells(string? encoded, int maxCells)
    {
        var cells = new List<Vector3I>();
        if (string.IsNullOrWhiteSpace(encoded)) return cells;
        foreach (string item in encoded.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            if (cells.Count >= maxCells) break;
            string[] parts = item.Split(',');
            if (parts.Length != 3) continue;
            if (!int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y) ||
                !int.TryParse(parts[2], out int z)) continue;
            cells.Add(new Vector3I(x, y, z));
        }
        return cells;
    }

    private WiringSnapshotPayload CaptureWiringPayload(bool includeWires)
    {
        var payload = new WiringSnapshotPayload();
        var wiring = MainScene?.Wiring;
        if (wiring == null) return payload;
        if (includeWires)
        {
            foreach (var (pos, color) in wiring.ColoredWirePositions)
            {
                payload.Wires.Add(new WiringWireNetState
                {
                    X = pos.X,
                    Y = pos.Y,
                    Z = pos.Z,
                    Color = color,
                });
            }
        }
        foreach (var dev in wiring.Devices)
        {
            if (string.IsNullOrEmpty(dev.DeviceType)) continue;
            payload.Devices.Add(new WiringDeviceNetState
            {
                X = dev.VoxelPos.X,
                Y = dev.VoxelPos.Y,
                Z = dev.VoxelPos.Z,
                DeviceType = dev.DeviceType,
                State = dev.State,
                Disabled = dev.Disabled,
                PulseCount = dev.PulseCount,
                FireCount = dev.FireCount,
                BulbMask = dev.BulbMask,
                TimerRemainingTicks = dev.TimerRemainingTicks,
                CooldownUntilTick = dev.CooldownUntilTick,
                LogicLastOn = dev.LogicLastOn,
                LogicLastTotal = dev.LogicLastTotal,
                FrameX = dev.FrameX,
                FrameY = dev.FrameY,
            });
        }
        foreach (var (pos, model) in wiring.InactiveBlocks)
        {
            if (model <= 0) continue;
            payload.InactiveBlocks.Add(new WiringInactiveNetState
            {
                X = pos.X,
                Y = pos.Y,
                Z = pos.Z,
                Model = model,
            });
        }
        if (includeWires && MainScene != null)
        {
            var debrisSystem = FallingBlockSystem.Find(MainScene);
            if (debrisSystem != null)
            {
                foreach (var d in debrisSystem.ExportDebrisSnapshots())
                {
                    payload.Debris.Add(new WiringDebrisNetState
                    {
                        X = d.CellX,
                        Y = d.CellY,
                        Z = d.CellZ,
                        SpawnX = d.SpawnX,
                        SpawnY = d.SpawnY,
                        SpawnZ = d.SpawnZ,
                        TileId = d.TileId,
                        XPos = d.X,
                        YPos = d.Y,
                        Velocity = d.Velocity,
                        VelocityX = d.VelocityX,
                        Ticks = d.Ticks,
                        LocalAITicks = d.LocalAITicks,
                        Frame = d.Frame,
                        Scale = d.Scale,
                        Rotation = d.Rotation,
                        Wet = d.Wet,
                        WetCount = d.WetCount,
                        WetFluid = d.WetFluid,
                        OnSlope = d.OnSlope,
                        SlopeX = d.SlopeX,
                        SlopeY = d.SlopeY,
                        SlopeZ = d.SlopeZ,
                        SlopeShape = d.SlopeShape,
                    });
                }
            }
        }
        if (MainScene?.FluidSystem != null)
        {
            foreach (var (cell, type, level) in MainScene.FluidSystem.ExportSimulationCells())
            {
                if (level <= 0 || type <= 0) continue;
                payload.FluidCells.Add(new WiringFluidNetState
                {
                    X = cell.X,
                    Y = cell.Y,
                    Z = cell.Z,
                    Type = type,
                    Level = level,
                });
            }
        }
        return payload;
    }

    private void BroadcastWiringStateSnapshot()
    {
        if (!IsHosting || MainScene?.Wiring == null || ConnectedPeers.Count <= 1) return;
        string json = JsonSerializer.Serialize(CaptureWiringPayload(false));
        Rpc(nameof(ClientWiringState), json);
        WiringStatePacketsSent++;
    }

    public void NotifyHostWiringStateChanged() => BroadcastWiringStateSnapshot();

    public string CaptureWiringSnapshotForTest() =>
        JsonSerializer.Serialize(CaptureWiringPayload(includeWires: true));

    private void SendWiringSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene?.Wiring == null || peerId <= 1) return;
        string json = JsonSerializer.Serialize(CaptureWiringPayload(true));
        RpcId(peerId, nameof(ClientWiringSnapshot), json);
        WiringSnapshotPacketsSent++;
    }

    private void ApplyWiringPayload(string payload, bool includeWires)
    {
        if (MainScene?.Wiring == null) return;
        WiringSnapshotPayload? snapshot;
        try { snapshot = JsonSerializer.Deserialize<WiringSnapshotPayload>(payload); }
        catch (JsonException) { return; }
        if (snapshot == null) return;
        var wiring = MainScene.Wiring;
        if (includeWires)
        {
            wiring.ClearTopologyForNetworkSnapshot();
            FallingBlockSystem.Find(MainScene)?.ClearNetworkDebris();
        }
        else
            wiring.ClearDevicesAndInactiveForNetworkSnapshot();

        if (includeWires && snapshot.Wires != null)
        {
            foreach (var wire in snapshot.Wires)
            {
                if (wire == null) continue;
                wiring.RestoreWireColor(new Vector3I(wire.X, wire.Y, wire.Z), Math.Clamp(wire.Color, 0, 3));
            }
        }
        if (snapshot.Devices != null)
        {
            foreach (var device in snapshot.Devices)
            {
                if (device == null || string.IsNullOrWhiteSpace(device.DeviceType) ||
                    device.DeviceType.Length > 128) continue;
                wiring.RestoreNetworkDevice(new Vector3I(device.X, device.Y, device.Z),
                    device.DeviceType, device.State, device.Disabled, device.PulseCount,
                    device.FireCount, device.BulbMask, device.TimerRemainingTicks,
                    device.CooldownUntilTick, device.LogicLastOn, device.LogicLastTotal,
                    device.FrameX, device.FrameY);
            }
        }
        if (snapshot.InactiveBlocks != null)
        {
            foreach (var block in snapshot.InactiveBlocks)
            {
                if (block == null || block.Model <= 0) continue;
                wiring.RestoreNetworkInactiveBlock(new Vector3I(block.X, block.Y, block.Z), block.Model);
            }
        }
        if (includeWires && snapshot.Debris != null && snapshot.Debris.Count > 0)
        {
            var debrisSystem = FallingBlockSystem.Ensure(MainScene);
            foreach (var d in snapshot.Debris)
            {
                if (d == null) continue;
                debrisSystem.RestoreNetworkDebris(new FallingBlockSystem.DebrisSnapshot(
                    d.X, d.Y, d.Z, d.SpawnX, d.SpawnY, d.SpawnZ, d.TileId,
                    d.XPos, d.YPos, d.Velocity, d.VelocityX, d.Ticks, d.LocalAITicks,
                    d.Frame, d.Scale, d.Rotation, d.Wet, d.WetCount, d.WetFluid,
                    d.OnSlope, d.SlopeX, d.SlopeY, d.SlopeZ, d.SlopeShape));
            }
        }
        if (snapshot.FluidCells != null && MainScene?.FluidSystem != null)
        {
            MainScene.FluidSystem.ClearSimulation();
            foreach (var fluid in snapshot.FluidCells)
            {
                if (fluid == null || fluid.Type <= 0 || fluid.Level <= 0) continue;
                MainScene.FluidSystem.SetSimulationCell(new Vector3I(fluid.X, fluid.Y, fluid.Z),
                    fluid.Type, fluid.Level);
            }
        }
    }

    private static bool ApplyWiringOperationLocal(WiringSystem wiring, string op, Vector3I pos, int arg, string text)
    {
        return op switch
        {
            "wire" => arg >= 0 && arg <= 3 && wiring.PlaceWireColor(pos, arg),
            "device" => WiringSystem.IsWiringDeviceItem(text) && wiring.PlaceDeviceItem(pos, text),
            "cut" => wiring.CutWiresAt(pos) > 0,
            "rod" => arg > 0 && arg <= 8 && wiring.ActuateNearLocal(pos, arg) > 0,
            "rotate" => wiring.RotateDeviceWithHammer(pos),
            _ => false,
        };
    }

    private void BroadcastWiringOperation(string op, Vector3I pos, int arg, string text, long excludePeerId)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        foreach (long peerId in ConnectedPeers)
        {
            if (peerId == 1 || peerId == excludePeerId) continue;
            RpcId(peerId, nameof(ClientWiringOperation), op, pos, arg, text);
            WiringOperationPacketsSent++;
        }
    }

    /// <summary>Player placement/cut already applied locally; host broadcasts, client submits.</summary>
    public void NotifyPlayerWiringOperation(string op, Vector3I pos, int arg, string text)
    {
        if (!SessionActive) return;
        text ??= string.Empty;
        if (IsHosting)
        {
            BroadcastWiringOperation(op, pos, arg, text, excludePeerId: 0);
            return;
        }
        if (!IsClient) return;
        RpcId(1, nameof(ServerRequestWiringOperation), op, pos, arg, text);
        WiringOperationRequestsSent++;
    }

    /// <summary>Client requests a non-optimistic operation (Actuation Rod), applied by host and mirrored by snapshot.</summary>
    public void RequestWiringOperation(string op, Vector3I pos, int arg, string text)
    {
        if (!SessionActive || !IsClient) return;
        RpcId(1, nameof(ServerRequestWiringOperation), op, pos, arg, text ?? string.Empty);
        WiringOperationRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWiringOperation(string op, Vector3I pos, int arg, string text)
    {
        if (!IsHosting || MainScene?.Wiring == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WiringOperationRequestsReceived++;
        text ??= string.Empty;
        var wiring = MainScene.Wiring;

        if (op == "rod")
        {
            bool rodApplied = arg > 0 && arg <= 8 && wiring.ActuateNearLocal(pos, arg) > 0;
            if (!rodApplied)
            {
                RejectWiringOperation(sender, op, pos, arg, text);
                return;
            }
            // Client did not optimistically apply the rod; broadcast authoritative device/inactive state.
            // (VoxelSync may have already replicated the air cell before this RPC arrives.)
            BroadcastWiringStateSnapshot();
            return;
        }
        if (op == "rotate")
        {
            // Vanilla hammer rotation is host-authoritative; RotateDeviceWithHammer
            // broadcasts the updated frame state to every connected client.
            if (!wiring.RotateDeviceWithHammer(pos))
                RejectWiringOperation(sender, op, pos, arg, text);
            return;
        }

        bool applied = false;
        string normalizedText = text;
        if (op == "wire")
        {
            if (arg >= 0 && arg <= 3)
                applied = wiring.PlaceWireColor(pos, arg);
        }
        else if (op == "device")
        {
            if (WiringSystem.IsWiringDeviceItem(text))
            {
                applied = wiring.PlaceDeviceItem(pos, text);
                if (applied) normalizedText = wiring.GetDeviceTypeAt(pos);
            }
        }
        else if (op == "cut")
        {
            applied = wiring.CutWiresAt(pos) > 0;
        }

        if (!applied)
        {
            RejectWiringOperation(sender, op, pos, arg, text);
            return;
        }
        // Sender already applied the optimistic operation; mirror it to the other clients.
        BroadcastWiringOperation(op, pos, arg, normalizedText, excludePeerId: sender);
        RpcId(sender, nameof(ClientWiringOperationAccepted), op, pos, arg, normalizedText);
    }

    private void RejectWiringOperation(long sender, string op, Vector3I pos, int arg, string text)
    {
        if (sender <= 1) return;
        RpcId(sender, nameof(ClientWiringOperationRejected), op, pos, arg, text ?? string.Empty);
        WiringOperationRejectionsSent++;
        SendWiringSnapshotToPeer(sender);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringOperation(string op, Vector3I pos, int arg, string text)
    {
        if (IsHosting || MainScene?.Wiring == null) return;
        WiringOperationPacketsReceived++;
        ApplyWiringOperationLocal(MainScene.Wiring, op, pos, arg, text ?? string.Empty);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringOperationAccepted(string op, Vector3I pos, int arg, string text)
    {
        if (IsHosting) return;
        WiringOperationAcceptancesReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringOperationRejected(string op, Vector3I pos, int arg, string text)
    {
        if (IsHosting || MainScene == null) return;
        WiringOperationRejectionsReceived++;
        string refund = op switch
        {
            "wire" => "Wire",
            "device" => text ?? string.Empty,
            _ => string.Empty,
        };
        if (!string.IsNullOrEmpty(refund) && ItemRegistry.Exists(refund))
            MainScene.Player?.GiveItem(refund, 1);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringSnapshot(string payload)
    {
        if (IsHosting || MainScene?.Wiring == null) return;
        WiringSnapshotPacketsReceived++;
        ApplyWiringPayload(payload, includeWires: true);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringState(string payload)
    {
        if (IsHosting || MainScene?.Wiring == null) return;
        WiringStatePacketsReceived++;
        ApplyWiringPayload(payload, includeWires: false);
    }

    public void RequestWiringPulse(Vector3I origin, int colorIndex)
    {
        if (!SessionActive || !IsClient) return;
        RpcId(1, nameof(ServerRequestWiringPulse), origin, colorIndex);
        WiringPulseRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWiringPulse(Vector3I origin, int colorIndex)
    {
        if (!IsHosting || MainScene?.Wiring == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WiringPulseRequestsReceived++;
        var wiring = MainScene.Wiring;
        bool valid;
        if (colorIndex == -1)
            valid = wiring.GetWireColorMask(origin) != 0;
        else if (colorIndex >= 0 && colorIndex <= 3)
            valid = wiring.HasWire(origin, colorIndex);
        else
            valid = false;
        if (!valid)
        {
            RpcId(sender, nameof(ClientWiringPulseRejected), origin, colorIndex);
            WiringPulseRejectionsSent++;
            SendWiringSnapshotToPeer(sender);
            return;
        }
        if (colorIndex == -1)
            wiring.TriggerAtLocal(origin);
        else
            wiring.TriggerAtColorLocal(origin, colorIndex);
        BroadcastWiringStateSnapshot();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringPulseRejected(Vector3I origin, int colorIndex)
    {
        if (IsHosting) return;
        WiringPulseRejectionsReceived++;
    }

    public void RequestWiringGemLockPulse(Vector3I center, Vector3I normal)
    {
        if (!SessionActive || !IsClient) return;
        RpcId(1, nameof(ServerRequestWiringGemLockPulse), center, normal);
        WiringPulseRequestsSent++;
    }

    private static bool HasGemLockWire(WiringSystem wiring, Vector3I center, Vector3I normal)
    {
        var across = new Vector3I(normal.Z, 0, -normal.X);
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (wiring.HasAnyWire(center + across * x + Vector3I.Up * y))
                    return true;
        return false;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWiringGemLockPulse(Vector3I center, Vector3I normal)
    {
        if (!IsHosting || MainScene?.Wiring == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WiringPulseRequestsReceived++;
        if (normal.Y != 0 || !WallSystem.IsUnitAxis(normal) || !HasGemLockWire(MainScene.Wiring, center, normal))
        {
            RpcId(sender, nameof(ClientWiringPulseRejected), center, -2);
            WiringPulseRejectionsSent++;
            SendWiringSnapshotToPeer(sender);
            return;
        }
        MainScene.Wiring.TriggerGemLockLocal(center, normal);
        BroadcastWiringStateSnapshot();
    }

    public void RequestWiringAreaPulse(Vector3I[] cells)
    {
        if (!SessionActive || !IsClient || cells == null || cells.Length == 0) return;
        RpcId(1, nameof(ServerRequestWiringAreaPulse), EncodeWiringCells(cells));
        WiringPulseRequestsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestWiringAreaPulse(string encodedCells)
    {
        if (!IsHosting || MainScene?.Wiring == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        WiringPulseRequestsReceived++;
        var cells = DecodeWiringCells(encodedCells, 64);
        var wiring = MainScene.Wiring;
        bool hasAny = false;
        foreach (var cell in cells)
            if (wiring.HasAnyWire(cell)) { hasAny = true; break; }
        if (cells.Count == 0 || !hasAny)
        {
            RpcId(sender, nameof(ClientWiringPulseRejected), cells.Count > 0 ? cells[0] : Vector3I.Zero, -3);
            WiringPulseRejectionsSent++;
            SendWiringSnapshotToPeer(sender);
            return;
        }
        wiring.TriggerAreaLocal(cells);
        BroadcastWiringStateSnapshot();
    }

}
