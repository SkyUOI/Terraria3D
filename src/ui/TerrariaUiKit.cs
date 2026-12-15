using System;
using Godot;

namespace Terraria3D.ui;

/// <summary>
/// Authentic vanilla Terraria 1.4 UI widget builders using real <c>vanilla-resource/Images/UI</c>
/// 9-slice panel textures (<c>PanelBackground</c>, <c>PanelBorder</c>, <c>Divider</c>, <c>InnerPanelBackground</c>),
/// exact XNA RGB colors from decompiled <c>UIPanel</c>/<c>UIWorldCreation</c>/<c>UIWorldSelect</c>,
/// and outlined Terraria font styling.
/// </summary>
public static class TerrariaUiKit
{
    // Exact vanilla Terraria UI colors
    public static readonly Color ContainerBg = new(33f / 255f, 43f / 255f, 79f / 255f, 0.84f);
    public static readonly Color PanelBg = new(63f / 255f, 82f / 255f, 151f / 255f, 0.76f);
    public static readonly Color PanelHoverBg = new(73f / 255f, 94f / 255f, 171f / 255f, 0.92f);
    public static readonly Color HeaderBg = new(73f / 255f, 94f / 255f, 171f / 255f, 0.96f);
    public static readonly Color CardBorder = new(89f / 255f, 116f / 255f, 213f / 255f, 0.75f);
    public static readonly Color HoverGold = new(1f, 231f / 255f, 69f / 255f, 1f);
    public static readonly Color InnerSlotBg = new(22f / 255f, 28f / 255f, 54f / 255f, 0.85f);
    public static readonly Color SeparatorTint = new(196f / 255f, 198f / 255f, 236f / 255f, 0.78f);

    private static Font? _font;

    public static Font? GetFont()
    {
        if (_font != null) return _font;
        // Prefer Chinese-capable font or fallback to ANDYB with system CJK fallback
        const string zhFont = "res://localization/fonts/SourceHanSansSC-Bold.otf";
        const string andyFont = "res://resources/fonts/ANDYB.TTF";
        if (ResourceLoader.Exists(zhFont))
            _font = GD.Load<Font>(zhFont);
        else if (ResourceLoader.Exists(andyFont))
            _font = GD.Load<Font>(andyFont);
        return _font;
    }

