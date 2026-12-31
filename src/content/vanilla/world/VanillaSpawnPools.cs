using Terraria3D.entities.spawning;

namespace Terraria3D.content.vanilla.world;

/// <summary>
/// Biome, day/night and depth-layer spawn pools grounded in vanilla 1.4.6.2
/// <c>NPC.SpawnAnNPC</c>. Hardmode-only enemies live in <c>*Hardmode*</c> pools;
/// post-Plantera Dungeon enemies live in <c>DungeonCavernHardmode*</c> (selected only
/// after Plantera); Underworld Lava Bats/Red Devils live in <c>UnderworldMech*</c>
/// (selected only after Hardmode + any mechanical boss). Non-natural helper/event/
/// projectile-only NPCs are intentionally absent from these ambient tables.
/// </summary>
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
            ("UmbrellaSlime", 0.02f),
            ("CataractEye", 0.008f), ("SleepyEye", 0.008f), ("DialatedEye", 0.008f),
            ("GreenEye", 0.008f), ("PurpleEye", 0.008f), ("DemonEyeOwl", 0.008f),
            ("DemonEyeSpaceship", 0.008f),
            ("BaldZombie", 0.008f), ("FemaleZombie", 0.008f), ("PincushionZombie", 0.008f),
            ("SlimedZombie", 0.008f), ("SwampZombie", 0.008f), ("TwiggyZombie", 0.008f),
            ("ZombieDoctor", 0.008f), ("ZombieSuperman", 0.008f), ("ZombiePixie", 0.008f),
            ("ZombieXmas", 0.008f), ("ZombieSweater", 0.008f),
            ("SlimeMasked", 0.008f), ("SlimeRibbonWhite", 0.008f), ("SlimeRibbonYellow", 0.008f),
            ("SlimeRibbonGreen", 0.008f), ("SlimeRibbonRed", 0.008f),
            ("ArmedZombiePincussion", 0.006f), ("ArmedZombieSlimed", 0.006f),
            ("ArmedZombieSwamp", 0.006f), ("ArmedZombieTwiggy", 0.006f), ("ArmedZombieCenx", 0.006f),
            ("TorchZombie", 0.008f), ("ArmedTorchZombie", 0.008f)));

        mod.AddSpawnPool("ForestHardmodeDay", new SpawnPool(
            ("GreenSlime", 0.45f), ("BlueSlime", 0.25f), ("GoblinScout", 0.05f),
            ("UmbrellaSlime", 0.06f), ("AngryNimbus", 0.04f), ("Gnome", 0.015f),
            ("Dandelion", 0.02f), ("BoundTownSlimePurple", 0.005f),
            ("WindyBalloon", 0.003f), ("ExplosiveBunny", 0.003f)));

        mod.AddSpawnPool("ForestHardmodeNight", new SpawnPool(
            ("Werewolf", 0.16f), ("WanderingEye", 0.14f), ("GiantFlyingFox", 0.14f),
            ("PossessedArmor", 0.08f), ("Zombie", 0.18f), ("DemonEye", 0.15f),
            ("GreenSlime", 0.05f), ("BlueSlime", 0.05f),
            ("UmbrellaSlime", 0.03f), ("AngryNimbus", 0.02f)));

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

        // ---- Surface: Desert ----------------------------------------------
        // Vanilla Harpy (NPC 48) is the Sky layer fallback spawn; the 3D world has no Sky
        // spawn layer, so it is adapted into the Desert surface pools at a low weight.
        mod.AddSpawnPool("DesertDay", new SpawnPool(
            ("Antlion", 0.35f), ("Vulture", 0.15f), ("GreenSlime", 0.25f), ("BlueSlime", 0.15f),
            ("Harpy", 0.06f), ("Tumbleweed", 0.03f)));

        mod.AddSpawnPool("DesertNight", new SpawnPool(
            ("Vulture", 0.25f), ("Antlion", 0.20f), ("Zombie", 0.25f), ("DemonEye", 0.20f),
            ("GreenSlime", 0.10f), ("Harpy", 0.06f), ("Tumbleweed", 0.03f)));

        mod.AddSpawnPool("DesertHardmodeDay", new SpawnPool(
            ("Antlion", 0.30f), ("Vulture", 0.14f), ("GreenSlime", 0.20f), ("BlueSlime", 0.12f),
            ("Harpy", 0.06f), ("Tumbleweed", 0.04f), ("SandElemental", 0.03f),
            ("SandShark", 0.05f)));

        mod.AddSpawnPool("DesertHardmodeNight", new SpawnPool(
            ("Vulture", 0.22f), ("Antlion", 0.18f), ("Zombie", 0.22f), ("DemonEye", 0.18f),
            ("GreenSlime", 0.08f), ("Harpy", 0.05f), ("Tumbleweed", 0.04f),
            ("SandElemental", 0.03f), ("SandShark", 0.05f)));

        // ---- Underground Desert: pre-Hardmode and Hardmode variants ------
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
            ("DesertBeast", 0.07f), ("DesertDjinn", 0.06f),
            ("SandShark", 0.05f), ("SandsharkCorrupt", 0.025f), ("SandsharkCrimson", 0.025f),
            ("SandsharkHallow", 0.025f), ("BloodMummy", 0.025f), ("Mummy", 0.04f),
            ("GiantWalkingAntlion", 0.12f), ("GiantFlyingAntlion", 0.12f),
            ("WalkingAntlion", 0.06f), ("FlyingAntlion", 0.06f), ("LarvaeAntlion", 0.06f),
            ("Crawdad", 0.04f), ("Crawdad2", 0.03f), ("GiantShelly", 0.03f),
            ("DesertGhoul", 0.08f), ("DesertGhoulCorruption", 0.07f), ("DesertGhoulCrimson", 0.07f),
            ("DesertGhoulHallow", 0.06f), ("DesertLamiaLight", 0.045f), ("DesertLamiaDark", 0.045f),
            ("DesertScorpionWalk", 0.06f), ("DesertScorpionWall", 0.06f),
            ("DuneSplicerHead", 0.012f), ("TombCrawlerHead", 0.008f)));
        mod.AddSpawnPool("DesertCavernHardmodeNight", new SpawnPool(
            ("DesertBeast", 0.07f), ("DesertDjinn", 0.06f),
            ("SandShark", 0.05f), ("SandsharkCorrupt", 0.025f), ("SandsharkCrimson", 0.025f),
            ("SandsharkHallow", 0.025f), ("BloodMummy", 0.025f), ("Mummy", 0.04f),
            ("GiantWalkingAntlion", 0.11f), ("GiantFlyingAntlion", 0.13f),
            ("WalkingAntlion", 0.05f), ("FlyingAntlion", 0.07f), ("LarvaeAntlion", 0.06f),
            ("Crawdad", 0.04f), ("Crawdad2", 0.03f), ("GiantShelly", 0.03f),
            ("DesertGhoul", 0.08f), ("DesertGhoulCorruption", 0.07f), ("DesertGhoulCrimson", 0.07f),
            ("DesertGhoulHallow", 0.06f), ("DesertLamiaLight", 0.045f), ("DesertLamiaDark", 0.045f),
            ("DesertScorpionWalk", 0.06f), ("DesertScorpionWall", 0.06f),
            ("DuneSplicerHead", 0.012f), ("TombCrawlerHead", 0.008f)));

        // ---- Surface: Snow (pre-Hardmode) --------------------------------
        mod.AddSpawnPool("SnowDay", new SpawnPool(
            ("IceSlime", 0.35f),
            ("SnowFlinx", 0.20f),
            ("SpikedIceSlime", 0.10f),
            ("BlueSlime", 0.25f),
            ("GreenSlime", 0.10f),
            ("ZombieEskimo", 0.03f), ("ArmedZombieEskimo", 0.03f)));

        mod.AddSpawnPool("SnowNight", new SpawnPool(
            ("IceBat", 0.20f),
            ("SpikedIceSlime", 0.15f),
            ("IceSlime", 0.15f),
            ("Zombie", 0.18f),
            ("DemonEye", 0.12f),
            ("BlueSlime", 0.08f), ("GreenSlime", 0.09f),
            ("ZombieEskimo", 0.03f), ("ArmedZombieEskimo", 0.03f)));

        // ---- Surface: Snow (Hardmode: Wolf / Ice Elemental) --------------
        mod.AddSpawnPool("SnowHardmodeDay", new SpawnPool(
            ("SnowFlinx", 0.22f), ("IceSlime", 0.18f), ("IceTortoise", 0.16f),
            ("IceElemental", 0.14f), ("SpikedIceSlime", 0.10f), ("BlueSlime", 0.08f),
            ("Wolf", 0.10f), ("IceBat", 0.06f), ("IceGolem", 0.04f)));

        mod.AddSpawnPool("SnowHardmodeNight", new SpawnPool(
            ("IceBat", 0.16f), ("Werewolf", 0.14f), ("IceTortoise", 0.12f),
            ("IceElemental", 0.13f), ("Wolf", 0.12f), ("SpikedIceSlime", 0.08f),
            ("DemonEye", 0.08f), ("Zombie", 0.08f), ("BlueSlime", 0.05f),
            ("GreenSlime", 0.04f), ("IceGolem", 0.03f)));

        // ---- Surface: Jungle (pre-Hardmode) ------------------------------
        mod.AddSpawnPool("JungleDay", new SpawnPool(
            ("ManEater", 0.25f),
            ("Snatcher", 0.20f),
            ("JungleBat", 0.15f),
            ("GreenSlime", 0.22f),
            ("BlueSlime", 0.13f),
            ("Hornet", 0.05f)));

        mod.AddSpawnPool("JungleNight", new SpawnPool(
            ("JungleBat", 0.30f),
            ("ManEater", 0.20f),
            ("Snatcher", 0.15f),
            ("Zombie", 0.18f),
            ("DemonEye", 0.15f),
            ("DoctorBones", 0.02f)));

        mod.AddSpawnPool("JungleHardmodeDay", new SpawnPool(
            ("MossHornet", 0.20f), ("Derpling", 0.20f), ("ManEater", 0.12f),
            ("Snatcher", 0.10f), ("JungleBat", 0.10f), ("Hornet", 0.08f),
            ("Bee", 0.06f), ("Arapaima", 0.04f), ("HornetFatty", 0.06f),
            ("HornetHoney", 0.04f)));

        mod.AddSpawnPool("JungleHardmodeNight", new SpawnPool(
            ("MossHornet", 0.22f), ("Derpling", 0.18f), ("ManEater", 0.10f),
            ("Snatcher", 0.10f), ("JungleBat", 0.18f), ("Zombie", 0.10f),
            ("Bee", 0.05f), ("DoctorBones", 0.02f), ("Arapaima", 0.04f),
            ("HornetFatty", 0.01f)));

        // ---- Corruption / Crimson surface (pre-Hardmode) -----------------
        mod.AddSpawnPool("CorruptionDay", new SpawnPool(
            ("EaterOfSouls", 0.45f), ("DemonEye", 0.12f), ("GreenSlime", 0.20f),
            ("CorruptBunny", 0.05f), ("CorruptGoldfish", 0.04f), ("CorruptPenguin", 0.04f),
            ("DevourerHead", 0.10f)));
        mod.AddSpawnPool("CorruptionNight", new SpawnPool(
            ("EaterOfSouls", 0.40f), ("DemonEye", 0.20f), ("Zombie", 0.08f),
            ("GreenSlime", 0.07f), ("CorruptBunny", 0.05f), ("CorruptGoldfish", 0.04f),
            ("CorruptPenguin", 0.04f), ("DevourerHead", 0.12f)));
        mod.AddSpawnPool("CrimsonDay", new SpawnPool(
            ("Crimera", 0.34f), ("FaceMonster", 0.20f), ("BloodCrawler", 0.14f),
            ("DemonEye", 0.12f), ("CrimsonBunny", 0.05f), ("CrimsonGoldfish", 0.04f),
            ("CrimsonPenguin", 0.04f), ("BloodCrawlerWall", 0.04f)));
        mod.AddSpawnPool("CrimsonNight", new SpawnPool(
            ("Crimera", 0.28f), ("FaceMonster", 0.18f), ("BloodCrawler", 0.20f),
            ("DemonEye", 0.12f), ("Zombie", 0.06f), ("CrimsonBunny", 0.04f),
            ("CrimsonGoldfish", 0.03f), ("CrimsonPenguin", 0.03f),
            ("BloodCrawlerWall", 0.04f)));

        // ---- Surface: Hallow (pre-Hardmode fallback keys; normally hardmode) --
        mod.AddSpawnPool("HallowDay", new SpawnPool(
            ("RainbowSlime", 0.40f), ("BlueSlime", 0.30f), ("GreenSlime", 0.29f),
            ("GoldenSlime", 0.01f)));
        mod.AddSpawnPool("HallowNight", new SpawnPool(
            ("RainbowSlime", 0.20f), ("Zombie", 0.25f), ("DemonEye", 0.25f),
            ("BlueSlime", 0.15f), ("GreenSlime", 0.14f), ("GoldenSlime", 0.01f)));

        // ---- Underground (depth 1): slimes/worms; Hardmode adds armor/sludge --
        mod.AddSpawnPool("UndergroundDay", new SpawnPool(
            ("GreenSlime", 0.34f), ("BlueSlime", 0.24f), ("MotherSlime", 0.12f),
            ("GiantWormHead", 0.20f), ("CaveBat", 0.10f)));
        mod.AddSpawnPool("UndergroundNight", new SpawnPool(
            ("GreenSlime", 0.30f), ("BlueSlime", 0.24f), ("MotherSlime", 0.14f),
            ("GiantWormHead", 0.20f), ("CaveBat", 0.12f)));
        mod.AddSpawnPool("UndergroundHardmodeDay", new SpawnPool(
            ("GreenSlime", 0.20f), ("BlueSlime", 0.14f), ("MotherSlime", 0.10f),
            ("DiggerHead", 0.14f), ("PossessedArmor", 0.20f), ("ToxicSludge", 0.16f),
            ("CaveBat", 0.06f)));
        mod.AddSpawnPool("UndergroundHardmodeNight", new SpawnPool(
            ("GreenSlime", 0.18f), ("BlueSlime", 0.14f), ("MotherSlime", 0.10f),
            ("DiggerHead", 0.14f), ("PossessedArmor", 0.22f), ("ToxicSludge", 0.16f),
            ("CaveBat", 0.06f)));

        // ---- Cavern (pre-Hardmode) ---------------------------------------
        mod.AddSpawnPool("CavernDay", new SpawnPool(
            ("BlueSlime", 0.10f), ("GreenSlime", 0.08f), ("MotherSlime", 0.08f),
            ("CaveBat", 0.12f), ("Skeleton", 0.14f), ("UndeadMiner", 0.08f),
            ("GiantWormHead", 0.10f), ("Piranha", 0.07f), ("LavaSlime", 0.05f),
            ("Tim", 0.006f), ("LostGirl", 0.010f), ("Nymph", 0.004f),
            ("DoctorBones", 0.005f), ("GreekSkeleton", 0.06f),
            ("GraniteGolem", 0.04f), ("GraniteFlyer", 0.05f),
            ("HeadacheSkeleton", 0.012f), ("MisassembledSkeleton", 0.012f),
            ("PantlessSkeleton", 0.012f), ("SkeletonTopHat", 0.009f),
            ("SkeletonAstonaut", 0.012f), ("SkeletonAlien", 0.012f),
            ("BoneThrowingSkeleton", 0.008f), ("BoneThrowingSkeleton2", 0.008f),
            ("BoneThrowingSkeleton3", 0.008f), ("BoneThrowingSkeleton4", 0.008f),
            ("CochinealBeetle", 0.02f), ("CyanBeetle", 0.02f), ("LacBeetle", 0.02f),
            ("WallCreeper", 0.03f)));
        mod.AddSpawnPool("CavernNight", new SpawnPool(
            ("BlueSlime", 0.09f), ("GreenSlime", 0.06f), ("MotherSlime", 0.10f),
            ("CaveBat", 0.12f), ("Skeleton", 0.14f), ("UndeadMiner", 0.08f),
            ("GiantWormHead", 0.10f), ("Piranha", 0.07f), ("LavaSlime", 0.06f),
            ("Tim", 0.008f), ("LostGirl", 0.012f), ("Nymph", 0.004f),
            ("DoctorBones", 0.008f), ("GreekSkeleton", 0.06f),
            ("GraniteGolem", 0.04f), ("GraniteFlyer", 0.05f),
            ("HeadacheSkeleton", 0.012f), ("MisassembledSkeleton", 0.012f),
            ("PantlessSkeleton", 0.012f), ("SkeletonTopHat", 0.009f),
            ("SkeletonAstonaut", 0.012f), ("SkeletonAlien", 0.012f),
            ("BoneThrowingSkeleton", 0.008f), ("BoneThrowingSkeleton2", 0.008f),
            ("BoneThrowingSkeleton3", 0.008f), ("BoneThrowingSkeleton4", 0.008f),
            ("CochinealBeetle", 0.02f), ("CyanBeetle", 0.02f), ("LacBeetle", 0.02f),
            ("WallCreeper", 0.03f)));

        // ---- Cavern (Hardmode) -------------------------------------------
        mod.AddSpawnPool("CavernHardmodeDay", new SpawnPool(
            ("BlueSlime", 0.06f), ("GreenSlime", 0.04f), ("MotherSlime", 0.05f),
            ("CaveBat", 0.06f), ("GiantBat", 0.10f), ("Skeleton", 0.08f),
            ("ArmoredSkeleton", 0.10f), ("SkeletonArcher", 0.08f), ("RuneWizard", 0.05f),
            ("UndeadMiner", 0.04f), ("DiggerHead", 0.05f), ("Piranha", 0.04f),
            ("LavaSlime", 0.04f), ("PossessedArmor", 0.08f), ("ToxicSludge", 0.05f),
            ("BlackRecluse", 0.05f), ("VampireBat", 0.05f), ("Medusa", 0.03f),
            ("RockGolem", 0.02f), ("Mimic", 0.004f), ("Tim", 0.003f),
            ("LostGirl", 0.006f), ("Nymph", 0.003f), ("DoctorBones", 0.004f),
            ("GreekSkeleton", 0.04f), ("GraniteGolem", 0.03f), ("GraniteFlyer", 0.04f),
            ("CochinealBeetle", 0.015f), ("CyanBeetle", 0.015f), ("LacBeetle", 0.015f),
            ("WallCreeper", 0.02f), ("BlackRecluseWall", 0.02f)));
        mod.AddSpawnPool("CavernHardmodeNight", new SpawnPool(
            ("BlueSlime", 0.05f), ("GreenSlime", 0.03f), ("MotherSlime", 0.06f),
            ("CaveBat", 0.05f), ("GiantBat", 0.11f), ("Skeleton", 0.06f),
            ("ArmoredSkeleton", 0.10f), ("SkeletonArcher", 0.08f), ("RuneWizard", 0.06f),
            ("UndeadMiner", 0.04f), ("DiggerHead", 0.05f), ("Piranha", 0.04f),
            ("LavaSlime", 0.05f), ("PossessedArmor", 0.10f), ("ToxicSludge", 0.04f),
            ("BlackRecluse", 0.06f), ("VampireBat", 0.06f), ("Medusa", 0.03f),
            ("RockGolem", 0.02f), ("Mimic", 0.004f), ("Tim", 0.004f),
            ("LostGirl", 0.007f), ("Nymph", 0.003f), ("DoctorBones", 0.006f),
            ("GreekSkeleton", 0.04f), ("GraniteGolem", 0.03f), ("GraniteFlyer", 0.04f),
            ("CochinealBeetle", 0.015f), ("CyanBeetle", 0.015f), ("LacBeetle", 0.015f),
            ("WallCreeper", 0.02f), ("BlackRecluseWall", 0.02f)));

        // ---- Glowing Mushroom biome --------------------------------------
        mod.AddSpawnPool("MushroomDay", new SpawnPool(
            ("AnomuraFungus", 0.28f), ("MushiLadybug", 0.26f), ("FungiBulb", 0.18f),
            ("ZombieMushroom", 0.14f), ("ZombieMushroomHat", 0.14f)));
        mod.AddSpawnPool("MushroomNight", new SpawnPool(
            ("AnomuraFungus", 0.26f), ("MushiLadybug", 0.24f), ("FungiBulb", 0.16f),
            ("ZombieMushroom", 0.17f), ("ZombieMushroomHat", 0.17f)));
        mod.AddSpawnPool("MushroomHardmodeDay", new SpawnPool(
            ("AnomuraFungus", 0.21f), ("MushiLadybug", 0.21f), ("GiantFungiBulb", 0.16f),
            ("FungiBulb", 0.04f), ("ZombieMushroom", 0.19f), ("ZombieMushroomHat", 0.19f)));
        mod.AddSpawnPool("MushroomHardmodeNight", new SpawnPool(
            ("AnomuraFungus", 0.19f), ("MushiLadybug", 0.19f), ("GiantFungiBulb", 0.16f),
            ("FungiBulb", 0.04f), ("ZombieMushroom", 0.21f), ("ZombieMushroomHat", 0.21f)));
        mod.AddSpawnPool("MushroomCavernHardmodeDay", new SpawnPool(
            ("SporeBat", 0.20f), ("SporeSkeleton", 0.18f), ("AnomuraFungus", 0.14f),
            ("MushiLadybug", 0.14f), ("GiantFungiBulb", 0.10f), ("FungiBulb", 0.04f),
            ("FungoFish", 0.06f), ("ZombieMushroom", 0.06f), ("ZombieMushroomHat", 0.06f)));
        mod.AddSpawnPool("MushroomCavernHardmodeNight", new SpawnPool(
            ("SporeBat", 0.24f), ("SporeSkeleton", 0.20f), ("AnomuraFungus", 0.12f),
            ("MushiLadybug", 0.12f), ("GiantFungiBulb", 0.08f), ("FungiBulb", 0.04f),
            ("FungoFish", 0.06f), ("ZombieMushroom", 0.06f), ("ZombieMushroomHat", 0.06f)));

        // ---- Aether / Shimmer -------------------------------------------
        // Vanilla Hallow-style enemies (Pixie/Gastropod/Illuminant*) require Hardmode.
        mod.AddSpawnPool("AetherDay", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("BlueSlime", 0.35f), ("GreenSlime", 0.30f)));
        mod.AddSpawnPool("AetherNight", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("BlueSlime", 0.35f), ("GreenSlime", 0.30f)));
        mod.AddSpawnPool("AetherHardmodeDay", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("Pixie", 0.20f), ("BlueSlime", 0.15f),
            ("GreenSlime", 0.15f), ("Gastropod", 0.15f)));
        mod.AddSpawnPool("AetherHardmodeNight", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("Pixie", 0.20f), ("IlluminantBat", 0.15f),
            ("IlluminantSlime", 0.15f), ("Gastropod", 0.15f)));
        // Aether is a cavern mini-biome; depth-keyed lookups use Cavern* keys.
        mod.AddSpawnPool("AetherCavernDay", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("BlueSlime", 0.35f), ("GreenSlime", 0.30f)));
        mod.AddSpawnPool("AetherCavernNight", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("BlueSlime", 0.35f), ("GreenSlime", 0.30f)));
        mod.AddSpawnPool("AetherCavernHardmodeDay", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("Pixie", 0.20f), ("BlueSlime", 0.15f),
            ("GreenSlime", 0.15f), ("Gastropod", 0.15f)));
        mod.AddSpawnPool("AetherCavernHardmodeNight", new SpawnPool(
            ("ShimmerSlime", 0.35f), ("Pixie", 0.20f), ("IlluminantBat", 0.15f),
            ("IlluminantSlime", 0.15f), ("Gastropod", 0.15f)));

        // ---- Snow caverns -------------------------------------------------
        mod.AddSpawnPool("SnowCavernDay", new SpawnPool(
            ("IceSlime", 0.20f), ("SpikedIceSlime", 0.20f), ("IceBat", 0.20f),
            ("SnowFlinx", 0.12f), ("UndeadViking", 0.12f), ("ZombieEskimo", 0.06f),
            ("CaveBat", 0.10f)));
        mod.AddSpawnPool("SnowCavernNight", new SpawnPool(
            ("IceBat", 0.24f), ("SpikedIceSlime", 0.18f),
            ("IceSlime", 0.12f), ("SnowFlinx", 0.12f), ("UndeadViking", 0.12f),
            ("CaveBat", 0.12f), ("ZombieEskimo", 0.10f)));
        mod.AddSpawnPool("SnowCavernHardmodeDay", new SpawnPool(
            ("IceTortoise", 0.18f), ("IceElemental", 0.14f), ("IceMimic", 0.03f),
            ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f), ("SpikedIceSlime", 0.10f),
            ("IceBat", 0.12f), ("SnowFlinx", 0.08f), ("Wolf", 0.05f)));
        mod.AddSpawnPool("SnowCavernHardmodeNight", new SpawnPool(
            ("IceBat", 0.18f), ("IceTortoise", 0.14f), ("IceElemental", 0.14f),
            ("IceMimic", 0.04f), ("ArmoredViking", 0.15f), ("IcyMerman", 0.15f),
            ("SpikedIceSlime", 0.08f), ("Wolf", 0.06f), ("SnowFlinx", 0.06f)));

        // ---- Jungle caverns ----------------------------------------------
        mod.AddSpawnPool("JungleCavernDay", new SpawnPool(
            ("SpikedJungleSlime", 0.28f), ("ManEater", 0.22f),
            ("Snatcher", 0.16f), ("JungleBat", 0.14f), ("Hornet", 0.05f),
            ("HornetFatty", 0.03f), ("HornetHoney", 0.03f), ("HornetLeafy", 0.03f),
            ("HornetSpikey", 0.03f), ("HornetStingy", 0.03f)));
        mod.AddSpawnPool("JungleCavernNight", new SpawnPool(
            ("SpikedJungleSlime", 0.24f), ("ManEater", 0.18f),
            ("Snatcher", 0.16f), ("JungleBat", 0.24f), ("Hornet", 0.04f),
            ("HornetFatty", 0.025f), ("HornetHoney", 0.025f), ("HornetLeafy", 0.025f),
            ("HornetSpikey", 0.025f), ("HornetStingy", 0.025f)));
        mod.AddSpawnPool("JungleCavernHardmodeDay", new SpawnPool(
            ("GiantTortoise", 0.11f), ("JungleCreeper", 0.11f), ("MossHornet", 0.12f),
            ("Moth", 0.07f), ("Derpling", 0.07f), ("ToxicSludge", 0.10f),
            ("SpikedJungleSlime", 0.07f), ("ManEater", 0.05f), ("Snatcher", 0.05f),
            ("AngryTrapper", 0.10f), ("BigMimicJungle", 0.015f), ("HornetFatty", 0.015f),
            ("HornetHoney", 0.015f), ("HornetLeafy", 0.015f), ("HornetSpikey", 0.015f),
            ("HornetStingy", 0.015f), ("JungleBat", 0.05f), ("Arapaima", 0.03f),
            ("JungleCreeperWall", 0.015f)));
        mod.AddSpawnPool("JungleCavernHardmodeNight", new SpawnPool(
            ("GiantTortoise", 0.11f), ("JungleCreeper", 0.11f), ("MossHornet", 0.12f),
            ("Moth", 0.10f), ("Derpling", 0.07f), ("ToxicSludge", 0.07f),
            ("SpikedJungleSlime", 0.05f), ("JungleBat", 0.08f), ("Snatcher", 0.05f),
            ("AngryTrapper", 0.10f), ("DoctorBones", 0.02f), ("BigMimicJungle", 0.015f),
            ("HornetFatty", 0.015f), ("HornetHoney", 0.015f), ("HornetLeafy", 0.015f),
            ("HornetSpikey", 0.015f), ("HornetStingy", 0.015f), ("Arapaima", 0.03f),
            ("JungleCreeperWall", 0.015f)));

        // ---- Underworld (pre-Hardmode) -----------------------------------
        mod.AddSpawnPool("UnderworldDay", new SpawnPool(
            ("Hellbat", 0.30f), ("Demon", 0.24f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.30f),
            ("FireImp", 0.06f), ("BurningSphere", 0.005f), ("BoneSerpentHead", 0.045f)));
        mod.AddSpawnPool("UnderworldNight", new SpawnPool(
            ("Hellbat", 0.30f), ("Demon", 0.25f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.29f),
            ("FireImp", 0.06f), ("BurningSphere", 0.005f), ("BoneSerpentHead", 0.045f)));

        // Hardmode Underworld before any mechanical boss: Demon Tax Collector only.
        mod.AddSpawnPool("UnderworldHardmodeDay", new SpawnPool(
            ("Hellbat", 0.28f), ("Demon", 0.22f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.28f),
            ("FireImp", 0.06f), ("BurningSphere", 0.005f), ("BoneSerpentHead", 0.04f),
            ("DemonTaxCollector", 0.035f)));
        mod.AddSpawnPool("UnderworldHardmodeNight", new SpawnPool(
            ("Hellbat", 0.28f), ("Demon", 0.23f), ("VoodooDemon", 0.05f), ("LavaSlime", 0.27f),
            ("FireImp", 0.06f), ("BurningSphere", 0.005f), ("BoneSerpentHead", 0.04f),
            ("DemonTaxCollector", 0.035f)));

        // Hardmode Underworld after any mechanical boss: Lava Bat + Red Devil unlock.
        mod.AddSpawnPool("UnderworldMechDay", new SpawnPool(
            ("Hellbat", 0.22f), ("Demon", 0.18f), ("VoodooDemon", 0.04f), ("LavaSlime", 0.20f),
            ("FireImp", 0.05f), ("BurningSphere", 0.005f), ("BoneSerpentHead", 0.035f),
            ("DemonTaxCollector", 0.02f), ("Lavabat", 0.12f), ("RedDevil", 0.08f)));
        mod.AddSpawnPool("UnderworldMechNight", new SpawnPool(
            ("Hellbat", 0.22f), ("Demon", 0.18f), ("VoodooDemon", 0.04f), ("LavaSlime", 0.20f),
            ("FireImp", 0.05f), ("BurningSphere", 0.005f), ("BoneSerpentHead", 0.035f),
            ("DemonTaxCollector", 0.02f), ("Lavabat", 0.12f), ("RedDevil", 0.08f)));

        // ---- Corruption / Crimson Hardmode surface -----------------------
        mod.AddSpawnPool("CorruptionHardmodeDay", new SpawnPool(
            ("EaterOfSouls", 0.30f), ("Corruptor", 0.20f), ("Clinger", 0.12f),
            ("CursedHammer", 0.14f), ("DemonEye", 0.10f), ("GreenSlime", 0.07f),
            ("CorruptSlime", 0.04f), ("Slimer", 0.03f)));
        mod.AddSpawnPool("CorruptionHardmodeNight", new SpawnPool(
            ("EaterOfSouls", 0.26f), ("Corruptor", 0.20f), ("Clinger", 0.10f),
            ("CursedHammer", 0.16f), ("DemonEye", 0.12f), ("Zombie", 0.07f),
            ("CorruptSlime", 0.05f), ("Slimer", 0.04f)));

        mod.AddSpawnPool("CrimsonHardmodeDay", new SpawnPool(
            ("Crimera", 0.24f), ("Herpling", 0.16f), ("Crimslime", 0.12f),
            ("FaceMonster", 0.10f), ("BloodCrawler", 0.10f), ("CrimsonAxe", 0.13f),
            ("DemonEye", 0.09f), ("FloatyGross", 0.06f)));
        mod.AddSpawnPool("CrimsonHardmodeNight", new SpawnPool(
            ("Crimera", 0.20f), ("Herpling", 0.16f), ("FloatyGross", 0.12f),
            ("IchorSticker", 0.12f), ("CrimsonAxe", 0.13f), ("BloodCrawler", 0.10f),
            ("FaceMonster", 0.08f), ("Crimslime", 0.09f)));

        mod.AddSpawnPool("CorruptionCavernHardmodeDay", new SpawnPool(
            ("EaterOfSouls", 0.14f), ("Corruptor", 0.12f), ("Clinger", 0.12f), ("CursedHammer", 0.12f),
            ("ArmoredSkeleton", 0.08f), ("MotherSlime", 0.05f),
            ("DarkMummy", 0.09f), ("CorruptBunny", 0.02f), ("CorruptGoldfish", 0.02f),
            ("CorruptPenguin", 0.02f), ("BigMimicCorruption", 0.015f), ("PigronCorruption", 0.035f),
            ("DiggerHead", 0.012f), ("SeekerHead", 0.012f), ("CorruptSlime", 0.05f),
            ("Slimer", 0.04f), ("GiantBat", 0.06f), ("SkeletonArcher", 0.04f),
            ("UndeadMiner", 0.03f)));
        mod.AddSpawnPool("CorruptionCavernHardmodeNight", new SpawnPool(
            ("EaterOfSouls", 0.14f), ("Corruptor", 0.12f), ("Clinger", 0.09f), ("CursedHammer", 0.15f),
            ("ArmoredSkeleton", 0.08f), ("MotherSlime", 0.05f),
            ("DarkMummy", 0.09f), ("CorruptBunny", 0.02f), ("CorruptGoldfish", 0.02f),
            ("CorruptPenguin", 0.02f), ("BigMimicCorruption", 0.015f), ("PigronCorruption", 0.035f),
            ("DiggerHead", 0.012f), ("SeekerHead", 0.012f), ("CorruptSlime", 0.05f),
            ("Slimer", 0.04f), ("GiantBat", 0.06f), ("SkeletonArcher", 0.04f),
            ("UndeadMiner", 0.03f)));
        mod.AddSpawnPool("CrimsonCavernHardmodeDay", new SpawnPool(
            ("Crimera", 0.16f), ("Herpling", 0.13f), ("Crimslime", 0.09f), ("FloatyGross", 0.09f),
            ("IchorSticker", 0.16f), ("CrimsonAxe", 0.13f), ("BloodCrawler", 0.05f),
            ("FaceMonster", 0.05f), ("BigMimicCrimson", 0.015f), ("BloodFeeder", 0.03f),
            ("BloodJelly", 0.03f), ("PigronCrimson", 0.035f), ("GiantBat", 0.06f),
            ("SkeletonArcher", 0.04f), ("UndeadMiner", 0.03f), ("BloodMummy", 0.03f)));
        mod.AddSpawnPool("CrimsonCavernHardmodeNight", new SpawnPool(
            ("Crimera", 0.16f), ("Herpling", 0.13f), ("Crimslime", 0.09f), ("FloatyGross", 0.09f),
            ("IchorSticker", 0.16f), ("CrimsonAxe", 0.13f), ("BloodCrawler", 0.05f),
            ("FaceMonster", 0.05f), ("BigMimicCrimson", 0.015f), ("BloodFeeder", 0.03f),
            ("BloodJelly", 0.03f), ("PigronCrimson", 0.035f), ("GiantBat", 0.06f),
            ("SkeletonArcher", 0.04f), ("UndeadMiner", 0.03f), ("BloodMummy", 0.03f)));

        // ---- Hallow (Hardmode) -------------------------------------------
        mod.AddSpawnPool("HallowHardmodeDay", new SpawnPool(
            ("Pixie", 0.40f), ("RainbowSlime", 0.20f), ("BlueSlime", 0.10f),
            ("GreenSlime", 0.10f), ("Gastropod", 0.05f), ("EnchantedSword", 0.05f),
            ("Unicorn", 0.10f)));
        mod.AddSpawnPool("HallowHardmodeNight", new SpawnPool(
            ("Pixie", 0.30f), ("RainbowSlime", 0.18f), ("WanderingEye", 0.15f),
            ("Zombie", 0.12f), ("DemonEye", 0.12f), ("Gastropod", 0.05f),
            ("Unicorn", 0.08f)));
        mod.AddSpawnPool("HallowCavernHardmodeDay", new SpawnPool(
            ("ChaosElemental", 0.18f), ("EnchantedSword", 0.16f), ("IlluminantBat", 0.12f),
            ("IlluminantSlime", 0.12f), ("Gastropod", 0.12f), ("Pixie", 0.10f),
            ("LightMummy", 0.10f), ("BigMimicHallow", 0.015f), ("PigronHallow", 0.035f),
            ("ArmoredSkeleton", 0.04f), ("SkeletonArcher", 0.02f)));
        mod.AddSpawnPool("HallowCavernHardmodeNight", new SpawnPool(
            ("ChaosElemental", 0.17f), ("EnchantedSword", 0.15f), ("IlluminantBat", 0.16f),
            ("IlluminantSlime", 0.11f), ("Gastropod", 0.11f), ("Pixie", 0.08f),
            ("LightMummy", 0.10f), ("BigMimicHallow", 0.015f), ("PigronHallow", 0.035f),
            ("ArmoredSkeleton", 0.04f), ("SkeletonArcher", 0.02f)));

        // ---- Underworld handled above ------------------------------------

        // ---- Dungeon (pre-Plantera roster; also used before Hardmode) ----
        mod.AddSpawnPool("DungeonCavernDay", new SpawnPool(
            ("DungeonSlime", 0.22f), ("AngryBonesBig", 0.15f), ("AngryBonesBigMuscle", 0.15f),
            ("AngryBonesBigHelmet", 0.10f), ("AngryBones", 0.18f), ("DarkCaster", 0.06f),
            ("CursedSkull", 0.08f), ("LibrarianSkeleton", 0.02f),
            ("WaterBoltMimic", 0.02f)));
        mod.AddSpawnPool("DungeonCavernNight", new SpawnPool(
            ("DungeonSlime", 0.20f), ("AngryBonesBig", 0.15f), ("AngryBonesBigMuscle", 0.15f),
            ("AngryBonesBigHelmet", 0.10f), ("AngryBones", 0.14f), ("DarkCaster", 0.09f),
            ("CursedSkull", 0.11f), ("LibrarianSkeleton", 0.02f),
            ("WaterBoltMimic", 0.02f)));

        // Vanilla hardDungeon = Hardmode && downedPlantBoss. Only selected after Plantera.
        mod.AddSpawnPool("DungeonCavernHardmodeDay", new SpawnPool(
            ("ArmoredSkeleton", 0.08f), ("Paladin", 0.03f), ("SkeletonCommando", 0.07f),
            ("TacticalSkeleton", 0.07f), ("SkeletonSniper", 0.07f), ("Necromancer", 0.05f),
            ("RaggedCaster", 0.05f), ("DiabolistRed", 0.03f), ("DiabolistWhite", 0.03f),
            ("GiantCursedSkull", 0.05f), ("ShadowFlameApparition", 0.03f),
            ("RustyArmoredBonesAxe", 0.05f), ("RustyArmoredBonesFlail", 0.035f),
            ("RustyArmoredBonesSword", 0.04f), ("RustyArmoredBonesSwordNoArmor", 0.03f),
            ("BlueArmoredBones", 0.04f), ("BlueArmoredBonesMace", 0.03f),
            ("BlueArmoredBonesNoPants", 0.03f), ("BlueArmoredBonesSword", 0.03f),
            ("HellArmoredBones", 0.04f), ("HellArmoredBonesSpikeShield", 0.03f),
            ("HellArmoredBonesMace", 0.03f), ("HellArmoredBonesSword", 0.03f),
            ("BoneLee", 0.02f), ("DungeonSpirit", 0.03f),
            ("DungeonSlime", 0.03f), ("AngryBonesBig", 0.03f),
            ("AngryBonesBigMuscle", 0.03f), ("AngryBonesBigHelmet", 0.03f),
            ("AngryBones", 0.03f), ("DarkCaster", 0.02f), ("CursedSkull", 0.02f),
            ("RaggedCasterOpenCoat", 0.02f), ("NecromancerArmored", 0.02f),
            ("LibrarianSkeleton", 0.015f), ("WaterBoltMimic", 0.015f)));
        mod.AddSpawnPool("DungeonCavernHardmodeNight", new SpawnPool(
            ("ArmoredSkeleton", 0.08f), ("Paladin", 0.04f), ("SkeletonCommando", 0.07f),
            ("TacticalSkeleton", 0.07f), ("SkeletonSniper", 0.07f), ("Necromancer", 0.05f),
            ("RaggedCaster", 0.05f), ("DiabolistRed", 0.03f), ("DiabolistWhite", 0.03f),
            ("GiantCursedSkull", 0.05f), ("ShadowFlameApparition", 0.03f),
            ("RustyArmoredBonesAxe", 0.05f), ("RustyArmoredBonesFlail", 0.035f),
            ("RustyArmoredBonesSword", 0.04f), ("RustyArmoredBonesSwordNoArmor", 0.03f),
            ("BlueArmoredBones", 0.04f), ("BlueArmoredBonesMace", 0.03f),
            ("BlueArmoredBonesNoPants", 0.03f), ("BlueArmoredBonesSword", 0.03f),
            ("HellArmoredBones", 0.04f), ("HellArmoredBonesSpikeShield", 0.03f),
            ("HellArmoredBonesMace", 0.03f), ("HellArmoredBonesSword", 0.03f),
            ("BoneLee", 0.02f), ("DungeonSpirit", 0.03f),
            ("DungeonSlime", 0.03f), ("AngryBonesBig", 0.03f),
            ("AngryBonesBigMuscle", 0.03f), ("AngryBonesBigHelmet", 0.03f),
            ("AngryBones", 0.03f), ("DarkCaster", 0.02f), ("CursedSkull", 0.02f),
            ("RaggedCasterOpenCoat", 0.02f), ("NecromancerArmored", 0.02f),
            ("LibrarianSkeleton", 0.015f), ("WaterBoltMimic", 0.015f)));

        // ---- Ocean (surface water) ---------------------------------------
        mod.AddSpawnPool("OceanDay", new SpawnPool(
            ("PinkJellyfish", 0.38f), ("SeaSnail", 0.18f), ("Squid", 0.16f),
            ("Shark", 0.08f), ("Crab", 0.12f), ("FlyingFish", 0.08f)));
        mod.AddSpawnPool("OceanNight", new SpawnPool(
            ("PinkJellyfish", 0.40f), ("SeaSnail", 0.16f), ("Squid", 0.16f),
            ("Shark", 0.10f), ("Crab", 0.10f), ("FlyingFish", 0.08f)));
        mod.AddSpawnPool("OceanHardmodeDay", new SpawnPool(
            ("PinkJellyfish", 0.26f), ("SeaSnail", 0.14f), ("Squid", 0.12f),
            ("Shark", 0.09f), ("Crab", 0.07f), ("FlyingFish", 0.06f),
            ("Orca", 0.10f), ("GreenJellyfish", 0.09f), ("AnglerFish", 0.07f)));
        mod.AddSpawnPool("OceanHardmodeNight", new SpawnPool(
            ("PinkJellyfish", 0.28f), ("SeaSnail", 0.12f), ("Squid", 0.12f),
            ("Shark", 0.09f), ("Crab", 0.07f), ("FlyingFish", 0.06f),
            ("Orca", 0.10f), ("GreenJellyfish", 0.09f), ("AnglerFish", 0.07f)));

        // ---- Jungle Temple (Lihzahrd zone; both stage keys share roster) --
        mod.AddSpawnPool("TempleCavernDay", new SpawnPool(
            ("Lihzahrd", 0.54f), ("FlyingSnake", 0.34f), ("LihzahrdCrawler", 0.12f)));
        mod.AddSpawnPool("TempleCavernNight", new SpawnPool(
            ("Lihzahrd", 0.54f), ("FlyingSnake", 0.34f), ("LihzahrdCrawler", 0.12f)));
        mod.AddSpawnPool("TempleCavernHardmodeDay", new SpawnPool(
            ("Lihzahrd", 0.54f), ("FlyingSnake", 0.34f), ("LihzahrdCrawler", 0.12f)));
        mod.AddSpawnPool("TempleCavernHardmodeNight", new SpawnPool(
            ("Lihzahrd", 0.54f), ("FlyingSnake", 0.34f), ("LihzahrdCrawler", 0.12f)));

        // Default fallback
        mod.AddSpawnPool("Default", new SpawnPool(
            ("GreenSlime", 1.0f)));
    }
}
