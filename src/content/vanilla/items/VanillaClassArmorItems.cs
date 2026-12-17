using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Vanilla pre-Hardmode / class armor sets and their crafting materials (Shadow, Crimson, Jungle, Bee, Necro, Obsidian, Spooky, Tiki, Fossil).</summary>
internal static class VanillaClassArmorItems
{
    public static void Register(TerrariaMod mod)
    {
        // Crafting materials for the class armor sets.
        foreach (var (id, display, maxStack) in new[] {
            ("DemoniteBar", "Demonite Bar", 99), ("CrimtaneBar", "Crimtane Bar", 99),
            ("JungleSpores", "Jungle Spores", 999), ("Vine", "Vine", 999),
            ("Cobweb", "Cobweb", 999), ("FossilOre", "Sturdy Fossil", 999),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Material, maxStack));

        mod.AddItem("ShadowHelmet", new ItemType(DisplayName: "Shadow Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("ShadowScalemail", new ItemType(DisplayName: "Shadow Scalemail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 7, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("ShadowGreaves", new ItemType(DisplayName: "Shadow Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("CrimsonHelmet", new ItemType(DisplayName: "Crimson Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MeleeDamageBonus: 0.03f, RangedDamageBonus: 0.03f, MagicDamageBonus: 0.03f, SummonDamageBonus: 0.03f));
        mod.AddItem("CrimsonScalemail", new ItemType(DisplayName: "Crimson Scalemail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 7, MeleeDamageBonus: 0.03f, RangedDamageBonus: 0.03f, MagicDamageBonus: 0.03f, SummonDamageBonus: 0.03f));
        mod.AddItem("CrimsonGreaves", new ItemType(DisplayName: "Crimson Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MeleeDamageBonus: 0.03f, RangedDamageBonus: 0.03f, MagicDamageBonus: 0.03f, SummonDamageBonus: 0.03f));
        mod.AddItem("JungleHat", new ItemType(DisplayName: "Jungle Hat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, ManaBonus: 40, MagicCritBonus: 6));
        mod.AddItem("JungleShirt", new ItemType(DisplayName: "Jungle Shirt", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, ManaBonus: 20, MagicDamageBonus: 0.06f));
        mod.AddItem("JunglePants", new ItemType(DisplayName: "Jungle Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, ManaBonus: 20, MagicCritBonus: 6));
        mod.AddItem("BeeHeadgear", new ItemType(DisplayName: "Bee Headgear", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, MaxMinionsBonus: 1, SummonDamageBonus: 0.04f));
        mod.AddItem("BeeBreastplate", new ItemType(DisplayName: "Bee Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, MaxMinionsBonus: 1, SummonDamageBonus: 0.04f));
        mod.AddItem("BeeGreaves", new ItemType(DisplayName: "Bee Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, SummonDamageBonus: 0.05f));
        mod.AddItem("NecroHelmet", new ItemType(DisplayName: "Necro Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, RangedDamageBonus: 0.05f));
        mod.AddItem("NecroBreastplate", new ItemType(DisplayName: "Necro Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 7, RangedDamageBonus: 0.05f));
        mod.AddItem("NecroGreaves", new ItemType(DisplayName: "Necro Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, RangedDamageBonus: 0.05f));
        mod.AddItem("ObsidianHelm", new ItemType(DisplayName: "Obsidian Outlaw Hat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, SummonDamageBonus: 0.08f));
        mod.AddItem("ObsidianShirt", new ItemType(DisplayName: "Obsidian Longcoat", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MaxMinionsBonus: 1));
        mod.AddItem("ObsidianPants", new ItemType(DisplayName: "Obsidian Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, SummonDamageBonus: 0.08f));
        mod.AddItem("SpookyHelmet", new ItemType(DisplayName: "Spooky Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 9, MaxMinionsBonus: 1, SummonDamageBonus: 0.11f));
        mod.AddItem("SpookyBreastplate", new ItemType(DisplayName: "Spooky Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11, MaxMinionsBonus: 2, SummonDamageBonus: 0.11f));
        mod.AddItem("SpookyLeggings", new ItemType(DisplayName: "Spooky Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 10, MaxMinionsBonus: 1, SpeedBonus: 0.2f, SummonDamageBonus: 0.11f));
        mod.AddItem("TikiMask", new ItemType(DisplayName: "Tiki Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MaxMinionsBonus: 1, SummonDamageBonus: 0.1f, WhipRangeBonus: 0.1f));
        mod.AddItem("TikiShirt", new ItemType(DisplayName: "Tiki Shirt", Category: ItemCategory.Armor, MaxStack: 1, Defense: 17, MaxMinionsBonus: 1, SummonDamageBonus: 0.1f));
        mod.AddItem("TikiPants", new ItemType(DisplayName: "Tiki Pants", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12, MaxMinionsBonus: 1, SummonDamageBonus: 0.1f));
        mod.AddItem("FossilHelm", new ItemType(DisplayName: "Fossil Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, RangedCritBonus: 4));
        mod.AddItem("FossilShirt", new ItemType(DisplayName: "Fossil Plate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, RangedDamageBonus: 0.05f));
        mod.AddItem("FossilPants", new ItemType(DisplayName: "Fossil Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4, RangedCritBonus: 4));
    }
}
