using System;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>All coordinates in a HUD subtree use the same logical pixel grid.</summary>
internal static class HudElements
{
    public static string Local(string chinese, string english) =>
        TranslationServer.GetLocale().StartsWith("zh", StringComparison.Ordinal) ? chinese : english;

    public static string Ui(int id) => TranslationServer.Translate($"Legacy.LegacyInterface.{id}").ToString();

    public static Control Layer(Node parent, string name, float x = 0, float y = 0)
    {
        var layer = new Control
        {
            Name = name, Position = new Vector2(x, y), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        parent.AddChild(layer);
        return layer;
    }

    public static AtlasTexture? Frame(string name, int columns, int rows, int index, int gutter = 0)
    {
        var texture = LocalAssets.Image(name);
        if (texture == null) return null;
        int w = texture.GetWidth() / columns;
        int h = texture.GetHeight() / rows;
        return new AtlasTexture
        {
            Atlas = texture,
            Region = new Rect2(index % columns * w, index / columns * h, w - gutter, h - gutter),
            FilterClip = true,
        };
    }

    public static TextureRect Picture(Node parent, string name, Texture2D? texture, float x = 0, float y = 0)
    {
        var icon = new TextureRect
        {
            Name = name, Position = new Vector2(x, y), Texture = texture,
            Size = texture?.GetSize() ?? Vector2.Zero, MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        parent.AddChild(icon);
        return icon;
    }

    public static NinePatchRect Panel(Node parent, string name, Rect2 rect, Color color)
    {
        var panel = new NinePatchRect
        {
            Name = name, Texture = LocalAssets.Image("UI/PanelBackground"),
            Position = rect.Position, Size = rect.Size, SelfModulate = color,
            PatchMarginLeft = 12, PatchMarginTop = 12, PatchMarginRight = 12, PatchMarginBottom = 12,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        parent.AddChild(panel);
        return panel;
    }

    public static Label Caption(Node parent, string name, string text, float x, float y, int size = 18,
        int outline = 2, Color? color = null)
    {
        var label = new Label
        {
            Name = name, Text = text, Position = new Vector2(x, y), MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(label, size, color, outline);
        parent.AddChild(label);
        return label;
    }

    public static Button TextAction(Node parent, string name, string text, Action action, int size = 18,
        Color? color = null, Color? hover = null)
    {
        var button = new Button
        {
            Name = name, Text = text, Flat = true, FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        var empty = new StyleBoxEmpty();
        foreach (string style in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            button.AddThemeStyleboxOverride(style, empty);
        button.AddThemeFontOverride("font", TerrariaUiKit.GetFont());
        button.AddThemeFontSizeOverride("font_size", size);
        button.AddThemeColorOverride("font_color", color ?? Colors.White);
        button.AddThemeColorOverride("font_hover_color", hover ?? TerrariaUiKit.HoverGold);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_outline_color", Colors.Black);
        button.AddThemeConstantOverride("outline_size", size > 23 ? 3 : 2);
        button.Pressed += action;
        parent.AddChild(button);
        var minimum = button.GetCombinedMinimumSize();
        button.Size = minimum;
        button.PivotOffset = minimum * 0.5f;
        button.MouseEntered += () => button.Scale = new Vector2(1.15f, 1.15f);
        button.MouseExited += () => button.Scale = Vector2.One;
        return button;
    }

    public static TextureButton ImageAction(Node parent, string name, Texture2D? texture, float x, float y,
        Action action, Texture2D? hover = null)
    {
        var button = new TextureButton
        {
            Name = name, TextureNormal = texture, TextureHover = hover, Position = new Vector2(x, y),
            Size = texture?.GetSize() ?? Vector2.Zero, IgnoreTextureSize = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, StretchMode = TextureButton.StretchModeEnum.Scale,
            FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }
}
