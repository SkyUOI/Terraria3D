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
/// ITEM-STUB-LIGHTING batch: 102 lighting stubs, 6 imported missing icons, 92 recipe results
/// plus 4 special vanilla sources (UltrabrightTorch, BoneTorch, DjinnLamp, ShimmerTorch).
/// </summary>
[TestSuite]
public partial class LightingBatchTests
{
    private static readonly (string Id, int VanillaItemId)[] Batch =
    [
        ("Candle", 105), ("CopperChandelier", 106), ("SilverChandelier", 107), ("GoldChandelier", 108),
        ("WaterCandle", 148), ("TikiTorch", 342), ("ChineseLantern", 344), ("SkullLantern", 347),
        ("BlueTorch", 427), ("RedTorch", 428), ("GreenTorch", 429), ("PurpleTorch", 430),
        ("WhiteTorch", 431), ("YellowTorch", 432), ("CursedTorch", 523), ("TinChandelier", 710),
        ("TungstenChandelier", 711), ("PlatinumChandelier", 712), ("PlatinumCandle", 713),
        ("IceTorch", 974), ("OrangeTorch", 1245), ("IchorTorch", 1333), ("HangingJackOLantern", 1808),
        ("JackOLantern", 1813), ("HeartLantern", 1859), ("HoneyLantern", 2035),
        ("EbonwoodChandelier", 2056), ("FleshChandelier", 2057), ("HoneyChandelier", 2058),
        ("PearlwoodChandelier", 2061), ("LihzahrdChandelier", 2062), ("SpookyChandelier", 2064),
        ("GlassChandelier", 2065), ("FleshLamp", 2084), ("SpookyLamp", 2091), ("LivingWoodLamp", 2131),
        ("UltrabrightTorch", 2274), ("PalmWoodCandle", 2523), ("PalmWoodChandelier", 2525),
        ("PalmWoodLantern", 2530), ("PalmWoodLamp", 2533), ("MushroomCandle", 2542),
        ("MushroomChandelier", 2543), ("MushroomLantern", 2546), ("MushroomLamp", 2547),
        ("BorealWoodCandle", 2556), ("BorealWoodChandelier", 2558), ("BorealWoodLamp", 2563),
        ("BorealWoodLantern", 2564), ("SlimeCandle", 2571), ("SlimeChandelier", 2573),
        ("SlimeLamp", 2578), ("SlimeLantern", 2579), ("PumpkinLantern", 2641),
        ("BlueDungeonLamp", 2645), ("GreenDungeonChandelier", 2653), ("PinkDungeonChandelier", 2654),
        ("SteampunkChandelier", 2655), ("ObsidianChandelier", 2657), ("GreenDungeonCandelabra", 2665),
        ("PinkDungeonCandelabra", 2666), ("PumpkinCandelabra", 2668), ("MartianChandelier", 2813),
        ("MartianHoverCandle", 2818), ("MartianLantern", 2820), ("MartianTableLamp", 2825),
        ("BoneTorch", 3004), ("RainbowTorch", 3045), ("PinkTorch", 3114), ("PeaceCandle", 3117),
        ("MeteoriteLamp", 3135), ("MarbleLamp", 3136), ("GraniteLamp", 3137), ("MeteoriteLantern", 3138),
        ("MarbleLantern", 3139), ("GraniteLantern", 3140), ("MeteoriteCandle", 3171),
        ("MarbleCandle", 3172), ("GraniteCandle", 3173), ("MeteoriteChandelier", 3177),
        ("MarbleChandelier", 3178), ("GraniteChandelier", 3179), ("DjinnLamp", 3795),
        ("CrystalCandle", 3890), ("CrystalLantern", 3891), ("CrystalLamp", 3892),
        ("CrystalChandelier", 3894), ("SpiderCandle", 3936), ("SpiderChandelier", 3938),
        ("SpiderLamp", 3942), ("SpiderLantern", 3943), ("DesertTorch", 4383), ("CoralTorch", 4384),
        ("CorruptTorch", 4385), ("CrimsonTorch", 4386), ("HallowedTorch", 4387),
        ("AshWoodCandle", 5195), ("AshWoodChandelier", 5197), ("AshWoodLamp", 5201),
        ("AshWoodLantern", 5202), ("ShadowCandle", 5322), ("ShimmerTorch", 5353),
    ];

    private static readonly HashSet<string> UnobtainableLighting = new(StringComparer.Ordinal)
    {
        "BlueDungeonLamp", "GreenDungeonChandelier", "PinkDungeonChandelier",
        "ObsidianChandelier", "GreenDungeonCandelabra", "PinkDungeonCandelabra",
    };

    private static readonly HashSet<string> SpecialSources = new(StringComparer.Ordinal)
    {
        "UltrabrightTorch", "BoneTorch", "DjinnLamp", "ShimmerTorch",
    };

