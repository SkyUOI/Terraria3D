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
/// ITEM-STUB-DYE-BOTTLES batch: import all missing vanilla dye-bottle icons and verify
/// 94 obtainable dye sources (79 recipes, Dye Trader/Stylist stock, developer bag).
/// </summary>
[TestSuite]
public partial class DyeBottleBatchTests
{
    private static readonly (string Id, int VanillaItemId)[] Batch =
    [
        ("RedDye", 1007), ("OrangeDye", 1008), ("YellowDye", 1009), ("LimeDye", 1010),
        ("GreenDye", 1011), ("TealDye", 1012), ("CyanDye", 1013), ("SkyBlueDye", 1014),
        ("BlueDye", 1015), ("PurpleDye", 1016), ("VioletDye", 1017), ("PinkDye", 1018),
        ("RedandBlackDye", 1019), ("OrangeandBlackDye", 1020), ("YellowandBlackDye", 1021),
        ("LimeandBlackDye", 1022), ("GreenandBlackDye", 1023), ("TealandBlackDye", 1024),
        ("CyanandBlackDye", 1025), ("SkyBlueandBlackDye", 1026), ("BlueandBlackDye", 1027),
        ("PurpleandBlackDye", 1028), ("VioletandBlackDye", 1029), ("PinkandBlackDye", 1030),
        ("FlameDye", 1031), ("FlameAndBlackDye", 1032), ("GreenFlameDye", 1033),
        ("GreenFlameAndBlackDye", 1034), ("BlueFlameDye", 1035), ("BlueFlameAndBlackDye", 1036),
        ("SilverDye", 1037), ("BrightRedDye", 1038), ("BrightOrangeDye", 1039),
        ("BrightYellowDye", 1040), ("BrightLimeDye", 1041), ("BrightGreenDye", 1042),
        ("BrightTealDye", 1043), ("BrightCyanDye", 1044), ("BrightSkyBlueDye", 1045),
        ("BrightBlueDye", 1046), ("BrightPurpleDye", 1047), ("BrightVioletDye", 1048),
        ("BrightPinkDye", 1049), ("BlackDye", 1050), ("RedandSilverDye", 1051),
        ("OrangeandSilverDye", 1052), ("YellowandSilverDye", 1053), ("LimeandSilverDye", 1054),
        ("GreenandSilverDye", 1055), ("TealandSilverDye", 1056), ("CyanandSilverDye", 1057),
        ("SkyBlueandSilverDye", 1058), ("BlueandSilverDye", 1059), ("PurpleandSilverDye", 1060),
        ("VioletandSilverDye", 1061), ("PinkandSilverDye", 1062), ("IntenseFlameDye", 1063),
        ("IntenseGreenFlameDye", 1064), ("IntenseBlueFlameDye", 1065), ("RainbowDye", 1066),
        ("IntenseRainbowDye", 1067), ("YellowGradientDye", 1068), ("CyanGradientDye", 1069),
        ("VioletGradientDye", 1070), ("TeamDye", 1969), ("LifeHairDye", 1977),
        ("ManaHairDye", 1978), ("DepthHairDye", 1979), ("MoneyHairDye", 1980),
        ("TimeHairDye", 1981), ("TeamHairDye", 1982), ("PartyHairDye", 1984),
        ("RainbowHairDye", 1985), ("SpeedHairDye", 1986), ("MartianHairDye", 2863),
        ("BrownDye", 2874), ("BrownAndBlackDye", 2875), ("BrightBrownDye", 2876),
        ("BrownAndSilverDye", 2877), ("TwilightHairDye", 3259), ("SolarDye", 3526),
        ("NebulaDye", 3527), ("VortexDye", 3528), ("StardustDye", 3529), ("VoidDye", 3530),
        ("ShiftingPearlSandsDye", 3535), ("FlameAndSilverDye", 3550),
        ("GreenFlameAndSilverDye", 3551), ("BlueFlameAndSilverDye", 3552),
        ("BlackAndWhiteDye", 3557), ("BrightSilverDye", 3558), ("SilverAndBlackDye", 3559),
        ("PinkGelDye", 3562), ("LokisDye", 3599), ("ColorOnlyDye", 3978),
        ("FogboundDye", 4662), ("BloodbathDye", 4663),
    ];

    private static readonly HashSet<string> Excluded = new(StringComparer.Ordinal)
    {
        "TeamDye", "TeamHairDye", "ColorOnlyDye",
    };

    [TestCase]
    [RequireGodotRuntime]
    public void DyeBottlesHaveIconsRecipesAndVanillaSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();

        AssertInt(Batch.Length).IsEqual(97);
        AssertInt(Batch.Count(entry => !Excluded.Contains(entry.Id))).IsEqual(94);

