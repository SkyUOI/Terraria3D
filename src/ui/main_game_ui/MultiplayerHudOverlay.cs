using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.net;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// In-game multiplayer status/online roster, disconnect controls and connection failure /
/// password / kicked overlay. Shown on top of the HUD without touching the .tscn scene.
/// </summary>
public partial class MultiplayerHudOverlay : Control
{
    public Player? Player { get; set; }

    private Button _onlineButton = null!;
    private Control _onlinePanel = null!;
    private VBoxContainer _onlineList = null!;
    private Label _statusLabel = null!;
    private Label _failureTitle = null!;
    private Label _failureMessage = null!;
    private LineEdit _passwordInput = null!;
    private Button _retryButton = null!;
    private Control _failureOverlay = null!;
    private Label _lobbyHint = null!;
    private float _refreshTimer;
    private MultiplayerManager? _boundNetwork;

    public bool OnlinePanelVisible => _onlinePanel?.Visible == true;
    public bool FailureOverlayVisible => _failureOverlay?.Visible == true;
    public string FailureMessage => _failureMessage?.Text ?? string.Empty;
    public string FailureCode { get; private set; } = string.Empty;
    public bool PasswordInputVisible => _passwordInput != null && _passwordInput.Visible;
    public int RenderedPlayerCount { get; private set; }
    public string OnlineStatusText => _statusLabel?.Text ?? string.Empty;
    public int LastFailureVisibleCount { get; private set; }

    public override void _Ready()
    {
        Name = "MultiplayerHudOverlay";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        ZIndex = 60;
        Build();
    }

