using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla 1.4.8.5 Player.OpenFishingCrate drop rolls for all 26 fishing crates.
/// The expected sequences below use the minimum in-range roll (Main.rand.Next min)
/// for every roll, matching a direct port of the decompiled method.
/// </summary>
[TestSuite]
public partial class FishingCrateLootTests
{
    private static string Probe(string crateId) =>
        string.Join(",", FishingCrateLoot.Open(crateId, (min, max) => max <= min ? min : min)
            .Select(d => $"{d.ItemId}x{d.Amount}"));

    [TestCase]
    public void All26CratesHaveVanillaMinimumRollDrops()
    {
        var expected = new Dictionary<string, string>
        {
            ["WoodenCrate"] = "SailfishBootsx1,Agletx1,GoldCoinx1,CopperOrex4,ObsidianSkinPotionx1,LesserHealingPotionx5,JourneymanBaitx1",
            ["IronCrate"] = "GingerBeardx1,GoldCoinx5,CopperOrex12,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2",
            ["GoldenCrate"] = "LifeCrystalx1,GoldCoinx8,SilverOrex25,ObsidianSkinPotionx2,HealingPotionx5,EnchantedSwordx1",
            ["CorruptFishingCrate"] = "BallOHurtx1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2",
            ["CrimsonFishingCrate"] = "TheUndertakerx1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2",
            ["DungeonFishingCrate"] = "LockBoxx1,Bookx5,BlueBrickx25,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,GreatWavex1",
            ["FloatingIslandFishingCrate"] = "LuckyHorseshoex1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,HighPitchx1,Cloudx50,CreativeWingsx1",
            ["HallowedFishingCrate"] = "GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2",
            ["JungleFishingCrate"] = "FlowerBootsx1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,BambooBlockx20,Seaweedx1",
            ["WoodenCrateHard"] = "Sundialx1,Agletx1,GoldCoinx1,CobaltOrex4,ObsidianSkinPotionx1,LesserHealingPotionx5,JourneymanBaitx1",
            ["IronCrateHard"] = "Sundialx1,GoldCoinx5,CobaltOrex12,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2",
            ["GoldenCrateHard"] = "Sundialx1,GoldCoinx8,MythrilOrex25,ObsidianSkinPotionx2,HealingPotionx5,EnchantedSwordx1",
            ["CorruptFishingCrateHard"] = "BallOHurtx1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,SoulofNightx2,CursedFlamex2",
            ["CrimsonFishingCrateHard"] = "TheUndertakerx1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,SoulofNightx2,Ichorx2",
            ["DungeonFishingCrateHard"] = "LockBoxx1,Bookx5,BlueBrickx25,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,GreatWavex1",
            ["FloatingIslandFishingCrateHard"] = "LuckyHorseshoex1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,HighPitchx1,Cloudx50,CreativeWingsx1",
            ["HallowedFishingCrateHard"] = "GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,SoulofLightx2,CrystalShardx4",
            ["JungleFishingCrateHard"] = "FlowerBootsx1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,BambooBlockx20,Seaweedx1",
            ["FrozenCrate"] = "IceBoomerangx1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,Fishx1",
            ["FrozenCrateHard"] = "IceBoomerangx1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,Fishx1",
            ["OasisCrate"] = "AncientChiselx1,ScarabBombx4,FossilOrex10,SandstorminaBottlex1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,DivineEyex1",
            ["OasisCrateHard"] = "AncientChiselx1,ScarabBombx4,FossilOrex10,SandstorminaBottlex1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,DivineEyex1",
            ["LavaCrate"] = "LavaCharmx1,PotSuspendedx2,ObsidianLockboxx1,WetBombx7,PottedLavaPlantPalmx1,GoldCoinx5,Hellstonex20,HellstoneBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,HandEarthx1,Hellforgex1,HellMinecartx1,OrnateShadowKeyx1,HellCakex1",
            ["LavaCrateHard"] = "LavaCharmx1,PotSuspendedx2,ObsidianLockboxx1,WetBombx7,PottedLavaPlantPalmx1,GoldCoinx5,CobaltOrex20,HellstoneBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,HandEarthx1,Hellforgex1,HellMinecartx1,OrnateShadowKeyx1,HellCakex1",
            ["OceanCrate"] = "WaterWalkingBootsx1,GoldCoinx5,CopperOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,OfSeaAndDreamsx1,ShellPileBlockx20,SandcastleBucketx1,SharkBaitx1",
            ["OceanCrateHard"] = "WaterWalkingBootsx1,GoldCoinx5,CobaltOrex20,IronBarx6,ObsidianSkinPotionx2,HealingPotionx5,MasterBaitx2,OfSeaAndDreamsx1,ShellPileBlockx20,SandcastleBucketx1,SharkBaitx1",
        };
        AssertInt(FishingCrateLoot.CrateItemIds.Count).IsEqual(26);
        foreach (var (id, sequence) in expected)
        {
            AssertString(Probe(id)).OverrideFailureMessage($"{id} vanilla min-roll drops").IsEqual(sequence);
        }
    }

