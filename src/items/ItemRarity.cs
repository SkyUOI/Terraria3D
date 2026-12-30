using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.5.8 item name rarity colors from
/// Main.MouseText_DrawItemTooltip_GetItemNameColor(int rare, byte diff).
/// The first tooltip line uses these colors; other tooltip lines stay white.
/// Dynamic rare -13 (Master) pulses with Main.masterColor and rare -12 (expert
/// override) cycles like Main.DoUpdate_AnimateDiscoRGB.
/// </summary>
public static class ItemRarity
{
    public static int Get(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        if (DataPackLoader.ActiveContent.ItemRarities.TryGetValue(itemId, out int customRare))
            return customRare;
        return VanillaItemRarity.GetRarityById(ItemIcons.NumericId(itemId));
    }

    public static int GetTooltipRarity(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        if (DataPackLoader.ActiveContent.ItemExpertFlags.TryGetValue(itemId, out bool customExpert))
            return customExpert ? -12 : Get(itemId);
        int id = ItemIcons.NumericId(itemId);
        // Main.MouseText_DrawItemTooltip: if (hoverItem.expert) rare = -12;
        if (VanillaItemRarity.IsExpertId(id)) return -12;
        return Get(itemId);
    }

    public static Color GetNameColor(int rare, double timeSeconds)
    {
        // Exact RGB values from MouseText_DrawItemTooltip_GetItemNameColor.
        return rare switch
        {
            -13 => new Color(1f, (float)MasterPulse(timeSeconds) * 200f / 255f, 0f),
            -12 => DiscoColor(timeSeconds),
            -11 => new Color(255f / 255f, 175f / 255f, 0f),
            -1 => new Color(130f / 255f, 130f / 255f, 130f / 255f),
            1 => new Color(150f / 255f, 150f / 255f, 255f / 255f),
            2 => new Color(150f / 255f, 255f / 255f, 150f / 255f),
            3 => new Color(255f / 255f, 200f / 255f, 150f / 255f),
            4 => new Color(255f / 255f, 150f / 255f, 150f / 255f),
            5 => new Color(255f / 255f, 150f / 255f, 255f / 255f),
            6 => new Color(210f / 255f, 160f / 255f, 255f / 255f),
            7 => new Color(150f / 255f, 255f / 255f, 10f / 255f),
            8 => new Color(255f / 255f, 255f / 255f, 10f / 255f),
            9 => new Color(5f / 255f, 200f / 255f, 255f / 255f),
            10 => new Color(255f / 255f, 40f / 255f, 100f / 255f),
            >= 11 => new Color(180f / 255f, 40f / 255f, 255f / 255f),
            _ => Colors.White,
        };
    }

    public static Color GetNameColor(string? itemId, double timeSeconds) =>
        GetNameColor(GetTooltipRarity(itemId), timeSeconds);

    private static readonly double[] MasterCycle;
    private static readonly Color[] DiscoCycle;

    static ItemRarity()
    {
        // Main.masterColor starts at 1f with masterColorDir = 1 and updates at 60 Hz:
        // += 0.05f, clamp >1 => 1 / dir=-1, <0 => 0 / dir=1. One cycle is 40 updates.
        var master = new List<double>();
        float masterColor = 1f;
        int masterDir = 1;
        while (master.Count < 200)
        {
            master.Add(masterColor);
            masterColor += masterDir * 0.05f;
            if (masterColor > 1f) { masterColor = 1f; masterDir = -1; }
            if (masterColor < 0f) { masterColor = 0f; masterDir = 1; }
            if (masterColor == 1f && masterDir == 1) break;
        }
        MasterCycle = master.ToArray();

        // Main.DoUpdate_AnimateDiscoRGB starts with R=255, G=0, B=0, style=0 and
        // advances 7 units per 60 Hz update through 6 segments.
        var disco = new List<Color>();
        int r = 255, g = 0, b = 0, style = 0;
        for (int i = 0; i < 600; i++)
        {
            if (r == 255 && g == 0 && b == 0 && style == 0 && i > 0) break;
            disco.Add(new Color(r / 255f, g / 255f, b / 255f));
            if (style == 0)
            {
                g += 7;
                if (g >= 255) { g = 255; style++; }
            }
            if (style == 1)
            {
                r -= 7;
                if (r <= 0) { r = 0; style++; }
            }
            if (style == 2)
            {
                b += 7;
                if (b >= 255) { b = 255; style++; }
            }
            if (style == 3)
            {
                g -= 7;
                if (g <= 0) { g = 0; style++; }
            }
            if (style == 4)
            {
                r += 7;
                if (r >= 255) { r = 255; style++; }
            }
            if (style == 5)
            {
                b -= 7;
                if (b <= 0) { b = 0; style = 0; }
            }
        }
        DiscoCycle = disco.ToArray();
    }

    private static int TickIndex(double timeSeconds, int cycleLength)
    {
        if (double.IsNaN(timeSeconds) || timeSeconds <= 0) return 0;
        double ticks = Math.Floor(timeSeconds * 60.0);
        if (ticks >= long.MaxValue) return 0;
        return (int)((long)ticks % cycleLength);
    }

    /// <summary>Main.masterColor discrete 60 Hz cycle used by rare -13.</summary>
    public static double MasterPulse(double timeSeconds) =>
        MasterCycle[TickIndex(timeSeconds, MasterCycle.Length)];

    /// <summary>Exact Main.DoUpdate_AnimateDiscoRGB cycle used by rare -12.</summary>
    public static Color DiscoColor(double timeSeconds) =>
        DiscoCycle[TickIndex(timeSeconds, DiscoCycle.Length)];
}
