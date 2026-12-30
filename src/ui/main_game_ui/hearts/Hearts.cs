using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.ui;

namespace Terraria3D.ui.main_game_ui.hearts;

/// <summary>
/// Vanilla 1.4.6.2 FancyClassicPlayerResourcesDisplaySet life bar:
/// PlayerStatsSnapshot life-per-heart (Life Fruit / health bonuses), two rows of ten
/// panel pieces with FancyClassic relative offsets, Heart_Fill_B for Life Fruit
/// segments, cursorAlpha pulse and MouseTextHackZoom "life/max" hover text.
/// </summary>
public partial class Hearts : Control
{
    [Export] public Texture2D HeartFillRed { get; set; } = null!;
    [Export] public Texture2D HeartFillYellow { get; set; } = null!;
    [Export] public Texture2D HeartLeft { get; set; } = null!;
    [Export] public Texture2D HeartMiddle { get; set; } = null!;
    [Export] public Texture2D HeartRight { get; set; } = null!;
    [Export] public Texture2D HeartRightFancy { get; set; } = null!;
    [Export] public Texture2D HeartSingleFancy { get; set; } = null!;
    [Export] public Node Player { get; set; } = null!;

    [Export] public Label Label { get; set; } = null!;
    [Export] public Node Frame { get; set; } = null!;
    [Export] public Node HeartRed { get; set; } = null!;
    [Export] public Node HeartYellow { get; set; } = null!;
    [Export] public Timer Timer { get; set; } = null!;

    private readonly List<ResourceBarCommand> _panelCommands = new();
    private readonly List<ResourceBarCommand> _fillCommands = new();
    private readonly List<Rect2> _hoverRects = new();

    private int _health = 100;
    private int _healthMaxBase = 100;
    private int _effectiveHealthMax = 100;
    private float _lifePerHeart = 20f;
    private int _lifeFruitCount;
    private int _lastHeartFillingIndex;
    private int _lastHeartPanelIndex = -1;
    private int _row1 = 5;
    private int _row2;
    private float _cursorAlpha = 0.6f;
    private int _cursorDirection = 1;
    private string _resourceSetKey = "New";
    private bool _alwaysShowNumbers;

    private static readonly Vector2 FillAnchor = new(15f, 15f);
    private static readonly Vector2 FillCenterAnchor = new(0.5f, 0.5f);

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

    public void SetVitals(int health, int healthMaxBase, int effectiveHealthMax)
    {
        if (health == _health && healthMaxBase == _healthMaxBase && effectiveHealthMax == _effectiveHealthMax)
            return;
        _health = health;
        _healthMaxBase = healthMaxBase;
        _effectiveHealthMax = effectiveHealthMax;
        RebuildLayout();
        QueueRedraw();
    }

    public void SetHp(int hp)
    {
        if (hp == _health) return;
        _health = hp;
        RebuildLayout();
        QueueRedraw();
    }

    public void SetHpMax(int hpMax)
    {
        if (hpMax == _healthMaxBase && hpMax == _effectiveHealthMax) return;
        _healthMaxBase = hpMax;
        _effectiveHealthMax = hpMax;
        RebuildLayout();
        QueueRedraw();
    }

    private void PrepareFields()
    {
        float lifePerHeart = 20f;
        int heartCount = _healthMaxBase / 20;
        int lifeFruitCount = (_healthMaxBase - 400) / 5;
        if (lifeFruitCount < 0) lifeFruitCount = 0;
        if (lifeFruitCount > 0)
        {
            heartCount = _healthMaxBase / (20 + lifeFruitCount / 4);
            lifePerHeart = _healthMaxBase / 20f;
        }
        int bonusLife = _effectiveHealthMax - _healthMaxBase;
        // Vanilla PlayerStatsSnapshot uses integer division for (statLifeMax2 - statLifeMax) / num2.
        if (heartCount > 0) lifePerHeart += bonusLife / heartCount;
        if (lifePerHeart <= 0f) lifePerHeart = 20f;

        _lifePerHeart = lifePerHeart;
        _lifeFruitCount = lifeFruitCount;
        _row1 = Math.Clamp((int)(_effectiveHealthMax / _lifePerHeart), 0, 10);
        _row2 = Math.Clamp((int)((_effectiveHealthMax - 200) / _lifePerHeart), 0, 10);
        _lastHeartFillingIndex = (int)(_health / _lifePerHeart);
        _lastHeartPanelIndex = _row1 + _row2 - 1;
    }

