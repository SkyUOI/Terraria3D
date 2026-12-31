using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Terraria3D.commands;

namespace Terraria3D.net;

/// <summary>Process-wide dedicated server state parsed from Terraria 1.4.6.2 style launch args.</summary>
public static class ServerRuntime
{
    public static ServerLaunchOptions Options { get; private set; } = new();
    public static bool IsServerMode { get; private set; }
    public static bool IsInitialized { get; private set; }
    public static string ResolvedWorldName { get; set; } = string.Empty;
    public static string ResolvedBanListPath { get; set; } = string.Empty;
    public static string ResolvedConfigPath { get; set; } = string.Empty;

    public static IEnumerable<string> CollectCommandLineArgs()
    {
        var all = new List<string>();
        all.AddRange(OS.GetCmdlineArgs());
        all.AddRange(OS.GetCmdlineUserArgs());
        return all;
    }

    public static void ResetForTest()
    {
        Options = new ServerLaunchOptions();
        IsServerMode = false;
        IsInitialized = false;
        ResolvedWorldName = string.Empty;
        ResolvedBanListPath = string.Empty;
        ResolvedConfigPath = string.Empty;
    }

    public static ServerLaunchOptions ParseOptions(IEnumerable<string> rawArgs)
    {
        var options = ServerCommandLine.Parse(rawArgs);
        string configPath = options.ConfigPath;
        if (!string.IsNullOrWhiteSpace(configPath))
        {
            string full = Path.GetFullPath(configPath);
            ResolvedConfigPath = full;
            if (File.Exists(full))
            {
                var config = ServerConfigFile.Load(full);
                config.ApplyTo(options, overrideExisting: false);
                // Relative world/banlist paths in serverconfig resolve next to the config file.
                if (!string.IsNullOrWhiteSpace(options.World) && !Path.IsPathRooted(options.World))
                {
                    string candidate = Path.Combine(Path.GetDirectoryName(full) ?? ".", options.World);
                    if (File.Exists(candidate)) options.World = candidate;
                }
                if (!string.IsNullOrWhiteSpace(options.BanList) && !Path.IsPathRooted(options.BanList))
                    options.BanList = Path.Combine(Path.GetDirectoryName(full) ?? ".", options.BanList);
            }
            options.ServerMode = true;
        }
        if (!string.IsNullOrWhiteSpace(options.BanList) && !Path.IsPathRooted(options.BanList))
            options.BanList = Path.GetFullPath(options.BanList);
        return options;
    }

