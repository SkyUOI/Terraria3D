using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.ui;

namespace Terraria3D.ui.main_game_ui.stars;

/// <summary>
/// Vanilla 1.4.6.2 FancyClassicPlayerResourcesDisplaySet mana bar:
/// vertical Star_A/Star_B/Star_C (or Star_Single) panel with variable texture heights,
/// Star_Fill segments centered at (anchor + 15,16) stepping 22 px, cursorAlpha pulse
/// and plain MouseTextHackZoom "mana/max" hover text.
/// </summary>
public partial class Stars : Control
{
    [Export] public Texture2D StarSingle { get; set; } = null!;
    [Export] public Texture2D StarUp { get; set; } = null!;
    [Export] public Texture2D StarMiddle { get; set; } = null!;
    [Export] public Texture2D StarDown { get; set; } = null!;
    [Export] public Texture2D StarFill { get; set; } = null!;

    [Export] public Label Label { get; set; } = null!;
    [Export] public Node Frame { get; set; } = null!;
    [Export] public Node Star { get; set; } = null!;
    [Export] public Timer Timer { get; set; } = null!;

    private const float ManaPerStar = 20f;
    private static readonly Vector2 FillAnchor = new(15f, 16f);
    private static readonly Vector2 FillCenterAnchor = new(0.5f, 0.5f);

    private readonly List<ResourceBarCommand> _panelCommands = new();
    private readonly List<ResourceBarCommand> _fillCommands = new();
    private readonly List<Rect2> _hoverRects = new();

    private int _mana = 20;
    private int _manaMax = 20;
    private int _starCount = 1;
    private int _lastStarFillingIndex;
    private float _cursorAlpha = 0.6f;
    private int _cursorDirection = 1;
    private string _resourceSetKey = "New";
    private bool _alwaysShowNumbers;

    private float CursorScale => _cursorAlpha * 0.3f + 0.8f;

    public override void _Ready()
    {
        if (Timer != null) Timer.Stop();
        ConfigureLabel();
        RebuildLayout();
        QueueRedraw();
    }

    private void ConfigureLabel()
    {
        if (Label == null) return;
        TerrariaUiKit.StyleLabel(Label, 18, outline: 2);
        Label.AddThemeFontSizeOverride("font_size", 18);
        Label.Scale = Vector2.One;
        Label.HorizontalAlignment = HorizontalAlignment.Left;
        Label.VerticalAlignment = VerticalAlignment.Top;
        Label.MouseFilter = MouseFilterEnum.Ignore;
        Label.Visible = false;
    }

    public void SetMana(int mana, int manaMax)
    {
        if (mana == _mana && manaMax == _manaMax) return;
        _mana = mana;
        _manaMax = manaMax;
        RebuildLayout();
        QueueRedraw();
    }

    public void SetMp(int mp)
    {
        if (mp == _mana) return;
        _mana = mp;
        RebuildLayout();
        QueueRedraw();
    }

    public void SetMpMax(int mpMax)
    {
        if (mpMax == _manaMax) return;
        _manaMax = mpMax;
        RebuildLayout();
        QueueRedraw();
    }

    private void PrepareFields()
    {
        _starCount = Math.Max(0, (int)(_manaMax / ManaPerStar));
        _lastStarFillingIndex = (int)(_mana / ManaPerStar);
    }

    private void RebuildLayout()
    {
        PrepareFields();
        _panelCommands.Clear();
        _fillCommands.Clear();
        _hoverRects.Clear();

        if (_resourceSetKey == "Default")
        {
            RebuildClassicMana();
            return;
        }
        if (_resourceSetKey.StartsWith("HorizontalBars", StringComparison.Ordinal))
        {
            RebuildHorizontalMana();
            return;
        }

        // FancyClassicPlayerResourcesDisplaySet.DrawManaBar, relative to local (0,0).
        ResourceBarRenderer.Run(
            Vector2.Zero, _starCount, 0, StarPanelDrawer,
            Vector2.Zero, Vector2.Down, Vector2.Zero, Vector2.Zero,
            _panelCommands, _hoverRects);
        ResourceBarRenderer.Run(
            FillAnchor, _starCount, 0, StarFillingDrawer,
            new Vector2(0f, -2f), Vector2.Down, Vector2.Zero, FillCenterAnchor,
            _fillCommands, _hoverRects);

        float width = 0f;
        float height = 0f;
        foreach (var cmd in _panelCommands)
        {
            width = Mathf.Max(width, cmd.Rect.End.X);
            height = Mathf.Max(height, cmd.Rect.End.Y);
        }
        Size = new Vector2(width, height);
    }