    [TestCase]
    [RequireGodotRuntime]
    public void LightingBatchIconsRecipesAndSpecialSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();
        ItemRegistry.SetRegistry(items);

        AssertInt(Batch.Length).IsEqual(102);
        AssertInt(Batch.Count(entry => !UnobtainableLighting.Contains(entry.Id))).IsEqual(96);

        foreach (var (id, vanillaId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing lighting item {id}").IsTrue();
            string iconPath = $"res://resources/images/Item_{vanillaId}.png";
            AssertBool(ResourceLoader.Exists(iconPath))
                .OverrideFailureMessage($"Missing lighting icon {iconPath}").IsTrue();
            AssertObject(ItemIcons.Icon(id))
                .OverrideFailureMessage($"ItemIcons.Icon null for lighting {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            AssertString(TranslationServer.Translate(nameKey).ToString())
                .OverrideFailureMessage($"Missing localized lighting name {nameKey}").IsNotEqual(nameKey);
            bool placedModel = PlacedHouseItem.HasModel(id);
            AssertBool(placedModel || DropVisual.ModelFor(id) != null)
                .OverrideFailureMessage($"Missing placed/drop model for lighting {id}").IsTrue();
            if (placedModel)
                AssertObject(PlacedHouseItem.MeshFor(id))
                    .OverrideFailureMessage($"Lighting model load failed for {id}").IsNotNull();
        }

        int recipeCount = 0;
        foreach (var recipe in recipes.Where(r => Batch.Any(entry => entry.Id == r.ResultItemId)))
        {
            recipeCount++;
            AssertBool(!UnobtainableLighting.Contains(recipe.ResultItemId))
                .OverrideFailureMessage($"{recipe.ResultItemId} should not have a recipe").IsTrue();
            foreach (var (ingredient, amount) in recipe.Ingredients)
            {
                AssertBool(items.ContainsKey(ingredient))
                    .OverrideFailureMessage($"{recipe.ResultItemId} missing ingredient {ingredient}").IsTrue();
                AssertInt(amount).OverrideFailureMessage($"{recipe.ResultItemId} ingredient amount").IsGreater(0);
            }
            if (!string.IsNullOrEmpty(recipe.RequiredStation))
                AssertBool(items.ContainsKey(recipe.RequiredStation))
                    .OverrideFailureMessage($"{recipe.ResultItemId} unknown station {recipe.RequiredStation}").IsTrue();
        }
        AssertInt(recipeCount).IsEqual(92);

        foreach (string id in UnobtainableLighting)
        {
            AssertBool(!recipes.Any(r => r.ResultItemId == id))
                .OverrideFailureMessage($"Unobtainable lighting {id} must not be recipe result").IsTrue();
            AssertBool(!SpecialSources.Contains(id)).IsTrue();
        }
        AssertInt(SpecialSources.Count).IsEqual(4);
        foreach (string id in SpecialSources)
            AssertBool(recipes.Any(r => r.ResultItemId == id))
                .OverrideFailureMessage($"Special source {id} must not also be a recipe result").IsFalse();

        // Special source 1: Skeleton Merchant sells Bone Torch in the first half of the minute.
        var skeletonStock = TownNpcSystem.BuildSkeletonMerchantStock(null);
        AssertBool(skeletonStock.Contains("BoneTorch"))
            .OverrideFailureMessage("Skeleton Merchant should sell BoneTorch at minute 0").IsTrue();

        // Special source 2: DesertDjinn drop table contains DjinnLamp (1/40).
        var desertDjinnLoot = ModLoader.Content.LootTables["DesertDjinn"];
        AssertBool(desertDjinnLoot.Any(entry => entry.ItemId == "DjinnLamp" && entry.DropChance > 0f))
            .OverrideFailureMessage("DesertDjinn loot table missing DjinnLamp").IsTrue();

        // Special source 3: Torch shimmer transforms to ShimmerTorch.
        AssertString(ShimmerTransforms.GetDirectTarget("Torch", null)).IsEqual("ShimmerTorch");
        AssertBool(ShimmerTransforms.Resolve("Torch", 1, null).NewItemId == "ShimmerTorch").IsTrue();

        // Special source 4: Travelling Merchant rotating pool includes UltrabrightTorch.
        bool travelingFound = false;
        for (int seed = 0; seed < 256 && !travelingFound; seed++)
        {
            var stock = TravelingMerchantShop.GenerateStock(seed, new TravelShopContext());
            if (stock.Contains("UltrabrightTorch")) travelingFound = true;
        }
        AssertBool(travelingFound)
            .OverrideFailureMessage("Travelling Merchant never offered UltrabrightTorch in 256 seeds").IsTrue();
    }
}
