using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Hardmode / post-Plantera armor sets: complete Hallowed class variants,
/// Chlorophyte, Turtle, Beetle, Shroomite, Spectre, Frost and Gladiator.
/// Defense and per-piece bonuses follow Item.cs SetDefaults and
/// Player.cs GrantArmorBenefits for 1.4.8.5.
/// </summary>
internal static class VanillaHardmodeArmorSets
{
    private static ItemType Armor(
        string display,
        int defense,
        int meleeCrit = 0,
        int rangedCrit = 0,
        int magicCrit = 0,
        float meleeDamage = 0f,
        float rangedDamage = 0f,
        float magicDamage = 0f,
        float summonDamage = 0f,
        int mana = 0,
        float manaCostReduction = 0f,
        float speed = 0f,
        float meleeSpeed = 0f,
        float ammoSave = 0f,
        int maxMinions = 0) => new(
        DisplayName: display,
        Category: ItemCategory.Armor,
        MaxStack: 1,
        Defense: defense,
        SpeedBonus: speed,
        ManaBonus: mana,
        RangedDamageBonus: rangedDamage,
        RangedCritBonus: rangedCrit,
        MagicDamageBonus: magicDamage,
        MagicCritBonus: magicCrit,
        SummonDamageBonus: summonDamage,
        MaxMinionsBonus: maxMinions,
        ManaCostReduction: manaCostReduction,
        AmmoSaveChance: ammoSave,
        MeleeDamageBonus: meleeDamage,
        MeleeCritBonus: meleeCrit,
        MeleeSpeedBonus: meleeSpeed);

