using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

public class WorldFile
{
    public const string WldDir = "user://Worlds";
    public const string ChunksDir = "Chunks";
    /// <summary>Prefix for isolated multiplayer client cache worlds (never listed as single-player worlds).</summary>
    public const string ClientCachePrefix = "__mpcache_";
    public const string ClientCacheRoot = "user://MultiplayerCache";

    public static bool IsClientCacheName(string? name) =>
        !string.IsNullOrEmpty(name) && name.StartsWith(ClientCachePrefix, StringComparison.Ordinal);

    public static string NewClientCacheName(string address, int port)
    {
        string key = (address ?? "127.0.0.1").Trim().ToLowerInvariant() + ":" + port;
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in key) hash = (hash ^ c) * 16777619u;
            return $"{ClientCachePrefix}{port}_{hash:x8}";
        }
    }

    /// <summary>Create/load an isolated client cache world. Never touches normal Worlds saves.</summary>
    public static void PrepareClientCacheWorld(string cacheName, WldData? hostIdentity = null)
    {
        if (!IsClientCacheName(cacheName)) return;
        string dir = GetWorldDataPath(cacheName);
        string wldPath = GetWldFilePath(cacheName);
        bool exists = File.Exists(wldPath);
        if (exists && hostIdentity == null) return;
        // Rebuild from scratch whenever the authoritative host identity changes.
        if (exists)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch { /* best-effort; stale files are overwritten below */ }
            Directory.CreateDirectory(dir);
        }
        Directory.CreateDirectory(dir);
        var data = hostIdentity != null
            ? new WldData(hostIdentity.Seed)
            {
                WorldName = cacheName,
                HostWorldName = string.IsNullOrEmpty(hostIdentity.HostWorldName)
                    ? hostIdentity.WorldName : hostIdentity.HostWorldName,
                Seed = hostIdentity.Seed,
                RandomState = hostIdentity.RandomState,
                WorldSize = string.IsNullOrEmpty(hostIdentity.WorldSize) ? "Medium" : hostIdentity.WorldSize,
                Difficulty = string.IsNullOrEmpty(hostIdentity.Difficulty) ? "Classic" : hostIdentity.Difficulty,
                WorldEvil = hostIdentity.WorldEvil == "Crimson" ? "Crimson" : "Corruption",
                DrunkWorld = hostIdentity.DrunkWorld,
                GetGoodWorld = hostIdentity.GetGoodWorld,
                RemixWorld = hostIdentity.RemixWorld,
                NotTheBeesWorld = hostIdentity.NotTheBeesWorld,
                NoTrapsWorld = hostIdentity.NoTrapsWorld,
                TenthAnniversaryWorld = hostIdentity.TenthAnniversaryWorld,
                InfectedWorld = hostIdentity.InfectedWorld,
                DontStarveWorld = hostIdentity.DontStarveWorld,
                RainsForAYearWorld = hostIdentity.RainsForAYearWorld,
                MoreLightningWorld = hostIdentity.MoreLightningWorld,
                NoLightningWorld = hostIdentity.NoLightningWorld,
                SkyblockWorld = hostIdentity.SkyblockWorld,
                VampireWorld = hostIdentity.VampireWorld,
                CreatedAt = hostIdentity.CreatedAt,
            }
            : new WldData(2111255746u)
            {
                WorldName = cacheName,
                HostWorldName = cacheName,
                WorldSize = "Medium",
                Difficulty = "Classic",
                WorldEvil = "Corruption",
            };
        try
        {
            SaveFiles.Write(wldPath, data);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldFile] Failed to prepare isolated client cache '{cacheName}': {ex.Message}");
        }
    }

    public static void DeleteClientCache(string cacheName)
    {
        if (!IsClientCacheName(cacheName)) return;
        string dir = GetWorldDataPath(cacheName);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    public static WldData? ReadWorldDataRaw(string worldName)
    {
        try
        {
            string path = GetWldFilePath(worldName);
            if (!File.Exists(path)) return null;
            using var f = File.OpenRead(path);
            return JsonSerializer.Deserialize<WldData>(f);
        }
        catch
        {
            return null;
        }
    }

    public static List<WldData> ListWorlds()
    {
        var result = new List<WldData>();
        string dir = ProjectSettings.GlobalizePath(WldDir);
        if (!Directory.Exists(dir)) return result;

        foreach (string file in Directory.GetFiles(dir, "*.wld"))
        {
            try
            {
                using var f = File.OpenRead(file);
                var data = JsonSerializer.Deserialize<WldData>(f);
                if (data != null && !string.IsNullOrEmpty(data.WorldName))
                    result.Add(data);
            }
            catch
            {
                // Skip malformed world files
            }
        }
        result.Sort((a, b) => string.Compare(a.WorldName, b.WorldName, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    public static bool WorldExists(string wldName) => File.Exists(GetWldFilePath(wldName));

    /// <summary>
    /// Load world data from a file, or create a new one if it can't be found.
    /// </summary>
    /// <param name="wldName">Name of the world.</param>
    /// <param name="main">Main godot node.</param>
    public static void LoadOrCreate(string wldName, Main main)
    {
        var path = GetWorldDataPath(wldName);
        Directory.CreateDirectory(path);
        path = GetWldFilePath(wldName);

        try
        {
            GD.Print($"loading world at {path}");
            using var f = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<WldData>(f);
            ApplyData(wldName, data, main);
        }
        catch (FileNotFoundException)
        {
            CreateWorld(wldName);
            using var f = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<WldData>(f);
            ApplyData(wldName, data, main);
        }
    }

    private static void ApplyData(string wldName, WldData? data, Main main)
    {
        if (data == null) return;
        main.WorldName = data.WorldName;
        main.WorldDisplayName = string.IsNullOrEmpty(data.HostWorldName) ? data.WorldName : data.HostWorldName;
        main.SetWorldSeed(data.Seed);
        main.WorldDifficulty = string.IsNullOrEmpty(data.Difficulty) ? "Classic" : data.Difficulty;
        string normalizedSize = WorldPlan.NormalizeWorldSize(data.WorldSize);
        main.WorldSize = normalizedSize;
        var rand = new RandomNumberGenerator
        {
            State = data.RandomState
        };
        main.WorldRandom = rand;
        BiomeDetector.WorldEvil = string.IsNullOrEmpty(data.WorldEvil) ? "Corruption" : data.WorldEvil;
        BiomeDetector.SeedAll((int)data.Seed, data.DrunkWorld, data.GetGoodWorld, data.RemixWorld,
            data.NotTheBeesWorld, data.NoTrapsWorld, data.TenthAnniversaryWorld, normalizedSize,
            data.InfectedWorld, data.DontStarveWorld);
        // Vanilla Main.skyblockWorld / WorldGen.Skyblock.lowTiles (weather SceneMetrics 300 branch).
        WorldPlan.SetSkyblockWorld(data.SkyblockWorld);
        WorldPlan.SetVampireWorld(data.VampireWorld);
        WorldPlan.SetRainsForAYearWorld(data.RainsForAYearWorld);
        WorldPlan.SetMoreLightningWorld(data.MoreLightningWorld);
        WorldPlan.SetNoLightningWorld(data.NoLightningWorld);
        if (main.GetNodeOrNull<WorldProgress>("WorldProgress") == null)
            main.AddChild(new WorldProgress { Name = "WorldProgress" });
    }

    public static WldData BuildWorldData(
        string wldName,
        string? seedText = null,
        string worldSize = "Medium",
        string difficulty = "Classic",
        string worldEvil = "Random")
    {
        uint seed;
        uint? numericSeed = null;
        if (!string.IsNullOrWhiteSpace(seedText))
        {
            string trimmed = seedText.Trim();
            if (uint.TryParse(trimmed, out uint parsed))
            {
                seed = parsed;
                numericSeed = parsed;
            }
            else if (trimmed.Contains('|'))
            {
                string[] parts = trimmed.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length > 0 && uint.TryParse(parts[^1], out uint pipeSeed))
                {
                    seed = pipeSeed;
                    numericSeed = pipeSeed;
                }
                else
                {
                    seed = StableSeedFromText(trimmed);
                }
            }
            else
            {
                seed = StableSeedFromText(trimmed);
            }
        }
        else
        {
            seed = GD.Randi();
        }
        var special = WorldPlan.DetectSpecialSeedFlags(seedText, numericSeed);

        string resolvedEvil = worldEvil == "Random"
            ? ((seed & 1) == 0 ? "Corruption" : "Crimson")
            : worldEvil;

        return new WldData(seed)
        {
            WorldName = wldName,
            WorldSize = WorldPlan.NormalizeWorldSize(worldSize),
            Difficulty = difficulty,
            WorldEvil = resolvedEvil,
            DrunkWorld = special.Drunk,
            GetGoodWorld = special.GetGood,
            RemixWorld = special.Remix,
            NotTheBeesWorld = special.NotTheBees,
            NoTrapsWorld = special.NoTraps,
            TenthAnniversaryWorld = special.TenthAnniversary,
            InfectedWorld = special.Infected,
            DontStarveWorld = special.DontStarve,
            RainsForAYearWorld = special.RainsForAYear,
            MoreLightningWorld = special.MoreLightning,
            NoLightningWorld = special.NoLightning,
            SkyblockWorld = special.Skyblock,
            VampireWorld = special.Vampire,
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd"),
        };
    }

    public static void CreateWorld(
        string wldName,
        string? seedText = null,
        string worldSize = "Medium",
        string difficulty = "Classic",
        string worldEvil = "Random")
    {
        var data = BuildWorldData(wldName, seedText, worldSize, difficulty, worldEvil);
        SaveWorldMeta(data);
    }

    public static void SaveWorldMeta(WldData data)
    {
        if (string.IsNullOrEmpty(data.WorldName)) return;
        Directory.CreateDirectory(GetWorldDataPath(data.WorldName));
        SaveFiles.Write(GetWldFilePath(data.WorldName), data);
    }

    /// <summary>
    /// Host-authoritative multiplayer reset: adopt the host world's seed, evil, and difficulty
    /// for the local replica and clear stale local chunks/state before the scene reloads.
    /// </summary>
    public static void ResetWorldForMultiplayer(string localWorldName, uint seed, string worldEvil, string difficulty,
        WldData? hostIdentity = null)
    {
        string name = string.IsNullOrEmpty(localWorldName) ? "Test" : localWorldName;
        string dataDir = GetWorldDataPath(name);
        Directory.CreateDirectory(dataDir);
        string chunksDir = GetChunksPath(name);
        try
        {
            if (Directory.Exists(chunksDir)) Directory.Delete(chunksDir, true);
            string statePath = WorldPersistence.GetStatePath(name);
            if (File.Exists(statePath)) File.Delete(statePath);
            string mapDir = dataDir.PathJoin("Maps");
            if (Directory.Exists(mapDir)) Directory.Delete(mapDir, true);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldFile] Failed to clear stale local world data for '{name}': {ex.Message}");
        }
        string resolvedDifficulty = string.IsNullOrEmpty(difficulty) ? "Classic" : difficulty;
        string resolvedEvil = worldEvil == "Crimson" ? "Crimson" : "Corruption";
        var data = new WldData(seed)
        {
            WorldName = name,
            HostWorldName = string.IsNullOrEmpty(hostIdentity?.HostWorldName)
                ? hostIdentity?.WorldName ?? string.Empty : hostIdentity!.HostWorldName,
            WorldSize = WorldPlan.NormalizeWorldSize(hostIdentity?.WorldSize ?? "Medium"),
            Difficulty = resolvedDifficulty,
            WorldEvil = resolvedEvil,
            DrunkWorld = hostIdentity?.DrunkWorld ?? false,
            GetGoodWorld = hostIdentity?.GetGoodWorld ?? false,
            RemixWorld = hostIdentity?.RemixWorld ?? false,
            NotTheBeesWorld = hostIdentity?.NotTheBeesWorld ?? false,
            NoTrapsWorld = hostIdentity?.NoTrapsWorld ?? false,
            TenthAnniversaryWorld = hostIdentity?.TenthAnniversaryWorld ?? false,
            InfectedWorld = hostIdentity?.InfectedWorld ?? false,
            DontStarveWorld = hostIdentity?.DontStarveWorld ?? false,
            RainsForAYearWorld = hostIdentity?.RainsForAYearWorld ?? false,
            MoreLightningWorld = hostIdentity?.MoreLightningWorld ?? false,
            NoLightningWorld = hostIdentity?.NoLightningWorld ?? false,
            SkyblockWorld = hostIdentity?.SkyblockWorld ?? false,
            VampireWorld = hostIdentity?.VampireWorld ?? false,
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd"),
        };
        SaveWorldMeta(data);
    }

    public static WldData? ReadWorldData(string wldName)
    {
        try
        {
            string path = GetWldFilePath(wldName);
            if (!File.Exists(path)) return null;
            using var f = File.OpenRead(path);
            return JsonSerializer.Deserialize<WldData>(f);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Read only the world-select summary flags from world_state.json. Mirrors vanilla
    /// WorldFileData.IsHardMode / DefeatedMoonlord used by AWorldListItem/UIWorldListItem.
    /// </summary>
    public static WorldListProgress ReadWorldListProgress(string worldName)
    {
        if (string.IsNullOrEmpty(worldName)) return default;
        string path = WorldPersistence.GetStatePath(worldName);
        if (!File.Exists(path)) return default;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            bool hardmode = root.TryGetProperty("IsHardmode", out var hard) &&
                hard.ValueKind == JsonValueKind.True;
            bool defeatedMoonlord = false;
            if (root.TryGetProperty("DefeatedBosses", out var bosses) &&
                bosses.ValueKind == JsonValueKind.Array)
            {
                foreach (var boss in bosses.EnumerateArray())
                {
                    if (boss.ValueKind != JsonValueKind.String) continue;
                    if (!string.Equals(boss.GetString(), "MoonLord", StringComparison.Ordinal)) continue;
                    defeatedMoonlord = true;
                    break;
                }
            }
            return new WorldListProgress(hardmode, defeatedMoonlord);
        }
        catch
        {
            return default;
        }
    }

    private static uint StableSeedFromText(string text)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in text)
                hash = (hash ^ c) * 16777619u;
            return hash;
        }
    }

    /// <summary>
    /// Rename a world, moving its data folder (chunks/state/maps) and updating the .wld
    /// metadata name; rolls back the folder move if writing the new metadata fails.
    /// </summary>
    public static bool RenameWorld(string oldName, string newName)
    {
        if (!SaveFiles.ValidName(oldName) || !SaveFiles.ValidName(newName)) return false;
        if (oldName == newName) return WorldExists(oldName);
        string oldWld = GetWldFilePath(oldName);
        string newWld = GetWldFilePath(newName);
        if (!File.Exists(oldWld) || File.Exists(newWld)) return false;
        var data = ReadWorldData(oldName);
        if (data == null) return false;
        string oldDir = GetWorldDataPath(oldName);
        string newDir = GetWorldDataPath(newName);
        bool movedDir = false;
        try
        {
            if (Directory.Exists(oldDir))
            {
                if (Directory.Exists(newDir)) Directory.Delete(newDir, true);
                Directory.Move(oldDir, newDir);
                movedDir = true;
            }
            data.WorldName = newName;
            Directory.CreateDirectory(newDir);
            SaveFiles.Write(newWld, data);
            File.Delete(oldWld);
            return true;
        }
        catch
        {
            try
            {
                if (File.Exists(newWld)) File.Delete(newWld);
                if (movedDir && Directory.Exists(newDir) && !Directory.Exists(oldDir))
                    Directory.Move(newDir, oldDir);
            }
            catch { /* best-effort rollback */ }
            return false;
        }
    }

    public static void DeleteWorld(string wldName)
    {
        string dir = GetWorldDataPath(wldName);
        if (Directory.Exists(dir))
            Directory.Delete(dir, true);
        string file = GetWldFilePath(wldName);
        if (File.Exists(file))
            File.Delete(file);
    }

    public static string GetWorldDataPath(string worldName)
    {
        if (IsClientCacheName(worldName))
            return ProjectSettings.GlobalizePath(ClientCacheRoot.PathJoin(worldName));
        return ProjectSettings.GlobalizePath(WldDir.PathJoin(worldName));
    }

    public static string GetWldFilePath(string worldName)
    {
        if (IsClientCacheName(worldName))
            return GetWorldDataPath(worldName).PathJoin("world.wld");
        return ProjectSettings.GlobalizePath(WldDir.PathJoin(worldName + ".wld"));
    }

    public static string GetChunksPath(string worldName)
    {
        return GetWorldDataPath(worldName).PathJoin(ChunksDir);
    }

    public static string GetChunkFileName(Vector3I chunkPos)
    {
        return chunkPos.X + "_" + chunkPos.Y + "_" + chunkPos.Z + ".chunk";
    }
}

