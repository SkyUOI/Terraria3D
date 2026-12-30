using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;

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
/// Vanilla Terraria 1.4.5.8 NPC happiness calculation. Constants and preference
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
        ["Guide"] = [("Forest", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["Merchant"] = [("Forest", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["Nurse"] = [("Hallow", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
        ["ArmsDealer"] = [("Desert", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
        ["Dryad"] = [("Jungle", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["Demolitionist"] = [("NormalUnderground", NpcAffection.Like), ("Ocean", NpcAffection.Dislike)],
        ["DyeTrader"] = [("Desert", NpcAffection.Like), ("Forest", NpcAffection.Dislike)],
        ["Clothier"] = [("NormalUnderground", NpcAffection.Like), ("Hallow", NpcAffection.Dislike)],
        ["Mechanic"] = [("Snow", NpcAffection.Like), ("NormalUnderground", NpcAffection.Dislike)],
        ["Wizard"] = [("Hallow", NpcAffection.Like), ("Ocean", NpcAffection.Dislike)],
        ["Steampunker"] = [("Desert", NpcAffection.Like), ("Jungle", NpcAffection.Dislike)],
        ["BestiaryGirl"] = [("Forest", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["Golfer"] = [("Forest", NpcAffection.Like), ("NormalUnderground", NpcAffection.Dislike)],
        ["Cyborg"] = [("Snow", NpcAffection.Like), ("Jungle", NpcAffection.Dislike)],
        ["PartyGirl"] = [("Hallow", NpcAffection.Like), ("NormalUnderground", NpcAffection.Dislike)],
        ["WitchDoctor"] = [("Jungle", NpcAffection.Like), ("Hallow", NpcAffection.Dislike)],
        ["Pirate"] = [("Ocean", NpcAffection.Like), ("NormalUnderground", NpcAffection.Dislike)],
        ["Stylist"] = [("Ocean", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
        ["Truffle"] = [("Mushroom", NpcAffection.Like)],
        ["Painter"] = [("Jungle", NpcAffection.Like), ("Forest", NpcAffection.Dislike)],
        ["SantaClaus"] = [("Snow", NpcAffection.Love), ("Desert", NpcAffection.Hate)],
        ["Angler"] = [("Ocean", NpcAffection.Like), ("Desert", NpcAffection.Dislike)],
        ["TaxCollector"] = [("Snow", NpcAffection.Like), ("Hallow", NpcAffection.Dislike)],
        ["GoblinTinkerer"] = [("NormalUnderground", NpcAffection.Like), ("Jungle", NpcAffection.Dislike)],
        ["Tavernkeep"] = [("Hallow", NpcAffection.Like), ("Snow", NpcAffection.Dislike)],
    };

    // AllPersonalitiesModifier relationships restricted to town NPCs present in this project.
    private static readonly Dictionary<string, (string Other, NpcAffection Affection)[]> Relationships = new()
    {
        ["Guide"] = [("Clothier", NpcAffection.Like), ("Steampunker", NpcAffection.Dislike), ("Painter", NpcAffection.Hate), ("BestiaryGirl", NpcAffection.Like)],
        ["Merchant"] = [("Golfer", NpcAffection.Like), ("Nurse", NpcAffection.Like), ("TaxCollector", NpcAffection.Dislike), ("Angler", NpcAffection.Hate)],
        ["Nurse"] = [("ArmsDealer", NpcAffection.Love), ("Wizard", NpcAffection.Like), ("PartyGirl", NpcAffection.Dislike), ("Dryad", NpcAffection.Dislike), ("BestiaryGirl", NpcAffection.Hate)],
        ["ArmsDealer"] = [("Nurse", NpcAffection.Love), ("Steampunker", NpcAffection.Like), ("Golfer", NpcAffection.Dislike), ("Demolitionist", NpcAffection.Hate)],
        ["Dryad"] = [("WitchDoctor", NpcAffection.Like), ("Truffle", NpcAffection.Like), ("Angler", NpcAffection.Dislike), ("Golfer", NpcAffection.Hate)],
        ["Demolitionist"] = [("Tavernkeep", NpcAffection.Love), ("Mechanic", NpcAffection.Like), ("GoblinTinkerer", NpcAffection.Dislike), ("ArmsDealer", NpcAffection.Dislike)],
        ["Clothier"] = [("Truffle", NpcAffection.Love), ("TaxCollector", NpcAffection.Like), ("Nurse", NpcAffection.Dislike), ("Mechanic", NpcAffection.Hate)],
        ["GoblinTinkerer"] = [("Mechanic", NpcAffection.Love), ("DyeTrader", NpcAffection.Like), ("Clothier", NpcAffection.Dislike), ("Stylist", NpcAffection.Hate)],
        ["Wizard"] = [("Golfer", NpcAffection.Love), ("Merchant", NpcAffection.Like), ("WitchDoctor", NpcAffection.Dislike), ("Cyborg", NpcAffection.Hate)],
        ["DyeTrader"] = [("ArmsDealer", NpcAffection.Like), ("Painter", NpcAffection.Like), ("Steampunker", NpcAffection.Dislike), ("Pirate", NpcAffection.Hate)],
        ["Mechanic"] = [("GoblinTinkerer", NpcAffection.Love), ("Cyborg", NpcAffection.Like), ("ArmsDealer", NpcAffection.Dislike), ("Clothier", NpcAffection.Hate)],
        ["Steampunker"] = [("Cyborg", NpcAffection.Love), ("Painter", NpcAffection.Like), ("PartyGirl", NpcAffection.Dislike), ("Wizard", NpcAffection.Dislike), ("Dryad", NpcAffection.Dislike)],
        ["Golfer"] = [("Painter", NpcAffection.Like), ("Angler", NpcAffection.Love), ("Merchant", NpcAffection.Hate), ("Pirate", NpcAffection.Dislike), ("BestiaryGirl", NpcAffection.Like)],
        ["Cyborg"] = [("Stylist", NpcAffection.Like), ("Pirate", NpcAffection.Like), ("Steampunker", NpcAffection.Like), ("Wizard", NpcAffection.Hate), ("BestiaryGirl", NpcAffection.Dislike)],
        ["PartyGirl"] = [("Wizard", NpcAffection.Love), ("Stylist", NpcAffection.Like), ("Merchant", NpcAffection.Dislike), ("TaxCollector", NpcAffection.Hate), ("BestiaryGirl", NpcAffection.Love)],
        ["WitchDoctor"] = [("Dryad", NpcAffection.Like), ("Guide", NpcAffection.Like), ("Nurse", NpcAffection.Dislike), ("Truffle", NpcAffection.Hate)],
        ["Pirate"] = [("Angler", NpcAffection.Love), ("Tavernkeep", NpcAffection.Like), ("Stylist", NpcAffection.Dislike), ("Guide", NpcAffection.Hate)],
        ["Stylist"] = [("DyeTrader", NpcAffection.Love), ("Pirate", NpcAffection.Like), ("Tavernkeep", NpcAffection.Dislike), ("GoblinTinkerer", NpcAffection.Hate)],
        ["Truffle"] = [("Guide", NpcAffection.Love), ("Dryad", NpcAffection.Like), ("Clothier", NpcAffection.Dislike), ("WitchDoctor", NpcAffection.Hate)],
        ["Painter"] = [("Dryad", NpcAffection.Love), ("PartyGirl", NpcAffection.Like), ("Cyborg", NpcAffection.Dislike), ("Truffle", NpcAffection.Dislike)],
        ["SantaClaus"] = [("TaxCollector", NpcAffection.Hate)],
        ["Angler"] = [("PartyGirl", NpcAffection.Like), ("Demolitionist", NpcAffection.Like), ("TaxCollector", NpcAffection.Like), ("Tavernkeep", NpcAffection.Hate)],
        ["TaxCollector"] = [("Merchant", NpcAffection.Love), ("PartyGirl", NpcAffection.Like), ("Demolitionist", NpcAffection.Dislike), ("Mechanic", NpcAffection.Dislike), ("SantaClaus", NpcAffection.Hate)],
        ["Tavernkeep"] = [("Demolitionist", NpcAffection.Love), ("GoblinTinkerer", NpcAffection.Like), ("Guide", NpcAffection.Dislike), ("DyeTrader", NpcAffection.Hate)],
        ["BestiaryGirl"] = [("Angler", NpcAffection.Dislike), ("ArmsDealer", NpcAffection.Hate), ("WitchDoctor", NpcAffection.Love), ("Golfer", NpcAffection.Like)],
    };

    public static float MultiplierFor(NpcAffection affection) => affection switch
    {
        NpcAffection.Love => LoveValue,
        NpcAffection.Like => LikeValue,
        NpcAffection.Dislike => DislikeValue,
        NpcAffection.Hate => HateValue,
        _ => 1f,
    };

    /// <summary>
    /// Vanilla ShopHelper.ProcessMood early-return set: Travelling Merchant (368),
    /// Skeleton Merchant (453), Old Man (37, IsNotReallyTownNPC) and all town pets/slimes.
    /// Their price adjustment stays 1.0 and they have no happiness report action.
    /// </summary>
    public static bool ShowsHappinessReport(string? typeId) =>
        !string.IsNullOrEmpty(typeId) &&
        typeId is not ("TravellingMerchant" or "OldMan" or "SkeletonMerchant") &&
        !TownNpcSystem.IsTownPet(typeId);

    /// <summary>Vanilla ShopHelper.ProcessMood early-return set for non-townsfolk NPCs.</summary>
    private static bool IsNotReallyTownNpc(string typeId) =>
        typeId is "TravellingMerchant" or "OldMan" or "SkeletonMerchant";

    /// <summary>
    /// Vanilla NPCID.Sets.IsTownPet generalizes the pet/slime species for NPC name keys.
    /// </summary>
    private static string TownNpcMoodTypeKey(string typeId) => typeId switch
    {
        "Tavernkeep" => "DD2Bartender",
        "TownCat" or "TownDog" or "TownBunny" => typeId,
        "TownSlimeBlue" or "TownSlimeGreen" or "TownSlimeOld" or "TownSlimePurple" or
        "TownSlimeRainbow" or "TownSlimeRed" or "TownSlimeYellow" or "TownSlimeCopper" => "TownSlime",
        _ => typeId,
    };

    public static NpcHappinessResult Compute(Player? player, Npc? npc)
    {
        if (npc == null) return new NpcHappinessResult { Report = TranslateMood("Content") };
        // Vanilla ShopHelper.ProcessMood applies loveStruck (0.9x) before the early return
        // for travelling/skeleton merchants, Old Man and town pets.
        bool loveStruck = npc.HasDebuff("Lovestruck");
        float adjustment = loveStruck ? 0.9f : 1f;
        if (!ShowsHappinessReport(npc.TypeId))
            return new NpcHappinessResult { PriceAdjustment = adjustment, Report = string.Empty };
        var main = player?.MainScene;
        // Graveyard is a dialogue/shop-availability overlay, not a shopping biome.
        string biomeKey = GetUnderlyingBiomeKey(player, main);
        string[] moods = [];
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
        var nearbyOrder = new List<string>();
        var tree = main?.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("npc"))
            {
                if (node is not Npc other || other == npc || other.IsDead || other.IsBoundTownNpc) continue;
                // Vanilla GetNearbyResidentNPCs counts townNPC && !IsNotReallyTownNPC; pets count.
                if (IsNotReallyTownNpc(other.TypeId)) continue;
                Vector3 otherPos = other.HasMovedIn
                    ? (other.HomePosition == Vector3.Zero ? other.GlobalPosition : other.HomePosition)
                    : other.GlobalPosition;
                float distance = origin.DistanceTo(otherPos);
                if (distance < HouseDistance)
                {
                    npcsWithinHouse++;
                    if (nearbyTypes.Add(other.TypeId)) nearbyOrder.Add(other.TypeId);
                }
                else if (distance < VillageDistance)
                {
                    npcsWithinVillage++;
                }
            }
        }

        bool isPrincess = npc.TypeId == "Princess";
        if (isPrincess && npcsWithinHouse < 2 && npcsWithinVillage < 2)
        {
            AddMood("HateLonely");
            adjustment = 1000f;
        }

        // Princess does not receive the 1.05 crowding penalty (vanilla num = 1f).
        float crowdingValue = isPrincess ? 1f : CrowdingValue;
        if (npcsWithinHouse > 3)
        {
            for (int i = 3; i < npcsWithinHouse; i++)
                adjustment *= crowdingValue;
            AddMood(npcsWithinHouse > 6 ? "HateCrowded" : "DislikeCrowded");
        }

        // Princess never reports LoveSpace (vanilla flag = false for type 663).
        if (!isPrincess && npcsWithinHouse <= 2 && npcsWithinVillage < 4)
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

        // AllPersonalitiesModifier: Princess loves up to 3 random nearby resident NPC types.
        if (isPrincess)
        {
            var candidates = new List<string>(nearbyOrder);
            for (int pick = 0; pick < 3 && candidates.Count > 0; pick++)
            {
                int index = GD.RandRange(0, candidates.Count - 1);
                string lovedType = candidates[index];
                candidates.RemoveAt(index);
                AddMood($"LoveNPC_{TownNpcMoodTypeKey(lovedType)}", npcName: DisplayNameForType(lovedType));
                adjustment *= MultiplierFor(NpcAffection.Love);
            }
        }
        else if (nearbyTypes.Contains("Princess"))
        {
            // AllPersonalitiesModifier: every non-Princess NPC likes a nearby Princess.
            AddMood("LikeNPC_Princess", npcName: DisplayNameForType("Princess"));
            adjustment *= MultiplierFor(NpcAffection.Like);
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
        // Vanilla Player.ZoneGraveyard / SceneMetrics.ZoneGraveyard: graveyard mini-biome
        // is an overlay that takes precedence for town NPC dialogues and shops.
        if (main.Graveyard?.ZoneActive == true) return "Graveyard";
        return GetUnderlyingBiomeKey(player, main);
    }

    /// <summary>Physical shopping biome ignoring the graveyard overlay (vanilla ShoppingZone_*).</summary>
    public static string GetUnderlyingBiomeKey(Player? player, Main? main)
    {
        if (player == null || main?.Terrain == null) return "Forest";
        try
        {
            var voxel = (Vector3I)main.Terrain.ToLocal(player.GlobalPosition).Floor();
            using var tool = main.Terrain.GetVoxelTool();
            if (tool == null) return "Forest";
            string biome = BiomeDetector.GetBiome(voxel, tool);
            var depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
            // Vanilla has no Aether shopping biome: Shimmer/Aether falls back to the
            // surrounding Forest above surface and NormalUnderground below.
            if (biome == "Aether")
                return depth == DepthLayer.Surface ? "Forest" : "NormalUnderground";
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
        _ => biomeKey,
    };

    public static string DisplayNameForType(string typeId) => typeId switch
    {
        "Guide" => TranslationServer.Translate("Town.GuideNames.Andrew").ToString(),
        "Merchant" => TranslationServer.Translate("Town.MerchantNames.Alfred").ToString(),
        "Nurse" => TranslationServer.Translate("Town.NurseNames.Caitlin").ToString(),
        "GoblinTinkerer" => TranslationServer.Translate("Town.GoblinTinkererNames.Grodax").ToString(),
        "ArmsDealer" => TranslationServer.Translate("Town.ArmsDealerNames.DeShawn").ToString(),
        "Dryad" => TranslationServer.Translate("Town.DryadNames.Alalia").ToString(),
        "Demolitionist" => TranslationServer.Translate("Town.DemolitionistNames.Dolbere").ToString(),
        "DyeTrader" => TranslationServer.Translate("Town.DyeTraderNames.Abdosir").ToString(),
        "Clothier" => TranslationServer.Translate("Town.ClothierNames.Sebastian").ToString(),
        "Wizard" => TranslationServer.Translate("Town.WizardNames.Dalamar").ToString(),
        "Mechanic" => TranslationServer.Translate("Town.MechanicNames.Nancy").ToString(),
        "Steampunker" => TranslationServer.Translate("Town.SteampunkerNames.Whitney").ToString(),
        "BestiaryGirl" => TranslationServer.Translate("Town.BestiaryGirlNames.Name_1").ToString(),
        "Golfer" => TranslationServer.Translate("Town.GolferNames.Name_1").ToString(),
        "Cyborg" => TranslationServer.Translate("Town.CyborgNames.Alpha").ToString(),
        "PartyGirl" => TranslationServer.Translate("Town.PartyGirlNames.Candy").ToString(),
        "WitchDoctor" => TranslationServer.Translate("Town.WitchDoctorNames.Abibe").ToString(),
        "Pirate" => TranslationServer.Translate("Town.PirateNames.David").ToString(),
        "Stylist" => TranslationServer.Translate("Town.StylistNames.Bri").ToString(),
        "Truffle" => TranslationServer.Translate("Town.TruffleNames.Reishi").ToString(),
        "Painter" => TranslationServer.Translate("Town.PainterNames.Jim").ToString(),
        "Princess" => TranslationServer.Translate("Town.PrincessNames.Ai").ToString(),
        "SantaClaus" => TranslationServer.Translate("NPCs.NPCName.SantaClaus").ToString(),
        "SkeletonMerchant" => TranslationServer.Translate("Town.SkeletonMerchantNames.Skellington").ToString(),
        "Angler" => TranslationServer.Translate("Town.AnglerNames.Bobby").ToString(),
        "TaxCollector" => TranslationServer.Translate("Town.TaxCollectorNames.McKinly").ToString(),
        "TravellingMerchant" => TranslationServer.Translate("Town.TravelingMerchantNames.Abraham").ToString(),
        "OldMan" => TranslationServer.Translate("NPCs.NPCName.OldMan").ToString(),
        "TownCat" => TranslationServer.Translate("Town.CatNames_Siamese.Zen").ToString(),
        "TownDog" => TranslationServer.Translate("Town.DogNames_Labrador.Penny").ToString(),
        "TownBunny" => TranslationServer.Translate("Town.BunnyNames_White.Bunnicula").ToString(),
        "TownSlimeBlue" => TranslationServer.Translate("Town.SlimeNames_Blue.Steve").ToString(),
        "TownSlimeGreen" => TranslationServer.Translate("Town.SlimeNames_Green.Sylvester").ToString(),
        "TownSlimeOld" => TranslationServer.Translate("Town.SlimeNames_Old.Stooge").ToString(),
        "TownSlimePurple" => TranslationServer.Translate("Town.SlimeNames_Purple.Stewy").ToString(),
        "TownSlimeRainbow" => TranslationServer.Translate("Town.SlimeNames_Rainbow.Sylvia").ToString(),
        "TownSlimeRed" => TranslationServer.Translate("Town.SlimeNames_Red.Sparky").ToString(),
        "TownSlimeYellow" => TranslationServer.Translate("Town.SlimeNames_Yellow.Sandy").ToString(),
        "TownSlimeCopper" => TranslationServer.Translate("Town.SlimeNames_Copper.Solomon").ToString(),
        "Tavernkeep" => TranslationServer.Translate("Town.BartenderNames.Name_1").ToString(),
        _ => typeId,
    };

    private static string TranslateForNpc(string typeId, string moodKey, string? biomeName, string? npcName)
    {
        string moodNpc = TownNpcMoodTypeKey(typeId);
        string translated = TranslateNpcMoodKey(moodNpc, moodKey);
        // NPC-specific dynamic keys (LoveNPC_<Type>, LikeNPC_Princess) fall back to the
        // generic mood line when a species does not define the specialized text.
        if (translated.Length == 0 && moodKey.StartsWith("LoveNPC_", StringComparison.Ordinal))
            translated = TranslateNpcMoodKey(moodNpc, "LoveNPC");
        if (translated.Length == 0 && moodKey == "LikeNPC_Princess")
            translated = TranslateNpcMoodKey(moodNpc, "LikeNPC");
        if (translated.Length == 0) return string.Empty;
        if (!string.IsNullOrEmpty(biomeName)) translated = translated.Replace("{BiomeName}", biomeName);
        if (!string.IsNullOrEmpty(npcName)) translated = translated.Replace("{NPCName}", npcName);
        return translated;
    }

    private static string TranslateNpcMoodKey(string moodNpc, string moodKey)
    {
        string key = $"Town.TownNPCMood_{moodNpc}.{moodKey}";
        string translated = TranslationServer.Translate(key).ToString();
        if (translated == key)
        {
            string generic = $"Town.TownNPCMood.{moodKey}";
            translated = TranslationServer.Translate(generic).ToString();
            if (translated == generic) return string.Empty;
        }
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
    // Vanilla NPCID.Sets.IsTownPet: cats, dogs, bunnies and all eight town slimes.
    public static bool IsTownPet(string typeId) => typeId is
        "TownCat" or "TownDog" or "TownBunny" or "TownSlimeBlue" or "TownSlimeGreen" or
        "TownSlimeOld" or "TownSlimePurple" or "TownSlimeRainbow" or "TownSlimeRed" or
        "TownSlimeYellow" or "TownSlimeCopper";

    // Vanilla BunnyChatter only defines Chatter_1..2; all other pet/slime categories have 3.
    public static int PetChatterLineCount(string typeId) => typeId == "TownBunny" ? 2 : 3;

    public static string PetChatterCategory(string typeId) => typeId switch
    {
        "TownCat" => "CatChatter",
        "TownDog" => "DogChatter",
        "TownBunny" => "BunnyChatter",
        "TownSlimeBlue" => "SlimeBlueChatter",
        "TownSlimeGreen" => "SlimeGreenChatter",
        "TownSlimeOld" => "SlimeOldChatter",
        "TownSlimePurple" => "SlimePurpleChatter",
        "TownSlimeRainbow" => "SlimeRainbowChatter",
        "TownSlimeRed" => "SlimeRedChatter",
        "TownSlimeYellow" => "SlimeYellowChatter",
        "TownSlimeCopper" => "SlimeCopperChatter",
        _ => string.Empty,
    };

    public static bool HasShop(string typeId) => typeId is
        "Merchant" or "ArmsDealer" or "Dryad" or "Demolitionist" or "DyeTrader" or "Clothier" or "Wizard" or "GoblinTinkerer" or "Mechanic" or "Steampunker" or "BestiaryGirl" or "Golfer" or "Cyborg" or "PartyGirl" or "WitchDoctor" or "Pirate" or "Stylist" or "Truffle" or "Painter" or "Princess" or "SantaClaus" or "SkeletonMerchant" or "TravellingMerchant" or "Tavernkeep";

    public static IReadOnlyList<string> GetStock(string typeId, Main? main = null)
    {
        List<string> stock = typeId switch
        {
            "Merchant" => BuildMerchantStock(main),
            "ArmsDealer" => BuildArmsDealerStock(main),
            "Dryad" => BuildDryadStock(main),
            "Demolitionist" => BuildDemolitionistStock(main),
            "DyeTrader" => BuildDyeTraderStock(main),
            "Clothier" => BuildClothierStock(main),
            "Wizard" => BuildWizardStock(main),
            "GoblinTinkerer" => BuildGoblinTinkererStock(main),
            "Mechanic" => BuildMechanicStock(main),
            "Steampunker" => BuildSteampunkerStock(main),
            "BestiaryGirl" => BuildBestiaryGirlStock(main),
            "Golfer" => BuildGolferStock(main),
            "Cyborg" => BuildCyborgStock(main),
            "PartyGirl" => BuildPartyGirlStock(main),
            "WitchDoctor" => BuildWitchDoctorStock(main),
            "Pirate" => BuildPirateStock(main),
            "Stylist" => BuildStylistStock(main),
            "Truffle" => BuildTruffleStock(main),
            "Painter" => BuildPainterStock(main),
            "PainterDecor" => BuildPainterDecorStock(main),
            "Princess" => BuildPrincessStock(main),
            "SantaClaus" => BuildSantaClausStock(main),
            "SkeletonMerchant" => BuildSkeletonMerchantStock(main),
            "TravellingMerchant" => BuildTravellingMerchantStock(main),
            "Tavernkeep" => BuildTavernkeepStock(main),
            _ => [],
        };
        AppendPylonStock(stock, typeId, main);
        return stock;
    }

    // Vanilla Chest.SetupShop universal pylon tail (all shops except type 19/20/21).
    private static void AppendPylonStock(List<string> stock, string typeId, Main? main)
    {
        if (main?.Player == null || main.Terrain == null) return;
        if (typeId is "TravellingMerchant" or "SkeletonMerchant" or "Tavernkeep") return;
        string biome = NpcHappiness.GetUnderlyingBiomeKey(main.Player, main);
        if (biome is "Corruption" or "Crimson") return;
        if (CountHousedResidentsNearPlayer(main) < 2) return;
        var voxel = (Vector3I)main.Terrain.ToLocal(main.Player.GlobalPosition).Floor();
        int surface = BiomeDetector.GetPlayableSurfaceHeight(voxel.X, voxel.Z);
        bool belowSurface = voxel.Y <= surface;
        bool snow = biome == "Snow";
        bool desert = biome == "Desert";
        bool ocean = biome == "Ocean";
        bool jungle = biome == "Jungle";
        bool hallow = biome == "Hallow";
        bool glowshroom = biome is "Glowshroom" or "Mushroom";
        bool underworld = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Underworld;
        void Add(string id)
        {
            if (stock.Count < 39) stock.Add(id);
        }
        // Vanilla order: Purity, Snow, Desert, Underworld/Underground, Ocean, Jungle, Hallow, Mushroom.
        if (!snow && !desert && !ocean && !jungle && !hallow && !glowshroom && !belowSurface)
            Add("TeleportationPylonPurity");
        if (snow) Add("TeleportationPylonSnow");
        if (desert) Add("TeleportationPylonDesert");
        if (underworld)
            Add("TeleportationPylonUnderworld");
        else if (!snow && !desert && !ocean && !jungle && !hallow && !glowshroom && belowSurface)
            Add("TeleportationPylonUnderground");
        if (ocean && voxel.Y > surface) Add("TeleportationPylonOcean");
        if (jungle) Add("TeleportationPylonJungle");
        if (hallow) Add("TeleportationPylonHallow");
        if (glowshroom) Add("TeleportationPylonMushroom");
    }

    // Vanilla TeleportPylonsSystem.DoesPositionHaveEnoughNPCs(2, playerCenter):
    // housed town NPCs whose home is in the zone-scan box and within 100 tiles.
    private static int CountHousedResidentsNearPlayer(Main main)
    {
        if (!main.IsInsideTree() || main.Player == null) return 0;
        Vector3 center = main.Player.GlobalPosition;
        int count = 0;
        foreach (Node node in main.GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead || !npc.HasMovedIn)
                continue;
            Vector3 home = npc.HomePosition == Vector3.Zero ? npc.GlobalPosition : npc.HomePosition;
            if (home.DistanceTo(npc.GlobalPosition) > PylonNetwork.ResidentHomeLimit) continue;
            float dx = home.X - center.X;
            float dz = home.Z - center.Z;
            if (dx * dx + dz * dz > PylonNetwork.ResidentRadiusXZ * PylonNetwork.ResidentRadiusXZ) continue;
            if (new Vector2(dx, dz).Length() >= 50f) continue;
            if (Mathf.Abs(home.Y - center.Y) > PylonNetwork.ResidentRadiusY) continue;
            count++;
        }
        return count;
    }

    // ── Vanilla Chest.SetupShop conditions mapped to this project's world state ──
    // Secret seed traits (remix/tenth-anniversary/not-the-bees/get-good/infected/vampire)
    // evaluate false. Halloween seasonal stock follows Main.halloween (Oct 10 - Nov 1).
    // Moon phase: the 8-phase lunar cycle advances at dawn and drives the vanilla
    // moon-phase shop branches below (Dryad, Clothier, Steampunker, Dye Trader,
    // Stylist, Skeleton Merchant's subset, Golfer, Zoologist, Mechanic, Painter).
    // Silver ore tier is the normal/Test world tier. Glowshroom is checked by name if added.

    private static bool IsDay(Main? main) => main == null || !main.IsNight;

    private static bool Halloween(Main? main) => main?.IsHalloweenSeason == true;

    private static bool Hardmode(Main? main)
    {
        int over = main?.WorldEvents?.HardmodeOverrideForTest ?? -1;
        return over >= 0 ? over != 0 : main?.IsHardmode == true;
    }

    private static bool BloodMoon(Main? main) => main?.DayCycleNode?.BloodMoonActive == true;

    private static int MoonPhase(Main? main) => main?.DayCycleNode?.MoonPhase ?? 0;

    private static int GolferScore(Main? main) => main?.WorldEvents?.GolferScoreOverrideForTest ?? 0;

    // Vanilla case 20 checks Main.time % 60 against a sub-second window for Bone Torch
    // vs Torch; map it to the first/second half of the current in-game minute.
    private static bool SkeletonMerchantSellsBoneTorch(Main? main)
    {
        double minutes = main?.DayCycleNode?.Minutes ?? 0.0;
        return minutes % 1.0 <= 0.5;
    }

    private static bool DownedAnyMech(Main? main) =>
        BossDefeated(main, "TheDestroyer") || BossDefeated(main, "TheTwins") || BossDefeated(main, "SkeletronPrime");

    private static bool HasTownNpc(Main? main, string typeId)
    {
        var tree = main?.GetTree();
        if (tree == null) return false;
        foreach (Godot.Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is Npc npc && Godot.GodotObject.IsInstanceValid(npc) &&
                !npc.IsQueuedForDeletion() && npc.TypeId == typeId)
                return true;
        }
        return false;
    }

    private static bool Crimson => BiomeDetector.WorldEvil == "Crimson";

    private static bool BossDefeated(Main? main, string id) => main?.IsBossDefeated(id) == true;

    private static bool DownedBoss1(Main? main) => BossDefeated(main, "EyeOfCthulhu");

    private static bool DownedBoss2(Main? main) =>
        BossDefeated(main, "EaterOfWorlds") || BossDefeated(main, "BrainOfCthulhu");

    private static bool DownedBoss3(Main? main) => BossDefeated(main, "Skeletron");

    private static bool DownedSlimeKing(Main? main) => BossDefeated(main, "KingSlime");

    private static bool DownedPlantera(Main? main) => BossDefeated(main, "Plantera");

    private static bool DownedGolem(Main? main) => BossDefeated(main, "Golem");

    private static bool DownedAncientCultist(Main? main) => BossDefeated(main, "LunaticCultist");

    private static bool DownedMoonLord(Main? main) => BossDefeated(main, "MoonLord");

    private static bool DownedTowerSolar(Main? main) => BossDefeated(main, "SolarPillar");

    private static float BestiaryCompletion(Main? main)
    {
        float over = main?.WorldEvents?.BestiaryCompletionOverrideForTest ?? -1f;
        if (over >= 0f) return over;
        var persistence = main?.Persistence;
        return persistence == null ? 0f : BestiaryTracker.GetCompletionPercent(ModLoader.Content.Entities, persistence);
    }

    private static bool BestiaryEntryDiscovered(Main? main, string entityId)
    {
        var persistence = main?.Persistence;
        if (persistence == null || !ModLoader.Content.Entities.TryGetValue(entityId, out var data))
            return false;
        return BestiaryTracker.GetUnlockState(
            data.Category,
            persistence.GetBestiaryKillCount(entityId),
            persistence.HasBestiaryChat(entityId),
            persistence.HasBestiarySighted(entityId)) > 0;
    }

    // Vanilla BestiaryGirl_IsFairyTorchAvailable checks NPC 585/584/583 (fairy critters).
    // Those critter entities are not registered in this project yet, so this stays false.
    private static bool BestiaryGirlFairyTorchAvailable(Main? main) =>
        BestiaryEntryDiscovered(main, "FairyCritterPink") &&
        BestiaryEntryDiscovered(main, "FairyCritterGreen") &&
        BestiaryEntryDiscovered(main, "FairyCritterBlue");

    private static bool HasPlayerItem(Main? main, string itemId) =>
        main?.Player?.Inventory.HasItem(itemId) == true;

    private static string PlayerBiome(Main? main) => NpcHappiness.GetBiomeKey(main?.Player, main);

    private static bool ZoneSnow(Main? main) => PlayerBiome(main) == "Snow";

    private static bool ZoneJungle(Main? main) => PlayerBiome(main) == "Jungle";

    private static bool ZoneGraveyard(Main? main) => PlayerBiome(main) == "Graveyard";

    private static bool ZoneGlowshroom(Main? main) => PlayerBiome(main) is "Glowshroom" or "Mushroom";

    private static bool ZoneBeach(Main? main) => PlayerBiome(main) == "Ocean";

    private static bool ZoneCorrupt(Main? main) => PlayerBiome(main) == "Corruption";

    private static bool ZoneDesert(Main? main) => PlayerBiome(main) == "Desert";

    private static bool ShoppingZoneForest(Main? main) => PlayerBiome(main) == "Forest";

    private static bool ZoneHallow(Main? main) => PlayerBiome(main) == "Hallow";

    private static bool ZoneSkyHeight(Main? main)
    {
        try
        {
            var player = main?.Player;
            if (player == null || main?.Terrain == null) return false;
            var voxel = (Vector3I)main.Terrain.ToLocal(player.GlobalPosition).Floor();
            int surface = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
            // Vanilla SceneMetrics.ZoneSkyHeight / Projectile.cs heightLevel 0 & WorldGen.FloatingIslands:
            // high sky layer starts 180 voxels above the TOP of the world (sky stays at the top in Remix).
            return voxel.Y >= surface + 180;
        }
        catch
        {
            return false;
        }
    }

    private static bool ZoneUnderworld(Main? main)
    {
        try
        {
            var player = main?.Player;
            if (player == null || main?.Terrain == null) return false;
            var voxel = (Vector3I)main.Terrain.ToLocal(player.GlobalPosition).Floor();
            var depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
            return depth == DepthLayer.Underworld;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Vanilla Chest.SetupShop case 1: Merchant.</summary>
    public static List<string> BuildMerchantStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool hardmode = Hardmode(main);
        bool day = IsDay(main);
        Add("MiningHelmet");
        Add("PiggyBank");
        Add("IronAnvil");
        Add("BugNet");
        Add("CopperPickaxe");
        Add("CopperAxe");
        Add("Torch");
        Add("LesserHealingPotion");
        if (hardmode) Add("HealingPotion");
        Add("LesserManaPotion");
        if (hardmode) Add("ManaPotion");
        Add("WoodenArrow");
        Add("Shuriken");
        Add("Rope");
        if (ZoneSnow(main)) Add("Marshmallow");
        if (ZoneJungle(main)) Add("Furnace");
        if (day && main?.WorldEvents?.IsWindyDay == true) Add("PinWheel");
        if (BloodMoon(main)) Add("ThrowingKnife");
        if (!day) Add("Glowstick");
        if (main?.WorldEvents?.IsPartyActive == true) Add("RainbowGlowstick");
        if (DownedBoss3(main)) Add("Safe");
        if (hardmode) Add("DiscoBall");
        if (HasPlayerItem(main, "FlareGun"))
        {
            Add("Flare");
            Add("BlueFlare");
        }
        Add("Sickle");
        if (hardmode) Add("GoldDust");
        if (hardmode) Add("SharpeningStation");
        if (DownedBoss2(main) || DownedBoss3(main) || hardmode)
        {
            Add("DrumSet");
            Add("DrumStick");
        }
        if (HasPlayerItem(main, "NailGun")) Add("Nail");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 2: Arms Dealer.</summary>
    public static List<string> BuildArmsDealerStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool hardmode = Hardmode(main);
        bool day = IsDay(main);
        Add("MusketBall");
        if (BloodMoon(main) || hardmode) Add("SilverBullet");
        if ((DownedBoss2(main) && !day) || hardmode) Add("UnholyArrow");
        Add("FlintlockPistol");
        Add("Minishark");
        if (ZoneGraveyard(main) && DownedBoss3(main)) Add("QuadBarrelShotgun");
        if (!day) Add("IllegalGunParts");
        if (hardmode) Add("Shotgun");
        if (hardmode) Add("EmptyBullet");
        if (hardmode) Add("AmmoBox");
        if (HasPlayerItem(main, "Stynger")) Add("StyngerBolt");
        if (HasPlayerItem(main, "StakeLauncher")) Add("Stake");
        if (HasPlayerItem(main, "NailGun")) Add("Nail");
        if (HasPlayerItem(main, "CandyCornRifle")) Add("CandyCorn");
        if (HasPlayerItem(main, "JackOLanternLauncher")) Add("ExplosiveJackOLantern");
        if (Halloween(main))
        {
            Add("NurseHat");
            Add("NurseShirt");
            Add("NursePants");
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 3: Dryad.</summary>
    public static List<string> BuildDryadStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool hardmode = Hardmode(main);
        if (BloodMoon(main))
        {
            if (Crimson)
            {
                Add("ViciousPowder");
                Add("CrimsonSeeds");
                Add("CrimsonGrassEcho");
            }
            else
            {
                Add("VilePowder");
                Add("CorruptSeeds");
                Add("CorruptGrassEcho");
            }
        }
        else
        {
            Add("PurificationPowder");
            Add("GrassSeeds");
            Add("Sunflower");
            Add("GrassWall");
        }
        if (hardmode && ZoneGraveyard(main))
            Add(Crimson ? "CorruptSeeds" : "CrimsonSeeds");
        Add("Acorn");
        Add("DontHurtNatureBook");
        Add("DirtRod");
        Add("PumpkinSeed");
        Add("FlowerWall");
        if (hardmode) Add("JungleWall");
        if (hardmode) Add("HallowedSeeds");
        if (hardmode) Add("HallowedGrassEcho");
        if (ZoneUnderworld(main)) Add("AshGrassSeeds");
        else if (ZoneGlowshroom(main)) Add("MushroomGrassSeeds");
        if (Halloween(main))
        {
            Add("DryadCoverings");
            Add("DryadLoincloth");
        }
        Add("DayBloomPlanterBox");
        Add("MoonglowPlanterBox");
        Add("BlinkrootPlanterBox");
        Add(Crimson ? "CrimsonPlanterBox" : "CorruptPlanterBox");
        Add("WaterleafPlanterBox");
        Add("ShiverthornPlanterBox");
        Add("FireBlossomPlanterBox");
        Add("FlowerPacketWhite");
        Add("FlowerPacketYellow");
        Add("FlowerPacketRed");
        Add("FlowerPacketPink");
        Add("FlowerPacketMagenta");
        Add("FlowerPacketViolet");
        Add("FlowerPacketBlue");
        Add("FlowerPacketWild");
        Add("FlowerPacketTallGrass");
        switch (MoonPhase(main) / 2)
        {
            case 0:
                Add("PottedForestCedar");
                Add("PottedJungleCedar");
                if (hardmode) Add("PottedHallowCedar");
                break;
            case 1:
                Add("PottedForestTree");
                Add("PottedJungleTree");
                if (hardmode) Add("PottedHallowTree");
                break;
            case 2:
                Add("PottedForestPalm");
                Add("PottedJunglePalm");
                if (hardmode) Add("PottedHallowPalm");
                break;
            default:
                Add("PottedForestBamboo");
                Add("PottedJungleBamboo");
                if (hardmode) Add("PottedHallowBamboo");
                break;
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 4: Demolitionist.</summary>
    public static List<string> BuildDemolitionistStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool hardmode = Hardmode(main);
        bool day = IsDay(main);
        Add("Grenade");
        Add("Bomb");
        if ((DownedBoss1(main) || DownedSlimeKing(main)) && !day) Add("FreezeBomb");
        Add("Dynamite");
        if (hardmode) Add("HellfireArrow");
        Add("PortableKiln");
        Add("MiteyTitey");
        if (hardmode && DownedPlantera(main) && main?.IsPirateInvasionDefeated() == true) Add("LandMine");
        if (hardmode) Add("ExplosivePowder");
        if (HasPlayerItem(main, "DryBomb")) Add("DryBomb");
        if (HasPlayerItem(main, "WetBomb")) Add("WetBomb");
        if (HasPlayerItem(main, "LavaBomb")) Add("LavaBomb");
        if (HasPlayerItem(main, "HoneyBomb")) Add("HoneyBomb");
        return stock;
    }

    /// <summary>
    /// Vanilla Chest.SetupShop case 6: Goblin Tinkerer. The 1.4.5.8 stock order is
    /// Rocket Boots, Ruler, Tinkerer's Workshop, Grappling Hook, Toolbelt, Spiky Ball
    /// and Rubblemaker (Small).
    /// </summary>
    public static List<string> BuildGoblinTinkererStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("RocketBoots");
        Add("Ruler");
        Add("TinkerersWorkshop");
        Add("GrapplingHook");
        Add("Toolbelt");
        Add("SpikyBall");
        Add("RubblemakerSmall");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 8: Mechanic.</summary>
    public static List<string> BuildMechanicStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("Wrench");
        Add("BlueWrench");
        Add("GreenWrench");
        Add("YellowWrench");
        Add("WireCutter");
        Add("Wire");
        Add("Lever");
        Add("Switch");
        Add("RedPressurePlate");
        Add("GreenPressurePlate");
        Add("GrayPressurePlate");
        Add("BrownPressurePlate");
        Add("BluePressurePlate");
        Add("YellowPressurePlate");
        Add("OrangePressurePlate");
        Add("ProjectilePressurePad");
        Add("BoosterTrack");
        Add("Actuator");
        Add("Teleporter");
        Add("WirePipe");
        Add("PixelBox");
        Add("LaserRuler");
        Add("MechanicalLens");
        Add("EngineeringHelmet");
        Add("WireBulb");
        Add("Timer5Second");
        Add("Timer3Second");
        Add("Timer1Second");
        Add("TimerOneHalfSecond");
        Add("TimerOneFourthSecond");
        if (ZoneGraveyard(main)) Add("SpectreGoggles");
        // Vanilla Angler (NPC 369) + odd moon phase (1/3/5/7) adds Mechanic's Rod.
        if (HasTownNpc(main, "Angler") && (MoonPhase(main) & 1) == 1) Add("MechanicsRod");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 5: Clothier.</summary>
    public static List<string> BuildClothierStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool day = IsDay(main);
        Add("BlackThread");
        Add("PinkThread");
        if (day) Add("SummerHat");
        int phase = MoonPhase(main);
        if (phase == 0)
        {
            Add("PlumbersShirt");
            Add("PlumbersPants");
            if (!day)
            {
                Add("WhiteTuxedoShirt");
                Add("WhiteTuxedoPants");
            }
        }
        else if (phase == 1)
        {
            Add("TheDoctorsShirt");
            Add("TheDoctorsPants");
        }
        Add("FamiliarShirt");
        Add("FamiliarPants");
        Add("FamiliarWig");
        // Vanilla NPC.downedClown (Blood Moon Clown, NPC 109) unlocks the Clown outfit.
        if (main?.IsBossDefeated("Clown") == true)
        {
            Add("ClownHat");
            Add("ClownShirt");
            Add("ClownPants");
        }
        if (BloodMoon(main))
        {
            Add("MimeMask");
            if (!day)
            {
                Add("FallenTuxedoShirt");
                Add("FallenTuxedoPants");
            }
        }
        if (DownedAncientCultist(main))
        {
            if (day)
            {
                Add("WhiteLunaticHood");
                Add("WhiteLunaticRobe");
            }
            else
            {
                Add("BlueLunaticHood");
                Add("BlueLunaticRobe");
            }
        }
        if (HasTownNpc(main, "TaxCollector"))
        {
            Add("TaxCollectorHat");
            Add("TaxCollectorSuit");
            Add("TaxCollectorPants");
        }
        if (ZoneGraveyard(main))
        {
            Add("UndertakerHat");
            Add("UndertakerCoat");
            Add("FuneralHat");
            Add("FuneralCoat");
            Add("FuneralPants");
            Add("TragicUmbrella");
            Add("VictorianGothHat");
            Add("VictorianGothDress");
        }
        if (ZoneSnow(main)) Add("Beanie");
        if (Halloween(main)) Add("GuyFawkesMask");
        // Vanilla Chest.SetupShop case 5 hardmode moon-phase outfit variants.
        if (Hardmode(main))
        {
            switch (MoonPhase(main))
            {
                case 2: Add("TamOShanter"); break;
                case 3:
                    Add("GraduationCapBlue");
                    Add("GraduationGownBlue");
                    break;
                case 4:
                    Add("Tiara");
                    Add("PrincessDress");
                    break;
                case 5:
                    Add("GraduationCapMaroon");
                    Add("GraduationGownMaroon");
                    break;
                case 6:
                    Add("CowboyHat");
                    Add("CowboyJacket");
                    Add("CowboyPants");
                    break;
                case 7:
                    Add("GraduationCapBlack");
                    Add("GraduationGownBlack");
                    break;
            }
        }
        // Vanilla Chest.SetupShop stock item selection is unrestricted by xMas outside stock (see SantaClaus).
        // NPC.downedFrost gates the Clothier day/night hat pair.
        if (main?.IsFrostLegionDefeated() == true)
            Add(day ? "BallaHat" : "GangstaHat");
        if (Halloween(main))
        {
            Add("ClothierJacket");
            Add("ClothierPants");
        }
        if (main?.WorldEvents?.IsPartyActive == true)
        {
            Add("PartyBundleOfBalloonsAccessory");
            Add("PartyBalloonAnimal");
            Add("FlowerBoyHat");
            Add("FlowerBoyShirt");
            Add("FlowerBoyPants");
        }
        if (stock.Count < 38 && GolferScore(main) >= 2000) Add("HunterCloak");
        Add("PlacePainting");
        if (stock.Count < 38) Add("PaintingRPlace2023");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 7: Wizard.</summary>
    public static List<string> BuildWizardStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("CrystalBall");
        Add("IceRod");
        Add("GreaterManaPotion");
        Add("Bell");
        Add("Harp");
        Add("SpellTome");
        Add("Book");
        Add("MusicBox");
        Add("EmptyDropper");
        if (Hardmode(main) && BloodMoon(main)) Add("DeadCellsKillingDeck");
        if (Halloween(main)) Add("WizardsHat");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 11: Steampunker.</summary>
    public static List<string> BuildSteampunkerStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool hardmode = Hardmode(main);
        // Normal (non-remix) world always stocks the Clentaminator.
        Add("Clentaminator");
        // Hardmode moon phase >= 4 replaces the outfit with the Jetpack.
        if (hardmode && MoonPhase(main) >= 4)
        {
            Add("Jetpack");
        }
        else
        {
            Add("SteampunkHat");
            Add("SteampunkShirt");
            Add("SteampunkPants");
        }
        if (DownedGolem(main)) Add("SteampunkWings");
        if (hardmode) Add("StaticHook");
        Add("LogicGate_AND");
        Add("LogicGate_OR");
        Add("LogicGate_XOR");
        Add("LogicGate_NAND");
        Add("LogicGate_NOR");
        Add("LogicGate_NXOR");
        Add("LogicGateLamp_On");
        Add("LogicGateLamp_Off");
        Add("LogicGateLamp_Faulty");
        Add("ConveyorBeltLeft");
        Add("ConveyorBeltRight");
        Add("BlendOMatic");
        if (DownedBoss1(main) && DownedBoss2(main) && DownedBoss3(main)) Add("SteampunkBoiler");
        Add(Crimson ? "FleshCloningVaat" : "LesionStation");
        if (ZoneGraveyard(main)) Add("BoneWelder");
        if (ZoneJungle(main)) Add("HoneyDispenser");
        if (ZoneJungle(main) && DownedGolem(main)) Add("LihzahrdFurnace");
        if (ZoneSnow(main)) Add("IceMachine");
        if (ZoneSkyHeight(main)) Add("SkyMill");
        if (main?.WorldEvents?.IsSolarEclipse == true || BloodMoon(main))
            Add(Crimson ? "RedSolution" : "PurpleSolution");
        else if (ZoneHallow(main))
            Add("BlueSolution");
        else
            Add("GreenSolution");
        if (DownedMoonLord(main))
        {
            Add("SandSolution");
            Add("SnowSolution");
            Add("DirtSolution");
        }
        if (hardmode)
        {
            Add("Cog");
            Add("SteampunkMinecart");
        }
        if (Halloween(main)) Add("SteampunkGoggles");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 23: Zoologist (BestiaryGirl).</summary>
    public static List<string> BuildBestiaryGirlStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        float pct = BestiaryCompletion(main);
        bool hardmode = Hardmode(main);
        if (BestiaryGirlFairyTorchAvailable(main)) Add("FairyGlowstick");
        Add("DontHurtCrittersBook");
        // Moon phase 0 at night adds The Werewolf; ear/tail accessory rotates by phase.
        if (MoonPhase(main) == 0 && !IsDay(main)) Add("TheWerewolf");
        if (pct >= 0.45f) Add("PaintingKaguya");
        if (pct >= 0.1f) Add("SquirrelHook");
        // Vanilla BlandWhip (4672) is registered here as LeatherWhip.
        if (pct >= 0.03f) Add("LeatherWhip");
        Add("LicenseCat");
        if (pct >= 0.25f) Add("LicenseDog");
        if (pct >= 0.45f) Add("LicenseBunny");
        if (pct >= 0.3f) Add("VanityTreeSakuraSeed");
        if (pct >= 0.3f) Add("VanityTreeYellowWillowSeed");
        if (DownedTowerSolar(main)) Add("KiteCrawltipede");
        if (pct >= 0.1f) Add("KiteKoi");
        if (pct >= 0.3f) Add("CritterShampoo");
        if (pct >= 0.25f) Add("MolluskWhistle");
        if (pct >= 0.3f) Add("PaintedHorseSaddle");
        if (pct >= 0.3f) Add("MajesticHorseSaddle");
        if (pct >= 0.3f) Add("DarkHorseSaddle");
        if (pct >= 0.3f && hardmode) Add("JoustingLance");
        if (pct >= 0.25f) Add("DiggingMoleMinecart");
        if (pct >= 0.4f) Add("RabbitOrder");
        if (hardmode && BloodMoon(main)) Add("FullMoonSqueakyToy");
        if (DownedPlantera(main)) Add("MudBud");
        if (pct >= 0.5f) Add("TreeGlobe");
        if (pct >= 0.5f) Add("WorldGlobe");
        if (pct >= 0.5f) Add("MoonGlobe");
        if (pct >= 0.5f) Add("LightningCarrot");
        if (pct >= 0.7f) Add("BallOfFuseWire");
        if (pct >= 1f) Add("TeleportationPylonVictory");
        if (main?.WorldEvents?.IsPartyActive == true) Add("DeadCellsSwarmGrenade");
        // Vanilla moon-phase animal ears/tail pair. Vampire seed Torch stock is absent.
        switch (MoonPhase(main))
        {
            case 0:
            case 1:
                Add("DogEars");
                Add("DogTail");
                break;
            case 2:
            case 3:
                Add("FoxEars");
                Add("FoxTail");
                break;
            case 4:
            case 5:
                Add("LizardEars");
                Add("LizardTail");
                break;
            default:
                Add("BunnyEars");
                Add("BunnyTail");
                break;
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 22: Golfer.</summary>
    public static List<string> BuildGolferStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        int score = GolferScore(main);
        Add("GolfClubStoneIron");
        Add("GolfClubWoodDriver");
        Add("GolfClubBronzeWedge");
        Add("GolfClubRustyPutter");
        Add("GolfCupFlagWhite");
        Add("GolfCupFlagRed");
        Add("GolfCupFlagGreen");
        Add("GolfCupFlagBlue");
        Add("GolfCupFlagYellow");
        Add("GolfCupFlagPurple");
        if (score >= 500)
        {
            Add("GolfClubIron");
            Add("GolfClubDriver");
            Add("GolfClubWedge");
            Add("GolfClubPutter");
        }
        Add("GolfTee");
        Add("GolfBall");
        Add("GolfWhistle");
        Add("GolfCup");
        Add("ArrowSign");
        Add("PaintedArrowSign");
        if (score > 1000)
        {
            Add("GolfClubMythrilIron");
            Add("GolfClubPearlwoodDriver");
            Add("GolfClubGoldWedge");
            Add("GolfClubLeadPutter");
        }
        Add("GolfHat");
        Add("GolfVisor");
        Add("GolfShirt");
        Add("GolfPants");
        Add("LawnMower");
        if (score > 500) Add("GolfChest");
        if (score > 2000)
        {
            Add("GolfClubTitaniumIron");
            Add("GolfClubChlorophyteDriver");
            Add("GolfClubDiamondWedge");
            Add("GolfClubShroomitePutter");
            if (DownedBoss3(main)) Add("GolfCart");
        }
        if (score > 500) Add("GolfTrophyBronze");
        if (score >= 1000) Add("GolfTrophySilver");
        if (score >= 2000) Add("GolfTrophyGold");
        if (score >= 2000)
        {
            switch (MoonPhase(main))
            {
                case 0:
                case 1:
                    Add("GolfPainting1");
                    break;
                case 2:
                case 3:
                    Add("GolfPainting2");
                    break;
                case 4:
                case 5:
                    Add("GolfPainting3");
                    break;
                default:
                    Add("GolfPainting4");
                    break;
            }
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 14: Cyborg.</summary>
    public static List<string> BuildCyborgStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool hardmode = Hardmode(main);
        bool day = IsDay(main);
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool martians = main?.IsMartianMadnessDefeated() == true;
        Add("RocketI");
        if (BloodMoon(main)) Add("RocketII");
        if (!day || eclipse) Add("RocketIII");
        if (eclipse) Add("RocketIV");
        if (martians)
        {
            Add("ClusterRocketI");
            if (BloodMoon(main) || eclipse) Add("ClusterRocketII");
        }
        if (hardmode)
        {
            Add("DryRocket");
            Add("ProximityMineLauncher");
            Add("Nanites");
            Add("JimsDroneVisor");
            Add("JimsDrone");
            Add("RemoteControlCar");
        }
        Add("CRTMonolith");
        Add("RetroMonolith");
        if (ZoneGraveyard(main))
        {
            Add("SpectreGoggles");
            Add("EchoBlock");
        }
        if (Halloween(main))
        {
            Add("CyborgHelmet");
            Add("CyborgShirt");
            Add("CyborgPants");
        }
        if (martians)
        {
            Add("HiTekSunglasses");
            Add("NightVisionHelmet");
        }
        if (HasPlayerItem(main, "PortalGun") || HasPlayerItem(main, "PortalGunStation"))
            Add("PortalGunStation");
        Add("ToyBreakerBlock");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 13: Party Girl.</summary>
    public static List<string> BuildPartyGirlStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool day = IsDay(main);
        bool hardmode = Hardmode(main);
        int score = GolferScore(main);
        Add("BeachBall");
        if (score >= 500) Add("Football");
        Add("ConfettiGun");
        Add("SmokeBomb");
        if (day) Add("BubbleMachine");
        else Add("FogMachine");
        Add("Confetti");
        Add("BubbleWand");
        Add("LavaLamp");
        Add("PlasmaLamp");
        Add("FireworksBox");
        Add("FireworkFountain");
        Add("PartyMinecart");
        Add("KiteSpectrum");
        if (ZoneGraveyard(main)) Add("ReleaseDoves");
        if (main?.WorldEvents?.LanternNightActive == true) Add("ReleaseLantern");
        if (HasPlayerItem(main, "PartyGirlGrenade")) Add("PartyGirlGrenade");
        if (HasTownNpc(main, "Pirate")) Add("ConfettiCannon");
        if (DownedGolem(main)) Add("FireworksLauncher");
        if (hardmode)
        {
            Add("Bubble");
            Add("SmokeBlock");
            Add("RedRocket");
            Add("GreenRocket");
            Add("BlueRocket");
            Add("YellowRocket");
        }
        Add("PogoStick");
        Add("PartyMonolith");
        Add("PartyHat");
        Add("SillyBalloonMachine");
        if (main?.WorldEvents?.IsPartyActive == true)
        {
            Add("PartyPresent");
            Add("Pigronata");
            Add("SillyStreamerBlue");
            Add("SillyStreamerGreen");
            Add("SillyStreamerPink");
            Add("SillyBalloonPurple");
            Add("SillyBalloonGreen");
            Add("SillyBalloonPink");
            Add("SillyBalloonTiedGreen");
            Add("SillyBalloonTiedPurple");
            Add("SillyBalloonTiedPink");
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 10: Truffle.</summary>
    public static List<string> BuildTruffleStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        if (DownedAnyMech(main))
        {
            Add("MushroomSpear");
            Add("Hammush");
        }
        Add("MushroomCap");
        if (DownedPlantera(main)) Add("Autohammer");
        Add("StrangeGlowingMushroom");
        Add("MySon");
        // Normal (non-remix) worlds always stock the Dark Blue Solution.
        Add("DarkBlueSolution");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 16: Witch Doctor.</summary>
    public static List<string> BuildWitchDoctorStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool day = IsDay(main);
        bool hardmode = Hardmode(main);
        bool jungle = ZoneJungle(main);
        bool plantera = DownedPlantera(main);
        Add("ImbuingStation");
        Add("Blowgun");
        if (HasTownNpc(main, "Wizard")) Add("BewitchingTable");
        if (jungle) Add("GiantTiki");
        if (!day) Add("PygmyNecklace");
        if (hardmode && plantera)
        {
            Add("TikiMask");
            Add("TikiShirt");
            Add("TikiPants");
            if (jungle) Add("HerculesBeetle");
            Add("VialofVenom");
        }
        if (hardmode && jungle)
        {
            Add("TikiTotem");
            if (!day && plantera) Add("LeafWings");
        }
        Add("PureWaterFountain");
        Add("DesertWaterFountain");
        Add("JungleWaterFountain");
        Add("IcyWaterFountain");
        Add("CorruptWaterFountain");
        Add("CrimsonWaterFountain");
        Add("HallowedWaterFountain");
        Add("BloodWaterFountain");
        Add("CavernFountain");
        Add("OasisFountain");
        if (HasPlayerItem(main, "StakeLauncher")) Add("Stake");
        if (HasPlayerItem(main, "Stynger")) Add("StyngerBolt");
        if (Halloween(main)) Add("Cauldron");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 17: Pirate.</summary>
    public static List<string> BuildPirateStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("Cannon");
        Add("Cannonball");
        Add("PirateHat");
        Add("PirateShirt");
        Add("PiratePants");
        Add("Sail");
        if (ZoneGraveyard(main)) Add("JellyfishBlock");
        if (ZoneBeach(main)) Add("ParrotCracker");
        if (Hardmode(main) && DownedAnyMech(main) && HasTownNpc(main, "PartyGirl")) Add("BunnyCannon");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 18: Stylist.</summary>
    public static List<string> BuildStylistStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        bool day = IsDay(main);
        bool hardmode = Hardmode(main);
        var player = main?.Player;
        Add("HairDyeRemover");
        Add("DepthHairDye");
        if ((player?.HealthMax ?? 100) >= 400) Add("LifeHairDye");
        if ((player?.ManaMax ?? 20) >= 200) Add("ManaHairDye");
        if ((player?.TotalCopperCoins ?? 0L) >= 1000000L) Add("MoneyHairDye");
        // Vanilla pattern: even phases during day, odd phases at night.
        if ((MoonPhase(main) % 2 == 0) == day) Add("TimeHairDye");
        // Chest.SetupShop case 18: TeamHairDye needs a non-zero team on a multiplayer client.
        if (player != null && player.Team != 0 && main?.Network?.IsClient == true) Add("TeamHairDye");
        if (hardmode) Add("BiomeHairDye");
        if (HasTownNpc(main, "PartyGirl")) Add("PartyHairDye");
        if (hardmode && DownedBoss1(main) && DownedBoss2(main) && DownedBoss3(main)) Add("RainbowHairDye");
        if (hardmode && DownedAnyMech(main)) Add("SpeedHairDye");
        if (hardmode && main?.IsMartianMadnessDefeated() == true)
        {
            Add("MartianHairDye");
            Add("TwilightHairDye");
        }
        Add("WilsonBeardShort");
        if (ZoneGraveyard(main)) Add("PrettyMirror");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 15: Painter.</summary>
    public static List<string> BuildPainterStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("Paintbrush");
        Add("PaintRoller");
        Add("PaintScraper");
        Add("RedPaint");
        Add("OrangePaint");
        Add("YellowPaint");
        Add("LimePaint");
        Add("GreenPaint");
        Add("TealPaint");
        Add("CyanPaint");
        Add("SkyBluePaint");
        Add("BluePaint");
        Add("PurplePaint");
        Add("VioletPaint");
        Add("PinkPaint");
        Add("BlackPaint");
        Add("GrayPaint");
        Add("WhitePaint");
        Add("BrownPaint");
        if (Hardmode(main))
        {
            Add("ShadowPaint");
            Add("NegativePaint");
        }
        if (ZoneGraveyard(main))
        {
            Add("GlowPaint");
            if (DownedPlantera(main) || HasTownNpc(main, "Mechanic")) Add("EchoCoating");
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 25: Painter "Decor" second shop.</summary>
    public static List<string> BuildPainterDecorStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        // Main.xMas Christmas wallpapers (1948..1957) are absent.
        Add("BubbleWallpaper");
        Add("CopperPipeWallpaper");
        Add("DuckyWallpaper");
        Add("FancyGreyWallpaper");
        Add("IceFloeWallpaper");
        Add("MusicWallpaper");
        Add("PurpleRainWallpaper");
        Add("RainbowWallpaper");
        Add("SparkleStoneWallpaper");
        Add("StarlitHeavenWallpaper");
        if (!ZoneGraveyard(main))
        {
            Add("Daylight");
            switch (MoonPhase(main))
            {
                case 0:
                case 1:
                    Add("FirstEncounter");
                    break;
                case 2:
                case 3:
                    Add("GoodMorning");
                    break;
                case 4:
                case 5:
                    Add("UndergroundReward");
                    break;
                default:
                    Add("ThroughtheWindow");
                    break;
            }
        }
        if (ShoppingZoneForest(main)) Add("Purity");
        if (Crimson) Add("DeadlandComesAlive");
        if (ZoneCorrupt(main)) Add("LightlessChasms");
        if (ZoneHallow(main)) Add("TheLandofDeceivingLooks");
        if (ZoneJungle(main)) Add("DoNotStepontheGrass");
        if (ZoneSnow(main))
        {
            Add("WinterAtVaringskollen");
            Add("ColdWatersintheWhiteLand");
        }
        if (ZoneDesert(main)) Add("SecretoftheSands");
        if (BloodMoon(main)) Add("EvilPresence");
        if (!ZoneGraveyard(main))
        {
            if (ZoneSkyHeight(main)) Add("PlaceAbovetheClouds");
            if (ZoneSkyHeight(main) && Hardmode(main)) Add("SkyGuardian");
        }
        if (main?.WorldEvents?.IsThunderstorm == true) Add("Thunderbolt");
        if (ZoneGraveyard(main))
        {
            Add("Nevermore");
            Add("Reborn");
            Add("Graveyard");
            Add("GhostManifestation");
            Add("WickedUndead");
            Add("HailtotheKing");
            Add("BloodyGoblet");
            Add("StillLife");
        }
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 24: Princess.</summary>
    public static List<string> BuildPrincessStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("RoyalTiara");
        Add("RoyalDressTop");
        Add("RoyalDressBottom");
        Add("RoyalScepter");
        Add("GlassSlipper");
        Add("PrinceUniform");
        Add("PrincePants");
        Add("PrinceCape");
        Add("PottedCrystalPlantFern");
        Add("PottedCrystalPlantSpiral");
        Add("PottedCrystalPlantTeardrop");
        Add("PottedCrystalPlantTree");
        Add("Princess64");
        Add("PaintingOfALass");
        Add("DarkSideHallow");
        Add("PrincessStyle");
        Add("SuspiciouslySparkly");
        Add("TerraBladeChronicles");
        if (DownedSlimeKing(main) && BossDefeated(main, "QueenSlime")) Add("RoyalRomance");
        if (Hardmode(main) && DownedMoonLord(main)) Add("MusicBoxCredits");
        // Main.tenthAnniversaryWorld special stock block is absent.
        Add("BerniePetItem");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 9: Santa Claus.</summary>
    public static List<string> BuildSantaClausStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("SantaHat");
        Add("SantaShirt");
        Add("SantaPants");
        Add("RedLight");
        Add("GreenLight");
        Add("BlueLight");
        // Vanilla ItemID 1873..1905 Christmas trees, toppers, garlands, bulbs and lights.
        Add("ChristmasTree");
        Add("StarTopper1");
        Add("StarTopper2");
        Add("StarTopper3");
        Add("BowTopper");
        Add("WhiteGarland");
        Add("WhiteAndRedGarland");
        Add("RedGardland");
        Add("RedAndGreenGardland");
        Add("GreenGardland");
        Add("GreenAndWhiteGarland");
        Add("MulticoloredBulb");
        Add("RedBulb");
        Add("YellowBulb");
        Add("GreenBulb");
        Add("RedAndGreenBulb");
        Add("YellowAndGreenBulb");
        Add("RedAndYellowBulb");
        Add("WhiteBulb");
        Add("WhiteAndRedBulb");
        Add("WhiteAndYellowBulb");
        Add("WhiteAndGreenBulb");
        Add("MulticoloredLights");
        Add("RedLights");
        Add("GreenLights");
        Add("BlueLights");
        Add("YellowLights");
        Add("RedAndYellowLights");
        Add("RedAndGreenLights");
        Add("YellowAndGreenLights");
        Add("BlueAndGreenLights");
        Add("RedAndBlueLights");
        Add("BlueAndYellowLights");
        return stock;
    }

    /// <summary>Vanilla Chest.SetupShop case 20: Skeleton Merchant rotating moon-phase stock.</summary>
    public static List<string> BuildSkeletonMerchantStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        int phase = MoonPhase(main);
        bool day = IsDay(main);
        bool hardmode = Hardmode(main);

        // First rotating slot: one per moon phase (normal non-remix world).
        switch (phase)
        {
            case 0: Add("WoodenBoomerang"); break;
            case 1: Add("Umbrella"); break;
            case 2: Add("WandOfSparking"); break;
            case 3: Add("PortableStool"); break;
            case 4: Add("Aglet"); break;
            case 5: Add("ClimbingClaws"); break;
            case 6: Add("CordageGuide"); break;
            default: Add("Radar"); break;
        }
        if (phase % 2 == 0) Add("StrangeBrew");
        else Add("LesserHealingPotion");
        if (phase % 2 != 0 && hardmode) Add("HealingPotion");

        if (!day || phase == 0)
        {
            Add("SpelunkerGlowstick");
            if (HasPlayerItem(main, "FlareGun")) Add("SpelunkerFlare");
        }
        else
        {
            Add("Glowstick");
        }
        Add(SkeletonMerchantSellsBoneTorch(main) ? "BoneTorch" : "Torch");
        Add(phase is 0 or 1 or 4 or 5 ? "BoneArrow" : "WoodenArrow");
        switch (phase % 4)
        {
            case 0: Add("BlueCounterweight"); break;
            case 1: Add("RedCounterweight"); break;
            case 2: Add("PurpleCounterweight"); break;
            default: Add("GreenCounterweight"); break;
        }
        if (phase is 1 or 2) Add("RollerSkatesGreenMountItem");
        else if (phase is 3 or 5) Add("RollerSkatesClassicMountItem");
        else if (phase is 6 or 7) Add("RollerSkatesPartyMountItem");
        Add("Bomb");
        Add("Rope");
        if (hardmode)
        {
            Add("Gradient");
            Add("YoYoGlove");
            if (DownedAnyMech(main)) Add("MagicString");
            if (BloodMoon(main)) Add("SlapHand");
        }
        if (phase == 0 && !day) Add("MagicLantern");
        // Vanilla checks !player.ateArtisanBread; Artisan Loaf consumption is not
        // implemented yet, so the flag is always false (phase 3..5 always offered).
        if (phase is 3 or 4 or 5) Add("ArtisanLoaf");
        return stock;
    }

    private sealed class TravelShopCache
    {
        public int Seed;
        public bool Generated;
        public List<string> BaseStock = [];
    }

    private static readonly ConditionalWeakTable<Main, TravelShopCache> TravelShopCaches = new();

    private static TravelShopContext BuildTravelShopContext(Main? main)
    {
        return new TravelShopContext
        {
            Hardmode = Hardmode(main),
            ExpertMode = main?.IsExpertOrMaster == true,
            PeddlersSatchelUsed = false, // NPC.peddlersSatchelWasUsed has no Player use hook yet.
            // Reflection keeps this context buildable on clean baselines predating the
            // Tenth Anniversary WorldPlan flag; main resolves the real boolean.
            TenthAnniversaryWorld = typeof(WorldPlan)
                .GetProperty("TenthAnniversaryWorld", BindingFlags.Public | BindingFlags.Static)?
                .GetValue(null) is true,
            GetGoodWorld = WorldPlan.GetGoodWorld,
            DontStarveWorld = false, // Dont Starve seed flag is not modeled in WorldPlan.
            PlayerLuck = main?.Player?.Luck ?? 0f,
            DownedMoonLord = DownedMoonLord(main),
            DownedMartians = main?.IsMartianMadnessDefeated() == true,
            DownedFrost = main?.IsFrostLegionDefeated() == true,
            DownedDeerclops = BossDefeated(main, "Deerclops"),
            DownedSlimeKing = DownedSlimeKing(main),
            DownedBoss1 = DownedBoss1(main),
            DownedBoss2 = DownedBoss2(main),
            DownedBoss3 = DownedBoss3(main),
            DownedQueenBee = BossDefeated(main, "QueenBee"),
            DownedMechBoss1 = BossDefeated(main, "TheDestroyer"),
            DownedMechBoss2 = BossDefeated(main, "TheTwins"),
            DownedMechBoss3 = BossDefeated(main, "SkeletronPrime"),
            ShadowOrbSmashed = false, // WorldGen.shadowOrbSmashed is not tracked yet.
        };
    }

    /// <summary>Regression hook exposing the live world context consumed by Traveling Merchant stock.</summary>
    public static TravelShopContext BuildTravelShopContextForTest(Main? main) => BuildTravelShopContext(main);

    /// <summary>Test-only world seed flag setter for Traveling Merchant context wiring.</summary>
    public static void SetTravelShopWorldFlagsForTest(bool getGood, bool tenthAnniversary)
    {
        var six = typeof(WorldPlan).GetMethod("SetSpecialSeedFlags",
            new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool) });
        if (six != null)
        {
            six.Invoke(null, new object[] { false, getGood, false, false, false, tenthAnniversary });
            return;
        }
        var four = typeof(WorldPlan).GetMethod("SetSpecialSeedFlags",
            new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool) });
        four?.Invoke(null, new object[] { false, getGood, false, false });
    }

    private static bool HasPalworldCarriedItem(Main? main)
    {
        foreach (string id in TravelingMerchantShop.PalworldBonusCarriedItems)
            if (HasPlayerItem(main, id)) return true;
        return false;
    }

    /// <summary>
    /// Vanilla Chest.SetupShop case 19 + Chest.SetupTravelShop: Main.travelShop is rolled
    /// once per merchant visit, and the Palworld armor pair is prepended at shop-open time
    /// while the player carries one of the crossover companion items.
    /// </summary>
    public static List<string> BuildTravellingMerchantStock(Main? main)
    {
        int seed = main?.TravelShopSeedOverrideForTest is int seedOverride && seedOverride >= 0
            ? seedOverride : unchecked((int)(main?.WorldSeed ?? 0u));
        List<string> baseStock;
        if (main == null)
        {
            baseStock = TravelingMerchantShop.GenerateStock(seed, BuildTravelShopContext(null));
        }
        else
        {
            var cache = TravelShopCaches.GetValue(main, _ => new TravelShopCache());
            if (!cache.Generated || cache.Seed != seed)
            {
                cache.Seed = seed;
                cache.BaseStock = TravelingMerchantShop.GenerateStock(seed, BuildTravelShopContext(main));
                cache.Generated = true;
            }
            baseStock = cache.BaseStock;
        }
        var stock = new List<string>(baseStock.Count + TravelingMerchantShop.PalworldBonusStock.Length);
        if (HasPalworldCarriedItem(main))
            stock.AddRange(TravelingMerchantShop.PalworldBonusStock);
        stock.AddRange(baseStock);
        return stock;
    }

    public static void ResetTravellingMerchantStockCache(Main? main)
    {
        if (main != null) TravelShopCaches.Remove(main);
    }

    /// <summary>Vanilla Chest.SetupShop case 12: Dye Trader.</summary>
    public static List<string> BuildDyeTraderStock(Main? main)
    {
        var stock = new List<string>();
        void Add(string id) => stock.Add(id);
        Add("DyeVat");
        Add("EasterBlock");
        if (Halloween(main))
        {
            Add("DyeTraderTurban");
            Add("DyeTraderRobe");
        }
        Add("SilverDye");
        Add("BrownDye");
        if (main?.Network?.IsClient == true) Add("TeamDye");
        if (MoonPhase(main) == 0)
        {
            Add("ShadowDye");
            Add("NegativeDye");
        }
        if (!IsDay(main) && BloodMoon(main)) Add("BloodbathDye");
        if (ZoneGraveyard(main)) Add("FogboundDye");
        return stock;
    }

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
