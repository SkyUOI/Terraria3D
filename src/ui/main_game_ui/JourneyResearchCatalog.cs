using System.Collections.Generic;
using Terraria3D.items;
using Terraria3D.modding;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Journey Mode research sacrifice requirements backed by
/// <see cref="ContentRegistry.ItemResearchCounts"/> (vanilla JSON + mod overrides).
/// </summary>
public static class JourneyResearchCatalog
{
    /// <summary>Exact vanilla research requirement, or a category-based fallback for project-only items.</summary>
    public static int RequirementFor(string itemId)
    {
        if (DataPackLoader.ActiveContent.ItemResearchCounts.TryGetValue(itemId, out int count))
            return count;
        ItemCategory category = ItemRegistry.Exists(itemId)
            ? ItemRegistry.Get(itemId).Category
            : ItemCategory.Material;
        return category switch
        {
            ItemCategory.Weapon or ItemCategory.Tool or ItemCategory.Armor or
                ItemCategory.Accessory or ItemCategory.Vanity => 1,
            ItemCategory.Ammo => 99,
            ItemCategory.Block => 100,
            _ => 50,
        };
    }

    public static bool HasVanillaCount(string itemId) =>
        DataPackLoader.ActiveContent.ItemResearchCounts.ContainsKey(itemId);
}
