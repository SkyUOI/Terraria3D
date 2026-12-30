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

/// <summary>
/// Terraria3D Multiplayer networking manager built on Godot's <see cref="ENetMultiplayerPeer"/>.
/// Host-authoritative star topology: clients submit player transforms and voxel edits to the host,
/// which relays them to every other client and maintains remote player avatars with interpolation.
/// </summary>
public partial class MultiplayerManager : Node
{
    public const int DefaultPort = 7777;
    private const float TransformSyncInterval = 0.08f;
    private const float WorldSnapshotInterval = 0.5f;
    private const float AppearanceSyncInterval = 0.25f;
    private const float MiningToolStateSyncInterval = 0.25f;
    private const float DropPickupValidationRadius = 2.6f;

    // Pending menu intent survives the start_game -> main scene change.
    public static bool PendingHost { get; private set; }
    public static int PendingHostPort { get; private set; } = DefaultPort;
    public static string PendingJoinAddress { get; private set; } = string.Empty;
    public static int PendingJoinPort { get; private set; } = DefaultPort;
    /// <summary>Vanilla player.team selected in the multiplayer menu (0 None .. 5 Pink).</summary>
    public static int PendingTeam { get; private set; }
    /// <summary>Team applied to the local player when a pending session starts.</summary>
    public static int SessionTeam { get; private set; }

    public static void SetPendingTeam(int team) => PendingTeam = Math.Clamp(team, 0, 5);

    public static void SetPendingHost(int port)
    {
        PendingHost = true;
        PendingHostPort = port;
        PendingJoinAddress = string.Empty;
    }

    public static void SetPendingJoin(string address, int port)
    {
        PendingHost = false;
        PendingHostPort = DefaultPort;
        PendingJoinAddress = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
        PendingJoinPort = port;
    }

    public static void ClearPending()
    {
        PendingHost = false;
        PendingJoinAddress = string.Empty;
        PendingHostPort = DefaultPort;
        PendingJoinPort = DefaultPort;
        PendingTeam = 0;
        SessionTeam = 0;
    }

    private static void ClearPendingRequest()
    {
        PendingHost = false;
        PendingJoinAddress = string.Empty;
        PendingHostPort = DefaultPort;
        PendingJoinPort = DefaultPort;
    }

    public static bool HasPending => PendingHost || !string.IsNullOrEmpty(PendingJoinAddress);

    /// <summary>Consume any pending menu connect request and report what to start.</summary>
    public static bool TryConsumePending(out bool host, out int port, out string address)
    {
        host = PendingHost;
        address = PendingJoinAddress;
        if (PendingHost)
        {
            port = PendingHostPort;
            SessionTeam = PendingTeam;
            PendingTeam = 0;
            ClearPendingRequest();
            return true;
        }
        if (!string.IsNullOrEmpty(PendingJoinAddress))
        {
            port = PendingJoinPort;
            SessionTeam = PendingTeam;
            PendingTeam = 0;
            ClearPendingRequest();
            return true;
        }
        port = DefaultPort;
        SessionTeam = 0;
        return false;
    }

    public bool IsHosting { get; private set; }
    public bool IsConnectedToServer { get; private set; }
    public string StatusText { get; private set; } = TranslationServer.Translate("Main.Terraria3D.MP.Status.Disconnected").ToString();
    public bool HandshakeCompleted { get; private set; }
    public bool IsHandshakeComplete => IsHosting || HandshakeCompleted;
    public HashSet<long> ConnectedPeers { get; } = new();
    public int RemotePlayerCount => _remotes.Count;
    public int Port { get; private set; } = DefaultPort;

    public Main? MainScene { get; set; }
    public Player? Player { get; set; }
    public string LocalDisplayName { get; set; } = TranslationServer.Translate("Main.Terraria3D.MP.DefaultPlayer").ToString();

    private ENetMultiplayerPeer? _peer;
    private readonly Dictionary<long, RemotePlayerAvatar> _remotes = new();
    private readonly Dictionary<long, string> _peerNames = new();
    private readonly List<(Vector3I Pos, int ModelId)> _pendingRemoteEdits = new();
    private readonly Dictionary<(Vector3I Solid, Vector3I Normal), string> _clientWallBreakAuthorized = new();
    private readonly Dictionary<long, NetworkEntityProxy> _proxies = new();
    private readonly Dictionary<long, NetworkDropProxy> _dropProxies = new();
    private readonly Dictionary<string, long> _chestLocks = new();
    private readonly Dictionary<string, string> _chestLockNames = new();
    private readonly Queue<(string Key, bool Granted, string Holder)> _chestLockResults = new();
    private readonly Dictionary<long, Entity> _hostEntities = new();
    private readonly Dictionary<long, DroppedItem> _hostDrops = new();
    private readonly Dictionary<long, BossHazardProjectile> _hostBossProjectiles = new();
    private readonly Dictionary<long, BossHazardProjectile> _bossProjectileProxies = new();
    private readonly Dictionary<long, PlayerSentry> _hostSentries = new();
    private readonly Dictionary<long, PlayerSentry> _sentryProxies = new();
    private string _joinAddress = string.Empty;
    private readonly Dictionary<long, VoxelViewer> _remoteViewers = new();
    private readonly Dictionary<long, string> _peerAppearances = new();
    private sealed record MiningInventorySlot(string ItemId, int Amount);
    private sealed class MiningToolState
    {
        public int SelectedIndex { get; }
        public Dictionary<int, MiningInventorySlot> Slots { get; } = new();

        public MiningToolState(int selectedIndex, Dictionary<int, MiningInventorySlot> slots)
        {
            SelectedIndex = selectedIndex;
            Slots = slots;
        }

        public bool CanUseSelectedTool(string toolId)
        {
            if (!Slots.TryGetValue(SelectedIndex, out var slot) || slot.Amount <= 0) return false;
            if (!string.Equals(slot.ItemId, toolId, StringComparison.Ordinal)) return false;
            if (MiningSystem.IsShovelTool(slot.ItemId)) return true;
            var stats = VanillaToolStats.Get(slot.ItemId);
            return stats.Pick > 0 || stats.Axe > 0 || stats.Hammer > 0;
        }
    }
    private readonly Dictionary<long, MiningToolState> _peerMiningToolStates = new();
    private string _lastSentMiningToolState = string.Empty;
    private float _miningToolStateTimer;
    private string _localAppearancePayload = string.Empty;
    private long _nextNetId;
    private float _syncTimer;
    private float _entitySyncTimer;
    private float _worldSyncTimer;
    private float _appearanceSyncTimer;
    private bool _signalsBound;

