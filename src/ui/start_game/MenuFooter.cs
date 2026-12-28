using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla main-menu footer (Main.cs:46092-46100, 46261-46326): localized version label at
/// bottom-left plus the TitleLinkButtons social link icon row. Reference Menu.png (v1.4.4.9)
/// shows the seven pre-Bluesky icons (Discord/Instagram/Reddit/Twitter/Forums/Merch/Wiki);
/// each icon uses the 30x26 frame normal/gold-hover rows from UI/TitleLinkButtons.png and is
/// centered at (18 + 30*i, screenHeight - 26) with a real URL click handler.
/// </summary>
public partial class MenuFooter : Control
{
    private const int SheetColumns = 8;
    private const int SheetRows = 2;
    private const int FrameWidth = 30;
    private const int FrameHeight = 26;
    private const int DrawWidth = 29;
    private const int DrawHeight = 25;
    private const int IconSpacing = 30;
    private const int FirstIconCenterX = 18;
    private const int IconCenterFromBottom = 26;

    private static readonly (string Id, string TooltipKey, string Url, int Column)[] Links =
    [
        ("Discord", "Main.TitleLinks.Discord", "https://discord.gg/terraria", 0),
        ("Instagram", "Main.TitleLinks.Instagram", "https://www.instagram.com/terraria_logic/", 1),
        ("Reddit", "Main.TitleLinks.Reddit", "https://www.reddit.com/r/Terraria/", 2),
        ("Twitter", "Main.TitleLinks.Twitter", "https://twitter.com/Terraria_Logic", 3),
        ("Forums", "Main.TitleLinks.Forums", "https://forums.terraria.org/index.php", 5),
        ("Merch", "Main.TitleLinks.Merch", "https://terraria.org/store", 6),
        ("Wiki", "Main.TitleLinks.Wiki", "https://terraria.wiki.gg/", 7),
    ];

    public string VersionText { get; set; } = "v0.1.0";
    public bool SuppressExternalLinksForTest { get; set; }
    public string LastOpenedLinkForTest { get; private set; } = string.Empty;

    private readonly List<TextureButton> _buttons = new();
    private Label? _versionLabel;
    private Vector2 _lastSize;

    public override void _Ready()
    {
        Name = "MenuFooter";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Build();
        LayoutFooter();
        _lastSize = Size;
    }

    public override void _Process(double delta)
    {
        if (Size != _lastSize)
        {
            _lastSize = Size;
            LayoutFooter();
        }
        if (GetParent() is StartGame start && start.UIManager != null)
            Visible = start.UIManager.CurrentPanel == UIManager.MenuPanel.Main;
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
                    TooltipText = Tr(link.TooltipKey),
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
        _versionLabel.AddThemeFontSizeOverride("font_size", 25);
        _versionLabel.AddThemeColorOverride("font_color", Colors.White);
        AddChild(_versionLabel);
    }

    private void LayoutFooter()
    {
        int count = _buttons.Count;
        for (int i = 0; i < count; i++)
        {
            var button = _buttons[i];
            float cx = FirstIconCenterX + IconSpacing * i;
            float cy = Size.Y - IconCenterFromBottom;
            button.Position = new Vector2(cx - DrawWidth * 0.5f, cy - DrawHeight * 0.5f).Round();
            button.Size = new Vector2(DrawWidth, DrawHeight);
        }
        if (_versionLabel != null)
        {
            // Reference Menu.png: version text sits above the icon row, left aligned at x~12.
            _versionLabel.Position = new Vector2(10f, Size.Y - 73f).Round();
            _versionLabel.Size = new Vector2(220f, 36f);
        }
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
        index >= 0 && index < _buttons.Count ? _buttons[index].TooltipText : string.Empty;
    public string LinkNameForTest(int index) =>
        index >= 0 && index < _buttons.Count ? _buttons[index].Name : string.Empty;
    public Vector2 LinkCenterForTest(int index)
    {
        if (index < 0 || index >= _buttons.Count) return Vector2.Zero;
        var button = _buttons[index];
        return button.Position + button.Size * 0.5f;
    }
    public Rect2 VersionRectForTest => _versionLabel?.GetRect() ?? new Rect2();
    public string VersionTextForTest => _versionLabel?.Text ?? string.Empty;
}
