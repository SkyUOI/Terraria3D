using Godot;
using Terraria3D.achievements;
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

        var mp = new net.MultiplayerManager { Name = "MultiplayerManager" };
        AddChild(mp);

        var title = new Label { Text = "多人联机 (ENet)", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 24, TerrariaUiKit.HoverGold, outline: 3);
        vbox.AddChild(title);

        var statusLbl = new Label { Name = "MpStatusLabel", Text = "状态: 未连接", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(statusLbl, 16, Colors.White, outline: 2);
        vbox.AddChild(statusLbl);

        var addrRow = new HBoxContainer();
        addrRow.AddThemeConstantOverride("separation", 8);
        var ipEdit = new LineEdit { Name = "MpAddressInput", Text = "127.0.0.1", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(180, 34) };
        var portEdit = new LineEdit { Name = "MpPortInput", Text = "7777", CustomMinimumSize = new Vector2(84, 34) };
        TerrariaUiKit.StyleLineEdit(ipEdit, 16);
        TerrariaUiKit.StyleLineEdit(portEdit, 16);
        addrRow.AddChild(ipEdit);
        addrRow.AddChild(portEdit);
        vbox.AddChild(addrRow);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 10);
        var hostBtn = TerrariaUiKit.CreateOptionButton("HostServerBtn", "创建服务器", null);
        hostBtn.Pressed += () =>
        {
            int port = int.TryParse(portEdit.Text, out int p) ? p : net.MultiplayerManager.DefaultPort;
            mp.HostServer(port);
            statusLbl.Text = $"状态: {mp.StatusText}";
        };
        var joinBtn = TerrariaUiKit.CreateOptionButton("JoinServerBtn", "加入服务器", null);
        joinBtn.Pressed += () =>
        {
            int port = int.TryParse(portEdit.Text, out int p) ? p : net.MultiplayerManager.DefaultPort;
            mp.JoinServer(ipEdit.Text.StripEdges(), port);
            statusLbl.Text = $"状态: {mp.StatusText}";
        };
        var stopBtn = TerrariaUiKit.CreateOptionButton("StopMpBtn", "断开连接", null);
        stopBtn.Pressed += () =>
        {
            mp.Disconnect();
            statusLbl.Text = $"状态: {mp.StatusText}";
        };
        btnRow.AddChild(hostBtn);
        btnRow.AddChild(joinBtn);
        btnRow.AddChild(stopBtn);
        vbox.AddChild(btnRow);

        if (BackButton != null)
            vbox.MoveChild(BackButton, vbox.GetChildCount());
    }

    private void BuildCreditsPanel()
    {
        var vbox = GetNodeOrNull<VBoxContainer>("PanelContainer/Panel/VBoxContainer");
        if (vbox == null) return;
        vbox.GetNodeOrNull<Label>("MessageLabel")?.QueueFree();

        var text = new Label
        {
            Text = "Terraria 3D\n\n基于 Godot 4.8 (.NET) + Voxel Tools + Blender 构建\n向 Re-Logic 经典原作《泰拉瑞亚》致敬\n\n支持：体素世界、流体、电路、召唤/魔法/远程/近战、\nBoss 进阶（克苏鲁之眼→世界吞噬怪→骷髅王→血肉墙→月球领主）、\n旅途模式、联机框架与 Mod 扩展系统。",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(text, 16, Colors.White, outline: 2);
        vbox.AddChild(text);

        if (BackButton != null)
            vbox.MoveChild(BackButton, vbox.GetChildCount());
    }

    private void BuildAchievementList()
    {
        // Find the VBoxContainer from the existing scene structure
        var panelContainer = GetNodeOrNull<PanelContainer>("PanelContainer");
        var panel = panelContainer?.GetNodeOrNull<Panel>("Panel");
        var vbox = panel?.GetNodeOrNull<VBoxContainer>("VBoxContainer");
        if (vbox == null) return;

        // Remove "Coming soon..." message
        var message = vbox.GetNodeOrNull<Label>("MessageLabel");
        message?.QueueFree();

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);

        var grouped = AchievementManager.GetAllGrouped();

        var summary = new Label
        {
            Text = $"Unlocked: {AchievementManager.UnlockedCount} / {AchievementManager.TotalCount}",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        list.AddChild(summary);
        list.AddChild(new HSeparator());

        foreach (var (category, items) in grouped)
        {
            var header = new Label
            {
                Text = $"-- {AchievementRegistry.CategoryName(category)} --",
            };
            header.AddThemeColorOverride("font_color", new Color(1f, 0.8f, 0.3f));
            list.AddChild(header);

            foreach (var (id, data, unlocked) in items)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);

                var icon = new Label { Text = unlocked ? "✓" : "○" };
                icon.AddThemeColorOverride("font_color", unlocked
                    ? new Color(0.3f, 1f, 0.3f)
                    : new Color(0.5f, 0.5f, 0.5f));
                row.AddChild(icon);

                var name = new Label
                {
                    Text = data.Name,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                if (!unlocked)
                    name.AddThemeColorOverride("font_color", new Color(0.5f, 0.5f, 0.5f));
                row.AddChild(name);

                var desc = new Label { Text = unlocked ? data.Description : "???" };
                if (!unlocked)
                    desc.AddThemeColorOverride("font_color", new Color(0.4f, 0.4f, 0.4f));
                row.AddChild(desc);

                list.AddChild(row);
            }
            list.AddChild(new HSeparator());
        }

        vbox.AddChild(scroll);
        // Move BackButton to the end
        if (BackButton != null)
            vbox.MoveChild(BackButton, vbox.GetChildCount());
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
            Text = "Mods",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 24);
        vbox.AddChild(title);

        // ── Button row ──────────────────────────────────────────────
        var buttonRow = new HBoxContainer();
        buttonRow.AddThemeConstantOverride("separation", 8);
        buttonRow.Alignment = BoxContainer.AlignmentMode.Center;

        var reloadBtn = new Button { Text = "Reload Mods" };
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
                Text = "No mods found.\n\nPlace mod folders in the Mods/ directory\nnext to the game executable.",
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

        content.AddChild(new Label { Text = $"Name: {manifest.Name}" });
        content.AddChild(new Label { Text = $"Display Name: {manifest.DisplayName}" });
        content.AddChild(new Label { Text = $"Version: {manifest.DisplayVersion ?? manifest.Version}" });
        content.AddChild(new Label { Text = $"Author: {manifest.Author}" });
        content.AddChild(new Label { Text = $"Description: {manifest.Description}" });

        if (!string.IsNullOrEmpty(manifest.Homepage))
            content.AddChild(new Label { Text = $"Homepage: {manifest.Homepage}" });

        content.AddChild(new HSeparator());

        // Dependencies
        if (manifest.Dependencies is { Length: > 0 })
        {
            content.AddChild(new Label { Text = "Dependencies:" });
            foreach (var dep in manifest.Dependencies)
            {
                content.AddChild(new Label
                {
                    Text = $"  • {dep.Name} {dep.Version ?? ""}",
                });
            }
        }
        else
        {
            content.AddChild(new Label { Text = "Dependencies: None" });
        }

        // Conflicts
        if (manifest.Conflicts is { Length: > 0 })
        {
            content.AddChild(new Label { Text = "Conflicts with:" });
            foreach (var conflict in manifest.Conflicts)
            {
                content.AddChild(new Label
                {
                    Text = $"  • {conflict.Name}",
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
