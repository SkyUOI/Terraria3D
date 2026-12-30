using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla main-menu footer (Main.cs:46092-46100, 46261-46326):
/// DrawVersionNumber at logical x=10, top = logicalH - 63 (with upBump 32) using
/// Mouse_Text and DrawSocialMediaButtons with TitleLinkButtons at
/// centered (18 + 30*i, logicalH - 26), scaled by PreDrawMenu UIScale.
/// Current 1.4.5.8 LinkButtonsInitializer has 8 links including Bluesky (column 4).
/// Hover renders TitleLinkButton.DrawTooltip via MouseText_DrawItemTooltip: rare=8
/// yellow name, opaque Inventory_Back13 box Color(23,25,81,255)*0.925f and Mouse_Text 18.
/// </summary>
public partial class MenuFooter : Control
{
    private const int FrameWidth = 30;
    private const int FrameHeight = 26;
    private const int DrawWidth = 29;
    private const int DrawHeight = 25;
    private const int IconSpacing = 30;
    private const int FirstIconCenterX = 18;
    private const int IconCenterFromBottom = 26;
    private const int VersionX = 10;
    private const int VersionUpBump = 32;
    private const int VersionFontSize = 25; // calibrated Mouse_Text footer size matching reference Menu.png
    private const int ToolTipDistance = 6;

    private static readonly (string Id, string TooltipKey, string Url, int Column)[] Links =
    [
        ("Discord", "Main.TitleLinks.Discord", "https://discord.gg/terraria", 0),
        ("Instagram", "Main.TitleLinks.Instagram", "https://www.instagram.com/terraria_logic/", 1),
        ("Reddit", "Main.TitleLinks.Reddit", "https://www.reddit.com/r/Terraria/", 2),
        ("Twitter", "Main.TitleLinks.Twitter", "https://twitter.com/Terraria_Logic", 3),
        ("Bluesky", "Main.TitleLinks.Bluesky", "https://bsky.app/profile/terraria.bsky.social", 4),
        ("Forums", "Main.TitleLinks.Forums", "https://forums.terraria.org/index.php", 5),
        ("Merch", "Main.TitleLinks.Merch", "https://terraria.org/store", 6),
        ("Wiki", "Main.TitleLinks.Wiki", "https://terraria.wiki.gg/", 7),
    ];

    private static readonly Color TooltipNameColor = new(1f, 1f, 10f / 255f, 1f);
    private static readonly Color TooltipBackColor = new Color(23 / 255f, 25 / 255f, 81 / 255f, 1f) * 0.925f;

    public string VersionText { get; set; } = StartGame.TitleVersionText;
    public bool SuppressExternalLinksForTest { get; set; }
    public bool SuppressLiveHoverForTest { get; set; }
    public string LastOpenedLinkForTest { get; private set; } = string.Empty;
    public int LastHoveredLinkIndexForTest { get; private set; } = -1;

    private readonly List<TextureButton> _buttons = new();
    private Label? _versionLabel;
    private Control? _tooltipRoot;
    private NinePatchRect? _tooltipBg;
    private Label? _tooltipLabel;
    private int _hoveredLink = -1;
    private Vector2 _lastSize = new(-1, -1);
    private float _lastMenuColorR = -1f;
    private Vector2 _lastHoverMouse = new(-1, -1);

    public override void _Ready()
    {
        Name = "MenuFooter";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Build();
        LayoutFooter();
    }

    public override void _Process(double delta)
    {
        if (Size != _lastSize)
        {
            _lastSize = Size;
            LayoutFooter();
        }
        if (GetParent() is StartGame start)
        {
            if (start.UIManager != null)
            {
                bool shouldBeVisible = start.UIManager.CurrentPanel == UIManager.MenuPanel.Main;
                if (Visible != shouldBeVisible) Visible = shouldBeVisible;
            }
            float menu = (1f + start.MenuColor.R) * 0.5f;
            if (!Mathf.IsEqualApprox(menu, _lastMenuColorR))
            {
                _lastMenuColorR = menu;
                _versionLabel?.AddThemeColorOverride("font_color", new Color(menu, menu, menu, 1f));
            }
        }
        if (SuppressLiveHoverForTest) return;
        if (!Visible)
        {
            if (_hoveredLink != -1) SetHoveredLink(-1, Vector2.Zero);
            return;
        }
        Vector2 mousePhysical = GetViewport().GetMousePosition();
        int hover = -1;
        for (int i = 0; i < _buttons.Count; i++)
        {
            var b = _buttons[i];
            Rect2 rect = new(b.Position, b.Size * b.Scale);
            if (rect.HasPoint(mousePhysical))
            {
                hover = i;
                break;
            }
        }
        if (hover == -1 && _hoveredLink == -1) return;
        float ui = StartGame.ComputeUiScale(Size);
        Vector2 mouseLogical = mousePhysical / Mathf.Max(1f, ui);
        if (hover != _hoveredLink || mouseLogical != _lastHoverMouse)
        {
            _lastHoverMouse = mouseLogical;
            SetHoveredLink(hover, mouseLogical);
        }
    }

