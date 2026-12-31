using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Godot;
using Terraria3D.entities.npcs;

namespace Terraria3D;

/// <summary>
/// Vanilla Terraria 1.4.6.2 chat colours (<c>Terraria.Chat.ChatColors</c>) and helpers for
/// emitting the exact localized <c>ChatHelper.BroadcastChatMessage</c> / <c>Main.NewText</c>
/// lines into the unified chat/status monitor.
/// </summary>
public static class VanillaChat
{
    public static readonly Color BossOrEvent = Color.Color8(175, 75, 255);
    public static readonly Color World = Color.Color8(50, 255, 130);
    public static readonly Color NpcTravel = Color.Color8(50, 125, 255);
    public static readonly Color ServerMessage = Color.Color8(255, 240, 20);
    public static readonly Color Death = Color.Color8(255, 25, 25);
    public static readonly Color PlayerDeath = Color.Color8(225, 25, 25);
    public static readonly Color Command = Color.Color8(250, 250, 0);
    public static readonly Color Error = Color.Color8(250, 0, 0);
    public static readonly Color Dd2NewWave = Color.Color8(175, 55, 255);
    public static readonly Color InvasionFailure = Color.Color8(255, 0, 0);
    public static readonly Color SkeletronTaunt = Color.Color8(255, 0, 0);
    /// <summary>XNA <c>Color.Pink</c> used by vanilla Announcement Box (Wiring.cs tile 425).</summary>
    public static readonly Color AnnouncementPink = Color.Color8(255, 175, 255);
    public static readonly Color Party = Color.Color8(255, 0, 160);

    private static readonly Regex InlineReference = new(@"\{\$([A-Za-z0-9_.]+)\}", RegexOptions.Compiled);
    private static readonly string[] ReferencePrefixes =
    [
        "NPCs.", "Items.", "Projectiles.", "Main.", "Game.", "Town.", "Legacy.",
    ];

    /// <summary>Resolve one vanilla localization key (including <c>{$Section.Key}</c> references).</summary>
    public static string Text(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        string translated = TranslationServer.Translate(key).ToString();
        if (string.IsNullOrEmpty(translated) || translated == key)
            return ResolveReference(key, 0) ?? key;
        return ResolveInlineReferences(translated, 0);
    }

