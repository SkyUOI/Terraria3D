using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terraria3D.entities.bosses;

namespace Terraria3D.commands;

/// <summary>
/// Vanilla Terraria 1.4.6.2 in-game chat commands (<c>/playing</c>, <c>/death</c>, <c>/pvpdeath</c>,
/// <c>/alldeath</c>, <c>/allpvpdeath</c>, <c>/bossdamage</c>) registered as zero-barrier commands
/// (no account/login required) on the shared TShock-compatible registry.
/// </summary>
public static class VanillaChatCommands
{
    // EmoteID declarations from Terraria/GameContent/UI/EmoteID.cs indexed by numeric ID
    // (0..150); also the keys of Game.EmojiName.* in Game.json.
    private static readonly string[] EmoteNames =
    [
        "EmotionLove", "EmotionAnger", "EmotionCry", "EmotionAlert", "WeatherRain", "WeatherLightning", "WeatherRainbow", "ItemRing", "DebuffPoison", "DebuffBurn",
        "DebuffSilence", "DebuffCurse", "CritterBee", "CritterSlime", "MiscTree", "EmoteLaugh", "EmoteFear", "EmoteNote", "EventBloodmoon", "EventEclipse",
        "EventPumpkin", "EventSnow", "BiomeSky", "BiomeOtherworld", "BiomeJungle", "BiomeCrimson", "BiomeCorruption", "BiomeHallow", "BiomeDesert", "BiomeBeach",
        "BiomeRocklayer", "BiomeLavalayer", "BiomeSnow", "RPSWinScissors", "RPSWinRock", "RPSWinPaper", "RPSScissors", "RPSRock", "RPSPaper", "BossEoC",
        "BossEoW", "BossBoC", "BossQueenBee", "BossSkeletron", "BossWoF", "BossDestroyer", "BossSkeletronPrime", "BossTwins", "BossPlantera", "BossGolem",
        "BossFishron", "BossKingSlime", "BossCultist", "BossMoonmoon", "BossMourningWood", "BossPumpking", "BossEverscream", "BossIceQueen", "BossSantank", "BossPirateship",
        "BossMartianship", "CritterZombie", "CritterBunny", "CritterButterfly", "CritterGoblin", "CritterPirate", "CritterSnowman", "CritterSpider", "CritterBird", "CritterMouse",
        "CritterGoldfish", "CritterMartian", "CritterSkeleton", "ItemLifePotion", "ItemManaPotion", "ItemSoup", "ItemCookedFish", "ItemAle", "ItemSword", "ItemFishingRod",
        "ItemBugNet", "ItemDynamite", "ItemMinishark", "ItemCog", "ItemTombstone", "ItemGoldpile", "ItemDiamondRing", "EmoteConfused", "EmoteKiss", "EmoteSleep",
        "ItemPickaxe", "EmoteRun", "EmoteKick", "EmoteFight", "EmoteEating", "WeatherSunny", "WeatherCloudy", "WeatherStorming", "WeatherSnowstorm", "EventMeteor",
        "MiscFire", "TownMerchant", "TownNurse", "TownArmsDealer", "TownDryad", "TownGuide", "TownOldman", "TownDemolitionist", "TownClothier", "TownGoblinTinkerer",
        "TownWizard", "TownMechanic", "TownSanta", "TownTruffle", "TownSteampunker", "TownDyeTrader", "TownPartyGirl", "TownCyborg", "TownPainter", "TownWitchDoctor",
        "TownPirate", "TownStylist", "TownTravellingMerchant", "TownAngler", "TownSkeletonMerchant", "TownTaxCollector", "PartyPresent", "PartyBalloons", "PartyCake", "PartyHats",
        "TownBartender", "ItemBeer", "ItemDefenderMedal", "EventOldOnesArmy", "EmoteSadness", "EmoteAnger", "EmoteHappiness", "EmoteWink", "EmoteScowl", "EmoteSilly",
        "TownGolfer", "TownBestiaryGirl", "TownBestiaryGirlFox", "BossEmpressOfLight", "BossQueenSlime", "TownPrincess", "Peckish", "Hungry", "Starving", "LucyTheAxe",
        "BossDeerclops",
    ];

    private const int EmoteCount = 151;
    private static Translation? _englishEmojiPack;