public readonly record struct WorldListProgress(bool IsHardMode, bool DefeatedMoonlord);

[Serializable]
public class WldData
{
    public string WorldName { get; set; } = "";
    /// <summary>Original host world name for isolated multiplayer client cache worlds.</summary>
    public string HostWorldName { get; set; } = "";
    public uint Seed { get; set; }
    public ulong RandomState;
    public string WorldSize { get; set; } = "Medium";
    public string Difficulty { get; set; } = "Classic";
    public string WorldEvil { get; set; } = "Corruption";
    // Persisted vanilla secret-seed flags (WorldGen.SecretSeed / SpecialSeedFeatures).
    public bool DrunkWorld { get; set; }
    public bool GetGoodWorld { get; set; }
    public bool RemixWorld { get; set; }
    public bool NotTheBeesWorld { get; set; }
    public bool NoTrapsWorld { get; set; }
    public bool TenthAnniversaryWorld { get; set; }
    public bool InfectedWorld { get; set; }
    public bool DontStarveWorld { get; set; }
    /// <summary>Vanilla SecretSeed.rainsForAYear ("bring a towel") world flag.</summary>
    public bool RainsForAYearWorld { get; set; }
    /// <summary>Vanilla Main.moreLightningSeed / noLightningSeed secret seed world flags.</summary>
    public bool MoreLightningWorld { get; set; }
    public bool NoLightningWorld { get; set; }
    /// <summary>Vanilla WorldFileData.SkyblockWorld (WorldSeedOption_Skyblock).</summary>
    public bool SkyblockWorld { get; set; }
    public bool VampireWorld { get; set; }
    public bool IsFavorite { get; set; }
    public string CreatedAt { get; set; } = DateTime.Now.ToString("yyyy-MM-dd");
    // Multi-pass blueprint summary computed during world creation (WorldGenRunner).
    public bool BlueprintGenerated { get; set; }
    public int BoundHalfX { get; set; }
    public int BoundHalfZ { get; set; }
    public int UnderworldDepth { get; set; }
    public int SpawnGroundY { get; set; }
    public int SkyIslandCount { get; set; }
    public int SkyLakeCount { get; set; }
    public int PrewarmedChunkCount { get; set; }

    public WldData(uint seed)
    {
        Seed = seed;
        var rand = new RandomNumberGenerator();
        rand.Seed = seed;
        RandomState = rand.State;
    }
}