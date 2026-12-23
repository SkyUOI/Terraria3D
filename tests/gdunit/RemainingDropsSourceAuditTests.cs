using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-REMAINING-DROPS-TRUFFLE-SOURCES: verifies the remaining enemy-drop stub
/// batch (17 items with VanillaLootTables drops across existing entity tables) plus
/// MushroomSpear (Truffle hardmode shop after any mechanical boss).
/// </summary>
[TestSuite]
public partial class RemainingDropsSourceAuditTests
{
    private static readonly (string Id, int IconId)[] Batch =
    [
        ("Shackle", 216), ("JellyfishNecklace", 1303), ("AncientHorn", 3771),
        ("BatMountItem", 5597), ("SnakeBand", 6157), ("WickedArmlet", 6159),
        ("SnappingStone", 6167), ("UmbrellaHat", 1243), ("Skull", 1274),
        ("GiantBow", 1906), ("DjinnsCurse", 3770), ("RockGolemHead", 4761),
        ("AntlionClaw", 3772), ("Glowstick", 282), ("LunarTabletFragment", 2766),
        ("Geode", 4400), ("LizardEgg", 1172), ("MushroomSpear", 756),
    ];

    private static readonly (string Entity, string ItemId, float Chance, int Min, int Max)[] DropExpectations =
    [
        // Lihzahrd Temple trio: Lizard Egg 1/1000, Solar Tablet Fragment 1/7 (1-2).
        ("Lihzahrd", "LizardEgg", 0.001f, 1, 1),
        ("Lihzahrd", "LunarTabletFragment", 1f / 7f, 1, 2),
        ("FlyingSnake", "LizardEgg", 0.001f, 1, 1),
        ("FlyingSnake", "LunarTabletFragment", 1f / 7f, 1, 2),
        ("LihzahrdCrawler", "LizardEgg", 0.001f, 1, 1),
        ("LihzahrdCrawler", "LunarTabletFragment", 1f / 7f, 1, 2),

        // Ocean / rain enemies: Glowstick 100% (1-4), Jellyfish Necklace 1/100.
        ("PinkJellyfish", "JellyfishNecklace", 0.01f, 1, 1),
        ("PinkJellyfish", "Glowstick", 1f, 1, 4),
        ("GreenJellyfish", "JellyfishNecklace", 0.01f, 1, 1),
        ("GreenJellyfish", "Glowstick", 1f, 1, 4),
        ("ZombieRaincoat", "Glowstick", 1f, 1, 4),
        ("ZombieRaincoat", "Shackle", 0.02f, 1, 1),
        ("FlyingFish", "Glowstick", 1f, 1, 4),

        // Antlion family: Mandible Blade 1/50.
        ("WalkingAntlion", "AntlionClaw", 0.02f, 1, 1),
        ("FlyingAntlion", "AntlionClaw", 0.02f, 1, 1),
        ("GiantWalkingAntlion", "AntlionClaw", 0.02f, 1, 1),
        ("GiantFlyingAntlion", "AntlionClaw", 0.02f, 1, 1),

        // Slimes: Umbrella Hat 1/45, Giant Bow 1/20 on ribbon variants.
        ("UmbrellaSlime", "UmbrellaHat", 1f / 45f, 1, 1),
        ("SlimeRibbonWhite", "GiantBow", 1f / 20f, 1, 1),
        ("SlimeRibbonYellow", "GiantBow", 1f / 20f, 1, 1),
        ("SlimeRibbonGreen", "GiantBow", 1f / 20f, 1, 1),
        ("SlimeRibbonRed", "GiantBow", 1f / 20f, 1, 1),

        // Dungeon / post-Plantera enemies.
        ("HeadacheSkeleton", "Skull", 0.002f, 1, 1),
        ("SporeSkeleton", "Skull", 0.002f, 1, 1),
        ("RockGolem", "RockGolemHead", 1f / 3f, 1, 1),
        ("GraniteFlyer", "SnappingStone", 1f / 80f, 1, 1),
        ("GraniteFlyer", "Geode", 1f / 20f, 1, 1),

        // Desert Underground enemies.
        ("DesertBeast", "AncientHorn", 1f / 50f, 1, 1),
        ("DesertDjinn", "DjinnsCurse", 1f / 30f, 1, 1),
        ("DesertLamiaLight", "SnakeBand", 0.025f, 1, 1),
        ("DesertLamiaDark", "SnakeBand", 0.025f, 1, 1),

        // Evil biome / Hardmode enemies.
        ("CrimsonAxe", "WickedArmlet", 0.04f, 1, 1),
        ("CursedHammer", "WickedArmlet", 0.04f, 1, 1),
        ("VampireBat", "BatMountItem", 0.025f, 1, 1),
        ("Zombie", "Shackle", 0.02f, 1, 1),
        ("PincushionZombie", "Shackle", 0.02f, 1, 1),
    ];

    private static void AssertDrop(string entityId, string itemId, float chance, int min, int max)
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
        AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min").IsEqual(min);
        AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max").IsEqual(max);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RemainingDropItemsAndMushroomSpearHaveVerifiedSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        AssertInt(Batch.Length).IsEqual(18);
        foreach (var (id, iconId) in Batch)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"ItemRegistry missing {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        // 17 items have exact VanillaLootTables drop rows.
        var droppedIds = DropExpectations.Select(d => d.ItemId).ToHashSet(StringComparer.Ordinal);
        AssertInt(droppedIds.Count).IsEqual(17);
        foreach (var (entityId, itemId, chance, min, max) in DropExpectations)
            AssertDrop(entityId, itemId, chance, min, max);
        foreach (var (id, _) in Batch)
        {
            if (id == "MushroomSpear") continue;
            AssertBool(droppedIds.Contains(id))
                .OverrideFailureMessage($"Expected drop-source item {id} missing from drop audit").IsTrue();
        }

        // Mushroom Spear: Truffle shop after any mechanical boss (BuildTruffleStock case 10).
        // Direct nullable-Main check covers the pre-mech stock; the DownedAnyMech branch and
        // real shop purchase are covered by test_town_witchdoctor_pirate_stylist_truffle.gd.
        AssertInt(Trade.BuyPrice("MushroomSpear")).IsEqual(700000);
        var defaultTruffle = TownNpcSystem.BuildTruffleStock(null);
        AssertBool(defaultTruffle.Contains("MushroomCap")).OverrideFailureMessage("Truffle default stock missing MushroomCap").IsTrue();
        AssertBool(defaultTruffle.Contains("MushroomSpear")).OverrideFailureMessage("MushroomSpear must be gated behind a defeated mech boss").IsFalse();
    }
}
