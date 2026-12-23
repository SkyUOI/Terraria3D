using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DROP-GEAR-VANITY-AUDIT: verifies the 43 remaining registered_stub items covered by
/// VanillaLootTables enemy drops, their registration/icons/localized names, and CopperWatch recipe.
/// </summary>
[TestSuite]
public partial class DropGearVanityAuditTests
{
    private static readonly (string Id, int IconId)[] StubItems =
    [
        ("Hook", 118), ("Harpoon", 160), ("SpikyBall", 161), ("BunnyHood", 243),
        ("ArchaeologistsHat", 251), ("RobotHat", 263), ("GoldenKey", 327), ("RuneHat", 754),
        ("RuneRobe", 755), ("UnicornonaStick", 856), ("MummyMask", 870), ("MummyShirt", 871),
        ("MummyPants", 872), ("BoneWand", 932), ("RedHusk", 1115), ("CyanHusk", 1116),
        ("VioletHusk", 1117), ("PurpleMucos", 1118), ("BlackInk", 1119), ("ZombieArm", 1304),
        ("RodofDiscord", 1326), ("BoneFeather", 1517), ("FireFeather", 1518), ("IceFeather", 1519),
        ("BrokenBatWing", 1520), ("Coal", 1922), ("MoonMask", 2801), ("SunMask", 2802),
        ("TendonHook", 3020), ("IlluminantHook", 3022), ("WormHook", 3023),
        ("DaedalusStormbow", 3029), ("Rally", 3285), ("PedguinHat", 3757),
        ("PedguinShirt", 3758), ("PedguinPants", 3759), ("LamiaPants", 3784),
        ("LamiaShirt", 3785), ("LamiaHat", 3786), ("AncientCloth", 3794),
        ("CarbonGuitar", 4057), ("Shroomerang", 4764), ("AmmoCycler4", 6168),
    ];

