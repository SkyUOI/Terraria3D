using System;
using System.Collections.Generic;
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
