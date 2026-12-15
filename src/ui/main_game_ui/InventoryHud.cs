using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private sealed class SlotWidget
    {
        public Control Root = null!;
        public TextureRect Bg = null!;
        public TextureRect Icon = null!;
        public Label KeyNum = null!;
        public Label Amount = null!;
        public Texture2D? Ghost;
        public string EmptyHint = "";
        public string Note = "";
        public ItemStack Stack = ItemStack.Empty;
    }

    private const float Pitch = 56 * 0.85f;
    private const float Side = 52 * 0.85f;
    private static readonly Vector2 SlotSize = new(Side, Side);
    private readonly float[] _hotbarScale = new float[10];
    private Vector2 _lastViewport;
    private Control _quickTools = null!;
    private Control _cursorVisual = null!;
    private TextureRect _cursorIcon = null!;
    private Label _cursorAmount = null!;
    private Control _tooltip = null!;
    private Label _tipText = null!;
    private Control? _hintOwner;
    private Func<string>? _hint;
    private Button _settingsButton = null!;
    private bool _hotbarLocked;


    private void BuildVanillaHud()
    {
        _hudRoot = Layer(this, "VanillaHudRoot");
        _hudRoot.TextureFilter = TextureFilterEnum.Linear;
        _topTitleLabel = Caption(_hudRoot, "TopTitle", "", 40, -3, 18);
        _topTitleLabel.Modulate = new Color(1, 1, 1, 0.9f);
        var grid = Layer(_hudRoot, "MainInventoryLayer");
        for (int i = 0; i < _mainSlots.Length; i++)
        {
            int index = i;
            var slot = CreateSlotWidget($"InvSlot_{i}", GridPosition(i), SlotSize,
                i < 10 ? "Inventory_Back9" : "Inventory_Back", i < 10 ? ((i + 1) % 10).ToString() : "");
            slot.Root.GuiInput += ev => OnMainSlotInput(index, ev);
            grid.AddChild(slot.Root);
            _mainSlots[i] = slot;
            if (i < 10) _hotbarScale[i] = i == 0 ? 1 : 0.75f;
        }

        _expandedExtrasLayer = Layer(_hudRoot, "ExpandedExtras");
        Caption(_expandedExtrasLayer, "CoinTitle", Ui(26), 495, 78, TranslationServer.GetLocale().StartsWith("zh") ? 17 : 14);
        Caption(_expandedExtrasLayer, "AmmoTitle", Ui(27), 532, 78, TranslationServer.GetLocale().StartsWith("zh") ? 17 : 14);
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            float y = Mathf.Floor(105 + 33.6f * i);
            var coin = CreateSlotWidget($"CoinSlot_{i}", new Vector2(497, y), Vector2.One * 31.2f, "Inventory_Back");
            var ammo = CreateSlotWidget($"AmmoSlot_{i}", new Vector2(534, y), Vector2.One * 31.2f, "Inventory_Back");
            coin.Root.GuiInput += ev => OnCoinOrAmmoInput(true, index, ev);
            ammo.Root.GuiInput += ev => OnCoinOrAmmoInput(false, index, ev);
            coin.EmptyHint = Ui(26);
            ammo.EmptyHint = Ui(27);
            _expandedExtrasLayer.AddChild(coin.Root);
            _expandedExtrasLayer.AddChild(ammo.Root);
            _coinSlots[i] = coin;
            _ammoSlots[i] = ammo;
        }

        _trashSlot = CreateSlotWidget("TrashSlot", new Vector2(448, 258), SlotSize, "Inventory_Back7");
        _trashSlot.Ghost = LocalAssets.Image("Trash");
        _trashSlot.EmptyHint = Tr("Main.Terraria3D.UI.TrashCan");
        _trashSlot.Root.GuiInput += OnTrashSlotInput;
        _expandedExtrasLayer.AddChild(_trashSlot.Root);

        _quickTools = Layer(_expandedExtrasLayer, "InventoryTools", 498, 244);
        var stack = ImageAction(_quickTools, "QuickStack", LocalAssets.Image("UI/ChestStack_0"), 0, 0,
            QuickStackNearby, LocalAssets.Image("UI/ChestStack_1"));
        Hint(stack, () => Tr("Main.Terraria3D.UI.QuickStackNearby"));
        var sort = ImageAction(_quickTools, "SortInventory", LocalAssets.Image("UI/Sort_0"), 36, 0,
            () => { Player.Inventory.SortStorage(); RefreshAllHud(); }, LocalAssets.Image("UI/Sort_1"));
        Hint(sort, () => Tr("Main.GameUI.SortInventory"));
        TextureButton hotbarLock = null!;
        hotbarLock = ImageAction(_expandedExtrasLayer, "HotbarLock", Frame("Lock_1", 2, 1, 0), 1, 22, ToggleLock);
        void ToggleLock()
        {
            _hotbarLocked = !_hotbarLocked;
            hotbarLock.TextureNormal = Frame(_hotbarLocked ? "Lock_0" : "Lock_1", 2, 1, 0);
        }
        hotbarLock.Size = new Vector2(17, 17);
        Hint(hotbarLock, () => Ui(_hotbarLocked ? 6 : 5));

        BuildInventoryTools();
        BuildEquipment();
        BuildCrafting();
        _settingsButton = TextAction(_expandedExtrasLayer, "VanillaSettingsButton", Ui(62), OpenSettings, 43);
        _cursorVisual = Layer(_hudRoot, "CursorHeldItem");
        _cursorVisual.ZIndex = 30;
        _cursorIcon = Picture(_cursorVisual, "HeldIcon", null);
        _cursorAmount = Caption(_cursorVisual, "HeldAmount", "", 0, 17, 18);
        _tooltip = Layer(_hudRoot, "Tooltip");
        _tooltip.ZIndex = 32;
        _tooltip.Visible = false;
        var bg = new NinePatchRect
        {
            Texture = LocalAssets.Image("UI/PanelBackground"), MouseFilter = MouseFilterEnum.Ignore,
            PatchMarginLeft = 12, PatchMarginRight = 12, PatchMarginTop = 12, PatchMarginBottom = 12,
            Modulate = new Color("101735dc"),
        };
        _tooltip.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _tipText = Caption(_tooltip, "TooltipText", "", 13, 7, 18);
    }

    private void QuickStackNearby()
    {
        foreach (var node in GetTree().GetNodesInGroup("placed_chest"))
            if (node is PlacedChest chest && Player.GlobalPosition.DistanceTo(chest.GlobalPosition) <= 6.5f)
                chest.QuickStack(Player.Inventory);
        RefreshAllHud();
    }

    private void LayoutHud()
    {
        _lastViewport = GetViewportRect().Size;
        float fit = Math.Min(_lastViewport.X / 1024f, _lastViewport.Y / 850f);
        float scale = Math.Min(fit, Math.Clamp(_lastViewport.Y / 982f, 0.78f, 3f) * GameSettings.UiScale);
        if (scale <= 0) return;
        _hudRoot.Scale = Vector2.One * scale;
        _hudRoot.Size = (_lastViewport / scale).Round();
        Hearts.Scale = Stars.Scale = _hudRoot.Scale;
        Hearts.Position = new Vector2(_lastViewport.X - 281 * scale, 30 * scale).Round();
        Stars.Position = new Vector2(_lastViewport.X - 27 * scale, 40 * scale).Round();
        _settingsButton.Position = new Vector2(_hudRoot.Size.X - _settingsButton.Size.X - 66, _hudRoot.Size.Y - 64);
        _dialog.Position = new Vector2(Mathf.Floor((_hudRoot.Size.X - 500) * 0.5f), 100);
        _minimap.LayoutMap(PlayerInventoryOpen);
        PositionSettings();
        LayoutEquipment();
        LayoutCrafting();
    }

    private static Vector2 GridPosition(int i) => new Vector2(20 + i % 10 * Pitch, 20 + i / 10 * Pitch).Floor();

    private SlotWidget CreateSlotWidget(string name, Vector2 pos, Vector2 size, string backTexName, string keyNum = "")
    {
        var root = new Control
        {
            Name = name, Position = pos, Size = size, MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        var bg = Picture(root, "Bg", LocalAssets.Image(backTexName));
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bg.Modulate = new Color(1, 1, 1, 0.82f);
        var slot = new SlotWidget
        {
            Root = root, Bg = bg, Icon = Picture(root, "Icon", null),
            KeyNum = Caption(root, "KeyNum", keyNum, 5, 0, 16),
            Amount = Caption(root, "Amount", "", 6, 25, 18),
        };
        Hint(root, () => DescribeSlot(slot));
        return slot;
    }

    private void Hint(Control control, Func<string> message)
    {
        control.MouseEntered += () => { _hintOwner = control; _hint = message; };
        control.MouseExited += () =>
        {
            if (_hintOwner != control) return;
            _hintOwner = null;
            _hint = null;
        };
    }

    private string DescribeSlot(SlotWidget slot)
    {
        var stack = slot.Stack;
        if (stack.IsEmpty) return slot.EmptyHint;
        var data = stack.Type;
        var text = new List<string> { ItemPrefix.FormatItemName(stack.ItemId!, stack.PrefixId) + (stack.Amount > 1 ? $" ({stack.Amount})" : "") };
        var prefix = ItemPrefix.Get(stack.PrefixId);
        if (data is { Damage: > 0 })
        {
            int dmg = Math.Max(1, Mathf.RoundToInt(data.Damage * (prefix?.DamageMult ?? 1f)));
            text.Add($"{dmg} " + Tr("Main.Terraria3D.UI.Damage"));
        }
        if (data is { Defense: > 0 }) text.Add($"{data.Defense} " + Ui(10));
        if (prefix is { DefenseBonus: > 0 }) text.Add($"+{prefix.DefenseBonus} " + Ui(10));
        if (data?.Category == ItemCategory.Accessory) text.Add(Tr("Main.Terraria3D.UI.Equippable"));
        string key = $"Items.ItemTooltip.{stack.ItemId}";
        string description = Tr(key);
        if (description == key)
        {
            string customKey = $"Main.Terraria3D.ItemTooltip.{stack.ItemId}";
            string custom = Tr(customKey);
            description = custom == customKey ? string.Empty : custom;
        }
        if (!string.IsNullOrEmpty(description) && !description.Contains('{')) text.Add(description);
        if (slot.Note.Length > 0) text.Add(slot.Note);
        else if (ShopOpen && Trade.SellPrice(stack) > 0) text.Add(string.Format(Tr("Main.Terraria3D.UI.SellPrice"), Money(Trade.SellPrice(stack))));
        return string.Join("\n", text);
    }

    private void UpdateHover()
    {
        var cursor = GetViewport().GetMousePosition() / _hudRoot.Scale;
        _cursorVisual.Position = cursor + new Vector2(10, 10);
        _tooltip.Visible = false;
        if (!GameSettings.ShowTips || !PlayerInventoryOpen || _settingsModal.Visible || _minimap.FullscreenOpen ||
            _hint == null || !GodotObject.IsInstanceValid(_hintOwner) || !_hintOwner!.IsVisibleInTree() ||
            !_hintOwner.GetGlobalRect().HasPoint(GetViewport().GetMousePosition())) return;
        string tip = _hint();
        if (string.IsNullOrWhiteSpace(tip)) return;
        _tipText.Text = tip;
        _tipText.ResetSize();
        _tooltip.Size = _tipText.GetCombinedMinimumSize() + new Vector2(26, 14);
        _tooltip.Position = (cursor + new Vector2(_cursorItem.IsEmpty ? 14 : 52, 17))
            .Clamp(Vector2.Zero, (_hudRoot.Size - _tooltip.Size - Vector2.One * 6).Max(Vector2.Zero)).Round();
        _tooltip.Visible = true;
    }

    private static void SizeIcon(TextureRect icon, float side, float limit = 32)
    {
        if (icon.Texture == null) return;
        var pixels = icon.Texture.GetSize();
        float shrink = Math.Min(1f, limit / Math.Max(pixels.X, pixels.Y));
        icon.Size = (pixels * (side / 52f * shrink)).Round();
        icon.Position = ((Vector2.One * side - icon.Size) * 0.5f).Round();
    }

    private static void BindStack(SlotWidget sw, ItemStack stack)
    {
        sw.Stack = stack;
        sw.Icon.Texture = stack.IsEmpty ? sw.Ghost : ItemArt.Icon(stack.ItemId!);
        sw.Icon.Modulate = new Color(1, 1, 1, stack.IsEmpty ? 0.36f : 1f);
        sw.Amount.Text = stack.Amount > 1 ? stack.Amount.ToString() : "";
        LayoutContents(sw);
    }

    private static void LayoutContents(SlotWidget slot)
    {
        float side = slot.Root.Size.X;
        float factor = side / 52f;
        SizeIcon(slot.Icon, side);
        slot.KeyNum.Position = new Vector2(6 * factor, -1);
        slot.KeyNum.Scale = Vector2.One * factor;
        slot.Amount.Position = new Vector2(8 * factor, 28 * factor).Floor();
        slot.Amount.Scale = Vector2.One * Math.Max(0.76f, factor);
    }

    private bool _barSettled;
    private void AnimateHotbar(float delta)
    {
        if (_barSettled) return;
        _barSettled = true;
        int x = 20;
        for (int i = 0; i < _hotbarScale.Length; i++)
        {
            var slot = _mainSlots[i];
            bool current = i == Player.Inventory.SelectedIndex;
            float target = current ? 1 : 0.75f;
            float factor = _hotbarScale[i] = Mathf.MoveToward(_hotbarScale[i], target, delta * 3);
            _barSettled &= Mathf.IsEqualApprox(factor, target);
            int side = (int)(factor * 52);
            slot.Root.Size = Vector2.One * side;
            slot.Root.Position = new Vector2(x, (int)(20 + 22 * (1 - factor)));
            slot.Bg.Texture = LocalAssets.Image(current ? "Inventory_Back14" : "Inventory_Back");
            slot.Bg.Modulate = new Color(1, 1, 1, current ? 1f : 0.72f);
            LayoutContents(slot);
            x += side + 4;
        }
    }

    public void RefreshAllHud()
    {
        if (Player == null) return;
        var inv = Player.Inventory;
        var selectedStack = inv.SelectedItem;
        string? selected = selectedStack?.ItemId;
        _topTitleLabel.Text = PlayerInventoryOpen ? Ui(4) : selected == null ? "" : ItemPrefix.FormatItemName(selected, selectedStack!.PrefixId);
        _topTitleLabel.HorizontalAlignment = PlayerInventoryOpen ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        _topTitleLabel.Position = new Vector2(PlayerInventoryOpen ? 40 : 16, -4);
        _topTitleLabel.Size = new Vector2(440, 26);
        for (int i = 0; i < (PlayerInventoryOpen ? _mainSlots.Length : 10); i++)
        {
            var cell = _mainSlots[i];
            if (i < 10)
            {
                cell.Root.MouseFilter = PlayerInventoryOpen || !_hotbarLocked ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
                if (PlayerInventoryOpen)
                {
                    cell.Root.Position = GridPosition(i);
                    cell.Root.Size = SlotSize;
                    cell.Bg.Texture = LocalAssets.Image("Inventory_Back9");
                    cell.Bg.Modulate = new Color(1, 1, 1, 0.82f);
                }
            }
            BindStack(cell, inv.Main[i]);
        }
        _barSettled = false;
        if (PlayerInventoryOpen)
        {
            for (int i = 0; i < 4; i++)
            {
                BindStack(_coinSlots[i], inv.Coins[i]);
                BindStack(_ammoSlots[i], inv.Ammo[i]);
            }
            _quickTools.Visible = !HasStoragePanel;
            _trashSlot.Root.Position = new Vector2(448, HasStoragePanel ? 430 : 258);
            BindStack(_trashSlot, inv.Trash);
            RefreshEquipment();
            if (_openChest != null)
            {
                for (int i = 0; i < _chestSlots.Length; i++) BindStack(_chestSlots[i], _openChest.Slots[i]);
            }
            RefreshShop();
            RefreshCraftingStrip();
            if (ReforgeOpen) RefreshReforge();
        }
        else AnimateHotbar(0);
        _cursorVisual.Visible = PlayerInventoryOpen && !_cursorItem.IsEmpty;
        if (_cursorVisual.Visible)
        {
            _cursorIcon.Texture = ItemArt.Icon(_cursorItem.ItemId!);
            SizeIcon(_cursorIcon, 48);
            _cursorAmount.Text = _cursorItem.Amount > 1 ? _cursorItem.Amount.ToString() : "";
        }
        _lastOpenState = PlayerInventoryOpen;
        _lastStateHash = ComputeHudHash();
    }

}
