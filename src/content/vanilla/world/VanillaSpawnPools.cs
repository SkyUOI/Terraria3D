using Terraria3D.entities.spawning;

namespace Terraria3D.content.vanilla.world;

/// <summary>Biome, day/night and depth-layer spawn pools.</summary>
internal static class VanillaSpawnPools
{
    public static void SetupContent(TerrariaMod mod)
    {
        // ---- Surface: Forest ---------------------------------------------
        mod.AddSpawnPool("ForestDay", new SpawnPool(
            ("GreenSlime", 0.5f),
            ("BlueSlime", 0.3f),
            ("GoblinScout", 0.05f),
            ("UmbrellaSlime", 0.02f), ("Gnome", 0.015f), ("Dandelion", 0.02f),
            ("BoundTownSlimePurple", 0.005f), ("WindyBalloon", 0.003f), ("ExplosiveBunny", 0.003f)));

        mod.AddSpawnPool("ForestNight", new SpawnPool(
            ("Zombie", 0.42f),
            ("DemonEye", 0.35f),
            ("GreenSlime", 0.1f),
            ("BlueSlime", 0.1f),
            ("ZombieRaincoat", 0.03f),
            ("ArmedZombie", 0.03f),
            ("AngryNimbus", 0.02f),
            ("CataractEye", 0.008f), ("SleepyEye", 0.008f), ("DialatedEye", 0.008f),
            ("GreenEye", 0.008f), ("PurpleEye", 0.008f), ("DemonEyeOwl", 0.008f),
            ("DemonEyeSpaceship", 0.008f),
            ("BaldZombie", 0.008f), ("FemaleZombie", 0.008f), ("PincushionZombie", 0.008f),
            ("SlimedZombie", 0.008f), ("SwampZombie", 0.008f), ("TwiggyZombie", 0.008f),
            ("ZombieDoctor", 0.008f), ("ZombieSuperman", 0.008f), ("ZombiePixie", 0.008f),
            ("ZombieXmas", 0.008f), ("ZombieSweater", 0.008f),
            ("UmbrellaSlime", 0.02f),
            ("SlimeMasked", 0.008f), ("SlimeRibbonWhite", 0.008f), ("SlimeRibbonYellow", 0.008f),
            ("SlimeRibbonGreen", 0.008f), ("SlimeRibbonRed", 0.008f),
            ("ArmedZombiePincussion", 0.006f), ("ArmedZombieSlimed", 0.006f),
            ("ArmedZombieSwamp", 0.006f), ("ArmedZombieTwiggy", 0.006f), ("ArmedZombieCenx", 0.006f),
            ("TorchZombie", 0.008f), ("ArmedTorchZombie", 0.008f),
            ("MaggotZombie", 0.008f), ("MossZombie", 0.008f),
            ("HoppinJack", 0.01f), ("Ghost", 0.01f), ("ChatteringTeethBomb", 0.01f),
            ("MothronEgg", 0.01f), ("MothronSpawn", 0.01f),
            ("ServantofCthulhu", 0.003f), ("SolarFlare", 0.003f), ("SolarGoop", 0.003f)));

        // ---- Surface: Graveyard mini-biome --------------------------------
        // Vanilla NPC.SpawnAnNPC surface branch (ZoneGraveyard). Weights are the
        // exact sequential-roll probabilities averaged across the 8 moon phases:
        // 1/12 Raven -> 1/30 Ghost -> 1/10 Hoppin' Jack (hardmode) -> 1/6 or
        // (moonPhase 4) 7/12 demon-eye/zombie branch -> 1/300 The Groom ->
        // 1/300 The Bride -> night-only hardmode Werewolf (full moon) and
        // Possessed Armor -> 1/30 Moss Zombie -> 1/20 Maggot Zombie ->
        // 1/12 Torch Zombie -> final zombie. Graveyard daytime uses the same
        // night enemy branch as vanilla; hardmode night differs by the two
        // night-only enemies. Friendly Maggot/Rat critters are spawned by
        // SpawnManager (1/10 surface roll + the town-NPC spawnFriendly branch).
        mod.AddSpawnPool("GraveyardDay", new SpawnPool(
            ("Zombie", 0.67580f), ("DemonEye", 0.09692f), ("Raven", 0.08333f),
            ("TorchZombie", 0.05263f), ("MaggotZombie", 0.03324f), ("Ghost", 0.03056f),
            ("MossZombie", 0.02292f), ("TheGroom", 0.00231f), ("TheBride", 0.00230f)));
        mod.AddSpawnPool("GraveyardNight", new SpawnPool(
            ("Zombie", 0.67580f), ("DemonEye", 0.09692f), ("Raven", 0.08333f),
            ("TorchZombie", 0.05263f), ("MaggotZombie", 0.03324f), ("Ghost", 0.03056f),
            ("MossZombie", 0.02292f), ("TheGroom", 0.00231f), ("TheBride", 0.00230f)));
        mod.AddSpawnPool("GraveyardHardmodeDay", new SpawnPool(
            ("Zombie", 0.57914f), ("HoppinJack", 0.08861f), ("Raven", 0.08333f),
            ("DemonEye", 0.05815f), ("WanderingEye", 0.05815f), ("TorchZombie", 0.04736f),
            ("Ghost", 0.03056f), ("MaggotZombie", 0.02991f), ("MossZombie", 0.02063f),
            ("TheGroom", 0.00208f), ("TheBride", 0.00207f)));
        mod.AddSpawnPool("GraveyardHardmodeNight", new SpawnPool(
            ("Zombie", 0.37461f), ("PossessedArmor", 0.18796f), ("HoppinJack", 0.08861f),
            ("Raven", 0.08333f), ("DemonEye", 0.05815f), ("WanderingEye", 0.05815f),
            ("Werewolf", 0.05501f), ("Ghost", 0.03056f), ("TorchZombie", 0.02877f),
            ("MaggotZombie", 0.01817f), ("MossZombie", 0.01253f),
            ("TheGroom", 0.00208f), ("TheBride", 0.00207f)));

        // ---- Surface: Desert (Harpy / Antlion / Vulture) ------------------
        // Vanilla Harpy (NPC 48) is the Sky layer fallback spawn; the 3D world has no Sky
        // spawn layer, so it is adapted into the Desert surface pools at a low weight.
        mod.AddSpawnPool("DesertDay", new SpawnPool(
            ("Antlion", 0.35f), ("Vulture", 0.15f), ("GreenSlime", 0.25f), ("BlueSlime", 0.15f),
            ("Harpy", 0.06f), ("SandElemental", 0.01f), ("Tumbleweed", 0.03f)));

        mod.AddSpawnPool("DesertNight", new SpawnPool(
            ("Vulture", 0.25f), ("Antlion", 0.20f), ("Zombie", 0.25f), ("DemonEye", 0.20f),
            ("GreenSlime", 0.10f), ("Harpy", 0.06f), ("SandElemental", 0.01f), ("Tumbleweed", 0.03f)));

        // ---- Underground Desert: Antlions, desert critters + hardmode variants ----
        mod.AddSpawnPool("DesertCavernDay", new SpawnPool(
            ("SlimeSpiked", 0.04f), ("SandSlime", 0.04f), ("Gnome", 0.02f),
            ("WalkingAntlion", 0.22f), ("FlyingAntlion", 0.16f), ("LarvaeAntlion", 0.18f),
            ("Crawdad", 0.10f), ("Crawdad2", 0.06f), ("GiantShelly", 0.06f), ("GiantShelly2", 0.04f),
            ("Salamander", 0.04f), ("Salamander2", 0.03f), ("Salamander3", 0.03f),
            ("Salamander4", 0.02f), ("Salamander5", 0.02f), ("Salamander6", 0.01f),
            ("Salamander7", 0.01f), ("Salamander8", 0.01f), ("Salamander9", 0.01f),
            ("TombCrawlerHead", 0.015f)));
        mod.AddSpawnPool("DesertCavernNight", new SpawnPool(
            ("SlimeSpiked", 0.04f), ("SandSlime", 0.04f), ("Gnome", 0.02f),
            ("WalkingAntlion", 0.18f), ("FlyingAntlion", 0.18f), ("LarvaeAntlion", 0.20f),
            ("Crawdad", 0.10f), ("Crawdad2", 0.06f), ("GiantShelly", 0.06f), ("GiantShelly2", 0.04f),
            ("Salamander", 0.04f), ("Salamander2", 0.03f), ("Salamander3", 0.03f),
            ("Salamander4", 0.02f), ("Salamander5", 0.02f), ("Salamander6", 0.01f),
            ("Salamander7", 0.01f), ("Salamander8", 0.01f), ("Salamander9", 0.01f),
            ("TombCrawlerHead", 0.015f)));
        mod.AddSpawnPool("DesertCavernHardmodeDay", new SpawnPool(
            ("DesertBeast", 0.08f), ("DesertDjinn", 0.06f), ("DemonTaxCollector", 0.05f),
            ("SandShark", 0.05f), ("SandsharkCorrupt", 0.03f), ("SandsharkCrimson", 0.03f),
            ("SandsharkHallow", 0.03f), ("BloodMummy", 0.04f), ("Tumbleweed", 0.02f),
            ("GiantWalkingAntlion", 0.18f), ("GiantFlyingAntlion", 0.18f),
            ("DesertGhoul", 0.10f), ("DesertGhoulCorruption", 0.09f), ("DesertGhoulCrimson", 0.09f),
            ("DesertGhoulHallow", 0.08f), ("DesertLamiaLight", 0.06f), ("DesertLamiaDark", 0.06f),
            ("DesertScorpionWalk", 0.08f), ("DesertScorpionWall", 0.08f),
            ("DuneSplicerHead", 0.012f), ("TombCrawlerHead", 0.008f)));
        mod.AddSpawnPool("DesertCavernHardmodeNight", new SpawnPool(
            ("DesertBeast", 0.08f), ("DesertDjinn", 0.06f), ("DemonTaxCollector", 0.05f),
            ("SandShark", 0.05f), ("SandsharkCorrupt", 0.03f), ("SandsharkCrimson", 0.03f),
            ("SandsharkHallow", 0.03f), ("BloodMummy", 0.04f), ("Tumbleweed", 0.02f),
            ("GiantWalkingAntlion", 0.16f), ("GiantFlyingAntlion", 0.20f),
            ("DesertGhoul", 0.10f), ("DesertGhoulCorruption", 0.09f), ("DesertGhoulCrimson", 0.09f),
            ("DesertGhoulHallow", 0.08f), ("DesertLamiaLight", 0.06f), ("DesertLamiaDark", 0.06f),
            ("DesertScorpionWalk", 0.08f), ("DesertScorpionWall", 0.08f),
            ("DuneSplicerHead", 0.012f), ("TombCrawlerHead", 0.008f)));

        // ---- Surface: Snow (Ice Slime / Snow Flinx / Wolf / Ice Bat) -----
        mod.AddSpawnPool("SnowDay", new SpawnPool(
            ("IceSlime", 0.35f),
            ("SnowFlinx", 0.20f),
            ("SpikedIceSlime", 0.10f),
            ("BlueSlime", 0.25f),
            ("GreenSlime", 0.10f),
            ("ZombieEskimo", 0.03f), ("ArmedZombieEskimo", 0.03f)));

        mod.AddSpawnPool("SnowNight", new SpawnPool(
            ("IceBat", 0.25f),
            ("Wolf", 0.20f),
            ("SpikedIceSlime", 0.15f),
            ("IceSlime", 0.15f),
            ("Zombie", 0.15f),
            ("DemonEye", 0.10f),
            ("ZombieEskimo", 0.03f), ("ArmedZombieEskimo", 0.03f)));

        // ---- Surface: Jungle (Man Eater / Snatcher / Jungle Bat) ---------
        mod.AddSpawnPool("JungleDay", new SpawnPool(
            ("ManEater", 0.25f),
            ("Snatcher", 0.20f),
            ("JungleBat", 0.15f),
            ("GreenSlime", 0.25f),
            ("BlueSlime", 0.15f),
            ("Arapaima", 0.03f)));

        mod.AddSpawnPool("JungleNight", new SpawnPool(
            ("JungleBat", 0.30f),
            ("ManEater", 0.20f),
            ("Snatcher", 0.15f),
            ("Zombie", 0.18f),
            ("DemonEye", 0.15f),
            ("DoctorBones", 0.02f),
            ("Arapaima", 0.03f)));

        // ---- Surface: Corruption / Crimson -------------------------------
        mod.AddSpawnPool("CorruptionDay", new SpawnPool(
            ("EaterOfSouls", 0.35f), ("Corruptor", 0.18f), ("Clinger", 0.12f),
            ("DemonEye", 0.10f), ("GreenSlime", 0.15f),
            ("CorruptBunny", 0.04f), ("CorruptGoldfish", 0.03f), ("CorruptPenguin", 0.03f),
            ("CorruptSlime", 0.04f), ("Slimer", 0.03f), ("VileSpit", 0.004f), ("VileSpitEaterOfWorlds", 0.004f),
            ("DevourerHead", 0.015f)));
        mod.AddSpawnPool("CorruptionNight", new SpawnPool(
            ("EaterOfSouls", 0.32f), ("Corruptor", 0.22f), ("Clinger", 0.12f),
            ("DemonEye", 0.18f), ("Zombie", 0.06f),
            ("CorruptBunny", 0.04f), ("CorruptGoldfish", 0.03f), ("CorruptPenguin", 0.03f),
            ("CorruptSlime", 0.04f), ("Slimer", 0.03f), ("VileSpit", 0.004f), ("VileSpitEaterOfWorlds", 0.004f),
            ("DevourerHead", 0.015f)));
        mod.AddSpawnPool("CrimsonDay", new SpawnPool(
            ("Crimera", 0.28f), ("Herpling", 0.14f), ("Crimslime", 0.13f),
            ("FaceMonster", 0.13f), ("BloodCrawler", 0.10f), ("DemonEye", 0.12f),
            ("CrimsonBunny", 0.04f), ("CrimsonGoldfish", 0.03f), ("CrimsonPenguin", 0.03f),
            ("BloodCrawlerWall", 0.03f), ("ChaosBall", 0.004f)));
        mod.AddSpawnPool("CrimsonNight", new SpawnPool(
            ("Crimera", 0.23f), ("Herpling", 0.14f), ("FloatyGross", 0.13f),
            ("BloodCrawler", 0.13f), ("FaceMonster", 0.09f), ("Crimslime", 0.09f),
            ("DemonEye", 0.09f), ("CrimsonBunny", 0.04f), ("CrimsonGoldfish", 0.03f),
            ("CrimsonPenguin", 0.03f), ("BloodCrawlerWall", 0.03f), ("ChaosBall", 0.004f)));

        // ---- Surface: Hallow (Rainbow Slime) -----------------------------
        mod.AddSpawnPool("HallowDay", new SpawnPool(
            ("RainbowSlime", 0.40f),
            ("BlueSlime", 0.30f),
            ("GreenSlime", 0.30f),
            ("GoldenSlime", 0.01f)));
        mod.AddSpawnPool("HallowNight", new SpawnPool(
            ("RainbowSlime", 0.20f),
            ("Zombie", 0.25f),
            ("DemonEye", 0.25f),
            ("BlueSlime", 0.15f),
            ("GreenSlime", 0.15f),
            ("GoldenSlime", 0.01f)));

        // ---- Underground / Cavern ----------------------------------------
        mod.AddSpawnPool("UndergroundDay", new SpawnPool(
            ("AngryBones", 0.25f), ("SkeletonArcher", 0.15f), ("DarkCaster", 0.15f),
            ("CursedSkull", 0.15f), ("BlueSlime", 0.15f), ("MotherSlime", 0.10f), ("GreenSlime", 0.05f),
            ("CaveBat", 0.12f), ("Skeleton", 0.10f), ("Piranha", 0.04f),
            ("GiantWormHead", 0.012f)));
        mod.AddSpawnPool("UndergroundNight", new SpawnPool(
            ("AngryBones", 0.25f), ("SkeletonArcher", 0.15f), ("DarkCaster", 0.20f),
            ("CursedSkull", 0.20f), ("BlueSlime", 0.10f), ("MotherSlime", 0.10f),
            ("CaveBat", 0.12f), ("Skeleton", 0.10f), ("Piranha", 0.04f),
            ("GiantWormHead", 0.012f)));
        mod.AddSpawnPool("CavernDay", new SpawnPool(
            ("AngryBones", 0.20f), ("SkeletonArcher", 0.12f), ("DarkCaster", 0.12f),
            ("CursedSkull", 0.12f), ("LavaSlime", 0.08f), ("MotherSlime", 0.10f), ("BlueSlime", 0.08f),
            ("UndeadMiner", 0.05f), ("GiantBat", 0.05f), ("Mummy", 0.04f), ("DoctorBones", 0.02f),
            ("ZombieRaincoat", 0.02f), ("ZombieMushroom", 0.03f), ("ZombieMushroomHat", 0.03f),
            ("CaveBat", 0.12f), ("Skeleton", 0.10f), ("Piranha", 0.04f),
            ("WallCreeper", 0.01f), ("UndeadViking", 0.03f), ("BoneThrowingSkeleton", 0.03f),
            ("Medusa", 0.008f), ("GreekSkeleton", 0.012f), ("GraniteGolem", 0.012f),
            ("Tim", 0.01f), ("LostGirl", 0.01f), ("Nymph", 0.01f),
            ("CochinealBeetle", 0.02f), ("CyanBeetle", 0.02f), ("LacBeetle", 0.02f),
            ("BlackRecluseWall", 0.03f),
            ("HeadacheSkeleton", 0.012f), ("MisassembledSkeleton", 0.012f), ("PantlessSkeleton", 0.012f),
            ("SkeletonTopHat", 0.009f), ("SkeletonAstonaut", 0.012f), ("SkeletonAlien", 0.012f),
            ("BoneThrowingSkeleton2", 0.012f), ("BoneThrowingSkeleton3", 0.012f), ("BoneThrowingSkeleton4", 0.012f),
            ("ShimmerSlime", 0.01f), ("RockGolem", 0.01f), ("GraniteFlyer", 0.02f),
            ("BoundTownSlimeOld", 0.005f), ("BoundTownSlimePurple", 0.005f), ("StatueMimic", 0.005f),
            ("MeteorHead", 0.01f), ("ChaosBallTim", 0.002f), ("GiantWormHead", 0.012f)));
        mod.AddSpawnPool("CavernNight", new SpawnPool(
            ("AngryBones", 0.18f), ("SkeletonArcher", 0.12f), ("DarkCaster", 0.16f),
            ("CursedSkull", 0.16f), ("LavaSlime", 0.08f), ("MotherSlime", 0.12f),
            ("UndeadMiner", 0.05f), ("GiantBat", 0.05f), ("Mummy", 0.04f), ("DoctorBones", 0.02f),
            ("ZombieRaincoat", 0.02f), ("ZombieMushroom", 0.03f), ("ZombieMushroomHat", 0.03f),
            ("CaveBat", 0.12f), ("Skeleton", 0.10f), ("Piranha", 0.04f),
            ("WallCreeper", 0.01f), ("UndeadViking", 0.03f), ("BoneThrowingSkeleton", 0.03f),
            ("Medusa", 0.008f), ("GreekSkeleton", 0.012f), ("GraniteGolem", 0.012f),
            ("Tim", 0.01f), ("LostGirl", 0.01f), ("Nymph", 0.01f),
            ("CochinealBeetle", 0.02f), ("CyanBeetle", 0.02f), ("LacBeetle", 0.02f),
            ("BlackRecluseWall", 0.03f),
            ("HeadacheSkeleton", 0.012f), ("MisassembledSkeleton", 0.012f), ("PantlessSkeleton", 0.012f),
            ("SkeletonTopHat", 0.009f), ("SkeletonAstonaut", 0.012f), ("SkeletonAlien", 0.012f),
            ("BoneThrowingSkeleton2", 0.012f), ("BoneThrowingSkeleton3", 0.012f), ("BoneThrowingSkeleton4", 0.012f),
            ("ShimmerSlime", 0.01f), ("RockGolem", 0.01f), ("GraniteFlyer", 0.02f),
            ("BoundTownSlimeOld", 0.005f), ("BoundTownSlimePurple", 0.005f), ("StatueMimic", 0.005f),
            ("MeteorHead", 0.01f), ("ChaosBallTim", 0.002f), ("GiantWormHead", 0.012f)));

        // ---- Biome caverns ------------------------------------------------
        mod.AddSpawnPool("SnowCavernDay", new SpawnPool(
            ("IceSlime", 0.20f), ("SpikedIceSlime", 0.20f), ("IceBat", 0.20f),
            ("SnowFlinx", 0.10f), ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f)));
        mod.AddSpawnPool("SnowCavernNight", new SpawnPool(
            ("IceBat", 0.25f), ("SpikedIceSlime", 0.20f), ("ArmoredViking", 0.20f),
            ("IcyMerman", 0.20f), ("SnowFlinx", 0.15f)));
        mod.AddSpawnPool("JungleCavernDay", new SpawnPool(
            ("ToxicSludge", 0.25f), ("SpikedJungleSlime", 0.25f), ("ManEater", 0.20f),
            ("Snatcher", 0.15f), ("JungleBat", 0.15f), ("Hornet", 0.04f),
            ("HornetFatty", 0.02f), ("HornetHoney", 0.02f), ("HornetLeafy", 0.02f),
            ("HornetSpikey", 0.02f), ("HornetStingy", 0.02f), ("JungleCreeperWall", 0.02f),
            ("BeeSmall", 0.02f), ("TruffleWormDigger", 0.003f)));
        mod.AddSpawnPool("JungleCavernNight", new SpawnPool(
            ("ToxicSludge", 0.25f), ("SpikedJungleSlime", 0.20f), ("ManEater", 0.15f),
            ("Snatcher", 0.15f), ("JungleBat", 0.25f), ("Hornet", 0.04f),
            ("HornetFatty", 0.02f), ("HornetHoney", 0.02f), ("HornetLeafy", 0.02f),
            ("HornetSpikey", 0.02f), ("HornetStingy", 0.02f), ("JungleCreeperWall", 0.02f),
            ("BeeSmall", 0.02f), ("TruffleWormDigger", 0.003f)));

