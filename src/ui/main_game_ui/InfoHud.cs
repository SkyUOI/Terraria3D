using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla Main.DrawInfoAccs informational accessory HUD:
/// - Closed inventory: fixed right column at screenWidth - 280, 22px row step
///   per vanilla info type slot (20px when screenHeight &lt; 650), +261 below the
///   corner minimap, Mouse_Text text at +20/-4 with 215px max width compression
///   (and the &lt; 0.58 vertical scale compensation).
/// - Open inventory: horizontal InfoIcon row starting at screenWidth - 290,
///   unless ShouldDrawInfoIconsHorizontally falls back to the two-column
///   vertical grid left of the equipment slots (GetInfoAccIconPosition).
/// Hovering shows the display name; left-clicking in the inventory toggles
/// hideInfo (dimmed icon, hidden while inventory is closed).
/// </summary>
public partial class MainGameUi
{
    private const int MaxInfoRows = 12;
    private const float InfoRowStep = 22f;
    private const float InfoRowStepCompact = 20f;
    private const float InfoIconRowSpacing = 20f;
    private const float InfoTextMaxWidth = 215f;
    private const float InfoRussianExtraWidth = 50f;
    private const float InfoMinimapOffset = 261f;
    private const int InfoMinimapReservedHeight = 256;

    // Vanilla DrawInterface_28_InfoAccs forces inventoryScale = 0.6f while
    // drawing info accessories: (int)(52f * 0.6f) = 31.
    private const int InfoVerticalGridSlot = 31;
    private const int RecommendedEquipmentPushUp = 600;

    private sealed class InfoWidget
    {
        public Control Root = null!;
        public TextureRect Icon = null!;
        public Label Text = null!;
        public TextureRect HoverMark = null!;
        public int HideIndex = -1;
        public int IconIndex;
        public int Slot = -1;
        public string LabelKey = string.Empty;
        public bool Hidden;
        public Color BaseColor = Colors.White;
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
                Size = new Vector2(14, 14),
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            // Vanilla info icons are native 14x14 sprites drawn at vector2; the
            // +2/+4 offsets from the old implementation are intentionally gone.
            var icon = Picture(root, "Icon", null, 0, 0);
            icon.Size = new Vector2(14, 14);
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            var text = Caption(root, "Text", "", 20, -4, 18, 2);
            text.Size = new Vector2(InfoTextMaxWidth + InfoRussianExtraWidth, 24);
            text.VerticalAlignment = VerticalAlignment.Center;
            text.PivotOffset = Vector2.Zero;
            text.ClipText = false;
            var hover = Picture(root, "HoverMark", LocalAssets.Image("InfoIcon_13"), -2, -2);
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

    private bool CornerMinimapShown =>
        _minimap != null && _minimap.MapStyle == 1 && !_minimap.FullscreenOpen;

    // Vanilla Main.ShouldDrawInfoIconsHorizontally.
    private bool ShouldDrawInfoIconsHorizontally(Vector2 rawViewport)
    {
        int style = _minimap?.MapStyle ?? 0;
        bool mapEnabled = style != 0;
        if (style == 1 && mapEnabled && rawViewport.Y < 820f) return false;
        if (style != 1 && rawViewport.X < 855f) return false;
        return true;
    }

