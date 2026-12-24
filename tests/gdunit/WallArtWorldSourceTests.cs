using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-WALL-ART-WORLD-SOURCES: 39 remaining paintings and wall decorations
/// have catalog entries, items, models, unique wall sites and supported wall types.
/// </summary>
[TestSuite]
public partial class WallArtWorldSourceTests
{
    private static readonly string[] ExpectedWallArt =
    [
        "WallSkeleton", "HangingSkeleton", "Catacomb", "Sunflowers", "TerrarianGothic", "GuidePicasso",
        "FatherofSomeone", "NurseLisa", "Discover", "OldMiner", "TheMerchant", "CrownoDevoursHisLunch",
        "RareEnchantment", "Outcast", "FairyGuides", "AHorribleNightforAlchemy", "MorningHunt", "CatSword",
        "LizardKing", "BannerOfTheBeast", "PaintingBouldChoices", "PaintingRemix", "Waldo", "Land",
        "FindingGold", "AmericanExplosive", "GloriousNight", "SufficientlyAdvanced", "StrangeGrowth",
        "HappyLittleTree", "StrangeDeadFellows", "Secrets", "Bioluminescence", "Wildflowers", "VikingVoyage",
        "Bifrost", "Heartlands", "ForestTroll", "AuroraBorealis",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void WallArtSitesCoverAllRemainingPaintingsAndModels()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        Terraria3D.items.ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertInt(WallArtWorldRules.Sites.Length).IsEqual(39);
        var ids = WallArtWorldRules.AllItemIds;
        AssertInt(ids.Length).IsEqual(39);
        AssertInt(ids.Distinct(StringComparer.Ordinal).Count()).IsEqual(39);
        AssertInt(ids.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(ExpectedWallArt.OrderBy(x => x, StringComparer.Ordinal))
            ? 1 : 0).OverrideFailureMessage("Wall art list mismatch").IsEqual(1);
        AssertInt(WallArtWorldRules.Sites.Select(s => (s.X, s.Y, s.Z)).Distinct().Count()).IsEqual(39);

        foreach (var site in WallArtWorldRules.Sites)
        {
            string id = site.ItemId;
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(Terraria3D.items.ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing registry item {id}").IsTrue();
            AssertBool(MoonBossTrophyCatalog.TryGet(id, out var info)).OverrideFailureMessage($"Missing catalog info {id}").IsTrue();
            AssertBool(!info.IsRelic).OverrideFailureMessage($"{id} must be a wall decoration, not a relic").IsTrue();
            AssertBool(PlacedHouseItem.HasModel(id)).OverrideFailureMessage($"Missing wall art model {id}").IsTrue();
            AssertBool(PlacedHouseItem.MeshFor(id) != null).OverrideFailureMessage($"Missing wall art mesh {id}").IsTrue();
            AssertBool(WallCatalog.IsWallItem(site.WallId)).OverrideFailureMessage($"Invalid wall {site.WallId}").IsTrue();
            var normal = new Vector3I(site.Nx, site.Ny, site.Nz);
            AssertBool(WallSystem.IsUnitAxis(normal) && normal.Y == 0)
                .OverrideFailureMessage($"Invalid wall normal for {id}").IsTrue();
        }
    }
}
