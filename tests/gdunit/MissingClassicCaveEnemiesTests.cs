using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-CLASSIC-CAVE-OCEAN-STATUE-ENEMIES: 13 vanilla enemies spawnable by statues
/// (and referenced by models/sprites) that were absent from EntityRegistry and spawn
/// pools now have exact SetDefaults stats, sprite mappings and pool entries.
/// </summary>
[TestSuite]
public partial class MissingClassicCaveEnemiesTests
{
    private static readonly (string Id, int Npc, int Frames, int Hp, int Def, int Dmg, float Res, bool Flying)[] Roster =
    [
        ("Skeleton", 21, 15, 60, 8, 20, 0.5f, false),
        ("Hornet", 42, 3, 48, 12, 26, 0.5f, true),
        ("Piranha", 58, 6, 30, 2, 25, 1.0f, true),
        ("BlueJellyfish", 63, 7, 34, 4, 25, 1.0f, true),
        ("Shark", 65, 4, 300, 2, 40, 0.3f, true),
        ("Crab", 67, 8, 40, 10, 20, 1.0f, false),
        ("WallCreeper", 164, 5, 80, 10, 30, 0.75f, false),
        ("WallCreeperWall", 164, 5, 80, 10, 30, 0.75f, true),
        ("UndeadViking", 167, 15, 70, 10, 24, 0.5f, false),
        ("ArmedZombie", 430, 7, 45, 6, 14, 0.5f, false),
        ("BoneThrowingSkeleton", 449, 19, 60, 8, 20, 0.5f, false),
        ("BloodZombie", 489, 9, 75, 8, 20, 0.6f, false),
        ("Drippler", 490, 8, 50, 14, 28, 0.4f, true),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void StatueEnemyRosterRegisteredWithExactSetDefaultsStats()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        foreach (var (id, npc, frames, hp, def, dmg, res, flying) in Roster)
        {
            AssertBool(EntityRegistry.Exists(id)).OverrideFailureMessage(
                $"{id} (NPC {npc}) must be registered").IsTrue();
            var entry = EntityRegistry.Get(id);
            AssertInt(entry.BaseHealth).OverrideFailureMessage($"{id} HP").IsEqual(hp);
            AssertInt(entry.Defense).OverrideFailureMessage($"{id} DEF").IsEqual(def);
            AssertInt(entry.ContactDamage).OverrideFailureMessage($"{id} DMG").IsEqual(dmg);
            AssertFloat(entry.KnockbackResistance).OverrideFailureMessage($"{id} KB resist")
                .IsEqualApprox(res, 0.0001f);
            AssertBool(entry.IsFlying).OverrideFailureMessage($"{id} flying").IsEqual(flying);
            AssertBool(ResourceLoader.Exists($"res://resources/images/NPC_{npc}.png"))
                .OverrideFailureMessage($"Missing NPC_{npc}.png for {id}").IsTrue();
            AssertInt(frames).IsGreater(0);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClassicCavernAndOceanPoolsSeededWhileBloodMoonDeferred()
    {
        ModLoader.Initialize();
        bool Has(string pool, string id) =>
            ModLoader.Content.SpawnPools.TryGetValue(pool, out var p) &&
            p.Entries.Any(e => e.EntityId == id);

        AssertBool(Has("ForestNight", "ArmedZombie")).IsTrue();

        foreach (string pool in new[] { "UndergroundDay", "UndergroundNight" })
            foreach (string id in new[] { "GreenSlime", "BlueSlime", "GiantWormHead" })
                AssertBool(Has(pool, id)).OverrideFailureMessage($"{id} missing from {pool}").IsTrue();

        foreach (string pool in new[] { "CavernDay", "CavernNight" })
            foreach (string id in new[] { "Skeleton", "Piranha", "WallCreeper", "BoneThrowingSkeleton" })
                AssertBool(Has(pool, id)).OverrideFailureMessage($"{id} missing from {pool}").IsTrue();

        foreach (string pool in new[] { "SnowCavernDay", "SnowCavernNight" })
            AssertBool(Has(pool, "UndeadViking")).OverrideFailureMessage($"UndeadViking missing from {pool}").IsTrue();

        foreach (string pool in new[] { "JungleCavernDay", "JungleCavernNight" })
            AssertBool(Has(pool, "Hornet")).OverrideFailureMessage($"Hornet missing from {pool}").IsTrue();

        foreach (string pool in new[]
                 {
                     "OceanDay", "OceanNight", "OceanHardmodeDay", "OceanHardmodeNight",
                 })
            foreach (string id in new[] { "PinkJellyfish", "Shark", "Crab" })
                AssertBool(Has(pool, id)).OverrideFailureMessage($"{id} missing from {pool}").IsTrue();

        // BloodZombie / Drippler are registered but intentionally not in regular night pools:
        // their Blood Moon-only substitution is deferred (SpawnManager differs on clean).
        AssertBool(Has("ForestNight", "BloodZombie")).IsFalse();
        AssertBool(Has("ForestNight", "Drippler")).IsFalse();

        // Existing entries preserved.
        AssertBool(Has("UndergroundDay", "CaveBat")).IsTrue();
        AssertBool(Has("OceanDay", "PinkJellyfish")).IsTrue();
        AssertBool(Has("JungleCavernNight", "JungleBat")).IsTrue();
    }
}
