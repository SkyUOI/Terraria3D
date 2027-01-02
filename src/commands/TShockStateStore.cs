using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Godot;

namespace Terraria3D.commands;

public sealed class TShockGroup
{
    public string Name { get; set; } = "default";
    public string Parent { get; set; } = string.Empty;
    public string Prefix { get; set; } = string.Empty;
    public string Suffix { get; set; } = string.Empty;
    public string ChatColor { get; set; } = "ffffff";
    public List<string> Permissions { get; set; } = [];
    public List<string> NegatedPermissions { get; set; } = [];
}

public sealed class TShockUser
{
    public string Username { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Group { get; set; } = "default";
    public string RegisteredUtc { get; set; } = string.Empty;
}

public sealed class TShockWarp
{
    public string Name { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public bool Hidden { get; set; }
}

/// <summary>
/// 3D AABB voxel region protection (2D TShock X/Y rectangle mapped to 3D X/Y/Z voxel bounds).
/// </summary>
public sealed class TShockRegion3D
{
    public string Name { get; set; } = string.Empty;
    public int MinX { get; set; }
    public int MinY { get; set; }
    public int MinZ { get; set; }
    public int MaxX { get; set; }
    public int MaxY { get; set; }
    public int MaxZ { get; set; }
    public bool Protected { get; set; } = true;
    public int ZOrder { get; set; }
    public string Owner { get; set; } = string.Empty;
    public List<string> AllowedUsers { get; set; } = [];
    public List<string> AllowedGroups { get; set; } = [];

    public bool Contains(Vector3I voxel) =>
        voxel.X >= MinX && voxel.X <= MaxX &&
        voxel.Y >= MinY && voxel.Y <= MaxY &&
        voxel.Z >= MinZ && voxel.Z <= MaxZ;
}

public sealed class TShockBanEntry
{
    public string Target { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string IssuedBy { get; set; } = string.Empty;
    public long ExpiresUnixSeconds { get; set; } // 0 = permanent

    public bool IsExpired(long nowUnix) => ExpiresUnixSeconds > 0 && nowUnix >= ExpiresUnixSeconds;
}

public sealed class TShockServerConfigData
{
    public string Motd { get; set; } = string.Empty;
    public List<string> Rules { get; set; } = [];
    public bool WhitelistEnabled { get; set; }
    public List<string> Whitelist { get; set; } = [];
    public List<TShockGroup> Groups { get; set; } = [];
    public List<TShockUser> Users { get; set; } = [];
    public List<TShockBanEntry> Bans { get; set; } = [];
    public List<string> ItemBans { get; set; } = [];
    public List<string> TileBans { get; set; } = [];
    public List<string> ProjBans { get; set; } = [];
}

public sealed class TShockWorldConfigData
{
    public bool HasCustomSpawn { get; set; }
    public float SpawnX { get; set; }
    public float SpawnY { get; set; }
    public float SpawnZ { get; set; }
    public List<TShockWarp> Warps { get; set; } = [];
    public List<TShockRegion3D> Regions { get; set; } = [];
    public Dictionary<string, string> NpcRenames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public float CustomRespawnSeconds { get; set; } = -1f; // -1f = vanilla default
    public float CustomBossRespawnSeconds { get; set; } = -1f; // -1f = vanilla default
}

/// <summary>
/// Sidecar JSON storage for TShock groups, accounts, warps, 3D regions, bans, and MOTD/rules.
/// Keeps <c>.plr</c> / <c>.wld</c> save formats 100% untouched and backward compatible.
/// </summary>
public sealed class TShockStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public TShockServerConfigData Server { get; private set; } = new();
    public TShockWorldConfigData World { get; private set; } = new();
    public string AuthCode { get; private set; } = GenerateAuthCode();
    public bool PersistenceEnabled { get; set; } = true;

    private string _worldKey = "Default";

    public TShockStateStore()
    {
        EnsureDefaultGroups();
    }

    public void LoadForWorld(string? worldName)
    {
        _worldKey = SanitizeFileStem(string.IsNullOrWhiteSpace(worldName) ? "Default" : worldName!);
        if (!PersistenceEnabled)
        {
            EnsureDefaultGroups();
            return;
        }

        string serverPath = GetServerConfigPath();
        if (File.Exists(serverPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<TShockServerConfigData>(File.ReadAllText(serverPath));
                if (loaded != null) Server = loaded;
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[TShock] Failed to load server config: {ex.Message}");
            }
        }

        string worldPath = GetWorldConfigPath(_worldKey);
        if (File.Exists(worldPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<TShockWorldConfigData>(File.ReadAllText(worldPath));
                if (loaded != null) World = loaded;
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[TShock] Failed to load world config: {ex.Message}");
            }
        }
        else
        {
            World = new TShockWorldConfigData();
        }

        EnsureDefaultGroups();
    }

