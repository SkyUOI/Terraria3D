using System;
using System.Linq;
using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-PROMOTION-DATA batch: direct ItemDropDatabase sources wired into VanillaLootTables
/// and ItemType base properties checked against Item.cs for promoted registered_stub items.
/// </summary>
[TestSuite]
public partial class ItemStubPromotionTests
{
    private static void AssertDrop(string entityId, string itemId, float chance,
        int min = 1, int max = 1, bool hardmodeOnly = false)
    {
        var tables = ModLoader.Content.LootTables;
        AssertBool(tables.TryGetValue(entityId, out var entries))
            .OverrideFailureMessage($"Missing loot table for {entityId}").IsTrue();
        if (!tables.TryGetValue(entityId, out entries)) return;
        var entry = entries.FirstOrDefault(e => e.ItemId == itemId);
        AssertObject(entry).OverrideFailureMessage($"{entityId} missing drop {itemId}").IsNotNull();
        if (entry == null) return;
        AssertBool(MathF.Abs(entry.DropChance - chance) < 0.0001f)
            .OverrideFailureMessage($"{entityId} {itemId} chance {entry.DropChance} != {chance}")
            .IsTrue();
        AssertInt(entry.MinAmount).OverrideFailureMessage($"{entityId} {itemId} min").IsEqual(min);
        AssertInt(entry.MaxAmount).OverrideFailureMessage($"{entityId} {itemId} max").IsEqual(max);
        AssertBool(entry.HardmodeOnly).OverrideFailureMessage($"{entityId} {itemId} hardmode flag")
            .IsEqual(hardmodeOnly);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DirectEnemyDropsAndBasePropertiesPromoteRegisteredStubBatch()
    {
        ModLoader.Initialize();

        // Dungeon Armored Bones (all 12 variants): Keybrand 1/200, Magnet Sphere 1/300, Morning Star 1/200.
        foreach (string bone in new[]
                 {
                     "RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword",
                     "RustyArmoredBonesSwordNoArmor", "BlueArmoredBones", "BlueArmoredBonesMace",
                     "BlueArmoredBonesNoPants", "BlueArmoredBonesSword", "HellArmoredBones",
                     "HellArmoredBonesSpikeShield", "HellArmoredBonesMace", "HellArmoredBonesSword",
                 })
        {
            AssertDrop(bone, "Keybrand", 1f / 200f);
            AssertDrop(bone, "MagnetSphere", 1f / 300f);
            AssertDrop(bone, "MaceWhip", 1f / 200f);
        }

        // Event / hardmode enemy drops.
        AssertDrop("CreatureFromTheDeep", "NeptunesShell", 1f / 50f);
        AssertDrop("Eyezor", "Eyezorhead", 1f / 15f);
        AssertDrop("Eyezor", "OcularResonance", 1f / 15f);
        AssertDrop("Mothron", "WingsofEvil", 1f / 15f);
        AssertDrop("Reaper", "Requiem", 1f / 60f);
        AssertDrop("Butcher", "AMachineforTerrarians", 1f / 60f);
        AssertDrop("Butcher", "ButcherMask", 1f / 50f);
        AssertDrop("ThePossessed", "ThisIsGettingOutOfHand", 1f / 60f);
        AssertDrop("Frankenstein", "Buddies", 1f / 450f);
        AssertDrop("SwampThing", "Buddies", 1f / 450f);
        AssertDrop("Fritz", "MidnightSun", 1f / 60f);
        AssertDrop("DrManFly", "ToxicFlask", 1f / 40f);
        AssertDrop("DrManFly", "DrManFlyMask", 1f / 50f);
        AssertDrop("Medusa", "MedusaHead", 1f / 25f);
        AssertDrop("Medusa", "PocketMirror", 1f / 20f);

        // Goblin Summoner NormalvsExpertOneFromOptions(2, 1, Bow/HexDoll/Knife): classic 1/2 * 1/3 each.
        AssertDrop("GoblinSummoner", "ShadowFlameBow", 1f / 6f);
        AssertDrop("GoblinSummoner", "ShadowFlameHexDoll", 1f / 6f);
        AssertDrop("GoblinSummoner", "ShadowFlameKnife", 1f / 6f);

        // Hardmode Mimic one-of-six pool + classic Flare Gun (easy mode Flare Gun remains an unsupported condition).
        foreach (string mimicDrop in new[]
                 {
                     "DualHook", "MagicDagger", "PhilosophersStone", "TitanGlove", "StarCloak", "CrossNecklace",
                 })
            AssertDrop("Mimic", mimicDrop, 1f / 6f, hardmodeOnly: true);

        // Classic / biome enemies.
        AssertDrop("BoneLee", "Tabi", 1f / 12f);
        AssertDrop("BoneLee", "BlackBelt", 1f / 12f);
        AssertDrop("TacticalSkeleton", "SWATHelmet", 1f / 12f);
        AssertDrop("CaveBat", "ChainKnife", 1f / 250f);
        AssertDrop("SnowFlinx", "SnowballLauncher", 1f / 25f);
        AssertDrop("FireImp", "ObsidianRose", 1f / 20f);
        AssertDrop("FireImp", "PlumbersHat", 1f / 250f);
        AssertDrop("Harpy", "GiantHarpyFeather", 1f / 150f);
        AssertDrop("Werewolf", "MoonCharm", 1f / 60f);
        AssertDrop("Drippler", "SharkToothNecklace", 1f / 150f);
        AssertDrop("BloodZombie", "SharkToothNecklace", 1f / 150f);
        AssertDrop("TheGroom", "TopHat", 1f);
        AssertDrop("TheBride", "TheBrideHat", 1f);
        AssertDrop("GraniteFlyer", "Granite", 1f, 5, 10);
        AssertDrop("GraniteGolem", "Granite", 1f, 5, 10);
        AssertDrop("RainbowSlime", "RainbowBrick", 1f, 30, 60);
        AssertDrop("GreekSkeleton", "Javelin", 0.5f, 40, 80);
        AssertDrop("GreekSkeleton", "Gladius", 1f / 20f);
        AssertDrop("GreekSkeleton", "GladiatorHelmet", 1f / 21f);
        AssertDrop("GreekSkeleton", "GladiatorBreastplate", 1f / 21f);
        AssertDrop("GreekSkeleton", "GladiatorLeggings", 1f / 21f);
        foreach (string worm in new[] { "DevourerHead", "DevourerBody", "DevourerTail" })
            AssertDrop(worm, "WormTooth", 1f, 3, 8);
        foreach (string worm in new[]
                 {
                     "GiantWormHead", "GiantWormBody", "GiantWormTail",
                     "DiggerHead", "DiggerBody", "DiggerTail",
                 })
            AssertDrop(worm, "WhoopieCushion", 1f / 50f);

        // Ice Mimic 4-way pool approximation plus Toy Sled / Extractinator.
        AssertDrop("IceMimic", "Extractinator", 1f / 20f);
        AssertDrop("IceMimic", "ToySled", 1f / 20f);
        AssertDrop("IceMimic", "Frostbrand", 0.25f);
        AssertDrop("IceMimic", "IceBow", 0.25f);
        AssertDrop("IceMimic", "FlowerofFrost", 0.25f);
        AssertDrop("IceMimic", "HeavySling", 0.25f);

        // Big Mimic (Jungle) drops: Angel Statue / Golden Shower / Water Gun at 1/3.
        AssertDrop("BigMimicJungle", "AngelStatue", 1f / 3f);
        AssertDrop("BigMimicJungle", "GoldenShower", 1f / 3f);
        AssertDrop("BigMimicJungle", "WaterGun", 1f / 3f);

        // Base properties from Item.cs for promoted items (all failures wrapped with item id).
        void Gear(string id, ItemCategory category, int maxStack = 1, int damage = 0,
            int crit = 0, int defense = 0, bool consumable = false)
        {
            AssertBool(ModLoader.Content.Items.ContainsKey(id)).OverrideFailureMessage($"missing item {id}").IsTrue();
            if (!ModLoader.Content.Items.TryGetValue(id, out var type)) return;
            AssertBool(type.Category == category).OverrideFailureMessage(
                $"{id} category {type.Category} != {category}").IsTrue();
            AssertInt(type.MaxStack).OverrideFailureMessage($"{id} maxStack").IsEqual(maxStack);
            AssertInt(type.Damage).OverrideFailureMessage($"{id} damage").IsEqual(damage);
            AssertInt(type.CritBonus).OverrideFailureMessage($"{id} crit").IsEqual(crit);
            AssertInt(type.Defense).OverrideFailureMessage($"{id} defense").IsEqual(defense);
            AssertBool(type.IsConsumable).OverrideFailureMessage($"{id} consumable").IsEqual(consumable);
        }

        Gear("Keybrand", ItemCategory.Weapon, damage: 105, crit: 16);
        Gear("MagnetSphere", ItemCategory.Weapon, damage: 48);
        Gear("FlowerofFrost", ItemCategory.Weapon, damage: 60);
        Gear("IceBow", ItemCategory.Weapon, damage: 39);
        Gear("Frostbrand", ItemCategory.Weapon, damage: 49);
        Gear("ShadowFlameBow", ItemCategory.Weapon, damage: 47, crit: 3);
        Gear("ShadowFlameHexDoll", ItemCategory.Weapon, damage: 32, crit: 3);
        Gear("ShadowFlameKnife", ItemCategory.Weapon, damage: 43, crit: 3);
        Gear("ToxicFlask", ItemCategory.Weapon, damage: 52);
        Gear("MedusaHead", ItemCategory.Weapon, damage: 40);
        Gear("ChainKnife", ItemCategory.Weapon, damage: 12);
        Gear("Gladius", ItemCategory.Weapon, damage: 15);
        Gear("GoldenShower", ItemCategory.Weapon, damage: 30);
        Gear("WaterGun", ItemCategory.Weapon, damage: 0);
        Gear("Javelin", ItemCategory.Weapon, maxStack: 999, damage: 17, consumable: true);
        foreach (string accessory in new[]
                 {
                     "Tabi", "BlackBelt", "PocketMirror", "MoonCharm", "ObsidianRose",
                     "SharkToothNecklace", "NeptunesShell", "PhilosophersStone", "StarCloak",
                     "CrossNecklace", "DualHook",
                 })
            Gear(accessory, ItemCategory.Accessory);
        foreach (string vanity in new[]
                 {
                     "DrManFlyMask", "ButcherMask", "SWATHelmet", "PlumbersHat", "TopHat", "TheBrideHat",
                 })
            Gear(vanity, ItemCategory.Vanity);
        Gear("GladiatorHelmet", ItemCategory.Armor, defense: 5);
        Gear("GladiatorBreastplate", ItemCategory.Armor, defense: 6);
        Gear("GladiatorLeggings", ItemCategory.Armor, defense: 5);
        Gear("SnowballLauncher", ItemCategory.Block, maxStack: 999);
        Gear("RainbowBrick", ItemCategory.Block, maxStack: 999);
        Gear("Granite", ItemCategory.Block, maxStack: 999);
        Gear("ToySled", ItemCategory.Material, maxStack: 1);
        Gear("WormTooth", ItemCategory.Material, maxStack: 999);
        Gear("SharkFin", ItemCategory.Material, maxStack: 999);
    }
}
