using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.achievements;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Vanilla 1.4.5.8 UIAchievementsMenu / UIAchievementListItem recreation.
/// Used full-screen by the main menu Achievements panel and in a compact form
/// inside the in-game Settings modal. All sprites are copied from
/// vanilla-resource/Images/UI at authoring time into resources/images/UI.
/// </summary>
public partial class AchievementsPanelView : Control
{
    public bool CompactMode { get; set; }
    public bool ShowTitleTab { get; set; } = true;
    public bool ShowBackButton { get; set; } = true;
    public Action? BackRequested { get; set; }

    private const int FullTop = 220;
    private const int FullBottomReserved = 110;

    private Control _outer = null!;
    private Control _panel = null!;
    private NinePatchRect? _panelBg;
    private NinePatchRect? _panelBorder;
    private Control? _titleHost;
    private NinePatchRect? _titleBg;
    private NinePatchRect? _titleBorder;
    private Label? _titleLabel;
    private Button? _backButton;
    private Control _categoryRow = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;
    private Label _tooltip = null!;
    private Texture2D? _categorySheet;
    private readonly List<TextureButton> _categoryButtons = new();
    private readonly bool[] _categoryOn = [true, true, true, true];
    private readonly Dictionary<string, AchievementCard> _cards = new(StringComparer.Ordinal);

    private static readonly Color PanelBgColor = new(33f / 255f, 43f / 255f, 79f / 255f, 0.8f);
    private static readonly Color TitleBgColor = new(73f / 255f, 94f / 255f, 171f / 255f);

    private static string Loc(string key, string? fallback = null)
    {
        string value = TranslationServer.Translate(key).ToString();
        if (!string.IsNullOrEmpty(value) && value != key)
            return value;
        return fallback ?? key;
    }

    private static string AchievementKey(string id, string suffix) =>
        $"Main.Terraria3D.Achievement.{id}.{suffix}";

    public static string AchievementNameText(string id, AchievementData data) =>
        Loc($"Main.Achievements.{id}_Name", Loc(AchievementKey(id, "Name"), data.Name));

    public static string AchievementDescriptionText(string id, AchievementData data) =>
        Loc($"Main.Achievements.{id}_Description", Loc(AchievementKey(id, "Description"), data.Description));

    public static string CategoryLabel(int category) => category switch
    {
        0 => Loc("Main.Achievements.SlayerCategory", Loc("Main.Terraria3D.Category.Slayer")),
        1 => Loc("Main.Achievements.CollectorCategory", Loc("Main.Terraria3D.Category.Collector")),
        2 => Loc("Main.Achievements.ExplorerCategory", Loc("Main.Terraria3D.Category.Explorer")),
        3 => Loc("Main.Achievements.ChallengerCategory", Loc("Main.Terraria3D.Category.Challenger")),
        _ => Loc("Main.Achievements.NoCategory", Loc("Main.Terraria3D.Category.General")),
    };

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetProcess(false);

        _outer = new Control { Name = "Outer", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_outer);

        _panel = new Control { Name = "AchievementsPanelBox", MouseFilter = MouseFilterEnum.Stop };
        _outer.AddChild(_panel);

        if (!CompactMode)
        {
            _panelBg = MakeNinePatch("PanelBackground", PanelBgColor);
            _panelBorder = MakeNinePatch("PanelBorder", Colors.Black);
            _panel.AddChild(_panelBg);
            _panel.AddChild(_panelBorder);
        }

        BuildCategoryRow();
        BuildList();
        if (ShowTitleTab)
            BuildTitle();
        if (ShowBackButton)
            BuildBackButton();

        _tooltip = new Label
        {
            Name = "AchievementCategoryTooltip",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 20,
        };
        TerrariaUiKit.StyleLabel(_tooltip, 17, Colors.White, 3);
        AddChild(_tooltip);

        Resized += Layout;
        VisibilityChanged += OnVisibilityChanged;
        Refresh();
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

