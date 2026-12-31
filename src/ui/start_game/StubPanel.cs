using System.Linq;
using Godot;
using Terraria3D.modding;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Reusable stub panel for placeholder screens (Multiplayer, Achievements, Workshop, Credits).
/// </summary>
public partial class StubPanel : Control
{
    [Export]
    public UIManager UIManager { get; set; }
    [Export]
    public Button BackButton { get; set; }

    public override void _Ready()
    {
        Hide();

        // Register with UIManager based on own node name
        switch (Name)
        {
            case "MultiplayerPanel":
                UIManager.RegisterPanel(UIManager.MenuPanel.Multiplayer, this);
                break;
            case "AchievementsPanel":
                UIManager.RegisterPanel(UIManager.MenuPanel.Achievements, this);
                break;
            case "WorkshopPanel":
                UIManager.RegisterPanel(UIManager.MenuPanel.Workshop, this);
                break;
            case "CreditsPanel":
                UIManager.RegisterPanel(UIManager.MenuPanel.Credits, this);
                break;
        }

        if (BackButton != null)
        {
            BackButton.Text = Tr("Legacy.LegacyMenu.5");
            BackButton.Pressed += OnBackPressed;
            BackButton.MouseEntered += () => OnBackHover(BackButton, true);
            BackButton.MouseExited += () => OnBackHover(BackButton, false);
        }

        // Populate achievement list for the AchievementsPanel
        if (Name == "AchievementsPanel")
            BuildAchievementList();

        // Populate mod list for the WorkshopPanel (repurposed for mod management)
        if (Name == "WorkshopPanel")
            BuildModList();

        if (Name == "MultiplayerPanel")
            BuildMultiplayerPanel();

        if (Name == "CreditsPanel")
            BuildCreditsPanel();
    }

    public UIMultiplayerLobby? Lobby { get; private set; }

    private void BuildMultiplayerPanel()
    {
        // Keep the legacy scene container hidden (scene file is not hand-edited) and host
        // the full 1.4.6.2-style lobby built in code.
        var legacy = GetNodeOrNull<Control>("PanelContainer");
        if (legacy != null)
            legacy.Visible = false;
        if (BackButton != null)
            BackButton.Visible = false;
        Lobby = new UIMultiplayerLobby
        {
            Name = "UIMultiplayerLobby",
            UiManager = UIManager,
            Panel = this,
        };
        AddChild(Lobby);
    }

    // Read-only diagnostics for the multiplayer UI integration test.
    public bool PendingHostActive => Terraria3D.net.MultiplayerManager.PendingHost;
    public bool PendingSessionActive => Terraria3D.net.MultiplayerManager.HasPending;
    public string PendingJoinAddressValue => Terraria3D.net.MultiplayerManager.PendingJoinAddress;
    public int PendingJoinPortValue => Terraria3D.net.MultiplayerManager.PendingJoinPort;
    public int PendingTeamValue => Terraria3D.net.MultiplayerManager.PendingTeam;
    public void ClearPendingMultiplayer() => Terraria3D.net.MultiplayerManager.ClearPending();
    public void RefreshLobbyForTest() => Lobby?.RefreshAll();
    public bool MenuFlowIsPlayerSelectForLobby => Terraria3D.net.MultiplayerManager.MenuFlow == Terraria3D.net.MultiplayerManager.MenuFlowMode.PlayerSelectForLobby;
    public bool MenuFlowIsInLobby => Terraria3D.net.MultiplayerManager.MenuFlow == Terraria3D.net.MultiplayerManager.MenuFlowMode.InLobby;
    public void SetServerStorePathForTest(string path)
    {
        Terraria3D.net.MultiplayerServerStore.PathOverrideForTest = path;
        Terraria3D.net.MultiplayerServerStore.Reload();
    }
    public int SavedServerCount => Terraria3D.net.MultiplayerServerStore.List().Count;
    public void AddSavedServerForTest(string address, int port, string name, string password, bool favorite, bool hidden)
    {
        Terraria3D.net.MultiplayerServerStore.AddOrUpdate(address, port, name, password, favorite, hidden);
        Lobby?.RefreshAll();
    }
    public void ClearSavedServersForTest()
    {
        foreach (var entry in Terraria3D.net.MultiplayerServerStore.List().ToList())
            Terraria3D.net.MultiplayerServerStore.Delete(entry.Id);
        Lobby?.RefreshAll();
    }
    public bool SavedServerAt(int index, string address, int port, bool favorite, bool hidden)
    {
        var list = Terraria3D.net.MultiplayerServerStore.List();
        if (index < 0 || index >= list.Count) return false;
        var e = list[index];
        return e.Address == address && e.Port == port && e.Favorite == favorite && e.Hidden == hidden;
    }
    public bool SavedServerHiddenAt(int index)
    {
        var list = Terraria3D.net.MultiplayerServerStore.List();
        return index >= 0 && index < list.Count && list[index].Hidden;
    }
    public void DeleteSavedServerAt(int index)
    {
        var list = Terraria3D.net.MultiplayerServerStore.List();
        if (index >= 0 && index < list.Count)
            Terraria3D.net.MultiplayerServerStore.Delete(list[index].Id);
    }

