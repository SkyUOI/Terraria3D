using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-FLAIRON-FLAIROON-SWAP: vanilla ItemSlot.Handle / Player right-click swap
/// pair 2611 Flairon ("Flairoon") &lt;-&gt; 5526 FlaironFlail ("Flairon"); Item.cs both
/// use damage 66, useTime 20, shootSpeed 14 and maxStack 1.
/// </summary>
[TestSuite]
public partial class FlaironSwapSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FlaironFlailAndFlairoonSwapSourcesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);

        foreach (string id in new[] { "Flairon", "FlaironFlail" })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing {id}").IsTrue();
            AssertBool(items[id].Category == ItemCategory.Weapon).OverrideFailureMessage($"{id} Weapon").IsTrue();
            AssertInt(items[id].MaxStack).OverrideFailureMessage($"{id} maxStack 1").IsEqual(1);
            AssertInt(items[id].Damage).OverrideFailureMessage($"{id} damage 66").IsEqual(66);
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"ItemIcons {id}").IsNotNull();
            AssertObject(ItemArt.Icon(id)).OverrideFailureMessage($"ItemArt {id}").IsNotNull();
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Item_2611.png"))
            .OverrideFailureMessage("Missing Item_2611.png").IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Projectile_404.png"))
            .OverrideFailureMessage("Missing Projectile_404.png").IsTrue();
        string nameKey = "Items.ItemName.Flairon";
        string translated = TranslationServer.Translate(nameKey).ToString();
        AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage("Missing localized Flairon name").IsTrue();

        AssertString(Player.ToggledFlaironForm("Flairon")).IsEqual("FlaironFlail");
        AssertString(Player.ToggledFlaironForm("FlaironFlail")).IsEqual("Flairon");
        AssertObject(Player.ToggledFlaironForm("Terrarian")).IsNull();
        AssertObject(Player.ToggledFlaironForm(null)).IsNull();

        var stack = new ItemStack("FlaironFlail", 1, prefixId: 7);
        AssertBool(Player.TryToggleFlaironForm(stack)).IsTrue();
        AssertString(stack.ItemId).IsEqual("Flairon");
        AssertInt(stack.Amount).OverrideFailureMessage("swap preserves amount").IsEqual(1);
        AssertInt(stack.PrefixId).OverrideFailureMessage("swap preserves prefix").IsEqual(7);
        AssertBool(Player.TryToggleFlaironForm(stack)).IsTrue();
        AssertString(stack.ItemId).IsEqual("FlaironFlail");

        var other = new ItemStack("Terrarian", 1, 5);
        AssertBool(Player.TryToggleFlaironForm(other)).IsFalse();
        AssertString(other.ItemId).IsEqual("Terrarian");
        AssertInt(other.PrefixId).IsEqual(5);
    }
}
