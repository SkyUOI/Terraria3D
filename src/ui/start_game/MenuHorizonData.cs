using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Exact vanilla 1.4.8.5 horizon math shared by NextHorizonRenderer, SunGradients,
/// HorizonHelper and BackgroundGradientDrawer ports.
/// </summary>
public static class MenuHorizonData
{
    public static Color C(int r, int g, int b, int a = 255) =>
        new(r / 255f, g / 255f, b / 255f, a / 255f);

    private static readonly Color[] SunriseAluminum = {
        C(42, 85, 135), C(51, 86, 137), C(63, 86, 140), C(76, 86, 143), C(91, 86, 146),
        C(107, 87, 150), C(123, 90, 153), C(138, 95, 155), C(152, 102, 157), C(168, 114, 157),
        C(185, 131, 157), C(202, 150, 157), C(219, 170, 157), C(233, 188, 157), C(246, 204, 157),
    };
    private static readonly Color[] SunriseBlue = {
        C(17, 35, 67), C(21, 43, 76), C(24, 55, 86), C(30, 69, 99), C(36, 87, 114),
        C(43, 107, 127), C(55, 126, 140), C(68, 144, 149), C(84, 157, 155), C(116, 175, 156),
        C(154, 190, 155), C(189, 204, 156), C(218, 215, 155), C(241, 225, 154), C(255, 230, 153),
    };
    private static readonly Color[] SunriseViolet = {
        C(37, 42, 58), C(43, 46, 65), C(50, 51, 77), C(58, 56, 90), C(68, 64, 104),
        C(81, 73, 119), C(93, 82, 131), C(106, 92, 142), C(121, 104, 151), C(145, 124, 152),
        C(175, 149, 157), C(201, 170, 157), C(225, 191, 158), C(243, 207, 156), C(249, 212, 156),
    };
    private static readonly Color[] SunriseYellow = {
        C(15, 18, 28), C(16, 20, 32), C(20, 26, 43), C(25, 36, 58), C(33, 46, 76),
        C(42, 60, 91), C(53, 74, 97), C(69, 92, 102), C(90, 116, 104), C(118, 141, 106),
        C(148, 164, 110), C(172, 181, 115), C(195, 198, 128), C(218, 213, 142), C(233, 225, 158),
    };
    private static readonly Color[] SunsetBlue = {
        C(67, 80, 117), C(82, 84, 120), C(98, 89, 124), C(114, 92, 125), C(129, 95, 125),
        C(144, 98, 125), C(158, 100, 126), C(171, 103, 125), C(182, 104, 121), C(192, 106, 115),
        C(200, 109, 107), C(207, 111, 96), C(213, 112, 84), C(218, 112, 70), C(222, 111, 56),
    };
    private static readonly Color[] SunsetDark = {
        C(16, 15, 33), C(17, 15, 33), C(20, 16, 34), C(24, 18, 35), C(27, 19, 36),
        C(34, 21, 38), C(39, 22, 41), C(47, 23, 45), C(51, 25, 47), C(56, 27, 49),
        C(60, 29, 50), C(65, 32, 53), C(70, 33, 56), C(76, 36, 58), C(80, 39, 60),
    };
    private static readonly Color[] SunsetPink = {
        C(72, 48, 93), C(86, 54, 102), C(101, 61, 112), C(117, 68, 122), C(133, 74, 130),
        C(148, 81, 138), C(162, 87, 143), C(173, 93, 145), C(186, 99, 142), C(199, 105, 133),
        C(210, 111, 119), C(219, 115, 103), C(227, 119, 87), C(234, 123, 73), C(240, 125, 63),
    };
    private static readonly Color[] SunsetRed = {
        C(27, 24, 39), C(28, 24, 39), C(32, 25, 40), C(38, 27, 40), C(43, 28, 41),
        C(50, 29, 43), C(57, 30, 44), C(64, 32, 45), C(71, 34, 46), C(79, 36, 47),
        C(85, 37, 48), C(93, 39, 50), C(100, 41, 50), C(109, 43, 52), C(118, 45, 53),
    };

    public static readonly Color[][] Sunrises = { SunriseBlue, SunriseViolet, SunriseYellow, SunriseAluminum };
    public static readonly Color[][] Sunsets = { SunsetBlue, SunsetDark, SunsetPink, SunsetRed };

    private static readonly Color[] MoonColors = {
        C(230, 235, 255), C(250, 235, 160), C(230, 255, 230), C(160, 240, 255), C(180, 255, 255),
        C(230, 255, 230), C(255, 180, 255), C(255, 200, 180), C(225, 180, 255),
    };

    /// <summary>Utils.GetLerpValue(from, to, t, clamped).</summary>
    public static float GetLerpValue(float from, float to, float t, bool clamped = false)
    {
        if (clamped)
        {
            if (from < to)
            {
                if (t < from) return 0f;
                if (t > to) return 1f;
            }
            else
            {
                if (t < to) return 1f;
                if (t > from) return 0f;
            }
        }
        return (t - from) / (to - from);
    }

    /// <summary>Utils.Remap(value, fromMin, fromMax, toMin, toMax, clamped=true).</summary>
    public static float Remap(float value, float fromMin, float fromMax, float toMin, float toMax, bool clamped = true) =>
        Mathf.Lerp(toMin, toMax, GetLerpValue(fromMin, fromMax, value, clamped));

