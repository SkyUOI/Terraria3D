using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Remaining craftable doors, trapdoor/tall gate and storage chests across wood, dungeon, lunar,
/// event, special biome and metal families with exact Recipe.cs recipes and original icons.
/// Items are Block placeholders until matching PlacedHouseItem 3D models/placement are integrated.
/// </summary>
internal static class VanillaDoorChestItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("EbonwoodChest", new ItemType(DisplayName: "Ebonwood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RichMahoganyChest", new ItemType(DisplayName: "Rich Mahogany Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlwoodChest", new ItemType(DisplayName: "Pearlwood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("EbonwoodDoor", new ItemType(DisplayName: "Ebonwood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("RichMahoganyDoor", new ItemType(DisplayName: "Rich Mahogany Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PearlwoodDoor", new ItemType(DisplayName: "Pearlwood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IceChest", new ItemType(DisplayName: "Frozen Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CactusDoor", new ItemType(DisplayName: "Cactus Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshDoor", new ItemType(DisplayName: "Flesh Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomDoor", new ItemType(DisplayName: "Mushroom Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodDoor", new ItemType(DisplayName: "Living Wood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneDoor", new ItemType(DisplayName: "Bone Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LivingWoodChest", new ItemType(DisplayName: "Living Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SkywareDoor", new ItemType(DisplayName: "Skyware Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SkywareChest", new ItemType(DisplayName: "Skyware Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadewoodDoor", new ItemType(DisplayName: "Shadewood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ShadewoodChest", new ItemType(DisplayName: "Shadewood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdDoor", new ItemType(DisplayName: "Lihzahrd Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LeadDoor", new ItemType(DisplayName: "Lead Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("IronDoor", new ItemType(DisplayName: "Iron Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("LihzahrdChest", new ItemType(DisplayName: "Lihzahrd Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassDoor", new ItemType(DisplayName: "Glass Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyDoor", new ItemType(DisplayName: "Honey Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkDoor", new ItemType(DisplayName: "Steampunk Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinDoor", new ItemType(DisplayName: "Pumpkin Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyDoor", new ItemType(DisplayName: "Spooky Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FrozenDoor", new ItemType(DisplayName: "Frozen Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("HoneyChest", new ItemType(DisplayName: "Honey Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SteampunkChest", new ItemType(DisplayName: "Steampunk Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodChest", new ItemType(DisplayName: "Palm Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PalmWoodDoor", new ItemType(DisplayName: "Palm Wood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MushroomChest", new ItemType(DisplayName: "Mushroom Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodChest", new ItemType(DisplayName: "Boreal Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BorealWoodDoor", new ItemType(DisplayName: "Boreal Wood Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeChest", new ItemType(DisplayName: "Slime Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SlimeDoor", new ItemType(DisplayName: "Slime Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GreenDungeonChest", new ItemType(DisplayName: "Green Dungeon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PinkDungeonChest", new ItemType(DisplayName: "Pink Dungeon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BlueDungeonChest", new ItemType(DisplayName: "Blue Dungeon Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("BoneChest", new ItemType(DisplayName: "Bone Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CactusChest", new ItemType(DisplayName: "Cactus Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("FleshChest", new ItemType(DisplayName: "Flesh Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("ObsidianChest", new ItemType(DisplayName: "Obsidian Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("PumpkinChest", new ItemType(DisplayName: "Pumpkin Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpookyChest", new ItemType(DisplayName: "Spooky Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GlassChest", new ItemType(DisplayName: "Glass Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianChest", new ItemType(DisplayName: "Martian Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MartianDoor", new ItemType(DisplayName: "Martian Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteChest", new ItemType(DisplayName: "Granite Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteDoor", new ItemType(DisplayName: "Meteorite Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleDoor", new ItemType(DisplayName: "Marble Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("GraniteDoor", new ItemType(DisplayName: "Granite Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MeteoriteChest", new ItemType(DisplayName: "Meteorite Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("MarbleChest", new ItemType(DisplayName: "Marble Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("Trapdoor", new ItemType(DisplayName: "Trap Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("TallGate", new ItemType(DisplayName: "Tall Gate", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("CrystalChest", new ItemType(DisplayName: "Crystal Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderChest", new ItemType(DisplayName: "Spider Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("SpiderDoor", new ItemType(DisplayName: "Spider Door", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodChest", new ItemType(DisplayName: "Ash Wood Chest", Category: ItemCategory.Block, MaxStack: 999));
        mod.AddItem("AshWoodDoor", new ItemType(DisplayName: "Ash Wood Door", Category: ItemCategory.Block, MaxStack: 999));
    }
}
