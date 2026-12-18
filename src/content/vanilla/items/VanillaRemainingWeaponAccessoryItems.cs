using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining pre-Hardmode/event weapons, thrown holy/unholy/blood water, colored yoyo strings,
/// balloon accessories and lunar monoliths with exact Item.cs damage/crit and Recipe.cs recipes.
/// Special projectile/lifesteal/crit effects, yoyo string bonuses, balloon jumps and monolith visuals
/// remain data-only placeholders while Player.cs WIP blocks new weapon/accessory behavior.
/// </summary>
internal static class VanillaRemainingWeaponAccessoryItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Hammush", new ItemType(DisplayName: "Hammush", Category: ItemCategory.Tool, MaxStack: 1, Damage: 26));
        mod.AddItem("TheUndertaker", new ItemType(DisplayName: "The Undertaker", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("Umbrella", new ItemType(DisplayName: "Umbrella", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 10));
        mod.AddItem("RottenEgg", new ItemType(DisplayName: "Rotten Egg", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 13));
        mod.AddItem("StarAnise", new ItemType(DisplayName: "Star Anise", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 14));
        mod.AddItem("DyeTradersScimitar", new ItemType(DisplayName: "Exotic Scimitar", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("TaxCollectorsStickOfDoom", new ItemType(DisplayName: "Classy Cane", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("StylistKilLaKillScissorsIWish", new ItemType(DisplayName: "Stylish Scissors", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 14));
        mod.AddItem("AleThrowingGlove", new ItemType(DisplayName: "Ale Tosser", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 32));
        mod.AddItem("WebSlinger", new ItemType(DisplayName: "Web Slinger", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 0));
        mod.AddItem("Terragrim", new ItemType(DisplayName: "Terragrim", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));
        mod.AddItem("ZapinatorGray", new ItemType(DisplayName: "Gray Zapinator", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 42));
        mod.AddItem("ZapinatorOrange", new ItemType(DisplayName: "Orange Zapinator", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 100));
        mod.AddItem("Gladius", new ItemType(DisplayName: "Gladius", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));
        mod.AddItem("TragicUmbrella", new ItemType(DisplayName: "Tragic Umbrella", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));
        mod.AddItem("CombatWrench", new ItemType(DisplayName: "Combat Wrench", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 25));
        mod.AddItem("PrettyMirror", new ItemType(DisplayName: "Pretty Mirror", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 13));
        mod.AddItem("AcornSlingshot", new ItemType(DisplayName: "Acorn Slingshot", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 5));
        mod.AddItem("TrueCopperShortsword", new ItemType(DisplayName: "True Copper Shortsword", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 190, CritBonus: 10));
        mod.AddItem("HolyWater", new ItemType(DisplayName: "Holy Water", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 20));
        mod.AddItem("UnholyWater", new ItemType(DisplayName: "Unholy Water", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 20));
        mod.AddItem("BloodWater", new ItemType(DisplayName: "Blood Water", Category: ItemCategory.Weapon, MaxStack: 999, Damage: 20));
        mod.AddItem("WhiteString", new ItemType(DisplayName: "White String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("RedString", new ItemType(DisplayName: "Red String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("OrangeString", new ItemType(DisplayName: "Orange String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("YellowString", new ItemType(DisplayName: "Yellow String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LimeString", new ItemType(DisplayName: "Lime String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("GreenString", new ItemType(DisplayName: "Green String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TealString", new ItemType(DisplayName: "Teal String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CyanString", new ItemType(DisplayName: "Cyan String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SkyBlueString", new ItemType(DisplayName: "Sky Blue String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlueString", new ItemType(DisplayName: "Blue String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PurpleString", new ItemType(DisplayName: "Purple String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("VioletString", new ItemType(DisplayName: "Violet String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PinkString", new ItemType(DisplayName: "Pink String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BlackString", new ItemType(DisplayName: "Black String", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("TsunamiInABottle", new ItemType(DisplayName: "Tsunami in a Bottle", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SharkronBalloon", new ItemType(DisplayName: "Sharkron Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BalloonHorseshoeFart", new ItemType(DisplayName: "Green Horseshoe Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BalloonHorseshoeHoney", new ItemType(DisplayName: "Amber Horseshoe Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BalloonHorseshoeSharkron", new ItemType(DisplayName: "Pink Horseshoe Balloon", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("VortexMonolith", new ItemType(DisplayName: "Vortex Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("NebulaMonolith", new ItemType(DisplayName: "Nebula Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("StardustMonolith", new ItemType(DisplayName: "Stardust Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SolarMonolith", new ItemType(DisplayName: "Solar Monolith", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("VoidMonolith", new ItemType(DisplayName: "Void Monolith", Category: ItemCategory.Block, MaxStack: 999));
    }
}