    /// <summary>NextHorizonRenderer.GetCelestialEffectPower.</summary>
    public static float GetCelestialEffectPower(bool dayTime, double time)
    {
        const float num = 1800f;
        if (dayTime)
        {
            return Remap((float)time, 0f, num * 2f, 0f, 1f) *
                   Remap((float)time, 54000f - num, 54000f, 1f, 0f);
        }
        return Remap((float)time, 0f, num * 2f, 0f, 1f) *
               Remap((float)time, 32400f - num, 32400f, 1f, 0f);
    }

    /// <summary>NextHorizonRenderer.GetVisibilities.</summary>
    public static void GetVisibilities(bool dayTime, double time,
        out float sunsetVisibility, out float sunriseVisibility, out float celestialVisibility,
        float atmo = 1f, float cloudAlpha = 0f, float smoothedMushroomInfluence = 0f, bool eclipse = false)
    {
        sunsetVisibility = 1f;
        sunriseVisibility = 1f;
        celestialVisibility = GetCelestialEffectPower(dayTime, time);
        float num = 1f;
        num *= atmo;
        float num2 = 1f - cloudAlpha;
        num *= num2 * num2;
        num *= 1f - smoothedMushroomInfluence;
        sunriseVisibility *= num;
        sunsetVisibility *= num;
        const double dayLength = 54000.0;
        if (dayTime)
        {
            const float num4 = 3600f;
            const int num5 = 2700;
            const float num6 = 10800f;
            const float num7 = -10800f;
            const float num8 = -3600f;
            sunriseVisibility *= Remap((float)time, 0f, num5, 0f, 1f) *
                                Remap((float)time, num4, num6, 1f, 0f);
            float num9 = Remap((float)time, (float)dayLength + num7, (float)dayLength + num8, 0f, 1f);
            float num10 = Remap((float)time, (float)dayLength + num8, (float)dayLength, 1f, 0f);
            sunsetVisibility *= num9 * num10 * num10;
            if (eclipse)
            {
                sunsetVisibility = 0f;
                sunriseVisibility = 0f;
            }
        }
        else
        {
            sunriseVisibility = 0f;
            sunsetVisibility = 0f;
        }
    }

    /// <summary>Main.HorizonPhase => Main.moonPhase adjusted before 27000 daytime.</summary>
    public static int HorizonPhase(bool dayTime, double time, int moonPhase)
    {
        int num = moonPhase;
        if (dayTime && time < 27000.0)
            num--;
        if (num < 0) num += 8;
        return num;
    }

    public static Color[] SunriseGradient(int phase) => Sunrises[phase % Sunrises.Length];
    public static Color[] SunsetGradient(int phase) => Sunsets[phase % Sunsets.Length];

    private static Color BlendColor(Color color, Color colorToChoose, float opacity)
    {
        if (opacity <= 0f) return color;
        Color target = new(
            Mathf.Max(color.R, colorToChoose.R),
            Mathf.Max(color.G, colorToChoose.G),
            Mathf.Max(color.B, colorToChoose.B),
            Mathf.Max(color.A, colorToChoose.A));
        return color.Lerp(target, opacity);
    }

    private static Color BlendGradient(Color color, Color[] gradient, float opacity) =>
        BlendColor(color, gradient[gradient.Length / 2], opacity);

    /// <summary>NextHorizonRenderer.ModifyHorizonLight used by Main.SetBackColor.</summary>
    public static Color ModifyHorizonLight(Color color, bool dayTime, double time, int moonPhase,
        float atmo = 1f, float cloudAlpha = 0f)
    {
        GetVisibilities(dayTime, time, out float sunsetVisibility, out float sunriseVisibility,
            out _, atmo, cloudAlpha);
        int idx = HorizonPhase(dayTime, time, moonPhase);
        Color[] sunriseGradient = SunriseGradient(idx);
        Color[] sunsetGradient = SunsetGradient(idx);
        Color outColor = BlendGradient(color, sunsetGradient, sunsetVisibility);
        outColor = BlendGradient(outColor, sunriseGradient, sunriseVisibility);
        return outColor;
    }

    /// <summary>NextHorizonRenderer.BlendColorAlongGradientBasedOnHeight helper.</summary>
    public static Color BlendAlongGradient(Color color, float visibility, float normalizedHeight,
        Color[] gradient, float opacity)
    {
        if (visibility <= 0f) return color;
        float num = Mathf.Clamp(normalizedHeight * gradient.Length, 0f, gradient.Length - 1);
        float num2 = num % 1f;
        int num3 = (int)MathF.Floor(num);
        if (num2 == 0f || num3 == gradient.Length - 1)
            return BlendColor(color, gradient[num3] * opacity, visibility);
        Color colorToChoose = gradient[num3].Lerp(gradient[num3 + 1], num2) * opacity;
        return BlendColor(color, colorToChoose, visibility);
    }

    /// <summary>HorizonHelper.GetCelestialBodyColors (Also used by HorizonClouds).</summary>
    public static void GetCelestialBodyColors(int moonPhase, int moonType, out Color sunColor, out Color moonColor)
    {
        sunColor = C(255, 246, 204);
        int clampedType = Math.Clamp(moonType, 0, MoonColors.Length - 1);
        float strength = Remap(MathF.Abs(4 - moonPhase), 0f, 4f, 0f, 1f);
        moonColor = MoonColors[clampedType] * strength;
    }
}
