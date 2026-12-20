using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla Main.DrawInfoAccs informational accessory HUD: a right-aligned
/// vertical list of active info displays (original InfoIcon_0..12 sprites and
/// text colors), and a horizontal icon row below the corner minimap while the
/// inventory is open. Hovering shows the display name; left-clicking in the
/// inventory toggles hideInfo (dimmed icon, hidden while inventory is closed).
/// </summary>
public partial class MainGameUi
{
    private const int MaxInfoRows = 12;
    private const float InfoRowHeight = 22f;
    private const float InfoIconRowSpacing = 20f;
    private const float InfoTextWidth = 250f;

    private sealed class InfoWidget
    {
        public Control Root = null!;
        public TextureRect Icon = null!;
        public Label Text = null!;
        public TextureRect HoverMark = null!;
        public int HideIndex = -1;
        public int IconIndex;
        public string LabelKey = string.Empty;
        public bool Hidden;
    }

    private Control _infoLayer = null!;
    private readonly InfoWidget[] _infoRows = new InfoWidget[MaxInfoRows];
    private Control _infoTooltip = null!;
    private Label _infoTipText = null!;
    private float _infoRefreshTimer;
    private bool _infoWasInventoryOpen;
    private int _infoHoveredRow = -1;

    public int VisibleInfoDisplayCount { get; private set; }
    public int ActiveInfoDisplayCount { get; private set; }
    public bool InfoTooltipVisible => _infoTooltip?.Visible == true;
    public string InfoTooltipText => _infoTipText?.Text ?? string.Empty;
    public int InfoHoveredRow => _infoHoveredRow;

