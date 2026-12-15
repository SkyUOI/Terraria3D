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
        ["IronPickaxe"] = 1, ["IronBroadsword"] = 4, ["WoodenBow"] = 39,
        ["CopperBow"] = 3504, ["IronBow"] = 99, ["SilverBow"] = 3510, ["GoldBow"] = 3516,
        ["SilverPickaxe"] = 3515,
        ["CopperBroadsword"] = 3508, ["SilverBroadsword"] = 3514,
        ["GoldBroadsword"] = 3520, ["GoldPickaxe"] = 3521,
        ["Sandstone"] = 3271, ["CopperAxe"] = 3506, ["CopperShortsword"] = 3507,
        ["CopperPickaxe"] = 3509, ["SuspiciousLookingEye"] = 43, ["SlimeCrown"] = 560,
    };

    public static Texture2D? Icon(string id) =>
        Icons.TryGetValue(id, out int number) ? LocalAssets.Image($"Item_{number}") : null;

    private static readonly Dictionary<string, string> FallbackZhNames = new()
    {
        ["CloudInABottle"] = "云朵瓶",
        ["BandOfRegeneration"] = "再生手环",
        ["HermesBoots"] = "赫尔墨斯靴",
        ["ClothierVoodooDoll"] = "服装商巫毒娃娃",
        ["CopperCoin"] = "铜币",
        ["SilverCoin"] = "银币",
        ["GoldCoin"] = "金币",
        ["PlatinumCoin"] = "铂金币",
        ["Chest"] = "宝箱",
        ["WandOfSparking"] = "火花魔棒",
        ["AmethystStaff"] = "紫晶法杖",
        ["DiamondStaff"] = "钻石法杖",
        ["WaterBolt"] = "水矢",
        ["Starfury"] = "星怒",
        ["NightsEdge"] = "永夜刃",
        ["Excalibur"] = "断钢剑",
        ["TerraBlade"] = "泰拉刃",
        ["Meowmere"] = "彩虹猫之刃",
        ["GuideVoodooDoll"] = "向导巫毒娃娃",
        ["CelestialSigil"] = "天界符",
        ["SolarFlareHelmet"] = "耀斑头盔",
        ["SolarFlareBreastplate"] = "耀斑胸甲",
        ["SolarFlareLeggings"] = "耀斑护腿",
        ["MoltenPickaxe"] = "熔岩镐",
        ["Picksaw"] = "锯刃镐",
        ["WoodenHammer"] = "木锤",
        ["Pwnhammer"] = "神锤",
        ["GrapplingHook"] = "抓钩",
        ["SlimySaddle"] = "粘鞍",
        ["ShadowOrb"] = "暗影珠",
        ["SlimeStaff"] = "史莱姆法杖",
        ["ImpStaff"] = "小鬼法杖",
        ["OpticStaff"] = "魔眼法杖",
        ["LeatherWhip"] = "皮鞭",
        ["WoodFishingPole"] = "木钓竿",
        ["Bass"] = "鲈鱼",
        ["WoodenCrate"] = "木匣",
        ["GoldenCrate"] = "金匣",
        ["WormFood"] = "蠕虫诱饵",
        ["Wire"] = "电线",
        ["Switch"] = "开关",
        ["DartTrap"] = "飞镖机关",
        ["Teleporter"] = "传送机",
        ["Obsidian"] = "黑曜石",
    };

    public static string Name(string id)
    {
        string key = $"Items.ItemName.{id}";
        var translated = TranslationServer.Translate(key).ToString();
        if (translated != key) return translated;
        if (TranslationServer.GetLocale().StartsWith("zh") && FallbackZhNames.TryGetValue(id, out var zh)) return zh;
        return ItemRegistry.Get(id).DisplayName;
    }
}
