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

    private void BuildMultiplayerPanel()
    {
        var vbox = GetNodeOrNull<VBoxContainer>("PanelContainer/Panel/VBoxContainer");
        if (vbox == null) return;
        vbox.GetNodeOrNull<Label>("MessageLabel")?.QueueFree();

        var title = vbox.GetNodeOrNull<Label>("TitleLabel");
        if (title != null)
        {
            title.Text = Tr("Main.Terraria3D.MP.Title");
            title.HorizontalAlignment = HorizontalAlignment.Center;
            TerrariaUiKit.StyleLabel(title, 26, TerrariaUiKit.HoverGold, outline: 3);
        }
        else
        {
            title = new Label { Text = Tr("Main.Terraria3D.MP.Title"), HorizontalAlignment = HorizontalAlignment.Center };
            TerrariaUiKit.StyleLabel(title, 26, TerrariaUiKit.HoverGold, outline: 3);
            vbox.AddChild(title);
        }
        vbox.AddThemeConstantOverride("separation", 10);

        string initialStatus = Terraria3D.net.MultiplayerManager.PendingHost
            ? Tr("Main.Terraria3D.MP.PendingHost")
            : !string.IsNullOrEmpty(Terraria3D.net.MultiplayerManager.PendingJoinAddress)
                ? string.Format(Tr("Main.Terraria3D.MP.PendingJoin"), Terraria3D.net.MultiplayerManager.PendingJoinAddress, Terraria3D.net.MultiplayerManager.PendingJoinPort)
                : Tr("Main.Terraria3D.MP.NoMode");
        var statusLbl = new Label { Name = "MpStatusLabel", Text = initialStatus, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        TerrariaUiKit.StyleLabel(statusLbl, 16, Colors.White, outline: 2);
        vbox.AddChild(statusLbl);

        var addrRow = new HBoxContainer();
        addrRow.AddThemeConstantOverride("separation", 8);
        var ipEdit = new LineEdit { Name = "MpAddressInput", Text = "127.0.0.1", PlaceholderText = Tr("Main.Terraria3D.MP.IPPlaceholder"), SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(180, 34) };
        var portEdit = new LineEdit { Name = "MpPortInput", Text = Terraria3D.net.MultiplayerManager.DefaultPort.ToString(), PlaceholderText = Tr("Main.Terraria3D.MP.PortPlaceholder"), CustomMinimumSize = new Vector2(84, 34) };
        TerrariaUiKit.StyleLineEdit(ipEdit, 16);
        TerrariaUiKit.StyleLineEdit(portEdit, 16);
        addrRow.AddChild(ipEdit);
        addrRow.AddChild(portEdit);
        vbox.AddChild(addrRow);

        // Vanilla team selector icons (Main.DrawPVPIcons uses Images/UI/PVP_1 for the
        // six 18px team choices and PVP_2 as the 20px hover border) adapted into the
        // multiplayer panel so TeamHairDye / team state can be chosen before hosting.
        string[] teamNames = ["None", "Red", "Green", "Blue", "Yellow", "Pink"];
        var teamRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        teamRow.AddThemeConstantOverride("separation", 6);
        var teamLabel = new Label { Name = "MpTeamLabel", VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(teamLabel, 14, Colors.White, outline: 2);
        teamRow.AddChild(teamLabel);
        var iconsRow = new HBoxContainer();
        iconsRow.AddThemeConstantOverride("separation", 2);
        teamRow.AddChild(iconsRow);
        var teamButtons = new TextureButton[6];
        void RefreshTeamUi()
        {
            string selectedName = teamNames[Terraria3D.net.MultiplayerManager.PendingTeam];
            teamLabel.Text = Tr("Main.UI.TeamIcon" + selectedName + "_Active");
            for (int i = 0; i < teamButtons.Length; i++)
            {
                if (teamButtons[i] == null) continue;
                bool selected = i == Terraria3D.net.MultiplayerManager.PendingTeam;
                teamButtons[i].SelfModulate = selected
                    ? Colors.White
                    : new Color(0.62f, 0.62f, 0.62f, 0.82f);
                teamButtons[i].TooltipText = Tr("Main.UI.TeamIcon" + teamNames[i] + (selected ? "_Active" : "_Inactive"));
            }
        }
        var pvpTexture = LocalAssets.Image("UI/PVP_1");
        for (int i = 0; i < 6; i++)
        {
            int team = i;
            var frame = new AtlasTexture
            {
                Atlas = pvpTexture,
                Region = new Rect2(i * 18, 0, 16, 18),
                FilterClip = true,
            };
            var icon = new TextureButton
            {
                Name = $"TeamBtn{i}",
                TextureNormal = frame,
                IgnoreTextureSize = true,
                StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(18, 18),
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                TooltipText = Tr("Main.UI.TeamIcon" + teamNames[i] + "_Inactive"),
            };
            var hover = new TextureRect
            {
                Name = "Hover",
                Texture = LocalAssets.Image("UI/PVP_2"),
                Position = new Vector2(-1, -1),
                Size = new Vector2(20, 20),
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            icon.AddChild(hover);
            icon.MouseEntered += () => hover.Visible = true;
            icon.MouseExited += () => hover.Visible = false;
            icon.Pressed += () =>
            {
                Terraria3D.net.MultiplayerManager.SetPendingTeam(team);
                RefreshTeamUi();
            };
            teamButtons[i] = icon;
            iconsRow.AddChild(icon);
        }
        RefreshTeamUi();
        vbox.AddChild(teamRow);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 10);
        var hostBtn = TerrariaUiKit.CreateOptionButton("HostServerBtn", Tr("Main.Terraria3D.MP.HostButton"), null);
        hostBtn.Pressed += () =>
        {
            int port = int.TryParse(portEdit.Text, out int p) && p > 0 && p < 65536 ? p : Terraria3D.net.MultiplayerManager.DefaultPort;
            Terraria3D.net.MultiplayerManager.SetPendingHost(port);
            StartMultiplayerFlow();
        };
        var joinBtn = TerrariaUiKit.CreateOptionButton("JoinServerBtn", Tr("Main.Terraria3D.MP.JoinButton"), null);
        joinBtn.Pressed += () =>
        {
            int port = int.TryParse(portEdit.Text, out int p) && p > 0 && p < 65536 ? p : Terraria3D.net.MultiplayerManager.DefaultPort;
            string address = ipEdit.Text.StripEdges();
            if (string.IsNullOrEmpty(address)) address = "127.0.0.1";
            Terraria3D.net.MultiplayerManager.SetPendingJoin(address, port);
            StartMultiplayerFlow();
        };
        var stopBtn = TerrariaUiKit.CreateOptionButton("StopMpBtn", Tr("Main.UI.Cancel"), null);
        stopBtn.Pressed += () =>
        {
            Terraria3D.net.MultiplayerManager.ClearPending();
            RefreshTeamUi();
            statusLbl.Text = Tr("Main.Terraria3D.MP.Cancelled");
        };
        btnRow.AddChild(hostBtn);
        btnRow.AddChild(joinBtn);
        btnRow.AddChild(stopBtn);
        vbox.AddChild(btnRow);

        var hint = new Label
        {
            Text = Tr("Main.Terraria3D.MP.Hint"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(hint, 14, new Color(0.78f, 0.84f, 1f), outline: 2);
        vbox.AddChild(hint);

        if (BackButton != null)
            vbox.MoveChild(BackButton, vbox.GetChildCount());
    }

    // Read-only diagnostics for the multiplayer UI integration test.
    public bool PendingHostActive => Terraria3D.net.MultiplayerManager.PendingHost;
    public bool PendingSessionActive => Terraria3D.net.MultiplayerManager.HasPending;
    public string PendingJoinAddressValue => Terraria3D.net.MultiplayerManager.PendingJoinAddress;
    public int PendingJoinPortValue => Terraria3D.net.MultiplayerManager.PendingJoinPort;
    public int PendingTeamValue => Terraria3D.net.MultiplayerManager.PendingTeam;
    public void ClearPendingMultiplayer() => Terraria3D.net.MultiplayerManager.ClearPending();

    private void StartMultiplayerFlow()
    {
        if (UIManager == null) return;
        if (UIManager.PlayerChoosePanel is PlayerChoose playerChoose)
        {
            UIManager.ResetToMain();
            playerChoose.LoadAndShow();
            UIManager.NavigateTo(UIManager.MenuPanel.PlayerChoose);
        }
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

    private void OnBackPressed()
    {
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
