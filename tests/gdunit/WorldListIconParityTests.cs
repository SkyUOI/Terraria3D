using System;
using System.IO;
using GdUnit4;
using Godot;
using Terraria3D.ui.start_game;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// UI-WORLD-LIST-VANILLA-SEED-ICON-PARITY:
/// Vanilla AWorldListItem/UIWorldListItem world-tree icons for base evil,
/// hardmode Hallow variants, Drunk/FTW/Remix secret seeds, mixed-seed overlay,
/// Moon Lord completion overlay and the 7x16 IconEverythingAnimated Zenith sheet.
/// </summary>
[TestSuite]
public partial class WorldListIconParityTests
{
    private static WldData World(string evil = "Corruption", bool drunk = false, bool ftw = false, bool remix = false) =>
        new(2026)
        {
            WorldName = "IconTest",
            WorldEvil = evil,
            DrunkWorld = drunk,
            GetGoodWorld = ftw,
            RemixWorld = remix,
        };

    [TestCase]
    public void SeedIconFrameNamesMatchVanillaOrderAndHardmodeVariants()
    {
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World(), false)))
            .IsEqual("UI/IconCorruption");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World("Crimson"), false)))
            .IsEqual("UI/IconCrimson");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World(), true)))
            .IsEqual("UI/IconHallowCorruption");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World("Crimson"), true)))
            .IsEqual("UI/IconHallowCrimson");

        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World("Crimson", drunk: true), false)))
            .IsEqual("UI/IconCorruptionCrimson");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World("Corruption", drunk: true), true)))
            .IsEqual("UI/IconHallowCorruptionCrimson");

        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World("Crimson", ftw: true), false)))
            .IsEqual("UI/IconCrimsonFTW");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World(ftw: true), true)))
            .IsEqual("UI/IconHallowCorruptionFTW");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World(remix: true), false)))
            .IsEqual("UI/IconCorruptionRemix");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(World("Crimson", remix: true), true)))
            .IsEqual("UI/IconHallowCrimsonRemix");

        var mixed = World("Crimson", drunk: true, ftw: true);
        AssertBool(WorldChoose.IsZenithWorld(mixed)).IsFalse();
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(mixed, false)))
            .IsEqual("UI/IconCorruptionCrimson,UI/IconCrimsonFTW");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(mixed, true)))
            .IsEqual("UI/IconHallowCorruptionCrimson,UI/IconHallowCrimsonFTW");

        var drunkRemix = World(drunk: true, remix: true);
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(drunkRemix, false)))
            .IsEqual("UI/IconCorruptionCrimson,UI/IconCorruptionRemix");

        var zenith = World("Crimson", ftw: true, remix: true);
        AssertBool(WorldChoose.IsZenithWorld(zenith)).IsTrue();
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(zenith, false)))
            .IsEqual("UI/IconEverythingAnimated");
        AssertString(string.Join(",", WorldChoose.WorldIconFrameNames(zenith, true)))
            .IsEqual("UI/IconEverythingAnimated");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWorldIconTexturesExistAtNativeSizes()
    {
        foreach (string name in new[]
                 {
                     "UI/IconCorruption", "UI/IconCrimson",
                     "UI/IconHallowCorruption", "UI/IconHallowCrimson",
                     "UI/IconCorruptionCrimson", "UI/IconHallowCorruptionCrimson",
                     "UI/IconCorruptionFTW", "UI/IconCrimsonFTW",
                     "UI/IconHallowCorruptionFTW", "UI/IconHallowCrimsonFTW",
                     "UI/IconCorruptionRemix", "UI/IconCrimsonRemix",
                     "UI/IconHallowCorruptionRemix", "UI/IconHallowCrimsonRemix",
                 })
        {
            var texture = LocalAssets.Image(name);
            AssertObject(texture).OverrideFailureMessage($"Missing {name}").IsNotNull();
            if (texture != null)
            {
                int expectedWidth = name is "UI/IconHallowCorruption" or "UI/IconHallowCrimson" ? 59 : 60;
                AssertInt(texture.GetWidth()).OverrideFailureMessage($"{name} width").IsEqual(expectedWidth);
                AssertInt(texture.GetHeight()).OverrideFailureMessage($"{name} height").IsEqual(58);
            }
        }
        AssertBool(LocalAssets.Image("UI/IconMixedSeed")!.GetSize() == new Vector2(22, 18)).IsTrue();
        AssertBool(LocalAssets.Image("UI/IconCompletion")!.GetSize() == new Vector2(64, 70)).IsTrue();
        AssertBool(LocalAssets.Image("UI/IconEverythingAnimated")!.GetSize() == new Vector2(434, 960)).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WorldListIconViewCyclesAnimationAndOverlays()
    {
        var cycling = new WorldListIconView();
        cycling.Configure(
            ["UI/IconCorruptionCrimson", "UI/IconCrimsonFTW"],
            animated: false,
            showMixedSeed: true,
            showCompletion: true);
        AssertBool(cycling.IsCyclingForTest()).IsTrue();
        AssertBool(cycling.IsAnimatedForTest()).IsFalse();
        AssertString(cycling.FrameResourcesForTest()).IsEqual("UI/IconCorruptionCrimson,UI/IconCrimsonFTW");
        AssertInt(cycling.CurrentFrameIndexForTest()).IsEqual(0);
        AssertBool(cycling.MixedSeedVisibleForTest()).IsTrue();
        AssertBool(cycling.CompletionVisibleForTest()).IsTrue();
        cycling.AdvanceForTest(0.80f);
        AssertInt(cycling.CurrentFrameIndexForTest()).IsEqual(1);
        cycling.AdvanceForTest(0.80f);
        AssertInt(cycling.CurrentFrameIndexForTest()).IsEqual(0);
        cycling.Free();

        var single = new WorldListIconView();
        single.Configure(["UI/IconCorruption"], animated: false, showMixedSeed: false, showCompletion: false);
        AssertBool(single.IsCyclingForTest()).IsFalse();
        AssertBool(single.MixedSeedVisibleForTest()).IsFalse();
        AssertBool(single.CompletionVisibleForTest()).IsFalse();
        single.Free();

        var zenith = new WorldListIconView();
        zenith.Configure(["UI/IconEverythingAnimated"], animated: true, showMixedSeed: false, showCompletion: false);
        AssertBool(zenith.IsAnimatedForTest()).IsTrue();
        AssertBool(zenith.IsCyclingForTest()).IsFalse();
        AssertInt(zenith.GlitchFrameForTest()).IsEqual(0);
        // The glitch sheet cycles through 16 rows; sample incrementally so a wrap back
        // to row 0 does not look like no progress.
        bool glitchAdvanced = false;
        for (int i = 0; i < 40 && !glitchAdvanced; i++)
        {
            zenith.AdvanceForTest(0.1f);
            glitchAdvanced = zenith.GlitchFrameForTest() != 0;
        }
        AssertBool(glitchAdvanced)
            .OverrideFailureMessage("Zenith glitch sheet did not advance").IsTrue();
        zenith.Free();
    }

    [TestCase]
    public void WorldListProgressReadsHardmodeAndMoonLordOnlyFromStateFile()
    {
        string name = "__WorldListIconTest_" + Guid.NewGuid().ToString("N");
        string dir = WorldFile.GetWorldDataPath(name);
        string statePath = WorldPersistence.GetStatePath(name);
        try
        {
            var missing = WorldFile.ReadWorldListProgress(name);
            AssertBool(missing.IsHardMode).IsFalse();
            AssertBool(missing.DefeatedMoonlord).IsFalse();

            Directory.CreateDirectory(dir);
            File.WriteAllText(statePath, """{"IsHardmode":true,"DefeatedBosses":["EyeOfCthulhu","MoonLord"]}""");
            var progress = WorldFile.ReadWorldListProgress(name);
            AssertBool(progress.IsHardMode).IsTrue();
            AssertBool(progress.DefeatedMoonlord).IsTrue();

            File.WriteAllText(statePath, """{"IsHardmode":false,"DefeatedBosses":["EyeOfCthulhu"]}""");
            progress = WorldFile.ReadWorldListProgress(name);
            AssertBool(progress.IsHardMode).IsFalse();
            AssertBool(progress.DefeatedMoonlord).IsFalse();

            File.WriteAllText(statePath, """{"IsHardmode":true,"DefeatedBosses":["moonlord"]}""");
            progress = WorldFile.ReadWorldListProgress(name);
            AssertBool(progress.IsHardMode).IsTrue();
            AssertBool(progress.DefeatedMoonlord).IsFalse();

            File.WriteAllText(statePath, "{not json");
            progress = WorldFile.ReadWorldListProgress(name);
            AssertBool(progress.IsHardMode).IsFalse();
            AssertBool(progress.DefeatedMoonlord).IsFalse();
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
