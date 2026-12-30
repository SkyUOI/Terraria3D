using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Runtime side of the IngameOptions panel: AutoPause / Pause When Unfocused,
/// screen-shake suppression, and per-frame refresh of option-driven overlays.
/// Lives in a partial file so the locked/refactored Player/Main sources stay untouched.
/// </summary>
public partial class MainGameUi
{
    private bool _pausedByGameplayOptions;
    private bool _windowEverFocused = true;
    private bool _windowFocusLost;

    public bool PausedByGameOptionsForTest => _pausedByGameplayOptions;
    public string LastIngameOptionSoundForTest { get; private set; } = string.Empty;
    public int IngameOptionSoundCountForTest { get; private set; }
    public List<string> IngameOptionSoundLogForTest { get; } = new();
    public Color CursorColorForTest => GameSettings.CursorColor;
    public Color CursorBorderColorForTest => GameSettings.CursorBorderColor;
    public bool AutoReuseAllItemsForTest => GameSettings.AutoReuseAllItems;
    public bool AutoPauseForTest => GameSettings.AutoPause;
    public int InvasionProgressModeForTest => GameSettings.InvasionProgressMode;
    public float MusicVolumeForTest => GameSettings.MusicVolume;
    public float SoundVolumeForTest => GameSettings.SoundVolume;
    public float AmbientVolumeForTest => GameSettings.AmbientVolume;
    public int MinimapFrameIndexForTest => System.Array.IndexOf(GameSettings.MinimapFrameKeys, GameSettings.MinimapFrame);
    public string MinimapFrameKeyForTest => GameSettings.MinimapFrame;
    public float MapScaleForTest => GameSettings.MapScale;
    public bool HoverTextBoxesForTest => GameSettings.HoverTextBoxes;
    public bool BossNumbersForTest => GameSettings.BossNumbers;
    public bool FullscreenForTest => GameSettings.Fullscreen;
    public int FrameSkipModeForTest => GameSettings.FrameSkipMode;
    public int GraphicsQualityForTest => GameSettings.GraphicsQuality;
    public bool BackgroundEnabledForTest => GameSettings.BackgroundEnabled;
    public bool GoreVisualsAllowedForTest => GameSettings.GoreVisualsAllowed;
    public bool ForegroundSunlightEffectsForTest => GameSettings.ForegroundSunlightEffects;
    public bool HeatDistortionForTest => GameSettings.HeatDistortion;
    public bool ScreenShakeForTest => GameSettings.ScreenShake;
    public bool LockOnPriorityForTest => GameSettings.LockOnPriority == 2;
    public int LockOnPriorityIndexForTest => GameSettings.LockOnPriority;
    public bool SmartBlocksEnabledForTest => GameSettings.SmartBlocksEnabled;
    public bool SmartCursorModeIsToggleForTest => GameSettings.SmartCursorModeIsToggle;
    public bool SmartAxeAfterPickaxeForTest => GameSettings.SmartAxeAfterPickaxe;
    public bool DisableQuickTrashForTest => GameSettings.DisableQuickTrash;
    public bool DisableLeftShiftTrashCanForTest => GameSettings.DisableLeftShiftTrashCan;
    public bool PlacementPreviewForTest => GameSettings.PlacementPreview;
    public bool HighlightNewItemsForTest => GameSettings.HighlightNewItems;
    public bool ShowItemTextForTest => GameSettings.ShowItemText;
    public bool ReversedUpDownArmorSetBonusesForTest => GameSettings.ReversedUpDownArmorSetBonuses;
    public bool HoverControlClickForTest => GameSettings.HoverControlClick;
    public bool PlayWhenUnfocusedForTest => GameSettings.PlayWhenUnfocused;
    public bool AutoSaveForTest => GameSettings.AutoSave;
    public float CameraZoomForTest => GameSettings.CameraZoom;
    public float UiScaleForTest => GameSettings.UiScale;
    public int ParallaxPercentForTest => GameSettings.ParallaxPercent;
    public int SmartDoorsPreferenceForTest => GameSettings.SmartDoors;
    public string ResourceSetForTest => GameSettings.ResourceSet;
    public int DialoguePortraitPreferenceForTest => GameSettings.DialoguePortraitPreference;
    public bool MouseShowBuildingGridForTest => GameSettings.MouseShowBuildingGrid;
    public bool SmartDoorsEnabledForTest => GameSettings.SmartDoors == 0;
    public bool FlashyEffectsInterfaceForTest => GameSettings.FlashyEffectsInterface;
    public bool FlashyEffectsWorldForTest => GameSettings.FlashyEffectsWorld;
    public bool StormEffectsForTest => GameSettings.StormEffects;
    public bool TilesSwayInWindForTest => GameSettings.TilesSwayInWind;
    public int WaveQualityForTest => GameSettings.WaveQuality;
    public int LightingModeForTest => GameSettings.LightingMode;

    private void RecordIngameOptionSound(string id)
    {
        if (id is not ("Menu_Open" or "Menu_Close" or "Menu_Tick")) return;
        LastIngameOptionSoundForTest = id;
        IngameOptionSoundLogForTest.Add(id);
        IngameOptionSoundCountForTest++;
    }
    public bool AutoPauseShouldPauseForTest =>
        GameSettings.AutoPause && BlocksWorldInput && Player?.MainScene?.Network?.SessionActive != true;

    private void TickIngameOptionsRuntime(float delta)
    {
        bool session = Player?.MainScene?.Network?.SessionActive == true;
        bool shouldPause = GameSettings.AutoPause && BlocksWorldInput && !session;

        if (DisplayServer.GetName() != "headless" && GetWindow() is { } window)
        {
            bool focused = window.HasFocus();
            if (focused)
            {
                _windowEverFocused = true;
                _windowFocusLost = false;
            }
            else if (_windowEverFocused)
            {
                _windowFocusLost = true;
            }
            if (_windowFocusLost && !GameSettings.PlayWhenUnfocused)
                shouldPause = true;
            else if (_windowFocusLost && GameSettings.PlayWhenUnfocused && !GameSettings.AutoPause)
                shouldPause = false;
        }

        if (shouldPause && !GetTree().Paused)
        {
            GetTree().Paused = true;
            _pausedByGameplayOptions = true;
        }
        else if (!shouldPause && _pausedByGameplayOptions && GetTree().Paused)
        {
            GetTree().Paused = false;
            _pausedByGameplayOptions = false;
        }

        if (!GameSettings.ScreenShake && GetViewport()?.GetCamera3D() is { } camera)
        {
            camera.HOffset = 0f;
            camera.VOffset = 0f;
        }

        EnsureIngameEffectOverlays();
        UpdateIngameEffectOverlays();
        TickIngameExtras(delta);
    }

    internal void ReleaseGameplayPause()
    {
        if (_pausedByGameplayOptions && IsInsideTree() && GetTree() != null && GetTree().Paused)
            GetTree().Paused = false;
        _pausedByGameplayOptions = false;
    }
}
