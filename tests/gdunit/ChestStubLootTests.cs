using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-CHEST-SOURCES-MUSHROOM-SHADOW-DUNGEON: verifies vanilla WorldGen.AddBuriedChest
/// secondary loot gates for Glowing Mushroom chests (4779/4780/4781), Underworld Shadow
/// Chests (5010 Treasure Magnet) and Dungeon Gold Chests (6156 Silver Bracer).
/// </summary>
[TestSuite]
public partial class ChestStubLootTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void MushroomShadowAndDungeonChestSourcesMatchVanillaGates()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId, category) in new[]
                 {
                     ("MushroomHat", 4779, ItemCategory.Vanity),
                     ("MushroomVest", 4780, ItemCategory.Vanity),
                     ("MushroomPants", 4781, ItemCategory.Vanity),
                     ("TreasureMagnet", 5010, ItemCategory.Accessory),
                     ("SilverBracer", 6156, ItemCategory.Accessory),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(items[id].Category == category).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack").IsEqual(1);
        }

        int mushroomTrue = 0, shadowTrue = 0;
        int[] dungeonTrue = new int[3];
        const int Seeds = 512;
        for (int seed = 0; seed < Seeds; seed++)
        {
            bool mushroom = Main.MushroomChestVanityForSeed(seed, 0);
            bool shadow = Main.ShadowChestTreasureMagnetForSeed(seed, 0);
            AssertBool(mushroom).IsEqual(Main.MushroomChestVanityForSeed(seed, 0));
            AssertBool(shadow).IsEqual(Main.ShadowChestTreasureMagnetForSeed(seed, 0));
            if (mushroom) mushroomTrue++;
            if (shadow) shadowTrue++;
            for (int wing = 0; wing < 3; wing++)
            {
                bool bracer = Main.DungeonChestSilverBracerForSeed(seed, wing);
                AssertBool(bracer).IsEqual(Main.DungeonChestSilverBracerForSeed(seed, wing));
                if (bracer) dungeonTrue[wing]++;
            }
        }
        AssertBool(Main.MushroomChestVanityForSeed(0, 1)).IsFalse();
        AssertBool(Main.ShadowChestTreasureMagnetForSeed(0, 1)).IsFalse();
        AssertBool(Main.DungeonChestSilverBracerForSeed(0, -1)).IsFalse();
        AssertBool(Main.DungeonChestSilverBracerForSeed(0, 3)).IsFalse();

        // WorldGen gates: Glowing Mushroom 1/3, Shadow Chest 1/5, Dungeon chest 1/4.
        AssertBool(mushroomTrue >= Seeds / 3 - 60 && mushroomTrue <= Seeds / 3 + 60)
            .OverrideFailureMessage($"Mushroom vanity true count {mushroomTrue}/{Seeds}").IsTrue();
        AssertBool(shadowTrue >= Seeds / 5 - 50 && shadowTrue <= Seeds / 5 + 50)
            .OverrideFailureMessage($"Shadow magnet true count {shadowTrue}/{Seeds}").IsTrue();
        for (int wing = 0; wing < 3; wing++)
            AssertBool(dungeonTrue[wing] >= Seeds / 4 - 55 && dungeonTrue[wing] <= Seeds / 4 + 55)
                .OverrideFailureMessage($"Dungeon wing {wing} bracer count {dungeonTrue[wing]}/{Seeds}").IsTrue();

        AssertFloat(DroppedItem.TreasureMagnetGrabRangeBonus).OverrideFailureMessage(
            "Vanilla Item.treasureGrabRange = 150 px = 4.6875 world units").IsEqual(150f * 0.03125f);
    }
}
