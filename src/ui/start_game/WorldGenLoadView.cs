using System;
using System.Text;
using Godot;
using Terraria3D.world;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Pixel-authentic 1:1 recreation of vanilla <c>Terraria.GameContent.UI.States.UIWorldLoad</c>:
/// - Vertically responsive centered <see cref="WorldGenProgressBar"/> (<c>Top = Lerp(270, 370, (H-600)/100)</c>).
/// - Centered <c>Death_Text</c> <c>UIHeader</c> 70px above the bar with secret-seed easter eggs
///   (Drunk digits, Not the Bees, For the Worthy reversed text, Celebrationmk10 HotPink).
/// - Bottom sliding <see cref="GameTipsOverlay"/> at <c>screenHeight - 150</c>.
/// - Esc cancels generation cleanly (<c>Main.UI.Canceling</c>).
/// </summary>
public partial class WorldGenLoadView : Control
{
    [Signal]
    public delegate void GenerationFinishedEventHandler(string worldName, bool succeeded);

    private readonly Random _rng = new();
    private WorldGenProgressBar _progressBar = null!;
    private Label _headerLabel = null!;
    private GameTipsOverlay _tips = null!;
    private WorldGenRunner? _runner;
    private bool _previewMode;
    private string _previewStatusText = string.Empty;

    public WorldGenProgressBar ProgressBar => _progressBar;
    public Label HeaderLabel => _headerLabel;
    public GameTipsOverlay Tips => _tips;
    public bool IsRunning => _runner != null && _runner.State == WorldGenRunner.RunState.Running;

    public float OverallProgressForTest => _progressBar?.OverallProgress ?? 0f;
    public float CurrentProgressForTest => _progressBar?.CurrentProgress ?? 0f;
    public string HeaderTextForTest => _headerLabel?.Text ?? string.Empty;

    public override void _Ready()
    {
        base._Ready();
        Name = "WorldGenLoadView";
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _progressBar = new WorldGenProgressBar();
        AddChild(_progressBar);

        _headerLabel = new Label
        {
            Name = "ProgressMessage",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            ThemeTypeVariation = "SelectTitle",
        };
        _headerLabel.AddThemeFontSizeOverride("font_size", 38);
        _headerLabel.AddThemeConstantOverride("outline_size", 4);
        AddChild(_headerLabel);

        _tips = new GameTipsOverlay();
        AddChild(_tips);

        UpdateLayout();
    }

    public static float ComputeBarTop(float viewportHeight) =>
        Mathf.Lerp(270f, 370f, Mathf.Clamp((viewportHeight - 600f) / 100f, 0f, 1f));

    public void StartGeneration(WldData worldData, string requestedEvilOption, int minPassDisplayMs = 70)
    {
        StopRunner();
        _previewMode = false;
        _runner = new WorldGenRunner(worldData, requestedEvilOption)
        {
            MinPassDisplayMs = minPassDisplayMs,
        };

        _progressBar.IsCrimson = _runner.IsCrimson;
        _progressBar.GeneratingRandomEvil = _runner.GeneratingRandomEvil;
        _progressBar.IsDrunkWorld = _runner.IsDrunk;
        _progressBar.FreezeDrunkFlickerForTest = false;
        _progressBar.SetProgress(0f, 0f);

        _tips.DrunkMode = _runner.IsDrunk && !_runner.IsGetGood;
        _tips.GetGoodMode = _runner.IsGetGood;
        _tips.TenthAnniversaryMode = _runner.IsTenthAnniversary;
        _tips.ZenithMode = _runner.IsZenith;
        _tips.ResetTips();

        Show();
        UpdateLayout();
        _runner.Start();
    }

