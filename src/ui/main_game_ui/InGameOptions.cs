using System;
using Godot;
using Terraria3D.achievements;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla 1.4.6.2 IngameOptions settings panel host. The visual/interaction logic lives in
/// <see cref="IngameOptionsView"/>; this partial owns the modal lifecycle, the Inventory_Back13
/// panels and compatibility proxy buttons expected by the rest of the UI test suite.
/// </summary>
public partial class MainGameUi
{
    private NinePatchRect _options = null!;
    private NinePatchRect _optionsCategories = null!;
    private NinePatchRect _optionsPage = null!;
    private IngameOptionsView _ingameOptionsView = null!;
    private readonly Button[] _categoryProxies = new Button[8];
    private Button? _autoFireProxy;
    private Control? _ingameSubmenuOverlay;

    private string Menu(int key) => Tr($"Legacy.LegacyMenu.{key}");

    private void BuildSettingsModal()
    {
        _settingsModal = Layer(this, "InGameSettingsModal");
        _settingsModal.MouseFilter = MouseFilterEnum.Stop;
        _settingsModal.ZIndex = 40;
        _settingsModal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _settingsModal.Visible = false;
        _settingsModal.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true } && _ingameOptionsView != null)
                _ingameOptionsView.RefreshLayout();
        };

        // Vanilla IngameOptions.Draw: Utils.DrawInvBG(Inventory_Back13, 10px corners):
        // outer panel 710x520 at Color(33,15,91)*0.685; left 315x420 at (30,70) and
        // right 305x420 at (375,70), both Color(63,65,151)*0.785.
        _options = VanillaInvPanel(_settingsModal, "Options", new Rect2(0, 0, 710, 520),
            new Color(33f / 255f, 15f / 255f, 91f / 255f, 1f) * 0.685f);
        var defaultInvBack = new Color(63f / 255f, 65f / 255f, 151f / 255f, 1f) * 0.785f;
        _optionsCategories = VanillaInvPanel(_options, "Categories", new Rect2(30, 70, 315, 420), defaultInvBack);
        _optionsPage = VanillaInvPanel(_options, "OptionsPage", new Rect2(375, 70, 305, 420), defaultInvBack);

        _ingameOptionsView = new IngameOptionsView
        {
            Name = "IngameOptionsView",
            Position = Vector2.Zero,
            Size = new Vector2(IngameOptionsView.PanelWidth, IngameOptionsView.PanelHeight),
            ZIndex = 2,
        };
        _options.AddChild(_ingameOptionsView);
        _ingameOptionsView.SoundRequested = id => Sound(id);
        _ingameOptionsView.SettingsChanged = ApplyIngameSettingsLive;
        _ingameOptionsView.LayoutChanged = UpdateOptionsProxies;
        _ingameOptionsView.KeybindsRequested = OpenIngameKeybinds;
        _ingameOptionsView.AchievementsRequested = OpenIngameAchievements;
        _ingameOptionsView.CloseMenuRequested = () => CloseSettings();
        _ingameOptionsView.SaveExitRequested = () =>
        {
            CloseSettings(playSound: false);
            Player.MainScene?.SaveAndExitToMenu();
        };

        // Compatibility/hit proxies for left entries: Category_0..3 = General/Interface/Video/Cursor,
        // Category_4 = Controls (keybinds), Category_5 = Achievements, ResumeBtn = Close Menu,
        // SaveExitBtn = Save & Exit. They are transparent; IngameOptionsView draws the actual text
        // and handles real pointers, while tests can emit pressed() on these nodes.
        for (int i = 0; i < 8; i++)
        {
            int row = i;
            string name = i switch
            {
                6 => "ResumeBtn",
                7 => "SaveExitBtn",
                _ => $"Category_{i}",
            };
            var proxy = new Button
            {
                Name = name,
                Flat = true,
                FocusMode = FocusModeEnum.None,
                MouseFilter = MouseFilterEnum.Ignore,
                Modulate = new Color(1f, 1f, 1f, 0f),
            };
            proxy.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            proxy.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
            proxy.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
            proxy.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            proxy.Pressed += () =>
            {
                if (_ingameOptionsView == null) return;
                _ingameOptionsView.TriggerLeft(row);
            };
            _optionsCategories.AddChild(proxy);
            _categoryProxies[i] = proxy;
        }

        // Vanilla cat0 row16 Autofire proxy used by UI regression tests.
        _autoFireProxy = new Button
        {
            Name = "AutoFire",
            Flat = true,
            FocusMode = FocusModeEnum.None,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0f),
        };
        _autoFireProxy.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        _autoFireProxy.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        _autoFireProxy.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        _autoFireProxy.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _autoFireProxy.Pressed += () =>
        {
            if (_ingameOptionsView == null) return;
            if (_ingameOptionsView.ActiveCategory != 0) _ingameOptionsView.TriggerLeft(0);
            _ingameOptionsView.ClickRightRowForTest(16);
        };
        _optionsPage.AddChild(_autoFireProxy);
    }

    private static NinePatchRect VanillaInvPanel(Node parent, string name, Rect2 rect, Color color)
    {
        var panel = new NinePatchRect
        {
            Name = name,
            Texture = LocalAssets.Image("Inventory_Back13"),
            TextureFilter = TextureFilterEnum.Nearest,
            Position = rect.Position,
            Size = rect.Size,
            SelfModulate = color,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        parent.AddChild(panel);
        return panel;
    }

    private void OpenSettings()
    {
        Sound("Menu_Open");
        _settingsModal.Visible = true;
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = false;
        PositionSettings();
        _ingameOptionsView.ResetForOpen();
        UpdateOptionsProxies();
        SyncMouseMode();
    }

    private void CloseSettings(bool playSound = true)
    {
        GameSettings.Save();
        if (playSound) Sound("Menu_Close");
        _ingameOptionsView?.CloseView();
        if (_ingameSubmenuOverlay != null)
        {
            _ingameSubmenuOverlay.QueueFree();
            _ingameSubmenuOverlay = null;
        }
        _options.Visible = true;
        _settingsModal.Visible = false;
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = true;
        ApplyIngameSettingsLive();
        SyncMouseMode();
    }

    private void PositionSettings()
    {
        float uiScale = Math.Clamp(GameSettings.UiScale, 0.5f, 2f);
        _options.Scale = Vector2.One * (Math.Min(_lastViewport.Y / 982f, _lastViewport.X / 780f) * uiScale);
        _options.Position = ((_lastViewport - _options.Size * _options.Scale) * 0.5f).Round();
    }

    private void UpdateOptionsProxies()
    {
        if (_ingameOptionsView == null) return;
        for (int i = 0; i < _categoryProxies.Length; i++)
        {
            Button proxy = _categoryProxies[i];
            Rect2 rect = _ingameOptionsView.LeftRowRectForTest(i);
            var localPos = new Vector2(rect.Position.X - 30f, rect.Position.Y - 70f);
            proxy.Position = localPos;
            proxy.Size = new Vector2(Mathf.Max(8f, rect.Size.X), Mathf.Max(8f, rect.Size.Y));
            string text = _ingameOptionsView.LeftRowTextForTest(i);
            if (proxy.Text != text) proxy.Text = text;
        }
        if (_autoFireProxy != null)
        {
            bool cat0 = _ingameOptionsView.ActiveCategory == 0;
            Rect2 rect = _ingameOptionsView.RowTextRectForTest(16);
            var localPos = new Vector2(rect.Position.X - 375f, rect.Position.Y - 70f);
            _autoFireProxy.Position = localPos;
            _autoFireProxy.Size = new Vector2(Mathf.Max(8f, rect.Size.X), Mathf.Max(8f, rect.Size.Y));
            string text = _ingameOptionsView.RowTextForTest(16);
            if (_autoFireProxy.Text != text) _autoFireProxy.Text = text;
            _autoFireProxy.Visible = cat0;
        }
    }

    /// <summary>Compatibility helper used by achievement popups to jump to a page.</summary>
    private void ShowOptions(int index)
    {
        if (index is >= 0 and <= 3)
        {
            if (!_settingsModal.Visible) OpenSettings();
            _ingameOptionsView.SelectCategoryForTest(index);
            return;
        }
        if (index == 5)
        {
            if (!_settingsModal.Visible) OpenSettings();
            OpenIngameAchievements();
            return;
        }
        if (index == 4)
        {
            if (!_settingsModal.Visible) OpenSettings();
            OpenIngameKeybinds();
        }
    }

    private void ApplyIngameSettingsLive()
    {
        SettingsBridge.ApplyAll(this);
        UpdateOptionsProxies();
    }

    internal void PlaySettingsSound(string id) => Sound(id);
    internal MinimapWidget MinimapForSettings => _minimap;
    internal Player? PlayerForSettings => Player;

    private void OpenIngameKeybinds()
    {
        _ingameOptionsView?.CloseView();
        GameSettings.Save();
        ShowIngameSubmenu(IngameShell.CreateKeybindsView(this, ReopenSettingsFromSubmenu));
    }

    private void OpenIngameAchievements()
    {
        _ingameOptionsView?.CloseView();
        GameSettings.Save();
        ShowIngameSubmenu(IngameShell.CreateAchievementsView(this, ReopenSettingsFromSubmenu));
    }

    private void ShowIngameSubmenu(Control view)
    {
        if (_ingameSubmenuOverlay != null)
        {
            _ingameSubmenuOverlay.QueueFree();
            _ingameSubmenuOverlay = null;
        }
        _options.Visible = false;
        _settingsModal.Visible = true;
        _ingameSubmenuOverlay = Layer(_settingsModal, "InGameSubmenuOverlay");
        _ingameSubmenuOverlay.ZIndex = 45;
        _ingameSubmenuOverlay.MouseFilter = MouseFilterEnum.Stop;
        _ingameSubmenuOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _ingameSubmenuOverlay.AddChild(view);
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = false;
        SyncMouseMode();
    }

    private void CloseIngameSubmenu()
    {
        if (_ingameSubmenuOverlay != null)
        {
            _ingameSubmenuOverlay.QueueFree();
            _ingameSubmenuOverlay = null;
        }
        _options.Visible = true;
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = true;
        SyncMouseMode();
    }

    internal void ReopenSettingsFromSubmenu()
    {
        CloseIngameSubmenu();
        _hudRoot.Visible = Hearts.Visible = Stars.Visible = false;
        _settingsModal.Visible = true;
        PositionSettings();
        _ingameOptionsView.ResetForOpen();
        UpdateOptionsProxies();
        SyncMouseMode();
    }

    internal bool IngameSubmenuOpen => _ingameSubmenuOverlay != null;
}