    public static void ApplyLanguage(ServerLaunchOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Language)) return;
        string code = ServerCommandLine.NormalizeLanguage(options.Language);
        if (Array.Exists(GameSettings.Languages, item => item.Code == code))
        {
            GameSettings.Language = code;
            GameSettings.ApplyLanguage();
        }
    }

    /// <summary>Initialize from OS command line; safe to call multiple times.</summary>
    public static ServerLaunchOptions InitializeOnce()
    {
        if (IsInitialized) return Options;
        IsInitialized = true;
        var rawArgs = CollectCommandLineArgs().ToList();
        Options = ParseOptions(rawArgs);
        // Vanilla TerrariaServer is a dedicated executable: launching the game headless with
        // no client join/host switches starts the interactive dedicated-server wizard.
        if (!Options.ServerMode && !Options.Host && string.IsNullOrEmpty(Options.JoinAddress) &&
            rawArgs.Contains("--headless", StringComparer.Ordinal))
            Options.ServerMode = true;
        IsServerMode = Options.ServerMode;
        ApplyLanguage(Options);
        return Options;
    }

    /// <summary>
    /// Resolve which world a dedicated server should open, including the interactive
    /// console world-creation/selection wizard when no world was specified.
    /// </summary>
    public static string ResolveServerWorld(ServerLaunchOptions options, TextReader? input = null,
        TextWriter? output = null)
    {
        input ??= Console.In;
        output ??= Console.Out;
        string size = ServerCommandLine.NormalizeWorldSize(options.AutoCreate);
        if (string.IsNullOrWhiteSpace(size) && !string.IsNullOrWhiteSpace(options.AutoCreate)) size = "Medium";
        string difficulty = NormalizeDifficulty(options.Difficulty);
        string evil = NormalizeEvil(options.WorldEvil);

        string worldName = string.Empty;
        if (!string.IsNullOrWhiteSpace(options.World))
        {
            string raw = options.World.Trim();
            if (File.Exists(raw))
            {
                string stem = Path.GetFileNameWithoutExtension(raw);
                string target = WorldFile.GetWldFilePath(stem);
                string source = Path.GetFullPath(raw);
                if (!string.Equals(Path.GetFullPath(target), source, StringComparison.Ordinal) && !WorldFile.WorldExists(stem))
                {
                    Directory.CreateDirectory(WorldFile.GetWorldDataPath(stem));
                    File.Copy(source, target, overwrite: true);
                }
                worldName = stem;
            }
            else
            {
                worldName = raw;
            }
        }
        else if (!string.IsNullOrWhiteSpace(options.WorldName))
        {
            worldName = options.WorldName.Trim();
        }

        if (string.IsNullOrWhiteSpace(worldName))
        {
            worldName = RunWorldWizard(options, input, output, size, difficulty, evil, out string chosenSize,
                out string chosenDifficulty, out string chosenEvil);
            size = chosenSize;
            difficulty = chosenDifficulty;
            evil = chosenEvil;
        }

        if (!SaveFiles.ValidName(worldName))
            worldName = "Terraria3DServer";

        if (!WorldFile.WorldExists(worldName))
        {
            if (string.IsNullOrEmpty(size)) size = "Medium";
            if (string.IsNullOrEmpty(difficulty)) difficulty = "Classic";
            if (string.IsNullOrEmpty(evil)) evil = "Random";
            WorldFile.CreateWorld(worldName, string.IsNullOrWhiteSpace(options.Seed) ? null : options.Seed,
                size, difficulty, evil);
            output.WriteLine(TranslationServer.Translate("Main.CLI.NewWorld_Description") + ": " + worldName);
        }
        return worldName;
    }

    private static string RunWorldWizard(ServerLaunchOptions options, TextReader input, TextWriter output,
        string requestedSize, string requestedDifficulty, string requestedEvil,
        out string size, out string difficulty, out string evil)
    {
        size = string.IsNullOrEmpty(requestedSize) ? "Medium" : requestedSize;
        difficulty = string.IsNullOrEmpty(requestedDifficulty) ? "Classic" : requestedDifficulty;
        evil = string.IsNullOrEmpty(requestedEvil) ? "Random" : requestedEvil;
        output.WriteLine(TranslationServer.Translate("Main.CLI.Server").ToString().Replace("{0}", "v1.4.6.2"));
        while (true)
        {
            var worlds = WorldFile.ListWorlds();
            output.WriteLine();
            for (int i = 0; i < worlds.Count; i++)
                output.WriteLine($"{i + 1}\t\t{worlds[i].WorldName}");
            output.Write(TranslationServer.Translate("Main.CLI.ChooseWorld").ToString());
            output.Flush();
            string? choice = input.ReadLine();
            if (choice == null) return "Terraria3DServer";
            choice = choice.Trim();
            if (int.TryParse(choice, out int index) && index >= 1 && index <= worlds.Count)
                return worlds[index - 1].WorldName;
            if (choice.Equals("n", StringComparison.OrdinalIgnoreCase) || (choice.Length == 0 && worlds.Count == 0))
            {
                output.Write(TranslationServer.Translate("Main.CLI.EnterWorldName").ToString());
                output.Flush();
                string name = (input.ReadLine() ?? "Terraria3DServer").Trim();
                if (string.IsNullOrWhiteSpace(name)) name = "Terraria3DServer";
                output.Write(TranslationServer.Translate("Main.CLI.ChooseSize").ToString());
                output.Flush();
                string sizeInput = (input.ReadLine() ?? "2").Trim();
                size = ServerCommandLine.NormalizeWorldSize(sizeInput);
                if (string.IsNullOrEmpty(size)) size = "Medium";
                output.Write(TranslationServer.Translate("Main.CLI.ChooseDifficulty").ToString());
                output.Flush();
                difficulty = NormalizeDifficulty(input.ReadLine());
                output.Write(TranslationServer.Translate("Main.CLI.ChooseEvil").ToString());
                output.Flush();
                evil = NormalizeEvil(input.ReadLine());
                if (string.IsNullOrWhiteSpace(options.Seed))
                {
                    output.Write(TranslationServer.Translate("Main.CLI.EnterSeed").ToString());
                    output.Flush();
                    string seed = (input.ReadLine() ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(seed)) options.Seed = seed;
                }
                return name;
            }
            if (choice.StartsWith("d ", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(choice[2..].Trim(), out int deleteIndex) &&
                deleteIndex >= 1 && deleteIndex <= worlds.Count)
            {
                WorldFile.DeleteWorld(worlds[deleteIndex - 1].WorldName);
            }
        }
    }

    private static string NormalizeDifficulty(string? value)
    {
        return (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "1" or "classic" or "normal" => "Classic",
            "2" or "expert" => "Expert",
            "3" or "master" => "Master",
            "4" or "journey" or "creative" => "Journey",
            "" => string.Empty,
            _ => "Classic",
        };
    }

    private static string NormalizeEvil(string? value)
    {
        return (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "1" or "corrupt" or "corruption" => "Corruption",
            "2" or "crimson" => "Crimson",
            "3" or "random" or "" => "Random",
            _ => "Random",
        };
    }
}

