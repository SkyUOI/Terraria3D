using Terraria3D.items;

namespace Terraria3D.content.vanilla.recipes;

/// <summary>
/// Vanilla crafting recipes registered through the mod content pipeline.
/// </summary>
internal static class VanillaRecipes
{
    private static readonly Recipe[] Recipes =
    [
        // Starter & Stations
        new("Torch", 3, [("Wood", 1), ("Gel", 1)]),
        new("WorkBench", 1, [("Wood", 10)]),
        new("Furnace", 1, [("StoneBlock", 20), ("Wood", 4), ("Torch", 3)], "WorkBench"),
        new("IronAnvil", 1, [("IronBar", 5)], "WorkBench"),
        new("Chest", 1, [("Wood", 8), ("IronBar", 2)], "WorkBench"),
        new("WoodenTable", 1, [("Wood", 8)], "WorkBench"),
        new("WoodenChair", 1, [("Wood", 4)], "WorkBench"),
        new("WoodenDoor", 1, [("Wood", 6)], "WorkBench"),
        new("WoodWall", 4, [("Wood", 1)], "WorkBench"),
        new("StoneWall", 4, [("StoneBlock", 1)], "WorkBench"),
        new("WoodPlatform", 2, [("Wood", 1)]),
        new("LesserHealingPotion", 1, [("Gel", 2), ("StoneBlock", 1)]),
        new("ManaCrystal", 1, [("FallenStar", 5)]),

        // Magic Weapons & Progression Swords
        new("WandOfSparking", 1, [("Wood", 6), ("Torch", 3)], "WorkBench"),
        new("AmethystStaff", 1, [("CopperBar", 10), ("Gel", 5)], "IronAnvil"),
        new("DiamondStaff", 1, [("GoldBar", 10), ("Gel", 10)], "IronAnvil"),
        new("WaterBolt", 1, [("SilverBar", 8), ("LesserManaPotion", 2)], "WorkBench"),
        new("Starfury", 1, [("GoldBar", 12), ("Torch", 8)], "IronAnvil"),
        new("NightsEdge", 1, [("GoldBroadsword", 1), ("SilverBroadsword", 1), ("IronBroadsword", 1)], "IronAnvil"),
        new("Excalibur", 1, [("GoldBar", 18)], "IronAnvil"),
        new("TerraBlade", 1, [("NightsEdge", 1), ("Excalibur", 1)], "IronAnvil"),
        new("MoltenHelmet", 1, [("GoldBar", 15), ("Torch", 10)], "IronAnvil"),
        new("MoltenBreastplate", 1, [("GoldBar", 22), ("Torch", 15)], "IronAnvil"),
        new("MoltenGreaves", 1, [("GoldBar", 18), ("Torch", 12)], "IronAnvil"),
        new("HallowedHelmet", 1, [("HallowedBar", 12)], "MythrilAnvil"),
        new("HallowedPlateMail", 1, [("HallowedBar", 24)], "MythrilAnvil"),
        new("HallowedGreaves", 1, [("HallowedBar", 18)], "MythrilAnvil"),

        // Wood Tier
        new("WoodenSword", 1, [("Wood", 7)], "WorkBench"),
        new("WoodenBow", 1, [("Wood", 10)], "WorkBench"),
        new("WoodHelmet", 1, [("Wood", 20)], "WorkBench"),
        new("WoodBreastplate", 1, [("Wood", 30)], "WorkBench"),
        new("WoodGreaves", 1, [("Wood", 25)], "WorkBench"),
        new("WoodenArrow", 25, [("Wood", 1), ("StoneBlock", 1)], "WorkBench"),

        // Smelting / Glass (vanilla Terraria ratios)
        new("Glass", 1, [("SandBlock", 2)], "Furnace"),
        new("Bottle", 2, [("Glass", 1)], "Furnace"),
        new("GoldCrown", 1, [("GoldBar", 5), ("Ruby", 1)], "IronAnvil"),
        new("CobaltBar", 1, [("CobaltOre", 3)], "Furnace"),
        new("PalladiumBar", 1, [("PalladiumOre", 3)], "Furnace"),
        new("MythrilBar", 1, [("MythrilOre", 4)], "Furnace"),
        new("OrichalcumBar", 1, [("OrichalcumOre", 4)], "Furnace"),
        new("MythrilAnvil", 1, [("MythrilBar", 10)], "IronAnvil"),
        new("OrichalcumAnvil", 1, [("OrichalcumBar", 12)], "IronAnvil"),
        new("AdamantiteForge", 1, [("AdamantiteOre", 30)], "MythrilAnvil"),
        new("TitaniumForge", 1, [("TitaniumOre", 30)], "MythrilAnvil"),
        new("AdamantiteBar", 1, [("AdamantiteOre", 4)], "AdamantiteForge"),
        new("TitaniumBar", 1, [("TitaniumOre", 4)], "AdamantiteForge"),
        new("CobaltPickaxe", 1, [("CobaltBar", 15)], "IronAnvil"),
        new("PalladiumPickaxe", 1, [("PalladiumBar", 18)], "IronAnvil"),
        new("MythrilPickaxe", 1, [("MythrilBar", 15)], "MythrilAnvil"),
        new("OrichalcumPickaxe", 1, [("OrichalcumBar", 18)], "MythrilAnvil"),
        new("AdamantitePickaxe", 1, [("AdamantiteBar", 18)], "MythrilAnvil"),
        new("TitaniumPickaxe", 1, [("TitaniumBar", 20)], "MythrilAnvil"),
        new("CopperBar", 1, [("CopperOre", 3)], "Furnace"),
        new("IronBar", 1, [("IronOre", 3)], "Furnace"),
        new("SilverBar", 1, [("SilverOre", 4)], "Furnace"),
        new("GoldBar", 1, [("GoldOre", 4)], "Furnace"),
        new("MeteoriteBar", 1, [("Meteorite", 3)], "Furnace"),
        new("MeteoriteBrick", 5, [("StoneBlock", 5), ("Meteorite", 1)], "Furnace"),
        new("MeteorHelmet", 1, [("MeteoriteBar", 10)], "IronAnvil"),
        new("MeteorSuit", 1, [("MeteoriteBar", 20)], "IronAnvil"),
        new("MeteorLeggings", 1, [("MeteoriteBar", 15)], "IronAnvil"),
        new("MeteorHamaxe", 1, [("MeteoriteBar", 20)], "IronAnvil"),
        // Cobalt armor set
        new("CobaltHat", 1, [("CobaltBar", 10)], "IronAnvil"),
        new("CobaltHelmet", 1, [("CobaltBar", 10)], "IronAnvil"),
        new("CobaltMask", 1, [("CobaltBar", 10)], "IronAnvil"),
        new("CobaltBreastplate", 1, [("CobaltBar", 20)], "IronAnvil"),
        new("CobaltLeggings", 1, [("CobaltBar", 15)], "IronAnvil"),
        // Palladium armor set
        new("PalladiumMask", 1, [("PalladiumBar", 12)], "IronAnvil"),
        new("PalladiumHelmet", 1, [("PalladiumBar", 12)], "IronAnvil"),
        new("PalladiumHeadgear", 1, [("PalladiumBar", 12)], "IronAnvil"),
        new("PalladiumBreastplate", 1, [("PalladiumBar", 24)], "IronAnvil"),
        new("PalladiumLeggings", 1, [("PalladiumBar", 18)], "IronAnvil"),
        // Mythril armor set
        new("MythrilHood", 1, [("MythrilBar", 10)], "MythrilAnvil"),
        new("MythrilHelmet", 1, [("MythrilBar", 10)], "MythrilAnvil"),
        new("MythrilHat", 1, [("MythrilBar", 10)], "MythrilAnvil"),
        new("MythrilChainmail", 1, [("MythrilBar", 20)], "MythrilAnvil"),
        new("MythrilGreaves", 1, [("MythrilBar", 15)], "MythrilAnvil"),
        // Orichalcum armor set
        new("OrichalcumMask", 1, [("OrichalcumBar", 12)], "MythrilAnvil"),
        new("OrichalcumHelmet", 1, [("OrichalcumBar", 12)], "MythrilAnvil"),
        new("OrichalcumHeadgear", 1, [("OrichalcumBar", 12)], "MythrilAnvil"),
        new("OrichalcumBreastplate", 1, [("OrichalcumBar", 24)], "MythrilAnvil"),
        new("OrichalcumLeggings", 1, [("OrichalcumBar", 18)], "MythrilAnvil"),
        // Adamantite armor set
        new("AdamantiteHeadgear", 1, [("AdamantiteBar", 12)], "MythrilAnvil"),
        new("AdamantiteHelmet", 1, [("AdamantiteBar", 12)], "MythrilAnvil"),
        new("AdamantiteMask", 1, [("AdamantiteBar", 12)], "MythrilAnvil"),
        new("AdamantiteBreastplate", 1, [("AdamantiteBar", 24)], "MythrilAnvil"),
        new("AdamantiteLeggings", 1, [("AdamantiteBar", 18)], "MythrilAnvil"),
        // Titanium armor set
        new("TitaniumMask", 1, [("TitaniumBar", 13)], "MythrilAnvil"),
        new("TitaniumHelmet", 1, [("TitaniumBar", 13)], "MythrilAnvil"),
        new("TitaniumHeadgear", 1, [("TitaniumBar", 13)], "MythrilAnvil"),
        new("TitaniumBreastplate", 1, [("TitaniumBar", 26)], "MythrilAnvil"),
        new("TitaniumLeggings", 1, [("TitaniumBar", 20)], "MythrilAnvil"),

        // Copper Tier
        new("CopperBroadsword", 1, [("CopperBar", 8)], "IronAnvil"),
        new("CopperBow", 1, [("CopperBar", 7)], "IronAnvil"),
        new("CopperHelmet", 1, [("CopperBar", 15)], "IronAnvil"),
        new("CopperChainmail", 1, [("CopperBar", 25)], "IronAnvil"),
        new("CopperGreaves", 1, [("CopperBar", 20)], "IronAnvil"),

        // Iron Tier
        new("IronBroadsword", 1, [("IronBar", 8)], "IronAnvil"),
        new("IronBow", 1, [("IronBar", 7)], "IronAnvil"),
        new("IronPickaxe", 1, [("IronBar", 12), ("Wood", 3)], "IronAnvil"),
        new("IronHelmet", 1, [("IronBar", 15)], "IronAnvil"),
        new("IronChainmail", 1, [("IronBar", 25)], "IronAnvil"),
        new("IronGreaves", 1, [("IronBar", 20)], "IronAnvil"),

        // Silver Tier
        new("SilverBroadsword", 1, [("SilverBar", 8)], "IronAnvil"),
        new("SilverBow", 1, [("SilverBar", 7)], "IronAnvil"),
        new("SilverPickaxe", 1, [("SilverBar", 12), ("Wood", 4)], "IronAnvil"),
        new("SilverHelmet", 1, [("SilverBar", 20)], "IronAnvil"),
        new("SilverChainmail", 1, [("SilverBar", 30)], "IronAnvil"),
        new("SilverGreaves", 1, [("SilverBar", 25)], "IronAnvil"),

        // Gold Tier
        new("GoldBroadsword", 1, [("GoldBar", 8)], "IronAnvil"),
        new("GoldBow", 1, [("GoldBar", 7)], "IronAnvil"),
        new("GoldPickaxe", 1, [("GoldBar", 12), ("Wood", 4)], "IronAnvil"),
        new("GoldHelmet", 1, [("GoldBar", 25)], "IronAnvil"),
        new("GoldChainmail", 1, [("GoldBar", 35)], "IronAnvil"),
        new("GoldGreaves", 1, [("GoldBar", 30)], "IronAnvil"),

        // Boss Summon — vanilla 1.4.8.5 ingredients (stations mapped to existing
        // 3D crafting stations; mechanical summons use the project's IronAnvil tier).
        new("SuspiciousLookingEye", 1, [("Lens", 6)], "DemonAltar"),
        new("SlimeCrown", 1, [("Gel", 20), ("GoldCrown", 1)], "DemonAltar"),
        new("WormFood", 1, [("VilePowder", 30), ("RottenChunk", 15)], "DemonAltar"),
        new("BloodySpine", 1, [("ViciousPowder", 30), ("Vertebrae", 15)], "DemonAltar"),
        new("VilePowder", 5, [("VileMushroom", 1)], "WorkBench"),
        new("ViciousPowder", 5, [("ViciousMushroom", 1)], "WorkBench"),
        new("Abeemination", 1, [("HoneyBlock", 5), ("Stinger", 1), ("Hive", 5), ("BottledHoney", 1)]),
        new("ClothierVoodooDoll", 1, [("GoldBar", 4), ("Wood", 12)], "WorkBench"),
        new("GuideVoodooDoll", 1, [("GoldBar", 6), ("Torch", 10)], "IronAnvil"),
        new("LunarBar", 1, [("LunarOre", 4)], "LunarCraftingStation"),
        new("CelestialSigil", 1, [("FragmentSolar", 12), ("FragmentVortex", 12), ("FragmentNebula", 12), ("FragmentStardust", 12)], "LunarCraftingStation"),
        new("SolarFlareHelmet", 1, [("FragmentSolar", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("SolarFlareBreastplate", 1, [("FragmentSolar", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("SolarFlareLeggings", 1, [("FragmentSolar", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("VortexHelmet", 1, [("FragmentVortex", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("VortexBreastplate", 1, [("FragmentVortex", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("VortexLeggings", 1, [("FragmentVortex", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("NebulaHelmet", 1, [("FragmentNebula", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("NebulaBreastplate", 1, [("FragmentNebula", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("NebulaLeggings", 1, [("FragmentNebula", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("StardustHelmet", 1, [("FragmentStardust", 10), ("LunarBar", 8)], "LunarCraftingStation"),
        new("StardustBreastplate", 1, [("FragmentStardust", 20), ("LunarBar", 16)], "LunarCraftingStation"),
        new("StardustLeggings", 1, [("FragmentStardust", 15), ("LunarBar", 12)], "LunarCraftingStation"),
        new("PumpkinMoonMedallion", 1, [("Pumpkin", 30), ("Ectoplasm", 5), ("HallowedBar", 10)], "MythrilAnvil"),
        new("NaughtyPresent", 1, [("Silk", 20), ("Ectoplasm", 5), ("SoulofFright", 5)], "MythrilAnvil"),
        new("MechanicalEye", 1, [("Lens", 3), ("IronBar", 5), ("SoulofLight", 6)], "MythrilAnvil"),
        new("MechanicalWorm", 1, [("RottenChunk", 6), ("IronBar", 5), ("SoulofNight", 6)], "MythrilAnvil"),
        new("MechanicalSkull", 1, [("Bone", 30), ("IronBar", 5), ("SoulofLight", 3), ("SoulofNight", 3)], "MythrilAnvil"),

        // Tools, Summoner, Special Equipment, Fishing & Wiring
        new("MoltenPickaxe", 1, [("GoldBar", 16), ("Torch", 12)], "IronAnvil"),
        new("WoodenHammer", 1, [("Wood", 8)], "WorkBench"),
        new("GrapplingHook", 1, [("IronBar", 6), ("Wood", 4)], "IronAnvil"),
        new("SlimeStaff", 1, [("Wood", 10), ("Gel", 15)], "WorkBench"),
        new("ImpStaff", 1, [("GoldBar", 12), ("Torch", 10)], "IronAnvil"),
        new("LeatherWhip", 1, [("Wood", 8), ("Gel", 8)], "WorkBench"),
        new("WoodFishingPole", 1, [("Wood", 8)], "WorkBench"),
        new("EmptyBucket", 1, [("IronBar", 1)], "IronAnvil"),
        new("Wire", 10, [("CopperBar", 1)], "IronAnvil"),
        new("Switch", 1, [("IronBar", 1), ("Wood", 2)], "IronAnvil"),
        new("Teleporter", 2, [("GoldBar", 4), ("Wire", 5)], "IronAnvil"),

        // Vanilla accessory combinations (Tinkerer's Workshop mapped to IronAnvil until the station exists).
        new("ObsidianSkull", 1, [("Obsidian", 20)], "Furnace"),
        new("PowerGlove", 1, [("TitanGlove", 1), ("FeralClaws", 1)], "IronAnvil"),
        new("MechanicalGlove", 1, [("PowerGlove", 1), ("AvengerEmblem", 1)], "IronAnvil"),
        new("FireGauntlet", 1, [("MagmaStone", 1), ("MechanicalGlove", 1)], "IronAnvil"),
        new("AvengerEmblem", 1, [("WarriorEmblem", 1), ("SoulofMight", 5), ("SoulofSight", 5), ("SoulofFright", 5)], "IronAnvil"),
        new("DestroyerEmblem", 1, [("AvengerEmblem", 1), ("EyeoftheGolem", 1)], "IronAnvil"),
        new("CelestialStone", 1, [("SunStone", 1), ("MoonStone", 1)], "IronAnvil"),
        new("PapyrusScarab", 1, [("NecromanticScroll", 1), ("HerculesBeetle", 1)], "IronAnvil"),
        new("SniperScope", 1, [("RifleScope", 1), ("DestroyerEmblem", 1)], "IronAnvil"),
        new("ObsidianShield", 1, [("CobaltShield", 1), ("ObsidianSkull", 1)], "IronAnvil"),
        new("SpectreBoots", 1, [("HermesBoots", 1), ("RocketBoots", 1)], "IronAnvil"),
        new("LightningBoots", 1, [("SpectreBoots", 1), ("AnkletoftheWind", 1), ("Aglet", 1)], "IronAnvil"),
        new("FrostsparkBoots", 1, [("LightningBoots", 1), ("IceSkates", 1)], "IronAnvil"),

        // Classic / class armor sets (Obsidian Hellforge recipe mapped to Furnace; Tiki is shop-only).
        new("DemoniteBar", 1, [("DemoniteOre", 3)], "Furnace"),
        new("CrimtaneBar", 1, [("CrimtaneOre", 3)], "Furnace"),
        new("ShadowHelmet", 1, [("DemoniteBar", 15), ("ShadowScale", 10)], "IronAnvil"),
        new("ShadowScalemail", 1, [("DemoniteBar", 25), ("ShadowScale", 20)], "IronAnvil"),
        new("ShadowGreaves", 1, [("DemoniteBar", 20), ("ShadowScale", 15)], "IronAnvil"),
        new("CrimsonHelmet", 1, [("CrimtaneBar", 15), ("TissueSample", 10)], "IronAnvil"),
        new("CrimsonScalemail", 1, [("CrimtaneBar", 25), ("TissueSample", 20)], "IronAnvil"),
        new("CrimsonGreaves", 1, [("CrimtaneBar", 20), ("TissueSample", 15)], "IronAnvil"),
        new("JungleHat", 1, [("JungleSpores", 8)], "IronAnvil"),
        new("JungleShirt", 1, [("JungleSpores", 16), ("Stinger", 10)], "IronAnvil"),
        new("JunglePants", 1, [("JungleSpores", 8), ("Vine", 2)], "IronAnvil"),
        new("BeeHeadgear", 1, [("BeeWax", 8)], "IronAnvil"),
        new("BeeBreastplate", 1, [("BeeWax", 12)], "IronAnvil"),
        new("BeeGreaves", 1, [("BeeWax", 10)], "IronAnvil"),
        new("NecroHelmet", 1, [("Bone", 40), ("Cobweb", 40)], "WorkBench"),
        new("NecroBreastplate", 1, [("Bone", 60), ("Cobweb", 50)], "WorkBench"),
        new("NecroGreaves", 1, [("Bone", 50), ("Cobweb", 45)], "WorkBench"),
        new("ObsidianHelm", 1, [("Silk", 10), ("Obsidian", 20), ("ShadowScale", 5)], "Furnace"),
        new("ObsidianShirt", 1, [("Silk", 10), ("Obsidian", 20), ("ShadowScale", 10)], "Furnace"),
        new("ObsidianPants", 1, [("Silk", 10), ("Obsidian", 20), ("ShadowScale", 5)], "Furnace"),
        new("SpookyHelmet", 1, [("SpookyWood", 200)], "WorkBench"),
        new("SpookyBreastplate", 1, [("SpookyWood", 300)], "WorkBench"),
        new("SpookyLeggings", 1, [("SpookyWood", 250)], "WorkBench"),
        new("FossilHelm", 1, [("FossilOre", 15)], "IronAnvil"),
        new("FossilShirt", 1, [("FossilOre", 25)], "IronAnvil"),
        new("FossilPants", 1, [("FossilOre", 20)], "IronAnvil"),

        // Hardmode / post-Plantera armor sets (vanilla stations mapped to existing 3D stations).
        // Hallowed class helmet variants (base Helmet/PlateMail/Greaves above).
        new("HallowedHeadgear", 1, [("HallowedBar", 12)], "MythrilAnvil"),
        new("HallowedMask", 1, [("HallowedBar", 12)], "MythrilAnvil"),
        new("HallowedHood", 1, [("HallowedBar", 12)], "MythrilAnvil"),
        // Chlorophyte bars and armor.
        new("ChlorophyteBar", 1, [("ChlorophyteOre", 5)], "AdamantiteForge"),
        new("ChlorophyteMask", 1, [("ChlorophyteBar", 12)], "MythrilAnvil"),
        new("ChlorophyteHelmet", 1, [("ChlorophyteBar", 12)], "MythrilAnvil"),
        new("ChlorophyteHeadgear", 1, [("ChlorophyteBar", 12)], "MythrilAnvil"),
        new("ChlorophyteVisor", 1, [("ChlorophyteBar", 12)], "MythrilAnvil"),
        new("ChlorophytePlateMail", 1, [("ChlorophyteBar", 24)], "MythrilAnvil"),
        new("ChlorophyteGreaves", 1, [("ChlorophyteBar", 18)], "MythrilAnvil"),
        // Turtle armor.
        new("TurtleHelmet", 1, [("ChlorophyteBar", 12), ("TurtleShell", 1)], "MythrilAnvil"),
        new("TurtleScaleMail", 1, [("ChlorophyteBar", 24), ("TurtleShell", 1)], "MythrilAnvil"),
        new("TurtleLeggings", 1, [("ChlorophyteBar", 18), ("TurtleShell", 1)], "MythrilAnvil"),
        // Beetle armor.
        new("BeetleHelmet", 1, [("BeetleHusk", 4), ("TurtleHelmet", 1)], "MythrilAnvil"),
        new("BeetleScaleMail", 1, [("BeetleHusk", 8), ("TurtleScaleMail", 1)], "MythrilAnvil"),
        new("BeetleShell", 1, [("BeetleHusk", 8), ("TurtleScaleMail", 1)], "MythrilAnvil"),
        new("BeetleLeggings", 1, [("BeetleHusk", 6), ("TurtleLeggings", 1)], "MythrilAnvil"),
        // Shroomite bars and armor (Autohammer tile 247 approximated by MythrilAnvil).
        new("ShroomiteBar", 1, [("ChlorophyteBar", 1), ("GlowingMushroom", 15)], "MythrilAnvil"),
        new("ShroomiteHeadgear", 1, [("ShroomiteBar", 12)], "MythrilAnvil"),
        new("ShroomiteMask", 1, [("ShroomiteBar", 12)], "MythrilAnvil"),
        new("ShroomiteHelmet", 1, [("ShroomiteBar", 12)], "MythrilAnvil"),
        new("ShroomiteBreastplate", 1, [("ShroomiteBar", 24)], "MythrilAnvil"),
        new("ShroomiteLeggings", 1, [("ShroomiteBar", 18)], "MythrilAnvil"),
        // Spectre bars and armor.
        new("SpectreBar", 2, [("ChlorophyteBar", 2), ("Ectoplasm", 1)], "AdamantiteForge"),
        new("SpectreHood", 1, [("SpectreBar", 12)], "MythrilAnvil"),
        new("SpectreRobe", 1, [("SpectreBar", 24)], "MythrilAnvil"),
        new("SpectrePants", 1, [("SpectreBar", 18)], "MythrilAnvil"),
        new("SpectreMask", 1, [("SpectreBar", 12)], "MythrilAnvil"),
        // Frost armor (vanilla Adamantite/Titanium bar RecipeGroup: Adamantite variant wired).
        new("FrostHelmet", 1, [("AdamantiteBar", 10), ("FrostCore", 1)], "MythrilAnvil"),
        new("FrostBreastplate", 1, [("AdamantiteBar", 20), ("FrostCore", 1)], "MythrilAnvil"),
        new("FrostLeggings", 1, [("AdamantiteBar", 16), ("FrostCore", 1)], "MythrilAnvil"),
    ];

    public static void Register(TerrariaMod mod)
    {
        foreach (var recipe in Recipes)
            mod.AddRecipe(recipe);
    }
}
