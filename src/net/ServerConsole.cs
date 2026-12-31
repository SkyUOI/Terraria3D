using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terraria3D.commands;
using Terraria3D.ui.main_game_ui;

namespace Terraria3D.net;

/// <summary>Result of one console command line.</summary>
public sealed class ServerConsoleResult
{
    public bool ExitRequested { get; set; }
    public bool SkipSave { get; set; }
    public bool CommandFound { get; set; } = true;
    public List<string> Output { get; } = [];
}

/// <summary>
/// Terraria 1.4.6.2 style <c>TerrariaServer.exe</c> console command loop. Supports the vanilla
/// CLI commands (help/playing/clear/exit/exit-nosave/save/kick/ban/password/version/time/port/
/// maxplayers/say/motd/dawn/noon/dusk/midnight/settle/seed/fps) and forwards any unknown
/// command to the existing TShock-compatible <see cref="TShockCommandService"/> registry.
/// </summary>
public sealed class VanillaServerConsole
{
    public static readonly string[] CommandNames =
    [
        "help", "playing", "clear", "exit", "exit-nosave", "save", "kick", "ban",
        "password", "version", "time", "port", "maxplayers", "say", "motd",
        "dawn", "noon", "dusk", "midnight", "settle", "seed", "fps",
    ];

    private static readonly string[] HelpOrder =
    [
        "help", "playing", "clear", "exit", "exit-nosave", "save", "kick", "ban",
        "password", "version", "time", "port", "maxplayers", "say", "motd",
        "dawn", "noon", "dusk", "midnight", "settle", "seed", "fps",
    ];

    public Main? MainScene { get; set; }
    public MultiplayerManager? Network { get; set; }
    public TShockCommandService? CommandService { get; set; }
    public Action<string> Write { get; set; } = text => GD.Print(text);
    public int? FpsOverrideForTest { get; set; }
    public int SettleSteps { get; set; } = 120;

    public VanillaServerConsole(Main? main = null, MultiplayerManager? network = null, TShockCommandService? service = null)
    {
        MainScene = main;
        Network = network ?? main?.Network;
        CommandService = service;
        if (CommandService == null && main != null)
        {
            CommandService = new TShockCommandService();
            CommandService.BindScene(main, main.Player, main.MainGameUi);
        }
    }

    private static string Tr(string key, params object[] args)
    {
        string template = TranslationServer.Translate(key).ToString();
        if (template == key) template = key;
        if (args.Length == 0) return template;
        try { return string.Format(CultureInfo.InvariantCulture, template, args); }
        catch (FormatException) { return template; }
    }