        // ---- Underworld ---------------------------------------------------
        mod.AddSpawnPool("UnderworldDay", new SpawnPool(
            ("Hellbat", 0.26f), ("Demon", 0.22f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.32f),
            ("Lavabat", 0.10f), ("RedDevil", 0.05f), ("FireImp", 0.06f), ("BurningSphere", 0.005f),
            ("BoneSerpentHead", 0.015f), ("LeechHead", 0.008f)));
        mod.AddSpawnPool("UnderworldNight", new SpawnPool(
            ("Hellbat", 0.26f), ("Demon", 0.25f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.29f),
            ("Lavabat", 0.10f), ("RedDevil", 0.05f), ("FireImp", 0.06f), ("BurningSphere", 0.005f),
            ("BoneSerpentHead", 0.015f), ("LeechHead", 0.008f)));

        // ---- Hardmode surface / cavern / structure pools -----------------
        // SpawnTables only selects *Hardmode* pools when Main.IsHardmode is true.
        mod.AddSpawnPool("ForestHardmodeNight", new SpawnPool(
            ("Werewolf", 0.20f), ("WanderingEye", 0.15f), ("GiantFlyingFox", 0.15f),
            ("Zombie", 0.20f), ("DemonEye", 0.20f), ("GreenSlime", 0.05f), ("BlueSlime", 0.05f)));

