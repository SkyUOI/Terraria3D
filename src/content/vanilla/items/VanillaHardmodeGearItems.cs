using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Hardmode ore weapons and tools (Cobalt/Palladium/Mythril/Orichalcum/
/// Adamantite/Titanium) plus the Chlorophyte gear tier. Item damage and
/// categories follow Item.cs SetDefaults; tool powers live in MiningSystem.
/// </summary>
internal static class VanillaHardmodeGearItems
{
    public static void Register(TerrariaMod mod)
    {
        // ---- Hardmode ore swords (Item.cs damage) ------------------------
        foreach (var (id, display, damage) in new[]
        {
            ("CobaltSword", "Cobalt Sword", 40),
            ("PalladiumSword", "Palladium Sword", 49),
            ("MythrilSword", "Mythril Sword", 50),
            ("OrichalcumSword", "Orichalcum Sword", 59),
            ("AdamantiteSword", "Adamantite Sword", 61),
            ("TitaniumSword", "Titanium Sword", 61),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Weapon, 1, Damage: damage));

        // ---- Hardmode ore polearms (melee thrust weapons) ----------------
        foreach (var (id, display, damage) in new[]
        {
            ("PalladiumPike", "Palladium Pike", 44),
            ("MythrilHalberd", "Mythril Halberd", 45),
            ("OrichalcumHalberd", "Orichalcum Halberd", 46),
            ("AdamantiteGlaive", "Adamantite Glaive", 49),
            ("TitaniumTrident", "Titanium Trident", 48),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Weapon, 1, Damage: damage));

        // ---- Hardmode ore waraxes (axe power 14/15/17/18/20/21) ----------
        foreach (var (id, display, damage) in new[]
        {
            ("CobaltWaraxe", "Cobalt Waraxe", 33),
            ("PalladiumWaraxe", "Palladium Waraxe", 36),
            ("MythrilWaraxe", "Mythril Waraxe", 39),
            ("OrichalcumWaraxe", "Orichalcum Waraxe", 41),
            ("AdamantiteWaraxe", "Adamantite Waraxe", 43),
            ("TitaniumWaraxe", "Titanium Waraxe", 44),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Tool, 1, Damage: damage));

        // ---- Hardmode ore drills (pick power 110/130/150/165/180/190) ----
        foreach (var (id, display, damage) in new[]
        {
            ("CobaltDrill", "Cobalt Drill", 10),
            ("PalladiumDrill", "Palladium Drill", 12),
            ("MythrilDrill", "Mythril Drill", 15),
            ("OrichalcumDrill", "Orichalcum Drill", 17),
            ("AdamantiteDrill", "Adamantite Drill", 20),
            ("TitaniumDrill", "Titanium Drill", 27),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Tool, 1, Damage: damage));

        // ---- Hardmode ore chainsaws (axe power 14/15/17/18/20/21) ---------
        foreach (var (id, display, damage) in new[]
        {
            ("CobaltChainsaw", "Cobalt Chainsaw", 23),
            ("PalladiumChainsaw", "Palladium Chainsaw", 26),
            ("MythrilChainsaw", "Mythril Chainsaw", 29),
            ("OrichalcumChainsaw", "Orichalcum Chainsaw", 31),
            ("AdamantiteChainsaw", "Adamantite Chainsaw", 33),
            ("TitaniumChainsaw", "Titanium Chainsaw", 34),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Tool, 1, Damage: damage));

        // ---- Chlorophyte weapons & tools --------------------------------
        mod.AddItem("ChlorophyteClaymore", new ItemType("Chlorophyte Claymore", ItemCategory.Weapon, 1, Damage: 95));
        mod.AddItem("ChlorophyteSaber", new ItemType("Chlorophyte Saber", ItemCategory.Weapon, 1, Damage: 80));
        mod.AddItem("ChlorophytePartisan", new ItemType("Chlorophyte Partisan", ItemCategory.Weapon, 1, Damage: 49));
        mod.AddItem("ChlorophyteShotbow", new ItemType("Chlorophyte Shotbow", ItemCategory.Weapon, 1, Damage: 34));
        // Pickaxe/Drill 200 pick power; Chainsaw/Greataxe 23 axe power; Warhammer/Jackhammer 90 hammer power.
        mod.AddItem("ChlorophytePickaxe", new ItemType("Chlorophyte Pickaxe", ItemCategory.Tool, 1, Damage: 40));
        mod.AddItem("ChlorophyteDrill", new ItemType("Chlorophyte Drill", ItemCategory.Tool, 1, Damage: 35));
        mod.AddItem("ChlorophyteChainsaw", new ItemType("Chlorophyte Chainsaw", ItemCategory.Tool, 1, Damage: 50));
        mod.AddItem("ChlorophyteGreataxe", new ItemType("Chlorophyte Greataxe", ItemCategory.Tool, 1, Damage: 70));
        mod.AddItem("ChlorophyteWarhammer", new ItemType("Chlorophyte Warhammer", ItemCategory.Tool, 1, Damage: 80));
        mod.AddItem("ChlorophyteJackhammer", new ItemType("Chlorophyte Jackhammer", ItemCategory.Tool, 1, Damage: 45));
    }
}