    private void RebuildClassicMana()
    {
        var mana = LocalAssets.Image("Mana");
        if (mana == null) { Size = new Vector2(100, 200); return; }
        int starCount = _manaMax / 20;
        for (int i = 1; i <= starCount; i++)
        {
            int n2 = 255;
            bool partial = false;
            float n3 = 1f;
            if (_mana >= i * 20)
            {
                n2 = 255;
                partial = _mana == i * 20;
            }
            else
            {
                float p = (_mana - (i - 1) * 20) / 20f;
                p = Mathf.Clamp(p, -1f, 1f);
                n2 = (int)(30f + 225f * p);
                if (n2 < 30) n2 = 30;
                if (n2 > 255) n2 = 255;
                n3 = p / 4f + 0.75f;
                if (n3 < 0.75f) n3 = 0.75f;
                if (p > 0f) partial = true;
            }
            if (partial) n3 += CursorScale - 1f;
            float cx = 775f;
            float cy = 30f + 12f + (24f - 24f * n3) / 2f + 28f * (i - 1);
            var tint = new Color(n2 / 255f, n2 / 255f, n2 / 255f, (int)(n2 * 0.9f) / 255f);
            var rect = new Rect2(cx - 11f * n3, cy - 12f * n3, 22f * n3, 24f * n3);
            _panelCommands.Add(new ResourceBarCommand(mana, "Mana", rect, 1f, tint));
            _hoverRects.Add(rect);
        }
        Size = new Vector2(800f, 220f);
    }

