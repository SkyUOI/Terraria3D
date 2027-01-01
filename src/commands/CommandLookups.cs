using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.buffs;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;

namespace Terraria3D.commands;

/// <summary>
/// Resolves items, prefixes, buffs, NPCs, bosses, and players from IDs, exact names,
/// localized display names, or partial TShock-style queries.
/// </summary>
public static class CommandLookups
{
    // Vanilla numeric Buff ID -> Terraria3D BuffId for classic TShock `/buff 2 600` usage.
    private static readonly Dictionary<int, string> VanillaBuffIds = new()
    {
        [1] = "ObsidianSkin",
        [2] = "Regeneration",
        [3] = "Swiftness",
        [4] = "Gills",
        [5] = "Ironskin",
        [6] = "ManaRegeneration",
        [7] = "MagicPower",
        [8] = "Featherfall",
        [9] = "Spelunker",
        [10] = "Invisibility",
        [11] = "Shine",
        [12] = "NightOwl",
        [13] = "Battle",
        [14] = "Thorns",
        [15] = "WaterWalking",
        [16] = "Archery",
        [17] = "Hunter",
        [18] = "Gravitation",
        [20] = "Poisoned",
        [21] = "PotionSickness",
        [22] = "Darkness",
        [23] = "Cursed",
        [24] = "OnFire",
        [25] = "Tipsy",
        [26] = "WellFed1",
        [30] = "Bleeding",
        [31] = "Confused",
        [32] = "Slow",
        [33] = "Weak",
        [35] = "Silenced",
        [36] = "BrokenArmor",
        [37] = "Horrified",
        [38] = "TheTongue",
        [43] = "PaladinsShield",
        [45] = "BabyEater",
        [47] = "Frozen",
        [48] = "Honey",
        [63] = "Panic",
        [68] = "Suffocation",
        [71] = "WeaponImbueVenom",
        [73] = "WeaponImbueCursedFlames",
        [74] = "WeaponImbueFire",
        [75] = "WeaponImbueGold",
        [76] = "WeaponImbueIchor",
        [77] = "WeaponImbueNanites",
        [78] = "WeaponImbueConfetti",
        [79] = "WeaponImbuePoison",
        [80] = "Blackout",
        [88] = "ChaosState",
        [94] = "ManaSickness",
        [104] = "Mining",
        [105] = "Heartreach",
        [106] = "Calm",
        [107] = "Builder",
        [108] = "Titan",
        [109] = "Flipper",
        [110] = "Summoning",
        [111] = "Dangersense",
        [112] = "AmmoReservation",
        [113] = "Lifeforce",
        [114] = "Endurance",
        [115] = "Rage",
        [116] = "Inferno",
        [117] = "Wrath",
        [119] = "Lovestruck",
        [120] = "Stinky",
        [121] = "Fishing",
        [122] = "Sonar",
        [123] = "Crate",
        [124] = "Warmth",
        [144] = "Electrified",
        [145] = "MoonBite",
        [147] = "MonsterBanner",
        [154] = "BabyFaceMonster",
        [173] = "NebulaLife1",
        [174] = "NebulaLife2",
        [175] = "NebulaLife3",
        [176] = "NebulaMana1",
        [177] = "NebulaMana2",
        [178] = "NebulaMana3",
        [179] = "NebulaDamage1",
        [180] = "NebulaDamage2",
        [181] = "NebulaDamage3",
        [187] = "StardustGuardian",
        [204] = "Oiled",
        [205] = "BallistaPanic",
        [206] = "WellFed2",
        [207] = "WellFed3",
        [213] = "BatOfLight",
        [257] = "Lucky",
        [311] = "ScytheWhip",
        [332] = "NeutralHunger",
        [333] = "Hunger",
        [334] = "Starving",
        [343] = "BiomeSight",
        [345] = "JunimoPet",
        [348] = "WarTable",
        [376] = "TorchGodPotion",
        [397] = "ChlorophyteSpore",
    };

