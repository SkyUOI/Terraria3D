namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 held-use / auto-reuse rules (Player.ItemCheck_AutoReuseLogic,
/// Player.TryAllowingItemReuse, Main.SettingsEnabled_AutoReuseAllItems):
/// - <c>Item.autoReuse</c> items repeat while the use button is held regardless of the option.
/// - With the "Autofire" option on, any item with positive damage repeats while held.
/// - Vanilla skips the option while a channeled item is already channeling
///   (<c>!sItem.channel || !channel</c>); in this 3D adaptation channeled items are
///   discrete cooldown-gated uses, so they keep repeating while held to preserve
///   their observable continuous-fire behavior.
/// </summary>
public static class AutoReuseRules
{
    /// <summary>
    /// Safety cooldown applied only after a held-use attempt that did not set its own
    /// use-time, so failed/unavailable actions never retry every frame.
    /// </summary>
    public const float HeldUseFallbackCooldownSeconds = 0.12f;

    public static bool AllowsHeldUse(string? itemId, int damage, bool autoReuseAllItems,
        bool autoReuseGlove = false, bool gloveEligible = false)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        if (VanillaAutoReuse.HasAutoReuse(itemId)) return true;
        if (autoReuseGlove && gloveEligible) return true;
        return autoReuseAllItems && damage > 0;
    }

    public static bool AllowsHeldUse(ItemStack? selected, bool autoReuseAllItems,
        bool autoReuseGlove = false, bool gloveEligible = false)
    {
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId))
            return false;
        return AllowsHeldUse(selected.ItemId, selected.Type?.Damage ?? 0, autoReuseAllItems,
            autoReuseGlove, gloveEligible);
    }
}
