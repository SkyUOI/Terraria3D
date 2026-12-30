using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla 1.4.6.2 WorldGen.KillTile_GetTreeDrops / SpecialSeedFeatures.ShouldDropExtraWood
/// tree chopping drop rules.
/// </summary>
[TestSuite]
public partial class TreeDropRulesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TreeKindGroundAndTrunkMappingsMatchVanilla()
    {
        AssertInt((int)TreeDropRules.KindForGroundTile(2)).IsEqual((int)TreeKind.Forest);
        AssertInt((int)TreeDropRules.KindForGroundTile(477)).IsEqual((int)TreeKind.Forest);
        AssertInt((int)TreeDropRules.KindForGroundTile(23)).IsEqual((int)TreeKind.Corrupt);
        AssertInt((int)TreeDropRules.KindForGroundTile(661)).IsEqual((int)TreeKind.Corrupt);
        AssertInt((int)TreeDropRules.KindForGroundTile(70)).IsEqual((int)TreeKind.Mushroom);
        AssertInt((int)TreeDropRules.KindForGroundTile(199)).IsEqual((int)TreeKind.Crimson);
        AssertInt((int)TreeDropRules.KindForGroundTile(662)).IsEqual((int)TreeKind.Crimson);
        AssertInt((int)TreeDropRules.KindForGroundTile(60)).IsEqual((int)TreeKind.Jungle);
        AssertInt((int)TreeDropRules.KindForGroundTile(147)).IsEqual((int)TreeKind.Snow);
        AssertInt((int)TreeDropRules.KindForGroundTile(109)).IsEqual((int)TreeKind.Hallowed);
        AssertInt((int)TreeDropRules.KindForGroundTile(492)).IsEqual((int)TreeKind.Hallowed);
        AssertInt((int)TreeDropRules.KindForGroundTile(53)).IsEqual((int)TreeKind.Palm);
        AssertInt((int)TreeDropRules.KindForGroundTile(112)).IsEqual((int)TreeKind.PalmCorrupt);
        AssertInt((int)TreeDropRules.KindForGroundTile(234)).IsEqual((int)TreeKind.PalmCrimson);
        AssertInt((int)TreeDropRules.KindForGroundTile(116)).IsEqual((int)TreeKind.PalmHallowed);
        AssertInt((int)TreeDropRules.KindForGroundTile(633)).IsEqual((int)TreeKind.Ash);
        AssertInt((int)TreeDropRules.KindForGroundTile(1)).IsEqual((int)TreeKind.None);

        AssertInt((int)TreeDropRules.KindForTrunkBlock("Trunk")).IsEqual((int)TreeKind.Forest);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("BorealTrunk")).IsEqual((int)TreeKind.Snow);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("MahoganyTrunk")).IsEqual((int)TreeKind.Jungle);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("PalmTrunk")).IsEqual((int)TreeKind.Palm);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("EbonwoodTrunk")).IsEqual((int)TreeKind.Corrupt);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("ShadewoodTrunk")).IsEqual((int)TreeKind.Crimson);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("AshTrunk")).IsEqual((int)TreeKind.Ash);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("PearlwoodTrunk")).IsEqual((int)TreeKind.Hallowed);
        AssertInt((int)TreeDropRules.KindForTrunkBlock("Dirt")).IsEqual((int)TreeKind.None);

        AssertInt((int)TreeDropRules.ResolveTreeKind("Trunk", 109)).IsEqual((int)TreeKind.Hallowed);
        AssertInt((int)TreeDropRules.ResolveTreeKind("MahoganyTrunk", 1)).IsEqual((int)TreeKind.Jungle);
        AssertInt((int)TreeDropRules.ResolveTreeKind("PalmTrunk", 112)).IsEqual((int)TreeKind.PalmCorrupt);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TreeWoodAcornBonusAndExtraSeedRulesMatchVanilla()
    {
        AssertBool(TreeDropRules.TreeTypeDropsAcorns(TreeKind.None)).IsFalse();
        AssertBool(TreeDropRules.TreeTypeDropsAcorns(TreeKind.Mushroom)).IsFalse();
        AssertBool(TreeDropRules.TreeTypeDropsAcorns(TreeKind.Jungle)).IsFalse();
        foreach (TreeKind kind in new[]
                 {
                     TreeKind.Forest, TreeKind.Corrupt, TreeKind.Crimson, TreeKind.Snow,
                     TreeKind.Hallowed, TreeKind.Palm, TreeKind.PalmCrimson, TreeKind.PalmCorrupt,
                     TreeKind.PalmHallowed, TreeKind.Ash,
                 })
            AssertBool(TreeDropRules.TreeTypeDropsAcorns(kind)).OverrideFailureMessage(kind.ToString()).IsTrue();

        AssertString(TreeDropRules.WoodItemId(TreeKind.Forest)).IsEqual("Wood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Corrupt)).IsEqual("Ebonwood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Crimson)).IsEqual("Shadewood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Jungle)).IsEqual("RichMahogany");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Snow)).IsEqual("BorealWood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Hallowed)).IsEqual("Pearlwood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Palm)).IsEqual("PalmWood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.PalmCorrupt)).IsEqual("Ebonwood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.PalmCrimson)).IsEqual("Shadewood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.PalmHallowed)).IsEqual("Pearlwood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Ash)).IsEqual("AshWood");
        AssertString(TreeDropRules.WoodItemId(TreeKind.Mushroom)).IsEqual("GlowingMushroom");
        AssertObject(TreeDropRules.WoodItemId(TreeKind.None)).IsNull();

        // Palm ground overrides (case 323: Ebonsand/Crimsand/Pearlsand -> evil/hallow wood).
        AssertString(TreeDropRules.ResolveWoodItemId("PalmTrunk", 53)).IsEqual("PalmWood");
        AssertString(TreeDropRules.ResolveWoodItemId("PalmTrunk", 112)).IsEqual("Ebonwood");
        AssertString(TreeDropRules.ResolveWoodItemId("PalmTrunk", 234)).IsEqual("Shadewood");
        AssertString(TreeDropRules.ResolveWoodItemId("PalmTrunk", 116)).IsEqual("Pearlwood");
        AssertString(TreeDropRules.ResolveWoodItemId("Trunk", -1)).IsEqual("Wood");
        AssertString(TreeDropRules.ResolveWoodItemId("BorealTrunk", -1)).IsEqual("BorealWood");

        // Bonus wood: Next(35) <= axe OR Next(3) == 0.
        AssertBool(TreeDropRules.BonusWood(7, 7, 1)).IsTrue();
        AssertBool(TreeDropRules.BonusWood(7, 8, 1)).IsFalse();
        AssertBool(TreeDropRules.BonusWood(7, 34, 0)).IsTrue();
        AssertBool(TreeDropRules.BonusWood(100, 34, 2)).IsTrue();

        AssertBool(TreeDropRules.ShouldDropAcorn(TreeKind.Forest, 0)).IsTrue();
        AssertBool(TreeDropRules.ShouldDropAcorn(TreeKind.Forest, 1)).IsFalse();
        AssertBool(TreeDropRules.ShouldDropAcorn(TreeKind.Jungle, 0)).IsFalse();
        AssertBool(TreeDropRules.ShouldDropAcorn(TreeKind.Mushroom, 0)).IsFalse();
        AssertBool(TreeDropRules.ShouldDropAcorn(TreeKind.Palm, 0)).IsTrue();

        AssertBool(TreeDropRules.ShouldDropExtraWood(true, true, false, false)).IsTrue();
        AssertBool(TreeDropRules.ShouldDropExtraWood(false, true, false, false)).IsFalse();
        AssertBool(TreeDropRules.ShouldDropExtraWood(true, false, false, false)).IsFalse();
        AssertBool(TreeDropRules.ShouldDropExtraWood(true, true, true, false)).IsFalse();
        AssertBool(TreeDropRules.ShouldDropExtraWood(true, true, false, true)).IsFalse();

        AssertInt(TreeDropRules.PalmTenthAnniversaryExtra(0)).IsEqual(2);
        AssertInt(TreeDropRules.PalmTenthAnniversaryExtra(1)).IsEqual(3);
        AssertInt(TreeDropRules.PalmTenthAnniversaryExtra(2)).IsEqual(4);
        AssertInt(TreeDropRules.PalmTenthAnniversaryExtra(5)).IsEqual(4);
    }
}
