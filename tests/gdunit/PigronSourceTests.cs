using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-PIGRON-HAMBAT-SOURCE: Hallow/Corruption/Crimson Pigron (NPC 171/170/180)
/// stats, sprites, hardmode cavern spawn pools and ItemDropDatabase drops.
/// </summary>
[TestSuite]
public partial class PigronSourceTests
{
    private static readonly (string Id, int NpcId, string Biome, string Icon)[] Variants =
    [
        ("PigronCorruption", 170, "Corruption", "Item_5096"),
        ("PigronHallow", 171, "Hallow", "Item_5096"),
        ("PigronCrimson", 180, "Crimson", "Item_5096"),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void PigronVariantsStatsSpritesAndDropsMatchVanilla()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        foreach (string id in new[] { "HamBat", "PigronMinecart", "KitePigron" })
        {
            AssertBool(ModLoader.Content.Items.ContainsKey(id)).OverrideFailureMessage($"Missing item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"Missing registry item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
        }
        AssertObject(LocalAssets.Image("Item_5096")).OverrideFailureMessage("Missing Item_5096 icon").IsNotNull();
        AssertBool(ItemIcons.Icon("HamBat") == LocalAssets.Image("Item_5096"))
            .OverrideFailureMessage("HamBat must use vanilla Item_5096 icon").IsTrue();

        foreach (var (id, npcId, biome, _) in Variants)
        {
            AssertBool(ModLoader.Content.Entities.TryGetValue(id, out var type))
                .OverrideFailureMessage($"Missing entity {id}").IsTrue();
            if (type == null) continue;
            AssertString(type.DisplayName).IsEqual("Pigron");
            AssertInt(type.BaseHealth).OverrideFailureMessage($"{id} HP").IsEqual(210);
            AssertInt(type.Defense).OverrideFailureMessage($"{id} DEF").IsEqual(16);
            AssertInt(type.ContactDamage).OverrideFailureMessage($"{id} damage").IsEqual(70);
            AssertFloat(type.KnockbackResistance).OverrideFailureMessage($"{id} knockback").IsEqual(0.5f);
            AssertBool(type.IsFlying).OverrideFailureMessage($"{id} flying").IsTrue();
            AssertBool(type.SpawnBiomes.SequenceEqual(new[] { biome }))
                .OverrideFailureMessage($"{id} biome {string.Join(",", type.SpawnBiomes)}").IsTrue();
            AssertInt(type.MinSpawnDepth).IsEqual(6);
            AssertInt(type.MaxSpawnDepth).IsEqual(400);

            AssertObject(LocalAssets.Image($"NPC_{npcId}"))
                .OverrideFailureMessage($"Missing vanilla sprite NPC_{npcId}").IsNotNull();

            AssertBool(ModLoader.Content.LootTables.TryGetValue(id, out var entries))
                .OverrideFailureMessage($"Missing loot table for {id}").IsTrue();
            if (entries == null) continue;
            var minecart = entries.SingleOrDefault(e => e.ItemId == "PigronMinecart");
            var kite = entries.SingleOrDefault(e => e.ItemId == "KitePigron");
            var hamBat = entries.SingleOrDefault(e => e.ItemId == "HamBat");
            AssertObject(minecart).OverrideFailureMessage($"{id} PigronMinecart drop missing").IsNotNull();
            AssertObject(kite).OverrideFailureMessage($"{id} KitePigron drop missing").IsNotNull();
            AssertObject(hamBat).OverrideFailureMessage($"{id} HamBat drop missing").IsNotNull();
            if (minecart == null || kite == null || hamBat == null) continue;
            AssertFloat(minecart.DropChance).IsEqual(1f / 100f);
            AssertFloat(kite.DropChance).IsEqual(1f / 25f);
            AssertFloat(hamBat.DropChance).IsEqual(1f / 25f);
            AssertBool(kite.WindyOnly).OverrideFailureMessage($"{id} KitePigron must require windy day").IsTrue();
            AssertBool(minecart.WindyOnly).IsFalse();
            AssertBool(hamBat.WindyOnly).IsFalse();
            string rareId = biome == "Hallow" ? "Crystallize" : "EaterOfLife";
            var rare = entries.SingleOrDefault(e => e.ItemId == rareId);
            AssertObject(rare).OverrideFailureMessage($"{id} {rareId} drop missing").IsNotNull();
            if (rare != null)
            {
                AssertFloat(rare.DropChance).IsEqual(1f / 200f);
                AssertBool(rare.ExpertChance.HasValue && MathF.Abs(rare.ExpertChance.Value - 1f / 150f) < 0.0001f)
                    .OverrideFailureMessage($"{id} {rareId} expert chance").IsTrue();
            }
        }

        foreach (var (poolName, entityId) in new[]
                 {
                     ("CorruptionCavernHardmodeDay", "PigronCorruption"),
                     ("CorruptionCavernHardmodeNight", "PigronCorruption"),
                     ("CrimsonCavernHardmodeDay", "PigronCrimson"),
                     ("CrimsonCavernHardmodeNight", "PigronCrimson"),
                     ("HallowCavernHardmodeDay", "PigronHallow"),
                     ("HallowCavernHardmodeNight", "PigronHallow"),
                 })
        {
            AssertBool(ModLoader.Content.SpawnPools.TryGetValue(poolName, out var pool))
                .OverrideFailureMessage($"Missing spawn pool {poolName}").IsTrue();
            if (pool == null) continue;
            AssertBool(pool.Entries.Any(e => e.EntityId == entityId && e.Weight > 0f))
                .OverrideFailureMessage($"{poolName} missing {entityId}").IsTrue();
        }
    }
}
