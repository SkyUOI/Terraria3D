using System;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla 1.4.6.2 death screen overlay (<c>Main.DrawInterface_35_YouDied</c>).
/// Renders programmatically behind chat so dead players can still open chat and run
/// commands such as <c>/respawntime</c>.
/// </summary>
public partial class MainGameUi
{
    private Control? _deathOverlay;
    private Label? _deathOverlayTitleLabel;
    private Label? _deathOverlayCoinsLabel;
    private Label? _deathOverlayCountdownLabel;
    private Label? _deathOverlaySkipLabel;
    private float _deathSkipFadeElapsed;
    private bool _deathSkipJumpWasDown;
    private bool _deathOverlayWasDead;

    public bool DeathOverlayVisibleForTest => _deathOverlay?.Visible == true;
    public string DeathOverlayCountdownTextForTest => _deathOverlayCountdownLabel?.Text ?? string.Empty;
    public string DeathOverlayTitleTextForTest => _deathOverlayTitleLabel?.Text ?? string.Empty;
    public bool DeathOverlaySkipVisibleForTest => _deathOverlaySkipLabel?.Visible == true;
    public string DeathOverlayCoinsTextForTest => _deathOverlayCoinsLabel?.Text ?? string.Empty;

    private void BuildDeathOverlayHud()
    {
        _deathOverlay = new Control
        {
            Name = "DeathOverlayHud",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 15,
        };
        AddChild(_deathOverlay);
        _deathOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Name = "DeathBackdrop",
            Color = new Color(0.18f, 0.0f, 0.0f, 0.42f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _deathOverlay.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer
        {
            Name = "DeathCenter",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _deathOverlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var column = new VBoxContainer
        {
            Name = "DeathColumn",
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddThemeConstantOverride("separation", 12);
        center.AddChild(column);

        _deathOverlayTitleLabel = CreateDeathOverlayLabel(
            "DeathTitle", 48, 4, new Color(0.92f, 0.14f, 0.14f), useDeathFont: true);
        column.AddChild(_deathOverlayTitleLabel);

        _deathOverlayCoinsLabel = CreateDeathOverlayLabel(
            "DeathDroppedCoins", 22, 3, new Color(0.96f, 0.92f, 0.86f), useDeathFont: false);
        _deathOverlayCoinsLabel.Visible = false;
        column.AddChild(_deathOverlayCoinsLabel);

        _deathOverlaySkipLabel = CreateDeathOverlayLabel(
            "DeathSkipPrompt", 30, 4, new Color(0.95f, 0.95f, 0.95f), useDeathFont: true);
        _deathOverlaySkipLabel.Visible = false;
        column.AddChild(_deathOverlaySkipLabel);

        _deathOverlayCountdownLabel = CreateDeathOverlayLabel(
            "DeathCountdown", 36, 4, new Color(0.96f, 0.96f, 0.96f), useDeathFont: true);
        _deathOverlayCountdownLabel.Visible = false;
        column.AddChild(_deathOverlayCountdownLabel);
    }

    private static Label CreateDeathOverlayLabel(
        string name, int fontSize, int outlineSize, Color fontColor, bool useDeathFont)
    {
        var label = new Label
        {
            Name = name,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (useDeathFont)
        {
            // Native high-res Death_Text.fnt via ThemeTypeVariation (matches WorldEnterLoadView & vanilla).
            label.ThemeTypeVariation = "SelectTitle";
        }
        else
        {
            Font? font = TerrariaUiKit.GetFont();
            if (font != null)
                label.AddThemeFontOverride("font", font);
        }
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", fontColor);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        return label;
    }

    private void UpdateDeathOverlayHud(float delta)
    {
        if (_deathOverlay == null ||
            _deathOverlayTitleLabel == null ||
            _deathOverlayCoinsLabel == null ||
            _deathOverlayCountdownLabel == null ||
            _deathOverlaySkipLabel == null)
        {
            return;
        }

        bool isDead = Player?.IsDead == true;
        if (isDead != _deathOverlayWasDead)
        {
            _deathOverlayWasDead = isDead;
            _deathSkipFadeElapsed = 0f;
            _deathSkipJumpWasDown = isDead && IsDeathSkipJumpDown();
            SyncMouseMode();
        }

        _deathOverlay.Visible = isDead;
        if (!isDead || Player == null)
        {
            _deathOverlayCoinsLabel.Visible = false;
            _deathOverlayCountdownLabel.Visible = false;
            _deathOverlaySkipLabel.Visible = false;
            _deathSkipFadeElapsed = 0f;
            _deathSkipJumpWasDown = false;
            return;
        }

        string title = Tr("Legacy.LegacyInterface.38");
        if (_deathOverlayTitleLabel.Text != title)
            _deathOverlayTitleLabel.Text = title;

        long lostCoins = Player.LastDeathLostCoins;
        if (lostCoins > 0)
        {
            string coinsText = FormatSafe(Tr("Main.Game.DroppedCoins"), Money(lostCoins));
            _deathOverlayCoinsLabel.Text = coinsText;
            _deathOverlayCoinsLabel.Visible = true;
        }
        else
        {
            _deathOverlayCoinsLabel.Text = string.Empty;
            _deathOverlayCoinsLabel.Visible = false;
        }

        bool jumpDown = IsDeathSkipJumpDown();
        bool jumpJustPressed = jumpDown && !_deathSkipJumpWasDown;
        _deathSkipJumpWasDown = jumpDown;

        if (Player.AllowsRespawnTimerSkip())
        {
            _deathSkipFadeElapsed = Mathf.Min(1f, _deathSkipFadeElapsed + Mathf.Max(0f, delta));
            float fadeAlpha = Mathf.Clamp(_deathSkipFadeElapsed, 0f, 1f);
            float popT = Mathf.Clamp(1f - _deathSkipFadeElapsed / 0.5f, 0f, 1f);
            float popScale = 1f + popT * popT * 0.5f;

            string skipText = Tr("Main.Game.RespawnSkip").Replace("{InputTrigger_Jump}", "Space");
            if (_deathOverlaySkipLabel.Text != skipText)
                _deathOverlaySkipLabel.Text = skipText;
            _deathOverlaySkipLabel.Modulate = new Color(1f, 1f, 1f, fadeAlpha);
            _deathOverlaySkipLabel.PivotOffset = _deathOverlaySkipLabel.Size * 0.5f;
            _deathOverlaySkipLabel.Scale = Vector2.One * popScale;
            _deathOverlaySkipLabel.Visible = true;

            if (!ChatOpen && !MultilinePromptOpen && jumpJustPressed)
                Player.SkipRespawnTime();
        }
        else
        {
            _deathSkipFadeElapsed = 0f;
            _deathOverlaySkipLabel.Visible = false;
            _deathOverlaySkipLabel.Modulate = Colors.White;
            _deathOverlaySkipLabel.Scale = Vector2.One;
        }

        float remaining = Player.RespawnTimerSeconds;
        if (remaining > 0f)
        {
            int secondsLeft = Math.Max(1, Mathf.CeilToInt(remaining));
            string countdownText = FormatSafe(Tr("Main.Game.RespawnInSuffix"), secondsLeft);
            if (_deathOverlayCountdownLabel.Text != countdownText)
                _deathOverlayCountdownLabel.Text = countdownText;
            _deathOverlayCountdownLabel.Visible = true;
        }
        else
        {
            _deathOverlayCountdownLabel.Text = string.Empty;
            _deathOverlayCountdownLabel.Visible = false;
        }
    }

    private static bool IsDeathSkipJumpDown() =>
        (InputMap.HasAction("jump") && Input.IsActionPressed("jump")) ||
        Input.IsKeyPressed(Key.Space);

    private static string FormatSafe(string pattern, object arg)
    {
        try
        {
            return string.Format(pattern, arg);
        }
        catch (FormatException)
        {
            return $"{pattern} {arg}";
        }
    }
}
