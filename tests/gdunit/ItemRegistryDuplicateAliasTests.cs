using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-REGISTRY-DUPLICATE-ALIAS-AND-SURFACE-WAND-FIX:
/// DropVisual model auto-registration must reuse the explicitly registered items
/// whose spelling differs from the vanilla model stem, and the surface chest primary
/// pool must grant the real Wand of Sparking weapon (ItemID 3069).
/// </summary>
[TestSuite]
public partial class ItemRegistryDuplicateAliasTests
{
    private static void Init()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RegistryHasExactlyVanillaItemsWithoutCaseDuplicatesAndModelAliasesResolve()
    {
        Init();
        var items = ModLoader.Content.Items;
        int count = items.Count;
        // 6,195 vanilla ItemIDs - 28 deprecated - 6 internal-only + PlanterasBulb (map helper) = 6,162.
        AssertInt(count).OverrideFailureMessage(
            $"Registry must contain exactly 6162 unique items (6195 minus 34 excluded + PlanterasBulb), got {count}")
            .IsEqual(6162);

        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in items.Keys)
        {
            AssertBool(seen.TryAdd(id, id))
                .OverrideFailureMessage($"Duplicate item ID differs only by case: {seen.GetValueOrDefault(id)} / {id}")
                .IsTrue();
        }

        foreach (string removed in new[]
                 {
                     "BandofRegeneration", "CloudinaBottle", "WandofSparking", "BlandWhip",
                 })
        {
            AssertBool(!items.ContainsKey(removed))
                .OverrideFailureMessage($"Duplicate auto-registered item {removed} must not exist").IsTrue();
        }

        foreach (var (id, category, displayName) in new[]
                 {
                     ("BandOfRegeneration", ItemCategory.Accessory, "Band of Regeneration"),
                     ("CloudInABottle", ItemCategory.Accessory, "Cloud in a Bottle"),
                     ("WandOfSparking", ItemCategory.Weapon, "Wand of Sparking"),
                     ("LeatherWhip", ItemCategory.Weapon, "Leather Whip"),
                 })
        {
            AssertBool(items.TryGetValue(id, out var item))
                .OverrideFailureMessage($"Missing explicit item {id}").IsTrue();
            if (item == null) continue;
            AssertInt((int)item.Category).OverrideFailureMessage($"{id} category").IsEqual((int)category);
            AssertString(item.DisplayName).OverrideFailureMessage($"{id} display name").IsEqual(displayName);
            string key = $"Items.ItemName.{id}";
            string localized = TranslationServer.Translate(key).ToString();
            if (localized == key)
            {
                string customKey = $"Main.Terraria3D.ItemName.{id}";
                localized = TranslationServer.Translate(customKey).ToString();
                AssertString(localized).OverrideFailureMessage($"{id} custom localization").IsNotEqual(customKey);
            }
            AssertBool(!localized.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"{id} localization placeholder leaked").IsTrue();
            AssertString(ItemArt.Name(id)).OverrideFailureMessage($"{id} ItemArt.Name").IsEqual(localized);
            AssertObject(DropVisual.ModelFor(id))
                .OverrideFailureMessage($"{id} should resolve its vanilla drop model").IsNotNull();
            AssertObject(DropVisual.Icon(id))
                .OverrideFailureMessage($"{id} should resolve its model inventory icon").IsNotNull();
        }

        // Model files keep their vanilla ItemID stems and still resolve by canonical name.
        foreach (string modelId in new[]
                 {
                     "BandofRegeneration", "CloudinaBottle", "WandofSparking", "BlandWhip",
                 })
        {
            AssertObject(DropVisual.ModelFor(modelId))
                .OverrideFailureMessage($"{modelId} model file missing").IsNotNull();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SurfaceChestPoolUsesRealWandOfSparkingWeapon()
    {
        Init();
        var items = ModLoader.Content.Items;
        AssertBool(items.TryGetValue("WandOfSparking", out var wand))
            .OverrideFailureMessage("Missing WandOfSparking item").IsTrue();
        if (wand != null)
        {
            AssertInt((int)wand.Category).IsEqual((int)ItemCategory.Weapon);
            AssertInt(wand.Damage).OverrideFailureMessage("Vanilla Wand of Sparking damage").IsEqual(14);
            AssertInt(wand.MaxStack).IsEqual(1);
            AssertBool(!items.ContainsKey("WandofSparking"))
                .OverrideFailureMessage("Surface chest must not target the duplicate generic material").IsTrue();
        }

        bool sawWand = false;
        for (int chest = 0; chest < 3; chest++)
        {
            for (int seed = 0; seed < 128; seed++)
            {
                string pick = Main.SurfaceChestPrimaryForSeed(seed, chest);
                AssertString(pick).OverrideFailureMessage($"seed {seed} chest {chest} pick")
                    .IsNotEqual("WandofSparking");
                AssertBool(items.ContainsKey(pick))
                    .OverrideFailureMessage($"seed {seed} chest {chest} pick {pick} is not a registered item")
                    .IsTrue();
                sawWand |= pick == "WandOfSparking";
            }
        }
        AssertBool(sawWand).OverrideFailureMessage("Surface chest pool never selected WandOfSparking").IsTrue();
    }
}
