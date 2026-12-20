using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-FOOD-JOJACOLA-WELLFED-BATCH: vanilla Item 5275 food data and Well Fed stats.</summary>
[TestSuite]
public partial class JojaColaFoodTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaJojaColaFoodAndWellFedData()
    {
        ModLoader.Initialize();

        AssertBool(ModLoader.Content.Items.TryGetValue("JojaCola", out var cola))
            .OverrideFailureMessage("JojaCola must be registered").IsTrue();
        AssertString(cola!.DisplayName).IsEqual("Joja Cola");
        AssertInt((int)cola.Category).IsEqual((int)ItemCategory.Consumable);
        AssertInt(cola.MaxStack).IsEqual(999);
        AssertBool(cola.IsConsumable).IsTrue();
        AssertString(cola.BuffOnUse ?? string.Empty).IsEqual("WellFed1");
        // Item.cs SetFoodDefaults(5275): DefaultToFood(..., buff 26, buffTime 7200 ticks = 120 s).
        AssertFloat(cola.BuffDuration ?? -1f).IsEqual(120f);

        AssertBool(ModLoader.Content.Buffs.TryGetValue("WellFed1", out var wellFed))
            .OverrideFailureMessage("WellFed1 must be registered").IsTrue();
        AssertString(wellFed!.Name).IsEqual("Well Fed");
        AssertString(wellFed.Group).IsEqual("WellFed");
        AssertObject(wellFed.Effects).IsNotNull();
        AssertInt(wellFed.Effects!.DefenseBonus).IsEqual(2);
        AssertFloat(wellFed.Effects.SpeedMultiplier).IsEqual(0.20f);

        AssertBool(ModLoader.Content.Buffs.TryGetValue("WellFed2", out var plenty))
            .OverrideFailureMessage("WellFed2 must be registered").IsTrue();
        AssertString(plenty!.Name).IsEqual("Plenty Satisfied");
        AssertString(plenty.Group).IsEqual("WellFed");
        AssertObject(plenty.Effects).IsNotNull();
        AssertInt(plenty.Effects!.DefenseBonus).IsEqual(3);
        AssertFloat(plenty.Effects.SpeedMultiplier).IsEqual(0.30f);

        foreach (string key in new[]
        {
            "Items.ItemName.JojaCola",
            "Items.ItemTooltip.JojaCola",
            "Items.CommonItemTooltip.MinorStats",
            "Game.BuffName.WellFed",
            "Game.BuffDescription.WellFed",
            "Legacy.LegacyTooltip.35",
        })
        {
            string text = TranslationServer.Translate(key).ToString();
            AssertBool(text != key && text.Length > 0)
                .OverrideFailureMessage($"missing Joja Cola / Well Fed localization: {key}").IsTrue();
        }
    }
}