        mod.AddSpawnPool("SnowHardmodeDay", new SpawnPool(
            ("SnowFlinx", 0.25f), ("IceSlime", 0.20f), ("IceTortoise", 0.20f),
            ("IceElemental", 0.15f), ("SpikedIceSlime", 0.10f), ("BlueSlime", 0.10f),
            ("SnowmanGangsta", 0.03f), ("MisterStabby", 0.03f), ("SnowBalla", 0.03f),
            ("IceGolem", 0.05f)));
        mod.AddSpawnPool("SnowHardmodeNight", new SpawnPool(
            ("IceBat", 0.20f), ("Werewolf", 0.20f), ("IceTortoise", 0.15f),
            ("IceElemental", 0.15f), ("Wolf", 0.10f), ("SpikedIceSlime", 0.10f), ("DemonEye", 0.10f),
            ("SnowmanGangsta", 0.03f), ("MisterStabby", 0.03f), ("SnowBalla", 0.03f),
            ("IceGolem", 0.05f)));

        mod.AddSpawnPool("JungleHardmodeDay", new SpawnPool(
            ("MossHornet", 0.20f), ("Moth", 0.10f), ("Bee", 0.10f), ("Derpling", 0.20f),
            ("ManEater", 0.15f), ("Snatcher", 0.10f), ("JungleBat", 0.15f)));
        mod.AddSpawnPool("JungleHardmodeNight", new SpawnPool(
            ("Moth", 0.20f), ("MossHornet", 0.20f), ("Derpling", 0.15f), ("Bee", 0.10f),
            ("JungleBat", 0.20f), ("Zombie", 0.15f)));

