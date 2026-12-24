using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Control _bannerLayer = null!;
    private TextureButton _bannerToggle = null!, _bannerUp = null!, _bannerDown = null!;
    private TextureRect _bannerNotice = null!;
    private ColorRect _bannerSelection = null!;
    private Label _bannerTitle = null!;
    private readonly List<SlotWidget> _bannerCells = [];
    private readonly List<string> _claimable = [];
    private bool _bannerPage, _bannerGrid;
    private int _bannerRevision, _bannerFocus, _bannerGridFocus, _bannerStart, _bannerColumns, _bannerGridCapacity;
    private bool _bannerStickLeft, _bannerStickRight, _bannerStickUp, _bannerStickDown;
    private float _bannerOffset;
    private string? _repeatBanner;
    private int _repeatLimit, _splitCooldown, _splitDelay, _splitCounter, _splitAttempts;
    private double _bannerTicks;
    private MouseButton _repeatButton;

    private static Texture2D BannerImage(string name) =>
        GD.Load<Texture2D>("res://src/ui/main_game_ui/banner_claim/" + name + ".png");

    public bool BannerPageOpen => _bannerPage;
    public bool BannerGridOpen => _bannerGrid;
    public bool BannerToggleVisible => _bannerToggle != null && _bannerToggle.Visible;
    public int BannerFocusIndex => _bannerFocus;
    public int BannerGridFocusIndex => _bannerGridFocus;
    public int BannerClaimableCount => _claimable.Count;
    public string BannerFocusedItem => _bannerPage && _claimable.Count > 0
        ? _claimable[Math.Clamp(_bannerGrid ? _bannerGridFocus : _bannerFocus, 0, _claimable.Count - 1)]
        : string.Empty;
    public int BannerVisibleCellCount
    {
        get
        {
            int count = 0;
            foreach (var cell in _bannerCells) if (cell.Root.Visible) count++;
            return count;
        }
    }

    private void BuildBannerPage()
    {
        _bannerLayer = Layer(_craftLayer, "BannerPage");
        _bannerTitle = Caption(_bannerLayer, "BannerTitle", Tr("Main.GameUI.BannersTitle"), 76, 34, 19);
        var recipes = ImageAction(_bannerLayer, "BackToRecipes", LocalAssets.Image("UI/Craft_Toggle_0"), 77, 55,
            () => { _bannerPage = _bannerGrid = false; RefreshCraftingStrip(); }, LocalAssets.Image("UI/Craft_Toggle_1"));
        Hint(recipes, () => Tr("Main.GameUI.CraftingWindow"));
        _bannerUp = ImageAction(_bannerLayer, "BannersUp", BannerImage("RecUp"), 290, 342, () => MoveBanners(-1));
        _bannerDown = ImageAction(_bannerLayer, "BannersDown", BannerImage("RecDown"), 290, 362, () => MoveBanners(1));
        _bannerToggle = ImageAction(_craftLayer, "BannerToggle", BannerImage("Banner_Toggle_2"), 110, 0, () =>
        {
            _bannerGrid = _bannerPage && !_bannerGrid;
            _bannerPage = true;
            _recipePanel.Visible = false;
            Sound("Menu_Tick");
            RefreshCraftingStrip();
        });
        Hint(_bannerToggle, () => Tr("Main.GameUI.BannersWindow"));
        _bannerNotice = Picture(_bannerToggle, "NewBanners", BannerImage("UI_quickicon1"), 15, 2);
        _bannerNotice.PivotOffset = _bannerNotice.Size / 2;
        _bannerSelection = new ColorRect
        {
            Color = Color.Color8(255, 231, 69),
            Position = new Vector2(2, 33),
            Size = new Vector2(32, 4),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bannerToggle.AddChild(_bannerSelection);
    }

    private bool DrawBannerPage()
    {
        if (Player.MainScene == null) return false;
        var state = Player.Banners;
        _bannerRevision = state.BannerRevision;
        _claimable.Clear();
        foreach (string item in BannerCatalog.Representative.Keys)
            if (state.BannerClaims.ContainsKey(item)) _claimable.Add(item);
        _bannerToggle.Visible = _claimable.Count > 0 && !_guideSearch;
        if (!_bannerToggle.Visible || _recipePanel.Visible) _bannerPage = _bannerGrid = false;
        _bannerLayer.Visible = _bannerSelection.Visible = _bannerPage;
        if (_bannerPage) state.BannerNotice = false;
        _bannerNotice.Visible = state.BannerNotice;
        _bannerToggle.Position = _strip.Position + new Vector2(110, 53);
        _bannerToggle.TextureNormal = BannerImage(_bannerGrid ? "Banner_Toggle_0" : "Banner_Toggle_2");
        _bannerToggle.TextureHover = BannerImage(_bannerGrid ? "Banner_Toggle_1" : "Banner_Toggle_3");
        if (!_bannerPage)
        {
            _repeatBanner = null;
            return false;
        }
        _strip.Visible = false;
        _bannerLayer.Position = _strip.Position;
        _bannerTitle.Visible = !_bannerGrid;
        _bannerFocus = Math.Clamp(_bannerFocus, 0, _claimable.Count - 1);
        _bannerOffset = Math.Clamp(_bannerOffset, 0, _claimable.Count - 1);
        DrawBannerCells();
        return true;
    }

    private void DrawBannerCells()
    {
        _bannerColumns = Math.Max(1, ((int)_hudRoot.Size.X - 590) / 42);
        int capacity = _bannerColumns * Math.Max(1, ((int)_hudRoot.Size.Y - 360) / 42);
        _bannerGridCapacity = capacity;
        _bannerStart = Math.Clamp(_bannerStart, 0, Math.Max(0, _claimable.Count - capacity));
        _bannerGridFocus = Math.Clamp(_bannerGridFocus, 0, Math.Max(0, _claimable.Count - 1));
        _bannerUp.Visible = _bannerGrid && _bannerStart > 0;
        _bannerDown.Visible = _bannerGrid && _bannerStart + capacity < _claimable.Count;
        _bannerUp.Position = new Vector2(290, 342) - _strip.Position;
        _bannerDown.Position = _bannerUp.Position + new Vector2(0, 20);
        int first = _bannerGrid ? _bannerStart : Math.Max(0, (int)_bannerOffset - Radius);
        int count = Math.Min(_claimable.Count - first, _bannerGrid ? capacity : Radius * 2 + 1);
        while (_bannerCells.Count < count)
        {
            var cell = CreateSlotWidget($"BannerClaim_{_bannerCells.Count}", Vector2.Zero, SlotSize, "Inventory_Back2");
            cell.Root.GuiInput += ev => BannerInput(cell, ev);
            cell.Root.MouseExited += () => { if (_repeatBanner == cell.Stack.ItemId) _repeatBanner = null; };
            cell.Root.MouseEntered += () =>
            {
                Player.Banners.NewBanners.Remove(cell.Stack.ItemId!);
                SetBannerBackground(cell);
            };
            _bannerLayer.AddChild(cell.Root);
            _bannerCells.Add(cell);
        }
        for (int i = 0; i < _bannerCells.Count; i++)
        {
            var cell = _bannerCells[i];
            cell.Root.Visible = i < count;
            if (i >= count) continue;
            string item = _claimable[first + i];
            float distance = (first + i - _bannerOffset) * 65;
            float scale = _bannerGrid ? 0.75f : Math.Max(0.75f, 100 / (100 + Math.Abs(distance)));
            float limit = _hudRoot.Size.Y / 600f * 250;
            var pos = _bannerGrid
                ? new Vector2(310 + i % _bannerColumns * 42, 340 + i / _bannerColumns * 42) - _strip.Position
                : new Vector2(46 - 26 * scale, 30 + (distance - 30) * scale);
            float top = pos.Y + _strip.Position.Y;
            cell.Root.Visible = _bannerGrid || Math.Abs(distance) < limit && top >= 258 && top + 52 * scale <= _hudRoot.Size.Y;
            cell.Root.Position = pos.Floor();
            cell.Root.Size = Vector2.One * (52 * scale);
            cell.Root.Modulate = new Color(1, 1, 1, _bannerGrid ? 1 : Math.Clamp((limit - Math.Abs(distance)) / 100, 0f, 1f));
            BindStack(cell, new ItemStack(item, Player.BannerClaims(item)));
            SetBannerBackground(cell);
        }
    }

    private bool IsBannerCellSelected(SlotWidget cell)
    {
        bool gridSelected = _bannerGrid && _bannerGridFocus >= 0 && _bannerGridFocus < _claimable.Count &&
            cell.Stack.ItemId == _claimable[_bannerGridFocus];
        return gridSelected || !_bannerGrid && cell.Root.Size.X == 52;
    }

    /// <summary>
    /// Vanilla BannerClaimingUI DrawBannersGrid / DrawBannersList ItemSlot.Draw context 35:
    /// normal cells use Inventory_Back2 with color2 = Main.inventoryBack (pulse), new banners
    /// use Inventory_Back15 (DrawNewAndShinyHighlightOverride), focused list cell uses
    /// Inventory_Back14 white via DrawGoldBGForCraftingMaterial.
    /// </summary>
    private void SetBannerBackground(SlotWidget cell)
    {
        bool selected = IsBannerCellSelected(cell);
        bool isNew = !selected && Player.Banners.NewBanners.Contains(cell.Stack.ItemId!);
        cell.Bg.Texture = selected ? LocalAssets.Image("Inventory_Back14")
            : isNew ? LocalAssets.Image("Inventory_Back15") : LocalAssets.Image("Inventory_Back2");
        cell.Bg.Modulate = selected ? Colors.White : InventoryBackColor(_inventoryBackByte);
    }

    private void ApplyBannerBackPulse(Color pulse)
    {
        foreach (var cell in _bannerCells)
        {
            if (!cell.Root.Visible || cell.Stack.IsEmpty || IsBannerCellSelected(cell)) continue;
            cell.Bg.Modulate = pulse;
        }
    }

    private void MoveBanners(int step)
    {
        if (_bannerGrid) _bannerStart += step * _bannerColumns;
        else _bannerFocus = Math.Clamp(_bannerFocus + step, 0, _claimable.Count - 1);
        Sound("Menu_Tick");
        DrawBannerCells();
    }

    private void BannerInput(SlotWidget cell, InputEvent ev)
    {
        if (!_bannerPage || ev is not InputEventMouseButton mouse) return;
        GetViewport().SetInputAsHandled();
        _repeatBanner = null;
        if (!mouse.Pressed) return;
        if (mouse.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            MoveBanners(mouse.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
            return;
        }
        if (mouse.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        string item = cell.Stack.ItemId!;
        int index = _claimable.IndexOf(item);
        if (index < 0) return;
        if (_bannerGrid && mouse.ButtonIndex != MouseButton.Left) return;
        if (_bannerGrid || index != _bannerFocus)
        {
            _bannerFocus = index;
            if (_bannerGrid) _bannerOffset = index;
            _bannerGrid = false;
            RefreshCraftingStrip();
            return;
        }
        if (_bannerOffset != index) return;
        _repeatButton = mouse.ButtonIndex;
        _repeatBanner = item;
        _repeatLimit = Player.BannerClaims(item);
        _splitDelay = 7;
        _splitCooldown = 30;
        _splitAttempts = _splitCounter = 0;
        ClaimBanners(1);
    }

    private void EnsureBannerGridFocusVisible()
    {
        int columns = Math.Max(1, _bannerColumns);
        int capacity = Math.Max(columns, _bannerGridCapacity);
        int rows = Math.Max(1, capacity / columns);
        int row = _bannerGridFocus / columns;
        int firstRow = _bannerStart / columns;
        if (row < firstRow) _bannerStart = row * columns;
        else if (row >= firstRow + rows) _bannerStart = (row - rows + 1) * columns;
        _bannerStart = Math.Clamp(_bannerStart, 0, Math.Max(0, _claimable.Count - capacity));
    }

    private void ToggleBannerGrid()
    {
        if (!_bannerPage || _claimable.Count == 0) return;
        if (_bannerGrid)
        {
            _bannerGrid = false;
            _bannerFocus = Math.Clamp(_bannerGridFocus, 0, _claimable.Count - 1);
            _bannerOffset = _bannerFocus;
        }
        else
        {
            _bannerGrid = true;
            _bannerGridFocus = Math.Clamp(_bannerFocus, 0, _claimable.Count - 1);
            EnsureBannerGridFocusVisible();
        }
        Sound("Menu_Tick");
        RefreshCraftingStrip();
    }

    private void MoveBannerGrid(int dx, int dy)
    {
        if (!_bannerGrid || _claimable.Count == 0) return;
        int columns = Math.Max(1, _bannerColumns);
        int index = Math.Clamp(_bannerGridFocus, 0, _claimable.Count - 1);
        int next = Math.Clamp(index + dx + dy * columns, 0, _claimable.Count - 1);
        if (next == index) return;
        _bannerGridFocus = next;
        EnsureBannerGridFocusVisible();
        Sound("Menu_Tick");
        RefreshCraftingStrip();
    }

    private void ActivateBannerFocus()
    {
        if (!_bannerPage || _claimable.Count == 0) return;
        if (_bannerGrid)
        {
            _bannerFocus = Math.Clamp(_bannerGridFocus, 0, _claimable.Count - 1);
            _bannerOffset = _bannerFocus;
            _bannerGrid = false;
            Sound("Menu_Tick");
            RefreshCraftingStrip();
            return;
        }
        string item = _claimable[Math.Clamp(_bannerFocus, 0, _claimable.Count - 1)];
        _repeatButton = MouseButton.Left;
        _repeatBanner = item;
        _repeatLimit = 1;
        _splitDelay = 7;
        _splitCooldown = 30;
        _splitAttempts = _splitCounter = 0;
        ClaimBanners(1);
        _repeatBanner = null;
    }

    private bool NavigateBanner(int dx, int dy)
    {
        if (!_bannerPage || _claimable.Count == 0) return false;
        if (_bannerGrid)
        {
            MoveBannerGrid(dx, dy);
            return true;
        }
        if (dy != 0)
        {
            MoveBanners(dy);
            return true;
        }
        if (dx != 0)
        {
            ToggleBannerGrid();
            return true;
        }
        return false;
    }

    /// <summary>Gamepad banner page controls: strip up/down, grid enter + directional navigation,
    /// A selects/claims, B leaves grid/page, X/Y toggle grid.</summary>
    private bool HandleBannerGamepadInput(InputEvent ev)
    {
        if (!_bannerPage || _claimable.Count == 0) return false;
        if (ev is InputEventJoypadButton button)
        {
            if (!button.Pressed) return false;
            return button.ButtonIndex switch
            {
                JoyButton.DpadUp => NavigateBanner(0, -1),
                JoyButton.DpadDown => NavigateBanner(0, 1),
                JoyButton.DpadLeft => NavigateBanner(-1, 0),
                JoyButton.DpadRight => NavigateBanner(1, 0),
                JoyButton.A => ActivateBannerOrClaim(),
                JoyButton.B => CloseBannerGamepadLevel(),
                JoyButton.X or JoyButton.Y => ToggleGridFromGamepad(),
                _ => false,
            };
        }
        if (ev is InputEventJoypadMotion motion)
        {
            if (motion.Axis == JoyAxis.LeftX)
            {
                bool left = motion.AxisValue < -0.55f;
                bool right = motion.AxisValue > 0.55f;
                bool leftEdge = left && !_bannerStickLeft;
                bool rightEdge = right && !_bannerStickRight;
                if (Mathf.Abs(motion.AxisValue) < 0.3f) { _bannerStickLeft = _bannerStickRight = false; }
                _bannerStickLeft = left;
                _bannerStickRight = right;
                if (leftEdge) return NavigateBanner(-1, 0);
                if (rightEdge) return NavigateBanner(1, 0);
            }
            else if (motion.Axis == JoyAxis.LeftY)
            {
                bool up = motion.AxisValue < -0.55f;
                bool down = motion.AxisValue > 0.55f;
                bool upEdge = up && !_bannerStickUp;
                bool downEdge = down && !_bannerStickDown;
                if (Mathf.Abs(motion.AxisValue) < 0.3f) { _bannerStickUp = _bannerStickDown = false; }
                _bannerStickUp = up;
                _bannerStickDown = down;
                if (upEdge) return NavigateBanner(0, -1);
                if (downEdge) return NavigateBanner(0, 1);
            }
        }
        return false;
    }

    private bool ActivateBannerOrClaim()
    {
        ActivateBannerFocus();
        return true;
    }

    private bool ToggleGridFromGamepad()
    {
        ToggleBannerGrid();
        return true;
    }

    private bool CloseBannerGamepadLevel()
    {
        if (_bannerGrid)
        {
            ToggleBannerGrid();
            return true;
        }
        _bannerPage = false;
        RefreshCraftingStrip();
        return true;
    }

    private void ClaimBanners(int amount)
    {
        if (_repeatBanner is not { } item) return;
        if (!_cursorItem.IsEmpty && (_cursorItem.ItemId != item || _cursorItem.PrefixId != 0))
        {
            _repeatBanner = null;
            return;
        }
        amount = Math.Min(amount, Math.Min(_repeatLimit, Player.BannerClaims(item)));
        if (amount <= 0) { _repeatBanner = null; return; }
        _repeatLimit -= amount;
        if (_repeatLimit == 0) _repeatBanner = null;
        var net = Player.MainScene!.Network;
        if (net?.IsClient == true) net.RequestBanners(item, amount);
        else Player.ReceiveBanners(item, Player.TakeBanners(item, amount));
        Sound("Grab");
    }

    private void UpdateBannerPage(double delta)
    {
        if (Player.MainScene == null) return;
        if (Player.Banners.BannerRevision != _bannerRevision) RefreshCraftingStrip();
        if (_bannerNotice.Visible)
            _bannerNotice.Rotation = Mathf.Sin(Time.GetTicksMsec() % 2000 * Mathf.Pi / 1000) * Mathf.Tau * 0.035f;
        if (!_bannerPage) return;
        if (_repeatBanner != null && !Input.IsMouseButtonPressed(_repeatButton)) _repeatBanner = null;
        // Main.Draw stackSplit and BannerClaimingUI.DrawBannersList_Move at 60 Hz.
        _bannerTicks += delta * 60;
        while (_bannerTicks >= 1)
        {
            _bannerTicks--;
            if (!_bannerGrid && _bannerOffset != _bannerFocus)
            {
                _bannerOffset = Mathf.MoveToward(Mathf.Lerp(_bannerOffset, _bannerFocus, 0.03f), _bannerFocus, 0.1f);
                DrawBannerCells();
            }
            if (_repeatBanner == null) continue;
            if (++_splitCounter >= (_splitDelay - 1) * 5)
            {
                _splitDelay = Math.Max(2, _splitDelay - 1);
                _splitAttempts++;
                _splitCounter = 0;
            }
            if (--_splitCooldown > 1) continue;
            ClaimBanners(1 + Math.Max(0, _splitAttempts - 10));
            _splitCooldown = _splitDelay;
        }
    }
}
