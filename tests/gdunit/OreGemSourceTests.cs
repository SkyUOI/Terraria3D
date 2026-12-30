using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-ORE-GEM-SOURCES audit: seven gemstone block drops (WorldGen.KillTile
/// tiles 63-68 + 566), per-world Tin/Lead/Tungsten/Platinum world generation,
/// native Underworld Hellstone and their smelting/placement chains.
/// </summary>
[TestSuite]
public partial class OreGemSourceTests
{
    private static readonly (string ItemId, int VanillaItemId)[] Batch =
    [
        ("TinOre", 699),
        ("LeadOre", 700),
        ("TungstenOre", 701),
        ("PlatinumOre", 702),
        ("Hellstone", 174),
        ("Amethyst", 181),
        ("Topaz", 180),
        ("Sapphire", 177),
        ("Emerald", 179),
        ("Diamond", 182),
        ("Amber", 999),
    ];

    private static readonly (string BlockId, string DropItemId)[] GemDrops =
    [
        ("AmethystStoneBlock", "Amethyst"),
        ("TopazStoneBlock", "Topaz"),
        ("SapphireStoneBlock", "Sapphire"),
        ("EmeraldStoneBlock", "Emerald"),
        ("RubyStoneBlock", "Ruby"),
        ("DiamondStoneBlock", "Diamond"),
        ("AmberStoneBlock", "Amber"),
    ];

    private static readonly (string ResultId, string IngredientId, int Amount, string Station)[] Smelting =
    [
        ("TinBar", "TinOre", 3, "Furnace"),
        ("LeadBar", "LeadOre", 3, "Furnace"),
        ("TungstenBar", "TungstenOre", 4, "Furnace"),
        ("PlatinumBar", "PlatinumOre", 4, "Furnace"),
        ("HellstoneBar", "Hellstone", 3, "Furnace"),
    ];

    private static Dictionary<string, int> CountBlocks(Generator generator, Vector3I origin, Vector3I size)
    {
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        generator.InitTerrain(buffer, origin, 0);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        var counts = new Dictionary<string, int>();
        for (int z = 0; z < size.Z; z++)
            for (int x = 0; x < size.X; x++)
                for (int y = 0; y < size.Y; y++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0) continue;
                    string id = Blocks.Id(model);
                    counts[id] = counts.GetValueOrDefault(id) + 1;
                }
        return counts;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OreAndGemItemsHaveVanillaMappingsRecipesAndWorldSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(11);
        foreach (var (id, vanillaId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{vanillaId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{vanillaId}.png for {id}").IsTrue();
            AssertBool(ResourceLoader.Exists($"res://src/items/models/{id}.res"))
                .OverrideFailureMessage($"Missing 3D dropped-item model for {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id))
                .OverrideFailureMessage($"ItemIcons.Icon null for {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            AssertString(TranslationServer.Translate(nameKey).ToString())
                .OverrideFailureMessage($"Missing localized name {nameKey}").IsNotEqual(nameKey);
        }

        // Vanilla WorldGen.KillTile: tiles 63..68 + 566 drop gem items 177..182 / 999.
        foreach (var (blockId, dropId) in GemDrops)
        {
            AssertString(Blocks.DropItemId(blockId)).OverrideFailureMessage(
                $"{blockId} should drop {dropId} (vanilla gemstone block)").IsEqual(dropId);
            AssertString(Blocks.BlockIdFromItem(blockId)).OverrideFailureMessage(
                $"{blockId} item should place its gemstone block").IsEqual(blockId);
        }

        // Ore blocks drop and re-place their vanilla ore item; Hellstone uses TileID 58.
        foreach (string ore in new[] { "TinOre", "LeadOre", "TungstenOre", "PlatinumOre" })
        {
            AssertString(Blocks.DropItemId(ore)).IsEqual(ore);
            AssertString(Blocks.BlockIdFromItem(ore)).IsEqual(ore);
        }
        AssertString(Blocks.DropItemId("HellstoneOre")).IsEqual("Hellstone");
        AssertString(Blocks.BlockIdFromItem("Hellstone")).IsEqual("HellstoneOre");

        // Gem items are materials, not placeable blocks.
        foreach (string gem in new[] { "Amethyst", "Topaz", "Sapphire", "Emerald", "Ruby", "Diamond", "Amber" })
            AssertObject(Blocks.BlockIdFromItem(gem))
                .OverrideFailureMessage($"{gem} material must not map to a voxel block").IsNull();

        // Exact Furnace smelting recipes for the four alt ores + Hellstone.
        foreach (var (resultId, ingredientId, amount, station) in Smelting)
        {
            var recipe = recipes.FirstOrDefault(r => r.ResultItemId == resultId);
            AssertObject(recipe).OverrideFailureMessage($"Missing recipe {resultId}").IsNotNull();
            if (recipe == null) continue;
            AssertInt(recipe.ResultAmount).IsEqual(1);
            AssertString(recipe.RequiredStation).IsEqual(station);
            AssertInt(recipe.Ingredients.Length).IsEqual(resultId == "HellstoneBar" ? 2 : 1);
            AssertBool(recipe.Ingredients.Any(i => i.ItemId == ingredientId && i.Amount == amount))
                .OverrideFailureMessage($"{resultId} should consume {amount} {ingredientId}").IsTrue();
            if (resultId == "HellstoneBar")
                AssertBool(recipe.Ingredients.Any(i => i.ItemId == "Obsidian" && i.Amount == 1))
                    .OverrideFailureMessage("HellstoneBar should consume 1 Obsidian").IsTrue();
        }

        // Seven gemstone block crafting recipes give the mined gems a crafting use.
        foreach (var (blockId, gemId) in GemDrops)
        {
            var recipe = recipes.FirstOrDefault(r => r.ResultItemId == blockId);
            AssertObject(recipe).OverrideFailureMessage($"Missing recipe {blockId}").IsNotNull();
            if (recipe == null) continue;
            AssertInt(recipe.ResultAmount).IsEqual(1);
            AssertBool(recipe.Ingredients.Any(i => i.ItemId == gemId && i.Amount == 1))
                .OverrideFailureMessage($"{blockId} recipe should consume 1 {gemId}").IsTrue();
            AssertBool(recipe.Ingredients.Any(i => i.ItemId == "StoneBlock" && i.Amount == 1))
                .OverrideFailureMessage($"{blockId} recipe should consume 1 StoneBlock").IsTrue();
        }

        // Worldgen: find a seed where all four per-world alt-ore flags rolled true,
        // then verify real generated voxel buffers contain all four and Underworld Hellstone.
        int seed = -1;
        for (int candidate = 1; candidate <= 256; candidate++)
        {
            WorldPlan.Configure(candidate, "Corruption");
            if (WorldPlan.HasTin && WorldPlan.HasLead && WorldPlan.HasTungsten && WorldPlan.HasPlatinum)
            {
                seed = candidate;
                break;
            }
        }
        AssertInt(seed).OverrideFailureMessage("No seed with all four alt ores in 256 rolls").IsGreater(0);
        BiomeDetector.WorldEvil = "Corruption";
        BiomeDetector.SeedAll(seed);
        AssertString(WorldPlan.Tier1Ore).IsEqual("TinOre");
        AssertString(WorldPlan.Tier2Ore).IsEqual("LeadOre");
        AssertString(WorldPlan.Tier3Ore).IsEqual("TungstenOre");
        AssertString(WorldPlan.Tier4Ore).IsEqual("PlatinumOre");

        var generator = new Generator();
        var deep = CountBlocks(generator, new Vector3I(-32, -96, -32), new Vector3I(64, 64, 64));
        var shallow = CountBlocks(generator, new Vector3I(-16, 4, -16), new Vector3I(32, 40, 32));
        int foundAltOres = 0;
        foreach (string ore in new[] { "TinOre", "LeadOre", "TungstenOre", "PlatinumOre" })
        {
            int count = deep.GetValueOrDefault(ore) + shallow.GetValueOrDefault(ore);
            if (count > 0) foundAltOres++;
        }
        AssertInt(foundAltOres).OverrideFailureMessage(
            $"Generated buffers did not contain all four alt ores: deep={string.Join(',', deep.OrderByDescending(k => k.Value).Take(12))}").IsEqual(4);

        var underworld = CountBlocks(generator, new Vector3I(-24, -430, -24), new Vector3I(48, 80, 48));
        AssertInt(underworld.GetValueOrDefault("HellstoneOre")).OverrideFailureMessage(
            "Underworld generated buffer missing native HellstoneOre").IsGreater(15);

        // Cavern depth bands produce the six stone-embedded gems; Underground Desert adds Amber.
        var gemCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (origin, size) in new (Vector3I Origin, Vector3I Size)[]
                 {
                     (new Vector3I(-32, -96, -32), new Vector3I(64, 64, 64)),
                     (new Vector3I(-16, 4, -16), new Vector3I(32, 40, 32)),
                     (new Vector3I(40, -120, 40), new Vector3I(48, 96, 48)),
                 })
        {
            var counts = CountBlocks(generator, origin, size);
            foreach (var (blockId, _) in GemDrops)
                gemCounts[blockId] = gemCounts.GetValueOrDefault(blockId) + counts.GetValueOrDefault(blockId);
        }
        int antY = WorldFeatures.PyramidSurfaceY - 102;
        // Pyramid placement is seed-jittered east/west and on both Z hemispheres; sample
        // the actual antlion nest footprint rather than fixed west-side coordinates.
        var antNest = CountBlocks(generator,
            new Vector3I(WorldPlan.PyramidX - 16, antY, WorldPlan.PyramidZ - 16),
            new Vector3I(32, 32, 32));
        gemCounts["AmberStoneBlock"] = antNest.GetValueOrDefault("AmberStoneBlock");
        foreach (var (blockId, _) in GemDrops)
            AssertInt(gemCounts.GetValueOrDefault(blockId)).OverrideFailureMessage(
                $"Natural generation missing {blockId} (counts={string.Join(',', gemCounts)})").IsGreater(0);
    }
}