    private void Build()
    {
        var sheet = LocalAssets.Image("UI/TitleLinkButtons");
        if (sheet != null)
        {
            for (int i = 0; i < Links.Length; i++)
            {
                var link = Links[i];
                int column = link.Column;
                var normal = new AtlasTexture
                {
                    Atlas = sheet,
                    Region = new Rect2(column * FrameWidth, 0, DrawWidth, DrawHeight),
                };
                var selected = new AtlasTexture
                {
                    Atlas = sheet,
                    Region = new Rect2(column * FrameWidth, FrameHeight, DrawWidth, DrawHeight),
                };
                var button = new TextureButton
                {
                    Name = "TitleLink_" + link.Id,
                    TextureNormal = normal,
                    TextureHover = selected,
                    TexturePressed = selected,
                    TextureFocused = selected,
                    TextureFilter = TextureFilterEnum.Nearest,
                    MouseDefaultCursorShape = CursorShape.PointingHand,
                    // Native tooltip disabled: TitleLinkButton.DrawTooltip draws vanilla MouseText tooltip.
                    TooltipText = "",
                    FocusMode = FocusModeEnum.None,
                    MouseFilter = MouseFilterEnum.Stop,
                };
                button.SetMeta("link_url", link.Url);
                button.SetMeta("link_tooltip_key", link.TooltipKey);
                button.SetMeta("link_frame_column", column);
                button.Pressed += () => OpenLink(link.Url);
                AddChild(button);
                _buttons.Add(button);
            }
        }

        _versionLabel = new Label
        {
            Name = "FooterVersion",
            Text = VersionText,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        _versionLabel.AddThemeFontSizeOverride("font_size", VersionFontSize);
        _versionLabel.AddThemeColorOverride("font_color", Colors.White);
        _versionLabel.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.75f));
        _versionLabel.AddThemeConstantOverride("outline_size", 2);
        AddChild(_versionLabel);

        // TitleLinkButton.DrawTooltip -> Main.MouseText_DrawItemTooltip fake item rare=8.
        _tooltipRoot = new Control
        {
            Name = "TitleLinkVanillaTooltip",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 10,
            Position = Vector2.Zero,
            Scale = Vector2.One,
        };
        AddChild(_tooltipRoot);
        _tooltipBg = new NinePatchRect
        {
            Name = "TooltipBackground",
            Texture = LocalAssets.Image("Inventory_Back13"),
            TextureFilter = TextureFilterEnum.Nearest,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            Modulate = TooltipBackColor,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _tooltipRoot.AddChild(_tooltipBg);
        _tooltipLabel = new Label
        {
            Name = "TooltipName",
            Text = "",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        TerrariaUiKit.StyleLabel(_tooltipLabel, 18, TooltipNameColor, outline: 2);
        _tooltipLabel.AddThemeColorOverride("font_color", TooltipNameColor);
        _tooltipRoot.AddChild(_tooltipLabel);
    }

    private void LayoutFooter()
    {
        float ui = StartGame.ComputeUiScale(Size);
        float logicalHeight = Size.Y / Mathf.Max(1f, ui);
        int count = _buttons.Count;
        for (int i = 0; i < count; i++)
        {
            var button = _buttons[i];
            float cx = (FirstIconCenterX + IconSpacing * i) * ui;
            float cy = (logicalHeight - IconCenterFromBottom) * ui;
            button.Scale = new Vector2(ui, ui);
            button.Position = new Vector2(
                cx - DrawWidth * ui * 0.5f,
                cy - DrawHeight * ui * 0.5f).Round();
            button.Size = new Vector2(DrawWidth, DrawHeight);
        }
        if (_versionLabel != null)
        {
            // Vanilla DrawVersionNumber(color, upBump=32): top =
            // logicalH - 2*origin.Y(29/2) - 2 - 32 = logicalH - 63.
            _versionLabel.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(VersionFontSize * ui));
            _versionLabel.AddThemeConstantOverride("outline_size", Mathf.Max(1, Mathf.RoundToInt(2f * ui)));
            _versionLabel.Position = new Vector2(VersionX * ui, Size.Y - 76f * ui);
            _versionLabel.Size = new Vector2(260f * ui, 36f * ui);
        }
        if (_tooltipRoot != null)
            _tooltipRoot.Scale = new Vector2(ui, ui);
    }

    private void SetHoveredLink(int index, Vector2 mouseLogical)
    {
        if (index < 0 || index >= _buttons.Count || index >= Links.Length)
        {
            _hoveredLink = -1;
            LastHoveredLinkIndexForTest = -1;
            if (_tooltipRoot != null) _tooltipRoot.Visible = false;
            return;
        }
        ShowLinkTooltip(index, mouseLogical);
    }

