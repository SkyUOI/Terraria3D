using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Vanilla 1.4.6.2 Demon Heart extra accessory slots (Equipment slot gating and
/// backwards-compatible appearance payload fields for slots 5/6).
/// </summary>
[TestSuite]
public partial class DemonHeartEquipmentTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EquipmentExtraAccessorySlotsGateStatsAndEffects()
    {
        ModLoader.Initialize();
        var eq = new Equipment();
        AssertInt(eq.Accessories.Length).IsEqual(7);
        AssertInt(eq.VanityAccessories.Length).IsEqual(7);
        AssertInt(eq.HiddenAccessories.Length).IsEqual(7);
        for (int i = 0; i < 5; i++)
            AssertBool(eq.IsAccessorySlotUsable(i)).OverrideFailureMessage($"base slot {i}").IsTrue();
        AssertBool(eq.IsAccessorySlotUsable(5)).IsFalse();
        AssertBool(eq.IsAccessorySlotUsable(6)).IsFalse();
        AssertInt(eq.EnumerateActiveAccessories().Count()).IsEqual(5);

        // Items stored in locked extra slots remain present but grant no effects.
        eq.Accessories[5] = new ItemStack("FleshKnuckles", 1);
        eq.Accessories[6] = new ItemStack("MagicCuffs", 1);
        AssertBool(eq.HasAccessoryEquippedAnywhere("FleshKnuckles")).IsTrue();
        AssertBool(eq.HasAccessory("FleshKnuckles")).IsFalse();
        AssertBool(eq.HasAccessory("MagicCuffs")).IsFalse();
        AssertInt(eq.TotalDefense).IsEqual(0);
        AssertInt(eq.EnumerateActiveAccessories().Count()).IsEqual(5);

        // Demon Heart slot only unlocks when the equipment flag is enabled.
        eq.DemonHeartUnlocked = true;
        AssertBool(eq.HasAccessory("FleshKnuckles")).IsTrue();
        AssertInt(eq.TotalDefense).IsEqual(8);
        AssertInt(eq.EnumerateActiveAccessories().Count()).IsEqual(6);
        AssertBool(eq.IsAccessorySlotUsable(6)).IsFalse();

        // Master slot unlocks independently.
        eq.MasterModeSlotUnlocked = true;
        AssertBool(eq.HasAccessory("MagicCuffs")).IsTrue();
        AssertInt(eq.TotalDefense).IsEqual(10);
        AssertInt(eq.EnumerateActiveAccessories().Count()).IsEqual(7);

        // EquipAccessoryForTest fills usable empty slots, replacing slot 0 only when full.
        var fill = new Equipment { DemonHeartUnlocked = true };
        for (int i = 0; i < 6; i++) fill.EquipAccessoryForTest("TitanGlove");
        AssertString(fill.Accessories[5].ItemId).IsEqual("TitanGlove");
        AssertBool(fill.IsAccessorySlotUsable(5)).IsTrue();
        AssertBool(fill.IsAccessorySlotUsable(6)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AppearancePayloadRoundTripsExtraAccessorySlotsAndLegacyPayload()
    {
        var eq = new Equipment();
        eq.Accessories[0] = new ItemStack("ObsidianShield", 1);
        eq.Accessories[5] = new ItemStack("FleshKnuckles", 1);
        eq.Accessories[6] = new ItemStack("MagicCuffs", 1);
        eq.VanityAccessories[5] = new ItemStack("AnkhShield", 1);
        eq.VanityAccessories[6] = new ItemStack("ObsidianShield", 1);
        eq.HiddenAccessories[5] = true;
        eq.HiddenAccessories[6] = true;
        var style = new CharacterStyle(HairStyle: 7, HairColor: new Color("8f4d29"));

        string payload = PlayerAppearance.EncodeAppearance(eq, style, "HallowBossDye", "TeamHairDye", 2);
        AssertString(payload).Contains("FleshKnuckles");
        AssertString(payload).Contains("MagicCuffs");
        AssertBool(PlayerAppearance.TryDecodeAppearance(payload, out var decoded, out _,
            out string dyeId, out string hairDyeId, out int team)).IsTrue();
        AssertString(decoded.Accessories[0].ItemId).IsEqual("ObsidianShield");
        AssertString(decoded.Accessories[5].ItemId).IsEqual("FleshKnuckles");
        AssertString(decoded.Accessories[6].ItemId).IsEqual("MagicCuffs");
        AssertString(decoded.VanityAccessories[5].ItemId).IsEqual("AnkhShield");
        AssertString(decoded.VanityAccessories[6].ItemId).IsEqual("ObsidianShield");
        AssertBool(decoded.HiddenAccessories[5]).IsTrue();
        AssertBool(decoded.HiddenAccessories[6]).IsTrue();
        AssertString(dyeId).IsEqual("HallowBossDye");
        AssertString(hairDyeId).IsEqual("TeamHairDye");
        AssertInt(team).IsEqual(2);

        // A legacy 28-field payload (without appended slot 5/6 fields) still decodes;
        // base 5 slots and hidden mask bits 0..4 remain intact and new slots stay empty.
        var legacyEq = new Equipment();
        legacyEq.Accessories[0] = new ItemStack("HermesBoots", 1);
        legacyEq.Accessories[4] = new ItemStack("RedsWings", 1);
        legacyEq.VanityAccessories[0] = new ItemStack("AnkhShield", 1);
        legacyEq.HiddenAccessories[1] = true;
        legacyEq.HiddenAccessories[4] = true;
        string full = PlayerAppearance.EncodeAppearance(legacyEq, style, "HallowBossDye", "TeamHairDye", 3);
        string[] parts = full.Split('|');
        AssertInt(parts.Length).IsEqual(32);
        string legacy28 = string.Join('|', parts.Take(28));
        AssertBool(PlayerAppearance.TryDecodeAppearance(legacy28, out var oldDecoded, out _,
            out string oldDye, out string oldHairDye, out int oldTeam)).IsTrue();
        AssertString(oldDecoded.Accessories[0].ItemId).IsEqual("HermesBoots");
        AssertString(oldDecoded.Accessories[4].ItemId).IsEqual("RedsWings");
        AssertString(oldDecoded.VanityAccessories[0].ItemId).IsEqual("AnkhShield");
        AssertBool(oldDecoded.HiddenAccessories[1]).IsTrue();
        AssertBool(oldDecoded.HiddenAccessories[4]).IsTrue();
        AssertBool(oldDecoded.Accessories[5].IsEmpty).IsTrue();
        AssertBool(oldDecoded.Accessories[6].IsEmpty).IsTrue();
        AssertBool(oldDecoded.VanityAccessories[5].IsEmpty).IsTrue();
        AssertBool(oldDecoded.VanityAccessories[6].IsEmpty).IsTrue();
        AssertString(oldDye).IsEqual("HallowBossDye");
        AssertString(oldHairDye).IsEqual("TeamHairDye");
        AssertInt(oldTeam).IsEqual(3);
    }
}