    public static void StyleLabel(Label label, int fontSize = 20, Color? color = null, int outline = 3)
    {
        var font = GetFont();
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.92f));
        label.AddThemeConstantOverride("outline_size", outline);
    }

    public static void StyleLineEdit(LineEdit edit, int fontSize = 18)
    {
        var font = GetFont();
        if (font != null)
            edit.AddThemeFontOverride("font", font);
        edit.AddThemeFontSizeOverride("font_size", fontSize);
        edit.AddThemeColorOverride("font_color", Colors.White);
        edit.AddThemeColorOverride("font_placeholder_color", new Color(0.68f, 0.72f, 0.86f, 0.8f));
        edit.AddThemeColorOverride("font_outline_color", Colors.Black);
        edit.AddThemeConstantOverride("outline_size", 2);

        var box = new StyleBoxFlat
        {
            BgColor = InnerSlotBg,
            BorderColor = CardBorder,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };
        var focusBox = (StyleBoxFlat)box.Duplicate();
        focusBox.BorderColor = HoverGold;
        edit.AddThemeStyleboxOverride("normal", box);
        edit.AddThemeStyleboxOverride("focus", focusBox);
    }

    /// <summary>
    /// Create an authentic 9-slice vanilla <c>UIPanel</c> using <c>UI/PanelBackground</c> + <c>UI/PanelBorder</c>.
    /// </summary>
    public static Control CreateNineSlicePanel(
        Color bgColor,
        Color? borderColor = null,
        int padding = 12,
        string? name = null)
    {
        var root = new Control
        {
            Name = name ?? "TerrariaPanel",
            MouseFilter = Control.MouseFilterEnum.Pass,
        };

        var bgTex = LocalAssets.Image("UI/PanelBackground");
        var borderTex = LocalAssets.Image("UI/PanelBorder");

        if (bgTex != null && borderTex != null)
        {
            var bg = new NinePatchRect
            {
                Name = "NineBg",
                Texture = bgTex,
                Modulate = bgColor,
                PatchMarginLeft = 12,
                PatchMarginTop = 12,
                PatchMarginRight = 12,
                PatchMarginBottom = 12,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            root.AddChild(bg);

            var border = new NinePatchRect
            {
                Name = "NineBorder",
                Texture = borderTex,
                Modulate = borderColor ?? Colors.Black,
                PatchMarginLeft = 12,
                PatchMarginTop = 12,
                PatchMarginRight = 12,
                PatchMarginBottom = 12,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            border.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            root.AddChild(border);
        }
        else
        {
            var fallback = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            fallback.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            root.AddChild(fallback);
        }

        var content = new MarginContainer
        {
            Name = "Content",
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        content.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        content.AddThemeConstantOverride("margin_left", padding);
        content.AddThemeConstantOverride("margin_top", padding);
        content.AddThemeConstantOverride("margin_right", padding);
        content.AddThemeConstantOverride("margin_bottom", padding);
        root.AddChild(content);
        return root;
    }

    public static void SetPanelColors(Control panel, Color bgColor, Color borderColor)
    {
        var bg = panel.GetNodeOrNull<NinePatchRect>("NineBg");
        var border = panel.GetNodeOrNull<NinePatchRect>("NineBorder");
        if (bg != null) bg.Modulate = bgColor;
        if (border != null) border.Modulate = borderColor;
    }

    /// <summary>Create an authentic vanilla <c>UITextPanel</c> big menu button (e.g. Back / New / Create).</summary>
    public static Button CreateBigPanelButton(string name, string text, int fontSize = 22)
    {
        var btn = new Button
        {
            Name = name,
            Text = "",
            Flat = true,
            CustomMinimumSize = new Vector2(0, 48),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };

        var panel = CreateNineSlicePanel(PanelBg, Colors.Black, padding: 6, name: "Visual");
        panel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        btn.AddChild(panel);

        var lbl = new Label
        {
            Name = "TextLabel",
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        StyleLabel(lbl, fontSize, Colors.White, outline: 3);
        panel.GetNode<MarginContainer>("Content").AddChild(lbl);

        btn.MouseEntered += () =>
        {
            if (btn.Disabled) return;
            SetPanelColors(panel, PanelHoverBg, HoverGold);
            lbl.AddThemeColorOverride("font_color", HoverGold);
        };
        btn.MouseExited += () =>
        {
            SetPanelColors(panel, PanelBg, Colors.Black);
            lbl.AddThemeColorOverride("font_color", btn.Disabled ? new Color(0.6f, 0.6f, 0.6f) : Colors.White);
        };
        return btn;
    }

    /// <summary>Create a vanilla <c>GroupOptionButton</c> with left icon + text + gold selection border.</summary>
    public static Button CreateOptionButton(string name, string text, string? iconPath, Color? textColor = null)
    {
        var btn = new Button
        {
            Name = name,
            Text = "",
            Flat = true,
            CustomMinimumSize = new Vector2(0, 38),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };

        var panel = CreateNineSlicePanel(InnerSlotBg, CardBorder, padding: 5, name: "Visual");
        panel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        btn.AddChild(panel);

        var hbox = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        hbox.AddThemeConstantOverride("separation", 6);
        panel.GetNode<MarginContainer>("Content").AddChild(hbox);

        if (!string.IsNullOrEmpty(iconPath))
        {
            var tex = LocalAssets.Image(iconPath);
            if (tex != null)
            {
                hbox.AddChild(new TextureRect
                {
                    Texture = tex,
                    ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(24, 24),
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                });
            }
        }

        var lbl = new Label
        {
            Name = "OptionLabel",
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        StyleLabel(lbl, 16, textColor ?? Colors.White, outline: 2);
        hbox.AddChild(lbl);

        return btn;
    }

    public static void SetOptionSelected(Button btn, bool selected)
    {
        var panel = btn.GetNodeOrNull<Control>("Visual");
        if (panel == null) return;
        SetPanelColors(
            panel,
            selected ? PanelHoverBg : InnerSlotBg,
            selected ? HoverGold : CardBorder);
    }

    /// <summary>Create an icon-only vanilla <c>UIImageButton</c> (Play, Favorite, Seed, Delete, Randomize).</summary>
    public static Button CreateIconButton(string name, string iconPath, string tooltip = "")
    {
        var btn = new Button
        {
            Name = name,
            Text = "",
            Flat = true,
            TooltipText = tooltip,
            CustomMinimumSize = new Vector2(26, 26),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        var tex = LocalAssets.Image(iconPath);
        if (tex != null)
        {
            var rect = new TextureRect
            {
                Name = "Icon",
                Texture = tex,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Modulate = new Color(1f, 1f, 1f, 0.82f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            btn.AddChild(rect);
            btn.MouseEntered += () => rect.Modulate = Colors.White;
            btn.MouseExited += () => rect.Modulate = new Color(1f, 1f, 1f, 0.82f);
        }
        return btn;
    }

    public static Control CreateDivider()
    {
        var tex = LocalAssets.Image("UI/Divider");
        if (tex != null)
        {
            return new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Tile,
                CustomMinimumSize = new Vector2(0, 4),
                Modulate = SeparatorTint,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
        }
        return new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 2),
            Color = SeparatorTint,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    public static PanelContainer CreateInnerPill(string text, Color? textColor = null, int fontSize = 15)
    {
        var box = new StyleBoxFlat
        {
            BgColor = InnerSlotBg,
            BorderColor = new Color(0.26f, 0.34f, 0.62f, 0.7f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 2,
            ContentMarginBottom = 2,
        };
        var pc = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        pc.AddThemeStyleboxOverride("panel", box);
        var lbl = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        StyleLabel(lbl, fontSize, textColor ?? new Color(0.88f, 0.90f, 0.98f), outline: 2);
        pc.AddChild(lbl);
        return pc;
    }
}