    private static bool IsRussianLocale()
    {
        string locale = TranslationServer.GetLocale();
        return locale.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Vanilla info types are rendered in a fixed 0..11 iteration order; the
    /// HideIndex/IconIndex identify which slot each active display occupies.
    /// </summary>
    private static int InfoTypeSlot(int hideIndex, int iconIndex) => hideIndex switch
    {
        0 => 0,   // watch
        1 => 1,   // weather radio
        7 => 2,   // moon phase calendar
        2 => 3,   // fish finder
        10 => 4,  // metal detector
        11 => 5,  // lifeform analyzer
        5 => 6,   // radar
        6 => 7,   // tally counter
        12 => 8,  // dps meter
        9 => 9,   // stopwatch
        3 => 10,  // compass
        4 => 11,  // depth meter
        _ => iconIndex,
    };

    private void PositionInfoRows()
    {
        if (_infoLayer == null || _hudRoot == null) return;
        float width = _hudRoot.Size.X;
        float hudHeight = _hudRoot.Size.Y;
        Vector2 rawViewport = GetViewportRect().Size;
        bool cornerMap = CornerMinimapShown;
        int count = Math.Min(VisibleInfoDisplayCount, MaxInfoRows);
        if (PlayerInventoryOpen)
        {
            if (ShouldDrawInfoIconsHorizontally(rawViewport))
            {
                // GetInfoAccIconPosition playerInventory horizontal branch:
                // X = screenWidth - 280 + 20 * drawnCount - 10, Y = 94 (+261 minimap).
                float top = 94f + (cornerMap ? InfoMinimapOffset : 0f);
                for (int i = 0; i < count; i++)
                {
                    float x = width - 280f - 10f + InfoIconRowSpacing * i;
                    _infoRows[i].Root.Position = new Vector2(Mathf.Round(x), Mathf.Round(top));
                }
            }
            else
            {
                // GetInfoAccIconPosition vertical fallback grid (two columns)
                // with DrawInterface_28_InfoAccs inventoryScale = 0.6f.
                int mH = cornerMap ? InfoMinimapReservedHeight : 0;
                mH = Math.Min(mH, Math.Max(0, (int)hudHeight - RecommendedEquipmentPushUp));
                bool equipPage2 = _miscPage != null && _miscPage.Visible;
                for (int i = 0; i < count; i++)
                {
                    float x = 697f - InfoVerticalGridSlot * 4f + width - 800f
                        + InfoIconRowSpacing * (i % 2);
                    float y = 114f + mH + InfoVerticalGridSlot * 7f + (InfoVerticalGridSlot / 2)
                        + 20f * (i / 2) + 8f * (i / 4) - 20f;
                    if (equipPage2)
                    {
                        x += InfoVerticalGridSlot + InfoVerticalGridSlot / 2f;
                        y -= InfoVerticalGridSlot;
                    }
                    _infoRows[i].Root.Position = new Vector2(Mathf.Round(x), Mathf.Round(y));
                }
            }
        }
        else
        {
            // GetInfoAccIconPosition + DrawInfoAccs non-inventory branch:
            // icon (screenWidth - 280, 94 + step * typeSlot (+261 minimap));
            // Russian culture shifts by StartX -50 and widens text to 265.
            bool russian = IsRussianLocale();
            float startX = russian ? -50f : 0f;
            float step = rawViewport.Y < 650f ? InfoRowStepCompact : InfoRowStep;
            float baseX = width - 280f + startX;
            float baseY = 94f + (cornerMap ? InfoMinimapOffset : 0f);
            for (int i = 0; i < count; i++)
            {
                int slot = _infoRows[i].Slot;
                if (slot < 0 || slot >= MaxInfoRows) slot = i;
                _infoRows[i].Root.Position = new Vector2(
                    Mathf.Round(baseX),
                    Mathf.Round(baseY + step * slot));
            }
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

    private Vector2 ComputeInfoTextScale(Label label, string text, float maxWidth)
    {
        label.Scale = Vector2.One;
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return Vector2.One;
        Font? font = label.GetThemeFont("font");
        if (font == null) return Vector2.One;
        int fontSize = label.GetThemeFontSize("font_size");
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
        if (width <= maxWidth || width <= 0f) return Vector2.One;
        float scaleX = maxWidth / width;
        float scaleY = scaleX < 0.58f ? 1f - scaleX / 3f : 1f;
        return new Vector2(scaleX, scaleY);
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

        bool inventory = PlayerInventoryOpen;
        bool russian = IsRussianLocale();
        float maxTextWidth = InfoTextMaxWidth + (russian ? InfoRussianExtraWidth : 0f);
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
                widget.Slot = -1;
                widget.LabelKey = string.Empty;
                continue;
            }
            var line = shown[i];
            widget.Root.Visible = true;
            widget.HideIndex = line.HideIndex;
            widget.IconIndex = line.IconIndex;
            widget.Slot = InfoTypeSlot(line.HideIndex, line.IconIndex);
            widget.LabelKey = line.LabelKey;
            widget.Hidden = line.Hidden;
            widget.BaseColor = line.ValueColor;
            widget.Icon.Texture = LocalAssets.Image($"InfoIcon_{line.IconIndex}");
            // Vanilla hit/hover bounds are the native 14x14 icon (the hover
            // mark extends -2,-2 to 16,16 when inventory is open).
            widget.Root.Size = new Vector2(14, 14);
            widget.Root.MouseFilter = inventory ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            widget.Root.MouseDefaultCursorShape = inventory ? CursorShape.PointingHand : CursorShape.Arrow;
            widget.Icon.Position = Vector2.Zero;
            widget.Icon.Size = new Vector2(14, 14);
            widget.HoverMark.Position = new Vector2(-2, -2);
            widget.HoverMark.Visible = false;
            widget.Text.Modulate = Colors.White;
            widget.Text.Scale = Vector2.One;
            if (inventory)
            {
                widget.Icon.Modulate = line.Hidden
                    ? new Color(80f / 255f, 80f / 255f, 80f / 255f, 70f / 255f)
                    : Colors.White;
                widget.Text.Visible = false;
            }
            else
            {
                widget.Icon.Modulate = Colors.White;
                widget.Text.Visible = true;
                widget.Text.Text = line.Value;
                widget.Text.Modulate = line.ValueColor;
                widget.Text.Scale = ComputeInfoTextScale(widget.Text, line.Value, maxTextWidth);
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

    // ---- Regression/showcase layout accessors (virtual HUD coordinates) ----

    public bool InfoHorizontalLayoutForTest =>
        PlayerInventoryOpen && ShouldDrawInfoIconsHorizontally(GetViewportRect().Size);

    public Vector2 InfoRowRootPositionForTest(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null ? _infoRows[index].Root.Position : Vector2.Zero;

    public Vector2 InfoRowIconPositionForTest(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null
            ? _infoRows[index].Root.Position + _infoRows[index].Icon.Position
            : Vector2.Zero;

    public Vector2 InfoRowTextPositionForTest(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null
            ? _infoRows[index].Root.Position + _infoRows[index].Text.Position
            : Vector2.Zero;

    public Vector2 InfoRowTextScaleForTest(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null ? _infoRows[index].Text.Scale : Vector2.One;

    public int InfoRowSlotForTest(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null ? _infoRows[index].Slot : -1;

    public int InfoRowFontSizeForTest(int index) =>
        index >= 0 && index < MaxInfoRows && _infoRows != null ? _infoRows[index].Text.GetThemeFontSize("font_size") : 0;

    public Vector2 ComputeInfoTextScaleForTest(string text)
    {
        float maxWidth = InfoTextMaxWidth + (!PlayerInventoryOpen && IsRussianLocale() ? InfoRussianExtraWidth : 0f);
        return ComputeInfoTextScale(_infoRows[0].Text, text, maxWidth);
    }

    public float InfoMaxTextWidthForTest =>
        InfoTextMaxWidth + (!PlayerInventoryOpen && IsRussianLocale() ? InfoRussianExtraWidth : 0f);
}
