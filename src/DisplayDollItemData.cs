using System;
using System.Collections.Generic;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 display-doll item metadata condensed from Item.SetDefaults
/// (useStyle/holdStyle/mountType/accessory/slot fields) and
/// TEDisplayDoll.SupportedUseStylePoses. ItemType only carries a coarse category, so
/// these compact exception sets restore exact misc-slot acceptance, accessory-slot
/// classification and Use1..5 pose validity without duplicating the full item table.
/// </summary>
internal static class DisplayDollItemData
{
    /// <summary>AcceptedInWeaponSlot items that the coarse category heuristic rejects (e.g. hooks).</summary>
    public static readonly HashSet<string> MiscAcceptedOverrides = new(StringComparer.Ordinal)
    {
        "AmberHook", "AmethystHook", "BatHook", "CandyCaneHook", "CarbonGuitar",
        "CelestialWand", "ClosedVoidBag", "DiamondHook", "DualHook", "EmeraldHook",
        "FishHook", "GolfWhistle", "GrapplingHook", "IlluminantHook", "IvyWhip",
        "JimsDrone", "LunarHook", "PalworldTrustyDigtoise", "PeddlersSatchel", "RubyHook",
        "SapphireHook", "ShadowOrb", "Snowball", "SquirrelHook", "StaticHook",
        "TendonHook", "TopazHook", "UnicornonaStick", "VoidLens", "WispinaBottle",
        "WormHook", "ZephyrFish",
    };

    /// <summary>Items with useStyle==0 and holdStyle==0 that the coarse heuristic over-accepts.</summary>
    public static readonly HashSet<string> MiscRejected = new(StringComparer.Ordinal)
    {
        "AmanitaFungifin", "AncientCloth", "Angelfish", "AntlionMandible", "ApprenticeBait",
        "ArmoredCavefish", "AtlanticCod", "Bass", "Batfish", "BlackInk",
        "BlackLens", "BlackPearl", "BlackThread", "Blinkroot", "BloodyManowar",
        "BluePresent", "BlueSolution", "BoneFeather", "Bonefish", "BrokenBatWing",
        "BrokenHeroSword", "BumblebeeTuna", "Bunnyfish", "ButterflyDust", "CRTMonolith",
        "CanOfWorms", "CandyApple", "CandyCane", "CapnTunabeard", "Catfish",
        "ChaosFish", "ChippysWingsInactive", "ClothierVoodooDoll", "Cloudfish", "Clownfish",
        "Coal", "CorruptionKey", "CorruptionKeyMold", "CrimsonKey", "CrimsonKeyMold",
        "CrimsonTigerfish", "CursedFlame", "Cursedfish", "CyanHusk", "DD2EnergyCrystal",
        "Damselfish", "DarkBlueSolution", "DarkShard", "Daybloom", "Deathweed",
        "DemonicHellfish", "Derpfish", "DirtSolution", "Dirtfish", "DoubleCod",
        "DungeonDesertKey", "DynamiteFish", "EaterofPlankton", "Ebonkoi", "EchoCoating",
        "EchoMonolith", "EmptyBucket", "EmptyBullet", "EmptyDropper", "ExplosivePowder",
        "FallenStarfish", "Feather", "FireFeather", "Fireblossom", "FishBowl",
        "Fishotron", "Fishron", "FlarefinKoi", "FlinxFur", "Flounder",
        "FrostMinnow", "FrozenKey", "FrozenKeyMold", "GasTrap", "Gel",
        "GiantHarpyFeather", "GlowPaint", "GoldDust", "GoldGoldfishBowl", "GoldenCarp",
        "GoldenKey", "GolfBall", "GolfBallDyedBlack", "GolfBallDyedBlue", "GolfBallDyedBrown",
        "GolfBallDyedCyan", "GolfBallDyedGreen", "GolfBallDyedLimeGreen", "GolfBallDyedOrange", "GolfBallDyedPink",
        "GolfBallDyedPurple", "GolfBallDyedRed", "GolfBallDyedSkyBlue", "GolfBallDyedTeal", "GolfBallDyedViolet",
        "GolfBallDyedYellow", "GoodieBag", "GreenPresent", "GreenSolution", "GreenThread",
        "GuideVoodooDoll", "GuideVoodooFish", "HallowedKey", "HallowedKeyMold", "Harpyfish",
        "Hemopiranha", "HerbBag", "HeroicisWingsInactive", "Hook", "Hungerfish",
        "IceFeather", "Ichor", "Ichorfish", "IllegalGunParts", "InfectedScabbardfish",
        "Jewelfish", "JourneymanBait", "JungleKey", "JungleKeyMold", "LargeAmber",
        "LargeAmethyst", "LargeDiamond", "LargeEmerald", "LargeRuby", "LargeSapphire",
        "LargeTopaz", "Leather", "LightKey", "LightShard", "LockBox",
        "LunarTabletFragment", "ManaCloakStar", "MasterBait", "MechdusaSummon", "MirageFish",
        "Moonglow", "Mudfish", "MutantFlinxfin", "Nanites", "NebulaMonolith",
        "NebulaPickup1", "NebulaPickup2", "NebulaPickup3", "NeonTetra", "NightKey",
        "NoirMonolith", "ObsidianLockbox", "Obsidifish", "Oyster", "PalworldChilletEgg",
        "PalworldKinshipPeach", "PalworldLittleKinshipPeach", "Pengfish", "PinkGel", "PinkPearl",
        "PinkPricklyPear", "PixieDust", "Pixiefish", "PrincessFish", "Prismite",
        "PurpleMucos", "PurpleSolution", "RedHusk", "RedSnapper", "RedSolution",
        "RetroMonolith", "RockLobster", "Salmon", "SandSolution", "ScarabFish",
        "ScorpioFish", "ShadowKey", "SharkFin", "ShimmerMonolith", "Shiverthorn",
        "Shrimp", "Slimefish", "SnowSolution", "SolarMonolith", "SoulCake",
        "SoulofFlight", "SoundGun", "SpecularFish", "SpellTome", "Spiderfish",
        "StardustMonolith", "Stinkfish", "SugarPlum", "TatteredBeeWing", "TatteredCloth",
        "Terrarium", "TheFishofCthulu", "TropicalBarracuda", "Trout", "Tuna",
        "TundraTrout", "UnicornFish", "UnicornHorn", "UsedGasTrap", "VariegatedLardfish",
        "VialofVenom", "VioletHusk", "VoidMonolith", "VortexMonolith", "Waterleaf",
        "WhitePearl", "Wire", "WormTooth", "WormholePotion", "Wyverntail",
        "YellowPresent", "ZombieFish",
    };

