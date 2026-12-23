using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-GLOBAL-DROPS-YOYOS: verifies vanilla ItemDropDatabase.RegisterYoyos
/// global drop metadata/constants and registered item assets for Cascade,
/// Amarok, Yelets and HelFire.
/// </summary>
[TestSuite]
public partial class YoyoDropSourcesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GlobalYoyoDropItemsAndConstantsMatchVanillaRegisterYoyos()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId, damage) in new[]
                 {
                     ("Cascade", 3282, 27),
                     ("Amarok", 3289, 47),
                     ("Yelets", 3286, 60),
                     ("HelFire", 3290, 43),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", System.StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Weapon).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack").IsEqual(1);
            AssertInt(items[id].Damage).OverrideFailureMessage($"{id} damage").IsEqual(damage);
        }

        AssertString(YoyoDropRules.CascadeItemId).IsEqual("Cascade");
        AssertString(YoyoDropRules.AmarokItemId).IsEqual("Amarok");
        AssertString(YoyoDropRules.YeletsItemId).IsEqual("Yelets");
        AssertString(YoyoDropRules.HelFireItemId).IsEqual("HelFire");
        AssertInt(YoyoDropRules.CascadeDenominator).IsEqual(400);
        AssertInt(YoyoDropRules.AmarokDenominator).IsEqual(300);
        AssertInt(YoyoDropRules.YeletsDenominator).IsEqual(200);
        AssertInt(YoyoDropRules.HelFireDenominator).IsEqual(400);
        AssertInt(YoyoDropRules.MinLifeMax).IsEqual(6);
        AssertInt(YoyoDropRules.CascadeMinDepth).IsEqual(283);
        AssertInt(YoyoDropRules.CavernReferenceDepth).IsEqual(400);
        foreach (var (x, z) in new[] { (0, 0), (32, 72), (-74, 82) })
            AssertInt(YoyoDropRules.HelFireMinDepth(x, z))
                .OverrideFailureMessage($"HelFire depth at {x},{z}")
                .IsEqual((WorldFeatures.GetRockLayerDepth(x, z) + 2 * 400) / 3);

        AssertBool(YoyoDropRules.AnyMechanicalBossDefeated(null)).IsFalse();
        AssertBool(YoyoDropRules.CanDropCascade(null, null)).IsFalse();
        AssertBool(YoyoDropRules.CanDropAmarok(null, null)).IsFalse();
        AssertBool(YoyoDropRules.CanDropYelets(null, null)).IsFalse();
        AssertBool(YoyoDropRules.CanDropHelFire(null, null)).IsFalse();
    }
}
