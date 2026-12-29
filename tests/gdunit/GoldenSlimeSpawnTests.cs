using GdUnit4;
using Terraria3D.entities;
using Terraria3D.entities.spawning;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-GOLDEN-SLIME-TENTH-ANNIVERSARY-SPAWN: vanilla NPC.SpawnNPC Blue Slime
/// RollLuck(180) -> Pinky, then Tenth Anniversary second RollLuck(180) -> Golden Slime (667)
/// overriding Pinky on a double success.
/// </summary>
[TestSuite]
public partial class GoldenSlimeSpawnTests
{
    [TestCase]
    public void BlueSlimeVariantPureRulesMatchVanillaSequentialRolls()
    {
        AssertString(SpawnManager.ResolveBlueSlimeVariant(1, false, 0, true)).IsEqual("BlueSlime");
        AssertString(SpawnManager.ResolveBlueSlimeVariant(0, false, 0, true)).IsEqual("Pinky");
        AssertString(SpawnManager.ResolveBlueSlimeVariant(1, true, 0, true)).IsEqual("GoldenSlime");
        AssertString(SpawnManager.ResolveBlueSlimeVariant(0, true, 0, true))
            .OverrideFailureMessage("Golden Slime overrides Pinky when both rolls succeed").IsEqual("GoldenSlime");
        AssertString(SpawnManager.ResolveBlueSlimeVariant(0, true, 1, true)).IsEqual("Pinky");
        AssertString(SpawnManager.ResolveBlueSlimeVariant(1, true, 1, true)).IsEqual("BlueSlime");
        AssertString(SpawnManager.ResolveBlueSlimeVariant(0, true, 0, false))
            .OverrideFailureMessage("Missing Golden Slime registry must retain Pinky").IsEqual("Pinky");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpawnManagerAppliesTenthAnniversaryGoldenSlimeBranch()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);
        var player = new Player();
        var spawner = new SpawnManager { Player = player };
        try
        {
            AssertBool(EntityRegistry.Exists("Pinky")).IsTrue();
            AssertBool(EntityRegistry.Exists("GoldenSlime")).IsTrue();
            var golden = EntityRegistry.Get("GoldenSlime");
            AssertInt(golden.BaseHealth).IsEqual(300);
            AssertInt(golden.Defense).IsEqual(5);
            AssertInt(golden.ContactDamage).IsEqual(5);
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("GreenSlime")).IsEqual("GreenSlime");

            spawner.SetTenthAnniversaryWorldForTest(false);
            player.PinkySpawnRollOverrideForTest = 1;
            spawner.GoldenSlimeSpawnRollOverrideForTest = 0;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime"))
                .OverrideFailureMessage("Non-anniversary world ignores Golden Slime roll").IsEqual("BlueSlime");
            player.PinkySpawnRollOverrideForTest = 0;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime")).IsEqual("Pinky");

            spawner.SetTenthAnniversaryWorldForTest(true);
            player.PinkySpawnRollOverrideForTest = 1;
            spawner.GoldenSlimeSpawnRollOverrideForTest = 0;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime"))
                .OverrideFailureMessage("Tenth Anniversary RollLuck(180)==0 converts to Golden Slime")
                .IsEqual("GoldenSlime");
            player.PinkySpawnRollOverrideForTest = 0;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime"))
                .OverrideFailureMessage("Golden Slime overrides Pinky on double RollLuck(180)==0")
                .IsEqual("GoldenSlime");
            spawner.GoldenSlimeSpawnRollOverrideForTest = 1;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime"))
                .OverrideFailureMessage("Failed Golden roll preserves Pinky conversion").IsEqual("Pinky");
            player.PinkySpawnRollOverrideForTest = 1;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime")).IsEqual("BlueSlime");
        }
        finally
        {
            spawner.Free();
            player.Free();
        }
    }
}
