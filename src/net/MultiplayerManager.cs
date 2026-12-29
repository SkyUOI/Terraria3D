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
        _bannerGrants.Remove(id);
        _peerNames.Remove(id);
        _peerMiningToolStates.Remove(id);
        ReleaseAllChestLocksForPeer(id);
        RemoveRemoteViewer(id);
        RemoveRemote(id);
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
        SendWorldStateTo(sender);
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, ConnectedPeers.Count);
        GD.Print($"[Multiplayer] Hello from peer {sender} ({name})");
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
        if (!IsHosting) return;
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

    // ── Host-authoritative enemy / boss / drop sync ─────────────────────

    public void TrackHostEntity(Entity entity)
    {
        if (!IsHosting || entity == null || !GodotObject.IsInstanceValid(entity)) return;
        if (entity.IsInGroup("npc") || entity.IsInGroup("player") || entity is entities.npcs.Npc) return;
        if (entity.HasMeta("net_id")) return;
        long id = ++_nextNetId;
        entity.SetMeta("net_id", id);
        _hostEntities[id] = entity;
        BroadcastEntityState(id, entity);
    }

    public void NotifyEntityDied(Entity entity)
    {
        if (!IsHosting || entity == null) return;
        if (!entity.HasMeta("net_id")) return;
        long id = entity.GetMeta("net_id").AsInt64();
        if (_hostEntities.Remove(id) && ConnectedPeers.Count > 1)
            Rpc("ClientRemoveEntity", id);
    }

    public void TrackHostDrop(DroppedItem drop)
    {
        if (!IsHosting || drop == null || !GodotObject.IsInstanceValid(drop)) return;
        if (drop.HasMeta("net_id")) return;
        long id = ++_nextNetId;
        drop.SetMeta("net_id", id);
        _hostDrops[id] = drop;
        if (ConnectedPeers.Count > 1)
        {
            if (drop.PrefixId != 0)
                Rpc("ClientSpawnDropWithPrefix", id, drop.ItemId, drop.Amount, drop.GlobalPosition, drop.PrefixId);
            else
                Rpc("ClientSpawnDrop", id, drop.ItemId, drop.Amount, drop.GlobalPosition);
        }
    }

    public void NotifyDropRemoved(DroppedItem drop)
    {
        if (!IsHosting || drop == null) return;
        if (!drop.HasMeta("net_id")) return;
        long id = drop.GetMeta("net_id").AsInt64();
        if (_hostDrops.Remove(id) && ConnectedPeers.Count > 1)
            Rpc("ClientRemoveDrop", id);
    }

    public void RequestEntityDamage(long netId, int amount, int damageType = 0)
    {
        if (!SessionActive) return;
        if (IsHosting)
            ApplyHostEntityDamage(netId, amount, damageType);
        else
            RpcId(1, "ServerRequestEntityDamage", netId, amount, damageType);
    }

    public void RequestBossSpawn(string typeId)
    {
        if (!SessionActive || string.IsNullOrEmpty(typeId)) return;
        if (IsHosting)
            MainScene?.SpawnManager?.SpawnBossNearPlayer(typeId);
        else
            RpcId(1, "ServerRequestBossSpawn", typeId);
    }

    // ── Host-authoritative boss hazard projectile sync ─────────────────

    public void TrackHostBossProjectile(BossHazardProjectile projectile)
    {
        if (!SessionActive || !IsHosting || projectile == null || !GodotObject.IsInstanceValid(projectile)) return;
        if (projectile.IsNetworkProxy || projectile.NetId > 0) return;
        long id = ++_nextNetId;
        projectile.NetId = id;
        _hostBossProjectiles[id] = projectile;
        if (ConnectedPeers.Count > 1)
        {
            Rpc("ClientSpawnBossProjectile", id, projectile.GlobalPosition, projectile.Velocity,
                projectile.BoltColor, projectile.Damage, projectile.Radius, projectile.LifeSeconds,
                projectile.SpriteName, projectile.SpriteFrames, projectile.SpritePixelWorldSize,
                projectile.SpriteFps);
            BossProjectileSpawnPacketsSent++;
        }
    }

    /// <summary>Replicate a host-side projectile velocity change (e.g. Phantasmal Sphere redirection).</summary>
    public void NotifyHostBossProjectileMotion(BossHazardProjectile projectile)
    {
        if (!SessionActive || !IsHosting || projectile == null || projectile.NetId <= 0) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc("ClientRedirectBossProjectile", projectile.NetId, projectile.Velocity,
            projectile.DragPerSecond, projectile.Armed, projectile.LifeSeconds,
            projectile.DisableTerrainCollision);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRedirectBossProjectile(long netId, Vector3 velocity, float drag,
        bool armed, float lifeSeconds, bool disableTerrainCollision)
    {
        if (IsHosting || netId <= 0) return;
        if (!_bossProjectileProxies.TryGetValue(netId, out var proxy) || !GodotObject.IsInstanceValid(proxy)) return;
        proxy.Velocity = velocity;
        proxy.DragPerSecond = drag;
        proxy.Armed = armed;
        proxy.LifeSeconds = Mathf.Max(proxy.LifeSeconds, lifeSeconds);
        proxy.DisableTerrainCollision = disableTerrainCollision;
    }

    public void NotifyBossProjectileRemoved(BossHazardProjectile projectile)
    {
        if (!IsHosting || projectile == null || projectile.NetId <= 0) return;
        long id = projectile.NetId;
        if (!_hostBossProjectiles.Remove(id)) return;
        if (ConnectedPeers.Count > 1)
        {
            Vector3 impactPos = projectile.HasImpact ? projectile.ImpactPosition : projectile.GlobalPosition;
            Rpc("ClientBossProjectileHit", id, impactPos, projectile.ImpactHitPlayer);
            BossProjectileHitPacketsSent++;
            Rpc("ClientRemoveBossProjectile", id);
            BossProjectileRemovePacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientBossProjectileHit(long netId, Vector3 position, bool hitPlayer)
    {
        if (IsHosting || netId <= 0) return;
        BossProjectileHitPacketsReceived++;
        LastBossProjectileHitNetId = netId;
        LastBossProjectileHitPosition = position;
        LastBossProjectileHitPlayer = hitPlayer;
        SpawnProxyImpactVisual(netId, position);
    }

    private void SpawnProxyImpactVisual(long netId, Vector3 position)
    {
        var node = MainScene ?? (Node?)this;
        if (node == null || !GodotObject.IsInstanceValid(node)) return;
        Color color = new(1f, 0.55f, 0.25f);
        if (_bossProjectileProxies.TryGetValue(netId, out var source) && GodotObject.IsInstanceValid(source))
            color = source.BoltColor;
        var flash = new MeshInstance3D
        {
            Name = $"NetProjectileImpact_{netId}",
            Mesh = new SphereMesh { Radius = 0.28f, Height = 0.56f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 3.2f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var timer = new Timer { WaitTime = 0.18f, OneShot = true, Autostart = true };
        flash.AddChild(timer);
        timer.Timeout += flash.QueueFree;
        node.AddChild(flash);
        flash.GlobalPosition = position;
        BossProjectileImpactVisualCount++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnBossProjectile(long netId, Vector3 pos, Vector3 velocity, Color color,
        int damage, float radius, float lifeSeconds, string spriteName, int spriteFrames,
        float spritePixel, float spriteFps)
    {
        if (IsHosting || netId <= 0) return;
        if (_bossProjectileProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
            return;
        string resolvedSprite = spriteName ?? string.Empty;
        string? deerKind = resolvedSprite switch
        {
            "Projectile_961" => "IceSpike",
            "Projectile_962" => "IceChunk",
            "Projectile_965" => "ShadowHand",
            _ => null,
        };
        string? betsyKind = resolvedSprite switch
        {
            "Projectile_686" => "Fireball",
            "Projectile_687" => "FlameBreath",
            _ => null,
        };
        BossHazardProjectile proxy = deerKind != null
            ? new DeerclopsBossProjectile
            {
                Name = $"NetDeerclopsHazard_{netId}",
                Kind = deerKind,
                NetId = netId,
                IsNetworkProxy = true,
                Velocity = velocity,
                Damage = damage,
                Radius = radius,
                LifeSeconds = lifeSeconds,
                TargetPlayer = null,
                SpriteName = resolvedSprite,
                SpriteFrames = spriteFrames,
            }
            : betsyKind != null
            ? new BetsyBossProjectile
            {
                Name = $"NetBetsyHazard_{netId}",
                Kind = betsyKind,
                NetId = netId,
                IsNetworkProxy = true,
                Velocity = velocity,
                Damage = damage,
                Radius = radius,
                LifeSeconds = lifeSeconds,
                TargetPlayer = null,
                SpriteName = resolvedSprite,
                SpriteFrames = spriteFrames,
                FixedOrigin = pos,
                FixedDirection = velocity.LengthSquared() > 0.01f ? velocity.Normalized() : Vector3.Forward,
            }
            : new BossHazardProjectile
            {
                Name = $"NetBossHazard_{netId}",
                NetId = netId,
                IsNetworkProxy = true,
                Velocity = velocity,
                BoltColor = color,
                Damage = damage,
                Radius = radius,
                LifeSeconds = lifeSeconds,
                TargetPlayer = null,
                SpriteName = resolvedSprite,
                SpriteFrames = spriteFrames,
                SpritePixelWorldSize = spritePixel,
                SpriteFps = spriteFps,
            };
        var parent = (Node?)MainScene ?? this;
        parent.AddChild(proxy);
        proxy.GlobalPosition = pos;
        _bossProjectileProxies[netId] = proxy;
        BossProjectileSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveBossProjectile(long netId)
    {
        BossProjectileRemovePacketsReceived++;
        if (_bossProjectileProxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
            proxy.QueueFree();
    }

    public long FirstBossProjectileProxyNetId()
    {
        foreach (var (id, proxy) in _bossProjectileProxies)
            if (GodotObject.IsInstanceValid(proxy)) return id;
        return 0;
    }

    public Vector3 GetBossProjectileProxyPosition(long netId) =>
        _bossProjectileProxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy)
            ? proxy.GlobalPosition : Vector3.Zero;

    // ── Portal Gun portals (projectile 602) ────────────────────────────

    /// <summary>Legacy axis-aligned placement overload (centered on a full cube face).</summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form)
    {
        Vector3 axis = PortalGate.CoerceAxisNormal(normal);
        RequestPortalPlacement(supportCell, axis, form, PortalGate.DefaultLocalPoint(axis));
    }

    /// <summary>
    /// Route a portal placement request: local in single-player, host-authoritative in
    /// multiplayer (clients request via RPC; host spawns and broadcasts to every peer).
    /// </summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form, Vector3 localSurfacePoint)
    {
        normal = PortalGate.NormalizeSurfaceNormal(normal);
        localSurfacePoint = PortalGate.ClampLocalSurfacePoint(localSurfacePoint);
        form = Mathf.Clamp(form, 0, 1);
        if (!SessionActive)
        {
            PortalGate.Spawn(MainScene, 1, form, supportCell, normal, localSurfacePoint, false, -1);
            return;
        }
        if (IsHosting)
            HostPlacePortal(1, supportCell, normal, form, localSurfacePoint);
        else
            RpcId(1, "ServerRequestPortalPlacement", supportCell, normal, form, localSurfacePoint);
    }

    /// <summary>Legacy axis-aligned host placement overload (full cube face center).</summary>
    public PortalGate? HostPlacePortal(long ownerPeerId, Vector3I supportCell, Vector3 normal, int form)
    {
        Vector3 axis = PortalGate.CoerceAxisNormal(normal);
        return HostPlacePortal(ownerPeerId, supportCell, axis, form, PortalGate.DefaultLocalPoint(axis));
    }

    /// <summary>Host-authoritative placement: validates the support voxel and broadcasts the portal.</summary>
    public PortalGate? HostPlacePortal(long ownerPeerId, Vector3I supportCell, Vector3 normal, int form,
        Vector3 localSurfacePoint)
    {
        if (IsClient || MainScene == null) return null;
        int model = MainScene.GetVoxelModel(supportCell);
        if (model <= 0 || !Blocks.IsSolidModel(model) || Blocks.IsCuttableModel(model)) return null;
        normal = PortalGate.NormalizeSurfaceNormal(normal);
        localSurfacePoint = PortalGate.ClampLocalSurfacePoint(localSurfacePoint);
        form = Mathf.Clamp(form, 0, 1);
        ownerPeerId = Math.Max(1L, ownerPeerId);
        var gate = PortalGate.Spawn(MainScene, ownerPeerId, form, supportCell, normal,
            localSurfacePoint, false, -1);
        if (gate != null && SessionActive && ConnectedPeers.Count > 1)
        {
            Rpc("ClientApplyPortalPlaced", ownerPeerId, supportCell, normal, form, localSurfacePoint);
            PortalSyncSentCount++;
        }
        return gate;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form, Vector3 localSurfacePoint)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        PortalPlacementRequestsReceived++;
        HostPlacePortal(sender, supportCell, normal, form, localSurfacePoint);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyPortalPlaced(long ownerPeerId, Vector3I supportCell, Vector3 normal, int form,
        Vector3 localSurfacePoint)
    {
        if (IsHosting) return;
        PortalGate.Spawn(MainScene, ownerPeerId, form, supportCell, normal, localSurfacePoint, true, -1);
        PortalSyncReceivedCount++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemovePortal(long ownerPeerId, int form)
    {
        if (IsHosting) return;
        var gate = PortalGate.FindPortal(MainScene, ownerPeerId, form);
        if (gate != null) gate.QueueFree();
    }

    public void NotifyHostPortalRemoved(PortalGate gate)
    {
        if (!SessionActive || !IsHosting || gate == null || gate.IsNetworkProxy) return;
        if (ConnectedPeers.Count > 1)
            Rpc("ClientRemovePortal", gate.OwnerPeerId, gate.Form);
    }

    /// <summary>Immediately push the local player's transform after a portal teleport.</summary>
    public void NotifyLocalPlayerTeleported()
    {
        if (!SessionActive || Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 pos = Player.GlobalPosition;
        float yaw = Player.Rotation.Y;
        if (IsHosting)
            Rpc("ClientApplyTransform", 1L, pos, yaw);
        else
        {
            RpcId(1, "ServerSubmitTransform", pos, yaw);
            _syncTimer = 0f;
        }
    }

    // ── Host-authoritative sentry summon sync (projectiles 641/643) ────

    /// <summary>
    /// Route a sentry summon: single-player creates it locally, host spawns and
    /// broadcasts it, and clients request host-authoritative spawning via RPC.
    /// </summary>
    public PlayerSentry? RequestSentrySummon(string kind, int damage, Vector3 position, int maxSlots)
    {
        if (!SessionActive) return null;
        if (IsHosting)
            return HostSpawnSentry(1, kind, damage, position, maxSlots);
        RpcId(1, "ServerRequestSentrySummon", kind, damage, position, maxSlots);
        SentrySummonRequestsSent++;
        return null;
    }

    /// <summary>Host-authoritative sentry spawn with per-owner slot cap and removal broadcast.</summary>
    public PlayerSentry? HostSpawnSentry(long ownerPeerId, string kind, int damage, Vector3 position, int maxSlots)
    {
        if (IsClient || MainScene == null) return null;
        ownerPeerId = Math.Max(1L, ownerPeerId);
        kind = PlayerSentry.NormalizeKind(kind);
        damage = Math.Max(1, damage);
        maxSlots = Mathf.Clamp(maxSlots, 1, 16);
        PruneHostSentries();

        var ownedIds = new List<long>();
        foreach (var (id, existing) in _hostSentries)
        {
            if (existing != null && GodotObject.IsInstanceValid(existing) &&
                !existing.IsQueuedForDeletion() && existing.OwnerPeerId == ownerPeerId)
                ownedIds.Add(id);
        }
        ownedIds.Sort();
        while (ownedIds.Count >= maxSlots && ownedIds.Count > 0)
        {
            long oldestId = ownedIds[0];
            ownedIds.RemoveAt(0);
            if (_hostSentries.Remove(oldestId, out var oldest) && oldest != null)
            {
                BroadcastSentryRemoved(oldestId);
                if (GodotObject.IsInstanceValid(oldest) && !oldest.IsQueuedForDeletion())
                    oldest.QueueFree();
            }
        }

        long netId = ++_nextNetId;
        var sentry = new PlayerSentry
        {
            Name = PlayerSentry.NodeNameForKind(kind),
            OwnerPlayer = ownerPeerId == 1 ? MainScene.Player : null,
            OwnerPeerId = ownerPeerId,
            NetId = netId,
            SentryKind = kind,
            BaseDamage = damage,
            IsNetworkProxy = false,
        };
        MainScene.AddChild(sentry);
        sentry.GlobalPosition = position;
        _hostSentries[netId] = sentry;
        if (ownerPeerId == 1 && MainScene.Player != null)
            MainScene.Player.AdoptSentry(sentry);
        if (SessionActive && ConnectedPeers.Count > 1)
        {
            foreach (long peerId in ConnectedPeers)
            {
                if (peerId == 1) continue;
                RpcId(peerId, "ClientSpawnSentry", netId, ownerPeerId, kind, damage, position,
                    sentry.RemainingLifetime);
            }
            SentrySyncSentCount++;
        }
        return sentry;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestSentrySummon(string kind, int damage, Vector3 position, int maxSlots)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        SentrySummonRequestsReceived++;
        HostSpawnSentry(sender, kind, damage, position, maxSlots);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnSentry(long netId, long ownerPeerId, string kind, int damage, Vector3 position,
        float remainingLifetime)
    {
        if (IsHosting || netId <= 0 || MainScene == null) return;
        if (_sentryProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
            return;
        kind = PlayerSentry.NormalizeKind(kind);
        var proxy = new PlayerSentry
        {
            Name = PlayerSentry.NodeNameForKind(kind),
            OwnerPeerId = ownerPeerId,
            NetId = netId,
            SentryKind = kind,
            BaseDamage = Math.Max(1, damage),
            IsNetworkProxy = true,
            RemainingLifetime = Mathf.Max(0.1f, remainingLifetime),
        };
        MainScene.AddChild(proxy);
        proxy.GlobalPosition = position;
        _sentryProxies[netId] = proxy;
        SentrySyncReceivedCount++;
        if (ownerPeerId == Multiplayer.GetUniqueId() && MainScene.Player != null)
            MainScene.Player.AdoptSentry(proxy);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveSentry(long netId)
    {
        if (IsHosting || netId <= 0) return;
        SentryRemovePacketsReceived++;
        if (_sentryProxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) &&
            !proxy.IsQueuedForDeletion())
            proxy.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSentryAttack(long netId, Vector3 targetCenter, string kind)
    {
        if (IsHosting || netId <= 0) return;
        if (!_sentryProxies.TryGetValue(netId, out var proxy) || !GodotObject.IsInstanceValid(proxy)) return;
        proxy.PlayNetworkAttack(targetCenter);
        SentryAttackPacketsReceived++;
    }

    public void NotifyHostSentryAttack(PlayerSentry sentry, Vector3 targetCenter)
    {
        if (!SessionActive || !IsHosting || sentry == null || sentry.IsNetworkProxy || sentry.NetId <= 0)
            return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc("ClientSentryAttack", sentry.NetId, targetCenter, sentry.SentryKind);
        SentryAttackPacketsSent++;
    }

    public void NotifyHostSentryRemoved(PlayerSentry sentry)
    {
        if (!IsHosting || sentry == null || sentry.IsNetworkProxy || sentry.NetId <= 0) return;
        long netId = sentry.NetId;
        if (!_hostSentries.Remove(netId)) return;
        BroadcastSentryRemoved(netId);
    }

    private void BroadcastSentryRemoved(long netId)
    {
        if (!SessionActive || !IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc("ClientRemoveSentry", netId);
        SentryRemovePacketsSent++;
    }

    private void PruneHostSentries()
    {
        List<long>? dead = null;
        foreach (var (id, sentry) in _hostSentries)
        {
            if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion()) continue;
            dead ??= new List<long>();
            dead.Add(id);
        }
        if (dead == null) return;
        foreach (long id in dead)
            _hostSentries.Remove(id);
    }

    private void RemoveHostSentriesForOwner(long ownerPeerId)
    {
        if (!IsHosting || ownerPeerId <= 0) return;
        List<long>? ids = null;
        foreach (var (id, sentry) in _hostSentries)
        {
            if (sentry != null && GodotObject.IsInstanceValid(sentry) && sentry.OwnerPeerId == ownerPeerId)
            {
                ids ??= new List<long>();
                ids.Add(id);
            }
        }
        if (ids == null) return;
        foreach (long id in ids)
        {
            if (_hostSentries.Remove(id, out var sentry) && sentry != null)
            {
                BroadcastSentryRemoved(id);
                if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion())
                    sentry.QueueFree();
            }
        }
    }

    private void ClearSentryMirrors()
    {
        foreach (var sentry in _sentryProxies.Values)
        {
            if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion())
                sentry.QueueFree();
        }
        _sentryProxies.Clear();
    }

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
        public bool IsOpen { get; set; }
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
        IsOpen = chest.IsOpen,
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
        if (state == null || string.IsNullOrEmpty(state.ChestKey) || !PlacedChest.IsStorage(state.ChestKey)) return false;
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
        RpcId(1, nameof(ServerRequestChestPlace), chest.ChestKey, chest.ChestName, chest.VoxelPos);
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
    public void ServerRequestChestPlace(string chestKey, string chestName, Vector3I voxelPos)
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
        var chest = PlacedChest.SpawnStorage(MainScene, chestKey, chestName ?? string.Empty, voxelPos, false);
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
            chest = PlacedChest.SpawnStorage(MainScene, state.ChestKey, state.Name ?? string.Empty, voxelPos, true);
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
            if (state == null || string.IsNullOrEmpty(state.ChestKey) || !PlacedChest.IsStorage(state.ChestKey)) continue;
            var chest = PlacedChest.SpawnStorage(MainScene, state.ChestKey, state.Name ?? string.Empty,
                new Vector3I(state.X, state.Y, state.Z), true);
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
        if (chest == null) return;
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
            (!chest.Animated && !chest.IsDresser) || chest.IsOpen ||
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
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientRemoveChest), key);
            ChestRemovePacketsSent++;
        }
        chest!.QueueFree();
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
            int pickPower = MiningSystem.GetPickaxePower(toolId);
            if (pickPower <= 0 || Blocks.IsTreeTrunk(blockId) || MiningSystem.IsAxeTile(tileId))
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
                    device.CooldownUntilTick, device.LogicLastOn, device.LogicLastTotal);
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
            ApplyFurnitureNetState(pos, state.FurnitureId, state.LightOff, state.MusicPlaying);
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

    // ── Host-authoritative wiring trap projectile mirror ───────────────

    public void NotifyHostWiringTrapFired(string trapType, Vector3 origin, Vector3 velocity, Color boltColor,
        int damage, float gravityScale, float lifeSeconds, float collisionRadius)
    {
        if (!SessionActive || !IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientWiringTrapFired), trapType ?? string.Empty, origin, velocity, boltColor, damage,
            gravityScale, lifeSeconds, collisionRadius);
        WiringTrapPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringTrapFired(string trapType, Vector3 origin, Vector3 velocity, Color boltColor,
        int damage, float gravityScale, float lifeSeconds, float collisionRadius)
    {
        if (IsHosting || MainScene?.Wiring == null) return;
        WiringTrapPacketsReceived++;
        MainScene.Wiring.ApplyNetworkTrapFired(trapType, origin, velocity, boltColor, damage,
            gravityScale, lifeSeconds, collisionRadius);
    }

    // ── Host-authoritative cracked dungeon brick debris visual mirror ──
    public void NotifyHostCrackedBrickDebrisSpawned(Vector3I cell, int tileId)
    {
        if (!SessionActive || !IsHosting || ConnectedPeers.Count <= 1) return;
        if (FallingBlockSystem.CrackedBrickDebrisProjectileId(tileId) < 0) return;
        Rpc(nameof(ClientCrackedBrickDebrisSpawned), cell, tileId);
        CrackedBrickDebrisPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientCrackedBrickDebrisSpawned(Vector3I cell, int tileId)
    {
        if (IsHosting || MainScene == null) return;
        if (FallingBlockSystem.CrackedBrickDebrisProjectileId(tileId) < 0) return;
        CrackedBrickDebrisPacketsReceived++;
        FallingBlockSystem.Ensure(MainScene).SpawnNetworkCrackedBrickDebris(cell, tileId);
    }

    // ── Host-authoritative drop pickup & player throw (anti-dupe) ──────

    public void RequestPlayerDrop(string itemId, int amount, int prefixId, Vector3 spawnPos, Vector3 velocity)
    {
        if (!SessionActive || IsHosting || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        RpcId(1, nameof(ServerRequestPlayerDrop), itemId, amount, prefixId, spawnPos, velocity);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPlayerDrop(string itemId, int amount, int prefixId, Vector3 spawnPos, Vector3 velocity)
    {
        if (!IsHosting || string.IsNullOrEmpty(itemId) || amount <= 0 || !ItemRegistry.Exists(itemId)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.ContainsKey(sender)) return;
        int maxStack = ItemRegistry.Get(itemId)?.MaxStack ?? 1;
        int clamped = Math.Clamp(amount, 1, Math.Max(1, maxStack));
        Vector3 playerPos = GetRemoteTarget(sender);
        if (playerPos == Vector3.Zero) playerPos = GetRemotePosition(sender);
        Vector3 safePos = playerPos.DistanceTo(spawnPos) <= 3.5f
            ? spawnPos
            : playerPos + Vector3.Up * 1.05f;
        MainScene?.SpawnManager?.SpawnDroppedItem(
            itemId, clamped, safePos, prefixId, DroppedItem.PlayerThrowPickupDelay, velocity);
    }

    public void RequestDropPickup(long netId)
    {
        if (!SessionActive || IsHosting || netId <= 0) return;
        RpcId(1, "ServerRequestDropPickup", netId);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDropPickup(long netId)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        if (!_hostDrops.TryGetValue(netId, out var drop) || !GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion())
            return;
        if (!drop.CanBePickedUp || drop.HasMeta("pickup_claimed")) return;
        if (!_remotes.ContainsKey(sender)) return;

        Vector3 playerPos = GetRemoteTarget(sender);
        if (playerPos == Vector3.Zero) playerPos = GetRemotePosition(sender);
        if (playerPos.DistanceTo(drop.GlobalPosition) > DropPickupValidationRadius)
        {
            PickupDeniedCount++;
            return;
        }
        if (string.IsNullOrEmpty(drop.ItemId) || drop.Amount <= 0) return;

        drop.SetMeta("pickup_claimed", true);
        string itemId = drop.ItemId;
        int amount = drop.Amount;
        int prefixId = drop.PrefixId;
        _hostDrops.Remove(netId);
        if (ConnectedPeers.Count > 1)
            Rpc("ClientRemoveDrop", netId);
        RpcId(sender, "ClientReceivePickup", itemId, amount, prefixId);
        drop.QueueFree();
        PickupGrantedCount++;
        GD.Print($"[Multiplayer] Peer {sender} picked up {amount}x {itemId} (net {netId})");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientReceivePickup(string itemId, int amount, int prefixId)
    {
        if (IsHosting || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        var inventory = MainScene?.Player?.Inventory;
        if (inventory == null) return;
        if (!DroppedItem.ConsumeRestoration(MainScene!.Player, itemId))
            inventory.AddItem(itemId, amount, prefixId);
        PickupReceivedCount++;
        LastPickupItemId = itemId;
        GD.Print($"[Multiplayer] Received pickup {amount}x {itemId}");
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
        if (!_remotes.TryGetValue(sender, out var avatar)) return;
        BannerAttacker = _peerNames.GetValueOrDefault(sender);
        BannerAttackPosition = avatar.TargetPosition;
        try { ApplyHostEntityDamage(netId, amount, damageType); }
        finally { BannerAttacker = null; BannerAttackPosition = null; }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestBossSpawn(string typeId)
    {
        if (!IsHosting) return;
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
        var tool = terrain.GetVoxelTool();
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
        PaintCellData paint = WorldPaint.GetBlock(MainScene, voxelPos);
        if (paint.Color != 0 || paint.Coating != 0)
        {
            WorldPaint.ClearBlock(MainScene, voxelPos);
            NotifyHostPaintBlockChanged(voxelPos);
        }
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

    private void SendLocalTransform()
    {
        if (!IsHosting && !HandshakeCompleted) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 pos = Player.GlobalPosition;
        float yaw = Player.Rotation.Y;
        if (IsHosting)
            Rpc("ClientApplyTransform", 1L, pos, yaw);
        else
            RpcId(1, "ServerSubmitTransform", pos, yaw);
    }

    private void PumpPendingRemoteEdits()
    {
        if (_pendingRemoteEdits.Count == 0 || MainScene?.Terrain == null) return;
        var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        for (int i = _pendingRemoteEdits.Count - 1; i >= 0; i--)
        {
            var (pos, modelId) = _pendingRemoteEdits[i];
            if (!tool.IsAreaEditable(new Aabb((Vector3)pos, Vector3.One))) continue;
            tool.SetVoxel(pos, (ulong)modelId);
            MainScene.Persistence?.RecordVoxelEdit(pos, modelId);
            MainScene.MossSystem?.NotifyBlockChanged(pos, modelId);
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