        mod.AddSpawnPool("CorruptionHardmodeDay", new SpawnPool(
            ("EaterOfSouls", 0.35f), ("Corruptor", 0.20f), ("Clinger", 0.15f),
            ("CursedHammer", 0.15f), ("DemonEye", 0.10f), ("GreenSlime", 0.05f)));
        mod.AddSpawnPool("CorruptionHardmodeNight", new SpawnPool(
            ("EaterOfSouls", 0.30f), ("Corruptor", 0.20f), ("Clinger", 0.10f),
            ("CursedHammer", 0.20f), ("DemonEye", 0.15f), ("Zombie", 0.05f)));

        mod.AddSpawnPool("CrimsonHardmodeDay", new SpawnPool(
            ("Crimera", 0.30f), ("Herpling", 0.15f), ("Crimslime", 0.10f), ("FaceMonster", 0.10f),
            ("BloodCrawler", 0.10f), ("CrimsonAxe", 0.15f), ("DemonEye", 0.10f)));
        mod.AddSpawnPool("CrimsonHardmodeNight", new SpawnPool(
            ("Crimera", 0.25f), ("Herpling", 0.15f), ("FloatyGross", 0.10f), ("IchorSticker", 0.15f),
            ("CrimsonAxe", 0.15f), ("BloodCrawler", 0.10f), ("FaceMonster", 0.10f)));
        mod.AddSpawnPool("CorruptionCavernHardmodeDay", new SpawnPool(
            ("EaterOfSouls", 0.16f), ("Corruptor", 0.13f), ("Clinger", 0.13f), ("CursedHammer", 0.13f),
            ("ArmoredSkeleton", 0.08f), ("DarkCaster", 0.08f), ("CursedSkull", 0.08f), ("MotherSlime", 0.05f),
            ("DarkMummy", 0.10f), ("CorruptBunny", 0.02f), ("CorruptGoldfish", 0.02f), ("CorruptPenguin", 0.02f),
            ("BigMimicCorruption", 0.015f), ("PigronCorruption", 0.035f),
            ("DiggerHead", 0.012f), ("SeekerHead", 0.010f)));
        mod.AddSpawnPool("CorruptionCavernHardmodeNight", new SpawnPool(
            ("EaterOfSouls", 0.16f), ("Corruptor", 0.13f), ("Clinger", 0.09f), ("CursedHammer", 0.17f),
            ("ArmoredSkeleton", 0.08f), ("DarkCaster", 0.08f), ("CursedSkull", 0.08f), ("MotherSlime", 0.05f),
            ("DarkMummy", 0.10f), ("CorruptBunny", 0.02f), ("CorruptGoldfish", 0.02f), ("CorruptPenguin", 0.02f),
            ("BigMimicCorruption", 0.015f), ("PigronCorruption", 0.035f),
            ("DiggerHead", 0.012f), ("SeekerHead", 0.010f)));
        mod.AddSpawnPool("CrimsonCavernHardmodeDay", new SpawnPool(
            ("Crimera", 0.20f), ("Herpling", 0.15f), ("Crimslime", 0.10f), ("FloatyGross", 0.10f),
            ("IchorSticker", 0.20f), ("CrimsonAxe", 0.15f), ("BloodCrawler", 0.05f), ("FaceMonster", 0.05f),
            ("BigMimicCrimson", 0.015f), ("BloodFeeder", 0.03f), ("BloodJelly", 0.03f),
            ("PigronCrimson", 0.035f)));
        mod.AddSpawnPool("CrimsonCavernHardmodeNight", new SpawnPool(
            ("Crimera", 0.20f), ("Herpling", 0.15f), ("Crimslime", 0.10f), ("FloatyGross", 0.10f),
            ("IchorSticker", 0.20f), ("CrimsonAxe", 0.15f), ("BloodCrawler", 0.05f), ("FaceMonster", 0.05f),
            ("BigMimicCrimson", 0.015f), ("BloodFeeder", 0.03f), ("BloodJelly", 0.03f),
            ("PigronCrimson", 0.035f)));

