using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-GRAVESTONE-BADGERSHAT-CONFETTICANNON-SOURCES: vanilla Player.DropTombstone
/// gravestone roll table (WorldGen tile 85 break drops), Badger's Hat and Confetti Cannon
/// registered assets/prices, plus PartyGirl stock without a Pirate NPC.
/// </summary>
[TestSuite]
public partial class TombstoneBadgerShopSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GravestoneRollTableAndSourceItemsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (var (id, iconId) in new[]
                 {
                     ("Tombstone", 321), ("BadgersHat", 5004), ("ConfettiCannon", 3369),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        // Player.DropTombstone: coinsOwned <= 100000 uses Next(6):
        // 0 -> Tombstone, 1..5 -> GraveMarker..Obelisk.
        string[] standard = ["Tombstone", "GraveMarker", "CrossGraveMarker", "Headstone", "Gravestone", "Obelisk"];
        AssertInt(standard.Length).IsEqual(6);
        for (int roll = 0; roll < standard.Length; roll++)
        {
            AssertString(TombstoneDropRules.PickGravestone(0, roll, 0))
                .OverrideFailureMessage($"coinsOwned=0 roll6={roll}").IsEqual(standard[roll]);
            AssertString(TombstoneDropRules.PickGravestone(TombstoneDropRules.RichGravestoneCoinThreshold, roll, 4))
                .OverrideFailureMessage($"coinsOwned=100000 roll6={roll}").IsEqual(standard[roll]);
        }

        // coinsOwned > 100000 uses Next(5) + 527..531 -> RichGravestone1..5.
        string[] rich = ["RichGravestone1", "RichGravestone2", "RichGravestone3", "RichGravestone4", "RichGravestone5"];
        AssertInt(rich.Length).IsEqual(5);
        for (int roll = 0; roll < rich.Length; roll++)
        {
            AssertString(TombstoneDropRules.PickGravestone(TombstoneDropRules.RichGravestoneCoinThreshold + 1, 0, roll))
                .OverrideFailureMessage($"coinsOwned=100001 richRoll5={roll}").IsEqual(rich[roll]);
        }

        foreach (string id in standard.Concat(rich))
        {
            AssertBool(TombstoneDropRules.IsGravestone(id)).OverrideFailureMessage($"IsGravestone({id})").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing gravestone item {id}").IsTrue();
        }
        AssertBool(TombstoneDropRules.IsGravestone("WoodenTable")).IsFalse();
        AssertBool(TombstoneDropRules.IsGravestone("")).IsFalse();

        // Vanilla Chest.SetupShop case 13: Party Girl order and price keys.
        AssertInt(Trade.BuyPrice("ConfettiCannon")).IsEqual(250000);
        AssertInt(Trade.BuyPrice("BadgersHat")).IsEqual(15000);
        var stockWithoutPirate = TownNpcSystem.BuildPartyGirlStock(null);
        AssertBool(stockWithoutPirate.Contains("ConfettiCannon"))
            .OverrideFailureMessage("ConfettiCannon requires NPC 229 Pirate present").IsFalse();
        AssertBool(stockWithoutPirate.Contains("BeachBall")).IsTrue();
    }
}