    /// <summary>Test/staging override simulating a connected multiplayer client without a socket.</summary>
    public bool ForceClientModeForTest { get; set; }
    public void SetForceClientModeForTest(bool value) => ForceClientModeForTest = value;
    public bool IsClient => (SessionActive && !IsHosting) || ForceClientModeForTest;
    public int ProxyCount => _proxies.Count;
    public int DropProxyCount => _dropProxies.Count;
    public int HostEntityCount => _hostEntities.Count;
    public int HostDropCount => _hostDrops.Count;
    public int HostBossProjectileCount => _hostBossProjectiles.Count;
    public int BossProjectileProxyCount
    {
        get
        {
            int count = 0;
            foreach (var proxy in _bossProjectileProxies.Values)
                if (GodotObject.IsInstanceValid(proxy)) count++;
            return count;
        }
    }
    public int BossProjectileSpawnPacketsSent { get; private set; }
    public int BossProjectileSpawnPacketsReceived { get; private set; }
    public int BossProjectileHitPacketsSent { get; private set; }
    public int BossProjectileHitPacketsReceived { get; private set; }
    public int BossProjectileRemovePacketsSent { get; private set; }
    public int BossProjectileRemovePacketsReceived { get; private set; }
    public int BossProjectileImpactVisualCount { get; private set; }
    public long LastBossProjectileHitNetId { get; private set; }
    public Vector3 LastBossProjectileHitPosition { get; private set; }
    public bool LastBossProjectileHitPlayer { get; private set; }
    public int WorldSnapshotPacketsSent { get; private set; }
    public int WorldSnapshotPacketsReceived { get; private set; }
    public int WorldWeatherSnapshotPacketsSent { get; private set; }
    public int WorldWeatherSnapshotPacketsReceived { get; private set; }
    public int PortalPlacementRequestsReceived { get; private set; }
    public int PortalSyncSentCount { get; private set; }
    public int PortalSyncReceivedCount { get; private set; }
    public int HostSentryCount => _hostSentries.Count;
    public int SentryProxyCount
    {
        get
        {
            int count = 0;
            foreach (var proxy in _sentryProxies.Values)
                if (GodotObject.IsInstanceValid(proxy)) count++;
            return count;
        }
    }
    public int SentrySummonRequestsSent { get; private set; }
    public int SentrySummonRequestsReceived { get; private set; }
    public int SentrySyncSentCount { get; private set; }
    public int SentrySyncReceivedCount { get; private set; }
    public int SentryRemovePacketsSent { get; private set; }
    public int SentryRemovePacketsReceived { get; private set; }
    public int SentryAttackPacketsSent { get; private set; }
    public int SentryAttackPacketsReceived { get; private set; }
    public int Dd2SkipWaitRequestsSent { get; private set; }
    public int Dd2SkipWaitRequestsReceived { get; private set; }
    public int Dd2SkipWaitRequestsAccepted { get; private set; }
    public bool WorldInfoSynced { get; private set; }
    public int WorldResetCount { get; private set; }
    public int ServerHelloCount { get; private set; }
    public int RemoteViewerCount => _remoteViewers.Count;
    public int EntitySnapshotPacketsReceived { get; private set; }
    public int PickupDeniedCount { get; private set; }
    public int PickupGrantedCount { get; private set; }
    public int PickupReceivedCount { get; private set; }
    public string LastPickupItemId { get; private set; } = string.Empty;
    public int ChestLockCount => _chestLocks.Count;
    public int ChestLockGrantedCount { get; private set; }
    public int ChestLockDeniedCount { get; private set; }
    public int ChestLockReleasedCount { get; private set; }
    public string LastChestLockDeniedHolder { get; private set; } = string.Empty;
    public int ChestPlaceRequestsSent { get; private set; }
    public int ChestPlaceRequestsReceived { get; private set; }
    public int ChestPlaceRejectionsSent { get; private set; }
    public int ChestPlaceRejectionsReceived { get; private set; }
    public int ChestSpawnPacketsSent { get; private set; }
    public int ChestSpawnPacketsReceived { get; private set; }
    public int ChestSlotRequestsSent { get; private set; }
    public int ChestSlotRequestsReceived { get; private set; }
    public int ChestSlotSyncPacketsSent { get; private set; }
    public int ChestSlotSyncPacketsReceived { get; private set; }
    public int ChestSlotRejectionsSent { get; private set; }
    public int ChestSlotRejectionsReceived { get; private set; }
    public int ChestOpenRequestsSent { get; private set; }
    public int ChestOpenRequestsReceived { get; private set; }
    public int ChestOpenPacketsSent { get; private set; }
    public int ChestOpenPacketsReceived { get; private set; }
    public int ChestRemoveRequestsSent { get; private set; }
    public int ChestRemoveRequestsReceived { get; private set; }
    public int ChestRemovePacketsSent { get; private set; }
    public int ChestRemovePacketsReceived { get; private set; }
    public int ChestRemoveRejectionsSent { get; private set; }
    public int ChestRemoveRejectionsReceived { get; private set; }
    public int ChestSnapshotPacketsSent { get; private set; }
    public int ChestSnapshotPacketsReceived { get; private set; }
    public int ChestDisconnectCloses { get; private set; }
    public int ChestSyncRollbacks { get; private set; }
    public int DoorPlaceRequestsSent { get; private set; }
    public int DoorPlaceRequestsReceived { get; private set; }
    public int DoorPlaceRejectionsSent { get; private set; }
    public int DoorPlaceRejectionsReceived { get; private set; }
    public int DoorSpawnPacketsSent { get; private set; }
    public int DoorSpawnPacketsReceived { get; private set; }
    public int DoorStateRequestsSent { get; private set; }
    public int DoorStateRequestsReceived { get; private set; }
    public int DoorStatePacketsSent { get; private set; }
    public int DoorStatePacketsReceived { get; private set; }
    public int DoorWireRequestsSent { get; private set; }
    public int DoorWireRequestsReceived { get; private set; }
    public int DoorRemoveRequestsSent { get; private set; }
    public int DoorRemoveRequestsReceived { get; private set; }
    public int DoorRemovePacketsSent { get; private set; }
    public int DoorRemovePacketsReceived { get; private set; }
    public int DoorRemoveRejectionsSent { get; private set; }
    public int DoorRemoveRejectionsReceived { get; private set; }
    public int DoorSnapshotPacketsSent { get; private set; }
    public int DoorSnapshotPacketsReceived { get; private set; }
    public int FurniturePlaceRequestsSent { get; private set; }
    public int FurniturePlaceRequestsReceived { get; private set; }
    public int FurniturePlaceRejectionsSent { get; private set; }
    public int FurniturePlaceRejectionsReceived { get; private set; }
    public int FurnitureSpawnPacketsSent { get; private set; }
    public int FurnitureSpawnPacketsReceived { get; private set; }
    public int FurnitureRemoveRequestsSent { get; private set; }
    public int FurnitureRemoveRequestsReceived { get; private set; }
    public int FurnitureRemoveRejectionsSent { get; private set; }
    public int FurnitureRemoveRejectionsReceived { get; private set; }
    public int FurnitureRemovePacketsSent { get; private set; }
    public int FurnitureRemovePacketsReceived { get; private set; }
    public int FurnitureSnapshotPacketsSent { get; private set; }
    public int FurnitureSnapshotPacketsReceived { get; private set; }
    public int FurnitureSnapshotRemovals { get; private set; }
    public int DisplayContentPlaceRequestsSent { get; private set; }
    public int DisplayContentPlaceRequestsReceived { get; private set; }
    public int DisplayContentClearRequestsSent { get; private set; }
    public int DisplayContentClearRequestsReceived { get; private set; }
    public int DisplayContentRejectionsSent { get; private set; }
    public int DisplayContentRejectionsReceived { get; private set; }
    public int DisplayContentStatePacketsSent { get; private set; }
    public int DisplayContentStatePacketsReceived { get; private set; }
    public int DisplayPoseRequestsSent { get; private set; }
    public int DisplayPoseRequestsReceived { get; private set; }
    public int WallPlaceRequestsSent { get; private set; }
    public int WallPlaceRequestsReceived { get; private set; }
    public int WallPlaceRejectionsSent { get; private set; }
    public int WallPlaceRejectionsReceived { get; private set; }
    public int WallSpawnPacketsSent { get; private set; }
    public int WallSpawnPacketsReceived { get; private set; }
    public int WallRemoveRequestsSent { get; private set; }
    public int WallRemoveRequestsReceived { get; private set; }
    public int WallRemovePacketsSent { get; private set; }
    public int WallRemovePacketsReceived { get; private set; }
    public int WallRemoveRejectionsSent { get; private set; }
    public int WallRemoveRejectionsReceived { get; private set; }
    public int WallSnapshotPacketsSent { get; private set; }
    public int WallSnapshotPacketsReceived { get; private set; }
    public int PaintBlockRequestsSent { get; private set; }
    public int PaintBlockRequestsReceived { get; private set; }
    public int PaintWallRequestsSent { get; private set; }
    public int PaintWallRequestsReceived { get; private set; }
    public int PaintBlockRejectionsSent { get; private set; }
    public int PaintBlockRejectionsReceived { get; private set; }
    public int PaintWallRejectionsSent { get; private set; }
    public int PaintWallRejectionsReceived { get; private set; }
    public int PaintBlockStatePacketsSent { get; private set; }
    public int PaintBlockStatePacketsReceived { get; private set; }
    public int PaintWallStatePacketsSent { get; private set; }
    public int PaintWallStatePacketsReceived { get; private set; }
    public int PaintSnapshotPacketsSent { get; private set; }
    public int PaintSnapshotPacketsReceived { get; private set; }
    public int EchoMonolithPlaceRequestsSent { get; private set; }
    public int EchoMonolithPlaceRequestsReceived { get; private set; }
    public int EchoMonolithPlaceRejectionsSent { get; private set; }
    public int EchoMonolithPlaceRejectionsReceived { get; private set; }
    public int EchoMonolithStateRequestsSent { get; private set; }
    public int EchoMonolithStateRequestsReceived { get; private set; }
    public int EchoMonolithStateRejectionsSent { get; private set; }
    public int EchoMonolithStateRejectionsReceived { get; private set; }
    public int EchoMonolithStatePacketsSent { get; private set; }
    public int EchoMonolithStatePacketsReceived { get; private set; }
    public int EchoMonolithSpawnPacketsReceived { get; private set; }
    public int EchoMonolithRemoveRequestsSent { get; private set; }
    public int EchoMonolithRemoveRequestsReceived { get; private set; }
    public int EchoMonolithRemoveRejectionsSent { get; private set; }
    public int EchoMonolithRemoveRejectionsReceived { get; private set; }
    public int EchoMonolithRemovePacketsSent { get; private set; }
    public int EchoMonolithRemovePacketsReceived { get; private set; }
    public int EchoMonolithSnapshotPacketsSent { get; private set; }
    public int EchoMonolithSnapshotPacketsReceived { get; private set; }
    public int WallDecorPlaceRequestsSent { get; private set; }
    public int WallDecorPlaceRequestsReceived { get; private set; }
    public int WallDecorPlaceRejectionsSent { get; private set; }
    public int WallDecorPlaceRejectionsReceived { get; private set; }
    public int WallDecorStatePacketsSent { get; private set; }
    public int WallDecorStatePacketsReceived { get; private set; }
    public int WallDecorSpawnPacketsReceived { get; private set; }
    public int WallDecorRemoveRequestsSent { get; private set; }
    public int WallDecorRemoveRequestsReceived { get; private set; }
    public int WallDecorRemoveRejectionsSent { get; private set; }
    public int WallDecorRemoveRejectionsReceived { get; private set; }
    public int WallDecorRemovePacketsSent { get; private set; }
    public int WallDecorRemovePacketsReceived { get; private set; }
    public int WallDecorSnapshotPacketsSent { get; private set; }
    public int WallDecorSnapshotPacketsReceived { get; private set; }
    public int GemLockToggleRequestsSent { get; private set; }
    public int GemLockToggleRequestsReceived { get; private set; }
    public int GemLockToggleRejectionsSent { get; private set; }
    public int GemLockToggleRejectionsReceived { get; private set; }
    public int RelicPlaceRequestsSent { get; private set; }
    public int RelicPlaceRequestsReceived { get; private set; }
    public int RelicPlaceRejectionsSent { get; private set; }
    public int RelicPlaceRejectionsReceived { get; private set; }
    public int RelicStatePacketsSent { get; private set; }
    public int RelicStatePacketsReceived { get; private set; }
    public int RelicSpawnPacketsReceived { get; private set; }
    public int RelicRemoveRequestsSent { get; private set; }
    public int RelicRemoveRequestsReceived { get; private set; }
    public int RelicRemoveRejectionsSent { get; private set; }
    public int RelicRemoveRejectionsReceived { get; private set; }
    public int RelicRemovePacketsSent { get; private set; }
    public int RelicRemovePacketsReceived { get; private set; }
    public int RelicSnapshotPacketsSent { get; private set; }
    public int RelicSnapshotPacketsReceived { get; private set; }
    public int WiringOperationRequestsSent { get; private set; }
    public int WiringOperationRequestsReceived { get; private set; }
    public int WiringOperationAcceptancesReceived { get; private set; }
    public int WiringOperationRejectionsSent { get; private set; }
    public int WiringOperationRejectionsReceived { get; private set; }
    public int WiringOperationPacketsSent { get; private set; }
    public int WiringOperationPacketsReceived { get; private set; }
    public int WiringPulseRequestsSent { get; private set; }
    public int WiringPulseRequestsReceived { get; private set; }
    public int WiringPulseRejectionsSent { get; private set; }
    public int WiringPulseRejectionsReceived { get; private set; }
    public int WiringStatePacketsSent { get; private set; }
    public int WiringStatePacketsReceived { get; private set; }
    public int WiringSnapshotPacketsSent { get; private set; }
    public int WiringSnapshotPacketsReceived { get; private set; }
    public int WiringTrapPacketsSent { get; private set; }
    public int WiringTrapPacketsReceived { get; private set; }
    public int CrackedBrickDebrisPacketsSent { get; private set; }
    public int CrackedBrickDebrisPacketsReceived { get; private set; }
    public int FixtureStateRequestsSent { get; private set; }
    public int FixtureStateRequestsReceived { get; private set; }
    public int FixtureStateRejectionsSent { get; private set; }
    public int FixtureStatePacketsSent { get; private set; }
    public int FixtureStatePacketsReceived { get; private set; }
    public int FixtureSnapshotPacketsSent { get; private set; }
    public int FixtureSnapshotPacketsReceived { get; private set; }
    public int FixtureSnapshotRemovals { get; private set; }
    public int FixtureSpawnPacketsReceived { get; private set; }
    public int CrateOpenRequestsSent { get; private set; }
    public int CrateOpenRequestsReceived { get; private set; }
    public int CrateLootRollsOnHost { get; private set; }
    public int CrateLootReceived { get; private set; }
    public string LastCrateLootItemId { get; private set; } = string.Empty;
    public int CratePlaceRequestsSent { get; private set; }
    public int CratePlaceRequestsReceived { get; private set; }
    public int CrateSpawnPacketsSent { get; private set; }
    public int CrateSpawnPacketsReceived { get; private set; }
    public int CrateRemoveRequestsSent { get; private set; }
    public int CrateRemoveRequestsReceived { get; private set; }
    public int CrateRemovePacketsSent { get; private set; }
    public int CrateRemovePacketsReceived { get; private set; }
    public int CratePlaceRejectionsSent { get; private set; }
    public int CratePlaceRejectionsReceived { get; private set; }
    // ── Mining hit sync (Phase 5 / vanilla NetMessage 125) ──────────────
    public int MiningBlockHitRequestsSent { get; private set; }
    public int MiningBlockHitRequestsReceived { get; private set; }
    public int MiningWallHitRequestsSent { get; private set; }
    public int MiningWallHitRequestsReceived { get; private set; }
    public int MiningBlockHitPacketsSent { get; private set; }
    public int MiningBlockHitPacketsReceived { get; private set; }
    public int MiningWallHitPacketsSent { get; private set; }
    public int MiningWallHitPacketsReceived { get; private set; }
    public int MiningHitRejectionsSent { get; private set; }
    public int MiningHitClearPacketsSent { get; private set; }
    public int MiningHitClearPacketsReceived { get; private set; }
    public int MiningBlockHitVisualsApplied { get; private set; }
    public int MiningWallHitVisualsApplied { get; private set; }
    public Vector3I LastRemoteMiningBlockCell { get; private set; }
    public int LastRemoteMiningBlockDamage { get; private set; }
    public Vector3I LastRemoteMiningWallCell { get; private set; }
    public Vector3I LastRemoteMiningWallNormal { get; private set; }
    public int LastRemoteMiningWallDamage { get; private set; }
    public int VoxelEditRejectionsSent { get; private set; }
    public int VoxelEditRejectionsReceived { get; private set; }
    public int MiningToolStatePacketsSent { get; private set; }
    public int MiningToolStatePacketsReceived { get; private set; }
    public int MiningToolStateRejectionsSent { get; private set; }
    public int MiningOwnershipRejectionsSent { get; private set; }
    public int MiningDistanceRejectionsSent { get; private set; }

    public bool SessionActive =>
        _peer != null && Multiplayer.MultiplayerPeer != null && (IsHosting || IsConnectedToServer);

    public Error HostServer(int port = DefaultPort, int maxClients = 8)
    {
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.Disconnected"), clearStatus: false);
        _peer = new ENetMultiplayerPeer();
        var err = _peer.CreateServer(port, maxClients);
        if (err != Error.Ok)
        {
            StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostFailed"), err);
            _peer = null;
            return err;
        }
        Multiplayer.MultiplayerPeer = _peer;
        BindSignals();
        IsHosting = true;
        IsConnectedToServer = true;
        _joinAddress = string.Empty;
        Port = port;
        ConnectedPeers.Clear();
        ConnectedPeers.Add(1);
        _peerNames[1] = string.IsNullOrWhiteSpace(LocalDisplayName) ? Tr("Main.Terraria3D.MP.HostName") : LocalDisplayName;
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.Hosting"), port);
        GD.Print($"[Multiplayer] Server hosted on port {port}");
        return Error.Ok;
    }

    public Error JoinServer(string address = "127.0.0.1", int port = DefaultPort)
    {
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.Disconnected"), clearStatus: false);
        PortalGate.RemoveAll(MainScene);
        _peer = new ENetMultiplayerPeer();
        var err = _peer.CreateClient(address, port);
        if (err != Error.Ok)
        {
            StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.ConnectFailed"), err);
            _peer = null;
            return err;
        }
        Multiplayer.MultiplayerPeer = _peer;
        BindSignals();
        IsHosting = false;
        IsConnectedToServer = true;
        _joinAddress = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
        Port = port;
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.Connecting"), address, port);
        GD.Print($"[Multiplayer] Client connecting to {address}:{port}");
        return Error.Ok;
    }

    public void Disconnect()
    {
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.Disconnected"), clearStatus: true);
    }