    /// <summary>Misc items whose useStyle table allows only DisplayDollPoseID.Use1 (pose 4).</summary>
    public static readonly HashSet<string> PoseUse1Only = new(StringComparer.Ordinal)
    {
        "AbigailsFlower", "AegisCrystal", "AegisFruit", "Ale", "Ambrosia",
        "AmmoReservationPotion", "Apple", "AppleJuice", "ApplePie", "Apricot",
        "ArcaneCrystal", "ArcheryPotion", "ArtisanLoaf", "BBQRibs", "Bacon",
        "Banana", "BananaDaiquiri", "BananaSplit", "BattlePotion", "BiomeHairDye",
        "BiomeSightPotion", "BlackCurrant", "BlackenedFish", "BloodOrange", "BloodyMoscato",
        "BottledWater", "BowlofSoup", "BuilderPotion", "BunnyStew", "Burger",
        "CalmingPotion", "CelestialSigil", "CellPhone", "Cherry", "ChickenNugget",
        "ChocolateChipCookie", "ChristmasPudding", "Coconut", "CoffeeCup", "CombatBook",
        "CombatBookVolumeTwo", "CompanionCube", "CookedFish", "CookedMarshmallow", "CookedShrimp",
        "CratePotion", "CreamSoda", "CrimsonHeart", "DemonConch", "Dragonfruit",
        "Eggnog", "Elderberry", "EndurancePotion", "Escargot", "FeatherfallPotion",
        "FishingPotion", "FlaskofCursedFlames", "FlaskofFire", "FlaskofGold", "FlaskofIchor",
        "FlaskofNanites", "FlaskofParty", "FlaskofPoison", "FlaskofVenom", "FlipperPotion",
        "FriedEgg", "Fries", "FroggleBunwich", "FruitJuice", "FruitSalad",
        "GalaxyPearl", "GenderChangePotion", "GillsPotion", "GingerbreadCookie", "GoblinBattleStandard",
        "GoldenDelight", "GolfClubBronzeWedge", "GolfClubChlorophyteDriver", "GolfClubDiamondWedge", "GolfClubDriver",
        "GolfClubGoldWedge", "GolfClubIron", "GolfClubLeadPutter", "GolfClubMythrilIron", "GolfClubPearlwoodDriver",
        "GolfClubPutter", "GolfClubRustyPutter", "GolfClubShroomitePutter", "GolfClubStoneIron", "GolfClubTitaniumIron",
        "GolfClubWedge", "GolfClubWoodDriver", "GolfWhistle", "GrapeJuice", "Grapefruit",
        "Grapes", "GravitationPotion", "GreaterHealingPotion", "GreaterManaPotion", "GrilledSquirrel",
        "GrubSoup", "GummyWorm", "HairDyeRemover", "HealingPotion", "HeartreachPotion",
        "Honeyfin", "Hotdog", "HunterPotion", "IceCream", "IceMirror",
        "InfernoPotion", "InvisibilityPotion", "IronskinPotion", "JojaCola", "LawnMower",
        "Lemon", "Lemonade", "LesserHealingPotion", "LesserManaPotion", "LesserRestorationPotion",
        "LicenseBunny", "LicenseCat", "LicenseDog", "LifeCrystal", "LifeFruit",
        "LifeFruitHealingPotion", "LifeforcePotion", "LobsterTail", "LuckPotion", "LuckPotionGreater",
        "LuckPotionLesser", "MagicConch", "MagicMirror", "MagicPowerPotion", "ManaCrystal",
        "ManaPotion", "ManaRegenerationPotion", "Mango", "Marshmallow", "MedusaHead",
        "MilkCarton", "Milkshake", "MinecartPowerup", "MiningPotion", "MonsterLasagna",
        "Mushroom", "Nachos", "NaughtyPresent", "NightOwlPotion", "ObsidianSkinPotion",
        "PadThai", "Peach", "PeachSangria", "PeddlersSatchel", "Petalstorm",
        "Pho", "PinaColada", "Pineapple", "Pizza", "Plum",
        "Pomegranate", "PotatoChips", "PotionOfReturn", "PrismaticPunch", "PumpkinMoonMedallion",
        "PumpkinPie", "RagePotion", "Rambutan", "RecallPotion", "RedPotion",
        "RegenerationPotion", "RestorationPotion", "RoastedBird", "RoastedDuck", "RockCandy",
        "Sake", "Sashimi", "SauteedFrogLegs", "ScryingOrb", "SeafoodDinner",
        "ShadowOrb", "Shellphone", "ShellphoneDummy", "ShellphoneHell", "ShellphoneOcean",
        "ShellphoneSpawn", "ShinePotion", "ShrimpPoBoy", "ShuckedOyster", "SlimeCrown",
        "SmoothieofDarkness", "SnowGlobe", "SolarTablet", "SonarPotion", "Spaghetti",
        "SpelunkerPotion", "SpicyPepper", "Starfruit", "Steak", "StrangeBrew",
        "SugarCookie", "SummoningPotion", "SuperHealingPotion", "SuperManaPotion", "SuspiciousLookingEye",
        "SwiftnessPotion", "Teacup", "TeleportationPotion", "ThornsPotion", "TitanPotion",
        "TorchGodPotion", "TragicUmbrella", "TrapsightPotion", "TropicalSmoothie", "Umbrella",
        "WarmthPotion", "WaterWalkingPotion", "WormFood", "WrathPotion",
    };

