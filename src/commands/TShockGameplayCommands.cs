using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.modding;

namespace Terraria3D.commands;

/// <summary>
/// Batch 1 of TShock-compatible commands: General, Social/Vanilla Chat, Items,
/// Player Vitals/Buffs, and 3D Teleportation/Warps.
/// </summary>
public static class TShockGameplayCommands
{
    private const int HelpPageSize = 8;

    public static void RegisterAll(CommandRegistry registry)
    {
        RegisterGeneralAndSocial(registry);
        RegisterItemCommands(registry);
        RegisterPlayerAndBuffCommands(registry);
        RegisterTeleportAndWarpCommands(registry);
    }

    // ── General, Info & Vanilla/TShock Social ────────────────────────────

    private static void RegisterGeneralAndSocial(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "help",
            Aliases = ["?"],
            Category = "general",
            Usage = "/help [page|command]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Help",
            Execute = HandleHelp,
            Complete = ctx => ctx.Service.Registry.All
                .Where(c => string.IsNullOrEmpty(c.Permission) || ctx.Service.HasPermission(ctx.Sender, c.Permission))
                .Select(c => c.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "playing",
            Aliases = ["who", "online"],
            Permission = TShockPermissions.Who,
            Category = "general",
            Usage = "/who",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Who",
            Execute = ctx =>
            {
                var players = CommandLookups.GetOnlinePlayers(ctx);
                string names = string.Join(", ", players.Select(p => p.Name));
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Who.List", players.Count, names));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "pos",
            Category = "general",
            Usage = "/pos",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Pos",
            Execute = ctx =>
            {
                var player = ctx.Sender.Player ?? ctx.Service.LocalPlayer;
                if (player == null)
                {
                    ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Err.NoPlayer"));
                    return;
                }
                Vector3 wp = player.GlobalPosition;
                Vector3I voxel = ctx.Service.MainScene?.Terrain != null
                    ? (Vector3I)ctx.Service.MainScene.Terrain.ToLocal(wp).Floor()
                    : new Vector3I(Mathf.FloorToInt(wp.X * 2f), Mathf.FloorToInt(wp.Y * 2f), Mathf.FloorToInt(wp.Z * 2f));
                ctx.Sender.ReplyInfo(ctx.TrFmt(
                    "Main.Terraria3D.Command.Pos.Report",
                    voxel.X, voxel.Y, voxel.Z,
                    wp.X.ToString("0.0", CultureInfo.InvariantCulture),
                    wp.Y.ToString("0.0", CultureInfo.InvariantCulture),
                    wp.Z.ToString("0.0", CultureInfo.InvariantCulture)));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "motd",
            Category = "general",
            Usage = "/motd [text]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Motd",
            Execute = ctx =>
            {
                if (ctx.Args.Count > 0 && ctx.Service.HasPermission(ctx.Sender, TShockPermissions.AdminReload))
                {
                    ctx.Service.Store.Server.Motd = ctx.Remainder(0);
                    ctx.Service.Store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Motd.Updated"));
                    return;
                }
                string motd = ctx.Service.Store.Server.Motd;
                if (string.IsNullOrWhiteSpace(motd))
                    motd = ctx.Tr("Main.Terraria3D.Command.Motd.Default");
                ctx.Sender.ReplyInfo(motd);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "rules",
            Category = "general",
            Usage = "/rules",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Rules",
            Execute = ctx =>
            {
                var rules = ctx.Service.Store.Server.Rules;
                if (rules.Count == 0)
                {
                    ctx.Sender.ReplyInfo(ctx.Tr("Main.Terraria3D.Command.Rules.Default"));
                    return;
                }
                for (int i = 0; i < rules.Count; i++)
                    ctx.Sender.ReplyInfo($"{i + 1}. {rules[i]}");
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "me",
            Permission = TShockPermissions.CanChat,
            Category = "social",
            Usage = "/me <action>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Me",
            Execute = ctx =>
            {
                string action = ctx.Remainder(0);
                if (string.IsNullOrWhiteSpace(action))
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                ctx.Sender.Broadcast($"* {ctx.Sender.PlayerName} {action}", new Color("cd96ff"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "whisper",
            Aliases = ["w", "tell"],
            Permission = TShockPermissions.Whisper,
            Category = "social",
            Usage = "/w <player> <message>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Whisper",
            Execute = HandleWhisper,
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "reply",
            Aliases = ["r"],
            Permission = TShockPermissions.Whisper,
            Category = "social",
            Usage = "/r <message>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Reply",
            Execute = HandleReply,
        });

        registry.Register(new CommandDefinition
        {
            Name = "party",
            Aliases = ["p"],
            Permission = TShockPermissions.CanChat,
            Category = "social",
            Usage = "/p <message>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.PartyChat",
            Execute = ctx =>
            {
                string msg = ctx.Remainder(0);
                if (string.IsNullOrWhiteSpace(msg))
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                ctx.Sender.Broadcast($"[{ctx.Tr("Main.Terraria3D.Command.PartyTag")}] <{ctx.Sender.PlayerName}> {msg}",
                    new Color("9be7ff"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "broadcast",
            Aliases = ["bc", "say"],
            Permission = TShockPermissions.AdminBroadcast,
            Category = "social",
            Usage = "/bc <message>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Broadcast",
            Execute = ctx =>
            {
                string msg = ctx.Remainder(0);
                if (string.IsNullOrWhiteSpace(msg))
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                ctx.Sender.Broadcast($"[Server] {msg}", new Color("ff5c8a"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "roll",
            Category = "social",
            Usage = "/roll",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Roll",
            Execute = ctx =>
            {
                int roll = Random.Shared.Next(1, 101);
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Roll.Result", ctx.Sender.PlayerName, roll),
                    new Color("fff099"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "rps",
            Category = "social",
            Usage = "/rps",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Rps",
            Execute = ctx =>
            {
                string[] keys =
                [
                    "Main.Terraria3D.Command.Rps.Rock",
                    "Main.Terraria3D.Command.Rps.Paper",
                    "Main.Terraria3D.Command.Rps.Scissors",
                ];
                string pick = ctx.Tr(keys[Random.Shared.Next(keys.Length)]);
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Rps.Result", ctx.Sender.PlayerName, pick),
                    new Color("fff099"));
            },
        });
    }

    private static void HandleHelp(CommandContext ctx)
    {
        var allowed = ctx.Service.Registry.All
            .Where(c => string.IsNullOrEmpty(c.Permission) || ctx.Service.HasPermission(ctx.Sender, c.Permission))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ctx.Args.Count > 0 && !int.TryParse(ctx.Args[0], out _))
        {
            string query = ctx.Args[0].TrimStart('/', '!');
            if (!ctx.Service.Registry.TryGet(query, out var target))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Unknown", query));
                return;
            }
            string desc = string.IsNullOrEmpty(target.DescriptionKey) ? target.Name : ctx.Tr(target.DescriptionKey);
            string aliases = target.Aliases.Count > 0 ? $" ({string.Join(", ", target.Aliases.Select(a => "/" + a))})" : "";
            ctx.Sender.ReplyInfo($"/{target.Name}{aliases}: {desc}");
            if (!string.IsNullOrEmpty(target.Usage))
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Help.Usage", target.Usage));
            if (!string.IsNullOrEmpty(target.Permission))
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Help.Permission", target.Permission));
            return;
        }

        int page = 1;
        if (ctx.Args.Count > 0 && int.TryParse(ctx.Args[0], out int requestedPage))
            page = Math.Max(1, requestedPage);

        int totalPages = Math.Max(1, (allowed.Count + HelpPageSize - 1) / HelpPageSize);
        page = Math.Clamp(page, 1, totalPages);
        var slice = allowed.Skip((page - 1) * HelpPageSize).Take(HelpPageSize).ToList();

        ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Help.Header", page, totalPages));
        foreach (var cmd in slice)
        {
            string desc = string.IsNullOrEmpty(cmd.DescriptionKey) ? cmd.Usage : ctx.Tr(cmd.DescriptionKey);
            ctx.Sender.Reply($"/{cmd.Name} - {desc}", new Color("e8f4ff"));
        }
    }

    private static void HandleWhisper(CommandContext ctx)
    {
        if (ctx.Args.Count < 2)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var matches = CommandLookups.FindOnlinePlayers(ctx, ctx.Args[0]);
        if (matches.Count == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.PlayerNotFound", ctx.Args[0]));
            return;
        }
        if (matches.Count > 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.MultipleMatches",
                string.Join(", ", matches.Select(m => m.Name))));
            return;
        }
        var target = matches[0];
        string body = ctx.Remainder(1);
        ctx.Service.GetSession(ctx.Sender.PeerId).LastWhisperPeerId = target.PeerId;
        ctx.Service.GetSession(target.PeerId).LastWhisperPeerId = ctx.Sender.PeerId;
        ctx.Sender.Reply(ctx.TrFmt("Main.Terraria3D.Command.Whisper.To", target.Name, body), new Color("ffb3ec"));
        if (target.PeerId != ctx.Sender.PeerId)
            ctx.Service.Network?.SendChatMessageToPeer(target.PeerId,
                ctx.TrFmt("Main.Terraria3D.Command.Whisper.From", ctx.Sender.PlayerName, body), new Color("ffb3ec"));
    }

    private static void HandleReply(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        long targetPeer = ctx.Service.GetSession(ctx.Sender.PeerId).LastWhisperPeerId;
        if (targetPeer < 0)
        {
            ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Whisper.NoReplyTarget"));
            return;
        }
        string body = ctx.Remainder(0);
        string targetName = ctx.Service.Network?.GetPeerDisplayName(targetPeer) ?? ctx.Sender.PlayerName;
        ctx.Sender.Reply(ctx.TrFmt("Main.Terraria3D.Command.Whisper.To", targetName, body), new Color("ffb3ec"));
        if (targetPeer != ctx.Sender.PeerId)
            ctx.Service.Network?.SendChatMessageToPeer(targetPeer,
                ctx.TrFmt("Main.Terraria3D.Command.Whisper.From", ctx.Sender.PlayerName, body), new Color("ffb3ec"));
    }

    // ── Item Commands (/item /i /give /g /giveall /clear) ────────────────

    private static void RegisterItemCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "item",
            Aliases = ["i"],
            Permission = TShockPermissions.ItemSpawn,
            Category = "item",
            Usage = "/item <name|id> [amount] [prefix]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Item",
            Execute = HandleItemSelf,
            Complete = ctx => ModLoader.Content.Items.Keys,
        });

        registry.Register(new CommandDefinition
        {
            Name = "give",
            Aliases = ["g"],
            Permission = TShockPermissions.ItemGive,
            Category = "item",
            Usage = "/give <name|id> <player> [amount] [prefix]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Give",
            Execute = HandleGive,
            Complete = ctx => ctx.Args.Count <= 1
                ? ModLoader.Content.Items.Keys
                : CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "giveall",
            Permission = TShockPermissions.ItemGive,
            Category = "item",
            Usage = "/giveall <name|id> [amount] [prefix]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.GiveAll",
            Execute = HandleGiveAll,
            Complete = ctx => ModLoader.Content.Items.Keys,
        });

        registry.Register(new CommandDefinition
        {
            Name = "clear",
            Permission = TShockPermissions.Clear,
            Category = "item",
            Usage = "/clear <items|projectiles|all> [radius]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Clear",
            Execute = HandleClear,
            Complete = _ => ["items", "projectiles", "all"],
        });
    }

    private static bool TryResolveItemAndOptions(CommandContext ctx, string itemQuery, string? amountArg,
        string? prefixArg, out string itemId, out int amount, out int prefixId)
    {
        itemId = string.Empty;
        amount = 1;
        prefixId = ItemPrefix.None;

        var matches = CommandLookups.FindItems(itemQuery);
        if (matches.Count == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.ItemNotFound", itemQuery));
            return false;
        }
        if (matches.Count > 1)
        {
            string preview = string.Join(", ", matches.Take(6));
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.MultipleMatches", preview));
            return false;
        }

        itemId = matches[0];
        var itemType = ItemRegistry.Get(itemId);

        if (!string.IsNullOrWhiteSpace(amountArg))
        {
            if (!int.TryParse(amountArg, out amount) || amount <= 0)
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", amountArg));
                return false;
            }
            amount = Math.Min(amount, Math.Max(1, itemType.MaxStack * 10));
        }

        if (!string.IsNullOrWhiteSpace(prefixArg))
        {
            prefixId = CommandLookups.ResolvePrefix(prefixArg);
            if (prefixId < 0)
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidPrefix", prefixArg));
                return false;
            }
        }

        if (ctx.Service.Store.Server.ItemBans.Contains(itemId, StringComparer.OrdinalIgnoreCase) &&
            !ctx.Service.HasPermission(ctx.Sender, TShockPermissions.ItemUseBanned))
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.ItemBanned", ItemArt.Name(itemId)));
            return false;
        }

        return true;
    }

    private static void GrantItemToTarget(CommandContext ctx, long peerId, string itemId, int amount, int prefixId)
    {
        if (peerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
        {
            var player = ctx.Service.LocalPlayer;
            if (player == null) return;
            int remaining = amount;
            int maxStack = Math.Max(1, ItemRegistry.Get(itemId).MaxStack);
            while (remaining > 0)
            {
                int chunk = Math.Min(remaining, maxStack);
                int leftover = player.Inventory.AddItem(itemId, chunk, prefixId);
                remaining -= chunk - leftover;
                if (leftover > 0) break;
            }
        }
        else
        {
            ctx.Service.Network.SendGrantItemToPeer(peerId, itemId, amount, prefixId);
        }
    }

    private static void HandleItemSelf(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        if (!TryResolveItemAndOptions(ctx, ctx.Args[0], ctx.Arg(1), ctx.Arg(2),
                out string itemId, out int amount, out int prefixId))
            return;

        GrantItemToTarget(ctx, ctx.Sender.PeerId, itemId, amount, prefixId);
        string display = ItemPrefix.FormatItemName(itemId, prefixId);
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Item.GaveSelf", amount, display));
    }

    private static void HandleGive(CommandContext ctx)
    {
        if (ctx.Args.Count < 2)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        if (!TryResolveItemAndOptions(ctx, ctx.Args[0], ctx.Arg(2), ctx.Arg(3),
                out string itemId, out int amount, out int prefixId))
            return;

        var players = CommandLookups.FindOnlinePlayers(ctx, ctx.Args[1]);
        if (players.Count == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.PlayerNotFound", ctx.Args[1]));
            return;
        }
        if (players.Count > 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.MultipleMatches",
                string.Join(", ", players.Select(p => p.Name))));
            return;
        }

        var target = players[0];
        GrantItemToTarget(ctx, target.PeerId, itemId, amount, prefixId);
        string display = ItemPrefix.FormatItemName(itemId, prefixId);
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Item.GaveOther", amount, display, target.Name));
        if (target.PeerId != ctx.Sender.PeerId && !ctx.IsSilent)
            ctx.Service.Network?.SendChatMessageToPeer(target.PeerId,
                ctx.TrFmt("Main.Terraria3D.Command.Item.Received", ctx.Sender.PlayerName, amount, display),
                new Color("82ff9e"));
    }

    private static void HandleGiveAll(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        if (!TryResolveItemAndOptions(ctx, ctx.Args[0], ctx.Arg(1), ctx.Arg(2),
                out string itemId, out int amount, out int prefixId))
            return;

        var players = CommandLookups.GetOnlinePlayers(ctx);
        foreach (var target in players)
            GrantItemToTarget(ctx, target.PeerId, itemId, amount, prefixId);

        string display = ItemPrefix.FormatItemName(itemId, prefixId);
        ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Item.GaveAll", amount, display, players.Count),
            new Color("82ff9e"));
    }

    private static void HandleClear(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var tree = ctx.Service.MainScene?.GetTree() ?? ctx.Service.LocalPlayer?.GetTree();
        if (tree == null) return;

        string targetKind = ctx.Args[0].ToLowerInvariant();
        float radiusBlocks = float.PositiveInfinity;
        if (ctx.Args.Count >= 2 && float.TryParse(ctx.Args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0f)
            radiusBlocks = r;
        float radiusWorldSq = float.IsInfinity(radiusBlocks) ? float.PositiveInfinity : (radiusBlocks * 0.5f) * (radiusBlocks * 0.5f);
        Vector3 origin = (ctx.Sender.Player ?? ctx.Service.LocalPlayer)?.GlobalPosition ?? Vector3.Zero;

        int removed = 0;
        bool clearItems = targetKind is "items" or "item" or "drops" or "all";
        bool clearProjs = targetKind is "projectiles" or "proj" or "projs" or "all";
        if (!clearItems && !clearProjs)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }

        void ClearGroup(string group)
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Node3D n3d || !GodotObject.IsInstanceValid(n3d) || n3d.IsQueuedForDeletion())
                    continue;
                if (!float.IsInfinity(radiusWorldSq) && n3d.GlobalPosition.DistanceSquaredTo(origin) > radiusWorldSq)
                    continue;
                n3d.QueueFree();
                removed++;
            }
        }

        if (clearItems)
            ClearGroup("dropped_item");
        if (clearProjs)
        {
            foreach (string g in new[] { "projectile", "player_projectile", "enemy_projectile", "frost_projectile", "dd2_projectile", "moon_projectile" })
                ClearGroup(g);
        }

        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Clear.Done", removed, targetKind));
    }

    // ── Player Vitals, Cheats & Buffs ────────────────────────────────────

    private static void RegisterPlayerAndBuffCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "heal",
            Permission = TShockPermissions.Heal,
            Category = "player",
            Usage = "/heal [player]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Heal",
            Execute = ctx =>
            {
                var target = ResolveSingleTargetOrSelf(ctx, ctx.Arg(0));
                if (target == null) return;
                ApplyHeal(ctx, target.Value.PeerId);
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Heal.Done", target.Value.Name));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "godmode",
            Aliases = ["god"],
            Permission = TShockPermissions.Godmode,
            Category = "player",
            Usage = "/godmode [player]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Godmode",
            Execute = ctx =>
            {
                var target = ResolveSingleTargetOrSelf(ctx, ctx.Arg(0));
                if (target == null) return;
                bool enabled = ToggleGodmode(ctx, target.Value.PeerId);
                ctx.Sender.ReplySuccess(ctx.TrFmt(
                    enabled ? "Main.Terraria3D.Command.Godmode.On" : "Main.Terraria3D.Command.Godmode.Off",
                    target.Value.Name));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "buff",
            Permission = TShockPermissions.BuffSelf,
            Category = "player",
            Usage = "/buff <name|id> [seconds]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Buff",
            Execute = HandleBuffSelf,
            Complete = _ => ModLoader.Content.Buffs.Keys,
        });

        registry.Register(new CommandDefinition
        {
            Name = "gbuff",
            Aliases = ["buffplayer"],
            Permission = TShockPermissions.BuffOther,
            Category = "player",
            Usage = "/gbuff <player> <buff|id> [seconds]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.GBuff",
            Execute = HandleBuffOther,
            Complete = ctx => ctx.Args.Count <= 1
                ? CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name)
                : ModLoader.Content.Buffs.Keys,
        });

        registry.Register(new CommandDefinition
        {
            Name = "clearbuffs",
            Permission = TShockPermissions.BuffSelf,
            Category = "player",
            Usage = "/clearbuffs [player]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.ClearBuffs",
            Execute = ctx =>
            {
                var target = ResolveSingleTargetOrSelf(ctx, ctx.Arg(0));
                if (target == null) return;
                if (target.Value.PeerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
                {
                    var player = ctx.Service.LocalPlayer;
                    if (player != null)
                    {
                        var ids = player.Buffs.ActiveBuffs.Select(b => b.BuffId).ToList();
                        foreach (string id in ids)
                            player.Buffs.RemoveBuff(id);
                    }
                }
                else
                {
                    ctx.Service.Network.SendClearBuffsToPeer(target.Value.PeerId);
                }
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Buff.Cleared", target.Value.Name));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "kill",
            Aliases = ["slay"],
            Permission = TShockPermissions.Kill,
            Category = "player",
            Usage = "/kill [player]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Kill",
            Execute = ctx =>
            {
                var target = ResolveSingleTargetOrSelf(ctx, ctx.Arg(0));
                if (target == null) return;
                if (target.Value.PeerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
                {
                    var player = ctx.Service.LocalPlayer;
                    if (player != null)
                    {
                        bool prevGod = player.Godmode;
                        player.Godmode = false;
                        player.ApplyDrowningDamage(Math.Max(player.EffectiveMaxHealth + 100, 9999));
                        player.Godmode = prevGod;
                    }
                }
                else
                {
                    ctx.Service.Network.SendDamageToPeer(target.Value.PeerId, 999999);
                }
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Kill.Done", ctx.Sender.PlayerName, target.Value.Name),
                    new Color("ff8a8a"));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "slap",
            Permission = TShockPermissions.Slap,
            Category = "player",
            Usage = "/slap <player> [damage]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Slap",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                var target = ResolveSingleTargetOrSelf(ctx, ctx.Args[0]);
                if (target == null) return;
                int damage = 5;
                if (ctx.Args.Count >= 2 && (!int.TryParse(ctx.Args[1], out damage) || damage < 0))
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[1]));
                    return;
                }
                if (target.Value.PeerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
                    ctx.Service.LocalPlayer?.TakeDamage(damage, Vector3.Up, 6f, DamageType.Contact);
                else
                    ctx.Service.Network.SendDamageToPeer(target.Value.PeerId, damage);
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Slap.Done",
                    ctx.Sender.PlayerName, target.Value.Name, damage), new Color("ffd54f"));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "nick",
            Permission = TShockPermissions.Nick,
            Category = "player",
            Usage = "/nick <name>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Nick",
            Execute = ctx =>
            {
                string next = ctx.Remainder(0).Trim();
                if (string.IsNullOrEmpty(next) || next.Length > 24)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                string old = ctx.Sender.PlayerName;
                if (ctx.Sender.PeerId == 1 && ctx.Service.LocalPlayer != null)
                    ctx.Service.LocalPlayer.PlayerName = next;
                ctx.Service.Network?.SetPeerDisplayName(ctx.Sender.PeerId, next);
                ctx.Sender.PlayerName = next;
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Nick.Changed", old, next), new Color("82ff9e"));
            },
        });
    }

    private static CommandLookups.OnlinePlayerTarget? ResolveSingleTargetOrSelf(CommandContext ctx, string arg)
    {
        if (string.IsNullOrWhiteSpace(arg))
        {
            var self = CommandLookups.GetOnlinePlayers(ctx).FirstOrDefault(p => p.PeerId == ctx.Sender.PeerId);
            if (self.PeerId == 0)
            {
                ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Err.NoPlayer"));
                return null;
            }
            return self;
        }
        var matches = CommandLookups.FindOnlinePlayers(ctx, arg);
        if (matches.Count == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.PlayerNotFound", arg));
            return null;
        }
        if (matches.Count > 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.MultipleMatches",
                string.Join(", ", matches.Select(m => m.Name))));
            return null;
        }
        return matches[0];
    }

    private static void ApplyHeal(CommandContext ctx, long peerId)
    {
        if (peerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
        {
            var player = ctx.Service.LocalPlayer;
            if (player == null) return;
            player.Health = player.EffectiveMaxHealth;
            player.Mana = player.EffectiveMaxMana;
        }
        else
        {
            ctx.Service.Network.SendHealToPeer(peerId);
        }
    }

    private static bool ToggleGodmode(CommandContext ctx, long peerId)
    {
        if (peerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
        {
            var player = ctx.Service.LocalPlayer;
            if (player == null) return false;
            player.Godmode = !player.Godmode;
            return player.Godmode;
        }
        return ctx.Service.Network.TogglePeerGodmode(peerId);
    }

    private static void HandleBuffSelf(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        ApplyBuffCommand(ctx, ctx.Sender.PeerId, ctx.Sender.PlayerName, ctx.Args[0], ctx.Arg(1));
    }

    private static void HandleBuffOther(CommandContext ctx)
    {
        if (ctx.Args.Count < 2)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var target = ResolveSingleTargetOrSelf(ctx, ctx.Args[0]);
        if (target == null) return;
        ApplyBuffCommand(ctx, target.Value.PeerId, target.Value.Name, ctx.Args[1], ctx.Arg(2));
    }

    private static void ApplyBuffCommand(CommandContext ctx, long peerId, string targetName, string buffQuery, string secondsArg)
    {
        var matches = CommandLookups.FindBuffs(buffQuery);
        if (matches.Count == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.BuffNotFound", buffQuery));
            return;
        }
        if (matches.Count > 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.MultipleMatches",
                string.Join(", ", matches.Take(6))));
            return;
        }
        string buffId = matches[0];
        float duration = 60f;
        if (!string.IsNullOrWhiteSpace(secondsArg))
        {
            if (!float.TryParse(secondsArg, NumberStyles.Float, CultureInfo.InvariantCulture, out duration) || duration < 0f)
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", secondsArg));
                return;
            }
        }
        if (peerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
            ctx.Service.LocalPlayer?.Buffs.ApplyBuff(buffId, duration);
        else
            ctx.Service.Network.SendApplyBuffToPeer(peerId, buffId, duration);

        var data = BuffRegistry.Get(buffId);
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Buff.Applied",
            data.Name, targetName, Mathf.RoundToInt(duration)));
    }

    // ── Teleportation & Warps (3D-aware) ─────────────────────────────────

    private static void RegisterTeleportAndWarpCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "tp",
            Permission = TShockPermissions.TpSelf,
            Category = "teleport",
            Usage = "/tp <player> [target]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Tp",
            Execute = HandleTp,
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "tphere",
            Permission = TShockPermissions.TpOthers,
            Category = "teleport",
            Usage = "/tphere <player>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.TpHere",
            Execute = HandleTpHere,
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "tppos",
            Permission = TShockPermissions.TpPos,
            Category = "teleport",
            Usage = "/tppos <x> <y> <z> | /tppos <x> <z>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.TpPos",
            Execute = HandleTpPos,
        });

        registry.Register(new CommandDefinition
        {
            Name = "tpnpc",
            Permission = TShockPermissions.TpNpc,
            Category = "teleport",
            Usage = "/tpnpc <npc>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.TpNpc",
            Execute = HandleTpNpc,
        });

        registry.Register(new CommandDefinition
        {
            Name = "spawn",
            Permission = TShockPermissions.TpSpawn,
            Category = "teleport",
            Usage = "/spawn",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Spawn",
            Execute = ctx =>
            {
                Vector3 dest = GetWorldSpawnPosition(ctx);
                TeleportPeer(ctx, ctx.Sender.PeerId, dest);
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Tp.Spawn"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "home",
            Permission = TShockPermissions.TpHome,
            Category = "teleport",
            Usage = "/home",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Home",
            Execute = ctx =>
            {
                var session = ctx.Service.GetSession(ctx.Sender.PeerId);
                Vector3 dest = session.HasBedHome ? session.BedHomeWorldPos : GetWorldSpawnPosition(ctx);
                TeleportPeer(ctx, ctx.Sender.PeerId, dest);
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Tp.Home"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "setspawn",
            Permission = TShockPermissions.WorldSetSpawn,
            Category = "teleport",
            Usage = "/setspawn",
            DescriptionKey = "Main.Terraria3D.Command.Desc.SetSpawn",
            Execute = ctx =>
            {
                var pos = GetPeerPosition(ctx, ctx.Sender.PeerId);
                ctx.Service.Store.World.HasCustomSpawn = true;
                ctx.Service.Store.World.SpawnX = pos.X;
                ctx.Service.Store.World.SpawnY = pos.Y;
                ctx.Service.Store.World.SpawnZ = pos.Z;
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Tp.SetSpawn",
                    pos.X.ToString("0.0", CultureInfo.InvariantCulture),
                    pos.Y.ToString("0.0", CultureInfo.InvariantCulture),
                    pos.Z.ToString("0.0", CultureInfo.InvariantCulture)));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "warp",
            Permission = TShockPermissions.TpWarp,
            Category = "teleport",
            Usage = "/warp <name|add|del|hide|list|send> ...",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Warp",
            Execute = HandleWarp,
            Complete = ctx =>
            {
                var items = new List<string> { "list", "add", "del", "hide", "send" };
                items.AddRange(ctx.Service.Store.World.Warps.Where(w => !w.Hidden).Select(w => w.Name));
                return items;
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "tpallow",
            Category = "teleport",
            Usage = "/tpallow",
            DescriptionKey = "Main.Terraria3D.Command.Desc.TpAllow",
            Execute = ctx =>
            {
                var session = ctx.Service.GetSession(ctx.Sender.PeerId);
                session.TpAllow = !session.TpAllow;
                ctx.Sender.ReplyInfo(ctx.Tr(session.TpAllow
                    ? "Main.Terraria3D.Command.Tp.AllowOn"
                    : "Main.Terraria3D.Command.Tp.AllowOff"));
            },
        });
    }

    private static Vector3 GetWorldSpawnPosition(CommandContext ctx)
    {
        var w = ctx.Service.Store.World;
        if (w.HasCustomSpawn)
            return new Vector3(w.SpawnX, w.SpawnY, w.SpawnZ);
        int surface = WorldFeatures.GetSpawnGroundHeight(0, 0);
        if (ctx.Service.MainScene?.Terrain != null)
            return ctx.Service.MainScene.Terrain.ToGlobal(new Vector3(0.5f, surface + 1, 0.5f)) + Vector3.Up * 1.5f;
        return new Vector3(0.25f, (surface + 1) * 0.5f + 1.5f, 0.25f);
    }

    private static Vector3 GetPeerPosition(CommandContext ctx, long peerId)
    {
        if (peerId == 1 && ctx.Service.LocalPlayer != null)
            return ctx.Service.LocalPlayer.GlobalPosition;
        if (ctx.Service.Network != null && ctx.Service.Network.TryGetPeerPosition(peerId, out Vector3 p))
            return p;
        return ctx.Service.LocalPlayer?.GlobalPosition ?? Vector3.Zero;
    }

    public static void TeleportPeer(CommandContext ctx, long peerId, Vector3 worldPos)
    {
        if (peerId == 1 || ctx.Service.Network == null || !ctx.Service.Network.SessionActive)
        {
            var player = ctx.Service.LocalPlayer;
            if (player == null) return;
            player.Velocity = Vector3.Zero;
            player.GlobalPosition = worldPos;
        }
        else
        {
            ctx.Service.Network.SendTeleportToPeer(peerId, worldPos);
        }
    }

    private static void HandleTp(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        if (ctx.Args.Count >= 2)
        {
            if (!ctx.Service.HasPermission(ctx.Sender, TShockPermissions.TpOthers))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NoPermission", "tp", TShockPermissions.TpOthers));
                return;
            }
            var source = ResolveSingleTargetOrSelf(ctx, ctx.Args[0]);
            var dest = ResolveSingleTargetOrSelf(ctx, ctx.Args[1]);
            if (source == null || dest == null) return;
            TeleportPeer(ctx, source.Value.PeerId, dest.Value.Position);
            ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Tp.MovedOther", source.Value.Name, dest.Value.Name));
            return;
        }

        var target = ResolveSingleTargetOrSelf(ctx, ctx.Args[0]);
        if (target == null) return;
        if (!ctx.Service.GetSession(target.Value.PeerId).TpAllow &&
            !ctx.Service.HasPermission(ctx.Sender, TShockPermissions.TpOverride))
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Tp.DeniedByTarget", target.Value.Name));
            return;
        }
        TeleportPeer(ctx, ctx.Sender.PeerId, target.Value.Position);
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Tp.ToPlayer", target.Value.Name));
    }

    private static void HandleTpHere(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var target = ResolveSingleTargetOrSelf(ctx, ctx.Args[0]);
        if (target == null) return;
        Vector3 dest = GetPeerPosition(ctx, ctx.Sender.PeerId);
        TeleportPeer(ctx, target.Value.PeerId, dest);
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Tp.Here", target.Value.Name));
    }

    private static void HandleTpPos(CommandContext ctx)
    {
        if (ctx.Args.Count < 2)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        if (!float.TryParse(ctx.Args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x))
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[0]));
            return;
        }

        float y;
        float z;
        if (ctx.Args.Count >= 3)
        {
            if (!float.TryParse(ctx.Args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(ctx.Args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
            }
        }
        else
        {
            // 2-arg 3D convenience: (voxelX, voxelZ) snaps onto ground height.
            if (!float.TryParse(ctx.Args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[1]));
                return;
            }
            y = WorldFeatures.GetSpawnGroundHeight(Mathf.RoundToInt(x), Mathf.RoundToInt(z)) + 2f;
        }

        Vector3 worldPos = ctx.Service.MainScene?.Terrain != null
            ? ctx.Service.MainScene.Terrain.ToGlobal(new Vector3(x + 0.5f, y, z + 0.5f))
            : new Vector3(x * 0.5f, y * 0.5f, z * 0.5f);
        TeleportPeer(ctx, ctx.Sender.PeerId, worldPos);
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Tp.ToPos",
            x.ToString("0.#", CultureInfo.InvariantCulture),
            y.ToString("0.#", CultureInfo.InvariantCulture),
            z.ToString("0.#", CultureInfo.InvariantCulture)));
    }

    private static void HandleTpNpc(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var tree = ctx.Service.MainScene?.GetTree() ?? ctx.Service.LocalPlayer?.GetTree();
        var npc = CommandLookups.FindTownNpcInScene(tree, ctx.Remainder(0));
        if (npc == null)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NpcNotFound", ctx.Remainder(0)));
            return;
        }
        TeleportPeer(ctx, ctx.Sender.PeerId, npc.GlobalPosition + Vector3.Up * 0.5f);
        string name = string.IsNullOrWhiteSpace(npc.GivenName) ? npc.TypeId : $"{npc.GivenName} ({npc.TypeId})";
        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Tp.ToNpc", name));
    }

    private static void HandleWarp(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }

        string sub = ctx.Args[0].ToLowerInvariant();
        var store = ctx.Service.Store;
        switch (sub)
        {
            case "list":
                {
                    bool showHidden = ctx.Service.HasPermission(ctx.Sender, TShockPermissions.AdminWarp);
                    var names = store.World.Warps
                        .Where(w => showHidden || !w.Hidden)
                        .Select(w => w.Hidden ? $"{w.Name}*" : w.Name)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (names.Count == 0)
                        ctx.Sender.ReplyInfo(ctx.Tr("Main.Terraria3D.Command.Warp.Empty"));
                    else
                        ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Warp.List", string.Join(", ", names)));
                    return;
                }
            case "add":
                {
                    if (!ctx.Service.HasPermission(ctx.Sender, TShockPermissions.AdminWarp))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NoPermission", "warp add", TShockPermissions.AdminWarp));
                        return;
                    }
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/warp add <name>"));
                        return;
                    }
                    string name = ctx.Args[1];
                    Vector3 pos = GetPeerPosition(ctx, ctx.Sender.PeerId);
                    var existing = store.FindWarp(name);
                    if (existing != null)
                    {
                        existing.X = pos.X; existing.Y = pos.Y; existing.Z = pos.Z;
                    }
                    else
                    {
                        store.World.Warps.Add(new TShockWarp { Name = name, X = pos.X, Y = pos.Y, Z = pos.Z });
                    }
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Warp.Added", name));
                    return;
                }
            case "del":
            case "delete":
                {
                    if (!ctx.Service.HasPermission(ctx.Sender, TShockPermissions.AdminWarp))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NoPermission", "warp del", TShockPermissions.AdminWarp));
                        return;
                    }
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/warp del <name>"));
                        return;
                    }
                    var existing = store.FindWarp(ctx.Args[1]);
                    if (existing == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Warp.NotFound", ctx.Args[1]));
                        return;
                    }
                    store.World.Warps.Remove(existing);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Warp.Deleted", existing.Name));
                    return;
                }
            case "hide":
                {
                    if (!ctx.Service.HasPermission(ctx.Sender, TShockPermissions.AdminWarp))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NoPermission", "warp hide", TShockPermissions.AdminWarp));
                        return;
                    }
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/warp hide <name> [true|false]"));
                        return;
                    }
                    var warp = store.FindWarp(ctx.Args[1]);
                    if (warp == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Warp.NotFound", ctx.Args[1]));
                        return;
                    }
                    warp.Hidden = ctx.Args.Count >= 3 && bool.TryParse(ctx.Args[2], out bool flag) ? flag : !warp.Hidden;
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt(
                        warp.Hidden ? "Main.Terraria3D.Command.Warp.Hidden" : "Main.Terraria3D.Command.Warp.Unhidden",
                        warp.Name));
                    return;
                }
            case "send":
                {
                    if (!ctx.Service.HasPermission(ctx.Sender, TShockPermissions.TpOthers))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NoPermission", "warp send", TShockPermissions.TpOthers));
                        return;
                    }
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/warp send <player> <warp>"));
                        return;
                    }
                    var target = ResolveSingleTargetOrSelf(ctx, ctx.Args[1]);
                    var warp = store.FindWarp(ctx.Args[2]);
                    if (target == null) return;
                    if (warp == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Warp.NotFound", ctx.Args[2]));
                        return;
                    }
                    TeleportPeer(ctx, target.Value.PeerId, new Vector3(warp.X, warp.Y, warp.Z));
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Warp.Sent", target.Value.Name, warp.Name));
                    return;
                }
            default:
                {
                    var warp = store.FindWarp(ctx.Remainder(0));
                    if (warp == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Warp.NotFound", ctx.Remainder(0)));
                        return;
                    }
                    TeleportPeer(ctx, ctx.Sender.PeerId, new Vector3(warp.X, warp.Y, warp.Z));
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Warp.Teleported", warp.Name));
                    return;
                }
        }
    }
}
