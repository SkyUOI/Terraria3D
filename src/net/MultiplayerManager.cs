using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    private const float ProgressSyncInterval = 1.0f;
    private const float ActionSyncInterval = 0.1f;
    private const float MiningToolStateSyncInterval = 0.25f;
    private const float DropPickupValidationRadius = 2.6f;

    // Pending menu intent survives the start_game -> main scene change.
    public static bool PendingHost { get; private set; }
    public static int PendingHostPort { get; private set; } = DefaultPort;
    public static string PendingJoinAddress { get; private set; } = string.Empty;
    public static int PendingJoinPort { get; private set; } = DefaultPort;
    public static string PendingJoinPassword { get; private set; } = string.Empty;
    public static string PendingJoinHostName { get; private set; } = string.Empty;
    /// <summary>Isolated cache world name used by clients joining through the lobby/CLI.</summary>
    public static string PendingJoinCacheWorld { get; private set; } = string.Empty;
    public static string PendingHostPassword { get; private set; } = string.Empty;
    public static int PendingHostMaxPlayers { get; private set; } = 8;
    public static string PendingHostMotd { get; private set; } = string.Empty;
    public static string PendingHostBanList { get; private set; } = string.Empty;
    public static bool PendingHostBanListSpecified { get; private set; }
    public static bool PendingHostSecure { get; private set; }
    public static bool PendingHostAutoShutdown { get; private set; }
    public static bool PendingHostNoUpnp { get; private set; }
    public static int PendingHostRollbacksToKeep { get; private set; } = 2;
    /// <summary>Client launched from the lobby/CLI: isolated cache world, never touch local saves.</summary>
    public static bool PendingJoinIsolated { get; private set; }
    /// <summary>Vanilla player.team selected in the multiplayer menu (0 None .. 5 Pink).</summary>
    public static int PendingTeam { get; private set; }
    /// <summary>Team applied to the local player when a pending session starts.</summary>
    public static int SessionTeam { get; private set; }

    public static string SessionJoinPassword { get; private set; } = string.Empty;
    public static string SessionJoinHostName { get; private set; } = string.Empty;
    public static string SessionJoinCacheWorld { get; private set; } = string.Empty;
    public static bool SessionJoinIsolated { get; private set; }
    public static string SessionHostPassword { get; private set; } = string.Empty;
    public static int SessionHostMaxPlayers { get; private set; } = 8;
    public static string SessionHostMotd { get; private set; } = string.Empty;
    public static string SessionHostBanList { get; private set; } = string.Empty;
    public static bool SessionHostSecure { get; private set; }
    public static bool SessionHostAutoShutdown { get; private set; }
    public static bool SessionHostNoUpnp { get; private set; }
    public static int SessionHostRollbacksToKeep { get; private set; } = 2;
    public static bool SessionIsolatedClientCache { get; private set; }

    public enum MenuFlowMode
    {
        None,
        PlayerSelectForLobby,
        InLobby,
    }

    public static MenuFlowMode MenuFlow { get; private set; } = MenuFlowMode.None;
    public static bool ReturnToLobbyAfterDisconnect { get; private set; }
    public static string LastSelectedPlayerName { get; set; } = string.Empty;
    public static void SetReturnToLobbyAfterDisconnect() => ReturnToLobbyAfterDisconnect = true;
    public static bool ConsumeReturnToLobbyAfterDisconnect()
    {
        bool value = ReturnToLobbyAfterDisconnect;
        ReturnToLobbyAfterDisconnect = false;
        return value;
    }
    public static void SetMenuFlow(MenuFlowMode mode) => MenuFlow = mode;
    public static void BeginMultiplayerMenu() => MenuFlow = MenuFlowMode.PlayerSelectForLobby;

    public static void SetPendingTeam(int team) => PendingTeam = Math.Clamp(team, 0, 5);

    public static void SetPendingHost(int port, string password = "", int maxPlayers = 8, string motd = "",
        string banList = "", bool secure = false, bool autoShutdown = false, bool noUpnp = false, int rollbacks = 2)
    {
        PendingHost = true;
        PendingHostPort = port;
        PendingJoinAddress = string.Empty;
        PendingHostPassword = password ?? string.Empty;
        PendingHostMaxPlayers = Math.Clamp(maxPlayers, 1, 255);
        PendingHostMotd = motd ?? string.Empty;
        PendingHostBanList = banList ?? string.Empty;
        PendingHostBanListSpecified = !string.IsNullOrWhiteSpace(banList);
        PendingHostSecure = secure;
        PendingHostAutoShutdown = autoShutdown;
        PendingHostNoUpnp = noUpnp;
        PendingHostRollbacksToKeep = Math.Clamp(rollbacks, 0, 20);
    }

    public static void SetPendingJoin(string address, int port, string password = "",
        string hostName = "", string cacheWorld = "", bool isolated = false)
    {
        PendingHost = false;
        PendingHostPort = DefaultPort;
        PendingJoinAddress = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
        PendingJoinPort = port;
        PendingJoinPassword = password ?? string.Empty;
        PendingJoinHostName = hostName ?? string.Empty;
        PendingJoinCacheWorld = cacheWorld ?? string.Empty;
        PendingJoinIsolated = isolated;
    }

    public static void ClearPending()
    {
        PendingHost = false;
        PendingJoinAddress = string.Empty;
        PendingHostPort = DefaultPort;
        PendingJoinPort = DefaultPort;
        PendingJoinPassword = string.Empty;
        PendingJoinHostName = string.Empty;
        PendingJoinCacheWorld = string.Empty;
        PendingJoinIsolated = false;
        PendingHostPassword = string.Empty;
        PendingHostMaxPlayers = 8;
        PendingHostMotd = string.Empty;
        PendingHostBanList = string.Empty;
        PendingHostBanListSpecified = false;
        PendingHostSecure = false;
        PendingHostAutoShutdown = false;
        PendingHostNoUpnp = false;
        PendingHostRollbacksToKeep = 2;
        PendingTeam = 0;
        SessionTeam = 0;
        SessionJoinPassword = string.Empty;
        SessionJoinHostName = string.Empty;
        SessionJoinCacheWorld = string.Empty;
        SessionJoinIsolated = false;
        SessionHostPassword = string.Empty;
        SessionHostMaxPlayers = 8;
        SessionHostMotd = string.Empty;
        SessionHostBanList = string.Empty;
        SessionHostSecure = false;
        SessionHostAutoShutdown = false;
        SessionHostNoUpnp = false;
        SessionHostRollbacksToKeep = 2;
        SessionIsolatedClientCache = false;
        MenuFlow = MenuFlowMode.None;
    }

    private static void ClearPendingRequest()
    {
        PendingHost = false;
        PendingJoinAddress = string.Empty;
        PendingHostPort = DefaultPort;
        PendingJoinPort = DefaultPort;
        PendingJoinPassword = string.Empty;
        PendingJoinHostName = string.Empty;
        PendingJoinCacheWorld = string.Empty;
        PendingJoinIsolated = false;
        PendingHostPassword = string.Empty;
        PendingHostMaxPlayers = 8;
        PendingHostMotd = string.Empty;
        PendingHostBanList = string.Empty;
        PendingHostBanListSpecified = false;
        PendingHostSecure = false;
        PendingHostAutoShutdown = false;
        PendingHostNoUpnp = false;
        PendingHostRollbacksToKeep = 2;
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
            SessionHostPassword = PendingHostPassword;
            SessionHostMaxPlayers = PendingHostMaxPlayers;
            SessionHostMotd = PendingHostMotd;
            SessionHostBanList = PendingHostBanList;
            SessionHostSecure = PendingHostSecure;
            SessionHostAutoShutdown = PendingHostAutoShutdown;
            SessionHostNoUpnp = PendingHostNoUpnp;
            SessionHostRollbacksToKeep = PendingHostRollbacksToKeep;
            SessionIsolatedClientCache = false;
            PendingTeam = 0;
            ClearPendingRequest();
            return true;
        }
        if (!string.IsNullOrEmpty(PendingJoinAddress))
        {
            port = PendingJoinPort;
            SessionTeam = PendingTeam;
            SessionJoinPassword = PendingJoinPassword;
            SessionJoinHostName = PendingJoinHostName;
            SessionJoinCacheWorld = PendingJoinCacheWorld;
            SessionJoinIsolated = PendingJoinIsolated;
            SessionIsolatedClientCache = PendingJoinIsolated;
            PendingTeam = 0;
            ClearPendingRequest();
            return true;
        }
        port = DefaultPort;
        SessionTeam = 0;
        SessionJoinPassword = string.Empty;
        SessionJoinHostName = string.Empty;
        SessionJoinCacheWorld = string.Empty;
        SessionJoinIsolated = false;
        SessionIsolatedClientCache = false;
        return false;
    }

    public bool IsHosting { get; private set; }
    public bool IsConnectedToServer { get; private set; }
    public string StatusText { get; private set; } = TranslationServer.Translate("Main.Terraria3D.MP.Status.Disconnected").ToString();
    public bool HandshakeCompleted { get; private set; }
    public bool IsHandshakeComplete => IsHosting || HandshakeCompleted;
    public HashSet<long> ConnectedPeers { get; } = new();
    public int RemotePlayerCount => _remotes.Count;
    public int ConnectedPeerCount => ConnectedPeers.Count;
    public int Port { get; private set; } = DefaultPort;

    public Main? MainScene { get; set; }
    public Player? Player { get; set; }
    public string LocalDisplayName { get; set; } = TranslationServer.Translate("Main.Terraria3D.MP.DefaultPlayer").ToString();

    private ENetMultiplayerPeer? _peer;
    private readonly Dictionary<long, RemotePlayerAvatar> _remotes = new();
    private readonly Dictionary<long, string> _peerNames = new();
    private readonly Dictionary<long, (string Code, string Message)> _pendingRejections = new();
    private readonly Dictionary<long, (int Pve, int Pvp)> _peerDeaths = new();
    private readonly Dictionary<long, int> _peerTeams = new();
    private readonly Dictionary<long, bool> _peerPvp = new();
    public int TeamPvpPacketsSent { get; private set; }
    public int TeamPvpPacketsReceived { get; private set; }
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
    private string _joinPassword = string.Empty;
    private string _serverPassword = string.Empty;
    private int _maxPlayers = 8;
    private bool _maxPlayersConfigured;
    private string _serverMotd = string.Empty;
    private bool _hadRemotePlayers;
    private readonly HashSet<string> _bannedNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _bannedIps = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ulong> _lastChatMs = new();
    public string BanListPath { get; private set; } = string.Empty;
    public bool SecureMode { get; private set; }
    public bool ServerAutoShutdown { get; set; }
    public int RejectedJoinCount { get; private set; }
    public int PasswordRejectionsSent { get; private set; }
    public int FullRejectionsSent { get; private set; }
    public int BanRejectionsSent { get; private set; }
    public int SecureChatRejections { get; private set; }
    public string LastRejectedReason { get; private set; } = string.Empty;
    public string LastRejectedPlayer { get; private set; } = string.Empty;
    public string LastJoinFailureCode { get; private set; } = string.Empty;
    public string LastJoinFailureDetail { get; private set; } = string.Empty;
    public bool LastJoinFailureHadPassword { get; private set; }
    public event Action<string, string>? JoinFailed;
    public event Action? AutoShutdownRequested;
    public string ServerPassword => _serverPassword;
    public int MaxPlayers => _maxPlayers;
    public string ServerMotd => _serverMotd;
    public bool HasServerPassword => !string.IsNullOrEmpty(_serverPassword);
    public int BannedEntryCount => _bannedNames.Count + _bannedIps.Count;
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
    private float _progressSyncTimer;
    private string _lastProgressSnapshot = string.Empty;
    private float _actionSyncTimer;
    private string _lastActionPayload = string.Empty;
    private readonly Dictionary<long, string> _peerActionStates = new();
    public int PlayerActionPacketsSent { get; private set; }
    public int PlayerActionPacketsReceived { get; private set; }
    public int RemoteProjectilePacketsSent { get; private set; }
    public int RemoteProjectilesSpawned { get; private set; }
    public int RemoteProjectilePacketsReceived { get; private set; }
    public string LastRemoteProjectileSprite { get; private set; } = string.Empty;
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
    public bool WorldProgressSynced { get; private set; }
    public int WorldProgressPacketsSent { get; private set; }
    public int WorldProgressPacketsReceived { get; private set; }
    public int TownNpcSnapshotCount { get; private set; }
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

    public bool ForceSessionActiveForTest { get; set; }
    public bool SessionActive =>
        ForceSessionActiveForTest ||
        (_peer != null && Multiplayer.MultiplayerPeer != null && (IsHosting || IsConnectedToServer));

    /// <summary>Stage a local host session with remote avatars + boss proxy for rendered HUD screenshots/tests.</summary>
    public void SetupShowcaseSessionForTest()
    {
        ForceSessionActiveForTest = true;
        ForceClientModeForTest = false;
        IsHosting = true;
        IsConnectedToServer = true;
        Port = DefaultPort;
        _joinAddress = "127.0.0.1";
        ConnectedPeers.Clear();
        _peerNames.Clear();
        _peerNames[1] = "You";
        _peerTeams[1] = 3;
        _peerPvp[1] = true;
        ConnectedPeers.Add(1);
        Vector3 spawn = MainScene?.Player?.GlobalPosition ?? Vector3.Zero;
        void AddRemote(long id, string name, Vector3 offset, int team, bool pvp, string held)
        {
            EnsureRemote(id, name);
            ConnectedPeers.Add(id);
            _peerNames[id] = name;
            _peerTeams[id] = team;
            _peerPvp[id] = pvp;
            var avatar = GetRemoteAvatarForTest(id);
            if (avatar == null) return;
            avatar.SetTarget(spawn + offset, 0.4f, snap: true);
            avatar.SetTeamColor(team);
            avatar.PvpEnabled = pvp;
            avatar.ApplyActionState(held, true, 0.5f, team == 1 ? "Slime" : string.Empty, false, Vector3.Zero,
                new[] { "Imp" });
        }
        AddRemote(2, "Alice", new Vector3(3.5f, 0f, -2.5f), 1, true, "CopperShortsword");
        AddRemote(3, "Bob", new Vector3(-4.0f, 0f, -1.5f), 2, false, "Torch");
        var proxy = EnsureProxy(9001, "EyeOfCthulhu", true);
        proxy.ApplyNetworkState(spawn + new Vector3(5f, 2.2f, 3f), 0f, 1800, 2800, true);
    }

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
        _hadRemotePlayers = false;
        Port = port;
        if (!_maxPlayersConfigured) _maxPlayers = Math.Clamp(maxClients, 1, 255);
        ConnectedPeers.Clear();
        ConnectedPeers.Add(1);
        _peerDeaths.Clear();
        _peerTeams.Clear();
        _peerPvp.Clear();
        _pendingRejections.Clear();
        _peerNames.Clear();
        _peerNames[1] = string.IsNullOrWhiteSpace(LocalDisplayName) ? Tr("Main.Terraria3D.MP.HostName") : LocalDisplayName;
        _peerTeams[1] = Player?.Team ?? SessionTeam;
        _peerPvp[1] = Player?.PvpEnabled ?? false;
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.Hosting"), port);
        GD.Print($"[Multiplayer] Server hosted on port {port}");
        return Error.Ok;
    }

    /// <summary>Configure the server password/max players/MOTD/ban list before or while hosting.</summary>
    public void ConfigureServer(string password = "", int maxPlayers = 8, string motd = "", string banListPath = "",
        bool secure = false)
    {
        _serverPassword = password ?? string.Empty;
        _maxPlayers = Math.Clamp(maxPlayers, 1, 255);
        _maxPlayersConfigured = true;
        _serverMotd = motd ?? string.Empty;
        SecureMode = secure;
        if (!string.IsNullOrWhiteSpace(banListPath)) BanListPath = banListPath;
        LoadBanList();
    }

    public void SetServerPassword(string password) => _serverPassword = password ?? string.Empty;
    public void SetMaxPlayers(int maxPlayers) => _maxPlayers = Math.Clamp(maxPlayers, 1, 255);
    public void SetServerMotd(string motd) => _serverMotd = motd ?? string.Empty;
    public void SetServerSecureMode(bool enabled) => SecureMode = enabled;

    public bool IsBanned(string name, string ip)
    {
        if (!string.IsNullOrWhiteSpace(name) && _bannedNames.Contains(name.Trim())) return true;
        return !string.IsNullOrWhiteSpace(ip) && _bannedIps.Contains(ip.Trim());
    }

    public void LoadBanList()
    {
        _bannedNames.Clear();
        _bannedIps.Clear();
        if (string.IsNullOrWhiteSpace(BanListPath) || !File.Exists(BanListPath)) return;
        try
        {
            foreach (string raw in File.ReadAllLines(BanListPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                if (line.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
                    _bannedNames.Add(line[5..].Trim());
                else if (line.StartsWith("ip:", StringComparison.OrdinalIgnoreCase))
                    _bannedIps.Add(line[3..].Trim());
                else if (System.Net.IPAddress.TryParse(line, out _))
                    _bannedIps.Add(line);
                else
                    _bannedNames.Add(line);
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Failed to read ban list '{BanListPath}': {ex.Message}");
        }
    }

    public bool SaveBanList()
    {
        if (string.IsNullOrWhiteSpace(BanListPath)) return false;
        try
        {
            var lines = new List<string> { "# Terraria3D server ban list (name:<player> or ip:<address>)" };
            foreach (string name in _bannedNames) lines.Add("name:" + name);
            foreach (string ip in _bannedIps) lines.Add("ip:" + ip);
            string? dir = Path.GetDirectoryName(Path.GetFullPath(BanListPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllLines(BanListPath, lines);
            return true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Failed to write ban list '{BanListPath}': {ex.Message}");
            return false;
        }
    }

    public bool BanPlayer(string target, string? reason = null)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        string trimmed = target.Trim();
        if (System.Net.IPAddress.TryParse(trimmed, out _))
            _bannedIps.Add(trimmed);
        else
            _bannedNames.Add(trimmed);
        SaveBanList();
        long peerId = FindPeerIdByName(trimmed);
        if (peerId > 0 && peerId != 1)
        {
            LastRejectedReason = reason ?? string.Empty;
            _pendingRejections[peerId] = ("Banned", reason ?? string.Empty);
            RelayRejection(peerId);
            SchedulePeerDisconnect(peerId);
        }
        return true;
    }

    public bool UnbanPlayer(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        string trimmed = target.Trim();
        bool removed = _bannedIps.Remove(trimmed) | _bannedNames.Remove(trimmed);
        if (removed) SaveBanList();
        return removed;
    }

    public long FindPeerIdByName(string name)
    {
        foreach (var (id, peerName) in _peerNames)
            if (string.Equals(peerName, name, StringComparison.OrdinalIgnoreCase))
                return id;
        return 0;
    }

    public sealed record OnlinePlayerInfo(long PeerId, string Name, string Address, bool IsHost);

    public List<OnlinePlayerInfo> GetOnlinePlayers()
    {
        var list = new List<OnlinePlayerInfo>();
        if (!IsHosting || !SessionActive) return list;
        foreach (long id in ConnectedPeers)
        {
            if (!_peerNames.TryGetValue(id, out string? name)) continue;
            list.Add(new OnlinePlayerInfo(id, name, id == 1 ? "local" : GetPeerAddressFor(id), id == 1));
        }
        return list;
    }

    public string GetPeerAddressFor(long peerId)
    {
        if (peerId == 1) return "local";
        try
        {
            if (_peer is ENetMultiplayerPeer enet && enet.GetPeer((int)peerId) is { } packetPeer) return packetPeer.GetRemoteAddress();
        }
        catch
        {
            // Peer already disconnected.
        }
        return string.Empty;
    }

    public Error JoinServer(string address = "127.0.0.1", int port = DefaultPort) =>
        JoinServerWithPassword(address, port, SessionJoinPassword);

    public Error JoinServerWithPassword(string address, int port, string password)
    {
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.Disconnected"), clearStatus: false);
        PortalGate.RemoveAll(MainScene);
        ClearJoinFailure();
        LastJoinFailureHadPassword = !string.IsNullOrEmpty(password);
        _joinPassword = password ?? string.Empty;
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
        _joinPassword = string.Empty;
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.Disconnected"), clearStatus: true);
    }

    private void DisconnectInternal(string status, bool clearStatus)
    {
        UnbindSignals();
        LanDiscovery.StopBroadcast();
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
        _peerDeaths.Clear();
        _peerTeams.Clear();
        _peerPvp.Clear();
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
        ForceSessionActiveForTest = false;
        WorldInfoSynced = false;
        WorldProgressSynced = false;
        WorldProgressPacketsSent = 0;
        WorldProgressPacketsReceived = 0;
        TownNpcSnapshotCount = 0;
        _lastProgressSnapshot = string.Empty;
        _progressSyncTimer = 0f;
        _actionSyncTimer = 0f;
        _lastActionPayload = string.Empty;
        _peerActionStates.Clear();
        PlayerActionPacketsSent = 0;
        PlayerActionPacketsReceived = 0;
        RemoteProjectilePacketsSent = 0;
        RemoteProjectilesSpawned = 0;
        RemoteProjectilePacketsReceived = 0;
        LastRemoteProjectileSprite = string.Empty;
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
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, Math.Max(0, _peerNames.Count - 1));
        GD.Print($"[Multiplayer] Peer connected: {id}");
    }

    private void OnPeerDisconnected(long id)
    {
        ConnectedPeers.Remove(id);
        string? departedName = _peerNames.GetValueOrDefault(id);
        _bannerGrants.Remove(id);
        _peerNames.Remove(id);
        _pendingRejections.Remove(id);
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
            StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, Math.Max(0, _peerNames.Count - 1));
            Rpc("ClientPeerLeft", id);
            if (ServerAutoShutdown && _hadRemotePlayers && _peerNames.Count <= 1)
            {
                _hadRemotePlayers = false;
                AutoShutdownRequested?.Invoke();
            }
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
        RpcId(1, "ServerHello", string.IsNullOrWhiteSpace(LocalDisplayName) ? Tr("Main.Terraria3D.MP.DefaultPlayer") : LocalDisplayName,
            _joinPassword ?? string.Empty);
        if (Player != null)
            RpcId(1, nameof(ServerRequestTeamAndPvp), Player.Team, Player.PvpEnabled);
    }

    private void OnConnectionFailed()
    {
        GD.Print("[Multiplayer] Connection failed");
        IsConnectedToServer = false;
        LastJoinFailureCode = "ConnectionFailed";
        LastJoinFailureDetail = string.Empty;
        string message = Tr("Main.Terraria3D.MP.Failure.ConnectionFailed");
        StatusText = message;
        JoinFailed?.Invoke(LastJoinFailureCode, LastJoinFailureDetail);
        DisconnectInternal(message, clearStatus: true);
    }

    private void OnServerDisconnected()
    {
        if (IsHosting) return;
        GD.Print("[Multiplayer] Server disconnected");
        string message = Tr("Main.Terraria3D.MP.Failure.Disconnected");
        LastJoinFailureCode = LastJoinFailureCode is "Kicked" or "Banned" ? LastJoinFailureCode : "Disconnected";
        StatusText = message;
        JoinFailed?.Invoke(LastJoinFailureCode, LastJoinFailureDetail);
        DisconnectInternal(message, clearStatus: true);
    }

    // ── Client -> Host handshake & relay RPCs ──────────────────────────

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerHello(string displayName, string password)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;

        string name = SanitizeName(displayName, sender);
        string address = GetPeerAddressFor(sender);
        if (IsBanned(name, address))
        {
            RejectJoin(sender, "Banned", Tr("Main.Terraria3D.MP.Failure.Banned"));
            return;
        }
        if (!string.IsNullOrEmpty(_serverPassword) &&
            !string.Equals(password ?? string.Empty, _serverPassword, StringComparison.Ordinal))
        {
            string code = string.IsNullOrEmpty(password) ? "PasswordRequired" : "WrongPassword";
            string message = Tr(code == "PasswordRequired"
                ? "Main.Terraria3D.MP.Failure.PasswordRequired"
                : "Main.Terraria3D.MP.Failure.WrongPassword");
            RejectJoin(sender, code, message);
            return;
        }
        int acceptedRemote = Math.Max(0, _peerNames.Count - 1);
        if (acceptedRemote >= _maxPlayers)
        {
            RejectJoin(sender, "Full", Tr("Main.Terraria3D.MP.Failure.Full"));
            return;
        }

        ServerHelloCount++;
        _hadRemotePlayers = true;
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
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, Math.Max(0, _peerNames.Count - 1));
        GD.Print($"[Multiplayer] Hello from peer {sender} ({name})");
    }

    private void RejectJoin(long peerId, string code, string message)
    {
        RejectedJoinCount++;
        LastRejectedReason = code;
        LastRejectedPlayer = _peerNames.GetValueOrDefault(peerId, GetPeerAddressFor(peerId));
        switch (code)
        {
            case "PasswordRequired":
            case "WrongPassword":
                PasswordRejectionsSent++;
                break;
            case "Full":
                FullRejectionsSent++;
                break;
            case "Banned":
                BanRejectionsSent++;
                break;
        }
        _pendingRejections[peerId] = (code, message);
        RelayRejection(peerId);
        SchedulePeerDisconnect(peerId);
        GD.Print($"[Multiplayer] Rejected peer {peerId}: {code}");
    }

    private void RelayRejection(long peerId)
    {
        if (!_pendingRejections.TryGetValue(peerId, out var rejection)) return;
        RpcId(peerId, nameof(ClientJoinRejected), rejection.Code, rejection.Message);
    }

    /// <summary>Server -> client join rejection (password, full, banned, kicked).</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientJoinRejected(string code, string detail)
    {
        if (IsHosting) return;
        LastJoinFailureCode = string.IsNullOrWhiteSpace(code) ? "Rejected" : code;
        LastJoinFailureDetail = detail ?? string.Empty;
        string key = LastJoinFailureCode switch
        {
            "PasswordRequired" => "Main.Terraria3D.MP.Failure.PasswordRequired",
            "WrongPassword" => "Main.Terraria3D.MP.Failure.WrongPassword",
            "Full" => "Main.Terraria3D.MP.Failure.Full",
            "Banned" => "Main.Terraria3D.MP.Failure.Banned",
            "Kicked" => "Main.Terraria3D.MP.Failure.Kicked",
            _ => "Main.Terraria3D.MP.Failure.ConnectionFailed",
        };
        string message = Tr(key);
        if (!string.IsNullOrWhiteSpace(detail) && LastJoinFailureCode is "Kicked" or "Banned")
            message = string.IsNullOrEmpty(Tr(key)) ? detail : $"{Tr(key)} {detail}";
        StatusText = message;
        JoinFailed?.Invoke(LastJoinFailureCode, LastJoinFailureDetail);
        DisconnectInternal(message, clearStatus: true);
        _joinPassword = string.Empty;
    }

    /// <summary>
    /// Vanilla NetMessage.greetPlayer + SyncConnectedPlayer chat lines in ChatColors.ServerMessage:
    /// the joining client receives the configured MOTD (or "Welcome to {world}!" when no
    /// MOTD is set) and "Current players: ...", while the host and other existing clients
    /// receive "{name} has joined.".
    /// </summary>
    private void AnnounceVanillaPlayerJoined(long peerId, string name)
    {
        string worldName = string.IsNullOrEmpty(MainScene?.WorldDisplayName) ? MainScene?.WorldName ?? string.Empty : MainScene.WorldDisplayName;
        var names = new List<string> { GetPeerDisplayName(1) };
        foreach (long id in ConnectedPeers)
        {
            if (id == 1) continue;
            if (_peerNames.TryGetValue(id, out string? peerName))
                names.Add(peerName);
        }
        names.Sort(StringComparer.Ordinal);
        // Vanilla greetPlayer: Main.motd replaces the "Welcome to {world}!" line verbatim
        // when non-empty; both are sent in ChatColors.ServerMessage to the joining client.
        foreach (string line in VanillaChat.GreetPlayerLines(worldName, _serverMotd, names))
            SendChatMessageToPeer(peerId, line, VanillaChat.ServerMessage);

        string joined = VanillaChat.Format("Legacy.LegacyMultiplayer.19", name);
        MainScene?.MainGameUi?.AddChatMessage(joined, VanillaChat.ServerMessage);
        foreach (long other in ConnectedPeers)
        {
            if (other == 1 || other == peerId) continue;
            SendChatMessageToPeer(other, joined, VanillaChat.ServerMessage);
        }
    }
}
