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
        ["MeteoriteBrick"] = "Item_3100",
        ["MeteorHelmet"] = "Item_123",
        ["MeteorSuit"] = "Item_124",
        ["MeteorLeggings"] = "Item_125",
        ["MeteorHamaxe"] = "Item_204",
    };

    private static Texture2D? _fallenStarIcon;

    public static Texture2D? Icon(string id)
    {
        // Vanilla Item_75 is an 8-frame vertical sheet (22x208); UI slots show frame 0.
        if (id == "FallenStar")
            return _fallenStarIcon ??= CropVerticalFrame("Item_75", 0, 8);
        return Extra.TryGetValue(id, out string? sprite) ? LocalAssets.Image(sprite) : ItemArt.Icon(id);
    }

    private static Texture2D? CropVerticalFrame(string sprite, int frame, int frames)
    {
        var sheet = LocalAssets.Image(sprite)?.GetImage();
        if (sheet == null || sheet.IsEmpty() || frames <= 0) return null;
        int height = sheet.GetHeight() / frames;
        if (height <= 0) return null;
        var crop = sheet.GetRegion(new Rect2I(0, frame * height, sheet.GetWidth(), height));
        return ImageTexture.CreateFromImage(crop);
    }
}
