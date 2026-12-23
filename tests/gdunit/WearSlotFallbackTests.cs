using System;
using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// FIX-WEARSLOTS-DEFAULT-FALLBACK: GetWearSlots must return -1 sentinel fields (new WearSlots())
/// for uncatalogued item ids instead of default(WearSlots) zeros, otherwise ArmorSlot treats
/// every unknown item as head slot 0 and Equipment.ArmorRow fallbacks never run.
/// </summary>
[TestSuite]
public partial class WearSlotFallbackTests
{
    private static void AssertNoWearSlots(PlayerAppearance.WearSlots slots, string label)
    {
        AssertInt(slots.Head).OverrideFailureMessage($"{label} Head").IsEqual(-1);
        AssertInt(slots.Body).OverrideFailureMessage($"{label} Body").IsEqual(-1);
        AssertInt(slots.Legs).OverrideFailureMessage($"{label} Legs").IsEqual(-1);
        AssertInt(slots.Wing).OverrideFailureMessage($"{label} Wing").IsEqual(-1);
        AssertInt(slots.Back).OverrideFailureMessage($"{label} Back").IsEqual(-1);
        AssertInt(slots.Front).OverrideFailureMessage($"{label} Front").IsEqual(-1);
        AssertInt(slots.Shoe).OverrideFailureMessage($"{label} Shoe").IsEqual(-1);
        AssertInt(slots.Waist).OverrideFailureMessage($"{label} Waist").IsEqual(-1);
        AssertInt(slots.Shield).OverrideFailureMessage($"{label} Shield").IsEqual(-1);
        AssertInt(slots.Neck).OverrideFailureMessage($"{label} Neck").IsEqual(-1);
        AssertInt(slots.HandOn).OverrideFailureMessage($"{label} HandOn").IsEqual(-1);
        AssertInt(slots.HandOff).OverrideFailureMessage($"{label} HandOff").IsEqual(-1);
        AssertInt(slots.Face).OverrideFailureMessage($"{label} Face").IsEqual(-1);
        AssertInt(slots.Balloon).OverrideFailureMessage($"{label} Balloon").IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MissingWearCatalogItemsReturnMinusOneAndUseArmorFallbacks()
    {
        foreach (string id in new[]
                 {
                     "UpgradedMiningBody", "UpgradedFishingBody", "UpgradedMiningLegs",
                     "UpgradedFishingLegs", "UpgradedMiningHead", "UpgradedFishingHead",
                     "NotARealWearItem",
                 })
        {
            AssertNoWearSlots(PlayerAppearance.GetWearSlots(id), id);
            if (id != "NotARealWearItem")
                AssertBool(PlayerAppearance.ArmorSlot(id) < 0)
                    .OverrideFailureMessage($"Uncatalogued armor {id} should not report a catalog armor slot").IsTrue();
        }
        AssertNoWearSlots(PlayerAppearance.GetWearSlots(null), "null");
        AssertNoWearSlots(PlayerAppearance.GetWearSlots(""), "empty");

        // Equipment.ArmorRow explicit fallbacks now work for uncatalogued armor pieces.
        AssertInt(Equipment.ArmorRow("UpgradedMiningHead")).IsEqual(0);
        AssertInt(Equipment.ArmorRow("UpgradedFishingHead")).IsEqual(0);
        AssertInt(Equipment.ArmorRow("UpgradedMiningBody")).IsEqual(1);
        AssertInt(Equipment.ArmorRow("UpgradedFishingBody")).IsEqual(1);
        AssertInt(Equipment.ArmorRow("UpgradedMiningLegs")).IsEqual(2);
        AssertInt(Equipment.ArmorRow("UpgradedFishingLegs")).IsEqual(2);

        // Catalog-backed rows remain intact.
        AssertInt(Equipment.ArmorRow("MiningShirt")).IsEqual(1);
        AssertInt(Equipment.ArmorRow("AnglerVest")).IsEqual(1);
        AssertInt(Equipment.ArmorRow("MiningPants")).IsEqual(2);
        AssertInt(Equipment.ArmorRow("MoonLordLegs")).IsEqual(2);
        AssertBool(PlayerAppearance.GetWearSlots("MiningShirt").Body >= 0).IsTrue();
        AssertBool(PlayerAppearance.GetWearSlots("MiningShirt").Head < 0).IsTrue();
        AssertBool(PlayerAppearance.GetWearSlots("MoonLordLegs").Legs >= 0).IsTrue();
        AssertBool(PlayerAppearance.ArmorSlot("MiningShirt") == 1).IsTrue();
        AssertBool(PlayerAppearance.ArmorSlot("MoonLordLegs") == 2).IsTrue();
        AssertInt(PlayerAppearance.ArmorSlot("NotARealWearItem")).IsEqual(-1);
    }
}
