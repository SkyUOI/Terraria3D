using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// 40 craftable vanity costume pieces (town/developer/gothic/swim outfits) with
/// exact Recipe.cs recipes (Loom approximated by WorkBench). Vanity slots and
/// cosmetic rendering remain unimplemented; items are inert data-only Vanity pieces.
/// </summary>
internal static class VanillaVanityOutfitItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("Sunglasses", new ItemType(DisplayName: "Sunglasses", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ArchaeologistsJacket", new ItemType(DisplayName: "Archaeologist's Jacket", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("ArchaeologistsPants", new ItemType(DisplayName: "Archaeologist's Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GarlandHat", new ItemType(DisplayName: "Garland", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("HallowedCrown", new ItemType(DisplayName: "Hallowed Crown", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("AncientArmorHat", new ItemType(DisplayName: "Ancient Headdress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("AncientArmorShirt", new ItemType(DisplayName: "Ancient Garments", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("AncientArmorPants", new ItemType(DisplayName: "Ancient Slacks", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MaidHead2", new ItemType(DisplayName: "Pink Maid Bonnet", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MaidShirt2", new ItemType(DisplayName: "Pink Maid Dress", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("MaidPants2", new ItemType(DisplayName: "Pink Maid Shoes", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PlaguebringerHelmet", new ItemType(DisplayName: "Plaguebringer's Skull", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PlaguebringerChestplate", new ItemType(DisplayName: "Plaguebringer's Cloak", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("PlaguebringerGreaves", new ItemType(DisplayName: "Plaguebringer's Treads", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoninHat", new ItemType(DisplayName: "Wandering Jingasa", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoninShirt", new ItemType(DisplayName: "Wandering Yukata", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RoninPants", new ItemType(DisplayName: "Wandering Geta", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TimelessTravelerHood", new ItemType(DisplayName: "Timeless Traveler's Hood", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TimelessTravelerRobe", new ItemType(DisplayName: "Timeless Traveler's Cloak", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TimelessTravelerBottom", new ItemType(DisplayName: "Timeless Traveler's Footwear", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FloretProtectorHelmet", new ItemType(DisplayName: "Floret Protector Helmet", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FloretProtectorChestplate", new ItemType(DisplayName: "Floret Protector Shirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("FloretProtectorLegs", new ItemType(DisplayName: "Floret Protector Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CapricornMask", new ItemType(DisplayName: "Capricorn Helmet", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CapricornChestplate", new ItemType(DisplayName: "Capricorn Chestplate", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("CapricornTail", new ItemType(DisplayName: "Capricorn Tail", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TVHeadMask", new ItemType(DisplayName: "Video Visage", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TVHeadSuit", new ItemType(DisplayName: "Lazer Blazer", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("TVHeadPants", new ItemType(DisplayName: "Pinstripe Pants", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WilsonShirt", new ItemType(DisplayName: "Gentleman's Vest", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WilsonPants", new ItemType(DisplayName: "Gentleman's Trousers", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WillowShirt", new ItemType(DisplayName: "Firestarter's Sweater", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("WillowSkirt", new ItemType(DisplayName: "Firestarter's Skirt", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DeadCellsBeheadedBody", new ItemType(DisplayName: "The Beheaded's Cuirass", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("DeadCellsBeheadedLegs", new ItemType(DisplayName: "The Beheaded's Trousers", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BlueBikiniBody", new ItemType(DisplayName: "Blue Bikini Top", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("BlueBikiniLegs", new ItemType(DisplayName: "Blue Bikini Bottom", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("RedSwimsuit", new ItemType(DisplayName: "Red Swimsuit", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GreenSwimshorts", new ItemType(DisplayName: "Green Swimshorts", Category: ItemCategory.Vanity, MaxStack: 1));
        mod.AddItem("GraySwimshorts", new ItemType(DisplayName: "Gray Swimshorts", Category: ItemCategory.Vanity, MaxStack: 1));
    }
}
