using System;
using Godot;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla-inspired Pylon network panel. Interacting with a nearby Pylon lists all
/// other placed pylons with resident/biome readiness and teleports through the shared
/// teleport rules in <see cref="PylonNetwork"/>.
/// </summary>
public partial class MainGameUi
{
    private Control _pylonPanel = null!;
    private VBoxContainer _pylonEntries = null!;
    private Label _pylonSubtitle = null!;
    private Label _pylonStatus = null!;
    private PlacedPylon? _pylonSource;
    private int _pylonListSignature;
    private float _pylonRefreshTimer;

    public bool PylonMenuOpen => _pylonPanel?.Visible == true;
    public string LastPylonErrorKey { get; private set; } = string.Empty;

    private void BuildPylonUi()
    {
        _pylonPanel = Layer(_hudRoot, "PylonPanel");
        _pylonPanel.Visible = false;
        _pylonPanel.ZIndex = 11;
        _pylonPanel.MouseFilter = MouseFilterEnum.Stop;
        _pylonPanel.Size = new Vector2(440, 520);
        Panel(_pylonPanel, "PylonBack", new Rect2(0, 0, 440, 520), new Color("253463f4"));
        Caption(_pylonPanel, "PylonTitle", Tr("Main.Terraria3D.Pylon.Title"), 22, 12, 22);
        var closeTop = TextAction(_pylonPanel, "PylonCloseTop", Ui(52), ClosePylonPanel, 16, new Color("ffe77f"));
        closeTop.Position = new Vector2(352, 8);
        _pylonSubtitle = Caption(_pylonPanel, "PylonSubtitle", "", 22, 44, 15, 2, new Color("cfe1ff"));
        _pylonSubtitle.Size = new Vector2(396, 24);
        _pylonSubtitle.ClipText = true;

        _pylonEntries = new VBoxContainer
        {
            Name = "PylonEntries",
            Position = new Vector2(22, 76),
            Size = new Vector2(396, 354),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _pylonEntries.AddThemeConstantOverride("separation", 5);
        _pylonPanel.AddChild(_pylonEntries);

        _pylonStatus = Caption(_pylonPanel, "PylonStatus", "", 22, 436, 15, 2, new Color("ffb3b3"));
        _pylonStatus.Size = new Vector2(396, 36);
        _pylonStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        var close = TerrariaUiKit.CreateBigPanelButton("PylonClose", Tr("Main.Terraria3D.Pylon.Close"), 17);
        close.Position = new Vector2(280, 474);
        close.Size = new Vector2(138, 36);
        close.Pressed += ClosePylonPanel;
        _pylonPanel.AddChild(close);
    }

    public bool TryOpenPylonPanelNearby()
    {
        var pylon = PylonNetwork.FindNearestPylon(Player);
        if (pylon == null) return false;
        OpenPylonPanel(pylon);
        return true;
    }

    public void OpenPylonPanel(PlacedPylon source)
    {
        if (Player == null) return;
        if (PlayerInventoryOpen) SetPlayerInventoryOpen(false);
        if (IsTalking) EndConversation();
        _pylonSource = source;
        _pylonRefreshTimer = 0f;
        LastPylonErrorKey = string.Empty;
        _pylonStatus.Text = string.Empty;
        RefreshPylonPanel();
        _pylonPanel.Visible = true;
        _pylonPanel.Position = ((_hudRoot.Size - _pylonPanel.Size) * 0.5f).Round();
        Sound("Menu_Open");
        SyncMouseMode();
    }

    public void ClosePylonPanel()
    {
        if (_pylonPanel == null) return;
        bool wasOpen = _pylonPanel.Visible;
        _pylonPanel.Visible = false;
        _pylonSource = null;
        _pylonListSignature = 0;
        if (wasOpen)
        {
            Sound("Menu_Close");
            SyncMouseMode();
        }
    }

    /// <summary>Fullscreen map pylon icon click: same vanilla validation, close map on success.</summary>
    public bool TryMapTeleportToPylon(PlacedPylon destination)
    {
        if (Player == null || destination == null) return false;
        bool ok = TryTeleportToPylon(destination);
        if (ok && _minimap != null && _minimap.FullscreenOpen)
            _minimap.CloseFullscreenMap();
        return ok;
    }

    public bool TryTeleportToPylon(PlacedPylon destination)
    {
        var main = Player?.MainScene;
        if (main == null || Player == null) return false;
        if (PylonNetwork.TryTeleport(main, Player, destination, out string error))
        {
            LastPylonErrorKey = string.Empty;
            // Vanilla TeleportPylonsSystem teleports silently on success.
            ClosePylonPanel();
            return true;
        }
        LastPylonErrorKey = error;
        string message = Tr(error);
        if (_pylonStatus != null) _pylonStatus.Text = message;
        // Vanilla HandleTeleportRequest sends the localized failure in ChatColors.ServerMessage.
        PushStatusMessage(message, VanillaChat.ServerMessage);
        return false;
    }

    private int ComputePylonListSignature()
    {
        var main = Player?.MainScene;
        unchecked
        {
            int h = 17;
            foreach (var pylon in PylonNetwork.GetPylons(this))
            {
                h = h * 31 + pylon.PylonType.GetHashCode();
                h = h * 31 + PylonNetwork.CountResidentsNear(main, pylon);
                h = h * 31 + (PylonNetwork.AcceptsBiome(main!, pylon) ? 1 : 0);
            }
            return h;
        }
    }

    private void RefreshPylonPanel()
    {
        if (_pylonPanel == null || _pylonEntries == null) return;
        var main = Player?.MainScene;
        _pylonSubtitle.Text = string.Format(Tr("Main.Terraria3D.Pylon.Source"),
            _pylonSource?.DisplayName ?? Tr("Main.Terraria3D.Pylon.Title"));
        foreach (Node child in _pylonEntries.GetChildren())
        {
            _pylonEntries.RemoveChild(child);
            child.QueueFree();
        }
        int count = 0;
        foreach (var pylon in PylonNetwork.GetPylons(this))
        {
            if (_pylonSource != null && pylon == _pylonSource) continue;
            int residents = PylonNetwork.CountResidentsNear(main, pylon);
            int need = PylonTypes.RequiresNpcs(pylon.PylonType) ? 2 : 0;
            bool biomeOk = main != null && PylonNetwork.AcceptsBiome(main, pylon);
            string status = !biomeOk
                ? Tr("Main.Terraria3D.Pylon.WrongBiome")
                : residents < need
                    ? string.Format(Tr("Main.Terraria3D.Pylon.Residents"), residents, need)
                    : Tr("Main.Terraria3D.Pylon.Ready");
            bool ready = biomeOk && residents >= need;
            string label = $"{pylon.DisplayName}   [{status}]";
            var entry = TextAction(_pylonEntries, $"PylonEntry_{pylon.PylonType}", label,
                () => TryTeleportToPylon(pylon), 17,
                ready ? new Color("9fe8a8") : new Color("ffe08a"), Colors.White);
            entry.Alignment = HorizontalAlignment.Left;
            entry.Size = new Vector2(396, 28);
            entry.CustomMinimumSize = new Vector2(396, 28);
            entry.ClipText = true;
            entry.Scale = Vector2.One;
            var captured = entry;
            entry.MouseEntered += () => captured.AddThemeColorOverride("font_outline_color", Colors.Brown);
            entry.MouseExited += () => captured.RemoveThemeColorOverride("font_outline_color");
            count++;
        }
        if (count == 0)
        {
            var none = Caption(_pylonEntries, "PylonNoOther", Tr("Main.Terraria3D.Pylon.NoOther"),
                8, 8, 17, 2, new Color("cfe1ff"));
            none.Size = new Vector2(380, 26);
        }
        _pylonListSignature = ComputePylonListSignature();
    }

    private void UpdatePylonPanel(float delta)
    {
        if (!PylonMenuOpen)
        {
            _pylonRefreshTimer = 0f;
            return;
        }
        _pylonRefreshTimer += delta;
        if (_pylonRefreshTimer < 0.4f) return;
        _pylonRefreshTimer = 0f;
        int signature = ComputePylonListSignature();
        if (signature != _pylonListSignature)
        {
            string statusText = _pylonStatus.Text;
            RefreshPylonPanel();
            _pylonStatus.Text = statusText;
        }
    }
}
