using System;
using Godot;

namespace Terraria3D.ui;

/// <summary>
/// Authentic vanilla Terraria 1.4 UI widget builders using <c>resources/images/UI</c>
/// 9-slice panel textures (<c>PanelBackground</c>, <c>PanelBorder</c>, <c>Divider</c>, <c>InnerPanelBackground</c>),
/// exact XNA RGB colors from decompiled <c>UIPanel</c>/<c>UIWorldCreation</c>/<c>UIWorldSelect</c>,
/// and outlined Terraria font styling.
/// </summary>
public static class TerrariaUiKit
{
    // Resolve loose local sprites once, without making the global theme depend on
    // imported files from the user's optional unpacked asset directory.
    private static readonly Theme Shared = BindTextures(ThemeDB.GetProjectTheme());

    private static Theme BindTextures(Theme theme)
    {
        void Bind(string type, string style, string sprite)
        {
            if (theme.GetStylebox(style, type) is not StyleBoxTexture box) return;
            if (LocalAssets.Image("UI/" + sprite) is { } texture)
                box.Texture = texture;
            else
                theme.ClearStylebox(style, type);
        }

        Bind("GameInput", "normal", "PanelBackground");
        Bind("GameInput", "focus", "PanelBorder");
        Bind("GameStat", "panel", "InnerPanelBackground");
        Bind("TooltipPanel", "panel", "PanelBackground");
        Bind("VScrollBar", "scroll", "Scrollbar");
        Bind("VScrollBar", "grabber", "ScrollbarInner");
        Bind("VScrollBar", "grabber_highlight", "ScrollbarInner");
        Bind("VScrollBar", "grabber_pressed", "ScrollbarInner");
        BindFonts(theme);
        return theme;
    }

    // Bind generated bitmap faces before any child UI is initialized.
    private static void BindFonts(Theme theme)
    {
        Font? Load(string name)
        {
            string path = $"res://resources/fonts/{name}.fnt";
            FontFile font;
            // Avoid deserializing the editor's much larger per-glyph cache when
            // the binary BMFont is available. Exports use imported resources.
            if (!FileAccess.FileExists(path) && ResourceLoader.Exists(path))
                font = GD.Load<FontFile>(path);
            else
            {
                if (!FileAccess.FileExists(path))
                {
                    GD.PushWarning($"Missing {path}. Run the local bake in scripts/FONTS.md.");
                    return null;
                }
                font = new FontFile();
                if (font.LoadBitmapFont(ProjectSettings.GlobalizePath(path)) != Error.Ok)
                {
                    font.Dispose();
                    return null;
                }
            }
            if (font == null) return null;
            font.FixedSizeScaleMode = TextServer.FixedSizeScaleMode.Enabled;
            // Missing characters already share the source font’s default glyph.
            font.AllowSystemFallback = false;
            return font;
        }

        // XNA draws from the top of the line. Godot centers the entire line
        // in single-line controls, including the font's large blank descent.
        if (Load("Mouse_Text") is { } body)
            theme.DefaultFont = new FontVariation { BaseFont = body, SpacingTop = 3, SpacingBottom = -8 };
        if (Load("Death_Text") is { } title)
        {
            var heading = new FontVariation { BaseFont = title, SpacingTop = 5, SpacingBottom = -13 };
            foreach (string type in new[] { "MenuAction", "PanelAction", "SelectTitle", "LargeHudAction" })
                theme.SetFont("font", type, heading);
        }
        if (Load("Item_Stack") is { } numbers)
            theme.SetFont("font", "StackCount", numbers);
        if (Load("Combat_Text") is { } combat)
            theme.SetFont("font", "CombatNumber", combat);
    }

    public static Font CombatFont => Shared.HasFont("font", "CombatNumber")
        ? Shared.GetFont("font", "CombatNumber") : Shared.DefaultFont;

    public static Color ContainerBg => Shared.GetColor("container", "GamePalette");
    public static Color PanelBg => Shared.GetColor("panel", "GamePalette");
    public static Color PanelHoverBg => Shared.GetColor("highlight", "GamePalette");
    public static Color HeaderBg => PanelHoverBg;
    public static Color CardBorder => Shared.GetColor("card_border", "GamePalette");
    public static Color HoverGold => Shared.GetColor("font_hover_color", "Button");
    public static Color InnerSlotBg => Shared.GetColor("inner", "GamePalette");
    public static Color SeparatorTint => Shared.GetColor("divider", "GamePalette");

