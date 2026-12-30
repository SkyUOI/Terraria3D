using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Terraria3D.entities.npcs;

namespace Terraria3D.items;

public readonly record struct AnglerReward(string ItemId, int Amount);

/// <summary>
/// Vanilla Terraria 1.4.5.8 Angler daily quest data: Main.anglerQuestItemNetIDs[41],
/// Main.AnglerQuestSwap eligibility rules, Town.AnglerQuestText dialogue, quest-fish
/// catch probing (Projectile.FishingCheck_ProbeForQuestFish) and Player.GetAnglerReward
/// reward rolls (main reward / decoration / money / bait).
/// The active fish and daily quest completion are persisted next to world_state.json as
/// angler_quest.json (mirrors the existing bartender_progress.json world data file).
/// </summary>
public static class AnglerQuestSystem
{
    public static readonly int[] QuestFishIds =
    [
        2450, 2451, 2452, 2453, 2454, 2455, 2456, 2457, 2458, 2459,
        2460, 2461, 2462, 2463, 2464, 2465, 2466, 2467, 2468, 2469,
        2470, 2471, 2472, 2473, 2474, 2475, 2476, 2477, 2478, 2479,
        2480, 2481, 2482, 2483, 2484, 2485, 2486, 2487, 2488, 4393,
        4394,
    ];

    public static readonly string[] QuestFishNames =
    [
        "Batfish", "BumblebeeTuna", "Catfish", "Cloudfish", "Cursedfish", "Dirtfish",
        "DynamiteFish", "EaterofPlankton", "FallenStarfish", "TheFishofCthulu",
        "Fishotron", "Harpyfish", "Hungerfish", "Ichorfish", "Jewelfish",
        "MirageFish", "MutantFlinxfin", "Pengfish", "Pixiefish", "Spiderfish",
        "TundraTrout", "UnicornFish", "GuideVoodooFish", "Wyverntail", "ZombieFish",
        "AmanitaFungifin", "Angelfish", "BloodyManowar", "Bonefish", "Bunnyfish",
        "CapnTunabeard", "Clownfish", "DemonicHellfish", "Derpfish", "Fishron",
        "InfectedScabbardfish", "Mudfish", "Slimefish", "TropicalBarracuda",
        "ScarabFish", "ScorpioFish",
    ];

    public sealed class QuestState
    {
        public int Day { get; set; }
        public int QuestsFinished { get; set; }
        public int QuestIndex { get; set; }
        public bool FinishedToday { get; set; }
        public double LastMinutes { get; set; }

        [JsonIgnore]
        public bool Initialized { get; set; }
    }

    private static readonly ConditionalWeakTable<Main, QuestState> States = new();

    private static string PathFor(string? worldName) =>
        string.IsNullOrEmpty(worldName)
            ? string.Empty
            : System.IO.Path.Combine(WorldFile.GetWorldDataPath(worldName), "angler_quest.json");

    private static QuestState GetState(Main main)
    {
        var state = States.GetValue(main, _ => new QuestState());
        if (!state.Initialized)
            LoadState(main, state);
        return state;
    }

    public static void Load(Main? main)
    {
        if (main == null) return;
        var state = States.GetValue(main, _ => new QuestState());
        LoadState(main, state);
    }

