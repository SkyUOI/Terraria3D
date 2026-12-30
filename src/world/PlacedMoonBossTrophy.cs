using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>Metadata for a placeable wall decoration or Master relic.</summary>
public readonly record struct MoonBossTrophyInfo(
    string ItemId,
    string BossType,
    bool IsRelic,
    int StyleIndex,
    string Kind,
    int WallTile = 240)
{
    // Local offsets from the clicked air cell, X to the viewer's right, Y up.
    public Rect2I Footprint => WallTile switch
    {
        241 => new Rect2I(-1, -1, 4, 3),
        242 => new Rect2I(-2, -1, 6, 4),
        245 => new Rect2I(0, -1, 2, 3),
        246 => new Rect2I(-1, -1, 3, 2),
        _ => new Rect2I(-1, -1, 3, 3),
    };
}

/// <summary>
/// Vanilla 1.4.6.2 item placement mapping for wall decorations
/// (TileIDs 240–242, 245, 246, 440) and all Master relics (TileID 617 / Extra_198
/// frames 0-27). All names match the existing ItemRegistry IDs.
/// </summary>
public static class MoonBossTrophyCatalog
{
    public const int TrophyTileId = 240;
    public const int RelicTileId = 617;
    public const int TrophyFrameSize = 54;
    public const int TrophyColumns = 36;
    public const int RelicFrameWidth = 50;
    public const int RelicFrames = 28;

    private static MoonBossTrophyInfo Painting(string id, int style, int tile = 240) =>
        new(id, string.Empty, false, style, "Painting", tile);