    public static Font GetFont() => Shared.DefaultFont;

    public static void StyleLabel(Label label, int fontSize = 20, Color? color = null, int outline = 3)
    {
        label.ThemeTypeVariation = outline == 2 ? "HudCaption" : "PanelCaption";
        if (fontSize != Shared.GetFontSize("font_size", label.ThemeTypeVariation))
            label.AddThemeFontSizeOverride("font_size", fontSize);
        if (color is { } tint && tint != Colors.White)
            label.AddThemeColorOverride("font_color", tint);
        if (outline is not (2 or 3))
            label.AddThemeConstantOverride("outline_size", outline);
    }

    public static void StyleLineEdit(LineEdit edit, int fontSize = 18)
    {
        edit.ThemeTypeVariation = "GameInput";
        edit.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        if (fontSize != Shared.GetFontSize("font_size", "GameInput"))
            edit.AddThemeFontSizeOverride("font_size", fontSize);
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
    public static Button CreateBigPanelButton(string name, string text, int? fontSize = null)
    {
        var btn = new Button
        {
            Name = name,
            Text = "",
            Flat = true,
            ThemeTypeVariation = "HudAction",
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
        if (fontSize.HasValue)
            StyleLabel(lbl, fontSize.Value);
        else
            lbl.ThemeTypeVariation = "PanelAction";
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
            ThemeTypeVariation = "HudAction",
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

    // GroupOptionButton has independent selection and hover layers. The hover
    // rim can be drawn over a picked entry without changing its selection.
    public static Button CreateGroupOption(string name, string text, string iconPath, Color? textColor = null)
    {
        var button = CreateOptionButton(name, text, iconPath, textColor);
        var panel = button.GetNode<Control>("Visual");
        var background = panel.GetNodeOrNull<NinePatchRect>("NineBg");
        var highlight = panel.GetNodeOrNull<NinePatchRect>("NineBorder");
        if (background == null || highlight == null ||
            LocalAssets.Image("UI/CharCreation/PanelGrayscale") is not { } fill ||
            LocalAssets.Image("UI/CharCreation/CategoryPanelHighlight") is not { } picked ||
            LocalAssets.Image("UI/CharCreation/CategoryPanelBorder") is not { } rim)
            return button;

        button.ToggleMode = true;
        var hover = new NinePatchRect
        {
            Name = "HoverRim",
            Texture = rim,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        hover.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        panel.AddChild(hover);
        foreach (var layer in new[] { background, highlight, hover })
            layer.PatchMarginLeft = layer.PatchMarginRight = layer.PatchMarginTop = layer.PatchMarginBottom = 10;

        background.Texture = fill;
        background.Modulate = Shared.GetColor("option", "GamePalette");
        highlight.Texture = picked;
        highlight.Modulate = Shared.GetColor("picked", "GamePalette");
        highlight.OffsetLeft = highlight.OffsetTop = 7;
        highlight.OffsetRight = highlight.OffsetBottom = -7;
        highlight.Visible = false;
        button.Toggled += active => highlight.Visible = active;
        button.MouseEntered += () => hover.Visible = !button.Disabled;
        button.MouseExited += () => hover.Visible = false;
        return button;
    }

    public static void SetOptionSelected(Button btn, bool selected)
    {
        if (btn.ToggleMode)
        {
            btn.ButtonPressed = selected;
            return;
        }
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
            ThemeTypeVariation = "HudAction",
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

    public static PanelContainer CreateStatPanel() => new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore,
        ThemeTypeVariation = "GameStat",
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
    };

    public static PanelContainer CreateInnerPill(string text, Color? textColor = null, int fontSize = 15)
    {
        var pc = CreateStatPanel();
        var lbl = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        StyleLabel(lbl, fontSize, textColor ?? new Color(0.88f, 0.90f, 0.98f), outline: 2);
        pc.AddChild(lbl);
        return pc;
    }
}