    private static void LoadState(Main main, QuestState state)
    {
        state.LastMinutes = main.DayCycleNode?.Minutes ?? 0.0;
        string path = PathFor(main.WorldName);
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<QuestState>(File.ReadAllText(path));
                if (loaded != null && loaded.QuestIndex >= 0 && loaded.QuestIndex < QuestFishIds.Length)
                {
                    state.Day = Math.Max(0, loaded.Day);
                    state.QuestsFinished = Math.Max(0, loaded.QuestsFinished);
                    state.QuestIndex = loaded.QuestIndex;
                    state.FinishedToday = loaded.FinishedToday;
                    state.Initialized = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[Angler] Could not read angler quest progress: {ex.Message}");
            }
        }
        SwapQuest(main, state, advanceDay: false, save: false);
        state.Initialized = true;
    }

    public static void Save(Main? main)
    {
        if (main == null) return;
        var state = GetState(main);
        string path = PathFor(main.WorldName);
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            Directory.CreateDirectory(WorldFile.GetWorldDataPath(main.WorldName));
            File.WriteAllText(path, JsonSerializer.Serialize(state));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Angler] Could not save angler quest progress: {ex.Message}");
        }
    }

    /// <summary>Vanilla Main.UpdateTime_StartDay / Main.AnglerQuestSwap at 4:30 AM (minute 270).</summary>
    public static void Tick(Main? main)
    {
        if (main == null) return;
        var state = GetState(main);
        double current = main.DayCycleNode?.Minutes ?? 0.0;
        if (state.LastMinutes < 270.0 && current >= 270.0)
            SwapQuest(main, state, advanceDay: true, save: true);
        state.LastMinutes = current;
    }

    public static void ForceNextDayForTest(Main? main)
    {
        if (main == null) return;
        var state = GetState(main);
        SwapQuest(main, state, advanceDay: true, save: true);
        state.LastMinutes = main.DayCycleNode?.Minutes ?? 423.0;
    }

    public static bool SetActiveQuestForTest(Main? main, string fishName)
    {
        if (main == null) return false;
        int index = Array.IndexOf(QuestFishNames, fishName);
        if (index < 0) return false;
        var state = GetState(main);
        state.QuestIndex = index;
        state.FinishedToday = false;
        Save(main);
        return true;
    }

    private static void SwapQuest(Main main, QuestState state, bool advanceDay, bool save)
    {
        if (advanceDay) state.Day++;
        state.FinishedToday = false;
        bool hardMode = main.IsHardmode;
        bool crimson = BiomeDetector.WorldEvil == "Crimson";
        bool bossFlags = main.IsBossDefeated("EyeOfCthulhu") || main.IsBossDefeated("EaterOfWorlds") ||
            main.IsBossDefeated("BrainOfCthulhu") || main.IsBossDefeated("Skeletron") || hardMode ||
            main.IsBossDefeated("KingSlime") || main.IsBossDefeated("QueenBee");
        uint rng = unchecked((uint)main.WorldSeed * 747796405u + (uint)(state.Day + 1) * 2891336453u + 0xA16E2u);
        if (rng == 0) rng = 0x6D2B79F5u;
        int Next(int max)
        {
            if (max <= 1) return 0;
            unchecked
            {
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
            }
            return (int)(rng % (uint)max);
        }
        for (int attempt = 1; attempt <= 4096; attempt++)
        {
            int index = Next(QuestFishIds.Length);
            int id = QuestFishIds[index];
            bool invalid = false;
            if (id == 2454 && (!hardMode || crimson)) invalid = true;
            if (id == 2457 && crimson) invalid = true;
            if (id == 2462 && !hardMode) invalid = true;
            if (id == 2463 && (!hardMode || !crimson)) invalid = true;
            if (id == 2465 && !hardMode) invalid = true;
            if (id == 2468 && !hardMode) invalid = true;
            if (id == 2471 && !hardMode) invalid = true;
            if (id == 2473 && !hardMode) invalid = true;
            if (id == 2477 && !crimson) invalid = true;
            if (id == 2480 && !hardMode) invalid = true;
            if (id == 2483 && !hardMode) invalid = true;
            if (id == 2484 && !hardMode) invalid = true;
            if (id == 2485 && crimson) invalid = true;
            if ((id == 2476 || id == 2453 || id == 2473) && !bossFlags) invalid = true;
            if (!invalid)
            {
                state.QuestIndex = index;
                break;
            }
        }
        if (save) Save(main);
    }

    public static int QuestFishId(Main? main) => main == null ? 0 : QuestFishIds[GetState(main).QuestIndex];

    public static string ActiveQuestFishName(Main? main) =>
        main == null ? string.Empty : QuestFishNames[GetState(main).QuestIndex];

    public static int QuestsFinished(Main? main) => main == null ? 0 : GetState(main).QuestsFinished;

    public static bool IsFinishedToday(Main? main) => main != null && GetState(main).FinishedToday;

    public static int ActiveQuestFishId(Main? main) => main == null ? 0 : QuestFishIds[GetState(main).QuestIndex];

    private static bool HasAngler(Main main)
    {
        var tree = main.GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("npc"))
            if (node is Npc npc && GodotObject.IsInstanceValid(npc) && !npc.IsQueuedForDeletion() &&
                npc.TypeId == "Angler")
                return true;
        return false;
    }

    /// <summary>Vanilla Projectile.FishingCheck_ProbeForQuestFish.</summary>
    public static string? CanCatchQuestFish(Main? main, Player? player)
    {
        if (main == null || player == null) return null;
        var state = GetState(main);
        if (state.FinishedToday) return null;
        string fish = QuestFishNames[state.QuestIndex];
        if (player.Inventory.HasItem(fish)) return null;
        if (!HasAngler(main)) return null;
        return fish;
    }

    private static string FormatSpeech(Main main, string key, Npc? angler)
    {
        string text = TranslationServer.Translate(key).ToString();
        if (text == key) return text;
        string anglerName = angler != null && !string.IsNullOrEmpty(angler.GivenName)
            ? angler.GivenName
            : TranslationServer.Translate("Town.AnglerNames.Bobby").ToString();
        if (anglerName == "Town.AnglerNames.Bobby") anglerName = "Bobby";
        string worldName = string.IsNullOrEmpty(main.WorldName) ? "Terraria" : main.WorldName;
        return text.Replace("{Angler}", anglerName).Replace("{WorldName}", worldName);
    }

    public static string GetQuestDescription(Main main, Npc? angler = null)
    {
        string name = QuestFishNames[GetState(main).QuestIndex];
        return FormatSpeech(main, $"Town.AnglerQuestText.Quest_{name}", angler);
    }

    private static string SelectRandomLine(Main main, string category, int count, Npc? angler)
    {
        int index = GD.RandRange(1, count);
        return FormatSpeech(main, $"Town.AnglerQuestText.{category}_{index}", angler);
    }

    /// <summary>Vanilla Main.NPCChatText_DoAnglerQuest interaction text and hand-in.</summary>
    public static string HandleQuestInteraction(Main main, Player player, Npc angler)
    {
        var state = GetState(main);
        string fish = QuestFishNames[state.QuestIndex];
        if (!state.FinishedToday && player.Inventory.ConsumeItem(fish, 1))
        {
            state.QuestsFinished++;
            state.FinishedToday = true;
            var rewards = RollRewardsForPlayer(main, player, angler, state.QuestsFinished, fish);
            foreach (var reward in rewards)
                player.Inventory.AddItem(reward.ItemId, reward.Amount);
            Save(main);
            return SelectRandomLine(main, "TurnIn", 3, angler);
        }
        if (state.FinishedToday)
            return SelectRandomLine(main, "NoQuest", 5, angler);
        return GetQuestDescription(main, angler);
    }

    private static List<AnglerReward> RollRewardsForPlayer(
        Main main, Player player, Npc angler, int questsDone, string activeFish)
    {
        float rarity = AnglerQuestRewards.GetRarityMultiplier(questsDone);
        float priceAdjustment = NpcHappiness.Compute(player, angler).PriceAdjustment;
        rarity *= (priceAdjustment + 1f) / 2f;
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        int NextInt(int max) => max <= 1 ? 0 : (int)(rng.Randi() % (uint)max);
        double NextDouble() => rng.Randf();
        return AnglerQuestRewards.Roll(questsDone, rarity, activeFish,
            main.IsHardmode, main.IsExpertOrMaster, NextInt, NextDouble,
            id => player.Inventory.HasItem(id));
    }
}

