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
/// ITEM-STUB-RECIPE-LOOT-CHEST-SOURCES: verifies 40 remaining registered_stub items with
/// implemented acquisition sources: 13 VanillaRecipes craft results, 10 VanillaLootTables
/// enemy drops, and 17 world-structure chest items (chest placement/loot verified by the
/// existing test_world_structures_3d.gd suite).
/// </summary>
[TestSuite]
public partial class RecipeLootChestSourceAuditTests
{
    private static readonly (string Id, int IconId)[] Batch =
    [
        // 13 recipe results.
        ("AncientArmorHat", 3773), ("ArcaneFlower", 3991), ("CapricornMask", 5057),
        ("FloretProtectorHelmet", 5054), ("GarlandHat", 5099), ("HerosHat", 247),
        ("Leather", 259), ("PlaguebringerGreaves", 5047), ("PlaguebringerHelmet", 5045),
        ("RoninHat", 5048), ("SuperHeroMask", 4652), ("TVHeadMask", 5061), ("WeldingMask", 5596),
        // 10 enemy drops.
        ("CrossNecklace", 554), ("DualHook", 437), ("MagicDagger", 517),
        ("PhilosophersStone", 535), ("RavenFeather", 5576), ("StarCloak", 532),
        ("TatteredBeeWing", 1521), ("UnicornHorn", 526), ("VikingHelmet", 879),
        ("SoulofFlight", 575),
        // 17 world-structure chest items.
        ("AquaScepter", 157), ("BlueMoon", 163), ("DarkLance", 274), ("Flamelash", 218),
        ("FlareGun", 930), ("FlowerofFire", 112), ("FlyingCarpet", 934), ("Handgun", 164),
        ("HellwingBow", 3019), ("LivingWoodWand", 832), ("Muramasa", 155), ("PharaohsMask", 848),
        ("ShoeSpikes", 975), ("Sunfury", 220), ("Terragrim", 4144), ("Valor", 3317),
        ("WebSlinger", 939),
    ];

    private static readonly (string Result, string? Station, (string ItemId, int Amount)[] Ingredients)[] RecipeExpectations =
    [
        ("AncientArmorHat", "WorkBench", [("Silk", 15), ("AncientCloth", 5)]),
        ("ArcaneFlower", "IronAnvil", [("ManaFlower", 1), ("PutridScent", 1)]),
        ("CapricornMask", "WorkBench", [("Coral", 15), ("FallenStar", 5)]),
        ("FloretProtectorHelmet", "WorkBench", [("Glass", 20), ("DirtBlock", 10), ("Daybloom", 1)]),
        ("GarlandHat", null, [
            ("Daybloom", 1), ("Moonglow", 1), ("Blinkroot", 1), ("Waterleaf", 1),
            ("Deathweed", 1), ("Shiverthorn", 1), ("Fireblossom", 1),
        ]),
        ("HerosHat", "WorkBench", [("Silk", 20), ("GreenThread", 3)]),
        ("Leather", "WorkBench", [("RottenChunk", 5)]),
        ("PlaguebringerGreaves", "WorkBench", [("Silk", 20), ("Vertebrae", 10), ("BlackDye", 1)]),
        ("PlaguebringerHelmet", "WorkBench", [("Vertebrae", 10), ("Bone", 10)]),
        ("RoninHat", "WorkBench", [("ClayBlock", 10), ("Firefly", 3)]),
        ("SuperHeroMask", "WorkBench", [("Silk", 20), ("GreenThread", 3)]),
        ("TVHeadMask", "WorkBench", [("Glass", 10), ("Wire", 10)]),
        ("WeldingMask", "MythrilAnvil", [("IronBar", 10), ("MythrilBar", 5)]),
    ];