    public static readonly Dictionary<string, MoonBossTrophyInfo> All = new()
    {
        ["Catacomb"] = Painting("Catacomb", 0, 241),
        ["GemLockRuby"] = new("GemLockRuby", string.Empty, false, 0, "GemLock", 440),
        ["GemLockSapphire"] = new("GemLockSapphire", string.Empty, false, 1, "GemLock", 440),
        ["GemLockEmerald"] = new("GemLockEmerald", string.Empty, false, 2, "GemLock", 440),
        ["GemLockTopaz"] = new("GemLockTopaz", string.Empty, false, 3, "GemLock", 440),
        ["GemLockAmethyst"] = new("GemLockAmethyst", string.Empty, false, 4, "GemLock", 440),
        ["GemLockDiamond"] = new("GemLockDiamond", string.Empty, false, 5, "GemLock", 440),
        ["GemLockAmber"] = new("GemLockAmber", string.Empty, false, 6, "GemLock", 440),
        ["EyeofCthulhuTrophy"] = new("EyeofCthulhuTrophy", "EyeOfCthulhu", false, 0, "Trophy"),
        ["EaterofWorldsTrophy"] = new("EaterofWorldsTrophy", "EaterOfWorlds", false, 1, "Trophy"),
        ["BrainofCthulhuTrophy"] = new("BrainofCthulhuTrophy", "BrainOfCthulhu", false, 2, "Trophy"),
        ["SkeletronTrophy"] = new("SkeletronTrophy", "Skeletron", false, 3, "Trophy"),
        ["QueenBeeTrophy"] = new("QueenBeeTrophy", "QueenBee", false, 4, "Trophy"),
        ["WallofFleshTrophy"] = new("WallofFleshTrophy", "WallOfFlesh", false, 5, "Trophy"),
        ["DestroyerTrophy"] = new("DestroyerTrophy", "Destroyer", false, 6, "Trophy"),
        ["SkeletronPrimeTrophy"] = new("SkeletronPrimeTrophy", "SkeletronPrime", false, 7, "Trophy"),
        ["RetinazerTrophy"] = new("RetinazerTrophy", "Retinazer", false, 8, "Trophy"),
        ["SpazmatismTrophy"] = new("SpazmatismTrophy", "Spazmatism", false, 9, "Trophy"),
        ["PlanteraTrophy"] = new("PlanteraTrophy", "Plantera", false, 10, "Trophy"),
        ["GolemTrophy"] = new("GolemTrophy", "Golem", false, 11, "Trophy"),
        ["MourningWoodTrophy"] = new("MourningWoodTrophy", "MourningWood", false, 36, "Trophy"),
        ["PumpkingTrophy"] = new("PumpkingTrophy", "Pumpking", false, 37, "Trophy"),
        ["IceQueenTrophy"] = new("IceQueenTrophy", "IceQueen", false, 38, "Trophy"),
        ["SantaNK1Trophy"] = new("SantaNK1Trophy", "SantaNK1", false, 39, "Trophy"),
        ["EverscreamTrophy"] = new("EverscreamTrophy", "Everscream", false, 40, "Trophy"),
        ["GoldfishTrophy"] = new("GoldfishTrophy", "Goldfish", false, 50, "Trophy"),
        ["BunnyfishTrophy"] = new("BunnyfishTrophy", "Bunnyfish", false, 51, "Trophy"),
        ["SwordfishTrophy"] = new("SwordfishTrophy", "Swordfish", false, 52, "Trophy"),
        ["SharkteethTrophy"] = new("SharkteethTrophy", "Sharkteeth", false, 53, "Trophy"),
        ["KingSlimeTrophy"] = new("KingSlimeTrophy", "KingSlime", false, 54, "Trophy"),
        ["DukeFishronTrophy"] = new("DukeFishronTrophy", "DukeFishron", false, 55, "Trophy"),
        ["AncientCultistTrophy"] = new("AncientCultistTrophy", "LunaticCultist", false, 56, "Trophy"),
        ["MartianSaucerTrophy"] = new("MartianSaucerTrophy", "MartianSaucer", false, 57, "Trophy"),
        ["FlyingDutchmanTrophy"] = new("FlyingDutchmanTrophy", "FlyingDutchman", false, 58, "Trophy"),
        ["MoonLordTrophy"] = new("MoonLordTrophy", "MoonLord", false, 59, "Trophy"),
        ["BossTrophyDarkmage"] = new("BossTrophyDarkmage", "DarkMage", false, 60, "Trophy"),
        ["BossTrophyBetsy"] = new("BossTrophyBetsy", "Betsy", false, 61, "Trophy"),
        ["BossTrophyOgre"] = new("BossTrophyOgre", "Ogre", false, 62, "Trophy"),
        ["FairyQueenTrophy"] = new("FairyQueenTrophy", "EmpressOfLight", false, 72, "Trophy"),
        ["QueenSlimeTrophy"] = new("QueenSlimeTrophy", "QueenSlime", false, 73, "Trophy"),
        ["DeerclopsTrophy"] = new("DeerclopsTrophy", "Deerclops", false, 75, "Trophy"),
        ["BloodMoonRising"] = Painting("BloodMoonRising", 12),
        ["TheHangedMan"] = Painting("TheHangedMan", 13),
        ["GloryoftheFire"] = Painting("GloryoftheFire", 14),
        ["BoneWarp"] = Painting("BoneWarp", 15),
        ["SkellingtonJSkellingsworth"] = Painting("SkellingtonJSkellingsworth", 18),
        ["TheCursedMan"] = Painting("TheCursedMan", 19),
        ["Sunflowers"] = Painting("Sunflowers", 20),
        ["TerrarianGothic"] = Painting("TerrarianGothic", 21),
        ["GuidePicasso"] = Painting("GuidePicasso", 22),
        ["TheGuardiansGaze"] = Painting("TheGuardiansGaze", 23),
        ["FatherofSomeone"] = Painting("FatherofSomeone", 24),
        ["NurseLisa"] = Painting("NurseLisa", 25),
        ["Discover"] = Painting("Discover", 26),
        ["HandEarth"] = Painting("HandEarth", 27),
        ["OldMiner"] = Painting("OldMiner", 28),
        ["Skelehead"] = Painting("Skelehead", 29),
        ["ImpFace"] = Painting("ImpFace", 30),
        ["OminousPresence"] = Painting("OminousPresence", 31),
        ["ShiningMoon"] = Painting("ShiningMoon", 32),
        ["TheMerchant"] = Painting("TheMerchant", 33),
        ["CrownoDevoursHisLunch"] = Painting("CrownoDevoursHisLunch", 34),
        ["RareEnchantment"] = Painting("RareEnchantment", 35),
        ["AndrewSphinx"] = Painting("AndrewSphinx", 63),
        ["WatchfulAntlion"] = Painting("WatchfulAntlion", 64),
        ["BurningSpirit"] = Painting("BurningSpirit", 65),
        ["JawsOfDeath"] = Painting("JawsOfDeath", 66),
        ["TheSandsOfSlime"] = Painting("TheSandsOfSlime", 67),
        ["SnakesIHateSnakes"] = Painting("SnakesIHateSnakes", 68),
        ["GolfPainting3"] = Painting("GolfPainting3", 69),
        ["Nevermore"] = Painting("Nevermore", 70),
        ["Reborn"] = Painting("Reborn", 71),
        ["DarkSideHallow"] = Painting("DarkSideHallow", 74),
        ["Outcast"] = Painting("Outcast", 76),
        ["FairyGuides"] = Painting("FairyGuides", 77),
        ["AHorribleNightforAlchemy"] = Painting("AHorribleNightforAlchemy", 78),
        ["MorningHunt"] = Painting("MorningHunt", 79),
        ["SuspiciouslySparkly"] = Painting("SuspiciouslySparkly", 80),
        ["Requiem"] = Painting("Requiem", 81),
        ["CatSword"] = Painting("CatSword", 82),
        ["KargohsSummon"] = Painting("KargohsSummon", 83),
        ["HighPitch"] = Painting("HighPitch", 84),
        ["AMachineforTerrarians"] = Painting("AMachineforTerrarians", 85),
        ["TerraBladeChronicles"] = Painting("TerraBladeChronicles", 86),
        ["BennyWarhol"] = Painting("BennyWarhol", 87),
        ["LizardKing"] = Painting("LizardKing", 88),
        ["MySon"] = Painting("MySon", 89),
        ["Duality"] = Painting("Duality", 90),
        ["ParsecPals"] = Painting("ParsecPals", 91),
        ["ThisIsCanonNow"] = Painting("ThisIsCanonNow", 93),
        ["OfSeaAndDreams"] = Painting("OfSeaAndDreams", 94),
        ["TheRunicPixie"] = Painting("TheRunicPixie", 95),
        ["BannerOfTheBeast"] = Painting("BannerOfTheBeast", 96),
        ["PaintingDarkForebodings"] = Painting("PaintingDarkForebodings", 97),
        ["PaintingBouldChoices"] = Painting("PaintingBouldChoices", 98),
        ["PaintingGermanZenith"] = Painting("PaintingGermanZenith", 99),
        ["PaintingRemix"] = Painting("PaintingRemix", 100),
        ["WallSkeleton"] = new("WallSkeleton", string.Empty, false, 16, "WallDecor"),
        ["HangingSkeleton"] = new("HangingSkeleton", string.Empty, false, 17, "WallDecor"),
        ["BlacksmithRack"] = new("BlacksmithRack", string.Empty, false, 41, "WallDecor"),
        ["CarpentryRack"] = new("CarpentryRack", string.Empty, false, 42, "WallDecor"),
        ["HelmetRack"] = new("HelmetRack", string.Empty, false, 43, "WallDecor"),
        ["SpearRack"] = new("SpearRack", string.Empty, false, 44, "WallDecor"),
        ["SwordRack"] = new("SwordRack", string.Empty, false, 45, "WallDecor"),
        ["LifePreserver"] = new("LifePreserver", string.Empty, false, 46, "WallDecor"),
        ["ShipsWheel"] = new("ShipsWheel", string.Empty, false, 47, "WallDecor"),
        ["CompassRose"] = new("CompassRose", string.Empty, false, 48, "WallDecor"),
        ["WallAnchor"] = new("WallAnchor", string.Empty, false, 49, "WallDecor"),
        ["SunOrnament"] = new("SunOrnament", string.Empty, false, 92, "WallDecor"),
        ["Waldo"] = Painting("Waldo", 0, 245),
        ["Darkness"] = Painting("Darkness", 1, 245),
        ["DarkSoulReaper"] = Painting("DarkSoulReaper", 2, 245),
        ["Land"] = Painting("Land", 3, 245),
        ["TrappedGhost"] = Painting("TrappedGhost", 4, 245),
        ["AmericanExplosive"] = Painting("AmericanExplosive", 5, 245),
        ["GloriousNight"] = Painting("GloriousNight", 6, 245),
        ["BandageBoy"] = Painting("BandageBoy", 7, 245),
        ["DivineEye"] = Painting("DivineEye", 8, 245),
        ["GolfPainting2"] = Painting("GolfPainting2", 9, 245),
        ["GhostManifestation"] = Painting("GhostManifestation", 10, 245),
        ["WickedUndead"] = Painting("WickedUndead", 11, 245),
        ["BloodyGoblet"] = Painting("BloodyGoblet", 12, 245),
        ["PaintingOfALass"] = Painting("PaintingOfALass", 13, 245),
        ["SufficientlyAdvanced"] = Painting("SufficientlyAdvanced", 14, 245),
        ["StrangeGrowth"] = Painting("StrangeGrowth", 15, 245),
        ["HappyLittleTree"] = Painting("HappyLittleTree", 19, 245),
        ["StrangeDeadFellows"] = Painting("StrangeDeadFellows", 20, 245),
        ["Secrets"] = Painting("Secrets", 21, 245),
        ["Thunderbolt"] = Painting("Thunderbolt", 22, 245),
        ["Crustography"] = Painting("Crustography", 23, 245),
        ["TheWerewolf"] = Painting("TheWerewolf", 24, 245),
        ["BlessingfromTheHeavens"] = Painting("BlessingfromTheHeavens", 25, 245),
        ["LoveisintheTrashSlot"] = Painting("LoveisintheTrashSlot", 26, 245),
        ["Fangs"] = Painting("Fangs", 27, 245),
        ["HailtotheKing"] = Painting("HailtotheKing", 28, 245),
        ["Crystallize"] = Painting("Crystallize", 29, 245),
        ["StickmanVsTerrTerr"] = Painting("StickmanVsTerrTerr", 30, 245),
        ["PaintingItsScragglinTime"] = Painting("PaintingItsScragglinTime", 31, 245),
        ["DemonsEye"] = Painting("DemonsEye", 0, 246),
        ["FindingGold"] = Painting("FindingGold", 1, 246),
        ["FirstEncounter"] = Painting("FirstEncounter", 2, 246),
        ["GoodMorning"] = Painting("GoodMorning", 3, 246),
        ["UndergroundReward"] = Painting("UndergroundReward", 4, 246),
        ["ThroughtheWindow"] = Painting("ThroughtheWindow", 5, 246),
        ["PlaceAbovetheClouds"] = Painting("PlaceAbovetheClouds", 6, 246),
        ["DoNotStepontheGrass"] = Painting("DoNotStepontheGrass", 7, 246),
        ["ColdWatersintheWhiteLand"] = Painting("ColdWatersintheWhiteLand", 8, 246),
        ["LightlessChasms"] = Painting("LightlessChasms", 9, 246),
        ["TheLandofDeceivingLooks"] = Painting("TheLandofDeceivingLooks", 10, 246),
        ["Daylight"] = Painting("Daylight", 11, 246),
        ["SecretoftheSands"] = Painting("SecretoftheSands", 12, 246),
        ["DeadlandComesAlive"] = Painting("DeadlandComesAlive", 13, 246),
        ["EvilPresence"] = Painting("EvilPresence", 14, 246),
        ["SkyGuardian"] = Painting("SkyGuardian", 15, 246),
        ["LivingGore"] = Painting("LivingGore", 16, 246),
        ["FlowingMagma"] = Painting("FlowingMagma", 17, 246),
        ["Holly"] = Painting("Holly", 18, 246),
        ["GolfPainting4"] = Painting("GolfPainting4", 19, 246),
        ["StillLife"] = Painting("StillLife", 20, 246),
        ["SeeTheWorldForWhatItIs"] = Painting("SeeTheWorldForWhatItIs", 21, 246),
        ["WhatLurksBelow"] = Painting("WhatLurksBelow", 22, 246),
        ["ThisIsGettingOutOfHand"] = Painting("ThisIsGettingOutOfHand", 23, 246),
        ["Buddies"] = Painting("Buddies", 24, 246),
        ["MidnightSun"] = Painting("MidnightSun", 25, 246),
        ["CouchGag"] = Painting("CouchGag", 26, 246),
        ["SilentFish"] = Painting("SilentFish", 27, 246),
        ["TheDuke"] = Painting("TheDuke", 28, 246),
        ["RoyalRomance"] = Painting("RoyalRomance", 29, 246),
        ["Bioluminescence"] = Painting("Bioluminescence", 30, 246),
        ["Wildflowers"] = Painting("Wildflowers", 31, 246),
        ["VikingVoyage"] = Painting("VikingVoyage", 32, 246),
        ["Bifrost"] = Painting("Bifrost", 33, 246),
        ["Heartlands"] = Painting("Heartlands", 34, 246),
        ["ForestTroll"] = Painting("ForestTroll", 35, 246),
        ["AuroraBorealis"] = Painting("AuroraBorealis", 36, 246),
        ["TheEyeSeestheEnd"] = Painting("TheEyeSeestheEnd", 0, 242),
        ["SomethingEvilisWatchingYou"] = Painting("SomethingEvilisWatchingYou", 1, 242),
        ["TheTwinsHaveAwoken"] = Painting("TheTwinsHaveAwoken", 2, 242),
        ["TheScreamer"] = Painting("TheScreamer", 3, 242),
        ["GoblinsPlayingPoker"] = Painting("GoblinsPlayingPoker", 4, 242),
        ["Dryadisque"] = Painting("Dryadisque", 5, 242),
        ["Impact"] = Painting("Impact", 6, 242),
        ["PoweredbyBirds"] = Painting("PoweredbyBirds", 7, 242),
        ["TheDestroyer"] = Painting("TheDestroyer", 8, 242),
        ["ThePersistencyofEyes"] = Painting("ThePersistencyofEyes", 9, 242),
        ["UnicornCrossingtheHallows"] = Painting("UnicornCrossingtheHallows", 10, 242),
        ["GreatWave"] = Painting("GreatWave", 11, 242),
        ["StarryNight"] = Painting("StarryNight", 12, 242),
        ["FacingtheCerebralMastermind"] = Painting("FacingtheCerebralMastermind", 13, 242),
        ["LakeofFire"] = Painting("LakeofFire", 14, 242),
        ["TrioSuperHeroes"] = Painting("TrioSuperHeroes", 15, 242),
        ["TheCreationoftheGuide"] = Painting("TheCreationoftheGuide", 16, 242),
        ["JackingSkeletron"] = Painting("JackingSkeletron", 17, 242),
        ["BitterHarvest"] = Painting("BitterHarvest", 18, 242),
        ["BloodMoonCountess"] = Painting("BloodMoonCountess", 19, 242),
        ["HallowsEve"] = Painting("HallowsEve", 20, 242),
        ["MorbidCuriosity"] = Painting("MorbidCuriosity", 21, 242),
        ["TigerSkin"] = Painting("TigerSkin", 22, 242),
        ["LeopardSkin"] = Painting("LeopardSkin", 23, 242),
        ["ZebraSkin"] = Painting("ZebraSkin", 24, 242),
        ["TreasureMap"] = Painting("TreasureMap", 25, 242),
        ["PillaginMePixels"] = Painting("PillaginMePixels", 26, 242),
        ["PaintingCastleMarsberg"] = Painting("PaintingCastleMarsberg", 27, 242),
        ["PaintingMartiaLisa"] = Painting("PaintingMartiaLisa", 28, 242),
        ["PaintingTheTruthIsUpThere"] = Painting("PaintingTheTruthIsUpThere", 29, 242),
        ["SparkyPainting"] = Painting("SparkyPainting", 30, 242),
        ["PaintingAcorns"] = Painting("PaintingAcorns", 31, 242),
        ["PaintingColdSnap"] = Painting("PaintingColdSnap", 32, 242),
        ["PaintingCursedSaint"] = Painting("PaintingCursedSaint", 33, 242),
        ["PaintingSnowfellas"] = Painting("PaintingSnowfellas", 34, 242),
        ["PaintingTheSeason"] = Painting("PaintingTheSeason", 35, 242),
        ["MoonLordPainting"] = Painting("MoonLordPainting", 36, 242),
        ["LifeAboveTheSand"] = Painting("LifeAboveTheSand", 37, 242),
        ["Oasis"] = Painting("Oasis", 38, 242),
        ["PrehistoryPreserved"] = Painting("PrehistoryPreserved", 39, 242),
        ["AncientTablet"] = Painting("AncientTablet", 40, 242),
        ["Uluru"] = Painting("Uluru", 41, 242),
        ["VisitingThePyramids"] = Painting("VisitingThePyramids", 42, 242),
        ["GolfPainting1"] = Painting("GolfPainting1", 43, 242),
        ["Graveyard"] = Painting("Graveyard", 44, 242),
        ["Princess64"] = Painting("Princess64", 45, 242),
        ["PaintingWilson"] = Painting("PaintingWilson", 46, 242),
        ["PaintingWillow"] = Painting("PaintingWillow", 47, 242),
        ["PaintingWendy"] = Painting("PaintingWendy", 48, 242),
        ["PaintingWolfgang"] = Painting("PaintingWolfgang", 49, 242),
        ["RemnantsofDevotion"] = Painting("RemnantsofDevotion", 50, 242),
        ["NotSoLostInParadise"] = Painting("NotSoLostInParadise", 51, 242),
        ["OcularResonance"] = Painting("OcularResonance", 52, 242),
        ["WingsofEvil"] = Painting("WingsofEvil", 53, 242),
        ["Constellation"] = Painting("Constellation", 54, 242),
        ["Eyezorhead"] = Painting("Eyezorhead", 55, 242),
        ["DreadoftheRedSea"] = Painting("DreadoftheRedSea", 56, 242),
        ["DoNotEattheVileMushroom"] = Painting("DoNotEattheVileMushroom", 57, 242),
        ["YuumaTheBlueTiger"] = Painting("YuumaTheBlueTiger", 58, 242),
        ["MoonmanandCompany"] = Painting("MoonmanandCompany", 59, 242),
        ["SunshineofIsrapony"] = Painting("SunshineofIsrapony", 60, 242),
        ["Purity"] = Painting("Purity", 61, 242),
        ["LadyOfTheLake"] = Painting("LadyOfTheLake", 62, 242),
        ["PlacePainting"] = Painting("PlacePainting", 63, 242),
        ["PrincessStyle"] = Painting("PrincessStyle", 64, 242),
        ["HoplitePizza"] = Painting("HoplitePizza", 65, 242),
        ["QueenOfBees"] = Painting("QueenOfBees", 66, 242),
        ["TheSeaOfSilence"] = Painting("TheSeaOfSilence", 67, 242),
        ["HeroesFromAnotherWorld"] = Painting("HeroesFromAnotherWorld", 68, 242),
        ["EaterOfLife"] = Painting("EaterOfLife", 69, 242),
        ["WinterAtVaringskollen"] = Painting("WinterAtVaringskollen", 70, 242),
        ["CozyWindow"] = Painting("CozyWindow", 71, 242),
        ["PaintingKaguya"] = Painting("PaintingKaguya", 72, 242),
        ["PaintingRPlace2023"] = Painting("PaintingRPlace2023", 73, 242),
        ["PaintingGermanBeer"] = Painting("PaintingGermanBeer", 74, 242),
        ["EyeofCthulhuMasterTrophy"] = new("EyeofCthulhuMasterTrophy", "EyeOfCthulhu", true, 0, "Relic"),
        ["EaterofWorldsMasterTrophy"] = new("EaterofWorldsMasterTrophy", "EaterOfWorlds", true, 1, "Relic"),
        ["BrainofCthulhuMasterTrophy"] = new("BrainofCthulhuMasterTrophy", "BrainOfCthulhu", true, 2, "Relic"),
        ["SkeletronMasterTrophy"] = new("SkeletronMasterTrophy", "Skeletron", true, 3, "Relic"),
        ["QueenBeeMasterTrophy"] = new("QueenBeeMasterTrophy", "QueenBee", true, 4, "Relic"),
        ["KingSlimeMasterTrophy"] = new("KingSlimeMasterTrophy", "KingSlime", true, 5, "Relic"),
        ["WallofFleshMasterTrophy"] = new("WallofFleshMasterTrophy", "WallOfFlesh", true, 6, "Relic"),
        ["TwinsMasterTrophy"] = new("TwinsMasterTrophy", "Twins", true, 7, "Relic"),
        ["DestroyerMasterTrophy"] = new("DestroyerMasterTrophy", "Destroyer", true, 8, "Relic"),
        ["SkeletronPrimeMasterTrophy"] = new("SkeletronPrimeMasterTrophy", "SkeletronPrime", true, 9, "Relic"),
        ["PlanteraMasterTrophy"] = new("PlanteraMasterTrophy", "Plantera", true, 10, "Relic"),
        ["GolemMasterTrophy"] = new("GolemMasterTrophy", "Golem", true, 11, "Relic"),
        ["DukeFishronMasterTrophy"] = new("DukeFishronMasterTrophy", "DukeFishron", true, 12, "Relic"),
        ["LunaticCultistMasterTrophy"] = new("LunaticCultistMasterTrophy", "LunaticCultist", true, 13, "Relic"),
        ["MoonLordMasterTrophy"] = new("MoonLordMasterTrophy", "MoonLord", true, 14, "Relic"),
        ["UFOMasterTrophy"] = new("UFOMasterTrophy", "MartianSaucer", true, 15, "Relic"),
        ["FlyingDutchmanMasterTrophy"] = new("FlyingDutchmanMasterTrophy", "FlyingDutchman", true, 16, "Relic"),
        ["MourningWoodMasterTrophy"] = new("MourningWoodMasterTrophy", "MourningWood", true, 17, "Relic"),
        ["PumpkingMasterTrophy"] = new("PumpkingMasterTrophy", "Pumpking", true, 18, "Relic"),
        ["IceQueenMasterTrophy"] = new("IceQueenMasterTrophy", "IceQueen", true, 19, "Relic"),
        ["EverscreamMasterTrophy"] = new("EverscreamMasterTrophy", "Everscream", true, 20, "Relic"),
        ["SantankMasterTrophy"] = new("SantankMasterTrophy", "SantaNK1", true, 21, "Relic"),
        ["DarkMageMasterTrophy"] = new("DarkMageMasterTrophy", "DarkMage", true, 22, "Relic"),
        ["OgreMasterTrophy"] = new("OgreMasterTrophy", "Ogre", true, 23, "Relic"),
        ["BetsyMasterTrophy"] = new("BetsyMasterTrophy", "Betsy", true, 24, "Relic"),
        ["FairyQueenMasterTrophy"] = new("FairyQueenMasterTrophy", "EmpressOfLight", true, 25, "Relic"),
        ["QueenSlimeMasterTrophy"] = new("QueenSlimeMasterTrophy", "QueenSlime", true, 26, "Relic"),
        ["DeerclopsMasterTrophy"] = new("DeerclopsMasterTrophy", "Deerclops", true, 27, "Relic"),
    };

