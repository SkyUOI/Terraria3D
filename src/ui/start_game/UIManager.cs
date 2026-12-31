using System.Collections.Generic;
using Godot;
using Terraria3D.net;

namespace Terraria3D.ui.start_game;

public partial class UIManager : Node
{
    public enum MenuPanel
    {
        Main,
        PlayerChoose,
        WorldChoose,
        Settings,
        Credits,
        Multiplayer,
        Achievements,
        Workshop,  // repurposed for mod management
        ModInfo,   // individual mod detail view
        WorldGenerating, // vanilla UIWorldLoad (creating world dual progress bar)
        WorldLoading,    // vanilla Main.menuMode == 10 (entering world loading screen)
    }

    /// <summary>
    /// Vanilla submenu backdrop: title-screen art (logo/landscape) sits behind a heavy
    /// black scrim while Player/World select or other menus are open (reference UI.png
    /// background around RGB 6,6,25 with the logo faintly visible).
    /// </summary>
    public const float SubmenuDimmerAlpha = 0.86f;

    private readonly List<MenuPanel> _history = new() { MenuPanel.Main };
    private readonly Dictionary<MenuPanel, Control> _panels = new();
    private ColorRect? _submenuDimmer;

    [Export]
    public VBoxContainer MainButtons { get; set; }
    [Export]
    public Control PlayerChoosePanel { get; set; }

    /// <summary>Current top panel in the menu navigation stack (Main = title screen).</summary>
    public MenuPanel CurrentPanel => _history.Count > 0 ? _history[^1] : MenuPanel.Main;

    public StartGame? Host => GetParent() as StartGame;
    public Control? MultiplayerPanel => _panels.TryGetValue(MenuPanel.Multiplayer, out var panel) ? panel : null;
    public void OpenMultiplayerCharacterSelect()
    {
        MultiplayerManager.ClearPending();
        MultiplayerManager.BeginMultiplayerMenu();
        if (PlayerChoosePanel is PlayerChoose playerChoose)
            playerChoose.LoadAndShow();
        if (CurrentPanel == MenuPanel.Main)
            NavigateTo(MenuPanel.PlayerChoose);
    }

    public void OpenMultiplayerLobby()
    {
        if (!_panels.ContainsKey(MenuPanel.Multiplayer)) return;
        if (CurrentPanel != MenuPanel.Multiplayer)
            NavigateTo(MenuPanel.Multiplayer);
        else _panels[MenuPanel.Multiplayer].Show();
    }

    public bool IsSubmenuDimmerVisibleForTest => _submenuDimmer?.Visible == true;
    public float SubmenuDimmerAlphaForTest => _submenuDimmer?.Color.A ?? 0f;
    public void NavigateToWorldChooseForTest() => NavigateTo(MenuPanel.WorldChoose);

    public override void _Ready()
    {
        _panels[MenuPanel.PlayerChoose] = PlayerChoosePanel;
        // Parent StartGame is still setting up its scene children during child _Ready,
        // so insert the backdrop dimmer on the next idle step.
        Callable.From(UpdateSubmenuDimmer).CallDeferred();
    }

    private void EnsureSubmenuDimmer()
    {
        if (_submenuDimmer != null && GodotObject.IsInstanceValid(_submenuDimmer)) return;
        Node? host = GetParent();
        if (host == null) return;
        _submenuDimmer = new ColorRect
        {
            Name = "SubmenuDimmer",
            Color = new Color(0f, 0f, 0f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        host.AddChild(_submenuDimmer);
        _submenuDimmer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        int panelIndex = PlayerChoosePanel != null ? PlayerChoosePanel.GetIndex() : host.GetChildCount() - 1;
        host.MoveChild(_submenuDimmer, Mathf.Max(0, panelIndex));
    }

    private void UpdateSubmenuDimmer()
    {
        EnsureSubmenuDimmer();
        if (_submenuDimmer == null) return;
        // Vanilla Main.DrawMenu keeps the live title sky/hills/logo un-dimmed on the main
        // screen and during world generation (UIWorldLoad) or world entry (menuMode == 10).
        bool open = CurrentPanel is not (MenuPanel.Main or MenuPanel.WorldGenerating or MenuPanel.WorldLoading);
        _submenuDimmer.Visible = open;
        _submenuDimmer.Color = open
            ? new Color(0f, 0f, 0f, SubmenuDimmerAlpha)
            : new Color(0f, 0f, 0f, 0f);
    }

    public void NavigateTo(MenuPanel panel)
    {
        if (_history.Count == 0)
            return;

        var current = _history[^1];

        // Hide current
        if (current == MenuPanel.Main)
        {
            MainButtons.Hide();
        }
        else
        {
            if (_panels.TryGetValue(current, out var curNode) && curNode != null)
                curNode.Hide();
        }

        // Show target
        _history.Add(panel);
        if (_panels.TryGetValue(panel, out var targetNode) && targetNode != null)
            targetNode.Show();
        UpdateSubmenuDimmer();
    }

    public void GoBack()
    {
        if (_history.Count <= 1)
            return;

        var current = _history[^1];
        _history.RemoveAt(_history.Count - 1);

        if (_panels.TryGetValue(current, out var currentPanel) && currentPanel != null)
            currentPanel.Hide();

        var previous = _history[^1];
        if (previous == MenuPanel.Main)
        {
            MainButtons.Show();
        }
        else
        {
            if (_panels.TryGetValue(previous, out var prevPanel) && prevPanel != null)
                prevPanel.Show();
        }
        UpdateSubmenuDimmer();
    }

    public void RegisterPanel(MenuPanel panel, Control node)
    {
        _panels[panel] = node;
    }

    public void ResetToMain()
    {
        foreach (var node in _panels.Values)
        {
            if (node != null && node.Visible)
                node.Hide();
        }
        _history.Clear();
        _history.Add(MenuPanel.Main);
        MainButtons.Show();
        UpdateSubmenuDimmer();
    }
}
