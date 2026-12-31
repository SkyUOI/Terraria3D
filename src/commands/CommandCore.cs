using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.net;
using Terraria3D.ui.main_game_ui;

namespace Terraria3D.commands;

/// <summary>Metadata and handler for one registered chat/console command.</summary>
public sealed class CommandDefinition
{
    public required string Name { get; init; }
    public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    public string Permission { get; init; } = string.Empty;
    public string Category { get; init; } = "general";
    public string Usage { get; init; } = string.Empty;
    public string DescriptionKey { get; init; } = string.Empty;
    public string Owner { get; init; } = "Terraria3D";
    public required Action<CommandContext> Execute { get; init; }
    public Func<CommandContext, IEnumerable<string>>? Complete { get; init; }
}

/// <summary>Result returned by executing a command line.</summary>
public sealed class CommandResult
{
    public bool Handled { get; set; }
    public bool Success { get; set; }
    public List<string> Replies { get; } = [];
}

/// <summary>Per-peer runtime session state (authentication, mute, freeze, whisper target, region points).</summary>
public sealed class PeerCommandSession
{
    public long PeerId { get; set; } = 1;
    public string LoggedInUser { get; set; } = string.Empty;
    public string GroupOverride { get; set; } = string.Empty;
    public bool Muted { get; set; }
    public bool Frozen { get; set; }
    public bool TpAllow { get; set; } = true;
    public long LastWhisperPeerId { get; set; } = -1;
    public Vector3I? RegionPoint1 { get; set; }
    public Vector3I? RegionPoint2 { get; set; }
    public bool HasBedHome { get; set; }
    public Vector3 BedHomeWorldPos { get; set; }
}

/// <summary>Invoker abstraction for singleplayer, host, remote peer, or headless tests.</summary>
public sealed class CommandSender
{
    public long PeerId { get; init; } = 1;
    public string PlayerName { get; set; } = "Player";
    public string GroupName { get; set; } = "superadmin";
    public bool IsHost { get; init; } = true;
    public bool IsLocal { get; init; } = true;
    public bool IsSilent { get; init; }
    public Player? Player { get; init; }
    public Main? MainScene { get; init; }
    public MainGameUi? Ui { get; init; }
    public MultiplayerManager? Network { get; init; }
    public Action<string, Color>? ReplySink { get; init; }
    public Action<string, Color>? BroadcastSink { get; init; }

    public void Reply(string message, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        Color tint = color ?? new Color("e8f4ff");
        if (ReplySink != null)
        {
            ReplySink(message, tint);
            return;
        }
        if (Network != null && Network.SessionActive && !IsLocal)
            Network.SendChatMessageToPeer(PeerId, message, tint);
        else
            Ui?.AddChatMessage(message, tint);
    }

    public void ReplySuccess(string message) => Reply(message, new Color("82ff9e"));
    public void ReplyError(string message) => Reply(message, new Color("ff7b7b"));
    public void ReplyInfo(string message) => Reply(message, new Color("fff099"));

    public void Broadcast(string message, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        Color tint = color ?? new Color("ffe76b");
        if (IsSilent)
        {
            Reply(message, tint);
            return;
        }
        if (BroadcastSink != null)
        {
            BroadcastSink(message, tint);
            return;
        }
        if (Network != null && Network.SessionActive && Network.IsHosting)
            Network.BroadcastChatMessage(message, tint);
        else
            Ui?.AddChatMessage(message, tint);
    }
}

/// <summary>Execution context passed to every command handler.</summary>
public sealed class CommandContext
{
    public required TShockCommandService Service { get; init; }
    public required CommandSender Sender { get; init; }
    public required CommandDefinition Command { get; init; }
    public required ParsedCommand Parsed { get; init; }
    public IReadOnlyList<string> Args => Parsed.Args;
    public bool IsSilent => Parsed.IsSilent;

    public string Arg(int index, string fallback = "") =>
        index >= 0 && index < Parsed.Args.Count ? Parsed.Args[index] : fallback;

    public string Remainder(int startArgIndex) => Parsed.RemainderFrom(startArgIndex);

    public string Tr(string key) => TranslationServer.Translate(key).ToString();

    public string TrFmt(string key, params object[] args)
    {
        string template = TranslationServer.Translate(key).ToString();
        try { return string.Format(template, args); }
        catch (FormatException) { return template; }
    }
}

