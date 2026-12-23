using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-SLUSH-SILT-DROP: Slush Block (1103, tile 224) and Silt Block (424, tile 123).
/// Vanilla WorldGen.KillTile_GetItemDrops drops the same block item when mined; both are
/// generated underground by WorldFeatures (Snow Slush pockets, Cavern Silt pockets).
/// </summary>
[TestSuite]
public partial class SlushSiltSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SlushAndSiltItemsDropsAndWorldGenSourcesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, itemId) in new[] { ("SlushBlock", 1103), ("SiltBlock", 424) })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing {id} item").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Block).OverrideFailureMessage($"{id} must be Block").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack 999").IsEqual(999);
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{itemId}.png"))
                .OverrideFailureMessage($"Missing vanilla Item_{itemId}.png").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons/ItemArt icon for {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(Blocks.Exists(id)).OverrideFailureMessage($"Missing voxel block {id}").IsTrue();
            AssertString(Blocks.DropItemId(id)).OverrideFailureMessage($"DropItemId({id})").IsEqual(id);
            AssertString(Blocks.BlockIdFromItem(id)).OverrideFailureMessage($"BlockIdFromItem({id})").IsEqual(id);
        }

        // WorldFeatures underground generation sources.
        BiomeDetector.SeedAll(12345);
        WorldFeatures.Seed(12345);
        int rock = Blocks.Model("Stone");
        int soil = Blocks.Model("Dirt");
        int siltModel = Blocks.Model("SiltBlock");
        int slushModel = Blocks.Model("SlushBlock");
        int siltHits = 0, slushHits = 0;
        for (int x = -160; x < 160 && siltHits == 0; x += 3)
            for (int z = -160; z < 160 && siltHits == 0; z += 3)
                if (WorldFeatures.Underground(x, -120, z, 150, (ushort)rock, (ushort)soil, "Forest", 60) == siltModel)
                    siltHits++;
        for (int x = -160; x < 160 && slushHits == 0; x += 3)
            for (int z = -160; z < 160 && slushHits == 0; z += 3)
                if (WorldFeatures.Underground(x, -30, z, 50, (ushort)rock, (ushort)soil, "Snow", 30) == slushModel)
                    slushHits++;
        AssertInt(siltHits).OverrideFailureMessage("Forest Cavern generation must yield SiltBlock pockets").IsGreater(0);
        AssertInt(slushHits).OverrideFailureMessage("Snow underground generation must yield SlushBlock pockets").IsGreater(0);
    }
}
