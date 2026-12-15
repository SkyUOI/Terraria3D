using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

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

    // Pending menu intent survives the start_game -> main scene change.
    public static bool PendingHost { get; private set; }
    public static int PendingHostPort { get; private set; } = DefaultPort;
    public static string PendingJoinAddress { get; private set; } = string.Empty;
    public static int PendingJoinPort { get; private set; } = DefaultPort;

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
            ClearPending();
            return true;
        }
        if (!string.IsNullOrEmpty(PendingJoinAddress))
        {
            port = PendingJoinPort;
            ClearPending();
            return true;
        }
        port = DefaultPort;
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
    private readonly Dictionary<long, NetworkEntityProxy> _proxies = new();
    private readonly Dictionary<long, NetworkDropProxy> _dropProxies = new();
    private readonly Dictionary<long, Entity> _hostEntities = new();
    private readonly Dictionary<long, DroppedItem> _hostDrops = new();
    private readonly Dictionary<long, VoxelViewer> _remoteViewers = new();
    private long _nextNetId;
    private float _syncTimer;
    private float _entitySyncTimer;
    private bool _signalsBound;

    public bool IsClient => SessionActive && !IsHosting;
    public int ProxyCount => _proxies.Count;
    public int DropProxyCount => _dropProxies.Count;
    public int HostEntityCount => _hostEntities.Count;
    public int HostDropCount => _hostDrops.Count;
    public int RemoteViewerCount => _remoteViewers.Count;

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
        if (_peer != null)
        {
            _peer.Close();
            _peer = null;
        }
        if (Multiplayer != null && Multiplayer.MultiplayerPeer != null)
            Multiplayer.MultiplayerPeer = null;
        ClearRemotes();
        ClearRemoteViewers();
        ClearNetworkEntityMirrors();
        _hostEntities.Clear();
        _hostDrops.Clear();
        _nextNetId = 0;
        _peerNames.Clear();
        _pendingRemoteEdits.Clear();
        IsHosting = false;
        IsConnectedToServer = false;
        HandshakeCompleted = false;
        ConnectedPeers.Clear();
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
        _peerNames.Remove(id);
        RemoveRemoteViewer(id);
        RemoveRemote(id);
        if (IsHosting)
        {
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
        StatusText = string.Format(Tr("Main.Terraria3D.MP.Status.HostingOnline"), Port, ConnectedPeers.Count);
        GD.Print($"[Multiplayer] Hello from peer {sender} ({name})");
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
        RemoveRemote(peerId);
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
        GD.Print($"[Multiplayer] Peer {sender} edited voxel {voxelPos} -> {modelId}");
        // Applying the edit on the host VoxelTerrain triggers
        // VoxelTerrainMultiplayerSynchronizer.send_area(), which broadcasts the
        // compressed edited area to every remote VoxelViewer in range.
        ApplyVoxelEditLocal(voxelPos, modelId);
        if (MainScene?.VoxelSync == null)
            Rpc("ClientApplyVoxelEdit", voxelPos, modelId);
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
        if (IsHosting)
        {
            // Host edits already go through VoxelTool -> VoxelTerrain.post_edit_area(),
            // which the voxel synchronizer replicates automatically.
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
        if (_hostEntities.Remove(id))
            Rpc("ClientRemoveEntity", id);
    }

    public void TrackHostDrop(DroppedItem drop)
    {
        if (!IsHosting || drop == null || !GodotObject.IsInstanceValid(drop)) return;
        if (drop.HasMeta("net_id")) return;
        long id = ++_nextNetId;
        drop.SetMeta("net_id", id);
        _hostDrops[id] = drop;
        Rpc("ClientSpawnDrop", id, drop.ItemId, drop.Amount, drop.GlobalPosition);
    }

    public void NotifyDropRemoved(DroppedItem drop)
    {
        if (!IsHosting || drop == null) return;
        if (!drop.HasMeta("net_id")) return;
        long id = drop.GetMeta("net_id").AsInt64();
        if (_hostDrops.Remove(id))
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

    private void ApplyHostEntityDamage(long netId, int amount, int damageType)
    {
        if (!IsHosting) return;
        if (!_hostEntities.TryGetValue(netId, out var entity) || !GodotObject.IsInstanceValid(entity) || entity.IsDead)
            return;
        entity.TakeDamage(Mathf.Max(1, amount), Vector3.Zero, 2f, (DamageType)Mathf.Clamp(damageType, 0, 6));
    }

    private void BroadcastEntityState(long netId, Entity entity)
    {
        if (!IsHosting || !GodotObject.IsInstanceValid(entity)) return;
        int hp = entity.Health?.CurrentHealth ?? 0;
        int maxHp = entity.Health?.MaxHealth ?? 1;
        bool isBoss = entity is Boss || entity.IsInGroup("boss");
        Rpc("ClientSyncEntity", netId, entity.TypeId, entity.GlobalPosition, entity.Rotation.Y, hp, maxHp, isBoss);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestEntityDamage(long netId, int amount, int damageType)
    {
        if (!IsHosting) return;
        ApplyHostEntityDamage(netId, amount, damageType);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestBossSpawn(string typeId)
    {
        if (!IsHosting) return;
        MainScene?.SpawnManager?.SpawnBossNearPlayer(typeId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSyncEntity(long netId, string typeId, Vector3 pos, float yaw, int health, int maxHealth, bool isBoss)
    {
        if (IsHosting) return;
        var proxy = EnsureProxy(netId, typeId, isBoss);
        proxy.ApplyNetworkState(pos, yaw, health, maxHealth);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveEntity(long netId)
    {
        if (_proxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
            proxy.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnDrop(long netId, string itemId, int amount, Vector3 pos)
    {
        if (_dropProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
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
            Position = pos,
        };
        parent.AddChild(drop);
        _dropProxies[netId] = drop;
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
                continue;
            }
            BroadcastEntityState(id, entity);
        }
        if (deadEntities != null)
        {
            foreach (long id in deadEntities)
            {
                _hostEntities.Remove(id);
                Rpc("ClientRemoveEntity", id);
            }
        }
        List<long>? removedDrops = null;
        foreach (var (id, drop) in _hostDrops)
        {
            if (!GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion())
            {
                removedDrops ??= new();
                removedDrops.Add(id);
                continue;
            }
            Rpc("ClientSyncDrop", id, drop.GlobalPosition);
        }
        if (removedDrops != null)
        {
            foreach (long id in removedDrops)
            {
                _hostDrops.Remove(id);
                Rpc("ClientRemoveDrop", id);
            }
        }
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

    public long FirstDropNetId()
    {
        foreach (var id in _dropProxies.Keys) return id;
        return 0;
    }

    public string GetDropItemId(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.ItemId : string.Empty;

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
        }
        else
        {
            _pendingRemoteEdits.Add((voxelPos, modelId));
        }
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
            _syncTimer += (float)delta;
            if (_syncTimer >= TransformSyncInterval)
            {
                _syncTimer = 0f;
                SendLocalTransform();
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
        }

        PumpPendingRemoteEdits();
    }

    private void SendLocalTransform()
    {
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
        if (GodotObject.IsInstanceValid(viewer)) viewer.QueueFree();
    }

    private void ClearRemoteViewers()
    {
        foreach (var viewer in _remoteViewers.Values)
            if (GodotObject.IsInstanceValid(viewer)) viewer.QueueFree();
        _remoteViewers.Clear();
    }

    private void ApplyRemoteTransformLocal(long peerId, Vector3 pos, float yaw)
    {
        if (!_remotes.TryGetValue(peerId, out var avatar) || !GodotObject.IsInstanceValid(avatar)) return;
        avatar.SetTarget(pos, yaw);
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
