using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 numeric ItemID rarity lookup backed by
/// <see cref="ContentRegistry"/> (loaded from <c>resources/data/vanilla/items.json</c>).
/// </summary>
internal static class VanillaItemRarity
{
    public const int MaxItemId = 6195;

    public static int GetRarityById(int itemId) =>
        DataPackLoader.ActiveContent.GetVanillaNumericRarity(itemId);

    public static bool IsExpertId(int itemId) =>
        DataPackLoader.ActiveContent.IsVanillaExpertNumericId(itemId);
}