    private static readonly (string Entity, string ItemId, float Chance, int Min, int Max, bool HardmodeOnly)[] LootExpectations =
    [
        // Hardmode Mimic one-of-six pool (each 1/6).
        ("Mimic", "CrossNecklace", 1f / 6f, 1, 1, true),
        ("Mimic", "DualHook", 1f / 6f, 1, 1, true),
        ("Mimic", "MagicDagger", 1f / 6f, 1, 1, true),
        ("Mimic", "PhilosophersStone", 1f / 6f, 1, 1, true),
        ("Mimic", "StarCloak", 1f / 6f, 1, 1, true),
        ("Raven", "RavenFeather", 0.1f, 1, 1, false),
        ("Unicorn", "UnicornHorn", 1f, 1, 1, false),
        ("WyvernHead", "SoulofFlight", 1f, 5, 10, false),
        ("MossHornet", "TatteredBeeWing", 0.01f, 1, 1, true),
        ("ArmoredViking", "VikingHelmet", 0.02f, 1, 1, false),
    ];

    private static readonly string[] WorldChestItems =
    [
        "AquaScepter", "BlueMoon", "DarkLance", "Flamelash", "FlareGun", "FlowerofFire",
        "FlyingCarpet", "Handgun", "HellwingBow", "LivingWoodWand", "Muramasa", "PharaohsMask",
        "ShoeSpikes", "Sunfury", "Terragrim", "Valor", "WebSlinger",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void RecipeLootAndChestStubItemsHaveVerifiedSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(40);
        AssertInt(Batch.Select(b => b.Id).Distinct().Count()).IsEqual(40);
        AssertInt(RecipeExpectations.Length).IsEqual(13);
        AssertInt(LootExpectations.Select(l => l.ItemId).Distinct().Count()).IsEqual(10);
        AssertInt(WorldChestItems.Length).IsEqual(17);
        AssertInt(RecipeExpectations.Select(r => r.Result)
            .Concat(LootExpectations.Select(l => l.ItemId))
            .Concat(WorldChestItems).Distinct().Count()).IsEqual(40);

        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping/load for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        // 13 craftable stub items: exact recipe result, station and ingredient counts.
        foreach (var (result, station, ingredients) in RecipeExpectations)
        {
            var recipe = recipes.FirstOrDefault(r => r.ResultItemId == result);
            AssertObject(recipe).OverrideFailureMessage($"Missing recipe result {result}").IsNotNull();
            if (recipe == null) continue;
            AssertInt(recipe.ResultAmount).OverrideFailureMessage($"{result} result amount").IsEqual(1);
            AssertString(recipe.RequiredStation ?? string.Empty).OverrideFailureMessage($"{result} station")
                .IsEqual(station ?? string.Empty);
            AssertBool(recipe.NeedEctoMist).OverrideFailureMessage($"{result} should not need Ecto Mist").IsFalse();
            AssertInt(recipe.Ingredients.Length).OverrideFailureMessage($"{result} ingredient count")
                .IsEqual(ingredients.Length);
            foreach (var (ingredientId, amount) in ingredients)
            {
                AssertBool(recipe.Ingredients.Any(i => i.ItemId == ingredientId && i.Amount == amount))
                    .OverrideFailureMessage($"{result} missing ingredient {ingredientId} x{amount}").IsTrue();
            }
        }

        // 10 enemy-drop stub items: exact loot row values.
        var tables = ModLoader.Content.LootTables;
        foreach (var (entityId, itemId, chance, min, max, hardmodeOnly) in LootExpectations)
        {
            AssertBool(tables.TryGetValue(entityId, out var entries))
                .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
            if (!tables.TryGetValue(entityId, out entries)) continue;
            var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
            AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
            if (entry == null) continue;
            AssertBool(MathF.Abs(entry.DropChance - chance) < 0.0001f)
                .OverrideFailureMessage($"{entityId} {itemId} chance {entry.DropChance} != {chance}").IsTrue();
            AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min").IsEqual(min);
            AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max").IsEqual(max);
            AssertBool(entry.HardmodeOnly).OverrideFailureMessage($"{entityId} {itemId} hardmode flag").IsEqual(hardmodeOnly);
        }

        // 17 world chest items are verified in-scene by tests/gdunit/test_world_structures_3d.gd
        // (Dungeon/Living Tree/Pyramid/Enchanted Shrine/Ice/Underworld/Ocean chests).
        foreach (string id in WorldChestItems)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Chest item {id} not registered").IsTrue();
        }
    }
}
