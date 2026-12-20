using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-STYLIST-HAIR-WINDOW-BATCH.</summary>
[TestSuite]
public partial class StylistHairTests
{
    [TestCase]
    public void VanillaHairstyleUnlockListAndPurchasePricing()
    {
        var expectedBase = Enumerable.Range(0, 51)
            .Concat(new[]
            {
                136, 137, 138, 139, 140, 141, 142, 143, 144, 147, 148, 149, 150, 151,
                154, 155, 157, 158, 161,
            })
            .Concat(Enumerable.Range(51, 72))
            .Concat(new[] { 134, 135, 146, 152, 153, 156, 159, 165, 160 })
            .Concat(Enumerable.Range(166, 62))
            .ToList();
        AssertInt(expectedBase.Count).IsEqual(213);
        AssertInt(StylistHairCatalog.HairStyleCount).IsEqual(228);

        var baseList = StylistHairCatalog.BuildAvailableHairstyles(false, false, false, false, false);
        AssertInt(baseList.Count).IsEqual(0);
        AssertInt(StylistHairCatalog.BuildAvailableHairstyles(true, false, false, false, false).Count).IsEqual(213);
        AssertBool(StylistHairCatalog.BuildAvailableHairstyles(true, false, false, false, false).SequenceEqual(expectedBase)).IsTrue();
        // Character creation ignores boss unlocks in vanilla HairstyleUnlocksHelper.
        AssertBool(StylistHairCatalog.BuildAvailableHairstyles(false, true, true, true, true).SequenceEqual(expectedBase)).IsTrue();

        var plantera = StylistHairCatalog.BuildAvailableHairstyles(true, false, true, false, false);
        AssertBool(plantera.SequenceEqual(expectedBase.Concat(new[] { 162, 164, 163, 145 }))).IsTrue();
        AssertInt(plantera.Count).IsEqual(217);

        var martians = StylistHairCatalog.BuildAvailableHairstyles(true, false, false, true, false);
        AssertBool(martians.SequenceEqual(expectedBase.Concat(new[]
        {
            132, 131, 130, 129, 128, 127, 126, 125, 124, 123,
        }))).IsTrue();
        AssertInt(martians.Count).IsEqual(223);

        var martiansAndMoon = StylistHairCatalog.BuildAvailableHairstyles(true, false, false, true, true);
        AssertBool(martiansAndMoon.SequenceEqual(expectedBase.Concat(new[]
        {
            132, 131, 130, 129, 128, 127, 126, 125, 124, 123, 133,
        }))).IsTrue();
        AssertInt(martiansAndMoon.Count).IsEqual(224);

        var full = StylistHairCatalog.BuildAvailableHairstyles(true, false, true, true, true);
        AssertInt(full.Count).IsEqual(228);
        AssertInt(full.Distinct().Count()).IsEqual(228);
        AssertBool(full.SequenceEqual(expectedBase.Concat(new[]
        {
            162, 164, 163, 145, 132, 131, 130, 129, 128, 127, 126, 125, 124, 123, 133,
        }))).IsTrue();
        AssertBool(new HashSet<int>(full).SetEquals(Enumerable.Range(0, 228))).IsTrue();

        // Vanilla DrawHairWindow cost: 100000 style, 20000 color, discount *0.8, price adjustment, round 10000.
        AssertInt(StylistHairCatalog.CalculatePrice(false, false, 1f)).IsEqual(0);
        AssertInt(StylistHairCatalog.CalculatePrice(true, false, 1f)).IsEqual(100000);
        AssertInt(StylistHairCatalog.CalculatePrice(false, true, 1f)).IsEqual(20000);
        AssertInt(StylistHairCatalog.CalculatePrice(true, true, 1f)).IsEqual(120000);
        AssertInt(StylistHairCatalog.CalculatePrice(true, false, 1.5f)).IsEqual(150000);
        AssertInt(StylistHairCatalog.CalculatePrice(false, true, 1.5f)).IsEqual(30000);
        AssertInt(StylistHairCatalog.CalculatePrice(true, true, 1.5f)).IsEqual(180000);
        AssertInt(StylistHairCatalog.CalculatePrice(true, true, 1.5f, true)).IsEqual(140000);
        AssertInt(StylistHairCatalog.CalculatePrice(true, false, 1.06f)).IsEqual(110000);
        AssertInt(StylistHairCatalog.CalculatePrice(false, true, 1.06f)).IsEqual(20000);
        AssertInt(StylistHairCatalog.CalculatePrice(false, false, 1.5f)).IsEqual(0);

        // Exact vanilla hslToRgb/rgbToHsl byte conversion for the Stylist color bars.
        Vector3 redHsl = StylistHairColors.ToHsl(new Color(1f, 0f, 0f));
        AssertBool(Math.Abs(redHsl.X) < 0.0001f && Math.Abs(redHsl.Y - 1f) < 0.0001f && Math.Abs(redHsl.Z - 0.5f) < 0.0001f).IsTrue();
        Color defaultHair = Color.FromHtml("8f4d29");
        Vector3 hairHsl = StylistHairColors.ToHsl(defaultHair);
        Color roundTrip = StylistHairColors.FromHsl(hairHsl.X, hairHsl.Y, hairHsl.Z);
        AssertInt((int)Math.Round(roundTrip.R * 255f)).IsEqual(0x8f);
        AssertInt((int)Math.Round(roundTrip.G * 255f)).IsEqual(0x4d);
        AssertInt((int)Math.Round(roundTrip.B * 255f)).IsEqual(0x29);
        Color gray = StylistHairColors.FromHsl(0.3f, 0f, 0.5f);
        AssertInt((int)Math.Round(gray.R * 255f)).IsEqual(128);
    }

    [TestCase]
    public void AllVanillaHairstyleSpritesAndStylistWindowTexturesExist()
    {
        for (int i = 1; i <= StylistHairCatalog.HairStyleCount; i++)
        {
            string path = $"res://resources/images/Player_Hair_{i}.png";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"missing hairstyle sprite: {path}").IsTrue();
        }
        foreach (string name in new[] { "HairStyleBack", "Hue", "ColorBar", "ColorBlip", "ColorSlider" })
        {
            string path = $"res://resources/images/{name}.png";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"missing Stylist texture: {path}").IsTrue();
        }

        var styleZero = PlayerAppearance.BuildCompositeFrame0(null, null, null,
            new CharacterStyle(HairStyle: 1, HairColor: Colors.Red));
        var styleMax = PlayerAppearance.BuildCompositeFrame0(null, null, null,
            new CharacterStyle(HairStyle: 228, HairColor: Colors.Red));
        AssertBool(styleZero != null).IsTrue();
        AssertBool(styleMax != null).IsTrue();
        if (styleZero != null) AssertInt(styleZero.GetWidth()).IsEqual(40);
        if (styleMax != null) AssertInt(styleMax.GetHeight()).IsEqual(56);
    }
}
