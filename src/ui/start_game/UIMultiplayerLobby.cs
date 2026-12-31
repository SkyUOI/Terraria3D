using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.net;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Terraria 1.4.6.2 style multiplayer lobby with Join and Host tabs, recent/favorite
/// servers, privacy masking, LAN discovery, direct-connect dialog and host options dialog.
/// Built purely in code so the legacy .tscn scene file never needs manual edits.
/// </summary>
public partial class UIMultiplayerLobby : Control
{
    public UIManager? UiManager { get; set; }
    public StubPanel? Panel { get; set; }

    private Control _frame = null!;
    private Label _titleLabel = null!;
    private Button _joinTabBtn = null!;
    private Button _hostTabBtn = null!;
    private Control _joinTab = null!;
    private Control _hostTab = null!;
    private VBoxContainer _serverList = null!;
    private VBoxContainer _worldList = null!;
    private Label _statusLabel = null!;
    private Label _joinEmptyLabel = null!;
    private Label _hostEmptyLabel = null!;
    private Label _teamLabel = null!;
    private readonly TextureButton[] _teamButtons = new TextureButton[6];
    private readonly List<TextureRect> _teamHovers = [];
    private Control _dialogLayer = null!;
    private Control _connectDialog = null!;
    private Control _hostDialog = null!;
    private LineEdit _addressEdit = null!;
    private LineEdit _portEdit = null!;
    private LineEdit _passwordEdit = null!;
    private LineEdit _serverNameEdit = null!;
    private LineEdit _hostPortEdit = null!;
    private LineEdit _hostMaxEdit = null!;
    private LineEdit _hostPasswordEdit = null!;
    private LineEdit _hostMotdEdit = null!;
    private Label _hostWorldLabel = null!;
    private Label _connectError = null!;
    private Label _hostError = null!;
    private CheckBox _favoriteCheck = null!;
    private CheckBox _hiddenCheck = null!;
    private CheckBox _hostSecureCheck = null!;
    private CheckBox _hostShutdownCheck = null!;
    private CheckBox _hostNoUpnpCheck = null!;
    private bool _editingSavedEntry;
    private MultiplayerServerEntry? _dialogEntry;
    private string _hostWorldName = string.Empty;
    private float _pollTimer;
    private bool _listenerStarted;
    private bool _showJoinTab = true;

    private static readonly string[] TeamNames = ["None", "Red", "Green", "Blue", "Yellow", "Pink"];

    public bool JoinTabActive => _showJoinTab;
    public bool HostTabActive => !_showJoinTab;
    public bool ConnectDialogOpen => _connectDialog?.Visible == true;
    public bool HostDialogOpen => _hostDialog?.Visible == true;
    public Control? ConnectOptionsPanel => _connectDialog;
    public Control? HostOptionsPanel => _hostDialog;
    public int RenderedServerCount { get; private set; }
    public int RenderedWorldCount { get; private set; }

