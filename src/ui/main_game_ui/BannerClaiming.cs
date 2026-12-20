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
    private int _bannerRevision, _bannerFocus, _bannerStart, _bannerColumns;
    private float _bannerOffset;
    private string? _repeatBanner;
    private int _repeatLimit, _splitCooldown, _splitDelay, _splitCounter, _splitAttempts;
    private double _bannerTicks;
    private MouseButton _repeatButton;

    private static Texture2D BannerImage(string name) =>
        GD.Load<Texture2D>("res://src/ui/main_game_ui/banner_claim/" + name + ".png");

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
            Color = Color.Color8(255, 231, 69), Position = new Vector2(2, 33), Size = new Vector2(32, 4),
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
        _bannerStart = Math.Clamp(_bannerStart, 0, Math.Max(0, _claimable.Count - capacity));
        _bannerUp.Visible = _bannerGrid && _bannerStart > 0;
        _bannerDown.Visible = _bannerGrid && _bannerStart + capacity < _claimable.Count;
        _bannerUp.Position = new Vector2(290, 342) - _strip.Position;
        _bannerDown.Position = _bannerUp.Position + new Vector2(0, 20);
        int first = _bannerGrid ? _bannerStart : Math.Max(0, (int)_bannerOffset - Radius);
        int count = Math.Min(_claimable.Count - first, _bannerGrid ? capacity : Radius * 2 + 1);
        while (_bannerCells.Count < count)
        {
            var cell = CreateSlotWidget($"BannerClaim_{_bannerCells.Count}", Vector2.Zero, SlotSize, "Inventory_Back4");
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

    private void SetBannerBackground(SlotWidget cell)
    {
        bool selected = !_bannerGrid && cell.Root.Size.X == 52;
        cell.Bg.Texture = selected ? LocalAssets.Image("Inventory_Back14")
            : BannerImage(Player.Banners.NewBanners.Contains(cell.Stack.ItemId!) ? "Inventory_Back15" : "Inventory_Back2");
        cell.Bg.Modulate = selected ? Colors.White : new Color(1, 1, 1, 0.82f);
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
