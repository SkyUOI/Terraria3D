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
        if (!nearBounds && (Label == null || !Label.Visible))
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
        if (Label.Text != text)
        {
            Label.Text = text;
            Label.ResetSize();
        }
        Vector2 textSize = Label.GetCombinedMinimumSize();
        Vector2 desired;
        if (!hovered && _alwaysShowNumbers)
        {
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
        _alwaysShowNumbers = _resourceSetKey is "NewWithText" or "HorizontalBarsWithText" or "HorizontalBarsWithFullText";
        if (!_alwaysShowNumbers && Label != null)
            Label.Visible = false;
        QueueRedraw();
    }

    public string ResourceSetKeyForTest => _resourceSetKey;
    public bool AlwaysShowNumbersForTest => _alwaysShowNumbers;

    public override void _Draw()
    {
        foreach (var cmd in _panelCommands)
            if (cmd.Texture != null)
                DrawTextureRect(cmd.Texture, cmd.Rect, false, Colors.White);
        foreach (var cmd in _fillCommands)
            if (cmd.Texture != null)
                DrawTextureRect(cmd.Texture, cmd.Rect, false, Colors.White);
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
