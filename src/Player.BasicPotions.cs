using System.Collections.Generic;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 baseline buff potions:
/// - Regeneration Potion (Item 289) grants buff 2 Regeneration.
/// - Swiftness Potion (Item 290) grants buff 3 Swiftness.
/// - Ironskin Potion (Item 292) grants buff 5 Ironskin.
/// - Mana Regeneration Potion (Item 293) grants buff 6 ManaRegeneration.
/// All use useStyle 9, useTime/useAnimation 17 ticks, UseSound Item_3,
/// consumable = true, maxStack 30 and buffTime 28800 ticks = 480 seconds.
/// </summary>
public partial class Player
{
    public const int BasicBuffPotionUseTimeTicks = 17;
    public const float BasicBuffPotionDurationSeconds = 480f;

    private static readonly Dictionary<string, string> BasicBuffPotionBuffs = new()
    {
        ["RegenerationPotion"] = "Regeneration",
        ["SwiftnessPotion"] = "Swiftness",
        ["IronskinPotion"] = "Ironskin",
        ["ManaRegenerationPotion"] = "ManaRegeneration",
    };

    public int BasicBuffPotionUsesForTest { get; private set; }

    public bool IsBasicBuffPotionItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && BasicBuffPotionBuffs.ContainsKey(itemId);

    private bool TryUseBasicBuffPotion(string itemId, ItemType type)
    {
        if (!BasicBuffPotionBuffs.TryGetValue(itemId, out string? buffId)) return false;
        if (!BuffRegistry.Exists(buffId)) return false;
        ApplyBuff(buffId, type.BuffDuration ?? BasicBuffPotionDurationSeconds);
        // Vanilla potions consume immediately, play Item_3, and apply useTime 17
        // to both use cooldown and useAnimation (drink pose window).
        PlayItemUseOrSound(itemId, "Item_3");
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        float useSeconds = BasicBuffPotionUseTimeTicks / 60f;
        _useCooldown = Mathf.Max(_useCooldown, useSeconds);
        _swingDuration = useSeconds;
        _swingTimer = useSeconds;
        BasicBuffPotionUsesForTest++;
        return true;
    }
}
