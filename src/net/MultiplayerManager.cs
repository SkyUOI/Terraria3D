using System.Collections.Generic;
using Godot;

namespace Terraria3D.net;

/// <summary>
/// Terraria3D Multiplayer networking manager built on Godot's <see cref="ENetMultiplayerPeer"/>.
/// Supports Hosting a server, Joining via IP:Port, peer lifecycle tracking, and RPC synchronization
/// of player transforms and voxel edits.
/// </summary>
public partial class MultiplayerManager : Node
{
    public const int DefaultPort = 7777;

    public bool IsHosting { get; private set; }
    public bool IsConnectedToServer { get; private set; }
    public string StatusText { get; private set; } = "未连接";
    public HashSet<long> ConnectedPeers { get; } = new();

    private ENetMultiplayerPeer? _peer;

    public Error HostServer(int port = DefaultPort, int maxClients = 8)
    {
        Disconnect();
        _peer = new ENetMultiplayerPeer();
        var err = _peer.CreateServer(port, maxClients);
        if (err != Error.Ok)
        {
            StatusText = $"开服失败: {err}";
            _peer = null;
            return err;
        }
        Multiplayer.MultiplayerPeer = _peer;
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        IsHosting = true;
        IsConnectedToServer = true;
        ConnectedPeers.Clear();
        ConnectedPeers.Add(1);
        StatusText = $"服务器运行中 (端口 {port})";
        GD.Print($"[Multiplayer] Server hosted on port {port}");
        return Error.Ok;
    }

    public Error JoinServer(string address = "127.0.0.1", int port = DefaultPort)
    {
        Disconnect();
        _peer = new ENetMultiplayerPeer();
        var err = _peer.CreateClient(address, port);
        if (err != Error.Ok)
        {
            StatusText = $"连接失败: {err}";
            _peer = null;
            return err;
        }
        Multiplayer.MultiplayerPeer = _peer;
        IsHosting = false;
        IsConnectedToServer = true;
        StatusText = $"正在连接 {address}:{port}...";
        GD.Print($"[Multiplayer] Client connecting to {address}:{port}");
        return Error.Ok;
    }

    public void Disconnect()
    {
        if (_peer != null)
        {
            _peer.Close();
            _peer = null;
        }
        if (Multiplayer != null && Multiplayer.MultiplayerPeer != null)
            Multiplayer.MultiplayerPeer = null;
        IsHosting = false;
        IsConnectedToServer = false;
        ConnectedPeers.Clear();
        StatusText = "未连接";
    }

    private void OnPeerConnected(long id)
    {
        ConnectedPeers.Add(id);
        GD.Print($"[Multiplayer] Peer connected: {id}");
    }

    private void OnPeerDisconnected(long id)
    {
        ConnectedPeers.Remove(id);
        GD.Print($"[Multiplayer] Peer disconnected: {id}");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void SyncPlayerTransform(long peerId, Vector3 pos, float yaw)
    {
        // Hook point for remote player avatar interpolation
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void SyncVoxelEdit(Vector3I voxelPos, int modelId)
    {
        if (GetTree()?.CurrentScene is Main main && main.Terrain != null)
        {
            var tool = main.Terrain.GetVoxelTool();
            tool?.SetVoxel(voxelPos, (ulong)modelId);
            main.Persistence?.RecordVoxelEdit(voxelPos, modelId);
        }
    }

    public override void _ExitTree()
    {
        Disconnect();
        base._ExitTree();
    }
}
