using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-FLOOR-FURNITURE-DAMAGE: vanilla furniture tile mappings and GetPickaxeDamage gates.
/// </summary>
[TestSuite]
public partial class FloorFurnitureMiningTests
{
    [TestCase]
    public void FurnitureTileMappingsMatchVanillaCreateTile()
    {
        AssertInt(MiningSystem.FurnitureMiningTileId("ObsidianVase")).IsEqual(0);
        AssertInt(MiningSystem.FurnitureMiningTileId("WoodenTable")).IsEqual(0);
        AssertInt(MiningSystem.FurnitureMiningTileId("CrystalShard")).IsEqual(129);
        AssertInt(MiningSystem.FurnitureMiningTileId("Tombstone")).IsEqual(85);
        AssertInt(MiningSystem.FurnitureMiningTileId("Hellforge")).IsEqual(77);
        AssertInt(MiningSystem.FurnitureMiningTileId("LihzahrdAltar")).IsEqual(237);
        // Tile 695 altar replicas are Main.tileHammer; tile 26 CrimsonAltar remains on
        // the legacy floor-model branch until the real-altar station route is unified.
        AssertInt(MiningSystem.FurnitureMiningTileId("CrimsonAltar")).IsEqual(0);
        AssertInt(MiningSystem.FurnitureMiningTileId("DemonAltarReplica")).IsEqual(695);
        AssertInt(MiningSystem.FurnitureMiningTileId("CrimsonAltarReplica")).IsEqual(695);
        AssertBool(MiningSystem.IsHammerOnlyFurniture("DemonAltarReplica")).IsTrue();
        AssertBool(MiningSystem.IsHammerOnlyFurniture("CrimsonAltarReplica")).IsTrue();
        AssertBool(MiningSystem.IsHammerOnlyFurniture("ObsidianVase")).IsFalse();
        AssertInt(MiningSystem.FurnitureMiningTileId("TNTBarrel")).IsEqual(654);
    }

    [TestCase]
    public void FurniturePickaxeDamageMatchesVanillaGatesAndMultipliers()
    {
        var surface = new MiningSystem.MiningHitContext();
        var underworld = new MiningSystem.MiningHitContext(Underworld: true);
        var good = new MiningSystem.MiningHitContext(GetGoodWorld: true);

        // Ordinary floor furniture default GetPickaxeDamage = pickPower.
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("ObsidianVase", 35, surface)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("ObsidianClock", 35, surface)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("WoodenChair", 35, surface)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("ObsidianVase", 35, good)).IsEqual(70);

        // Tile 237 LihzahrdAltar: 210 pick power gate, default damage once met.
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("LihzahrdAltar", 200, surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("LihzahrdAltar", 35, surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("LihzahrdAltar", 210, surface)).IsEqual(210);

        // Tile 77 Hellforge: Underworld 65 pick power gate only.
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("Hellforge", 55, underworld)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("Hellforge", 65, underworld)).IsEqual(65);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("Hellforge", 55, surface)).IsEqual(55);

        // Placed altar replicas are Main.tileHammer and reject pickaxes.
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("DemonAltarReplica", 210, surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("CrimsonAltarReplica", 210, surface)).IsEqual(0);

        // Tile 85 gravestones: For the Worthy uses pickPower/4 before the 2x multiplier.
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("Tombstone", 35, surface)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("Tombstone", 35, good)).IsEqual(16);

        // tileNoFail furniture/placeables get 100 + pickPower (then 2x in For the Worthy).
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("CrystalShard", 35, surface)).IsEqual(135);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("TNTBarrel", 35, surface)).IsEqual(135);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("RollingCactus", 35, good)).IsEqual(270);

        // Tile 137 traps: styles 1..4 require 210 pick power; style 5 is ungated.
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("SuperDartTrap", 35, surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("FlameTrap", 35, surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("SpearTrap", 35, surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("SuperDartTrap", 210, surface)).IsEqual(210);
        AssertInt(MiningSystem.GetPickaxeDamageForFurniture("VenomDartTrap", 35, surface)).IsEqual(35);
    }
}
