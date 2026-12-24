using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-TREE-WOOD-DROPS: verifies vanilla biome wood items and their
/// trunk -> wood drop mappings used by Player.ChopTreeFrom.
/// </summary>
[TestSuite]
public partial class TreeWoodDropTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void BiomeWoodItemsAndTrunkMappingsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        var pairs = new (string ItemId, int IconId, string TrunkId)[]
        {
            ("Wood", 9, "Trunk"),
            ("BorealWood", 2503, "BorealTrunk"),
            ("RichMahogany", 620, "MahoganyTrunk"),
            ("Ebonwood", 619, "EbonwoodTrunk"),
            ("Shadewood", 911, "ShadewoodTrunk"),
            ("PalmWood", 2504, "PalmTrunk"),
            ("AshWood", 5215, "AshTrunk"),
            ("Pearlwood", 621, "PearlwoodTrunk"),
        };
        foreach (var (itemId, iconId, trunkId) in pairs)
        {
            AssertBool(items.ContainsKey(itemId)).OverrideFailureMessage($"Missing registered item {itemId}").IsTrue();
            AssertBool(ItemsOrBlockArtHasIcon(itemId, iconId)).OverrideFailureMessage(
                $"Missing vanilla icon Item_{iconId}.png for {itemId}").IsTrue();
            string nameKey = $"Items.ItemName.{itemId}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", System.StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {itemId}").IsTrue();
            AssertBool(Blocks.Exists(trunkId)).OverrideFailureMessage($"Missing block {trunkId}").IsTrue();
            AssertBool(Blocks.IsTreeTrunk(trunkId)).OverrideFailureMessage(
                $"{trunkId} must be treated as tree trunk").IsTrue();
            AssertString(Blocks.DropItemId(trunkId)).OverrideFailureMessage(
                $"{trunkId} must drop {itemId}").IsEqual(itemId);
        }

        foreach (var (itemId, _, _) in pairs)
        {
            var expectedCategory = itemId == "Wood" ? ItemCategory.Block : ItemCategory.Material;
            AssertBool(items[itemId].Category == expectedCategory).OverrideFailureMessage(
                $"{itemId} category").IsTrue();
            AssertInt(items[itemId].MaxStack).OverrideFailureMessage($"{itemId} max stack").IsEqual(999);
        }
        AssertBool(Blocks.IsTreeFoliage("Leaves")).IsTrue();
        AssertBool(Blocks.IsTreeFoliage("PineTreeBlock")).IsTrue();
        AssertBool(Blocks.IsTreeTrunk("Dirt")).IsFalse();
        AssertBool(Blocks.IsTreeTrunk("Wood")).IsFalse();
        AssertBool(Blocks.IsTreeFoliage("Trunk")).IsFalse();
    }

    private static bool ItemsOrBlockArtHasIcon(string itemId, int iconId)
    {
        if (ItemIcons.Icon(itemId) != null) return true;
        if (Blocks.Model(itemId) != 0) return true;
        return ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png");
    }
}
