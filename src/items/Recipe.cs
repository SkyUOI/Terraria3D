namespace Terraria3D.items;

/// <summary>
/// A crafting recipe. Each recipe defines the required ingredients,
/// the resulting item, and the crafting station needed.
/// </summary>
public record Recipe(
    string ResultItemId,
    int ResultAmount,
    (string ItemId, int Amount)[] Ingredients,
    string? RequiredStation = null
);
