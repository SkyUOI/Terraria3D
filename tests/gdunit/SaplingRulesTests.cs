using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-SAPLING-PLACEMENT-AND-GROWTH: vanilla GrowTreeSettings profiles for
/// TileIDs 20/590/595/615, ground/wall tests, deterministic height/delay, and
/// tree block/chopping metadata.
/// </summary>
[TestSuite]
public partial class SaplingRulesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SaplingProfilesTileIdsGroundRulesAndDeterministicGrowthMatchVanilla()
    {
        ModLoader.Initialize();
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        ItemRegistry.SetRegistry(ModLoader.Content.Items);

        // Every vanilla common sapling style is registered with its authentic TileID.
        foreach (var profile in SaplingRules.Profiles)
        {
            AssertInt(Blocks.Model(profile.BlockId)).OverrideFailureMessage(
                $"Missing sapling model {profile.BlockId}").IsGreater(0);
            AssertInt(Blocks.TileId(profile.BlockId)).OverrideFailureMessage(
                $"Wrong TileID for {profile.BlockId}").IsEqual(profile.TileId);
            AssertBool(Blocks.Model(profile.TrunkBlockId) > 0).OverrideFailureMessage(
                $"Missing trunk {profile.TrunkBlockId}").IsTrue();
            AssertBool(Blocks.Model(profile.LeavesBlockId) > 0).OverrideFailureMessage(
                $"Missing leaves {profile.LeavesBlockId}").IsTrue();
            AssertBool(Blocks.IsTreeTrunk(profile.TrunkBlockId)).OverrideFailureMessage(
                $"{profile.TrunkBlockId} must be axe-choppable").IsTrue();
        }
        AssertInt(SaplingRules.Profiles.Length).IsEqual(20);
        AssertInt(Blocks.TileId("TopazGemSapling")).IsEqual(590);
        AssertInt(Blocks.TileId("SakuraSapling")).IsEqual(595);
        AssertInt(Blocks.TileId("WillowSapling")).IsEqual(615);
        AssertString(Blocks.TreeFoliageForTrunk("SakuraTrunk") ?? "").IsEqual("SakuraLeaves");
        AssertString(Blocks.TreeFoliageForTrunk("TopazGemTreeTrunk") ?? "").IsEqual("TopazGemTreeLeaves");

        // Vanilla Check1x2 tile 20 frameX/54 style mapping from the support ground.
        (int GroundTile, SaplingKind Kind)[] acornGrounds =
        [
            (2, SaplingKind.Forest), (477, SaplingKind.Forest),
            (147, SaplingKind.Snow), (60, SaplingKind.Jungle),
            (23, SaplingKind.Corrupt), (661, SaplingKind.Corrupt),
            (199, SaplingKind.Crimson), (662, SaplingKind.Crimson),
            (109, SaplingKind.Hallowed), (492, SaplingKind.Hallowed),
            (53, SaplingKind.Palm), (116, SaplingKind.PalmHallowed),
            (234, SaplingKind.PalmCrimson), (112, SaplingKind.PalmCorrupt),
            (633, SaplingKind.Ash),
        ];
        foreach (var (ground, expected) in acornGrounds)
        {
            AssertBool(SaplingRules.TryAcornProfileForGroundTile(ground, out var profile))
                .OverrideFailureMessage($"Acorn should place on ground tile {ground}").IsTrue();
            AssertBool(profile.Kind == expected).OverrideFailureMessage(
                $"Ground {ground} expected {expected}, got {profile.Kind}").IsTrue();
        }
        AssertBool(SaplingRules.TryAcornProfileForGroundTile(1, out _)).IsFalse();
        AssertBool(SaplingRules.TryAcornProfileForGroundTile(147, out var snow)).IsTrue();
        AssertString(snow.TrunkBlockId).IsEqual("BorealTrunk");
        AssertString(snow.LeavesBlockId).IsEqual("PineTreeBlock");

        // GemCorn and vanity item placement profiles (Item createTile/placeStyle).
        foreach (var (item, kind, style) in new[]
                 {
                     ("GemTreeTopazSeed", SaplingKind.GemTopaz, 0),
                     ("GemTreeAmethystSeed", SaplingKind.GemAmethyst, 1),
                     ("GemTreeSapphireSeed", SaplingKind.GemSapphire, 2),
                     ("GemTreeEmeraldSeed", SaplingKind.GemEmerald, 3),
                     ("GemTreeRubySeed", SaplingKind.GemRuby, 4),
                     ("GemTreeDiamondSeed", SaplingKind.GemDiamond, 5),
                     ("GemTreeAmberSeed", SaplingKind.GemAmber, 6),
                     ("VanityTreeSakuraSeed", SaplingKind.Sakura, 0),
                     ("VanityTreeYellowWillowSeed", SaplingKind.Willow, 0),
                 })
        {
            AssertBool(SaplingRules.TryGetSeedProfile(item, out var profile))
                .OverrideFailureMessage($"Seed item {item} profile").IsTrue();
            AssertBool(profile.Kind == kind).OverrideFailureMessage(item).IsTrue();
            AssertInt(profile.Style).IsEqual(style);
        }
        AssertBool(SaplingRules.TryGetSeedProfile("Acorn", out _)).IsFalse();

        // Vanilla GemTreeGroundTest / VanityTreeGroundTest / AshTreeGroundTest.
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 1)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 25)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 117)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 203)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 179)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 627)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.GemTopaz, 2)).IsFalse();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Sakura, 2)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Sakura, 109)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Sakura, 23)).IsFalse();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Sakura, 199)).IsFalse();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Ash, 633)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Ash, 2)).IsFalse();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Palm, 53)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Palm, 112)).IsTrue();
        AssertBool(SaplingRules.GroundMatches(SaplingRules.Palm, 1)).IsFalse();
        AssertBool(SaplingRules.RequiresUnderground(SaplingRules.GemTopaz)).IsTrue();
        AssertBool(SaplingRules.RequiresUnderground(SaplingRules.Sakura)).IsFalse();

        // Vanilla DefaultTreeWallTest and GemTreeWallTest.
        AssertBool(SaplingRules.WallMatches(SaplingRules.Forest, 0)).IsTrue();
        AssertBool(SaplingRules.WallMatches(SaplingRules.Forest, 63)).IsTrue();
        AssertBool(SaplingRules.WallMatches(SaplingRules.Forest, 17)).IsFalse();
        AssertBool(SaplingRules.WallMatches(SaplingRules.GemTopaz, 2)).IsTrue();
        AssertBool(SaplingRules.WallMatches(SaplingRules.GemTopaz, 54)).IsTrue();
        AssertBool(SaplingRules.WallMatches(SaplingRules.GemTopaz, 215)).IsTrue();
        AssertBool(SaplingRules.WallMatches(SaplingRules.GemTopaz, 17)).IsFalse();

        // Deterministic per-cell height and growth delay.
        var cell = new Vector3I(12, 40, -7);
        var profileForest = SaplingRules.Forest;
        int h1 = SaplingRules.DeterministicTreeHeight(profileForest, cell, 2026);
        int h2 = SaplingRules.DeterministicTreeHeight(profileForest, cell, 2026);
        AssertInt(h1).IsEqual(h2);
        AssertInt(h1).IsBetween(profileForest.TreeHeightMin, profileForest.TreeHeightMax);
        int gemHeight = SaplingRules.DeterministicTreeHeight(SaplingRules.GemTopaz, cell, 2026);
        AssertInt(gemHeight).IsBetween(7, 12);
        int surfaceDelay = SaplingRules.GrowthDelayTicks(profileForest, cell, 2026, underground: false);
        int undergroundDelay = SaplingRules.GrowthDelayTicks(profileForest, cell, 2026, underground: true);
        AssertInt(surfaceDelay).IsBetween(1, 20);
        AssertInt(undergroundDelay).IsBetween(1, 5);
        AssertInt(SaplingRules.GrowthDelayTicks(SaplingRules.GemTopaz, cell, 2026, true)).IsBetween(1, 5);
        AssertInt(SaplingRules.GrowthDelayTicks(profileForest, cell, 2026, false)).IsEqual(surfaceDelay);
        AssertInt(SaplingRules.GrowthDelayTicks(profileForest, cell + Vector3I.Right, 2026, false))
            .IsNotEqual(-1);

        // Chopping metadata for grown gem/vanity trees.
        foreach (var gem in new[]
                 {
                     ("TopazGemTreeTrunk", TreeKind.GemTopaz, "Topaz"),
                     ("AmethystGemTreeTrunk", TreeKind.GemAmethyst, "Amethyst"),
                     ("SapphireGemTreeTrunk", TreeKind.GemSapphire, "Sapphire"),
                     ("EmeraldGemTreeTrunk", TreeKind.GemEmerald, "Emerald"),
                     ("RubyGemTreeTrunk", TreeKind.GemRuby, "Ruby"),
                     ("DiamondGemTreeTrunk", TreeKind.GemDiamond, "Diamond"),
                     ("AmberGemTreeTrunk", TreeKind.GemAmber, "Amber"),
                 })
        {
            TreeKind kind = TreeDropRules.ResolveTreeKind(gem.Item1, 2);
            AssertBool(kind == gem.Item2).OverrideFailureMessage(gem.Item1).IsTrue();
            AssertString(TreeDropRules.WoodItemId(kind) ?? "").IsEqual("StoneBlock");
            AssertString(TreeDropRules.GemItemId(kind) ?? "").IsEqual(gem.Item3);
            AssertBool(TreeDropRules.TreeTypeDropsAcorns(kind)).IsFalse();
        }
        AssertBool(TreeDropRules.ResolveTreeKind("SakuraTrunk", 2) == TreeKind.Sakura).IsTrue();
        AssertString(TreeDropRules.WoodItemId(TreeKind.Sakura) ?? "").IsEqual("Wood");
        AssertBool(TreeDropRules.ResolveTreeKind("WillowTrunk", 2) == TreeKind.Willow).IsTrue();
    }
}
