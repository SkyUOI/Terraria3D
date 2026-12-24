using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.npcs;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Stylist hair window (<c>Main.OpenHairWindow</c> /
/// <c>DrawHairWindow</c>): 534x198 HairStyleBack panel with 15 hairstyle previews
/// per page, three HSL color bars, scrollable pages, price label and Buy/Cancel.
/// </summary>
public partial class MainGameUi
{
    private const int HairGridColumns = 5;
    private const int HairGridRows = 3;
    private const int HairGridCount = HairGridColumns * HairGridRows;
    private const int HairPanelWidth = 534;
    private const int HairPanelHeight = 198;
    private const float HairColorBarWidth = 178f;
    private const float HairLightMin = 0.15f;
    private static readonly Color HairSlotBackColor = new(200f / 255f, 200f / 255f, 200f / 255f, 200f / 255f);
    private static readonly Color HairSlotHoverColor = new(255f / 255f, 231f / 255f, 69f / 255f, 1f);

    private Control _hairWindowRoot = null!;
    private TextureRect _hairPanel = null!;
    private readonly Button[] _hairSlots = new Button[HairGridCount];
    private readonly TextureRect[] _hairSlotBacks = new TextureRect[HairGridCount];
    private readonly TextureRect[] _hairSlotPreviews = new TextureRect[HairGridCount];
    private readonly NinePatchRect[] _hairSlotHovers = new NinePatchRect[HairGridCount];
    private readonly TextureRect[] _hairBarSliders = new TextureRect[3];
    private readonly TextureRect[] _hairBarHighlights = new TextureRect[3];
    private readonly bool[] _hairBarHovered = new bool[3];
    private readonly bool[] _hairBarDragging = new bool[3];
    private readonly TextureRect[,] _hairBlips = new TextureRect[2, 168];
    private Button _hairBuy = null!;
    private Button _hairCancel = null!;
    private TextureButton _hairPrev = null!;
    private TextureButton _hairNext = null!;

    private readonly List<int> _hairStyles = [];
    private int _hairStart;
    private int _oldHairStyle = 1;
    private string _oldHairColorHex = "8f4d29";
    private Color _oldHairColor = PlayerAppearance.DefaultHair;
    private Color _hairColor = PlayerAppearance.DefaultHair;
    private float _hue;
    private float _saturation;
    private float _lightness;
    private int _draggingBar = -1;

    public bool HairWindowOpen => _hairWindowRoot != null && _hairWindowRoot.Visible;
    public int HairWindowPrice { get; private set; }
    public int HairWindowSelectedStyle => Player?.Profile?.HairStyle ?? 1;
    public string HairWindowSelectedColorHex => Player?.Profile?.HairColorHex ?? string.Empty;
    public int HairWindowStyleCount => _hairStyles.Count;
    public int HairWindowStart => _hairStart;
    public int HairWindowStyleAt(int slot) =>
        slot >= 0 && slot < HairGridCount && _hairStart + slot < _hairStyles.Count ? _hairStyles[_hairStart + slot] : -1;

    private void BuildHairWindowUi()
    {
        _hairWindowRoot = new Control
        {
            Name = "HairWindow",
            Position = Vector2.Zero,
            Size = Vector2.Zero,
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _hudRoot.AddChild(_hairWindowRoot);
        _hairWindowRoot.GuiInput += OnHairWindowGuiInput;

        _hairPanel = Picture(_hairWindowRoot, "HairStyleBack", LocalAssets.Image("HairStyleBack"), 0, 0);
        _hairPanel.Size = new Vector2(HairPanelWidth, HairPanelHeight);
        _hairPanel.SelfModulate = new Color(200f / 255f, 200f / 255f, 200f / 255f, 200f / 255f);

        _hairPanel.AddChild(CreateHairColorBar("HairHueBar", 0, 38));
        _hairPanel.AddChild(CreateHairColorBar("HairSaturationBar", 1, 64));
        _hairPanel.AddChild(CreateHairColorBar("HairLightnessBar", 2, 90));

        for (int i = 0; i < HairGridCount; i++)
        {
            int index = i;
            int col = i % HairGridColumns;
            int row = i / HairGridColumns;
            var slot = new Button
            {
                Name = $"HairSlot_{i}",
                Position = new Vector2(234 + col * 56, 18 + row * 56),
                Size = new Vector2(52, 52),
                Flat = true,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            var empty = new StyleBoxEmpty();
            slot.AddThemeStyleboxOverride("normal", empty);
            slot.AddThemeStyleboxOverride("hover", empty);
            slot.AddThemeStyleboxOverride("pressed", empty);
            slot.AddThemeStyleboxOverride("focus", empty);
            slot.AddThemeStyleboxOverride("disabled", empty);
            slot.Pressed += () => OnHairSlotPressed(index);
            slot.MouseEntered += () => _hairSlotHovers[index].Visible = true;
            slot.MouseExited += () => _hairSlotHovers[index].Visible = false;
            _hairPanel.AddChild(slot);
            _hairSlotBacks[i] = Picture(slot, "Back", LocalAssets.Image("Inventory_Back8"), 0, 0);
            _hairSlotBacks[i].Size = new Vector2(52, 52);
            _hairSlotBacks[i].SelfModulate = HairSlotBackColor;
            _hairSlotPreviews[i] = Picture(slot, "Preview", null, 6, 4);
            _hairSlotPreviews[i].Size = new Vector2(40, 56);
            var hover = new NinePatchRect
            {
                Name = "HoverBorder",
                Texture = LocalAssets.Image("UI/PanelBorder"),
                Position = Vector2.Zero,
                Size = new Vector2(52, 52),
                PatchMarginLeft = 13,
                PatchMarginTop = 13,
                PatchMarginRight = 13,
                PatchMarginBottom = 13,
                TextureFilter = TextureFilterEnum.Nearest,
                Visible = false,
                MouseFilter = MouseFilterEnum.Ignore,
                SelfModulate = HairSlotHoverColor,
            };
            slot.AddChild(hover);
            _hairSlotHovers[i] = hover;
            _hairSlots[i] = slot;
        }

        // Main.DrawHairWindow: ScrollLeftButton/ScrollRightButton = Images/RecLeft, RecRight
        // (16x16, Color(200,200,200,200)) at panel (216,92) and (512,92).
        var scrollTint = new Color(200f / 255f, 200f / 255f, 200f / 255f, 200f / 255f);
        _hairPrev = ImageAction(_hairPanel, "HairPrev", LocalAssets.Image("RecLeft"), 216, 92, () => ScrollHair(-15));
        _hairPrev.SelfModulate = scrollTint;
        _hairNext = ImageAction(_hairPanel, "HairNext", LocalAssets.Image("RecRight"), 512, 92, () => ScrollHair(15));
        _hairNext.SelfModulate = scrollTint;
        // Main.DrawHairWindow Buy/Cancel MouseText at x = panel+18 / +148, y = panel+156.
        _hairBuy = MouseTextAction(_hairPanel, "HairBuy", Tr("Main.GameUI.Buy"), ConfirmHairPurchase, 17);
        _hairBuy.Position = new Vector2(18, 156);
        _hairCancel = MouseTextAction(_hairPanel, "HairCancel", Tr("Main.GameUI.Cancel"), CancelHairWindow, 17);
        _hairCancel.Position = new Vector2(148, 156);

        _hudRoot.Resized += LayoutHairWindow;
        LayoutHairWindow();
    }

    private Control CreateHairColorBar(string name, int kind, float y)
    {
        var bar = new Control
        {
            Name = name,
            Position = new Vector2(18, y),
            Size = new Vector2(186, 24),
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        string baseTexture = kind == 0 ? "Hue" : "ColorBar";
        Picture(bar, "Base", LocalAssets.Image(baseTexture), 4, 4);
        // Main.DrawHairWindow draws ColorHighlight (Images/UI/Slider_Highlight, gold)
        // over the hovered / dragged bar.
        var highlight = Picture(bar, "Highlight", LocalAssets.Image("Slider_Highlight"), 4, 4);
        highlight.Size = new Vector2(HairColorBarWidth, 16);
        highlight.SelfModulate = new Color(255f / 255f, 231f / 255f, 69f / 255f, 1f);
        highlight.Visible = false;
        _hairBarHighlights[kind] = highlight;
        if (kind != 0)
        {
            int blipRow = kind == 1 ? 0 : 1;
            for (int k = 0; k <= 167; k++)
            {
                var blip = Picture(bar, $"Blip_{k}", LocalAssets.Image("ColorBlip"), 9 + k, 8);
                blip.SelfModulate = Colors.White;
                _hairBlips[blipRow, k] = blip;
            }
        }
        var slider = Picture(bar, "Slider", LocalAssets.Image("ColorSlider"), 0, 0);
        _hairBarSliders[kind] = slider;
        int barKind = kind;
        bar.GuiInput += ev => OnHairBarInput(barKind, ev);
        bar.MouseEntered += () =>
        {
            _hairBarHovered[barKind] = true;
            UpdateHairBarHighlight(barKind);
        };
        bar.MouseExited += () =>
        {
            _hairBarHovered[barKind] = false;
            UpdateHairBarHighlight(barKind);
        };
        return bar;
    }

    private void UpdateHairBarHighlight(int kind)
    {
        if (_hairBarHighlights[kind] == null) return;
        _hairBarHighlights[kind].Visible = _hairBarHovered[kind] || _hairBarDragging[kind];
    }

    internal void TickHairWindowDrag()
    {
        if (!HairWindowOpen || _draggingBar < 0) return;
        if (Input.IsMouseButtonPressed(MouseButton.Left)) return;
        _hairBarDragging[_draggingBar] = false;
        UpdateHairBarHighlight(_draggingBar);
        _draggingBar = -1;
    }

    private void LayoutHairWindow()
    {
        if (_hairWindowRoot == null || _hairPanel == null || _hudRoot == null) return;
        _hairWindowRoot.Position = Vector2.Zero;
        _hairWindowRoot.Size = _hudRoot.Size;
        _hairPanel.Position = new Vector2(
            Mathf.Floor((_hudRoot.Size.X - HairPanelWidth) * 0.5f),
            Mathf.Floor(_hudRoot.Size.Y * 0.5f + 60f));
    }

    private void OpenHairWindow()
    {
        if (_talkingTo?.TypeId != "Stylist" || Player?.Profile == null) return;
        _oldHairStyle = Player.Profile.HairStyle;
        _oldHairColorHex = Player.Profile.HairColorHex;
        _oldHairColor = Color.FromHtml(string.IsNullOrEmpty(_oldHairColorHex) ? "8f4d29" : _oldHairColorHex);
        _hairColor = _oldHairColor;
        Vector3 hsl = StylistHairColors.ToHsl(_hairColor);
        _hue = hsl.X;
        _saturation = hsl.Y;
        _lightness = Mathf.Clamp(hsl.Z, HairLightMin, 1f);
        _hairStyles.Clear();
        _hairStyles.AddRange(StylistHairCatalog.BuildAvailableHairstyles(Player.MainScene, atStylist: true, atCharacterCreation: false));
        _hairStart = 0;
        _draggingBar = -1;
        for (int i = 0; i < 3; i++)
        {
            _hairBarDragging[i] = false;
            UpdateHairBarHighlight(i);
        }
        _dialog.Visible = false;
        _shop.Visible = false;
        _hairWindowRoot.Visible = true;
        LayoutHairWindow();
        RefreshHairBars();
        RefreshHairGrid();
        RefreshHairBuyLabel();
        Sound("Item_10");
    }

    private void OnHairWindowGuiInput(InputEvent ev)
    {
        if (!HairWindowOpen || ev is not InputEventMouseButton { Pressed: true } button) return;
        if (button.ButtonIndex == MouseButton.WheelUp)
        {
            ScrollHair(-5);
            AcceptEvent();
        }
        else if (button.ButtonIndex == MouseButton.WheelDown)
        {
            ScrollHair(5);
            AcceptEvent();
        }
    }

    private void OnHairBarInput(int kind, InputEvent ev)
    {
        if (ev is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            if (button.Pressed)
            {
                _draggingBar = kind;
                _hairBarDragging[kind] = true;
                UpdateHairBarHighlight(kind);
                UpdateHairColorFromBar(kind, button.Position.X);
            }
            else if (_draggingBar == kind)
            {
                _draggingBar = -1;
                _hairBarDragging[kind] = false;
                UpdateHairBarHighlight(kind);
            }
        }
        else if (ev is InputEventMouseMotion motion && _draggingBar == kind)
        {
            UpdateHairColorFromBar(kind, motion.Position.X);
        }
    }

    private void UpdateHairColorFromBar(int kind, float localX)
    {
        if (Player?.Profile == null) return;
        float value = Mathf.Clamp((localX - 4f) / HairColorBarWidth, 0f, 1f);
        if (kind == 0) _hue = value;
        else if (kind == 1) _saturation = value;
        else _lightness = HairLightMin + value * (1f - HairLightMin);

        _hairColor = StylistHairColors.FromHsl(_hue, _saturation, _lightness);
        Player.Profile.HairColorHex = _hairColor.ToHtml(false);
        Player.RefreshAppearance();
        RefreshHairBars();
        RefreshHairGrid();
        RefreshHairBuyLabel();
    }

    private void RefreshHairBars()
    {
        if (_hairBarSliders[0] == null) return;
        float hueX = 4f + (HairColorBarWidth - 2f) * _hue - 5.5f;
        float satX = 4f + (HairColorBarWidth - 2f) * _saturation - 5.5f;
        float lumT = Mathf.Clamp((_lightness - HairLightMin) / (1f - HairLightMin), 0f, 1f);
        float lumX = 4f + (HairColorBarWidth - 2f) * lumT - 5.5f;
        _hairBarSliders[0].Position = new Vector2(hueX, -0.5f);
        _hairBarSliders[1].Position = new Vector2(satX, -0.5f);
        _hairBarSliders[2].Position = new Vector2(lumX, -0.5f);
        for (int k = 0; k <= 167; k++)
        {
            float t = k / 167f;
            _hairBlips[0, k].SelfModulate = StylistHairColors.FromHsl(_hue, t, _lightness);
            _hairBlips[1, k].SelfModulate = StylistHairColors.FromHsl(_hue, _saturation, t);
        }
    }

    private void ScrollHair(int delta)
    {
        int maxStart = Math.Max(0, _hairStyles.Count - HairGridCount);
        int next = Math.Clamp(_hairStart + delta, 0, maxStart);
        if (next == _hairStart) return;
        _hairStart = next;
        RefreshHairGrid();
        Sound("Item_12");
    }

    private void OnHairSlotPressed(int slot)
    {
        if (slot < 0 || slot >= HairGridCount || _hairStart + slot >= _hairStyles.Count) return;
        SelectHairStyle(_hairStyles[_hairStart + slot]);
    }

    private void SelectHairStyle(int styleId)
    {
        if (Player?.Profile == null) return;
        Player.Profile.HairStyle = styleId + 1;
        Player.RefreshAppearance();
        RefreshHairGrid();
        RefreshHairBuyLabel();
        Sound("Item_12");
    }

    private void RefreshHairGrid()
    {
        if (Player?.Profile == null || _hairSlots[0] == null) return;
        var baseStyle = Player.Profile.ToCharacterStyle();
        for (int i = 0; i < HairGridCount; i++)
        {
            bool hasStyle = _hairStart + i < _hairStyles.Count;
            _hairSlots[i].Visible = hasStyle;
            _hairSlotHovers[i].Visible = false;
            if (!hasStyle)
            {
                _hairSlotPreviews[i].Texture = null;
                continue;
            }
            // Vanilla Hairstyles IDs are 0-based; project Player_Hair textures / saved
            // PlrData.HairStyle are 1..228 (texture file = vanilla hair id + 1).
            int vanillaStyleId = _hairStyles[_hairStart + i];
            int textureStyleId = vanillaStyleId + 1;
            _hairSlotBacks[i].Texture = LocalAssets.Image(textureStyleId == Player.Profile.HairStyle ? "Inventory_Back14" : "Inventory_Back8");
            _hairSlotBacks[i].SelfModulate = HairSlotBackColor;
            Image? image = PlayerAppearance.BuildCompositeFrame0(null, null, null,
                PlayerAppearance.ApplyHairDye(
                    baseStyle with { HairStyle = textureStyleId, HairColor = _hairColor },
                    Player.HairDyeId, Player.Team));
            _hairSlotPreviews[i].Texture = image != null ? ImageTexture.CreateFromImage(image) : null;
        }
        bool canPrev = _hairStart >= 1;
        bool canNext = _hairStart + HairGridCount < _hairStyles.Count;
        if (_hairPrev != null) _hairPrev.Visible = canPrev;
        if (_hairNext != null) _hairNext.Visible = canNext;
    }

    private void RefreshHairBuyLabel()
    {
        if (_hairBuy == null || Player?.Profile == null) return;
        bool styleChanged = Player.Profile.HairStyle != _oldHairStyle;
        bool colorChanged = _hairColor != _oldHairColor;
        var mood = _talkingTo != null ? NpcHappiness.Compute(Player, _talkingTo) : new NpcHappinessResult();
        HairWindowPrice = StylistHairCatalog.CalculatePrice(styleChanged, colorChanged, mood.PriceAdjustment);
        string label = HairWindowPrice > 0
            ? string.Format(Tr("Main.GameUI.BuyWithValue"), Money(HairWindowPrice))
            : Tr("Main.GameUI.Buy");
        SetMouseTextActionText(_hairBuy, label);
        _hairBuy.Disabled = HairWindowPrice <= 0;
        if (_hairBuy.Disabled) _hairBuy.Scale = new Vector2(0.9f, 0.9f);
    }

    private void ConfirmHairPurchase()
    {
        if (!HairWindowOpen || Player?.Profile == null || HairWindowPrice <= 0) return;
        if (!Player.Inventory.SpendCopperValue(HairWindowPrice)) return;
        Sound(HairWindowPrice > 0 ? "Coins" : "Item_10");
        _hairWindowRoot.Visible = false;
        EndConversation();
        SyncMouseMode();
    }

    private void CancelHairWindow()
    {
        if (!HairWindowOpen) return;
        RestoreHairPreview();
        _hairWindowRoot.Visible = false;
        Sound("Menu_Close");
        EndConversation();
        SyncMouseMode();
    }

    private void RestoreHairPreview()
    {
        if (Player?.Profile == null) return;
        Player.Profile.HairStyle = _oldHairStyle;
        Player.Profile.HairColorHex = string.IsNullOrEmpty(_oldHairColorHex) ? "8f4d29" : _oldHairColorHex;
        Player.RefreshAppearance();
    }
}
