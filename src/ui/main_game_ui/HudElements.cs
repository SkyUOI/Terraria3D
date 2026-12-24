using System;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>All coordinates in a HUD subtree use the same logical pixel grid.</summary>
internal static class HudElements
{
    public static string Ui(int id) => TranslationServer.Translate($"Legacy.LegacyInterface.{id}").ToString();

    public static Control Layer(Node parent, string name, float x = 0, float y = 0)
    {
        var layer = new Control
        {
            Name = name,
            Position = new Vector2(x, y),
            MouseFilter = Control.MouseFilterEnum.Ignore,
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
            Name = name,
            Position = new Vector2(x, y),
            Texture = texture,
            Size = texture?.GetSize() ?? Vector2.Zero,
            MouseFilter = Control.MouseFilterEnum.Ignore,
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
            Name = name,
            Texture = LocalAssets.Image("UI/PanelBackground"),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = rect.Position,
            Size = rect.Size,
            SelfModulate = color,
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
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
            Name = name,
            Text = text,
            Position = new Vector2(x, y),
            MouseFilter = Control.MouseFilterEnum.Ignore,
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
            Name = name,
            Text = text,
            Flat = true,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        button.ThemeTypeVariation = size > 23 ? "LargeHudAction" : "HudAction";
        if (size != 18) button.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) button.AddThemeColorOverride("font_color", color.Value);
        if (hover.HasValue) button.AddThemeColorOverride("font_hover_color", hover.Value);
        button.Pressed += action;
        parent.AddChild(button);
        var minimum = button.GetCombinedMinimumSize();
        button.Size = minimum;
        button.PivotOffset = minimum * 0.5f;
        button.MouseEntered += () => button.Scale = new Vector2(1.15f, 1.15f);
        button.MouseExited += () => button.Scale = Vector2.One;
        return button;
    }

    /// <summary>
    /// Main MouseText action (e.g. Clothes Change/Cancel, Hair Buy/Cancel):
    /// outlined 17px text scaled 0.9 normally / 1.1 on hover, Brown on hover and
    /// grey Color(100,100,100) when disabled.
    /// </summary>
    public static Button MouseTextAction(Node parent, string name, string text, Action action,
        int size = 17, Color? color = null)
    {
        var button = new Button
        {
            Name = name,
            Text = text,
            Flat = true,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            ThemeTypeVariation = "HudAction",
            Scale = new Vector2(0.9f, 0.9f),
        };
        if (size != 18) button.AddThemeFontSizeOverride("font_size", size);
        Color normal = color ?? new Color(1f, 231f / 255f, 127f / 255f);
        Color brown = new(165f / 255f, 42f / 255f, 42f / 255f, 1f);
        button.AddThemeColorOverride("font_color", normal);
        button.AddThemeColorOverride("font_hover_color", brown);
        button.AddThemeColorOverride("font_pressed_color", brown);
        button.AddThemeColorOverride("font_hover_pressed_color", brown);
        button.AddThemeColorOverride("font_focus_color", normal);
        button.AddThemeColorOverride("font_disabled_color", new Color(100f / 255f, 100f / 255f, 100f / 255f, 1f));
        button.Pressed += action;
        parent.AddChild(button);
        ResizeMouseTextAction(button);
        button.MouseEntered += () =>
        {
            if (!button.Disabled) button.Scale = new Vector2(1.1f, 1.1f);
        };
        button.MouseExited += () => button.Scale = new Vector2(0.9f, 0.9f);
        return button;
    }

    public static void SetMouseTextActionText(Button button, string text)
    {
        button.Text = text;
        ResizeMouseTextAction(button);
    }

    private static void ResizeMouseTextAction(Button button)
    {
        var minimum = button.GetCombinedMinimumSize();
        button.Size = minimum;
        button.PivotOffset = minimum * 0.5f;
    }

    public static TextureButton ImageAction(Node parent, string name, Texture2D? texture, float x, float y,
        Action action, Texture2D? hover = null)
    {
        var button = new TextureButton
        {
            Name = name,
            TextureNormal = texture,
            TextureHover = hover,
            Position = new Vector2(x, y),
            Size = texture?.GetSize() ?? Vector2.Zero,
            IgnoreTextureSize = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }
}
