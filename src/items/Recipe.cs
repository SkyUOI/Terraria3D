namespace Terraria3D.items;

/// <summary>
/// A crafting recipe. Each recipe defines the required ingredients,
/// the resulting item, the crafting station needed, and environment
/// conditions such as vanilla Recipe.needGraveyardBiome (Ecto Mist).
/// </summary>
public record Recipe(
    string ResultItemId,
    int ResultAmount,
    (string ItemId, int Amount)[] Ingredients,
    string? RequiredStation = null,
    bool NeedEctoMist = false
);