    private void BuildCreditsPanel()
    {
        // Keep the exported BackButton alive in the hidden legacy container so
        // existing scene wiring and UIManager back flow stay valid; the new view
        // owns the scrolling vanilla-styled credits screen and its own Back button.
        var legacy = GetNodeOrNull<Control>("PanelContainer");
        if (legacy != null)
            legacy.Visible = false;

        var view = new CreditsView
        {
            Name = "CreditsView",
            BackRequested = OnBackPressed,
        };
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(view);
    }

    private void BuildAchievementList()
    {
        // Replace the old placeholder card with the vanilla UIAchievementsMenu layout.
        // Keep the exported BackButton node alive in the hidden legacy container so
        // existing scene wiring and tests stay valid; the new view owns its own
        // vanilla-styled back button.
        var legacy = GetNodeOrNull<Control>("PanelContainer");
        if (legacy != null)
            legacy.Visible = false;

        var view = new AchievementsPanelView
        {
            Name = "AchievementsView",
            BackRequested = OnBackPressed,
        };
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(view);
    }

    public void OnBackPressed()
    {
        if (Name == "MultiplayerPanel" &&
            Terraria3D.net.MultiplayerManager.MenuFlow == Terraria3D.net.MultiplayerManager.MenuFlowMode.InLobby)
        {
            Terraria3D.net.MultiplayerManager.ClearPending();
            Terraria3D.net.MultiplayerManager.SetMenuFlow(Terraria3D.net.MultiplayerManager.MenuFlowMode.PlayerSelectForLobby);
            if (UIManager.PlayerChoosePanel is PlayerChoose playerChoose)
                playerChoose.LoadAndShow();
        }
        UIManager.GoBack();
    }

    private void BuildModList()
    {
        var panelContainer = GetNodeOrNull<PanelContainer>("PanelContainer");
        var panel = panelContainer?.GetNodeOrNull<Panel>("Panel");
        var vbox = panel?.GetNodeOrNull<VBoxContainer>("VBoxContainer");
        if (vbox == null) return;

        // Remove any placeholder message
        var message = vbox.GetNodeOrNull<Label>("MessageLabel");
        message?.QueueFree();

        // ── Title ───────────────────────────────────────────────────
        var title = new Label
        {
            Text = Tr("Main.Terraria3D.Mods.Title"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 24);
        vbox.AddChild(title);

        // ── Button row ──────────────────────────────────────────────
        var buttonRow = new HBoxContainer();
        buttonRow.AddThemeConstantOverride("separation", 8);
        buttonRow.Alignment = BoxContainer.AlignmentMode.Center;

        var reloadBtn = new Button { Text = Tr("Main.Terraria3D.Mods.Reload") };
        reloadBtn.Pressed += () =>
        {
            GD.Print("[ModMenu] Reloading mods...");
            ModLoader.UnloadAll();
            ModLoader.Initialize();
            // Rebuild: remove list, keep title/buttons, then rebuild
            RebuildModListContent(vbox, buttonRow);
        };
        buttonRow.AddChild(reloadBtn);

        vbox.AddChild(buttonRow);
        vbox.AddChild(new HSeparator());

        // ── Mod list ────────────────────────────────────────────────
        RebuildModListContent(vbox, buttonRow);

        // Move BackButton to the end
        if (BackButton != null)
            vbox.MoveChild(BackButton, vbox.GetChildCount());
    }

    private void RebuildModListContent(VBoxContainer vbox, HBoxContainer buttonRow)
    {
        // Remove old scroll list (not the title, button row, separator, or BackButton)
        for (int i = vbox.GetChildCount() - 1; i >= 0; i--)
        {
            var child = vbox.GetChild(i);
            if (child != vbox.GetChild(0)       // title
                && child != buttonRow             // button row
                && child != vbox.GetChild(2)      // separator
                && child != BackButton)
            {
                child.QueueFree();
            }
        }

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);

        var modDirs = ModLoader.DiscoverModDirectories();
        if (modDirs.Count == 0)
        {
            var noMods = new Label
            {
                Text = Tr("Main.Terraria3D.Mods.NoMods"),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            noMods.AddThemeColorOverride("font_color", new Color(0.6f, 0.6f, 0.6f));
            list.AddChild(noMods);
        }
        else
        {
            foreach (var dir in modDirs)
            {
                var manifest = ModLoader.ReadManifest(dir);
                if (manifest == null) continue;

                var row = CreateModListRow(manifest, dir);
                list.AddChild(row);
            }
        }

        vbox.AddChild(scroll);
    }

    private HBoxContainer CreateModListRow(ModManifest manifest, string modDir)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);

