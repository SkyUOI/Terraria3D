using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Whips, yoyos, Lunar pillar drills/chainsaws and Chain material.
/// Damage values follow vanilla Item.cs DefaultToWhip/SetDefaults for 1.4.8.5;
/// tool powers live in MiningSystem. Localized names match Items.ItemName.
/// </summary>
internal static class VanillaWhipsYoyosLunarToolsItems
{
    public static void Register(TerrariaMod mod)
    {
        // Crafting material.
        mod.AddItem("Chain", new ItemType(DisplayName: "Chain", Category: ItemCategory.Material, MaxStack: 999));

        // Whips (DefaultToWhip damage; MaceWhip has vanilla crit = 10).
        mod.AddItem("SwordWhip", new ItemType(DisplayName: "Durendal", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55));
        mod.AddItem("MaceWhip", new ItemType(DisplayName: "Morning Star", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 160, CritBonus: 10));
        mod.AddItem("CoolWhip", new ItemType(DisplayName: "Cool Whip", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 45));
        mod.AddItem("ThornWhip", new ItemType(DisplayName: "Snapthorn", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));
        mod.AddItem("BoneWhip", new ItemType(DisplayName: "Spinal Tap", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 29));
        mod.AddItem("CobWhip", new ItemType(DisplayName: "Cobwhip", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("CorruptWhip", new ItemType(DisplayName: "Soulscourge", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));
        mod.AddItem("CrimsonWhip", new ItemType(DisplayName: "Vasculash", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 19));
        mod.AddItem("MeteorWhip", new ItemType(DisplayName: "Starcrash", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));
        mod.AddItem("ConstellationWhip", new ItemType(DisplayName: "Constellation", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 130));
        mod.AddItem("SlimeWhip", new ItemType(DisplayName: "Slime Whip", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 15));

        // Pre-Hardmode yoyos.
        mod.AddItem("WoodYoyo", new ItemType(DisplayName: "Wooden Yoyo", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 9));
        mod.AddItem("CorruptYoyo", new ItemType(DisplayName: "Malaise", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 16));
        mod.AddItem("CrimsonYoyo", new ItemType(DisplayName: "Artery", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));
        mod.AddItem("JungleYoyo", new ItemType(DisplayName: "Amazon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 18));

        // Lunar pillar drills and chainsaws (SetDefaults3 delegation; pick 225 / axe 27).
        mod.AddItem("VortexDrill", new ItemType(DisplayName: "Vortex Drill", Category: ItemCategory.Tool, MaxStack: 1, Damage: 50));
        mod.AddItem("NebulaDrill", new ItemType(DisplayName: "Nebula Drill", Category: ItemCategory.Tool, MaxStack: 1, Damage: 50));
        mod.AddItem("SolarFlareDrill", new ItemType(DisplayName: "Solar Flare Drill", Category: ItemCategory.Tool, MaxStack: 1, Damage: 50));
        mod.AddItem("StardustDrill", new ItemType(DisplayName: "Stardust Drill", Category: ItemCategory.Tool, MaxStack: 1, Damage: 50));
        mod.AddItem("VortexChainsaw", new ItemType(DisplayName: "Vortex Chainsaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("NebulaChainsaw", new ItemType(DisplayName: "Nebula Chainsaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("SolarFlareChainsaw", new ItemType(DisplayName: "Solar Flare Chainsaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
        mod.AddItem("StardustChainsaw", new ItemType(DisplayName: "Stardust Chainsaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 80));
    }
}
