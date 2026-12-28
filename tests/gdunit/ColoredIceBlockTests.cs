using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-COLORED-ICE-BLOCKS: verifies vanilla 1.4.8.5 TileID 163 CorruptIce ->
/// PurpleIceBlock (833), 164 HallowedIce -> PinkIceBlock (834), 200 FleshIce ->
/// RedIceBlock (835): real Tiles_163/164/200 cube art, infection/purification tables
/// and item/block drop mappings.
/// </summary>
[TestSuite]
public partial class ColoredIceBlockTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ColoredIceBlocksModelsConversionAndDropsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        (string Id, int Icon, int Tile, string Biome, string Ground)[] rows =
        [
            ("PurpleIceBlock", 833, 163, "Corruption", "IceBlock"),
            ("PinkIceBlock", 834, 164, "Hallow", "IceBlock"),
            ("RedIceBlock", 835, 200, "Crimson", "IceBlock"),
        ];
        foreach (var (id, icon, tile, biome, ground) in rows)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Block).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack 999").IsEqual(999);
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing {id} icon Item_{icon}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{icon}.png"))
                .OverrideFailureMessage($"Missing Item_{icon}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized {id} name").IsTrue();

            AssertBool(Blocks.Exists(id)).OverrideFailureMessage($"Missing block {id}").IsTrue();
            var info = Blocks.Info(id);
            AssertBool(info.IsSolid).OverrideFailureMessage($"{id} solid").IsTrue();
            AssertString(info.BiomeAffiliation ?? string.Empty).OverrideFailureMessage($"{id} affiliation").IsEqual(biome);
            AssertString(Blocks.BlockIdFromItem(id)).OverrideFailureMessage($"{id} item->block").IsEqual(id);
            AssertString(Blocks.DropItemId(id)).OverrideFailureMessage($"{id} block drop").IsEqual(id);
            int model = Blocks.Model(id);
            AssertInt(model).OverrideFailureMessage($"{id} voxel model").IsNotEqual(0);
            AssertBool(Blocks.IsFullSolidModel(model)).OverrideFailureMessage($"{id} solid cube").IsTrue();
            AssertInt(Blocks.Model(id, 1)).OverrideFailureMessage($"{id} half shape").IsNotEqual(0);
            AssertInt(Blocks.Model(id, 4)).OverrideFailureMessage($"{id} slope shape").IsNotEqual(0);
            AssertBool(ResourceLoader.Exists($"res://resources/images/Tiles_{tile}.png"))
                .OverrideFailureMessage($"Missing Tiles_{tile}.png").IsTrue();
            var tex = LocalAssets.Image($"Tiles_{tile}");
            AssertObject(tex).OverrideFailureMessage($"Tiles_{tile} texture load").IsNotNull();
            AssertObject(tex?.GetImage()).OverrideFailureMessage($"Tiles_{tile} image decode").IsNotNull();
            AssertBool((Blocks.Library.GetModel((uint)model) as VoxelBlockyModelCube) != null)
                .OverrideFailureMessage($"{id} must be a cube model").IsTrue();
            AssertInt(Blocks.TileId(id)).OverrideFailureMessage($"{id} tile {tile}").IsEqual(tile);
            AssertBool(MiningSystem.IsNoFailTile(tile)).OverrideFailureMessage($"{id} not tileNoFail").IsFalse();
            AssertInt(MiningSystem.GetPickaxeDamage(tile, 35, default))
                .OverrideFailureMessage($"{id} CopperPickaxe damage 35").IsEqual(35);
            AssertInt(MiningSystem.GetPickaxeDamage(tile, 0, default))
                .OverrideFailureMessage($"{id} no pick = no damage").IsEqual(0);
        }

        // Vanilla infection conversion / purification tables.
        AssertString(WorldPlan.ConvertBlockId("Ice", "Hallow")).IsEqual("PinkIceBlock");
        AssertString(WorldPlan.ConvertBlockId("Ice", "Corruption")).IsEqual("PurpleIceBlock");
        AssertString(WorldPlan.ConvertBlockId("Ice", "Crimson")).IsEqual("RedIceBlock");
        AssertString(WorldPlan.ConvertBlockId("PurpleIceBlock", "Hallow")).IsEqual("PinkIceBlock");
        AssertString(WorldPlan.ConvertBlockId("PinkIceBlock", "Crimson")).IsEqual("RedIceBlock");
        AssertString(WorldPlan.ConvertBlockId("RedIceBlock", "Corruption")).IsEqual("PurpleIceBlock");
        AssertString(WorldPlan.ConvertBlockId("PurpleIceBlock", "Corruption")).IsEqual("PurpleIceBlock");
        AssertString(WorldPlan.ConvertBlockId("Stone", "Hallow")).IsEqual("Pearlstone");

        AssertBool(BiomeDetector.IsInfectionSource("PurpleIceBlock")).IsTrue();
        AssertBool(BiomeDetector.IsInfectionSource("PinkIceBlock")).IsTrue();
        AssertBool(BiomeDetector.IsInfectionSource("RedIceBlock")).IsTrue();
        AssertString(BiomeDetector.GetInfectionBiome("PurpleIceBlock")).IsEqual("Corruption");
        AssertString(BiomeDetector.GetInfectionBiome("PinkIceBlock")).IsEqual("Hallow");
        AssertString(BiomeDetector.GetInfectionBiome("RedIceBlock")).IsEqual("Crimson");
        foreach (string ice in new[] { "PurpleIceBlock", "PinkIceBlock", "RedIceBlock" })
        {
            AssertBool(BiomeDetector.IsInfectionTarget(ice)).IsTrue();
            AssertString(BiomeDetector.PurifyBlockId(ice)).OverrideFailureMessage($"{ice} purifies to Ice").IsEqual("Ice");
            AssertBool(WorldPlan.IsSpreadCandidate(ice)).IsTrue();
        }
        AssertBool(WorldPlan.IsBiomeSource("PinkIceBlock", "Hallow")).IsTrue();
        AssertBool(WorldPlan.IsBiomeSource("PurpleIceBlock", "Corruption")).IsTrue();
        AssertBool(WorldPlan.IsBiomeSource("RedIceBlock", "Crimson")).IsTrue();
    }
}