/// <summary>Exact vanilla Player.GetAnglerReward_* roll order and reward tables.</summary>
public static class AnglerQuestRewards
{
    public static float GetRarityMultiplier(int questsDone)
    {
        float num;
        if (questsDone <= 50)
            num = 1f - questsDone * 0.01f;
        else if (questsDone <= 100)
            num = 0.5f - (questsDone - 50) * 0.005f;
        else if (questsDone > 150)
            num = 0.15f;
        else
            num = 0.25f - (questsDone - 100) * 0.002f;
        return num * 0.9f;
    }

    private static readonly string[] AccessoryPool =
    [
        "HighTestFishingLine", "AnglerEarring", "TackleBox", "FishermansGuide",
        "WeatherRadio", "Sextant", "FishingBobber",
    ];

    private static readonly string[] DecorationPool =
    [
        "LifePreserver", "ShipsWheel", "CompassRose", "WallAnchor", "PillaginMePixels",
        "TreasureMap", "GoldfishTrophy", "BunnyfishTrophy", "SwordfishTrophy",
        "SharkteethTrophy", "ShipInABottle", "SeaweedPlanter", "NotSoLostInParadise",
        "Crustography", "Fangs", "WhatLurksBelow", "CouchGag", "SilentFish", "TheDuke",
    ];

