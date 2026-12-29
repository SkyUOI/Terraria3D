using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Pixel-authentic 1:1 recreation of vanilla <c>Terraria.GameContent.UI.Elements.UIGenProgressBar</c>:
/// - Overall progress bar: 570×16 at (+20, +40), filled with exact XNA PackedValue evil tints
///   (Random #3D5BDD, Crimson #FFED83, Corrupt #5FF256), empty RGB(48,48,48), 2px dark separator.
/// - Sub-pass progress bar: 508×8 at (+50, +60), filled with #57A8C2, empty RGB(33,33,33), 2px separator.
/// - Decorative frame overlays drawn on top: <c>Outer_Corrupt/Crimson/Random</c> (620×70 at -8,0)
///   and <c>Outer_Lower</c> (532×46 at +36,+60).
/// </summary>
public partial class WorldGenProgressBar : Control
{
    public const float BarWidth = 612f;
    public const float BarHeight = 70f;
    public const int LongBarWidth = 570;
    public const int SmallBarWidth = 508;
    public const int LongBarHeight = 16;
    public const int SmallBarHeight = 8;

    // Exact XNA Color.PackedValue (ABGR) constants from UIGenProgressBar.DrawSelf:
    // Random:  4292696893u -> RGB(61, 91, 221)
    // Crimson: 4286836223u -> RGB(255, 237, 131)
    // Corrupt: 4283888223u -> RGB(95, 242, 86)
    // Lower:   4290947159u -> RGB(87, 168, 194)
    public static readonly Color RandomFillColor = Color.Color8(61, 91, 221, 255);
    public static readonly Color CrimsonFillColor = Color.Color8(255, 237, 131, 255);
    public static readonly Color CorruptFillColor = Color.Color8(95, 242, 86, 255);
    public static readonly Color LowerFillColor = Color.Color8(87, 168, 194, 255);
    public static readonly Color UpperEmptyColor = Color.Color8(48, 48, 48, 255);
    public static readonly Color LowerEmptyColor = Color.Color8(33, 33, 33, 255);

    private readonly Random _rng = new();
    private Texture2D? _texOuterCorrupt;
    private Texture2D? _texOuterCrimson;
    private Texture2D? _texOuterRandom;
    private Texture2D? _texOuterLower;

    private float _overallProgress;
    private float _currentProgress;

    public bool IsCrimson { get; set; }
    public bool GeneratingRandomEvil { get; set; }
    public bool IsDrunkWorld { get; set; }
    public bool FreezeDrunkFlickerForTest { get; set; }

    public float OverallProgress => _overallProgress;
    public float CurrentProgress => _currentProgress;
    public bool HasAllTexturesLoaded =>
        _texOuterCorrupt != null && _texOuterCrimson != null &&
        _texOuterRandom != null && _texOuterLower != null;

    public override void _Ready()
    {
        base._Ready();
        Name = "UIGenProgressBar";
        CustomMinimumSize = new Vector2(BarWidth, BarHeight);
        Size = new Vector2(BarWidth, BarHeight);
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;

        _texOuterCorrupt = LocalAssets.Image("UI/WorldGen/Outer_Corrupt");
        _texOuterCrimson = LocalAssets.Image("UI/WorldGen/Outer_Crimson");
        _texOuterRandom = LocalAssets.Image("UI/WorldGen/Outer_Random");
        _texOuterLower = LocalAssets.Image("UI/WorldGen/Outer_Lower");
    }

    public void SetProgress(float overallProgress, float currentProgress)
    {
        float nextOverall = Mathf.Clamp(overallProgress, 0f, 1f);
        float nextCurrent = Mathf.Clamp(currentProgress, 0f, 1f);
        if (!Mathf.IsEqualApprox(_overallProgress, nextOverall) ||
            !Mathf.IsEqualApprox(_currentProgress, nextCurrent) ||
            (IsDrunkWorld && !FreezeDrunkFlickerForTest))
        {
            _overallProgress = nextOverall;
            _currentProgress = nextCurrent;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        bool crimson = IsCrimson;
        bool randomEvil = GeneratingRandomEvil;
        if (IsDrunkWorld && !FreezeDrunkFlickerForTest && _rng.Next(2) == 0)
        {
            crimson = _rng.Next(2) == 0;
            randomEvil = _rng.Next(4) == 0;
        }

        int completedOverall = (int)(_overallProgress * LongBarWidth);
        int completedCurrent = (int)(_currentProgress * SmallBarWidth);

        Color upperFill = randomEvil ? RandomFillColor : (crimson ? CrimsonFillColor : CorruptFillColor);
        DrawFilling2(new Vector2(20f, 40f), LongBarHeight, completedOverall, LongBarWidth,
            upperFill, upperFill.Lerp(Colors.Black, 0.5f), UpperEmptyColor);

        DrawFilling2(new Vector2(50f, 60f), SmallBarHeight, completedCurrent, SmallBarWidth,
            LowerFillColor, LowerFillColor.Lerp(Colors.Black, 0.5f), LowerEmptyColor);

        Texture2D? outer = randomEvil ? _texOuterRandom : (crimson ? _texOuterCrimson : _texOuterCorrupt);
        if (outer != null)
            DrawTexture(outer, new Vector2(-8f, 0f), Colors.White);
        if (_texOuterLower != null)
            DrawTexture(_texOuterLower, new Vector2(-8f + 44f, 60f), Colors.White);
    }

    private void DrawFilling2(Vector2 topLeft, int height, int completedWidth, int totalWidth,
        Color filled, Color separator, Color empty)
    {
        if ((completedWidth & 1) != 0)
            completedWidth--;
        completedWidth = Math.Clamp(completedWidth, 0, totalWidth);

        if (completedWidth > 0)
            DrawRect(new Rect2(topLeft.X, topLeft.Y, completedWidth, height), filled);
        int remain = totalWidth - completedWidth;
        if (remain > 0)
            DrawRect(new Rect2(topLeft.X + completedWidth, topLeft.Y, remain, height), empty);
        if (completedWidth >= 2)
            DrawRect(new Rect2(topLeft.X + completedWidth - 2, topLeft.Y, 2, height), separator);
    }
}
