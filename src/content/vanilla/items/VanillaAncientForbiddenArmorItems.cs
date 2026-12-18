using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Ancient armor variants (Iron/Gold/Shadow/Necro/Cobalt/Hallowed) and Forbidden armor
/// plus Forbidden Fragment. Defense and bonuses mirror the corresponding live sets
/// from Item.cs / Player.cs; Ancient Hallowed recipes use the vanilla Demon Altar.
/// </summary>
internal static class VanillaAncientForbiddenArmorItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("AncientBattleArmorMaterial", new ItemType("Forbidden Fragment", ItemCategory.Material, 999));
        mod.AddItem("AncientIronHelmet", new ItemType(DisplayName: "Ancient Iron Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 2));
        mod.AddItem("AncientGoldHelmet", new ItemType(DisplayName: "Ancient Gold Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 4));
        mod.AddItem("AncientShadowHelmet", new ItemType(DisplayName: "Ancient Shadow Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("AncientShadowScalemail", new ItemType(DisplayName: "Ancient Shadow Scalemail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 7, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("AncientShadowGreaves", new ItemType(DisplayName: "Ancient Shadow Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("AncientNecroHelmet", new ItemType(DisplayName: "Ancient Necro Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, RangedDamageBonus: 0.05f));
        mod.AddItem("AncientCobaltHelmet", new ItemType(DisplayName: "Ancient Cobalt Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, ManaBonus: 40, MagicCritBonus: 6));
        mod.AddItem("AncientCobaltBreastplate", new ItemType(DisplayName: "Ancient Cobalt Breastplate", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, ManaBonus: 20, MagicDamageBonus: 0.06f));
        mod.AddItem("AncientCobaltLeggings", new ItemType(DisplayName: "Ancient Cobalt Leggings", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6, ManaBonus: 20, MagicCritBonus: 6));
        mod.AddItem("AncientHallowedMask", new ItemType(DisplayName: "Ancient Hallowed Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 24, MeleeDamageBonus: 0.10f, MeleeCritBonus: 10, MeleeSpeedBonus: 0.10f));
        mod.AddItem("AncientHallowedHelmet", new ItemType(DisplayName: "Ancient Hallowed Helmet", Category: ItemCategory.Armor, MaxStack: 1, Defense: 9, RangedDamageBonus: 0.15f, RangedCritBonus: 8));
        mod.AddItem("AncientHallowedHeadgear", new ItemType(DisplayName: "Ancient Hallowed Headgear", Category: ItemCategory.Armor, MaxStack: 1, Defense: 5, MagicDamageBonus: 0.12f, MagicCritBonus: 12, ManaBonus: 100));
        mod.AddItem("AncientHallowedHood", new ItemType(DisplayName: "Ancient Hallowed Hood", Category: ItemCategory.Armor, MaxStack: 1, Defense: 1, SummonDamageBonus: 0.10f, MaxMinionsBonus: 1));
        mod.AddItem("AncientHallowedPlateMail", new ItemType(DisplayName: "Ancient Hallowed Plate Mail", Category: ItemCategory.Armor, MaxStack: 1, Defense: 15, MeleeCritBonus: 7, RangedCritBonus: 7, MagicCritBonus: 7));
        mod.AddItem("AncientHallowedGreaves", new ItemType(DisplayName: "Ancient Hallowed Greaves", Category: ItemCategory.Armor, MaxStack: 1, Defense: 11, MeleeDamageBonus: 0.07f, RangedDamageBonus: 0.07f, MagicDamageBonus: 0.07f, SummonDamageBonus: 0.07f, SpeedBonus: 0.08f));
        mod.AddItem("AncientBattleArmorHat", new ItemType(DisplayName: "Forbidden Mask", Category: ItemCategory.Armor, MaxStack: 1, Defense: 6));
        mod.AddItem("AncientBattleArmorShirt", new ItemType(DisplayName: "Forbidden Robes", Category: ItemCategory.Armor, MaxStack: 1, Defense: 12));
        mod.AddItem("AncientBattleArmorPants", new ItemType(DisplayName: "Forbidden Treads", Category: ItemCategory.Armor, MaxStack: 1, Defense: 8));
    }
}
