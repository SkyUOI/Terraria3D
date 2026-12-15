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
        var rand = new RandomNumberGenerator
        {
            State = data.RandomState
        };
        main.WorldRandom = rand;
        BiomeDetector.WorldEvil = string.IsNullOrEmpty(data.WorldEvil) ? "Corruption" : data.WorldEvil;
        BiomeDetector.SeedAll((int)data.Seed);
        if (main.GetNodeOrNull<WorldProgress>("WorldProgress") == null)
            main.AddChild(new WorldProgress { Name = "WorldProgress" });
    }

    public static void CreateWorld(
        string wldName,
        string? seedText = null,
        string worldSize = "Medium",
        string difficulty = "Classic",
        string worldEvil = "Random")
    {
        Directory.CreateDirectory(GetWorldDataPath(wldName));
        uint seed;
        if (!string.IsNullOrWhiteSpace(seedText))
        {
            seed = uint.TryParse(seedText.Trim(), out uint parsed)
                ? parsed
                : StableSeedFromText(seedText.Trim());
        }
        else
        {
            seed = GD.Randi();
        }

        string resolvedEvil = worldEvil == "Random"
            ? ((seed & 1) == 0 ? "Corruption" : "Crimson")
            : worldEvil;

        var data = new WldData(seed)
        {
            WorldName = wldName,
            WorldSize = worldSize,
            Difficulty = difficulty,
            WorldEvil = resolvedEvil,
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd"),
        };
        using var f = File.Create(GetWldFilePath(wldName));
        f.Write(JsonSerializer.SerializeToUtf8Bytes(data));
    }

    public static void SaveWorldMeta(WldData data)
    {
        if (string.IsNullOrEmpty(data.WorldName)) return;
        Directory.CreateDirectory(GetWorldDataPath(data.WorldName));
        using var f = File.Create(GetWldFilePath(data.WorldName));
        f.Write(JsonSerializer.SerializeToUtf8Bytes(data));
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
        return ProjectSettings.GlobalizePath(WldDir.PathJoin(worldName));
    }

    public static string GetWldFilePath(string worldName)
    {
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

[Serializable]
public class WldData
{
    public string WorldName { get; set; } = "";
    public uint Seed { get; set; }
    public ulong RandomState;
    public string WorldSize { get; set; } = "Medium";
    public string Difficulty { get; set; } = "Classic";
    public string WorldEvil { get; set; } = "Corruption";
    public bool IsFavorite { get; set; }
    public string CreatedAt { get; set; } = DateTime.Now.ToString("yyyy-MM-dd");

    public WldData(uint seed)
    {
        Seed = seed;
        var rand = new RandomNumberGenerator();
        rand.Seed = seed;
        RandomState = rand.State;
    }
}