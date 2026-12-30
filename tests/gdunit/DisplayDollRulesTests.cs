using GdUnit4;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// DISPLAY-DOLL-HAT-RACK-CONTENT: pure vanilla 1.4.6.2 TEDisplayDoll/TEHatRack fit rules
/// (head/body/legs/accessories/mount/misc/9 dyes and 2 hats/2 dyes).
/// </summary>
[TestSuite]
public partial class DisplayDollRulesTests
{
    private static void EnsureRegistry()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
    }

    private static ItemStack[] Slots(int count)
    {
        var slots = new ItemStack[count];
        for (int i = 0; i < count; i++) slots[i] = ItemStack.Empty;
        return slots;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DisplayDollAndHatRackFitPredicatesMatchVanillaSlots()
    {
        EnsureRegistry();
        foreach (string id in new[] { "Mannequin", "Womannquin" })
        {
            AssertBool(DisplayDollRules.IsDisplayDoll(id)).OverrideFailureMessage(id).IsTrue();
            AssertBool(DisplayDollRules.IsMultiSlotDisplay(id)).OverrideFailureMessage(id).IsTrue();
            AssertBool(DisplayDollRules.IsHatRack(id)).OverrideFailureMessage(id).IsFalse();
        }
        AssertBool(DisplayDollRules.IsHatRack("HatRack")).IsTrue();
        AssertBool(DisplayDollRules.IsMultiSlotDisplay("ItemFrame")).IsFalse();
        AssertBool(DisplayDollRules.IsMultiSlotDisplay(null)).IsFalse();

        // Doll equip slots 0/1/2 are head/body/legs; row mismatch rejects.
        AssertBool(DisplayDollRules.FitsDollSlot(0, "GoldHelmet")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(1, "GoldChainmail")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(2, "GoldGreaves")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(0, "TopHat"))
            .OverrideFailureMessage("Vanity head armor fits the doll head slot").IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(1, "GoldHelmet")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollSlot(0, "GoldChainmail")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollSlot(0, "WoodenSword")).IsFalse();

        // Accessory slots 3..7 accept accessories; mount slot 8 accepts mount items.
        for (int slot = 3; slot <= 7; slot++)
            AssertBool(DisplayDollRules.FitsDollSlot(slot, "Shackle"))
                .OverrideFailureMessage($"Accessory slot {slot}").IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(2, "Shackle")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollSlot(8, "SlimySaddle")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(8, "Minecart")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(8, "Shackle")).IsFalse();

        // Misc slot 18 holds weapons/tools/blocks, not dyes or equipment.
        AssertBool(DisplayDollRules.FitsDollSlot(18, "WoodenSword")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(18, "CopperPickaxe")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(18, "DirtBlock")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(18, "RedDye")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollSlot(18, "GoldHelmet")).IsFalse();

        // Dye slots 9..17 only accept dyes (matching context 25 checkItem.dye > 0).
        AssertBool(DisplayDollRules.FitsDollSlot(9, "RedDye")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(17, "BlueDye")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(9, "WoodenSword")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollSlot(19, "WoodenSword")).IsFalse();

        // HatRack: only head armor in slots 0..1; dyes in 2..3.
        AssertBool(DisplayDollRules.FitsHatRackSlot(0, "GoldHelmet")).IsTrue();
        AssertBool(DisplayDollRules.FitsHatRackSlot(1, "TopHat")).IsTrue();
        AssertBool(DisplayDollRules.FitsHatRackSlot(0, "GoldChainmail")).IsFalse();
        AssertBool(DisplayDollRules.FitsHatRackSlot(0, "WoodenSword")).IsFalse();
        AssertBool(DisplayDollRules.FitsHatRackSlot(2, "RedDye")).IsTrue();
        AssertBool(DisplayDollRules.FitsHatRackSlot(3, "BlueDye")).IsTrue();
        AssertBool(DisplayDollRules.FitsHatRackSlot(2, "GoldHelmet")).IsFalse();
        AssertBool(DisplayDollRules.FitsHatRackSlot(4, "RedDye")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TargetSlotSelectionMatchesVanillaAutoFitRules()
    {
        EnsureRegistry();
        var equip = Slots(DisplayDollRules.DollEquipCount);
        var dyes = Slots(DisplayDollRules.DollDyeCount);

        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "GoldHelmet")).IsEqual(0);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "GoldChainmail")).IsEqual(1);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "GoldGreaves")).IsEqual(2);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "Shackle")).IsEqual(3);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "RedDye")).IsEqual(9);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "WoodenSword")).IsEqual(18);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "SlimySaddle")).IsEqual(8);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "UnregisteredFakeItem")).IsEqual(-1);

        // Accessory duplicate targets its existing slot (collision replacement).
        equip[5] = new ItemStack("Shackle", 1, 7);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "Shackle")).IsEqual(5);
        // Fill 3..7 -> fallback slot 3 per vanilla GetAccessoryTargetSlot.
        for (int i = 3; i <= 7; i++) equip[i] = new ItemStack("Shackle", 1);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "Aglet")).IsEqual(3);
        // Dye slots fill sequentially 9..17 then wrap to 9.
        for (int i = 0; i < 3; i++) dyes[i] = new ItemStack("RedDye", 1);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "BlueDye")).IsEqual(12);
        for (int i = 0; i < DisplayDollRules.DollDyeCount; i++) dyes[i] = new ItemStack("RedDye", 1);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "BlueDye")).IsEqual(9);

        // HatRack picks first empty hat slot; when full uses cycling target; dyes follow offset 2.
        var hats = Slots(DisplayDollRules.HatRackItemCount);
        var hatDyes = Slots(DisplayDollRules.HatRackDyeCount);
        AssertInt(DisplayDollRules.ChooseHatRackSlot(hats, hatDyes, "GoldHelmet", 1)).IsEqual(0);
        hats[0] = new ItemStack("GoldHelmet", 1);
        AssertInt(DisplayDollRules.ChooseHatRackSlot(hats, hatDyes, "TopHat", 1)).IsEqual(1);
        hats[1] = new ItemStack("TopHat", 1);
        AssertInt(DisplayDollRules.ChooseHatRackSlot(hats, hatDyes, "GoldHelmet", 0)).IsEqual(0);
        AssertInt(DisplayDollRules.ChooseHatRackSlot(hats, hatDyes, "GoldHelmet", 1)).IsEqual(1);
        AssertInt(DisplayDollRules.ChooseHatRackSlot(hats, hatDyes, "RedDye", 0)).IsEqual(2);
        AssertInt(DisplayDollRules.ChooseHatRackSlot(hats, hatDyes, "WoodenSword", 0)).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AccessoryIncompatibilityAndPoseRulesMatchVanilla()
    {
        EnsureRegistry();
        AssertBool(DisplayDollRules.IsWingItem("DemonWings")).IsTrue();
        AssertBool(DisplayDollRules.IsWingItem("Yoraiz0rWings")).IsTrue();
        AssertBool(DisplayDollRules.IsWingItem("Shackle")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("DemonWings", "DemonWings")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("DemonWings", "AngelWings")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("DemonWings", "Yoraiz0rWings", true)).IsTrue();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("DemonWings", "Yoraiz0rWings", false)).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("Yoraiz0rWings", "Yoraiz0rWings", true)).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("DemonWings", "Shackle")).IsTrue();

        // Chaos Cylinder variants share vanilla AccessoryIncompatibilityType 6168.
        AssertInt(DisplayDollRules.AccessoryIncompatibilityGroup("AmmoCycler4")).IsEqual(6168);
        AssertInt(DisplayDollRules.AccessoryIncompatibilityGroup("AmmoCyclerFullInv")).IsEqual(6168);
        AssertInt(DisplayDollRules.AccessoryIncompatibilityGroup("AmmoCyclerRandom")).IsEqual(6168);
        AssertInt(DisplayDollRules.AccessoryIncompatibilityGroup("AmmoCyclerNoCycle")).IsEqual(6168);
        AssertBool(DisplayDollRules.CanEquipBothAccessories("AmmoCycler4", "AmmoCyclerFullInv")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("AmmoCycler4", "AmmoCyclerRandom")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("AmmoCycler4", "AmmoCyclerNoCycle")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipBothAccessories("AmmoCycler4", "Shackle")).IsTrue();

        var equip = Slots(DisplayDollRules.DollEquipCount);
        var dyes = Slots(DisplayDollRules.DollDyeCount);
        equip[3] = new ItemStack("DemonWings", 1);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "AngelWings")).IsEqual(3);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "Shackle")).IsEqual(4);
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 4, "AngelWings")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 3, "AngelWings")).IsTrue();
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 4, "Yoraiz0rWings")).IsTrue();
        equip[4] = new ItemStack("Yoraiz0rWings", 1);
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 5, "DemonWings")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 5, "Shackle")).IsTrue();

        equip = Slots(DisplayDollRules.DollEquipCount);
        equip[3] = new ItemStack("AmmoCycler4", 1);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "AmmoCyclerFullInv")).IsEqual(3);
        AssertInt(DisplayDollRules.ChooseDollSlot(equip, dyes, "Shackle")).IsEqual(4);
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 4, "AmmoCyclerRandom")).IsFalse();
        AssertBool(DisplayDollRules.CanEquipAccessoryInSlot(equip, 3, "AmmoCyclerRandom")).IsTrue();

        for (int pose = 0; pose <= 3; pose++)
            AssertBool(DisplayDollRules.IsValidDisplayDollPose(pose, null)).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, null)).IsFalse();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, "WoodenSword")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(8, "WoodenSword")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(9, "WoodenSword")).IsFalse();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, "GoldHelmet")).IsFalse();
        AssertInt(DisplayDollRules.NextDisplayDollPose(0, null)).IsEqual(1);
        AssertInt(DisplayDollRules.NextDisplayDollPose(3, null)).IsEqual(0);
        AssertInt(DisplayDollRules.NextDisplayDollPose(3, "WoodenSword")).IsEqual(4);
        AssertInt(DisplayDollRules.NextDisplayDollPose(8, "WoodenSword")).IsEqual(0);

        // Vanilla Item.useStyle/holdStyle/accessory metadata overrides.
        AssertBool(DisplayDollRules.FitsDollMisc("DirtBlock")).IsTrue();
        AssertInt(DisplayDollRules.DisplayDollUsePoseMask("DirtBlock")).IsEqual(0b11111);
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, "DirtBlock")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(8, "DirtBlock")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollMisc("Daybloom"))
            .OverrideFailureMessage("useStyle 0 / holdStyle 0 item is rejected from misc").IsFalse();
        AssertBool(DisplayDollRules.FitsDollMisc("WoodenArrow")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollMisc("IvyWhip"))
            .OverrideFailureMessage("Vanilla non-accessory hook fits misc, not accessory slots").IsTrue();
        AssertBool(DisplayDollRules.FitsDollEquip(3, "IvyWhip")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollMisc("EchoMonolith")).IsFalse();
        AssertBool(DisplayDollRules.FitsDollEquip(3, "EchoMonolith")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, "LesserHealingPotion")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(5, "LesserHealingPotion"))
            .OverrideFailureMessage("useStyle 9 supports only Use1").IsFalse();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, "CarbonGuitar")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(6, "CarbonGuitar")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(7, "CarbonGuitar"))
            .OverrideFailureMessage("useStyle 12 supports only Use1..Use3").IsFalse();
        AssertBool(DisplayDollRules.FitsDollMisc("UnicornonaStick")).IsTrue();
        AssertBool(DisplayDollRules.IsValidDisplayDollPose(4, "UnicornonaStick"))
            .OverrideFailureMessage("useStyle 16 has no SupportedUseStylePoses entry").IsFalse();
        AssertBool(DisplayDollRules.IsMountItem("AncientHorn")).IsTrue();
        AssertBool(DisplayDollRules.FitsDollSlot(8, "AncientHorn")).IsTrue();
    }
}
