using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ART-PLAYER-ARMOR-VANITY-3D: vanilla armor/vanity/wings/visible accessory layers,
/// dye shader passes and multiplayer appearance payload round-trip.
/// </summary>
[TestSuite]
public partial class PlayerAppearanceTests
{
    private static ItemStack Stack(string? id) =>
        string.IsNullOrEmpty(id) ? ItemStack.Empty : new ItemStack(id, 1);

    private static byte[] Pixels(Image image) => image.GetData();

    private static bool Same(Image? left, Image? right) =>
        left != null && right != null &&
        left.GetWidth() == right.GetWidth() && left.GetHeight() == right.GetHeight() &&
        Pixels(left).SequenceEqual(Pixels(right));

    private static bool Exists(string spritePath) =>
        ResourceLoader.Exists("res://resources/images/" + spritePath + ".png") ||
        FileAccess.FileExists("res://resources/images/" + spritePath + ".png");

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWearCatalogCoversArmorVanityWingsAccessoriesAndDyes()
    {
        AssertBool(PlayerAppearance.CatalogWearCount >= 800).OverrideFailureMessage(
            $"Catalog should include all registered vanilla armor/accessory item ids, got {PlayerAppearance.CatalogWearCount}")
            .IsTrue();
        AssertInt(PlayerAppearance.CatalogDyeCount).OverrideFailureMessage(
            "All 120 vanilla armor dyes should be mapped from DyeInitializer").IsEqual(120);
        AssertInt(PlayerAppearance.WingSheetCount).IsEqual(51);

        // Previously unmapped armor sets now resolve to their vanilla Armor_* slot sprites.
        AssertInt(PlayerAppearance.ArmorSlot("CobaltHelmet")).IsEqual(0);
        AssertInt(PlayerAppearance.ArmorSlot("CobaltBreastplate")).IsEqual(1);
        AssertInt(PlayerAppearance.ArmorSlot("CobaltLeggings")).IsEqual(2);
        AssertInt(PlayerAppearance.ArmorSlot("RainCoat")).IsEqual(1);
        AssertInt(PlayerAppearance.ArmorSlot("SantaPants")).IsEqual(2);
        AssertInt(PlayerAppearance.ArmorSlot("MummyMask")).IsEqual(0);
        AssertInt(Equipment.ArmorRow("CobaltHelmet")).IsEqual(0);
        AssertInt(Equipment.ArmorRow("CobaltBreastplate")).IsEqual(1);
        AssertInt(Equipment.ArmorRow("CobaltLeggings")).IsEqual(2);
        AssertInt(Equipment.ArmorRow("PlumbersHat")).IsEqual(0);
        AssertBool(Exists("Armor_Head_30")).IsTrue();
        AssertBool(Exists("Armor/Armor_17")).IsTrue();
        AssertBool(Exists("Armor_Legs_16")).IsTrue();

        // Wing and accessory slot indices come straight from vanilla Item.cs fields.
        AssertInt(PlayerAppearance.GetWearSlots("DemonWings").Wing).IsEqual(1);
        AssertInt(PlayerAppearance.GetWearSlots("AngelWings").Wing).IsEqual(2);
        AssertInt(PlayerAppearance.GetWearSlots("RedsWings").Wing).IsEqual(3);
        AssertInt(PlayerAppearance.GetWearSlots("CenxsWings").Wing).IsEqual(19);
        AssertInt(PlayerAppearance.GetWearSlots("LunasWings").Wing).IsEqual(51);
        AssertInt(PlayerAppearance.GetWearSlots("AnkhShield").Shield).IsEqual(4);
        AssertInt(PlayerAppearance.GetWearSlots("HermesBoots").Shoe).IsEqual(6);
        AssertInt(PlayerAppearance.GetWearSlots("StarVeil").Neck).IsEqual(5);
        AssertInt(PlayerAppearance.GetWearSlots("CloudinaBalloon").Balloon).IsEqual(4);
        AssertInt(PlayerAppearance.GetWearSlots("FeralClaws").HandOn).IsEqual(5);
        AssertInt(PlayerAppearance.GetWearSlots("FeralClaws").HandOff).IsEqual(9);
        AssertInt(PlayerAppearance.GetWearSlots("CobaltShield").Shield).IsEqual(1);
        AssertInt(PlayerAppearance.GetWearSlots("LunasCloak").Back).IsEqual(39);
        AssertInt(PlayerAppearance.GetWearSlots("LunasCloak").Front).IsEqual(16);
        AssertInt(PlayerAppearance.GetWearSlots("TikiMask").Head).IsEqual(82);

        for (int slot = 1; slot <= 51; slot++)
            AssertBool(Exists($"Wings_{slot}")).OverrideFailureMessage(
                $"Missing vanilla wing sheet Wings_{slot}.png").IsTrue();
        foreach (string sprite in new[]
                 {
                     "Acc_Back_1", "Acc_Front_16", "Acc_Shoes_6", "Acc_Waist_1", "Acc_Shield_4",
                     "Acc_Neck_5", "Acc_HandsOn_5", "Acc_HandsOff_9", "Acc_Face_5", "Acc_Balloon_4",
                 })
            AssertBool(Exists(sprite)).OverrideFailureMessage(
                $"Missing vanilla accessory sheet {sprite}.png").IsTrue();

        // All armor dye items are consumable and resolve to vanilla DyeInitializer colors.
        AssertBool(PlayerAppearance.IsDyeItem("RedDye")).IsTrue();
        AssertBool(PlayerAppearance.IsDyeItem("FlameDye")).IsTrue();
        AssertBool(PlayerAppearance.IsDyeItem("ReflectiveCopperDye")).IsTrue();
        AssertBool(PlayerAppearance.IsDyeItem("HallowBossDye")).IsTrue();
        AssertBool(PlayerAppearance.IsDyeItem("IronHelmet")).IsFalse();
        AssertBool(PlayerAppearance.TryGetDyeColor("RedDye", out Color red)).IsTrue();
        AssertBool(red.R > 0.95f && red.G < 0.05f && red.B < 0.05f).OverrideFailureMessage(
            $"RedDye should come from vanilla (1,0,0), got {red}").IsTrue();
        AssertBool(PlayerAppearance.TryGetDyeColor("BrightRedDye", out Color bright)).IsTrue();
        AssertBool(bright.R >= red.R && bright.G > red.G && bright.B > red.B).OverrideFailureMessage(
            "BrightRedDye should be lighter than RedDye").IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LayeredArmorVanityAccessoriesAndWingsComposeWithVanillaOverrides()
    {
        var baseOutfit = new Equipment
        {
            HeadArmor = Stack("CobaltHelmet"),
            BodyArmor = Stack("CobaltBreastplate"),
            LegsArmor = Stack("CobaltLeggings"),
        };
        Image? cobalted = PlayerAppearance.BuildEquipmentFrame(baseOutfit);
        Image? defaultOutfit = PlayerAppearance.BuildEquipmentFrame(new Equipment());
        AssertObject(cobalted).IsNotNull();
        AssertObject(defaultOutfit).IsNotNull();
        AssertInt(cobalted!.GetWidth()).IsEqual(40);
        AssertInt(cobalted.GetHeight()).IsEqual(56);
        AssertBool(Same(cobalted, defaultOutfit)).OverrideFailureMessage(
            "Cobalt armor should change the paper-doll composite").IsFalse();

        // Visible accessories change pixels; wings expand the canvas to fit vanilla wing sheets.
        var layered = new Equipment
        {
            HeadArmor = Stack("CobaltHelmet"),
            BodyArmor = Stack("CobaltBreastplate"),
            LegsArmor = Stack("CobaltLeggings"),
        };
        layered.Accessories[0] = Stack("AnkhShield");
        layered.Accessories[1] = Stack("HermesBoots");
        layered.Accessories[2] = Stack("StarVeil");
        layered.Accessories[3] = Stack("AngelWings");
        Image? withAccessories = PlayerAppearance.BuildEquipmentFrame(layered);
        AssertObject(withAccessories).IsNotNull();
        AssertBool(Same(cobalted, withAccessories)).OverrideFailureMessage(
            "Visible accessories/wings must alter the composite").IsFalse();
        AssertInt(PlayerAppearance.VisibleWingSlot(layered)).IsEqual(2);
        AssertInt(withAccessories!.GetWidth()).IsEqual(86);
        AssertInt(withAccessories.GetHeight()).IsEqual(65);

        // Hiding the functional accessory slot removes the shield layer; hiding wings shrinks canvas.
        layered.HiddenAccessories[0] = true;
        Image? hiddenShield = PlayerAppearance.BuildEquipmentFrame(layered);
        AssertBool(Same(withAccessories, hiddenShield)).OverrideFailureMessage(
            "HiddenAccessories[0] should hide the functional shield").IsFalse();
        layered.HiddenAccessories[0] = false;
        layered.HiddenAccessories[3] = true;
        Image? hiddenWings = PlayerAppearance.BuildEquipmentFrame(layered);
        AssertInt(hiddenWings!.GetWidth()).IsEqual(40);
        AssertInt(hiddenWings.GetHeight()).IsEqual(56);
        AssertInt(PlayerAppearance.VisibleWingSlot(layered)).IsEqual(-1);
        layered.HiddenAccessories[3] = false;

        // Vanity accessory visually replaces the functional accessory in the same slot.
        var vanityAccessory = new Equipment
        {
            HeadArmor = Stack("CobaltHelmet"),
            BodyArmor = Stack("CobaltBreastplate"),
            LegsArmor = Stack("CobaltLeggings"),
        };
        vanityAccessory.Accessories[0] = Stack("ObsidianShield");
        vanityAccessory.Accessories[1] = Stack("HermesBoots");
        vanityAccessory.Accessories[2] = Stack("StarVeil");
        vanityAccessory.Accessories[3] = Stack("AngelWings");
        vanityAccessory.VanityAccessories[0] = Stack("AnkhShield");
        Image? vanityAccFrame = PlayerAppearance.BuildEquipmentFrame(vanityAccessory);
        AssertBool(Same(withAccessories, vanityAccFrame)).OverrideFailureMessage(
            "Vanity accessory override should match the equivalent functional Ankh Shield composite").IsTrue();

        // Full vanity armor override replaces all three functional armor rows.
        var functional = new Equipment
        {
            HeadArmor = Stack("IronHelmet"),
            BodyArmor = Stack("IronChainmail"),
            LegsArmor = Stack("IronGreaves"),
        };
        functional.VanityArmor[0] = Stack("PlumbersHat");
        functional.VanityArmor[1] = Stack("RainCoat");
        functional.VanityArmor[2] = Stack("SantaPants");
        functional.Accessories[0] = Stack("CobaltShield");
        var vanityArmor = new Equipment
        {
            HeadArmor = Stack("PlumbersHat"),
            BodyArmor = Stack("RainCoat"),
            LegsArmor = Stack("SantaPants"),
        };
        vanityArmor.Accessories[0] = Stack("CobaltShield");
        AssertBool(Same(PlayerAppearance.BuildEquipmentFrame(functional),
            PlayerAppearance.BuildEquipmentFrame(vanityArmor))).OverrideFailureMessage(
            "Vanity head/body/legs should fully override functional armor visuals").IsTrue();

        // Walk frames animate the legs, head and wing sheet.
        AssertBool(Same(PlayerAppearance.BuildEquipmentFrame(layered, 0),
            PlayerAppearance.BuildEquipmentFrame(layered, 6))).OverrideFailureMessage(
            "Walk frame 6 should differ from idle frame 0").IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DyeShaderPassesRecolorArmorAccessoriesAndWings()
    {
        var outfit = new Equipment
        {
            HeadArmor = Stack("GoldHelmet"),
            BodyArmor = Stack("GoldChainmail"),
            LegsArmor = Stack("GoldGreaves"),
        };
        outfit.Accessories[0] = Stack("CobaltShield");
        outfit.Accessories[1] = Stack("HermesBoots");
        outfit.Accessories[2] = Stack("AngelWings");

        Image? plain = PlayerAppearance.BuildEquipmentFrame(outfit, 0);
        Image? red = PlayerAppearance.BuildEquipmentFrame(outfit, 0, null, null, "RedDye");
        Image? redFallback = PlayerAppearance.BuildEquipmentFrame(outfit, 0, null,
            Color.FromHtml("ff0000"), null);
        AssertObject(plain).IsNotNull();
        AssertObject(red).IsNotNull();
        AssertBool(Same(plain, red)).OverrideFailureMessage("RedDye must recolor the outfit").IsFalse();
        AssertBool(Same(red, redFallback)).OverrideFailureMessage(
            "Legacy Color dyeTint fallback should match RedDye visual").IsTrue();

        int WarmPixels(Image image)
        {
            int count = 0;
            for (int y = 0; y < image.GetHeight(); y++)
                for (int x = 0; x < image.GetWidth(); x++)
                {
                    var p = image.GetPixel(x, y);
                    if (p.A > 0.5f && p.R > 0.45f && p.R > p.G * 1.6f && p.R > p.B * 1.6f) count++;
                }
            return count;
        }
        AssertBool(WarmPixels(red!) > 30).OverrideFailureMessage(
            $"RedDye should leave visible red armor/accessory/wing pixels, got {WarmPixels(red!)}").IsTrue();
        AssertBool(WarmPixels(red) > WarmPixels(plain!)).IsTrue();

        Image? flame = PlayerAppearance.BuildEquipmentFrame(outfit, 0, null, null, "FlameDye");
        Image? prismatic = PlayerAppearance.BuildEquipmentFrame(outfit, 0, null, null, "HallowBossDye");
        Image? dev = PlayerAppearance.BuildEquipmentFrame(outfit, 0, null, null, "DevDye");
        AssertBool(Same(red, flame)).OverrideFailureMessage(
            "Gradient FlameDye should differ from flat RedDye").IsFalse();
        AssertBool(Same(flame, prismatic)).OverrideFailureMessage(
            "Prismatic dye should differ from FlameDye").IsFalse();
        AssertBool(Same(red, dev)).OverrideFailureMessage(
            "Developer dye should differ from RedDye").IsFalse();
        AssertBool(Same(prismatic, PlayerAppearance.BuildEquipmentFrame(outfit, 6, null, null, "HallowBossDye")))
            .OverrideFailureMessage("Animated dye/wings should change on walk frames").IsFalse();

        // Unaffected skin/hair stay palette-driven: dye never paints the default bare head skin red.
        var bare = new Equipment();
        Image? bareRed = PlayerAppearance.BuildEquipmentFrame(bare, 0, new CharacterStyle(SkinColor: Colors.Lime), null, "RedDye");
        Image? barePlain = PlayerAppearance.BuildEquipmentFrame(bare, 0, new CharacterStyle(SkinColor: Colors.Lime));
        AssertBool(Same(barePlain, bareRed)).OverrideFailureMessage(
            "Dye must not tint bare skin/hair when no wearable layers exist").IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AppearancePayloadRoundTripsVanityAccessoriesHiddenDyeAndLegacyLayout()
    {
        var equipment = new Equipment
        {
            HeadArmor = Stack("IronHelmet"),
            BodyArmor = Stack("IronChainmail"),
            LegsArmor = Stack("IronGreaves"),
        };
        equipment.VanityArmor[0] = Stack("PlumbersHat");
        equipment.VanityArmor[1] = Stack("RainCoat");
        equipment.VanityArmor[2] = Stack("SantaPants");
        equipment.Accessories[0] = Stack("ObsidianShield");
        equipment.Accessories[1] = Stack("HermesBoots");
        equipment.Accessories[4] = Stack("RedsWings");
        equipment.VanityAccessories[0] = Stack("AnkhShield");
        equipment.HiddenAccessories[1] = true;
        equipment.HiddenAccessories[4] = true;
        var style = new CharacterStyle(
            HairStyle: 42,
            HairColor: Color.FromHtml("112233"),
            EyeColor: Color.FromHtml("445566"),
            SkinColor: Color.FromHtml("778899"),
            ShirtColor: Color.FromHtml("aabbcc"),
            UndershirtColor: Color.FromHtml("ddeeff"),
            PantsColor: Color.FromHtml("102030"),
            ShoesColor: Color.FromHtml("405060"));

        string payload = PlayerAppearance.EncodeAppearance(equipment, style, "HallowBossDye");
        AssertString(payload).Contains("IronHelmet");
        AssertString(payload).Contains("AnkhShield");
        AssertString(payload).Contains("RedsWings");
        AssertString(payload).Contains("HallowBossDye");

        AssertBool(PlayerAppearance.TryDecodeAppearance(payload, out var decoded, out var decodedStyle,
            out string decodedDye)).IsTrue();
        AssertString(decoded.HeadArmor.ItemId).IsEqual("IronHelmet");
        AssertString(decoded.BodyArmor.ItemId).IsEqual("IronChainmail");
        AssertString(decoded.LegsArmor.ItemId).IsEqual("IronGreaves");
        AssertString(decoded.VanityArmor[0].ItemId).IsEqual("PlumbersHat");
        AssertString(decoded.VanityArmor[1].ItemId).IsEqual("RainCoat");
        AssertString(decoded.VanityArmor[2].ItemId).IsEqual("SantaPants");
        AssertString(decoded.Accessories[0].ItemId).IsEqual("ObsidianShield");
        AssertString(decoded.Accessories[1].ItemId).IsEqual("HermesBoots");
        AssertString(decoded.Accessories[4].ItemId).IsEqual("RedsWings");
        AssertString(decoded.VanityAccessories[0].ItemId).IsEqual("AnkhShield");
        AssertBool(decoded.HiddenAccessories[0]).IsFalse();
        AssertBool(decoded.HiddenAccessories[1]).IsTrue();
        AssertBool(decoded.HiddenAccessories[4]).IsTrue();
        AssertString(decodedDye).IsEqual("HallowBossDye");
        AssertInt(decodedStyle.HairStyle).IsEqual(42);
        AssertString(decodedStyle.HairColor!.Value.ToHtml(false)).IsEqual("112233");
        AssertString(decodedStyle.ShoesColor!.Value.ToHtml(false)).IsEqual("405060");
        AssertBool(Same(PlayerAppearance.BuildEquipmentFrame(equipment, 0, style, null, "HallowBossDye"),
            PlayerAppearance.BuildEquipmentFrame(decoded, 0, decodedStyle, null, decodedDye)))
            .OverrideFailureMessage("Decoded payload should render identical layers/dye").IsTrue();

        // Legacy 14-field payload (old clients/hosts) remains accepted.
        string legacy = "CopperHelmet|CopperChainmail|CopperGreaves|WoodHelmet|||7|8f4d29|2e5c9e|fac79e|5ca88f|806b57|3d5ca3|5c3824";
        AssertBool(PlayerAppearance.TryDecodeAppearance(legacy, out var oldEq, out var oldStyle,
            out string oldDye)).IsTrue();
        AssertString(oldEq.HeadArmor.ItemId).IsEqual("CopperHelmet");
        AssertString(oldEq.VanityArmor[0].ItemId).IsEqual("WoodHelmet");
        AssertInt(oldStyle.HairStyle).IsEqual(7);
        AssertString(oldDye).IsEqual("");
        AssertBool(PlayerAppearance.TryDecodeAppearance("IronHelmet|IronChainmail", out _, out _, out _)).IsFalse();
    }
}
