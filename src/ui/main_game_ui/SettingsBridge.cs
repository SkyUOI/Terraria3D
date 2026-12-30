using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Applies vanilla IngameOptions settings to the live 3D/UI systems.
/// The settings panel itself only edits <see cref="GameSettings"/>; this bridge is the
/// single place that pushes audio, cursor, video and HUD toggles into the engine.
/// </summary>
public static class SettingsBridge
{
    public static void ApplyAll(MainGameUi? ui)
    {
        GameSettings.EnsureMusicBus();
        GameSettings.ApplyCursor();
        ui?.ApplyIngameOptionEffects();
    }
}

public partial class MainGameUi
{
    internal void ApplyIngameOptionEffects()
    {
        PlayerForSettings?.ApplyZoom();
        ApplyHudScaleFromSettings();
        MinimapForSettings?.ApplySettingsFromPreferences();
        ApplyResourceSetView();
        ApplyDialoguePortraitPreference();
        ApplyBossBarNumberVisibility();
        ApplyVideoQualityFromSettings();
        ApplyLightingModeFromSettings();
        RefreshInventoryAfterSettingsChange();
    }

    private void ApplyHudScaleFromSettings()
    {
        LayoutHud();
    }

    private void ApplyResourceSetView()
    {
        Hearts?.ApplyResourceSetStyle(GameSettings.ResourceSet);
        Stars?.ApplyResourceSetStyle(GameSettings.ResourceSet);
        RefreshAllHud();
    }

    private void ApplyDialoguePortraitPreference()
    {
        ApplyNpcDialogPortraitMode();
    }

    private void ApplyBossBarNumberVisibility()
    {
        _bossBar?.RefreshNumberVisibility();
    }

    private void ApplyVideoQualityFromSettings()
    {
        var tree = GetTree();
        if (tree == null) return;
        Viewport? vp = tree.Root?.GetViewport();
        if (vp != null)
        {
            vp.Scaling3DScale = GameSettings.GraphicsQuality switch
            {
                1 => 1.0f,
                2 => 0.85f,
                3 => 0.7f,
                _ => 1.0f,
            };
        }
        if (tree.CurrentScene is Main main && main.Sun != null)
            main.Sun.ShadowEnabled = GameSettings.GraphicsQuality != 3;
        if (tree.CurrentScene is Main main2 && main2.SkyEnvironment?.Environment is { } env2)
        {
            var backdrop = main2.FindChild("TerrariaSkyBackdrop", true, false) as Godot.Node3D;
            if (backdrop != null) backdrop.Visible = GameSettings.BackgroundEnabled;
            env2.BackgroundMode = GameSettings.BackgroundEnabled
                ? Godot.Environment.BGMode.Sky
                : Godot.Environment.BGMode.Color;
        }
    }

    private void ApplyLightingModeFromSettings()
    {
        var tree = GetTree();
        if (tree?.CurrentScene is not Main main) return;
        var env = main.SkyEnvironment?.Environment;
        if (env == null) return;
        env.AdjustmentEnabled = true;
        switch (GameSettings.LightingMode)
        {
            case 0: // White
                env.AdjustmentSaturation = 0.1f;
                env.AdjustmentBrightness = 1.15f;
                env.AdjustmentContrast = 1.1f;
                break;
            case 1: // Retro
                env.AdjustmentSaturation = 0.65f;
                env.AdjustmentBrightness = 1.0f;
                env.AdjustmentContrast = 1.25f;
                break;
            case 2: // Trippy
                env.AdjustmentSaturation = 1.5f;
                env.AdjustmentBrightness = 1.1f;
                env.AdjustmentContrast = 1.15f;
                break;
            default: // Color
                env.AdjustmentSaturation = 1.0f;
                env.AdjustmentBrightness = 1.0f;
                env.AdjustmentContrast = 1.0f;
                break;
        }
    }

    private void RefreshInventoryAfterSettingsChange()
    {
        RefreshCrosshairStyle();
        UpdateTooltipBackgroundVisibility();
        LayoutHud();
    }
}
