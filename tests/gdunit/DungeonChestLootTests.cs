using System;
using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// CHEST-DUNGEON-EIGHT-STYLE-ROTATION:
/// Vanilla WorldGen.GetDungeonLootAndChestStyle cycles GenVars.dungeonLootStyle 0..7:
/// Muramasa, Cobalt Shield, Aqua Scepter (Remix BubbleGun), Blue Moon, Magic Missile,
/// Valor, Golden Key, Handgun. The compressed dungeon provides 8 regular chest slots
/// matching that sequence without pooled random primaries.
/// </summary>
[TestSuite]
public partial class DungeonChestLootTests
{
    [TestCase]
    public void DungeonStyleCycleCoversAllEightVanillaPrimaries()
    {
        string[] expected =
        [
            "Muramasa", "CobaltShield", "AquaScepter", "BlueMoon",
            "MagicMissile", "Valor", "GoldenKey", "Handgun",
        ];
        for (int style = 0; style < expected.Length; style++)
        {
            AssertString(Main.DungeonChestPrimaryForStyle(style))
                .OverrideFailureMessage($"dungeon style {style} primary")
                .IsEqual(expected[style]);
        }
        AssertString(Main.DungeonChestPrimaryForStyle(-1)).IsEqual(string.Empty);
        AssertString(Main.DungeonChestPrimaryForStyle(8)).IsEqual(string.Empty);
        AssertString(DungeonRegularChestRules.PrimaryItemForStyle(2, remix: false)).IsEqual("AquaScepter");
        AssertString(DungeonRegularChestRules.PrimaryItemForStyle(2, remix: true))
            .OverrideFailureMessage("Remix dungeon style 2 must roll BubbleGun (ItemID 2623)")
            .IsEqual("BubbleGun");
        AssertInt(DungeonRegularChestRules.Sites.Length)
            .OverrideFailureMessage("Need eight distinct dungeon regular chest slots")
            .IsEqual(DungeonRegularChestRules.StyleCount);
        for (int style = 0; style < DungeonRegularChestRules.StyleCount; style++)
        {
            var matches = Array.FindAll(DungeonRegularChestRules.Sites, s => s.Style == style);
            AssertInt(matches.Length).OverrideFailureMessage($"one site per style {style}").IsEqual(1);
            AssertBool(matches[0].UnlockedKeyChest).OverrideFailureMessage($"style {style} locked state")
                .IsEqual(style == 6);
        }
    }
}
