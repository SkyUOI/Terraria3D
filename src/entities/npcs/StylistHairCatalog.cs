using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Stylist hairstyle catalog and hair window pricing:
/// <c>HairstyleUnlocksHelper.RebuildList</c> (base list + Plantera/Martian/Moon Lord
/// unlocks) and <c>Main.DrawHairWindow</c> cost calculation (10 gold / 100000 copper
/// style change, 2 gold / 20000 copper color change, discount, shopping price
/// adjustment and rounding to nearest 10000 copper).
/// </summary>
public static class StylistHairCatalog
{
    public const int StyleChangeCostCopper = 100000;
    public const int ColorChangeCostCopper = 20000;
    public const int HairStyleCount = 228;

    public static List<int> BuildAvailableHairstyles(
        bool atStylist, bool atCharacterCreation, bool downedPlantera, bool downedMartians, bool downedMoonLord)
    {
        var list = new List<int>();
        if (!atStylist && !atCharacterCreation) return list;

        for (int i = 0; i < 51; i++) list.Add(i);
        list.AddRange([136, 137, 138, 139, 140, 141, 142, 143, 144, 147, 148, 149, 150, 151,
            154, 155, 157, 158, 161]);
        for (int j = 51; j < 123; j++) list.Add(j);
        list.AddRange([134, 135, 146, 152, 153, 156, 159, 165, 160]);
        for (int k = 166; k < 228; k++) list.Add(k);

        if (atStylist)
        {
            if (downedPlantera)
            {
                list.Add(162);
                list.Add(164);
                list.Add(163);
                list.Add(145);
            }

            if (downedMartians)
                list.AddRange([132, 131, 130, 129, 128, 127, 126, 125, 124, 123]);

            if (downedMartians && downedMoonLord)
                list.Add(133);
        }

        return list;
    }

    public static List<int> BuildAvailableHairstyles(Main? main, bool atStylist, bool atCharacterCreation) =>
        BuildAvailableHairstyles(
            atStylist,
            atCharacterCreation,
            main?.IsBossDefeated("Plantera") == true,
            main?.IsMartianMadnessDefeated() == true,
            main?.IsBossDefeated("MoonLord") == true);

    /// <summary>Exact vanilla DrawHairWindow copper cost for the current preview changes.</summary>
    public static int CalculatePrice(bool styleChanged, bool colorChanged, float priceAdjustment, bool discountAvailable = false)
    {
        int price = (styleChanged ? StyleChangeCostCopper : 0) + (colorChanged ? ColorChangeCostCopper : 0);
        if (discountAvailable) price = (int)(price * 0.8f);
        float adjustment = priceAdjustment <= 0f ? 1f : priceAdjustment;
        price = (int)(price * adjustment);
        price = (int)Math.Round(price / 10000f) * 10000;
        return Math.Max(0, price);
    }
}

/// <summary>
/// Exact port of vanilla <c>Main.hslToRgb</c> / <c>Main.rgbToHsl</c> / <c>hue2rgb</c>
/// (byte-quantized RGB matching the Stylist hair color bars and preview sprites).
/// </summary>
public static class StylistHairColors
{
    public static Color FromHsl(float hue, float saturation, float luminosity)
    {
        byte r;
        byte g;
        byte b;
        if (saturation == 0f)
        {
            byte v = (byte)Math.Round((double)luminosity * 255.0);
            r = g = b = v;
        }
        else
        {
            double h = hue;
            double q = luminosity < 0.5f
                ? luminosity * (1.0 + saturation)
                : luminosity + saturation - luminosity * saturation;
            double p = 2.0 * luminosity - q;
            r = (byte)Math.Round(Hue2Rgb(h + 1.0 / 3.0, p, q) * 255.0);
            g = (byte)Math.Round(Hue2Rgb(h, p, q) * 255.0);
            b = (byte)Math.Round(Hue2Rgb(h - 1.0 / 3.0, p, q) * 255.0);
        }
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    private static double Hue2Rgb(double c, double t1, double t2)
    {
        if (c < 0.0) c += 1.0;
        if (c > 1.0) c -= 1.0;
        if (6.0 * c < 1.0) return t1 + (t2 - t1) * 6.0 * c;
        if (2.0 * c < 1.0) return t2;
        if (3.0 * c < 2.0) return t1 + (t2 - t1) * (2.0 / 3.0 - c) * 6.0;
        return t1;
    }

    public static Vector3 ToHsl(Color color)
    {
        float r = (byte)Math.Round(color.R * 255f);
        float g = (byte)Math.Round(color.G * 255f);
        float b = (byte)Math.Round(color.B * 255f);
        r /= 255f;
        g /= 255f;
        b /= 255f;
        float max = Math.Max(r, Math.Max(g, b));
        float min = Math.Min(r, Math.Min(g, b));
        float h = 0f;
        float l = (max + min) / 2f;
        float s;
        if (max == min)
        {
            s = 0f;
        }
        else
        {
            float d = max - min;
            s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6f : 0f);
            if (max == g) h = (b - r) / d + 2f;
            if (max == b) h = (r - g) / d + 4f;
            h /= 6f;
        }
        return new Vector3(h, s, l);
    }
}
