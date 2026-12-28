using System;
using System.Collections.Generic;

namespace Terraria3D.commands;

/// <summary>
/// TShock-compatible permission node identifiers documented at
/// <c>tshock.readme.io/docs/permissions</c>.
/// </summary>
public static class TShockPermissions
{
    public const string Wildcard = "*";
    public const string CanChat = "tshock.canchat";
    public const string Who = "tshock.who";
    public const string Whisper = "tshock.whisper";
    public const string Nick = "tshock.nick";

    // Accounts
    public const string AccountRegister = "tshock.account.register";
    public const string AccountLogin = "tshock.account.login";
    public const string AccountChangePassword = "tshock.account.changepassword";
    public const string AdminUser = "tshock.admin.user";
    public const string AdminGroup = "tshock.admin.group";

    // Items
    public const string ItemSpawn = "tshock.item.spawn";
    public const string ItemGive = "tshock.item.give";
    public const string ItemUseBanned = "tshock.item.usebanned";

    // Buffs
    public const string BuffSelf = "tshock.buff.self";
    public const string BuffOther = "tshock.buff.other";

    // Teleportation & Warps
    public const string TpSelf = "tshock.tp.self";
    public const string TpOthers = "tshock.tp.others";
    public const string TpNpc = "tshock.tp.npc";
    public const string TpPos = "tshock.tp.pos";
    public const string TpSpawn = "tshock.tp.spawn";
    public const string TpHome = "tshock.tp.home";
    public const string TpWarp = "tshock.tp.warp";
    public const string TpOverride = "tshock.tp.override";

    // Player utilities
    public const string Heal = "tshock.admin.heal";
    public const string Godmode = "tshock.admin.godmode";
    public const string Kill = "tshock.admin.kill";
    public const string Slap = "tshock.admin.slap";
    public const string Clear = "tshock.admin.clear";

    // World & Environment
    public const string WorldModify = "tshock.world.modify";
    public const string WorldTimeSet = "tshock.world.time.set";
    public const string WorldBloodMoon = "tshock.world.time.bloodmoon";
    public const string WorldEclipse = "tshock.world.time.eclipse";
    public const string WorldFullMoon = "tshock.world.time.fullmoon";
    public const string WorldDropMeteor = "tshock.world.time.dropmeteor";
    public const string WorldRain = "tshock.world.rain";
    public const string WorldWind = "tshock.world.wind";
    public const string WorldSandstorm = "tshock.world.sandstorm";
    public const string WorldSlimeRain = "tshock.world.slimerain";
    public const string WorldSetSpawn = "tshock.world.setspawn";
    public const string WorldSettleLiquids = "tshock.world.settleliquids";
    public const string WorldSetXmas = "tshock.world.setxmas";
    public const string WorldSetHalloween = "tshock.world.sethalloween";
    public const string WorldToggleExpert = "tshock.world.toggleexpert";
    public const string WorldHardmode = "tshock.world.hardmode";
    public const string WorldSave = "tshock.world.save";
    public const string WorldGrow = "tshock.world.grow";

    // NPCs & Bosses
    public const string NpcSpawnBoss = "tshock.npc.spawnboss";
    public const string NpcSpawnMob = "tshock.npc.spawnmob";
    public const string NpcStartInvasion = "tshock.npc.startinvasion";
    public const string NpcMaxSpawns = "tshock.npc.maxspawns";
    public const string NpcSpawnRate = "tshock.npc.spawnrate";
    public const string NpcRename = "tshock.npc.renamenpc";
    public const string NpcButcher = "tshock.npc.butcher";

    // Admin, Moderation, Regions & Bans
    public const string AdminBroadcast = "tshock.admin.broadcast";
    public const string AdminWarp = "tshock.admin.warp";
    public const string AdminRegion = "tshock.admin.region";
    public const string AdminKick = "tshock.admin.kick";
    public const string AdminBan = "tshock.admin.ban";
    public const string AdminMute = "tshock.admin.mute";
    public const string AdminFreeze = "tshock.admin.freeze";
    public const string AdminWhitelist = "tshock.admin.whitelist";
    public const string AdminItemBan = "tshock.admin.itemban";
    public const string AdminTileBan = "tshock.admin.tileban";
    public const string AdminProjBan = "tshock.admin.projban";
    public const string AdminReload = "tshock.admin.reload";
    public const string AdminShutdown = "tshock.admin.shutdown";
    public const string AdminAnnoy = "tshock.admin.annoy";
    public const string AdminInfo = "tshock.admin.info";

    /// <summary>Checks whether a permission node matches a granted pattern (supports <c>*</c> and prefix wildcards like <c>tshock.item.*</c>).</summary>
    public static bool Matches(string pattern, string required)
    {
        if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(required))
            return false;
        if (pattern == Wildcard)
            return true;
        if (pattern.EndsWith(".*", StringComparison.Ordinal))
        {
            string prefix = pattern[..^1]; // includes trailing '.'
            return required.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
        return string.Equals(pattern, required, StringComparison.OrdinalIgnoreCase);
    }

    public static List<TShockGroup> CreateDefaultGroups() =>
    [
        new TShockGroup
        {
            Name = "default",
            Parent = string.Empty,
            ChatColor = "ffffff",
            Permissions =
            [
                CanChat, Who, Whisper, AccountRegister, AccountLogin, AccountChangePassword,
                WorldModify, TpSpawn, TpHome, TpWarp
            ],
        },
        new TShockGroup
        {
            Name = "vip",
            Parent = "default",
            ChatColor = "80d8ff",
            Prefix = "[VIP] ",
            Permissions = [TpSelf, BuffSelf, Nick],
        },
        new TShockGroup
        {
            Name = "admin",
            Parent = "vip",
            ChatColor = "ffd54f",
            Prefix = "[Admin] ",
            Permissions =
            [
                "tshock.item.*", "tshock.buff.*", "tshock.tp.*", "tshock.world.*", "tshock.npc.*",
                Heal, Godmode, Kill, Slap, Clear, AdminBroadcast, AdminWarp, AdminRegion,
                AdminKick, AdminBan, AdminMute, AdminFreeze, AdminWhitelist, AdminItemBan,
                AdminTileBan, AdminProjBan, AdminReload, AdminAnnoy, AdminInfo
            ],
        },
        new TShockGroup
        {
            Name = "superadmin",
            Parent = "admin",
            ChatColor = "ff8a80",
            Prefix = "[SuperAdmin] ",
            Permissions = [Wildcard],
        },
    ];
}
