using System;
using Godot;
using Terraria3D.items;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Goblin Tinkerer's vanilla-style reforging panel: place a weapon, tool or accessory in the
/// single slot, pay the copper fee, and roll a new modifier/prefix (Legendary, Warding, etc.).
/// </summary>
public partial class MainGameUi
{
    private Control _reforge = null!;
    private SlotWidget _reforgeSlot = null!;
    private ItemStack _reforgeItem = ItemStack.Empty;
    private Label _reforgeName = null!;
    private Label _reforgeInfo = null!;
    private Label _reforgeStatus = null!;

    public bool ReforgeOpen => _reforge?.Visible == true;
    public ItemStack ReforgeItem => _reforgeItem;
    public bool ReforgeHasItem => !_reforgeItem.IsEmpty;
    public string ReforgeItemId => _reforgeItem.ItemId ?? string.Empty;
    public int ReforgeItemPrefixId => _reforgeItem.PrefixId;

    private void BuildReforgeUi()
    {
        _reforge = Layer(_hudRoot, "GoblinReforge", 68, 274);
        _reforge.Visible = false;
        _reforge.ZIndex = 9;

        Panel(_reforge, "ReforgeBack", new Rect2(0, 0, 360, 190), new Color("253463f2"));
        Caption(_reforge, "ReforgeTitle", Tr("Main.Terraria3D.Reforge.Title"), 16, 8, 18);

        _reforgeSlot = CreateSlotWidget("ReforgeSlot", new Vector2(18, 44), new Vector2(48, 48), "Inventory_Back6");
        _reforgeSlot.EmptyHint = Tr("Main.Terraria3D.Reforge.PlaceItemHint");
        _reforgeSlot.Root.GuiInput += OnReforgeSlotInput;
        _reforge.AddChild(_reforgeSlot.Root);

        _reforgeName = Caption(_reforge, "ReforgeName", "", 78, 40, 17);
        _reforgeName.Size = new Vector2(268, 24);
        _reforgeName.ClipText = true;
        _reforgeInfo = Caption(_reforge, "ReforgeInfo", "", 78, 66, 14);
        _reforgeInfo.Size = new Vector2(272, 42);
        _reforgeInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _reforgeStatus = Caption(_reforge, "ReforgeStatus", "", 78, 108, 14, 2, new Color("9fe8a8"));
        _reforgeStatus.Size = new Vector2(272, 22);
        _reforgeStatus.ClipText = true;

        var reforgeButton = TerrariaUiKit.CreateBigPanelButton("ReforgeButton", Ui(19), 17);
        reforgeButton.Position = new Vector2(18, 136);
        reforgeButton.Size = new Vector2(156, 44);
        reforgeButton.Pressed += OnReforgePressed;
        _reforge.AddChild(reforgeButton);

        var closeButton = TerrariaUiKit.CreateBigPanelButton("CloseReforgeButton", Ui(52), 17);
        closeButton.Position = new Vector2(186, 136);
        closeButton.Size = new Vector2(156, 44);
        closeButton.Pressed += CloseReforge;
        _reforge.AddChild(closeButton);
    }

    private void OpenReforgePanel()
    {
        if (_talkingTo?.TypeId != "GoblinTinkerer") return;
        _dialog.Visible = false;
        _reforge.Visible = true;
        _reforgeStatus.Text = "";
        SetPlayerInventoryOpen(true);
        RefreshReforge();
        SyncMouseMode();
    }

    private void CloseReforge()
    {
        CloseConversation();
    }

    private void OnReforgeSlotInput(InputEvent ev)
    {
        if (!ReforgeOpen || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) return;
        GetViewport().SetInputAsHandled();
        if (_cursorItem.IsEmpty && _reforgeItem.IsEmpty) return;
        (_cursorItem, _reforgeItem) = (_reforgeItem, _cursorItem);
        Sound("Grab");
        _reforgeStatus.Text = "";
        RefreshAllHud();
        RefreshReforge();
    }