    private void DisconnectInternal(string status, bool clearStatus)
    {
        UnbindSignals();
        _hasSentTransform = false;
        _transformKeepaliveTimer = 0f;
        var closingPeer = _peer;
        bool ownsGlobalPeer = closingPeer != null && Multiplayer?.MultiplayerPeer == closingPeer;
        bool globalPeerAlreadyDetached = Multiplayer != null &&
            (Multiplayer.MultiplayerPeer == null || Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer);
        if (closingPeer != null)
        {
            closingPeer.Close();
            _peer = null;
        }
        // During a world-mismatch scene reload an old MultiplayerManager may leave the tree
        // after the new scene already installed its own ENet peer; never clobber that peer.
        if (Multiplayer != null && (ownsGlobalPeer || globalPeerAlreadyDetached))
            Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        ClearRemotes();
        ClearRemoteViewers();
        ClearNetworkEntityMirrors();
        // Keep locally owned host portals (saved world state), remove proxies and remote-owned portals.
        if (MainScene != null && GodotObject.IsInstanceValid(MainScene) && MainScene.GetTree() != null)
        {
            foreach (var node in MainScene.GetTree().GetNodesInGroup("portal_gate"))
            {
                if (node is PortalGate gate && GodotObject.IsInstanceValid(gate) &&
                    (gate.IsNetworkProxy || gate.OwnerPeerId != 1))
                    gate.QueueFree();
            }
        }
        PortalPlacementRequestsReceived = 0;
        PortalSyncSentCount = 0;
        PortalSyncReceivedCount = 0;
        ClearSentryMirrors();
        foreach (var sentry in _hostSentries.Values)
        {
            if (!GodotObject.IsInstanceValid(sentry)) continue;
            if (sentry.OwnerPeerId != 1)
                sentry.QueueFree();
            else
                sentry.NetId = 0;
        }
        _hostSentries.Clear();
        SentrySummonRequestsSent = 0;
        SentrySummonRequestsReceived = 0;
        SentrySyncSentCount = 0;
        SentrySyncReceivedCount = 0;
        SentryRemovePacketsSent = 0;
        SentryRemovePacketsReceived = 0;
        SentryAttackPacketsSent = 0;
        SentryAttackPacketsReceived = 0;
        _hostEntities.Clear();
        _hostDrops.Clear();
        _bannerGrants.Clear();
        RemoteBanners.Clear();
        BannerPreview = ItemStack.Empty;
        _hostBossProjectiles.Clear();
        _nextNetId = 0;
        _peerNames.Clear();
        _pendingRemoteEdits.Clear();
        _clientWallBreakAuthorized.Clear();
        _peerAppearances.Clear();
        _peerMiningToolStates.Clear();
        _lastSentMiningToolState = string.Empty;
        _miningToolStateTimer = 0f;
        _localAppearancePayload = string.Empty;
        EntitySnapshotPacketsReceived = 0;
        BossProjectileSpawnPacketsSent = 0;
        BossProjectileSpawnPacketsReceived = 0;
        BossProjectileHitPacketsSent = 0;
        BossProjectileHitPacketsReceived = 0;
        BossProjectileRemovePacketsSent = 0;
        BossProjectileRemovePacketsReceived = 0;
        BossProjectileImpactVisualCount = 0;
        LastBossProjectileHitNetId = 0;
        LastBossProjectileHitPosition = Vector3.Zero;
        LastBossProjectileHitPlayer = false;
        WorldSnapshotPacketsSent = 0;
        WorldSnapshotPacketsReceived = 0;
        WorldWeatherSnapshotPacketsSent = 0;
        WorldWeatherSnapshotPacketsReceived = 0;
        PickupDeniedCount = 0;
        PickupGrantedCount = 0;
        PickupReceivedCount = 0;
        LastPickupItemId = string.Empty;
        CrateOpenRequestsSent = 0;
        CrateOpenRequestsReceived = 0;
        CrateLootRollsOnHost = 0;
        CrateLootReceived = 0;
        LastCrateLootItemId = string.Empty;
        CratePlaceRequestsSent = 0;
        CratePlaceRequestsReceived = 0;
        CrateSpawnPacketsSent = 0;
        CrateSpawnPacketsReceived = 0;
        CrateRemoveRequestsSent = 0;
        CrateRemoveRequestsReceived = 0;
        CrateRemovePacketsSent = 0;
        CrateRemovePacketsReceived = 0;
        CratePlaceRejectionsSent = 0;
        CratePlaceRejectionsReceived = 0;
        ChestPlaceRequestsSent = 0;
        ChestPlaceRequestsReceived = 0;
        ChestPlaceRejectionsSent = 0;
        ChestPlaceRejectionsReceived = 0;
        ChestSpawnPacketsSent = 0;
        ChestSpawnPacketsReceived = 0;
        ChestSlotRequestsSent = 0;
        ChestSlotRequestsReceived = 0;
        ChestSlotSyncPacketsSent = 0;
        ChestSlotSyncPacketsReceived = 0;
        ChestSlotRejectionsSent = 0;
        ChestSlotRejectionsReceived = 0;
        ChestOpenRequestsSent = 0;
        ChestOpenRequestsReceived = 0;
        ChestOpenPacketsSent = 0;
        ChestOpenPacketsReceived = 0;
        ChestRemoveRequestsSent = 0;
        ChestRemoveRequestsReceived = 0;
        ChestRemovePacketsSent = 0;
        ChestRemovePacketsReceived = 0;
        ChestRemoveRejectionsSent = 0;
        ChestRemoveRejectionsReceived = 0;
        ChestSnapshotPacketsSent = 0;
        ChestSnapshotPacketsReceived = 0;
        ChestDisconnectCloses = 0;
        ChestSyncRollbacks = 0;
        DoorPlaceRequestsSent = 0;
        DoorPlaceRequestsReceived = 0;
        DoorPlaceRejectionsSent = 0;
        DoorPlaceRejectionsReceived = 0;
        DoorSpawnPacketsSent = 0;
        DoorSpawnPacketsReceived = 0;
        DoorStateRequestsSent = 0;
        DoorStateRequestsReceived = 0;
        DoorStatePacketsSent = 0;
        DoorStatePacketsReceived = 0;
        DoorWireRequestsSent = 0;
        DoorWireRequestsReceived = 0;
        DoorRemoveRequestsSent = 0;
        DoorRemoveRequestsReceived = 0;
        DoorRemovePacketsSent = 0;
        DoorRemovePacketsReceived = 0;
        DoorRemoveRejectionsSent = 0;
        DoorRemoveRejectionsReceived = 0;
        DoorSnapshotPacketsSent = 0;
        DoorSnapshotPacketsReceived = 0;
        FurniturePlaceRequestsSent = 0;
        FurniturePlaceRequestsReceived = 0;
        FurniturePlaceRejectionsSent = 0;
        FurniturePlaceRejectionsReceived = 0;
        FurnitureSpawnPacketsSent = 0;
        FurnitureSpawnPacketsReceived = 0;
        FurnitureRemoveRequestsSent = 0;
        FurnitureRemoveRequestsReceived = 0;
        FurnitureRemoveRejectionsSent = 0;
        FurnitureRemoveRejectionsReceived = 0;
        FurnitureRemovePacketsSent = 0;
        FurnitureRemovePacketsReceived = 0;
        FurnitureSnapshotPacketsSent = 0;
        FurnitureSnapshotPacketsReceived = 0;
        FurnitureSnapshotRemovals = 0;
        DisplayContentPlaceRequestsSent = 0;
        DisplayContentPlaceRequestsReceived = 0;
        DisplayContentClearRequestsSent = 0;
        DisplayContentClearRequestsReceived = 0;
        DisplayContentRejectionsSent = 0;
        DisplayContentRejectionsReceived = 0;
        DisplayContentStatePacketsSent = 0;
        DisplayContentStatePacketsReceived = 0;
        DisplayPoseRequestsSent = 0;
        DisplayPoseRequestsReceived = 0;
        ResetStationPylonTorchSyncCounters();
        WallPlaceRequestsSent = 0;
        WallPlaceRequestsReceived = 0;
        WallPlaceRejectionsSent = 0;
        WallPlaceRejectionsReceived = 0;
        WallSpawnPacketsSent = 0;
        WallSpawnPacketsReceived = 0;
        WallRemoveRequestsSent = 0;
        WallRemoveRequestsReceived = 0;
        WallRemovePacketsSent = 0;
        WallRemovePacketsReceived = 0;
        WallRemoveRejectionsSent = 0;
        WallRemoveRejectionsReceived = 0;
        WallSnapshotPacketsSent = 0;
        WallSnapshotPacketsReceived = 0;
        PaintBlockRequestsSent = 0;
        PaintBlockRequestsReceived = 0;
        PaintWallRequestsSent = 0;
        PaintWallRequestsReceived = 0;
        PaintBlockRejectionsSent = 0;
        PaintBlockRejectionsReceived = 0;
        PaintWallRejectionsSent = 0;
        PaintWallRejectionsReceived = 0;
        PaintBlockStatePacketsSent = 0;
        PaintBlockStatePacketsReceived = 0;
        PaintWallStatePacketsSent = 0;
        PaintWallStatePacketsReceived = 0;
        PaintSnapshotPacketsSent = 0;
        PaintSnapshotPacketsReceived = 0;
        EchoMonolithPlaceRequestsSent = 0;
        EchoMonolithPlaceRequestsReceived = 0;
        EchoMonolithPlaceRejectionsSent = 0;
        EchoMonolithPlaceRejectionsReceived = 0;
        EchoMonolithStateRequestsSent = 0;
        EchoMonolithStateRequestsReceived = 0;
        EchoMonolithStateRejectionsSent = 0;
        EchoMonolithStateRejectionsReceived = 0;
        EchoMonolithStatePacketsSent = 0;
        EchoMonolithStatePacketsReceived = 0;
        EchoMonolithSpawnPacketsReceived = 0;
        EchoMonolithRemoveRequestsSent = 0;
        EchoMonolithRemoveRequestsReceived = 0;
        EchoMonolithRemoveRejectionsSent = 0;
        EchoMonolithRemoveRejectionsReceived = 0;
        EchoMonolithRemovePacketsSent = 0;
        EchoMonolithRemovePacketsReceived = 0;
        EchoMonolithSnapshotPacketsSent = 0;
        EchoMonolithSnapshotPacketsReceived = 0;
        WallDecorPlaceRequestsSent = 0;
        WallDecorPlaceRequestsReceived = 0;
        WallDecorPlaceRejectionsSent = 0;
        WallDecorPlaceRejectionsReceived = 0;
        WallDecorStatePacketsSent = 0;
        WallDecorStatePacketsReceived = 0;
        WallDecorSpawnPacketsReceived = 0;
        WallDecorRemoveRequestsSent = 0;
        WallDecorRemoveRequestsReceived = 0;
        WallDecorRemoveRejectionsSent = 0;
        WallDecorRemoveRejectionsReceived = 0;
        WallDecorRemovePacketsSent = 0;
        WallDecorRemovePacketsReceived = 0;
        WallDecorSnapshotPacketsSent = 0;
        WallDecorSnapshotPacketsReceived = 0;
        GemLockToggleRequestsSent = 0;
        GemLockToggleRequestsReceived = 0;
        GemLockToggleRejectionsSent = 0;
        GemLockToggleRejectionsReceived = 0;
        RelicPlaceRequestsSent = 0;
        RelicPlaceRequestsReceived = 0;
        RelicPlaceRejectionsSent = 0;
        RelicPlaceRejectionsReceived = 0;
        RelicStatePacketsSent = 0;
        RelicStatePacketsReceived = 0;
        RelicSpawnPacketsReceived = 0;
        RelicRemoveRequestsSent = 0;
        RelicRemoveRequestsReceived = 0;
        RelicRemoveRejectionsSent = 0;
        RelicRemoveRejectionsReceived = 0;
        RelicRemovePacketsSent = 0;
        RelicRemovePacketsReceived = 0;
        RelicSnapshotPacketsSent = 0;
        RelicSnapshotPacketsReceived = 0;
        WiringOperationRequestsSent = 0;
        WiringOperationRequestsReceived = 0;
        WiringOperationAcceptancesReceived = 0;
        WiringOperationRejectionsSent = 0;
        WiringOperationRejectionsReceived = 0;
        WiringOperationPacketsSent = 0;
        WiringOperationPacketsReceived = 0;
        WiringPulseRequestsSent = 0;
        WiringPulseRequestsReceived = 0;
        WiringPulseRejectionsSent = 0;
        WiringPulseRejectionsReceived = 0;
        WiringStatePacketsSent = 0;
        WiringStatePacketsReceived = 0;
        WiringSnapshotPacketsSent = 0;
        WiringSnapshotPacketsReceived = 0;
        WiringTrapPacketsSent = 0;
        WiringTrapPacketsReceived = 0;
        CrackedBrickDebrisPacketsSent = 0;
        CrackedBrickDebrisPacketsReceived = 0;
        FixtureStateRequestsSent = 0;
        FixtureStateRequestsReceived = 0;
        FixtureStateRejectionsSent = 0;
        FixtureStatePacketsSent = 0;
        FixtureStatePacketsReceived = 0;
        FixtureSnapshotPacketsSent = 0;
        FixtureSnapshotPacketsReceived = 0;
        FixtureSnapshotRemovals = 0;
        FixtureSpawnPacketsReceived = 0;
        _worldSyncTimer = 0f;
        _appearanceSyncTimer = 0f;
        _joinAddress = string.Empty;
        MiningBlockHitRequestsSent = 0;
        MiningBlockHitRequestsReceived = 0;
        MiningWallHitRequestsSent = 0;
        MiningWallHitRequestsReceived = 0;
        MiningBlockHitPacketsSent = 0;
        MiningBlockHitPacketsReceived = 0;
        MiningWallHitPacketsSent = 0;
        MiningWallHitPacketsReceived = 0;
        MiningHitRejectionsSent = 0;
        MiningHitClearPacketsSent = 0;
        MiningHitClearPacketsReceived = 0;
        MiningBlockHitVisualsApplied = 0;
        MiningWallHitVisualsApplied = 0;
        LastRemoteMiningBlockCell = default;
        LastRemoteMiningBlockDamage = 0;
        LastRemoteMiningWallCell = default;
        LastRemoteMiningWallNormal = default;
        LastRemoteMiningWallDamage = 0;
        VoxelEditRejectionsSent = 0;
        VoxelEditRejectionsReceived = 0;
        MiningToolStatePacketsSent = 0;
        MiningToolStatePacketsReceived = 0;
        MiningToolStateRejectionsSent = 0;
        MiningOwnershipRejectionsSent = 0;
        MiningDistanceRejectionsSent = 0;
        WorldInfoSynced = false;
        ServerHelloCount = 0;
        IsHosting = false;
        IsConnectedToServer = false;
        HandshakeCompleted = false;
        ConnectedPeers.Clear();
        _chestLocks.Clear();
        _chestLockNames.Clear();
        _chestLockResults.Clear();
        if (clearStatus) StatusText = status;
    }

    private void BindSignals()
    {
        if (_signalsBound) return;
        _signalsBound = true;
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
    }

    private void UnbindSignals()
    {
        if (!_signalsBound) return;
        _signalsBound = false;
        Multiplayer.PeerConnected -= OnPeerConnected;
        Multiplayer.PeerDisconnected -= OnPeerDisconnected;
        Multiplayer.ConnectedToServer -= OnConnectedToServer;
        Multiplayer.ConnectionFailed -= OnConnectionFailed;
        Multiplayer.ServerDisconnected -= OnServerDisconnected;
    }

