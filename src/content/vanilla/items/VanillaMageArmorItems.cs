using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Caster robes, Wizard/Magic Hats, gem materials and the base Robe. Defense,
/// mana, mana cost reduction, magic crit/damage follow Item.cs SetDefaults and
/// Player.cs GrantArmorBenefits; Wizard/Magic Hat set effects live in Equipment.
/// </summary>
internal static class VanillaMageArmorItems
{
    public static void Register(TerrariaMod mod)
    {
        // Crafting materials for robes.
        foreach (var (id, display) in new[]
        {
            ("Robe", "Robe"),
            ("Amethyst", "Amethyst"),
            ("Topaz", "Topaz"),
            ("Sapphire", "Sapphire"),
            ("Emerald", "Emerald"),
            ("Diamond", "Diamond"),
            ("Amber", "Amber"),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Material, 999));

        // Head pieces (Item 238 Wizard Hat / Item 2275 Magic Hat).
        mod.AddItem("WizardHat", new ItemType(
            DisplayName: "Wizard Hat",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 4,
            MagicDamageBonus: 0.05f));
        mod.AddItem("MagicHat", new ItemType(
            DisplayName: "Magic Hat",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 2,
            MagicDamageBonus: 0.06f,
            MagicCritBonus: 6));

        // Robes (defense / max mana / mana cost reduction from Player.cs).
        mod.AddItem("AmethystRobe", new ItemType(
            DisplayName: "Amethyst Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 0,
            ManaBonus: 20,
            ManaCostReduction: 0.05f));
        mod.AddItem("TopazRobe", new ItemType(
            DisplayName: "Topaz Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 1,
            ManaBonus: 40,
            ManaCostReduction: 0.07f));
        mod.AddItem("SapphireRobe", new ItemType(
            DisplayName: "Sapphire Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 1,
            ManaBonus: 40,
            ManaCostReduction: 0.09f));
        mod.AddItem("EmeraldRobe", new ItemType(
            DisplayName: "Emerald Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 2,
            ManaBonus: 60,
            ManaCostReduction: 0.11f));
        mod.AddItem("RubyRobe", new ItemType(
            DisplayName: "Ruby Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 2,
            ManaBonus: 60,
            ManaCostReduction: 0.13f));
        mod.AddItem("DiamondRobe", new ItemType(
            DisplayName: "Diamond Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 3,
            ManaBonus: 80,
            ManaCostReduction: 0.15f));
        mod.AddItem("AmberRobe", new ItemType(
            DisplayName: "Amber Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 3,
            ManaBonus: 60,
            ManaCostReduction: 0.13f));
        mod.AddItem("GypsyRobe", new ItemType(
            DisplayName: "Gypsy Robe",
            Category: ItemCategory.Armor,
            MaxStack: 1,
            Defense: 2,
            MagicDamageBonus: 0.06f,
            MagicCritBonus: 6,
            ManaCostReduction: 0.10f));
    }
}