    // TShock boss shorthand aliases -> Terraria3D Boss TypeId(s).
    public static readonly Dictionary<string, string[]> BossAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ks"] = ["KingSlime"],
        ["kingslime"] = ["KingSlime"],
        ["king slime"] = ["KingSlime"],
        ["eoc"] = ["EyeOfCthulhu"],
        ["eye"] = ["EyeOfCthulhu"],
        ["eyeofcthulhu"] = ["EyeOfCthulhu"],
        ["eye of cthulhu"] = ["EyeOfCthulhu"],
        ["eow"] = ["EaterOfWorlds"],
        ["eater"] = ["EaterOfWorlds"],
        ["eaterofworlds"] = ["EaterOfWorlds"],
        ["eater of worlds"] = ["EaterOfWorlds"],
        ["boc"] = ["BrainOfCthulhu"],
        ["brain"] = ["BrainOfCthulhu"],
        ["brainofcthulhu"] = ["BrainOfCthulhu"],
        ["brain of cthulhu"] = ["BrainOfCthulhu"],
        ["qb"] = ["QueenBee"],
        ["queenbee"] = ["QueenBee"],
        ["queen bee"] = ["QueenBee"],
        ["skeletron"] = ["Skeletron"],
        ["dg"] = ["DungeonGuardian"],
        ["dungeonguardian"] = ["DungeonGuardian"],
        ["wof"] = ["WallOfFlesh"],
        ["wall"] = ["WallOfFlesh"],
        ["wallofflesh"] = ["WallOfFlesh"],
        ["wall of flesh"] = ["WallOfFlesh"],
        ["deerclops"] = ["Deerclops"],
        ["qs"] = ["QueenSlime"],
        ["queenslime"] = ["QueenSlime"],
        ["queen slime"] = ["QueenSlime"],
        ["twins"] = ["Retinazer", "Spazmatism"],
        ["retinazer"] = ["Retinazer"],
        ["spazmatism"] = ["Spazmatism"],
        ["destroyer"] = ["TheDestroyer"],
        ["thedestroyer"] = ["TheDestroyer"],
        ["prime"] = ["SkeletronPrime"],
        ["skeletronprime"] = ["SkeletronPrime"],
        ["skeletron prime"] = ["SkeletronPrime"],
        ["plantera"] = ["Plantera"],
        ["golem"] = ["Golem"],
        ["duke"] = ["DukeFishron"],
        ["fishron"] = ["DukeFishron"],
        ["dukefishron"] = ["DukeFishron"],
        ["duke fishron"] = ["DukeFishron"],
        ["empress"] = ["EmpressOfLight"],
        ["eol"] = ["EmpressOfLight"],
        ["empressoflight"] = ["EmpressOfLight"],
        ["empress of light"] = ["EmpressOfLight"],
        ["cultist"] = ["LunaticCultist"],
        ["lunaticcultist"] = ["LunaticCultist"],
        ["lunatic cultist"] = ["LunaticCultist"],
        ["ml"] = ["MoonLord"],
        ["moonlord"] = ["MoonLord"],
        ["moon lord"] = ["MoonLord"],
        ["betsy"] = ["Betsy"],
        ["darkmage"] = ["DarkMage"],
        ["ogre"] = ["Ogre"],
        ["mourningwood"] = ["MourningWood"],
        ["pumpking"] = ["Pumpking"],
        ["everscream"] = ["Everscream"],
        ["santank1"] = ["SantaNK1"],
        ["icequeen"] = ["IceQueen"],
        ["saucer"] = ["MartianSaucer"],
        ["martiansaucer"] = ["MartianSaucer"],
        ["dutchman"] = ["PirateShip"],
        ["pirateship"] = ["PirateShip"],
        ["solarpillar"] = ["SolarPillar"],
        ["vortexpillar"] = ["VortexPillar"],
        ["nebulapillar"] = ["NebulaPillar"],
        ["stardustpillar"] = ["StardustPillar"],
    };

    private const int FirstPrefixId = 1;
    private const int LastPrefixId = 97;

    public static List<string> FindItems(string query)
    {
        var items = ModLoader.Content.Items;
        if (string.IsNullOrWhiteSpace(query) || items.Count == 0)
            return [];

        string q = query.Trim();

        // Exact string ID (case-insensitive)
        foreach (string id in items.Keys)
        {
            if (string.Equals(id, q, StringComparison.OrdinalIgnoreCase))
                return [id];
        }

        // Exact DisplayName or localized name
        var exactMatches = new List<string>();
        foreach (var (id, data) in items)
        {
            string localized = ItemArt.Name(id);
            if (string.Equals(data.DisplayName, q, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(localized, q, StringComparison.OrdinalIgnoreCase))
                exactMatches.Add(id);
        }
        if (exactMatches.Count > 0)
            return exactMatches;

        // Prefix / substring match across ID, DisplayName, localized name
        string compact = q.Replace(" ", "", StringComparison.Ordinal);
        var startsWith = new List<string>();
        var contains = new List<string>();
        foreach (var (id, data) in items)
        {
            string localized = ItemArt.Name(id);
            if (id.StartsWith(compact, StringComparison.OrdinalIgnoreCase) ||
                data.DisplayName.StartsWith(q, StringComparison.OrdinalIgnoreCase) ||
                localized.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            {
                startsWith.Add(id);
            }
            else if (id.Contains(compact, StringComparison.OrdinalIgnoreCase) ||
                     data.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                     localized.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                contains.Add(id);
            }
        }

        return startsWith.Count > 0 ? startsWith : contains;
    }

    public static int ResolvePrefix(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return ItemPrefix.None;
        string q = query.Trim();
        if (int.TryParse(q, out int numeric))
            return ItemPrefix.Get(numeric) != null ? numeric : -1;

        for (int id = FirstPrefixId; id <= LastPrefixId; id++)
        {
            var info = ItemPrefix.Get(id);
            if (info == null) continue;
            string localized = TranslationServer.Translate($"Items.Prefix.{info.VanillaKey}").ToString();
            if (string.Equals(info.VanillaKey, q, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(localized, q, StringComparison.OrdinalIgnoreCase))
                return id;
        }
        return -1;
    }

    public static List<string> FindBuffs(string query)
    {
        var buffs = ModLoader.Content.Buffs;
        if (string.IsNullOrWhiteSpace(query) || buffs.Count == 0)
            return [];

        string q = query.Trim();
        if (int.TryParse(q, out int vanillaId) &&
            VanillaBuffIds.TryGetValue(vanillaId, out string? mapped) &&
            buffs.ContainsKey(mapped))
            return [mapped];

        foreach (string id in buffs.Keys)
        {
            if (string.Equals(id, q, StringComparison.OrdinalIgnoreCase))
                return [id];
        }

        string compact = q.Replace(" ", "", StringComparison.Ordinal);
        var matches = new List<string>();
        foreach (var (id, data) in buffs)
        {
            if (string.Equals(data.Name, q, StringComparison.OrdinalIgnoreCase))
                return [id];
            if (id.Contains(compact, StringComparison.OrdinalIgnoreCase) ||
                data.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                matches.Add(id);
        }
        return matches;
    }

    public static List<string> FindEntities(string query)
    {
        var entities = ModLoader.Content.Entities;
        if (string.IsNullOrWhiteSpace(query) || entities.Count == 0)
            return [];

        string q = query.Trim();
        foreach (string id in entities.Keys)
        {
            if (string.Equals(id, q, StringComparison.OrdinalIgnoreCase))
                return [id];
        }

        string compact = q.Replace(" ", "", StringComparison.Ordinal);
        var startsWith = new List<string>();
        var contains = new List<string>();
        foreach (var (id, data) in entities)
        {
            if (string.Equals(data.DisplayName, q, StringComparison.OrdinalIgnoreCase))
                return [id];
            if (id.StartsWith(compact, StringComparison.OrdinalIgnoreCase) ||
                data.DisplayName.StartsWith(q, StringComparison.OrdinalIgnoreCase))
                startsWith.Add(id);
            else if (id.Contains(compact, StringComparison.OrdinalIgnoreCase) ||
                     data.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
                contains.Add(id);
        }
        return startsWith.Count > 0 ? startsWith : contains;
    }

    public static string[]? ResolveBossTypes(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        string q = query.Trim();
        if (BossAliases.TryGetValue(q, out var exact))
            return exact;
        string compact = q.Replace(" ", "", StringComparison.Ordinal);
        if (BossAliases.TryGetValue(compact, out var compactMatch))
            return compactMatch;
        foreach (var (alias, types) in BossAliases)
        {
            if (alias.StartsWith(q, StringComparison.OrdinalIgnoreCase) ||
                alias.StartsWith(compact, StringComparison.OrdinalIgnoreCase))
                return types;
        }
        return null;
    }

    public static Npc? FindTownNpcInScene(SceneTree? tree, string query)
    {
        if (tree == null || string.IsNullOrWhiteSpace(query)) return null;
        string q = query.Trim();
        Npc? partial = null;
        foreach (var node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsQueuedForDeletion())
                continue;
            if (string.Equals(npc.TypeId, q, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(npc.GivenName, q, StringComparison.OrdinalIgnoreCase))
                return npc;
            if (partial == null &&
                (npc.TypeId.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                 (!string.IsNullOrEmpty(npc.GivenName) && npc.GivenName.Contains(q, StringComparison.OrdinalIgnoreCase))))
                partial = npc;
        }
        return partial;
    }

    public readonly record struct OnlinePlayerTarget(long PeerId, string Name, bool IsLocal, Vector3 Position);

    public static List<OnlinePlayerTarget> GetOnlinePlayers(CommandContext ctx)
    {
        var list = new List<OnlinePlayerTarget>();
        var player = ctx.Service.LocalPlayer;
        if (player != null)
        {
            string localName = string.IsNullOrWhiteSpace(player.PlayerName)
                ? ctx.Tr("Main.Terraria3D.MP.DefaultPlayer")
                : player.PlayerName;
            list.Add(new OnlinePlayerTarget(1, localName, true, player.GlobalPosition));
        }
        var net = ctx.Service.Network;
        if (net != null && net.SessionActive)
        {
            foreach (long peerId in net.ConnectedPeers)
            {
                if (peerId == 1) continue;
                Vector3 pos = net.TryGetPeerPosition(peerId, out Vector3 p) ? p : Vector3.Zero;
                list.Add(new OnlinePlayerTarget(peerId, net.GetPeerDisplayName(peerId), false, pos));
            }
        }
        return list;
    }

    public static List<OnlinePlayerTarget> FindOnlinePlayers(CommandContext ctx, string query)
    {
        var all = GetOnlinePlayers(ctx);
        if (string.IsNullOrWhiteSpace(query)) return [];
        string q = query.Trim();
        if (string.Equals(q, "me", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(q, "self", StringComparison.OrdinalIgnoreCase))
            return all.Where(p => p.PeerId == ctx.Sender.PeerId).ToList();

        var exact = all.Where(p => string.Equals(p.Name, q, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count > 0) return exact;
        return all.Where(p => p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
