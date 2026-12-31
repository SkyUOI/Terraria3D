using System.IO;
using System.Linq;
using System.Text.Json;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Regression lock for vanilla NPC.SetDefaults stats (Classic / standard world).
/// tests/data/vanilla_npc_stats_snapshot.json is generated from the decompiled
/// NPC.cs by scripts/gen_vanilla_npc_stats.py, so updating vanilla only needs
/// re-running that script (--write) instead of hand-checking entities one by one.
/// </summary>
[TestSuite]
public partial class EntityStatsVanillaParityTests
{
    private static string ProjectRoot => ProjectSettings.GlobalizePath("res://");

    [TestCase]
    [RequireGodotRuntime]
    public void CorrectedEntityStatsMatchVanillaSetDefaults()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        // NPC 1 Blue Slime: SetDefaults lifeMax=25, defense=2, damage=7.
        var blueSlime = EntityRegistry.Get("BlueSlime");
        AssertInt(blueSlime.BaseHealth).IsEqual(25);
        AssertInt(blueSlime.Defense).IsEqual(2);
        AssertInt(blueSlime.ContactDamage).IsEqual(7);

        // NetID -3 Green Slime (SetDefaultsFromNetId): life=14, defense=0, damage=6.
        var greenSlime = EntityRegistry.Get("GreenSlime");
        AssertInt(greenSlime.BaseHealth).IsEqual(14);
        AssertInt(greenSlime.Defense).IsEqual(0);
        AssertInt(greenSlime.ContactDamage).IsEqual(6);

        // NPC 2 Demon Eye: SetDefaults lifeMax=60, defense=2, damage=18.
        var demonEye = EntityRegistry.Get("DemonEye");
        AssertInt(demonEye.BaseHealth).IsEqual(60);
        AssertInt(demonEye.Defense).IsEqual(2);
        AssertInt(demonEye.ContactDamage).IsEqual(18);

        // NPC 209 Cyborg: SetDefaults lifeMax=500, defense=30.
        var cyborg = EntityRegistry.Get("Cyborg");
        AssertInt(cyborg.BaseHealth).IsEqual(500);
        AssertInt(cyborg.Defense).IsEqual(30);

        // NPC 22 Guide and NPC 453 Skeleton Merchant: SetDefaults defense=30.
        var guide = EntityRegistry.Get("Guide");
        AssertInt(guide.BaseHealth).IsEqual(250);
        AssertInt(guide.Defense).IsEqual(30);
        var skeletonMerchant = EntityRegistry.Get("SkeletonMerchant");
        AssertInt(skeletonMerchant.BaseHealth).IsEqual(250);
        AssertInt(skeletonMerchant.Defense).IsEqual(30);
    }

    /// <summary>
    /// Locks baseHealth / defense / contactDamage for every entity in
    /// resources/data/vanilla/entities.json against the generated vanilla snapshot.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void AllRegistryEntitiesMatchVanillaStatsSnapshot()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        string snapshotPath = Path.Combine(
            ProjectRoot, "tests", "data", "vanilla_npc_stats_snapshot.json");
        AssertBool(File.Exists(snapshotPath))
            .OverrideFailureMessage("Missing tests/data/vanilla_npc_stats_snapshot.json")
            .IsTrue();

        using var document = JsonDocument.Parse(File.ReadAllText(snapshotPath));
        var snapshotEntities = document.RootElement.GetProperty("entities");
        int locked = 0;
        foreach (var entry in snapshotEntities.EnumerateObject())
        {
            string id = entry.Name;
            AssertBool(EntityRegistry.Exists(id))
                .OverrideFailureMessage($"Snapshot entity '{id}' is missing from EntityRegistry")
                .IsTrue();
            var data = EntityRegistry.Get(id);
            var expected = entry.Value;
            AssertInt(data.BaseHealth)
                .OverrideFailureMessage($"{id} baseHealth mismatches vanilla snapshot")
                .IsEqual(expected.GetProperty("baseHealth").GetInt32());
            AssertInt(data.Defense)
                .OverrideFailureMessage($"{id} defense mismatches vanilla snapshot")
                .IsEqual(expected.GetProperty("defense").GetInt32());
            AssertInt(data.ContactDamage)
                .OverrideFailureMessage($"{id} contactDamage mismatches vanilla snapshot")
                .IsEqual(expected.GetProperty("contactDamage").GetInt32());
            locked++;
        }

        // The snapshot must cover exactly the registry's entities.json entries,
        // so adding or removing an entity cannot silently escape the lock.
        string entitiesPath = Path.Combine(
            ProjectRoot, "resources", "data", "vanilla", "entities.json");
        using var entitiesDocument = JsonDocument.Parse(File.ReadAllText(entitiesPath));
        int registryCount = entitiesDocument.RootElement
            .GetProperty("entities")
            .EnumerateObject()
            .Count();
        AssertInt(locked)
            .OverrideFailureMessage(
                "Snapshot coverage differs from entities.json; rerun scripts/gen_vanilla_npc_stats.py --write")
            .IsEqual(registryCount);
    }
}