    public static void RegisterAll(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "playing",
            Aliases = ["who", "online", "players"],
            Category = "vanilla",
            Usage = "/playing",
            DescriptionKey = "Main.Terraria3D.Command.Desc.VanillaPlaying",
            Execute = ctx =>
            {
                var players = CommandLookups.GetOnlinePlayers(ctx);
                string names = string.Join(", ", players.Select(p => p.Name));
                ctx.Sender.Reply(names, VanillaChat.ServerMessage);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "death",
            Category = "vanilla",
            Usage = "/death",
            DescriptionKey = "Main.Terraria3D.Command.Desc.VanillaDeath",
            Execute = ctx =>
            {
                var (pve, _) = GetDeaths(ctx, ctx.Sender.PeerId);
                string line = DeathLine(ctx.Sender.PlayerName, pve, pvp: false);
                ctx.Sender.Broadcast(line, VanillaChat.Death);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "pvpdeath",
            Category = "vanilla",
            Usage = "/pvpdeath",
            DescriptionKey = "Main.Terraria3D.Command.Desc.VanillaPvpDeath",
            Execute = ctx =>
            {
                var (_, pvp) = GetDeaths(ctx, ctx.Sender.PeerId);
                string line = DeathLine(ctx.Sender.PlayerName, pvp, pvp: true);
                ctx.Sender.Broadcast(line, VanillaChat.Death);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "alldeath",
            Category = "vanilla",
            Usage = "/alldeath",
            DescriptionKey = "Main.Terraria3D.Command.Desc.VanillaAllDeath",
            Execute = ctx =>
            {
                var list = CommandLookups.GetOnlinePlayers(ctx)
                    .Select(p => (Player: p, Counts: GetDeaths(ctx, p.PeerId).Pve))
                    .OrderByDescending(x => x.Counts)
                    .ToList();
                foreach (var entry in list)
                    ctx.Sender.Broadcast(DeathLine(entry.Player.Name, entry.Counts, pvp: false), VanillaChat.Death);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "allpvpdeath",
            Category = "vanilla",
            Usage = "/allpvpdeath",
            DescriptionKey = "Main.Terraria3D.Command.Desc.VanillaAllPvpDeath",
            Execute = ctx =>
            {
                var list = CommandLookups.GetOnlinePlayers(ctx)
                    .Select(p => (Player: p, Counts: GetDeaths(ctx, p.PeerId).Pvp))
                    .OrderByDescending(x => x.Counts)
                    .ToList();
                foreach (var entry in list)
                    ctx.Sender.Broadcast(DeathLine(entry.Player.Name, entry.Counts, pvp: true), VanillaChat.Death);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "bossdamage",
            Aliases = ["bossdmg"],
            Category = "vanilla",
            Usage = "/bossdamage",
            DescriptionKey = "Main.Terraria3D.Command.Desc.VanillaBossDamage",
            Execute = ctx =>
            {
                BossDamageTracker.EnsureScene(ctx.Sender.MainScene ?? ctx.Service.MainScene);
                var attempts = BossDamageTracker.RecentAttempts();
                // Vanilla BossDamageCommand sends each recent tracker report to every active
                // player in ChatColors.World; GetReport(forPlayer) wraps that recipient's own
                // credit line in [c/FFAF00:...] and prints nothing when no tracker exists.
                if (attempts.Count == 0) return;
                var net = ctx.Service.Network;
                var onlinePlayers = CommandLookups.GetOnlinePlayers(ctx);
                if (net is { SessionActive: true } && onlinePlayers.Count > 0)
                {
                    foreach (var attempt in attempts)
                        foreach (var player in onlinePlayers)
                            net.SendChatMessageToPeer(player.PeerId,
                                BossDamageTracker.BuildReport(attempt, player.Name), VanillaChat.World);
                    return;
                }
                string requester = ctx.Sender.Player?.PlayerName ?? ctx.Sender.PlayerName;
                foreach (var attempt in attempts)
                    ctx.Sender.Broadcast(BossDamageTracker.BuildReport(attempt, requester), VanillaChat.World);
            },
        });

        RegisterEmojiCommand(registry);
    }

    /// <summary>
    /// Vanilla Chat/Commands/EmojiCommand: /emoji and /e accept a numeric EmoteID or a
    /// localized/English Game.EmojiName value; every EmojiName is also a command alias
    /// (e.g. /heart). Unknown or out-of-range input is silently consumed (no chat line),
    /// and valid input shows the local emote bubble for 360 ticks. The three EmojiName
    /// aliases also used by TShock world commands (rain, bloodmoon, eclipse) are delegated
    /// from those commands whenever their token is not an explicit on/off toggle.
    /// </summary>
    private static void RegisterEmojiCommand(CommandRegistry registry)
    {
        var aliases = new List<string> { "e" };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "emoji", "e" };
        for (int i = 0; i < EmoteCount; i++)
        {
            AddEmojiAlias(registry, aliases, seen, LocalizedEmojiName(i));
            AddEmojiAlias(registry, aliases, seen, EnglishEmojiName(i));
        }
        registry.Register(new CommandDefinition
        {
            Name = "emoji",
            Aliases = aliases,
            Category = "vanilla",
            Usage = "/emoji <name|#>, /e <name|#> or /<name>",
            Execute = HandleEmojiCommand,
        });
    }

    private static void AddEmojiAlias(CommandRegistry registry, List<string> aliases,
        HashSet<string> seen, string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return;
        string alias = rawName.Trim().TrimStart('/').ToLowerInvariant();
        if (alias.Length == 0 || !seen.Add(alias)) return;
        // Preserve TShock/project commands (e.g. /rain, /bloodmoon, /eclipse) over emoji aliases.
        if (registry.TryGet(alias, out _)) return;
        aliases.Add(alias);
    }

    /// <summary>
    /// Delegate a bare EmojiName alias that shares a TShock world command name
    /// (rain/bloodmoon/eclipse) to the vanilla emote bubble behavior.
    /// </summary>
    public static bool TryInvokeEmojiAlias(CommandContext ctx, string alias)
    {
        if (ctx.Sender.Player?.IsDead == true) return false;
        if (!TryResolveEmojiText(alias, out int id)) return false;
        ShowEmoji(ctx, id);
        return true;
    }

    private static void HandleEmojiCommand(CommandContext ctx)
    {
        if (ctx.Sender.Player?.IsDead == true) return;
        string invocation = ctx.Parsed.Name;
        if (string.Equals(invocation, "emoji", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(invocation, "e", StringComparison.OrdinalIgnoreCase))
        {
            string text = ctx.Remainder(0);
            if (!TryResolveEmojiText(text, out int id)) return;
            ShowEmoji(ctx, id);
            return;
        }
        // EmojiName alias: vanilla expands /<name> to "/e <name>" ignoring extra args.
        if (TryResolveEmojiText(invocation, out int aliasId))
            ShowEmoji(ctx, aliasId);
    }

    private static void ShowEmoji(CommandContext ctx, int id)
    {
        if (id < 0 || id >= EmoteCount) return;
        (ctx.Sender.Ui ?? ctx.Service.Ui)?.ShowPlayerEmote(id);
    }

    private static bool TryResolveEmojiText(string raw, out int id)
    {
        id = -1;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string text = raw.Trim();
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric))
        {
            if (numeric < 0 || numeric >= EmoteCount) return false;
            id = numeric;
            return true;
        }
        string lower = text.ToLowerInvariant();
        for (int i = 0; i < EmoteCount; i++)
        {
            string localized = LocalizedEmojiName(i);
            if (!string.IsNullOrEmpty(localized) &&
                string.Equals(localized.ToLowerInvariant(), lower, StringComparison.Ordinal))
            {
                id = i;
                return true;
            }
            string english = EnglishEmojiName(i);
            if (!string.IsNullOrEmpty(english) &&
                string.Equals(english.ToLowerInvariant(), lower, StringComparison.Ordinal))
            {
                id = i;
                return true;
            }
        }
        return false;
    }

    private static string LocalizedEmojiName(int id)
    {
        if (id < 0 || id >= EmoteCount) return string.Empty;
        string key = "Game.EmojiName." + EmoteNames[id];
        string value = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(value) || value == key ? string.Empty : value;
    }

    private static string EnglishEmojiName(int id)
    {
        if (id < 0 || id >= EmoteCount) return string.Empty;
        string key = "Game.EmojiName." + EmoteNames[id];
        _englishEmojiPack ??= GD.Load<Translation>("res://resources/locales/en-US.translation");
        string value = _englishEmojiPack?.GetMessage(key).ToString() ?? string.Empty;
        return string.IsNullOrEmpty(value) || value == key ? string.Empty : value;
    }

    private static (int Pve, int Pvp) GetDeaths(CommandContext ctx, long peerId)
    {
        var net = ctx.Service.Network;
        if (net != null && net.SessionActive)
            return net.GetPeerDeathCounts(peerId);
        var player = ctx.Service.LocalPlayer;
        return player == null ? (0, 0) : (player.DeathsPve, player.DeathsPvp);
    }

    private static string DeathLine(string playerName, int count, bool pvp)
    {
        string key = (pvp, count) switch
        {
            (false, 1) => "Legacy.LegacyMultiplayer.25",
            (false, _) => "Legacy.LegacyMultiplayer.23",
            (true, 1) => "Legacy.LegacyMultiplayer.26",
            (true, _) => "Legacy.LegacyMultiplayer.24",
        };
        return VanillaChat.Format(key, playerName, count);
    }
}
