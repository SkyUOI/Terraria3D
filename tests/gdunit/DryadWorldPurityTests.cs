using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-DRYAD-WORLD-PURITY-STATUS-BATCH.</summary>
[TestSuite]
public partial class DryadWorldPurityTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaDryadWorldStatusBranchesDescriptionsRoundingAndMapping()
    {
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            TranslationServer.SetLocale("en-US");

            // Project block mapping for vanilla alignment collections and base solid tiles.
            AssertBool(DryadWorldPuritySystem.IsHallowBlock("HallowedGrass")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsHallowBlock("Pearlstone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsHallowBlock("Pearlsand")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsHallowBlock("HallowSandstone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCorruptBlock("CorruptGrass")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCorruptBlock("Ebonstone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCorruptBlock("EbonsandBlock")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCorruptBlock("CorruptSandstone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCrimsonBlock("CrimsonGrass")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCrimsonBlock("Crimstone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCrimsonBlock("CrimsandBlock")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCrimsonBlock("CrimsonSandstone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsCrimsonBlock("FleshBlock"))
                .OverrideFailureMessage("Vanilla CrimsonCountCollection excludes TileID 195 FleshBlock").IsFalse();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Grass")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Stone")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Sand")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Ice")).IsTrue();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Dirt")).IsFalse();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Mud")).IsFalse();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Snow")).IsFalse();
            AssertBool(DryadWorldPuritySystem.IsBaseSolidBlock("Sandstone")).IsFalse();

            // WorldGen.CountTiles rounding + minimum 1% promotion.
            var tiny = DryadWorldPuritySystem.FromCounts(1, 1, 1, 1000);
            AssertInt(tiny.HallowPercent).IsEqual(1);
            AssertInt(tiny.CorruptPercent).IsEqual(1);
            AssertInt(tiny.CrimsonPercent).IsEqual(1);
            var exact = DryadWorldPuritySystem.FromCounts(100, 50, 0, 200);
            AssertInt(exact.HallowPercent).IsEqual(50);
            AssertInt(exact.CorruptPercent).IsEqual(25);
            AssertInt(exact.CrimsonPercent).IsEqual(0);
            var empty = DryadWorldPuritySystem.FromCounts(0, 0, 0, 0);
            AssertInt(empty.HallowPercent).IsEqual(0);
            AssertInt(empty.CorruptPercent).IsEqual(0);
            AssertInt(empty.CrimsonPercent).IsEqual(0);

            // Vanilla Lang.GetDryadWorldStatusDialog branch order and exact text.
            string balanced = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 10, 12, 0, out bool pure);
            AssertBool(pure).IsFalse();
            AssertString(balanced).IsEqual(
                "Test is 10% hallow and 12% corrupt. The world is in balance.");

            string all = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 2, 3, 4, out pure);
            AssertString(all).IsEqual(
                "Test is 2% hallow, 3% corrupt, and 4% crimson. You have a lot of work to do.");
            AssertBool(pure).IsFalse();

            string hallowCrimson = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 10, 0, 12, out pure);
            AssertString(hallowCrimson).IsEqual(
                "Test is 10% hallow and 12% crimson. The world is in balance.");

            string corruptCrimson = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 0, 3, 2, out pure);
            AssertString(corruptCrimson).IsEqual(
                "Test is 3% corrupt and 2% crimson. You are so close!");

            string corruptOnly = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 0, 5, 0, out pure);
            AssertString(corruptOnly).IsEqual("Test is 5% corrupt. You are so close!");

            string crimsonOnly = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 0, 0, 5, out pure);
            AssertString(crimsonOnly).IsEqual("Test is 5% crimson. You are so close!");

            string hallowOnly = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 30, 0, 0, out pure);
            AssertString(hallowOnly).IsEqual(
                "Test is 30% hallow. We are living in a fairy tale.");

            string grim = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 5, 20, 10, out pure);
            AssertString(grim).IsEqual(
                "Test is 5% hallow, 20% corrupt, and 10% crimson. Things are grim indeed...");

            string close = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 0, 3, 2, out pure);
            AssertString(close).IsEqual(
                "Test is 3% corrupt and 2% crimson. You are so close!");

            string pureText = DryadWorldPuritySystem.GetWorldStatusDialog("Test", 0, 0, 0, out pure);
            AssertBool(pure).IsTrue();
            AssertString(pureText).IsEqual(
                "Test is completely pure. You have done an amazing job!");

            // Baked localization keys exist in both preloaded locales (vanilla keys reused).
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (string key in new[]
                {
                    "Legacy.LegacyInterface.49",
                    "Town.DryadSpecialText.WorldStatusAll",
                    "Town.DryadSpecialText.WorldStatusHallowCorrupt",
                    "Town.DryadSpecialText.WorldStatusHallowCrimson",
                    "Town.DryadSpecialText.WorldStatusCorruptCrimson",
                    "Town.DryadSpecialText.WorldStatusCorrupt",
                    "Town.DryadSpecialText.WorldStatusCrimson",
                    "Town.DryadSpecialText.WorldStatusHallow",
                    "Town.DryadSpecialText.WorldStatusPure",
                    "Town.DryadSpecialText.WorldDescriptionBalanced",
                    "Town.DryadSpecialText.WorldDescriptionFairyTale",
                    "Town.DryadSpecialText.WorldDescriptionGrim",
                    "Town.DryadSpecialText.WorldDescriptionWork",
                    "Town.DryadSpecialText.WorldDescriptionClose",
                })
                {
                    string translated = TranslationServer.Translate(key).ToString();
                    AssertBool(translated != key && translated.Length > 0)
                        .OverrideFailureMessage($"missing Dryad world status localization ({locale}): {key}").IsTrue();
                }
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
    }
}
