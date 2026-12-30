using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-PINKY-PINKGEL-DROP: verifies vanilla 1.4.5.8 Pinky (NPC.SetDefaults -4,
/// 150 HP / 5 defense / 5 damage / 0.6 scale), Pink Gel 25-50 always, Slime Staff
/// NormalvsExpert 1/100 -> 1/70, and Blue Slime RollLuck(180) -> Pinky conversion.
/// </summary>
[TestSuite]
public partial class PinkyPinkGelDropTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void PinkyEntityPinkGelAndSpawnReplacementMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        AssertBool(items.ContainsKey("PinkGel")).OverrideFailureMessage("PinkGel must be registered").IsTrue();
        AssertObject(ItemIcons.Icon("PinkGel")).OverrideFailureMessage("PinkGel icon missing").IsNotNull();
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_3111.png"))
            .OverrideFailureMessage("Missing vanilla Item_3111.png").IsTrue();
        string nameKey = "Items.ItemName.PinkGel";
        string translated = TranslationServer.Translate(nameKey).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey &&
                   !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage($"Missing localized PinkGel name (got '{translated}')").IsTrue();
        AssertBool(items["PinkGel"].Category == ItemCategory.Material).IsTrue();
        AssertInt(items["PinkGel"].MaxStack).IsEqual(999);
        AssertBool(items.ContainsKey("SlimeStaff")).IsTrue();

        // Entity.SetDefaults(-4) / SpawnNPC: Blue Slime type 1 replaced at RollLuck(180)==0.
        AssertBool(EntityRegistry.Exists("Pinky")).OverrideFailureMessage("Pinky entity missing").IsTrue();
        var pinky = EntityRegistry.Get("Pinky");
        AssertBool(pinky.Category == EntityCategory.Enemy).IsTrue();
        AssertInt(pinky.BaseHealth).OverrideFailureMessage("Pinky life 150").IsEqual(150);
        AssertInt(pinky.Defense).OverrideFailureMessage("Pinky defense 5").IsEqual(5);
        AssertInt(pinky.ContactDamage).OverrideFailureMessage("Pinky damage 5").IsEqual(5);
        AssertInt(pinky.MaxSpawnCount).IsEqual(1);

        // ItemDropDatabase RegisterToNPC(-4).
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.ContainsKey("Pinky")).OverrideFailureMessage("Pinky loot table missing").IsTrue();
        if (tables.TryGetValue("Pinky", out var entries))
        {
            var gel = entries.FirstOrDefault(e => e.ItemId == "PinkGel");
            AssertObject(gel).OverrideFailureMessage("Pinky missing PinkGel drop").IsNotNull();
            if (gel != null)
            {
                AssertFloat(gel.DropChance).OverrideFailureMessage("PinkGel 100%").IsEqual(1.0f);
                AssertInt(gel.MinAmount).OverrideFailureMessage("PinkGel min 25").IsEqual(25);
                AssertInt(gel.MaxAmount).OverrideFailureMessage("PinkGel max 50").IsEqual(50);
                AssertBool(gel.ExpertChance.HasValue).IsFalse();
            }
            var staff = entries.FirstOrDefault(e => e.ItemId == "SlimeStaff");
            AssertObject(staff).OverrideFailureMessage("Pinky missing SlimeStaff drop").IsNotNull();
            if (staff != null)
            {
                AssertFloat(staff.DropChance).OverrideFailureMessage("SlimeStaff 1/100").IsEqual(1f / 100f);
                AssertBool(staff.ExpertChance.HasValue).IsTrue();
                if (staff.ExpertChance is { } expert)
                    AssertFloat(expert).OverrideFailureMessage("SlimeStaff expert 1/70").IsEqual(1f / 70f);
                AssertFloat(LootComponent.EffectiveDropChance(staff, "Classic")).IsEqual(1f / 100f);
                AssertFloat(LootComponent.EffectiveDropChance(staff, "Journey")).IsEqual(1f / 100f);
                AssertFloat(LootComponent.EffectiveDropChance(staff, "Expert")).IsEqual(1f / 70f);
                AssertFloat(LootComponent.EffectiveDropChance(staff, "Master")).IsEqual(1f / 70f);
                AssertFloat(LootComponent.EffectiveDropChance(staff, "Legendary")).IsEqual(1f / 70f);
            }
        }

        // Banner catalog wiring (25 kill threshold).
        AssertBool(BannerCatalog.ByNpc.TryGetValue("Pinky", out var banner) && banner.Item == "PinkyBanner").IsTrue();
        AssertBool(BannerCatalog.Thresholds.TryGetValue("PinkyBanner", out int pinkyThreshold)).IsTrue();
        AssertInt(pinkyThreshold).IsEqual(25);

        // NPC.SpawnNPC BlueSlime -> Pinky conversion via Player.RollLuck(180) == 0.
        var player = new Player();
        var spawner = new SpawnManager { Player = player };
        try
        {
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("GreenSlime")).IsEqual("GreenSlime");
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("Pinky")).IsEqual("Pinky");
            player.PinkySpawnRollOverrideForTest = 1;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime")).IsEqual("BlueSlime");
            player.PinkySpawnRollOverrideForTest = 0;
            AssertString(spawner.ResolveNaturalSpawnTypeForTest("BlueSlime"))
                .OverrideFailureMessage("RollLuck(180)==0 must convert BlueSlime into Pinky").IsEqual("Pinky");
        }
        finally
        {
            spawner.Free();
            player.Free();
        }
    }
}