        mod.AddSpawnPool("HallowHardmodeDay", new SpawnPool(
            ("Pixie", 0.45f), ("RainbowSlime", 0.25f), ("BlueSlime", 0.15f), ("GreenSlime", 0.15f),
            ("WyvernHead", 0.012f)));
        mod.AddSpawnPool("HallowHardmodeNight", new SpawnPool(
            ("Pixie", 0.35f), ("RainbowSlime", 0.20f), ("WanderingEye", 0.15f),
            ("Zombie", 0.15f), ("DemonEye", 0.15f), ("WyvernHead", 0.012f)));
        mod.AddSpawnPool("HallowCavernHardmodeDay", new SpawnPool(
            ("ChaosElemental", 0.18f), ("EnchantedSword", 0.18f), ("IlluminantBat", 0.13f),
            ("IlluminantSlime", 0.13f), ("Gastropod", 0.13f), ("Pixie", 0.12f), ("LightMummy", 0.13f),
            ("BigMimicHallow", 0.015f), ("PigronHallow", 0.035f)));
        mod.AddSpawnPool("HallowCavernHardmodeNight", new SpawnPool(
            ("ChaosElemental", 0.18f), ("EnchantedSword", 0.18f), ("IlluminantBat", 0.18f),
            ("IlluminantSlime", 0.13f), ("Gastropod", 0.13f), ("Pixie", 0.08f), ("LightMummy", 0.12f),
            ("BigMimicHallow", 0.015f), ("PigronHallow", 0.035f)));

