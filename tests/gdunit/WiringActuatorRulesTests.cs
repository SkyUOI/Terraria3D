using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ACTUATOR-TILE-STATE-RULES: pure coverage for vanilla Wiring.DeActive tile exclusion
/// (tiles 314/379/386-389/476) and the LihzahrdBrick (226) Plantera gate.
/// </summary>
[TestSuite]
public partial class WiringActuatorRulesTests
{
    [TestCase]
    public void DeactivationRulesMatchVanillaWiringDeActive()
    {
        AssertBool(WiringSystem.CanDeactivateTileType(1, true, false)).IsTrue();
        foreach (int excluded in new[] { 314, 379, 386, 387, 388, 389, 476 })
            AssertBool(WiringSystem.CanDeactivateTileType(excluded, false, true))
                .OverrideFailureMessage($"tile {excluded}").IsFalse();

        AssertBool(WiringSystem.CanDeactivateTileType(226, true, false)).IsFalse();
        AssertBool(WiringSystem.CanDeactivateTileType(226, true, true)).IsTrue();
        AssertBool(WiringSystem.CanDeactivateTileType(226, false, false)).IsTrue();

        // Vanilla Main.tileSolid[5] (Trees) and tileSolid[80] (Cactus) are false.
        AssertBool(WiringSystem.CanDeactivateTileType(5, true, true)).IsFalse();
        AssertBool(WiringSystem.CanDeactivateTileType(80, true, true)).IsFalse();

        // Vanilla WorldGen.CanKillTile rejects cells backed by unbreakable WallID 350.
        AssertBool(WiringSystem.CanDeactivateTileType(1, true, true, unbreakableWall: true)).IsFalse();
        AssertBool(WiringSystem.CanDeactivateTileType(1, true, true, unbreakableWall: false)).IsTrue();
    }
}
