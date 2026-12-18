using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Crimson melee counterparts, hardmode biome weapon drops and missing melee weapons.
/// Damage/crit values follow Item.cs SetDefaults for 1.4.8.5; tool powers live in
/// MiningSystem. Localized names match vanilla Items.ItemName.
/// </summary>
internal static class VanillaHardmodeMeleeDropsItems
{
    public static void Register(TerrariaMod mod)
    {
        // Crimson counterparts to War Axe of the Night / The Breaker and Hardmode melee crafts.
        mod.AddItem("TheMeatball", new ItemType(DisplayName: "The Meatball", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 17));
        mod.AddItem("FleshGrinder", new ItemType(DisplayName: "Flesh Grinder", Category: ItemCategory.Tool, MaxStack: 1, Damage: 23));
        mod.AddItem("LightDisc", new ItemType(DisplayName: "Light Disc", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));
        mod.AddItem("PoisonStaff", new ItemType(DisplayName: "Poison Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 43));
        mod.AddItem("VenomStaff", new ItemType(DisplayName: "Venom Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 44));

        // Hardmode biome / event / mimic weapon drops.
        mod.AddItem("ClingerStaff", new ItemType(DisplayName: "Clinger Staff", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 43));
        mod.AddItem("KOCannon", new ItemType(DisplayName: "KO Cannon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("ChainGuillotines", new ItemType(DisplayName: "Chain Guillotines", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 59));
        mod.AddItem("FlyingKnife", new ItemType(DisplayName: "Flying Knife", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("ShadowFlameKnife", new ItemType(DisplayName: "Shadowflame Knife", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 43, CritBonus: 3));
        mod.AddItem("PsychoKnife", new ItemType(DisplayName: "Psycho Knife", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 85));
        mod.AddItem("IceSickle", new ItemType(DisplayName: "Ice Sickle", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("DeathSickle", new ItemType(DisplayName: "Death Sickle", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 57));
        mod.AddItem("MushroomSpear", new ItemType(DisplayName: "Mushroom Spear", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));

        // Event/tool drops and old-gen pickaxe.
        mod.AddItem("ButchersChainsaw", new ItemType(DisplayName: "Butcher's Chainsaw", Category: ItemCategory.Tool, MaxStack: 1, Damage: 120));
        mod.AddItem("CnadyCanePickaxe", new ItemType(DisplayName: "Candy Cane Pickaxe", Category: ItemCategory.Tool, MaxStack: 1, Damage: 7));
    }
}
