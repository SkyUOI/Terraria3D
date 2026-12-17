using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Extra item sprites used by newer vanilla content modules. Falls back to ItemArt
/// for all existing item IDs without modifying the shared ItemArt icon table.
/// </summary>
public static class ItemIcons
{
    private static readonly Dictionary<string, string> Extra = new()
    {
        ["Meteorite"] = "Item_116",
        ["MeteoriteBar"] = "Item_117",
    };

    public static Texture2D? Icon(string id) =>
        Extra.TryGetValue(id, out string? sprite) ? LocalAssets.Image(sprite) : ItemArt.Icon(id);
}