        mod.AddSpawnPool("SnowCavernHardmodeDay", new SpawnPool(
            ("IceTortoise", 0.20f), ("IceElemental", 0.15f), ("IceMimic", 0.03f),
            ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f), ("SpikedIceSlime", 0.12f), ("IceBat", 0.15f)));
        mod.AddSpawnPool("SnowCavernHardmodeNight", new SpawnPool(
            ("IceBat", 0.20f), ("IceTortoise", 0.15f), ("IceElemental", 0.15f),
            ("IceMimic", 0.05f), ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f), ("SpikedIceSlime", 0.10f)));

        mod.AddSpawnPool("JungleCavernHardmodeDay", new SpawnPool(
            ("GiantTortoise", 0.12f), ("JungleCreeper", 0.12f), ("MossHornet", 0.12f), ("Moth", 0.08f),
            ("Derpling", 0.08f), ("ToxicSludge", 0.12f), ("SpikedJungleSlime", 0.08f),
            ("ManEater", 0.05f), ("Snatcher", 0.05f), ("AngryTrapper", 0.10f),
            ("BigMimicJungle", 0.015f), ("HornetFatty", 0.01f), ("HornetHoney", 0.01f),
            ("HornetLeafy", 0.01f), ("HornetSpikey", 0.01f), ("HornetStingy", 0.01f),
            ("JungleCreeperWall", 0.015f), ("BeeSmall", 0.015f)));
        mod.AddSpawnPool("JungleCavernHardmodeNight", new SpawnPool(
            ("GiantTortoise", 0.12f), ("JungleCreeper", 0.12f), ("MossHornet", 0.12f), ("Moth", 0.12f),
            ("Derpling", 0.08f), ("ToxicSludge", 0.08f), ("SpikedJungleSlime", 0.05f),
            ("JungleBat", 0.08f), ("Snatcher", 0.05f), ("AngryTrapper", 0.10f), ("DoctorBones", 0.03f),
            ("BigMimicJungle", 0.015f), ("HornetFatty", 0.01f), ("HornetHoney", 0.01f),
            ("HornetLeafy", 0.01f), ("HornetSpikey", 0.01f), ("HornetStingy", 0.01f),
            ("JungleCreeperWall", 0.015f), ("BeeSmall", 0.015f)));

        // Glowing Mushroom enemies are mixed into the generic Hardmode cavern pool
        // until Glowing Mushroom biome detection exists.
        mod.AddSpawnPool("CavernHardmodeDay", new SpawnPool(
            ("ArmoredSkeleton", 0.16f), ("RuneWizard", 0.08f), ("GiantCursedSkull", 0.08f),
            ("SporeBat", 0.07f), ("SporeSkeleton", 0.06f), ("MushiLadybug", 0.06f),
            ("AnomuraFungus", 0.05f), ("FungiBulb", 0.05f), ("FungoFish", 0.05f),
            ("AngryBones", 0.08f), ("SkeletonArcher", 0.04f), ("MotherSlime", 0.04f),
            ("PossessedArmor", 0.08f), ("BlackRecluse", 0.06f), ("VampireBat", 0.06f), ("UndeadMiner", 0.03f),
            ("ZombieMushroom", 0.03f), ("ZombieMushroomHat", 0.03f), ("GiantFungiBulb", 0.04f),
            ("FungiSpore", 0.02f), ("Spore", 0.02f), ("BlackRecluseWall", 0.03f), ("GraniteFlyer", 0.02f),
            ("Mimic", 0.006f)));
        mod.AddSpawnPool("CavernHardmodeNight", new SpawnPool(
            ("ArmoredSkeleton", 0.16f), ("RuneWizard", 0.10f), ("GiantCursedSkull", 0.10f),
            ("SporeBat", 0.07f), ("SporeSkeleton", 0.07f), ("MushiLadybug", 0.06f),
            ("AnomuraFungus", 0.05f), ("FungiBulb", 0.05f), ("FungoFish", 0.05f),
            ("DarkCaster", 0.04f), ("CursedSkull", 0.04f), ("AngryBones", 0.04f),
            ("PossessedArmor", 0.08f), ("BlackRecluse", 0.06f), ("VampireBat", 0.06f), ("UndeadMiner", 0.03f),
            ("ZombieMushroom", 0.03f), ("ZombieMushroomHat", 0.03f), ("GiantFungiBulb", 0.04f),
            ("FungiSpore", 0.02f), ("Spore", 0.02f), ("BlackRecluseWall", 0.03f), ("GraniteFlyer", 0.02f),
            ("Mimic", 0.006f)));

        // Dungeon normal + hardmode pools (pre-Hardmode dungeon roster first).
        mod.AddSpawnPool("DungeonCavernDay", new SpawnPool(
            ("DungeonSlime", 0.22f), ("AngryBonesBig", 0.15f), ("AngryBonesBigMuscle", 0.15f),
            ("AngryBonesBigHelmet", 0.10f), ("AngryBones", 0.15f), ("DarkCaster", 0.05f),
            ("CursedSkull", 0.05f), ("SkeletonArcher", 0.10f), ("ZombieRaincoat", 0.03f),
            ("LibrarianSkeleton", 0.02f), ("CultistArcherBlue", 0.02f), ("CultistArcherWhite", 0.02f),
            ("CultistDevote", 0.01f), ("WaterBoltMimic", 0.01f),
            ("SpikeBall", 0.005f), ("BlazingWheel", 0.005f), ("CultistTablet", 0.003f), ("DD2AttackerTest", 0.002f)));
        mod.AddSpawnPool("DungeonCavernNight", new SpawnPool(
            ("DungeonSlime", 0.20f), ("AngryBonesBig", 0.15f), ("AngryBonesBigMuscle", 0.15f),
            ("AngryBonesBigHelmet", 0.10f), ("AngryBones", 0.12f), ("DarkCaster", 0.08f),
            ("CursedSkull", 0.08f), ("SkeletonArcher", 0.09f), ("ZombieRaincoat", 0.03f),
            ("LibrarianSkeleton", 0.02f), ("CultistArcherBlue", 0.02f), ("CultistArcherWhite", 0.02f),
            ("CultistDevote", 0.01f), ("WaterBoltMimic", 0.01f),
            ("SpikeBall", 0.005f), ("BlazingWheel", 0.005f), ("CultistTablet", 0.003f), ("DD2AttackerTest", 0.002f)));
        mod.AddSpawnPool("DungeonCavernHardmodeDay", new SpawnPool(
            ("ArmoredSkeleton", 0.08f), ("Paladin", 0.03f), ("SkeletonCommando", 0.08f),
            ("TacticalSkeleton", 0.08f), ("SkeletonSniper", 0.08f), ("Necromancer", 0.06f),
            ("RaggedCaster", 0.06f), ("GiantCursedSkull", 0.06f), ("ShadowFlameApparition", 0.04f),
            ("RustyArmoredBonesAxe", 0.06f), ("RustyArmoredBonesFlail", 0.04f),
            ("RustyArmoredBonesSword", 0.05f), ("RustyArmoredBonesSwordNoArmor", 0.04f),
            ("BlueArmoredBones", 0.05f), ("BlueArmoredBonesMace", 0.04f),
            ("HellArmoredBones", 0.05f), ("HellArmoredBonesSpikeShield", 0.04f),
            ("DiabolistRed", 0.03f), ("DiabolistWhite", 0.03f), ("BoneLee", 0.02f),
            ("DungeonSpirit", 0.03f), ("AngryBonesBig", 0.04f), ("AngryBonesBigMuscle", 0.04f),
            ("AngryBonesBigHelmet", 0.04f), ("DungeonSlime", 0.03f),
            ("BlueArmoredBonesNoPants", 0.04f), ("BlueArmoredBonesSword", 0.04f),
            ("HellArmoredBonesMace", 0.04f), ("HellArmoredBonesSword", 0.04f),
            ("RaggedCasterOpenCoat", 0.03f), ("NecromancerArmored", 0.03f),
            ("AncientCultistSquidhead", 0.005f), ("DD2SkeletonT3", 0.01f)));
        mod.AddSpawnPool("DungeonCavernHardmodeNight", new SpawnPool(
            ("ArmoredSkeleton", 0.08f), ("Paladin", 0.04f), ("SkeletonCommando", 0.08f),
            ("TacticalSkeleton", 0.08f), ("SkeletonSniper", 0.08f), ("Necromancer", 0.05f),
            ("RaggedCaster", 0.06f), ("GiantCursedSkull", 0.06f), ("ShadowFlameApparition", 0.04f),
            ("RustyArmoredBonesAxe", 0.06f), ("RustyArmoredBonesFlail", 0.04f),
            ("RustyArmoredBonesSword", 0.05f), ("RustyArmoredBonesSwordNoArmor", 0.04f),
            ("BlueArmoredBones", 0.05f), ("BlueArmoredBonesMace", 0.04f),
            ("HellArmoredBones", 0.05f), ("HellArmoredBonesSpikeShield", 0.04f),
            ("DiabolistRed", 0.03f), ("DiabolistWhite", 0.03f), ("BoneLee", 0.02f),
            ("DungeonSpirit", 0.03f), ("AngryBonesBig", 0.04f), ("AngryBonesBigMuscle", 0.04f),
            ("AngryBonesBigHelmet", 0.04f), ("DungeonSlime", 0.03f),
            ("BlueArmoredBonesNoPants", 0.04f), ("BlueArmoredBonesSword", 0.04f),
            ("HellArmoredBonesMace", 0.04f), ("HellArmoredBonesSword", 0.04f),
            ("RaggedCasterOpenCoat", 0.03f), ("NecromancerArmored", 0.03f),
            ("AncientCultistSquidhead", 0.005f), ("DD2SkeletonT3", 0.01f)));

        // ---- Ocean pools (surface ocean band) ----------------------------
        mod.AddSpawnPool("OceanDay", new SpawnPool(
            ("PinkJellyfish", 0.28f), ("GreenJellyfish", 0.10f), ("BlueJellyfish", 0.10f),
            ("SeaSnail", 0.20f), ("Squid", 0.15f), ("FlyingFish", 0.15f), ("AnglerFish", 0.07f),
            ("Shark", 0.02f), ("Crab", 0.06f), ("Orca", 0.02f), ("WaterSphere", 0.003f)));
        mod.AddSpawnPool("OceanNight", new SpawnPool(
            ("PinkJellyfish", 0.24f), ("GreenJellyfish", 0.16f), ("BlueJellyfish", 0.10f),
            ("AnglerFish", 0.15f), ("FlyingFish", 0.15f), ("Squid", 0.15f), ("SeaSnail", 0.15f),
            ("Shark", 0.02f), ("Crab", 0.06f), ("Orca", 0.02f),
            ("Sharkron", 0.01f), ("Sharkron2", 0.01f), ("WaterSphere", 0.003f)));
        mod.AddSpawnPool("OceanHardmodeDay", new SpawnPool(
            ("PinkJellyfish", 0.24f), ("GreenJellyfish", 0.12f), ("BlueJellyfish", 0.06f),
            ("SeaSnail", 0.18f), ("Squid", 0.14f), ("FlyingFish", 0.14f), ("AnglerFish", 0.13f),
            ("Shark", 0.03f), ("Crab", 0.04f), ("Orca", 0.02f),
            ("Sharkron", 0.01f), ("Sharkron2", 0.01f)));
        mod.AddSpawnPool("OceanHardmodeNight", new SpawnPool(
            ("PinkJellyfish", 0.20f), ("GreenJellyfish", 0.16f), ("BlueJellyfish", 0.06f),
            ("AnglerFish", 0.19f), ("FlyingFish", 0.15f), ("Squid", 0.15f), ("SeaSnail", 0.15f),
            ("Shark", 0.03f), ("Crab", 0.04f), ("Orca", 0.02f),
            ("Sharkron", 0.01f), ("Sharkron2", 0.01f), ("WaterSphere", 0.003f)));

        mod.AddSpawnPool("TempleCavernHardmodeDay", new SpawnPool(
            ("Lihzahrd", 0.55f), ("FlyingSnake", 0.25f), ("LihzahrdCrawler", 0.20f)));
        mod.AddSpawnPool("TempleCavernHardmodeNight", new SpawnPool(
            ("Lihzahrd", 0.50f), ("FlyingSnake", 0.30f), ("LihzahrdCrawler", 0.20f)));

        // Default fallback
        mod.AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
