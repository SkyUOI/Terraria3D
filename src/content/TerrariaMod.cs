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

        AddItem("SandBlock", new ItemType(
            DisplayName: "Sand Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("SnowBlock", new ItemType(
            DisplayName: "Snow Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("MudBlock", new ItemType(
            DisplayName: "Mud Block",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("CopperOre", new ItemType(
            DisplayName: "Copper Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("IronOre", new ItemType(
            DisplayName: "Iron Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("SilverOre", new ItemType(
            DisplayName: "Silver Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("GoldOre", new ItemType(
            DisplayName: "Gold Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("MythrilOre", new ItemType(
            DisplayName: "Mythril Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("OrichalcumOre", new ItemType(
            DisplayName: "Orichalcum Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("CobaltOre", new ItemType(
            DisplayName: "Cobalt Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("PalladiumOre", new ItemType(
            DisplayName: "Palladium Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("AdamantiteOre", new ItemType(
            DisplayName: "Adamantite Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        AddItem("TitaniumOre", new ItemType(
            DisplayName: "Titanium Ore",
            Category: ItemCategory.Block,
            MaxStack: 999));

        // Metal Bars & Crafting Stations
        AddItem("CopperBar", new ItemType(DisplayName: "Copper Bar", Category: ItemCategory.Material, MaxStack: 999));
        AddItem("IronBar", new ItemType(DisplayName: "Iron Bar", Category: ItemCategory.Material, MaxStack: 999));
        AddItem("SilverBar", new ItemType(DisplayName: "Silver Bar", Category: ItemCategory.Material, MaxStack: 999));
        AddItem("GoldBar", new ItemType(DisplayName: "Gold Bar", Category: ItemCategory.Material, MaxStack: 999));
        AddItem("WorkBench", new ItemType(DisplayName: "Work Bench", Category: ItemCategory.Block, MaxStack: 99));
        AddItem("Furnace", new ItemType(DisplayName: "Furnace", Category: ItemCategory.Block, MaxStack: 99));
        AddItem("IronAnvil", new ItemType(DisplayName: "Iron Anvil", Category: ItemCategory.Block, MaxStack: 99));
        AddItem("Chest", new ItemType(DisplayName: "Chest", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Stores up to 40 stacks of items"));
        AddItem("WoodenTable", new ItemType(DisplayName: "Wooden Table", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Flat surface for NPC housing"));
        AddItem("WoodenChair", new ItemType(DisplayName: "Wooden Chair", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Comfort item for NPC housing"));
        AddItem("WoodenDoor", new ItemType(DisplayName: "Wooden Door", Category: ItemCategory.Block, MaxStack: 99, Tooltip: "Entryway for NPC housing"));
        AddItem("WoodWall", new ItemType(DisplayName: "Wood Wall", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Background wall for houses"));
        AddItem("StoneWall", new ItemType(DisplayName: "Stone Wall", Category: ItemCategory.Block, MaxStack: 999, Tooltip: "Background wall for houses"));
        AddItem("WoodPlatform", new ItemType(DisplayName: "Wood Platform", Category: ItemCategory.Block, MaxStack: 999));

        // Magic Weapons & Sword-Beam Weapons
        AddItem("WandOfSparking", new ItemType(DisplayName: "Wand of Sparking", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14, Tooltip: "Uses 2 mana; shoots fiery sparks"));
        AddItem("AmethystStaff", new ItemType(DisplayName: "Amethyst Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17, Tooltip: "Uses 5 mana; shoots an amethyst bolt"));
        AddItem("DiamondStaff", new ItemType(DisplayName: "Diamond Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26, Tooltip: "Uses 8 mana; shoots a piercing diamond bolt"));
        AddItem("WaterBolt", new ItemType(DisplayName: "Water Bolt", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 22, Tooltip: "Uses 10 mana; casts a piercing bolt of water"));
        AddItem("Starfury", new ItemType(DisplayName: "Starfury", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25, Tooltip: "Forged with the fury of heaven"));
        AddItem("NightsEdge", new ItemType(DisplayName: "Night's Edge", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 42, Tooltip: "Forged from four dark blades"));
        AddItem("Excalibur", new ItemType(DisplayName: "Excalibur", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 72, Tooltip: "Hardmode blade of hallowed light"));
        AddItem("TerraBlade", new ItemType(DisplayName: "Terra Blade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 115, Tooltip: "Fires a piercing beam of pure terra energy"));
        AddItem("Meowmere", new ItemType(DisplayName: "Meowmere", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 200, Tooltip: "Endgame lunar blade dropped by the Moon Lord"));

        // Hellstone / Hardmode / Endgame Armor Sets
        AddItem("MoltenHelmet", new ItemType(DisplayName: "Molten Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8));
        AddItem("MoltenBreastplate", new ItemType(DisplayName: "Molten Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 9));
        AddItem("MoltenGreaves", new ItemType(DisplayName: "Molten Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8));
        AddItem("HallowedHelmet", new ItemType(DisplayName: "Hallowed Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 15));
        AddItem("HallowedPlateMail", new ItemType(DisplayName: "Hallowed Plate Mail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 15));
        AddItem("HallowedGreaves", new ItemType(DisplayName: "Hallowed Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11));
        AddItem("SolarFlareHelmet", new ItemType(DisplayName: "Solar Flare Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 24));
        AddItem("SolarFlareBreastplate", new ItemType(DisplayName: "Solar Flare Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 34));
        AddItem("SolarFlareLeggings", new ItemType(DisplayName: "Solar Flare Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 20));
        AddItem("VortexHelmet", new ItemType(DisplayName: "Vortex Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14));
        AddItem("VortexBreastplate", new ItemType(DisplayName: "Vortex Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 28));
        AddItem("VortexLeggings", new ItemType(DisplayName: "Vortex Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 20));
        AddItem("NebulaHelmet", new ItemType(DisplayName: "Nebula Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14));
        AddItem("NebulaBreastplate", new ItemType(DisplayName: "Nebula Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 18));
        AddItem("NebulaLeggings", new ItemType(DisplayName: "Nebula Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14));
        AddItem("StardustHelmet", new ItemType(DisplayName: "Stardust Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10));
        AddItem("StardustBreastplate", new ItemType(DisplayName: "Stardust Plate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 16));
        AddItem("StardustLeggings", new ItemType(DisplayName: "Stardust Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12));

        // Advanced Tools, Summoner Weapons, Special Equipment, Fishing & Wiring
        AddItem("MoltenPickaxe", new ItemType(DisplayName: "Molten Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 12, Tooltip: "100% pickaxe power"));
        AddItem("Picksaw", new ItemType(DisplayName: "Picksaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 34, Tooltip: "210% pickaxe power"));
        AddItem("WoodenHammer", new ItemType(DisplayName: "Wooden Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 2));
        AddItem("Pwnhammer", new ItemType(DisplayName: "Pwnhammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 26));
        AddItem("GrapplingHook", new ItemType(DisplayName: "Grappling Hook", Category: ItemCategory.Accessory, MaxStack: 1, Tooltip: "Press G to grapple to surfaces"));
        AddItem("SlimySaddle", new ItemType(DisplayName: "Slimy Saddle", Category: ItemCategory.Accessory, MaxStack: 1, Tooltip: "Press R to summon a bouncy Slime Mount"));
        AddItem("ShadowOrb", new ItemType(DisplayName: "Shadow Orb", Category: ItemCategory.Accessory, MaxStack: 1, Tooltip: "Summons a glowing light pet orb"));
        AddItem("SlimeStaff", new ItemType(DisplayName: "Slime Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10, Tooltip: "Summons a Baby Slime minion"));
        AddItem("ImpStaff", new ItemType(DisplayName: "Imp Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17, Tooltip: "Summons a flying Imp minion"));
        AddItem("OpticStaff", new ItemType(DisplayName: "Optic Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24, Tooltip: "Summons a Mini Twin minion"));
        AddItem("LeatherWhip", new ItemType(DisplayName: "Leather Whip", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14, Tooltip: "Tags enemies for +6 summon damage"));
        AddItem("WoodFishingPole", new ItemType(DisplayName: "Wood Fishing Pole", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Cast into water to catch fish & crates"));
        AddItem("Bass", new ItemType(DisplayName: "Bass", Category: ItemCategory.Material, MaxStack: 999));
        AddItem("WoodenCrate", new ItemType(DisplayName: "Wooden Crate", Category: ItemCategory.Consumable, MaxStack: 99, IsConsumable: true));
        AddItem("GoldenCrate", new ItemType(DisplayName: "Golden Crate", Category: ItemCategory.Consumable, MaxStack: 99, IsConsumable: true));
        AddItem("WormFood", new ItemType(DisplayName: "Worm Food", Category: ItemCategory.Consumable, MaxStack: 20, IsConsumable: true, Tooltip: "Summons the Eater of Worlds"));
        AddItem("Wire", new ItemType(DisplayName: "Wire", Category: ItemCategory.Block, MaxStack: 999));
        AddItem("Switch", new ItemType(DisplayName: "Switch", Category: ItemCategory.Block, MaxStack: 99));
        AddItem("DartTrap", new ItemType(DisplayName: "Dart Trap", Category: ItemCategory.Block, MaxStack: 99));
        AddItem("Teleporter", new ItemType(DisplayName: "Teleporter", Category: ItemCategory.Block, MaxStack: 99));
        AddItem("Obsidian", new ItemType(DisplayName: "Obsidian", Category: ItemCategory.Block, MaxStack: 999));
        AddItem("HoneyBlock", new ItemType(DisplayName: "Honey Block", Category: ItemCategory.Block, MaxStack: 999));
        AddItem("CrispyHoneyBlock", new ItemType(DisplayName: "Crispy Honey Block", Category: ItemCategory.Block, MaxStack: 999));
        AddItem("EmptyBucket", new ItemType(DisplayName: "Empty Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Use on water, lava or honey to fill"));
        AddItem("WaterBucket", new ItemType(DisplayName: "Water Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Pours flowing water"));
        AddItem("LavaBucket", new ItemType(DisplayName: "Lava Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Pours flowing lava"));
        AddItem("HoneyBucket", new ItemType(DisplayName: "Honey Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Pours flowing honey"));

        // Metal Armor Sets (Copper, Iron, Silver & Gold — exact vanilla defense stats)
        AddItem("CopperHelmet", new ItemType(DisplayName: "Copper Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        AddItem("CopperChainmail", new ItemType(DisplayName: "Copper Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        AddItem("CopperGreaves", new ItemType(DisplayName: "Copper Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        AddItem("IronHelmet", new ItemType(DisplayName: "Iron Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        AddItem("IronChainmail", new ItemType(DisplayName: "Iron Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        AddItem("IronGreaves", new ItemType(DisplayName: "Iron Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        AddItem("SilverHelmet", new ItemType(DisplayName: "Silver Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        AddItem("SilverChainmail", new ItemType(DisplayName: "Silver Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        AddItem("SilverGreaves", new ItemType(DisplayName: "Silver Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        AddItem("GoldHelmet", new ItemType(DisplayName: "Gold Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        AddItem("GoldChainmail", new ItemType(DisplayName: "Gold Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5));
        AddItem("GoldGreaves", new ItemType(DisplayName: "Gold Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));

        // Metal Weapons & Tools (exact vanilla damage progression)
        AddItem("CopperBroadsword", new ItemType(DisplayName: "Copper Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        AddItem("IronBroadsword", new ItemType(DisplayName: "Iron Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        AddItem("SilverBroadsword", new ItemType(DisplayName: "Silver Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        AddItem("GoldBroadsword", new ItemType(DisplayName: "Gold Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));
        AddItem("WoodenBow", new ItemType(DisplayName: "Wooden Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 4, Tooltip: "Uses arrows as ammo"));
        AddItem("CopperBow", new ItemType(DisplayName: "Copper Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6, Tooltip: "Uses arrows as ammo"));
        AddItem("IronBow", new ItemType(DisplayName: "Iron Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8, Tooltip: "Uses arrows as ammo"));
        AddItem("SilverBow", new ItemType(DisplayName: "Silver Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9, Tooltip: "Uses arrows as ammo"));
        AddItem("GoldBow", new ItemType(DisplayName: "Gold Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 11, Tooltip: "Uses arrows as ammo"));
        AddItem("IronPickaxe", new ItemType(DisplayName: "Iron Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 5));
        AddItem("SilverPickaxe", new ItemType(DisplayName: "Silver Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        AddItem("GoldPickaxe", new ItemType(DisplayName: "Gold Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));

        AddItem("Torch", new ItemType(
            DisplayName: "Torch",
            Category: ItemCategory.Block,
            MaxStack: 99,
            Tooltip: "Provides light when placed or held"));

        AddItem("SuspiciousLookingEye", new ItemType(
            DisplayName: "Suspicious Looking Eye",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons the Eye of Cthulhu"));

        AddItem("SlimeCrown", new ItemType(
            DisplayName: "Slime Crown",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons King Slime"));

        AddItem("ClothierVoodooDoll", new ItemType(
            DisplayName: "Clothier Voodoo Doll",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons Skeletron"));

        AddItem("GuideVoodooDoll", new ItemType(
            DisplayName: "Guide Voodoo Doll",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons the Wall of Flesh — defeating it unlocks Hardmode"));

        AddItem("CelestialSigil", new ItemType(
            DisplayName: "Celestial Sigil",
            Category: ItemCategory.Consumable,
            MaxStack: 20,
            IsConsumable: true,
            Tooltip: "Summons the Moon Lord, final boss of Terraria"));

        // Vanilla Currency Coins (routed automatically to the 4 Coin slots)
        AddItem("CopperCoin", new ItemType(DisplayName: "Copper Coin", Category: ItemCategory.Material, MaxStack: 100));
        AddItem("SilverCoin", new ItemType(DisplayName: "Silver Coin", Category: ItemCategory.Material, MaxStack: 100));
        AddItem("GoldCoin", new ItemType(DisplayName: "Gold Coin", Category: ItemCategory.Material, MaxStack: 100));
        AddItem("PlatinumCoin", new ItemType(DisplayName: "Platinum Coin", Category: ItemCategory.Material, MaxStack: 999));

        AddItem("LifeCrystal", new ItemType(
            DisplayName: "Life Crystal",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "Permanently increases maximum life by 20"));

        AddItem("ManaCrystal", new ItemType(
            DisplayName: "Mana Crystal",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "Permanently increases maximum mana by 20"));

        AddItem("MagicMirror", new ItemType(
            DisplayName: "Magic Mirror",
            Category: ItemCategory.Consumable,
            MaxStack: 1,
            IsConsumable: false,
            Tooltip: "Gaze in the mirror to return home"));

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

        AddItem("RegenerationPotion", new ItemType(
            DisplayName: "Regeneration Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Provides life regeneration",
            BuffOnUse: "Regeneration"));

        AddItem("SwiftnessPotion", new ItemType(
            DisplayName: "Swiftness Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Increases movement speed",
            BuffOnUse: "Swiftness"));

        AddItem("IronskinPotion", new ItemType(
            DisplayName: "Ironskin Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Increases defense",
            BuffOnUse: "Ironskin"));

        AddItem("ManaRegenerationPotion", new ItemType(
            DisplayName: "Mana Regeneration Potion",
            Category: ItemCategory.Consumable,
            MaxStack: 30,
            IsConsumable: true,
            Tooltip: "Increases mana regeneration",
            BuffOnUse: "ManaRegeneration"));

        // Ammo
        AddItem("WoodenArrow", new ItemType(
            DisplayName: "Wooden Arrow",
            Category: ItemCategory.Ammo,
            MaxStack: 999,
            Tooltip: "Basic ammunition for bows"));

        // Expanded town NPC goods (Demolitionist, Dryad, Dye Trader, Pylons)
        AddItem("Bomb", new ItemType(
            DisplayName: "Bomb",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "A small explosion that will destroy most tiles"));
        AddItem("Dynamite", new ItemType(
            DisplayName: "Dynamite",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "A large explosion that will destroy most tiles"));
        AddItem("PurificationPowder", new ItemType(
            DisplayName: "Purification Powder",
            Category: ItemCategory.Consumable,
            MaxStack: 99,
            IsConsumable: true,
            Tooltip: "Cleanses the evil"));
        AddItem("Daybloom", new ItemType(
            DisplayName: "Daybloom",
            Category: ItemCategory.Material,
            MaxStack: 999));
        string[] dyeIds =
        [
            "RedDye", "OrangeDye", "YellowDye", "LimeDye", "GreenDye", "TealDye",
            "CyanDye", "SkyBlueDye", "BlueDye", "PurpleDye", "VioletDye", "PinkDye",
        ];
        foreach (string dyeId in dyeIds)
        {
            AddItem(dyeId, new ItemType(
                DisplayName: dyeId,
                Category: ItemCategory.Consumable,
                MaxStack: 99,
                IsConsumable: true,
                Tooltip: "Applies a dye tint to equipped armor"));
        }
        foreach (string pylonType in PylonTypes.All)
        {
            string pylonId = PylonTypes.ItemIdFor(pylonType);
            AddItem(pylonId, new ItemType(
                DisplayName: pylonId,
                Category: ItemCategory.Block,
                MaxStack: 99,
                Tooltip: "Teleport to another pylon when 2 villagers are nearby"));
        }

        // COM-01 boss summon items, drops, treasure bags, relics and master pets.
        foreach (string summonId in new[]
        {
            "BloodySpine", "Abeemination", "MechanicalEye", "MechanicalWorm", "MechanicalSkull",
            "PlanterasBulb", "LihzahrdPowerCell",
        })
        {
            AddItem(summonId, new ItemType(summonId, ItemCategory.Consumable, 20, IsConsumable: true));
        }
        foreach (string materialId in new[]
        {
            "CrimtaneOre", "DemoniteOre", "ShadowScale", "TissueSample", "HallowedBar",
            "SoulofFright", "SoulofMight", "SoulofSight", "BeeWax", "TempleKey", "RocketI",
            "StyngerBolt", "BeetleHusk", "MechanicalWheelPiece", "MechanicalWagonPiece",
            "MechanicalBatteryPiece", "UnholyArrow", "Solidifier", "FallenStar",
            "BrainMask", "BeeMask", "TwinMask", "DestroyerMask", "SkeletronPrimeMask", "PlanteraMask",
            "GolemMask", "BossMaskCultist", "EyeMask", "EaterMask", "SkeletronMask", "FleshMask",
            "KingSlimeMask", "BossMaskMoonlord",
            "KingSlimeTrophy", "EyeofCthulhuTrophy", "EaterofWorldsTrophy", "BrainofCthulhuTrophy",
            "QueenBeeTrophy", "SkeletronTrophy", "WallofFleshTrophy", "DestroyerTrophy",
            "RetinazerTrophy", "SpazmatismTrophy", "SkeletronPrimeTrophy", "PlanteraTrophy",
            "GolemTrophy", "AncientCultistTrophy", "MoonLordTrophy",
            "Lens", "RottenChunk", "Vertebrae", "VileMushroom", "ViciousMushroom", "VilePowder",
            "ViciousPowder", "Stinger", "Hive", "Bottle", "Glass", "Ruby",
            "GoldCrown", "PlatinumCrown", "SoulofLight", "SoulofNight", "Bone",
            "CorruptSeeds", "CrimsonSeeds", "FragmentVortex", "FragmentNebula", "FragmentSolar",
            "FragmentStardust", "CobaltBar", "PalladiumBar", "MythrilBar", "OrichalcumBar",
            "AdamantiteBar", "TitaniumBar", "LunarOre", "LunarBar",
        })
        {
            var category = materialId == "UnholyArrow" ? ItemCategory.Ammo : ItemCategory.Material;
            AddItem(materialId, new ItemType(materialId, category, materialId == "UnholyArrow" ? 999 : 999));
        }
        foreach (string armorId in new[] { "BeeHat", "BeeShirt", "BeePants" })
            AddItem(armorId, new ItemType(armorId, ItemCategory.Armor, 1, Defense: 0));
        foreach (string accessoryId in new[]
        {
            "WormScarf", "BrainOfConfusion", "HiveBackpack", "BoneGlove", "DemonHeart", "SporeSac",
            "ShinyStone", "HoneyComb", "HoneyedGoggles", "QueenOfBees", "SunStone", "EyeoftheGolem",
            "ThornHook", "Seedling", "EatersBone", "Binoculars", "SkeletronHand", "BookofSkulls",
            "SlimeHook", "SorcererEmblem", "WarriorEmblem", "RangerEmblem", "SummonerEmblem",
            "GravityGlobe", "SuspiciousLookingTentacle", "LongRainbowTrailWings", "MeowmereMinecart",
        })
        {
            AddItem(accessoryId, new ItemType(accessoryId, ItemCategory.Accessory, 1));
        }
        AddItem("Nectar", new ItemType("Nectar", ItemCategory.Consumable, 30, IsConsumable: true, HealthBonus: 0));
        AddItem("BottledHoney", new ItemType("Bottled Honey", ItemCategory.Consumable, 30, IsConsumable: true, HealthBonus: 20, Tooltip: "Restores 20 life"));
        AddItem("LunarCraftingStation", new ItemType("Lunar Crafting Station", ItemCategory.Block, 99));
        AddItem("MythrilAnvil", new ItemType("Mythril Anvil", ItemCategory.Block, 99));
        AddItem("OrichalcumAnvil", new ItemType("Orichalcum Anvil", ItemCategory.Block, 99));
        AddItem("AdamantiteForge", new ItemType("Adamantite Forge", ItemCategory.Block, 99));
        AddItem("TitaniumForge", new ItemType("Titanium Forge", ItemCategory.Block, 99));
        foreach (var (pickId, pickDamage) in new[]
        {
            ("CobaltPickaxe", 10), ("PalladiumPickaxe", 12), ("MythrilPickaxe", 15),
            ("OrichalcumPickaxe", 17), ("AdamantitePickaxe", 20), ("TitaniumPickaxe", 27),
        })
            AddItem(pickId, new ItemType(pickId, ItemCategory.Tool, 1, Damage: pickDamage));
        AddItem("Beeenade", new ItemType("Beenade", ItemCategory.Consumable, 999, IsConsumable: true));
        foreach (var (weaponId, damage) in new[]
        {
            ("BeeGun", 21), ("BeeKeeper", 26), ("BeesKnees", 23), ("BoneRattle", 11),
            ("HiveWand", 15), ("PygmyStaff", 27), ("GrenadeLauncher", 50), ("VenusMagnum", 38),
            ("NettleBurst", 35), ("LeafBlower", 31), ("FlowerPow", 65), ("WaspGun", 31),
            ("Seedler", 50), ("FlowerWhip", 15), ("Stynger", 45), ("PossessedHatchet", 80),
            ("HeatRay", 36), ("StaffofEarth", 45), ("GolemFist", 76), ("TheAxe", 80), ("SlimeGun", 23),
            ("BreakerBlade", 70), ("ClockworkAssaultRifle", 17), ("LaserRifle", 29), ("FireWhip", 36),
            ("Terrarian", 190), ("StarWrath", 170), ("SDMG", 85), ("Celeb2", 50),
            ("LastPrism", 100), ("LunarFlareBook", 100), ("RainbowCrystalStaff", 130),
            ("MoonlordTurretStaff", 100), ("MoonLordWhip", 110), ("PortalGun", 0),
        })
        {
            bool tool = weaponId == "TheAxe";
            AddItem(weaponId, new ItemType(weaponId, tool ? ItemCategory.Tool : ItemCategory.Weapon,
                tool ? 1 : (weaponId == "Seedler" || weaponId == "FlowerWhip" ? 1 : 1), Damage: damage));
        }
        foreach (string bagId in new[]
        {
            "KingSlimeBossBag", "EyeOfCthulhuBossBag", "EaterOfWorldsBossBag", "BrainOfCthulhuBossBag",
            "QueenBeeBossBag", "SkeletronBossBag", "WallOfFleshBossBag", "DestroyerBossBag",
            "TwinsBossBag", "SkeletronPrimeBossBag", "PlanteraBossBag", "GolemBossBag",
            "CultistBossBag", "MoonLordBossBag",
        })
        {
            AddItem(bagId, new ItemType(bagId, ItemCategory.Consumable, 20, IsConsumable: true));
        }
        foreach (string relicOrPet in new[]
        {
            "KingSlimeMasterTrophy", "EyeofCthulhuMasterTrophy", "EaterofWorldsMasterTrophy",
            "BrainofCthulhuMasterTrophy", "QueenBeeMasterTrophy", "SkeletronMasterTrophy",
            "WallofFleshMasterTrophy", "TwinsMasterTrophy", "DestroyerMasterTrophy",
            "SkeletronPrimeMasterTrophy", "PlanteraMasterTrophy", "GolemMasterTrophy",
            "LunaticCultistMasterTrophy", "MoonLordMasterTrophy",
            "KingSlimePetItem", "EyeOfCthulhuPetItem", "EaterOfWorldsPetItem", "BrainOfCthulhuPetItem",
            "QueenBeePetItem", "SkeletronPetItem", "WallOfFleshGoatMountItem", "TwinsPetItem",
            "DestroyerPetItem", "SkeletronPrimePetItem", "PlanteraPetItem", "GolemPetItem",
            "LunaticCultistPetItem", "MoonLordPetItem",
        })
        {
            AddItem(relicOrPet, new ItemType(relicOrPet, ItemCategory.Material, 1));
        }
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

        AddEntity("EaterOfSouls", new EntityType(
            DisplayName: "Eater of Souls",
            Category: EntityCategory.Enemy,
            BaseHealth: 40,
            Defense: 8,
            MoveSpeed: 3.4f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 22,
            AggroRange: 22.0f,
            SpawnBiomes: ["Corruption"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        AddEntity("Crimera", new EntityType(
            DisplayName: "Crimera",
            Category: EntityCategory.Enemy,
            BaseHealth: 40,
            Defense: 8,
            MoveSpeed: 3.4f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 22,
            AggroRange: 22.0f,
            SpawnBiomes: ["Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        AddEntity("SolarSolenian", new EntityType(
            DisplayName: "Solar Solenian",
            Category: EntityCategory.Enemy,
            BaseHealth: 800,
            Defense: 30,
            MoveSpeed: 4.8f,
            KnockbackResistance: 0.4f,
            IsFlying: true,
            ContactDamage: 90,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        AddEntity("VortexRifleman", new EntityType(
            DisplayName: "Vortex Rifleman",
            Category: EntityCategory.Enemy,
            BaseHealth: 800,
            Defense: 40,
            MoveSpeed: 4.5f,
            KnockbackResistance: 0.4f,
            IsFlying: true,
            ContactDamage: 100,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        AddEntity("NebulaBrain", new EntityType(
            DisplayName: "Nebula Brain",
            Category: EntityCategory.Enemy,
            BaseHealth: 1300,
            Defense: 20,
            MoveSpeed: 3.8f,
            KnockbackResistance: 0.5f,
            IsFlying: true,
            ContactDamage: 75,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        AddEntity("StardustCellBig", new EntityType(
            DisplayName: "Stardust Cell",
            Category: EntityCategory.Enemy,
            BaseHealth: 300,
            Defense: 50,
            MoveSpeed: 5.5f,
            KnockbackResistance: 0.3f,
            IsFlying: true,
            ContactDamage: 120,
            AggroRange: 45.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 4));

        AddEntity("Wraith", new EntityType(
            DisplayName: "Wraith",
            Category: EntityCategory.Enemy,
            BaseHealth: 160,
            Defense: 16,
            MoveSpeed: 4.5f,
            KnockbackResistance: 0.7f,
            IsFlying: true,
            ContactDamage: 65,
            AggroRange: 30.0f,
            SpawnBiomes: [],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 8400,
            MaxSpawnCount: 2));

        AddEntity("Zombie", new EntityType(
            DisplayName: "Zombie",
            Category: EntityCategory.Enemy,
            BaseHealth: 45,
            Defense: 6,
            MoveSpeed: 2.2f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 14,
            AggroRange: 18.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        AddEntity("Guide", new EntityType(
            DisplayName: "Guide",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("Merchant", new EntityType(
            DisplayName: "Merchant",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("Nurse", new EntityType(
            DisplayName: "Nurse",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("ArmsDealer", new EntityType(
            DisplayName: "Arms Dealer",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("Dryad", new EntityType(
            DisplayName: "Dryad",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("Demolitionist", new EntityType(
            DisplayName: "Demolitionist",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("DyeTrader", new EntityType(
            DisplayName: "Dye Trader",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("GoblinPeon", new EntityType(
            DisplayName: "Goblin Peon",
            Category: EntityCategory.Enemy,
            BaseHealth: 40,
            Defense: 4,
            MoveSpeed: 2.6f,
            KnockbackResistance: 0.35f,
            IsFlying: false,
            ContactDamage: 12,
            AggroRange: 26.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        AddEntity("GoblinThief", new EntityType(
            DisplayName: "Goblin Thief",
            Category: EntityCategory.Enemy,
            BaseHealth: 30,
            Defense: 2,
            MoveSpeed: 3.2f,
            KnockbackResistance: 0.3f,
            IsFlying: false,
            ContactDamage: 10,
            AggroRange: 26.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 4));

        AddEntity("GoblinWarrior", new EntityType(
            DisplayName: "Goblin Warrior",
            Category: EntityCategory.Enemy,
            BaseHealth: 70,
            Defense: 8,
            MoveSpeed: 2.4f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 18,
            AggroRange: 28.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        AddEntity("GoblinArcher", new EntityType(
            DisplayName: "Goblin Archer",
            Category: EntityCategory.Enemy,
            BaseHealth: 50,
            Defense: 4,
            MoveSpeed: 2.2f,
            KnockbackResistance: 0.35f,
            IsFlying: false,
            ContactDamage: 12,
            AggroRange: 30.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 3));

        AddEntity("GoblinTinkerer", new EntityType(
            DisplayName: "Goblin Tinkerer",
            Category: EntityCategory.Npc,
            BaseHealth: 250,
            Defense: 15,
            MoveSpeed: 2.0f,
            KnockbackResistance: 0.5f,
            IsFlying: false,
            ContactDamage: 0,
            AggroRange: 0f,
            SpawnBiomes: ["Forest"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("EyeOfCthulhu", new EntityType(
            DisplayName: "Eye of Cthulhu",
            Category: EntityCategory.Boss,
            BaseHealth: 2800,
            Defense: 12,
            MoveSpeed: 5.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 15,
            AggroRange: 64.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("KingSlime", new EntityType(
            DisplayName: "King Slime",
            Category: EntityCategory.Boss,
            BaseHealth: 2000,
            Defense: 10,
            MoveSpeed: 4.0f,
            KnockbackResistance: 1.0f,
            IsFlying: false,
            ContactDamage: 40,
            AggroRange: 56.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("Skeletron", new EntityType(
            DisplayName: "Skeletron",
            Category: EntityCategory.Boss,
            BaseHealth: 4400,
            Defense: 10,
            MoveSpeed: 6.2f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 32,
            AggroRange: 72.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 200,
            MaxSpawnCount: 1));

        AddEntity("WallOfFlesh", new EntityType(
            DisplayName: "Wall of Flesh",
            Category: EntityCategory.Boss,
            BaseHealth: 8000,
            Defense: 12,
            MoveSpeed: 4.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 50,
            AggroRange: 96.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        AddEntity("MoonLord", new EntityType(
            DisplayName: "Moon Lord",
            Category: EntityCategory.Boss,
            BaseHealth: 25000,
            Defense: 30,
            MoveSpeed: 6.8f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 80,
            AggroRange: 120.0f,
            SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 1));

        AddEntity("EaterOfWorlds", new EntityType(
            DisplayName: "Eater of Worlds",
            Category: EntityCategory.Boss,
            BaseHealth: 1800,
            Defense: 4,
            MoveSpeed: 6.5f,
            KnockbackResistance: 1.0f,
            IsFlying: true,
            ContactDamage: 22,
            AggroRange: 80.0f,
            SpawnBiomes: ["Forest", "Corruption", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 300,
            MaxSpawnCount: 1));

        foreach (var def in new[]
        {
            ("BrainOfCthulhu", "Brain of Cthulhu", 1250, 14, 30, 4.8f, true, 2.35f, 80f),
            ("QueenBee", "Queen Bee", 3400, 8, 30, 5.2f, true, 2.15f, 80f),
            ("Retinazer", "Retinazer", 20000, 10, 45, 5.3f, true, 1.9f, 90f),
            ("Spazmatism", "Spazmatism", 23000, 10, 50, 5.5f, true, 1.9f, 90f),
            ("TheDestroyer", "The Destroyer", 80000, 0, 70, 7.5f, true, 1.9f, 120f),
            ("SkeletronPrime", "Skeletron Prime", 28000, 24, 47, 5.6f, true, 2.0f, 100f),
            ("Plantera", "Plantera", 30000, 14, 50, 5.0f, true, 2.2f, 100f),
            ("Golem", "Golem", 15000, 26, 72, 3.6f, false, 2.6f, 100f),
            ("LunaticCultist", "Lunatic Cultist", 32000, 42, 50, 5.0f, true, 1.5f, 110f),
        })
        {
            AddEntity(def.Item1, new EntityType(
                DisplayName: def.Item2,
                Category: EntityCategory.Boss,
                BaseHealth: def.Item3,
                Defense: def.Item4,
                MoveSpeed: def.Item6,
                KnockbackResistance: 1.0f,
                IsFlying: def.Item7,
                ContactDamage: def.Item5,
                AggroRange: def.Item9,
                SpawnBiomes: ["Forest", "Desert", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"],
                MinSpawnDepth: 0,
                MaxSpawnDepth: 400,
                MaxSpawnCount: 1));
        }
        AddEntity("Creeper", new EntityType(
            DisplayName: "Creeper",
            Category: EntityCategory.Enemy,
            BaseHealth: 100,
            Defense: 10,
            MoveSpeed: 3.5f,
            KnockbackResistance: 0.8f,
            IsFlying: true,
            ContactDamage: 20,
            AggroRange: 80f,
            SpawnBiomes: ["Forest", "Crimson"],
            MinSpawnDepth: 0,
            MaxSpawnDepth: 400,
            MaxSpawnCount: 99));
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
            [new LootEntry("Gel", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 5, 18)]);

        AddLootTable("BlueSlime",
            [new LootEntry("Gel", 1.0f, 2, 5), new LootEntry("CopperCoin", 1.0f, 12, 30)]);

        AddLootTable("DemonEye",
            [new LootEntry("Gel", 0.5f, 1, 2), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("Lens", 0.3333f, 1, 1)]);

        AddLootTable("EaterOfSouls",
            [new LootEntry("RottenChunk", 0.3333f, 1, 1), new LootEntry("VileMushroom", 0.3333f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 5, 15)]);
        AddLootTable("Crimera",
            [new LootEntry("Vertebrae", 0.3333f, 1, 1), new LootEntry("ViciousMushroom", 0.3333f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 5, 15)]);

        AddLootTable("Zombie",
            [new LootEntry("SilverCoin", 0.7f, 1, 2), new LootEntry("CopperCoin", 1.0f, 20, 60)]);

        AddLootTable("GoblinPeon",
            [new LootEntry("CopperCoin", 1.0f, 15, 40), new LootEntry("SilverCoin", 0.4f, 1, 1)]);
        AddLootTable("GoblinThief",
            [new LootEntry("CopperCoin", 1.0f, 10, 35), new LootEntry("SilverCoin", 0.35f, 1, 1)]);
        AddLootTable("GoblinWarrior",
            [new LootEntry("SilverCoin", 0.9f, 1, 2), new LootEntry("IronOre", 0.5f, 1, 2)]);
        AddLootTable("GoblinArcher",
            [new LootEntry("CopperCoin", 1.0f, 20, 45), new LootEntry("WoodenArrow", 0.6f, 5, 12)]);

        AddLootTable("EyeOfCthulhu",
            [new LootEntry("GoldCoin", 1.0f, 3, 5), new LootEntry("LesserHealingPotion", 1.0f, 5, 10),
             new LootEntry("WoodenArrow", 1.0f, 20, 40), new LootEntry("EyeMask", 0.142857f, 1, 1),
             new LootEntry("Binoculars", 0.025f, 1, 1), new LootEntry("UnholyArrow", 1.0f, 20, 50),
             new LootEntry("DemoniteOre", 1.0f, 30, 90, "Corruption"), new LootEntry("CrimtaneOre", 1.0f, 30, 90, "Crimson"),
             new LootEntry("CorruptSeeds", 1.0f, 1, 3, "Corruption"), new LootEntry("CrimsonSeeds", 1.0f, 1, 3, "Crimson"),
             new LootEntry("EyeofCthulhuTrophy", 0.1f, 1, 1)]);

        AddLootTable("KingSlime",
            [new LootEntry("GoldCoin", 1.0f, 1, 3), new LootEntry("Gel", 1.0f, 25, 45),
             new LootEntry("LesserHealingPotion", 1.0f, 5, 10),
             new LootEntry("SlimySaddle", 0.25f, 1, 1), new LootEntry("KingSlimeMask", 0.142857f, 1, 1),
             new LootEntry("SlimeHook", 0.3333f, 1, 1), new LootEntry("SlimeGun", 0.3333f, 1, 1),
             new LootEntry("SlimeStaff", 0.0333f, 1, 1), new LootEntry("Solidifier", 1.0f, 1, 1),
             new LootEntry("KingSlimeTrophy", 0.1f, 1, 1)]);

        AddLootTable("EaterOfWorlds",
            [new LootEntry("GoldCoin", 1.0f, 3, 6), new LootEntry("LesserHealingPotion", 1.0f, 5, 10),
             new LootEntry("Obsidian", 1.0f, 8, 16), new LootEntry("DemoniteOre", 1.0f, 20, 60),
             new LootEntry("ShadowScale", 1.0f, 5, 12), new LootEntry("EatersBone", 0.05f, 1, 1),
             new LootEntry("EaterMask", 0.142857f, 1, 1), new LootEntry("EaterofWorldsTrophy", 0.1f, 1, 1)]);

        AddLootTable("Skeletron",
            [new LootEntry("GoldCoin", 1.0f, 5, 8), new LootEntry("LesserHealingPotion", 1.0f, 5, 15),
             new LootEntry("SkeletronMask", 0.142857f, 1, 1), new LootEntry("SkeletronHand", 0.142857f, 1, 1),
             new LootEntry("BookofSkulls", 0.142857f, 1, 1), new LootEntry("SkeletronTrophy", 0.1f, 1, 1)]);

        AddLootTable("WallOfFlesh",
            [new LootEntry("GoldCoin", 1.0f, 8, 12), new LootEntry("LesserHealingPotion", 1.0f, 8, 15),
             new LootEntry("Pwnhammer", 1.0f, 1, 1), new LootEntry("FleshMask", 0.142857f, 1, 1),
             new LootEntry("WallofFleshTrophy", 0.1f, 1, 1),
             new LootEntry("WarriorEmblem", 0.25f, 1, 1), new LootEntry("RangerEmblem", 0.25f, 1, 1),
             new LootEntry("SorcererEmblem", 0.25f, 1, 1), new LootEntry("SummonerEmblem", 0.25f, 1, 1),
             new LootEntry("BreakerBlade", 0.25f, 1, 1), new LootEntry("ClockworkAssaultRifle", 0.25f, 1, 1),
             new LootEntry("LaserRifle", 0.25f, 1, 1), new LootEntry("FireWhip", 0.25f, 1, 1),
             new LootEntry("SoulofLight", 1.0f, 10, 15), new LootEntry("SoulofNight", 1.0f, 10, 15)]);

        AddLootTable("BrainOfCthulhu",
            [new LootEntry("CrimtaneOre", 1.0f, 40, 90), new LootEntry("TissueSample", 1.0f, 1, 3),
             new LootEntry("BrainMask", 0.07f, 1, 1), new LootEntry("BoneRattle", 0.20f, 1, 1),
             new LootEntry("BrainofCthulhuTrophy", 0.1f, 1, 1)]);
        AddLootTable("QueenBee",
            [new LootEntry("BeeGun", 0.34f, 1, 1), new LootEntry("BeeKeeper", 0.33f, 1, 1), new LootEntry("BeesKnees", 0.33f, 1, 1),
             new LootEntry("HoneyComb", 0.33f, 1, 1), new LootEntry("Nectar", 0.067f, 1, 1),
             new LootEntry("HoneyedGoggles", 0.05f, 1, 1), new LootEntry("QueenOfBees", 0.067f, 1, 1),
             new LootEntry("HiveWand", 0.33f, 1, 1), new LootEntry("BeeWax", 1.0f, 17, 30),
             new LootEntry("BeeMask", 0.07f, 1, 1), new LootEntry("Beeenade", 0.25f, 10, 30),
             new LootEntry("QueenBeeTrophy", 0.1f, 1, 1)]);
        AddLootTable("Retinazer",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofSight", 1.0f, 25, 40),
             new LootEntry("TwinMask", 0.07f, 1, 1), new LootEntry("RetinazerTrophy", 0.1f, 1, 1)]);
        AddLootTable("Spazmatism",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofSight", 1.0f, 25, 40),
             new LootEntry("TwinMask", 0.07f, 1, 1), new LootEntry("SpazmatismTrophy", 0.1f, 1, 1)]);
        AddLootTable("TheDestroyer",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofMight", 1.0f, 25, 40),
             new LootEntry("DestroyerMask", 0.07f, 1, 1), new LootEntry("DestroyerTrophy", 0.1f, 1, 1)]);
        AddLootTable("SkeletronPrime",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofFright", 1.0f, 25, 40),
             new LootEntry("SkeletronPrimeMask", 0.07f, 1, 1), new LootEntry("SkeletronPrimeTrophy", 0.1f, 1, 1)]);
        AddLootTable("Plantera",
            [new LootEntry("TempleKey", 1.0f, 1, 1), new LootEntry("Seedling", 0.067f, 1, 1),
             new LootEntry("TheAxe", 0.05f, 1, 1), new LootEntry("PygmyStaff", 0.25f, 1, 1),
             new LootEntry("ThornHook", 0.10f, 1, 1), new LootEntry("Seedler", 0.15f, 1, 1),
             new LootEntry("FlowerPow", 0.125f, 1, 1), new LootEntry("PlanteraMask", 0.07f, 1, 1),
             new LootEntry("PlanteraTrophy", 0.1f, 1, 1)]);
        AddLootTable("Golem",
            [new LootEntry("Picksaw", 0.25f, 1, 1), new LootEntry("Stynger", 0.125f, 1, 1),
             new LootEntry("PossessedHatchet", 0.125f, 1, 1), new LootEntry("SunStone", 0.125f, 1, 1),
             new LootEntry("EyeoftheGolem", 0.125f, 1, 1), new LootEntry("HeatRay", 0.125f, 1, 1),
             new LootEntry("StaffofEarth", 0.125f, 1, 1), new LootEntry("GolemFist", 0.125f, 1, 1),
             new LootEntry("BeetleHusk", 1.0f, 4, 8), new LootEntry("GolemMask", 0.07f, 1, 1),
             new LootEntry("GolemTrophy", 0.1f, 1, 1)]);
        AddLootTable("LunaticCultist",
            [new LootEntry("LunarCraftingStation", 1.0f, 1, 1), new LootEntry("BossMaskCultist", 0.07f, 1, 1),
             new LootEntry("AncientCultistTrophy", 0.1f, 1, 1)]);
    }

    // ── Blocks ────────────────────────────────────────────────────────

    private void RegisterBlocks()
    {
        AddBlock("Trunk", new BlockInfo("Trunk", Hardness: 1.2f, CanPlace: false));
        AddBlock("Leaves", new BlockInfo("Leaves", Hardness: 0.1f, CanPlace: false));
        AddBlock("Wood", new BlockInfo("Wood", Hardness: 1f));
        foreach (string ore in new[] { "CopperOre", "IronOre", "SilverOre", "GoldOre" })
            AddBlock(ore, new BlockInfo(ore, Hardness: 2.5f));
        AddBlock("MythrilOre", new BlockInfo("MythrilOre", Hardness: 3.0f));
        AddBlock("OrichalcumOre", new BlockInfo("OrichalcumOre", Hardness: 3.0f));
        AddBlock("CobaltOre", new BlockInfo("CobaltOre", Hardness: 3.0f));
        AddBlock("PalladiumOre", new BlockInfo("PalladiumOre", Hardness: 3.0f));
        AddBlock("AdamantiteOre", new BlockInfo("AdamantiteOre", Hardness: 3.5f));
        AddBlock("TitaniumOre", new BlockInfo("TitaniumOre", Hardness: 3.5f));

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

        AddBlock("Obsidian", new BlockInfo("Obsidian",
            Hardness: 4.0f));
        AddBlock("HoneyBlock", new BlockInfo("HoneyBlock", Hardness: 1.5f));
        AddBlock("CrispyHoneyBlock", new BlockInfo("CrispyHoneyBlock", Hardness: 2.0f));
        AddBlock("Ebonstone", new BlockInfo("Ebonstone", Hardness: 2.5f, BiomeAffiliation: "Corruption"));
        AddBlock("Crimstone", new BlockInfo("Crimstone", Hardness: 2.5f, BiomeAffiliation: "Crimson"));
        AddBlock("FleshBlock", new BlockInfo("FleshBlock", Hardness: 2.0f, BiomeAffiliation: "Crimson"));
        AddBlock("BlueDungeonBrick", new BlockInfo("BlueDungeonBrick", Hardness: 4.0f));
        AddBlock("PinkDungeonBrick", new BlockInfo("PinkDungeonBrick", Hardness: 4.0f));
        AddBlock("GreenDungeonBrick", new BlockInfo("GreenDungeonBrick", Hardness: 4.0f));
        AddBlock("LihzahrdBrick", new BlockInfo("LihzahrdBrick", Hardness: 5.0f));
        AddBlock("WoodPlatform", new BlockInfo("WoodPlatform", Hardness: 0.4f, IsSolid: false));
        AddBlock("TallGrass", new BlockInfo("TallGrass", Hardness: 0f, IsSolid: false, CanPlace: false));
        AddBlock("YellowMarigold", new BlockInfo("YellowMarigold", Hardness: 0f, IsSolid: false, CanPlace: false));
        AddBlock("SkyBlueFlower", new BlockInfo("SkyBlueFlower", Hardness: 0f, IsSolid: false, CanPlace: false));
        AddBlock("Pearlstone", new BlockInfo("Pearlstone", Hardness: 2.0f, BiomeAffiliation: "Hallow"));
        AddBlock("Pearlsand", new BlockInfo("Pearlsand", Hardness: 0.3f, BiomeAffiliation: "Hallow"));
        AddBlock("HallowedGrass", new BlockInfo("HallowedGrass", Hardness: 0.6f, BiomeAffiliation: "Hallow"));
        AddBlock("CorruptGrass", new BlockInfo("CorruptGrass", Hardness: 0.6f, BiomeAffiliation: "Corruption"));
        AddBlock("CrimsonGrass", new BlockInfo("CrimsonGrass", Hardness: 0.6f, BiomeAffiliation: "Crimson"));
        AddBlock("ShimmerBlock", new BlockInfo("ShimmerBlock", Hardness: 2.0f, BiomeAffiliation: "Aether"));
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

        AddBiome("Corruption", new BiomeInfo(
            Name: "Corruption",
            SurfaceBlock: "Stone",
            SubsurfaceBlock: "Dirt",
            UndergroundBlock: "Stone",
            HeightMultiplier: 1.15f,
            BaseHeightOffset: -3f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 200));

        AddBiome("Crimson", new BiomeInfo(
            Name: "Crimson",
            SurfaceBlock: "Stone",
            SubsurfaceBlock: "Dirt",
            UndergroundBlock: "Stone",
            HeightMultiplier: 1.1f,
            BaseHeightOffset: -2f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 200));

        AddBiome("Hallow", new BiomeInfo(
            Name: "Hallow",
            SurfaceBlock: "HallowedGrass",
            SubsurfaceBlock: "Pearlstone",
            UndergroundBlock: "Pearlstone",
            HeightMultiplier: 1.1f,
            BaseHeightOffset: -1f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 90));

        AddBiome("Aether", new BiomeInfo(
            Name: "Aether",
            SurfaceBlock: "Pearlstone",
            SubsurfaceBlock: "ShimmerBlock",
            UndergroundBlock: "Pearlstone",
            HeightMultiplier: 1.0f,
            BaseHeightOffset: 0f,
            TempThreshold: 0f,
            HumidThreshold: 0f,
            BlockThreshold: 80));
    }

    // ── Spawn Pools ────────────────────────────────────────────────────

    private void RegisterSpawnPools()
    {
        AddSpawnPool("ForestDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f)));

        AddSpawnPool("ForestNight", new SpawnPool(
            ("Zombie", 0.45f),
            ("DemonEye", 0.35f),
            ("GreenSlime", 0.1f),
            ("BlueSlime", 0.1f)));

        AddSpawnPool("DesertDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f)));

        AddSpawnPool("DesertNight", new SpawnPool(
            ("Zombie", 0.4f),
            ("DemonEye", 0.4f),
            ("GreenSlime", 0.2f)));

        AddSpawnPool("SnowDay", new SpawnPool(
            ("BlueSlime", 0.5f),
            ("GreenSlime", 0.3f)));

        AddSpawnPool("SnowNight", new SpawnPool(
            ("Zombie", 0.4f),
            ("DemonEye", 0.4f),
            ("BlueSlime", 0.2f)));

        AddSpawnPool("JungleDay", new SpawnPool(
            ("GreenSlime", 0.6f),
            ("BlueSlime", 0.2f)));

        AddSpawnPool("JungleNight", new SpawnPool(
            ("Zombie", 0.35f),
            ("DemonEye", 0.35f),
            ("GreenSlime", 0.3f)));

        AddSpawnPool("CorruptionDay", new SpawnPool(
            ("EaterOfSouls", 0.65f), ("DemonEye", 0.20f), ("GreenSlime", 0.15f)));
        AddSpawnPool("CorruptionNight", new SpawnPool(
            ("EaterOfSouls", 0.55f), ("DemonEye", 0.35f), ("Zombie", 0.10f)));
        AddSpawnPool("CrimsonDay", new SpawnPool(
            ("Crimera", 0.65f), ("DemonEye", 0.20f), ("GreenSlime", 0.15f)));
        AddSpawnPool("CrimsonNight", new SpawnPool(
            ("Crimera", 0.55f), ("DemonEye", 0.35f), ("Zombie", 0.10f)));

        // Default fallback
        AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