    /// <summary>Misc items whose useStyle table allows Use1..Use3 (poses 4..6; useStyle 12).</summary>
    public static readonly HashSet<string> PoseUse1To3 = new(StringComparer.Ordinal)
    {
        "CarbonGuitar", "IvyGuitar",
    };

    /// <summary>AcceptedInWeaponSlot items whose useStyle has no SupportedUseStylePoses entry.</summary>
    public static readonly HashSet<string> PoseNone = new(StringComparer.Ordinal)
    {
        "MarshmallowonaStick", "UnicornonaStick",
    };

    /// <summary>Items with vanilla Item.accessory=true although ItemType.Category is not Accessory.</summary>
    public static readonly HashSet<string> AccessoryOverrides = new(StringComparer.Ordinal)
    {
        "CRTMonolith", "ClothierVoodooDoll", "DiamondRing", "EchoMonolith", "GolfBall",
        "GolfBallDyedBlack", "GolfBallDyedBlue", "GolfBallDyedBrown", "GolfBallDyedCyan", "GolfBallDyedGreen",
        "GolfBallDyedLimeGreen", "GolfBallDyedOrange", "GolfBallDyedPink", "GolfBallDyedPurple", "GolfBallDyedRed",
        "GolfBallDyedSkyBlue", "GolfBallDyedTeal", "GolfBallDyedViolet", "GolfBallDyedYellow", "GuideVoodooDoll",
        "MysteriousCape", "NebulaMonolith", "NoirMonolith", "PrinceCape", "RedCape",
        "RetroMonolith", "ShimmerMonolith", "SolarMonolith", "StardustMonolith", "UnicornHornHat",
        "VoidMonolith", "VortexMonolith", "WeldingMask", "WilsonBeardLong", "WilsonBeardMagnificent",
        "WilsonBeardShort", "WinterCape",
    };

