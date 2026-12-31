#nullable enable
using System;
using System.IO;
using System.Linq;
using GdUnit4;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.ui.main_game_ui;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Verifies the unified aggregated JSON data pack & modding pipeline:
/// 1. Lossless vanilla parity across all 6 JSON files under res://resources/data/vanilla/.
/// 2. Unified ContentRegistry metadata/override APIs and immutability after Freeze().
/// 3. End-to-end pure-data JSON mod loading (no DLL) reflected by all runtime facades.
/// 4. Schema validation & fault-tolerant error reporting for malformed JSON packs.
/// </summary>
[TestSuite]
public partial class JsonDataModdingTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaJsonPackMatchesExpectedCountsAndEntries()
    {
        ModLoader.Initialize();
        var content = ModLoader.Content;

        AssertInt(content.Items.Count).IsEqual(6162);
        AssertInt(content.Recipes.Count).IsEqual(3133);
        AssertInt(content.Buffs.Count).IsEqual(101);
        AssertBool(content.Buffs.ContainsKey("Stoned")).IsTrue();
        AssertInt(content.LootTables.Count).IsEqual(344);
        AssertInt(Trade.KnownPriceCount).IsEqual(5309);
        AssertInt(VanillaAutoReuse.AutoReuseCount).IsEqual(3835);
        AssertInt(VanillaAutoReuse.ChannelCount).IsEqual(135);
        AssertInt(VanillaToolStats.Count).IsEqual(116);
        AssertInt(content.ShimmerDirect.Count).IsEqual(316);
        AssertInt(content.ShimmerCountsAsItem.Count).IsEqual(6);
        AssertInt(content.ShimmerCountsAsItemForDecraft.Count).IsEqual(1);
        AssertInt(content.ShimmerPostMoonlord.Count).IsEqual(6);
        AssertInt(content.ShimmerCommonCoins.Count).IsEqual(4);

        AssertBool(JourneyResearchCatalog.HasVanillaCount("Torch")).IsTrue();
        AssertInt(JourneyResearchCatalog.RequirementFor("Torch")).IsEqual(100);

        // Spot-check finalized food buffs & Tipsy from buffs.json
        AssertBool(content.Buffs.TryGetValue("WellFed1", out var wf1)).IsTrue();
        AssertInt(wf1!.Effects!.DefenseBonus).IsEqual(2);
        AssertBool(content.Buffs.TryGetValue("WellFed3", out var wf3)).IsTrue();
        AssertInt(wf3!.Effects!.DefenseBonus).IsEqual(4);
        AssertBool(content.Buffs.TryGetValue("Tipsy", out var tipsy)).IsTrue();
        AssertInt((int)tipsy!.Category).IsEqual((int)BuffCategory.Debuff);
        AssertInt(tipsy.Effects!.DefenseBonus).IsEqual(-4);

        // Spot-check explicit entity from VanillaEventSpecialEnemies and dynamic entity from CritterCatalog
        AssertBool(content.Entities.ContainsKey("Slimer")).IsTrue();
        AssertBool(content.Entities.ContainsKey("Bunny")).IsTrue();

        // Spot-check special animated icons
        AssertObject(ItemIcons.Icon("Ale")).IsNotNull();
        AssertInt(ItemIcons.Icon("Ale")!.GetHeight()).IsEqual(20);
        AssertObject(ItemIcons.Icon("FallenStar")).IsNotNull();
        AssertInt(ItemIcons.Icon("FallenStar")!.GetHeight()).IsEqual(26);
        AssertObject(ItemIcons.Icon("ApplePieSlice")).IsNotNull();
        AssertInt(ItemIcons.Icon("ApplePieSlice")!.GetHeight()).IsEqual(22);
    }

    [TestCase]
    public void ContentRegistryUnifiedApisWorkAndFreezePreventsMutation()
    {
        var reg = new ContentRegistry();
        reg.RegisterItem("Test:Blade", new ItemType("Blade", ItemCategory.Weapon, 1, Damage: 10));
        reg.ModifyItem("Test:Blade", x => x with { Damage = 25 });
        AssertInt(reg.ItemsMutable["Test:Blade"].Damage).IsEqual(25);

        reg.ReplaceItem("Test:Blade", new ItemType("Super Blade", ItemCategory.Weapon, 1, Damage: 42));
        AssertInt(reg.ItemsMutable["Test:Blade"].Damage).IsEqual(42);
        AssertString(reg.ItemsMutable["Test:Blade"].DisplayName).IsEqual("Super Blade");

        reg.SetItemPrice("Test:Blade", 5000);
        reg.SetItemIcon("Test:Blade", new ItemIconInfo("Item_24", 24));
        reg.SetItemAutoReuse("Test:Blade", true);
        reg.SetItemChannel("Test:Blade", true);
        reg.SetItemToolStats("Test:Blade", new ToolStats(Pick: 120, Axe: 0, Hammer: 0, UseTime: 10, UseAnimation: 20, TileBoost: 2));
        reg.SetItemRarity("Test:Blade", 9, isExpert: true);
        reg.SetItemResearchCount("Test:Blade", 1);
        reg.SetShimmerDirect("Test:Blade", "WoodenSword", postMoonlord: true);
        reg.RegisterRecipe(new Recipe("Test:Blade", 1, [("Wood", 5)]));
        AssertInt(reg.RemoveRecipes(r => r.ResultItemId == "Test:Blade")).IsEqual(1);
        reg.RegisterLootTable("TestSlime", [new LootEntry("Gel", 1.0f)]);
        reg.AppendLootTable("TestSlime", [new LootEntry("Test:Blade", 0.5f)]);
        AssertInt(reg.LootTablesMutable["TestSlime"].Length).IsEqual(2);

        reg.Freeze();
        AssertBool(reg.IsFrozen).IsTrue();
        AssertInt(reg.ItemPrices["Test:Blade"]).IsEqual(5000);
        AssertBool(reg.ItemAutoReuse.Contains("Test:Blade")).IsTrue();
        AssertBool(reg.ItemChannelItems.Contains("Test:Blade")).IsTrue();
        AssertInt(reg.ItemToolStats["Test:Blade"].Pick).IsEqual(120);
        AssertInt(reg.ItemRarities["Test:Blade"]).IsEqual(9);
        AssertBool(reg.ItemExpertFlags["Test:Blade"]).IsTrue();
        AssertInt(reg.ItemResearchCounts["Test:Blade"]).IsEqual(1);
        AssertString(reg.ShimmerDirect["Test:Blade"]).IsEqual("WoodenSword");
        AssertBool(reg.ShimmerPostMoonlord.Contains("Test:Blade")).IsTrue();

        AssertThrowsInvalidOp(() =>
            reg.RegisterItem("Test:AfterFreeze", new ItemType("X", ItemCategory.Material, 1)));
        AssertThrowsInvalidOp(() =>
            reg.ModifyItem("Test:Blade", x => x with { Damage = 1 }));
        AssertThrowsInvalidOp(() => reg.SetItemPrice("Test:Blade", 1));
        AssertThrowsInvalidOp(() => reg.SetItemAutoReuse("Test:Blade", false));
        AssertThrowsInvalidOp(() => reg.SetItemRarity("Test:Blade", 1));
        AssertThrowsInvalidOp(() => reg.SetShimmerDirect("Test:Blade", null));
        AssertThrowsInvalidOp(() => reg.RemoveRecipes(_ => true));
    }

    private static void AssertThrowsInvalidOp(Action action)
    {
        bool threw = false;
        try { action(); }
        catch (InvalidOperationException) { threw = true; }
        AssertBool(threw).OverrideFailureMessage("Expected InvalidOperationException after Freeze().").IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PureDataJsonModOverridesAndExtendsAllRuntimeFacades()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"t3d_datamod_test_{Guid.NewGuid():N}");
        string modDir = Path.Combine(tempRoot, "TestDataMod");
        string dataDir = Path.Combine(modDir, "Data");
        Directory.CreateDirectory(dataDir);

        try
        {
            File.WriteAllText(Path.Combine(modDir, "manifest.json"), """
                {
                  "Name": "TestDataMod",
                  "DisplayName": "Test Data Mod",
                  "Version": "1.0.0",
                  "Author": "UnitTest"
                }
                """);

            File.WriteAllText(Path.Combine(dataDir, "items.json"), """
                {
                  "schemaVersion": 1,
                  "items": {
                    "TestDataMod:SuperPick": {
                      "displayName": "Super Pick",
                      "category": "Tool",
                      "maxStack": 1,
                      "damage": 35,
                      "icon": "Item_3509",
                      "price": 99999,
                      "autoReuse": true,
                      "tool": { "pick": 250, "useTime": 5, "useAnimation": 15, "tileBoost": 5 },
                      "rarity": 10,
                      "researchCount": 1
                    },
                    "WoodenSword": {
                      "override": true,
                      "damage": 77,
                      "price": 777
                    }
                  }
                }
                """);

            File.WriteAllText(Path.Combine(dataDir, "recipes.json"), """
                {
                  "schemaVersion": 1,
                  "remove": [
                    { "result": "Torch" }
                  ],
                  "recipes": [
                    {
                      "result": "TestDataMod:SuperPick",
                      "amount": 1,
                      "ingredients": [{ "id": "Wood", "amount": 3 }]
                    }
                  ]
                }
                """);

            File.WriteAllText(Path.Combine(dataDir, "shimmer.json"), """
                {
                  "schemaVersion": 1,
                  "direct": {
                    "TestDataMod:SuperPick": "CopperPickaxe"
                  }
                }
                """);

            File.WriteAllText(Path.Combine(dataDir, "loot_tables.json"), """
                {
                  "schemaVersion": 1,
                  "tables": {
                    "GreenSlime": {
                      "mode": "append",
                      "entries": [
                        { "itemId": "TestDataMod:SuperPick", "dropChance": 0.25 }
                      ]
                    }
                  }
                }
                """);

            File.WriteAllText(Path.Combine(dataDir, "buffs.json"), """
                {
                  "schemaVersion": 1,
                  "buffs": {
                    "TestDataMod:Turbo": {
                      "name": "Turbo",
                      "category": "Buff",
                      "defaultDuration": 60,
                      "effects": { "speedMultiplier": 0.5 }
                    }
                  }
                }
                """);

            ModLoader.ModsDirectoryOverride = tempRoot;
            ModLoader.UnloadAll();
            ModLoader.Initialize();

            // New item reflected across all runtime facades
            AssertBool(ItemRegistry.Exists("TestDataMod:SuperPick")).IsTrue();
            AssertInt(ItemRegistry.Get("TestDataMod:SuperPick").Damage).IsEqual(35);
            AssertInt(Trade.BuyPrice("TestDataMod:SuperPick")).IsEqual(99999);
            AssertBool(VanillaAutoReuse.HasAutoReuse("TestDataMod:SuperPick")).IsTrue();
            AssertInt(VanillaToolStats.Get("TestDataMod:SuperPick").Pick).IsEqual(250);
            AssertInt(VanillaToolStats.Get("TestDataMod:SuperPick").TileBoost).IsEqual(5);
            AssertInt(ItemRarity.Get("TestDataMod:SuperPick")).IsEqual(10);
            AssertInt(JourneyResearchCatalog.RequirementFor("TestDataMod:SuperPick")).IsEqual(1);
            AssertObject(ItemIcons.Icon("TestDataMod:SuperPick")).IsNotNull();
            AssertString(ShimmerTransforms.GetDirectTarget("TestDataMod:SuperPick", null)).IsEqual("CopperPickaxe");

            // Partial override preserves unspecified vanilla fields
            var sword = ItemRegistry.Get("WoodenSword");
            AssertInt(sword.Damage).IsEqual(77);
            AssertString(sword.DisplayName).IsEqual("Wooden Sword");
            AssertInt((int)sword.Category).IsEqual((int)ItemCategory.Weapon);
            AssertInt(Trade.BuyPrice("WoodenSword")).IsEqual(777);
            AssertObject(ItemIcons.Icon("WoodenSword")).IsNotNull();

            // Recipe add + remove
            var allRecipes = CraftingSystem.AllRecipes().ToList();
            AssertBool(allRecipes.Any(r => r.ResultItemId == "TestDataMod:SuperPick")).IsTrue();
            AssertBool(allRecipes.Any(r => r.ResultItemId == "Torch")).IsFalse();

            // Loot table append preserves existing vanilla drops
            var slimeLoot = LootComponent.GetDefaultTable("GreenSlime");
            AssertBool(slimeLoot.Any(e => e.ItemId == "Gel")).IsTrue();
            AssertBool(slimeLoot.Any(e => e.ItemId == "CopperCoin")).IsTrue();
            AssertBool(slimeLoot.Any(e => e.ItemId == "TestDataMod:SuperPick")).IsTrue();

            // Custom buff registered
            AssertBool(BuffRegistry.Exists("TestDataMod:Turbo")).IsTrue();
            AssertFloat(BuffRegistry.Get("TestDataMod:Turbo").Effects!.SpeedMultiplier).IsEqualApprox(0.5f, 0.0001f);
        }
        finally
        {
            ModLoader.ModsDirectoryOverride = null;
            ModLoader.UnloadAll();
            ModLoader.Initialize();
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [TestCase]
    public void InvalidJsonPackReportsErrorsWithoutThrowing()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"t3d_badjson_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            // Invalid category + non-positive maxStack
            File.WriteAllText(Path.Combine(tempDir, "items.json"), """
                {
                  "schemaVersion": 1,
                  "items": {
                    "BadMod:Cat": { "displayName": "Bad Cat", "category": "NotACategory", "maxStack": 1 },
                    "BadMod:Stack": { "displayName": "Bad Stack", "category": "Material", "maxStack": 0 },
                    "BadMod:Good": { "displayName": "Good Item", "category": "Material", "maxStack": 10 }
                  }
                }
                """);
            // Malformed JSON syntax
            File.WriteAllText(Path.Combine(tempDir, "recipes.json"), "{ invalid json !!!");
            // Unsupported schema version
            File.WriteAllText(Path.Combine(tempDir, "buffs.json"), """{ "schemaVersion": 99, "buffs": {} }""");

            var reg = new ContentRegistry();
            var result = DataPackLoader.LoadDirectory(reg, tempDir);

            AssertInt(result.ItemsAdded).IsEqual(1);
            AssertBool(reg.ItemsMutable.ContainsKey("BadMod:Good")).IsTrue();
            AssertInt(result.Errors.Count).IsGreaterEqual(4);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
