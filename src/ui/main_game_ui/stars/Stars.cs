using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.ui;

namespace Terraria3D.ui.main_game_ui.stars;

/// <summary>
/// Vanilla 1.4.5.8 FancyClassicPlayerResourcesDisplaySet mana bar:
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
        string text = $"{_mana}/{_manaMax}";
        if (Label.Text != text)
        {
            Label.Text = text;
            Label.ResetSize();
        }
        Vector2 textSize = Label.GetCombinedMinimumSize();
        Vector2 desired;
        if (!hovered && _alwaysShowNumbers)
        {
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