        // Enable checkbox
        var checkbox = new CheckBox();
        checkbox.ButtonPressed = true; // default enabled
        row.AddChild(checkbox);

        // Mod name
        var nameLabel = new Label
        {
            Text = manifest.DisplayName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        row.AddChild(nameLabel);

        // Version
        var versionLabel = new Label
        {
            Text = manifest.DisplayVersion ?? manifest.Version,
        };
        versionLabel.AddThemeColorOverride("font_color", new Color(0.6f, 0.6f, 0.6f));
        row.AddChild(versionLabel);

        // Author
        var authorLabel = new Label
        {
            Text = manifest.Author,
        };
        authorLabel.AddThemeColorOverride("font_color", new Color(0.5f, 0.5f, 0.5f));
        row.AddChild(authorLabel);

        // Info button
        var infoBtn = new Button { Text = "?" };
        infoBtn.Pressed += () => ShowModInfoDialog(manifest, modDir);
        row.AddChild(infoBtn);

        return row;
    }

    private void ShowModInfoDialog(ModManifest manifest, string modDir)
    {
        var dialog = new AcceptDialog
        {
            Title = manifest.DisplayName,
            Size = new Vector2I(500, 400),
        };

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 6);

        content.AddChild(new Label { Text = string.Format(Tr("Main.Terraria3D.Mods.Name"), manifest.Name) });
        content.AddChild(new Label { Text = string.Format(Tr("Main.Terraria3D.Mods.DisplayName"), manifest.DisplayName) });
        content.AddChild(new Label { Text = string.Format(Tr("Main.Terraria3D.Mods.Version"), manifest.DisplayVersion ?? manifest.Version) });
        content.AddChild(new Label { Text = string.Format(Tr("Main.Terraria3D.Mods.Author"), manifest.Author) });
        content.AddChild(new Label { Text = string.Format(Tr("Main.Terraria3D.Mods.Description"), manifest.Description) });

        if (!string.IsNullOrEmpty(manifest.Homepage))
            content.AddChild(new Label { Text = string.Format(Tr("Main.Terraria3D.Mods.Homepage"), manifest.Homepage) });

        content.AddChild(new HSeparator());

        // Dependencies
        if (manifest.Dependencies is { Length: > 0 })
        {
            content.AddChild(new Label { Text = Tr("Main.Terraria3D.Mods.Dependencies") });
            foreach (var dep in manifest.Dependencies)
            {
                content.AddChild(new Label
                {
                    Text = string.Format(Tr("Main.Terraria3D.Mods.Bullet"), $"{dep.Name} {dep.Version ?? ""}"),
                });
            }
        }
        else
        {
            content.AddChild(new Label { Text = Tr("Main.Terraria3D.Mods.DependenciesNone") });
        }

        // Conflicts
        if (manifest.Conflicts is { Length: > 0 })
        {
            content.AddChild(new Label { Text = Tr("Main.Terraria3D.Mods.Conflicts") });
            foreach (var conflict in manifest.Conflicts)
            {
                content.AddChild(new Label
                {
                    Text = string.Format(Tr("Main.Terraria3D.Mods.Bullet"), conflict.Name),
                });
            }
        }

        dialog.AddChild(content);
        AddChild(dialog);
        dialog.PopupCentered();
    }

    private void OnBackHover(Button btn, bool entered)
    {
        if (entered)
        {
            var tween = CreateTween();
            tween.TweenProperty(btn, "scale", btn.Scale * 1.15f, 0.12);
        }
        else
        {
            var tween = CreateTween();
            tween.TweenProperty(btn, "scale", Vector2.One, 0.12);
        }
    }
}
