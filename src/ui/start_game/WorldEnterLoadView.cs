using System;
using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Pixel-authentic 1:1 recreation of vanilla <c>Main.menuMode == 10</c> world-loading UI:
/// - Drawn directly over the live title-screen sky, parallax hills, and Terraria logo
///   (no dark submenu dimmer).
/// - Single centered <c>Death_Text</c> status string at <c>y = 300</c> with black outline
///   displaying live vanilla progress percentages (<c>Legacy.LegacyWorldGen.51</c> Loading
///   world data -> <c>47</c> Resetting game objects -> <c>27</c> Settling liquids ->
///   <c>68</c> Drawing map).
/// - Bottom sliding <see cref="GameTipsOverlay"/> at <c>screenHeight - 150</c>.
/// Drives real threaded <c>main.tscn</c> loading + spawn chunk &amp; collision streaming
/// before seamlessly handing off control to the gameplay scene.
/// </summary>
public partial class WorldEnterLoadView : Control
{
    public const string MainScenePath = "res://src/main.tscn";
    public const float VanillaStatusTopY = 300f;
    private const double MaxSpawnWaitSeconds = 12.0;

    private enum LoadStage
    {
        Idle,
        LoadingScene,
        Instantiating,
        StreamingSpawn,
        Completed,
    }

    private Label _statusLabel = null!;
    private GameTipsOverlay _tips = null!;
    private LoadStage _stage = LoadStage.Idle;
    private string _worldName = string.Empty;
    private Main? _pendingMain;
    private double _stageElapsed;
    private int _displayPercent;
    private bool _previewMode;

    public StartGame? HostStartGame { get; set; }
    public Label StatusLabel => _statusLabel;
    public GameTipsOverlay Tips => _tips;
    public bool IsLoading => _stage is LoadStage.LoadingScene or LoadStage.Instantiating or LoadStage.StreamingSpawn;
    public string StatusTextForTest => _statusLabel?.Text ?? string.Empty;
    public int DisplayPercentForTest => _displayPercent;

    public override void _Ready()
    {
        base._Ready();
        Name = "WorldEnterLoadView";
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _statusLabel = new Label
        {
            Name = "StatusTextLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            ThemeTypeVariation = "SelectTitle",
        };
        // Vanilla menuMode == 10 draws array9[0] using DeathText at scale 0.8 (~34px) with 2px outline.
        _statusLabel.AddThemeFontSizeOverride("font_size", 34);
        _statusLabel.AddThemeConstantOverride("outline_size", 4);
        AddChild(_statusLabel);

        _tips = new GameTipsOverlay();
        AddChild(_tips);

        UpdateLayout();
    }

    public void BeginLoadWorld(string worldName)
    {
        _previewMode = false;
        _worldName = worldName;
        _pendingMain = null;
        _stageElapsed = 0.0;
        _displayPercent = 1;

        var meta = WorldFile.ReadWorldData(worldName);
        _tips.DrunkMode = meta?.DrunkWorld == true && meta?.GetGoodWorld != true;
        _tips.GetGoodMode = meta?.GetGoodWorld == true;
        _tips.TenthAnniversaryMode = meta?.TenthAnniversaryWorld == true;
        _tips.ZenithMode = meta?.GetGoodWorld == true && meta?.RemixWorld == true;
        _tips.ResetTips();

        SetStageText("Legacy.LegacyWorldGen.51", 1);
        Show();
        UpdateLayout();

        Error err = ResourceLoader.LoadThreadedRequest(MainScenePath, "PackedScene");
        if (err != Error.Ok)
        {
            GD.PushWarning($"[WorldEnterLoadView] Threaded load request returned {err}; falling back to direct load.");
            Main.SelectedWorldName = _worldName;
            Main.DeferEntryActivation = false;
            _stage = LoadStage.Completed;
            GetTree().ChangeSceneToFile(MainScenePath);
            return;
        }
        _stage = LoadStage.LoadingScene;
    }

    /// <summary>Stage a deterministic menuMode == 10 snapshot for layout &amp; screenshot tests.</summary>
    public void PreviewStateForTest(
        string stageKey,
        int percent,
        string tipKey = "Game.LoadingTips_Default.5")
    {
        _previewMode = true;
        _stage = LoadStage.Idle;
        SetStageText(stageKey, percent);
        _tips.DrunkMode = false;
        _tips.GetGoodMode = false;
        _tips.TenthAnniversaryMode = false;
        _tips.ZenithMode = false;
        _tips.PinTipForTest(tipKey, 0.5f);
        Show();
        UpdateLayout();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        UpdateLayout();
        ApplyMenuColorTint();
        if (_previewMode || _stage is LoadStage.Idle or LoadStage.Completed) return;

        _stageElapsed += delta;
        switch (_stage)
        {
            case LoadStage.LoadingScene:
                TickLoadingScene();
                break;
            case LoadStage.Instantiating:
                TickInstantiating();
                break;
            case LoadStage.StreamingSpawn:
                TickStreamingSpawn();
                break;
        }
    }

