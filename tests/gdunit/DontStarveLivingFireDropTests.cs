using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DROPS-FEATHER-DONTSTARVE-LIVINGFIRE: verifies vanilla 1.4.5.8
/// Harpy Feather 1/2, DontStarveIsNotUp Bat Bat 1/300 and Tentacle Spike 1/525
/// enemy drops plus the global Conditions.LivingFlames Living Fire Block rule.
/// </summary>
[TestSuite]
public partial class DontStarveLivingFireDropTests
{
    private static readonly string[] BatEnemies =
    [
        "CaveBat", "JungleBat", "IceBat", "GiantBat", "SporeBat",
        "Lavabat", "Hellbat", "IlluminantBat", "GiantFlyingFox",
    ];

    private static readonly string[] TentacleSpikeEnemies =
    [
        "EaterOfSouls", "DevourerHead", "DevourerBody", "DevourerTail", "Crimera",
        "FaceMonster", "BloodCrawler", "BloodCrawlerWall",
    ];

    private static void AssertDrop(string entityId, string itemId, float chance)
    {
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.TryGetValue(entityId, out var entries))
            .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
        if (!tables.TryGetValue(entityId, out entries)) return;
        var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
        AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
        if (entry == null) return;
        AssertBool(MathF.Abs(entry.DropChance - chance) < 0.0001f)
            .OverrideFailureMessage($"{entityId} {itemId} chance {entry.DropChance} != {chance}").IsTrue();
        AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min").IsEqual(1);
        AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max").IsEqual(1);
        AssertBool(entry.ExpertChance.HasValue).OverrideFailureMessage(
            $"{entityId} {itemId} must not define an expert-only chance").IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FeatherDontStarveDropsAndLivingFireConstantsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId, category, maxStack, damage) in new[]
                 {
                     ("Feather", 320, ItemCategory.Material, 999, 0),
                     ("LivingFireBlock", 2701, ItemCategory.Block, 999, 0),
                     ("TentacleSpike", 5094, ItemCategory.Weapon, 1, 20),
                     ("BatBat", 5097, ItemCategory.Weapon, 1, 36),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                       !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(items[id].Category == category).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack").IsEqual(maxStack);
            if (damage > 0)
                AssertInt(items[id].Damage).OverrideFailureMessage($"{id} damage").IsEqual(damage);
        }

        // ItemDropDatabase.RegisterToNPC(48 Harpy, NotScalingWithLuck(320, 2)).
        AssertDrop("Harpy", "Feather", 0.5f);

        // ItemDropDatabase: DontStarveIsNotUp Common(5097 BatBat, 300) across 9 bat NPCs.
        AssertInt(BatEnemies.Length).IsEqual(9);
        foreach (string enemy in BatEnemies)
            AssertDrop(enemy, "BatBat", 1f / 300f);

        // ItemDropDatabase: DontStarveIsNotUp Common(5094 TentacleSpike, 525) across 8 evil NPCs.
        AssertInt(TentacleSpikeEnemies.Length).IsEqual(8);
        foreach (string enemy in TentacleSpikeEnemies)
            AssertDrop(enemy, "TentacleSpike", 1f / 525f);

        AssertString(LivingFireDropRules.ItemId).IsEqual("LivingFireBlock");
        AssertInt(LivingFireDropRules.DropDenominator).IsEqual(50);
        AssertInt(LivingFireDropRules.MinAmount).IsEqual(20);
        AssertInt(LivingFireDropRules.MaxAmount).IsEqual(50);
        AssertInt(LivingFireDropRules.MinLifeMax).IsEqual(6);
        AssertBool(LivingFireDropRules.IsUnderworldDepth(0, 400)).OverrideFailureMessage(
            "Depth 400 is still Cavern in project mapping").IsFalse();
        AssertBool(LivingFireDropRules.IsUnderworldDepth(-1, 400)).IsTrue();
        AssertBool(LivingFireDropRules.IsUnderworldDepth(99, 500)).IsTrue();
        AssertBool(LivingFireDropRules.IsUnderworldDepth(100, 500)).IsFalse();
        AssertBool(LivingFireDropRules.CanDrop(null, null)).IsFalse();
    }
}
