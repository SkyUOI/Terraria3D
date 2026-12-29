using Godot;
using Terraria3D.world;

namespace Terraria3D.net;

/// <summary>
/// Host-authoritative Paint Scraper LongMoss (TileID 184) harvesting in multiplayer.
/// The client predicts local removal and sends one validated request; the host validates
/// Paint Scraper ownership/reach and LongMoss style, removes the tile authoritatively,
/// rolls the vanilla 1/9 moss drop, and replicates the drop through the normal drop sync.
/// </summary>
public partial class MultiplayerManager
{
    public int LongMossScrapeRequestsSent { get; private set; }
    public int LongMossScrapeRequestsReceived { get; private set; }
    public int LongMossScrapeRejectionsSent { get; private set; }
    public int LongMossScrapeRejectionsReceived { get; private set; }
    public int LongMossScrapeOwnershipRejectionsSent { get; private set; }
    public int LongMossScrapeDistanceRejectionsSent { get; private set; }
    public int LongMossScrapeHostAppliedCount { get; private set; }

    /// <summary>Client entry point used by Player Paint Scraper LongMoss harvesting.</summary>
    public bool NotifyLocalPaintScraperLongMossScrape(Vector3I voxelPos, int style, string toolId)
    {
        if (!SessionActive || IsHosting || !IsClient || string.IsNullOrEmpty(toolId)) return false;
        if (!SmartCursorHelper.IsPaintScraper(toolId)) return false;
        // Make sure the host ledger sees the selected Paint Scraper before the request RPC.
        SendMiningToolStateIfChanged();
        RpcId(1, nameof(ServerRequestPaintScraperLongMossScrape), voxelPos, style, toolId);
        LongMossScrapeRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPaintScraperLongMossScrape(Vector3I voxelPos, int style, string toolId)
    {
        if (!IsHosting || MainScene?.Terrain == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        LongMossScrapeRequestsReceived++;
        if (string.IsNullOrEmpty(toolId) || !SmartCursorHelper.IsPaintScraper(toolId) ||
            !ValidatePaintScraperOwnership(sender, toolId))
        {
            LongMossScrapeOwnershipRejectionsSent++;
            RejectLongMossScrape(sender, voxelPos);
            return;
        }
        Vector3 targetWorld = MainScene.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        if (!ValidateMiningReach(sender, toolId, targetWorld))
        {
            LongMossScrapeDistanceRejectionsSent++;
            RejectLongMossScrape(sender, voxelPos);
            return;
        }
        int model;
        using (var tool = MainScene.Terrain.GetVoxelTool())
        {
            if (tool == null)
            {
                RejectLongMossScrape(sender, voxelPos);
                return;
            }
            model = (int)tool.GetVoxel(voxelPos);
        }
        bool validCell = model > 0 && Blocks.IsLongMossModel(model) &&
            Blocks.TryGetLongMossVariant(model, out var variant) &&
            variant.Style == style && MossConversionSystem.MossItemIdForStyle(style) != null;
        if (!validCell || MainScene.Player == null ||
            !MainScene.Player.HostScrapeLongMossAt(voxelPos, style))
        {
            RejectLongMossScrape(sender, voxelPos);
            return;
        }
        LongMossScrapeHostAppliedCount++;
        GD.Print($"[Multiplayer] Peer {sender} Paint Scraper LongMoss at {voxelPos} style {style}");
    }

    private bool ValidatePaintScraperOwnership(long sender, string toolId)
    {
        if (!_peerMiningToolStates.TryGetValue(sender, out var state)) return false;
        if (!state.Slots.TryGetValue(state.SelectedIndex, out var slot) || slot.Amount <= 0)
            return false;
        if (slot.ItemId != toolId) return false;
        return SmartCursorHelper.IsPaintScraper(slot.ItemId);
    }

    private void RejectLongMossScrape(long sender, Vector3I voxelPos)
    {
        LongMossScrapeRejectionsSent++;
        int model = 0;
        if (MainScene?.Terrain != null)
        {
            using var tool = MainScene.Terrain.GetVoxelTool();
            if (tool != null) model = (int)tool.GetVoxel(voxelPos);
        }
        RpcId(sender, nameof(ClientLongMossScrapeRejected), voxelPos, model);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientLongMossScrapeRejected(Vector3I voxelPos, int modelId)
    {
        if (IsHosting) return;
        LongMossScrapeRejectionsReceived++;
        ApplyVoxelEditLocal(voxelPos, modelId);
    }
}