    public ServerConsoleResult ProcessLine(string rawLine)
    {
        var result = new ServerConsoleResult();
        string line = (rawLine ?? string.Empty).Trim();
        if (line.Length == 0) return result;

        // Strip a leading slash for parity with in-game commands.
        if (line.StartsWith('/')) line = line[1..].Trim();
        int space = line.IndexOf(' ');
        string name = (space < 0 ? line : line[..space]).ToLowerInvariant();
        string argsText = space < 0 ? string.Empty : line[(space + 1)..].Trim();
        string[] args = argsText.Length == 0
            ? Array.Empty<string>()
            : argsText.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        void Out(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            result.Output.Add(message);
            Write(message);
        }

        switch (name)
        {
            case "help":
                if (args.Length > 0) WriteHelpFor(args[0].ToLowerInvariant(), Out);
                else WriteHelpList(Out);
                return result;
            case "playing":
                if (Network == null || Network.GetOnlinePlayers().Count == 0)
                {
                    Out(Tr("Main.CLI.NoPlayers"));
                    return result;
                }
                var people = Network.GetOnlinePlayers();
                Out(people.Count == 1
                    ? Tr("Main.CLI.OnePlayerConnected")
                    : Tr("Main.CLI.PlayersConnected", people.Count));
                foreach (var p in people)
                    Out($"  {p.Name}" + (p.IsHost ? " (Host)" : string.Empty));
                return result;
            case "clear":
                // Vanilla clears the console window; headless tests can inspect the marker line.
                Out(Tr("Main.CLI.Clear_Description"));
                return result;
            case "exit":
                result.ExitRequested = true;
                Out(Tr("Main.Net.ServerSavingOnExit"));
                return result;
            case "exit-nosave":
                result.ExitRequested = true;
                result.SkipSave = true;
                Out(Tr("Main.CLI.ExitNoSave_Description"));
                return result;
            case "save":
                SaveWorld();
                Out(Tr("Main.CLI.Save_Description"));
                return result;
            case "kick":
                if (args.Length == 0)
                {
                    Out(Tr("Main.CLI.Kick_Usage"));
                    return result;
                }
                Kick(args[0], args.Length > 1 ? string.Join(' ', args.Skip(1)) : Tr("Main.CLI.KickMessage"), Out);
                return result;
            case "ban":
                if (args.Length == 0)
                {
                    Out(Tr("Main.CLI.Ban_Usage"));
                    return result;
                }
                Ban(args[0], args.Length > 1 ? string.Join(' ', args.Skip(1)) : Tr("Main.CLI.BanMessage"), Out);
                return result;
            case "password":
                if (args.Length == 0)
                {
                    string? pwd = Network?.ServerPassword;
                    Out(string.IsNullOrEmpty(pwd) ? Tr("Main.CLI.NoPassword") : Tr("Main.CLI.Password", pwd));
                }
                else
                {
                    string pwd = argsText;
                    Network?.SetServerPassword(pwd);
                    Out(string.IsNullOrEmpty(pwd) ? Tr("Main.CLI.PasswordDisabled") : Tr("Main.CLI.PasswordSet", pwd));
                }
                return result;
            case "version":
                Out(Tr("Main.CLI.Server", "v1.4.6.2 (Terraria3D)"));
                return result;
            case "time":
                var cycle = MainScene?.DayCycleNode;
                Out(Tr("Main.CLI.Time", cycle?.FormattedClock ?? "--:--"));
                return result;
            case "port":
                Out(Tr("Main.CLI.Port", Network?.Port ?? MultiplayerManager.DefaultPort));
                return result;
            case "maxplayers":
                if (Network == null)
                {
                    Out(Tr("Main.CLI.InvalidCommand"));
                    return result;
                }
                if (args.Length > 0 && int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int max))
                    Network.SetMaxPlayers(Math.Clamp(max, 1, 255));
                Out(Tr("Main.CLI.PlayerLimit", Network.MaxPlayers));
                return result;
            case "say":
                if (string.IsNullOrWhiteSpace(argsText))
                {
                    Out(Tr("Main.CLI.Say_Usage"));
                    return result;
                }
                string say = Tr("Main.CLI.ServerMessage", argsText);
                if (Network != null && Network.IsHosting && Network.SessionActive)
                    Network.BroadcastChatMessage(say, VanillaChat.ServerMessage);
                Out(say);
                return result;
            case "motd":
                if (args.Length == 0)
                {
                    string motd = Network?.ServerMotd ?? string.Empty;
                    Out(string.IsNullOrWhiteSpace(motd)
                        ? Tr("Main.CLI.NoMOTD", MainScene?.WorldDisplayName ?? MainScene?.WorldName ?? "Terraria3D")
                        : Tr("Main.CLI.MOTD", motd));
                }
                else
                {
                    Network?.SetServerMotd(argsText);
                    Out(Tr("Main.CLI.MOTD", argsText));
                }
                return result;
            case "dawn":
                SetTime(270.0);
                Out(Tr("Main.CLI.Dawn_Description"));
                return result;
            case "noon":
                SetTime(720.0);
                Out(Tr("Main.CLI.Noon_Description"));
                return result;
            case "dusk":
                SetTime(1170.0);
                Out(Tr("Main.CLI.Dusk_Description"));
                return result;
            case "midnight":
                SetTime(0.0);
                Out(Tr("Main.CLI.Midnight_Description"));
                return result;
            case "settle":
                Settle();
                Out(Tr("Main.CLI.Settle_Description"));
                return result;
            case "seed":
                Out((MainScene?.WorldSeed ?? 0).ToString(CultureInfo.InvariantCulture));
                return result;
            case "fps":
                int fps = FpsOverrideForTest ?? (int)Math.Round(Engine.GetFramesPerSecond());
                Out(fps.ToString(CultureInfo.InvariantCulture));
                return result;
        }

