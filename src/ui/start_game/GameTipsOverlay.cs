using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Faithful recreation of vanilla <c>Terraria.GameContent.UI.GameTipsDisplay</c>:
/// slides localized <c>Game.LoadingTips_Default.*</c> tips smoothly across the lower
/// screen (<c>y = screenHeight - 150</c>) over an 11.5-second lifecycle, including
/// Drunk, For the Worthy, and Celebrationmk10 secret-seed text effects.
/// </summary>
public partial class GameTipsOverlay : Control
{
    public const float TipOffsetY = -150f;
    private const float AppearFrom = 2.5f;
    private const float AppearTo = 0.5f;
    private const float DisappearTo = -1.5f;
    private const double AppearTime = 0.5;
    private const double DisappearTime = 1.0;
    private const double Duration = 11.5;

    private static readonly int[] DefaultTipIds = BuildTipIds();

    private readonly Random _rng = new();
    private double _elapsed;
    private double _spawnTime;
    private string _currentTipKey = "Game.LoadingTips_Default.1";
    private float _screenAnchorX = AppearFrom;
    private bool _hasActiveTip;
    private bool _pinnedForTest;

    private Label _tipLabel = null!;

    public bool DrunkMode { get; set; }
    public bool GetGoodMode { get; set; }
    public bool TenthAnniversaryMode { get; set; }
    public bool ZenithMode { get; set; }

    public string CurrentTipKey => _currentTipKey;
    public string DisplayedText => _tipLabel?.Text ?? string.Empty;
    public float ScreenAnchorX => _screenAnchorX;

    private static int[] BuildTipIds()
    {
        // Vanilla Game.json LoadingTips_Default spans 1..110 excluding 64.
        var ids = new List<int>(109);
        for (int i = 1; i <= 110; i++)
        {
            if (i == 64) continue;
            ids.Add(i);
        }
        return ids.ToArray();
    }

    public override void _Ready()
    {
        base._Ready();
        Name = "GameTipsOverlay";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        _tipLabel = new Label
        {
            Name = "GameTipLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_tipLabel, 20, Colors.White, outline: 2);
        AddChild(_tipLabel);
    }

    public void ResetTips()
    {
        _pinnedForTest = false;
        _hasActiveTip = false;
        _elapsed = 0.0;
        SpawnNextTip();
        UpdateVisuals();
    }

    /// <summary>Pin a deterministic tip and horizontal anchor for visual/layout tests.</summary>
    public void PinTipForTest(string tipKey, float anchorX = AppearTo)
    {
        _pinnedForTest = true;
        _hasActiveTip = true;
        _currentTipKey = tipKey;
        _screenAnchorX = anchorX;
        UpdateVisuals();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (!_pinnedForTest)
        {
            _elapsed += delta;
            if (!_hasActiveTip || _elapsed >= _spawnTime + Duration)
                SpawnNextTip();

            double age = _elapsed - _spawnTime;
            if (age < AppearTime)
            {
                float t = Mathf.Clamp((float)(age / AppearTime), 0f, 1f);
                _screenAnchorX = Mathf.Lerp(AppearFrom, AppearTo, SmoothStep01(t));
            }
            else if (age >= Duration - DisappearTime)
            {
                float t = Mathf.Clamp((float)((age - (Duration - DisappearTime)) / DisappearTime), 0f, 1f);
                _screenAnchorX = Mathf.Lerp(AppearTo, DisappearTo, SmoothStep01(t));
            }
            else
            {
                _screenAnchorX = AppearTo;
            }
        }
        UpdateVisuals();
    }

    private static float SmoothStep01(float t) => t * t * (3f - 2f * t);

    private void SpawnNextTip()
    {
        int id = DefaultTipIds[_rng.Next(DefaultTipIds.Length)];
        _currentTipKey = $"Game.LoadingTips_Default.{id}";
        _spawnTime = _elapsed;
        _screenAnchorX = AppearFrom;
        _hasActiveTip = true;
    }

    private void UpdateVisuals()
    {
        if (_tipLabel == null) return;
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;

        bool offscreen = _screenAnchorX < -0.5f || _screenAnchorX > 1.5f;
        _tipLabel.Visible = !offscreen;
        if (offscreen) return;

        string raw = Tr(_currentTipKey);
        string text = ApplySeedTransform(raw);
        _tipLabel.Text = text;

        Color tint = TenthAnniversaryMode && !ZenithMode ? Colors.HotPink : Colors.White;
        _tipLabel.AddThemeColorOverride("font_color", tint);

        // Vanilla GameTipsDisplay wraps to 0.5 * screenWidth, widening to 0.75 * screenWidth - 50
        // when the wrapped text exceeds 2 lines, and centers at (screenWidth * anchorX, screenHeight - 150).
        float narrowWidth = Mathf.Max(280f, view.X * 0.5f);
        float wideWidth = Mathf.Max(narrowWidth, view.X * 0.75f - 50f);
        _tipLabel.Size = new Vector2(narrowWidth, 0f);
        float lineHeight = Mathf.Max(20f, _tipLabel.GetLineHeight());
        float wrapWidth = _tipLabel.GetLineCount() > 2 ? wideWidth : narrowWidth;
        _tipLabel.Size = new Vector2(wrapWidth, 0f);
        float measuredHeight = Mathf.Clamp(_tipLabel.GetLineCount() * lineHeight + 8f, lineHeight + 8f, 110f);
        _tipLabel.Size = new Vector2(wrapWidth, measuredHeight);

        float centerX = view.X * _screenAnchorX;
        float centerY = view.Y + TipOffsetY;
        _tipLabel.Position = new Vector2(
            Mathf.Round(centerX - wrapWidth * 0.5f),
            Mathf.Round(centerY - measuredHeight * 0.5f));
    }

    private string ApplySeedTransform(string text)
    {
        if (GetGoodMode)
            return ReverseString(text);
        if (DrunkMode)
        {
            var sb = new StringBuilder(64);
            sb.Append(_rng.Next(999999999));
            for (int i = 0; i < 14; i++)
            {
                if (_rng.Next(2) == 0)
                    sb.Append(_rng.Next(999999999));
            }
            return sb.ToString();
        }
        return text;
    }

    internal static string ReverseString(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var chars = text.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }
}