/// <summary>Central registry for built-in TShock commands and third-party Mod commands.</summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<string, CommandDefinition> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CommandDefinition> _ordered = [];

    public IReadOnlyList<CommandDefinition> All => _ordered;

    public void Register(CommandDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.Name))
            throw new ArgumentException("Command definition must have a non-empty Name.");

        string primary = definition.Name.Trim().ToLowerInvariant();
        if (_byName.TryGetValue(primary, out var existing))
            _ordered.Remove(existing);

        _byName[primary] = definition;
        foreach (string alias in definition.Aliases)
        {
            if (!string.IsNullOrWhiteSpace(alias))
                _byName[alias.Trim().ToLowerInvariant()] = definition;
        }
        _ordered.Add(definition);
    }

    public void UnregisterByOwner(string owner)
    {
        if (string.IsNullOrWhiteSpace(owner)) return;
        var removed = _ordered.Where(c => string.Equals(c.Owner, owner, StringComparison.Ordinal)).ToList();
        foreach (var cmd in removed)
        {
            _ordered.Remove(cmd);
            foreach (string key in _byName.Where(kv => kv.Value == cmd).Select(kv => kv.Key).ToList())
                _byName.Remove(key);
        }
    }

    public bool TryGet(string nameOrAlias, out CommandDefinition definition) =>
        _byName.TryGetValue(nameOrAlias.Trim(), out definition!);

    public IReadOnlyList<string> AllPrimaryNames() =>
        _ordered.Select(c => c.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
}

/// <summary>
/// Orchestrates TShock-compatible commands, permissions, sidecar persistence,
/// ModLoader external commands, and Tab completion for a game session.
/// </summary>
public sealed class TShockCommandService
{
    private static readonly List<CommandDefinition> ModRegisteredCommands = [];

    public CommandRegistry Registry { get; } = new();
    public TShockStateStore Store { get; } = new();
    public Main? MainScene { get; private set; }
    public Player? LocalPlayer { get; private set; }
    public MainGameUi? Ui { get; private set; }
    public MultiplayerManager? Network => MainScene?.Network;

    private readonly Dictionary<long, PeerCommandSession> _sessions = new();

    public TShockCommandService(bool persistenceEnabled = true)
    {
        Store.PersistenceEnabled = persistenceEnabled;
        TShockGameplayCommands.RegisterAll(Registry);
        TShockWorldNpcCommands.RegisterAll(Registry);
        TShockAdminCommands.RegisterAll(Registry);
        // Vanilla 1.4.6.2 chat commands last so /playing etc. keep vanilla behavior with no login barrier.
        VanillaChatCommands.RegisterAll(Registry);
        foreach (var modCmd in ModRegisteredCommands)
            Registry.Register(modCmd);
    }

    /// <summary>Registers a command contributed by a loaded Mod (cleared on ModLoader.UnloadAll).</summary>
    public static void RegisterModCommand(CommandDefinition definition)
    {
        if (definition == null) return;
        ModRegisteredCommands.RemoveAll(c =>
            string.Equals(c.Name, definition.Name, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.Owner, definition.Owner, StringComparison.Ordinal));
        ModRegisteredCommands.Add(definition);
    }

    public static void ClearModCommands() => ModRegisteredCommands.Clear();

    public void BindScene(Main? main, Player? player, MainGameUi? ui)
    {
        MainScene = main;
        LocalPlayer = player;
        Ui = ui;
        Store.LoadForWorld(main?.WorldName);
        SyncModCommands();
    }

    public void SyncModCommands()
    {
        foreach (var modCmd in ModRegisteredCommands)
            Registry.Register(modCmd);
    }

    public PeerCommandSession GetSession(long peerId)
    {
        if (!_sessions.TryGetValue(peerId, out var session))
        {
            session = new PeerCommandSession { PeerId = peerId };
            _sessions[peerId] = session;
        }
        return session;
    }

    public string ResolveGroupForPeer(long peerId, bool isHost)
    {
        var session = GetSession(peerId);
        if (!string.IsNullOrWhiteSpace(session.GroupOverride))
            return session.GroupOverride;
        if (!string.IsNullOrWhiteSpace(session.LoggedInUser) &&
            Store.FindUser(session.LoggedInUser) is { } user)
            return user.Group;
        if (isHost || peerId == 1)
            return "superadmin";
        return "default";
    }

    public bool HasPermission(CommandSender sender, string permission) =>
        Store.GroupHasPermission(sender.GroupName, permission);

