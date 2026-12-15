using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Npc? _talkingTo;
    private TextureRect _chatBubble = null!;
    private Label _npcHover = null!;
    private Control _dialog = null!;
    private TextureRect _portrait = null!;
    private Label _speaker = null!;
    private Label _speech = null!;
    private HBoxContainer _dialogActions = null!;
    private int _helpIndex;
    private bool _guideSearch;
    private Control _shop = null!;
    private readonly Label[] _purseAmounts = new Label[4];
    private readonly SlotWidget[] _shopSlots = new SlotWidget[40];
    private readonly List<(ItemStack Item, long Price)> _buyback = [];
    private static readonly int[] Advice = [177, 178, 179, 181, 183, 184, 185, 188];
    // The merchant sells the subset of his starting goods implemented by this project.
    private static readonly string[] MerchantStock =
    [
        "IronAnvil", "CopperPickaxe", "CopperAxe", "Torch",
        "LesserHealingPotion", "LesserManaPotion", "WoodenArrow",
    ];

    public bool IsTalking => _talkingTo != null;
    public bool ShopOpen => _shop?.Visible == true;
    public bool BlocksWorldInput => PlayerInventoryOpen || IsTalking || ReforgeOpen || _settingsModal?.Visible == true || _minimap?.FullscreenOpen == true || _journeyMenu?.Visible == true;
    public bool BlocksMovement => _dialog?.Visible == true || ReforgeOpen || _settingsModal?.Visible == true || _minimap?.FullscreenOpen == true || _journeyMenu?.Visible == true;
    private bool HasStoragePanel => _openChest != null || ShopOpen || ReforgeOpen;

    private void BuildTownUi()
    {
        _chatBubble = Picture(_hudRoot, "TalkIndicator", LocalAssets.Image("Chat"));
        _npcHover = Caption(_chatBubble, "NpcStatus", "", 0, 0, 17);
        _chatBubble.Visible = false;

        _dialog = Layer(_hudRoot, "NpcChat");
        _dialog.Visible = false;
        _dialog.MouseFilter = MouseFilterEnum.Stop;
        var panel = new NinePatchRect
        {
            Name = "ChatBack", TextureFilter = TextureFilterEnum.Nearest, Texture = LocalAssets.Image("Chat_Back"),
            PatchMarginLeft = 12, PatchMarginRight = 12, PatchMarginTop = 12, PatchMarginBottom = 30,
            MouseFilter = MouseFilterEnum.Ignore, SelfModulate = new Color(1, 1, 1, 200f / 255f),
        };
        _dialog.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var frame = Picture(_dialog, "PortraitFrame", LocalAssets.Image("TownNPCs/Portraits/Portrait_Window"), -118, 6);
        frame.SelfModulate = new Color(1, 1, 1, 0.8f);
        _portrait = Picture(frame, "Portrait", null, -44, -44);
        _portrait.Size = new Vector2(200, 200);
        _speaker = Caption(frame, "NpcName", "", -24, 96, 19);
        _speaker.Size = new Vector2(160, 24);
        _speaker.HorizontalAlignment = HorizontalAlignment.Center;
        _speech = Caption(_dialog, "Speech", "", 20, 13, 18);
        _speech.Size = new Vector2(460, 30);
        _speech.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _speech.AddThemeConstantOverride("line_spacing", 4);
        _dialogActions = new HBoxContainer { Name = "Actions", MouseFilter = MouseFilterEnum.Ignore };
        _dialogActions.AddThemeConstantOverride("separation", 30);
        _dialog.AddChild(_dialogActions);
        BuildShop();
        BuildReforgeUi();
    }

    private Vector2 PointerPosition() => Input.MouseMode == Input.MouseModeEnum.Captured
        ? GetViewportRect().Size * 0.5f : GetViewport().GetMousePosition();

    public bool TryTalkAt(Vector2 point)
    {
        if (IsTalking || !_cursorItem.IsEmpty || _settingsModal.Visible || _minimap.FullscreenOpen) return false;
        var npc = Player.NpcAtScreenPoint(point);
        if (npc == null) return false;
        if (PlayerInventoryOpen) SetPlayerInventoryOpen(false);
        Sound("Menu_Open");
        _talkingTo = npc;
        npc.Talking = true;
        _chatBubble.Visible = false;
        _dialog.Visible = true;
        _portrait.Texture = LocalAssets.Image($"TownNPCs/Portraits/Portrait_{npc.TypeId}");
        _speaker.Text = npc.GivenName;
        foreach (Node child in _dialogActions.GetChildren())
        {
            _dialogActions.RemoveChild(child);
            child.QueueFree();
        }
        DialogAction("Close", Ui(52), CloseConversation);
        switch (npc.TypeId)
        {
            case "Guide":
                DialogAction("Help", Ui(51), () => Say(DialogLine(Advice[_helpIndex++ % Advice.Length])));
                DialogAction("Craft", Ui(25), OpenGuideCrafting);
                Say(DialogLine(174));
                break;
            case "Merchant":
                DialogAction("Shop", Ui(28), OpenMerchantShop);
                Say(DialogLine(12));
                break;
            case "Nurse":
                DialogAction("Heal", Ui(54) + (Player.NurseCost > 0 ? " " + Money(Player.NurseCost) : ""), Heal);
                Say(DialogLine(Player.NurseCost > 0 ? 42 : 25));
                break;
            case "GoblinTinkerer":
                DialogAction("Reforge", Ui(19), OpenReforgePanel);
                Say(Tr("Main.Terraria3D.Goblin.ReforgeIntro"));
                break;
        }
        DialogAction("Housing", Ui(7) + (npc.HasMovedIn ? "" : " !"), HousingAdvice);
        SyncMouseMode();
        return true;
    }

    private void DialogAction(string name, string text, Action action)
    {
        var button = TextAction(_dialogActions, name, text, action, 17, new Color("ffe77f"), Colors.White);
        button.MouseEntered += () => button.AddThemeColorOverride("font_outline_color", Colors.Brown);
        button.MouseExited += () => button.RemoveThemeColorOverride("font_outline_color");
    }

    private string DialogLine(int id) => Tr($"Legacy.LegacyDialog.{id}")
        .Replace("{PlayerName}", Player.PlayerName).Replace("{InventoryKey}", "Esc");

    private void Say(string line)
    {
        _speech.Text = line;
        int lines = Math.Max(1, _speech.GetLineCount());
        float height = Math.Max(30 * lines, _speech.GetMinimumSize().Y);
        _speech.Size = new Vector2(460, height);
        _dialog.Size = new Vector2(500, 60 + height);
        _dialog.Position = new Vector2(Mathf.Floor((_hudRoot.Size.X - 500) * 0.5f), 100);
        _dialogActions.Position = new Vector2(30, _dialog.Size.Y - 32);
    }

    private void HousingAdvice()
    {
        if (_talkingTo == null) return;
        if (!_talkingTo.HasMovedIn && Player?.MainScene != null && Player.MainScene.CheckHousingNear(Player.GlobalPosition))
            _talkingTo.HasMovedIn = true;
        var mood = $"Town.TownNPCMood_{_talkingTo.TypeId}.NoHome";
        Say(_talkingTo.HasMovedIn ? Tr("Main.Terraria3D.Goblin.HousingGood") :
            Tr(mood) + "\n" + Tr("Town.HousingText.HousingRequirements"));
    }

    private void Heal()
    {
        if (Player.NurseCost == 0) Say(DialogLine(45));
        else if (Player.HealAtNurse()) Say(DialogLine(36));
        else Say(Tr("Main.Terraria3D.Goblin.NotEnoughMoney"));
    }

    private void EndConversation()
    {
        if (GodotObject.IsInstanceValid(_talkingTo)) _talkingTo!.Talking = false;
        _talkingTo = null;
        _shop.Visible = false;
        _dialog.Visible = false;
        if (_reforge != null)
        {
            ReturnReforgeItemToPlayer();
            _reforge.Visible = false;
        }
        _guideSearch = false;
        _buyback.Clear();
    }

    private void CloseConversation()
    {
        if (PlayerInventoryOpen) SetPlayerInventoryOpen(false);
        else
        {
            EndConversation();
            SyncMouseMode();
        }
    }

    private void SyncMouseMode()
    {
        Input.MouseMode = BlocksWorldInput ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        Crosshair.Visible = !BlocksWorldInput && GameSettings.ShowCrosshair;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || _chatBubble == null) return;
        if (_talkingTo != null)
        {
            if (!Player.CanTalkTo(_talkingTo)) CloseConversation();
            return;
        }
        _chatBubble.Visible = false;
        if (BlocksMovement || !_cursorItem.IsEmpty) return;
        var point = PointerPosition();
        if (PlayerInventoryOpen && GetViewport().GuiGetHoveredControl() is { } hovered && _hudRoot.IsAncestorOf(hovered))
            return;
        var npc = Player.NpcAtScreenPoint(point);
        if (npc == null) return;
        var camera = GetViewport().GetCamera3D();
        if (camera == null) return;
        var head = camera.UnprojectPosition(npc.GlobalPosition + Vector3.Up) / _hudRoot.Scale;
        _chatBubble.Position = (head + new Vector2(-2, -30)).Round();
        _chatBubble.Visible = true;
        _npcHover.Position = point / _hudRoot.Scale - _chatBubble.Position + new Vector2(14, 14);
        _npcHover.Text = $"{npc.GivenName}  {npc.Health.CurrentHealth}/{npc.Health.MaxHealth}";
    }

    // An inventory overlay frees the pointer. Real slot controls consume clicks first.
    public override void _UnhandledInput(InputEvent ev)
    {
        if (PlayerInventoryOpen && ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } button
            && TryTalkAt(button.Position))
            GetViewport().SetInputAsHandled();
    }

    private static string Money(long amount)
    {
        var parts = new List<string>();
        foreach (var (value, key) in new[] { (1_000_000, 15), (10_000, 16), (100, 17), (1, 18) })
        {
            long count = amount / value;
            if (count > 0 || (value == 1 && parts.Count == 0)) parts.Add($"{count} {Ui(key)}");
            amount %= value;
        }
        return string.Join(" ", parts);
    }

    private void BuildShop()
    {
        _shop = Layer(_hudRoot, "MerchantShop", 73, 258);
        _shop.Visible = false;
        Caption(_shop, "ShopTitle", Ui(28), 431, -2, 19);
        // The project currently spends carried coins, not vanilla bank savings.
        var purse = Layer(_shop, "Purse", 431, 38);
        Caption(purse, "Coins", Ui(26), 0, 0, 17);
        for (int i = 0; i < _purseAmounts.Length; i++)
        {
            var coin = Picture(purse, $"Coin_{i}", LocalAssets.Image($"Item_{74 - i}"));
            coin.Position = (new Vector2(11 + 24 * i, 36) - coin.Size / 2).Round();
            _purseAmounts[i] = Caption(purse, $"Value_{i}", "", i * 24, 34, 15);
        }
        var mood = Picture(_shop, "PriceModifier", Frame("UI/NPCHappiness", 4, 1, 1));
        mood.Position = (new Vector2(443, 108) - mood.Size / 2).Round();
        Caption(_shop, "PriceRate", "100%", 457, 98, 18);
        for (int i = 0; i < _shopSlots.Length; i++)
        {
            int index = i;
            var cell = CreateSlotWidget($"ShopSlot_{i}", new Vector2(i % 10 * 42.28f, i / 10 * 42.28f).Floor(),
                new Vector2(39, 39), "Inventory_Back6");
            cell.Root.GuiInput += ev => ShopInput(index, ev);
            _shop.AddChild(cell.Root);
            _shopSlots[i] = cell;
        }
    }

    private void OpenMerchantShop()
    {
        if (_talkingTo?.TypeId != "Merchant") return;
        _dialog.Visible = false;
        _shop.Visible = true;
        SetPlayerInventoryOpen(true);
    }

    private (ItemStack Item, long Price) ShopEntry(int index)
    {
        if (index < MerchantStock.Length)
        {
            string id = MerchantStock[index];
            return (new ItemStack(id, 1), Trade.BuyPrice(id));
        }
        int buyback = index - MerchantStock.Length;
        return buyback < _buyback.Count ? _buyback[buyback] : (ItemStack.Empty, 0);
    }

    private void RefreshShop()
    {
        if (!ShopOpen) return;
        for (int i = 0; i < _shopSlots.Length; i++)
        {
            var (item, price) = ShopEntry(i);
            BindStack(_shopSlots[i], item);
            _shopSlots[i].ShopPrice = item.IsEmpty ? null : price;
        }
        long copper = Player.TotalCopperCoins;
        for (int i = _purseAmounts.Length - 1; i >= 0; i--)
        {
            _purseAmounts[i].Text = (i == 0 ? copper : copper % 100).ToString();
            copper /= 100;
        }
    }

    private void ShopInput(int index, InputEvent ev)
    {
        if (!ShopOpen || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } mouse)
            return;
        GetViewport().SetInputAsHandled();
        var (item, price) = ShopEntry(index);
        if (!_cursorItem.IsEmpty && (_cursorItem.ItemId != item.ItemId || item.IsEmpty))
        {
            if (mouse.ButtonIndex == MouseButton.Left && Sell(_cursorItem)) _cursorItem = ItemStack.Empty;
        }
        else if (!item.IsEmpty && price > 0 && Player.TotalCopperCoins >= price)
        {
            // Normal purchases follow the pointer. Shift-click buys straight into storage.
            if (mouse.ShiftPressed)
            {
                if (!Player.Inventory.CanAdd(item.ItemId!, item.Amount)) return;
                if (!Player.Inventory.SpendCopperValue(price)) return;
                Player.Inventory.AddItem(item.ItemId!, item.Amount);
            }
            else
            {
                if (_cursorItem.Amount + item.Amount > item.MaxStack || !Player.Inventory.SpendCopperValue(price)) return;
                _cursorItem = new ItemStack(item.ItemId!, _cursorItem.Amount + item.Amount);
            }
            if (index >= MerchantStock.Length) _buyback.RemoveAt(index - MerchantStock.Length);
        }
        RefreshAllHud();
    }

    private bool Sell(ItemStack item)
    {
        long price = Trade.SellPrice(item);
        if (price <= 0 || _buyback.Count + MerchantStock.Length >= _shopSlots.Length) return false;
        _buyback.Add((new ItemStack(item.ItemId!, item.Amount), price));
        Player.Inventory.SetTotalCopperValue(Player.TotalCopperCoins + price);
        return true;
    }
}