    private void BuildInfoHud()
    {
        _infoLayer = Layer(_hudRoot, "InfoDisplayHud");
        _infoLayer.ZIndex = 20;

        for (int i = 0; i < MaxInfoRows; i++)
        {
            int index = i;
            var root = new Control
            {
                Name = $"InfoRow_{i}",
                Position = Vector2.Zero,
                Size = new Vector2(InfoTextWidth + 20f, InfoRowHeight),
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            var icon = Picture(root, "Icon", null, 2, 4);
            icon.Size = new Vector2(14, 14);
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            var text = Caption(root, "Text", "", 20, -3, 16, 2);
            text.Size = new Vector2(InfoTextWidth, 24);
            text.VerticalAlignment = VerticalAlignment.Center;
            var hover = Picture(root, "HoverMark", LocalAssets.Image("InfoIcon_13"), 0, 0);
            hover.Size = new Vector2(18, 18);
            hover.Visible = false;
            hover.Modulate = new Color(255f / 255f, 231f / 255f, 69f / 255f, 1f);
            root.GuiInput += ev => OnInfoRowInput(index, ev);
            root.MouseEntered += () =>
            {
                if (index >= 0 && index < VisibleInfoDisplayCount && _infoRows[index].Root.Visible)
                    _infoHoveredRow = index;
            };
            root.MouseExited += () =>
            {
                if (_infoHoveredRow == index) _infoHoveredRow = -1;
            };
            _infoLayer.AddChild(root);
            _infoRows[i] = new InfoWidget
            {
                Root = root,
                Icon = icon,
                Text = text,
                HoverMark = hover,
            };
        }

        _infoTooltip = Layer(_hudRoot, "InfoTooltip");
        _infoTooltip.ZIndex = 31;
        _infoTooltip.Visible = false;
        var tipBg = new NinePatchRect
        {
            Texture = LocalAssets.Image("UI/PanelBackground"),
            MouseFilter = MouseFilterEnum.Ignore,
            PatchMarginLeft = 12,
            PatchMarginRight = 12,
            PatchMarginTop = 12,
            PatchMarginBottom = 12,
            Modulate = new Color("101735dc"),
        };
        _infoTooltip.AddChild(tipBg);
        tipBg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _infoTipText = Caption(_infoTooltip, "InfoTooltipText", "", 13, 7, 18);
    }

    public void LayoutInfoHud()
    {
        if (_infoLayer == null) return;
        PositionInfoRows();
    }

    private void PositionInfoRows()
    {
        if (_infoLayer == null || _hudRoot == null) return;
        float width = _hudRoot.Size.X;
        bool corner = _minimap?.CornerVisible == true;
        float top = corner ? 352f : 94f;
        int count = Math.Min(VisibleInfoDisplayCount, MaxInfoRows);
        if (PlayerInventoryOpen)
        {
            float startX = width - 50f - InfoIconRowSpacing * count;
            for (int i = 0; i < count; i++)
                _infoRows[i].Root.Position = new Vector2(Mathf.Round(startX + InfoIconRowSpacing * i), top);
        }
        else
        {
            float x = width - 280f;
            for (int i = 0; i < count; i++)
                _infoRows[i].Root.Position = new Vector2(x, top + InfoRowHeight * i);
        }
    }

    private void UpdateInfoHud(float delta)
    {
        if (Player == null || _infoLayer == null) return;
        _infoRefreshTimer += delta;
        bool modeChanged = _infoWasInventoryOpen != PlayerInventoryOpen;
        if (modeChanged || _infoRefreshTimer >= 0.12f)
        {
            _infoRefreshTimer = 0f;
            _infoWasInventoryOpen = PlayerInventoryOpen;
            RefreshInfoHud(force: false);
        }
        UpdateInfoTooltip();
    }

    private void RefreshInfoHud(bool force)
    {
        if (Player == null || _infoLayer == null) return;
        if (force) Player.UpdateInfoAccessoryScans(force: true);
        var lines = Player.GetInfoDisplayLines();
        var shown = PlayerInventoryOpen
            ? lines
            : lines.Where(line => !line.Hidden).ToList();
        ActiveInfoDisplayCount = lines.Count;
        VisibleInfoDisplayCount = Math.Min(shown.Count, MaxInfoRows);

        bool visible = !_minimap.FullscreenOpen && !_settingsModal.Visible &&
            (!BlocksWorldInput || PlayerInventoryOpen);
        _infoLayer.Visible = visible;

        for (int i = 0; i < MaxInfoRows; i++)
        {
            var widget = _infoRows[i];
            if (i >= VisibleInfoDisplayCount)
            {
                widget.Root.Visible = false;
                widget.HideIndex = -1;
                widget.LabelKey = string.Empty;
                continue;
            }
            var line = shown[i];
            widget.Root.Visible = true;
            widget.HideIndex = line.HideIndex;
            widget.IconIndex = line.IconIndex;
            widget.LabelKey = line.LabelKey;
            widget.Hidden = line.Hidden;
            widget.Icon.Texture = LocalAssets.Image($"InfoIcon_{line.IconIndex}");
            widget.Root.MouseFilter = PlayerInventoryOpen ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            widget.Root.MouseDefaultCursorShape = PlayerInventoryOpen ? CursorShape.PointingHand : CursorShape.Arrow;
            if (PlayerInventoryOpen)
            {
                widget.Root.Size = new Vector2(18, 18);
                widget.Icon.Position = new Vector2(2, 2);
                widget.Icon.Size = new Vector2(14, 14);
                widget.Icon.Modulate = line.Hidden
                    ? new Color(80f / 255f, 80f / 255f, 80f / 255f, 70f / 255f)
                    : Colors.White;
                widget.Text.Visible = false;
                widget.HoverMark.Position = new Vector2(0, 0);
                widget.HoverMark.Visible = false;
            }
            else
            {
                widget.Root.Size = new Vector2(InfoTextWidth + 20f, InfoRowHeight);
                widget.Icon.Position = new Vector2(2, 4);
                widget.Icon.Size = new Vector2(14, 14);
                widget.Icon.Modulate = Colors.White;
                widget.Text.Visible = true;
                widget.Text.Text = line.Value;
                widget.Text.Modulate = line.ValueColor;
                widget.HoverMark.Visible = false;
            }
        }
        PositionInfoRows();
    }

    private void OnInfoRowInput(int slot, InputEvent ev)
    {
        if (ev is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left || !mouse.Pressed)
            return;
        if (!PlayerInventoryOpen || Player == null || _settingsModal?.Visible == true || _minimap?.FullscreenOpen == true)
            return;
        if (slot < 0 || slot >= MaxInfoRows || _infoRows[slot] == null || !_infoRows[slot].Root.Visible)
            return;
        int hideIndex = _infoRows[slot].HideIndex;
        if (hideIndex < 0) return;
        Player.ToggleInfoHidden(hideIndex);
        Sound("Menu_Tick");
        RefreshInfoHud(force: true);
        UpdateInfoTooltip();
        GetViewport().SetInputAsHandled();
    }

    private void UpdateInfoTooltip()
    {
        if (_infoTooltip == null || _infoLayer == null)
            return;
        bool layerVisible = _infoLayer.Visible;
        int hovered = _infoHoveredRow;
        if (!layerVisible || hovered < 0 || hovered >= VisibleInfoDisplayCount ||
            hovered >= MaxInfoRows || _infoRows[hovered] == null || !_infoRows[hovered].Root.Visible)
            hovered = -1;
        bool inventory = PlayerInventoryOpen;
        for (int i = 0; i < MaxInfoRows; i++)
        {
            var row = _infoRows[i];
            if (row.HoverMark != null)
                row.HoverMark.Visible = inventory && i == hovered && row.Root.Visible;
        }
        if (hovered < 0 || !layerVisible || Player == null)
        {
            _infoTooltip.Visible = false;
            return;
        }
        var infoRow = _infoRows[hovered];
        string tip = TranslationServer.Translate(infoRow.LabelKey).ToString();
        if (string.IsNullOrEmpty(tip) || tip == infoRow.LabelKey)
        {
            _infoTooltip.Visible = false;
            return;
        }
        if (_infoTipText.Text != tip) _infoTipText.Text = tip;
        _infoTooltip.Size = _infoTipText.GetCombinedMinimumSize() + new Vector2(26, 14);
        Vector2 mouse = GetViewport().GetMousePosition();
        Rect2 iconRect = infoRow.Root.GetGlobalRect();
        Vector2 anchor = iconRect.HasPoint(mouse) ? mouse : iconRect.GetCenter();
        Vector2 localAnchor = anchor / _hudRoot.Scale;
        Vector2 pos = localAnchor + new Vector2(14, 17);
        if (pos.X + _infoTooltip.Size.X > _hudRoot.Size.X - 6) pos.X = localAnchor.X - _infoTooltip.Size.X - 12;
        if (pos.Y + _infoTooltip.Size.Y > _hudRoot.Size.Y - 6) pos.Y = localAnchor.Y - _infoTooltip.Size.Y - 12;
        _infoTooltip.Position = pos.Max(Vector2.Zero).Round();
        _infoTooltip.Visible = true;
    }

    /// <summary>Test/showcase hook: force an immediate scan + HUD rebuild and hover update.</summary>
    public void RefreshInfoHudForTest()
    {
        if (Player == null) return;
        Player.UpdateInfoAccessoryScans(force: true);
        _infoWasInventoryOpen = PlayerInventoryOpen;
        RefreshInfoHud(force: true);
        UpdateInfoTooltip();
    }

    public bool InfoRowVisible(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null && _infoRows[index].Root.Visible;

    public string InfoRowText(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null ? _infoRows[index].Text.Text : string.Empty;

    public string InfoRowIconPath(int index)
    {
        if (index < 0 || index >= MaxInfoRows || _infoRows == null) return string.Empty;
        return _infoRows[index].Icon.Texture?.ResourcePath ?? string.Empty;
    }

    public string InfoRowLabel(int index)
    {
        if (index < 0 || index >= MaxInfoRows || _infoRows == null) return string.Empty;
        string key = _infoRows[index].LabelKey;
        return string.IsNullOrEmpty(key) ? string.Empty : TranslationServer.Translate(key).ToString();
    }

    public bool InfoRowHidden(int index) =>
        index < 0 || index >= MaxInfoRows || _infoRows == null ? false : _infoRows[index].Hidden;

    public int InfoRowHideIndex(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null ? _infoRows[index].HideIndex : -1;
}
