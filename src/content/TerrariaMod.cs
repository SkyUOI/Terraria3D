using Terraria3D.achievements;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;
using Terraria3D.modding;

namespace Terraria3D.content;

/// <summary>
/// The built-in "Terraria3D" mod. Always loaded first, always enabled,
/// always at priority -9999. Contains all vanilla content previously
/// stored in static Dictionary initializers.
///
/// This mod cannot be disabled, has no DLL (compiled into the game assembly),
/// and its manifest is created programmatically.
/// </summary>
public sealed class TerrariaMod : Mod
{
    public TerrariaMod()
    {
        Manifest = new ModManifest(
            Name: "Terraria3D",
            DisplayName: "Terraria 3D",
            Version: "0.1.0",
            Author: "Terraria3D Team",
            Description: "Built-in vanilla content.",
            LoadPriority: -9999
        );
        ModPath = "";
    }

    public override void Load()
    {
        RegisterItems();
        RegisterEntities();
        RegisterBuffs();
        RegisterAchievements();
        RegisterBlocks();
        RegisterLootTables();
    }

    public override void SetupContent()
    {
        RegisterBiomes();
        RegisterSpawnPools();
    }

    // ── Items ──────────────────────────────────────────────────────────

    private void RegisterItems()
    {
        // Materials
        AddItem("Gel", new ItemType(
            DisplayName: "Gel",
            Category: ItemCategory.Material,
            MaxStack: 999));

        // Blocks
        AddItem("Wood", new ItemType(
            DisplayName: "Wood",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("DirtBlock", new ItemType(
            DisplayName: "Dirt Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("StoneBlock", new ItemType(
            DisplayName: "Stone Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("Torch", new ItemType(
            DisplayName: "Torch",
            Category: ItemCategory.Block,
            MaxStack: 99,
            Tooltip: "Provides light when placed or held"));

        // Armor — Wood set
        AddItem("WoodHelmet", new ItemType(
            DisplayName: "Wood Helmet",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 1,
            Tooltip: "Part of the Wood armor set"));

        AddItem("WoodBreastplate", new ItemType(
            DisplayName: "Wood Breastplate",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 1,
            Tooltip: "Part of the Wood armor set"));

        AddItem("WoodGreaves", new ItemType(
            DisplayName: "Wood Greaves",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 0,
            Tooltip: "Part of the Wood armor set"));

        // Weapons
        AddItem("WoodenSword", new ItemType(
            DisplayName: "Wooden Sword",
            Category: ItemCategory.Weapon,
            MaxStack: 1,
            Damage: 12,
            Tooltip: "A simple wooden blade"));

        AddItem("CopperShortsword", new ItemType(
            DisplayName: "Copper Shortsword",
            Category: ItemCategory.Weapon,
            MaxStack: 1,
            Damage: 14,
            Tooltip: "A basic copper sword"));

        // Tools
        AddItem("CopperPickaxe", new ItemType(
            DisplayName: "Copper Pickaxe",
            Category: ItemCategory.Tool,
            MaxStack: 1,
            Damage: 5,
            Tooltip: "Can mine stone and basic ores"));

        AddItem("CopperAxe", new ItemType(
            DisplayName: "Copper Axe",
            Category: ItemCategory.Tool,
            MaxStack: 1,
            Damage: 7,
            Tooltip: "Can chop down trees"));

        // Accessories
        AddItem("HermesBoots", new ItemType(
            DisplayName: "Hermes Boots",
            Category: ItemCategory.Accessory,
            MaxStack: 1,
            SpeedBonus: 0.3f,
            Tooltip: "The wearer can run super fast"));

        AddItem("BandOfRegeneration", new ItemType(
            DisplayName: "Band of Regeneration",
            Category: ItemCategory.Accessory,
            MaxStack: 1,
            Tooltip: "Slowly regenerates life"));

        AddItem("CloudInABottle", new ItemType(
            DisplayName: "Cloud in a Bottle",
            Category: ItemCategory.Accessory,
            MaxStack: 1,
            Tooltip: "Allows the holder to double jump"));

        // Consumables
        AddItem("LesserHealingPotion", new ItemType(
            DisplayName: "Lesser Healing Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Restores 50 health",
            BuffOnUse: "PotionSickness",
            BuffDuration: 60f));

        AddItem("LesserManaPotion", new ItemType(
            DisplayName: "Lesser Mana Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Restores 50 mana",
            BuffOnUse: "PotionSickness",
            BuffDuration: 60f));

        // Ammo
        AddItem("WoodenArrow", new ItemType(
            DisplayName: "Wooden Arrow",
            Category: ItemCategory.Ammo,
            MaxStack: 999,
            Tooltip: "Basic ammunition for bows"));
    }

    // ── Entities ───────────────────────────────────────────────────────

    private void RegisterEntities()
    {
        AddEntity("GreenSlime", new EntityType(
            DisplayName: "Green Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 50,
            Defense: 2,
            MoveSpeed: 1.5f,
            KnockbackResistance: 0.3f,
            IsFlying: false,
            ContactDamage: 7,
            AggroRange: 12.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 5));

        AddEntity("BlueSlime", new EntityType(
            DisplayName: "Blue Slime",
            Category: EntityCategory.Enemy,
            BaseHealth: 75,
            Defense: 4,
            MoveSpeed: 1.7f,
            KnockbackResistance: 0.4f,
            IsFlying: false,
            ContactDamage: 10,
            AggroRange: 14.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        AddEntity("DemonEye", new EntityType(
            DisplayName: "Demon Eye",
            Category: EntityCategory.Enemy,
            BaseHealth: 60,
            Defense: 2,
            MoveSpeed: 3.0f,
            KnockbackResistance: 0.2f,
            IsFlying: true,
            ContactDamage: 8,
            AggroRange: 20.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));
    }

    // ── Buffs ──────────────────────────────────────────────────────────

    private void RegisterBuffs()
    {
        // Potion buffs
        AddBuff("Regeneration", new BuffData(
            Name: "Regeneration",
            Category: BuffCategory.Buff,
            DefaultDuration: 300f,
            Effects: new BuffEffect(HealthRegenPerSec: 2f)));

        AddBuff("Swiftness", new BuffData(
            Name: "Swiftness",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(SpeedMultiplier: 0.25f)));

        AddBuff("Ironskin", new BuffData(
            Name: "Ironskin",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(DefenseBonus: 8)));

        AddBuff("ManaRegeneration", new BuffData(
            Name: "Mana Regeneration",
            Category: BuffCategory.Buff,
            DefaultDuration: 120f,
            Effects: new BuffEffect(ManaRegenPerSec: 2f)));

        // Food buffs (same group, replace each other)
        AddBuff("WellFed1", new BuffData(
            Name: "Well Fed",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f,
            Effects: new BuffEffect(DefenseBonus: 2, SpeedMultiplier: 0.05f),
            Group: "WellFed"));

        AddBuff("WellFed2", new BuffData(
            Name: "Plenty Satisfied",
            Category: BuffCategory.Buff,
            DefaultDuration: 720f,
            Effects: new BuffEffect(DefenseBonus: 3, SpeedMultiplier: 0.075f),
            Group: "WellFed"));

        // Debuffs
        AddBuff("Poisoned", new BuffData(
            Name: "Poisoned",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Effects: new BuffEffect(DamagePerSec: 2f),
            Cancelable: false));

        AddBuff("OnFire", new BuffData(
            Name: "On Fire!",
            Category: BuffCategory.Debuff,
            DefaultDuration: 5f,
            Effects: new BuffEffect(DamagePerSec: 4f),
            Cancelable: false));

        AddBuff("BrokenArmor", new BuffData(
            Name: "Broken Armor",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Effects: new BuffEffect(DefenseBonus: -20),
            Cancelable: false));

        AddBuff("Slow", new BuffData(
            Name: "Slow",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Effects: new BuffEffect(SpeedMultiplier: -0.5f),
            Cancelable: false));

        AddBuff("PotionSickness", new BuffData(
            Name: "Potion Sickness",
            Category: BuffCategory.Debuff,
            DefaultDuration: 60f,
            Cancelable: false));
    }

    // ── Achievements ───────────────────────────────────────────────────

    private void RegisterAchievements()
    {
        AddAchievement("FIRST_KILL", new AchievementData(
            Name: "First Blood",
            Category: AchievementCategory.Slayer,
            Description: "Defeat your first enemy."));

        AddAchievement("TIMBER", new AchievementData(
            Name: "Timber!!",
            Category: AchievementCategory.Collector,
            Description: "Chop down your first tree."));

        AddAchievement("BENCHED", new AchievementData(
            Name: "Benched",
            Category: AchievementCategory.Collector,
            Description: "Craft your first work bench."));

        AddAchievement("YOU_CAN_DO_IT", new AchievementData(
            Name: "You Can Do It!",
            Category: AchievementCategory.Slayer,
            Description: "Survive your first full night."));

        AddAchievement("EYE_ON_YOU", new AchievementData(
            Name: "Eye on You",
            Category: AchievementCategory.Challenger,
            Description: "Defeat the Eye of Cthulhu."));

        AddAchievement("STILL_HUNGRY", new AchievementData(
            Name: "Still Hungry",
            Category: AchievementCategory.Challenger,
            Description: "Defeat the Wall of Flesh."));

        AddAchievement("CHAMPION_OF_TERRARIA", new AchievementData(
            Name: "Champion of Terraria",
            Category: AchievementCategory.Challenger,
            Description: "Defeat the Moon Lord."));
    }

    // ── Loot Tables ────────────────────────────────────────────────────

    private void RegisterLootTables()
    {
        AddLootTable("GreenSlime",
            [new LootEntry("Gel", 1.0f, 1, 3)]);

        AddLootTable("BlueSlime",
            [new LootEntry("Gel", 1.0f, 2, 5)]);

        AddLootTable("DemonEye",
            [new LootEntry("Gel", 0.5f, 1, 2)]);
    }

    // ── Blocks ────────────────────────────────────────────────────────

    private void RegisterBlocks()
    {
        AddBlock("Air", new BlockInfo("Air",
            Hardness: 0f, IsSolid: false, CanPlace: false));

        AddBlock("Dirt", new BlockInfo("Dirt",
            Hardness: 0.5f, BiomeAffiliation: "Forest"));

        AddBlock("Grass", new BlockInfo("Grass",
            Hardness: 0.6f, BiomeAffiliation: "Forest"));

        AddBlock("Stone", new BlockInfo("Stone",
            Hardness: 2.0f));

        AddBlock("Sand", new BlockInfo("Sand",
            Hardness: 0.3f, BiomeAffiliation: "Desert"));

        AddBlock("Sandstone", new BlockInfo("Sandstone",
            Hardness: 1.5f, BiomeAffiliation: "Desert"));

        AddBlock("Snow", new BlockInfo("Snow",
            Hardness: 0.2f, BiomeAffiliation: "Snow"));

        AddBlock("Ice", new BlockInfo("Ice",
            Hardness: 1.0f, BiomeAffiliation: "Snow"));

        AddBlock("Mud", new BlockInfo("Mud",
            Hardness: 0.5f, BiomeAffiliation: "Jungle"));
    }

    // ── Biomes ─────────────────────────────────────────────────────────

    private void RegisterBiomes()
    {
        AddBiome("Forest", new BiomeInfo(
            Name: "Forest",
            SurfaceBlock: "Grass",
            SubsurfaceBlock: "Dirt",
            UndergroundBlock: "Stone",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 0));

        AddBiome("Desert", new BiomeInfo(
            Name: "Desert",
            SurfaceBlock: "Sand",
            SubsurfaceBlock: "Sandstone",
            UndergroundBlock: "Sandstone",
            HeightMultiplier: 0.7f,
            BaseHeightOffset: -5f,
            TempThreshold: 0.35f,
            HumidThreshold: -0.1f,
            BlockThreshold: 100));

        AddBiome("Snow", new BiomeInfo(
            Name: "Snow",
            SurfaceBlock: "Snow",
            SubsurfaceBlock: "Ice",
            UndergroundBlock: "Ice",
            HeightMultiplier: 1.2f,
            BaseHeightOffset: 10f,
            TempThreshold: -0.35f,
            HumidThreshold: 0f,
            BlockThreshold: 150));

        AddBiome("Jungle", new BiomeInfo(
            Name: "Jungle",
            SurfaceBlock: "Mud",
            SubsurfaceBlock: "Mud",
            UndergroundBlock: "Mud",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 2f,
            TempThreshold: 0.1f,
            HumidThreshold: 0.3f,
            BlockThreshold: 80));
    }

    // ── Spawn Pools ────────────────────────────────────────────────────

    private void RegisterSpawnPools()
    {
        AddSpawnPool("ForestDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f)));

        AddSpawnPool("ForestNight", new SpawnPool(
            ("DemonEye", 0.4f),
            ("GreenSlime", 0.3f),
            ("BlueSlime", 0.3f)));

        AddSpawnPool("DesertDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f)));

        AddSpawnPool("DesertNight", new SpawnPool(
            ("DemonEye", 0.4f),
            ("GreenSlime", 0.3f),
            ("BlueSlime", 0.3f)));

        AddSpawnPool("SnowDay", new SpawnPool(
            ("BlueSlime", 0.5f),
            ("GreenSlime", 0.3f)));

        AddSpawnPool("SnowNight", new SpawnPool(
            ("DemonEye", 0.4f),
            ("BlueSlime", 0.4f)));

        AddSpawnPool("JungleDay", new SpawnPool(
            ("GreenSlime", 0.6f),
            ("BlueSlime", 0.2f)));

        AddSpawnPool("JungleNight", new SpawnPool(
            ("DemonEye", 0.3f),
            ("GreenSlime", 0.4f),
            ("BlueSlime", 0.3f)));

        // Default fallback
        AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
