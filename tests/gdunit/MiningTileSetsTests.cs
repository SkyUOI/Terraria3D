using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-NOFAIL-ECHO-TILES: vanilla Main.AddEchoFurnitureTile marks tiles 647..652,
/// 693/694 and 706 as tileNoFail, so GetPickaxeDamage returns 100 + pickPower.
/// </summary>
[TestSuite]
public partial class MiningTileSetsTests
{
    [TestCase]
    public void EchoFurnitureTileIdsAreNoFail()
    {
        int[] echoTiles = [647, 648, 649, 650, 651, 652, 693, 694, 706];
        var surface = new MiningSystem.MiningHitContext();
        var good = new MiningSystem.MiningHitContext(GetGoodWorld: true);
        foreach (int tileId in echoTiles)
        {
            AssertBool(MiningSystem.IsNoFailTile(tileId)).OverrideFailureMessage(
                $"tile {tileId} must be in Main.tileNoFail").IsTrue();
            AssertInt(MiningSystem.GetPickaxeDamage(tileId, 35, surface)).OverrideFailureMessage(
                $"tile {tileId} CopperPickaxe damage").IsEqual(135);
            AssertInt(MiningSystem.GetPickaxeDamage(tileId, 35, good)).OverrideFailureMessage(
                $"tile {tileId} For the Worthy CopperPickaxe damage").IsEqual(270);
        }
    }
}