    private void RebuildHorizontalMana()
    {
        var left = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/Panel_Left");
        var middle = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/MP_Panel_Middle");
        var right = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/MP_Panel_Right");
        var fill = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/MP_Fill");
        if (left == null || middle == null || right == null || fill == null)
        {
            Size = new Vector2(208, 24);
            return;
        }
        int segments = Math.Max(1, _manaMax / 20);
        float percent = Mathf.Clamp((float)_mana / Math.Max(1, _manaMax), 0f, 1f);
        float startX = (20 - segments) * middle.GetWidth();
        float x = startX;
        int count = segments + 2;
        for (int i = 0; i < count; i++)
        {
            Texture2D texture;
            string sprite;
            Vector2 offset = Vector2.Zero;
            if (i == 0)
            {
                texture = left;
                sprite = "Panel_Left";
            }
            else if (i == count - 1)
            {
                texture = right;
                sprite = "MP_Panel_Right";
                offset = new Vector2(-16f, -6f);
            }
            else
            {
                texture = middle;
                sprite = "MP_Panel_Middle";
            }
            var rect = new Rect2(x + offset.X, offset.Y, texture.GetWidth(), texture.GetHeight());
            _panelCommands.Add(new ResourceBarCommand(texture, sprite, rect, 1f));
            _hoverRects.Add(rect);
            x += texture.GetWidth();
        }
        float fillX = startX + 6f;
        float fillY = 6f;
        float segWidth = 1f / segments;
        float t = 1f - percent;
        for (int i = 0; i < segments; i++)
        {
            float lerp = Mathf.Clamp((t - segWidth * i) / segWidth, 0f, 1f);
            int crop = (int)(fill.GetWidth() * lerp);
            int visible = fill.GetWidth() - crop;
            if (visible <= 0) continue;
            Texture2D texture = crop == 0
                ? fill
                : new AtlasTexture
                {
                    Atlas = fill,
                    Region = new Rect2(crop, 0, visible, fill.GetHeight()),
                    FilterClip = true,
                };
            var rect = new Rect2(fillX + i * fill.GetWidth() + crop, fillY,
                visible, fill.GetHeight());
            _fillCommands.Add(new ResourceBarCommand(texture, "MP_Fill", rect, 1f));
            _hoverRects.Add(rect);
        }
        float width = 0f, height = 0f;
        foreach (var cmd in _panelCommands)
        {
            width = Mathf.Max(width, cmd.Rect.End.X);
            height = Mathf.Max(height, cmd.Rect.End.Y);
        }
        Size = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, width > 0f ? height : 0f));
    }

    private void StarPanelDrawer(int elementIndex, int firstElementIndex, int lastElementIndex,
        out Texture2D? texture, out string spriteName, out Vector2 drawOffset, out float drawScale)
    {
        texture = StarUp;
        spriteName = "Star_A";
        drawOffset = Vector2.Zero;
        drawScale = 1f;
        if (elementIndex == lastElementIndex && elementIndex == firstElementIndex)
        {
            texture = StarSingle;
            spriteName = "Star_Single";
        }
        else if (elementIndex == lastElementIndex)
        {
            texture = StarDown;
            spriteName = "Star_C";
        }
        else if (elementIndex != firstElementIndex)
        {
            texture = StarMiddle;
            spriteName = "Star_B";
        }
    }

    private void StarFillingDrawer(int elementIndex, int firstElementIndex, int lastElementIndex,
        out Texture2D? texture, out string spriteName, out Vector2 drawOffset, out float drawScale)
    {
        texture = StarFill;
        spriteName = "Star_Fill";
        drawOffset = Vector2.Zero;
        float start = ManaPerStar * elementIndex;
        float end = ManaPerStar * (elementIndex + 1);
        float num = Math.Clamp((_mana - start) / (end - start), 0f, 1f);
        drawScale = num;
        if (elementIndex == _lastStarFillingIndex && num > 0f)
            drawScale += CursorScale - 1f;
    }

    private void AdvanceCursorPulse(double delta)
    {
        // Vanilla Main.CursorColor shared 60 Hz step and 0.6..1.0 bounce.
        _cursorAlpha += _cursorDirection * 0.015f * (float)(delta * 60.0);
        if (_cursorAlpha >= 1f)
        {
            _cursorAlpha = 1f;
            _cursorDirection = -1;
        }
        if (_cursorAlpha <= 0.6f)
        {
            _cursorAlpha = 0.6f;
            _cursorDirection = 1;
        }
    }

    public override void _Process(double delta)
    {
        AdvanceCursorPulse(delta);
        bool hasPulsingFill = _lastStarFillingIndex >= 0 && _lastStarFillingIndex < _starCount &&
            (_mana - ManaPerStar * _lastStarFillingIndex) > 0f;
        if (hasPulsingFill)
        {
            RebuildLayout();
            QueueRedraw();
        }
        Vector2 localMouse = GetLocalMousePosition();
        bool nearBounds = new Rect2(Vector2.Zero, Size).HasPoint(localMouse);
        if (!nearBounds && !_alwaysShowNumbers && (Label == null || !Label.Visible))
            return;
        Vector2 scale = Scale;
        Vector2 virtualSize = scale.X > 0f && scale.Y > 0f
            ? GetViewportRect().Size / scale
            : GetViewportRect().Size;
        Vector2 virtualMouse = scale.X > 0f && scale.Y > 0f
            ? GetViewport().GetMousePosition() / scale
            : GetViewport().GetMousePosition();
        UpdateHover(localMouse, virtualMouse, virtualSize);
    }

    private void UpdateHover(Vector2 localMouse, Vector2 virtualMouse, Vector2 virtualScreenSize)
    {
        if (Label == null) return;
        bool hovered = false;
        foreach (var rect in _hoverRects)
        {
            if (rect.HasPoint(localMouse))
            {
                hovered = true;
                break;
            }
        }
        if (!hovered && !_alwaysShowNumbers)
        {
            Label.Visible = false;
            return;
        }
        string text = _resourceSetKey == "Default"
            ? TranslationServer.Translate("Legacy.LegacyInterface.2").ToString()
            : $"{_mana}/{_manaMax}";
        if (Label.Text != text)
        {
            Label.Text = text;
            Label.ResetSize();
        }
        Vector2 textSize = Label.GetCombinedMinimumSize();
        Vector2 desired;
        if (!hovered && _alwaysShowNumbers)
        {
            if (_resourceSetKey.StartsWith("HorizontalBars", StringComparison.Ordinal))
            {
                if (_resourceSetKey != "HorizontalBarsWithFullText")
                {
                    Label.Visible = false;
                    return;
                }
                float w = Label.GetCombinedMinimumSize().X;
                Label.Position = new Vector2(136f - w * 0.5f, 21f).Round();
                Label.Visible = true;
                return;
            }
            if (_resourceSetKey == "Default")
            {
                float w = Label.GetCombinedMinimumSize().X;
                float num = 50f;
                if (w >= 45f) num = w + 5f;
                Label.Position = new Vector2(800f - num, 6f).Round();
                Label.Visible = true;
                return;
            }
            desired = new Vector2(-34f, 0f) * Scale;
        }
        else
        {
            // Main.MouseTextInner: cursor + (14,14), clamped by 40 px from right/bottom.
            desired = virtualMouse + new Vector2(14f, 14f);
            if (desired.X + textSize.X + 40f > virtualScreenSize.X)
                desired.X = virtualScreenSize.X - textSize.X - 40f;
            if (desired.Y + textSize.Y + 40f > virtualScreenSize.Y)
                desired.Y = virtualScreenSize.Y - textSize.Y - 40f;
        }
        Vector2 originVirtual = Scale.X > 0f && Scale.Y > 0f ? Position / Scale : Position;
        Label.Position = (desired - originVirtual).Round();
        Label.Visible = true;
    }

    public void ApplyResourceSetStyle(string key)
    {
        _resourceSetKey = string.IsNullOrEmpty(key) ? "New" : key;
        _alwaysShowNumbers = _resourceSetKey is "Default" or "NewWithText" or "HorizontalBarsWithText" or "HorizontalBarsWithFullText";
        if (!_alwaysShowNumbers && Label != null)
            Label.Visible = false;
        RebuildLayout();
        QueueRedraw();
    }

    public string ResourceSetKeyForTest => _resourceSetKey;
    public bool AlwaysShowNumbersForTest => _alwaysShowNumbers;

    public override void _Draw()
    {
        foreach (var cmd in _panelCommands)
            if (cmd.Texture != null)
                DrawTextureRect(cmd.Texture, cmd.Rect, false, cmd.Tint ?? Colors.White);
        foreach (var cmd in _fillCommands)
            if (cmd.Texture != null)
                DrawTextureRect(cmd.Texture, cmd.Rect, false, cmd.Tint ?? Colors.White);
    }

    // ---- Regression/showcase accessors ----

    public void RefreshHoverForTest(Vector2 localMouse, Vector2 virtualMouse, Vector2 virtualScreenSize)
    {
        RebuildLayout();
        UpdateHover(localMouse, virtualMouse, virtualScreenSize);
    }

    public int StarCountForTest => _starCount;
    public int LastFillingIndexForTest => _lastStarFillingIndex;
    public float CursorScaleForTest => CursorScale;
    public int PanelCommandCountForTest => _panelCommands.Count;
    public int DrawnFillCountForTest => _fillCommands.Count;
    public string PanelSpriteAtForTest(int index) => index >= 0 && index < _panelCommands.Count ? _panelCommands[index].SpriteName : "";
    public Rect2 PanelRectAtForTest(int index) => index >= 0 && index < _panelCommands.Count ? _panelCommands[index].Rect : new Rect2();
    public string FillSpriteAtForTest(int index) => index >= 0 && index < _fillCommands.Count ? _fillCommands[index].SpriteName : "";
    public Rect2 FillRectAtForTest(int index) => index >= 0 && index < _fillCommands.Count ? _fillCommands[index].Rect : new Rect2();
    public bool HoverLabelVisibleForTest => Label?.Visible ?? false;
    public string HoverLabelTextForTest => Label?.Text ?? "";
    public Vector2 HoverLabelPositionForTest => Label?.Position ?? Vector2.Zero;
    public Vector2 HoverLabelSizeForTest => Label?.GetCombinedMinimumSize() ?? Vector2.Zero;
}
