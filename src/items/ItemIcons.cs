using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.items;

/// <summary>
/// Unified item icon and numeric ItemID lookup backed by <see cref="ContentRegistry.ItemIcons"/>
/// (populated from aggregated vanilla JSON and any loaded mod data/code).
/// </summary>
public static class ItemIcons
{
    private static readonly Dictionary<string, Texture2D?> CroppedIconCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, int> NumericIdCache = new(StringComparer.Ordinal);

    /// <summary>Clear cached cropped frames and numeric ID lookups (called on mod load/unload).</summary>
    internal static void ClearCaches()
    {
        CroppedIconCache.Clear();
        NumericIdCache.Clear();
    }

    /// <summary>Vanilla TextureAssets.Coin[0..3] vertical 8-frame strips, cropped to one frame.</summary>
    public static Texture2D? CoinIcon(int coinIndex, int frame = 0)
    {
        if (coinIndex is < 0 or > 3) return null;
        return CropVerticalFrame($"Coin_{coinIndex}", frame, 8);
    }

    /// <summary>Canonical numeric ItemID for a registry item ID string (cached O(1) lookup).</summary>
    public static int NumericId(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        if (NumericIdCache.TryGetValue(id, out int cached)) return cached;
        int number = ComputeNumericId(id);
        NumericIdCache[id] = number;
        return number;
    }

    private static int ComputeNumericId(string id)
    {
        if (!DataPackLoader.ActiveContent.ItemIcons.TryGetValue(id, out var info))
            return 0;
        return info.NumericId > 0 ? info.NumericId : SpriteItemNumber(info.Sprite);
    }

    internal static int SpriteItemNumber(string sprite) =>
        sprite.StartsWith("Item_", StringComparison.Ordinal) &&
        int.TryParse(sprite.AsSpan(5), out int number) ? number : 0;

    public static Texture2D? Icon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        int coinIndex = id switch
        {
            "CopperCoin" => 0,
            "SilverCoin" => 1,
            "GoldCoin" => 2,
            "PlatinumCoin" => 3,
            _ => -1,
        };
        if (coinIndex >= 0)
            return CoinIcon(coinIndex, 0);

        if (DataPackLoader.ActiveContent.ItemIcons.TryGetValue(id, out var info))
        {
            if (info.DirectTexture != null)
            {
                return info.VerticalFrames > 1
                    ? CropTextureFrame(id, info.DirectTexture, 0, info.VerticalFrames)
                    : info.DirectTexture;
            }
            if (!string.IsNullOrEmpty(info.Sprite))
            {
                if (info.VerticalFrames > 1)
                    return CropVerticalFrame(info.Sprite, 0, info.VerticalFrames);
                if (info.Sprite.StartsWith("res://", StringComparison.Ordinal))
                    return GD.Load<Texture2D>(info.Sprite);
                return LocalAssets.Image(info.Sprite);
            }
        }

        return ItemArt.Icon(id);
    }

    internal static Texture2D? CropVerticalFrame(string sprite, int frame, int frames)
    {
        string key = $"{sprite}:{frame}:{frames}";
        if (CroppedIconCache.TryGetValue(key, out var cached)) return cached;
        var sheet = LocalAssets.Image(sprite)?.GetImage();
        if (sheet == null || sheet.IsEmpty() || frames <= 0)
        {
            CroppedIconCache[key] = null;
            return null;
        }
        int height = sheet.GetHeight() / frames;
        if (height <= 0)
        {
            CroppedIconCache[key] = null;
            return null;
        }
        var crop = sheet.GetRegion(new Rect2I(0, frame * height, sheet.GetWidth(), height));
        var texture = ImageTexture.CreateFromImage(crop);
        CroppedIconCache[key] = texture;
        return texture;
    }

    private static Texture2D? CropTextureFrame(string cacheId, Texture2D source, int frame, int frames)
    {
        string key = $"tex:{cacheId}:{frame}:{frames}";
        if (CroppedIconCache.TryGetValue(key, out var cached)) return cached;
        var sheet = source.GetImage();
        if (sheet == null || sheet.IsEmpty() || frames <= 0)
        {
            CroppedIconCache[key] = null;
            return null;
        }
        int height = sheet.GetHeight() / frames;
        if (height <= 0)
        {
            CroppedIconCache[key] = null;
            return null;
        }
        var crop = sheet.GetRegion(new Rect2I(0, frame * height, sheet.GetWidth(), height));
        var texture = ImageTexture.CreateFromImage(crop);
        CroppedIconCache[key] = texture;
        return texture;
    }
}
