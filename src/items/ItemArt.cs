using Godot;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>IDs are the suffixes of the locally supplied Item_*.png sprites.</summary>
public static class ItemArt
{
    private static readonly Dictionary<string, int> Icons = new()
    {
        ["DirtBlock"] = 2, ["StoneBlock"] = 3, ["Torch"] = 8, ["Wood"] = 9,
        ["IronOre"] = 11, ["CopperOre"] = 12, ["GoldOre"] = 13, ["SilverOre"] = 14,
        ["GoldBar"] = 19, ["CopperBar"] = 20, ["SilverBar"] = 21, ["IronBar"] = 22,
        ["Gel"] = 23, ["WoodenSword"] = 24, ["WoodenDoor"] = 25, ["LesserHealingPotion"] = 28,
        ["RegenerationPotion"] = 289, ["SwiftnessPotion"] = 290,
        ["IronskinPotion"] = 292, ["ManaRegenerationPotion"] = 293,
        ["LifeCrystal"] = 29, ["WoodenTable"] = 32, ["Furnace"] = 33, ["WoodenChair"] = 34,
        ["IronAnvil"] = 35, ["WorkBench"] = 36, ["WoodenArrow"] = 40, ["Chest"] = 48,
        ["BandOfRegeneration"] = 49, ["CloudInABottle"] = 53, ["HermesBoots"] = 54,
        ["FallenStar"] = 75, ["WoodPlatform"] = 94, ["ManaCrystal"] = 109, ["LesserManaPotion"] = 110, ["MagicMirror"] = 50,
        ["CopperCoin"] = 71, ["SilverCoin"] = 72, ["GoldCoin"] = 73, ["PlatinumCoin"] = 74,
        ["ClothierVoodooDoll"] = 1307,
        ["SandBlock"] = 169, ["MudBlock"] = 176, ["SnowBlock"] = 593, ["IceBlock"] = 664,
        ["WoodHelmet"] = 727, ["WoodBreastplate"] = 728, ["WoodGreaves"] = 729,
        ["CopperHelmet"] = 89, ["CopperChainmail"] = 80, ["CopperGreaves"] = 76,
        ["IronHelmet"] = 90, ["IronChainmail"] = 81, ["IronGreaves"] = 77,
        ["SilverHelmet"] = 91, ["SilverChainmail"] = 82, ["SilverGreaves"] = 78,
        ["GoldHelmet"] = 92, ["GoldChainmail"] = 83, ["GoldGreaves"] = 79,
        ["MoltenHelmet"] = 231, ["MoltenBreastplate"] = 232, ["MoltenGreaves"] = 233,
        ["HallowedHelmet"] = 553, ["HallowedPlateMail"] = 551, ["HallowedGreaves"] = 552,
        ["SolarFlareHelmet"] = 2763, ["SolarFlareBreastplate"] = 2764, ["SolarFlareLeggings"] = 2765,
        ["WandOfSparking"] = 3069, ["AmethystStaff"] = 739, ["DiamondStaff"] = 744,
        ["WaterBolt"] = 165, ["Starfury"] = 65,
        ["GuideVoodooDoll"] = 267, ["CelestialSigil"] = 3601, ["WormFood"] = 70,
        ["NightsEdge"] = 273, ["Excalibur"] = 368, ["TerraBlade"] = 757, ["Meowmere"] = 3063,
        ["MoltenPickaxe"] = 122, ["Picksaw"] = 1294, ["WoodenHammer"] = 277, ["Pwnhammer"] = 367,
        ["GrapplingHook"] = 84, ["SlimySaddle"] = 2430, ["ShadowOrb"] = 115,
        ["SlimeStaff"] = 1309, ["ImpStaff"] = 2365, ["OpticStaff"] = 2535, ["LeatherWhip"] = 4672,
        ["WoodFishingPole"] = 2289, ["Bass"] = 2290, ["WoodenCrate"] = 2334, ["GoldenCrate"] = 2336,
        ["Wire"] = 530, ["Switch"] = 511, ["DartTrap"] = 539, ["Teleporter"] = 1497, ["Obsidian"] = 173,
        ["HoneyBlock"] = 1125, ["CrispyHoneyBlock"] = 1127,
        ["EmptyBucket"] = 205, ["WaterBucket"] = 206, ["LavaBucket"] = 207, ["HoneyBucket"] = 1128,
        ["WoodWall"] = 93, ["StoneWall"] = 26,
        ["IronPickaxe"] = 1, ["IronBroadsword"] = 4, ["WoodenBow"] = 39,
        ["CopperBow"] = 3504, ["IronBow"] = 99, ["SilverBow"] = 3510, ["GoldBow"] = 3516,
        ["SilverPickaxe"] = 3515,
        ["CopperBroadsword"] = 3508, ["SilverBroadsword"] = 3514,
        ["GoldBroadsword"] = 3520, ["GoldPickaxe"] = 3521,
        ["Sandstone"] = 3271, ["CopperAxe"] = 3506, ["CopperShortsword"] = 3507,
        ["CopperPickaxe"] = 3509, ["SuspiciousLookingEye"] = 43, ["SlimeCrown"] = 560,
        ["Bomb"] = 166, ["Dynamite"] = 167, ["PurificationPowder"] = 66, ["Daybloom"] = 313,
        ["RedDye"] = 1007, ["OrangeDye"] = 1008, ["YellowDye"] = 1009, ["LimeDye"] = 1010,
        ["GreenDye"] = 1011, ["TealDye"] = 1012, ["CyanDye"] = 1013, ["SkyBlueDye"] = 1014,
        ["BlueDye"] = 1015, ["PurpleDye"] = 1016, ["VioletDye"] = 1017, ["PinkDye"] = 1018,
        ["TeleportationPylonJungle"] = 4875, ["TeleportationPylonPurity"] = 4876,
        ["TeleportationPylonHallow"] = 4916, ["TeleportationPylonUnderground"] = 4917,
        ["TeleportationPylonDesert"] = 4919, ["TeleportationPylonSnow"] = 4920,
    };

    public static Texture2D? Icon(string id) =>
        Icons.TryGetValue(id, out int number) ? LocalAssets.Image($"Item_{number}") : null;

    public static string Name(string id)
    {
        string key = $"Items.ItemName.{id}";
        string translated = TranslationServer.Translate(key).ToString();
        if (translated != key) return translated;
        string customKey = $"Main.Terraria3D.ItemName.{id}";
        translated = TranslationServer.Translate(customKey).ToString();
        if (translated != customKey) return translated;
        return ItemRegistry.Exists(id) ? ItemRegistry.Get(id).DisplayName : id;
    }
}
