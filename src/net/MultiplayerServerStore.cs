using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Terraria3D.net;

/// <summary>One remembered / discovered multiplayer server entry.</summary>
public sealed class MultiplayerServerEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = "127.0.0.1";
    public int Port { get; set; } = MultiplayerManager.DefaultPort;
    public string Password { get; set; } = string.Empty;
    public bool Favorite { get; set; }
    /// <summary>Privacy flag: mask address/password in the lobby list.</summary>
    public bool Hidden { get; set; }
    public int WorldSize { get; set; }
    public bool HasPassword { get; set; }
    public long LastUsedUtcTicks { get; set; }
    public string Source { get; set; } = "History";

    public string Key => $"{Address.Trim().ToLowerInvariant()}:{Port}";
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? $"{Address}:{Port}" : Name;
    public string MaskedAddress => Hidden ? "••••••••" : $"{Address}:{Port}";
}

/// <summary>Persists favorite/history server entries in user://MultiplayerServers.json.</summary>
public static class MultiplayerServerStore
{
    private sealed class StoreFile
    {
        public List<MultiplayerServerEntry> Servers { get; set; } = [];
    }

    public static string PathOverrideForTest { get; set; } = string.Empty;
    public static string StorePath => string.IsNullOrEmpty(PathOverrideForTest)
        ? ProjectSettings.GlobalizePath("user://MultiplayerServers.json")
        : PathOverrideForTest;

    private static List<MultiplayerServerEntry>? _cache;

    public static void Reload() => _cache = null;

