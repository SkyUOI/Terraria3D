using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining vanilla 1.4.8.5 fishing poles, crates and bait. Names follow
/// Localization Items.json; icons are the original Item_*.png sprites. Pole and
/// bait powers are read by FishingLoot from Item.cs. Crates and bait are stored
/// as Material until Player.cs crate opening is wired so the legacy consumable
/// branch cannot delete them, and only WoodFishingPole currently triggers
/// CastOrReel in Player.cs.
/// </summary>
internal static class VanillaFishingItems
{
    public static void Register(TerrariaMod mod)
    {
        // Fishing poles (Item.cs fishingPole powers: 15/30/20/50/35/40/22/45/30).
        mod.AddItem("ReinforcedFishingPole", new ItemType(DisplayName: "Reinforced Fishing Pole", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("FiberglassFishingPole", new ItemType(DisplayName: "Fiberglass Fishing Pole", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("FisherofSouls", new ItemType(DisplayName: "Fisher of Souls", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("GoldenFishingRod", new ItemType(DisplayName: "Golden Fishing Rod", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("MechanicsRod", new ItemType(DisplayName: "Mechanic's Rod", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("SittingDucksFishingRod", new ItemType(DisplayName: "Sitting Duck's Fishing Pole", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("Fleshcatcher", new ItemType(DisplayName: "Fleshcatcher", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("HotlineFishingHook", new ItemType(DisplayName: "Hotline Fishing Hook", Category: ItemCategory.Tool, MaxStack: 1));
        mod.AddItem("ScarabFishingRod", new ItemType(DisplayName: "Scarab Fishing Rod", Category: ItemCategory.Tool, MaxStack: 1));

        // Crates (12 classic + 12 hardmode variants). Item.cs DefaultToPlaceableTile stack 99
        // in this project's existing crate convention (WoodenCrate/GoldenCrate).
        mod.AddItem("IronCrate", new ItemType(DisplayName: "Iron Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("CorruptFishingCrate", new ItemType(DisplayName: "Corrupt Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("CrimsonFishingCrate", new ItemType(DisplayName: "Crimson Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("DungeonFishingCrate", new ItemType(DisplayName: "Dungeon Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("FloatingIslandFishingCrate", new ItemType(DisplayName: "Sky Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("HallowedFishingCrate", new ItemType(DisplayName: "Hallowed Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("JungleFishingCrate", new ItemType(DisplayName: "Jungle Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("WoodenCrateHard", new ItemType(DisplayName: "Pearlwood Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("IronCrateHard", new ItemType(DisplayName: "Mythril Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("GoldenCrateHard", new ItemType(DisplayName: "Titanium Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("CorruptFishingCrateHard", new ItemType(DisplayName: "Defiled Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("CrimsonFishingCrateHard", new ItemType(DisplayName: "Hematic Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("DungeonFishingCrateHard", new ItemType(DisplayName: "Stockade Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("FloatingIslandFishingCrateHard", new ItemType(DisplayName: "Azure Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("HallowedFishingCrateHard", new ItemType(DisplayName: "Divine Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("JungleFishingCrateHard", new ItemType(DisplayName: "Bramble Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("FrozenCrate", new ItemType(DisplayName: "Frozen Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("FrozenCrateHard", new ItemType(DisplayName: "Boreal Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("OasisCrate", new ItemType(DisplayName: "Oasis Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("OasisCrateHard", new ItemType(DisplayName: "Mirage Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("LavaCrate", new ItemType(DisplayName: "Obsidian Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("LavaCrateHard", new ItemType(DisplayName: "Hellstone Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("OceanCrate", new ItemType(DisplayName: "Ocean Crate", Category: ItemCategory.Material, MaxStack: 99));
        mod.AddItem("OceanCrateHard", new ItemType(DisplayName: "Seaside Crate", Category: ItemCategory.Material, MaxStack: 99));

        // Bait (Item.cs bait powers: 15/30/50).
        mod.AddItem("ApprenticeBait", new ItemType(DisplayName: "Apprentice Bait", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("JourneymanBait", new ItemType(DisplayName: "Journeyman Bait", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("MasterBait", new ItemType(DisplayName: "Master Bait", Category: ItemCategory.Material, MaxStack: 999));
    }
}