    /// <summary>Items with vanilla Item.accessory=false although ItemType.Category is Accessory.</summary>
    public static readonly HashSet<string> NonAccessoryOverrides = new(StringComparer.Ordinal)
    {
        "AmberHook", "AmberMinecart", "AmethystHook", "AmethystMinecart", "AncientHorn",
        "BatHook", "BatMountItem", "BeeMinecart", "BeetleMinecart", "BlessedApple",
        "CandyCaneHook", "ClosedVoidBag", "CoffinMinecart", "DarkHorseSaddle", "DesertMinecart",
        "DiamondHook", "DiamondMinecart", "DiggingMoleMinecart", "DivingHelmet", "DontHurtComboBook",
        "DontHurtComboBookInactive", "DontHurtCrittersBook", "DontHurtCrittersBookInactive", "DontHurtNatureBook", "DontHurtNatureBookInactive",
        "DrillContainmentUnit", "DualHook", "EmeraldHook", "EmeraldMinecart", "EnchantedPixieDust",
        "EncumberingStone", "FartMinecart", "FishHook", "FishMinecart", "FuzzyCarrot",
        "GolfCart", "GolfWhistle", "GrapplingHook", "HardySaddle", "HellMinecart",
        "IlluminantHook", "IvyWhip", "JimsDrone", "LadybugMinecart", "LuckyClover",
        "LunarHook", "MajesticHorseSaddle", "Minecart", "MinecartMech", "MolluskWhistle",
        "OldStyleParkourBook", "OldStyleParkourBookInactive", "PaintedHorseSaddle", "PalworldMountTrustyChillet", "PalworldMountTrustyChilletIgnis",
        "PalworldTrustyDigtoise", "PartyMinecart", "PeddlersSatchel", "PigronMinecart", "PogoStick",
        "RatMountItem", "RavenFeather", "RollerSkatesBlueMountItem", "RollerSkatesClassicMountItem", "RollerSkatesGreenMountItem",
        "RollerSkatesPartyMountItem", "RubyHook", "RubyMinecart", "SapphireHook", "SapphireMinecart",
        "ScalyTruffle", "ShadowOrb", "ShroomMinecart", "SlimySaddle", "SquirrelHook",
        "StaticHook", "SteampunkMinecart", "SunflowerMinecart", "SuperheatedBlood", "TendonHook",
        "TerraFartMinecart", "TopazHook", "TopazMinecart", "UncumberingStone", "VelociraptorMountItem",
        "VoidLens", "WiltedClover", "WispinaBottle", "WolfMountItem", "WormHook",
        "ZephyrFish",
    };

    /// <summary>Exact vanilla Item.mountType >= 0 item set (65 mounts/minecarts).</summary>
    public static readonly HashSet<string> MountItems = new(StringComparer.Ordinal)
    {
        "AmberMinecart", "AmethystMinecart", "AncientHorn", "BatMountItem", "BeeMinecart",
        "BeetleMinecart", "BlessedApple", "BrainScrambler", "CoffinMinecart", "CosmicCarKey",
        "DarkHorseSaddle", "DarkMageBookMountItem", "DesertMinecart", "DiamondMinecart", "DiggingMoleMinecart",
        "DrillContainmentUnit", "EmeraldMinecart", "EnchantedPixieDust", "FartMinecart", "FishMinecart",
        "FuzzyCarrot", "GolfCart", "HardySaddle", "HellMinecart", "HoneyedGoggles",
        "LadybugMinecart", "MajesticHorseSaddle", "MeowmereMinecart", "Minecart", "MinecartMech",
        "MolluskWhistle", "PaintedHorseSaddle", "PalworldMountTrustyChillet", "PalworldMountTrustyChilletIgnis", "PalworldPetChillet",
        "PalworldPetChilletIgnis", "PartyMinecart", "PigronMinecart", "PirateMinecart", "PirateShipMountItem",
        "PogoStick", "QueenSlimeMountSaddle", "RatMountItem", "ReindeerBells", "RollerSkatesBlueMountItem",
        "RollerSkatesClassicMountItem", "RollerSkatesGreenMountItem", "RollerSkatesPartyMountItem", "RubyMinecart", "SantankMountItem",
        "SapphireMinecart", "ScalyTruffle", "ShrimpyTruffle", "ShroomMinecart", "SlimySaddle",
        "SpookyWoodMountItem", "SteampunkMinecart", "SunflowerMinecart", "SuperheatedBlood", "TerraFartMinecart",
        "TopazMinecart", "VelociraptorMountItem", "WallOfFleshGoatMountItem", "WitchBroom", "WolfMountItem",
    };
}