    private void RebuildLayout()
    {
        PrepareFields();
        _panelCommands.Clear();
        _fillCommands.Clear();
        _hoverRects.Clear();

        if (_resourceSetKey == "Default")
        {
            RebuildClassicLife();
            return;
        }
        if (_resourceSetKey.StartsWith("HorizontalBars", StringComparison.Ordinal))
        {
            RebuildHorizontalLife();
            return;
        }

        // FancyClassicPlayerResourcesDisplaySet.DrawLifeBar, relative to local (0,0).
        ResourceBarRenderer.Run(
            Vector2.Zero, _row1, 0, HeartPanelDrawer,
            Vector2.Zero, Vector2.Right, Vector2.Zero, Vector2.Zero,
            _panelCommands, _hoverRects);
        ResourceBarRenderer.Run(
            new Vector2(0f, 28f), _row2, 10, HeartPanelDrawer,
            Vector2.Zero, Vector2.Right, Vector2.Zero, Vector2.Zero,
            _panelCommands, _hoverRects);
        ResourceBarRenderer.Run(
            FillAnchor, _row1, 0, HeartFillingDrawer,
            Vector2.Right * 2f, Vector2.Right, Vector2.Zero, FillCenterAnchor,
            _fillCommands, _hoverRects);
        ResourceBarRenderer.Run(
            FillAnchor + new Vector2(0f, 28f), _row2, 10, HeartFillingDrawer,
            Vector2.Right * 2f, Vector2.Right, Vector2.Zero, FillCenterAnchor,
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

    private void RebuildClassicLife()
    {
        var heart = LocalAssets.Image("Heart");
        var heart2 = LocalAssets.Image("Heart2");
        if (heart == null) { Size = new Vector2(300, 90); return; }
        int count = (int)(_effectiveHealthMax / Math.Max(1f, _lifePerHeart));
        int fruitLeft = _lifeFruitCount;
        int lastIndex = (int)(_effectiveHealthMax / _lifePerHeart);
        for (int i = 1; i <= lastIndex; i++)
        {
            int n5 = 255;
            float n6 = 1f;
            bool partiallyFilled = false;
            float threshold = i * _lifePerHeart;
            if (_health >= threshold)
            {
                n5 = 255;
                partiallyFilled = Mathf.IsEqualApprox(_health, threshold);
            }
            else
            {
                float p = (_health - (i - 1) * _lifePerHeart) / _lifePerHeart;
                p = Mathf.Clamp(p, -1f, 1f);
                n5 = (int)(30f + 225f * p);
                if (n5 < 30) n5 = 30;
                if (n5 > 255) n5 = 255;
                n6 = p / 4f + 0.75f;
                if (n6 < 0.75f) n6 = 0.75f;
                if (p > 0f) partiallyFilled = true;
            }
            if (partiallyFilled) n6 += CursorScale - 1f;
            int num8 = 0, num9 = 0;
            if (i > 10) { num8 = -260; num9 = 26; }
            float cx = 500f + 26f * (i - 1) + num8 + 11f;
            float cy = 32f + (22f - 22f * n6) / 2f + num9 + 11f;
            Texture2D tex = fruitLeft > 0 && heart2 != null ? heart2 : heart;
            if (fruitLeft > 0) fruitLeft--;
            var tint = new Color(n5 / 255f, n5 / 255f, n5 / 255f, (int)(n5 * 0.9f) / 255f);
            var rect = new Rect2(cx - 11f * n6, cy - 11f * n6, 22f * n6, 22f * n6);
            _panelCommands.Add(new ResourceBarCommand(tex, tex == heart2 ? "Heart2" : "Heart", rect, 1f, tint));
            _hoverRects.Add(rect);
        }
        int width = Math.Max(260, 26 * Math.Min(10, count));
        Size = new Vector2(Math.Max(800f, width + 500f), 220f);
    }

    private void RebuildHorizontalLife()
    {
        var left = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/Panel_Left");
        var middle = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/HP_Panel_Middle");
        var right = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/HP_Panel_Right");
        var fill = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/HP_Fill");
        var honey = LocalAssets.Image("UI/PlayerResourceSets/HorizontalBars/HP_Fill_Honey");
        if (left == null || middle == null || right == null || fill == null)
        {
            Size = new Vector2(208, 24);
            return;
        }
        int segments = Math.Max(1, (int)(_effectiveHealthMax / Math.Max(1f, _lifePerHeart)));
        float percent = Mathf.Clamp((float)_health / Math.Max(1, _effectiveHealthMax), 0f, 1f);
        int maxSegments = 20;
        float startX = (maxSegments - segments) * middle.GetWidth();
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
                sprite = "HP_Panel_Right";
                offset = new Vector2(-16f, -10f);
            }
            else
            {
                texture = middle;
                sprite = "HP_Panel_Middle";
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
            Texture2D baseTexture = i >= segments - _lifeFruitCount && honey != null ? honey : fill;
            string sprite = baseTexture == honey ? "HP_Fill_Honey" : "HP_Fill";
            float lerp = Mathf.Clamp((t - segWidth * i) / segWidth, 0f, 1f);
            int crop = (int)(baseTexture.GetWidth() * lerp);
            int visible = baseTexture.GetWidth() - crop;
            if (visible <= 0) continue;
            Texture2D texture = crop == 0
                ? baseTexture
                : new AtlasTexture
                {
                    Atlas = baseTexture,
                    Region = new Rect2(crop, 0, visible, baseTexture.GetHeight()),
                    FilterClip = true,
                };
            var rect = new Rect2(fillX + i * baseTexture.GetWidth() + crop, fillY,
                visible, baseTexture.GetHeight());
            _fillCommands.Add(new ResourceBarCommand(texture, sprite, rect, 1f));
            _hoverRects.Add(rect);
        }
        float width = 0f, height = 0f;
        foreach (var cmd in _panelCommands)
        {
            width = Mathf.Max(width, cmd.Rect.End.X);
            height = Mathf.Max(height, cmd.Rect.End.Y);
        }
        Size = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
    }

    private void HeartPanelDrawer(int elementIndex, int firstElementIndex, int lastElementIndex,
        out Texture2D? texture, out string spriteName, out Vector2 drawOffset, out float drawScale)
    {
        texture = HeartLeft;
        spriteName = "Heart_Left";
        drawOffset = Vector2.Zero;
        drawScale = 1f;
        if (elementIndex == lastElementIndex && elementIndex == firstElementIndex)
        {
            texture = HeartSingleFancy;
            spriteName = "Heart_Single_Fancy";
            drawOffset = new Vector2(-4f, -4f);
        }
        else if (elementIndex == lastElementIndex && lastElementIndex == _lastHeartPanelIndex)
        {
            texture = HeartRightFancy;
            spriteName = "Heart_Right_Fancy";
            drawOffset = new Vector2(-8f, -4f);
        }
        else if (elementIndex == lastElementIndex)
        {
            texture = HeartRight;
            spriteName = "Heart_Right";
        }
        else if (elementIndex != firstElementIndex)
        {
            texture = HeartMiddle;
            spriteName = "Heart_Middle";
        }
    }

    private void HeartFillingDrawer(int elementIndex, int firstElementIndex, int lastElementIndex,
        out Texture2D? texture, out string spriteName, out Vector2 drawOffset, out float drawScale)
    {
        drawOffset = Vector2.Zero;
        bool honey = elementIndex < _lifeFruitCount;
        texture = honey ? HeartFillYellow : HeartFillRed;
        spriteName = honey ? "Heart_Fill_B" : "Heart_Fill";
        float start = _lifePerHeart * elementIndex;
        float end = _lifePerHeart * (elementIndex + 1);
        float num = Math.Clamp((_health - start) / (end - start), 0f, 1f);
        drawScale = num;
        if (elementIndex == _lastHeartFillingIndex && num > 0f)
            drawScale += CursorScale - 1f;
    }

    private void AdvanceCursorPulse(double delta)
    {
        // Vanilla Main.CursorColor: cursorAlpha += direction * 0.015 per 60 Hz tick,
        // bouncing between 0.6 and 1.0; cursorScale = cursorAlpha * 0.3 + 0.8.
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
        int totalPanels = _row1 + _row2;
        bool hasPulsingFill = _lastHeartFillingIndex >= 0 && _lastHeartFillingIndex < totalPanels &&
            (_health - _lifePerHeart * _lastHeartFillingIndex) > 0f;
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
        string text = $"{_health}/{_effectiveHealthMax}";
        if (_resourceSetKey == "Default")
            text = TranslationServer.Translate("Legacy.LegacyInterface.0").ToString() + " " + text;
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
                float w = Label.GetCombinedMinimumSize().X;
                Label.Position = new Vector2(130f - w * 0.5f, -20f).Round();
                Label.Visible = true;
                return;
            }
            if (_resourceSetKey == "Default")
            {
                int num4 = Math.Min(10, (int)(_effectiveHealthMax / Math.Max(1f, _lifePerHeart)));
                float w = Label.GetCombinedMinimumSize().X;
                Label.Position = new Vector2(500f + 13f * num4 - w * 0.5f, 6f).Round();
                Label.Visible = true;
                return;
            }
            desired = new Vector2(0f, 58f) * Scale;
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

    public int Row1CountForTest => _row1;
    public int Row2CountForTest => _row2;
    public int PanelCountForTest => _row1 + _row2;
    public int DrawnFillCountForTest => _fillCommands.Count;
    public float LifePerSegmentForTest => _lifePerHeart;
    public int LifeFruitCountForTest => _lifeFruitCount;
    public int LastFillingIndexForTest => _lastHeartFillingIndex;
    public float CursorScaleForTest => CursorScale;
    public int PanelCommandCountForTest => _panelCommands.Count;
    public string PanelSpriteAtForTest(int index) => index >= 0 && index < _panelCommands.Count ? _panelCommands[index].SpriteName : "";
    public Rect2 PanelRectAtForTest(int index) => index >= 0 && index < _panelCommands.Count ? _panelCommands[index].Rect : new Rect2();
    public string FillSpriteAtForTest(int index) => index >= 0 && index < _fillCommands.Count ? _fillCommands[index].SpriteName : "";
    public Rect2 FillRectAtForTest(int index) => index >= 0 && index < _fillCommands.Count ? _fillCommands[index].Rect : new Rect2();
    public bool HoverLabelVisibleForTest => Label?.Visible ?? false;
    public string HoverLabelTextForTest => Label?.Text ?? "";
    public Vector2 HoverLabelPositionForTest => Label?.Position ?? Vector2.Zero;
    public Vector2 HoverLabelSizeForTest => Label?.GetCombinedMinimumSize() ?? Vector2.Zero;
}
