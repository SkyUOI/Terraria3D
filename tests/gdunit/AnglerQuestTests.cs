using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-ANGLER-QUEST-FISHING-REWARDS-BATCH.</summary>
[TestSuite]
public partial class AnglerQuestTests
{
    [TestCase]
    public void VanillaAnglerQuestFishTableAndRewardItemsExist()
    {
        ModLoader.Initialize();
        var expected = new (int Id, string Name)[]
        {
            (2450, "Batfish"), (2451, "BumblebeeTuna"), (2452, "Catfish"), (2453, "Cloudfish"),
            (2454, "Cursedfish"), (2455, "Dirtfish"), (2456, "DynamiteFish"), (2457, "EaterofPlankton"),
            (2458, "FallenStarfish"), (2459, "TheFishofCthulu"), (2460, "Fishotron"), (2461, "Harpyfish"),
            (2462, "Hungerfish"), (2463, "Ichorfish"), (2464, "Jewelfish"), (2465, "MirageFish"),
            (2466, "MutantFlinxfin"), (2467, "Pengfish"), (2468, "Pixiefish"), (2469, "Spiderfish"),
            (2470, "TundraTrout"), (2471, "UnicornFish"), (2472, "GuideVoodooFish"), (2473, "Wyverntail"),
            (2474, "ZombieFish"), (2475, "AmanitaFungifin"), (2476, "Angelfish"), (2477, "BloodyManowar"),
            (2478, "Bonefish"), (2479, "Bunnyfish"), (2480, "CapnTunabeard"), (2481, "Clownfish"),
            (2482, "DemonicHellfish"), (2483, "Derpfish"), (2484, "Fishron"), (2485, "InfectedScabbardfish"),
            (2486, "Mudfish"), (2487, "Slimefish"), (2488, "TropicalBarracuda"), (4393, "ScarabFish"),
            (4394, "ScorpioFish"),
        };
        AssertInt(AnglerQuestSystem.QuestFishIds.Length).IsEqual(41);
        AssertInt(AnglerQuestSystem.QuestFishNames.Length).IsEqual(41);
        for (int i = 0; i < expected.Length; i++)
        {
            AssertInt(AnglerQuestSystem.QuestFishIds[i]).OverrideFailureMessage($"quest id {i}").IsEqual(expected[i].Id);
            AssertBool(AnglerQuestSystem.QuestFishNames[i] == expected[i].Name)
                .OverrideFailureMessage($"quest name {i}").IsTrue();
            AssertBool(ModLoader.Content.Items.ContainsKey(expected[i].Name))
                .OverrideFailureMessage($"quest fish unregistered: {expected[i].Name}").IsTrue();
        }
        foreach (string id in new[]
        {
            "FuzzyCarrot", "AnglerHat", "AnglerVest", "AnglerPants", "BottomlessBucket", "GoldenFishingRod",
            "HoneyAbsorbantSponge", "BottomlessHoneyBucket", "HighTestFishingLine", "AnglerEarring", "TackleBox",
            "FishermansGuide", "WeatherRadio", "Sextant", "FishingBobber", "HotlineFishingHook", "FinWings",
            "SuperAbsorbantSponge", "GoldenBugNet", "FishHook", "FishMinecart", "SeashellHairpin",
            "MermaidAdornment", "MermaidTail", "FishCostumeMask", "FishCostumeShirt", "FishCostumeFinskirt",
            "FishingPotion", "SonarPotion", "CratePotion", "LifePreserver", "ShipsWheel", "CompassRose",
            "WallAnchor", "PillaginMePixels", "TreasureMap", "GoldfishTrophy", "BunnyfishTrophy",
            "SwordfishTrophy", "SharkteethTrophy", "ShipInABottle", "SeaweedPlanter", "NotSoLostInParadise",
            "Crustography", "Fangs", "WhatLurksBelow", "CouchGag", "SilentFish", "TheDuke",
            "ApprenticeBait", "JourneymanBait", "MasterBait", "SilverCoin", "GoldCoin",
        })
            AssertBool(ModLoader.Content.Items.ContainsKey(id))
                .OverrideFailureMessage($"angler reward item unregistered: {id}").IsTrue();
    }

    [TestCase]
    public void AnglerRewardMilestonesBumblebeeAndRarityMultipliers()
    {
        AssertBool(MathF.Abs(AnglerQuestRewards.GetRarityMultiplier(0) - 0.9f) < 0.0001f).IsTrue();
        AssertBool(MathF.Abs(AnglerQuestRewards.GetRarityMultiplier(50) - 0.45f) < 0.0001f).IsTrue();
        AssertBool(MathF.Abs(AnglerQuestRewards.GetRarityMultiplier(100) - 0.225f) < 0.0001f).IsTrue();
        AssertBool(MathF.Abs(AnglerQuestRewards.GetRarityMultiplier(151) - 0.135f) < 0.0001f).IsTrue();

        var milestones = new Dictionary<int, string>
        {
            [5] = "FuzzyCarrot",
            [10] = "AnglerHat",
            [15] = "AnglerVest",
            [20] = "AnglerPants",
            [25] = "BottomlessBucket",
            [30] = "GoldenFishingRod",
        };
        foreach (var (done, name) in milestones)
        {
            var rewards = AnglerQuestRewards.Roll(done, 1f, "Batfish", false, false, _ => 0, () => 0.0, _ => false);
            AssertBool(rewards.Count > 0 && rewards[0].ItemId == name)
                .OverrideFailureMessage($"Milestone {done} expected {name}, got {(rewards.Count > 0 ? rewards[0].ItemId : "<none>")}")
                .IsTrue();
        }

        // Deterministic rolls: zero integer roll / zero double roll at 5 quests.
        var first = AnglerQuestRewards.Roll(5, 1f, "Batfish", false, false, _ => 0, () => 0.0, _ => false);
        AssertInt(first.Count).OverrideFailureMessage("expected main, decoration, money and bait").IsEqual(4);
        if (first.Count >= 4)
        {
            AssertBool(first[0].ItemId == "FuzzyCarrot" && first[0].Amount == 1).IsTrue();
            AssertBool(first[1].ItemId == "LifePreserver" && first[1].Amount == 1).IsTrue();
            AssertBool(first[2].ItemId == "SilverCoin" && first[2].Amount == 30).IsTrue();
            AssertBool(first[3].ItemId == "MasterBait" && first[3].Amount == 7).IsTrue();
        }

        var beeHard = AnglerQuestRewards.Roll(1, 1f, "BumblebeeTuna", true, false, _ => 0, () => 0.0, _ => false);
        AssertBool(beeHard.Count > 0 && beeHard[0].ItemId == "HoneyAbsorbantSponge")
            .OverrideFailureMessage("Bumblebee Tuna hardmode should roll Honey Absorbant Sponge").IsTrue();
        var beeHardHigh = AnglerQuestRewards.Roll(1, 1f, "BumblebeeTuna", true, false, max => max - 1, () => 0.0, _ => false);
        AssertBool(beeHardHigh.Count > 0 && beeHardHigh[0].ItemId == "BottomlessHoneyBucket")
            .OverrideFailureMessage("Bumblebee Tuna hardmode high roll should roll Bottomless Honey Bucket").IsTrue();
    }
}