    public static readonly string[] AllItemIds = [.. All.Keys];

    public static bool TryGet(string? itemId, out MoonBossTrophyInfo info)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            info = default;
            return false;
        }
        return All.TryGetValue(itemId, out info);
    }
}

/// <summary>
/// Placed 3D wall trophy (authentic Tiles_240 54x54 placeStyle frame)
/// or Master relic (Tiles_617 pedestal + floating Extra_198 28-frame golden relic head).
/// </summary>
public partial class PlacedMoonBossTrophy : Node3D
{
    public string ItemId { get; set; } = "MourningWoodTrophy";
    public Vector3I VoxelPos { get; set; }
    public bool IsNetworkProxy { get; set; }

    public bool IsRelic => Info.IsRelic;
    public string BossType => Info.BossType;
    public string Kind => Info.Kind;
    public int Variant { get; internal set; }
    public string GemId => Info.WallTile == 440 ? "Large" + ItemId["GemLock".Length..] : string.Empty;
    public bool GemInserted => Info.WallTile == 440 && Variant == 1;
    public int StyleIndex => ItemId switch
    {
        "StrangeGrowth" when Variant is >= 0 and < 4 => Info.StyleIndex + Variant,
        "Catacomb" when Variant is >= 0 and < 9 => Variant,
        _ => Info.StyleIndex,
    };
    public string TextureName => IsRelic ? "Extra_198" : $"Tiles_{Info.WallTile}";
    public string BaseTextureName => IsRelic ? "Tiles_617" : $"Tiles_{Info.WallTile}";
    public int RelicFrameIndex => IsRelic ? Info.StyleIndex : -1;
    // Tile 242 fills 27 rows per column. Tiles 245 and 246 use a single row or column.
    public int TrophyFrameColumn => IsRelic ? -1 : Info.WallTile switch
    {
        242 => StyleIndex / 27,
        241 or 246 => 0,
        _ => StyleIndex % MoonBossTrophyCatalog.TrophyColumns,
    };
    public int TrophyFrameRow => IsRelic ? -1 : Info.WallTile switch
    {
        242 => StyleIndex % 27,
        241 or 246 => StyleIndex,
        440 => GemInserted ? 1 : 0,
        _ => StyleIndex / MoonBossTrophyCatalog.TrophyColumns,
    };
    public float LastBobOffset { get; private set; }
    public bool HasRelicBody => _relicBody != null && GodotObject.IsInstanceValid(_relicBody);
    public string RelicSpriteName => HasRelicBody ? "Extra_198" : string.Empty;
    public int RelicFrameCount => HasRelicBody ? MoonBossTrophyCatalog.RelicFrames : 2;