    /// <summary>Stage a deterministic visual snapshot for viewport layout/screenshot tests.</summary>
    public void PreviewStateForTest(
        string messageKey,
        float overallProgress,
        float currentProgress,
        string evilStyle = "Corruption",
        bool drunk = false,
        bool getGood = false,
        bool notTheBees = false,
        bool tenthAnniversary = false,
        string tipKey = "Game.LoadingTips_Default.1")
    {
        StopRunner();
        _previewMode = true;
        _progressBar.IsCrimson = evilStyle == "Crimson";
        _progressBar.GeneratingRandomEvil = evilStyle == "Random";
        _progressBar.IsDrunkWorld = drunk;
        _progressBar.FreezeDrunkFlickerForTest = true;
        _progressBar.SetProgress(overallProgress, currentProgress);

        string text = Tr(messageKey);
        if (notTheBees && !(getGood && false))
            text = Tr("Main.UI.WorldGenEasterEgg_GeneratingBees");
        if (getGood)
            text = GameTipsOverlay.ReverseString(text);
        _previewStatusText = text;
        _headerLabel.Text = _previewStatusText;
        _headerLabel.AddThemeColorOverride("font_color", tenthAnniversary ? Colors.HotPink : Colors.White);

        _tips.DrunkMode = false;
        _tips.GetGoodMode = getGood;
        _tips.TenthAnniversaryMode = tenthAnniversary;
        _tips.ZenithMode = false;
        _tips.PinTipForTest(tipKey, 0.5f);

        Show();
        UpdateLayout();
    }

    public void RequestCancel()
    {
        if (_runner == null || _runner.State != WorldGenRunner.RunState.Running) return;
        _runner.RequestCancel();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || _previewMode || _runner == null) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            RequestCancel();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        UpdateLayout();
        if (_previewMode || _runner == null) return;

        float overall = (float)_runner.TotalProgress;
        float current = (float)_runner.CurrentProgress;
        _progressBar.SetProgress(overall, current);

        string text = _runner.CancelRequested
            ? Tr("Main.UI.Canceling")
            : FormatVanillaMessage(_runner);
        _headerLabel.Text = text;

        Color headerColor = _runner.IsTenthAnniversary && !_runner.IsZenith
            ? Colors.HotPink
            : Colors.White;
        _headerLabel.AddThemeColorOverride("font_color", headerColor);

        var state = _runner.State;
        if (state is WorldGenRunner.RunState.Completed
            or WorldGenRunner.RunState.Cancelled
            or WorldGenRunner.RunState.Failed)
        {
            string name = _runner.WorldData.WorldName;
            bool ok = state == WorldGenRunner.RunState.Completed;
            if (state == WorldGenRunner.RunState.Failed && !string.IsNullOrEmpty(_runner.ErrorMessage))
                GD.PushError($"[WorldGenLoadView] World generation failed for '{name}': {_runner.ErrorMessage}");
            StopRunner();
            EmitSignal(SignalName.GenerationFinished, name, ok);
        }
    }

    private string FormatVanillaMessage(WorldGenRunner runner)
    {
        string text = Tr(runner.MessageKey);
        if (runner.IsDrunk && !runner.IsGetGood)
        {
            var sb = new StringBuilder(32);
            sb.Append(_rng.Next(999999999));
            for (int i = 0; i < 3; i++)
            {
                if (_rng.Next(2) == 0)
                    sb.Append(_rng.Next(999999999));
            }
            return sb.ToString();
        }
        if (runner.IsNotTheBees && !runner.IsZenith)
            text = Tr("Main.UI.WorldGenEasterEgg_GeneratingBees");
        if (runner.IsGetGood)
            text = GameTipsOverlay.ReverseString(text);
        return text;
    }

    private void UpdateLayout()
    {
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;

        float barTop = ComputeBarTop(view.Y);
        float barX = Mathf.Round((view.X - WorldGenProgressBar.BarWidth) * 0.5f);
        _progressBar.Position = new Vector2(barX, Mathf.Round(barTop));
        _progressBar.Size = new Vector2(WorldGenProgressBar.BarWidth, WorldGenProgressBar.BarHeight);

        float headerWidth = Mathf.Max(WorldGenProgressBar.BarWidth, view.X - 80f);
        _headerLabel.Position = new Vector2(
            Mathf.Round((view.X - headerWidth) * 0.5f),
            Mathf.Round(barTop - 70f));
        _headerLabel.Size = new Vector2(headerWidth, 54f);
    }

    private void StopRunner()
    {
        if (_runner == null) return;
        _runner.Dispose();
        _runner = null;
    }

    public override void _ExitTree()
    {
        StopRunner();
        base._ExitTree();
    }
}
