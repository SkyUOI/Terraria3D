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
/// ITEM-STUB-DROPS-WEIRD-PAINTINGS-LIVINGTREE: verifies vanilla 1.4.5.8
/// ItemDropDatabase RegisterWeirdRules / MeteorHead / DarkCaster sources and
/// WorldGen.AddBuriedChest Living Tree chest secondary loot.
/// </summary>
[TestSuite]
public partial class WeirdPaintingDropSourcesTests
{
    private static readonly string[] CrystallizeEntities =
    [
        "PigronHallow", "BigMimicHallow", "EnchantedSword", "IlluminantBat",
        "IlluminantSlime", "DesertGhoulHallow", "ChaosElemental",
    ];

    private static readonly string[] EaterOfLifeEntities =
    [
        "PigronCorruption", "PigronCrimson", "BigMimicCorruption", "BigMimicCrimson",
        "CursedHammer", "CrimsonAxe", "Clinger", "SeekerHead", "Corruptor",
        "FloatyGross", "IchorSticker", "DesertGhoulCorruption", "DesertGhoulCrimson",
        "DesertLamiaDark", "DesertDjinn",
    ];

    private static LootEntry AssertDrop(string entityId, string itemId, float normalChance, float? expertChance = null)
    {
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.TryGetValue(entityId, out var entries))
            .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
        if (!tables.TryGetValue(entityId, out entries)) return null!;
        var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
        AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
        if (entry == null) return null!;
        AssertBool(MathF.Abs(entry.DropChance - normalChance) < 0.0001f)
            .OverrideFailureMessage($"{entityId} {itemId} normal chance {entry.DropChance} != {normalChance}").IsTrue();
        AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min").IsEqual(1);
        AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max").IsEqual(1);
        AssertBool(entry.HardmodeOnly).IsFalse();
        AssertBool(entry.NotHardmodeOnly).IsFalse();
        if (expertChance is { } expert)
        {
            AssertBool(entry.ExpertChance.HasValue).OverrideFailureMessage(
                $"{entityId} {itemId} expert chance missing").IsTrue();
            if (entry.ExpertChance is { } actualExpert)
                AssertBool(MathF.Abs(actualExpert - expert) < 0.0001f)
                    .OverrideFailureMessage($"{entityId} {itemId} expert chance {actualExpert} != {expert}").IsTrue();
        }
        else
        {
            AssertBool(entry.ExpertChance.HasValue).OverrideFailureMessage(
                $"{entityId} {itemId} must not override expert chance").IsFalse();
        }
        return entry;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WeirdDropSourcesItemsAndNormalVsExpertChancesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        foreach (var (id, iconId, category, maxStack) in new[]
                 {
                     ("Crystallize", 5488, ItemCategory.Block, 9999),
                     ("EaterOfLife", 5489, ItemCategory.Block, 9999),
                     ("TheSeaOfSilence", 5486, ItemCategory.Block, 9999),
                     ("PaintingDarkForebodings", 5632, ItemCategory.Block, 9999),
                     ("TheRunicPixie", 5528, ItemCategory.Block, 9999),
                     ("AcornSlingshot", 5629, ItemCategory.Weapon, 1),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing icon mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(items[id].Category == category).OverrideFailureMessage($"{id} category").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack").IsEqual(maxStack);
        }
        AssertInt(items["AcornSlingshot"].Damage).OverrideFailureMessage("AcornSlingshot damage").IsEqual(5);

        // Registered wall-art metadata already matching vanilla ItemID placement.
        foreach (var (id, style, tile) in new[]
                 {
                     ("Crystallize", 29, 245), ("EaterOfLife", 69, 242), ("TheSeaOfSilence", 67, 242),
                     ("PaintingDarkForebodings", 97, 240), ("TheRunicPixie", 95, 240),
                 })
        {
            AssertBool(MoonBossTrophyCatalog.All.TryGetValue(id, out var info))
                .OverrideFailureMessage($"Missing wall art catalog entry {id}").IsTrue();
            AssertInt(info.StyleIndex).OverrideFailureMessage($"{id} style").IsEqual(style);
            AssertInt(info.WallTile).OverrideFailureMessage($"{id} tile").IsEqual(tile);
        }

        // ItemDropRule.NormalvsExpert(5488, 200, 150) on Hallow/weird enemies.
        AssertInt(CrystallizeEntities.Length).IsEqual(7);
        foreach (string entityId in CrystallizeEntities)
        {
            var entry = AssertDrop(entityId, "Crystallize", 1f / 200f, 1f / 150f);
            foreach (string difficulty in new[] { "Journey", "Classic" })
                AssertFloat(LootComponent.EffectiveDropChance(entry, difficulty))
                    .OverrideFailureMessage($"{entityId} Crystallize {difficulty}").IsEqual(1f / 200f);
            foreach (string difficulty in new[] { "Expert", "Master", "Legendary" })
                AssertFloat(LootComponent.EffectiveDropChance(entry, difficulty))
                    .OverrideFailureMessage($"{entityId} Crystallize {difficulty}").IsEqual(1f / 150f);
            AssertBool(LootComponent.IsEntryEligible(entry, hardmode: true, difficulty: "Classic", worldEvil: null)).IsTrue();
            AssertBool(LootComponent.IsEntryEligible(entry, hardmode: true, difficulty: "Master", worldEvil: null)).IsTrue();
        }

        // ItemDropRule.NormalvsExpert(5489, 200, 150) on Corruption/Crimson enemies.
        AssertInt(EaterOfLifeEntities.Length).IsEqual(15);
        foreach (string entityId in EaterOfLifeEntities)
        {
            var entry = AssertDrop(entityId, "EaterOfLife", 1f / 200f, 1f / 150f);
            AssertFloat(LootComponent.EffectiveDropChance(entry, "Classic")).IsEqual(1f / 200f);
            AssertFloat(LootComponent.EffectiveDropChance(entry, "Journey")).IsEqual(1f / 200f);
            AssertFloat(LootComponent.EffectiveDropChance(entry, "Expert")).IsEqual(1f / 150f);
            AssertFloat(LootComponent.EffectiveDropChance(entry, "Master")).IsEqual(1f / 150f);
            AssertFloat(LootComponent.EffectiveDropChance(entry, "Legendary")).IsEqual(1f / 150f);
            AssertBool(LootComponent.IsEntryEligible(entry, hardmode: true, difficulty: "Classic", worldEvil: null)).IsTrue();
            AssertBool(LootComponent.IsEntryEligible(entry, hardmode: true, difficulty: "Expert", worldEvil: null)).IsTrue();
        }

        // RegisterToNPC(23, Common(5486, 100)) and RegisterToNPC(32, Common(5632, 150)).
        AssertDrop("MeteorHead", "TheSeaOfSilence", 1f / 100f);
        AssertDrop("DarkCaster", "PaintingDarkForebodings", 1f / 150f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LivingTreeChestGatesMatchVanillaWorldGen()
    {
        const int Seeds = 1024;
        int acorn = 0, pixie = 0, sunflower = 0, ladybug = 0;
        for (int seed = 0; seed < Seeds; seed++)
        {
            bool acornNow = Main.LivingTreeAcornSlingshotForSeed(seed);
            bool pixieNow = Main.LivingTreeRunicPixieForSeed(seed);
            string cart = Main.LivingTreeMinecartForSeed(seed);
            AssertBool(acornNow).IsEqual(Main.LivingTreeAcornSlingshotForSeed(seed));
            AssertBool(pixieNow).IsEqual(Main.LivingTreeRunicPixieForSeed(seed));
            AssertString(cart).IsEqual(Main.LivingTreeMinecartForSeed(seed));
            if (acornNow) acorn++;
            if (pixieNow) pixie++;
            if (cart == "SunflowerMinecart") sunflower++;
            else if (cart == "LadybugMinecart") ladybug++;
            else AssertString(cart).IsEqual(string.Empty);
        }
        // WorldGen: genRand.Next(3) == 0 (1/3), Next(3) != 0 (2/3),
        // Next(6) == 0 then Next(2) coin flip (1/12 each).
        AssertBool(acorn >= Seeds / 3 - 80 && acorn <= Seeds / 3 + 80)
            .OverrideFailureMessage($"LivingTree AcornSlingshot count {acorn}/{Seeds}").IsTrue();
        AssertBool(pixie >= Seeds * 2 / 3 - 80 && pixie <= Seeds * 2 / 3 + 80)
            .OverrideFailureMessage($"LivingTree TheRunicPixie count {pixie}/{Seeds}").IsTrue();
        AssertBool(sunflower >= Seeds / 12 - 50 && sunflower <= Seeds / 12 + 50)
            .OverrideFailureMessage($"LivingTree SunflowerMinecart count {sunflower}/{Seeds}").IsTrue();
        AssertBool(ladybug >= Seeds / 12 - 50 && ladybug <= Seeds / 12 + 50)
            .OverrideFailureMessage($"LivingTree LadybugMinecart count {ladybug}/{Seeds}").IsTrue();
    }
}