    private void OnPeerConnected(long id)
    {
        if (!IsHosting) return;
        ConnectedPeers.Add(id);
        Vector3 viewerPos = MainScene?.Player != null ? MainScene.Player.GlobalPosition : Vector3.Zero;
        EnsureRemoteViewer(id, viewerPos);
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, ConnectedPeers.Count);
        GD.Print($"[Multiplayer] Peer connected: {id}");
    }

    private void OnPeerDisconnected(long id)
    {
        ConnectedPeers.Remove(id);
        string? departedName = _peerNames.GetValueOrDefault(id);
        _bannerGrants.Remove(id);
        _peerNames.Remove(id);
        _peerMiningToolStates.Remove(id);
        ReleaseAllChestLocksForPeer(id);
        RemoveRemoteViewer(id);
        RemoveRemote(id);
        // Vanilla NetMessage.SyncDisconnectedPlayer: ChatColors.ServerMessage LegacyMultiplayer.20.
        if (!string.IsNullOrEmpty(departedName))
            BroadcastChatMessage(
                VanillaChat.Format("Legacy.LegacyMultiplayer.20", departedName),
                VanillaChat.ServerMessage);
        if (IsHosting)
        {
            RemoveHostSentriesForOwner(id);
            StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, ConnectedPeers.Count);
            Rpc("ClientPeerLeft", id);
        }
        GD.Print($"[Multiplayer] Peer disconnected: {id}");
    }

    private void OnConnectedToServer()
    {
        if (IsHosting) return;
        IsConnectedToServer = true;
        HandshakeCompleted = true;
        _localAppearancePayload = string.Empty;
        StatusText = Tr("Main.Terraria3D.MP.Status.Connected");
        GD.Print("[Multiplayer] Connected to server");
        var hostName = string.IsNullOrWhiteSpace(_peerNames.GetValueOrDefault(1)) ? Tr("Main.Terraria3D.MP.HostName") : _peerNames[1];
        EnsureRemote(1, hostName);
        RpcId(1, "ServerHello", string.IsNullOrWhiteSpace(LocalDisplayName) ? Tr("Main.Terraria3D.MP.DefaultPlayer") : LocalDisplayName);
    }

    private void OnConnectionFailed()
    {
        GD.Print("[Multiplayer] Connection failed");
        IsConnectedToServer = false;
        StatusText = Tr("Main.Terraria3D.MP.Status.ConnectionFailed");
    }

    private void OnServerDisconnected()
    {
        if (IsHosting) return;
        GD.Print("[Multiplayer] Server disconnected");
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.ServerDisconnected"), clearStatus: true);
    }

    // ── Client -> Host handshake & relay RPCs ──────────────────────────

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerHello(string displayName)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;

        string name = SanitizeName(displayName, sender);
        ServerHelloCount++;
        _peerNames[sender] = name;
        ConnectedPeers.Add(sender);
        EnsureRemote(sender, name);

        // Tell the new client who the host and existing clients are.
        RpcId(sender, "ClientPeerJoined", 1L, _peerNames.GetValueOrDefault(1, Tr("Main.Terraria3D.MP.HostName")));
        foreach (var (peerId, peerName) in _peerNames)
        {
            if (peerId == 1 || peerId == sender) continue;
            RpcId(sender, "ClientPeerJoined", peerId, peerName);
        }
        // Introduce the new client to everyone (new client ignores its own id).
        Rpc("ClientPeerJoined", sender, name);
        AnnounceVanillaPlayerJoined(sender, name);
        SendWorldStateTo(sender);
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, ConnectedPeers.Count);
        GD.Print($"[Multiplayer] Hello from peer {sender} ({name})");
    }

    /// <summary>
    /// Vanilla NetMessage.greetPlayer + SyncConnectedPlayer chat lines in ChatColors.ServerMessage:
    /// the joining client receives "Welcome to {world}!" and "Current players: ...",
    /// while the host and other existing clients receive "{name} has joined.".
    /// </summary>
    private void AnnounceVanillaPlayerJoined(long peerId, string name)
    {
        string worldName = MainScene?.WorldName ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(worldName))
        {
            string welcome = $"{VanillaChat.Text("Legacy.LegacyMultiplayer.18")} {worldName}!";
            SendChatMessageToPeer(peerId, welcome, VanillaChat.ServerMessage);
        }
        var names = new List<string> { GetPeerDisplayName(1) };
        foreach (long id in ConnectedPeers)
        {
            if (id == 1) continue;
            if (_peerNames.TryGetValue(id, out string? peerName))
                names.Add(peerName);
        }
        names.Sort(StringComparer.Ordinal);
        SendChatMessageToPeer(peerId,
            VanillaChat.Format("Main.Game.JoinGreeting", string.Join(", ", names)),
            VanillaChat.ServerMessage);

        string joined = VanillaChat.Format("Legacy.LegacyMultiplayer.19", name);
        MainScene?.MainGameUi?.AddChatMessage(joined, VanillaChat.ServerMessage);
        foreach (long other in ConnectedPeers)
        {
            if (other == 1 || other == peerId) continue;
            SendChatMessageToPeer(other, joined, VanillaChat.ServerMessage);
        }
    }

    /// <summary>Reliable late-join bootstrap: clock/weather, existing enemies/bosses, drops, and appearances.</summary>
    private void SendWorldStateTo(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;

        // Host-authoritative world identity: clients with a different seed/evil/difficulty
        // reset their local replica and rejoin automatically before receiving world state.
        RpcId(peerId, "ClientWorldInfo", (long)MainScene.WorldSeed, BiomeDetector.WorldEvil,
            MainScene.WorldDifficulty, MainScene.WorldName ?? string.Empty);
        RpcId(peerId, nameof(ClientClearAllMiningHits));
        RpcId(peerId, nameof(ClientResetBanners));
        foreach (var (item, kills) in MainScene.Persistence.Banners.BannerKills)
            RpcId(peerId, nameof(ClientBannerState), item, kills, MainScene.Player.BannerClaims(item), "", false);

        SendWorldSnapshotToPeer(peerId);
        SendChestSnapshotToPeer(peerId);
        SendDoorSnapshotToPeer(peerId);
        SendWallSnapshotToPeer(peerId);
        SendWallDecorationSnapshotToPeer(peerId);
        SendRelicSnapshotToPeer(peerId);
        SendPaintSnapshotToPeer(peerId);
        SendEchoMonolithSnapshotToPeer(peerId);
        SendWiringSnapshotToPeer(peerId);
        SendFixtureSnapshotToPeer(peerId);
        SendFurnitureSnapshotToPeer(peerId);
        SendStationPylonTorchSnapshotsToPeer(peerId);

        foreach (var (id, entity) in _hostEntities)
        {
            if (!GodotObject.IsInstanceValid(entity) || entity.IsDead || entity.IsQueuedForDeletion()) continue;
            int hp = entity.Health?.CurrentHealth ?? 0;
            int maxHp = entity.Health?.MaxHealth ?? 1;
            bool isBoss = entity is Boss || entity.IsInGroup("boss");
            var (bossPhase, bossState) = ReadBossSyncState(entity);
            RpcId(peerId, "ClientSyncEntity", id, entity.TypeId, entity.GlobalPosition, entity.Rotation.Y, hp, maxHp, isBoss, bossPhase, bossState);
        }
        foreach (var (id, drop) in _hostDrops)
        {
            if (!GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion()) continue;
            if (drop.PrefixId != 0)
                RpcId(peerId, "ClientSpawnDropWithPrefix", id, drop.ItemId, drop.Amount, drop.GlobalPosition, drop.PrefixId);
            else
                RpcId(peerId, "ClientSpawnDrop", id, drop.ItemId, drop.Amount, drop.GlobalPosition);
        }
        foreach (var (id, projectile) in _hostBossProjectiles)
        {
            if (!GodotObject.IsInstanceValid(projectile) || projectile.IsQueuedForDeletion()) continue;
            RpcId(peerId, "ClientSpawnBossProjectile", id, projectile.GlobalPosition, projectile.Velocity,
                projectile.BoltColor, projectile.Damage, projectile.Radius, projectile.LifeSeconds,
                projectile.SpriteName, projectile.SpriteFrames, projectile.SpritePixelWorldSize,
                projectile.SpriteFps);
        }
        foreach (var (id, sentry) in _hostSentries)
        {
            if (!GodotObject.IsInstanceValid(sentry) || sentry.IsQueuedForDeletion()) continue;
            RpcId(peerId, "ClientSpawnSentry", id, sentry.OwnerPeerId, sentry.SentryKind,
                sentry.BaseDamage, sentry.GlobalPosition, sentry.RemainingLifetime);
            SentrySyncSentCount++;
        }
        if (GetTree() != null)
        {
            foreach (var node in GetTree().GetNodesInGroup("portal_gate"))
            {
                if (node is not PortalGate gate || !GodotObject.IsInstanceValid(gate) ||
                    gate.IsNetworkProxy || gate.IsQueuedForDeletion())
                    continue;
                RpcId(peerId, "ClientApplyPortalPlaced", gate.OwnerPeerId, gate.SupportCell,
                    gate.SurfaceNormal, gate.Form, gate.LocalSurfacePoint);
                PortalSyncSentCount++;
            }
        }

        if (MainScene.Player != null)
            _peerAppearances[1] = BuildAppearancePayload(MainScene.Player);
        foreach (var (pid, payload) in _peerAppearances)
        {
            if (pid == peerId) continue;
            RpcId(peerId, "ClientApplyAppearance", pid, payload);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPeerJoined(long peerId, string displayName)
    {
        long localId = Multiplayer.GetUniqueId();
        if (peerId == localId) return;
        string name = SanitizeName(displayName, peerId);
        _peerNames[peerId] = name;
        ConnectedPeers.Add(peerId);
        EnsureRemote(peerId, name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPeerLeft(long peerId)
    {
        ConnectedPeers.Remove(peerId);
        _peerNames.Remove(peerId);
        _peerAppearances.Remove(peerId);
        RemoveRemote(peerId);
    }

    // ── Remote player appearance / equipment sync ───────────────────────

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitAppearance(string payload)
    {
        if (!IsHosting || string.IsNullOrEmpty(payload)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        _peerAppearances[sender] = payload;
        if (!_remotes.ContainsKey(sender))
            EnsureRemote(sender, _peerNames.GetValueOrDefault(sender, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), sender)));
        ApplyRemoteAppearanceLocal(sender, payload);
        if (ConnectedPeers.Count > 1)
            Rpc("ClientApplyAppearance", sender, payload);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyAppearance(long peerId, string payload)
    {
        if (IsHosting || string.IsNullOrEmpty(payload)) return;
        if (peerId == Multiplayer.GetUniqueId()) return;
        _peerAppearances[peerId] = payload;
        if (!_remotes.ContainsKey(peerId))
            EnsureRemote(peerId, _peerNames.GetValueOrDefault(peerId, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), peerId)));
        ApplyRemoteAppearanceLocal(peerId, payload);
    }

    private void ApplyRemoteAppearanceLocal(long peerId, string payload)
    {
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
            avatar.ApplyAppearancePayload(payload);
    }

    private static string BuildAppearancePayload(Player player) =>
        PlayerAppearance.EncodeAppearance(player.Equipment, player.Profile?.ToCharacterStyle(),
            player.AppliedDyeId, player.HairDyeId, player.Team);

    /// <summary>Regression access to the local appearance payload including TeamHairDye/team.</summary>
    public string BuildAppearancePayloadForTest(Player player) => BuildAppearancePayload(player);

    // ── Host-authoritative world identity / seed mismatch reset ─────────

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWorldInfo(long hostSeed, string hostWorldEvil, string hostDifficulty, string hostWorldName)
    {
        if (IsHosting || MainScene == null) return;
        uint seed = unchecked((uint)hostSeed);
        string difficulty = string.IsNullOrEmpty(hostDifficulty) ? "Classic" : hostDifficulty;
        string evil = hostWorldEvil == "Crimson" ? "Crimson" : "Corruption";
        if (MainScene.WorldSeed == seed &&
            string.Equals(BiomeDetector.WorldEvil, evil, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(MainScene.WorldDifficulty, difficulty, StringComparison.OrdinalIgnoreCase))
        {
            WorldInfoSynced = true;
            return;
        }

        WorldResetCount++;
        WorldInfoSynced = false;
        string localWorldName = string.IsNullOrEmpty(MainScene.WorldName) ? "Test" : MainScene.WorldName;
        string address = string.IsNullOrEmpty(_joinAddress) ? "127.0.0.1" : _joinAddress;
        int port = Port;
        GD.Print($"[Multiplayer] World mismatch (local seed={MainScene.WorldSeed}, host seed={seed}, evil={BiomeDetector.WorldEvil}->{evil}, difficulty={MainScene.WorldDifficulty}->{difficulty}); resetting local world and rejoining.");
        WorldFile.ResetWorldForMultiplayer(localWorldName, seed, evil, difficulty);
        Main.SelectedWorldName = localWorldName;
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.ResettingWorld"), clearStatus: false);
        SetPendingJoin(address, port);
        CallDeferred(nameof(ReloadSceneAfterWorldReset));
    }

    private void ReloadSceneAfterWorldReset()
    {
        var tree = GetTree();
        if (tree == null) return;
        // Free the old terrain before the scene reload so its voxel volume is invalidated
        // immediately (cancelling pending voxel mesh tasks cleanly), then reload the scene.
        var terrain = MainScene?.Terrain;
        if (terrain != null && GodotObject.IsInstanceValid(terrain))
            terrain.Free();
        if (IsInstanceValid(tree))
            tree.ReloadCurrentScene();
    }

    // ── Host-authoritative world clock / weather / event snapshots ──────

    private void SendWorldSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var cycle = MainScene.DayCycleNode;
        var events = MainScene.WorldEvents;
        if (cycle == null || events == null) return;
        byte[] dd2Visuals = events.SerializeDd2Visuals(() => ++_nextNetId);
        RpcId(peerId, "ClientWorldSnapshot", (float)cycle.Minutes, cycle.TimeFrozen,
            events.IsRaining, events.IsBloodMoon, events.IsSlimeRain, events.SlimeRainKills,
            events.ActiveInvasion, events.InvasionProgress,
            events.ActiveMoonEvent, events.MoonEventWave, events.MoonEventWaveKills,
            events.MoonEventTotalPoints,
            events.OldOnesArmyTier, events.OldOnesArmyWave, events.OldOnesArmyWaveKills,
            events.OldOnesArmyRequiredKills, events.OldOnesArmyBetweenWaves,
            events.OldOnesArmyWaveDelayLeft, events.OldOnesArmyBossSpawned, dd2Visuals,
            events.IsSolarEclipse, events.IsPartyActive, events.OldOnesArmyTotalKills,
            cycle.MoonPhase);
        WorldSnapshotPacketsSent++;
        SendWeatherSnapshotToPeer(peerId, events);
    }

    private void BroadcastWorldSnapshot()
    {
        if (!IsHosting || MainScene == null || ConnectedPeers.Count <= 1) return;
        var cycle = MainScene.DayCycleNode;
        var events = MainScene.WorldEvents;
        if (cycle == null || events == null) return;
        byte[] dd2Visuals = events.SerializeDd2Visuals(() => ++_nextNetId);
        Rpc("ClientWorldSnapshot", (float)cycle.Minutes, cycle.TimeFrozen,
            events.IsRaining, events.IsBloodMoon, events.IsSlimeRain, events.SlimeRainKills,
            events.ActiveInvasion, events.InvasionProgress,
            events.ActiveMoonEvent, events.MoonEventWave, events.MoonEventWaveKills,
            events.MoonEventTotalPoints,
            events.OldOnesArmyTier, events.OldOnesArmyWave, events.OldOnesArmyWaveKills,
            events.OldOnesArmyRequiredKills, events.OldOnesArmyBetweenWaves,
            events.OldOnesArmyWaveDelayLeft, events.OldOnesArmyBossSpawned, dd2Visuals,
            events.IsSolarEclipse, events.IsPartyActive, events.OldOnesArmyTotalKills,
            cycle.MoonPhase);
        WorldSnapshotPacketsSent++;
        BroadcastWeatherSnapshot(events);
    }

    private void SendWeatherSnapshotToPeer(long peerId, WorldEventManager events)
    {
        RpcId(peerId, "ClientWeatherSnapshot",
            events.IsRaining, events.MaxRaining, events.CloudAlpha, (float)events.RainTime,
            events.WindSpeedCurrent, events.WindSpeedTarget,
            events.SandstormHappening, events.SandstormTimeLeft,
            events.SandstormSeverity, events.SandstormIntendedSeverity,
            events.CloudBackgroundActiveTicks, events.CloudBackgroundAlpha, events.NumClouds,
            events.CoinRain);
        WorldWeatherSnapshotPacketsSent++;
    }

    private void BroadcastWeatherSnapshot(WorldEventManager events)
    {
        Rpc("ClientWeatherSnapshot",
            events.IsRaining, events.MaxRaining, events.CloudAlpha, (float)events.RainTime,
            events.WindSpeedCurrent, events.WindSpeedTarget,
            events.SandstormHappening, events.SandstormTimeLeft,
            events.SandstormSeverity, events.SandstormIntendedSeverity,
            events.CloudBackgroundActiveTicks, events.CloudBackgroundAlpha, events.NumClouds,
            events.CoinRain);
        WorldWeatherSnapshotPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWeatherSnapshot(bool raining, float maxRaining, float cloudAlpha, float rainTime,
        float windCurrent, float windTarget, bool sandstormHappening, int sandstormTimeLeft,
        float sandstormSeverity, float sandstormIntendedSeverity, float cloudBgActiveTicks,
        float cloudBgAlpha, int numClouds, int coinRain)
    {
        if (IsHosting) return;
        MainScene?.WorldEvents?.ApplyNetworkWeatherSnapshot(raining, maxRaining, cloudAlpha, rainTime,
            windCurrent, windTarget, sandstormHappening, sandstormTimeLeft,
            sandstormSeverity, sandstormIntendedSeverity, cloudBgActiveTicks, cloudBgAlpha, numClouds,
            coinRain);
        WorldWeatherSnapshotPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientWorldSnapshot(float minutes, bool timeFrozen, bool raining, bool bloodMoon,
        bool slimeRain, int slimeRainKills, string activeInvasion, int invasionProgress,
        string activeMoonEvent, int moonEventWave, int moonEventKills, int moonEventTotalPoints,
        int oldOnesTier, int oldOnesWave, int oldOnesWaveKills, int oldOnesRequiredKills,
        bool oldOnesBetweenWaves, float oldOnesDelayLeft, bool oldOnesBossSpawned, byte[] dd2VisualData,
        bool solarEclipse, bool partyActive, int oldOnesTotalKills, int moonPhase)
    {
        if (IsHosting) return;
        var events = MainScene?.WorldEvents;
        if (events == null) return;
        events.ApplyNetworkSnapshot(minutes, timeFrozen, raining, bloodMoon,
            slimeRain, slimeRainKills, activeInvasion ?? string.Empty, invasionProgress,
            activeMoonEvent ?? string.Empty, moonEventWave, moonEventKills, moonEventTotalPoints);
        MainScene?.DayCycleNode?.SetMoonPhase(moonPhase);
        events.ApplyNetworkEventFlags(solarEclipse, partyActive);
        events.ApplyOldOnesArmyNetworkState(
            string.Equals(activeInvasion, "OldOnesArmy", StringComparison.Ordinal) ? 1 : 0,
            oldOnesTier, oldOnesWave, oldOnesWaveKills, oldOnesRequiredKills,
            oldOnesBetweenWaves, oldOnesDelayLeft, oldOnesBossSpawned, dd2VisualData);
        events.ApplyOldOnesArmyTotalKills(oldOnesTotalKills);
        WorldSnapshotPacketsReceived++;
    }

    /// <summary>
    /// Client interaction with the Eternia Crystal Stand during the between-wave wait:
    /// route the skip request to the host (vanilla NetMessage 143 / DD2Event.RequestToSkipWaitTime).
    /// </summary>
    public bool RequestDd2SkipWait()
    {
        if (!IsClient) return false;
        var events = MainScene?.WorldEvents;
        if (events == null || events.ActiveInvasion != "OldOnesArmy" || !events.OldOnesArmyBetweenWaves)
            return false;
        if (events.OldOnesArmyWaveDelayLeft <= 1f) return false;
        RpcId(1, "ServerRequestDd2SkipWait");
        Dd2SkipWaitRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDd2SkipWait()
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        Dd2SkipWaitRequestsReceived++;
        var events = MainScene.WorldEvents;
        if (events == null || events.ActiveInvasion != "OldOnesArmy" || !events.OldOnesArmyBetweenWaves)
            return;
        if (!events.TrySkipOldOnesArmyWaveDelay()) return;
        Dd2SkipWaitRequestsAccepted++;
        // The skip response must not depend on the unreliable periodic WorldSnapshot;
        // send a small reliable authority update so the client cuts its delay at once.
        Rpc(nameof(ClientDd2SkipWaitDelay), events.OldOnesArmyWaveDelayLeft);
        BroadcastWorldSnapshot();
        // Also schedule the periodic world snapshot on the next host tick so the
        // updated <=1 s between-wave delay is retransmitted if this unreliable
        // snapshot packet is dropped.
        _worldSyncTimer = WorldSnapshotInterval;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDd2SkipWaitDelay(float delayLeft)
    {
        if (IsHosting) return;
        MainScene?.WorldEvents?.ApplyOldOnesArmyNetworkDelay(delayLeft);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ServerSubmitTransform(Vector3 pos, float yaw)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || !float.IsFinite(pos.Z) || !float.IsFinite(yaw))
            return;
        if (!_remotes.ContainsKey(sender))
            GD.Print($"[Multiplayer] First transform from peer {sender} at {pos}");
        EnsureRemote(sender, _peerNames.GetValueOrDefault(sender, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), sender)));
        ApplyRemoteTransformLocal(sender, pos, yaw);
        EnsureRemoteViewer(sender, pos);
        Rpc("ClientApplyTransform", sender, pos, yaw);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientApplyTransform(long peerId, Vector3 pos, float yaw)
    {
        if (peerId == Multiplayer.GetUniqueId()) return;
        EnsureRemote(peerId, _peerNames.GetValueOrDefault(peerId, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), peerId)));
        ApplyRemoteTransformLocal(peerId, pos, yaw);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitVoxelEdit(Vector3I voxelPos, int modelId)
    {
        if (!IsHosting || modelId < 0) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        int previousModel = 0;
        if (modelId == 0 && MainScene?.Terrain != null)
        {
            using (var tool = MainScene.Terrain.GetVoxelTool())
            {
                if (tool != null) previousModel = (int)tool.GetVoxel(voxelPos);
            }
            if (previousModel > 0 && MainScene.MiningSystem != null)
            {
                string blockId = Blocks.Id(previousModel);
                bool protectedBlock = !Blocks.IsCuttableModel(previousModel) &&
                    (MiningSystem.RequiresPickPowerGate(blockId, voxelPos) ||
                     !MiningSystem.CanKillTileAt(MainScene, MainScene.Terrain, voxelPos, blockId));
                // Host-authoritative check: clients may not delete pick-power protected
                // tiles (hardmode ores, dungeon bricks, Lihzahrd brick, etc.) unless the
                // host has observed >=100 accumulated authorized mining hit damage for
                // that cell from replicated client hits.
                if (protectedBlock && MainScene.MiningSystem.GetBlockDamage(voxelPos) < 100)
                {
                    RpcId(sender, nameof(ClientVoxelEditRejected), voxelPos, previousModel);
                    VoxelEditRejectionsSent++;
                    return;
                }
            }
        }
        GD.Print($"[Multiplayer] Peer {sender} edited voxel {voxelPos} -> {modelId}");
        // Applying the edit on the host VoxelTerrain triggers
        // VoxelTerrainMultiplayerSynchronizer.send_area(), which broadcasts the
        // compressed edited area to every remote VoxelViewer in range.
        ApplyVoxelEditLocal(voxelPos, modelId);
        if (modelId == 0)
        {
            BroadcastMiningBlockHitClear(sender, voxelPos);
            if (previousModel > 0 && MainScene?.Terrain != null && !Blocks.IsCuttableModel(previousModel))
            {
                string brokenBlock = Blocks.Id(previousModel);
                string? dropId = Blocks.DropItemId(brokenBlock);
                if (!string.IsNullOrEmpty(dropId))
                {
                    Vector3 dropPos = MainScene.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
                    MainScene.SpawnManager?.SpawnDroppedItem(dropId, 1, dropPos);
                }
            }
        }
        if (MainScene?.VoxelSync == null)
            Rpc("ClientApplyVoxelEdit", voxelPos, modelId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientVoxelEditRejected(Vector3I voxelPos, int modelId)
    {
        if (IsHosting || MainScene?.Terrain == null) return;
        VoxelEditRejectionsReceived++;
        ApplyVoxelEditLocal(voxelPos, modelId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyVoxelEdit(Vector3I voxelPos, int modelId)
    {
        ApplyVoxelEditLocal(voxelPos, modelId);
    }

    // ── Local entry points ─────────────────────────────────────────────

    /// <summary>Broadcast a voxel change made locally (mining, placing, tree felling, fluids).</summary>
    public void NotifyLocalVoxelEdit(Vector3I voxelPos, int modelId)
    {
        if (!SessionActive) return;
        if (modelId == 0)
            MainScene?.MiningSystem?.ClearBlockDamage(voxelPos);
        if (IsHosting)
        {
            // Host edits already go through VoxelTool -> VoxelTerrain.post_edit_area(),
            // which the voxel synchronizer replicates automatically.
            if (modelId == 0)
                BroadcastMiningBlockHitClear(0, voxelPos);
            if (MainScene?.VoxelSync == null)
                Rpc("ClientApplyVoxelEdit", voxelPos, modelId);
        }
        else
        {
            RpcId(1, "ServerSubmitVoxelEdit", voxelPos, modelId);
        }
    }

    /// <summary>Backwards-compatible alias used by older integration checks.</summary>
    public void ApplyVoxelEditFromPeer(Vector3I voxelPos, int modelId) => NotifyLocalVoxelEdit(voxelPos, modelId);

    // ── Mining hit sync (vanilla NetMessage 125 / GetOtherPlayersPickTile) ──

    /// <summary>
    /// Local block pick/axe strike entry point. Clients send a validated hit request to
    /// the host; the host relays authoritative per-strike damage to every other client
    /// (and applies its own remote visual) while local clients apply the incoming damage
    /// to their MiningSystem hit layer for progressive cracks/dust.
    /// </summary>
    public void NotifyLocalMiningBlockHit(Vector3I voxelPos, int mode, string toolId, int damage)
    {
        if (!SessionActive || damage <= 0) return;
        if (IsHosting)
        {
            BroadcastMiningBlockHitToClients(0, voxelPos, damage);
            return;
        }
        if (!IsClient || string.IsNullOrEmpty(toolId)) return;
        SendMiningToolStateIfChanged();
        RpcId(1, nameof(ServerSubmitMiningBlockHit), voxelPos, mode, toolId);
        MiningBlockHitRequestsSent++;
    }

    public void NotifyLocalMiningWallHit(Vector3I solidCell, Vector3I normal, string toolId, int damage)
    {
        if (!SessionActive || damage <= 0 || !WallSystem.IsUnitAxis(normal)) return;
        if (IsHosting)
        {
            BroadcastMiningWallHitToClients(0, solidCell, normal, damage);
            return;
        }
        if (!IsClient || string.IsNullOrEmpty(toolId)) return;
        SendMiningToolStateIfChanged();
        RpcId(1, nameof(ServerSubmitMiningWallHit), solidCell, normal, toolId);
        MiningWallHitRequestsSent++;
    }

    private void BroadcastMiningBlockHitToClients(long exceptPeer, Vector3I voxelPos, int damage)
    {
        if (!IsHosting || damage <= 0) return;
        int sent = 0;
        foreach (long peer in ConnectedPeers)
        {
            if (peer <= 1 || peer == exceptPeer) continue;
            RpcId(peer, nameof(ClientMiningBlockHit), voxelPos, damage);
            sent++;
        }
        if (sent > 0) MiningBlockHitPacketsSent++;
    }

    private void BroadcastMiningWallHitToClients(long exceptPeer, Vector3I solid, Vector3I normal, int damage)
    {
        if (!IsHosting || damage <= 0) return;
        int sent = 0;
        foreach (long peer in ConnectedPeers)
        {
            if (peer <= 1 || peer == exceptPeer) continue;
            RpcId(peer, nameof(ClientMiningWallHit), solid, normal, damage);
            sent++;
        }
        if (sent > 0) MiningWallHitPacketsSent++;
    }

    /// <summary>
    /// Client inventory snapshot request: selected hotbar index plus occupied main slots
    /// (slot:itemId:amount, comma-separated). The host validates and stores this as the
    /// peer's authoritative mining inventory ledger instead of trusting per-hit tool sets.
    /// </summary>
    private static string BuildMiningInventoryPayload(Player player)
    {
        int selected = Math.Clamp(player.Inventory.SelectedIndex, 0, Inventory.HotbarSize - 1);
        var parts = new List<string>();
        for (int i = 0; i < Inventory.MainSlots; i++)
        {
            var stack = player.Inventory.Main[i];
            if (stack == null || stack.IsEmpty || stack.Amount <= 0 || string.IsNullOrEmpty(stack.ItemId))
                continue;
            parts.Add($"{i}:{stack.ItemId}:{stack.Amount}");
        }
        return $"{selected}|{string.Join(",", parts)}";
    }

    private static bool TryParseMiningInventoryPayload(string? payload, out int selectedIndex,
        out Dictionary<int, MiningInventorySlot> slots)
    {
        selectedIndex = 0;
        slots = new Dictionary<int, MiningInventorySlot>();
        if (string.IsNullOrEmpty(payload) || payload.Length > 8192) return false;
        int sep = payload.IndexOf('|');
        if (sep < 0) return false;
        if (!int.TryParse(payload[..sep], out selectedIndex)) return false;
        if (selectedIndex < 0 || selectedIndex >= Inventory.HotbarSize) return false;
        string list = payload[(sep + 1)..];
        if (list.Length == 0) return true;
        foreach (string entry in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] fields = entry.Split(':');
            if (fields.Length != 3) return false;
            if (!int.TryParse(fields[0], out int slotIndex)) return false;
            if (slotIndex < 0 || slotIndex >= Inventory.MainSlots) return false;
            if (slots.ContainsKey(slotIndex)) return false;
            string itemId = fields[1];
            if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return false;
            if (!int.TryParse(fields[2], out int amount) || amount <= 0) return false;
            int maxStack = Math.Max(1, ItemRegistry.Get(itemId).MaxStack);
            if (amount > maxStack) return false;
            slots[slotIndex] = new MiningInventorySlot(itemId, amount);
            if (slots.Count > Inventory.MainSlots) return false;
        }
        return true;
    }

    private void SendMiningToolStateIfChanged()
    {
        if (IsHosting || Player == null || !GodotObject.IsInstanceValid(Player) || !HandshakeCompleted)
            return;
        string payload = BuildMiningInventoryPayload(Player);
        if (payload == _lastSentMiningToolState) return;
        _lastSentMiningToolState = payload;
        RpcId(1, nameof(ServerSubmitMiningInventoryState), payload);
        MiningToolStatePacketsSent++;
    }

    /// <summary>Force-send the local mining inventory snapshot (tests/after inventory mutation).</summary>
    public void ForceMiningToolStateSyncForTest()
    {
        if (IsHosting || Player == null || !GodotObject.IsInstanceValid(Player) || !HandshakeCompleted)
            return;
        string payload = BuildMiningInventoryPayload(Player);
        if (payload == _lastSentMiningToolState && _lastSentMiningToolState.Length > 0) return;
        _lastSentMiningToolState = payload;
        RpcId(1, nameof(ServerSubmitMiningInventoryState), payload);
        MiningToolStatePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitMiningInventoryState(string payload)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        if (!TryParseMiningInventoryPayload(payload, out int selectedIndex, out var slots))
        {
            MiningToolStateRejectionsSent++;
            return;
        }
        _peerMiningToolStates[sender] = new MiningToolState(selectedIndex, slots);
        MiningToolStatePacketsReceived++;
    }

    private bool ValidateMiningToolOwnership(long sender, string toolId)
    {
        if (!_peerMiningToolStates.TryGetValue(sender, out var state)) return false;
        return state.CanUseSelectedTool(toolId);
    }

    private bool ValidateMiningReach(long sender, string toolId, Vector3 targetWorld)
    {
        if (MainScene?.Terrain == null) return false;
        if (!_remotes.TryGetValue(sender, out var avatar) || !GodotObject.IsInstanceValid(avatar))
            return false;
        Vector3 origin = avatar.TargetPosition;
        if (origin == Vector3.Zero) return false;
        // Host does not decode full remote accessory state for every hit; allow the maximum
        // vanilla tileRangeX accessory bonus (Toolbox +1 and Extendo/Architect/Hand +3) plus
        // 2 blocks of body/network interpolation tolerance.
        const float BaseReachBlocks = 36f;
        const float MaxTileRangeXBonusBlocks = 4f;
        const float ToleranceBlocks = 2f;
        float maxBlocks = BaseReachBlocks + MaxTileRangeXBonusBlocks +
            MiningSystem.GetToolTileBoost(toolId) + ToleranceBlocks;
        float distanceBlocks = origin.DistanceTo(targetWorld) / Constants.BlockSize;
        return distanceBlocks <= maxBlocks;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitMiningBlockHit(Vector3I voxelPos, int mode, string toolId)
    {
        if (!IsHosting || MainScene?.Terrain == null || MainScene.MiningSystem == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        MiningBlockHitRequestsReceived++;
        if ((mode != 0 && mode != 1) || string.IsNullOrEmpty(toolId))
        {
            MiningHitRejectionsSent++;
            return;
        }
        if (!ValidateMiningToolOwnership(sender, toolId))
        {
            MiningOwnershipRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        Vector3 targetWorld = MainScene.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        if (!ValidateMiningReach(sender, toolId, targetWorld))
        {
            MiningDistanceRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        int model;
        using (var tool = MainScene.Terrain.GetVoxelTool())
        {
            if (tool == null)
            {
                MiningHitRejectionsSent++;
                return;
            }
            model = (int)tool.GetVoxel(voxelPos);
        }
        if (model <= 0)
        {
            MiningHitRejectionsSent++;
            return;
        }
        string blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air" ||
            !MiningSystem.CanKillTileAt(MainScene, MainScene.Terrain, voxelPos, blockId))
        {
            MiningHitRejectionsSent++;
            return;
        }
        int tileId = Blocks.TileId(blockId);
        var context = MiningSystem.MiningHitContext.ForVoxel(voxelPos);
        int damage;
        if (mode == 0)
        {
            bool shovel = MiningSystem.IsShovelTool(toolId);
            int pickPower = shovel
                ? MiningSystem.GravediggerShovelPickPower
                : MiningSystem.GetPickaxePower(toolId);
            if (pickPower <= 0 || Blocks.IsTreeTrunk(blockId) || MiningSystem.IsAxeTile(tileId) ||
                (shovel && !MiningSystem.CanBeDugByShovel(tileId)))
            {
                MiningHitRejectionsSent++;
                return;
            }
            damage = MiningSystem.GetPickaxeDamageForBlock(blockId, pickPower, context);
        }
        else
        {
            int axePower = MiningSystem.GetAxePower(toolId);
            if (axePower <= 0 || !(Blocks.IsTreeTrunk(blockId) || MiningSystem.IsAxeTile(tileId)))
            {
                MiningHitRejectionsSent++;
                return;
            }
            damage = MiningSystem.GetAxeDamageForBlock(blockId, axePower, context);
        }
        if (damage <= 0)
        {
            MiningHitRejectionsSent++;
            return;
        }
        if (MainScene.MiningSystem.ReceiveRemoteBlockHit(MainScene.Terrain, voxelPos, damage))
        {
            MiningBlockHitVisualsApplied++;
            LastRemoteMiningBlockCell = voxelPos;
            LastRemoteMiningBlockDamage = damage;
        }
        BroadcastMiningBlockHitToClients(sender, voxelPos, damage);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitMiningWallHit(Vector3I solid, Vector3I normal, string toolId)
    {
        if (!IsHosting || MainScene?.Walls == null || MainScene.Terrain == null ||
            MainScene.MiningSystem == null)
            return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        MiningWallHitRequestsReceived++;
        if (!WallSystem.IsUnitAxis(normal) || string.IsNullOrEmpty(toolId))
        {
            MiningHitRejectionsSent++;
            return;
        }
        if (!ValidateMiningToolOwnership(sender, toolId))
        {
            MiningOwnershipRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        int hammerPower = MiningSystem.GetHammerPower(toolId);
        if (hammerPower <= 0 || !MainScene.Walls.HasWall(solid, normal) ||
            !MainScene.Walls.CanPlayerSmashWall(solid, normal))
        {
            MiningHitRejectionsSent++;
            return;
        }
        Vector3 wallWorld = MiningSystem.WallFaceCenterWorld(MainScene.Terrain, solid, normal);
        if (!ValidateMiningReach(sender, toolId, wallWorld))
        {
            MiningDistanceRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        string wallId = MainScene.Walls.GetWallId(solid, normal);
        if (string.IsNullOrEmpty(wallId) || !WallCatalog.TryGetWallId(wallId, out _))
        {
            MiningHitRejectionsSent++;
            return;
        }
        int damage = MiningSystem.GetHammerWallDamage(hammerPower);
        if (damage <= 0)
        {
            MiningHitRejectionsSent++;
            return;
        }
        int previous = MainScene.MiningSystem.GetWallDamage(solid, normal);
        if (previous + damage >= 100)
            _clientWallBreakAuthorized[(solid, normal)] = wallId;
        if (MainScene.MiningSystem.ReceiveRemoteWallHit(MainScene.Terrain, MainScene.Walls, solid, normal, damage))
        {
            MiningWallHitVisualsApplied++;
            LastRemoteMiningWallCell = solid;
            LastRemoteMiningWallNormal = normal;
            LastRemoteMiningWallDamage = damage;
        }
        BroadcastMiningWallHitToClients(sender, solid, normal, damage);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientMiningBlockHit(Vector3I voxelPos, int damage)
    {
        if (IsHosting || damage <= 0 || MainScene?.Terrain == null ||
            MainScene.MiningSystem == null)
            return;
        MiningBlockHitPacketsReceived++;
        LastRemoteMiningBlockCell = voxelPos;
        LastRemoteMiningBlockDamage = damage;
        if (MainScene.MiningSystem.ReceiveRemoteBlockHit(MainScene.Terrain, voxelPos, damage))
            MiningBlockHitVisualsApplied++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientMiningWallHit(Vector3I solid, Vector3I normal, int damage)
    {
        if (IsHosting || damage <= 0 || MainScene?.Terrain == null ||
            MainScene.Walls == null || MainScene.MiningSystem == null)
            return;
        MiningWallHitPacketsReceived++;
        LastRemoteMiningWallCell = solid;
        LastRemoteMiningWallNormal = normal;
        LastRemoteMiningWallDamage = damage;
        if (MainScene.MiningSystem.ReceiveRemoteWallHit(MainScene.Terrain, MainScene.Walls, solid, normal, damage))
            MiningWallHitVisualsApplied++;
    }

    private void BroadcastMiningBlockHitClear(long exceptPeer, Vector3I voxelPos)
    {
        if (!IsHosting) return;
        int sent = 0;
        foreach (long peer in ConnectedPeers)
        {
            if (peer <= 1 || peer == exceptPeer) continue;
            RpcId(peer, nameof(ClientClearMiningBlockHit), voxelPos);
            sent++;
        }
        if (sent > 0) MiningHitClearPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientClearMiningBlockHit(Vector3I voxelPos)
    {
        if (IsHosting || MainScene?.MiningSystem == null) return;
        MiningHitClearPacketsReceived++;
        MainScene.MiningSystem.ClearBlockDamage(voxelPos);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientClearAllMiningHits()
    {
        if (IsHosting || MainScene?.MiningSystem == null) return;
        MiningHitClearPacketsReceived++;
        MainScene.MiningSystem.ClearAllTransientHits();
    }

    private void ApplyHostEntityDamage(long netId, int amount, int damageType)
    {
        if (!IsHosting) return;
        if (!_hostEntities.TryGetValue(netId, out var entity) || !GodotObject.IsInstanceValid(entity) || entity.IsDead)
            return;
        entity.TakeDamage(Mathf.Max(1, amount), Vector3.Zero, 2f, (DamageType)Mathf.Clamp(damageType, 0, 6));
    }

    private readonly record struct BossSyncState(int Phase, int State);

    /// <summary>Compact boss AI phase + type-specific sub-state for network replication.</summary>
    private static BossSyncState ReadBossSyncState(Entity entity)
    {
        if (entity is not Boss boss) return default;
        int phase = boss.Phases != null && boss.Phases.Length > 0 ? boss.CurrentPhaseIndex : 0;
        int primary = 0, secondary = 0;
        bool phase2 = false, enraged = false;
        switch (boss.TypeId)
        {
            case "EyeOfCthulhu":
                primary = boss.EyeState; secondary = boss.EyeSubState; phase2 = boss.EyePhase2; break;
            case "BrainOfCthulhu":
                primary = boss.BrainAiState; phase2 = boss.BrainPhase2; break;
            case "KingSlime":
                primary = boss.KingSlimeState; break;
            case "QueenBee":
                primary = boss.QueenBeeState; enraged = boss.QueenBeeEnraged; break;
            case "Skeletron":
                primary = boss.SkeletronState; break;
            case "DungeonGuardian":
                primary = boss.DungeonGuardianState; break;
            case "Retinazer":
                primary = boss.RetinazerAiState; secondary = boss.RetinazerSubState; phase2 = boss.RetinazerPhase2Active; break;
            case "Spazmatism":
                primary = boss.SpazmatismAiState; secondary = boss.SpazmatismSubState; phase2 = boss.SpazmatismPhase2Active; break;
            case "SkeletronPrime":
                primary = boss.SkeletronPrimeHeadState; enraged = boss.SkeletronPrimeDayEnraged; break;
            case "Plantera":
                primary = boss.PlanteraEnraged ? 1 : 0; phase2 = boss.PlanteraPhase2Started; break;
            case "Golem":
                primary = boss.GolemState; break;
            case "DukeFishron":
                primary = boss.DukeFishronState; phase2 = boss.DukeFishronFinalPhase; break;
            case "LunaticCultist":
                primary = boss.CultistAiState; enraged = boss.CultistRitualActive; break;
            case "EmpressOfLight":
                primary = boss.EmpressState; phase2 = boss.EmpressPhase2; enraged = boss.EmpressEnraged; break;
            case "QueenSlime":
                primary = boss.QueenSlimeState; secondary = boss.QueenSlimeSubState; phase2 = boss.QueenSlimePhase2; break;
            case "Deerclops":
                primary = boss.DeerclopsState; break;
            case "Betsy":
                primary = boss.BetsyState; break;
            case "MoonLord":
                phase2 = boss.CurrentPhaseIndex > 0; break;
        }
        if (phase2 && phase < 1) phase = 1;
        if (boss.CurrentPhaseIndex > phase) phase = boss.CurrentPhaseIndex;
        int state = (primary & 0xFF) | ((secondary & 0xFF) << 8);
        if (phase2) state |= 1 << 16;
        if (enraged) state |= 1 << 17;
        return new BossSyncState(phase, state);
    }

    private void BroadcastEntityState(long netId, Entity entity)
    {
        if (!IsHosting || !GodotObject.IsInstanceValid(entity)) return;
        if (ConnectedPeers.Count <= 1) return;
        int hp = entity.Health?.CurrentHealth ?? 0;
        int maxHp = entity.Health?.MaxHealth ?? 1;
        bool isBoss = entity is Boss || entity.IsInGroup("boss");
        var (bossPhase, bossState) = ReadBossSyncState(entity);
        Rpc("ClientSyncEntity", netId, entity.TypeId, entity.GlobalPosition, entity.Rotation.Y, hp, maxHp, isBoss, bossPhase, bossState);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestEntityDamage(long netId, int amount, int damageType)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.TryGetValue(sender, out var avatar)) return;
        if (!Enum.IsDefined(typeof(DamageType), damageType)) return;
        int clampedAmount = Math.Clamp(amount, 1, 10000);
        BannerAttacker = _peerNames.GetValueOrDefault(sender);
        BannerAttackPosition = avatar.TargetPosition;
        try { ApplyHostEntityDamage(netId, clampedAmount, damageType); }
        finally { BannerAttacker = null; BannerAttackPosition = null; }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestBossSpawn(string typeId)
    {
        if (!IsHosting || string.IsNullOrEmpty(typeId)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.ContainsKey(sender)) return;
        bool validBoss = BossCatalog.TryGet(typeId, out _) ||
            typeId is "EyeOfCthulhu" or "KingSlime" or "Skeletron" or "WallOfFlesh" or "MoonLord";
        if (!validBoss) return;
        MainScene?.SpawnManager?.SpawnBossNearPlayer(typeId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSyncEntity(long netId, string typeId, Vector3 pos, float yaw, int health, int maxHealth, bool isBoss,
        int bossPhase, int bossState)
    {
        if (IsHosting) return;
        var proxy = EnsureProxy(netId, typeId, isBoss);
        proxy.ApplyNetworkState(pos, yaw, health, maxHealth, bossPhase, bossState);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveEntity(long netId)
    {
        if (_proxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
            proxy.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnDrop(long netId, string itemId, int amount, Vector3 pos) =>
        SpawnClientDropProxy(netId, itemId, amount, pos, 0);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnDropWithPrefix(long netId, string itemId, int amount, Vector3 pos, int prefixId) =>
        SpawnClientDropProxy(netId, itemId, amount, pos, prefixId);

    private void SpawnClientDropProxy(long netId, string itemId, int amount, Vector3 pos, int prefixId)
    {
        if (_dropProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.PrefixId = prefixId;
            existing.SetWorldPosition(pos);
            return;
        }
        var parent = (Node)MainScene ?? this;
        var drop = new NetworkDropProxy
        {
            Name = $"NetDrop_{netId}",
            NetId = netId,
            ItemId = itemId,
            Amount = amount,
            PrefixId = prefixId,
            Position = pos,
            Network = this,
        };
        parent.AddChild(drop);
        _dropProxies[netId] = drop;
    }

    /// <summary>
    /// Batched binary snapshot of all live enemies/bosses and dropped items. Sent once per
    /// tick over Unreliable instead of per-entity/per-drop Reliable polling RPCs.
    /// </summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientEntitySnapshot(byte[] data)
    {
        if (IsHosting || data == null || data.Length < 8) return;
        try
        {
            using var ms = new MemoryStream(data, writable: false);
            using var br = new BinaryReader(ms);
            int entityCount = br.ReadInt32();
            for (int i = 0; i < entityCount; i++)
            {
                long netId = br.ReadInt64();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float yaw = br.ReadSingle();
                int hp = br.ReadInt32();
                int maxHp = br.ReadInt32();
                int bossPhase = br.ReadInt32();
                int bossState = br.ReadInt32();
                if (_proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
                    proxy.ApplyNetworkState(pos, yaw, hp, maxHp, bossPhase, bossState);
            }
            int dropCount = br.ReadInt32();
            for (int i = 0; i < dropCount; i++)
            {
                long netId = br.ReadInt64();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                if (_dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop))
                    drop.SetWorldPosition(pos);
            }
            EntitySnapshotPacketsReceived++;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Ignored malformed entity snapshot: {ex.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientSyncDrop(long netId, Vector3 pos)
    {
        if (_dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop))
            drop.SetWorldPosition(pos);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveDrop(long netId)
    {
        if (_dropProxies.Remove(netId, out var drop) && GodotObject.IsInstanceValid(drop))
            drop.QueueFree();
    }

    private NetworkEntityProxy EnsureProxy(long netId, string typeId, bool isBoss)
    {
        if (_proxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
            return existing;
        var parent = (Node)MainScene ?? this;
        var proxy = new NetworkEntityProxy
        {
            Name = $"NetEntity_{netId}",
            NetId = netId,
            TypeId = typeId,
            IsBoss = isBoss,
            Network = this,
        };
        parent.AddChild(proxy);
        _proxies[netId] = proxy;
        return proxy;
    }

    private void ClearNetworkEntityMirrors()
    {
        foreach (var proxy in _proxies.Values)
            if (GodotObject.IsInstanceValid(proxy)) proxy.QueueFree();
        _proxies.Clear();
        foreach (var drop in _dropProxies.Values)
            if (GodotObject.IsInstanceValid(drop)) drop.QueueFree();
        _dropProxies.Clear();
        foreach (var projectile in _bossProjectileProxies.Values)
            if (GodotObject.IsInstanceValid(projectile)) projectile.QueueFree();
        _bossProjectileProxies.Clear();
        MainScene?.WorldEvents?.ClearDd2NetworkVisuals();
    }

    private void SyncHostWorldEntities()
    {
        if (!IsHosting) return;
        List<long>? deadEntities = null;
        foreach (var (id, entity) in _hostEntities)
        {
            if (!GodotObject.IsInstanceValid(entity) || entity.IsDead || entity.IsQueuedForDeletion())
            {
                deadEntities ??= new();
                deadEntities.Add(id);
            }
        }
        if (deadEntities != null)
        {
            foreach (long id in deadEntities)
            {
                _hostEntities.Remove(id);
                if (ConnectedPeers.Count > 1) Rpc("ClientRemoveEntity", id);
            }
        }
        List<long>? removedDrops = null;
        foreach (var (id, drop) in _hostDrops)
        {
            if (!GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion())
            {
                removedDrops ??= new();
                removedDrops.Add(id);
            }
        }
        if (removedDrops != null)
        {
            foreach (long id in removedDrops)
            {
                _hostDrops.Remove(id);
                if (ConnectedPeers.Count > 1) Rpc("ClientRemoveDrop", id);
            }
        }
        List<long>? removedProjectiles = null;
        foreach (var (id, projectile) in _hostBossProjectiles)
        {
            if (GodotObject.IsInstanceValid(projectile) && !projectile.IsQueuedForDeletion()) continue;
            removedProjectiles ??= new();
            removedProjectiles.Add(id);
        }
        if (removedProjectiles != null)
        {
            foreach (long id in removedProjectiles)
            {
                _hostBossProjectiles.Remove(id);
                if (ConnectedPeers.Count > 1)
                {
                    Rpc("ClientRemoveBossProjectile", id);
                    BossProjectileRemovePacketsSent++;
                }
            }
        }
        List<long>? removedSentries = null;
        foreach (var (id, sentry) in _hostSentries)
        {
            if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion()) continue;
            removedSentries ??= new List<long>();
            removedSentries.Add(id);
        }
        if (removedSentries != null)
        {
            foreach (long id in removedSentries)
            {
                if (!_hostSentries.Remove(id)) continue;
                if (ConnectedPeers.Count > 1)
                {
                    Rpc("ClientRemoveSentry", id);
                    SentryRemovePacketsSent++;
                }
            }
        }

        if (ConnectedPeers.Count > 1 && (_hostEntities.Count > 0 || _hostDrops.Count > 0))
            Rpc("ClientEntitySnapshot", BuildEntitySnapshot());
    }

    private byte[] BuildEntitySnapshot()
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        var liveEntities = new List<(long Id, Entity Entity)>();
        foreach (var (id, entity) in _hostEntities)
            if (GodotObject.IsInstanceValid(entity) && !entity.IsDead && !entity.IsQueuedForDeletion())
                liveEntities.Add((id, entity));
        bw.Write(liveEntities.Count);
        foreach (var (id, entity) in liveEntities)
        {
            Vector3 pos = entity.GlobalPosition;
            bw.Write(id);
            bw.Write(pos.X);
            bw.Write(pos.Y);
            bw.Write(pos.Z);
            bw.Write(entity.Rotation.Y);
            bw.Write(entity.Health?.CurrentHealth ?? 0);
            bw.Write(entity.Health?.MaxHealth ?? 1);
            var (bossPhase, bossState) = ReadBossSyncState(entity);
            bw.Write(bossPhase);
            bw.Write(bossState);
        }

        var liveDrops = new List<(long Id, DroppedItem Drop)>();
        foreach (var (id, drop) in _hostDrops)
            if (GodotObject.IsInstanceValid(drop) && !drop.IsQueuedForDeletion())
                liveDrops.Add((id, drop));
        bw.Write(liveDrops.Count);
        foreach (var (id, drop) in liveDrops)
        {
            Vector3 pos = drop.GlobalPosition;
            bw.Write(id);
            bw.Write(pos.X);
            bw.Write(pos.Y);
            bw.Write(pos.Z);
        }
        bw.Flush();
        return ms.ToArray();
    }

    public long FindProxyByType(string typeId)
    {
        foreach (var (id, proxy) in _proxies)
            if (GodotObject.IsInstanceValid(proxy) && proxy.TypeId == typeId) return id;
        return 0;
    }

    public bool HasProxy(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy);

    public int GetProxyHealth(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.Health : 0;

    public int GetProxyMaxHealth(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.MaxHealth : 0;

    public Vector3 GetProxyPosition(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.GlobalPosition : Vector3.Zero;

    public int GetProxyBossPhase(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossPhaseIndex : 0;

    public int GetProxyBossState(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossStateCode : 0;

    public int GetProxyBossPhaseChangeEvents(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossPhaseChangeEvents : 0;

    public string GetProxyBossPhaseLabel(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossPhaseLabel : string.Empty;

    public bool GetProxyBossPhaseVisualActive(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) && proxy.BossPhaseVisualActive;

    public long FirstDropNetId()
    {
        foreach (var id in _dropProxies.Keys) return id;
        return 0;
    }

    public string GetDropItemId(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.ItemId : string.Empty;

    public bool HasDropProxy(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop);

    public long FindDropByItem(string itemId)
    {
        foreach (var (id, drop) in _dropProxies)
            if (GodotObject.IsInstanceValid(drop) && drop.ItemId == itemId) return id;
        return 0;
    }

    public int GetDropAmount(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.Amount : 0;

    public Vector3 GetDropPosition(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.GlobalPosition : Vector3.Zero;

    public string GetRemoteAppearancePayload(long peerId) =>
        _peerAppearances.TryGetValue(peerId, out var payload) ? payload : string.Empty;

    public bool RemoteAvatarUsesHd2d(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar) && avatar.UsesHd2d;

    private void ApplyVoxelEditLocal(Vector3I voxelPos, int modelId)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
        {
            _pendingRemoteEdits.Add((voxelPos, modelId));
            return;
        }
        var area = new Aabb((Vector3)voxelPos, Vector3.One);
        if (tool.IsAreaEditable(area))
        {
            tool.SetVoxel(voxelPos, (ulong)modelId);
            MainScene?.Persistence?.RecordVoxelEdit(voxelPos, modelId);
            MainScene?.MossSystem?.NotifyBlockChanged(voxelPos, modelId);
            MainScene?.Trees?.NotifyBlockChanged(voxelPos, modelId);
            if (modelId == 0)
            {
                MainScene.MiningSystem?.ClearBlockDamage(voxelPos);
                if (IsHosting) ApplyHostVoxelRemovalSideEffects(voxelPos);
            }
            if (MainScene.Terrain != null)
            {
                if (modelId == 0)
                    FallingBlockSystem.Ensure(MainScene).NotifyTerrainChanged(tool, voxelPos);
                else
                    FallingBlockSystem.Ensure(MainScene).NotifyPlacedBlock(tool, voxelPos);
            }
        }
        else
        {
            _pendingRemoteEdits.Add((voxelPos, modelId));
        }
    }

    private void ApplyHostVoxelRemovalSideEffects(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        var paint = WorldPaint.GetBlock(MainScene, voxelPos);
        if (paint.Color != 0 || paint.Coating != 0)
        {
            WorldPaint.ClearBlock(MainScene, voxelPos);
            NotifyHostPaintBlockChanged(voxelPos);
        }
        // Client-authoritative voxel removal can remove the support under a floor model;
        // run host framing/support loss here so display content drops/removals replicate.
        PlacedHouseItem.FloorSupportChanged(MainScene, voxelPos);
        if (MainScene.Walls == null) return;
        var removed = MainScene.Walls.RemoveBacking(voxelPos);
        foreach (var (solid, normal) in removed)
            NotifyHostWallRemoved(solid, normal);
    }

    public void AppendRemotePlayerPositions(List<Vector3> positions)
    {
        if (positions == null || _remotes.Count == 0) return;
        foreach (var avatar in _remotes.Values)
            if (GodotObject.IsInstanceValid(avatar)) positions.Add(avatar.GlobalPosition);
    }

    public bool HasRemotePlayer(long peerId) => _remotes.ContainsKey(peerId);

    public long GetFirstRemotePeerId()
    {
        foreach (var id in _remotes.Keys) return id;
        return 0;
    }

    public Vector3 GetFirstRemotePosition()
    {
        long id = GetFirstRemotePeerId();
        return id == 0 ? Vector3.Zero : GetRemotePosition(id);
    }

    public Vector3 GetRemotePosition(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar)
            ? avatar.GlobalPosition
            : Vector3.Zero;

    public Vector3 GetRemoteTarget(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar)
            ? avatar.TargetPosition
            : Vector3.Zero;

    public override void _Process(double delta)
    {
        if (!SessionActive)
        {
            if (MainScene != null && MainScene.Player != null)
                Player = MainScene.Player;
            return;
        }

        if (Player == null || !GodotObject.IsInstanceValid(Player))
            Player = MainScene?.Player;
        if (Player != null)
        {
            float dt = (float)delta;
            _syncTimer += dt;
            _transformKeepaliveTimer += dt;
            if (_syncTimer >= TransformSyncInterval)
            {
                _syncTimer = 0f;
                SendLocalTransform();
            }
            _appearanceSyncTimer += dt;
            if (_appearanceSyncTimer >= AppearanceSyncInterval)
            {
                _appearanceSyncTimer = 0f;
                string payload = BuildAppearancePayload(Player);
                if (payload != _localAppearancePayload)
                {
                    _localAppearancePayload = payload;
                    if (IsHosting)
                    {
                        _peerAppearances[1] = payload;
                        if (ConnectedPeers.Count > 1)
                            Rpc("ClientApplyAppearance", 1L, payload);
                    }
                    else if (HandshakeCompleted)
                    {
                        RpcId(1, "ServerSubmitAppearance", payload);
                    }
                }
            }
            if (!IsHosting && HandshakeCompleted)
            {
                _miningToolStateTimer += dt;
                if (_miningToolStateTimer >= MiningToolStateSyncInterval)
                {
                    _miningToolStateTimer = 0f;
                    SendMiningToolStateIfChanged();
                }
            }
        }
        if (IsHosting)
        {
            _entitySyncTimer += (float)delta;
            if (_entitySyncTimer >= 0.1f)
            {
                _entitySyncTimer = 0f;
                SyncHostWorldEntities();
            }
            _worldSyncTimer += (float)delta;
            if (_worldSyncTimer >= WorldSnapshotInterval)
            {
                _worldSyncTimer = 0f;
                BroadcastWorldSnapshot();
            }
        }

        PumpPendingRemoteEdits();
    }

    private bool _hasSentTransform;
    private Vector3 _lastSentTransformPos;
    private float _lastSentTransformYaw;
    private float _transformKeepaliveTimer;

    private void SendLocalTransform()
    {
        if (!IsHosting && !HandshakeCompleted) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 pos = Player.GlobalPosition;
        float yaw = Player.Rotation.Y;
        bool moved = pos.DistanceSquaredTo(_lastSentTransformPos) > 0.0001f ||
            Mathf.Abs(yaw - _lastSentTransformYaw) > 0.005f;
        if (_hasSentTransform && !moved && _transformKeepaliveTimer < 1.0f) return;
        _hasSentTransform = true;
        _lastSentTransformPos = pos;
        _lastSentTransformYaw = yaw;
        _transformKeepaliveTimer = 0f;
        if (IsHosting)
            Rpc("ClientApplyTransform", 1L, pos, yaw);
        else
            RpcId(1, "ServerSubmitTransform", pos, yaw);
    }

    private void PumpPendingRemoteEdits()
    {
        if (_pendingRemoteEdits.Count == 0 || MainScene?.Terrain == null) return;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        for (int i = _pendingRemoteEdits.Count - 1; i >= 0; i--)
        {
            var (pos, modelId) = _pendingRemoteEdits[i];
            if (!tool.IsAreaEditable(new Aabb((Vector3)pos, Vector3.One))) continue;
            tool.SetVoxel(pos, (ulong)modelId);
            MainScene.Persistence?.RecordVoxelEdit(pos, modelId);
            MainScene.MossSystem?.NotifyBlockChanged(pos, modelId);
            MainScene.Trees?.NotifyBlockChanged(pos, modelId);
            if (modelId == 0)
            {
                MainScene.MiningSystem?.ClearBlockDamage(pos);
                if (IsHosting) ApplyHostVoxelRemovalSideEffects(pos);
            }
            if (MainScene.Terrain != null)
            {
                if (modelId == 0)
                    FallingBlockSystem.Ensure(MainScene).NotifyTerrainChanged(tool, pos);
                else
                    FallingBlockSystem.Ensure(MainScene).NotifyPlacedBlock(tool, pos);
            }
            _pendingRemoteEdits.RemoveAt(i);
        }
    }

    private void EnsureRemote(long peerId, string displayName)
    {
        if (_remotes.TryGetValue(peerId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.SetDisplayName(displayName);
            return;
        }
        var parent = (Node)MainScene ?? this;
        var avatar = new RemotePlayerAvatar
        {
            Name = $"RemotePlayer_{peerId}",
            PeerId = peerId,
            DisplayName = SanitizeName(displayName, peerId),
        };
        parent.AddChild(avatar);
        _remotes[peerId] = avatar;
    }

    private void RemoveRemote(long peerId)
    {
        if (!_remotes.Remove(peerId, out var avatar)) return;
        if (GodotObject.IsInstanceValid(avatar))
            avatar.QueueFree();
    }

    private void ClearRemotes()
    {
        foreach (var avatar in _remotes.Values)
            if (GodotObject.IsInstanceValid(avatar)) avatar.QueueFree();
        _remotes.Clear();
    }

    /// <summary>
    /// Create/update the server-side VoxelViewer that represents a remote client.
    /// It requests data block notifications (not visuals/collisions) with the client's
    /// network peer id, so VoxelTerrainMultiplayerSynchronizer streams blocks and
    /// edited areas to that client.
    /// </summary>
    private void EnsureRemoteViewer(long peerId, Vector3 worldPos)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        if (_remoteViewers.TryGetValue(peerId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.GlobalPosition = worldPos;
            return;
        }
        var viewer = new VoxelViewer
        {
            Name = $"RemoteVoxelViewer_{peerId}",
            RequiresDataBlockNotifications = true,
            RequiresVisuals = false,
            RequiresCollisions = false,
            ViewDistance = 128,
            Position = worldPos,
        };
        viewer.SetNetworkPeerId((int)peerId);
        MainScene.AddChild(viewer);
        viewer.GlobalPosition = worldPos;
        _remoteViewers[peerId] = viewer;
    }

    private void RemoveRemoteViewer(long peerId)
    {
        if (!_remoteViewers.Remove(peerId, out var viewer)) return;
        if (!GodotObject.IsInstanceValid(viewer)) return;
        // Detach immediately so VoxelTerrain unregisters the viewer before any edit
        // later in the same frame can try to send an area to this departed peer.
        viewer.GetParent()?.RemoveChild(viewer);
        viewer.QueueFree();
    }

    private void ClearRemoteViewers()
    {
        foreach (var viewer in _remoteViewers.Values)
        {
            if (!GodotObject.IsInstanceValid(viewer)) continue;
            viewer.GetParent()?.RemoveChild(viewer);
            viewer.QueueFree();
        }
        _remoteViewers.Clear();
    }

    private void ApplyRemoteTransformLocal(long peerId, Vector3 pos, float yaw)
    {
        if (!_remotes.TryGetValue(peerId, out var avatar) || !GodotObject.IsInstanceValid(avatar)) return;
        avatar.SetTarget(pos, yaw);
    }

    /// <summary>Optional host-side hook for player chat or command messages submitted over multiplayer.</summary>
    public Func<long, string, bool>? HostChatHandler { get; set; }

    public void SendPlayerChat(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string trimmed = text.Trim();
        if (!SessionActive)
        {
            string localName = SanitizeName(Player?.PlayerName ?? LocalDisplayName, 1);
            MainScene?.MainGameUi?.AddChatMessage($"<{localName}> {trimmed}", Colors.White);
            return;
        }
        if (IsHosting)
            HandleHostPlayerChat(1, trimmed);
        else
            RpcId(1, nameof(RpcSubmitPlayerChat), trimmed);
    }

    public void BroadcastChatMessage(string text, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Color tint = color ?? Colors.White;
        MainScene?.MainGameUi?.AddChatMessage(text, tint);
        if (IsHosting && SessionActive)
            Rpc(nameof(RpcReceiveChatMessage), text, tint.R, tint.G, tint.B);
    }

    public void SendChatMessageToPeer(long peerId, string text, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Color tint = color ?? Colors.White;
        if (peerId == 1 || !SessionActive)
            MainScene?.MainGameUi?.AddChatMessage(text, tint);
        else if (IsHosting)
            RpcId(peerId, nameof(RpcReceiveChatMessage), text, tint.R, tint.G, tint.B);
    }

    public string GetPeerDisplayName(long peerId)
    {
        if (peerId == 1)
            return SanitizeName(Player?.PlayerName ?? LocalDisplayName, 1);
        return _peerNames.TryGetValue(peerId, out string? name) ? name : SanitizeName(null, peerId);
    }

    private void HandleHostPlayerChat(long senderPeerId, string text)
    {
        if (HostChatHandler != null && HostChatHandler(senderPeerId, text))
            return;
        string senderName = GetPeerDisplayName(senderPeerId);
        BroadcastChatMessage($"<{senderName}> {text}", Colors.White);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcSubmitPlayerChat(string text)
    {
        if (!IsHosting || string.IsNullOrWhiteSpace(text)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        HandleHostPlayerChat(sender, text.Trim());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveChatMessage(string text, float r, float g, float b)
    {
        MainScene?.MainGameUi?.AddChatMessage(text, new Color(r, g, b, 1f));
    }

    public bool TryGetPeerPosition(long peerId, out Vector3 position)
    {
        if (peerId == 1 && Player != null)
        {
            position = Player.GlobalPosition;
            return true;
        }
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
        {
            position = avatar.GlobalPosition;
            return true;
        }
        position = Vector3.Zero;
        return false;
    }

    public void SetPeerDisplayName(long peerId, string newName)
    {
        string sanitized = SanitizeName(newName, peerId);
        if (peerId == 1)
        {
            LocalDisplayName = sanitized;
            if (Player != null) Player.PlayerName = sanitized;
        }
        else
        {
            _peerNames[peerId] = sanitized;
        }
    }

    public void SendGrantItemToPeer(long peerId, string itemId, int amount, int prefixId)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveGrantedItem), itemId, amount, prefixId);
    }

    public void SendHealToPeer(long peerId)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveHeal));
    }

    public bool TogglePeerGodmode(long peerId)
    {
        if (!IsHosting || !SessionActive || peerId == 1) return false;
        bool next = !_peerGodmode.GetValueOrDefault(peerId);
        _peerGodmode[peerId] = next;
        RpcId(peerId, nameof(RpcReceiveGodmode), next);
        return next;
    }

    public void SendApplyBuffToPeer(long peerId, string buffId, float duration)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveApplyBuff), buffId, duration);
    }

    public void SendClearBuffsToPeer(long peerId)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveClearBuffs));
    }

    public void SendDamageToPeer(long peerId, int damage)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveAdminDamage), damage);
    }

    public void SendTeleportToPeer(long peerId, Vector3 worldPos)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveAdminTeleport), worldPos);
    }

    public void KickPeer(long peerId, string reason)
    {
        if (!IsHosting || !SessionActive || peerId == 1) return;
        if (!string.IsNullOrWhiteSpace(reason))
            SendChatMessageToPeer(peerId, reason, new Color("ff7b7b"));
        _peer?.DisconnectPeer((int)peerId, false);
    }

    private readonly Dictionary<long, bool> _peerGodmode = new();

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveGrantedItem(string itemId, int amount, int prefixId)
    {
        Player?.Inventory.AddItem(itemId, amount, prefixId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveHeal()
    {
        if (Player == null) return;
        Player.Health = Player.EffectiveMaxHealth;
        Player.Mana = Player.EffectiveMaxMana;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveGodmode(bool enabled)
    {
        if (Player != null) Player.Godmode = enabled;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveApplyBuff(string buffId, float duration)
    {
        Player?.Buffs.ApplyBuff(buffId, duration);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveClearBuffs()
    {
        if (Player == null) return;
        var ids = new List<string>();
        foreach (var b in Player.Buffs.ActiveBuffs) ids.Add(b.BuffId);
        foreach (string id in ids) Player.Buffs.RemoveBuff(id);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveAdminDamage(int damage)
    {
        if (Player == null) return;
        if (damage >= 99999)
        {
            bool prev = Player.Godmode;
            Player.Godmode = false;
            Player.ApplyDrowningDamage(Math.Max(Player.EffectiveMaxHealth + 100, 9999));
            Player.Godmode = prev;
        }
        else
        {
            Player.TakeDamage(damage, Vector3.Up, 6f, DamageType.Contact);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveAdminTeleport(Vector3 worldPos)
    {
        if (Player == null) return;
        Player.Velocity = Vector3.Zero;
        Player.GlobalPosition = worldPos;
    }

    private static string SanitizeName(string? name, long fallbackId)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0) trimmed = string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), fallbackId);
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }

    public override void _ExitTree()
    {
        Disconnect();
        base._ExitTree();
    }
}
