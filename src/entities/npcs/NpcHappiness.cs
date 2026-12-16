using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.npcs;

public enum NpcAffection
{
    None,
    Like,
    Love,
    Dislike,
    Hate,
}

/// <summary>Computed shopping mood following vanilla <c>ShopHelper</c> rules.</summary>
public sealed class NpcHappinessResult
{
    public float PriceAdjustment { get; init; } = 1f;
    public string Report { get; init; } = string.Empty;
    public IReadOnlyList<string> MoodKeys { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Vanilla Terraria 1.4.8.5 NPC happiness calculation. Constants and preference
/// ordering mirror <c>ShopHelper.ProcessMood</c>, <c>PersonalityDatabasePopulator</c>
/// and <c>AllPersonalitiesModifier</c>. Distances use Terraria tiles converted to
/// this project's 0.5 world-unit voxels (25 tiles = 12.5 world units).
/// </summary>
public static class NpcHappiness
{
    public const float LowestPossiblePriceMultiplier = 0.75f;
    public const float MaxHappinessAchievementPriceMultiplier = 0.82f;
    public const float HighestPossiblePriceMultiplier = 1.5f;
    private const float LoveValue = 0.88f;
    private const float LikeValue = 0.94f;
    private const float DislikeValue = 1.06f;
    private const float HateValue = 1.12f;
    private const float SpaceValue = 0.95f;
    private const float CrowdingValue = 1.05f;
    private const float HouseDistance = 25f * 0.5f;
    private const float VillageDistance = 120f * 0.5f;
    private const float FarFromHomeDistance = 120f * 0.5f;

    private static readonly Dictionary<string, (string Biome, NpcAffection Affection)[]> BiomePreferences = new()
    {
        ["Guide"] = [("Forest", NpcAffection.Like), ("Ocean", NpcAffection.Dislike)],
        ["Merchant"] = [("Forest", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["Nurse"] = [("Hallow", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
        ["ArmsDealer"] = [("Desert", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
        ["Dryad"] = [("Jungle", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["Demolitionist"] = [("NormalUnderground", NpcAffection.Like), ("Ocean", NpcAffection.Dislike)],
        ["DyeTrader"] = [("Desert", NpcAffection.Like), ("Forest", NpcAffection.Dislike)],
        ["GoblinTinkerer"] = [("NormalUnderground", NpcAffection.Like), ("Jungle", NpcAffection.Dislike)],
        ["Tavernkeep"] = [("Hallow", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
    };

    // AllPersonalitiesModifier relationships restricted to town NPCs present in this project.
    private static readonly Dictionary<string, (string Other, NpcAffection Affection)[]> Relationships = new()
    {
        ["Merchant"] = [("Nurse", NpcAffection.Like)],
        ["Nurse"] = [("ArmsDealer", NpcAffection.Love), ("Dryad", NpcAffection.Dislike)],
        ["ArmsDealer"] = [("Nurse", NpcAffection.Love), ("Demolitionist", NpcAffection.Hate)],
        ["Demolitionist"] = [("Tavernkeep", NpcAffection.Love), ("GoblinTinkerer", NpcAffection.Dislike), ("ArmsDealer", NpcAffection.Dislike)],
        ["GoblinTinkerer"] = [("DyeTrader", NpcAffection.Like)],
        ["DyeTrader"] = [("ArmsDealer", NpcAffection.Like)],
        ["Tavernkeep"] = [("Demolitionist", NpcAffection.Love), ("GoblinTinkerer", NpcAffection.Like), ("Guide", NpcAffection.Dislike), ("DyeTrader", NpcAffection.Hate)],
    };

    public static float MultiplierFor(NpcAffection affection) => affection switch
    {
        NpcAffection.Love => LoveValue,
        NpcAffection.Like => LikeValue,
        NpcAffection.Dislike => DislikeValue,
        NpcAffection.Hate => HateValue,
        _ => 1f,
    };

    public static NpcHappinessResult Compute(Player? player, Npc? npc)
    {
        if (npc == null) return new NpcHappinessResult { Report = TranslateMood("Content") };
        var main = player?.MainScene;
        string biomeKey = GetBiomeKey(player, main);
        string[] moods = [];
        float adjustment = 1f;
        var moodKeys = new List<string>();

        void AddMood(string key, string? biomeName = null, string? npcName = null)
        {
            moodKeys.Add(key);
            string text = TranslateForNpc(npc.TypeId, key, biomeName, npcName);
            if (!string.IsNullOrEmpty(text)) moods = [.. moods, text];
        }

        Vector3 home = npc.HomePosition == Vector3.Zero ? npc.GlobalPosition : npc.HomePosition;
        if (!npc.HasMovedIn)
        {
            AddMood("NoHome");
            adjustment = 1000f;
        }
        else if (npc.GlobalPosition.DistanceTo(home) > FarFromHomeDistance)
        {
            AddMood("FarFromHome");
            adjustment = 1000f;
        }

        bool evil = biomeKey is "Corruption" or "Crimson" or "Dungeon";
        if (adjustment < 1000f && evil)
        {
            AddMood("HateBiome", BiomeDisplayName(biomeKey));
            adjustment = 1000f;
        }

        Vector3 origin = npc.HasMovedIn ? home : npc.GlobalPosition;
        int npcsWithinHouse = 0;
        int npcsWithinVillage = 0;
        var nearbyTypes = new HashSet<string>();
        var tree = main?.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("npc"))
            {
                if (node is not Npc other || other == npc || other.IsDead) continue;
                Vector3 otherPos = other.HasMovedIn
                    ? (other.HomePosition == Vector3.Zero ? other.GlobalPosition : other.HomePosition)
                    : other.GlobalPosition;
                float distance = origin.DistanceTo(otherPos);
                if (distance < HouseDistance)
                {
                    npcsWithinHouse++;
                    nearbyTypes.Add(other.TypeId);
                }
                else if (distance < VillageDistance)
                {
                    npcsWithinVillage++;
                }
            }
        }

        if (npcsWithinHouse > 3)
        {
            for (int i = 3; i < npcsWithinHouse; i++)
                adjustment *= CrowdingValue;
            AddMood(npcsWithinHouse > 6 ? "HateCrowded" : "DislikeCrowded");
        }

        if (npcsWithinHouse <= 2 && npcsWithinVillage < 4)
        {
            AddMood("LoveSpace");
            adjustment *= SpaceValue;
        }

        if (BiomePreferences.TryGetValue(npc.TypeId, out var biomePrefs))
        {
            foreach (var (biome, affection) in biomePrefs)
            {
                if (!string.Equals(biome, biomeKey, StringComparison.OrdinalIgnoreCase)) continue;
                string display = BiomeDisplayName(biome);
                string key = affection switch
                {
                    NpcAffection.Love => "LoveBiome",
                    NpcAffection.Like => "LikeBiome",
                    NpcAffection.Dislike => "DislikeBiome",
                    NpcAffection.Hate => "HateBiome",
                    _ => string.Empty,
                };
                if (key.Length == 0) continue;
                AddMood(key, display);
                adjustment *= MultiplierFor(affection);
                break;
            }
        }

        if (Relationships.TryGetValue(npc.TypeId, out var relations))
        {
            foreach (var (otherTypeId, affection) in relations)
            {
                if (!nearbyTypes.Contains(otherTypeId)) continue;
                string key = affection switch
                {
                    NpcAffection.Love => "LoveNPC",
                    NpcAffection.Like => "LikeNPC",
                    NpcAffection.Dislike => "DislikeNPC",
                    NpcAffection.Hate => "HateNPC",
                    _ => string.Empty,
                };
                if (key.Length == 0) continue;
                AddMood(key, npcName: DisplayNameForType(otherTypeId));
                adjustment *= MultiplierFor(affection);
            }
        }

        if (moodKeys.Count == 0)
            AddMood("Content");

        adjustment = Mathf.Clamp(adjustment, LowestPossiblePriceMultiplier, HighestPossiblePriceMultiplier);
        adjustment = (float)(Math.Round(adjustment * 100.0) / 100.0);
        return new NpcHappinessResult
        {
            PriceAdjustment = adjustment,
            Report = string.Join(" ", moods).Trim(),
            MoodKeys = moodKeys,
        };
    }

    public static string GetBiomeKey(Player? player, Main? main)
    {
        if (player == null || main?.Terrain == null) return "Forest";
        try
        {
            var voxel = (Vector3I)main.Terrain.ToLocal(player.GlobalPosition).Floor();
            using var tool = main.Terrain.GetVoxelTool();
            if (tool == null) return "Forest";
            string biome = BiomeDetector.GetBiome(voxel, tool);
            var depth = BiomeDetector.GetDepthLayer(voxel.Y, BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z));
            if (biome == "Forest" && depth != DepthLayer.Surface)
                return "NormalUnderground";
            return biome;
        }
        catch
        {
            return "Forest";
        }
    }

    public static string BiomeDisplayName(string biomeKey)
    {
        string key = $"Town.TownNPCMoodBiomes.{ToVanillaBiomeKey(biomeKey)}";
        string translated = TranslationServer.Translate(key).ToString();
        return translated == key ? biomeKey : translated;
    }

    private static string ToVanillaBiomeKey(string biomeKey) => biomeKey switch
    {
        "Underground" => "NormalUnderground",
        "Aether" => "Hallow",
        _ => biomeKey,
    };

    public static string DisplayNameForType(string typeId) => typeId switch
    {
        "Guide" => TranslationServer.Translate("Town.GuideNames.Kevin").ToString(),
        "Merchant" => TranslationServer.Translate("Town.MerchantNames.Alfred").ToString(),
        "Nurse" => TranslationServer.Translate("Town.NurseNames.Caitlin").ToString(),
        "GoblinTinkerer" => TranslationServer.Translate("Town.GoblinTinkererNames.Grodax").ToString(),
        "ArmsDealer" => TranslationServer.Translate("Town.ArmsDealerNames.DeShawn").ToString(),
        "Dryad" => TranslationServer.Translate("Town.DryadNames.Alalia").ToString(),
        "Demolitionist" => TranslationServer.Translate("Town.DemolitionistNames.Dolbere").ToString(),
        "DyeTrader" => TranslationServer.Translate("Town.DyeTraderNames.Abdosir").ToString(),
        "Tavernkeep" => TranslationServer.Translate("Town.BartenderNames.Name_1").ToString(),
        _ => typeId,
    };

    private static string TranslateForNpc(string typeId, string moodKey, string? biomeName, string? npcName)
    {
        string moodNpc = typeId == "Tavernkeep" ? "DD2Bartender" : typeId;
        string key = $"Town.TownNPCMood_{moodNpc}.{moodKey}";
        string translated = TranslationServer.Translate(key).ToString();
        if (translated == key)
            translated = TranslationServer.Translate($"Town.TownNPCMood.{moodKey}").ToString();
        if (translated == $"Town.TownNPCMood.{moodKey}") return string.Empty;
        if (!string.IsNullOrEmpty(biomeName)) translated = translated.Replace("{BiomeName}", biomeName);
        if (!string.IsNullOrEmpty(npcName)) translated = translated.Replace("{NPCName}", npcName);
        return translated;
    }

    private static string TranslateMood(string moodKey)
    {
        string key = $"Town.TownNPCMood.{moodKey}";
        string translated = TranslationServer.Translate(key).ToString();
        return translated == key ? string.Empty : translated;
    }
}

/// <summary>Vanilla shop stock and greeting/special-item tables for all town NPCs.</summary>
public static class TownNpcSystem
{
    public static readonly string[] MerchantStock =
    [
        "IronAnvil", "CopperPickaxe", "CopperAxe", "Torch",
        "LesserHealingPotion", "LesserManaPotion", "WoodenArrow",
    ];

    public static readonly string[] ArmsDealerStock =
    [
        "WoodenBow", "CopperBow", "IronBow", "WoodenArrow", "MusketBall",
    ];

    public static readonly string[] DryadStock =
    [
        "PurificationPowder", "Daybloom",
    ];

    public static readonly string[] DemolitionistStock =
    [
        "Bomb", "Dynamite",
    ];

    public static readonly string[] DyeTraderStock =
    [
        "RedDye", "OrangeDye", "YellowDye", "LimeDye", "GreenDye", "TealDye",
        "CyanDye", "SkyBlueDye", "BlueDye", "PurpleDye", "VioletDye", "PinkDye",
    ];

    public static readonly string[] TavernkeepStock =
    [
        "Ale", "DD2ElderCrystal", "DD2ElderCrystalStand", "DefendersForge",
        "DD2FlameburstTowerT1Popper", "DD2BallistraTowerT1Popper", "DD2ExplosiveTrapT1Popper", "DD2LightningAuraT1Popper",
    ];

    public static bool HasShop(string typeId) => typeId is
        "Merchant" or "ArmsDealer" or "Dryad" or "Demolitionist" or "DyeTrader" or "Tavernkeep";

    public static IReadOnlyList<string> GetStock(string typeId, Main? main = null) => typeId switch
    {
        "Merchant" => MerchantStock,
        "ArmsDealer" => ArmsDealerStock,
        "Dryad" => DryadStock,
        "Demolitionist" => DemolitionistStock,
        "DyeTrader" => DyeTraderStock,
        "Tavernkeep" => BuildTavernkeepStock(main),
        _ => Array.Empty<string>(),
    };

    /// <summary>
    /// Vanilla ShopSellbackHelper / Chest shop case 21: the Tavernkeep's 40-slot grid
    /// with fixed slot positions. Empty strings are empty shop slots.
    /// </summary>
    public static List<string> BuildTavernkeepStock(Main? main)
    {
        var stock = new List<string>(new string[40]);
        for (int i = 0; i < stock.Count; i++) stock[i] = string.Empty;
        void Put(int slot, string id) => stock[slot] = id;
        bool hardmode = main?.Persistence?.IsHardmode == true;
        bool anyMech = main != null && (main.IsBossDefeated("TheDestroyer") ||
            main.IsBossDefeated("TheTwins") || main.IsBossDefeated("SkeletronPrime"));
        bool hasGolem = main != null && main.IsBossDefeated("Golem");
        bool hasT2 = hasGolem || (hardmode && anyMech);

        Put(0, "Ale");
        Put(1, "DD2ElderCrystal");
        Put(2, "DD2ElderCrystalStand");
        Put(3, "DefendersForge");
        Put(10, "DD2FlameburstTowerT1Popper");
        Put(11, "DD2BallistraTowerT1Popper");
        Put(12, "DD2ExplosiveTrapT1Popper");
        Put(13, "DD2LightningAuraT1Popper");

        if (hasT2)
        {
            Put(4, "SquireGreatHelm"); Put(5, "SquirePlating"); Put(6, "SquireGreaves");
            Put(14, "ApprenticeHat"); Put(15, "ApprenticeRobe"); Put(16, "ApprenticeTrousers");
            Put(24, "HuntressWig"); Put(25, "HuntressJerkin"); Put(26, "HuntressPants");
            Put(34, "MonkBrows"); Put(35, "MonkShirt"); Put(36, "MonkPants");
            Put(20, "DD2FlameburstTowerT2Popper");
            Put(21, "DD2BallistraTowerT2Popper");
            Put(22, "DD2ExplosiveTrapT2Popper");
            Put(23, "DD2LightningAuraT2Popper");
        }
        if (hasGolem)
        {
            Put(7, "SquireAltHead"); Put(8, "SquireAltShirt"); Put(9, "SquireAltPants");
            Put(17, "ApprenticeAltHead"); Put(18, "ApprenticeAltShirt"); Put(19, "ApprenticeAltPants");
            Put(27, "HuntressAltHead"); Put(28, "HuntressAltShirt"); Put(29, "HuntressAltPants");
            Put(37, "MonkAltHead"); Put(38, "MonkAltShirt"); Put(39, "MonkAltPants");
            Put(30, "DD2FlameburstTowerT3Popper");
            Put(31, "DD2BallistraTowerT3Popper");
            Put(32, "DD2ExplosiveTrapT3Popper");
            Put(33, "DD2LightningAuraT3Popper");
        }
        return stock;
    }

    /// <summary>Defender Medal shop prices for Tavernkeep goods (0 = priced in coins instead).</summary>
    public static int TavernkeepDefenderMedalPrice(string itemId) => itemId switch
    {
        "DefendersForge" => 50,
        "DD2FlameburstTowerT1Popper" or "DD2BallistraTowerT1Popper" or "DD2ExplosiveTrapT1Popper" or "DD2LightningAuraT1Popper" => 5,
        "DD2FlameburstTowerT2Popper" or "DD2BallistraTowerT2Popper" or "DD2ExplosiveTrapT2Popper" or "DD2LightningAuraT2Popper" => 15,
        "DD2FlameburstTowerT3Popper" or "DD2BallistraTowerT3Popper" or "DD2ExplosiveTrapT3Popper" or "DD2LightningAuraT3Popper" => 60,
        "SquireGreatHelm" or "SquirePlating" or "SquireGreaves" or
        "ApprenticeHat" or "ApprenticeRobe" or "ApprenticeTrousers" or
        "HuntressWig" or "HuntressJerkin" or "HuntressPants" or
        "MonkBrows" or "MonkShirt" or "MonkPants" => 15,
        "SquireAltHead" or "SquireAltShirt" or "SquireAltPants" or
        "ApprenticeAltHead" or "ApprenticeAltShirt" or "ApprenticeAltPants" or
        "HuntressAltHead" or "HuntressAltShirt" or "HuntressAltPants" or
        "MonkAltHead" or "MonkAltShirt" or "MonkAltPants" => 50,
        _ => 0,
    };

    /// <summary>Vanilla Tavernkeep Eternia Crystal shop price (25s / 1g after mechs / 4g after Golem).</summary>
    public static int TavernkeepEterniaCrystalPrice(Main? main)
    {
        if (main == null) return 2500;
        if (main.IsBossDefeated("Golem")) return 40000;
        bool hardmode = main.Persistence?.IsHardmode == true;
        bool anyMech = main.IsBossDefeated("TheDestroyer") ||
            main.IsBossDefeated("TheTwins") ||
            main.IsBossDefeated("SkeletronPrime");
        return hardmode && anyMech ? 10000 : 2500;
    }

    public static bool TryGetDyeColor(string itemId, out Color color)
    {
        color = itemId switch
        {
            "RedDye" => new Color("ff3b30"),
            "OrangeDye" => new Color("ff9500"),
            "YellowDye" => new Color("ffd60a"),
            "LimeDye" => new Color("a3e635"),
            "GreenDye" => new Color("34c759"),
            "TealDye" => new Color("14b8a6"),
            "CyanDye" => new Color("22d3ee"),
            "SkyBlueDye" => new Color("7dd3fc"),
            "BlueDye" => new Color("3b82f6"),
            "PurpleDye" => new Color("8b5cf6"),
            "VioletDye" => new Color("a855f7"),
            "PinkDye" => new Color("ec4899"),
            "DevDye" => new Color("c23b5a"),
            "LokisDye" => new Color("58b947"),
            "HallowBossDye" => new Color("ff7ad9"),
            _ => Colors.Transparent,
        };
        return color.A > 0f;
    }
}