    private void TickLoadingScene()
    {
        var progress = new Godot.Collections.Array();
        var status = ResourceLoader.LoadThreadedGetStatus(MainScenePath, progress);
        float frac = progress.Count > 0 ? progress[0].AsSingle() : 0f;
        int pct = Math.Clamp(Mathf.RoundToInt(frac * 99f) + 1, 1, 100);
        SetStageText("Legacy.LegacyWorldGen.51", pct);

        if (status == ResourceLoader.ThreadLoadStatus.Loaded)
        {
            _stage = LoadStage.Instantiating;
            _stageElapsed = 0.0;
            SetStageText("Legacy.LegacyWorldGen.47", 100);
        }
        else if (status is ResourceLoader.ThreadLoadStatus.Failed or ResourceLoader.ThreadLoadStatus.InvalidResource)
        {
            GD.PushError("[WorldEnterLoadView] Threaded load of main.tscn failed; falling back.");
            Main.SelectedWorldName = _worldName;
            Main.DeferEntryActivation = false;
            _stage = LoadStage.Completed;
            GetTree().ChangeSceneToFile(MainScenePath);
        }
    }

    private void TickInstantiating()
    {
        // Let the "Resetting game objects" frame render once before instantiating Main.
        if (_stageElapsed < 0.04) return;

        var packed = ResourceLoader.LoadThreadedGet(MainScenePath) as PackedScene;
        if (packed == null)
        {
            Main.SelectedWorldName = _worldName;
            Main.DeferEntryActivation = false;
            _stage = LoadStage.Completed;
            GetTree().ChangeSceneToFile(MainScenePath);
            return;
        }

        Main.SelectedWorldName = _worldName;
        Main.DeferEntryActivation = true;
        var main = packed.Instantiate<Main>();
        var tree = GetTree();
        tree.Root.AddChild(main);
        // Keep StartGame (with this opaque menu backdrop + vanilla status UI) above Main
        // while initial spawn chunks & collision stream in underneath.
        if (HostStartGame != null && GodotObject.IsInstanceValid(HostStartGame))
            tree.Root.MoveChild(HostStartGame, tree.Root.GetChildCount() - 1);

        _pendingMain = main;
        _stage = LoadStage.StreamingSpawn;
        _stageElapsed = 0.0;
        SetStageText("Legacy.LegacyWorldGen.27", 100);
    }

    private void TickStreamingSpawn()
    {
        if (_pendingMain == null || !GodotObject.IsInstanceValid(_pendingMain))
        {
            _stage = LoadStage.Completed;
            return;
        }

        float spawnProgress = _pendingMain.GetSpawnEntryProgress();
        int pct = Math.Clamp(Mathf.RoundToInt(spawnProgress * 99f) + 1, 1, 100);
        // Vanilla sequence: brief Settling Liquids (27) then Drawing Map (68) through 100%.
        string key = _stageElapsed < 0.12 ? "Legacy.LegacyWorldGen.27" : "Legacy.LegacyWorldGen.68";
        SetStageText(key, pct);

        bool headless = DisplayServer.GetName() == "headless";
        bool timedOut = _stageElapsed >= (headless ? 2.0 : MaxSpawnWaitSeconds);
        if (_pendingMain.IsSpawnReadyForEntry() || timedOut)
            FinishHandoff();
    }

    private void FinishHandoff()
    {
        if (_pendingMain == null || !GodotObject.IsInstanceValid(_pendingMain)) return;
        _stage = LoadStage.Completed;
        var main = _pendingMain;
        _pendingMain = null;

        var tree = GetTree();
        tree.CurrentScene = main;
        main.CompleteWorldEntry();
        if (HostStartGame != null && GodotObject.IsInstanceValid(HostStartGame))
            HostStartGame.QueueFree();
    }

    private void SetStageText(string localeKey, int percent)
    {
        _displayPercent = Math.Clamp(percent, 1, 100);
        string prefix = Tr(localeKey);
        // Vanilla WorldFile / WorldGen formats either "<prefix> <pct>%" (e.g. "正在加载世界数据： 42%")
        // or "<prefix><pct>%" depending on trailing colon; match vanilla spacing cleanly.
        string formatted = prefix.EndsWith(':') || prefix.EndsWith('：')
            ? $"{prefix} {_displayPercent}%"
            : $"{prefix} {_displayPercent}%";
        if (_statusLabel != null)
            _statusLabel.Text = formatted;
    }

    private void ApplyMenuColorTint()
    {
        if (_statusLabel == null) return;
        Color baseColor = HostStartGame != null ? HostStartGame.MenuColor : Colors.White;
        // Vanilla DrawMenu: color12 = (255 + color) / 2 (bright sky-tinted white).
        Color bright = new(
            (1f + baseColor.R) * 0.5f,
            (1f + baseColor.G) * 0.5f,
            (1f + baseColor.B) * 0.5f,
            1f);
        _statusLabel.AddThemeColorOverride("font_color", bright);
    }

    private void UpdateLayout()
    {
        Vector2 view = GetViewportRect().Size;
        if (view.X <= 0f || view.Y <= 0f) return;

        float width = Mathf.Max(400f, view.X - 80f);
        _statusLabel.Position = new Vector2(
            Mathf.Round((view.X - width) * 0.5f),
            VanillaStatusTopY);
        _statusLabel.Size = new Vector2(width, 52f);
    }
}