    private void Build()
    {
        _onlineButton = TerrariaUiKit.CreateOptionButton("MultiplayerOnlineButton",
            Tr("Main.Terraria3D.Multiplayer.OnlineButton"), null);
        _onlineButton.CustomMinimumSize = new Vector2(170, 34);
        _onlineButton.AnchorLeft = 1f;
        _onlineButton.AnchorRight = 1f;
        _onlineButton.AnchorTop = 0f;
        _onlineButton.AnchorBottom = 0f;
        _onlineButton.OffsetLeft = -200f;
        _onlineButton.OffsetRight = -24f;
        _onlineButton.OffsetTop = 330f;
        _onlineButton.OffsetBottom = 364f;
        _onlineButton.Visible = false;
        _onlineButton.Pressed += () => ToggleOnlinePanel();
        AddChild(_onlineButton);

        _onlinePanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 12, name: "OnlinePlayersPanel");
        _onlinePanel.AnchorLeft = 0.5f;
        _onlinePanel.AnchorRight = 0.5f;
        _onlinePanel.AnchorTop = 0.5f;
        _onlinePanel.AnchorBottom = 0.5f;
        _onlinePanel.OffsetLeft = -240f;
        _onlinePanel.OffsetRight = 240f;
        _onlinePanel.OffsetTop = -190f;
        _onlinePanel.OffsetBottom = 190f;
        _onlinePanel.Visible = false;
        _onlinePanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_onlinePanel);
        var body = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        _onlinePanel.GetNode<MarginContainer>("Content").AddChild(body);
        var title = new Label { Text = Tr("Main.Terraria3D.Multiplayer.OnlineTitle"), HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 22, TerrariaUiKit.HoverGold, outline: 3);
        body.AddChild(title);
        _statusLabel = new Label { Name = "OnlineStatusLabel", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        TerrariaUiKit.StyleLabel(_statusLabel, 14, new Color(0.8f, 0.88f, 1f), outline: 2);
        body.AddChild(_statusLabel);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        _onlineList = new VBoxContainer { Name = "OnlinePlayerList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _onlineList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_onlineList);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 8);
        body.AddChild(buttons);
        var refresh = TerrariaUiKit.CreateOptionButton("OnlineRefreshBtn", Tr("Main.Terraria3D.Multiplayer.Refresh"), null);
        refresh.CustomMinimumSize = new Vector2(110, 36);
        refresh.Pressed += RefreshRoster;
        buttons.AddChild(refresh);
        var disconnect = TerrariaUiKit.CreateOptionButton("MultiplayerDisconnectBtn", Tr("Main.Terraria3D.Multiplayer.Disconnect"), null);
        disconnect.CustomMinimumSize = new Vector2(140, 36);
        disconnect.Pressed += DisconnectToMenu;
        buttons.AddChild(disconnect);
        var close = TerrariaUiKit.CreateOptionButton("OnlineCloseBtn", Tr("Main.Terraria3D.Multiplayer.Close"), null);
        close.CustomMinimumSize = new Vector2(100, 36);
        close.Pressed += () => _onlinePanel.Visible = false;
        buttons.AddChild(close);

        BuildFailureOverlay();
    }

    private void BuildFailureOverlay()
    {
        _failureOverlay = new Control { Name = "MultiplayerFailureOverlay", Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _failureOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_failureOverlay);
        var scrim = new ColorRect { Color = new Color(0, 0, 0, 0.78f), MouseFilter = MouseFilterEnum.Ignore };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _failureOverlay.AddChild(scrim);
        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 18, name: "FailureFrame");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 0.5f;
        panel.AnchorBottom = 0.5f;
        panel.OffsetLeft = -280f;
        panel.OffsetRight = 280f;
        panel.OffsetTop = -190f;
        panel.OffsetBottom = 190f;
        _failureOverlay.AddChild(panel);
        var body = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        panel.GetNode<MarginContainer>("Content").AddChild(body);
        _failureTitle = new Label { Name = "FailureTitle", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(_failureTitle, 24, TerrariaUiKit.HoverGold, outline: 3);
        body.AddChild(_failureTitle);
        _failureMessage = new Label
        {
            Name = "FailureMessage",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(_failureMessage, 17, Colors.White, outline: 2);
        body.AddChild(_failureMessage);
        var passwordRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        passwordRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(passwordRow);
        var pwdLabel = new Label { Text = Tr("Main.Terraria3D.Lobby.PasswordLabel"), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(pwdLabel, 15, Colors.White, outline: 2);
        _passwordInput = new LineEdit { Name = "FailurePasswordInput", Secret = true, CustomMinimumSize = new Vector2(220, 34) };
        TerrariaUiKit.StyleLineEdit(_passwordInput, 16);
        passwordRow.AddChild(pwdLabel);
        passwordRow.AddChild(_passwordInput);
        _lobbyHint = new Label { Name = "FailureHint", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        TerrariaUiKit.StyleLabel(_lobbyHint, 13, new Color(0.8f, 0.86f, 1f), outline: 2);
        body.AddChild(_lobbyHint);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 8);
        body.AddChild(buttons);
        _retryButton = TerrariaUiKit.CreateOptionButton("FailureRetryBtn", Tr("Main.Terraria3D.Multiplayer.Retry"), null);
        _retryButton.CustomMinimumSize = new Vector2(130, 38);
        _retryButton.Pressed += () => RetryWithPassword(_passwordInput.Text);
        buttons.AddChild(_retryButton);
        var toLobby = TerrariaUiKit.CreateOptionButton("FailureReturnLobbyBtn", Tr("Main.Terraria3D.Multiplayer.ReturnToLobby"), null);
        toLobby.CustomMinimumSize = new Vector2(170, 38);
        toLobby.Pressed += ReturnToLobby;
        buttons.AddChild(toLobby);
        var toMenu = TerrariaUiKit.CreateOptionButton("FailureReturnMenuBtn", Tr("Main.Terraria3D.Multiplayer.ReturnToMenu"), null);
        toMenu.CustomMinimumSize = new Vector2(170, 38);
        toMenu.Pressed += DisconnectToMenu;
        buttons.AddChild(toMenu);
    }

    private MultiplayerManager? Net => Player?.MainScene?.Network;

    public override void _Process(double delta)
    {
        var net = Net;
        if (net == null) return;
        if (!ReferenceEquals(net, _boundNetwork))
        {
            if (_boundNetwork != null) _boundNetwork.JoinFailed -= OnJoinFailed;
            _boundNetwork = net;
            net.JoinFailed += OnJoinFailed;
            if (!string.IsNullOrEmpty(net.LastJoinFailureCode) && !net.SessionActive)
                ShowFailure(net.LastJoinFailureCode, net.LastJoinFailureDetail);
        }
        bool active = net.SessionActive && !ServerRuntime.IsServerMode;
        if (_onlineButton != null)
        {
            _onlineButton.Visible = active && !_failureOverlay.Visible;
            if (active)
            {
                string text = string.Format(Tr("Main.Terraria3D.Multiplayer.OnlineButtonCount"), net.GetPlayerRoster().Count);
                var lbl = _onlineButton.FindChild("OptionLabel", true, false) as Label;
                if (lbl != null) lbl.Text = text;
            }
        }
        if (_onlinePanel.Visible)
        {
            _refreshTimer += (float)delta;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                RefreshRoster();
            }
        }
    }

    private void OnJoinFailed(string code, string detail)
    {
        CallDeferred(nameof(ShowFailureDeferred), code, detail);
    }

    private void ShowFailureDeferred(string code, string detail) => ShowFailure(code, detail);

    public void ShowFailure(string code, string detail)
    {
        FailureCode = code;
        LastFailureVisibleCount++;
        _failureOverlay.Visible = true;
        _onlinePanel.Visible = false;
        _failureTitle.Text = Tr("Main.Terraria3D.Multiplayer.FailureTitle");
        string message = detail;
        if (string.IsNullOrWhiteSpace(message))
        {
            message = code switch
            {
                "PasswordRequired" => Tr("Main.Terraria3D.MP.Failure.PasswordRequired"),
                "WrongPassword" => Tr("Main.Terraria3D.MP.Failure.WrongPassword"),
                "Full" => Tr("Main.Terraria3D.MP.Failure.Full"),
                "Banned" => Tr("Main.Terraria3D.MP.Failure.Banned"),
                "Kicked" => Tr("Main.Terraria3D.MP.Failure.Kicked"),
                "ConnectionFailed" => Tr("Main.Terraria3D.MP.Failure.ConnectionFailed"),
                "Disconnected" => Tr("Main.Terraria3D.MP.Failure.Disconnected"),
                _ => Tr("Main.Terraria3D.MP.Failure.ConnectionFailed"),
            };
        }
        _failureMessage.Text = message;
        bool passwordIssue = code is "PasswordRequired" or "WrongPassword";
        _passwordInput.Visible = passwordIssue;
        _passwordInput.GetParent<Control>().Visible = passwordIssue;
        _retryButton.Visible = passwordIssue || code is "ConnectionFailed" or "Disconnected";
        _lobbyHint.Text = Tr("Main.Terraria3D.Multiplayer.ReturnHint");
    }

    public bool RetryWithPassword(string password)
    {
        var net = Net;
        if (net == null || string.IsNullOrWhiteSpace(net.JoinAddress)) return false;
        _failureOverlay.Visible = false;
        net.ClearJoinFailure();
        net.JoinServerWithPassword(net.JoinAddress, net.JoinPort, password ?? string.Empty);
        return true;
    }

    public void ToggleOnlinePanel()
    {
        _onlinePanel.Visible = !_onlinePanel.Visible;
        if (_onlinePanel.Visible) RefreshRoster();
    }

    public void RefreshRoster()
    {
        var net = Net;
        if (net == null || _onlineList == null) return;
        foreach (Node child in _onlineList.GetChildren()) child.QueueFree();
        var roster = net.GetPlayerRoster();
        RenderedPlayerCount = roster.Count;
        if (_statusLabel != null)
        {
            string state = net.IsHosting ? Tr("Main.Terraria3D.Multiplayer.Hosting") : Tr("Main.Terraria3D.Multiplayer.Connected");
            _statusLabel.Text = $"{state} · {(net.IsHosting ? net.Port : net.JoinPort)} · {roster.Count}/{Math.Max(1, net.MaxPlayers)}";
        }
        foreach (var entry in roster)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var swatch = new ColorRect
            {
                Color = entry.Team > 0 ? PlayerAppearance.TeamColor(entry.Team) : new Color(0.5f, 0.5f, 0.5f),
                CustomMinimumSize = new Vector2(14, 14),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            var name = new Label { Text = entry.Name + (entry.IsHost ? " (Host)" : entry.IsLocal ? " (You)" : string.Empty), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            TerrariaUiKit.StyleLabel(name, 16, Colors.White, outline: 2);
            string tags = (entry.Pvp ? Tr("Main.Terraria3D.Multiplayer.PvpOn") : Tr("Main.Terraria3D.Multiplayer.PvpOff"));
            var state = new Label { Text = tags };
            TerrariaUiKit.StyleLabel(state, 14, entry.Pvp ? new Color("ff8a8a") : new Color(0.75f, 0.85f, 1f), outline: 2);
            row.AddChild(swatch);
            row.AddChild(name);
            row.AddChild(state);
            _onlineList.AddChild(row);
        }
    }

    public void ClearFailureForTest()
    {
        _failureOverlay.Visible = false;
        FailureCode = string.Empty;
    }

    public void HideOnlinePanelForTest() => _onlinePanel.Visible = false;

    public void DisconnectToMenu()
    {
        var main = Player?.MainScene;
        if (main == null) return;
        _failureOverlay.Visible = false;
        main.DisconnectAndReturnToMenu();
    }

    public void ReturnToLobby()
    {
        var main = Player?.MainScene;
        if (main == null) return;
        _failureOverlay.Visible = false;
        MultiplayerManager.SetReturnToLobbyAfterDisconnect();
        main.DisconnectAndReturnToMenu();
    }

    private string Tr(string key)
    {
        string value = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(value) || value == key ? key : value;
    }
}
