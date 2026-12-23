using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DROP-SOURCES-ZOMBIE-GOLEM-MIMIC: verifies vanilla 1.4.8.5 sources for
/// SpiffoPlush (1/1500 across zombie npcNetIds15 tables), MobiusStrip (Golem 1/6
/// non-expert + GolemBossBag 1/6) and Mace (Mimic classic-mode one-of-six pool).
/// </summary>
[TestSuite]
public partial class ItemStubDropSourcesTests
{
    private static readonly string[] ZombieVariants =
    [
        "Zombie", "BaldZombie", "FemaleZombie", "SlimedZombie", "SwampZombie", "TwiggyZombie",
        "ZombieDoctor", "ZombieSuperman", "ZombiePixie", "ZombieXmas", "ZombieSweater",
        "PincushionZombie", "ZombieEskimo", "ArmedZombieEskimo", "ZombieRaincoat",
        "TorchZombie", "ArmedTorchZombie", "ArmedZombiePincussion", "ArmedZombieSlimed",
        "ArmedZombieSwamp", "ArmedZombieTwiggy", "ArmedZombieCenx",
    ];

    private static LootEntry AssertDrop(string entityId, string itemId, float chance,
        bool notHardmodeOnly = false, bool notExpertOnly = false)
    {
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.TryGetValue(entityId, out var entries))
            .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
        if (!tables.TryGetValue(entityId, out entries)) return null!;
        var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
        AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
        if (entry == null) return null!;
        AssertBool(MathF.Abs(entry.DropChance - chance) < 0.0001f)
            .OverrideFailureMessage($"{entityId} {itemId} chance {entry.DropChance} != {chance}").IsTrue();
        AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min").IsEqual(1);
        AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max").IsEqual(1);
        AssertBool(entry.NotHardmodeOnly).OverrideFailureMessage($"{entityId} {itemId} NotHardmodeOnly")
            .IsEqual(notHardmodeOnly);
        AssertBool(entry.NotExpertOnly).OverrideFailureMessage($"{entityId} {itemId} NotExpertOnly")
            .IsEqual(notExpertOnly);
        return entry;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpiffoMobiusStripAndMaceHaveVerifiedVanillaSources()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId) in new[] { ("SpiffoPlush", 5332), ("MobiusStrip", 6158), ("Mace", 5011) })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        AssertBool(items["SpiffoPlush"].Category == ItemCategory.Material).IsTrue();
        AssertInt(items["SpiffoPlush"].MaxStack).IsEqual(999);
        AssertBool(items["MobiusStrip"].Category == ItemCategory.Accessory).IsTrue();
        AssertInt(items["MobiusStrip"].MaxStack).IsEqual(1);
        AssertFloat(items["MobiusStrip"].WhipRangeBonus).OverrideFailureMessage(
            "Vanilla accMobiusStrip whipRangeMultiplier += 0.1").IsEqual(0.1f);
        AssertBool(items["OuroborosRing"].Category == ItemCategory.Accessory).IsTrue();
        AssertFloat(items["OuroborosRing"].WhipRangeBonus).OverrideFailureMessage(
            "Vanilla accOuroborosRing grants accMobiusStrip whipRangeMultiplier += 0.1").IsEqual(0.1f);
        AssertBool(items["Mace"].Category == ItemCategory.Weapon).IsTrue();
        AssertInt(items["Mace"].Damage).IsEqual(9);

        // ItemDropDatabase.RegisterMiscDrops: RegisterToMultipleNPCs(Common(5332, 1500), npcNetIds15).
        AssertInt(ZombieVariants.Length).IsEqual(22);
        foreach (string zombie in ZombieVariants)
            AssertDrop(zombie, "SpiffoPlush", 1f / 1500f);
        var spiffo = AssertDrop("Zombie", "SpiffoPlush", 1f / 1500f);
        AssertBool(LootComponent.IsEntryEligible(spiffo, hardmode: false, difficulty: "Classic", worldEvil: null)).IsTrue();
        AssertBool(LootComponent.IsEntryEligible(spiffo, hardmode: true, difficulty: "Master", worldEvil: null)).IsTrue();

        // ItemDropDatabase.RegisterBoss_Golem: ByCondition(NotExpert, 6158, 6).
        var mobius = AssertDrop("Golem", "MobiusStrip", 1f / 6f, notExpertOnly: true);
        AssertBool(LootComponent.IsEntryEligible(mobius, hardmode: true, difficulty: "Classic", worldEvil: null))
            .OverrideFailureMessage("NotExpert drops must be eligible in Classic").IsTrue();
        AssertBool(LootComponent.IsEntryEligible(mobius, hardmode: true, difficulty: "Expert", worldEvil: null))
            .OverrideFailureMessage("NotExpert drops must be excluded in Expert").IsFalse();
        AssertBool(LootComponent.IsEntryEligible(mobius, hardmode: true, difficulty: "Master", worldEvil: null))
            .OverrideFailureMessage("NotExpert drops must be excluded in Master").IsFalse();
        AssertBool(LootComponent.IsEntryEligible(mobius, hardmode: true, difficulty: "Legendary", worldEvil: null))
            .OverrideFailureMessage("NotExpert drops must be excluded in Legendary").IsFalse();
        AssertBool(LootComponent.IsEntryEligible(mobius, hardmode: true, difficulty: "Journey", worldEvil: null))
            .OverrideFailureMessage("Journey is below Expert difficulty").IsTrue();

        // ItemDropDatabase.RegisterMimic: Easymode OneFromOptions(..., 5011, ...): Mace 1/6.
        var mace = AssertDrop("Mimic", "Mace", 1f / 6f, notHardmodeOnly: true);
        AssertBool(LootComponent.IsEntryEligible(mace, hardmode: false, difficulty: "Classic", worldEvil: null))
            .OverrideFailureMessage("Classic Mimic pool must include Mace").IsTrue();
        AssertBool(LootComponent.IsEntryEligible(mace, hardmode: true, difficulty: "Classic", worldEvil: null))
            .OverrideFailureMessage("Hardmode Mimic pool must exclude classic Mace").IsFalse();

        // Existing hardmode Mimic pool remains intact and gated to Hardmode.
        foreach (string hardDrop in new[]
                 {
                     "DualHook", "MagicDagger", "PhilosophersStone", "TitanGlove", "StarCloak", "CrossNecklace",
                 })
            AssertDrop("Mimic", hardDrop, 1f / 6f);
        var dualHook = ModLoader.Content.LootTables["Mimic"].First(e => e.ItemId == "DualHook");
        AssertBool(LootComponent.IsEntryEligible(dualHook, hardmode: false, difficulty: "Classic", worldEvil: null)).IsFalse();
        AssertBool(LootComponent.IsEntryEligible(dualHook, hardmode: true, difficulty: "Classic", worldEvil: null)).IsTrue();
    }
}
