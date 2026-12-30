using Terraria3D.entities.components;

namespace Terraria3D.content.vanilla.world;

/// <summary>Enemy and boss loot tables.</summary>
internal static class VanillaLootTables
{
    public static void Register(TerrariaMod mod)
    {
        static LootEntry NormalvsExpert(string itemId, int normalDenominator, int expertDenominator) =>
            new(itemId, 1f / normalDenominator, 1, 1, ExpertChance: 1f / expertDenominator);

        mod.AddLootTable("GreenSlime",
            [new LootEntry("Gel", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 5, 18)]);

        mod.AddLootTable("BlueSlime",
            [new LootEntry("Gel", 1.0f, 2, 5), new LootEntry("CopperCoin", 1.0f, 12, 30)]);

        // ItemDropDatabase RegisterToNPC(-4): Pink Gel 25-50 always; Slime Staff NormalvsExpert 1/100, 1/70.
        mod.AddLootTable("Pinky",
            [new LootEntry("PinkGel", 1.0f, 25, 50),
             new LootEntry("SlimeStaff", 1f / 100f, 1, 1, ExpertChance: 1f / 70f)]);

        mod.AddLootTable("DemonEye",
            [new LootEntry("Gel", 0.5f, 1, 2), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("Lens", 0.3333f, 1, 1), new LootEntry("BlackLens", 0.01f, 1, 1)]);

        mod.AddLootTable("EaterOfSouls",
            [new LootEntry("RottenChunk", 0.3333f, 1, 1), new LootEntry("VileMushroom", 0.3333f, 1, 1),
             new LootEntry("TentacleSpike", 1f / 525f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 5, 15)]);
        mod.AddLootTable("Crimera",
            [new LootEntry("Vertebrae", 0.3333f, 1, 1), new LootEntry("ViciousMushroom", 0.3333f, 1, 1),
             new LootEntry("TentacleSpike", 1f / 525f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 5, 15)]);

        mod.AddLootTable("Zombie",
            [new LootEntry("Shackle", 0.02f, 1, 1), new LootEntry("ZombieArm", 0.004f, 1, 1),
             new LootEntry("SpiffoPlush", 1f / 1500f, 1, 1),
             new LootEntry("SilverCoin", 0.7f, 1, 2), new LootEntry("CopperCoin", 1.0f, 20, 60)]);

        // Classic Overworld biome / depth enemies (ItemDropDatabase drops, coins simplified).
        mod.AddLootTable("Antlion",
            [new LootEntry("AntlionMandible", 1f / 3f, 1, 2), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        mod.AddLootTable("Vulture",
            [new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("ManEater",
            [new LootEntry("Vine", 0.5f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("Snatcher",
            [new LootEntry("CopperCoin", 1.0f, 15, 35)]);
        mod.AddLootTable("JungleBat",
            [new LootEntry("DepthMeter", 0.01f, 1, 1), new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("SpikedJungleSlime",
            [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("Stinger", 0.5f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("ToxicSludge",
            [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("Bezoar", 0.01f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("IceSlime",
            [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        mod.AddLootTable("SpikedIceSlime",
            [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("IceBat",
            [new LootEntry("DepthMeter", 0.01f, 1, 1), new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("SnowFlinx",
            [new LootEntry("FlinxFur", 1.0f, 1, 2), new LootEntry("Compass", 1f / 50f, 1, 1),
             new LootEntry("SnowballLauncher", 1f / 25f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("Wolf",
            [new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("ArmoredViking",
            [new LootEntry("Compass", 1f / 50f, 1, 1), new LootEntry("IceSickle", 0.01f, 1, 1),
             new LootEntry("VikingHelmet", 1f / 50f, 1, 1),
             new LootEntry("SilverCoin", 0.9f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("IcyMerman",
            [new LootEntry("IceSickle", 0.01f, 1, 1), new LootEntry("FrostStaff", 0.02f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Corruptor",
            [new LootEntry("RottenChunk", 1f / 3f, 1, 1), new LootEntry("Vitamins", 0.01f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("Clinger",
            [new LootEntry("CursedFlame", 1.0f, 2, 5),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("Herpling",
            [new LootEntry("SilverCoin", 0.6f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("FaceMonster",
            [new LootEntry("TentacleSpike", 1f / 525f, 1, 1),
             new LootEntry("Vertebrae", 1f / 3f, 1, 1), new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("FloatyGross",
            [new LootEntry("Vertebrae", 1f / 3f, 1, 1), new LootEntry("Vitamins", 0.01f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("Crimslime",
            [new LootEntry("Gel", 1.0f, 2, 4), new LootEntry("Blindfold", 0.01f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("BloodCrawler",
            [new LootEntry("TentacleSpike", 1f / 525f, 1, 1),
             new LootEntry("Vertebrae", 1f / 3f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("RainbowSlime",
            [new LootEntry("Gel", 1.0f, 1, 20), new LootEntry("RainbowBrick", 1.0f, 30, 60)]);
        mod.AddLootTable("MotherSlime",
            [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("Compass", 1f / 50f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        // ItemDropDatabase npcNetIds9 (AngryBones/DarkCaster/AngryBonesBig*/LibrarianSkeleton):
        // RegisterToMultipleNPCs(ItemDropRule.Common(1307, 300), npcNetIds9) -> Clothier Voodoo Doll.
        mod.AddLootTable("AngryBones",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("ClothierVoodooDoll", 1f / 300f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("DarkCaster",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("ClothierVoodooDoll", 1f / 300f, 1, 1), new LootEntry("PaintingDarkForebodings", 1f / 150f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("CursedSkull",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("Nazar", 0.01f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("SkeletonArcher",
            [new LootEntry("MagicQuiver", 1f / 40f, 1, 1), new LootEntry("Marrow", 0.005f, 1, 1),
             new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("LavaSlime",
            [new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("Hellbat",
            [new LootEntry("MagmaStone", 1f / 150f, 1, 1), new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("Demon",
            [new LootEntry("DemonScythe", 1f / 35f, 1, 1), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("VoodooDemon",
            [new LootEntry("GuideVoodooDoll", 1.0f, 1, 1), new LootEntry("DemonScythe", 1f / 35f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("GoblinScout",
            [new LootEntry("TatteredCloth", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 10, 25)]);

        // Hardmode biome / cavern / Dungeon / Temple enemies (ItemDropDatabase key drops).
        mod.AddLootTable("GiantTortoise",
            [new LootEntry("TurtleShell", 1f / 12f, 1, 1), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("IceTortoise",
            [new LootEntry("FrozenTurtleShell", 1f / 50f, 1, 1), new LootEntry("IceSickle", 0.01f, 1, 1),
             new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("IceGolem",
            [new LootEntry("FrostCore", 1.0f, 1, 1), new LootEntry("IceFeather", 1f / 3f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 40, 80)]);
        mod.AddLootTable("IceElemental",
            [new LootEntry("IceSickle", 0.01f, 1, 1), new LootEntry("FrostStaff", 0.02f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("Pixie",
            [new LootEntry("PixieDust", 1.0f, 1, 3), new LootEntry("FastClock", 0.01f, 1, 1),
             new LootEntry("Megaphone", 0.01f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("ChaosElemental",
            [new LootEntry("RodofDiscord", 1f / 500f, 1, 1),
             new LootEntry("Crystallize", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("SilverCoin", 1.0f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("EnchantedSword",
            [new LootEntry("Crystallize", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("Nazar", 0.01f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("IlluminantBat",
            [new LootEntry("Crystallize", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("SilverCoin", 0.8f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("IlluminantSlime",
            [new LootEntry("Crystallize", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("Gastropod",
            [new LootEntry("Gel", 1.0f, 5, 10), new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("Moth",
            [new LootEntry("ButterflyDust", 0.5f, 1, 1), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("MossHornet",
            [new LootEntry("Stinger", 1f / 6f, 1, 1), new LootEntry("Bezoar", 0.01f, 1, 1),
             new LootEntry("TatteredBeeWing", 0.01f, 1, 1, HardmodeOnly: true),
             new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("Bee",
            [new LootEntry("CopperCoin", 1.0f, 5, 15)]);
        mod.AddLootTable("Derpling",
            [new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("JungleCreeper",
            [new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("MushiLadybug",
            [new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("AnomuraFungus",
            [new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("FungiBulb",
            [new LootEntry("CopperCoin", 1.0f, 15, 35)]);
        mod.AddLootTable("FungoFish",
            [new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("SporeBat",
            [new LootEntry("DepthMeter", 0.01f, 1, 1), new LootEntry("Shroomerang", 1f / 40f, 1, 1),
             new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("SporeSkeleton",
            [new LootEntry("Skull", 0.002f, 1, 1), new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("IchorSticker",
            [new LootEntry("Ichor", 1.0f, 2, 5),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("CrimsonAxe",
            [new LootEntry("Nazar", 0.01f, 1, 1), new LootEntry("WickedArmlet", 0.04f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("CursedHammer",
            [new LootEntry("Nazar", 0.01f, 1, 1), new LootEntry("WickedArmlet", 0.04f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("ShadowFlameApparition",
            [new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("ArmoredSkeleton",
            [new LootEntry("BeamSword", 1f / 150f, 1, 1), new LootEntry("ArmorPolish", 0.01f, 1, 1),
             new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("RuneWizard",
            [new LootEntry("RuneHat", 1.0f, 1, 1), new LootEntry("RuneRobe", 1.0f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 40, 80)]);
        mod.AddLootTable("Paladin",
            [new LootEntry("PaladinsHammer", 1f / 15f, 1, 1), new LootEntry("PaladinsShield", 0.1f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4)]);
        mod.AddLootTable("SkeletonCommando",
            [new LootEntry("RocketLauncher", 1f / 18f, 1, 1), new LootEntry("SilverCoin", 1.0f, 2, 4),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("TacticalSkeleton",
            [new LootEntry("TacticalShotgun", 1f / 12f, 1, 1),
             new LootEntry("SWATHelmet", 1f / 12f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("SkeletonSniper",
            [new LootEntry("RifleScope", 1f / 12f, 1, 1), new LootEntry("SniperRifle", 1f / 12f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4)]);
        mod.AddLootTable("Necromancer",
            [new LootEntry("ShadowbeamStaff", 0.05f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("RaggedCaster",
            [new LootEntry("SpectreStaff", 0.05f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("GiantCursedSkull",
            [new LootEntry("Nazar", 0.01f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("IceMimic",
            [new LootEntry("Extractinator", 1f / 20f, 1, 1), new LootEntry("ToySled", 1f / 20f, 1, 1),
             new LootEntry("Frostbrand", 0.25f, 1, 1), new LootEntry("IceBow", 0.25f, 1, 1),
             new LootEntry("FlowerofFrost", 0.25f, 1, 1), new LootEntry("HeavySling", 0.25f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 5), new LootEntry("CopperCoin", 1.0f, 40, 80)]);
        mod.AddLootTable("Lihzahrd",
            [new LootEntry("LizardEgg", 0.001f, 1, 1), new LootEntry("LunarTabletFragment", 1f / 7f, 1, 2),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("FlyingSnake",
            [new LootEntry("LizardEgg", 0.001f, 1, 1), new LootEntry("LunarTabletFragment", 1f / 7f, 1, 2),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("GiantFlyingFox",
            [new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("Werewolf",
            [new LootEntry("AdhesiveBandage", 0.01f, 1, 1), new LootEntry("MoonCharm", 1f / 60f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Clown",
            [new LootEntry("TrifoldMap", 0.01f, 1, 1), new LootEntry("KOCannon", 0.2f, 1, 1),
             new LootEntry("Bananarang", 0.1f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Wraith",
            [new LootEntry("FastClock", 0.01f, 1, 1), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("WanderingEye",
            [new LootEntry("SilverCoin", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 25, 55)]);

        // Ocean / Dungeon / Mummy / Cavern / Underworld / evil critter drops.
        mod.AddLootTable("PinkJellyfish",
            [new LootEntry("JellyfishNecklace", 0.01f, 1, 1), new LootEntry("Glowstick", 1.0f, 1, 4),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("AnglerFish",
            [new LootEntry("AdhesiveBandage", 0.01f, 1, 1), new LootEntry("RobotHat", 1f / 250f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("GreenJellyfish",
            [new LootEntry("Megaphone", 0.01f, 1, 1), new LootEntry("JellyfishNecklace", 0.01f, 1, 1),
             new LootEntry("Glowstick", 1.0f, 1, 4), new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("SeaSnail",
            [new LootEntry("PurpleMucos", 1.0f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("Squid",
            [new LootEntry("BlackInk", 1.0f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        mod.AddLootTable("FlyingFish",
            [new LootEntry("CarbonGuitar", 0.01f, 1, 1), new LootEntry("Glowstick", 1.0f, 1, 4),
             new LootEntry("CopperCoin", 1.0f, 5, 20)]);

        mod.AddLootTable("DungeonSlime",
            [new LootEntry("Gel", 1.0f, 1, 4), new LootEntry("GoldenKey", 1.0f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        foreach (string boneId in new[]
        {
            "RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword",
            "RustyArmoredBonesSwordNoArmor",
        })
            mod.AddLootTable(boneId,
                [new LootEntry("AdhesiveBandage", 0.01f, 1, 1), new LootEntry("BoneFeather", 1f / 300f, 1, 1),
                 new LootEntry("Keybrand", 1f / 200f, 1, 1), new LootEntry("MagnetSphere", 1f / 300f, 1, 1),
                 new LootEntry("MaceWhip", 1f / 200f, 1, 1),
                 new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("SilverCoin", 0.8f, 1, 2),
                 new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        foreach (string boneId in new[] { "BlueArmoredBones", "BlueArmoredBonesMace" })
            mod.AddLootTable(boneId,
                [new LootEntry("ArmorPolish", 0.01f, 1, 1), new LootEntry("Keybrand", 1f / 200f, 1, 1),
                 new LootEntry("MagnetSphere", 1f / 300f, 1, 1), new LootEntry("MaceWhip", 1f / 200f, 1, 1),
                 new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("SilverCoin", 0.8f, 1, 2),
                 new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        foreach (string boneId in new[] { "HellArmoredBones", "HellArmoredBonesSpikeShield" })
            mod.AddLootTable(boneId,
                [new LootEntry("Keybrand", 1f / 200f, 1, 1), new LootEntry("MagnetSphere", 1f / 300f, 1, 1),
                 new LootEntry("MaceWhip", 1f / 200f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3),
                 new LootEntry("SilverCoin", 0.9f, 1, 2), new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("DiabolistRed",
            [new LootEntry("InfernoFork", 0.05f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("DiabolistWhite",
            [new LootEntry("InfernoFork", 0.05f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("BoneLee",
            [new LootEntry("Tabi", 1f / 12f, 1, 1), new LootEntry("BlackBelt", 1f / 12f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 40, 80)]);
        mod.AddLootTable("DungeonSpirit",
            [new LootEntry("Ectoplasm", 1.0f, 1, 2), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("AngryBonesBig",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("ClothierVoodooDoll", 1f / 300f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("AngryBonesBigMuscle",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("ClothierVoodooDoll", 1f / 300f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("AngryBonesBigHelmet",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("ClothierVoodooDoll", 1f / 300f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 20, 50)]);

        mod.AddLootTable("Mummy",
            [new LootEntry("FastClock", 0.01f, 1, 1), new LootEntry("MummyMask", 1f / 75f, 1, 1),
             new LootEntry("MummyShirt", 1f / 75f, 1, 1), new LootEntry("MummyPants", 1f / 75f, 1, 1),
             new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("DarkMummy",
            [new LootEntry("Blindfold", 0.01f, 1, 1), new LootEntry("Megaphone", 0.01f, 1, 1),
             new LootEntry("DarkShard", 0.1f, 1, 1), new LootEntry("MummyMask", 1f / 75f, 1, 1),
             new LootEntry("MummyShirt", 1f / 75f, 1, 1), new LootEntry("MummyPants", 1f / 75f, 1, 1),
             new LootEntry("SilverCoin", 0.9f, 1, 2), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("LightMummy",
            [new LootEntry("TrifoldMap", 0.01f, 1, 1), new LootEntry("LightShard", 0.1f, 1, 1),
             new LootEntry("MummyMask", 1f / 75f, 1, 1), new LootEntry("MummyShirt", 1f / 75f, 1, 1),
             new LootEntry("MummyPants", 1f / 75f, 1, 1), new LootEntry("SilverCoin", 0.9f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);

        // ItemDropDatabase: RegisterToNPC(301, Common(5576, 10)) and RegisterToNPC(86, Common(526)).
        mod.AddLootTable("Raven",
            [new LootEntry("RavenFeather", 0.1f, 1, 1)]);
        mod.AddLootTable("Unicorn",
            [new LootEntry("UnicornHorn", 1.0f, 1, 1), new LootEntry("UnicornonaStick", 0.01f, 1, 1)]);

        mod.AddLootTable("UndeadMiner",
            [new LootEntry("BonePickaxe", 0.05f, 1, 1), new LootEntry("MiningHelmet", 0.05f, 1, 1),
             new LootEntry("Hook", 0.04f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("DoctorBones",
            [new LootEntry("ArchaeologistsHat", 1.0f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("GiantBat",
            [new LootEntry("TrifoldMap", 0.01f, 1, 1), new LootEntry("DepthMeter", 0.01f, 1, 1),
             new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("Lavabat",
            [new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 55), new LootEntry("SilverCoin", 0.4f, 1, 1)]);
        mod.AddLootTable("RedDevil",
            [new LootEntry("UnholyTrident", 1f / 30f, 1, 1), new LootEntry("FireFeather", 1f / 50f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 40, 80)]);
        mod.AddLootTable("VampireBat",
            [new LootEntry("BrokenBatWing", 1f / 40f, 1, 1), new LootEntry("BatMountItem", 0.025f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("AngryTrapper",
            [new LootEntry("Uzi", 0.01f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("BlackRecluse",
            [new LootEntry("SpiderFang", 0.5f, 1, 3), new LootEntry("PoisonStaff", 0.025f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("PossessedArmor",
            [new LootEntry("SilverCoin", 0.9f, 1, 2), new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("ZombieRaincoat",
            [new LootEntry("RainHat", 0.025f, 1, 1), new LootEntry("RainCoat", 0.025f, 1, 1),
             new LootEntry("Glowstick", 1.0f, 1, 4), new LootEntry("Shackle", 0.02f, 1, 1),
             new LootEntry("ZombieArm", 0.004f, 1, 1), new LootEntry("SpiffoPlush", 1f / 1500f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 35)]);

        foreach (string critterId in new[] { "CorruptGoldfish", "CrimsonGoldfish" })
            mod.AddLootTable(critterId,
                [new LootEntry("CopperCoin", 1.0f, 5, 20)]);
        mod.AddLootTable("CorruptBunny",
            [new LootEntry("BunnyHood", 1f / 75f, 1, 1), new LootEntry("CopperCoin", 1.0f, 5, 20)]);
        mod.AddLootTable("CrimsonBunny",
            [new LootEntry("BunnyHood", 1f / 75f, 1, 1), new LootEntry("CopperCoin", 1.0f, 5, 20)]);
        foreach (string penguinId in new[] { "CorruptPenguin", "CrimsonPenguin" })
            mod.AddLootTable(penguinId,
                [new LootEntry("PedguinHat", 1f / 150f, 1, 1), new LootEntry("PedguinShirt", 1f / 150f, 1, 1),
                 new LootEntry("PedguinPants", 1f / 150f, 1, 1), new LootEntry("CopperCoin", 1.0f, 5, 20)]);

        // Glowing Mushroom / Underground Desert / Hardmode Biome Mimic drops.
        mod.AddLootTable("ZombieMushroom",
            [new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("ZombieMushroomHat",
            [new LootEntry("CopperCoin", 1.0f, 18, 45)]);
        mod.AddLootTable("GiantFungiBulb",
            [new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("FungiSpore",
            [new LootEntry("CopperCoin", 1.0f, 1, 5)]);
        mod.AddLootTable("Spore",
            [new LootEntry("CopperCoin", 1.0f, 1, 5)]);

        mod.AddLootTable("WalkingAntlion",
            [new LootEntry("AntlionMandible", 1f / 3f, 1, 2), new LootEntry("AntlionClaw", 0.02f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("FlyingAntlion",
            [new LootEntry("AntlionMandible", 1f / 3f, 1, 2), new LootEntry("AntlionClaw", 0.02f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("LarvaeAntlion",
            [new LootEntry("AntlionMandible", 1f / 6f, 1, 1), new LootEntry("CopperCoin", 1.0f, 5, 20)]);
        mod.AddLootTable("GiantWalkingAntlion",
            [new LootEntry("AntlionMandible", 1f / 3f, 1, 2), new LootEntry("AntlionClaw", 0.02f, 1, 1),
             new LootEntry("SilverCoin", 0.6f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("GiantFlyingAntlion",
            [new LootEntry("AntlionMandible", 1f / 3f, 1, 2), new LootEntry("AntlionClaw", 0.02f, 1, 1),
             new LootEntry("SilverCoin", 0.6f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);

        mod.AddLootTable("DesertGhoul",
            [new LootEntry("AncientCloth", 0.1f, 1, 3), new LootEntry("SilverCoin", 0.4f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("DesertGhoulCorruption",
            [new LootEntry("CursedFlame", 1f / 3f, 1, 3), new LootEntry("AncientCloth", 0.1f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("SilverCoin", 0.5f, 1, 1), new LootEntry("DarkShard", 1f / 15f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("DesertGhoulCrimson",
            [new LootEntry("Ichor", 1f / 3f, 1, 3), new LootEntry("AncientCloth", 0.1f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("SilverCoin", 0.5f, 1, 1), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("DesertGhoulHallow",
            [new LootEntry("Crystallize", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("AncientCloth", 0.1f, 1, 1), new LootEntry("SilverCoin", 0.6f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("DesertLamiaLight",
            [new LootEntry("SunMask", 0.04f, 1, 1), new LootEntry("LamiaHat", 1f / 120f, 1, 1),
             new LootEntry("LamiaShirt", 1f / 120f, 1, 1), new LootEntry("LamiaPants", 1f / 120f, 1, 1),
             new LootEntry("SnakeBand", 0.025f, 1, 1),
             new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("DesertLamiaDark",
            [new LootEntry("MoonMask", 0.04f, 1, 1), new LootEntry("LamiaHat", 1f / 120f, 1, 1),
             new LootEntry("LamiaShirt", 1f / 120f, 1, 1), new LootEntry("LamiaPants", 1f / 120f, 1, 1),
             new LootEntry("SnakeBand", 0.025f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("DesertScorpionWalk",
            [new LootEntry("SilverCoin", 0.8f, 1, 1), new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("DesertScorpionWall",
            [new LootEntry("SilverCoin", 0.8f, 1, 1), new LootEntry("CopperCoin", 1.0f, 35, 75)]);

        mod.AddLootTable("BigMimicCorruption",
            [new LootEntry("ClingerStaff", 0.2f, 1, 1), new LootEntry("ChainGuillotines", 0.2f, 1, 1),
             new LootEntry("DartRifle", 0.2f, 1, 1), new LootEntry("WormHook", 0.2f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("GreaterHealingPotion", 1.0f, 5, 10), new LootEntry("GreaterManaPotion", 1.0f, 5, 15),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 50, 90)]);
        mod.AddLootTable("BigMimicCrimson",
            [new LootEntry("FetidBaghnakhs", 0.2f, 1, 1), new LootEntry("DartPistol", 0.2f, 1, 1),
             new LootEntry("SoulDrain", 0.2f, 1, 1), new LootEntry("TendonHook", 0.2f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("GreaterHealingPotion", 1.0f, 5, 10), new LootEntry("GreaterManaPotion", 1.0f, 5, 15),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 50, 90)]);
        mod.AddLootTable("BigMimicHallow",
            [new LootEntry("FlyingKnife", 0.2f, 1, 1), new LootEntry("CrystalVileShard", 0.2f, 1, 1),
             new LootEntry("DaedalusStormbow", 0.2f, 1, 1), new LootEntry("IlluminantHook", 0.2f, 1, 1),
             new LootEntry("AmmoCycler4", 0.2f, 1, 1),
             new LootEntry("Crystallize", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("GreaterHealingPotion", 1.0f, 5, 10), new LootEntry("GreaterManaPotion", 1.0f, 5, 15),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 50, 90)]);
        mod.AddLootTable("BigMimicJungle",
            [new LootEntry("GelBalloon", 1f / 3f, 69, 69), new LootEntry("StinkPotion", 1f / 3f, 5, 10),
             new LootEntry("AngelStatue", 1f / 3f, 1, 1), new LootEntry("Coal", 1f / 3f, 1, 1),
             new LootEntry("GoldenShower", 1f / 3f, 1, 1), new LootEntry("RedPotion", 1f / 3f, 3, 5),
             new LootEntry("WaterGun", 1f / 3f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 50, 90)]);

        mod.AddLootTable("Mothron",
            [new LootEntry("BrokenHeroSword", 0.25f, 1, 1), new LootEntry("WingsofEvil", 1f / 15f, 1, 1),
             // ItemDropDatabase.RegisterEclipse: Plantera-defeated Mothron 1/3 The Eye of Cthulhu (3292).
             new LootEntry("TheEyeOfCthulhu", 1f / 3f, 1, 1, BossDefeated: "Plantera"),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("WyvernHead",
            [new LootEntry("SoulofFlight", 1.0f, 5, 10)]);
        mod.AddLootTable("DeadlySphere",
            [new LootEntry("DeadlySphereStaff", 1f / 30f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Nailhead",
            [new LootEntry("NailGun", 0.04f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Psycho",
            [new LootEntry("PsychoKnife", 0.025f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Reaper",
            [new LootEntry("DeathSickle", 0.025f, 1, 1), new LootEntry("Requiem", 1f / 60f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("Butcher",
            [new LootEntry("ButchersChainsaw", 0.025f, 1, 1), new LootEntry("ButcherMask", 1f / 50f, 1, 1),
             new LootEntry("AMachineforTerrarians", 1f / 60f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);

        mod.AddLootTable("Crawdad",
            [new LootEntry("DepthMeter", 1f / 80f, 1, 1), new LootEntry("Rally", 1f / 15f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("Crawdad2",
            [new LootEntry("DepthMeter", 1f / 80f, 1, 1), new LootEntry("Rally", 1f / 15f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("GiantShelly",
            [new LootEntry("DepthMeter", 1f / 80f, 1, 1), new LootEntry("Rally", 1f / 15f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("GiantShelly2",
            [new LootEntry("DepthMeter", 1f / 80f, 1, 1), new LootEntry("Rally", 1f / 15f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        foreach (string salamanderId in new[]
        {
            "Salamander", "Salamander2", "Salamander3", "Salamander4", "Salamander5",
            "Salamander6", "Salamander7", "Salamander8", "Salamander9",
        })
            mod.AddLootTable(salamanderId,
                [new LootEntry("DepthMeter", 1f / 80f, 1, 1), new LootEntry("Rally", 1f / 15f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 10, 30)]);

        // Classic Dungeon / biome / rare enemies and visual variants.
        mod.AddLootTable("BlueArmoredBonesNoPants",
            [new LootEntry("ArmorPolish", 0.01f, 1, 1), new LootEntry("BoneFeather", 1f / 300f, 1, 1),
             new LootEntry("Keybrand", 1f / 200f, 1, 1), new LootEntry("MagnetSphere", 1f / 300f, 1, 1),
             new LootEntry("MaceWhip", 1f / 200f, 1, 1),
             new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("BlueArmoredBonesSword",
            [new LootEntry("ArmorPolish", 0.01f, 1, 1), new LootEntry("BoneFeather", 1f / 300f, 1, 1),
             new LootEntry("Keybrand", 1f / 200f, 1, 1), new LootEntry("MagnetSphere", 1f / 300f, 1, 1),
             new LootEntry("MaceWhip", 1f / 200f, 1, 1),
             new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("HellArmoredBonesMace",
            [new LootEntry("BoneFeather", 1f / 300f, 1, 1), new LootEntry("Keybrand", 1f / 200f, 1, 1),
             new LootEntry("MagnetSphere", 1f / 300f, 1, 1), new LootEntry("MaceWhip", 1f / 200f, 1, 1),
             new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("SilverCoin", 0.9f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("HellArmoredBonesSword",
            [new LootEntry("BoneFeather", 1f / 300f, 1, 1), new LootEntry("Keybrand", 1f / 200f, 1, 1),
             new LootEntry("MagnetSphere", 1f / 300f, 1, 1), new LootEntry("MaceWhip", 1f / 200f, 1, 1),
             new LootEntry("Bone", 1.0f, 1, 3), new LootEntry("SilverCoin", 0.9f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("RaggedCasterOpenCoat",
            [new LootEntry("SpectreStaff", 0.05f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);
        mod.AddLootTable("NecromancerArmored",
            [new LootEntry("ShadowbeamStaff", 0.05f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 35, 75)]);

        mod.AddLootTable("CorruptSlime",
            [new LootEntry("Gel", 1.0f, 2, 4), new LootEntry("Blindfold", 0.01f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("Arapaima",
            [new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("Tim",
            [new LootEntry("WizardHat", 1.0f, 1, 1), new LootEntry("CopperCoin", 1.0f, 25, 55)]);
        mod.AddLootTable("LostGirl",
            [new LootEntry("MetalDetector", 0.5f, 1, 1), new LootEntry("CopperCoin", 1.0f, 5, 20)]);
        mod.AddLootTable("Nymph",
            [new LootEntry("MetalDetector", 0.5f, 1, 1), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("AngryNimbus",
            [new LootEntry("NimbusRod", 1f / 15f, 1, 1), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 30, 60)]);
        mod.AddLootTable("CochinealBeetle",
            [new LootEntry("RedHusk", 1.0f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        mod.AddLootTable("CyanBeetle",
            [new LootEntry("CyanHusk", 1.0f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        mod.AddLootTable("LacBeetle",
            [new LootEntry("VioletHusk", 1.0f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        foreach (string hornetId in new[]
        {
            "HornetFatty", "HornetHoney", "HornetLeafy", "HornetSpikey", "HornetStingy",
        })
            mod.AddLootTable(hornetId,
                [new LootEntry("Stinger", 1f / 3f, 1, 1), new LootEntry("Bezoar", 0.01f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("JungleCreeperWall",
            [new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("BlackRecluseWall",
            [new LootEntry("SpiderFang", 0.5f, 1, 3), new LootEntry("PoisonStaff", 0.025f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("BloodFeeder",
            [new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("BloodJelly",
            [new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        mod.AddLootTable("LihzahrdCrawler",
            [new LootEntry("LizardEgg", 0.001f, 1, 1), new LootEntry("LunarTabletFragment", 1f / 7f, 1, 2),
             new LootEntry("SilverCoin", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("BeeSmall",
            [new LootEntry("CopperCoin", 1.0f, 2, 8)]);

        foreach (string zombieId in new[]
        {
            "BaldZombie", "FemaleZombie", "SlimedZombie", "SwampZombie", "TwiggyZombie",
            "ZombieDoctor", "ZombieSuperman", "ZombiePixie", "ZombieXmas", "ZombieSweater",
        })
            mod.AddLootTable(zombieId,
                [new LootEntry("Shackle", 0.02f, 1, 1), new LootEntry("ZombieArm", 0.004f, 1, 1),
                 new LootEntry("SpiffoPlush", 1f / 1500f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 10, 35)]);
        mod.AddLootTable("PincushionZombie",
            [new LootEntry("WoodenArrow", 1.0f, 1, 9), new LootEntry("Shackle", 0.02f, 1, 1),
             new LootEntry("ZombieArm", 0.004f, 1, 1), new LootEntry("SpiffoPlush", 1f / 1500f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 35)]);
        foreach (string snowZombieId in new[] { "ZombieEskimo", "ArmedZombieEskimo" })
            mod.AddLootTable(snowZombieId,
                [new LootEntry("EskimoHood", 0.0333f, 1, 1), new LootEntry("EskimoCoat", 0.0333f, 1, 1),
                 new LootEntry("EskimoPants", 0.0333f, 1, 1), new LootEntry("Shackle", 0.02f, 1, 1),
                 new LootEntry("ZombieArm", 0.004f, 1, 1), new LootEntry("SpiffoPlush", 1f / 1500f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 10, 35)]);

        foreach (string skeletonId in new[]
        {
            "HeadacheSkeleton", "MisassembledSkeleton", "PantlessSkeleton", "SkeletonTopHat",
            "SkeletonAstonaut", "SkeletonAlien", "BoneThrowingSkeleton2",
            "BoneThrowingSkeleton3", "BoneThrowingSkeleton4",
        })
            mod.AddLootTable(skeletonId,
                [new LootEntry("BoneSword", 0.005f, 1, 1), new LootEntry("Hook", 0.04f, 1, 1),
                 new LootEntry("Skull", 0.002f, 1, 1), new LootEntry("Bone", 1.0f, 1, 3),
                 new LootEntry("CopperCoin", 1.0f, 15, 40)]);

        foreach (string eyeId in new[]
        {
            "CataractEye", "SleepyEye", "DialatedEye", "GreenEye", "PurpleEye",
            "DemonEyeOwl", "DemonEyeSpaceship",
        })
            mod.AddLootTable(eyeId,
                [new LootEntry("Lens", 0.3333f, 1, 1), new LootEntry("BlackLens", 0.01f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 10, 30)]);

        // Frost Legion, special slimes, armed zombies and desert/special variants.
        foreach (string coinOnlyId in new[]
        {
            "SnowmanGangsta", "MisterStabby", "SnowBalla", "Tumbleweed", "Gnome",
            "Dandelion", "Orca", "MaggotZombie", "MossZombie", "DemonTaxCollector",
        })
            mod.AddLootTable(coinOnlyId,
                [new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        // ItemDropDatabase npcNetIds15 includes TorchZombie (590), ArmedTorchZombie (591)
        // and ArmedZombiePincussion..Cenx (432..436): shared SpiffoPlush 1/1500 drop.
        foreach (string armedZombieId in new[]
        {
            "TorchZombie", "ArmedTorchZombie",
            "ArmedZombiePincussion", "ArmedZombieSlimed", "ArmedZombieSwamp",
            "ArmedZombieTwiggy", "ArmedZombieCenx",
        })
            mod.AddLootTable(armedZombieId,
                [new LootEntry("SpiffoPlush", 1f / 1500f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        // ItemDropDatabase.RegisterMiscDrops: RegisterToMultipleNPCs(Common(319, 8), 542..545).
        foreach (string sandSharkId in new[] { "SandShark", "SandsharkCorrupt", "SandsharkCrimson", "SandsharkHallow" })
            mod.AddLootTable(sandSharkId,
                [new LootEntry("SharkFin", 1f / 8f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("LibrarianSkeleton",
            [new LootEntry("BoneWand", 1f / 250f, 1, 1), new LootEntry("TallyCounter", 0.01f, 1, 1), new LootEntry("GoldenKey", 1f / 65f, 1, 1), new LootEntry("ClothierVoodooDoll", 1f / 300f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("RockGolem",
            [new LootEntry("RockGolemHead", 1f / 3f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("GraniteFlyer",
            [new LootEntry("SnappingStone", 1f / 80f, 1, 1), new LootEntry("Geode", 1f / 20f, 1, 1),
             new LootEntry("Granite", 1f, 5, 10), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("DesertBeast",
            [new LootEntry("AncientHorn", 1f / 50f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("DesertDjinn",
            [new LootEntry("DjinnLamp", 1f / 40f, 1, 1), new LootEntry("DjinnsCurse", 1f / 30f, 1, 1),
             new LootEntry("EaterOfLife", 1f / 200f, 1, 1, ExpertChance: 1f / 150f),
             new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        foreach (string slimeId in new[]
        {
            "SlimeMasked", "SlimeSpiked", "SandSlime", "GoldenSlime", "ShimmerSlime",
        })
            mod.AddLootTable(slimeId,
                [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("CopperCoin", 1.0f, 8, 25)]);
        mod.AddLootTable("UmbrellaSlime",
            [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("UmbrellaHat", 1f / 45f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 8, 25)]);
        foreach (string ribbonSlimeId in new[]
        {
            "SlimeRibbonWhite", "SlimeRibbonYellow", "SlimeRibbonGreen", "SlimeRibbonRed",
        })
            mod.AddLootTable(ribbonSlimeId,
                [new LootEntry("Gel", 1.0f, 1, 2), new LootEntry("GiantBow", 1f / 20f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 8, 25)]);
        mod.AddLootTable("BloodCrawlerWall",
            [new LootEntry("TentacleSpike", 1f / 525f, 1, 1),
             new LootEntry("Vertebrae", 1f / 3f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 30)]);

        mod.AddLootTable("BloodMummy",
            [new LootEntry("Blindfold", 0.01f, 1, 1), new LootEntry("DarkShard", 0.1f, 1, 1),
             new LootEntry("MummyMask", 1f / 75f, 1, 1), new LootEntry("MummyShirt", 1f / 75f, 1, 1),
             new LootEntry("MummyPants", 1f / 75f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("SandElemental",
            [new LootEntry("AncientBattleArmorMaterial", 1.0f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 55)]);

        // Remaining event / cultist / Mothron / special mimic enemies.
        foreach (string coinSpecialId in new[]
        {
            "HoppinJack", "Ghost", "Sharkron", "Sharkron2", "ChatteringTeethBomb",
            "CultistArcherBlue", "CultistArcherWhite", "CultistDevote", "MothronEgg",
            "MothronSpawn", "AncientCultistSquidhead", "BoundTownSlimeOld",
            "BoundTownSlimePurple", "StatueMimic", "WaterBoltMimic",
        })
            mod.AddLootTable(coinSpecialId,
                [new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("Slimer",
            [new LootEntry("Gel", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 20, 50)]);

        // Remaining standalone hazard/servant/event enemies.
        // Vanilla ItemDropDatabase has no coin drops for these; CopperCoin ranges are
        // the project's simplified currency placeholder. Meteor Head keeps its vanilla
        // 1/50 Meteorite and 1/100 The Sea of Silence (5486) drops.
        mod.AddLootTable("MeteorHead",
            [new LootEntry("Meteorite", 0.02f, 1, 1), new LootEntry("TheSeaOfSilence", 1f / 100f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        // ItemDropDatabase.RegisterWeirdRules: NormalvsExpert(5488/5489, 200, 150).
        // ItemDropDatabase lines 1027-1029: 4428 PigronMinecart 1/100,
        // 4613 KitePigron 1/25 while windy, 5096 HamBat 1/25 (1/10 DontStarveIsUp not modeled).
        LootEntry[] PigronDrops(string biomeRare) =>
            [NormalvsExpert(biomeRare, 200, 150),
             new LootEntry("PigronMinecart", 1f / 100f, 1, 1),
             new LootEntry("KitePigron", 1f / 25f, 1, 1, WindyOnly: true),
             new LootEntry("HamBat", 1f / 25f, 1, 1)];
        mod.AddLootTable("PigronHallow", PigronDrops("Crystallize"));
        mod.AddLootTable("PigronCorruption", PigronDrops("EaterOfLife"));
        mod.AddLootTable("PigronCrimson", PigronDrops("EaterOfLife"));
        mod.AddLootTable("SeekerHead", [NormalvsExpert("EaterOfLife", 200, 150)]);
        foreach (string soloId in new[]
        {
            "ServantofCthulhu", "BurningSphere", "ChaosBall", "WaterSphere",
            "SpikeBall", "BlazingWheel", "VileSpit", "TruffleWormDigger", "CultistTablet",
            "SolarFlare", "SolarGoop", "DD2AttackerTest", "DD2SkeletonT3", "WindyBalloon",
            "ExplosiveBunny", "ChaosBallTim", "VileSpitEaterOfWorlds",
        })
            mod.AddLootTable(soloId,
                [new LootEntry("CopperCoin", 1.0f, 5, 25)]);

        mod.AddLootTable("GoblinPeon",
            [new LootEntry("Harpoon", 1f / 200f, 1, 1), new LootEntry("SpikyBall", 0.5f, 1, 5),
             new LootEntry("CopperCoin", 1.0f, 15, 40), new LootEntry("SilverCoin", 0.4f, 1, 1)]);
        mod.AddLootTable("GoblinThief",
            [new LootEntry("Harpoon", 1f / 200f, 1, 1), new LootEntry("SpikyBall", 0.5f, 1, 5),
             new LootEntry("CopperCoin", 1.0f, 10, 35), new LootEntry("SilverCoin", 0.35f, 1, 1)]);
        mod.AddLootTable("GoblinWarrior",
            [new LootEntry("Harpoon", 1f / 200f, 1, 1), new LootEntry("SpikyBall", 0.5f, 1, 5),
             new LootEntry("SilverCoin", 0.9f, 1, 2), new LootEntry("IronOre", 0.5f, 1, 2)]);
        mod.AddLootTable("GoblinArcher",
            [new LootEntry("Harpoon", 1f / 200f, 1, 1), new LootEntry("SpikyBall", 0.5f, 1, 5),
             new LootEntry("CopperCoin", 1.0f, 20, 45), new LootEntry("WoodenArrow", 0.6f, 5, 12)]);

        mod.AddLootTable("EyeOfCthulhu",
            [new LootEntry("GoldCoin", 1.0f, 3, 5), new LootEntry("LesserHealingPotion", 1.0f, 5, 10),
             new LootEntry("WoodenArrow", 1.0f, 20, 40), new LootEntry("EyeMask", 0.142857f, 1, 1),
             new LootEntry("Binoculars", 0.025f, 1, 1), new LootEntry("UnholyArrow", 1.0f, 20, 50),
             new LootEntry("DemoniteOre", 1.0f, 30, 90, "Corruption"), new LootEntry("CrimtaneOre", 1.0f, 30, 90, "Crimson"),
             new LootEntry("CorruptSeeds", 1.0f, 1, 3, "Corruption"), new LootEntry("CrimsonSeeds", 1.0f, 1, 3, "Crimson"),
             new LootEntry("EyeofCthulhuTrophy", 0.1f, 1, 1)]);

        mod.AddLootTable("KingSlime",
            [new LootEntry("GoldCoin", 1.0f, 1, 3), new LootEntry("Gel", 1.0f, 25, 45),
             new LootEntry("LesserHealingPotion", 1.0f, 5, 10),
             new LootEntry("SlimySaddle", 0.25f, 1, 1), new LootEntry("KingSlimeMask", 0.142857f, 1, 1),
             new LootEntry("SlimeHook", 0.3333f, 1, 1), new LootEntry("SlimeGun", 0.3333f, 1, 1),
             new LootEntry("SlimeStaff", 0.0333f, 1, 1), new LootEntry("Solidifier", 1.0f, 1, 1),
             new LootEntry("KingSlimeTrophy", 0.1f, 1, 1)]);

        mod.AddLootTable("EaterOfWorlds",
            [new LootEntry("GoldCoin", 1.0f, 3, 6), new LootEntry("LesserHealingPotion", 1.0f, 5, 10),
             new LootEntry("Obsidian", 1.0f, 8, 16), new LootEntry("DemoniteOre", 1.0f, 20, 60),
             new LootEntry("ShadowScale", 1.0f, 5, 12), new LootEntry("EatersBone", 0.05f, 1, 1),
             new LootEntry("EaterMask", 0.142857f, 1, 1), new LootEntry("EaterofWorldsTrophy", 0.1f, 1, 1)]);

        mod.AddLootTable("Skeletron",
            [new LootEntry("GoldCoin", 1.0f, 5, 8), new LootEntry("LesserHealingPotion", 1.0f, 5, 15),
             new LootEntry("SkeletronMask", 0.142857f, 1, 1), new LootEntry("SkeletronHand", 0.142857f, 1, 1),
             new LootEntry("BookofSkulls", 0.142857f, 1, 1), new LootEntry("SkeletronTrophy", 0.1f, 1, 1)]);

        mod.AddLootTable("WallOfFlesh",
            [new LootEntry("GoldCoin", 1.0f, 8, 12), new LootEntry("LesserHealingPotion", 1.0f, 8, 15),
             new LootEntry("Pwnhammer", 1.0f, 1, 1), new LootEntry("FleshMask", 0.142857f, 1, 1),
             new LootEntry("WallofFleshTrophy", 0.1f, 1, 1),
             new LootEntry("WarriorEmblem", 0.25f, 1, 1), new LootEntry("RangerEmblem", 0.25f, 1, 1),
             new LootEntry("SorcererEmblem", 0.25f, 1, 1), new LootEntry("SummonerEmblem", 0.25f, 1, 1),
             new LootEntry("BreakerBlade", 0.25f, 1, 1), new LootEntry("ClockworkAssaultRifle", 0.25f, 1, 1),
             new LootEntry("LaserRifle", 0.25f, 1, 1), new LootEntry("FireWhip", 0.25f, 1, 1),
             new LootEntry("SoulofLight", 1.0f, 10, 15), new LootEntry("SoulofNight", 1.0f, 10, 15)]);

        mod.AddLootTable("BrainOfCthulhu",
            [new LootEntry("CrimtaneOre", 1.0f, 40, 90), new LootEntry("TissueSample", 1.0f, 1, 3),
             new LootEntry("BrainMask", 0.07f, 1, 1), new LootEntry("BoneRattle", 0.20f, 1, 1),
             new LootEntry("BrainofCthulhuTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("QueenBee",
            [new LootEntry("BeeGun", 0.34f, 1, 1), new LootEntry("BeeKeeper", 0.33f, 1, 1), new LootEntry("BeesKnees", 0.33f, 1, 1),
             new LootEntry("HoneyComb", 0.33f, 1, 1), new LootEntry("Nectar", 0.067f, 1, 1),
             new LootEntry("HoneyedGoggles", 0.05f, 1, 1), new LootEntry("QueenOfBees", 0.067f, 1, 1),
             new LootEntry("HiveWand", 0.33f, 1, 1), new LootEntry("BeeWax", 1.0f, 17, 30),
             new LootEntry("BeeMask", 0.07f, 1, 1), new LootEntry("Beenade", 0.25f, 10, 30),
             new LootEntry("QueenBeeTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("Retinazer",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofSight", 1.0f, 25, 40),
             new LootEntry("TwinMask", 0.07f, 1, 1), new LootEntry("RetinazerTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("Spazmatism",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofSight", 1.0f, 25, 40),
             new LootEntry("TwinMask", 0.07f, 1, 1), new LootEntry("SpazmatismTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("TheDestroyer",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofMight", 1.0f, 25, 40),
             new LootEntry("DestroyerMask", 0.07f, 1, 1), new LootEntry("DestroyerTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("SkeletronPrime",
            [new LootEntry("HallowedBar", 1.0f, 15, 30), new LootEntry("SoulofFright", 1.0f, 25, 40),
             new LootEntry("SkeletronPrimeMask", 0.07f, 1, 1), new LootEntry("SkeletronPrimeTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("Plantera",
            [new LootEntry("TempleKey", 1.0f, 1, 1), new LootEntry("Seedling", 0.067f, 1, 1),
             new LootEntry("TheAxe", 0.05f, 1, 1), new LootEntry("PygmyStaff", 0.25f, 1, 1),
             new LootEntry("ThornHook", 0.10f, 1, 1), new LootEntry("Seedler", 0.15f, 1, 1),
             new LootEntry("FlowerPow", 0.125f, 1, 1), new LootEntry("PlanteraMask", 0.07f, 1, 1),
             new LootEntry("PlanteraTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("Golem",
            [new LootEntry("Picksaw", 0.25f, 1, 1), new LootEntry("Stynger", 0.125f, 1, 1),
             new LootEntry("PossessedHatchet", 0.125f, 1, 1), new LootEntry("SunStone", 0.125f, 1, 1),
             new LootEntry("EyeoftheGolem", 0.125f, 1, 1), new LootEntry("HeatRay", 0.125f, 1, 1),
             new LootEntry("StaffofEarth", 0.125f, 1, 1), new LootEntry("GolemFist", 0.125f, 1, 1),
             new LootEntry("MobiusStrip", 1f / 6f, 1, 1, NotExpertOnly: true),
             new LootEntry("BeetleHusk", 1.0f, 4, 8), new LootEntry("GolemMask", 0.07f, 1, 1),
             new LootEntry("GolemTrophy", 0.1f, 1, 1)]);
        mod.AddLootTable("LunaticCultist",
            [new LootEntry("LunarCraftingStation", 1.0f, 1, 1), new LootEntry("BossMaskCultist", 0.07f, 1, 1),
             new LootEntry("AncientCultistTrophy", 0.1f, 1, 1)]);

        // Direct ItemDropDatabase drops wired from missing 1.4.5.8 enemy rules
        // (classic-mode probabilities; Expert extra rerolls are approximated).
        mod.AddLootTable("CreatureFromTheDeep",
            [new LootEntry("NeptunesShell", 1f / 50f, 1, 1), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
        mod.AddLootTable("Eyezor",
            [new LootEntry("Eyezorhead", 1f / 15f, 1, 1), new LootEntry("OcularResonance", 1f / 15f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("ThePossessed",
            [new LootEntry("ThisIsGettingOutOfHand", 1f / 60f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("SwampThing",
            [new LootEntry("Buddies", 1f / 450f, 1, 1), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("Frankenstein",
            [new LootEntry("Buddies", 1f / 450f, 1, 1), new LootEntry("SilverCoin", 0.8f, 1, 2),
             new LootEntry("CopperCoin", 1.0f, 25, 60)]);
        mod.AddLootTable("Fritz",
            [new LootEntry("MidnightSun", 1f / 60f, 1, 1), new LootEntry("SilverCoin", 1.0f, 1, 3),
             new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("DrManFly",
            [new LootEntry("ToxicFlask", 1f / 40f, 1, 1), new LootEntry("DrManFlyMask", 1f / 50f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("GoblinSummoner",
            [new LootEntry("ShadowFlameBow", 1f / 6f, 1, 1),
             new LootEntry("ShadowFlameHexDoll", 1f / 6f, 1, 1),
             new LootEntry("ShadowFlameKnife", 1f / 6f, 1, 1),
             new LootEntry("SilverCoin", 1.0f, 2, 4), new LootEntry("CopperCoin", 1.0f, 40, 80)]);
        mod.AddLootTable("Medusa",
            [new LootEntry("MedusaHead", 1f / 25f, 1, 1), new LootEntry("PocketMirror", 1f / 20f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("CaveBat",
            [new LootEntry("ChainKnife", 1f / 250f, 1, 1), new LootEntry("BatBat", 1f / 300f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        mod.AddLootTable("FireImp",
            [new LootEntry("ObsidianRose", 1f / 20f, 1, 1), new LootEntry("PlumbersHat", 1f / 250f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("Harpy",
            [new LootEntry("GiantHarpyFeather", 1f / 150f, 1, 1), new LootEntry("Feather", 0.5f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 15, 40)]);
        mod.AddLootTable("Mimic",
            [new LootEntry("DualHook", 1f / 6f, 1, 1, HardmodeOnly: true),
             new LootEntry("MagicDagger", 1f / 6f, 1, 1, HardmodeOnly: true),
             new LootEntry("PhilosophersStone", 1f / 6f, 1, 1, HardmodeOnly: true),
             new LootEntry("TitanGlove", 1f / 6f, 1, 1, HardmodeOnly: true),
             new LootEntry("StarCloak", 1f / 6f, 1, 1, HardmodeOnly: true),
             new LootEntry("CrossNecklace", 1f / 6f, 1, 1, HardmodeOnly: true),
             // ItemDropDatabase RegisterMimic classic pool OneFromOptions(49, 50, 53, 54, 5011, 975):
             // only Mace is registered; 1/6 preserves its per-kill vanilla probability.
             new LootEntry("Mace", 1f / 6f, 1, 1, NotHardmodeOnly: true),
             new LootEntry("SilverCoin", 1.0f, 1, 3), new LootEntry("CopperCoin", 1.0f, 30, 70)]);
        mod.AddLootTable("TheGroom",
            [new LootEntry("TopHat", 1f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("TheBride",
            [new LootEntry("TheBrideHat", 1f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 30)]);
        mod.AddLootTable("GreekSkeleton",
            [new LootEntry("Javelin", 0.5f, 40, 80), new LootEntry("Gladius", 1f / 20f, 1, 1),
             new LootEntry("GladiatorHelmet", 1f / 21f, 1, 1),
             new LootEntry("GladiatorBreastplate", 1f / 21f, 1, 1),
             new LootEntry("GladiatorLeggings", 1f / 21f, 1, 1),
             new LootEntry("CopperCoin", 1.0f, 20, 50)]);
        foreach (string wormId in new[] { "DevourerHead", "DevourerBody", "DevourerTail" })
            mod.AddLootTable(wormId,
                [new LootEntry("WormTooth", 1f, 3, 8), new LootEntry("TentacleSpike", 1f / 525f, 1, 1),
                 new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        foreach (string wormId in new[]
                 {
                     "GiantWormHead", "GiantWormBody", "GiantWormTail",
                     "DiggerHead", "DiggerBody", "DiggerTail",
                 })
            mod.AddLootTable(wormId,
                [new LootEntry("WhoopieCushion", 1f / 50f, 1, 1), new LootEntry("CopperCoin", 1.0f, 10, 25)]);
        foreach (string bloodId in new[] { "Drippler", "BloodZombie" })
            mod.AddLootTable(bloodId,
                [new LootEntry("SharkToothNecklace", 1f / 150f, 1, 1),
                 new LootEntry("SilverCoin", 0.8f, 1, 2), new LootEntry("CopperCoin", 1.0f, 20, 45)]);
        mod.AddLootTable("GraniteGolem",
            [new LootEntry("Granite", 1f, 5, 10), new LootEntry("CopperCoin", 1.0f, 20, 55)]);
    }
}
