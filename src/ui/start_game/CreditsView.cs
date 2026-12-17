using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla-style scrolling Credits screen for the main menu. Uses the same
/// UIPanel background/border/title tab geometry as the Achievements screen,
/// with a clipped auto-scrolling credits list and a Back button.
/// </summary>
public partial class CreditsView : Control
{
    public Action? BackRequested { get; set; }
    public bool AutoScroll { get; set; } = true;
    public float AutoScrollSpeed { get; set; } = 34f;

    public float ScrollOffset => _scroll?.ScrollVertical ?? 0f;
    public int MaxScroll
    {
        get
        {
            if (_scroll == null || _content == null) return 0;
            float contentHeight = Mathf.Max(_content.Size.Y, _content.GetCombinedMinimumSize().Y);
            return Mathf.Max(0, Mathf.RoundToInt(contentHeight - _scroll.Size.Y));
        }
    }

    private static readonly Color PanelBgColor = new(33f / 255f, 43f / 255f, 79f / 255f, 0.9f);
    private static readonly Color TitleBgColor = new(73f / 255f, 94f / 255f, 171f / 255f);
    private const int FullTop = 200;
    private const int FullBottomReserved = 110;

    private Control _outer = null!;
    private Control _panel = null!;
    private Control _titleHost = null!;
    private Label _titleLabel = null!;
    private Label _hintLabel = null!;
    private Label _thanksLabel = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _content = null!;
    private Button _backButton = null!;

    private float _scrollPos;
    private int _lastScrollVertical = -1;
    private string _builtLocale = string.Empty;