    public CommandSender CreateLocalSender(bool silent = false)
    {
        bool isHost = Network == null || !Network.SessionActive || Network.IsHosting;
        long peerId = Network != null && Network.SessionActive && !Network.IsHosting
            ? Network.Multiplayer.GetUniqueId()
            : 1;
        string name = LocalPlayer?.PlayerName;
        if (string.IsNullOrWhiteSpace(name))
            name = TranslationServer.Translate("Main.Terraria3D.MP.DefaultPlayer").ToString();
        return new CommandSender
        {
            PeerId = peerId,
            PlayerName = name,
            GroupName = ResolveGroupForPeer(peerId, isHost),
            IsHost = isHost,
            IsLocal = true,
            IsSilent = silent,
            Player = LocalPlayer,
            MainScene = MainScene,
            Ui = Ui,
            Network = Network,
        };
    }

    public CommandSender CreateRemotePeerSender(long peerId, bool silent = false)
    {
        string name = Network?.GetPeerDisplayName(peerId) ?? $"Player {peerId}";
        bool isHost = peerId == 1;
        return new CommandSender
        {
            PeerId = peerId,
            PlayerName = name,
            GroupName = ResolveGroupForPeer(peerId, isHost),
            IsHost = isHost,
            IsLocal = isHost,
            IsSilent = silent,
            Player = isHost ? LocalPlayer : null,
            MainScene = MainScene,
            Ui = Ui,
            Network = Network,
        };
    }

    /// <summary>
    /// Handles a chat line submitted locally. Returns true if the line was a command
    /// (executed locally in singleplayer/host or forwarded to host in multiplayer).
    /// </summary>
    public bool TryHandleLocalChatInput(string rawInput)
    {
        if (!CommandTokenizer.IsCommandInput(rawInput))
            return false;

        // Connected multiplayer clients forward commands to the host for authoritative validation.
        if (Network != null && Network.SessionActive && !Network.IsHosting)
        {
            Network.SendPlayerChat(rawInput);
            return true;
        }

        Execute(rawInput, CreateLocalSender(rawInput.TrimStart().StartsWith('!')));
        return true;
    }

    /// <summary>Host-side handler for multiplayer chat lines received from any peer.</summary>
    public bool TryHandleHostPeerChat(long senderPeerId, string rawInput)
    {
        if (CommandTokenizer.IsCommandInput(rawInput))
        {
            bool silent = rawInput.TrimStart().StartsWith('!');
            Execute(rawInput, CreateRemotePeerSender(senderPeerId, silent));
            return true;
        }

        var session = GetSession(senderPeerId);
        if (session.Muted)
        {
            string msg = TranslationServer.Translate("Main.Terraria3D.Command.Err.Muted").ToString();
            Network?.SendChatMessageToPeer(senderPeerId, msg, new Color("ff7b7b"));
            return true;
        }

        string groupName = ResolveGroupForPeer(senderPeerId, senderPeerId == 1);
        if (!Store.GroupHasPermission(groupName, TShockPermissions.CanChat))
        {
            string msg = TranslationServer.Translate("Main.Terraria3D.Command.Err.NoChatPermission").ToString();
            Network?.SendChatMessageToPeer(senderPeerId, msg, new Color("ff7b7b"));
            return true;
        }

        var group = Store.FindGroup(groupName);
        if (group != null && (!string.IsNullOrEmpty(group.Prefix) || !string.IsNullOrEmpty(group.Suffix)))
        {
            string display = Network?.GetPeerDisplayName(senderPeerId) ?? $"Player {senderPeerId}";
            Color color = Colors.White;
            if (!string.IsNullOrWhiteSpace(group.ChatColor))
            {
                try { color = new Color(group.ChatColor); }
                catch { color = Colors.White; }
            }
            Network?.BroadcastChatMessage($"{group.Prefix}<{display}>{group.Suffix} {rawInput}", color);
            return true;
        }

        return false;
    }