/// <summary>Runs the dedicated server console loop and graceful save/shutdown on a headless Main.</summary>
public partial class ServerSession : Node
{
    public Main? MainScene { get; set; }
    public VanillaServerConsole Console { get; private set; } = null!;
    private bool _shuttingDown;
    private bool _stdinClosed;
    private readonly Queue<string> _pendingLines = new();
    private Task<string?>? _readTask;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Console = new VanillaServerConsole(MainScene, MainScene?.Network)
        {
            Write = line => System.Console.WriteLine(line),
        };
        var net = MainScene?.Network;
        if (net != null)
        {
            net.ServerAutoShutdown = ServerRuntime.Options.AutoShutdown;
            net.AutoShutdownRequested += OnAutoShutdownRequested;
        }
        System.Console.WriteLine("Terraria Server v1.4.6.2 (Terraria3D)");
        System.Console.WriteLine(string.Format(
            TranslationServer.Translate("Main.CLI.ListeningOnPort").ToString(),
            net?.Port ?? ServerRuntime.Options.Port));
        System.Console.WriteLine(TranslationServer.Translate("Main.CLI.HelpHint").ToString());
        StartStdinReader();
    }

    private void StartStdinReader()
    {
        _readTask = Task.Run(() =>
        {
            try { return System.Console.In.ReadLine(); }
            catch { return null; }
        });
    }

    public override void _Process(double delta)
    {
        if (_shuttingDown) return;
        if (_readTask == null) return;
        if (!_readTask.IsCompleted) return;
        string? line = _readTask.Result;
        if (line == null)
        {
            _stdinClosed = true;
            _readTask = null;
            return;
        }
        _readTask = null;
        ProcessConsoleLine(line);
        if (!_shuttingDown) StartStdinReader();
    }

    public void ProcessConsoleLine(string line)
    {
        var result = Console.ProcessLine(line);
        if (result.ExitRequested)
            Shutdown(skipSave: result.SkipSave);
    }

    private void OnAutoShutdownRequested()
    {
        System.Console.WriteLine(TranslationServer.Translate("Main.Net.ServerAutoShutdown").ToString());
        Shutdown(skipSave: false);
    }

    public void Shutdown(bool skipSave)
    {
        if (_shuttingDown) return;
        _shuttingDown = true;
        UpnpPortForwarding.ClosePort();
        if (!skipSave)
        {
            try { MainScene?.SaveAllState(); }
            catch (Exception ex) { GD.PushWarning($"[Server] Save on shutdown failed: {ex.Message}"); }
            if (MainScene?.Network != null && ServerRuntime.Options.WorldRollbacksToKeep >= 0)
                WorldRollbackManager.Rotate(MainScene.WorldName, ServerRuntime.Options.WorldRollbacksToKeep);
        }
        MainScene?.Network?.Disconnect();
        var tree = GetTree();
        if (tree != null) tree.Quit(skipSave ? 0 : 0);
    }

    public bool StdinClosed => _stdinClosed;

    public override void _ExitTree()
    {
        if (MainScene?.Network != null)
            MainScene.Network.AutoShutdownRequested -= OnAutoShutdownRequested;
        base._ExitTree();
    }
}

/// <summary>Keeps the last N world_state.json / world.wld rollback copies for -worldrollbackstokeep.</summary>
public static class WorldRollbackManager
{
    public static int Rotate(string worldName, int keep)
    {
        if (string.IsNullOrEmpty(worldName) || keep < 0) return 0;
        string dir = WorldFile.GetWorldDataPath(worldName);
        if (!Directory.Exists(dir)) return 0;
        int rotated = 0;
        foreach (string fileName in new[] { "world_state.json", "world.wld" })
        {
            string source = fileName == "world.wld" ? WorldFile.GetWldFilePath(worldName) : Path.Combine(dir, fileName);
            if (!File.Exists(source)) continue;
            if (keep == 0)
            {
                foreach (string old in Directory.GetFiles(dir, fileName + ".bak*")) File.Delete(old);
                continue;
            }
            string backupDir = Path.Combine(dir, "Rollbacks");
            Directory.CreateDirectory(backupDir);
            string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
            File.Copy(source, Path.Combine(backupDir, $"{fileName}.{stamp}"), overwrite: true);
            var files = Directory.GetFiles(backupDir, fileName + ".*").OrderByDescending(f => f).ToList();
            for (int i = keep; i < files.Count; i++)
            {
                try { File.Delete(files[i]); } catch { /* best effort */ }
            }
            rotated++;
        }
        return rotated;
    }
}