    private static readonly (string Entity, string ItemId)[] DropExpectations =
    [
        ("JungleBat", "DepthMeter"), ("SporeBat", "DepthMeter"), ("SporeBat", "Shroomerang"),
        ("Crawdad", "DepthMeter"), ("Crawdad", "Rally"), ("Salamander", "DepthMeter"),
        ("Salamander", "Rally"), ("CorruptBunny", "BunnyHood"), ("CrimsonBunny", "BunnyHood"),
        ("CorruptPenguin", "PedguinHat"), ("CorruptPenguin", "PedguinShirt"),
        ("CorruptPenguin", "PedguinPants"), ("DoctorBones", "ArchaeologistsHat"),
        ("AnglerFish", "RobotHat"), ("RuneWizard", "RuneHat"), ("RuneWizard", "RuneRobe"),
        ("Mummy", "MummyMask"), ("Mummy", "MummyShirt"), ("Mummy", "MummyPants"),
        ("BloodMummy", "MummyMask"), ("BloodMummy", "MummyShirt"), ("BloodMummy", "MummyPants"),
        ("DesertLamiaLight", "SunMask"), ("DesertLamiaLight", "LamiaHat"),
        ("DesertLamiaLight", "LamiaShirt"), ("DesertLamiaLight", "LamiaPants"),
        ("DesertLamiaDark", "MoonMask"), ("DesertLamiaDark", "LamiaHat"),
        ("DesertLamiaDark", "LamiaShirt"), ("DesertLamiaDark", "LamiaPants"),
        ("Unicorn", "UnicornonaStick"), ("FlyingFish", "CarbonGuitar"),
        ("BigMimicCorruption", "WormHook"), ("BigMimicCrimson", "TendonHook"),
        ("BigMimicHallow", "DaedalusStormbow"), ("BigMimicHallow", "IlluminantHook"),
        ("BigMimicHallow", "AmmoCycler4"), ("BigMimicJungle", "StinkPotion"),
        ("BigMimicJungle", "Coal"), ("BigMimicJungle", "RedPotion"), ("CochinealBeetle", "RedHusk"),
        ("CyanBeetle", "CyanHusk"), ("LacBeetle", "VioletHusk"), ("SeaSnail", "PurpleMucos"),
        ("Squid", "BlackInk"), ("DesertGhoul", "AncientCloth"), ("DesertGhoulHallow", "AncientCloth"),
        ("RedDevil", "FireFeather"), ("IceGolem", "IceFeather"), ("VampireBat", "BrokenBatWing"),
        ("BlueArmoredBonesSword", "BoneFeather"), ("HellArmoredBonesMace", "BoneFeather"),
        ("RustyArmoredBonesAxe", "BoneFeather"), ("UndeadMiner", "Hook"),
        ("DungeonSlime", "GoldenKey"), ("AngryBones", "BoneWand"), ("AngryBones", "TallyCounter"),
        ("AngryBones", "GoldenKey"), ("AngryBonesBig", "BoneWand"), ("AngryBonesBig", "TallyCounter"),
        ("AngryBonesBig", "GoldenKey"), ("LibrarianSkeleton", "BoneWand"),
        ("LibrarianSkeleton", "TallyCounter"), ("LibrarianSkeleton", "GoldenKey"),
        ("IceMimic", "Extractinator"), ("ChaosElemental", "RodofDiscord"),
        ("GoblinPeon", "Harpoon"), ("GoblinPeon", "SpikyBall"), ("GoblinArcher", "Harpoon"),
        ("GoblinArcher", "SpikyBall"), ("Zombie", "ZombieArm"), ("ZombieRaincoat", "ZombieArm"),
        ("PincushionZombie", "ZombieArm"),
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void DropGearVanityItemsHaveRegisteredDropsIconsAndRecipe()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        var recipes = ModLoader.Content.Recipes.ToList();
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        BiomeRegistry.SetRegistry(ModLoader.Content.Biomes);

        var droppedItems = DropExpectations.Select(pair => pair.ItemId).ToHashSet(StringComparer.Ordinal);
        AssertInt(StubItems.Length).IsEqual(43);
        foreach (var (id, iconId) in StubItems)
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing registered item {id}").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons mapping for {id}").IsNotNull();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing vanilla icon Item_{iconId}.png for {id}").IsTrue();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(droppedItems.Contains(id))
                .OverrideFailureMessage($"Stub item {id} missing from audited drop expectations").IsTrue();
        }

        var tables = ModLoader.Content.LootTables;
        foreach (var (entity, itemId) in DropExpectations)
        {
            AssertBool(tables.TryGetValue(entity, out var entries))
                .OverrideFailureMessage($"Missing loot table for {entity}").IsTrue();
            if (!tables.TryGetValue(entity, out entries)) continue;
            var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
            AssertObject(entry).OverrideFailureMessage($"{entity} missing drop {itemId}").IsNotNull();
            if (entry == null) continue;
            AssertBool(entry.DropChance > 0f).OverrideFailureMessage($"{entity} {itemId} chance must be positive").IsTrue();
            AssertBool(entry.MinAmount >= 1 && entry.MaxAmount >= entry.MinAmount)
                .OverrideFailureMessage($"{entity} {itemId} invalid amount range").IsTrue();
        }

        // CopperWatch is already obtainable; verify its exact vanilla recipe remains the source.
        var watchRecipe = recipes.FirstOrDefault(r => r.ResultItemId == "CopperWatch");
        AssertObject(watchRecipe).OverrideFailureMessage("Missing CopperWatch recipe").IsNotNull();
        if (watchRecipe != null)
        {
            AssertInt(watchRecipe.ResultAmount).IsEqual(1);
            AssertString(watchRecipe.RequiredStation).IsEqual("WorkBench");
            AssertBool(watchRecipe.Ingredients.Any(i => i.ItemId == "CopperBar" && i.Amount == 10))
                .OverrideFailureMessage("CopperWatch should require 10 CopperBar").IsTrue();
            AssertBool(watchRecipe.Ingredients.Any(i => i.ItemId == "Chain" && i.Amount == 1))
                .OverrideFailureMessage("CopperWatch should require 1 Chain").IsTrue();
        }
    }
}
