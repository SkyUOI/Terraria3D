using System;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Shared item art and localized name resolver backed by <see cref="ContentRegistry.ItemIcons"/>
/// with fallbacks to placed furniture / world drop model icons.
/// </summary>
public static class ItemArt
{
    internal static bool TryGetNumericId(string id, out int number)
    {
        number = 0;
        if (string.IsNullOrEmpty(id)) return false;
        if (!DataPackLoader.ActiveContent.ItemIcons.TryGetValue(id, out var info))
            return false;
        int resolved = info.NumericId > 0 ? info.NumericId : ItemIcons.SpriteItemNumber(info.Sprite);
        if (resolved <= 0) return false;
        number = resolved;
        return true;
    }

    public static Texture2D? Icon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (DataPackLoader.ActiveContent.ItemIcons.TryGetValue(id, out var info))
        {
            if (info.DirectTexture != null)
                return info.DirectTexture;
            if (!string.IsNullOrEmpty(info.Sprite))
            {
                if (info.VerticalFrames > 1)
                    return ItemIcons.CropVerticalFrame(info.Sprite, 0, info.VerticalFrames);
                if (info.Sprite.StartsWith("res://", StringComparison.Ordinal))
                    return GD.Load<Texture2D>(info.Sprite);
                return LocalAssets.Image(info.Sprite);
            }
        }
        return PlacedHouseItem.MeshFor(id)?.GetMeta("inventory_icon").As<Texture2D>()
            ?? DropVisual.Icon(id);
    }

    public static string Name(string id)
    {
        if (id == "PlanterasBulb")
        {
            string mapKey = "Game.MapObject.PlanterasBulb";
            string mapName = TranslationServer.Translate(mapKey).ToString();
            if (mapName != mapKey) return mapName;
        }
        string key = $"Items.ItemName.{id}";
        string translated = TranslationServer.Translate(key).ToString();
        if (translated != key) return translated;
        string customKey = $"Main.Terraria3D.ItemName.{id}";
        translated = TranslationServer.Translate(customKey).ToString();
        if (translated != customKey) return translated;
        return ItemRegistry.Exists(id) ? ItemRegistry.Get(id).DisplayName : id;
    }
}
