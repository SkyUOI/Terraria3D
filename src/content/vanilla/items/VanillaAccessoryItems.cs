using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Vanilla stat accessories (emblems, gloves, quivers, shields, mana and movement accessories).</summary>
internal static class VanillaAccessoryItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("SorcererEmblem", new ItemType(DisplayName: "Sorcerer Emblem", Category: ItemCategory.Accessory, MaxStack: 1, MagicDamageBonus: 0.15f));
        mod.AddItem("WarriorEmblem", new ItemType(DisplayName: "Warrior Emblem", Category: ItemCategory.Accessory, MaxStack: 1, MeleeDamageBonus: 0.15f));
        mod.AddItem("RangerEmblem", new ItemType(DisplayName: "Ranger Emblem", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.15f));
        mod.AddItem("SummonerEmblem", new ItemType(DisplayName: "Summoner Emblem", Category: ItemCategory.Accessory, MaxStack: 1, SummonDamageBonus: 0.15f));
        mod.AddItem("EyeoftheGolem", new ItemType(DisplayName: "Eye of the Golem", Category: ItemCategory.Accessory, MaxStack: 1, MeleeCritBonus: 10, RangedCritBonus: 10, MagicCritBonus: 10));
        mod.AddItem("NecromanticScroll", new ItemType(DisplayName: "Necromantic Scroll", Category: ItemCategory.Accessory, MaxStack: 1, MaxMinionsBonus: 1, SummonDamageBonus: 0.1f));
        mod.AddItem("AvengerEmblem", new ItemType(DisplayName: "Avenger Emblem", Category: ItemCategory.Accessory, MaxStack: 1, MeleeDamageBonus: 0.12f, RangedDamageBonus: 0.12f, MagicDamageBonus: 0.12f, SummonDamageBonus: 0.12f));
        mod.AddItem("DestroyerEmblem", new ItemType(DisplayName: "Destroyer Emblem", Category: ItemCategory.Accessory, MaxStack: 1, MeleeDamageBonus: 0.1f, RangedDamageBonus: 0.1f, MagicDamageBonus: 0.1f, SummonDamageBonus: 0.1f, MeleeCritBonus: 8, RangedCritBonus: 8, MagicCritBonus: 8));
        mod.AddItem("FeralClaws", new ItemType(DisplayName: "Feral Claws", Category: ItemCategory.Accessory, MaxStack: 1, MeleeSpeedBonus: 0.12f));
        mod.AddItem("TitanGlove", new ItemType(DisplayName: "Titan Glove", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("PowerGlove", new ItemType(DisplayName: "Power Glove", Category: ItemCategory.Accessory, MaxStack: 1, MeleeSpeedBonus: 0.12f));
        mod.AddItem("MechanicalGlove", new ItemType(DisplayName: "Mechanical Glove", Category: ItemCategory.Accessory, MaxStack: 1, MeleeDamageBonus: 0.12f, MeleeSpeedBonus: 0.12f));
        mod.AddItem("MagmaStone", new ItemType(DisplayName: "Magma Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("FireGauntlet", new ItemType(DisplayName: "Fire Gauntlet", Category: ItemCategory.Accessory, MaxStack: 1, MeleeDamageBonus: 0.12f, MeleeSpeedBonus: 0.12f));
        mod.AddItem("BerserkerGlove", new ItemType(DisplayName: "Berserker's Glove", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 8, MeleeSpeedBonus: 0.12f));
        mod.AddItem("CelestialStone", new ItemType(DisplayName: "Celestial Stone", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 4, LifeRegenBonus: 2.0f, MeleeDamageBonus: 0.1f, RangedDamageBonus: 0.1f, MagicDamageBonus: 0.1f, SummonDamageBonus: 0.1f, MeleeCritBonus: 2, RangedCritBonus: 2, MagicCritBonus: 2, MeleeSpeedBonus: 0.1f));
        mod.AddItem("PutridScent", new ItemType(DisplayName: "Putrid Scent", Category: ItemCategory.Accessory, MaxStack: 1, MeleeDamageBonus: 0.05f, RangedDamageBonus: 0.05f, MagicDamageBonus: 0.05f, SummonDamageBonus: 0.05f, MeleeCritBonus: 5, RangedCritBonus: 5, MagicCritBonus: 5));
        mod.AddItem("HerculesBeetle", new ItemType(DisplayName: "Hercules Beetle", Category: ItemCategory.Accessory, MaxStack: 1, SummonDamageBonus: 0.15f));
        mod.AddItem("PapyrusScarab", new ItemType(DisplayName: "Papyrus Scarab", Category: ItemCategory.Accessory, MaxStack: 1, MaxMinionsBonus: 1, SummonDamageBonus: 0.15f));
        mod.AddItem("PygmyNecklace", new ItemType(DisplayName: "Pygmy Necklace", Category: ItemCategory.Accessory, MaxStack: 1, MaxMinionsBonus: 1));
        mod.AddItem("RifleScope", new ItemType(DisplayName: "Rifle Scope", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SniperScope", new ItemType(DisplayName: "Sniper Scope", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.1f, RangedCritBonus: 10));
        mod.AddItem("ReconScope", new ItemType(DisplayName: "Recon Scope", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.1f, RangedCritBonus: 10));
        mod.AddItem("MagicQuiver", new ItemType(DisplayName: "Magic Quiver", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.1f, AmmoSaveChance: 0.2f));
        mod.AddItem("StalkersQuiver", new ItemType(DisplayName: "Stalker's Quiver", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.1f, AmmoSaveChance: 0.2f));
        mod.AddItem("MoltenQuiver", new ItemType(DisplayName: "Molten Quiver", Category: ItemCategory.Accessory, MaxStack: 1, RangedDamageBonus: 0.1f, AmmoSaveChance: 0.2f));
        mod.AddItem("MoonStone", new ItemType(DisplayName: "Moon Stone", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CobaltShield", new ItemType(DisplayName: "Cobalt Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 1));
        mod.AddItem("ObsidianShield", new ItemType(DisplayName: "Obsidian Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 2));
        mod.AddItem("ObsidianSkull", new ItemType(DisplayName: "Obsidian Skull", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("AnkhShield", new ItemType(DisplayName: "Ankh Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 5));
        mod.AddItem("PaladinsShield", new ItemType(DisplayName: "Paladin's Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 6));
        mod.AddItem("FrozenShield", new ItemType(DisplayName: "Frozen Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 6));
        mod.AddItem("HeroShield", new ItemType(DisplayName: "Hero Shield", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 10));
        mod.AddItem("FleshKnuckles", new ItemType(DisplayName: "Flesh Knuckles", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 8));
        mod.AddItem("Aglet", new ItemType(DisplayName: "Aglet", Category: ItemCategory.Accessory, MaxStack: 1, SpeedBonus: 0.05f));
        mod.AddItem("AnkletoftheWind", new ItemType(DisplayName: "Anklet of the Wind", Category: ItemCategory.Accessory, MaxStack: 1, SpeedBonus: 0.1f));
        mod.AddItem("RocketBoots", new ItemType(DisplayName: "Rocket Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SpectreBoots", new ItemType(DisplayName: "Spectre Boots", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("IceSkates", new ItemType(DisplayName: "Ice Skates", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("LightningBoots", new ItemType(DisplayName: "Lightning Boots", Category: ItemCategory.Accessory, MaxStack: 1, SpeedBonus: 0.08f));
        mod.AddItem("FrostsparkBoots", new ItemType(DisplayName: "Frostspark Boots", Category: ItemCategory.Accessory, MaxStack: 1, SpeedBonus: 0.08f));
        mod.AddItem("NaturesGift", new ItemType(DisplayName: "Nature's Gift", Category: ItemCategory.Accessory, MaxStack: 1, ManaCostReduction: 0.06f));
        mod.AddItem("ManaFlower", new ItemType(DisplayName: "Mana Flower", Category: ItemCategory.Accessory, MaxStack: 1, ManaCostReduction: 0.08f));
        mod.AddItem("MagnetFlower", new ItemType(DisplayName: "Magnet Flower", Category: ItemCategory.Accessory, MaxStack: 1, ManaCostReduction: 0.08f));
        mod.AddItem("ManaCloak", new ItemType(DisplayName: "Mana Cloak", Category: ItemCategory.Accessory, MaxStack: 1, ManaCostReduction: 0.08f));
        mod.AddItem("DivingHelmet", new ItemType(DisplayName: "Diving Helmet", Category: ItemCategory.Accessory, MaxStack: 1, Defense: 2));
    }
}