    /// <summary>Resolve a vanilla <c>{0}</c>-style composite format string.</summary>
    public static string Format(string key, params object?[] args)
    {
        string template = Text(key);
        if (args == null || args.Length == 0) return template;
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    private static string ResolveInlineReferences(string value, int depth)
    {
        if (depth > 6 || string.IsNullOrEmpty(value) || !value.Contains("{$", StringComparison.Ordinal))
            return value;
        return InlineReference.Replace(value, match =>
            ResolveReference(match.Groups[1].Value, depth + 1) ?? match.Value);
    }

    private static string? ResolveReference(string rawKey, int depth)
    {
        if (depth > 6 || string.IsNullOrEmpty(rawKey)) return null;
        string key = rawKey;
        string translated = TranslationServer.Translate(key).ToString();
        if (string.IsNullOrEmpty(translated) || translated == key)
        {
            bool found = false;
            foreach (string prefix in ReferencePrefixes)
            {
                string candidate = prefix + rawKey;
                translated = TranslationServer.Translate(candidate).ToString();
                if (!string.IsNullOrEmpty(translated) && translated != candidate)
                {
                    key = candidate;
                    found = true;
                    break;
                }
            }
            if (!found) return null;
        }
        return ResolveInlineReferences(translated, depth + 1);
    }

    public static void Push(Main? main, string text, Color color)
    {
        if (main == null || string.IsNullOrWhiteSpace(text)) return;
        // Host-authoritative sessions relay the same localized vanilla line to every client.
        if (main.Network is { IsHosting: true, SessionActive: true } net)
        {
            net.BroadcastChatMessage(text, color);
            return;
        }
        main.MainGameUi?.AddChatMessage(text, color);
    }

    public static void SayWorld(Main? main, string key, params object?[] args) =>
        Push(main, Format(key, args), World);

    public static void SayBossOrEvent(Main? main, string key, params object?[] args) =>
        Push(main, Format(key, args), BossOrEvent);

    public static void SayNpcTravel(Main? main, string key, params object?[] args) =>
        Push(main, Format(key, args), NpcTravel);

    public static void SayServerMessage(Main? main, string key, params object?[] args) =>
        Push(main, Format(key, args), ServerMessage);

    /// <summary>
    /// Local-only vanilla <c>Main.NewText</c> / <c>ChatHelper.DisplayMessage(..., 255)</c> path:
    /// shows the line only on the local machine instead of relaying it to every client.
    /// </summary>
    public static void PushLocal(Main? main, string text, Color color)
    {
        if (main == null || string.IsNullOrWhiteSpace(text)) return;
        main.MainGameUi?.AddChatMessage(text, color);
    }

    public static void SayServerMessageLocal(Main? main, string key, params object?[] args) =>
        PushLocal(main, Format(key, args), ServerMessage);

    public static void SayDd2NewWave(Main? main, string key, params object?[] args) =>
        Push(main, Format(key, args), Dd2NewWave);

    public static void SayParty(Main? main, string key, params object?[] args) =>
        Push(main, Format(key, args), Party);

    /// <summary>Vanilla Announcement Box chat broadcast (Main.NewTextMultiline pink).</summary>
    public static void SayAnnouncementBox(Main? main, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Push(main, text, AnnouncementPink);
    }

    /// <summary>Vanilla Red Hat Skeletron taunt lines (NPC.cs 18798 / 65043, color 255,0,0).</summary>
    public static void SaySkeletronTaunt(Main? main, int tauntNumber)
    {
        if (tauntNumber < 1 || tauntNumber > 5) return;
        Push(main, Text($"Game.SkeletronText.Taunt{tauntNumber}"), SkeletronTaunt);
    }

    /// <summary>
    /// Vanilla <c>NetMessage.greetPlayer</c> lines sent to the joining player in
    /// ChatColors.ServerMessage: the configured MOTD verbatim when non-empty, otherwise
    /// "Welcome to {world}!", followed by <c>Game.JoinGreeting</c> with all active player names.
    /// </summary>
    public static string[] GreetPlayerLines(string worldName, string motd, IEnumerable<string>? activePlayerNames = null)
    {
        string first = !string.IsNullOrEmpty(motd)
            ? motd
            : $"{Text("Legacy.LegacyMultiplayer.18")} {worldName ?? string.Empty}!";
        var names = new List<string>();
        if (activePlayerNames != null)
        {
            foreach (string n in activePlayerNames)
                if (!string.IsNullOrWhiteSpace(n)) names.Add(n);
        }
        string greeting = Format("Main.Game.JoinGreeting", string.Join(", ", names));
        return [first, greeting];
    }

    /// <summary>Vanilla MessageBuffer packet 30 PvP toggle line key (LegacyMultiplayer.11/12).</summary>
    public static string PvpStateChangeKey(bool enabled) =>
        enabled ? "Legacy.LegacyMultiplayer.11" : "Legacy.LegacyMultiplayer.12";

    /// <summary>Vanilla MessageBuffer packet 157 team change line key (LegacyMultiplayer.13..17/22).</summary>
    public static string TeamChangeKey(int team) => team switch
    {
        1 => "Legacy.LegacyMultiplayer.14",
        2 => "Legacy.LegacyMultiplayer.15",
        3 => "Legacy.LegacyMultiplayer.16",
        4 => "Legacy.LegacyMultiplayer.17",
        5 => "Legacy.LegacyMultiplayer.22",
        _ => "Legacy.LegacyMultiplayer.13",
    };

    public static void SayPlayerDeath(Main? main, string playerName) =>
        SayPlayerDeath(main, playerName, "Main.DeathText.Slain");

    /// <summary>Broadcast a specific vanilla <c>Main.DeathText.*</c> line in vanilla death red.</summary>
    public static void SayPlayerDeath(Main? main, string playerName, string deathTextKey)
    {
        if (string.IsNullOrWhiteSpace(playerName))
            playerName = Text("Main.Terraria3D.MP.DefaultPlayer");
        Push(main, Format(deathTextKey, playerName), PlayerDeath);
    }

    /// <summary>Broadcast an already-formatted vanilla death message (DeathSource.* included).</summary>
    public static void SayPlayerDeathText(Main? main, string deathText)
    {
        if (string.IsNullOrWhiteSpace(deathText)) return;
        Push(main, deathText, PlayerDeath);
    }

    /// <summary>Vanilla <c>NPC.GetFullNetName()</c>: <c>Game.NPCTitle</c> ({given} the {type}).</summary>
    public static string NpcFullName(Npc npc)
    {
        string typeName = NpcTypeName(npc.TypeId);
        return string.IsNullOrWhiteSpace(npc.GivenName)
            ? typeName
            : Format("Main.Game.NPCTitle", npc.GivenName, typeName);
    }

    public static string NpcFullName(string typeId, string? givenName = null)
    {
        string typeName = NpcTypeName(typeId);
        return string.IsNullOrWhiteSpace(givenName)
            ? typeName
            : Format("Main.Game.NPCTitle", givenName, typeName);
    }

    /// <summary>Localized vanilla NPC name for a project entity TypeId.</summary>
    public static string NpcTypeName(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return string.Empty;
        string? key = typeId switch
        {
            "EyeOfCthulhu" => "NPCs.NPCName.EyeofCthulhu",
            "EaterOfWorlds" => "NPCs.NPCName.EaterofWorldsHead",
            "Skeletron" => "NPCs.NPCName.SkeletronHead",
            "BrainOfCthulhu" => "NPCs.NPCName.BrainofCthulhu",
            "LunaticCultist" => "NPCs.NPCName.CultistBoss",
            "EmpressOfLight" => "NPCs.NPCName.HallowBoss",
            "QueenSlime" => "NPCs.NPCName.QueenSlimeBoss",
            "WallOfFlesh" => "NPCs.NPCName.WallofFlesh",
            "MoonLord" => "NPCs.NPCName.MoonLordHead",
            "DungeonGuardian" => "NPCs.NPCName.DungeonGuardian",
            "DarkMage" => "NPCs.NPCName.DD2DarkMageT1",
            "DarkMageT3" => "NPCs.NPCName.DD2DarkMageT3",
            "Ogre" => "NPCs.NPCName.DD2OgreT2",
            "OgreT3" => "NPCs.NPCName.DD2OgreT3",
            "Betsy" => "NPCs.NPCName.DD2Betsy",
            "TravellingMerchant" => "NPCs.NPCName.TravellingMerchant",
            "BestiaryGirl" => "NPCs.NPCName.BestiaryGirl",
            "Tavernkeep" => "NPCs.NPCName.DD2Bartender",
            "EaterOfSouls" => "NPCs.NPCName.EaterofSouls",
            "WallOfFleshEye" => "NPCs.NPCName.WallofFleshEye",
            "EtherianWyvern" => "NPCs.NPCName.DD2WyvernT3",
            "CultistClone" => "NPCs.NPCName.CultistBossClone",
            "CultistDragon" => "NPCs.NPCName.CultistDragonHead",
            "MoonLordTrueEye" => "NPCs.NPCName.MoonLordFreeEye",
            "PlanteraHook" => "NPCs.NPCName.PlanterasHook",
            "PlanteraTentacle" => "NPCs.NPCName.PlanterasTentacle",
            "SolarCrawltipede" => "NPCs.NPCName.SolarCrawltipedeHead",
            "SolarDrakanian" => "NPCs.NPCName.SolarSpearman",
            "Vortexian" => "NPCs.NPCName.VortexSoldier",
            "NebulaPredictor" => "NPCs.NPCName.NebulaSoldier",
            "StardustFlowInvader" => "NPCs.NPCName.StardustJellyfishBig",
            "StardustTwinklePopper" => "NPCs.NPCName.StardustSpiderBig",
            "StardustTwinkle" => "NPCs.NPCName.StardustSpiderSmall",
            "StardustStargazer" => "NPCs.NPCName.StardustSoldier",
            "StardustMilkywayWeaver" => "NPCs.NPCName.StardustWormHead",
            _ => null,
        };
        if (key == null)
        {
            if (TryParseEntityNetId(typeId, out int netId))
                return NpcName(netId);
            string candidate = "NPCs.NPCName." + typeId;
            string translated = TranslationServer.Translate(candidate).ToString();
            if (!string.IsNullOrEmpty(translated) && translated != candidate)
                return ResolveInlineReferences(translated, 0);
            return typeId;
        }
        return Text(key);
    }

    private static bool TryParseEntityNetId(string typeId, out int netId)
    {
        netId = 0;
        foreach (string prefix in ProjectNumericNpcPrefixes)
        {
            if (typeId.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(typeId.AsSpan(prefix.Length), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int parsed))
            {
                netId = parsed;
                return true;
            }
        }
        return false;
    }

    private static readonly string[] ProjectNumericNpcPrefixes =
        ["Dd2Enemy_", "MartianEnemy_", "MoonEnemy_"];

    /// <summary>Localized vanilla projectile name from <c>Projectiles.ProjectileName.*</c>.</summary>
    public static string ProjectileNameFromId(int projectileId)
    {
        if (!VanillaProjectileNameKeys.TryGet(projectileId, out string suffix)) return string.Empty;
        string key = "Projectiles.ProjectileName." + suffix;
        string translated = TranslationServer.Translate(key).ToString();
        // Vanilla Language.GetText returns a LocalizedText whose Value is the raw key
        // when no translation exists (HallowBossDeathAurora 874 is such a key).
        return string.IsNullOrEmpty(translated) || translated == key ? key : ResolveInlineReferences(translated, 0);
    }

    public static string ProjectileNameFromSprite(string? spriteName)
    {
        if (string.IsNullOrWhiteSpace(spriteName)) return string.Empty;
        if (spriteName.StartsWith("Projectile_", StringComparison.Ordinal) &&
            int.TryParse(spriteName.AsSpan("Projectile_".Length), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int projectileId))
            return ProjectileNameFromId(projectileId);
        return ProjectileNameFromKeyOrSuffix(spriteName);
    }

    public static string ProjectileNameFromKeyOrSuffix(string? keyOrSuffix)
    {
        if (string.IsNullOrWhiteSpace(keyOrSuffix)) return string.Empty;
        string key = keyOrSuffix.StartsWith("Projectiles.", StringComparison.Ordinal)
            ? keyOrSuffix
            : "Projectiles.ProjectileName." + keyOrSuffix;
        string translated = TranslationServer.Translate(key).ToString();
        if (string.IsNullOrEmpty(translated) || translated == key) return key;
        return ResolveInlineReferences(translated, 0);
    }

    /// <summary>Localized NPC name for a vanilla NPC net ID (used by wave roster announcements).</summary>
    public static string NpcName(int netId)
    {
        string? key = netId switch
        {
            305 or 306 or 307 or 308 or 309 or 310 or 311 or 312 or 313 or 314 => "NPCs.NPCName.Scarecrow1",
            315 => "NPCs.NPCName.HeadlessHorseman",
            325 => "NPCs.NPCName.MourningWood",
            326 => "NPCs.NPCName.Splinterling",
            327 => "NPCs.NPCName.Pumpking",
            329 => "NPCs.NPCName.Hellhound",
            330 => "NPCs.NPCName.Poltergeist",
            338 => "NPCs.NPCName.ZombieElf",
            342 => "NPCs.NPCName.GingerbreadMan",
            343 => "NPCs.NPCName.Yeti",
            344 => "NPCs.NPCName.Everscream",
            345 => "NPCs.NPCName.IceQueen",
            346 => "NPCs.NPCName.SantaNK1",
            347 => "NPCs.NPCName.ElfCopter",
            348 => "NPCs.NPCName.Nutcracker",
            350 => "NPCs.NPCName.ElfArcher",
            351 => "NPCs.NPCName.Krampus",
            352 => "NPCs.NPCName.Flocko",
            551 => "NPCs.NPCName.DD2Betsy",
            552 => "NPCs.NPCName.DD2GoblinT1",
            553 => "NPCs.NPCName.DD2GoblinT2",
            554 => "NPCs.NPCName.DD2GoblinT3",
            555 => "NPCs.NPCName.DD2GoblinBomberT1",
            556 => "NPCs.NPCName.DD2GoblinBomberT2",
            557 => "NPCs.NPCName.DD2GoblinBomberT3",
            558 => "NPCs.NPCName.DD2WyvernT1",
            559 => "NPCs.NPCName.DD2WyvernT2",
            560 => "NPCs.NPCName.DD2WyvernT3",
            561 => "NPCs.NPCName.DD2JavelinstT1",
            562 => "NPCs.NPCName.DD2JavelinstT2",
            563 => "NPCs.NPCName.DD2JavelinstT3",
            564 => "NPCs.NPCName.DD2DarkMageT1",
            565 => "NPCs.NPCName.DD2DarkMageT3",
            568 => "NPCs.NPCName.DD2WitherBeastT2",
            569 => "NPCs.NPCName.DD2WitherBeastT3",
            570 => "NPCs.NPCName.DD2DrakinT2",
            571 => "NPCs.NPCName.DD2DrakinT3",
            572 => "NPCs.NPCName.DD2KoboldWalkerT2",
            573 => "NPCs.NPCName.DD2KoboldWalkerT3",
            574 => "NPCs.NPCName.DD2KoboldFlyerT2",
            575 => "NPCs.NPCName.DD2KoboldFlyerT3",
            576 => "NPCs.NPCName.DD2OgreT2",
            577 => "NPCs.NPCName.DD2OgreT3",
            578 => "NPCs.NPCName.DD2LightningBugT3",
            _ => null,
        };
        if (key == null && VanillaNpcNameKeys.TryGet(netId, out string mappedSuffix))
            key = "NPCs.NPCName." + mappedSuffix;
        if (key != null) return Text(key);
        return netId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Vanilla <c>Lang.GetInvasionWaveText(wave, npcIds)</c>.</summary>
    public static string InvasionWaveText(int wave, params int[] npcIds)
    {
        if (npcIds == null || npcIds.Length == 0) return string.Empty;
        string waveText = wave == -1
            ? Text("Main.Game.FinalWave")
            : wave == 1
                ? Text("Main.Game.FirstWave")
                : Format("Main.Game.Wave", wave);
        var args = new object[npcIds.Length + 1];
        args[0] = waveText;
        for (int i = 0; i < npcIds.Length; i++)
            args[i + 1] = NpcName(npcIds[i]);
        return Format($"Main.Game.InvasionWave_Type{npcIds.Length}", args);
    }

    private static readonly int[][] Dd2Tier1Rosters =
    [
        [],
        [552],
        [552, 555],
        [552, 555, 561],
        [552, 555, 561, 558],
        [552, 555, 561, 558, 564],
    ];

    private static readonly int[][] Dd2Tier2Rosters =
    [
        [],
        [553, 562],
        [553, 562, 572],
        [553, 556, 562, 559, 572],
        [553, 559, 570, 572, 562],
        [553, 556, 559, 572, 574, 570],
        [553, 556, 562, 559, 568, 570, 572, 574],
        [553, 556, 572, 559, 568, 574, 570, 576],
    ];

    private static readonly int[][] Dd2Tier3Rosters =
    [
        [],
        [554, 557, 563],
        [554, 557, 563, 573, 578],
        [554, 563, 560, 573, 571],
        [554, 560, 571, 573, 563, 575, 565],
        [554, 557, 573, 575, 571, 569, 577],
        [554, 557, 563, 578, 569, 571, 577, 565],
        [554, 557, 563, 569, 571, 551],
    ];

    /// <summary>Vanilla <c>DD2Event.GetEnemiesForWave</c> wave text for the active tier.</summary>
    public static string Dd2WaveText(int tier, int wave)
    {
        int[][] rosters = tier switch
        {
            1 => Dd2Tier1Rosters,
            2 => Dd2Tier2Rosters,
            _ => Dd2Tier3Rosters,
        };
        if (wave <= 0 || wave >= rosters.Length) return string.Empty;
        return InvasionWaveText(wave, rosters[wave]);
    }

    /// <summary>Announce a town NPC's vanilla arrival line (<c>WorldGen.SpawnTownNPC</c>).</summary>
    public static void AnnounceTownNpcArrival(Main? main, Npc npc, int? homelessVariant = null)
    {
        if (main == null || npc == null) return;
        string fullName = NpcFullName(npc);
        if (npc.HasMovedIn)
        {
            SayNpcTravel(main, "Game.Announcement.HasArrived", fullName);
            return;
        }
        int variant = homelessVariant.HasValue
            ? Math.Clamp(homelessVariant.Value, 0, 5)
            : (int)(GD.Randi() % 6u);
        SayNpcTravel(main, $"Game.Announcement.HomelessArrived_{variant}", fullName);
    }

    /// <summary>Vanilla town NPC death line (<c>NPC.checkDead</c> townNPC branch).</summary>
    public static void AnnounceTownNpcDeath(Main? main, Npc npc)
    {
        if (main == null || npc == null) return;
        string fullName = NpcFullName(npc);
        string key = entities.npcs.TownNpcSystem.IsTownPet(npc.TypeId)
            ? "Legacy.LegacyMisc.36"
            : "Legacy.LegacyMisc.19";
        Push(main, Format(key, fullName), Death);
    }

    /// <summary>
    /// Vanilla <c>NPC.SpawnBoss</c> / <c>SpawnOnPlayer</c> / NewNPC(50) awaken announcements.
    /// Only actual bosses with vanilla world announcements are listed; event minibosses,
    /// Pirate Ship, Martian Saucer, Dungeon Guardian and pillars stay silent.
    /// </summary>
    public static void AnnounceBossAwoken(Main? main, string typeId)
    {
        if (main == null) return;
        switch (typeId)
        {
            case "Spazmatism":
                return;
            case "Retinazer":
            case "TheTwins":
                SayBossOrEvent(main, "Legacy.LegacyMisc.48");
                return;
            case "MoonLord":
                SayBossOrEvent(main, "Game.Announcement.HasAwoken", Text("Main.Enemies.MoonLord"));
                return;
            case "KingSlime":
            case "EyeOfCthulhu":
            case "EaterOfWorlds":
            case "BrainOfCthulhu":
            case "QueenBee":
            case "Skeletron":
            case "WallOfFlesh":
            case "TheDestroyer":
            case "SkeletronPrime":
            case "Plantera":
            case "Golem":
            case "LunaticCultist":
            case "DukeFishron":
            case "EmpressOfLight":
            case "QueenSlime":
            case "Deerclops":
                SayBossOrEvent(main, "Game.Announcement.HasAwoken", NpcTypeName(typeId));
                return;
        }
    }

    /// <summary>Vanilla <c>NPC.DoDeathEvents_CelebrateBossDeath</c> announcements.</summary>
    public static void AnnounceBossDefeated(Main? main, string typeId)
    {
        if (main == null) return;
        switch (typeId)
        {
            case "Retinazer":
            case "Spazmatism":
            case "TheTwins":
                SayBossOrEvent(main, "Game.Announcement.HasBeenDefeated_Plural", Text("Main.Enemies.TheTwins"));
                return;
            case "MoonLord":
                SayBossOrEvent(main, "Game.Announcement.HasBeenDefeated_Single", Text("Main.Enemies.MoonLord"));
                return;
            case "KingSlime":
            case "EyeOfCthulhu":
            case "EaterOfWorlds":
            case "BrainOfCthulhu":
            case "QueenBee":
            case "Skeletron":
            case "WallOfFlesh":
            case "TheDestroyer":
            case "SkeletronPrime":
            case "Plantera":
            case "Golem":
            case "LunaticCultist":
            case "DukeFishron":
            case "EmpressOfLight":
            case "QueenSlime":
            case "Deerclops":
                SayBossOrEvent(main, "Game.Announcement.HasBeenDefeated_Single", NpcTypeName(typeId));
                return;
        }
    }
}