    public static void Register(TerrariaMod mod)
    {
        // ---- Hardmode crafting materials --------------------------------
        foreach (var (id, display) in new[]
        {
            ("ChlorophyteOre", "Chlorophyte Ore"),
            ("ChlorophyteBar", "Chlorophyte Bar"),
            ("TurtleShell", "Turtle Shell"),
            ("ShroomiteBar", "Shroomite Bar"),
            ("GlowingMushroom", "Glowing Mushroom"),
            ("SpectreBar", "Spectre Bar"),
            ("FrostCore", "Frost Core"),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Material, 999));

        // ---- Hallowed (head variants; body/legs updated in VanillaEquipmentItems)
        // Item 558: +12% magic damage, +12 magic crit, +100 mana.
        mod.AddItem("HallowedHeadgear", Armor("Hallowed Headgear", 5,
            magicCrit: 12, magicDamage: 0.12f, mana: 100));
        // Item 559: +10% melee damage, +10 melee crit, +10% melee speed.
        mod.AddItem("HallowedMask", Armor("Hallowed Mask", 24,
            meleeCrit: 10, meleeDamage: 0.10f, meleeSpeed: 0.10f));
        // Item 4873: +10% summon damage, +1 max minion.
        mod.AddItem("HallowedHood", Armor("Hallowed Hood", 1,
            summonDamage: 0.10f, maxMinions: 1));

        // ---- Chlorophyte -------------------------------------------------
        // Item 1001: +16% melee damage, +6 melee crit.
        mod.AddItem("ChlorophyteMask", Armor("Chlorophyte Mask", 20,
            meleeCrit: 6, meleeDamage: 0.16f));
        // Item 1002: +16% ranged damage, chloroAmmoCost80 mapped to 20% ammo save.
        mod.AddItem("ChlorophyteHelmet", Armor("Chlorophyte Helmet", 13,
            rangedDamage: 0.16f, ammoSave: 0.20f));
        // Item 1003: +16% magic damage, +80 mana, -17% mana cost.
        mod.AddItem("ChlorophyteHeadgear", Armor("Chlorophyte Headgear", 7,
            magicDamage: 0.16f, mana: 80, manaCostReduction: 0.17f));
        // Item 5524: +16% summon damage, +1 max minion.
        mod.AddItem("ChlorophyteVisor", Armor("Chlorophyte Visor", 2,
            summonDamage: 0.16f, maxMinions: 1));
        // Item 1004: +5% all damage, +7 all crit.
        mod.AddItem("ChlorophytePlateMail", Armor("Chlorophyte Plate Mail", 18,
            meleeCrit: 7, rangedCrit: 7, magicCrit: 7,
            meleeDamage: 0.05f, rangedDamage: 0.05f, magicDamage: 0.05f, summonDamage: 0.05f));
        // Item 1005: +8 all crit, +5% move speed.
        mod.AddItem("ChlorophyteGreaves", Armor("Chlorophyte Greaves", 13,
            meleeCrit: 8, rangedCrit: 8, magicCrit: 8, speed: 0.05f));

        // ---- Turtle ------------------------------------------------------
        // Items 1316/1317/1318: +6/+8/+0 melee damage, 0/+8/+4 melee crit.
        mod.AddItem("TurtleHelmet", Armor("Turtle Helmet", 21, meleeDamage: 0.06f));
        mod.AddItem("TurtleScaleMail", Armor("Turtle Scale Mail", 27,
            meleeCrit: 8, meleeDamage: 0.08f));
        mod.AddItem("TurtleLeggings", Armor("Turtle Leggings", 17, meleeCrit: 4));

        // ---- Beetle ------------------------------------------------------
        // Item 2199: +6% melee damage.
        mod.AddItem("BeetleHelmet", Armor("Beetle Helmet", 23, meleeDamage: 0.06f));
        // Item 2200: +8% melee damage, +8 melee crit, +6% melee/move speed.
        mod.AddItem("BeetleScaleMail", Armor("Beetle Scale Mail", 20,
            meleeCrit: 8, meleeDamage: 0.08f, meleeSpeed: 0.06f, speed: 0.06f));
        // Item 2201: +5% melee damage, +5 melee crit.
        mod.AddItem("BeetleShell", Armor("Beetle Shell", 32,
            meleeCrit: 5, meleeDamage: 0.05f));
        // Item 2202: +6% melee/move speed.
        mod.AddItem("BeetleLeggings", Armor("Beetle Leggings", 18,
            meleeSpeed: 0.06f, speed: 0.06f));

        // ---- Shroomite ---------------------------------------------------
        // Items 1546/1547/1548: +5 ranged crit and +12% arrow/bullet/rocket
        // damage mapped to RangedDamageBonus (applies to all ranged in 3D).
        mod.AddItem("ShroomiteHeadgear", Armor("Shroomite Headgear", 11,
            rangedCrit: 5, rangedDamage: 0.12f));
        mod.AddItem("ShroomiteMask", Armor("Shroomite Mask", 11,
            rangedCrit: 5, rangedDamage: 0.12f));
        mod.AddItem("ShroomiteHelmet", Armor("Shroomite Helmet", 11,
            rangedCrit: 5, rangedDamage: 0.12f));
        // Item 1549: +13% ranged damage, +13 ranged crit, ammoCost80 -> 20% ammo save.
        mod.AddItem("ShroomiteBreastplate", Armor("Shroomite Breastplate", 24,
            rangedCrit: 13, rangedDamage: 0.13f, ammoSave: 0.20f));
        // Item 1550: +7 ranged crit, +12% move speed.
        mod.AddItem("ShroomiteLeggings", Armor("Shroomite Leggings", 16,
            rangedCrit: 7, speed: 0.12f));

        // ---- Spectre -----------------------------------------------------
        // Item 1503: defense only; set bonus handled outside per-piece stats.
        mod.AddItem("SpectreHood", Armor("Spectre Hood", 6));
        // Item 1504: +7% magic damage, +7 magic crit.
        mod.AddItem("SpectreRobe", Armor("Spectre Robe", 14,
            magicCrit: 7, magicDamage: 0.07f));
        // Item 1505: +8% magic damage, +8% move speed.
        mod.AddItem("SpectrePants", Armor("Spectre Pants", 10,
            magicDamage: 0.08f, speed: 0.08f));
        // Item 2189: +60 mana, -13% mana cost, +10% magic damage, +10 magic crit.
        mod.AddItem("SpectreMask", Armor("Spectre Mask", 18,
            magicCrit: 10, magicDamage: 0.10f, mana: 60, manaCostReduction: 0.13f));

        // ---- Frost -------------------------------------------------------
        // Item 684: +16% melee and ranged damage.
        mod.AddItem("FrostHelmet", Armor("Frost Helmet", 10,
            meleeDamage: 0.16f, rangedDamage: 0.16f));
        // Item 685: +11 melee/ranged crit.
        mod.AddItem("FrostBreastplate", Armor("Frost Breastplate", 20,
            meleeCrit: 11, rangedCrit: 11));
        // Item 686: +8% move speed, +10% melee speed.
        mod.AddItem("FrostLeggings", Armor("Frost Leggings", 13,
            speed: 0.08f, meleeSpeed: 0.10f));

        // ---- Gladiator ---------------------------------------------------
        // Items 3187/3188/3189: defense only; set bonus is knockback immunity.
        mod.AddItem("GladiatorHelmet", Armor("Gladiator Helmet", 5));
        mod.AddItem("GladiatorBreastplate", Armor("Gladiator Breastplate", 6));
        mod.AddItem("GladiatorLeggings", Armor("Gladiator Leggings", 5));
    }
}
