using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-CHEST-SHIMMER-EXTRA: verifies JungleGrassSeeds / ShimmerFlare Shimmer direct
/// transforms; LeafWand and GlowingMushroom are verified in-scene by
/// tests/gdunit/test_chest_shimmer_source_audit.gd (LivingTree / MushroomCave chests).
/// </summary>
[TestSuite]
public partial class ChestShimmerSourceAuditTests
{
    private static readonly (string Id, int IconId)[] Batch =
    [
        ("JungleGrassSeeds", 195),
        ("ShimmerFlare", 5380),
        ("LeafWand", 933),
        ("GlowingMushroom", 183),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void ChestAndShimmerStubItemsHaveVerifiedAssetsAndTransforms()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(4);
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

        foreach (var (source, target) in new[]
                 {
                     ("MushroomGrassSeeds", "JungleGrassSeeds"),
                     ("Flare", "ShimmerFlare"),
                     ("BlueFlare", "ShimmerFlare"),
                 })
        {
            AssertBool(ShimmerTransforms.CanShimmer(source, 1, null))
                .OverrideFailureMessage($"{source} should be shimmerable").IsTrue();
            var res = ShimmerTransforms.Resolve(source, 1, null);
            AssertBool(res.Action == ShimmerAction.ChangeItem)
                .OverrideFailureMessage($"{source} shimmer action {res.Action} != ChangeItem").IsTrue();
            AssertString(res.NewItemId).OverrideFailureMessage($"{source} shimmer target").IsEqual(target);
        }
    }
}
