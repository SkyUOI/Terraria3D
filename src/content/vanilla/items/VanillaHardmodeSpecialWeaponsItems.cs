using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Hardmode / event / special weapons, yoyos, summons and special hooks with
/// exact Item.cs damage/crit values. No Recipe.cs recipes exist for these;
/// special behaviors and drops are data-only until Player.cs / sources land.
/// </summary>
internal static class VanillaHardmodeSpecialWeaponsItems
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddItem("VampireKnives", new ItemType(DisplayName: "Vampire Knives", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 29));
        mod.AddItem("ScourgeoftheCorruptor", new ItemType(DisplayName: "Scourge of the Corruptor", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70));
        mod.AddItem("StaffoftheFrostHydra", new ItemType(DisplayName: "Staff of the Frost Hydra", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 100));
        mod.AddItem("Flairon", new ItemType(DisplayName: "Flairoon", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 66));
        mod.AddItem("Anchor", new ItemType(DisplayName: "Anchor", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 70));
        mod.AddItem("SlapHand", new ItemType(DisplayName: "Slap Hand", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 55, CritBonus: 15));
        mod.AddItem("TheEyeOfCthulhu", new ItemType(DisplayName: "The Eye of Cthulhu", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 115));
        mod.AddItem("Cascade", new ItemType(DisplayName: "Cascade", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 27));
        mod.AddItem("Code1", new ItemType(DisplayName: "Code 1", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 21));
        mod.AddItem("Code2", new ItemType(DisplayName: "Code 2", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 54));
        mod.AddItem("Yelets", new ItemType(DisplayName: "Yelets", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 60));
        mod.AddItem("Amarok", new ItemType(DisplayName: "Amarok", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 47));
        mod.AddItem("HelFire", new ItemType(DisplayName: "Hel-Fire", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 43));
        mod.AddItem("Gradient", new ItemType(DisplayName: "Gradient", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 53));
        mod.AddItem("Valor", new ItemType(DisplayName: "Valor", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 28));
        mod.AddItem("TentacleSpike", new ItemType(DisplayName: "Tentacle Spike", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("HamBat", new ItemType(DisplayName: "Ham Bat", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 57));
        mod.AddItem("BatBat", new ItemType(DisplayName: "Bat Bat", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 36));
        mod.AddItem("AbigailsFlower", new ItemType(DisplayName: "Abigail's Flower", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 6));
        mod.AddItem("DeadCellsKillingDeck", new ItemType(DisplayName: "Killing Deck", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 22));
        mod.AddItem("GlacierFang", new ItemType(DisplayName: "Glacier Fang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 11, CritBonus: 11));
        mod.AddItem("Axearang", new ItemType(DisplayName: "Axearang", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 20));
        mod.AddItem("WaffleIron", new ItemType(DisplayName: "Waffle's Iron", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 50));
        mod.AddItem("BouncingShield", new ItemType(DisplayName: "Sergeant United Shield", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 80));
        mod.AddItem("ToxicFlask", new ItemType(DisplayName: "Toxic Flask", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 52));
        mod.AddItem("MedusaHead", new ItemType(DisplayName: "Medusa Head", Category: ItemCategory.Weapon, MaxStack: 1, Damage: 40));
        mod.AddItem("DirtRod", new ItemType(DisplayName: "Dirt Rod", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("BubbleWand", new ItemType(DisplayName: "Bubble Wand", Category: ItemCategory.Material, MaxStack: 999));
        mod.AddItem("DualHook", new ItemType(DisplayName: "Dual Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("BatHook", new ItemType(DisplayName: "Bat Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("CandyCaneHook", new ItemType(DisplayName: "Candy Cane Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("SquirrelHook", new ItemType(DisplayName: "Squirrel Hook", Category: ItemCategory.Accessory, MaxStack: 1));
        mod.AddItem("StaticHook", new ItemType(DisplayName: "Static Hook", Category: ItemCategory.Accessory, MaxStack: 1));
    }
}
