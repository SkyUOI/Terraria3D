using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Weapons, armor sets, tools and metal gear progression.</summary>
internal static class VanillaEquipmentItems
{
    public static void Register(TerrariaMod mod)
    {
        // Magic Weapons & Sword-Beam Weapons
        mod.AddItem("WandOfSparking", new ItemType(DisplayName: "Wand of Sparking", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14, Tooltip: "Uses 2 mana; shoots fiery sparks"));
        mod.AddItem("AmethystStaff", new ItemType(DisplayName: "Amethyst Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17, Tooltip: "Uses 5 mana; shoots an amethyst bolt"));
        mod.AddItem("DiamondStaff", new ItemType(DisplayName: "Diamond Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 26, Tooltip: "Uses 8 mana; shoots a piercing diamond bolt"));
        mod.AddItem("WaterBolt", new ItemType(DisplayName: "Water Bolt", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 22, Tooltip: "Uses 10 mana; casts a piercing bolt of water"));
        mod.AddItem("Starfury", new ItemType(DisplayName: "Starfury", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25, Tooltip: "Forged with the fury of heaven"));
        mod.AddItem("NightsEdge", new ItemType(DisplayName: "Night's Edge", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 42, Tooltip: "Forged from four dark blades"));
        mod.AddItem("Excalibur", new ItemType(DisplayName: "Excalibur", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 72, Tooltip: "Hardmode blade of hallowed light"));
        mod.AddItem("TerraBlade", new ItemType(DisplayName: "Terra Blade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 115, Tooltip: "Fires a piercing beam of pure terra energy"));
        mod.AddItem("Meowmere", new ItemType(DisplayName: "Meowmere", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 200, Tooltip: "Endgame lunar blade dropped by the Moon Lord"));

        // Meteorite armor (vanilla Item 123/124/125): 5/6/5 defense, +9% magic damage each.
        mod.AddItem("MeteorHelmet", new ItemType(DisplayName: "Meteor Helmet", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 5, MagicDamageBonus: 0.09f));
        mod.AddItem("MeteorSuit", new ItemType(DisplayName: "Meteor Suit", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 6, MagicDamageBonus: 0.09f));
        mod.AddItem("MeteorLeggings", new ItemType(DisplayName: "Meteor Leggings", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 5, MagicDamageBonus: 0.09f));

        // Cobalt armor set (vanilla hardmode ore armor).
        mod.AddItem("CobaltHat", new ItemType(DisplayName: "Cobalt Hat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3, MagicDamageBonus: 0.10f, MagicCritBonus: 9, ManaBonus: 40));
        mod.AddItem("CobaltHelmet", new ItemType(DisplayName: "Cobalt Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14, MeleeDamageBonus: 0.15f, SpeedBonus: 0.10f));
        mod.AddItem("CobaltMask", new ItemType(DisplayName: "Cobalt Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, RangedDamageBonus: 0.10f, RangedCritBonus: 10));
        mod.AddItem("CobaltBreastplate", new ItemType(DisplayName: "Cobalt Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10, MagicCritBonus: 5, RangedCritBonus: 5, MeleeCritBonus: 5));
        mod.AddItem("CobaltLeggings", new ItemType(DisplayName: "Cobalt Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8, SpeedBonus: 0.10f, MeleeDamageBonus: 0.03f, RangedDamageBonus: 0.03f, MagicDamageBonus: 0.03f, SummonDamageBonus: 0.03f));

        // Palladium armor set (vanilla hardmode ore armor).
        mod.AddItem("PalladiumMask", new ItemType(DisplayName: "Palladium Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14, MeleeDamageBonus: 0.12f, MeleeSpeedBonus: 0.12f));
        mod.AddItem("PalladiumHelmet", new ItemType(DisplayName: "Palladium Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, RangedDamageBonus: 0.09f, RangedCritBonus: 9));
        mod.AddItem("PalladiumHeadgear", new ItemType(DisplayName: "Palladium Headgear", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3, MagicDamageBonus: 0.09f, MagicCritBonus: 9, ManaBonus: 60));
        mod.AddItem("PalladiumBreastplate", new ItemType(DisplayName: "Palladium Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10, MeleeDamageBonus: 0.03f, RangedDamageBonus: 0.03f, MagicDamageBonus: 0.03f, SummonDamageBonus: 0.03f, MeleeCritBonus: 2, RangedCritBonus: 2, MagicCritBonus: 2));
        mod.AddItem("PalladiumLeggings", new ItemType(DisplayName: "Palladium Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8, MeleeDamageBonus: 0.02f, RangedDamageBonus: 0.02f, MagicDamageBonus: 0.02f, SummonDamageBonus: 0.02f, MeleeCritBonus: 1, RangedCritBonus: 1, MagicCritBonus: 1));

        // Mythril armor set (vanilla hardmode ore armor).
        mod.AddItem("MythrilHood", new ItemType(DisplayName: "Mythril Hood", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3, MagicDamageBonus: 0.15f, ManaBonus: 60));
        mod.AddItem("MythrilHelmet", new ItemType(DisplayName: "Mythril Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 16, MeleeDamageBonus: 0.10f, MeleeCritBonus: 8));
        mod.AddItem("MythrilHat", new ItemType(DisplayName: "Mythril Hat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, RangedDamageBonus: 0.12f, RangedCritBonus: 7));
        mod.AddItem("MythrilChainmail", new ItemType(DisplayName: "Mythril Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12, MeleeDamageBonus: 0.07f, RangedDamageBonus: 0.07f, MagicDamageBonus: 0.07f, SummonDamageBonus: 0.07f));
        mod.AddItem("MythrilGreaves", new ItemType(DisplayName: "Mythril Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 9, MeleeCritBonus: 10, RangedCritBonus: 10, MagicCritBonus: 10));

        // Orichalcum armor set (vanilla hardmode ore armor).
        mod.AddItem("OrichalcumMask", new ItemType(DisplayName: "Orichalcum Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 19, MeleeDamageBonus: 0.11f, MeleeSpeedBonus: 0.11f, SpeedBonus: 0.07f));
        mod.AddItem("OrichalcumHelmet", new ItemType(DisplayName: "Orichalcum Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 7, RangedCritBonus: 15, SpeedBonus: 0.08f));
        mod.AddItem("OrichalcumHeadgear", new ItemType(DisplayName: "Orichalcum Headgear", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, MagicCritBonus: 18, ManaBonus: 80));
        mod.AddItem("OrichalcumBreastplate", new ItemType(DisplayName: "Orichalcum Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 13, MeleeCritBonus: 6, RangedCritBonus: 6, MagicCritBonus: 6));
        mod.AddItem("OrichalcumLeggings", new ItemType(DisplayName: "Orichalcum Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10, SpeedBonus: 0.11f, MeleeDamageBonus: 0.08f, RangedDamageBonus: 0.08f, MagicDamageBonus: 0.08f, SummonDamageBonus: 0.08f));

        // Adamantite armor set (vanilla hardmode ore armor).
        mod.AddItem("AdamantiteHeadgear", new ItemType(DisplayName: "Adamantite Headgear", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, MagicDamageBonus: 0.12f, MagicCritBonus: 12, ManaBonus: 80));
        mod.AddItem("AdamantiteHelmet", new ItemType(DisplayName: "Adamantite Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 22, MeleeDamageBonus: 0.14f, MeleeCritBonus: 7));
        mod.AddItem("AdamantiteMask", new ItemType(DisplayName: "Adamantite Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8, RangedDamageBonus: 0.14f, RangedCritBonus: 10));
        mod.AddItem("AdamantiteBreastplate", new ItemType(DisplayName: "Adamantite Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 16, MeleeDamageBonus: 0.08f, RangedDamageBonus: 0.08f, MagicDamageBonus: 0.08f, SummonDamageBonus: 0.08f));
        mod.AddItem("AdamantiteLeggings", new ItemType(DisplayName: "Adamantite Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12, SpeedBonus: 0.05f, MeleeCritBonus: 7, RangedCritBonus: 7, MagicCritBonus: 7));

        // Titanium armor set (vanilla hardmode ore armor).
        mod.AddItem("TitaniumMask", new ItemType(DisplayName: "Titanium Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 23, MeleeDamageBonus: 0.09f, MeleeCritBonus: 9, MeleeSpeedBonus: 0.09f));
        mod.AddItem("TitaniumHelmet", new ItemType(DisplayName: "Titanium Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8, RangedDamageBonus: 0.16f, RangedCritBonus: 7));
        mod.AddItem("TitaniumHeadgear", new ItemType(DisplayName: "Titanium Headgear", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, MagicDamageBonus: 0.16f, MagicCritBonus: 7, ManaBonus: 100));
        mod.AddItem("TitaniumBreastplate", new ItemType(DisplayName: "Titanium Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 15, MeleeDamageBonus: 0.04f, RangedDamageBonus: 0.04f, MagicDamageBonus: 0.04f, SummonDamageBonus: 0.04f, MeleeCritBonus: 3, RangedCritBonus: 3, MagicCritBonus: 3));
        mod.AddItem("TitaniumLeggings", new ItemType(DisplayName: "Titanium Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11, SpeedBonus: 0.06f, MeleeDamageBonus: 0.03f, RangedDamageBonus: 0.03f, MagicDamageBonus: 0.03f, SummonDamageBonus: 0.03f, MeleeCritBonus: 3, RangedCritBonus: 3, MagicCritBonus: 3));
        // Hellstone / Hardmode / Endgame Armor Sets
        mod.AddItem("MoltenHelmet", new ItemType(DisplayName: "Molten Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8));
        mod.AddItem("MoltenBreastplate", new ItemType(DisplayName: "Molten Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 9));
        mod.AddItem("MoltenGreaves", new ItemType(DisplayName: "Molten Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8));
        mod.AddItem("HallowedHelmet", new ItemType(DisplayName: "Hallowed Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 9,
            RangedDamageBonus: 0.15f, RangedCritBonus: 8));
        mod.AddItem("HallowedPlateMail", new ItemType(DisplayName: "Hallowed Plate Mail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 15,
            MeleeCritBonus: 7, RangedCritBonus: 7, MagicCritBonus: 7));
        mod.AddItem("HallowedGreaves", new ItemType(DisplayName: "Hallowed Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11,
            MeleeDamageBonus: 0.07f, RangedDamageBonus: 0.07f, MagicDamageBonus: 0.07f, SummonDamageBonus: 0.07f, SpeedBonus: 0.08f));
        mod.AddItem("SolarFlareHelmet", new ItemType(DisplayName: "Solar Flare Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 24));
        mod.AddItem("SolarFlareBreastplate", new ItemType(DisplayName: "Solar Flare Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 34));
        mod.AddItem("SolarFlareLeggings", new ItemType(DisplayName: "Solar Flare Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 20));
        mod.AddItem("VortexHelmet", new ItemType(DisplayName: "Vortex Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14,
            RangedDamageBonus: 0.16f, RangedCritBonus: 7));
        mod.AddItem("VortexBreastplate", new ItemType(DisplayName: "Vortex Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 28,
            RangedDamageBonus: 0.12f, RangedCritBonus: 12, AmmoSaveChance: 0.25f));
        mod.AddItem("VortexLeggings", new ItemType(DisplayName: "Vortex Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 20,
            SpeedBonus: 0.10f, RangedDamageBonus: 0.08f, RangedCritBonus: 8));
        mod.AddItem("NebulaHelmet", new ItemType(DisplayName: "Nebula Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14,
            ManaBonus: 60, MagicDamageBonus: 0.07f, MagicCritBonus: 7, ManaCostReduction: 0.15f));
        mod.AddItem("NebulaBreastplate", new ItemType(DisplayName: "Nebula Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 18,
            MagicDamageBonus: 0.09f, MagicCritBonus: 9));
        mod.AddItem("NebulaLeggings", new ItemType(DisplayName: "Nebula Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 14,
            SpeedBonus: 0.10f, MagicDamageBonus: 0.10f));
        mod.AddItem("StardustHelmet", new ItemType(DisplayName: "Stardust Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10,
            SummonDamageBonus: 0.22f, MaxMinionsBonus: 1, MaxTurretsBonus: 1));
        mod.AddItem("StardustBreastplate", new ItemType(DisplayName: "Stardust Plate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 16,
            SummonDamageBonus: 0.22f, MaxMinionsBonus: 2, WhipRangeBonus: 0.15f));
        mod.AddItem("StardustLeggings", new ItemType(DisplayName: "Stardust Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12,
            SummonDamageBonus: 0.22f, MaxMinionsBonus: 2, WhipRangeBonus: 0.15f));

        // Advanced Tools, Summoner Weapons, Special Equipment, Fishing & Wiring
        mod.AddItem("MoltenPickaxe", new ItemType(DisplayName: "Molten Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 12, Tooltip: "100% pickaxe power"));
        mod.AddItem("Picksaw", new ItemType(DisplayName: "Picksaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 34, Tooltip: "210% pickaxe power"));
        mod.AddItem("MeteorHamaxe", new ItemType(DisplayName: "Meteor Hamaxe", Category: ItemCategory.Tool, MaxStack: 1,
            Damage: 20));
        mod.AddItem("WoodenHammer", new ItemType(DisplayName: "Wooden Hammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 2));
        mod.AddItem("Pwnhammer", new ItemType(DisplayName: "Pwnhammer", Category: ItemCategory.Tool, MaxStack: 1, Damage: 26));
        mod.AddItem("GrapplingHook", new ItemType(DisplayName: "Grappling Hook", Category: ItemCategory.Accessory, MaxStack: 1, Tooltip: "Press G to grapple to surfaces"));
        mod.AddItem("SlimySaddle", new ItemType(DisplayName: "Slimy Saddle", Category: ItemCategory.Accessory, MaxStack: 1, Tooltip: "Press R to summon a bouncy Slime Mount"));
        mod.AddItem("ShadowOrb", new ItemType(DisplayName: "Shadow Orb", Category: ItemCategory.Accessory, MaxStack: 1, Tooltip: "Summons a glowing light pet orb"));
        mod.AddItem("SlimeStaff", new ItemType(DisplayName: "Slime Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10, Tooltip: "Summons a Baby Slime minion"));
        mod.AddItem("ImpStaff", new ItemType(DisplayName: "Imp Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17, Tooltip: "Summons a flying Imp minion"));
        mod.AddItem("OpticStaff", new ItemType(DisplayName: "Optic Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 24, Tooltip: "Summons a Mini Twin minion"));
        mod.AddItem("LeatherWhip", new ItemType(DisplayName: "Leather Whip", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14, Tooltip: "Tags enemies for +6 summon damage"));
        mod.AddItem("WoodFishingPole", new ItemType(DisplayName: "Wood Fishing Pole", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Cast into water to catch fish & crates"));
        mod.AddItem("Bass", new ItemType(DisplayName: "Bass", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("WoodenCrate", new ItemType(DisplayName: "Wooden Crate", Category: ItemCategory.Consumable, MaxStack: 99, IsConsumable: true));
        mod.AddItem("GoldenCrate", new ItemType(DisplayName: "Golden Crate", Category: ItemCategory.Consumable, MaxStack: 99, IsConsumable: true));
        mod.AddItem("WormFood", new ItemType(DisplayName: "Worm Food", Category: ItemCategory.Consumable, MaxStack: 20, IsConsumable: true, Tooltip: "Summons the Eater of Worlds"));
        mod.AddItem("Wire", new ItemType(DisplayName: "Wire", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Switch", new ItemType(DisplayName: "Switch", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("DartTrap", new ItemType(DisplayName: "Dart Trap", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("Teleporter", new ItemType(DisplayName: "Teleporter", Category: ItemCategory.Block, MaxStack: 99));
        mod.AddItem("Obsidian", new ItemType(DisplayName: "Obsidian", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyBlock", new ItemType(DisplayName: "Honey Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrispyHoneyBlock", new ItemType(DisplayName: "Crispy Honey Block", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EmptyBucket", new ItemType(DisplayName: "Empty Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Use on water, lava or honey to fill"));
        mod.AddItem("WaterBucket", new ItemType(DisplayName: "Water Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Pours flowing water"));
        mod.AddItem("LavaBucket", new ItemType(DisplayName: "Lava Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Pours flowing lava"));
        mod.AddItem("HoneyBucket", new ItemType(DisplayName: "Honey Bucket", Category: ItemCategory.Tool, MaxStack: 1, Tooltip: "Pours flowing honey"));

        // Metal Armor Sets (Copper, Iron, Silver & Gold — exact vanilla defense stats)
        mod.AddItem("CopperHelmet", new ItemType(DisplayName: "Copper Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("CopperChainmail", new ItemType(DisplayName: "Copper Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("CopperGreaves", new ItemType(DisplayName: "Copper Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1));
        mod.AddItem("IronHelmet", new ItemType(DisplayName: "Iron Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("IronChainmail", new ItemType(DisplayName: "Iron Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        mod.AddItem("IronGreaves", new ItemType(DisplayName: "Iron Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("SilverHelmet", new ItemType(DisplayName: "Silver Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        mod.AddItem("SilverChainmail", new ItemType(DisplayName: "Silver Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("SilverGreaves", new ItemType(DisplayName: "Silver Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 3));
        mod.AddItem("GoldHelmet", new ItemType(DisplayName: "Gold Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("GoldChainmail", new ItemType(DisplayName: "Gold Chainmail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5));
        mod.AddItem("GoldGreaves", new ItemType(DisplayName: "Gold Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));

        // Metal Weapons & Tools (exact vanilla damage progression)
        mod.AddItem("CopperBroadsword", new ItemType(DisplayName: "Copper Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("IronBroadsword", new ItemType(DisplayName: "Iron Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 12));
        mod.AddItem("SilverBroadsword", new ItemType(DisplayName: "Silver Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("GoldBroadsword", new ItemType(DisplayName: "Gold Broadsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));
        mod.AddItem("WoodenBow", new ItemType(DisplayName: "Wooden Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 4, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("CopperBow", new ItemType(DisplayName: "Copper Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("IronBow", new ItemType(DisplayName: "Iron Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 8, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("SilverBow", new ItemType(DisplayName: "Silver Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("GoldBow", new ItemType(DisplayName: "Gold Bow", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 11, Tooltip: "Uses arrows as ammo"));
        mod.AddItem("IronPickaxe", new ItemType(DisplayName: "Iron Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 5));
        mod.AddItem("SilverPickaxe", new ItemType(DisplayName: "Silver Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
        mod.AddItem("GoldPickaxe", new ItemType(DisplayName: "Gold Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 6));
    }
}
