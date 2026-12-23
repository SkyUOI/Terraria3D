using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-INFECTED-DESERT-BLOCKS: vanilla WorldGen.Convert mappings for the eight
/// infected desert block items (EbonsandBlock 370, CrimsandBlock 1246, Corrupt/Crimson/
/// HallowHardenedSand 3274/3275/3338, Corrupt/Crimson/HallowSandstone 3276/3277/3339),
/// their voxel block registration, drop/place mappings and purification.
/// </summary>
[TestSuite]
public partial class InfectedDesertBlockTests
{
    private static readonly (string Id, int ItemId)[] Batch =
    [
        ("EbonsandBlock", 370),
        ("CrimsandBlock", 1246),
        ("CorruptHardenedSand", 3274),
        ("CrimsonHardenedSand", 3275),
        ("HallowHardenedSand", 3338),
        ("CorruptSandstone", 3276),
        ("CrimsonSandstone", 3277),
        ("HallowSandstone", 3339),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void InfectedDesertBlocksConvertDropAndPurifyLikeVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, itemId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Block).OverrideFailureMessage($"{id} must be Block").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack 999").IsEqual(999);
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{itemId}.png"))
                .OverrideFailureMessage($"Missing vanilla Item_{itemId}.png").IsTrue();
            AssertObject(ItemIcons.Icon(id))
                .OverrideFailureMessage($"Missing ItemIcons mapping for {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();

            AssertBool(Blocks.Exists(id)).OverrideFailureMessage($"Missing voxel block {id}").IsTrue();
            AssertInt(Blocks.Model(id)).OverrideFailureMessage($"Unregistered voxel model {id}").IsGreater(0);
            AssertString(Blocks.DropItemId(id)).OverrideFailureMessage($"DropItemId({id})").IsEqual(id);
            AssertString(Blocks.BlockIdFromItem(id)).OverrideFailureMessage($"BlockIdFromItem({id})").IsEqual(id);
            AssertBool(BiomeDetector.IsInfectionSource(id)).OverrideFailureMessage($"{id} infection source").IsTrue();
            AssertBool(BiomeDetector.IsInfectionTarget(id)).OverrideFailureMessage($"{id} infection target").IsTrue();
        }

        // WorldGen.Convert type 2 Hallow: Sand->116, HardenedSand->402, Sandstone->403.
        AssertString(WorldPlan.ConvertBlockId("Sand", "Hallow")).IsEqual("Pearlsand");
        AssertString(WorldPlan.ConvertBlockId("EbonsandBlock", "Hallow")).IsEqual("Pearlsand");
        AssertString(WorldPlan.ConvertBlockId("CrimsandBlock", "Hallow")).IsEqual("Pearlsand");
        AssertString(WorldPlan.ConvertBlockId("HardenedSand", "Hallow")).IsEqual("HallowHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("CorruptHardenedSand", "Hallow")).IsEqual("HallowHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("CrimsonHardenedSand", "Hallow")).IsEqual("HallowHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("Sandstone", "Hallow")).IsEqual("HallowSandstone");
        AssertString(WorldPlan.ConvertBlockId("CorruptSandstone", "Hallow")).IsEqual("HallowSandstone");
        AssertString(WorldPlan.ConvertBlockId("CrimsonSandstone", "Hallow")).IsEqual("HallowSandstone");

        // Corruption: Sand->112, HardenedSand->398, Sandstone->400.
        AssertString(WorldPlan.ConvertBlockId("Sand", "Corruption")).IsEqual("EbonsandBlock");
        AssertString(WorldPlan.ConvertBlockId("Pearlsand", "Corruption")).IsEqual("EbonsandBlock");
        AssertString(WorldPlan.ConvertBlockId("CrimsandBlock", "Corruption")).IsEqual("EbonsandBlock");
        AssertString(WorldPlan.ConvertBlockId("HardenedSand", "Corruption")).IsEqual("CorruptHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("CrimsonHardenedSand", "Corruption")).IsEqual("CorruptHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("HallowHardenedSand", "Corruption")).IsEqual("CorruptHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("Sandstone", "Corruption")).IsEqual("CorruptSandstone");
        AssertString(WorldPlan.ConvertBlockId("CrimsonSandstone", "Corruption")).IsEqual("CorruptSandstone");
        AssertString(WorldPlan.ConvertBlockId("HallowSandstone", "Corruption")).IsEqual("CorruptSandstone");

        // Crimson type 4: Sand->234, HardenedSand->399, Sandstone->401.
        AssertString(WorldPlan.ConvertBlockId("Sand", "Crimson")).IsEqual("CrimsandBlock");
        AssertString(WorldPlan.ConvertBlockId("Pearlsand", "Crimson")).IsEqual("CrimsandBlock");
        AssertString(WorldPlan.ConvertBlockId("EbonsandBlock", "Crimson")).IsEqual("CrimsandBlock");
        AssertString(WorldPlan.ConvertBlockId("HardenedSand", "Crimson")).IsEqual("CrimsonHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("HallowHardenedSand", "Crimson")).IsEqual("CrimsonHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("CorruptHardenedSand", "Crimson")).IsEqual("CrimsonHardenedSand");
        AssertString(WorldPlan.ConvertBlockId("Sandstone", "Crimson")).IsEqual("CrimsonSandstone");
        AssertString(WorldPlan.ConvertBlockId("HallowSandstone", "Crimson")).IsEqual("CrimsonSandstone");
        AssertString(WorldPlan.ConvertBlockId("CorruptSandstone", "Crimson")).IsEqual("CrimsonSandstone");

        // Green Solution purification restores pure sand / hardened sand / sandstone.
        AssertString(BiomeDetector.PurifyBlockId("EbonsandBlock")).IsEqual("Sand");
        AssertString(BiomeDetector.PurifyBlockId("CrimsandBlock")).IsEqual("Sand");
        AssertString(BiomeDetector.PurifyBlockId("Pearlsand")).IsEqual("Sand");
        AssertString(BiomeDetector.PurifyBlockId("CorruptHardenedSand")).IsEqual("HardenedSand");
        AssertString(BiomeDetector.PurifyBlockId("CrimsonHardenedSand")).IsEqual("HardenedSand");
        AssertString(BiomeDetector.PurifyBlockId("HallowHardenedSand")).IsEqual("HardenedSand");
        AssertString(BiomeDetector.PurifyBlockId("CorruptSandstone")).IsEqual("Sandstone");
        AssertString(BiomeDetector.PurifyBlockId("CrimsonSandstone")).IsEqual("Sandstone");
        AssertString(BiomeDetector.PurifyBlockId("HallowSandstone")).IsEqual("Sandstone");

        // Biome detection affiliations for the infected desert blocks.
        AssertString(Blocks.Info("EbonsandBlock").BiomeAffiliation).IsEqual("Corruption");
        AssertString(Blocks.Info("CrimsandBlock").BiomeAffiliation).IsEqual("Crimson");
        AssertString(Blocks.Info("CorruptHardenedSand").BiomeAffiliation).IsEqual("Corruption");
        AssertString(Blocks.Info("CrimsonHardenedSand").BiomeAffiliation).IsEqual("Crimson");
        AssertString(Blocks.Info("HallowHardenedSand").BiomeAffiliation).IsEqual("Hallow");
        AssertString(Blocks.Info("CorruptSandstone").BiomeAffiliation).IsEqual("Corruption");
        AssertString(Blocks.Info("CrimsonSandstone").BiomeAffiliation).IsEqual("Crimson");
        AssertString(Blocks.Info("HallowSandstone").BiomeAffiliation).IsEqual("Hallow");
    }
}