    public static List<MultiplayerServerEntry> Load()
    {
        if (_cache != null) return _cache;
        _cache = new List<MultiplayerServerEntry>();
        try
        {
            if (File.Exists(StorePath))
            {
                var file = JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(StorePath));
                if (file?.Servers != null)
                {
                    foreach (var entry in file.Servers)
                    {
                        if (entry == null || string.IsNullOrWhiteSpace(entry.Address)) continue;
                        if (string.IsNullOrWhiteSpace(entry.Id)) entry.Id = Guid.NewGuid().ToString("N");
                        entry.Port = Math.Clamp(entry.Port, 1, 65535);
                        _cache.Add(entry);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Failed to read server history: {ex.Message}");
        }
        return _cache;
    }

    public static void Save()
    {
        try
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(StorePath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            SaveFiles.Write(StorePath, new StoreFile { Servers = Load().ToList() });
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Failed to write server history: {ex.Message}");
        }
    }

    public static MultiplayerServerEntry RecordUsed(string address, int port, string password,
        string name = "", bool favorite = false, bool hidden = false)
    {
        string normalized = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
        var list = Load();
        var entry = list.FirstOrDefault(e =>
            string.Equals(e.Address, normalized, StringComparison.OrdinalIgnoreCase) && e.Port == port);
        bool isNew = entry == null;
        if (entry == null)
        {
            entry = new MultiplayerServerEntry { Address = normalized, Port = port };
            list.Add(entry);
        }
        // History entries created implicitly by joining must not remember a password unless user saved it.
        if (isNew) entry.Password = password ?? string.Empty;
        else if (!string.IsNullOrEmpty(password)) entry.Password = password;
        if (!string.IsNullOrWhiteSpace(name)) entry.Name = name.Trim();
        entry.HasPassword = !string.IsNullOrEmpty(entry.Password);
        if (favorite) entry.Favorite = true;
        if (hidden) entry.Hidden = true;
        entry.LastUsedUtcTicks = DateTime.UtcNow.Ticks;
        Save();
        return entry;
    }

    public static MultiplayerServerEntry AddOrUpdate(string address, int port, string name, string password,
        bool favorite = false, bool hidden = false)
    {
        string normalized = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
        var list = Load();
        var entry = list.FirstOrDefault(e =>
            string.Equals(e.Address, normalized, StringComparison.OrdinalIgnoreCase) && e.Port == port);
        if (entry == null)
        {
            entry = new MultiplayerServerEntry { Address = normalized, Port = port };
            list.Add(entry);
        }
        entry.Name = name?.Trim() ?? string.Empty;
        entry.Password = password ?? string.Empty;
        entry.HasPassword = !string.IsNullOrEmpty(entry.Password);
        entry.Favorite = favorite;
        entry.Hidden = hidden;
        entry.LastUsedUtcTicks = DateTime.UtcNow.Ticks;
        entry.Source = "History";
        Save();
        return entry;
    }

    public static bool Delete(string idOrKey)
    {
        var list = Load();
        int removed = list.RemoveAll(e => e.Id == idOrKey || e.Key == idOrKey ||
            string.Equals(e.Key, idOrKey, StringComparison.OrdinalIgnoreCase));
        if (removed > 0) Save();
        return removed > 0;
    }

    public static bool ToggleFavorite(string id)
    {
        var entry = Load().FirstOrDefault(e => e.Id == id);
        if (entry == null) return false;
        entry.Favorite = !entry.Favorite;
        Save();
        return entry.Favorite;
    }

    public static bool ToggleHidden(string id)
    {
        var entry = Load().FirstOrDefault(e => e.Id == id);
        if (entry == null) return false;
        entry.Hidden = !entry.Hidden;
        Save();
        return entry.Hidden;
    }

    public static List<MultiplayerServerEntry> List(bool favoritesOnly = false)
    {
        var list = Load();
        if (favoritesOnly) list = list.Where(e => e.Favorite).ToList();
        return list.OrderByDescending(e => e.Favorite)
            .ThenByDescending(e => e.LastUsedUtcTicks)
            .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

/// <summary>LAN server discovery broadcast/listen using Godot PacketPeerUdp.</summary>
public static class LanDiscovery
{
    public const int DefaultDiscoveryPort = 17890;
    public const string AppTag = "Terraria3D-LAN";
    public static int DiscoveryPort { get; set; } = DefaultDiscoveryPort;
    public static int BroadcastIntervalMs { get; set; } = 1000;
    public static int EntryTimeoutMs { get; set; } = 5000;
    public static bool EnableLoopback { get; set; } = true;

    public sealed class DiscoveredServer
    {
        public string Name { get; set; } = string.Empty;
        public string WorldName { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public int Port { get; set; }
        public int Players { get; set; }
        public int MaxPlayers { get; set; }
        public bool HasPassword { get; set; }
        public int WorldSize { get; set; }
        public long LastSeenMs { get; set; }
    }

    private static PacketPeerUdp? _listener;
    private static PacketPeerUdp? _broadcaster;
    private static readonly Dictionary<string, DiscoveredServer> _found = new(StringComparer.OrdinalIgnoreCase);
    private static long _lastBroadcastMs;
    private static bool _listenerFailed;

    public static IReadOnlyList<DiscoveredServer> Found => _found.Values.ToList();
    public static int FoundCount => _found.Count;
    public static int PacketsSent { get; private set; }
    public static int PacketsReceived { get; private set; }
    public static bool ListenerActive => _listener != null;

    public static void Reset()
    {
        _listener?.Close();
        _broadcaster?.Close();
        _listener = null;
        _broadcaster = null;
        _found.Clear();
        _listenerFailed = false;
        PacketsSent = 0;
        PacketsReceived = 0;
    }

    public static bool EnsureListener()
    {
        if (_listener != null) return true;
        if (_listenerFailed) return false;
        try
        {
            var udp = new PacketPeerUdp();
            var err = udp.Bind(DiscoveryPort, "0.0.0.0");
            if (err != Error.Ok)
            {
                _listenerFailed = true;
                return false;
            }
            _listener = udp;
            return true;
        }
        catch
        {
            _listenerFailed = true;
            return false;
        }
    }

    public static void Poll(long nowMs)
    {
        if (!EnsureListener()) return;
        var packets = _listener!.GetAvailablePacketCount();
        for (int i = 0; i < packets; i++)
        {
            byte[] data = _listener.GetPacket();
            if (data == null || data.Length == 0) continue;
            try
            {
                string text = System.Text.Encoding.UTF8.GetString(data);
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                if (!root.TryGetProperty("app", out var app) || app.GetString() != AppTag) continue;
                string address = root.TryGetProperty("address", out var addr) && !string.IsNullOrWhiteSpace(addr.GetString())
                    ? addr.GetString()!
                    : _listener.GetPacketIP();
                int port = root.TryGetProperty("port", out var portEl) ? portEl.GetInt32() : MultiplayerManager.DefaultPort;
                string key = $"{address}:{port}";
                _found[key] = new DiscoveredServer
                {
                    Name = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty,
                    WorldName = root.TryGetProperty("world", out var worldEl) ? worldEl.GetString() ?? string.Empty : string.Empty,
                    Address = address,
                    Port = port,
                    Players = root.TryGetProperty("players", out var playersEl) ? playersEl.GetInt32() : 0,
                    MaxPlayers = root.TryGetProperty("max", out var maxEl) ? maxEl.GetInt32() : 8,
                    HasPassword = root.TryGetProperty("password", out var pwdEl) && pwdEl.GetBoolean(),
                    WorldSize = root.TryGetProperty("size", out var sizeEl) ? sizeEl.GetInt32() : 0,
                    LastSeenMs = nowMs,
                };
                PacketsReceived++;
            }
            catch
            {
                // Ignore unrelated UDP traffic.
            }
        }
        var expired = _found.Where(kv => nowMs - kv.Value.LastSeenMs > EntryTimeoutMs).Select(kv => kv.Key).ToList();
        foreach (string key in expired) _found.Remove(key);
        // Also remove servers that stopped broadcasting even if Poll is called sporadically.
    }

    public static void Broadcast(string name, string worldName, int port, int players, int maxPlayers,
        bool hasPassword, int worldSize, long nowMs, bool force = false)
    {
        if (!force && nowMs - _lastBroadcastMs < BroadcastIntervalMs) return;
        _lastBroadcastMs = nowMs;
        if (_broadcaster == null)
        {
            try
            {
                var udp = new PacketPeerUdp();
                udp.SetBroadcastEnabled(true);
                _broadcaster = udp;
            }
            catch
            {
                return;
            }
        }
        string payload = JsonSerializer.Serialize(new
        {
            app = AppTag,
            name,
            world = worldName,
            port,
            players,
            max = maxPlayers,
            password = hasPassword,
            size = worldSize,
        });
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(payload);
        try
        {
            _broadcaster.SetDestAddress("255.255.255.255", DiscoveryPort);
            var err = _broadcaster.PutPacket(bytes);
            if (err == Error.Ok) PacketsSent++;
            if (EnableLoopback)
            {
                _broadcaster.SetDestAddress("127.0.0.1", DiscoveryPort);
                if (_broadcaster.PutPacket(bytes) == Error.Ok) PacketsSent++;
            }
        }
        catch
        {
            // Broadcast is best-effort.
        }
    }

    public static void StopBroadcast()
    {
        _broadcaster?.Close();
        _broadcaster = null;
        _lastBroadcastMs = 0;
    }
}
