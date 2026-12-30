using GdUnit4;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// WORLDGEN-REMIX-FINISHREMIX-PAINT-AND-EVIL-SKY: verifies vanilla 1.4.6.2
/// WorldGen.FinishRemixWorld color/block selection. Dungeon/cracked and Lihzahrd temple
/// bricks become DeepPurple (22) on Corruption Remix worlds or DeepRed (13) on Crimson;
/// Cloud/RainCloud/Sunplate sky tiles become LesionBlock (474) or FleshBlock (195).
/// Drunk+Remix splits both by world X half using GenVars.crimsonLeft.
/// </summary>
[TestSuite]
public partial class FinishRemixPaintAndEvilCloudsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FinishRemixPaintAndCloudMappingMatchesVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        // Compressed deterministic equivalent of vanilla genRand.Next(2) crimsonLeft.
        AssertBool(WorldPlan.RemixCrimsonLeftFor(2026)).OverrideFailureMessage("seed 2026 crimsonLeft").IsFalse();
        AssertBool(WorldPlan.RemixCrimsonLeftFor(5162020)).OverrideFailureMessage("seed 5162020 crimsonLeft").IsTrue();

        // Non-Drunk Remix uses the world evil directly on every X column.
        AssertInt(WorldPlan.RemixFinishPaintColorForX(-100, "Corruption", drunk: false, 2026)).IsEqual(22);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(100, "Corruption", drunk: false, 2026)).IsEqual(22);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(-100, "Crimson", drunk: false, 2026)).IsEqual(13);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(100, "Crimson", drunk: false, 2026)).IsEqual(13);
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(-100, "Corruption", drunk: false, 2026))
            .IsEqual("LesionBlock");
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(100, "Corruption", drunk: false, 2026))
            .IsEqual("LesionBlock");
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(-100, "Crimson", drunk: false, 2026))
            .IsEqual("FleshBlock");
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(100, "Crimson", drunk: false, 2026))
            .IsEqual("FleshBlock");

        // Drunk+Remix splits by world X half: crimsonLeft -> left Crimson 13/FleshBlock,
        // right Corruption 22/LesionBlock; !crimsonLeft -> the reverse. Center x=0 stays
        // the non-crimson side (22/LesionBlock) like vanilla's strict < / > checks.
        AssertBool(WorldPlan.IsRemixFinishCrimsonSide(-5, "Corruption", drunk: true, 5162020)).IsTrue();
        AssertBool(WorldPlan.IsRemixFinishCrimsonSide(5, "Corruption", drunk: true, 5162020)).IsFalse();
        AssertInt(WorldPlan.RemixFinishPaintColorForX(-5, "Corruption", drunk: true, 5162020)).IsEqual(13);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(5, "Corruption", drunk: true, 5162020)).IsEqual(22);
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(-5, "Corruption", drunk: true, 5162020))
            .IsEqual("FleshBlock");
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(5, "Corruption", drunk: true, 5162020))
            .IsEqual("LesionBlock");
        AssertBool(WorldPlan.IsRemixFinishCrimsonSide(-5, "Crimson", drunk: true, 2026)).IsFalse();
        AssertBool(WorldPlan.IsRemixFinishCrimsonSide(5, "Crimson", drunk: true, 2026)).IsTrue();
        AssertInt(WorldPlan.RemixFinishPaintColorForX(-5, "Crimson", drunk: true, 2026)).IsEqual(22);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(5, "Crimson", drunk: true, 2026)).IsEqual(13);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(0, "Crimson", drunk: true, 2026)).IsEqual(22);
        AssertInt(WorldPlan.RemixFinishPaintColorForX(0, "Corruption", drunk: true, 5162020)).IsEqual(22);
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(0, "Crimson", drunk: true, 2026))
            .IsEqual("LesionBlock");
        AssertString(WorldPlan.RemixEvilCloudBlockIdForX(5, "Crimson", drunk: true, 2026))
            .IsEqual("FleshBlock");

        // Every seed yields one of the two vanilla paint colors and never a scanned 14..24
        // style color, and Drunk split halves always differ on opposite X sides.
        for (int seed = 0; seed < 120; seed++)
        {
            int left = WorldPlan.RemixFinishPaintColorForX(-3, "Corruption", drunk: true, seed);
            int right = WorldPlan.RemixFinishPaintColorForX(3, "Corruption", drunk: true, seed);
            AssertBool(left is 13 or 22).OverrideFailureMessage($"seed {seed} left {left}").IsTrue();
            AssertBool(right is 13 or 22).OverrideFailureMessage($"seed {seed} right {right}").IsTrue();
            AssertBool(left != right).OverrideFailureMessage($"seed {seed} split must differ").IsTrue();
            AssertString(WorldPlan.RemixEvilCloudBlockIdForX(-3, "Corruption", drunk: true, seed))
                .IsEqual(left == 13 ? "FleshBlock" : "LesionBlock");
            AssertString(WorldPlan.RemixEvilCloudBlockIdForX(3, "Corruption", drunk: true, seed))
                .IsEqual(right == 13 ? "FleshBlock" : "LesionBlock");
        }

        // Evil sky block models used by FinishRemixWorld exist as solid placeable blocks.
        AssertBool(Blocks.Exists("FleshBlock")).IsTrue();
        AssertBool(Blocks.Exists("LesionBlock")).IsTrue();
        AssertInt(Blocks.Model("FleshBlock")).IsNotEqual(0);
        AssertInt(Blocks.Model("LesionBlock")).IsNotEqual(0);
        AssertInt(Blocks.Model("Cloud")).IsNotEqual(0);
        AssertInt(Blocks.Model("SunplateBlock")).IsNotEqual(0);
    }
}