    private MoonBossTrophyInfo Info => MoonBossTrophyCatalog.TryGet(ItemId, out var info)
        ? info
        : new MoonBossTrophyInfo("MourningWoodTrophy", "MourningWood", false, 36, "Trophy");
    private MeshInstance3D? _relicBody;
    private float _animClock;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("placed_moon_boss_trophy");
        if (GetParent() is Main trophyMain)
            trophyMain.SpatialIndex.RegisterTrophy(this);
        BuildVisual();
    }

    public override void _ExitTree()
    {
        if (GetParent() is Main trophyMain)
            trophyMain.SpatialIndex.UnregisterTrophy(this);
        base._ExitTree();
    }

    private void BuildVisual()
    {
        if (Info.IsRelic)
            BuildRelicVisual();
        else
            BuildWallVisual();
    }

    // VoxelPos is the origin air cell. Zero normal preserves legacy floor saves.
    public Vector3I WallNormal { get; set; }

    public bool CoversCell(Vector3I cell)
    {
        var d = cell - VoxelPos;
        if (WallNormal == Vector3I.Zero) return d == Vector3I.Zero;
        return d.X * WallNormal.X + d.Z * WallNormal.Z == 0 &&
            Info.Footprint.HasPoint(new Vector2I(d.X * WallNormal.Z - d.Z * WallNormal.X, d.Y));
    }

    private MeshInstance3D? _wallModel;
    internal Vector3 DropPosition => GlobalPosition + (Vector3)WallNormal * (Constants.BlockSize * 0.5f);

    private ArrayMesh WallMesh()
    {
        var mesh = PlacedHouseItem.MeshFor(ItemId)!;
        if (GemInserted) return mesh.GetMeta("style_1").As<ArrayMesh>();
        return StyleIndex == Info.StyleIndex ? mesh : mesh.GetMeta($"style_{StyleIndex}").As<ArrayMesh>();
    }

    internal void SetWallVariant(int variant)
    {
        Variant = variant;
        if (_wallModel != null)
            _wallModel.Mesh = WallMesh();
    }

    internal void SetGemInserted(bool inserted) => SetWallVariant(inserted ? 1 : 0);

    internal static bool IsValidWallVariant(string itemId, int variant) => variant >= 0 && itemId switch
    {
        "GemLockRuby" or "GemLockSapphire" or "GemLockEmerald" or "GemLockTopaz" or
            "GemLockAmethyst" or "GemLockDiamond" or "GemLockAmber" => variant <= 1,
        "StrangeGrowth" => variant < 4,
        "Catacomb" => variant < 9,
        _ => variant == 0,
    };

    /// <summary>Host placement / client mirror factory for wall-mounted trophies, paintings and Gem Locks.</summary>
    internal static PlacedMoonBossTrophy? SpawnWall(Main main, string itemId, Vector3I solid,
        Vector3I normal, int variant, bool isNetworkProxy)
    {
        if (main?.Terrain == null || normal.Y != 0 || !WallSystem.IsUnitAxis(normal) ||
            !MoonBossTrophyCatalog.TryGet(itemId, out var info) || info.IsRelic ||
            !IsValidWallVariant(itemId, variant)) return null;
        var center = main.Terrain.ToGlobal((Vector3)solid + Vector3.One * 0.5f);
        var trophy = new PlacedMoonBossTrophy
        {
            ItemId = itemId,
            VoxelPos = solid + normal,
            WallNormal = normal,
            Variant = variant,
            IsNetworkProxy = isNetworkProxy,
            Position = center + (Vector3)normal * (Constants.BlockSize * 0.5f + 0.023f),
        };
        main.AddChild(trophy);
        return trophy;
    }

    /// <summary>Host placement / client mirror factory for floor-mounted Master Relics (tile 617).</summary>
    internal static PlacedMoonBossTrophy? SpawnRelic(Main main, string itemId, Vector3I voxelPos, bool isNetworkProxy)
    {
        if (main?.Terrain == null || !MoonBossTrophyCatalog.TryGet(itemId, out var info) || !info.IsRelic)
            return null;
        var relic = new PlacedMoonBossTrophy
        {
            ItemId = itemId,
            VoxelPos = voxelPos,
            WallNormal = Vector3I.Zero,
            IsNetworkProxy = isNetworkProxy,
            Position = main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f)),
        };
        main.AddChild(relic);
        return relic;
    }

    /// <summary>Host/local reclaim of a floor relic; clients submit a host-authoritative request.</summary>
    internal bool TakeRelic(Main main)
    {
        if (!IsRelic || IsQueuedForDeletion()) return false;
        main.MiningSystem?.ClearFurnitureDamage(VoxelPos, ItemId);
        var net = main.Network;
        if (net is { SessionActive: true, IsClient: true })
            return net.RequestRelicRemove(VoxelPos);
        if (main.SpawnManager.SpawnDroppedItem(ItemId, 1, GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.5f)) == null)
            return false;
        if (net is { SessionActive: true, IsHosting: true })
            net.NotifyHostRelicRemoved(VoxelPos);
        QueueFree();
        return true;
    }

    private void BuildWallVisual()
    {
        SetProcess(false);
        if (WallNormal != Vector3I.Zero)
            Rotation = Vector3.Up * Mathf.Atan2(WallNormal.X, WallNormal.Z);
        var bounds = Info.Footprint;
        var bottom = new Vector3(bounds.Position.X + (bounds.Size.X - 1) * 0.5f, bounds.Position.Y - 0.5f, 0);
        AddChild(_wallModel = new MeshInstance3D
        {
            Name = Kind + "Model",
            Mesh = WallMesh(),
            Position = WallNormal == Vector3I.Zero ? Vector3.Zero : bottom * Constants.BlockSize,
            Scale = Vector3.One * (2 * Pixel),
        });
    }

    private const float Pixel = Constants.BlockSize / 16f;
    private const int HaloCopies = 6;
    private MultiMesh _halo = null!;
    private StandardMaterial3D _haloMaterial = null!;
    private Texture2D _dustAtlas = null!;
    private readonly RandomNumberGenerator _random = new();
    private VisibleOnScreenNotifier3D? _visibility;
    private readonly List<Spark> _sparks = new();
    private double _ticks;

    private sealed class Spark(Sprite3D sprite)
    {
        public readonly Sprite3D Sprite = sprite;
        public float Size, Angle;
        public bool Growing;
    }

    private void BuildRelicVisual()
    {
        var pedestal = PlacedHouseItem.MeshFor(ItemId)!;
        var body = pedestal.GetMeta("relic_body").As<ArrayMesh>();
        _dustAtlas = pedestal.GetMeta("dust43").As<Texture2D>();
        var scale = Vector3.One * (2 * Pixel);
        AddChild(new MeshInstance3D { Name = "Pedestal", Mesh = pedestal, Scale = scale });
        _relicBody = new MeshInstance3D { Name = "Relic", Mesh = body, Scale = scale };
        AddChild(_relicBody);

        // DrawMasterTrophies draws six additive, camera-plane copies. Keep depth
        // testing against the opaque statue and terrain, without casting shadows.
        _halo = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = body,
            InstanceCount = HaloCopies,
        };
        _haloMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = false,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
        AddChild(new MultiMeshInstance3D
        {
            Name = "MasterTrophyRelicGlow",
            Multimesh = _halo,
            MaterialOverride = _haloMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _visibility = new VisibleOnScreenNotifier3D
        {
            Aabb = new Aabb(new Vector3(-1, 0, -1), new Vector3(2, 2.5f, 2)),
        };
        AddChild(_visibility);
        _random.Randomize();
        if (GetParent() is Main { Player: { } player })
        {
            var dir = player.GlobalPosition - GlobalPosition;
            if (dir.X != 0 || dir.Z != 0) Rotation = Vector3.Up * Mathf.Atan2(dir.X, dir.Z);
        }
        _Process(0);
    }

    private float Brightness()
    {
        if (GetParent() is not Main main) return 1;
        float sun = main.DayCycleNode.SunEnergy;
        var cell = VoxelPos + Vector3I.Up * 2;
        if (main.Lighting is not { } lighting || !lighting.IsCellInsideLightGrid(cell))
            return Mathf.Clamp(sun, 0, 1);
        Color c = lighting.GetLocalLightAtCell(cell);
        return Mathf.Clamp(Mathf.Max(c.R, Mathf.Max(c.G, c.B)) + sun * lighting.GetSunlightAtCell(cell), 0, 1);
    }

    public override void _Process(double delta)
    {
        if (_relicBody == null) return;
        _animClock += (float)delta;
        float wave = Mathf.Sin(_animClock * Mathf.Tau / 5);
        // Screen Y points down in vanilla. Godot Y points up.
        LastBobOffset = -wave * 4 * Pixel;
        _relicBody.Position = Vector3.Up * LastBobOffset;
        var camera = GetViewport().GetCamera3D();
        Basis view = camera == null ? Basis.Identity : GlobalBasis.Inverse() * camera.GlobalBasis;
        float light = Brightness();
        float pulse = Mathf.Sin(_animClock * Mathf.Tau / 2) * 0.3f + 0.7f;
        _haloMaterial.AlbedoColor = new Color(1, 1, 1, light * 0.1f * pulse);
        for (int i = 0; i < HaloCopies; i++)
        {
            float angle = Mathf.Tau * i / HaloCopies;
            Vector3 offset = view * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            var transform = _relicBody.Transform;
            transform.Origin += offset * ((6 + wave * 2) * Pixel);
            _halo.SetInstanceTransform(i, transform);
        }

        if (_visibility?.IsOnScreen() != true) return;
        _ticks += delta * 60;
        while (_ticks >= 1)
        {
            _ticks--;
            StepDust(light);
        }
        foreach (var spark in _sparks)
            if (spark.Sprite.Visible)
                spark.Sprite.Basis = view * new Basis(Vector3.Back, spark.Angle).Scaled(Vector3.One * spark.Size);
    }

    private void StepDust(float light)
    {
        // Dust.UpdateDust type 43. Initial velocity is zero, no falling embers.
        foreach (var spark in _sparks)
        {
            if (!spark.Sprite.Visible) continue;
            spark.Angle += 0.1f * spark.Size;
            if (spark.Growing)
            {
                spark.Size += 0.09f;
                if (spark.Size >= 1) { spark.Size = 1; spark.Growing = false; }
            }
            else
            {
                if (spark.Size < 0.8f) spark.Size -= 0.01f;
                if (spark.Size < 0.5f) spark.Size -= 0.01f;
            }
            spark.Size -= 0.01f;
            if (spark.Size < 0.1f || light * spark.Size * 255 / 270 * 1.07f < 0.05f)
                spark.Sprite.Visible = false;
        }

        // DrawTiles_EmitParticles for the 3x4 footprint, Main.tileShine[617].
        int threshold = (int)(light * 255) / 30;
        if (threshold == 0) return;
        for (int x = -1; x <= 1; x++)
            for (int y = 0; y < 4; y++)
                if (_random.RandiRange(0, 399) < threshold) EmitSpark(x, y);
    }

    private void EmitSpark(int x, int y)
    {
        var spark = _sparks.Find(s => !s.Sprite.Visible);
        if (spark == null)
        {
            var sprite = new Sprite3D
            {
                Name = "Dust43",
                Texture = _dustAtlas,
                Vframes = 3,
                PixelSize = Pixel,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Shaded = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(sprite);
            spark = new Spark(sprite);
            _sparks.Add(spark);
        }
        spark.Size = (1 + _random.RandiRange(-20, 20) * 0.01f) * 0.5f;
        spark.Angle = 0;
        spark.Growing = true;
        spark.Sprite.Frame = _random.RandiRange(0, 2);
        spark.Sprite.Position = new Vector3(x * 16 - 8 + _random.RandiRange(4, 15),
            (y + 1) * 16 - _random.RandiRange(4, 15), _random.RandiRange(-16, 16)) * Pixel;
        spark.Sprite.Visible = true;
    }
}
