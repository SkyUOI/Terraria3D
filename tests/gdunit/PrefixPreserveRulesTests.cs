using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// PREFIX-PRESERVE-STORAGE-EQUIP-SHOP: pure inventory prefix invariants.
/// Vanilla Item.CanStack requires same type + same prefix; sorting must never
/// merge different prefixes or strip a modifier.
/// </summary>
[TestSuite]
public partial class PrefixPreserveRulesTests
{
    private static void EnsureRegistry()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SortStorageMergesOnlyMatchingPrefixesAndPreservesAllModifiers()
    {
        EnsureRegistry();
        var inv = new Inventory();
        inv.Main[10] = new ItemStack("WoodenSword", 1, 5);
        inv.Main[11] = new ItemStack("WoodenSword", 1, 0);
        inv.Main[12] = new ItemStack("WoodenSword", 1, 5);
        inv.Main[13] = new ItemStack("DirtBlock", 10, 2);
        inv.Main[14] = new ItemStack("DirtBlock", 20, 3);
        inv.Main[15] = new ItemStack("DirtBlock", 30, 3);
        inv.Main[16] = new ItemStack("Wood", 600, 0);
        inv.Main[17] = new ItemStack("Wood", 500, 1);
        // Hotbar slots must stay untouched by storage sorting.
        inv.Main[0] = new ItemStack("Torch", 7, 4);

        inv.SortStorage();

        AssertString(inv.Main[0].ItemId).IsEqual("Torch");
        AssertInt(inv.Main[0].PrefixId).IsEqual(4);

        int sword5 = 0;
        int sword0 = 0;
        foreach (var s in inv.Main)
        {
            if (s.IsEmpty || s.ItemId != "WoodenSword") continue;
            if (s.PrefixId == 5) sword5 += s.Amount;
            else if (s.PrefixId == 0) sword0 += s.Amount;
            else AssertBool(false).OverrideFailureMessage(
                $"Unexpected WoodenSword prefix {s.PrefixId} after SortStorage").IsTrue();
        }
        AssertInt(sword5).OverrideFailureMessage("Two prefix-5 WoodenSword stacks must survive sorting").IsEqual(2);
        AssertInt(sword0).OverrideFailureMessage("Prefix-0 WoodenSword must stay unmerged with prefix 5").IsEqual(1);

        int dirt2 = 0;
        int dirt3 = 0;
        int wood0 = 0;
        int wood1 = 0;
        foreach (var s in inv.Main)
        {
            if (s.IsEmpty) continue;
            if (s.ItemId == "DirtBlock")
            {
                if (s.PrefixId == 2) dirt2 += s.Amount;
                else if (s.PrefixId == 3) dirt3 += s.Amount;
                else AssertBool(false).OverrideFailureMessage(
                    $"Unexpected DirtBlock prefix {s.PrefixId} after SortStorage").IsTrue();
            }
            if (s.ItemId == "Wood")
            {
                if (s.PrefixId == 0) wood0 += s.Amount;
                else if (s.PrefixId == 1) wood1 += s.Amount;
                else AssertBool(false).OverrideFailureMessage(
                    $"Unexpected Wood prefix {s.PrefixId} after SortStorage").IsTrue();
            }
        }
        AssertInt(dirt2).IsEqual(10);
        AssertInt(dirt3).OverrideFailureMessage("Same-prefix DirtBlock stacks should merge to 50").IsEqual(50);
        AssertInt(wood0).IsEqual(600);
        AssertInt(wood1).OverrideFailureMessage("Different-prefix Wood stacks must not merge").IsEqual(500);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CanAddOnlyCountsMatchingPrefixMergeCapacity()
    {
        EnsureRegistry();
        var inv = new Inventory();
        for (int i = 0; i < Inventory.MainSlots; i++)
            inv.Main[i] = new ItemStack("Wood", 999, 0);
        inv.Main[0] = new ItemStack("Wood", 998, 4);

        AssertBool(inv.CanAdd("Wood", 1, 4))
            .OverrideFailureMessage("Prefix 4 stack has one free slot").IsTrue();
        AssertBool(inv.CanAdd("Wood", 2, 4))
            .OverrideFailureMessage("Prefix 4 stack only has one free unit").IsFalse();
        AssertBool(inv.CanAdd("Wood", 1, 0))
            .OverrideFailureMessage("Full prefix-0 stacks cannot accept another prefix-0 item").IsFalse();
        AssertBool(inv.CanAdd("Wood", 1))
            .OverrideFailureMessage("Default prefix 0 must not fall back to the prefix-4 stack").IsFalse();
        AssertBool(inv.CanAdd("Wood", 1, 2))
            .OverrideFailureMessage("Unrelated prefix cannot merge into prefix 0/4 stacks").IsFalse();

        inv.Main[1] = ItemStack.Empty;
        AssertBool(inv.CanAdd("Wood", 999, 0))
            .OverrideFailureMessage("One empty slot fits 999 prefix-0 items").IsTrue();
        AssertBool(inv.CanAdd("Wood", 1000, 0))
            .OverrideFailureMessage("Prefix-0 full stacks give no merge capacity").IsFalse();
        AssertBool(inv.CanAdd("Wood", 1000, 4))
            .OverrideFailureMessage("Prefix-4 stack (1) plus empty slot (999) fits 1000").IsTrue();
        AssertBool(inv.CanAdd("CopperCoin", 1, 5))
            .OverrideFailureMessage("Coins route to the purse regardless of prefix").IsTrue();
    }
}
