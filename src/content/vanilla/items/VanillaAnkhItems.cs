using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>
/// Vanilla debuff-immunity accessories leading to the Ankh Charm and Ankh Shield
/// combination chain. Immunity effects themselves are not wired while Player.cs
/// is dirty WIP; items, recipes and enemy drop sources are faithful.
/// </summary>
internal static class VanillaAnkhItems
{
    public static void Register(TerrariaMod mod)
    {
        foreach (var (id, display) in new[]
        {
            ("AdhesiveBandage", "Adhesive Bandage"),
            ("ArmorPolish", "Armor Polish"),
            ("Bezoar", "Bezoar"),
            ("Blindfold", "Blindfold"),
            ("FastClock", "Fast Clock"),
            ("Megaphone", "Megaphone"),
            ("Nazar", "Nazar"),
            ("Vitamins", "Vitamins"),
            ("TrifoldMap", "Trifold Map"),
            ("PocketMirror", "Pocket Mirror"),
            ("ArmorBracing", "Armor Bracing"),
            ("MedicatedBandage", "Medicated Bandage"),
            ("ThePlan", "The Plan"),
            ("CountercurseMantra", "Countercurse Mantra"),
            ("ReflectiveShades", "Reflective Shades"),
            ("AnkhCharm", "Ankh Charm"),
        })
            mod.AddItem(id, new ItemType(display, ItemCategory.Accessory, 1));
    }
}
