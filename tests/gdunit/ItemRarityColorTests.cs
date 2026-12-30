using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;
using static Terraria3D.items.ItemRarity;

namespace Terraria3D.Tests;

/// <summary>
/// UI-ITEM-TOOLTIP-RARITY-NAME-COLOR-PARITY: verifies vanilla 1.4.5.8 Item.rare /
/// MouseText_DrawItemTooltip_GetItemNameColor colors and the generated rarity table.
/// </summary>
[TestSuite]
public partial class ItemRarityColorTests
{
    private static void AssertColor(Color actual, Color expected, string label)
    {
        AssertBool(actual.IsEqualApprox(expected))
            .OverrideFailureMessage($"{label}: {actual} != {expected}")
            .IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ItemRarityTableAndNameColorsMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);

        var missing = new List<string>();
        foreach (string id in items.Keys)
            if (id != "PlanterasBulb" && ItemIcons.NumericId(id) <= 0)
                missing.Add(id);
        AssertInt(missing.Count)
            .OverrideFailureMessage($"Item IDs without numeric ItemID mapping: {string.Join(",", missing)}")
            .IsEqual(0);
        // 6,195 vanilla ItemIDs - 28 deprecated - 6 internal-only + PlanterasBulb = 6,162.
        AssertInt(items.Count).OverrideFailureMessage("Expected 6162 registered items (34 deprecated/internal IDs stay absent)").IsEqual(6162);

        // Known vanilla Item.rare values from Item.cs SetDefaults1..5 / SetFoodDefaults.
        AssertInt(Get("DirtBlock")).IsEqual(0);
        AssertInt(Get("Torch")).IsEqual(0);
        AssertInt(Get("OldShoe")).IsEqual(-1);
        AssertInt(Get("MagicMirror")).IsEqual(1);
        AssertInt(Get("LifeCrystal")).IsEqual(2);
        AssertInt(Get("FlowerofFire")).IsEqual(3);
        AssertInt(Get("Pwnhammer")).IsEqual(4);
        AssertInt(Get("Excalibur")).IsEqual(5);
        AssertInt(Get("UnholyTrident")).IsEqual(6);
        AssertInt(Get("TerraBlade")).IsEqual(8);
        AssertInt(Get("SDMG")).IsEqual(10);
        AssertInt(Get("Batfish")).IsEqual(-11);
        AssertInt(Get("PirateShipMountItem")).IsEqual(-13);
        AssertInt(Get("ApplePieSlice")).IsEqual(0);
        AssertInt(Get("EoCShield")).IsEqual(1);
        AssertInt(GetTooltipRarity("EoCShield")).OverrideFailureMessage(
            "hoverItem.expert override must force rare -12").IsEqual(-12);
        AssertInt(GetTooltipRarity("Excalibur")).IsEqual(5);

        // Exact MouseText_DrawItemTooltip_GetItemNameColor palette.
        AssertColor(GetNameColor(0, 0), Colors.White, "rare 0");
        AssertColor(GetNameColor(-1, 0), new Color(130 / 255f, 130 / 255f, 130 / 255f), "rare -1");
        AssertColor(GetNameColor(1, 0), new Color(150 / 255f, 150 / 255f, 255 / 255f), "rare 1");
        AssertColor(GetNameColor(2, 0), new Color(150 / 255f, 255 / 255f, 150 / 255f), "rare 2");
        AssertColor(GetNameColor(3, 0), new Color(255 / 255f, 200 / 255f, 150 / 255f), "rare 3");
        AssertColor(GetNameColor(4, 0), new Color(255 / 255f, 150 / 255f, 150 / 255f), "rare 4");
        AssertColor(GetNameColor(5, 0), new Color(255 / 255f, 150 / 255f, 255 / 255f), "rare 5");
        AssertColor(GetNameColor(6, 0), new Color(210 / 255f, 160 / 255f, 255 / 255f), "rare 6");
        AssertColor(GetNameColor(7, 0), new Color(150 / 255f, 255 / 255f, 10 / 255f), "rare 7");
        AssertColor(GetNameColor(8, 0), new Color(255 / 255f, 255 / 255f, 10 / 255f), "rare 8");
        AssertColor(GetNameColor(9, 0), new Color(5 / 255f, 200 / 255f, 255 / 255f), "rare 9");
        AssertColor(GetNameColor(10, 0), new Color(255 / 255f, 40 / 255f, 100 / 255f), "rare 10");
        AssertColor(GetNameColor(11, 0), new Color(180 / 255f, 40 / 255f, 255 / 255f), "rare 11");
        AssertColor(GetNameColor(15, 0), new Color(180 / 255f, 40 / 255f, 255 / 255f), "rare >=11");
        AssertColor(GetNameColor(-11, 0), new Color(255 / 255f, 175 / 255f, 0), "rare -11");

        // Master (-13) pulses 0.05 per 60 Hz tick; expert (-12) uses the Disco RGB cycle.
        AssertFloat((float)MasterPulse(0)).IsEqualApprox(1f, 0.0001f);
        AssertFloat((float)MasterPulse(2.0 / 60.0)).IsEqualApprox(0.95f, 0.0001f);
        AssertFloat((float)MasterPulse(2.5 / 60.0)).IsEqualApprox(0.95f, 0.0001f);
        AssertColor(GetNameColor(-13, 0), new Color(1f, 200 / 255f, 0f), "master tick 0");
        AssertColor(GetNameColor(-13, 2.0 / 60.0), new Color(1f, 190 / 255f, 0f), "master tick 2");
        AssertColor(DiscoColor(0), new Color(1f, 0f, 0f), "disco tick 0");
        AssertColor(DiscoColor(1.5 / 60.0), new Color(1f, 7 / 255f, 0f), "disco tick 1");
        AssertColor(DiscoColor(2.5 / 60.0), new Color(1f, 14 / 255f, 0f), "disco tick 2");
        AssertColor(GetNameColor("EoCShield", 1.5 / 60.0),
            new Color(1f, 7 / 255f, 0f), "expert item name color");
    }
}
