using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-PLACED-STATION-REMOVAL: vanilla station tile mappings and GetPickaxeDamage gates.
/// </summary>
[TestSuite]
public partial class PlacedStationMiningTests
{
    [TestCase]
    public void StationTileMappingsAndPickMineabilityMatchVanilla()
    {
        AssertInt(PlacedStation.MiningTileId("WorkBench")).IsEqual(18);
        AssertInt(PlacedStation.MiningTileId("Furnace")).IsEqual(17);
        AssertInt(PlacedStation.MiningTileId("IronAnvil")).IsEqual(16);
        AssertInt(PlacedStation.MiningTileId("MythrilAnvil")).IsEqual(134);
        AssertInt(PlacedStation.MiningTileId("OrichalcumAnvil")).IsEqual(134);
        AssertInt(PlacedStation.MiningTileId("AdamantiteForge")).IsEqual(133);
        AssertInt(PlacedStation.MiningTileId("TitaniumForge")).IsEqual(133);
        AssertInt(PlacedStation.MiningTileId("Hellforge")).IsEqual(77);
        AssertInt(PlacedStation.MiningTileId("LunarCraftingStation")).IsEqual(412);
        AssertInt(PlacedStation.MiningTileId("WarTable")).IsEqual(464);
        AssertInt(PlacedStation.MiningTileId("WarTableBanner")).IsEqual(465);
        AssertInt(PlacedStation.MiningTileId("LihzahrdAltar")).IsEqual(237);
        AssertInt(PlacedStation.MiningTileId("DemonAltar")).IsEqual(26);
        AssertInt(PlacedStation.MiningTileId("Unknown")).IsEqual(0);

        AssertBool(PlacedStation.IsPickMineableStation("WorkBench")).IsTrue();
        AssertBool(PlacedStation.IsPickMineableStation("Furnace")).IsTrue();
        AssertBool(PlacedStation.IsPickMineableStation("Hellforge")).IsTrue();
        AssertBool(PlacedStation.IsPickMineableStation("LihzahrdAltar")).IsTrue();
        AssertBool(PlacedStation.IsPickMineableStation("DemonAltar")).IsFalse();
        AssertBool(PlacedStation.IsPickMineableStation("CrimsonAltar")).IsFalse();
        AssertBool(PlacedStation.IsPickMineableStation(null)).IsFalse();
    }

    [TestCase]
    public void StationPickaxeDamageGatesMatchVanilla()
    {
        var surface = new MiningSystem.MiningHitContext();
        var underworld = new MiningSystem.MiningHitContext(Underworld: true);

        // Ordinary furniture default GetPickaxeDamage = pickPower.
        AssertInt(PlacedStation.GetPickaxeDamageForStation("WorkBench", 35, surface)).IsEqual(35);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("Furnace", 35, surface)).IsEqual(35);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("IronAnvil", 35, surface)).IsEqual(35);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("LunarCraftingStation", 35, surface)).IsEqual(35);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("WarTable", 35, surface)).IsEqual(35);

        // Tile 77 Hellforge: 65 pick power gate only in the Underworld.
        AssertInt(PlacedStation.GetPickaxeDamageForStation("Hellforge", 55, underworld)).IsEqual(0);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("Hellforge", 65, underworld)).IsEqual(65);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("Hellforge", 55, surface)).IsEqual(55);

        // Tile 237 LihzahrdAltar: 210 pick power gate.
        AssertInt(PlacedStation.GetPickaxeDamageForStation("LihzahrdAltar", 200, surface)).IsEqual(0);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("LihzahrdAltar", 210, surface)).IsEqual(210);

        // Tile 26 altars are hammer-only (Main.tileHammer), never pick-mined.
        AssertInt(PlacedStation.GetPickaxeDamageForStation("DemonAltar", 210, surface)).IsEqual(0);
        AssertInt(PlacedStation.GetPickaxeDamageForStation("CrimsonAltar", 210, surface)).IsEqual(0);
    }
}