    private void BuildCategoryRow()
    {
        _categoryRow = new Control
        {
            Name = "AchievementCategories",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _panel.AddChild(_categoryRow);
        _categorySheet = LocalAssets.Image("UI/Achievement_Categories");
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            var button = new TextureButton
            {
                Name = $"CategoryToggle_{i}",
                Position = new Vector2(8 + i * 36, 0),
                Size = new Vector2(32, 32),
                IgnoreTextureSize = true,
                StretchMode = TextureButton.StretchModeEnum.Scale,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                TextureNormal = CategoryAtlas(i, 0),
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            button.SetMeta("category_index", i);
            button.SetMeta("is_on", true);
            button.Pressed += () => ToggleCategory(index);
            button.MouseEntered += () => ShowCategoryTooltip(index);
            button.MouseExited += HideCategoryTooltip;
            _categoryRow.AddChild(button);
            _categoryButtons.Add(button);
        }
    }

    private Texture2D? CategoryAtlas(int category, int row)
    {
        if (_categorySheet == null)
            return null;
        return new AtlasTexture
        {
            Atlas = _categorySheet,
            Region = new Rect2(category * 34, row * 34, 32, 32),
            FilterClip = true,
        };
    }

    private void ToggleCategory(int index)
    {
        if (index < 0 || index >= 4)
            return;
        _categoryOn[index] = !_categoryOn[index];
        var button = _categoryButtons[index];
        button.TextureNormal = CategoryAtlas(index, _categoryOn[index] ? 0 : 1);
        button.SetMeta("is_on", _categoryOn[index]);
        ApplyFilter();
    }

    private void BuildList()
    {
        _scroll = new ScrollContainer
        {
            Name = "AchievementsScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _panel.AddChild(_scroll);
        _list = new VBoxContainer
        {
            Name = "AchievementsList",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _list.AddThemeConstantOverride("separation", 5);
        _scroll.AddChild(_list);
    }

    private void BuildTitle()
    {
        _titleHost = new Control
        {
            Name = "AchievementsTitlePanel",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _outer.AddChild(_titleHost);
        _titleBg = new NinePatchRect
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
        _titleBg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _titleHost.AddChild(_titleBg);
        _titleBorder = new NinePatchRect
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
        _titleBorder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _titleHost.AddChild(_titleBorder);
        _titleLabel = new Label
        {
            Name = "AchievementTitle",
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
        _backButton = TerrariaUiKit.CreateBigPanelButton("AchievementBackButton", Loc("Main.UI.Back", "Back"), 24);
        _backButton.Pressed += () => BackRequested?.Invoke();
        _outer.AddChild(_backButton);
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
            return;
        UpdateStaticTexts();
        Refresh();
    }

    private void UpdateStaticTexts()
    {
        if (_titleLabel != null)
            _titleLabel.Text = Loc("Main.UI.Achievements", Loc("Main.Terraria3D.UI.Achievements", "Achievements"));
        if (_backButton?.GetNodeOrNull<Label>("Visual/Content/TextLabel") is { } backLabel)
            backLabel.Text = Loc("Main.UI.Back", "Back");
    }

    /// <summary>Rebuild the sorted achievement cards from the current unlock state.</summary>
    public void Refresh()
    {
        if (_list == null)
            return;
        foreach (Node child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }
        _cards.Clear();

        var entries = AchievementRegistry.Data
            .Select(kv => (kv.Key, Data: kv.Value, Unlocked: AchievementManager.IsUnlocked(kv.Key)))
            .OrderByDescending(e => e.Unlocked)
            .ThenBy(e => e.Key, StringComparer.Ordinal)
            .ToList();

        foreach (var entry in entries)
        {
            var card = new AchievementCard();
            card.Configure(entry.Key, entry.Data, entry.Unlocked, CompactMode);
            card.Name = $"Achievement_{entry.Key}";
            card.SetMeta("achievement_id", entry.Key);
            card.SetMeta("unlocked", entry.Unlocked);
            card.SetMeta("icon_index", AchievementManager.GetIconIndex(entry.Key));
            card.SetMeta("category_index", (int)entry.Data.Category);
            _list.AddChild(card);
            _cards[entry.Key] = card;
        }
        ApplyFilter();
        CallDeferred(nameof(Layout));
    }

    private void ApplyFilter()
    {
        foreach (var card in _cards.Values)
        {
            int category = (int)card.Category;
            bool enabled = category >= 0 && category < 4 && _categoryOn[category];
            card.Visible = enabled;
        }
        _list.QueueSort();
    }

    private void ShowCategoryTooltip(int index)
    {
        _tooltip.Text = CategoryLabel(index);
        _tooltip.Visible = true;
        _tooltip.ResetSize();
        SetProcess(true);
    }

    private void HideCategoryTooltip()
    {
        _tooltip.Visible = false;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (_tooltip.Visible)
        {
            var pos = GetLocalMousePosition() + new Vector2(16, 16);
            pos.X = Mathf.Min(pos.X, Mathf.Max(0, Size.X - _tooltip.Size.X - 4));
            pos.Y = Mathf.Min(pos.Y, Mathf.Max(0, Size.Y - _tooltip.Size.Y - 4));
            _tooltip.Position = pos;
        }
    }

    private void Layout()
    {
        if (_outer == null || _panel == null)
            return;
        var view = Size;
        if (view.X <= 0 || view.Y <= 0)
            return;

        if (CompactMode)
        {
            _outer.Position = Vector2.Zero;
            _outer.Size = view;
            _panel.Position = Vector2.Zero;
            _panel.Size = view;
            _categoryRow.Position = new Vector2(0, 2);
            _categoryRow.Size = new Vector2(view.X, 32);
            _scroll.Position = new Vector2(0, 40);
            _scroll.Size = new Vector2(view.X, Mathf.Max(24, view.Y - 40));
            return;
        }

        float width = Mathf.Clamp(view.X * 0.8f, 700f, 900f);
        if (width > view.X - 16)
            width = Mathf.Max(280, view.X - 16);
        float top = Mathf.Min(FullTop, Mathf.Max(72, view.Y - 280));
        float outerHeight = Mathf.Max(240, view.Y - top);
        _outer.Position = new Vector2((view.X - width) * 0.5f, top);
        _outer.Size = new Vector2(width, outerHeight);

        float panelHeight = Mathf.Max(132, outerHeight - FullBottomReserved);
        _panel.Position = Vector2.Zero;
        _panel.Size = new Vector2(width, panelHeight);
        _categoryRow.Position = new Vector2(0, 10);
        _categoryRow.Size = new Vector2(width, 32);
        _scroll.Position = new Vector2(0, 50);
        _scroll.Size = new Vector2(width, Mathf.Max(32, panelHeight - 50));

        if (_titleHost != null)
        {
            float titleWidth = _titleLabel != null ? Mathf.Max(180, _titleLabel.GetMinimumSize().X + 52) : 220;
            titleWidth = Mathf.Min(titleWidth, width - 20);
            _titleHost.Position = new Vector2((width - titleWidth) * 0.5f, -33);
            _titleHost.Size = new Vector2(titleWidth, 46);
        }
        if (_backButton != null)
        {
            float backWidth = Mathf.Max(160, width * 0.5f - 10);
            _backButton.Position = new Vector2((width - backWidth) * 0.5f, outerHeight - 56);
            _backButton.Size = new Vector2(backWidth, 50);
        }
    }
}

/// <summary>
/// One UIAchievementListItem: tinted UIPanel background/border, 64x64 icon framed by
/// Achievement_Borders, category icon, and the two sliced inner panel strips used
/// for the title and description rows.
/// </summary>
public partial class AchievementCard : Control
{
    public string AchievementId { get; private set; } = "";
    public AchievementData Data { get; private set; } = null!;
    public bool Unlocked { get; private set; }
    public bool Compact { get; private set; }
    public AchievementCategory Category => Data?.Category ?? AchievementCategory.None;

    private NinePatchRect _bg = null!;
    private NinePatchRect _border = null!;
    private TextureRect _icon = null!;
    private TextureRect _iconBorder = null!;
    private TextureRect _categoryIcon = null!;
    private Label _nameLabel = null!;
    private Label _descLabel = null!;
    private AtlasTexture? _iconAtlas;
    private bool _hovered;
    private const int CardHeight = 82;

    private static readonly Color BgNormal = new(26f / 255f, 40f / 255f, 89f / 255f, 0.8f);
    private static readonly Color BgHover = new(46f / 255f, 60f / 255f, 119f / 255f);
    private static readonly Color BorderNormal = new(13f / 255f, 20f / 255f, 44f / 255f, 0.8f);
    private static readonly Color BorderHover = new(20f / 255f, 30f / 255f, 56f / 255f);
    private static readonly Color Gold = new(1f, 215f / 255f, 0f);
    private static readonly Color Silver = new(192f / 255f, 192f / 255f, 192f / 255f);
    private static readonly Color DarkGray = new(169f / 255f, 169f / 255f, 169f / 255f);
    private static readonly Color InnerTint = new(128f / 255f, 128f / 255f, 128f / 255f);

    public void Configure(string id, AchievementData data, bool unlocked, bool compact)
    {
        AchievementId = id;
        Data = data;
        Unlocked = unlocked;
        Compact = compact;
        CustomMinimumSize = new Vector2(0, CardHeight);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Arrow;
    }

    public override void _Ready()
    {
        _bg = new NinePatchRect
        {
            Name = "Background",
            Texture = LocalAssets.Image("UI/PanelBackground"),
            Modulate = BgNormal,
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
            ShowBehindParent = true,
        };
        _bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_bg);
        _border = new NinePatchRect
        {
            Name = "Border",
            Texture = LocalAssets.Image("UI/PanelBorder"),
            Modulate = BorderNormal,
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
            ShowBehindParent = true,
        };
        _border.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_border);

        int iconIndex = AchievementManager.GetIconIndex(AchievementId);
        var sheet = LocalAssets.Image("UI/Achievements");
        _iconAtlas = new AtlasTexture { FilterClip = true, Atlas = sheet };
        UpdateIconFrame(iconIndex);
        _icon = new TextureRect
        {
            Name = "Icon",
            Texture = _iconAtlas,
            Position = new Vector2(6, 10),
            Size = new Vector2(64, 64),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_icon);
        _iconBorder = new TextureRect
        {
            Name = "IconBorder",
            Texture = LocalAssets.Image("UI/Achievement_Borders"),
            Position = new Vector2(2, 6),
            Size = new Vector2(72, 72),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_iconBorder);

        var categories = LocalAssets.Image("UI/Achievement_Categories");
        int category = Mathf.Clamp((int)Category, 0, 3);
        _categoryIcon = new TextureRect
        {
            Name = "CategoryIcon",
            Texture = categories != null
                ? new AtlasTexture
                {
                    Atlas = categories,
                    Region = new Rect2(category * 34, 0, 34, 34),
                    FilterClip = true,
                }
                : null,
            Size = new Vector2(17, 17),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_categoryIcon);

        _nameLabel = new Label
        {
            Name = "NameLabel",
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_nameLabel, 17, Colors.White, 2);
        AddChild(_nameLabel);

        _descLabel = new Label
        {
            Name = "DescriptionLabel",
            VerticalAlignment = VerticalAlignment.Top,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_descLabel, 15, Colors.White, 2);
        AddChild(_descLabel);

        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
        Resized += LayoutContent;
        _nameLabel.Text = AchievementsPanelView.AchievementNameText(AchievementId, Data);
        _descLabel.Text = AchievementsPanelView.AchievementDescriptionText(AchievementId, Data);
        ApplyColors();
        LayoutContent();
        CallDeferred(nameof(LayoutContent));
    }

    private void UpdateIconFrame(int iconIndex)
    {
        if (_iconAtlas == null)
            return;
        int x = iconIndex % 8 * 66;
        int y = iconIndex / 8 * 66;
        if (!Unlocked)
            x += 528;
        _iconAtlas.Region = new Rect2(x, y, 64, 64);
    }

    private void OnMouseEntered()
    {
        _hovered = true;
        ApplyColors();
        QueueRedraw();
    }

    private void OnMouseExited()
    {
        _hovered = false;
        ApplyColors();
        QueueRedraw();
    }

    private void ApplyColors()
    {
        _bg.Modulate = _hovered ? BgHover : BgNormal;
        _border.Modulate = _hovered ? BorderHover : BorderNormal;
        Color title = Unlocked ? Gold : Silver;
        title = title.Lerp(Colors.White, _hovered ? 0.5f : 0f);
        Color desc = Unlocked ? Silver : DarkGray;
        desc = desc.Lerp(Colors.White, _hovered ? 1f : 0f);
        _nameLabel.AddThemeColorOverride("font_color", title);
        _descLabel.AddThemeColorOverride("font_color", desc);
        _categoryIcon.Modulate = _hovered ? Colors.White : Silver;
    }

    private float _lastLayoutWidth = -1f;
    private string _lastLayoutLocale = string.Empty;
    private static Texture2D? _innerPanelTopTex;
    private static Texture2D? _innerPanelBottomTex;

    private void LayoutContent()
    {
        if (_icon == null)
            return;
        float width = Size.X;
        if (width <= 0)
            return;
        string locale = TranslationServer.GetLocale();
        if (Mathf.IsEqualApprox(width, _lastLayoutWidth) && locale == _lastLayoutLocale)
            return;
        _lastLayoutWidth = width;
        _lastLayoutLocale = locale;
        float textX = 82;
        float textWidth = Mathf.Max(40, width - textX - 8);
        _categoryIcon.Position = new Vector2(textX + 4, 12);
        _nameLabel.Position = new Vector2(textX + 24, 8);
        _nameLabel.Size = new Vector2(Mathf.Max(20, textWidth - 28), 24);
        _descLabel.Position = new Vector2(textX + 8, 36);
        _descLabel.Size = new Vector2(Mathf.Max(20, textWidth - 12), 36);
        string fullDescription = AchievementsPanelView.AchievementDescriptionText(AchievementId, Data);
        _descLabel.Text = FitWrapped(TerrariaUiKit.GetFont(), fullDescription, 15, _descLabel.Size.X, 2);
    }

    private static string FitWrapped(Font font, string text, int fontSize, float maxWidth, int maxLines)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 10)
            return text;
        if (!text.Contains('\n') &&
            font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            return text;
        var lines = new List<string>(maxLines + 1);
        int idx = 0;
        int len = text.Length;
        while (idx < len && lines.Count <= maxLines)
        {
            int nl = text.IndexOf('\n', idx);
            int segEnd = nl >= 0 ? nl : len;
            int segLen = segEnd - idx;
            if (segLen == 0)
            {
                lines.Add(string.Empty);
                idx = segEnd + 1;
                continue;
            }
            string segment = text.Substring(idx, segLen);
            if (font.GetStringSize(segment, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                lines.Add(segment);
                idx = nl >= 0 ? segEnd + 1 : len;
                continue;
            }
            // Binary search longest prefix that fits within maxWidth (at least 1 char)
            int lo = 1, hi = segLen;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (font.GetStringSize(text.Substring(idx, mid), HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
                    lo = mid;
                else
                    hi = mid - 1;
            }
            lines.Add(text.Substring(idx, lo));
            idx += lo;
            if (idx == segEnd && nl >= 0) idx++;
        }
        if (lines.Count <= maxLines && idx >= len)
            return text;
        string last = lines[maxLines - 1];
        if (last.Length > 1 &&
            font.GetStringSize(last + "…", HorizontalAlignment.Left, -1, fontSize).X > maxWidth)
        {
            int lo = 1, hi = last.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (font.GetStringSize(last.Substring(0, mid) + "…", HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
                    lo = mid;
                else
                    hi = mid - 1;
            }
            last = last.Substring(0, lo);
        }
        var fitted = lines.Take(maxLines).ToList();
        fitted[^1] = last.TrimEnd() + "…";
        return string.Join("\n", fitted);
    }

    public override void _Draw()
    {
        var top = _innerPanelTopTex ??= LocalAssets.Image("UI/Achievement_InnerPanelTop");
        var bottom = _innerPanelBottomTex ??= LocalAssets.Image("UI/Achievement_InnerPanelBottom_Large");
        Color tint = _hovered ? Colors.White : InnerTint;
        float textX = 82;
        float textWidth = Mathf.Max(40, Size.X - textX - 8);
        if (top != null)
        {
            float h = top.GetHeight();
            DrawTextureRectRegion(top, new Rect2(textX, 10, 2, h), new Rect2(0, 0, 2, h), tint);
            DrawTextureRectRegion(top, new Rect2(textX + 2, 10, Mathf.Max(0, textWidth - 4), h), new Rect2(2, 0, 2, h), tint);
            DrawTextureRectRegion(top, new Rect2(textX + textWidth - 2, 10, 2, h), new Rect2(4, 0, 2, h), tint);
        }
        if (bottom != null)
        {
            float h = bottom.GetHeight();
            DrawTextureRectRegion(bottom, new Rect2(textX, 36, 6, h), new Rect2(0, 0, 6, h), tint);
            DrawTextureRectRegion(bottom, new Rect2(textX + 6, 36, Mathf.Max(0, textWidth - 12), h), new Rect2(6, 0, 7, h), tint);
            DrawTextureRectRegion(bottom, new Rect2(textX + textWidth - 6, 36, 6, h), new Rect2(13, 0, 6, h), tint);
        }
    }
}