    public static List<AnglerReward> Roll(
        int questsDone,
        float rarityReduction,
        string? activeQuestFish,
        bool hardMode,
        bool expertMode,
        Func<int, int> nextInt,
        Func<double> nextDouble,
        Func<string, bool> ownsItem)
    {
        int RollInt(int max) => max <= 1 ? 0 : nextInt(max);

        var rewards = new List<AnglerReward>();
        void Add(string itemId, int amount = 1) => rewards.Add(new AnglerReward(itemId, amount));

        // Player.GetAnglerReward_MainReward.
        string mainItem = "";
        int mainAmount = 1;
        void SetMain(string id, int amount = 1) { mainItem = id; mainAmount = amount; }
        switch (questsDone)
        {
            case 5: SetMain("FuzzyCarrot"); break;
            case 10: SetMain("AnglerHat"); break;
            case 15: SetMain("AnglerVest"); break;
            case 20: SetMain("AnglerPants"); break;
            case 25: SetMain("BottomlessBucket"); break;
            case 30: SetMain("GoldenFishingRod"); break;
            default:
                {
                    if (activeQuestFish == "BumblebeeTuna" && hardMode)
                    {
                        SetMain(RollInt(2) == 0 ? "HoneyAbsorbantSponge" : "BottomlessHoneyBucket");
                        break;
                    }
                    if (activeQuestFish == "BumblebeeTuna" && !hardMode && RollInt(2) == 0)
                    {
                        SetMain(RollInt(2) == 0 ? "HoneyAbsorbantSponge" : "BottomlessHoneyBucket");
                        break;
                    }

                    float num = 1f;
                    for (int i = 0; i < 3; i++)
                        num *= 1f - 1f / (int)(40f * rarityReduction);
                    for (int j = 0; j < 3; j++)
                        num *= 1f - 1f / (int)(30f * rarityReduction);
                    num *= 1f - 1f / (int)(25f * rarityReduction);
                    float num2 = (1f - num) * 0.8f;

                    if (questsDone > 75 && RollInt((int)(250f * rarityReduction)) == 0) { SetMain("GoldenFishingRod"); break; }
                    if (hardMode && questsDone > 25 && RollInt((int)(100f * rarityReduction)) == 0) { SetMain("HotlineFishingHook"); break; }
                    if (hardMode && questsDone > 10 && RollInt((int)(70f * rarityReduction)) == 0) { SetMain("FinWings"); break; }
                    if (questsDone > 10 && RollInt((int)(70f * rarityReduction)) == 0) { SetMain("BottomlessBucket"); break; }
                    if (questsDone > 10 && RollInt((int)(70f * rarityReduction)) == 0) { SetMain("SuperAbsorbantSponge"); break; }
                    if (RollInt((int)(80f * rarityReduction)) == 0) { SetMain("GoldenBugNet"); break; }
                    if (RollInt((int)(60f * rarityReduction)) == 0) { SetMain("FishHook"); break; }
                    if (RollInt((int)(60f * rarityReduction)) == 0) { SetMain("FishMinecart"); break; }
                    if (RollInt((int)(80f * rarityReduction)) == 0) { SetMain("SeashellHairpin"); break; }
                    if (RollInt((int)(80f * rarityReduction)) == 0) { SetMain("FishCostumeMask"); break; }

                    if (DropAnglerAccessoryByMissing(num2, ownsItem, RollInt, nextDouble, out bool botheredRolling, out string? itemIdToDrop))
                    {
                        SetMain(itemIdToDrop!);
                        break;
                    }
                    if (!botheredRolling && nextDouble() < num2)
                    {
                        SetMain(AccessoryPool[RollInt(AccessoryPool.Length)]);
                        break;
                    }

                    switch (RollInt(3))
                    {
                        case 0: SetMain("FishingPotion", RollInt(4) + 2); break;
                        case 1: SetMain("SonarPotion", RollInt(4) + 2); break;
                        default: SetMain("CratePotion", RollInt(4) + 2); break;
                    }
                    break;
                }
        }
        Add(mainItem, mainAmount);
        if (mainItem == "SeashellHairpin")
        {
            Add("MermaidAdornment");
            Add("MermaidTail");
        }
        else if (mainItem == "FishCostumeMask")
        {
            Add("FishCostumeShirt");
            Add("FishCostumeFinskirt");
        }

        // Player.GetAnglerReward_Decoration.
        float value = 1f - rarityReduction;
        float decorationChance = value + (1f - value) * Math.Min(1f, questsDone / 100f);
        if (decorationChance >= 1f || nextDouble() <= decorationChance)
            Add(DecorationPool[RollInt(DecorationPool.Length)]);

        // Player.GetAnglerReward_Money.
        int num3 = (questsDone + 50) / 2;
        num3 = (int)((float)(num3 * (50 + RollInt(151))) * 0.015f);
        num3 = (int)((double)num3 * 1.5);
        if (hardMode) num3 *= 2;
        if (expertMode) num3 *= 2;
        if (num3 > 100)
        {
            num3 /= 100;
            if (num3 > 10) num3 = 10;
            if (num3 < 1) num3 = 1;
            Add("GoldCoin", num3);
        }
        else
        {
            if (num3 > 99) num3 = 99;
            if (num3 < 1) num3 = 1;
            Add("SilverCoin", num3);
        }

        // Player.GetAnglerReward_Bait.
        if (RollInt((int)(100f * rarityReduction)) <= 50)
        {
            string bait;
            if (RollInt((int)(15f * rarityReduction)) == 0)
                bait = "MasterBait";
            else if (RollInt((int)(5f * rarityReduction)) == 0)
                bait = "JourneymanBait";
            else
                bait = "ApprenticeBait";
            int stack = 1;
            foreach (int threshold in new[] { 25, 50, 100, 150, 200, 250 })
                if (RollInt(threshold) <= questsDone)
                    stack++;
            Add(bait, stack);
        }
        return rewards;
    }

