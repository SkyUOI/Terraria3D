#nullable enable
using System.Collections.Generic;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>Vanilla Item pick/axe/hammer powers plus tool timing fields.</summary>
public readonly record struct ToolStats(
    int Pick,
    int Axe,
    int Hammer,
    int UseTime,
    int UseAnimation,
    int TileBoost)
{
    public static readonly ToolStats None = new(0, 0, 0, 20, 20, 0);
    public bool IsMiningTool => Pick > 0 || Axe > 0 || Hammer > 0;
}

/// <summary>
/// Lookup facade for tool powers backed by <see cref="ContentRegistry.ItemToolStats"/>
/// (populated from aggregated vanilla JSON and mod registrations/overrides).
/// </summary>
public static class VanillaToolStats
{
    public static bool TryGet(string? itemId, out ToolStats stats)
    {
        if (!string.IsNullOrEmpty(itemId) &&
            DataPackLoader.ActiveContent.ItemToolStats.TryGetValue(itemId, out stats))
            return true;
        stats = ToolStats.None;
        return false;
    }

    public static ToolStats Get(string? itemId) =>
        !string.IsNullOrEmpty(itemId) &&
        DataPackLoader.ActiveContent.ItemToolStats.TryGetValue(itemId, out ToolStats stats)
            ? stats
            : ToolStats.None;

    public static IEnumerable<string> AllIds => DataPackLoader.ActiveContent.ItemToolStats.Keys;

    public static int Count => DataPackLoader.ActiveContent.ItemToolStats.Count;
}
