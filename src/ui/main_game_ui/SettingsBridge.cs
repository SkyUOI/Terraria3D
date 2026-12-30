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
        LayoutHud();
        ApplyDialoguePortraitPreference();
        ApplyBossBarNumberVisibility();
        ApplyVideoQualityFromSettings();
        ApplyIngameFrameSkip();
        SyncAmbientBus();
        if (!GameSettings.ShowItemText) ClearPickupTexts();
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
        if (tree.CurrentScene is Main main)
        {
            if (main.Sun != null)
                main.Sun.ShadowEnabled = GameSettings.GraphicsQuality != 3;
            var backdrop = main.FindChild("TerrariaSkyBackdrop", true, false) as Godot.Node3D;
            if (backdrop != null) backdrop.Visible = GameSettings.BackgroundEnabled;
            main.DayCycleNode?.ApplyIngameOptionsNow();
            main.FluidSystem?.RefreshWaveQuality();
        }
    }

    private void RefreshInventoryAfterSettingsChange()
    {
        RefreshCrosshairStyle();
        UpdateTooltipBackgroundVisibility();
        LayoutHud();
        RefreshAllHud();
    }
}