        foreach (var (id, vanillaId) in Batch)
        {
            string iconPath = $"res://resources/images/Item_{vanillaId}.png";
            AssertBool(ResourceLoader.Exists(iconPath))
                .OverrideFailureMessage($"Missing dye icon resource {iconPath}").IsTrue();
            AssertObject(ItemIcons.Icon(id))
                .OverrideFailureMessage($"ItemIcons.Icon null for dye {id}").IsNotNull();

            if (id == "ColorOnlyDye")
            {
                // Vanilla ItemID.Sets.Deprecated / project DropVisual: art kept, intentionally not registered.
                AssertBool(items.ContainsKey(id))
                    .OverrideFailureMessage("ColorOnlyDye is deprecated and should stay unregistered").IsFalse();
                AssertBool(recipes.Any(r => r.ResultItemId == id))
                    .OverrideFailureMessage("ColorOnlyDye must not have a crafting recipe").IsFalse();
                continue;
            }

            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered dye {id}").IsTrue();
            if (!items.TryGetValue(id, out var type)) continue;
            bool dye = PlayerAppearance.IsDyeItem(id);
            AssertBool(type.Category == (dye ? ItemCategory.Consumable : ItemCategory.Material))
                .OverrideFailureMessage($"{id} unexpected category {type.Category}").IsTrue();
            AssertInt(type.MaxStack).OverrideFailureMessage($"{id} max stack").IsEqual(dye ? 99 : 9999);

            string nameKey = $"Items.ItemName.{id}";
            AssertString(TranslationServer.Translate(nameKey).ToString())
                .OverrideFailureMessage($"Missing localized dye name {nameKey}").IsNotEqual(nameKey);
            AssertObject(DropVisual.ModelFor(id))
                .OverrideFailureMessage($"{id} missing drop model resource").IsNotNull();
        }

        int recipeCount = 0;
        foreach (var recipe in recipes.Where(r => Batch.Any(entry => entry.Id == r.ResultItemId)))
        {
            recipeCount++;
            AssertBool(items.ContainsKey(recipe.ResultItemId))
                .OverrideFailureMessage($"Recipe result {recipe.ResultItemId} missing item").IsTrue();
            foreach (var (ingredient, amount) in recipe.Ingredients)
            {
                AssertBool(items.ContainsKey(ingredient))
                    .OverrideFailureMessage($"{recipe.ResultItemId} recipe missing ingredient {ingredient}").IsTrue();
                AssertInt(amount).OverrideFailureMessage(
                    $"{recipe.ResultItemId} ingredient {ingredient} amount").IsGreater(0);
            }
            if (!string.IsNullOrEmpty(recipe.RequiredStation))
            {
                AssertBool(items.ContainsKey(recipe.RequiredStation))
                    .OverrideFailureMessage(
                        $"{recipe.ResultItemId} recipe unknown station {recipe.RequiredStation}").IsTrue();
            }
        }
        AssertInt(recipeCount).IsEqual(79);
        AssertBool(Excluded.Where(id => id != "ColorOnlyDye")
                .All(id => !recipes.Any(r => r.ResultItemId == id)))
            .OverrideFailureMessage("Team dyes are not recipe results").IsTrue();
        AssertBool(!recipes.Any(r => r.ResultItemId == "SilverDye")).IsTrue();
        AssertBool(!recipes.Any(r => r.ResultItemId == "BrownDye")).IsTrue();

        // Shop and developer-bag acquisition sources already present in production code.
        var dyeTrader = TownNpcSystem.BuildDyeTraderStock(null);
        foreach (string id in new[] { "SilverDye", "BrownDye", "ShadowDye", "NegativeDye" })
            AssertBool(dyeTrader.Contains(id)).OverrideFailureMessage($"DyeTrader base stock missing {id}").IsTrue();
        AssertBool(dyeTrader.Contains("TeamDye"))
            .OverrideFailureMessage("TeamDye is gated to multiplayer clients").IsFalse();
        var stylist = TownNpcSystem.BuildStylistStock(null);
        AssertBool(stylist.Contains("DepthHairDye")).OverrideFailureMessage("Stylist missing DepthHairDye").IsTrue();
        AssertBool(DeveloperArmorCatalog.Sets.Any(set => set.ItemIds.Contains("LokisDye")))
            .OverrideFailureMessage("Developer bag set missing LokisDye").IsTrue();

        foreach (string id in new[]
        {
            "RedandBlackDye", "BrightRedDye", "RainbowDye", "SolarDye", "PinkGelDye",
            "FogboundDye", "BloodbathDye", "LokisDye",
        })
        {
            AssertBool(PlayerAppearance.TryGetDyeColor(id, out _))
                .OverrideFailureMessage($"Missing vanilla dye color for {id}").IsTrue();
        }
    }
}