    /// <summary>Executes a command line against a concrete sender (usable both in-game and in unit tests).</summary>
    public CommandResult Execute(string rawInput, CommandSender sender)
    {
        var result = new CommandResult();
        if (!CommandTokenizer.TryParse(rawInput, out var parsed))
            return result;

        result.Handled = true;
        var originalReply = sender.ReplySink;
        var captureSender = new CommandSender
        {
            PeerId = sender.PeerId,
            PlayerName = sender.PlayerName,
            GroupName = sender.GroupName,
            IsHost = sender.IsHost,
            IsLocal = sender.IsLocal,
            IsSilent = sender.IsSilent || parsed.IsSilent,
            Player = sender.Player,
            MainScene = sender.MainScene,
            Ui = sender.Ui,
            Network = sender.Network,
            BroadcastSink = (msg, color) =>
            {
                result.Replies.Add(msg);
                if (sender.BroadcastSink != null) sender.BroadcastSink(msg, color);
                else if (sender.Network != null && sender.Network.SessionActive && sender.Network.IsHosting)
                    sender.Network.BroadcastChatMessage(msg, color);
                else sender.Ui?.AddChatMessage(msg, color);
            },
            ReplySink = (msg, color) =>
            {
                result.Replies.Add(msg);
                if (originalReply != null) originalReply(msg, color);
                else if (sender.Network != null && sender.Network.SessionActive && !sender.IsLocal)
                    sender.Network.SendChatMessageToPeer(sender.PeerId, msg, color);
                else sender.Ui?.AddChatMessage(msg, color);
            },
        };

        if (!Registry.TryGet(parsed.Name, out var cmd))
        {
            string unknown = string.Format(
                TranslationServer.Translate("Main.Terraria3D.Command.Err.Unknown").ToString(),
                parsed.Name);
            captureSender.ReplyError(unknown);
            result.Success = false;
            return result;
        }

        if (!string.IsNullOrEmpty(cmd.Permission) && !HasPermission(captureSender, cmd.Permission))
        {
            string denied = string.Format(
                TranslationServer.Translate("Main.Terraria3D.Command.Err.NoPermission").ToString(),
                cmd.Name, cmd.Permission);
            captureSender.ReplyError(denied);
            result.Success = false;
            return result;
        }

        var ctx = new CommandContext
        {
            Service = this,
            Sender = captureSender,
            Command = cmd,
            Parsed = parsed,
        };

        try
        {
            cmd.Execute(ctx);
            result.Success = true;
        }
        catch (Exception ex)
        {
            GD.PushError($"[Command] Error running /{cmd.Name}: {ex}");
            string failed = string.Format(
                TranslationServer.Translate("Main.Terraria3D.Command.Err.Failed").ToString(),
                cmd.Name, ex.Message);
            captureSender.ReplyError(failed);
            result.Success = false;
        }

        return result;
    }

    /// <summary>Tab-completes command names or first-argument candidates.</summary>
    public string? CompleteInput(string partial, CommandSender? sender = null)
    {
        if (string.IsNullOrEmpty(partial)) return null;
        string trimmed = partial.TrimStart();
        if (trimmed.Length == 0 || (trimmed[0] != '/' && trimmed[0] != '!'))
            return null;

        char prefix = trimmed[0];
        sender ??= CreateLocalSender();
        string body = trimmed[1..];
        int firstSpace = body.IndexOf(' ');

        if (firstSpace < 0)
        {
            string? match = Registry.All
                .Where(c => string.IsNullOrEmpty(c.Permission) || HasPermission(sender, c.Permission))
                .Select(c => c.Name)
                .Where(n => n.StartsWith(body, StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            return match != null ? $"{prefix}{match} " : null;
        }

        string cmdName = body[..firstSpace];
        if (!Registry.TryGet(cmdName, out var cmd) || cmd.Complete == null)
            return null;
        if (!string.IsNullOrEmpty(cmd.Permission) && !HasPermission(sender, cmd.Permission))
            return null;

        if (!CommandTokenizer.TryParse(trimmed, out var parsed))
            return null;

        var ctx = new CommandContext { Service = this, Sender = sender, Command = cmd, Parsed = parsed };
        string lastArg = body.EndsWith(' ') ? string.Empty : (parsed.Args.Count > 0 ? parsed.Args[^1] : string.Empty);
        string? candidate = cmd.Complete(ctx)
            .Where(s => s.StartsWith(lastArg, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (string.IsNullOrEmpty(candidate))
            return null;

        string formatted = candidate.Contains(' ') ? $"\"{candidate}\"" : candidate;
        if (body.EndsWith(' '))
            return trimmed + formatted;
        int lastSpace = trimmed.LastIndexOf(' ');
        return lastSpace >= 0 ? trimmed[..(lastSpace + 1)] + formatted : $"{prefix}{cmdName} {formatted}";
    }
}