    private void OnReforgePressed()
    {
        if (_reforgeItem.IsEmpty || _reforgeItem.Type == null)
        {
            _reforgeStatus.AddThemeColorOverride("font_color", new Color("ff8f8f"));
            _reforgeStatus.Text = Tr("Main.Terraria3D.Reforge.Status.PlaceItem");
            return;
        }
        if (!ItemPrefix.CanReforge(_reforgeItem.Type))
        {
            _reforgeStatus.AddThemeColorOverride("font_color", new Color("ff8f8f"));
            _reforgeStatus.Text = Tr("Main.Terraria3D.Reforge.Status.InvalidItem");
            return;
        }
        if (Player.TotalCopperCoins < ItemPrefix.ReforgeCostCopper)
        {
            _reforgeStatus.AddThemeColorOverride("font_color", new Color("ff8f8f"));
            _reforgeStatus.Text = Tr("Main.Terraria3D.Reforge.Status.NoCopper");
            return;
        }

        int rolled = Player.ReforgeStack(_reforgeItem, requireCoins: true);
        if (rolled <= 0)
        {
            _reforgeStatus.AddThemeColorOverride("font_color", new Color("ff8f8f"));
            _reforgeStatus.Text = Tr("Main.Terraria3D.Reforge.Status.Failed");
            return;
        }
        _reforgeStatus.AddThemeColorOverride("font_color", new Color("9fe8a8"));
        _reforgeStatus.Text = Tr("Main.Terraria3D.Reforge.Status.Success") + "  " +
            ItemPrefix.FormatItemName(_reforgeItem.ItemId!, _reforgeItem.PrefixId);
        Sound("Menu_Tick");
        RefreshAllHud();
        RefreshReforge();
    }

    private void RefreshReforge()
    {
        if (_reforge == null || _reforgeSlot == null) return;
        BindStack(_reforgeSlot, _reforgeItem);
        var prefix = ItemPrefix.Get(_reforgeItem.PrefixId);
        _reforgeName.Text = _reforgeItem.IsEmpty
            ? Tr("Main.Terraria3D.Reforge.Empty")
            : ItemPrefix.FormatItemName(_reforgeItem.ItemId!, _reforgeItem.PrefixId);

        float dmgMult = prefix?.DamageMult ?? 1f;
        float speed = prefix?.SpeedBonus ?? 0f;
        int def = prefix?.DefenseBonus ?? 0;
        int mana = prefix?.ManaBonus ?? 0;
        var details = new System.Collections.Generic.List<string>();
        if (!_reforgeItem.IsEmpty && _reforgeItem.Type is { Damage: > 0 } t)
            details.Add($"{Tr("Main.Terraria3D.Reforge.Damage")} {Math.Max(1, Mathf.RoundToInt(t.Damage * dmgMult))}");
        if (speed > 0) details.Add($"{Tr("Main.Terraria3D.Reforge.Speed")} +{speed:P0}");
        if (def > 0) details.Add($"{Tr("Main.Terraria3D.Reforge.Defense")} +{def}");
        if (mana > 0) details.Add($"{Tr("Main.Terraria3D.Reforge.Mana")} +{mana}");
        string detailText = details.Count > 0 ? "\n" + string.Join("  ", details) : "";
        _reforgeInfo.Text = $"{Tr("Main.Terraria3D.Reforge.Cost")} 50 {Ui(18)}   {Tr("Main.Terraria3D.Reforge.Held")} {Money(Player.TotalCopperCoins)}{detailText}";
    }

    private void ReturnReforgeItemToPlayer()
    {
        if (_reforgeItem.IsEmpty || Player == null) return;
        var item = _reforgeItem;
        _reforgeItem = ItemStack.Empty;
        int left = Player.Inventory.AddItem(item.ItemId!, item.Amount, item.PrefixId);
        if (left > 0)
        {
            if (!_cursorItem.IsEmpty) Player.Inventory.StowHeld();
            if (_cursorItem.IsEmpty)
                _cursorItem = new ItemStack(item.ItemId!, left, item.PrefixId);
            else
            {
                // Preserve the stack in the panel rather than deleting it if both the bag and hand are full.
                _reforgeItem = new ItemStack(item.ItemId!, left, item.PrefixId);
                GD.PushWarning("[Reforge] Inventory full; item kept in reforge slot.");
            }
        }
        RefreshReforge();
    }
}