    public override void _Ready()
    {
        Name = "UIMultiplayerLobby";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        BuildUi();
        VisibilityChanged += OnVisibilityChanged;
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) return;
        RefreshAll();
        EnsureLanListener();
    }

    private void EnsureLanListener()
    {
        if (_listenerStarted) return;
        _listenerStarted = true;
        LanDiscovery.EnsureListener();
    }

    private void BuildUi()
    {
        var backdrop = new ColorRect { Color = new Color(0f, 0f, 0f, 0.35f), MouseFilter = MouseFilterEnum.Ignore };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        _frame = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 14, name: "LobbyFrame");
        _frame.AnchorLeft = 0.5f;
        _frame.AnchorRight = 0.5f;
        _frame.AnchorTop = 0f;
        _frame.AnchorBottom = 1f;
        _frame.OffsetLeft = -390f;
        _frame.OffsetRight = 390f;
        _frame.OffsetTop = 110f;
        _frame.OffsetBottom = -36f;
        AddChild(_frame);
        var content = _frame.GetNode<MarginContainer>("Content");

        var root = new VBoxContainer { Name = "LobbyRoot", SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        content.AddChild(root);

        _titleLabel = new Label
        {
            Name = "LobbyTitle",
            Text = TranslationServer.Translate("Main.Terraria3D.Lobby.Title").ToString(),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(_titleLabel, 26, TerrariaUiKit.HoverGold, outline: 3);
        root.AddChild(_titleLabel);

        var tabs = new HBoxContainer { Name = "LobbyTabs", Alignment = BoxContainer.AlignmentMode.Center };
        tabs.AddThemeConstantOverride("separation", 8);
        root.AddChild(tabs);
        _joinTabBtn = MakeButton("JoinTabBtn", Tr("Main.Terraria3D.Lobby.JoinTab"), () => SwitchTab(true));
        _joinTabBtn.CustomMinimumSize = new Vector2(180, 40);
        _hostTabBtn = MakeButton("HostTabBtn", Tr("Main.Terraria3D.Lobby.HostTab"), () => SwitchTab(false));
        _hostTabBtn.CustomMinimumSize = new Vector2(180, 40);
        tabs.AddChild(_joinTabBtn);
        tabs.AddChild(_hostTabBtn);

        _statusLabel = new Label
        {
            Name = "LobbyStatusLabel",
            Text = Tr("Main.Terraria3D.Lobby.Hint"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(_statusLabel, 14, new Color(0.8f, 0.87f, 1f), outline: 2);
        root.AddChild(_statusLabel);

        var contentHost = new Control { Name = "LobbyTabHost", SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(contentHost);

        BuildJoinTab(contentHost);
        BuildHostTab(contentHost);
        BuildFooter(root);
        BuildDialogs();

        SwitchTab(true);
    }

    private void BuildJoinTab(Control parent)
    {
        _joinTab = new VBoxContainer { Name = "JoinTab", SizeFlagsVertical = SizeFlags.ExpandFill };
        _joinTab.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ((VBoxContainer)_joinTab).AddThemeConstantOverride("separation", 8);
        parent.AddChild(_joinTab);

        var toolbar = new HBoxContainer { Name = "JoinToolbar" };
        toolbar.AddThemeConstantOverride("separation", 8);
        _joinTab.AddChild(toolbar);

        var directBtn = MakeButton("DirectConnectBtn", Tr("Main.Terraria3D.Lobby.DirectConnect"), () => OpenConnectDialog());
        directBtn.CustomMinimumSize = new Vector2(170, 38);
        toolbar.AddChild(directBtn);

        var refreshBtn = MakeButton("RefreshLanBtn", Tr("Main.Terraria3D.Lobby.RefreshLan"), () =>
        {
            LanDiscovery.Reset();
            _listenerStarted = false;
            EnsureLanListener();
            RefreshServerList();
        });
        refreshBtn.CustomMinimumSize = new Vector2(170, 38);
        toolbar.AddChild(refreshBtn);

        var hint = new Label
        {
            Text = Tr("Main.Terraria3D.Lobby.JoinHint"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(hint, 13, new Color(0.75f, 0.82f, 1f), outline: 2);
        toolbar.AddChild(hint);

        var scroll = new ScrollContainer
        {
            Name = "ServerListScroll",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _joinTab.AddChild(scroll);
        _serverList = new VBoxContainer { Name = "ServerList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _serverList.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(_serverList);

        _joinEmptyLabel = new Label
        {
            Name = "JoinEmptyLabel",
            Text = Tr("Main.Terraria3D.Lobby.NoServers"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(_joinEmptyLabel, 16, new Color(0.85f, 0.9f, 1f), outline: 2);
        _joinTab.AddChild(_joinEmptyLabel);
    }

    private void BuildHostTab(Control parent)
    {
        _hostTab = new VBoxContainer { Name = "HostTab", SizeFlagsVertical = SizeFlags.ExpandFill };
        _hostTab.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ((VBoxContainer)_hostTab).AddThemeConstantOverride("separation", 8);
        parent.AddChild(_hostTab);

        var toolbar = new HBoxContainer();
        toolbar.AddThemeConstantOverride("separation", 8);
        _hostTab.AddChild(toolbar);

        var chooseWorldBtn = MakeButton("ChooseWorldForHostBtn", Tr("Main.Terraria3D.Lobby.CreateOrSelectWorld"), () =>
        {
            UiManager?.Host?.OpenWorldChooseForHost();
        });
        chooseWorldBtn.CustomMinimumSize = new Vector2(220, 38);
        toolbar.AddChild(chooseWorldBtn);

        var refreshBtn = MakeButton("RefreshWorldsBtn", Tr("Main.Terraria3D.Lobby.RefreshWorlds"), RefreshWorldList);
        refreshBtn.CustomMinimumSize = new Vector2(140, 38);
        toolbar.AddChild(refreshBtn);

        var hint = new Label
        {
            Text = Tr("Main.Terraria3D.Lobby.HostHint"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(hint, 13, new Color(0.75f, 0.82f, 1f), outline: 2);
        toolbar.AddChild(hint);

        var scroll = new ScrollContainer
        {
            Name = "HostWorldListScroll",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _hostTab.AddChild(scroll);
        _worldList = new VBoxContainer { Name = "HostWorldList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _worldList.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(_worldList);

        _hostEmptyLabel = new Label
        {
            Name = "HostEmptyLabel",
            Text = Tr("Main.Terraria3D.Lobby.NoWorlds"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(_hostEmptyLabel, 16, new Color(0.85f, 0.9f, 1f), outline: 2);
        _hostTab.AddChild(_hostEmptyLabel);
    }

    private void BuildFooter(VBoxContainer root)
    {
        var footer = new HBoxContainer { Name = "LobbyFooter", Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 10);
        root.AddChild(footer);

        _teamLabel = new Label { Name = "MpTeamLabel", VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(_teamLabel, 14, Colors.White, outline: 2);
        footer.AddChild(_teamLabel);

        var iconsRow = new HBoxContainer { Name = "TeamIconsRow" };
        iconsRow.AddThemeConstantOverride("separation", 2);
        footer.AddChild(iconsRow);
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
            _teamHovers.Add(hover);
            icon.MouseEntered += () => hover.Visible = true;
            icon.MouseExited += () => hover.Visible = false;
            icon.Pressed += () =>
            {
                MultiplayerManager.SetPendingTeam(team);
                RefreshTeamUi();
            };
            _teamButtons[i] = icon;
            iconsRow.AddChild(icon);
        }

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        footer.AddChild(spacer);
        var back = MakeButton("LobbyBackButton", Tr("Main.UI.Back"), () => Panel?.OnBackPressed());
        back.CustomMinimumSize = new Vector2(150, 40);
        footer.AddChild(back);
        RefreshTeamUi();
    }

    private void BuildDialogs()
    {
        _dialogLayer = new Control { Name = "LobbyDialogLayer", MouseFilter = MouseFilterEnum.Ignore };
        _dialogLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_dialogLayer);

        _connectDialog = BuildDialogShell<UIMultiplayerConnectOptions>("UIMultiplayerConnectOptions", 560, 470, Tr("Main.Terraria3D.Lobby.ConnectTitle"), out var connectBody);
        _addressEdit = AddField(connectBody, "MpAddressInput", Tr("Main.Terraria3D.Lobby.AddressLabel"), "127.0.0.1");
        _portEdit = AddField(connectBody, "MpPortInput", Tr("Main.Terraria3D.Lobby.PortLabel"), MultiplayerManager.DefaultPort.ToString());
        _passwordEdit = AddField(connectBody, "MpPasswordInput", Tr("Main.Terraria3D.Lobby.PasswordLabel"), string.Empty);
        _passwordEdit.Secret = true;
        _serverNameEdit = AddField(connectBody, "MpServerNameInput", Tr("Main.Terraria3D.Lobby.NameLabel"), string.Empty);
        _serverNameEdit.PlaceholderText = Tr("Main.Terraria3D.Lobby.NamePlaceholder");
        var checks = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        checks.AddThemeConstantOverride("separation", 18);
        connectBody.AddChild(checks);
        _favoriteCheck = new CheckBox { Name = "MpFavoriteCheck", Text = Tr("Main.Terraria3D.Lobby.Favorite") };
        _hiddenCheck = new CheckBox { Name = "MpHiddenCheck", Text = Tr("Main.Terraria3D.Lobby.PrivacyHide") };
        checks.AddChild(_favoriteCheck);
        checks.AddChild(_hiddenCheck);
        _connectError = new Label { Name = "MpConnectError", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        TerrariaUiKit.StyleLabel(_connectError, 14, new Color("ff8a8a"), outline: 2);
        connectBody.AddChild(_connectError);
        var connectButtons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        connectButtons.AddThemeConstantOverride("separation", 8);
        connectBody.AddChild(connectButtons);
        var joinBtn = MakeButton("JoinServerBtn", Tr("Main.Terraria3D.Lobby.ConnectButton"), ConfirmConnect);
        joinBtn.CustomMinimumSize = new Vector2(180, 40);
        var saveBtn = MakeButton("SaveServerBtn", Tr("Main.Terraria3D.Lobby.SaveButton"), SaveConnectEntry);
        saveBtn.CustomMinimumSize = new Vector2(150, 40);
        var cancelBtn = MakeButton("ConnectCancelBtn", Tr("Main.UI.Cancel"), CloseDialogs);
        cancelBtn.CustomMinimumSize = new Vector2(150, 40);
        connectButtons.AddChild(joinBtn);
        connectButtons.AddChild(saveBtn);
        connectButtons.AddChild(cancelBtn);

        _hostDialog = BuildDialogShell<UIMultiplayerHostOptions>("UIMultiplayerHostOptions", 560, 500, Tr("Main.Terraria3D.Lobby.HostTitle"), out var hostBody);
        _hostWorldLabel = new Label { Name = "HostWorldNameLabel", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(_hostWorldLabel, 18, TerrariaUiKit.HoverGold, outline: 2);
        hostBody.AddChild(_hostWorldLabel);
        _hostPortEdit = AddField(hostBody, "HostPortInput", Tr("Main.Terraria3D.Lobby.PortLabel"), MultiplayerManager.DefaultPort.ToString());
        _hostMaxEdit = AddField(hostBody, "HostMaxPlayersInput", Tr("Main.Terraria3D.Lobby.MaxPlayersLabel"), "8");
        _hostPasswordEdit = AddField(hostBody, "HostPasswordInput", Tr("Main.Terraria3D.Lobby.PasswordLabel"), string.Empty);
        _hostPasswordEdit.Secret = true;
        _hostMotdEdit = AddField(hostBody, "HostMotdInput", Tr("Main.Terraria3D.Lobby.MotdLabel"), string.Empty);
        _hostMotdEdit.PlaceholderText = Tr("Main.Terraria3D.Lobby.MotdPlaceholder");
        var hostChecks = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        hostChecks.AddThemeConstantOverride("separation", 12);
        hostBody.AddChild(hostChecks);
        _hostSecureCheck = new CheckBox { Name = "HostSecureCheck", Text = Tr("Main.Terraria3D.Lobby.SecureChat") };
        _hostShutdownCheck = new CheckBox { Name = "HostAutoShutdownCheck", Text = Tr("Main.Terraria3D.Lobby.AutoShutdown") };
        _hostNoUpnpCheck = new CheckBox { Name = "HostNoUpnpCheck", Text = Tr("Main.Terraria3D.Lobby.NoUpnp") };
        hostChecks.AddChild(_hostSecureCheck);
        hostChecks.AddChild(_hostShutdownCheck);
        hostChecks.AddChild(_hostNoUpnpCheck);
        _hostError = new Label { Name = "HostErrorLabel", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        TerrariaUiKit.StyleLabel(_hostError, 14, new Color("ff8a8a"), outline: 2);
        hostBody.AddChild(_hostError);
        var hostButtons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        hostButtons.AddThemeConstantOverride("separation", 10);
        hostBody.AddChild(hostButtons);
        var hostConfirm = MakeButton("HostConfirmBtn", Tr("Main.Terraria3D.Lobby.HostConfirm"), ConfirmHost);
        hostConfirm.CustomMinimumSize = new Vector2(180, 40);
        var hostCancel = MakeButton("HostCancelBtn", Tr("Main.UI.Cancel"), CloseDialogs);
        hostCancel.CustomMinimumSize = new Vector2(150, 40);
        hostButtons.AddChild(hostConfirm);
        hostButtons.AddChild(hostCancel);
    }

    private T BuildDialogShell<T>(string name, float width, float height, string title, out VBoxContainer body)
        where T : Control, new()
    {
        var root = new T { Name = name, Visible = false, MouseFilter = MouseFilterEnum.Stop };
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _dialogLayer.AddChild(root);

        var scrim = new ColorRect { Color = new Color(0, 0, 0, 0.55f) };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddChild(scrim);

        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 16, name: "DialogFrame");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 0.5f;
        panel.AnchorBottom = 0.5f;
        panel.OffsetLeft = -width / 2f;
        panel.OffsetRight = width / 2f;
        panel.OffsetTop = -height / 2f;
        panel.OffsetBottom = height / 2f;
        root.AddChild(panel);

        body = new VBoxContainer { Name = "DialogBody", SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        panel.GetNode<MarginContainer>("Content").AddChild(body);
        var titleLabel = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(titleLabel, 22, TerrariaUiKit.HoverGold, outline: 3);
        body.AddChild(titleLabel);
        return root;
    }

    private static LineEdit AddField(VBoxContainer body, string name, string labelText, string value)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var label = new Label { Text = labelText, CustomMinimumSize = new Vector2(150, 0), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(label, 16, Colors.White, outline: 2);
        var edit = new LineEdit { Name = name, Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(220, 34) };
        TerrariaUiKit.StyleLineEdit(edit, 16);
        row.AddChild(label);
        row.AddChild(edit);
        body.AddChild(row);
        return edit;
    }

    private static Button MakeButton(string name, string text, Action onPressed)
    {
        var button = TerrariaUiKit.CreateOptionButton(name, text, null);
        button.CustomMinimumSize = new Vector2(0, 36);
        button.Pressed += onPressed;
        return button;
    }

    private static void SetButtonText(Button button, string text)
    {
        var label = button.FindChild("OptionLabel", true, false) as Label;
        if (label != null) label.Text = text;
        else button.Text = text;
    }

    public void SwitchTab(bool join)
    {
        _showJoinTab = join;
        _joinTab.Visible = join;
        _hostTab.Visible = !join;
        TerrariaUiKit.SetOptionSelected(_joinTabBtn, join);
        TerrariaUiKit.SetOptionSelected(_hostTabBtn, !join);
        if (join) RefreshServerList(); else RefreshWorldList();
    }

    public void RefreshAll()
    {
        RefreshTeamUi();
        RefreshServerList();
        RefreshWorldList();
    }

    private void RefreshTeamUi()
    {
        int selectedTeam = MultiplayerManager.PendingTeam;
        if (_teamLabel != null)
            _teamLabel.Text = Tr("Main.UI.TeamIcon" + TeamNames[selectedTeam] + "_Active");
        for (int i = 0; i < _teamButtons.Length; i++)
        {
            bool selected = i == selectedTeam;
            if (_teamButtons[i] != null)
            {
                _teamButtons[i].SelfModulate = selected ? Colors.White : new Color(0.62f, 0.62f, 0.62f, 0.82f);
                _teamButtons[i].TooltipText = Tr("Main.UI.TeamIcon" + TeamNames[i] + (selected ? "_Active" : "_Inactive"));
            }
        }
    }

    private void RefreshServerList()
    {
        if (_serverList == null) return;
        foreach (Node child in _serverList.GetChildren()) child.QueueFree();
        var saved = MultiplayerServerStore.List();
        var renderedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (var entry in saved)
        {
            _serverList.AddChild(BuildServerRow(entry.Name, entry.MaskedAddress, entry.Password, entry.Favorite,
                entry.Hidden, entry.Id, entry.Source, 0, 0, entry));
            renderedKeys.Add(entry.Key);
            count++;
        }
        foreach (var lan in LanDiscovery.Found.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
        {
            string key = $"{lan.Address}:{lan.Port}";
            if (renderedKeys.Contains(key)) continue;
            string name = string.IsNullOrWhiteSpace(lan.WorldName) ? lan.Name : $"{lan.Name} · {lan.WorldName}";
            if (string.IsNullOrWhiteSpace(name)) name = key;
            _serverList.AddChild(BuildServerRow(name, key, lan.HasPassword ? "******" : string.Empty, false,
                false, string.Empty, "LAN", lan.Players, lan.MaxPlayers, null));
            count++;
        }
        RenderedServerCount = count;
        _joinEmptyLabel.Visible = count == 0;
        UpdateStatus();
    }

    private Control BuildServerRow(string name, string address, string password, bool favorite, bool hidden,
        string id, string source, int players, int maxPlayers, MultiplayerServerEntry? entry)
    {
        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 6, name: "ServerRow");
        panel.CustomMinimumSize = new Vector2(0, 54);
        var row = new HBoxContainer { Name = "RowContent" };
        row.AddThemeConstantOverride("separation", 8);
        panel.GetNode<MarginContainer>("Content").AddChild(row);

        var fav = MakeButton("FavoriteBtn", favorite ? "★" : "☆", () =>
        {
            if (entry != null) MultiplayerServerStore.ToggleFavorite(entry.Id);
            RefreshServerList();
        });
        fav.CustomMinimumSize = new Vector2(40, 34);
        fav.TooltipText = Tr("Main.Terraria3D.Lobby.Favorite");
        row.AddChild(fav);

        var textBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        textBox.AddThemeConstantOverride("separation", 0);
        var nameLabel = new Label { Text = name, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        TerrariaUiKit.StyleLabel(nameLabel, 17, Colors.White, outline: 2);
        string meta = address;
        if (maxPlayers > 0) meta += $"  [{players}/{maxPlayers}]";
        if (source == "LAN") meta += "  · LAN";
        if (!string.IsNullOrEmpty(password)) meta += "  · " + Tr("Main.Terraria3D.Lobby.PasswordBadge");
        if (hidden) meta += "  · " + Tr("Main.Terraria3D.Lobby.HiddenBadge");
        var metaLabel = new Label { Text = meta, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        TerrariaUiKit.StyleLabel(metaLabel, 13, new Color(0.75f, 0.85f, 1f), outline: 2);
        textBox.AddChild(nameLabel);
        textBox.AddChild(metaLabel);
        row.AddChild(textBox);

        var connect = MakeButton("ConnectBtn", Tr("Main.Terraria3D.Lobby.ConnectButton"), () =>
        {
            if (entry != null)
                OpenConnectDialog(entry.Address, entry.Port, entry.Password, entry.Name, entry, editExisting: true);
            else
                OpenConnectDialog(address[..address.LastIndexOf(':')], int.Parse(address[(address.LastIndexOf(':') + 1)..]),
                    string.Empty, name, null, editExisting: false);
        });
        connect.CustomMinimumSize = new Vector2(100, 34);
        row.AddChild(connect);

        var edit = MakeButton("EditBtn", Tr("Main.Terraria3D.Lobby.EditButton"), () =>
        {
            if (entry != null)
                OpenConnectDialog(entry.Address, entry.Port, entry.Password, entry.Name, entry, editExisting: true);
        });
        edit.CustomMinimumSize = new Vector2(80, 34);
        edit.Disabled = entry == null;
        row.AddChild(edit);

        var privacy = MakeButton("PrivacyBtn", hidden ? Tr("Main.Terraria3D.Lobby.ShowButton") : Tr("Main.Terraria3D.Lobby.HideButton"), () =>
        {
            if (entry != null) MultiplayerServerStore.ToggleHidden(entry.Id);
            RefreshServerList();
        });
        privacy.CustomMinimumSize = new Vector2(90, 34);
        privacy.Disabled = entry == null;
        row.AddChild(privacy);

        var delete = MakeButton("DeleteBtn", Tr("Main.Terraria3D.Lobby.DeleteButton"), () =>
        {
            if (entry != null) MultiplayerServerStore.Delete(entry.Id);
            RefreshServerList();
        });
        delete.CustomMinimumSize = new Vector2(80, 34);
        delete.Disabled = entry == null;
        row.AddChild(delete);
        return panel;
    }

    private void RefreshWorldList()
    {
        if (_worldList == null) return;
        foreach (Node child in _worldList.GetChildren()) child.QueueFree();
        var worlds = WorldFile.ListWorlds();
        foreach (var world in worlds)
        {
            var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 6, name: $"HostWorld_{world.WorldName}");
            panel.CustomMinimumSize = new Vector2(0, 54);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            panel.GetNode<MarginContainer>("Content").AddChild(row);

            var textBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var name = new Label { Text = world.WorldName, ClipText = true };
            TerrariaUiKit.StyleLabel(name, 17, Colors.White, outline: 2);
            var meta = new Label
            {
                Text = $"{world.WorldSize} · {world.Difficulty} · {world.CreatedAt}",
                ClipText = true,
            };
            TerrariaUiKit.StyleLabel(meta, 13, new Color(0.75f, 0.85f, 1f), outline: 2);
            textBox.AddChild(name);
            textBox.AddChild(meta);
            row.AddChild(textBox);

            string selectedWorld = world.WorldName;
            var host = MakeButton("HostWorldBtn", Tr("Main.Terraria3D.Lobby.HostThisWorld"), () => OpenHostOptions(selectedWorld));
            host.CustomMinimumSize = new Vector2(140, 34);
            row.AddChild(host);
            _worldList.AddChild(panel);
        }
        RenderedWorldCount = worlds.Count;
        _hostEmptyLabel.Visible = worlds.Count == 0;
    }

    private void UpdateStatus()
    {
        if (_statusLabel == null) return;
        string format = Tr("Main.Terraria3D.Lobby.StatusFormat");
        _statusLabel.Text = string.Format(format, RenderedServerCount, LanDiscovery.FoundCount);
    }

    public void OpenConnectDialog(string address = "", int port = 0, string password = "",
        string serverName = "", MultiplayerServerEntry? entry = null, bool editExisting = false)
    {
        CloseDialogs();
        _editingSavedEntry = editExisting || entry != null;
        _dialogEntry = entry;
        _addressEdit.Text = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address;
        _portEdit.Text = (port > 0 ? port : MultiplayerManager.DefaultPort).ToString();
        _passwordEdit.Text = password ?? string.Empty;
        _serverNameEdit.Text = serverName ?? string.Empty;
        _favoriteCheck.ButtonPressed = entry?.Favorite == true;
        _hiddenCheck.ButtonPressed = entry?.Hidden == true;
        _connectError.Text = string.Empty;
        _connectDialog.Visible = true;
        _connectDialog.GetNodeOrNull<Control>("DialogFrame")?.MoveToFront();
    }

    public void OpenHostOptions(string worldName)
    {
        CloseDialogs();
        _hostWorldName = worldName;
        _hostWorldLabel.Text = string.Format(Tr("Main.Terraria3D.Lobby.HostingWorldLabel"), worldName);
        _hostPortEdit.Text = MultiplayerManager.DefaultPort.ToString();
        _hostMaxEdit.Text = "8";
        _hostPasswordEdit.Text = string.Empty;
        _hostMotdEdit.Text = string.Empty;
        _hostError.Text = string.Empty;
        _hostSecureCheck.ButtonPressed = false;
        _hostShutdownCheck.ButtonPressed = false;
        _hostNoUpnpCheck.ButtonPressed = false;
        _hostDialog.Visible = true;
    }

    public void CloseDialogs()
    {
        if (_connectDialog != null) _connectDialog.Visible = false;
        if (_hostDialog != null) _hostDialog.Visible = false;
    }

    private bool ReadConnectFields(out string address, out int port)
    {
        address = _addressEdit.Text.Trim();
        port = 0;
        if (string.IsNullOrWhiteSpace(address))
        {
            _connectError.Text = Tr("Main.Terraria3D.Lobby.ErrAddressRequired");
            return false;
        }
        if (!ServerCommandLine.TryParsePort(_portEdit.Text, out port))
        {
            _connectError.Text = Tr("Main.Terraria3D.Lobby.ErrPortInvalid");
            return false;
        }
        _connectError.Text = string.Empty;
        return true;
    }

    private void SaveConnectEntry()
    {
        if (!ReadConnectFields(out string address, out int port)) return;
        var entry = MultiplayerServerStore.AddOrUpdate(address, port, _serverNameEdit.Text.Trim(),
            _passwordEdit.Text, _favoriteCheck.ButtonPressed, _hiddenCheck.ButtonPressed);
        _dialogEntry = entry;
        _editingSavedEntry = true;
        CloseDialogs();
        RefreshServerList();
    }

    private void ConfirmConnect()
    {
        if (!ReadConnectFields(out string address, out int port)) return;
        string password = _passwordEdit.Text;
        string name = _serverNameEdit.Text.Trim();
        bool favorite = _favoriteCheck.ButtonPressed;
        bool hidden = _hiddenCheck.ButtonPressed;
        if (_editingSavedEntry || favorite || hidden || !string.IsNullOrWhiteSpace(name))
            MultiplayerServerStore.AddOrUpdate(address, port, name, password, favorite, hidden);
        else
            MultiplayerServerStore.RecordUsed(address, port, password, name);
        string cacheName = WorldFile.NewClientCacheName(address, port);
        MultiplayerManager.SetPendingJoin(address, port, password, name, cacheName, isolated: true);
        CloseDialogs();
        UiManager?.Host?.BeginClientJoin(cacheName);
    }

    private void ConfirmHost()
    {
        if (!ServerCommandLine.TryParsePort(_hostPortEdit.Text, out int port))
        {
            _hostError.Text = Tr("Main.Terraria3D.Lobby.ErrPortInvalid");
            return;
        }
        if (!int.TryParse(_hostMaxEdit.Text.Trim(), out int maxPlayers) || maxPlayers < 1 || maxPlayers > 255)
        {
            _hostError.Text = Tr("Main.Terraria3D.Lobby.ErrMaxPlayers");
            return;
        }
        string password = _hostPasswordEdit.Text;
        string motd = _hostMotdEdit.Text.Trim();
        MultiplayerManager.SetPendingHost(port, password, maxPlayers, motd,
            string.Empty, _hostSecureCheck.ButtonPressed, _hostShutdownCheck.ButtonPressed,
            _hostNoUpnpCheck.ButtonPressed, 2);
        string worldName = _hostWorldName;
        CloseDialogs();
        UiManager?.Host?.BeginHostWorld(worldName);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _pollTimer += (float)delta;
        if (_pollTimer < 0.4f) return;
        _pollTimer = 0f;
        int before = LanDiscovery.FoundCount;
        LanDiscovery.Poll((long)Time.GetTicksMsec());
        if (_showJoinTab && LanDiscovery.FoundCount != before)
            RefreshServerList();
    }

    private string Tr(string key)
    {
        string value = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(value) || value == key ? key : value;
    }
}
