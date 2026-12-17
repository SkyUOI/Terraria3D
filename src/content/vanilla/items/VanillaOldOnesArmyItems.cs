using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Old One's Army armor sets, accessories, T1/T2 boss weapons and collectible drops
/// (vanilla item IDs 3797-3812, 3823, 3835-3836, 3852-3857, 3864-3868, 3871-3882, 4796/4816/4946/4947).
/// </summary>
internal static class VanillaOldOnesArmyItems
{
    public static void Register(TerrariaMod mod)
    {
        // Tavernkeep Tier-1 armor sets (sold for 15 Defender Medals after hardmode + any mech boss).
        mod.AddItem("ApprenticeHat", new ItemType(DisplayName: "ApprenticeHat", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 7, MagicDamageBonus: 0.10f, MaxTurretsBonus: 1, ManaCostReduction: 0.10f));
        mod.AddItem("ApprenticeRobe", new ItemType(DisplayName: "ApprenticeRobe", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 15, MagicDamageBonus: 0.10f, SummonDamageBonus: 0.20f));
        mod.AddItem("ApprenticeTrousers", new ItemType(DisplayName: "ApprenticeTrousers", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 10, SummonDamageBonus: 0.10f, MagicCritBonus: 20, SpeedBonus: 0.20f));
        mod.AddItem("SquireGreatHelm", new ItemType(DisplayName: "SquireGreatHelm", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 13, MaxTurretsBonus: 1, LifeRegenBonus: 4f));
        mod.AddItem("SquirePlating", new ItemType(DisplayName: "SquirePlating", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 27, MeleeDamageBonus: 0.15f, SummonDamageBonus: 0.15f));
        mod.AddItem("SquireGreaves", new ItemType(DisplayName: "SquireGreaves", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 18, SummonDamageBonus: 0.15f, MeleeCritBonus: 15, SpeedBonus: 0.15f));
        mod.AddItem("HuntressWig", new ItemType(DisplayName: "HuntressWig", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 7, MaxTurretsBonus: 1, RangedCritBonus: 10));
        mod.AddItem("HuntressJerkin", new ItemType(DisplayName: "HuntressJerkin", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 17, RangedDamageBonus: 0.20f, SummonDamageBonus: 0.20f, AmmoSaveChance: 0.10f));
        mod.AddItem("HuntressPants", new ItemType(DisplayName: "HuntressPants", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 12, SummonDamageBonus: 0.10f, SpeedBonus: 0.20f));
        mod.AddItem("MonkBrows", new ItemType(DisplayName: "MonkBrows", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 8, MaxTurretsBonus: 1, MeleeSpeedBonus: 0.20f));
        mod.AddItem("MonkShirt", new ItemType(DisplayName: "MonkShirt", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 22, MeleeDamageBonus: 0.20f, SummonDamageBonus: 0.20f));
        mod.AddItem("MonkPants", new ItemType(DisplayName: "MonkPants", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 16, SummonDamageBonus: 0.10f, MeleeCritBonus: 15, SpeedBonus: 0.20f));

        // Tavernkeep Tier-3 armor sets (sold for 50 Defender Medals after Golem).
        mod.AddItem("ApprenticeAltHead", new ItemType(DisplayName: "ApprenticeAltHead", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 7, MaxTurretsBonus: 2, MagicDamageBonus: 0.15f, SummonDamageBonus: 0.15f));
        mod.AddItem("ApprenticeAltShirt", new ItemType(DisplayName: "ApprenticeAltShirt", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 21, SummonDamageBonus: 0.25f, MagicDamageBonus: 0.10f, ManaCostReduction: 0.15f));
        mod.AddItem("ApprenticeAltPants", new ItemType(DisplayName: "ApprenticeAltPants", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 14, SummonDamageBonus: 0.20f, MagicCritBonus: 25, SpeedBonus: 0.20f));
        mod.AddItem("SquireAltHead", new ItemType(DisplayName: "SquireAltHead", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 20, MaxTurretsBonus: 2, MeleeDamageBonus: 0.10f, SummonDamageBonus: 0.10f));
        mod.AddItem("SquireAltShirt", new ItemType(DisplayName: "SquireAltShirt", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 24, SummonDamageBonus: 0.30f, LifeRegenBonus: 8f));
        mod.AddItem("SquireAltPants", new ItemType(DisplayName: "SquireAltPants", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 24, SummonDamageBonus: 0.20f, MeleeCritBonus: 20, SpeedBonus: 0.20f));
        mod.AddItem("HuntressAltHead", new ItemType(DisplayName: "HuntressAltHead", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 8, MaxTurretsBonus: 2, SummonDamageBonus: 0.10f, RangedCritBonus: 10));
        mod.AddItem("HuntressAltShirt", new ItemType(DisplayName: "HuntressAltShirt", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 24, SummonDamageBonus: 0.25f, RangedDamageBonus: 0.25f, AmmoSaveChance: 0.20f));
        mod.AddItem("HuntressAltPants", new ItemType(DisplayName: "HuntressAltPants", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 16, SummonDamageBonus: 0.25f, RangedCritBonus: 10, SpeedBonus: 0.20f));
        mod.AddItem("MonkAltHead", new ItemType(DisplayName: "MonkAltHead", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 10, MaxTurretsBonus: 2, SummonDamageBonus: 0.20f, MeleeDamageBonus: 0.20f));
        mod.AddItem("MonkAltShirt", new ItemType(DisplayName: "MonkAltShirt", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 26, SummonDamageBonus: 0.20f, MeleeSpeedBonus: 0.20f, MeleeCritBonus: 5));
        mod.AddItem("MonkAltPants", new ItemType(DisplayName: "MonkAltPants", Category: ItemCategory.Armor, MaxStack: 1,
            Defense: 18, SummonDamageBonus: 0.20f, MeleeCritBonus: 20, SpeedBonus: 0.30f));

        // Four Old One's Army accessories share the vanilla dd2Accessory effect via Equipment.HasDd2Accessory.
        foreach (string accessoryId in new[] { "ApprenticeScarf", "SquireShield", "HuntressBuckler", "MonkBelt" })
            mod.AddItem(accessoryId, new ItemType(accessoryId, ItemCategory.Accessory, 1));

        // Vanilla 1.4.8.5 sentry-backpack accessories (Items 6172/6175/6176/6177):
        // Heavy Sling (walk past a sentry to carry it), Scout's Sling (+5% damage, less aggro),
        // Templar's Sling (10% sentry crit), Royal Guard's Harness (defense + shield guard).
        mod.AddItem("HeavySling", new ItemType("HeavySling", ItemCategory.Accessory, 1));
        mod.AddItem("ScoutSling", new ItemType("ScoutSling", ItemCategory.Accessory, 1, DamageBonus: 0.05f));
        mod.AddItem("TemplarSling", new ItemType("TemplarSling", ItemCategory.Accessory, 1));
        mod.AddItem("RoyalGuardHarness", new ItemType("RoyalGuardHarness", ItemCategory.Accessory, 1, Defense: 1));

        // T1/T2 boss weapons and collectible drops.
        mod.AddItem("DD2SquireDemonSword", new ItemType("DD2SquireDemonSword", ItemCategory.Weapon, 1, Damage: 95));
        mod.AddItem("MonkStaffT1", new ItemType("MonkStaffT1", ItemCategory.Weapon, 1, Damage: 50));
        mod.AddItem("MonkStaffT2", new ItemType("MonkStaffT2", ItemCategory.Weapon, 1, Damage: 45));
        mod.AddItem("BookStaff", new ItemType("BookStaff", ItemCategory.Weapon, 1, Damage: 36));
        mod.AddItem("DD2PhoenixBow", new ItemType("DD2PhoenixBow", ItemCategory.Weapon, 1, Damage: 32));
        foreach (string collectible in new[]
        {
            "DD2PetGato", "DD2PetGhost", "DD2PetDragon", "BossMaskDarkMage", "BossMaskOgre",
            "BossTrophyDarkmage", "BossTrophyOgre", "DarkMageBookMountItem", "DD2OgrePetItem",
            "DarkMageMasterTrophy", "OgreMasterTrophy",
        })
        {
            mod.AddItem(collectible, new ItemType(collectible, ItemCategory.Material, 1));
        }
    }
}
