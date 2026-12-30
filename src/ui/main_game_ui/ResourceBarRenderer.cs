using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>One vanilla ResourceDrawSettings sprite draw in virtual HUD pixels.</summary>
internal readonly record struct ResourceBarCommand(Texture2D? Texture, string SpriteName, Rect2 Rect, float Scale, Color? Tint = null);

internal delegate void ResourceBarTextureGetter(
    int elementIndex, int firstElementIndex, int lastElementIndex,
    out Texture2D? texture, out string spriteName, out Vector2 drawOffset, out float drawScale);

/// <summary>
/// Godot port of Terraria 1.4.6.2 ResourceDrawSettings.Draw: draw offsets are applied
/// to the anchor, centre/percentile origins scale inside the sprite rect, each next
/// element advances by OffsetPerDraw + texture size * OffsetPerDrawByTexturePercentile,
/// and hover uses the unscaled clipped virtual-pixel rect (Main.DrawMouseOver).
/// </summary>
internal static class ResourceBarRenderer
{
    public static void Run(
        Vector2 topLeftAnchor,
        int elementCount,
        int elementIndexOffset,
        ResourceBarTextureGetter getTexture,
        Vector2 offsetPerDraw,
        Vector2 offsetPerDrawByTexturePercentile,
        Vector2 offsetSpriteAnchor,
        Vector2 offsetSpriteAnchorByTexturePercentile,
        List<ResourceBarCommand> commands,
        List<Rect2> hoverRects)
    {
        if (elementCount <= 0) return;
        int firstElementIndex = elementIndexOffset;
        int lastElementIndex = elementIndexOffset + elementCount - 1;
        for (int i = 0; i < elementCount; i++)
        {
            int elementIndex = i + elementIndexOffset;
            getTexture(elementIndex, firstElementIndex, lastElementIndex,
                out Texture2D? texture, out string spriteName, out Vector2 drawOffset, out float drawScale);
            Vector2 size = texture?.GetSize() ?? Vector2.Zero;
            Vector2 position = topLeftAnchor + drawOffset;
            Vector2 origin = offsetSpriteAnchor + size * offsetSpriteAnchorByTexturePercentile;
            // Vanilla casts the hover rect origin to int after subtracting origin.
            hoverRects.Add(new Rect2(
                (float)(int)(position.X - origin.X),
                (float)(int)(position.Y - origin.Y),
                size.X, size.Y));
            Vector2 drawTopLeft = position - origin * drawScale;
            Vector2 drawSize = size * drawScale;
            if (texture != null && drawScale > 0f && drawSize.X > 0f && drawSize.Y > 0f)
                commands.Add(new ResourceBarCommand(texture, spriteName, new Rect2(drawTopLeft, drawSize), drawScale));
            topLeftAnchor += offsetPerDraw + size * offsetPerDrawByTexturePercentile;
        }
    }
}