    private static bool DropAnglerAccessoryByMissing(
        float totalChance,
        Func<string, bool> ownsItem,
        Func<int, int> rollInt,
        Func<double> nextDouble,
        out bool botheredRollingForADrop,
        out string? itemIdToDrop)
    {
        botheredRollingForADrop = false;
        itemIdToDrop = null;
        var list = new List<string>(AccessoryPool);
        // Vanilla RemoveAnglerAccOptionsFromRewardPool expansion items.
        if (ownsItem("CellPhone") || ownsItem("Shellphone") || ownsItem("ShellphoneSpawn") ||
            ownsItem("ShellphoneOcean") || ownsItem("ShellphoneHell"))
        {
            list.Remove("HighTestFishingLine");
            list.Remove("TackleBox");
            list.Remove("AnglerEarring");
        }
        if (ownsItem("PDA") || ownsItem("CellPhone") || ownsItem("Shellphone") ||
            ownsItem("ShellphoneSpawn") || ownsItem("ShellphoneOcean") || ownsItem("ShellphoneHell"))
        {
            list.Remove("FishermansGuide");
            list.Remove("WeatherRadio");
            list.Remove("Sextant");
        }
        if (ownsItem("Shellphone") || ownsItem("ShellphoneSpawn") || ownsItem("ShellphoneOcean") ||
            ownsItem("ShellphoneHell"))
        {
            list.Remove("FishingBobber");
        }
        foreach (string owned in AccessoryPool)
            if (ownsItem(owned)) list.Remove(owned);
        if (list.Count == 0) return false;

        bool flag = false;
        if (nextDouble() < totalChance) flag = true;
        botheredRollingForADrop = true;
        if (flag)
        {
            itemIdToDrop = list[rollInt(list.Count)];
            return true;
        }
        return false;
    }
}
