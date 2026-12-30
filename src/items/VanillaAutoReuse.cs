#nullable enable
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Item.autoReuse / Item.channel flags backed by <see cref="ContentRegistry"/>
/// (populated from aggregated vanilla JSON and mod registrations/overrides).
/// </summary>
public static class VanillaAutoReuse
{
    /// <summary>Vanilla Item.autoReuse for the item (false for unknown / custom items).</summary>
    public static bool HasAutoReuse(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && DataPackLoader.ActiveContent.ItemAutoReuse.Contains(itemId);

    /// <summary>Vanilla Item.channel for the item.</summary>
    public static bool IsChannelItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && DataPackLoader.ActiveContent.ItemChannelItems.Contains(itemId);

    public static int AutoReuseCount => DataPackLoader.ActiveContent.ItemAutoReuse.Count;
    public static int ChannelCount => DataPackLoader.ActiveContent.ItemChannelItems.Count;
}