    private static string Loc(string key, string? fallback = null)
    {
        string value = TranslationServer.Translate(key).ToString();
        if (!string.IsNullOrEmpty(value) && value != key)
            return value;
        return fallback ?? key;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetProcess(true);

        _outer = new Control { Name = "Outer", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_outer);

        _panel = new Control { Name = "CreditsPanelBox", MouseFilter = MouseFilterEnum.Stop };
        _outer.AddChild(_panel);
        _panel.AddChild(MakeNinePatch("PanelBackground", PanelBgColor));
        _panel.AddChild(MakeNinePatch("PanelBorder", Colors.Black));

        _scroll = new ScrollContainer
        {
            Name = "CreditsScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _panel.AddChild(_scroll);

        _content = new VBoxContainer
        {
            Name = "CreditsContent",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Begin,
        };
        _content.AddThemeConstantOverride("separation", 8);
        _scroll.AddChild(_content);

        _hintLabel = new Label
        {
            Name = "CreditsScrollHint",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_hintLabel, 14, new Color("b6c5ef"), 2);
        _panel.AddChild(_hintLabel);

        _thanksLabel = new Label
        {
            Name = "CreditsThanks",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_thanksLabel, 20, new Color("ffd86b"), 3);
        _panel.AddChild(_thanksLabel);

        BuildTitle();
        BuildBackButton();

        Resized += Layout;
        VisibilityChanged += OnVisibilityChanged;
        UpdateLocalizedTexts();
        RebuildContent();
        CallDeferred(nameof(Layout));
    }

    private static NinePatchRect MakeNinePatch(string textureName, Color tint)
    {
        var node = new NinePatchRect
        {
            Texture = LocalAssets.Image("UI/" + textureName),
            Modulate = tint,
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        node.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return node;
    }

    private void BuildTitle()
    {
        _titleHost = new Control
        {
            Name = "CreditsTitlePanel",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _outer.AddChild(_titleHost);

        var bg = new NinePatchRect
        {
            Texture = LocalAssets.Image("UI/PanelBackground"),
            Modulate = TitleBgColor,
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _titleHost.AddChild(bg);

        var border = new NinePatchRect
        {
            Texture = LocalAssets.Image("UI/PanelBorder"),
            Modulate = Colors.Black,
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        border.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _titleHost.AddChild(border);

        _titleLabel = new Label
        {
            Name = "CreditsTitle",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _titleLabel.ThemeTypeVariation = "PanelAction";
        _titleLabel.AddThemeFontSizeOverride("font_size", 27);
        _titleLabel.AddThemeColorOverride("font_color", Colors.White);
        _titleLabel.AddThemeConstantOverride("outline_size", 4);
        _titleLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _titleHost.AddChild(_titleLabel);
    }

    private void BuildBackButton()
    {
        _backButton = TerrariaUiKit.CreateBigPanelButton("CreditsBackButton", Loc("Legacy.LegacyMenu.5", "Back"), 24);
        _backButton.Pressed += () => BackRequested?.Invoke();
        _outer.AddChild(_backButton);
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) return;
        UpdateLocalizedTexts();
        if (_builtLocale != TranslationServer.GetLocale())
            RebuildContent();
        ResetScroll();
        Layout();
    }

    private void UpdateLocalizedTexts()
    {
        if (_titleLabel != null)
            _titleLabel.Text = Loc("Main.Terraria3D.UI.CreditsTitle", "Credits");
        if (_hintLabel != null)
            _hintLabel.Text = Loc("Main.Terraria3D.UI.CreditsScrollHint", "Mouse wheel to scroll");
        if (_thanksLabel != null)
            _thanksLabel.Text = Loc("Main.Terraria3D.UI.CreditsThanks", "Thanks for playing!");
        if (_backButton?.GetNodeOrNull<Label>("Visual/Content/TextLabel") is { } backLabel)
            backLabel.Text = Loc("Legacy.LegacyMenu.5", "Back");
    }

    private void RebuildContent()
    {
        if (_content == null) return;
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
        _builtLocale = TranslationServer.GetLocale();

        string credits = Loc("Main.Terraria3D.UI.Credits", string.Empty);
        if (string.IsNullOrWhiteSpace(credits))
            credits = "Terraria 3D";

        string[] sections = credits.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawSection in sections)
        {
            string section = rawSection.Trim();
            if (section.Length == 0) continue;
            string[] lines = section.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var heading = new Label
            {
                Text = lines[0].Trim(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            heading.ThemeTypeVariation = "PanelAction";
            heading.AddThemeFontSizeOverride("font_size", 25);
            heading.AddThemeColorOverride("font_color", TerrariaUiKit.HoverGold);
            heading.AddThemeConstantOverride("outline_size", 3);
            _content.AddChild(heading);

            if (lines.Length > 1)
            {
                var body = new Label
                {
                    Text = string.Join("\n", lines[1..]).Trim(),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                TerrariaUiKit.StyleLabel(body, 19, Colors.White, 2);
                _content.AddChild(body);
            }

            var spacer = new Control
            {
                CustomMinimumSize = new Vector2(0, 14),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _content.AddChild(spacer);
        }
    }

    public void ResetScroll()
    {
        _scrollPos = 0f;
        if (_scroll != null)
            _scroll.ScrollVertical = 0;
        _lastScrollVertical = 0;
    }

    public void SetScrollOffsetForTest(float offset)
    {
        int max = MaxScroll;
        _scrollPos = Mathf.Clamp(offset, 0, max);
        if (_scroll != null)
            _scroll.ScrollVertical = Mathf.RoundToInt(_scrollPos);
        _lastScrollVertical = _scroll?.ScrollVertical ?? 0;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _scroll == null) return;
        int current = _scroll.ScrollVertical;
        if (current != _lastScrollVertical)
        {
            // User wheel/drag input moved the scroll position.
            _scrollPos = current;
            _lastScrollVertical = current;
        }
        if (!AutoScroll) return;
        int max = MaxScroll;
        if (max <= 0) return;
        if (_scrollPos >= max)
        {
            _lastScrollVertical = current;
            return;
        }
        _scrollPos = Mathf.Min(max, _scrollPos + AutoScrollSpeed * (float)delta);
        int target = Mathf.RoundToInt(_scrollPos);
        if (target != current)
        {
            _scroll.ScrollVertical = target;
            _lastScrollVertical = target;
        }
    }

    private void Layout()
    {
        if (_outer == null || _panel == null) return;
        var view = Size;
        if (view.X <= 0 || view.Y <= 0) return;
        float width = Mathf.Clamp(view.X * 0.8f, 700f, 900f);
        if (width > view.X - 16) width = Mathf.Max(280, view.X - 16);
        float top = Mathf.Min(FullTop, Mathf.Max(72, view.Y - 280));
        float outerHeight = Mathf.Max(240, view.Y - top);
        _outer.Position = new Vector2((view.X - width) * 0.5f, top);
        _outer.Size = new Vector2(width, outerHeight);

        float panelHeight = Mathf.Max(132, outerHeight - FullBottomReserved);
        _panel.Position = Vector2.Zero;
        _panel.Size = new Vector2(width, panelHeight);

        float margin = 30f;
        _scroll.Position = new Vector2(margin, 34f);
        _scroll.Size = new Vector2(Mathf.Max(40, width - margin * 2), Mathf.Max(32, panelHeight - 118f));
        _thanksLabel.Position = new Vector2(20, panelHeight - 76f);
        _thanksLabel.Size = new Vector2(width - 40, 26f);
        _hintLabel.Position = new Vector2(20, panelHeight - 44f);
        _hintLabel.Size = new Vector2(width - 40, 20f);

        float titleWidth = _titleLabel != null ? Mathf.Max(180, _titleLabel.GetMinimumSize().X + 52) : 220;
        titleWidth = Mathf.Min(titleWidth, width - 20);
        _titleHost.Position = new Vector2((width - titleWidth) * 0.5f, -33);
        _titleHost.Size = new Vector2(titleWidth, 46);

        float backWidth = Mathf.Max(160, width * 0.5f - 10);
        _backButton.Position = new Vector2((width - backWidth) * 0.5f, outerHeight - 56);
        _backButton.Size = new Vector2(backWidth, 50);
    }
}
