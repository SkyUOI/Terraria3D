using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-MISSING-CAVE-CASTER-ENEMIES-REGISTRATION: six vanilla enemies referenced by
/// loot tables/banners/models but absent from EntityRegistry/spawn pools are now
/// registered with exact SetDefaults stats and seeded into their 3D-adapted pools.
/// </summary>
[TestSuite]
public partial class MissingCaveEnemiesTests
{
    private static readonly (string Id, int Npc, int Hp, int Def, int Dmg, float Resistance, bool Flying)[] Roster =
    [
        ("FireImp", 24, 70, 16, 30, 0.5f, false),
        ("CaveBat", 49, 16, 2, 13, 0.2f, true),
        ("Mimic", 85, 500, 30, 80, 0.7f, false),
        ("Medusa", 480, 400, 20, 30, 0.85f, false),
        ("GreekSkeleton", 481, 70, 10, 22, 0.6f, false),
        ("GraniteGolem", 482, 110, 18, 30, 0.65f, false),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void SixMissingVanillaEnemiesRegisteredWithExactSetDefaults()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        foreach (var (id, npc, hp, def, dmg, resistance, flying) in Roster)
        {
            AssertBool(EntityRegistry.Exists(id)).OverrideFailureMessage(
                $"{id} (NPC {npc}) must be registered").IsTrue();
            var entry = EntityRegistry.Get(id);
            AssertInt(entry.BaseHealth).OverrideFailureMessage($"{id} HP").IsEqual(hp);
            AssertInt(entry.Defense).OverrideFailureMessage($"{id} DEF").IsEqual(def);
            AssertInt(entry.ContactDamage).OverrideFailureMessage($"{id} DMG").IsEqual(dmg);
            AssertFloat(entry.KnockbackResistance).OverrideFailureMessage($"{id} KB resist")
                .IsEqualApprox(resistance, 0.0001f);
            AssertBool(entry.IsFlying).OverrideFailureMessage($"{id} flying").IsEqual(flying);
            AssertBool(ResourceLoader.Exists($"res://resources/images/NPC_{npc}.png"))
                .OverrideFailureMessage($"Missing sprite NPC_{npc}.png for {id}").IsTrue();
        }

        // Present Mimic is handled by MoonEventEnemy (NPC 341) and must not be duplicated
        // into the generic enemy registry.
        AssertBool(EntityRegistry.Exists("PresentMimic")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AdaptedSpawnPoolsContainNewEnemiesInExpectedLayers()
    {
        ModLoader.Initialize();
        bool Has(string pool, string id) =>
            ModLoader.Content.SpawnPools.TryGetValue(pool, out var p) &&
            p.Entries.Any(e => e.EntityId == id);

        foreach (string pool in new[] { "UndergroundDay", "UndergroundNight", "CavernDay", "CavernNight" })
            AssertBool(Has(pool, "CaveBat")).OverrideFailureMessage($"CaveBat missing from {pool}").IsTrue();

        foreach (string pool in new[] { "CavernDay", "CavernNight" })
            foreach (string id in new[] { "GreekSkeleton", "GraniteGolem" })
                AssertBool(Has(pool, id)).OverrideFailureMessage($"{id} missing from {pool}").IsTrue();

        // Medusa is Hardmode-only in vanilla; it must not spawn in pre-Hardmode caverns.
        foreach (string pool in new[] { "CavernDay", "CavernNight" })
            AssertBool(Has(pool, "Medusa")).OverrideFailureMessage($"Medusa leaked into pre-Hardmode {pool}").IsFalse();
        foreach (string pool in new[] { "CavernHardmodeDay", "CavernHardmodeNight" })
            foreach (string id in new[] { "Medusa", "RockGolem", "Mimic" })
                AssertBool(Has(pool, id)).OverrideFailureMessage($"{id} missing from {pool}").IsTrue();

        foreach (string pool in new[] { "UnderworldDay", "UnderworldNight" })
            AssertBool(Has(pool, "FireImp")).OverrideFailureMessage($"FireImp missing from {pool}").IsTrue();

        // Dungeon-only Angry Bones must stay in the Dungeon roster, not generic caverns.
        AssertBool(Has("CavernDay", "AngryBones")).IsFalse();
        AssertBool(Has("DungeonCavernDay", "AngryBones")).IsTrue();
        AssertBool(Has("UnderworldDay", "Demon")).IsTrue();
        AssertBool(Has("CavernHardmodeDay", "ArmoredSkeleton")).IsTrue();
    }
}
