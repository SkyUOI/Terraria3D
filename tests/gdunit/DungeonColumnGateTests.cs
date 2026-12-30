using System;
using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-DUNGEON-CENTER-COLUMNS: vanilla GetPickaxeDamage only applies the below-surface
/// dungeon 100-pick-power gate in the outer world columns (x &lt; 35% or x &gt; 65%);
/// the central 30% keeps pickPower / 2 damage.
/// </summary>
[TestSuite]
public partial class DungeonColumnGateTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DungeonPickGateAppliesOnlyInOuterWorldColumns()
    {
        WorldPlan.Configure(12345, "Corruption", worldSize: "Small");
        try
        {
            AssertBool(WorldPlan.IsBounded).IsTrue();
            int half = WorldPlan.BoundHalfX;
            AssertInt(half).IsGreater(0);
            int threshold = (int)MathF.Floor(half * 0.30f);

            // Direct context: tile 41 BlueDungeonBrick gives pickPower / 2 when allowed.
            var outer = new MiningSystem.MiningHitContext(BelowSurface: true, DungeonOuterColumns: true);
            var central = new MiningSystem.MiningHitContext(BelowSurface: true, DungeonOuterColumns: false);
            AssertInt(MiningSystem.GetPickaxeDamage(41, 50, outer)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(41, 50, central)).IsEqual(25);
            AssertInt(MiningSystem.GetPickaxeDamage(41, 100, outer)).IsEqual(50);
            AssertInt(MiningSystem.GetPickaxeDamage(41, 100, central)).IsEqual(50);
            // Cracked dungeon bricks (TileID.Set tileDungeon 677/678/679) share the rule.
            AssertInt(MiningSystem.GetPickaxeDamage(677, 50, outer)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(677, 50, central)).IsEqual(25);

            // Per-voxel mapping: center X=0 is central; |X| beyond 30% of half-width is outer.
            var centerCtx = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(0, -32, 0));
            AssertBool(centerCtx.BelowSurface).IsTrue();
            AssertBool(centerCtx.DungeonOuterColumns).IsFalse();
            AssertInt(MiningSystem.GetPickaxeDamage(41, 50, centerCtx)).IsEqual(25);
            var centerEdge = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(threshold, -32, 0));
            AssertBool(centerEdge.DungeonOuterColumns).IsFalse();
            var outerEdge = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(threshold + 1, -32, 0));
            AssertBool(outerEdge.DungeonOuterColumns).IsTrue();
            AssertInt(MiningSystem.GetPickaxeDamage(41, 50, outerEdge)).IsEqual(0);
            var negativeOuter = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(-(threshold + 1), -32, 0));
            AssertBool(negativeOuter.DungeonOuterColumns).IsTrue();
            AssertInt(MiningSystem.GetPickaxeDamage(41, 50, negativeOuter)).IsEqual(0);

            // Above-surface dungeon bricks never use the below-surface gate.
            var above = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(half, 200, 0));
            AssertBool(above.BelowSurface).IsFalse();
            AssertInt(MiningSystem.GetPickaxeDamage(41, 50, above)).IsEqual(25);
        }
        finally
        {
            WorldPlan.Configure(2111255746, "Corruption");
        }
    }
}