    public void SaveAll()
    {
        if (!PersistenceEnabled) return;
        try
        {
            string dir = GetConfigDirectory();
            Directory.CreateDirectory(dir);
            File.WriteAllText(GetServerConfigPath(), JsonSerializer.Serialize(Server, JsonOptions));
            File.WriteAllText(GetWorldConfigPath(_worldKey), JsonSerializer.Serialize(World, JsonOptions));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[TShock] Failed to save config: {ex.Message}");
        }
    }

    public void RegenerateAuthCode() => AuthCode = GenerateAuthCode();

    public void EnsureDefaultGroups()
    {
        if (Server.Groups.Count == 0)
            Server.Groups.AddRange(TShockPermissions.CreateDefaultGroups());
    }

    public TShockGroup? FindGroup(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : Server.Groups.FirstOrDefault(g => string.Equals(g.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    public TShockUser? FindUser(string? username) =>
        string.IsNullOrWhiteSpace(username)
            ? null
            : Server.Users.FirstOrDefault(u => string.Equals(u.Username, username.Trim(), StringComparison.OrdinalIgnoreCase));

    public TShockWarp? FindWarp(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : World.Warps.FirstOrDefault(w => string.Equals(w.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    public TShockRegion3D? FindRegion(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : World.Regions.FirstOrDefault(r => string.Equals(r.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    public bool GroupHasPermission(string? groupName, string? permission)
    {
        if (string.IsNullOrWhiteSpace(permission)) return true;
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var chain = new List<TShockGroup>();
        string? currentName = string.IsNullOrWhiteSpace(groupName) ? "default" : groupName;
        while (!string.IsNullOrWhiteSpace(currentName) && visited.Add(currentName))
        {
            var g = FindGroup(currentName);
            if (g == null) break;
            chain.Add(g);
            currentName = g.Parent;
        }

        // Evaluate child -> parent: explicit negation in a group overrides inherited grants.
        bool granted = false;
        foreach (var group in chain)
        {
            if (group.NegatedPermissions.Any(n => TShockPermissions.Matches(n, permission)))
                return false;
            if (group.Permissions.Any(p => TShockPermissions.Matches(p, permission)))
                granted = true;
        }
        return granted;
    }

    public bool CanModifyVoxel(Vector3I voxel, string playerName, string groupName)
    {
        if (GroupHasPermission(groupName, TShockPermissions.AdminRegion))
            return true;

        TShockRegion3D? topRegion = null;
        foreach (var region in World.Regions)
        {
            if (!region.Protected || !region.Contains(voxel)) continue;
            if (topRegion == null || region.ZOrder >= topRegion.ZOrder)
                topRegion = region;
        }

        if (topRegion == null) return true;
        if (string.Equals(topRegion.Owner, playerName, StringComparison.OrdinalIgnoreCase))
            return true;
        if (topRegion.AllowedUsers.Any(u => string.Equals(u, playerName, StringComparison.OrdinalIgnoreCase)))
            return true;
        if (topRegion.AllowedGroups.Any(g => string.Equals(g, groupName, StringComparison.OrdinalIgnoreCase)))
            return true;
        return false;
    }

    public bool IsBanned(string target, out TShockBanEntry? activeBan)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        activeBan = Server.Bans.FirstOrDefault(b =>
            string.Equals(b.Target, target, StringComparison.OrdinalIgnoreCase) && !b.IsExpired(now));
        return activeBan != null;
    }

    public static (string Salt, string Hash) HashPassword(string password)
    {
        byte[] saltBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        string salt = Convert.ToHexString(saltBytes);
        string hash = ComputeSaltedHash(password, salt);
        return (salt, hash);
    }

    public static bool VerifyPassword(string password, string salt, string expectedHash)
    {
        string actual = ComputeSaltedHash(password, salt);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actual),
            Encoding.UTF8.GetBytes(expectedHash ?? string.Empty));
    }

    private static string ComputeSaltedHash(string password, string salt)
    {
        byte[] payload = Encoding.UTF8.GetBytes($"{salt}:{password}");
        return Convert.ToHexString(SHA256.HashData(payload));
    }

    private static string GenerateAuthCode() =>
        System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 999999).ToString();

    private static string GetConfigDirectory() =>
        ProjectSettings.GlobalizePath("user://TShockConfig");

    private static string GetServerConfigPath() =>
        Path.Combine(GetConfigDirectory(), "server.json");

    private static string GetWorldConfigPath(string worldKey) =>
        Path.Combine(GetConfigDirectory(), $"world_{worldKey}.json");

    private static string SanitizeFileStem(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
            sb.Append(char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_');
        return sb.Length > 0 ? sb.ToString() : "Default";
    }
}
