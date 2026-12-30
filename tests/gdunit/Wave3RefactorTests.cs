using GdUnit4;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.tests;

[TestSuite]
public partial class Wave3RefactorTests
{
    [TestCase]
    public void ItemIconsNumericIdReturnsConsistentCachedValues()
    {
        int torch1 = ItemIcons.NumericId("Torch");
        int torch2 = ItemIcons.NumericId("Torch");
        AssertInt(torch1).IsGreater(0);
        AssertInt(torch2).IsEqual(torch1);
        AssertInt(ItemIcons.NumericId("ApplePieSlice")).IsEqual(4010);
        AssertInt(ItemIcons.NumericId("NoSuchItemWave3")).IsEqual(0);
    }

    [TestCase]
    public void MiningSystemCanonicalStationTileTypesMatchVanilla()
    {
        AssertInt(MiningSystem.GetPlacedStationTileType("Hellforge")).IsEqual(77);
        AssertInt(MiningSystem.GetPlacedStationTileType("LihzahrdAltar")).IsEqual(237);
        AssertInt(MiningSystem.GetPlacedStationTileType("DemonAltar")).IsEqual(26);
        AssertInt(MiningSystem.GetPlacedStationTileType("CrimsonAltar")).IsEqual(26);
        AssertInt(MiningSystem.GetPlacedStationTileType("WorkBench")).IsEqual(18);
        AssertInt(MiningSystem.GetPlacedStationTileType("UnknownStation")).IsEqual(0);
    }

    [TestCase]
    public void BossCatalogDifficultyHelpersMatchVanilla()
    {
        AssertBool(BossCatalog.IsExpertOrHigher("Classic")).IsFalse();
        AssertBool(BossCatalog.IsExpertOrHigher("Journey")).IsFalse();
        AssertBool(BossCatalog.IsExpertOrHigher("Expert")).IsTrue();
        AssertBool(BossCatalog.IsExpertOrHigher("Master")).IsTrue();
        AssertBool(BossCatalog.IsExpertOrHigher("Legendary")).IsTrue();

        AssertBool(BossCatalog.IsMasterOrHigher("Expert")).IsFalse();
        AssertBool(BossCatalog.IsMasterOrHigher("Master")).IsTrue();
        AssertBool(BossCatalog.IsMasterOrHigher("Legendary")).IsTrue();

        AssertFloat(BossCatalog.ClassicDamageMultiplier("Classic")).IsEqualApprox(1f, 0.001f);
        AssertFloat(BossCatalog.ClassicDamageMultiplier("Journey")).IsEqualApprox(0.5f, 0.001f);
        AssertFloat(BossCatalog.ClassicDamageMultiplier("Expert")).IsEqualApprox(2f, 0.001f);
        AssertFloat(BossCatalog.ClassicDamageMultiplier("Master")).IsEqualApprox(3f, 0.001f);
        AssertFloat(BossCatalog.ClassicDamageMultiplier("Legendary")).IsEqualApprox(3f, 0.001f);
    }

    [TestCase]
    public void ExtractedTownNpcSystemAndPlrDataWork()
    {
        AssertBool(TownNpcSystem.HasShop("Merchant")).IsTrue();
        AssertBool(TownNpcSystem.HasShop("NoSuchNpc")).IsFalse();
        AssertInt(PlrData.StarterItems().Length).IsEqual(3);
    }
}
