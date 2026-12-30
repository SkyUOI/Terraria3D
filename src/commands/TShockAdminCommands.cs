using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Terraria3D.commands;

/// <summary>
/// Batch 3 of TShock-compatible commands: Permissions/Groups, User Accounts/Auth,
/// Moderation (Kick/Ban/Mute/Freeze/Whitelist), 3D AABB Region Protection,
/// Item/Tile/Proj Bans, and Server Operations.
/// </summary>
public static class TShockAdminCommands
{
    public static void RegisterAll(CommandRegistry registry)
    {
        RegisterGroupAndUserCommands(registry);
        RegisterModerationCommands(registry);
        RegisterRegionCommands(registry);
        RegisterBanAndServerCommands(registry);
    }

    // ── Groups, Permissions & User Accounts ──────────────────────────────

    private static void RegisterGroupAndUserCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "group",
            Permission = TShockPermissions.AdminGroup,
            Category = "admin",
            Usage = "/group <add|del|addperm|delperm|parent|list|listperm|color|prefix|suffix> ...",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Group",
            Execute = HandleGroup,
            Complete = _ => ["add", "del", "addperm", "delperm", "parent", "list", "listperm", "color", "prefix", "suffix"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "user",
            Permission = TShockPermissions.AdminUser,
            Category = "admin",
            Usage = "/user <add|del|group|password|list> ...",
            DescriptionKey = "Main.Terraria3D.Command.Desc.User",
            Execute = HandleUser,
            Complete = _ => ["add", "del", "group", "password", "list"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "register",
            Permission = TShockPermissions.AccountRegister,
            Category = "account",
            Usage = "/register <password>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Register",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                string username = ctx.Sender.PlayerName;
                if (ctx.Service.Store.FindUser(username) != null)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Account.Exists", username));
                    return;
                }
                var (salt, hash) = TShockStateStore.HashPassword(ctx.Args[0]);
                ctx.Service.Store.Server.Users.Add(new TShockUser
                {
                    Username = username,
                    PasswordSalt = salt,
                    PasswordHash = hash,
                    Group = "default",
                    RegisteredUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                });
                ctx.Service.GetSession(ctx.Sender.PeerId).LoggedInUser = username;
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Account.Registered", username));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "login",
            Permission = TShockPermissions.AccountLogin,
            Category = "account",
            Usage = "/login [username] <password>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Login",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                string username = ctx.Args.Count >= 2 ? ctx.Args[0] : ctx.Sender.PlayerName;
                string password = ctx.Args.Count >= 2 ? ctx.Args[1] : ctx.Args[0];
                var user = ctx.Service.Store.FindUser(username);
                if (user == null || !TShockStateStore.VerifyPassword(password, user.PasswordSalt, user.PasswordHash))
                {
                    ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Account.InvalidLogin"));
                    return;
                }
                var session = ctx.Service.GetSession(ctx.Sender.PeerId);
                session.LoggedInUser = user.Username;
                session.GroupOverride = string.Empty;
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Account.LoggedIn", user.Username, user.Group));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "logout",
            Category = "account",
            Usage = "/logout",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Logout",
            Execute = ctx =>
            {
                var session = ctx.Service.GetSession(ctx.Sender.PeerId);
                session.LoggedInUser = string.Empty;
                ctx.Sender.ReplyInfo(ctx.Tr("Main.Terraria3D.Command.Account.LoggedOut"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "password",
            Permission = TShockPermissions.AccountChangePassword,
            Category = "account",
            Usage = "/password <old> <new>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Password",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 2)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                var session = ctx.Service.GetSession(ctx.Sender.PeerId);
                string username = string.IsNullOrWhiteSpace(session.LoggedInUser) ? ctx.Sender.PlayerName : session.LoggedInUser;
                var user = ctx.Service.Store.FindUser(username);
                if (user == null || !TShockStateStore.VerifyPassword(ctx.Args[0], user.PasswordSalt, user.PasswordHash))
                {
                    ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Account.InvalidLogin"));
                    return;
                }
                var (salt, hash) = TShockStateStore.HashPassword(ctx.Args[1]);
                user.PasswordSalt = salt;
                user.PasswordHash = hash;
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Account.PasswordChanged"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "auth",
            Category = "account",
            Usage = "/auth <code>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Auth",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                if (!string.Equals(ctx.Args[0].Trim(), ctx.Service.Store.AuthCode, StringComparison.Ordinal))
                {
                    ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Account.InvalidAuth"));
                    return;
                }
                var session = ctx.Service.GetSession(ctx.Sender.PeerId);
                session.GroupOverride = "superadmin";
                ctx.Service.Store.RegenerateAuthCode();
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Account.AuthSuccess"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "userinfo",
            Aliases = ["accountinfo"],
            Permission = TShockPermissions.AdminUser,
            Category = "account",
            Usage = "/userinfo <username>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.UserInfo",
            Execute = ctx =>
            {
                string query = ctx.Arg(0, ctx.Sender.PlayerName);
                var user = ctx.Service.Store.FindUser(query);
                if (user == null)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Account.NotFound", query));
                    return;
                }
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Account.Info",
                    user.Username, user.Group, user.RegisteredUtc));
            },
        });
    }

    private static void HandleGroup(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var store = ctx.Service.Store;
        string sub = ctx.Args[0].ToLowerInvariant();
        switch (sub)
        {
            case "list":
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Group.List",
                    string.Join(", ", store.Server.Groups.Select(g => g.Name))));
                return;
            case "add":
                {
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/group add <name> [perm...]"));
                        return;
                    }
                    string name = ctx.Args[1];
                    if (store.FindGroup(name) != null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.Exists", name));
                        return;
                    }
                    var g = new TShockGroup { Name = name };
                    for (int i = 2; i < ctx.Args.Count; i++)
                        AddPermToken(g, ctx.Args[i]);
                    store.Server.Groups.Add(g);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Group.Added", name));
                    return;
                }
            case "del":
            case "delete":
                {
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/group del <name>"));
                        return;
                    }
                    var g = store.FindGroup(ctx.Args[1]);
                    if (g == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[1]));
                        return;
                    }
                    store.Server.Groups.Remove(g);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Group.Deleted", g.Name));
                    return;
                }
            case "addperm":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/group addperm <group> <perm...>"));
                        return;
                    }
                    var g = store.FindGroup(ctx.Args[1]);
                    if (g == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[1]));
                        return;
                    }
                    for (int i = 2; i < ctx.Args.Count; i++)
                        AddPermToken(g, ctx.Args[i]);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Group.Updated", g.Name));
                    return;
                }
            case "delperm":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/group delperm <group> <perm...>"));
                        return;
                    }
                    var g = store.FindGroup(ctx.Args[1]);
                    if (g == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[1]));
                        return;
                    }
                    for (int i = 2; i < ctx.Args.Count; i++)
                    {
                        string token = ctx.Args[i].Trim();
                        g.Permissions.RemoveAll(p => string.Equals(p, token, StringComparison.OrdinalIgnoreCase));
                        g.NegatedPermissions.RemoveAll(p => string.Equals(p, token.TrimStart('!'), StringComparison.OrdinalIgnoreCase));
                    }
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Group.Updated", g.Name));
                    return;
                }
            case "parent":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/group parent <group> <parent|none>"));
                        return;
                    }
                    var g = store.FindGroup(ctx.Args[1]);
                    if (g == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[1]));
                        return;
                    }
                    g.Parent = string.Equals(ctx.Args[2], "none", StringComparison.OrdinalIgnoreCase) ? string.Empty : ctx.Args[2];
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Group.Updated", g.Name));
                    return;
                }
            case "listperm":
                {
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/group listperm <group>"));
                        return;
                    }
                    var g = store.FindGroup(ctx.Args[1]);
                    if (g == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[1]));
                        return;
                    }
                    var all = g.Permissions.Concat(g.NegatedPermissions.Select(n => "!" + n));
                    ctx.Sender.ReplyInfo($"{g.Name}: {string.Join(", ", all)}");
                    return;
                }
            case "color":
            case "prefix":
            case "suffix":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", $"/group {sub} <group> <value>"));
                        return;
                    }
                    var g = store.FindGroup(ctx.Args[1]);
                    if (g == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[1]));
                        return;
                    }
                    string val = ctx.Remainder(2);
                    if (sub == "color") g.ChatColor = val;
                    else if (sub == "prefix") g.Prefix = val;
                    else g.Suffix = val;
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Group.Updated", g.Name));
                    return;
                }
            default:
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    private static void AddPermToken(TShockGroup group, string raw)
    {
        string token = raw.Trim();
        if (string.IsNullOrEmpty(token)) return;
        if (token.StartsWith('!'))
        {
            string neg = token[1..];
            if (!group.NegatedPermissions.Contains(neg, StringComparer.OrdinalIgnoreCase))
                group.NegatedPermissions.Add(neg);
        }
        else if (!group.Permissions.Contains(token, StringComparer.OrdinalIgnoreCase))
        {
            group.Permissions.Add(token);
        }
    }

    private static void HandleUser(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var store = ctx.Service.Store;
        string sub = ctx.Args[0].ToLowerInvariant();
        switch (sub)
        {
            case "list":
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Account.List",
                    string.Join(", ", store.Server.Users.Select(u => $"{u.Username}({u.Group})"))));
                return;
            case "add":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/user add <name> <password> [group]"));
                        return;
                    }
                    string name = ctx.Args[1];
                    if (store.FindUser(name) != null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Account.Exists", name));
                        return;
                    }
                    string grp = ctx.Arg(3, "default");
                    var (salt, hash) = TShockStateStore.HashPassword(ctx.Args[2]);
                    store.Server.Users.Add(new TShockUser
                    {
                        Username = name,
                        PasswordSalt = salt,
                        PasswordHash = hash,
                        Group = grp,
                        RegisteredUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    });
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Account.Registered", name));
                    return;
                }
            case "del":
            case "delete":
                {
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/user del <name>"));
                        return;
                    }
                    var u = store.FindUser(ctx.Args[1]);
                    if (u == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Account.NotFound", ctx.Args[1]));
                        return;
                    }
                    store.Server.Users.Remove(u);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Account.Deleted", u.Username));
                    return;
                }
            case "group":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/user group <name> <group>"));
                        return;
                    }
                    var u = store.FindUser(ctx.Args[1]);
                    if (u == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Account.NotFound", ctx.Args[1]));
                        return;
                    }
                    if (store.FindGroup(ctx.Args[2]) == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Group.NotFound", ctx.Args[2]));
                        return;
                    }
                    u.Group = ctx.Args[2];
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Account.GroupChanged", u.Username, u.Group));
                    return;
                }
            case "password":
                {
                    if (ctx.Args.Count < 3)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/user password <name> <newpass>"));
                        return;
                    }
                    var u = store.FindUser(ctx.Args[1]);
                    if (u == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Account.NotFound", ctx.Args[1]));
                        return;
                    }
                    var (salt, hash) = TShockStateStore.HashPassword(ctx.Args[2]);
                    u.PasswordSalt = salt;
                    u.PasswordHash = hash;
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Account.PasswordChanged"));
                    return;
                }
            default:
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    // ── Moderation (/kick, /ban, /tempban, /mute, /unmute, /freeze, /whitelist) ──

    private static void RegisterModerationCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "kick",
            Permission = TShockPermissions.AdminKick,
            Category = "moderation",
            Usage = "/kick <player> [reason]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Kick",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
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
                var target = matches[0];
                string reason = ctx.Args.Count >= 2 ? ctx.Remainder(1) : ctx.Tr("Main.Terraria3D.Command.Mod.DefaultReason");
                ctx.Service.Network?.KickPeer(target.PeerId, reason);
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Mod.Kicked", target.Name, reason), new Color("ff8a8a"));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "ban",
            Permission = TShockPermissions.AdminBan,
            Category = "moderation",
            Usage = "/ban <add|del|list> [target] [reason]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Ban",
            Execute = HandleBan,
            Complete = _ => ["add", "del", "list"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "tempban",
            Permission = TShockPermissions.AdminBan,
            Category = "moderation",
            Usage = "/tempban <target> <duration e.g. 10m|2h|1d> [reason]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.TempBan",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 2)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                if (!TryParseDurationSeconds(ctx.Args[1], out long seconds) || seconds <= 0)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[1]));
                    return;
                }
                string target = ctx.Args[0];
                string reason = ctx.Args.Count >= 3 ? ctx.Remainder(2) : ctx.Tr("Main.Terraria3D.Command.Mod.DefaultReason");
                long expires = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + seconds;
                ctx.Service.Store.Server.Bans.RemoveAll(b => string.Equals(b.Target, target, StringComparison.OrdinalIgnoreCase));
                ctx.Service.Store.Server.Bans.Add(new TShockBanEntry
                {
                    Target = target,
                    Reason = reason,
                    IssuedBy = ctx.Sender.PlayerName,
                    ExpiresUnixSeconds = expires,
                });
                ctx.Service.Store.SaveAll();
                foreach (var p in CommandLookups.FindOnlinePlayers(ctx, target))
                    ctx.Service.Network?.KickPeer(p.PeerId, reason);
                ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Mod.Banned", target, reason), new Color("ff8a8a"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "mute",
            Permission = TShockPermissions.AdminMute,
            Category = "moderation",
            Usage = "/mute <player>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Mute",
            Execute = ctx => SetMute(ctx, true),
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "unmute",
            Permission = TShockPermissions.AdminMute,
            Category = "moderation",
            Usage = "/unmute <player>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Unmute",
            Execute = ctx => SetMute(ctx, false),
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "freeze",
            Permission = TShockPermissions.AdminFreeze,
            Category = "moderation",
            Usage = "/freeze <player>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Freeze",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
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
                var target = matches[0];
                var session = ctx.Service.GetSession(target.PeerId);
                session.Frozen = !session.Frozen;
                if (target.IsLocal && ctx.Service.LocalPlayer != null)
                {
                    if (session.Frozen) ctx.Service.LocalPlayer.Buffs.ApplyBuff("Frozen", 600f);
                    else ctx.Service.LocalPlayer.Buffs.RemoveBuff("Frozen");
                }
                ctx.Sender.Broadcast(ctx.TrFmt(
                    session.Frozen ? "Main.Terraria3D.Command.Mod.Frozen" : "Main.Terraria3D.Command.Mod.Unfrozen",
                    target.Name), new Color("8fdcff"));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });

        registry.Register(new CommandDefinition
        {
            Name = "whitelist",
            Permission = TShockPermissions.AdminWhitelist,
            Category = "moderation",
            Usage = "/whitelist <on|off|add|del|list> [name]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Whitelist",
            Execute = HandleWhitelist,
            Complete = _ => ["on", "off", "add", "del", "list"],
        });
    }

    private static void SetMute(CommandContext ctx, bool muted)
    {
        if (ctx.Args.Count < 1)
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
        var target = matches[0];
        ctx.Service.GetSession(target.PeerId).Muted = muted;
        ctx.Sender.Broadcast(ctx.TrFmt(
            muted ? "Main.Terraria3D.Command.Mod.Muted" : "Main.Terraria3D.Command.Mod.Unmuted",
            target.Name), new Color("ffd54f"));
    }

    private static void HandleBan(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var store = ctx.Service.Store;
        string sub = ctx.Args[0].ToLowerInvariant();
        switch (sub)
        {
            case "list":
                if (store.Server.Bans.Count == 0)
                    ctx.Sender.ReplyInfo(ctx.Tr("Main.Terraria3D.Command.Mod.BanListEmpty"));
                else
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Mod.BanList",
                        string.Join(", ", store.Server.Bans.Select(b => b.Target))));
                return;
            case "del":
            case "delete":
                {
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/ban del <target>"));
                        return;
                    }
                    int removed = store.Server.Bans.RemoveAll(b =>
                        string.Equals(b.Target, ctx.Args[1], StringComparison.OrdinalIgnoreCase));
                    store.SaveAll();
                    if (removed > 0)
                        ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Mod.Unbanned", ctx.Args[1]));
                    else
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.PlayerNotFound", ctx.Args[1]));
                    return;
                }
            case "add":
            default:
                {
                    int targetIndex = sub == "add" ? 1 : 0;
                    if (ctx.Args.Count <= targetIndex)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                        return;
                    }
                    string target = ctx.Args[targetIndex];
                    string reason = ctx.Args.Count > targetIndex + 1
                        ? ctx.Remainder(targetIndex + 1)
                        : ctx.Tr("Main.Terraria3D.Command.Mod.DefaultReason");
                    store.Server.Bans.RemoveAll(b => string.Equals(b.Target, target, StringComparison.OrdinalIgnoreCase));
                    store.Server.Bans.Add(new TShockBanEntry
                    {
                        Target = target,
                        Reason = reason,
                        IssuedBy = ctx.Sender.PlayerName,
                    });
                    store.SaveAll();
                    foreach (var p in CommandLookups.FindOnlinePlayers(ctx, target))
                        ctx.Service.Network?.KickPeer(p.PeerId, reason);
                    ctx.Sender.Broadcast(ctx.TrFmt("Main.Terraria3D.Command.Mod.Banned", target, reason), new Color("ff8a8a"));
                    return;
                }
        }
    }

    private static void HandleWhitelist(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var server = ctx.Service.Store.Server;
        string sub = ctx.Args[0].ToLowerInvariant();
        switch (sub)
        {
            case "on":
                server.WhitelistEnabled = true;
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Mod.WhitelistOn"));
                return;
            case "off":
                server.WhitelistEnabled = false;
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Mod.WhitelistOff"));
                return;
            case "add":
                if (ctx.Args.Count < 2) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/whitelist add <name>")); return; }
                if (!server.Whitelist.Contains(ctx.Args[1], StringComparer.OrdinalIgnoreCase))
                    server.Whitelist.Add(ctx.Args[1]);
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Mod.WhitelistAdded", ctx.Args[1]));
                return;
            case "del":
            case "delete":
                if (ctx.Args.Count < 2) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/whitelist del <name>")); return; }
                server.Whitelist.RemoveAll(w => string.Equals(w, ctx.Args[1], StringComparison.OrdinalIgnoreCase));
                ctx.Service.Store.SaveAll();
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Mod.WhitelistRemoved", ctx.Args[1]));
                return;
            case "list":
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Mod.WhitelistList",
                    string.Join(", ", server.Whitelist)));
                return;
            default:
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    // ── 3D AABB Region Protection (/region) ──────────────────────────────

    private static void RegisterRegionCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "region",
            Permission = TShockPermissions.AdminRegion,
            Category = "region",
            Usage = "/region <set 1|set 2|define|delete|protect|allow|remove|allowg|removeg|list|info|z|resize> ...",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Region",
            Execute = HandleRegion,
            Complete = _ => ["set", "define", "delete", "protect", "allow", "remove", "allowg", "removeg", "list", "info", "z", "resize"],
        });
    }

    private static Vector3I GetSenderVoxel(CommandContext ctx)
    {
        var player = ctx.Sender.Player ?? ctx.Service.LocalPlayer;
        if (player == null) return Vector3I.Zero;
        return ctx.Service.MainScene?.Terrain != null
            ? (Vector3I)ctx.Service.MainScene.Terrain.ToLocal(player.GlobalPosition).Floor()
            : new Vector3I(
                Mathf.FloorToInt(player.GlobalPosition.X * 2f),
                Mathf.FloorToInt(player.GlobalPosition.Y * 2f),
                Mathf.FloorToInt(player.GlobalPosition.Z * 2f));
    }

    private static void HandleRegion(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var store = ctx.Service.Store;
        var session = ctx.Service.GetSession(ctx.Sender.PeerId);
        string sub = ctx.Args[0].ToLowerInvariant();
        switch (sub)
        {
            case "set":
                {
                    if (ctx.Args.Count < 2 || (ctx.Args[1] != "1" && ctx.Args[1] != "2"))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region set <1|2> [x y z]"));
                        return;
                    }
                    Vector3I pt = GetSenderVoxel(ctx);
                    if (ctx.Args.Count >= 5 &&
                        int.TryParse(ctx.Args[2], out int rx) &&
                        int.TryParse(ctx.Args[3], out int ry) &&
                        int.TryParse(ctx.Args[4], out int rz))
                    {
                        pt = new Vector3I(rx, ry, rz);
                    }
                    if (ctx.Args[1] == "1") session.RegionPoint1 = pt;
                    else session.RegionPoint2 = pt;
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.PointSet", ctx.Args[1], pt.X, pt.Y, pt.Z));
                    return;
                }
            case "define":
                {
                    if (ctx.Args.Count < 2)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region define <name>"));
                        return;
                    }
                    if (!session.RegionPoint1.HasValue || !session.RegionPoint2.HasValue)
                    {
                        ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.Region.NeedPoints"));
                        return;
                    }
                    string name = ctx.Args[1];
                    if (store.FindRegion(name) != null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.Exists", name));
                        return;
                    }
                    var p1 = session.RegionPoint1.Value;
                    var p2 = session.RegionPoint2.Value;
                    store.World.Regions.Add(new TShockRegion3D
                    {
                        Name = name,
                        MinX = Math.Min(p1.X, p2.X),
                        MinY = Math.Min(p1.Y, p2.Y),
                        MinZ = Math.Min(p1.Z, p2.Z),
                        MaxX = Math.Max(p1.X, p2.X),
                        MaxY = Math.Max(p1.Y, p2.Y),
                        MaxZ = Math.Max(p1.Z, p2.Z),
                        Protected = true,
                        Owner = ctx.Sender.PlayerName,
                    });
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Defined", name));
                    return;
                }
            case "delete":
            case "del":
                {
                    if (ctx.Args.Count < 2) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region delete <name>")); return; }
                    var r = store.FindRegion(ctx.Args[1]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[1])); return; }
                    store.World.Regions.Remove(r);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Deleted", r.Name));
                    return;
                }
            case "protect":
                {
                    if (ctx.Args.Count < 3 || !bool.TryParse(ctx.Args[2], out bool prot))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region protect <name> <true|false>"));
                        return;
                    }
                    var r = store.FindRegion(ctx.Args[1]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[1])); return; }
                    r.Protected = prot;
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "allow":
                {
                    if (ctx.Args.Count < 3) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region allow <player> <region>")); return; }
                    var r = store.FindRegion(ctx.Args[2]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[2])); return; }
                    if (!r.AllowedUsers.Contains(ctx.Args[1], StringComparer.OrdinalIgnoreCase))
                        r.AllowedUsers.Add(ctx.Args[1]);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "remove":
                {
                    if (ctx.Args.Count < 3) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region remove <player> <region>")); return; }
                    var r = store.FindRegion(ctx.Args[2]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[2])); return; }
                    r.AllowedUsers.RemoveAll(u => string.Equals(u, ctx.Args[1], StringComparison.OrdinalIgnoreCase));
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "allowg":
                {
                    if (ctx.Args.Count < 3) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region allowg <group> <region>")); return; }
                    var r = store.FindRegion(ctx.Args[2]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[2])); return; }
                    if (!r.AllowedGroups.Contains(ctx.Args[1], StringComparer.OrdinalIgnoreCase))
                        r.AllowedGroups.Add(ctx.Args[1]);
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "removeg":
                {
                    if (ctx.Args.Count < 3) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region removeg <group> <region>")); return; }
                    var r = store.FindRegion(ctx.Args[2]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[2])); return; }
                    r.AllowedGroups.RemoveAll(g => string.Equals(g, ctx.Args[1], StringComparison.OrdinalIgnoreCase));
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "z":
                {
                    if (ctx.Args.Count < 3 || !int.TryParse(ctx.Args[2], out int zOrder))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region z <name> <priority>"));
                        return;
                    }
                    var r = store.FindRegion(ctx.Args[1]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[1])); return; }
                    r.ZOrder = zOrder;
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "resize":
                {
                    if (ctx.Args.Count < 4 || !int.TryParse(ctx.Args[3], out int delta))
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region resize <name> <x+|x-|y+|y-|z+|z-> <amount>"));
                        return;
                    }
                    var r = store.FindRegion(ctx.Args[1]);
                    if (r == null) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Args[1])); return; }
                    switch (ctx.Args[2].ToLowerInvariant())
                    {
                        case "x+": case "e": case "east": case "r": case "right": r.MaxX += delta; break;
                        case "x-": case "w": case "west": case "l": case "left": r.MinX -= delta; break;
                        case "y+": case "u": case "up": r.MaxY += delta; break;
                        case "y-": case "d": case "down": r.MinY -= delta; break;
                        case "z+": case "s": case "south": r.MaxZ += delta; break;
                        case "z-": case "n": case "north": r.MinZ -= delta; break;
                        default:
                            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/region resize <name> <x+|x-|y+|y-|z+|z-> <amount>"));
                            return;
                    }
                    store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Region.Updated", r.Name));
                    return;
                }
            case "list":
                if (store.World.Regions.Count == 0)
                    ctx.Sender.ReplyInfo(ctx.Tr("Main.Terraria3D.Command.Region.Empty"));
                else
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Region.List",
                        string.Join(", ", store.World.Regions.Select(r => r.Name))));
                return;
            case "info":
                {
                    var r = ctx.Args.Count >= 2 ? store.FindRegion(ctx.Args[1]) : null;
                    if (r == null)
                    {
                        var here = GetSenderVoxel(ctx);
                        r = store.World.Regions.FirstOrDefault(reg => reg.Contains(here));
                    }
                    if (r == null)
                    {
                        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Region.NotFound", ctx.Arg(1, "here")));
                        return;
                    }
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Region.Info",
                        r.Name, r.MinX, r.MinY, r.MinZ, r.MaxX, r.MaxY, r.MaxZ, r.Protected, r.ZOrder));
                    return;
                }
            default:
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    // ── Item/Tile/Proj Bans & Server Ops ─────────────────────────────────

    private static void RegisterBanAndServerCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "itemban",
            Permission = TShockPermissions.AdminItemBan,
            Category = "admin",
            Usage = "/itemban <add|del|list> [item]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.ItemBan",
            Execute = ctx => HandleListBan(ctx, ctx.Service.Store.Server.ItemBans, "itemban"),
            Complete = _ => ["add", "del", "list"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "tileban",
            Permission = TShockPermissions.AdminTileBan,
            Category = "admin",
            Usage = "/tileban <add|del|list> [block]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.TileBan",
            Execute = ctx => HandleListBan(ctx, ctx.Service.Store.Server.TileBans, "tileban"),
            Complete = _ => ["add", "del", "list"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "projban",
            Permission = TShockPermissions.AdminProjBan,
            Category = "admin",
            Usage = "/projban <add|del|list> [projectile]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.ProjBan",
            Execute = ctx => HandleListBan(ctx, ctx.Service.Store.Server.ProjBans, "projban"),
            Complete = _ => ["add", "del", "list"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "reload",
            Permission = TShockPermissions.AdminReload,
            Category = "admin",
            Usage = "/reload",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Reload",
            Execute = ctx =>
            {
                ctx.Service.Store.LoadForWorld(ctx.Service.MainScene?.WorldName);
                ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.Server.Reloaded"));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "serverinfo",
            Permission = TShockPermissions.AdminInfo,
            Category = "admin",
            Usage = "/serverinfo",
            DescriptionKey = "Main.Terraria3D.Command.Desc.ServerInfo",
            Execute = ctx =>
            {
                var players = CommandLookups.GetOnlinePlayers(ctx);
                var store = ctx.Service.Store;
                ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Server.Info",
                    players.Count,
                    ctx.Service.Registry.All.Count,
                    store.Server.Groups.Count,
                    store.World.Warps.Count,
                    store.World.Regions.Count));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "off",
            Aliases = ["exit", "stop"],
            Permission = TShockPermissions.AdminShutdown,
            Category = "admin",
            Usage = "/off",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Off",
            Execute = ctx =>
            {
                ctx.Service.MainScene?.SaveAllState();
                ctx.Service.Store.SaveAll();
                ctx.Sender.Broadcast(ctx.Tr("Main.Terraria3D.Command.Server.ShuttingDown"), new Color("ff8a8a"));
                if (ctx.Service.Network != null && ctx.Service.Network.SessionActive)
                    ctx.Service.Network.Disconnect();
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "annoy",
            Permission = TShockPermissions.AdminAnnoy,
            Category = "admin",
            Usage = "/annoy <player> [message]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Annoy",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 1)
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
                string msg = ctx.Args.Count >= 2 ? ctx.Remainder(1) : "!";
                var target = matches[0];
                if (target.PeerId != ctx.Sender.PeerId)
                    ctx.Service.Network?.SendChatMessageToPeer(target.PeerId, msg, new Color("ff9be6"));
                else
                    ctx.Sender.Reply(msg, new Color("ff9be6"));
                ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Server.Annoyed", target.Name));
            },
            Complete = ctx => CommandLookups.GetOnlinePlayers(ctx).Select(p => p.Name),
        });
    }

    private static void HandleListBan(CommandContext ctx, List<string> targetList, string kind)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        string sub = ctx.Args[0].ToLowerInvariant();
        switch (sub)
        {
            case "list":
                ctx.Sender.ReplyInfo($"{kind}: {(targetList.Count == 0 ? "-" : string.Join(", ", targetList))}");
                return;
            case "add":
                {
                    if (ctx.Args.Count < 2) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", $"/{kind} add <name>")); return; }
                    string id = ctx.Args[1];
                    if (kind == "itemban")
                    {
                        var found = CommandLookups.FindItems(id);
                        if (found.Count == 1) id = found[0];
                    }
                    if (!targetList.Contains(id, StringComparer.OrdinalIgnoreCase))
                        targetList.Add(id);
                    ctx.Service.Store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Server.BanAdded", kind, id));
                    return;
                }
            case "del":
            case "delete":
                {
                    if (ctx.Args.Count < 2) { ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", $"/{kind} del <name>")); return; }
                    string id = ctx.Args[1];
                    if (kind == "itemban")
                    {
                        var found = CommandLookups.FindItems(id);
                        if (found.Count == 1) id = found[0];
                    }
                    targetList.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
                    ctx.Service.Store.SaveAll();
                    ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.Server.BanRemoved", kind, id));
                    return;
                }
            default:
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    private static bool TryParseDurationSeconds(string raw, out long seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string s = raw.Trim().ToLowerInvariant();
        if (long.TryParse(s, out long bare)) { seconds = bare; return true; }
        char unit = s[^1];
        if (!long.TryParse(s[..^1], out long value) || value <= 0) return false;
        seconds = unit switch
        {
            's' => value,
            'm' => value * 60,
            'h' => value * 3600,
            'd' => value * 86400,
            _ => 0,
        };
        return seconds > 0;
    }
}