    [TestCase]
    public void HardmodeFlagsAndVanillaChanceBranchesMatchSource()
    {
        var hardmodeIds = new HashSet<string>();
        foreach (string id in FishingCrateLoot.CrateItemIds)
            if (FishingCrateLoot.IsHardmodeCrate(id)) hardmodeIds.Add(id);
        AssertInt(hardmodeIds.Count).IsEqual(13);
        foreach (string id in new[]
        {
            "WoodenCrateHard", "IronCrateHard", "GoldenCrateHard", "CorruptFishingCrateHard",
            "CrimsonFishingCrateHard", "DungeonFishingCrateHard", "FloatingIslandFishingCrateHard",
            "HallowedFishingCrateHard", "JungleFishingCrateHard", "FrozenCrateHard",
            "OasisCrateHard", "LavaCrateHard", "OceanCrateHard",
        })
            AssertBool(hardmodeIds.Contains(id)).OverrideFailureMessage($"hardmode flag {id}").IsTrue();
        AssertInt(FishingCrateLoot.VanillaIdFor("LavaCrate")).IsEqual(4877);
        AssertInt(FishingCrateLoot.VanillaIdFor("NotACrate")).IsEqual(0);

        static int Skip(int min, int max) => min == 0 && max > 1 ? 1 : min;

        // WoodenCrate normal: skip the two 1/40 and 1/20 rolls, hit the 1/50 Extractinator.
        var rolls = new Queue<int>(new[] { 1, 1, 1, 0 });
        var extractor = FishingCrateLoot.Open("WoodenCrate", (min, max) =>
            rolls.Count > 0 ? Math.Clamp(rolls.Dequeue(), min, max - 1) : Skip(min, max));
        AssertInt(extractor.Count).IsEqual(1);
        AssertString(extractor[0].ItemId).IsEqual("Extractinator");

        // WoodenCrateHard: skip Sundial/40/40, hit Anchor at the 1/25 check.
        var hardRolls = new Queue<int>(new[] { 1, 1, 1, 0 });
        var anchor = FishingCrateLoot.Open("WoodenCrateHard", (min, max) =>
            hardRolls.Count > 0 ? Math.Clamp(hardRolls.Dequeue(), min, max - 1) : Skip(min, max));
        AssertInt(anchor.Count).IsEqual(1);
        AssertString(anchor[0].ItemId).IsEqual("Anchor");

        // GoldenCrate normal: minimum rolls hit the 1/30 post-loop EnchantedSword bonus.
        var golden = FishingCrateLoot.Open("GoldenCrate", (min, max) => min);
        AssertBool(golden.Exists(d => d.ItemId == "EnchantedSword")).OverrideFailureMessage(
            "GoldenCrate 1/30 EnchantedSword branch").IsTrue();
    }

    [TestCase]
    public void LootPayloadRoundTripsAndDecodesEmpty()
    {
        var drops = new List<(string ItemId, int Amount)>
        {
            ("GoldCoin", 5), ("CursedFlame", 2), ("MasterBait", 3),
        };
        string payload = FishingCrateLoot.EncodeDrops(drops);
        AssertString(payload).IsEqual("GoldCoin:5;CursedFlame:2;MasterBait:3");
        var decoded = FishingCrateLoot.DecodeDrops(payload);
        AssertInt(decoded.Count).IsEqual(3);
        AssertString(decoded[1].ItemId).IsEqual("CursedFlame");
        AssertInt(decoded[1].Amount).IsEqual(2);
        AssertInt(FishingCrateLoot.DecodeDrops(string.Empty).Count).IsEqual(0);
        AssertInt(FishingCrateLoot.Open("NotACrate").Count).IsEqual(0);
    }
}
