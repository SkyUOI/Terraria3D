using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-PAINT-BUCKETS batch: 30 paint items gain vanilla icons and verify
/// Painter shop (16 base + hardmode Shadow/Negative) and 12 Deep paint recipes.
/// </summary>
[TestSuite]
public partial class PaintBucketBatchTests
{
    private static readonly (string Id, int VanillaItemId)[] Batch =
    [
        ("RedPaint", 1073), ("OrangePaint", 1074), ("YellowPaint", 1075), ("LimePaint", 1076),
        ("GreenPaint", 1077), ("TealPaint", 1078), ("CyanPaint", 1079), ("SkyBluePaint", 1080),
        ("BluePaint", 1081), ("PurplePaint", 1082), ("VioletPaint", 1083), ("PinkPaint", 1084),
        ("DeepRedPaint", 1085), ("DeepOrangePaint", 1086), ("DeepYellowPaint", 1087),
        ("DeepLimePaint", 1088), ("DeepGreenPaint", 1089), ("DeepTealPaint", 1090),
        ("DeepCyanPaint", 1091), ("DeepSkyBluePaint", 1092), ("DeepBluePaint", 1093),
        ("DeepPurplePaint", 1094), ("DeepVioletPaint", 1095), ("DeepPinkPaint", 1096),
        ("BlackPaint", 1097), ("WhitePaint", 1098), ("GrayPaint", 1099),
        ("BrownPaint", 1966), ("ShadowPaint", 1967), ("NegativePaint", 1968),
    ];

    private static readonly string[] BasePaints =
    [
        "RedPaint", "OrangePaint", "YellowPaint", "LimePaint", "GreenPaint", "TealPaint",
        "CyanPaint", "SkyBluePaint", "BluePaint", "PurplePaint", "VioletPaint", "PinkPaint",
        "BlackPaint", "GrayPaint", "WhitePaint", "BrownPaint",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void PaintBucketsHaveIconsAndSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();

        AssertInt(Batch.Length).IsEqual(30);
        foreach (var (id, vanillaId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing paint item {id}").IsTrue();
            if (items.TryGetValue(id, out var type))
            {
                AssertBool(type.Category == ItemCategory.Material)
                    .OverrideFailureMessage($"{id} category should stay Material placeholder").IsTrue();
                AssertInt(type.MaxStack).OverrideFailureMessage($"{id} max stack").IsEqual(9999);
            }
            string iconPath = $"res://resources/images/Item_{vanillaId}.png";
            AssertBool(ResourceLoader.Exists(iconPath))
                .OverrideFailureMessage($"Missing paint icon {iconPath}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Null paint icon for {id}").IsNotNull();
            AssertObject(DropVisual.ModelFor(id)).OverrideFailureMessage($"Missing paint drop model {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            AssertString(TranslationServer.Translate(nameKey).ToString())
                .OverrideFailureMessage($"Missing localized paint name {nameKey}").IsNotEqual(nameKey);
        }

        int deepRecipeCount = 0;
        foreach (var recipe in recipes.Where(r => Batch.Any(entry => entry.Id == r.ResultItemId)))
        {
            deepRecipeCount++;
            AssertBool(recipe.ResultItemId.StartsWith("Deep", StringComparison.Ordinal))
                .OverrideFailureMessage($"Unexpected non-Deep paint recipe {recipe.ResultItemId}").IsTrue();
            foreach (var (ingredient, amount) in recipe.Ingredients)
            {
                AssertBool(items.ContainsKey(ingredient))
                    .OverrideFailureMessage($"{recipe.ResultItemId} missing ingredient {ingredient}").IsTrue();
                AssertInt(amount).IsGreater(0);
            }
            if (!string.IsNullOrEmpty(recipe.RequiredStation))
                AssertBool(items.ContainsKey(recipe.RequiredStation))
                    .OverrideFailureMessage($"{recipe.ResultItemId} unknown station {recipe.RequiredStation}").IsTrue();
        }
        AssertInt(deepRecipeCount).IsEqual(12);
        AssertBool(Batch.Where(entry => !entry.Id.StartsWith("Deep", StringComparison.Ordinal))
                .All(entry => !recipes.Any(r => r.ResultItemId == entry.Id)))
            .OverrideFailureMessage("Base/special paints are shop goods, not recipes").IsTrue();

        var stock = TownNpcSystem.BuildPainterStock(null);
        foreach (string id in BasePaints)
            AssertBool(stock.Contains(id)).OverrideFailureMessage($"Painter base stock missing {id}").IsTrue();
        AssertBool(stock.Contains("ShadowPaint")).OverrideFailureMessage("ShadowPaint needs Hardmode").IsFalse();
        AssertBool(stock.Contains("NegativePaint")).OverrideFailureMessage("NegativePaint needs Hardmode").IsFalse();
    }
}