        // Bridge existing TShock/game management commands.
        if (CommandService != null)
        {
            var sender = CommandService.CreateLocalSender(silent: false);
            var bridge = new CommandSender
            {
                PeerId = 1,
                PlayerName = "Server",
                GroupName = "superadmin",
                IsHost = true,
                IsLocal = true,
                Player = MainScene?.Player,
                MainScene = MainScene,
                Ui = MainScene?.MainGameUi,
                Network = Network,
                ReplySink = (msg, _) => Out(msg),
                BroadcastSink = (msg, color) =>
                {
                    if (Network != null && Network.IsHosting && Network.SessionActive)
                        Network.BroadcastChatMessage(msg, color);
                    Out(msg);
                },
            };
            var bridged = CommandService.Execute("/" + line, bridge);
            result.CommandFound = bridged.Handled;
            if (bridged.Handled)
            {
                if (name is "exit" or "shutdown" or "stop" or "off")
                {
                    result.ExitRequested = true;
                }
                return result;
            }
            _ = sender;
        }
        result.CommandFound = false;
        Out(Tr("Main.CLI.InvalidCommand"));
        return result;
    }

    private void SetTime(double minutes)
    {
        MainScene?.DayCycleNode?.SetMinutes(minutes);
    }

    private void SaveWorld()
    {
        MainScene?.SaveAllState();
        if (!string.IsNullOrEmpty(MainScene?.WorldName) && Network?.IsClient != true)
            MainScene?.Persistence.Save(MainScene.WorldName, MainScene);
    }

    private void Settle()
    {
        var fluids = MainScene?.FluidSystem;
        if (fluids == null) return;
        fluids.RunSimulationSteps(SettleSteps);
    }

    private void Kick(string target, string reason, Action<string> output)
    {
        if (Network == null)
        {
            output(Tr("Main.CLI.InvalidCommand"));
            return;
        }
        long peerId = Network.FindPeerIdByName(target);
        if (peerId <= 0 && long.TryParse(target, out long parsed)) peerId = parsed;
        if (peerId <= 0 || peerId == 1)
        {
            output(Tr("Main.CLI.InvalidCommand"));
            return;
        }
        string playerName = Network.GetPeerDisplayName(peerId);
        Network.KickPeer(peerId, reason);
        output(Tr("Main.CLI.ClientWasBooted", playerName, reason));
    }

    private void Ban(string target, string reason, Action<string> output)
    {
        if (Network == null)
        {
            output(Tr("Main.CLI.InvalidCommand"));
            return;
        }
        Network.BanPlayer(target, reason);
        output(Tr("Main.CLI.BanMessage") + $" {target}");
    }

    private void WriteHelpList(Action<string> output)
    {
        output(Tr("Main.CLI.AvailableCommands"));
        foreach (string command in HelpOrder)
        {
            string key = HelpKey(command);
            string desc = Tr(key);
            output($"  {command,-14} {desc}");
        }
        if (CommandService != null)
        {
            foreach (var cmd in CommandService.Registry.All)
            {
                if (HelpOrder.Contains(cmd.Name, StringComparer.OrdinalIgnoreCase)) continue;
                output($"  {cmd.Name,-14} {Tr(cmd.DescriptionKey)}");
            }
        }
    }

    private void WriteHelpFor(string command, Action<string> output)
    {
        if (HelpOrder.Contains(command, StringComparer.OrdinalIgnoreCase))
        {
            string desc = Tr(HelpKey(command));
            output($"{command}: {desc}");
            return;
        }
        if (CommandService != null && CommandService.Registry.TryGet(command, out var def))
        {
            output($"{def.Name}: {Tr(def.DescriptionKey)} {def.Usage}".Trim());
            return;
        }
        output(Tr("Main.CLI.InvalidCommand"));
    }

    private static string HelpKey(string command)
    {
        string pascal = command switch
        {
            "exit-nosave" => "ExitNoSave",
            "maxplayers" => "MaxPlayers",
            _ => char.ToUpperInvariant(command[0]) + command[1..],
        };
        return $"Main.CLI.{pascal}_Description";
    }
}