    private void ShowLinkTooltip(int index, Vector2 mouseLogical)
    {
        if (index < 0 || index >= Links.Length || _tooltipRoot == null ||
            _tooltipBg == null || _tooltipLabel == null) return;
        _hoveredLink = index;
        LastHoveredLinkIndexForTest = index;

        float ui = StartGame.ComputeUiScale(Size);
        float logicalScreenW = Size.X / Mathf.Max(1f, ui);
        float logicalScreenH = Size.Y / Mathf.Max(1f, ui);

        string text = Tr(Links[index].TooltipKey);
        _tooltipLabel.Text = text;
        _tooltipLabel.ResetSize();
        float textW = _tooltipLabel.Size.X;
        float textH = _tooltipLabel.Size.Y;

        // Main.MouseTextInner: X = mouseX + 14, Y = mouseY + 14.
        // MouseText_DrawItemTooltip: X/Y += toolTipDistance 6; opaque box X += 8, Y += 2.
        float x = mouseLogical.X + 14f + ToolTipDistance + 8f;
        float y = mouseLogical.Y + 14f + ToolTipDistance + 2f;
        if (x + textW + 18f > logicalScreenW)
            x = logicalScreenW - textW - 18f;
        if (y + textH + 18f > logicalScreenH)
            y = logicalScreenH - textH - 18f;
        float px = Mathf.Round(x);
        float py = Mathf.Round(y);

        // Panel: Utils.DrawInvBG at (X - 14, Y - 9, textW + 28, textH + 13).
        float panelW = (int)textW + 28f;
        float panelH = (int)textH + 13f;
        float panelX = px - 14f;
        float panelY = py - 9f;
        _tooltipLabel.Position = new Vector2(px, py);
        _tooltipBg.Position = new Vector2(panelX, panelY);
        _tooltipBg.Size = new Vector2(panelW, panelH);
        _tooltipRoot.Scale = new Vector2(ui, ui);
        _tooltipRoot.Visible = true;
    }

    public void ShowLinkTooltipForTest(int index, Vector2 logicalMouse)
    {
        SuppressLiveHoverForTest = true;
        ShowLinkTooltip(index, logicalMouse);
    }

    public void HideLinkTooltipForTest()
    {
        SuppressLiveHoverForTest = true;
        SetHoveredLink(-1, Vector2.Zero);
    }

    private void OpenLink(string url)
    {
        LastOpenedLinkForTest = url;
        if (!SuppressExternalLinksForTest)
            OS.ShellOpen(url);
    }

    public int LinkButtonCountForTest => _buttons.Count;
    public string LinkUrlForTest(int index) =>
        index >= 0 && index < _buttons.Count ? _buttons[index].GetMeta("link_url").AsString() : string.Empty;
    public string LinkTooltipForTest(int index) =>
        index >= 0 && index < _buttons.Count
            ? Tr(_buttons[index].GetMeta("link_tooltip_key").AsString()) : string.Empty;
    public string LinkNativeTooltipForTest(int index) =>
        index >= 0 && index < _buttons.Count ? _buttons[index].TooltipText : string.Empty;
    public string LinkNameForTest(int index) =>
        index >= 0 && index < _buttons.Count ? _buttons[index].Name : string.Empty;
    public Vector2 LinkCenterForTest(int index)
    {
        if (index < 0 || index >= _buttons.Count) return Vector2.Zero;
        var button = _buttons[index];
        return button.Position + button.Size * button.Scale * 0.5f;
    }
    public Rect2 VersionRectForTest => _versionLabel?.GetRect() ?? new Rect2();
    public string VersionTextForTest => _versionLabel?.Text ?? string.Empty;

    public bool TooltipVisibleForTest => _tooltipRoot?.Visible ?? false;
    public string TooltipTextForTest => _tooltipLabel?.Text ?? string.Empty;
    public Color TooltipNameColorForTest => _tooltipLabel?.GetThemeColor("font_color") ?? Colors.Transparent;
    public Color TooltipBackgroundColorForTest => _tooltipBg?.Modulate ?? Colors.Transparent;
    public string TooltipBackgroundTexturePathForTest => _tooltipBg?.Texture?.ResourcePath ?? string.Empty;
    public Rect2 TooltipPanelRectForTest
    {
        get
        {
            if (_tooltipRoot == null || _tooltipBg == null) return new Rect2();
            float ui = StartGame.ComputeUiScale(Size);
            return new Rect2(_tooltipRoot.Position + _tooltipBg.Position * ui, _tooltipBg.Size * ui);
        }
    }
    public Rect2 TooltipPanelLogicalRectForTest =>
        _tooltipBg != null && _tooltipRoot != null
            ? new Rect2(_tooltipBg.Position, _tooltipBg.Size) : new Rect2();
    public Vector2 TooltipLabelLogicalPositionForTest => _tooltipLabel?.Position ?? Vector2.Zero;
    public int HoveredLinkIndexForTest => _hoveredLink;
}
