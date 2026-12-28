using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-FALLING-DAMAGE-AND-TRAP137-SEED-FLAGS: vanilla NoTraps / TenthAnniversary
/// seed detection, .wld persistence, WorldPlan flags, and MiningHitContext.ForVoxel
/// feeding the Vanilla GetPickaxeDamage tile 137 trap pick-power exception.
/// </summary>
[TestSuite]
public partial class Trap137SeedFlagsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SeedDetectionPersistenceAndTrap137ContextMatchVanilla()
    {
        // Text and numeric special-seed detection (WorldSeedOption_NoTraps/Anniversary).
        var noTraps = WorldPlan.DetectSpecialSeedFlags("no traps");
        AssertBool(noTraps.NoTraps).IsTrue();
        AssertBool(noTraps.TenthAnniversary).IsFalse();
        AssertBool(noTraps.NotTheBees).IsFalse();
        var noTraps2 = WorldPlan.DetectSpecialSeedFlags("No Traps!");
        AssertBool(noTraps2.NoTraps).IsTrue();

        var tenth = WorldPlan.DetectSpecialSeedFlags("celebrationmk10");
        AssertBool(tenth.TenthAnniversary).IsTrue();
        AssertBool(tenth.NoTraps).IsFalse();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("5162021", 5162021u).TenthAnniversary).IsTrue();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("5162011", 5162011u).TenthAnniversary).IsTrue();
        AssertBool(WorldPlan.DetectSpecialSeedFlags("5162020", 5162020u).TenthAnniversary).IsFalse();

        // Everything/getfixedboi includes both NoTraps and TenthAnniversary.
        foreach (string zenith in new[] { "get fixed boi", "everything", "zenith" })
        {
            var flags = WorldPlan.DetectSpecialSeedFlags(zenith);
            AssertBool(flags.GetGood).OverrideFailureMessage(zenith + " GetGood").IsTrue();
            AssertBool(flags.Remix).OverrideFailureMessage(zenith + " Remix").IsTrue();
            AssertBool(flags.NotTheBees).OverrideFailureMessage(zenith + " NotTheBees").IsTrue();
            AssertBool(flags.NoTraps).OverrideFailureMessage(zenith + " NoTraps").IsTrue();
            AssertBool(flags.TenthAnniversary).OverrideFailureMessage(zenith + " Tenth").IsTrue();
        }

        // Legacy 4-tuple API stays compatible.
        var legacy = WorldPlan.DetectSpecialSeedText("not the bees");
        AssertBool(legacy.NotTheBees).IsTrue();
        AssertBool(WorldPlan.DetectSpecialSeedText("get fixed boi").GetGood).IsTrue();

        // WorldFile.CreateWorld persists the new .wld flags and ReadWorldData round-trips.
        string[] worldNames =
            ["TrapSeedProbeNoTraps", "TrapSeedProbeTenth", "TrapSeedProbeNumeric", "TrapSeedProbeZenith"];
        try
        {
            WorldFile.CreateWorld(worldNames[0], "no traps", "Medium", "Classic", "Corruption");
            var a = WorldFile.ReadWorldData(worldNames[0]);
            AssertBool(a != null).IsTrue();
            AssertBool(a!.NoTrapsWorld).IsTrue();
            AssertBool(a.TenthAnniversaryWorld).IsFalse();

            WorldFile.CreateWorld(worldNames[1], "celebrationmk10", "Medium", "Classic", "Corruption");
            var b = WorldFile.ReadWorldData(worldNames[1]);
            AssertBool(b != null).IsTrue();
            AssertBool(b!.TenthAnniversaryWorld).IsTrue();
            AssertBool(b.NoTrapsWorld).IsFalse();

            WorldFile.CreateWorld(worldNames[2], "5162021", "Medium", "Classic", "Corruption");
            var c = WorldFile.ReadWorldData(worldNames[2]);
            AssertBool(c != null).IsTrue();
            AssertBool(c!.TenthAnniversaryWorld).IsTrue();

            WorldFile.CreateWorld(worldNames[3], "get fixed boi", "Medium", "Classic", "Corruption");
            var d = WorldFile.ReadWorldData(worldNames[3]);
            AssertBool(d != null).IsTrue();
            AssertBool(d.NoTrapsWorld).IsTrue();
            AssertBool(d.TenthAnniversaryWorld).IsTrue();
            // Simulate WorldFile.ApplyData -> BiomeDetector.SeedAll load path.
            BiomeDetector.SeedAll((int)d.Seed, d.DrunkWorld, d.GetGoodWorld, d.RemixWorld,
                d.NotTheBeesWorld, d.NoTrapsWorld, d.TenthAnniversaryWorld);
            AssertBool(WorldPlan.NoTrapsWorld).IsTrue();
            AssertBool(WorldPlan.TenthAnniversaryWorld).IsTrue();
        }
        finally
        {
            foreach (string name in worldNames)
                WorldFile.DeleteWorld(name);
        }

        // WorldPlan.Configure + MiningHitContext.ForVoxel feeds tile 137 trap gate.
        try
        {
            // No Traps only: gate applies (both NotTheBees and NoTraps required for exception).
            WorldPlan.Configure(12345, "Corruption", drunkWorld: false, getGoodWorld: false,
                remixWorld: false, notTheBeesWorld: false, noTrapsWorld: true, tenthAnniversaryWorld: false);
            var ctxNoTraps = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(0, 0, 0));
            AssertBool(ctxNoTraps.NoTrapsWorld).IsTrue();
            AssertBool(ctxNoTraps.TenthAnniversaryWorld).IsFalse();
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, ctxNoTraps, 1)).IsEqual(0);

            // NotTheBees + NoTraps (not Tenth): styles 1..4 unlock at any pick power.
            WorldPlan.Configure(12345, "Corruption", drunkWorld: false, getGoodWorld: false,
                remixWorld: false, notTheBeesWorld: true, noTrapsWorld: true, tenthAnniversaryWorld: false);
            var ctxBoth = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(0, 0, 0));
            AssertBool(ctxBoth.NotTheBeesWorld).IsTrue();
            AssertBool(ctxBoth.NoTrapsWorld).IsTrue();
            AssertBool(ctxBoth.TenthAnniversaryWorld).IsFalse();
            foreach (int style in new[] { 1, 2, 3, 4 })
                AssertInt(MiningSystem.GetPickaxeDamage(137, 100, ctxBoth, style))
                    .OverrideFailureMessage($"style {style} exception").IsEqual(100);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, ctxBoth, 0)).IsEqual(100);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 100, ctxBoth, 5)).IsEqual(100);

            // Tenth Anniversary forces the 210 gate even with NotTheBees + NoTraps.
            WorldPlan.Configure(12345, "Corruption", drunkWorld: false, getGoodWorld: false,
                remixWorld: false, notTheBeesWorld: true, noTrapsWorld: true, tenthAnniversaryWorld: true);
            var ctxTenth = MiningSystem.MiningHitContext.ForVoxel(new Vector3I(0, 0, 0));
            AssertBool(ctxTenth.TenthAnniversaryWorld).IsTrue();
            foreach (int style in new[] { 1, 2, 3, 4 })
                AssertInt(MiningSystem.GetPickaxeDamage(137, 100, ctxTenth, style)).IsEqual(0);
            AssertInt(MiningSystem.GetPickaxeDamage(137, 210, ctxTenth, 1)).IsEqual(210);
        }
        finally
        {
            WorldPlan.SetSpecialSeedFlags(false, false, false, false, false, false);
        }
    }
}
