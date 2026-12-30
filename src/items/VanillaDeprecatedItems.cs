using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.5.8 <c>ItemID.Sets.Deprecated</c> (28 unique IDs). <c>Item.SetDefaults</c>
/// ends with <c>TurnToAir()</c> for every one of them, so they must never enter the
/// content registry or be auto-registered from leftover DropVisual model files.
/// </summary>
internal static class VanillaDeprecatedItems
{
    private static readonly HashSet<int> VanillaIds = new()
    {
        2772, 2773, 2775, 2777, 2778, 2780, 2782, 2783, 2785,
        2881,
        3462, 3463, 3465,
        3847, 3848, 3849, 3850, 3851, 3861, 3862,
        3978, 4010, 4058, 4722, 6143, 6160, 6170, 6171,
    };

    public static bool IsDeprecated(int vanillaId) => VanillaIds.Contains(vanillaId);

    public static bool IsDeprecated(string itemId) => IsDeprecated(ItemIcons.NumericId(itemId));
}

/// <summary>
/// Internal vanilla item IDs that exist only as cursor/hover icons, unused duplicates,
/// or unreferenced legacy IDs. They have no player acquisition path in 1.4.5.8, so the
/// icon table keeps their art for audit parity while DropVisual/registry omit them.
/// </summary>
internal static class VanillaInternalOnlyItems
{
    private static readonly HashSet<string> Names = new(StringComparer.Ordinal)
    {
        // Old One's Army legacy icon-only/dev ID with no localization or SetDefaults case.
        "BoringBow",
        // TileInteractionsMouseOver cursorItemIconID values for bed and altars.
        "SleepingIcon",
        "DemonAltarIcon",
        "CrimsonAltarIcon",
        // Hidden TextureCopyLoad duplicates of the trapped chest (placeStyle 52/53).
        "Fake_newchest1",
        "Fake_newchest2",
    };

    public static bool IsInternalOnly(string itemId) => Names.Contains(itemId);

    public static bool IsUnavailable(string itemId) =>
        IsInternalOnly(itemId) || VanillaDeprecatedItems.IsDeprecated(itemId);
}
