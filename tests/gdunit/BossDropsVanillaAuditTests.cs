using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla 1.4.6.2 ItemDropDatabase boss loot metadata and bag regression:
/// Classic NotExpert rows are tagged notExpertOnly (no Expert bag + Solidifier/Hook),
/// King Slime's bag grants Royal Gel (3090) instead of the legacy fake Gel/GoldCoin,
/// and Queen Bee's Beenade row uses ItemDropWithConditionRule chanceNumerator 3/4.
/// </summary>
[TestSuite]
public partial class BossDropsVanillaAuditTests
{
    private static LootEntry Entry(string entityId, string itemId)
    {
        AssertBool(ModLoader.Content.LootTables.TryGetValue(entityId, out var entries))
            .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
        var entry = entries?.FirstOrDefault(e => e.ItemId == itemId);
        AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
        return entry!;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BossLootMetadataMatchesVanillaItemDropDatabase()
    {
        ModLoader.Initialize();

        var solidifier = Entry("KingSlime", "Solidifier");
        AssertBool(solidifier.NotExpertOnly).OverrideFailureMessage("KingSlime Solidifier is NotExpert").IsTrue();
        AssertFloat(solidifier.DropChance).IsEqualApprox(1f, 0.0001f);
        var slimeStaff = Entry("KingSlime", "SlimeStaff");
        AssertBool(slimeStaff.NotExpertOnly).IsTrue();
        AssertFloat(slimeStaff.DropChance).IsEqualApprox(1f / 30f, 0.0001f);
        AssertBool(ModLoader.Content.LootTables["KingSlime"].Any(e => e.ItemId == "Gel"))
            .OverrideFailureMessage("Legacy KingSlime Gel row must be removed").IsFalse();
        AssertBool(ModLoader.Content.LootTables["KingSlime"].Any(e => e.ItemId == "GoldCoin"))
            .OverrideFailureMessage("Legacy KingSlime GoldCoin row must be removed").IsFalse();

        AssertBool(ModLoader.Content.LootTables["EyeOfCthulhu"].Any(e => e.ItemId == "WoodenArrow"))
            .OverrideFailureMessage("Legacy EyeOfCthulhu WoodenArrow row must be removed").IsFalse();
        AssertBool(ModLoader.Content.LootTables["EyeOfCthulhu"].Any(e => e.ItemId == "LesserHealingPotion"))
            .OverrideFailureMessage("Legacy EyeOfCthulhu potion row must be removed").IsFalse();
        AssertBool(Entry("EyeOfCthulhu", "UnholyArrow").NotExpertOnly).IsTrue();
        AssertBool(ModLoader.Content.LootTables["EyeOfCthulhu"].First(e => e.ItemId == "EyeofCthulhuTrophy").NotExpertOnly)
            .OverrideFailureMessage("Trophies drop in all difficulties").IsFalse();

        var beenade = Entry("QueenBee", "Beenade");
        AssertFloat(beenade.DropChance).OverrideFailureMessage(
            "ItemDropDatabase ByCondition(1130, 4, 10, 30, 3) is 3/4").IsEqualApprox(0.75f, 0.0001f);
        AssertInt(beenade.MinAmount).IsEqual(10);
        AssertInt(beenade.MaxAmount).IsEqual(30);
        AssertBool(beenade.NotExpertOnly).IsTrue();

        AssertBool(Entry("Golem", "MobiusStrip").NotExpertOnly).IsTrue();
        AssertBool(Entry("Plantera", "TempleKey").NotExpertOnly).IsTrue();
        AssertBool(Entry("LunaticCultist", "LunarCraftingStation").NotExpertOnly)
            .OverrideFailureMessage("Lunatic Cultist station is unconditional in vanilla").IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void KingSlimeBossBagGrantsRoyalGelInsteadOfLegacyGelAndCoins()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        string[] ninjaPieces = ["NinjaHood", "NinjaShirt", "NinjaPants"];
        for (int i = 0; i < 128; i++)
        {
            var player = new Player();
            try
            {
                AssertBool(BossCatalog.OpenBossBag("KingSlimeBossBag", player)).IsTrue();
                AssertInt(player.CountInventoryItem("RoyalGel")).OverrideFailureMessage(
                    "OpenBossBag case 3318 must always grant 3090 RoyalGel").IsEqual(1);
                AssertInt(player.CountInventoryItem("Solidifier")).IsEqual(1);
                AssertInt(player.CountInventoryItem("Gel")).OverrideFailureMessage(
                    "OpenBossBag case 3318 must not grant 23 Gel").IsEqual(0);
                AssertInt(player.CountInventoryItem("GoldCoin")).OverrideFailureMessage(
                    "OpenBossBag case 3318 must not grant GoldCoin").IsEqual(0);
                int ninjaCount = 0;
                foreach (string piece in ninjaPieces)
                {
                    int count = player.CountInventoryItem(piece);
                    AssertInt(count).OverrideFailureMessage($"Duplicate ninja piece {piece}").IsLessEqual(1);
                    if (count > 0) ninjaCount++;
                }
                AssertInt(ninjaCount).OverrideFailureMessage("Bag grants two distinct Ninja pieces").IsEqual(2);
                int hookOrGun = player.CountInventoryItem("SlimeHook") + player.CountInventoryItem("SlimeGun");
                AssertInt(hookOrGun).OverrideFailureMessage("Bag grants exactly one of SlimeHook/SlimeGun").IsEqual(1);
            }
            finally
            {
                player.Free();
            }
        }
    }
}
