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
        public long? ShopPrice;
        public bool ShopCurrencyIsMedals;
        public ItemStack Stack = ItemStack.Empty;
        /// <summary>Hotbar lightColor alpha: (75 + 150 * hotbarScale) / 255; 1 for inventory slots.</summary>
        public float LightAlpha = 1f;
    }

    private const float Pitch = 56 * 0.85f;
    private const float Side = 52 * 0.85f;
    private static readonly Vector2 SlotSize = new(Side, Side);
    private readonly float[] _hotbarScale = new float[10];
    private Vector2 _lastViewport;
    private Control _quickTools = null!;
    private TextureButton _quickStackButton = null!;
    private TextureButton _sortInventoryButton = null!;
    private Control _cursorVisual = null!;
    private TextureRect _cursorIcon = null!;
    private Label _cursorAmount = null!;
    private float _cursorAlpha;
    private int _cursorColorDirection = 1;
    private float _cursorPulseTicks;
    private float _invAlpha = 1f;
    private float _invDir = 1f;
    private float _invPulseTicks;
    private int _inventoryBackByte = 220;
    private int _lastInventoryByte = -1;
    private Control _tooltip = null!;
    private NinePatchRect _tooltipBackground = null!;
    private Label _tipText = null!;
    private Label _tipName = null!;
    private Label _tipBonus = null!;
    private Label _tipPenalty = null!;
    private Label _tipPrice = null!;
    private int _tipRarity;
    private double _tipRarityTime;
    private SlotWidget? _hintSlot;
    private readonly HashSet<string> _materials = new();
    private (string Body, PrefixInfo? Prefix, long? Price, bool Buying, string Locale, bool MedalCurrency, string? ItemId) _lastTip;
    private Control? _hintOwner;
    private Vector2 _hintPointer;
    private Func<string>? _hint;
    private Button _settingsButton = null!;
    private float _settingsNativeScale = 0.8f;
    private float _settingsTextRatio = 1f;
    private bool _settingsHovered;
    private Vector2 _settingsAnchorVirtual;
    private bool _hotbarLocked;


    private static AtlasTexture? LockFrame(string sheet, int frame, Rect2I content)
    {
        var texture = LocalAssets.Image(sheet);
        if (texture == null) return null;
        return new AtlasTexture
        {
            Atlas = texture,
            Region = new Rect2(frame * 25 + content.Position.X, content.Position.Y, content.Size.X, content.Size.Y),
            FilterClip = true,
        };
    }

    private void BuildVanillaInventoryColumnTitle(string name, int textId, string sizeMatcher, float x)
    {
        // Vanilla DrawInventory: MeasureString("Coins"/"Ammo") vs localized text,
        // draw localized at scale 0.75 * (matcherWidth / localizedWidth) so the
        // rendered width equals 0.75 * the English label width, with vertical centering.
        string text = Ui(textId);
        var label = Caption(_expandedExtrasLayer, name, text, 0f, 0f, 18);
        label.VerticalAlignment = VerticalAlignment.Top;
        var font = TerrariaUiKit.GetFont();
        Vector2 englishSize = font.GetStringSize(sizeMatcher, HorizontalAlignment.Left, -1, 18);
        Vector2 localizedSize = font.GetStringSize(text, HorizontalAlignment.Left, -1, 18);
        float ratio = localizedSize.X > 0f ? englishSize.X / localizedSize.X : 1f;
        float scale = 0.75f * ratio;
        label.Scale = new Vector2(scale, scale);
        label.Position = new Vector2(x, 84f + (englishSize.Y - englishSize.Y * ratio) * 0.5f);
    }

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
        BuildVanillaInventoryColumnTitle("CoinTitle", 26, "Coins", 496f);
        BuildVanillaInventoryColumnTitle("AmmoTitle", 27, "Ammo", 532f);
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
        // Vanilla DrawInventory hides only QuickStack/Sort inside ChestOrShopUIVisible;
        // Bestiary/Emote shift down by 168 and stay visible (drawn separately).
        _quickStackButton = ImageAction(_quickTools, "QuickStack", LocalAssets.Image("UI/ChestStack_0"), 0, 0,
            QuickStackNearby, LocalAssets.Image("UI/ChestStack_1"));
        Hint(_quickStackButton, () => Tr("Main.Terraria3D.UI.QuickStackNearby"));
        _sortInventoryButton = ImageAction(_quickTools, "SortInventory", LocalAssets.Image("UI/Sort_0"), 36, 0,
            () => { Player.Inventory.SortStorage(); RefreshAllHud(); }, LocalAssets.Image("UI/Sort_1"));
        Hint(_sortInventoryButton, () => Tr("Main.GameUI.SortInventory"));
        var hotbarLock = new Control
        {
            Name = "HotbarLock",
            Position = new Vector2(0.1f, 21f),
            Size = new Vector2(19.8f, 19.8f),
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        var lockIcon = Picture(hotbarLock, "Icon", LockFrame("Lock_1", 0, new Rect2I(2, 2, 18, 18)), 1.7f, 1.8f);
        lockIcon.Size = new Vector2(16.2f, 16.2f);
        var lockHover = Picture(hotbarLock, "Hover", LockFrame("Lock_1", 1, new Rect2I(1, 0, 22, 22)), 0.8f, 0f);
        lockHover.Size = new Vector2(19.8f, 19.8f);
        lockHover.Modulate = TerrariaUiKit.HoverGold;
        lockHover.Visible = false;
        lockHover.ZIndex = 1;
        hotbarLock.MouseEntered += () => lockHover.Visible = true;
        hotbarLock.MouseExited += () => lockHover.Visible = false;
        void ToggleLock()
        {
            _hotbarLocked = !_hotbarLocked;
            string sheet = _hotbarLocked ? "Lock_0" : "Lock_1";
            lockIcon.Texture = LockFrame(sheet, 0, new Rect2I(2, 2, 18, 18));
            lockHover.Texture = LockFrame(sheet, 1, new Rect2I(1, 0, 22, 22));
            Sound("Menu_Tick");
        }
        hotbarLock.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
                ToggleLock();
        };
        Hint(hotbarLock, () => Ui(_hotbarLocked ? 6 : 5));
        _expandedExtrasLayer.AddChild(hotbarLock);

        BuildInventoryTools();
        BuildEquipment();
        BuildCrafting();
        BuildSettingsButton();
        _cursorVisual = Layer(_hudRoot, "CursorHeldItem");
        _cursorVisual.ZIndex = 30;
        _cursorIcon = Picture(_cursorVisual, "HeldIcon", null);
        _cursorAmount = Caption(_cursorVisual, "HeldAmount", "", 0, 17, 18);
        _cursorAmount.ThemeTypeVariation = "StackCount";
        _tooltip = Layer(_hudRoot, "Tooltip");
        _tooltip.ZIndex = 32;
        _tooltip.Visible = false;
        // Utils.DrawInvBG uses Inventory_Back13 with ten-pixel corners;
        // Main.MouseText_DrawItemTooltip passes new Color(23,25,81,255) * 0.925f.
        var bg = new NinePatchRect
        {
            Name = "TooltipBackground",
            Texture = LocalAssets.Image("Inventory_Back13"),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            Modulate = new Color(23 / 255f, 25 / 255f, 81 / 255f, 1f) * 0.925f,
        };
        _tooltip.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _tooltipBackground = bg;
        _tipText = Caption(_tooltip, "TooltipText", "", 14, 9, 18);
        // MouseText_DrawItemTooltip line 0 uses Item.rare color; overlay sits exactly on
        // the first line of TooltipText while keeping TooltipText as the measured body.
        _tipName = Caption(_tooltip, "TooltipName", "", 14, 9, 18);
        _tipName.Visible = false;
        _tipBonus = Caption(_tooltip, "TooltipBonus", "", 14, 0, 18, color: new Color(120 / 255f, 190 / 255f, 120 / 255f));
        _tipPenalty = Caption(_tooltip, "TooltipPenalty", "", 14, 0, 18, color: new Color(190 / 255f, 120 / 255f, 120 / 255f));
        _tipPrice = Caption(_tooltip, "TooltipPrice", "", 14, 0, 18);
        foreach (var recipe in CraftingSystem.AllRecipes())
            foreach (var ingredient in recipe.Ingredients)
                _materials.Add(ingredient.ItemId);
    }

    private void QuickStackNearby()
    {
        foreach (var node in GetTree().GetNodesInGroup("placed_chest"))
            if (node is PlacedChest chest && Player.GlobalPosition.DistanceTo(chest.GlobalPosition) <= 6.5f)
                chest.QuickStack(Player.Inventory);
        RefreshAllHud();
    }

    private void BuildSettingsButton()
    {
        // Main.DrawInterface_29_SettingsButton / DrawSettingButton: DeathText at
        // (UIScreenWidth - 110, UIScreenHeight - 20), scale (0.8..0.96 - 0.2) *
        // MouseTextWidth("Settings") / MouseTextWidth(localized), 2px 4-way black outline.
        _settingsButton = new Button
        {
            Name = "VanillaSettingsButton",
            Text = Ui(62),
            Flat = true,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        _settingsButton.ThemeTypeVariation = "LargeHudAction";
        _settingsButton.AddThemeFontSizeOverride("font_size", 45);
        _settingsButton.AddThemeConstantOverride("outline_size", 2);
        foreach (string colorName in new[]
                 {
                     "font_color", "font_hover_color", "font_pressed_color",
                     "font_focus_color", "font_hover_pressed_color",
                 })
            _settingsButton.AddThemeColorOverride(colorName, Colors.White);
        _settingsButton.Pressed += OpenSettings;
        _settingsButton.MouseEntered += () => _settingsHovered = true;
        _settingsButton.MouseExited += () => _settingsHovered = false;
        _expandedExtrasLayer.AddChild(_settingsButton);

        var font = TerrariaUiKit.GetFont();
        // Mouse_Text at font_size 18 yields 1:1 vanilla native glyph advances
        // (Settings 63, 设置 38); Death_Text at 45 yields 1:1 native advances (96).
        float matchWidth = font.GetStringSize("Settings", HorizontalAlignment.Left, -1, 18).X;
        float localizedWidth = font.GetStringSize(_settingsButton.Text, HorizontalAlignment.Left, -1, 18).X;
        _settingsTextRatio = localizedWidth > 0.01f ? matchWidth / localizedWidth : 1f;
        var nativeSize = _settingsButton.GetCombinedMinimumSize();
        _settingsButton.Size = nativeSize;
        _settingsButton.PivotOffset = nativeSize * 0.5f;
        _settingsNativeScale = 0.8f;
        LayoutSettingsButton();
    }

    private void LayoutSettingsButton()
    {
        if (_settingsButton == null || _hudRoot == null) return;
        float posX = _hudRoot.Size.X - 110f;
        float posY = _hudRoot.Size.Y - 20f;
        int minimapHeight = _minimap != null && _minimap.CornerVisible ? 256 : 0;
        int extraRows = Player != null && IsInstanceValid(Player) ? Player.ExtraAccessoryRowsVisible : 0;
        float equipmentBottom = 174f + minimapHeight + 47.6f * (8f + extraRows);
        if (posY - 28f <= equipmentBottom)
        {
            posX -= 140f;
            posY = equipmentBottom - 47f + 30f;
        }
        // Vanilla DrawSettingButton centers DeathText at (W-110, H-20). Localized CJK
        // glyph fallback metrics can be taller than the English font box, so keep the
        // largest hovered glyph rect (0.96 - 0.2) * textRatio inside the virtual HUD.
        float hoverRenderScale = (0.96f - 0.2f) * _settingsTextRatio;
        Vector2 halfExtent = _settingsButton.Size * (hoverRenderScale * 0.5f);
        const float safeMargin = 2f;
        var anchor = new Vector2(posX, posY);
        float minX = safeMargin + halfExtent.X, maxX = _hudRoot.Size.X - safeMargin - halfExtent.X;
        float minY = safeMargin + halfExtent.Y, maxY = _hudRoot.Size.Y - safeMargin - halfExtent.Y;
        anchor.X = maxX >= minX ? Mathf.Clamp(anchor.X, minX, maxX) : _hudRoot.Size.X * 0.5f;
        anchor.Y = maxY >= minY ? Mathf.Clamp(anchor.Y, minY, maxY) : _hudRoot.Size.Y * 0.5f;
        _settingsAnchorVirtual = anchor;
        ApplySettingsButtonLayout();
    }

    private void ApplySettingsButtonLayout()
    {
        if (_settingsButton == null) return;
        _settingsButton.Position = _settingsAnchorVirtual - _settingsButton.Size * 0.5f;
        float renderScale = (_settingsNativeScale - 0.2f) * _settingsTextRatio;
        _settingsButton.Scale = new Vector2(renderScale, renderScale);
    }

    private void UpdateSettingsButton(float delta)
    {
        if (_settingsButton == null) return;
        float target = _settingsHovered ? 0.96f : 0.8f;
        _settingsNativeScale = Mathf.MoveToward(_settingsNativeScale, target, 0.02f * (delta * 60f));
        ApplySettingsButtonLayout();
    }

    // ---- Regression/showcase accessors ----

    public Vector2 SettingsAnchorForTest => _settingsAnchorVirtual;
    public Vector2 SettingsVirtualHudSizeForTest => _hudRoot?.Size ?? Vector2.Zero;
    public float SettingsNativeScaleForTest => _settingsNativeScale;
    public float SettingsTextRatioForTest => _settingsTextRatio;
    public float SettingsRenderScaleForTest => (_settingsNativeScale - 0.2f) * _settingsTextRatio;
    public int SettingsFontSizeForTest => _settingsButton?.GetThemeFontSize("font_size") ?? -1;
    public int SettingsOutlineSizeForTest => _settingsButton?.GetThemeConstant("outline_size") ?? -1;
    public bool SettingsHoveredForTest => _settingsHovered;
    public bool SettingsButtonVisibleInTreeForTest => _settingsButton != null && _settingsButton.IsVisibleInTree();
    public Vector2 SettingsButtonGlobalCenterForTest()
    {
        if (_settingsButton == null) return Vector2.Zero;
        return _settingsButton.GetGlobalTransformWithCanvas() * (_settingsButton.Size * 0.5f);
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
        Hearts.TextureFilter = Stars.TextureFilter = TextureFilterEnum.Nearest;
        // Resource bar panels are explicitly placed from the virtual top-right anchor;
        // keep their left/top edges fixed when Hearts.Size / Stars.Size changes with max values.
        Hearts.SetAnchorsPreset(LayoutPreset.TopLeft);
        Stars.SetAnchorsPreset(LayoutPreset.TopLeft);
        Hearts.GrowHorizontal = Stars.GrowHorizontal = GrowDirection.End;
        Hearts.GrowVertical = Stars.GrowVertical = GrowDirection.End;
        // FancyClassicPlayerResourcesDisplaySet anchors in virtual screen pixels:
        // life panel vector = (screenWidth - 300 + 4, 15); mana vector = (screenWidth - 40, 22).
        if (GameSettings.ResourceSet == "Default")
        {
            Vector2 origin = new(_lastViewport.X - 800f * scale, 0f);
            Hearts.Position = origin.Round();
            Stars.Position = origin.Round();
        }
        else if (GameSettings.ResourceSet.StartsWith("HorizontalBars", System.StringComparison.Ordinal))
        {
            float virtualW = _lastViewport.X / scale;
            float num3 = virtualW - 306f;
            float num2 = GameSettings.ResourceSet == "HorizontalBarsWithFullText" ? 20f
                : GameSettings.ResourceSet == "HorizontalBarsWithText" ? 22f : 18f;
            Hearts.Position = (new Vector2(num3, num2) * scale).Round();
            Stars.Position = (new Vector2(num3 - 10f, num2 + 24f) * scale).Round();
        }
        else
        {
            Hearts.Position = new Vector2(_lastViewport.X - 296f * scale, 15f * scale).Round();
            Stars.Position = new Vector2(_lastViewport.X - 40f * scale, 22f * scale).Round();
        }
        LayoutSettingsButton();
        _dialog.Position = new Vector2(Mathf.Floor((_hudRoot.Size.X - 500) * 0.5f), 100);
        _minimap.LayoutMap(PlayerInventoryOpen);
        PositionSettings();
        LayoutEquipment();
        LayoutPvpIcons();
        LayoutCrafting();
        LayoutStatusHud();
        LayoutInfoHud();
    }

    private static Vector2 GridPosition(int i) => new Vector2(20 + i % 10 * Pitch, 20 + i / 10 * Pitch).Floor();

    private SlotWidget CreateSlotWidget(string name, Vector2 pos, Vector2 size, string backTexName, string keyNum = "")
    {
        var root = new Control
        {
            Name = name,
            Position = pos,
            Size = size,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        var bg = Picture(root, "Bg", LocalAssets.Image(backTexName));
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bg.Modulate = new Color(1, 1, 1, 0.82f);
        var slot = new SlotWidget
        {
            Root = root,
            Bg = bg,
            Icon = Picture(root, "Icon", null),
            KeyNum = Caption(root, "KeyNum", keyNum, 5, 0, 16),
            Amount = Caption(root, "Amount", "", 6, 25, 18),
        };
        slot.KeyNum.ThemeTypeVariation = slot.Amount.ThemeTypeVariation = "StackCount";
        Hint(root, () => DescribeSlot(slot), slot);
        return slot;
    }

    private void Hint(Control control, Func<string> message, SlotWidget? slot = null)
    {
        control.MouseEntered += () =>
        {
            _hintOwner = control;
            _hint = message;
            _hintSlot = slot;
            _hintPointer = GetViewport().GetMousePosition();
        };
        // Use the event delivered to this control, including virtual pointers.
        control.GuiInput += ev =>
        {
            if (_hintOwner == control && ev is InputEventMouseMotion motion)
                _hintPointer = control.GetGlobalTransformWithCanvas() * motion.Position;
        };
        control.MouseExited += () =>
        {
            if (_hintOwner != control) return;
            _hintOwner = null;
            _hintSlot = null;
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
            int dmg = ItemPrefix.ApplyWeaponDamage(data.Damage, stack.PrefixId);
            text.Add($"{dmg} " + Tr("Main.Terraria3D.UI.Damage"));
        }
        if (data is { Defense: > 0 }) text.Add($"{data.Defense} " + Ui(10));
        if (data?.Category is ItemCategory.Accessory or ItemCategory.Armor) text.Add(Tr("Main.Terraria3D.UI.Equippable"));
        if (data?.Category == ItemCategory.Block) text.Add(Tr("Legacy.LegacyTooltip.33"));
        if (data?.Category == ItemCategory.Ammo) text.Add(Tr("Legacy.LegacyTooltip.34"));
        if (data?.Category == ItemCategory.Consumable) text.Add(Tr("Legacy.LegacyTooltip.35"));
        if (data is { HealAmount: > 0 })
            text.Add(string.Format(Tr("Items.CommonItemTooltip.RestoresLife"), data.HealAmount));
        if (data is { ManaAmount: > 0 })
            text.Add(string.Format(Tr("Items.CommonItemTooltip.RestoresMana"), data.ManaAmount));
        if (_materials.Contains(stack.ItemId!)) text.Add(Tr("Legacy.LegacyTooltip.36"));
        string key = $"Items.ItemTooltip.{stack.ItemId}";
        string description = Tr(key);
        if (description == key)
        {
            string customKey = $"Main.Terraria3D.ItemTooltip.{stack.ItemId}";
            string custom = Tr(customKey);
            description = custom == customKey ? string.Empty : custom;
        }
        description = ExpandItemTooltipReferences(description);
        if (!string.IsNullOrEmpty(description) && !description.Contains('{')) text.Add(description);
        if (slot.Note.Length > 0) text.Add(slot.Note);
        return string.Join("\n", text);
    }

    private string ExpandItemTooltipReferences(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        text = text.Replace("{InputTrigger_ToggleOrOpen}", Tr("Main.Controls.RightClick"));
        if (!text.Contains("{$")) return text;
        int start = text.IndexOf("{$", StringComparison.Ordinal);
        while (start >= 0)
        {
            int end = text.IndexOf('}', start + 2);
            if (end < 0) break;
            string reference = text.Substring(start + 2, end - start - 2);
            string fullKey = reference.StartsWith("Items.", StringComparison.Ordinal) ? reference : "Items." + reference;
            string resolved = TranslationServer.Translate(fullKey).ToString();
            if (resolved != fullKey)
                text = text[..start] + resolved + text[(end + 1)..];
            start = text.IndexOf("{$", start + 1, StringComparison.Ordinal);
        }
        // Resolved vanilla tooltip fragments (e.g. RightClickToOpen) can themselves
        // contain the {InputTrigger_ToggleOrOpen} token, so expand after resolution too.
        return text.Replace("{InputTrigger_ToggleOrOpen}", Tr("Main.Controls.RightClick"));
    }

    public bool TooltipBackgroundVisibleForTest => _tooltipBackground?.Visible ?? false;

    private void UpdateTooltipBackgroundVisibility()
    {
        if (_tooltipBackground != null)
            _tooltipBackground.Visible = GameSettings.HoverTextBoxes;
    }

    private void UpdateHover(float delta)
    {
        StepCursorPulse(delta);
        _tipRarityTime += delta;
        var cursor = GetViewport().GetMousePosition() / _hudRoot.Scale;
        LayoutCursorVisual(cursor);
        _tooltip.Visible = false;
        if (!GameSettings.ShowTips || !PlayerInventoryOpen || _settingsModal.Visible || _minimap.FullscreenOpen ||
            _hint == null || !GodotObject.IsInstanceValid(_hintOwner) || !_hintOwner!.IsVisibleInTree() ||
            !_hintOwner.GetGlobalRect().HasPoint(_hintPointer)) return;
        cursor = _hintPointer / _hudRoot.Scale;
        string tip = _hint();
        if (string.IsNullOrWhiteSpace(tip)) return;
        var stack = _hintSlot?.Stack;
        var prefix = stack == null ? null : ItemPrefix.Get(stack.PrefixId);
        long? price = _hintSlot?.ShopPrice;
        bool buying = price.HasValue;
        bool medalCurrency = buying && _hintSlot!.ShopCurrencyIsMedals;
        if (!buying && ShopOpen && stack is { IsEmpty: false } && _hintSlot!.Note.Length == 0)
            price = Trade.SellPrice(stack, CurrentShopPriceMultiplier);
        var state = (tip, prefix, price, buying, TranslationServer.GetLocale(), medalCurrency, stack?.ItemId);
        if (state != _lastTip)
        {
            _lastTip = state;
            LayoutTip(tip, prefix, price, buying, medalCurrency, stack?.ItemId);
        }
        // Main.MouseTextInner: X = mouseX + 14 (+34 holding an item), Y = mouseY + 14.
        // MouseText_DrawItemTooltip adds toolTipDistance 6 and, with the default opaque
        // tooltip box enabled, X += 8, Y += 2. The panel is drawn at (X - 14, Y - 9).
        var pos = cursor + new Vector2(_cursorItem.IsEmpty ? 14 : 48, 13);
        // MouseText_DrawItemTooltip clamps X / Y by text size + 18 against the virtual
        // screen; converting back to the panel origin gives -4 right / -14 bottom.
        pos.X = Math.Min(pos.X, _hudRoot.Size.X - _tooltip.Size.X - 4);
        pos.Y = Math.Min(pos.Y, _hudRoot.Size.Y - _tooltip.Size.Y - 14);
        UpdateTooltipBackgroundVisibility();
        _tooltip.Position = pos.Round();
        _tooltip.Visible = true;
        if (_tipName.Visible)
            _tipName.AddThemeColorOverride("font_color", ItemRarity.GetNameColor(_tipRarity, _tipRarityTime));
    }

    private void LayoutTip(string body, PrefixInfo? prefix, long? price, bool buying,
        bool medalCurrency = false, string? itemId = null)
    {
        var bonuses = new List<string>();
        var penalties = new List<string>();
        void Modifier(int amount, string suffix)
        {
            if (amount == 0) return;
            (amount > 0 ? bonuses : penalties).Add($"{amount:+0;-0}{suffix}");
        }
        if (prefix != null)
        {
            Modifier(Mathf.RoundToInt((prefix.DamageMult - 1) * 100), Tr("Legacy.LegacyTooltip.39"));
            Modifier(Mathf.RoundToInt(prefix.SpeedBonus * 100), Tr("Legacy.LegacyTooltip.40"));
            Modifier(prefix.DefenseBonus, " " + Ui(10));
        }
        // Main.MouseText_DrawItemTooltip: each line is measured with Mouse_Text and
        // stacked with num3 = 0; zero.Y accumulates exact line heights. The opaque
        // panel is (text origin - 14, -9) with size (maxTextWidth + 28, zero.Y + 13).
        float width = 0, y = 9;
        void Line(Label label, string text)
        {
            label.Visible = text.Length > 0;
            if (!label.Visible) return;
            label.Text = text;
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.AddThemeConstantOverride("line_spacing", 0);
            label.ResetSize();
            label.Position = new Vector2(14, y);
            width = Math.Max(width, label.Size.X);
            y += label.Size.Y;
        }
        Line(_tipText, body);
        if (!string.IsNullOrEmpty(itemId) && body.Length > 0)
        {
            int nl = body.IndexOf('\n');
            _tipName.Text = nl >= 0 ? body[..nl] : body;
            _tipName.Position = new Vector2(14, 9);
            _tipName.ResetSize();
            _tipRarity = ItemRarity.GetTooltipRarity(itemId);
            _tipName.Visible = _tipRarity != 0;
            if (_tipName.Visible)
                _tipName.AddThemeColorOverride("font_color", ItemRarity.GetNameColor(_tipRarity, _tipRarityTime));
        }
        else
        {
            _tipName.Visible = false;
        }
        Line(_tipBonus, string.Join("\n", bonuses));
        Line(_tipPenalty, string.Join("\n", penalties));
        string value = "";
        if (price is { } amount)
        {
            if (amount <= 0)
            {
                if (_hintSlot?.Stack.ItemId != "DefenderMedal")
                {
                    value = Tr("Legacy.LegacyTooltip.51");
                    _tipPrice.AddThemeColorOverride("font_color", new Color(120 / 255f, 120 / 255f, 120 / 255f));
                }
            }
            else if (medalCurrency)
            {
                // CustomCurrencySingleCoin.GetPriceText: Buy price + amount + localized
                // "defender medals" in (240,100,120), independent of the coin text.
                string currency = Tr("Main.Currency.DefenderMedals_PriceText");
                value = $"{Tr("Legacy.LegacyTooltip.50")} {(int)amount} {currency}";
                _tipPrice.AddThemeColorOverride("font_color", new Color(240 / 255f, 100 / 255f, 120 / 255f));
            }
            else
            {
                string prefixText = buying ? Tr("Legacy.LegacyTooltip.50") : Tr("Legacy.LegacyTooltip.49");
                value = $"{prefixText} {Money(amount)}";
                _tipPrice.AddThemeColorOverride("font_color", amount switch
                {
                    >= 1_000_000 => new Color(220 / 255f, 220 / 255f, 198 / 255f),
                    >= 10_000 => new Color(224 / 255f, 201 / 255f, 92 / 255f),
                    >= 100 => new Color(181 / 255f, 192 / 255f, 193 / 255f),
                    _ => new Color(246 / 255f, 138 / 255f, 96 / 255f),
                });
            }
        }
        Line(_tipPrice, value);
        _tooltip.Size = new Vector2(width + 28, y + 4);
    }

    private static void SizeIcon(TextureRect icon, float side, float limit = 32)
    {
        if (icon.Texture == null) return;
        var pixels = icon.Texture.GetSize();
        float shrink = Math.Min(1f, limit / Math.Max(pixels.X, pixels.Y));
        icon.Size = (pixels * (side / 52f * shrink)).Round();
        icon.Position = ((Vector2.One * side - icon.Size) * 0.5f).Round();
    }

    private static bool ShouldHighlightNew(ItemStack stack) =>
        GameSettings.HighlightNewItems && stack != null && !stack.IsEmpty && stack.NewAndShiny;

    private static void BindStack(SlotWidget sw, ItemStack stack)
    {
        sw.Stack = stack;
        sw.Icon.Texture = stack.IsEmpty ? sw.Ghost : ItemIcons.Icon(stack.ItemId!);
        sw.Amount.Text = stack.Amount > 1 ? stack.Amount.ToString() : "";
        ApplySlotLight(sw);
        LayoutContents(sw);
    }

    private static void LayoutContents(SlotWidget slot)
    {
        float side = slot.Root.Size.X;
        float factor = side / 52f;
        SizeIcon(slot.Icon, side);
        slot.KeyNum.Position = new Vector2(6 * factor, 0).Round();
        slot.KeyNum.Scale = Vector2.One * factor;
        if (slot.Amount.Text.Length == 0) return;
        slot.Amount.ResetSize();
        // Vanilla ItemSlot.Draw stack text: ItemStack font at inventoryScale factor,
        // position + (10, 26)*factor (origin LineSpacing cancels in y).
        slot.Amount.Scale = Vector2.One * factor;
        slot.Amount.Position = new Vector2(10f * factor, 26f * factor);
    }

    private bool _barSettled;
    private void AnimateHotbar(float delta)
    {
        if (_barSettled) return;
        _barSettled = true;
        // Main.GUIHotbarDrawInner / ItemSlot.Draw context 13:
        // scale moves 0.05 per 60 Hz tick toward 1 (selected) / 0.75;
        // y = (int)(20 + 22*(1-scale)); x advances by (int)(52*scale)+4;
        // background Inventory_Back14 (selected, white) or Inventory_Back with
        // (200,200,200,200); lightColor alpha = (int)(75 + 150*scale).
        int x = 20;
        for (int i = 0; i < _hotbarScale.Length; i++)
        {
            var slot = _mainSlots[i];
            bool current = i == Player.Inventory.SelectedIndex;
            float target = current ? 1 : 0.75f;
            float factor = _hotbarScale[i] = Mathf.MoveToward(_hotbarScale[i], target, delta * 3f);
            _barSettled &= Mathf.IsEqualApprox(factor, target);
            slot.Root.Size = Vector2.One * (52f * factor);
            slot.Root.Position = new Vector2(x, (int)(20f + 22f * (1f - factor)));
            slot.Bg.Texture = LocalAssets.Image(
                slot.Stack is { IsEmpty: false, IsFavorite: true } ? "Inventory_Back10"
                : ShouldHighlightNew(slot.Stack) ? "Inventory_Back15"
                : current ? "Inventory_Back14" : "Inventory_Back");
            slot.Bg.Modulate = current
                ? Colors.White
                : new Color(200 / 255f, 200 / 255f, 200 / 255f, 200 / 255f);
            slot.LightAlpha = (int)(75f + 150f * factor) / 255f;
            ApplySlotLight(slot);
            LayoutContents(slot);
            x += (int)(52f * factor) + 4;
        }
    }

    /// <summary>Deterministic step for hotbar parity tests (same as one _Process call).</summary>
    public void StepHotbarAnimationForTest(float delta)
    {
        _barSettled = false;
        AnimateHotbar(delta);
    }

    private static void ApplySlotLight(SlotWidget slot)
    {
        float light = slot.LightAlpha;
        slot.Icon.Modulate = new Color(1, 1, 1, (slot.Stack.IsEmpty ? 0.36f : 1f) * light);
        slot.KeyNum.Modulate = new Color(1, 1, 1, light);
        slot.Amount.Modulate = new Color(1, 1, 1, light);
    }

    /// <summary>
    /// Main.DrawInterface_24_InterfaceLogic2: invAlpha starts at 1, moves by invDir * 0.2
    /// per 60 Hz tick, clamps 180..240 and flips direction at the bounds. Main.inventoryBack
    /// is then ((byte)invAlpha repeated on R,G,B,A), truncating the float alpha.
    /// </summary>
    private void StepInventoryPulse(float delta)
    {
        if (!GameSettings.FlashyEffectsInterface)
        {
            _invPulseTicks = 0f;
            _invAlpha = 220f;
            _invDir = 1f;
            _inventoryBackByte = 220;
            return;
        }
        if (delta <= 0f) return;
        _invPulseTicks += delta * 60f;
        int ticks = (int)(_invPulseTicks + 1e-4f);
        if (ticks <= 0) return;
        _invPulseTicks = Math.Max(0f, _invPulseTicks - ticks);
        for (int i = 0; i < ticks; i++)
        {
            _invAlpha += _invDir * 0.2f;
            if (_invAlpha > 240f)
            {
                _invAlpha = 240f;
                _invDir = -1f;
            }
            if (_invAlpha < 180f)
            {
                _invAlpha = 180f;
                _invDir = 1f;
            }
        }
        _inventoryBackByte = (byte)_invAlpha;
    }

    private static Color InventoryBackColor(int alphaByte)
    {
        float channel = alphaByte / 255f;
        return new Color(channel, channel, channel, channel);
    }

    /// <summary>ItemSlot.Draw default color2 = Main.inventoryBack for opened inventory slots.</summary>
    private void ApplyInventoryBackPulse(bool force = false)
    {
        if (Player == null || !PlayerInventoryOpen) return;
        int alphaByte = _inventoryBackByte;
        if (!force && alphaByte == _lastInventoryByte) return;
        _lastInventoryByte = alphaByte;
        var color = InventoryBackColor(alphaByte);
        for (int i = 0; i < _mainSlots.Length; i++)
            _mainSlots[i].Bg.Modulate = color;
        for (int i = 0; i < 4; i++)
        {
            _coinSlots[i].Bg.Modulate = color;
            _ammoSlots[i].Bg.Modulate = color;
        }
        _trashSlot.Bg.Modulate = color;
        for (int i = 0; i < _chestSlots.Length; i++)
            if (_chestSlots[i] != null) _chestSlots[i].Bg.Modulate = color;
        for (int i = 0; i < _shopSlots.Length; i++)
            if (_shopSlots[i] != null) _shopSlots[i].Bg.Modulate = color;
        if (ReforgeOpen && _reforgeSlot != null) _reforgeSlot.Bg.Modulate = color;
        ApplyBannerBackPulse(color);
        ApplyCraftingBackPulse();
        ApplyEquipmentBackPulse();
    }

    public float InventoryAlphaForTest => _invAlpha;
    public int InventoryDirectionForTest => _invDir > 0f ? 1 : -1;
    public int InventoryBackByteForTest => _inventoryBackByte;

    public void ResetInventoryPulseForTest()
    {
        _invAlpha = 1f;
        _invDir = 1f;
        _invPulseTicks = 0f;
        _inventoryBackByte = 220;
        _lastInventoryByte = -1;
    }

    public void AdvanceInventoryPulseForTest(float seconds)
    {
        StepInventoryPulse(seconds);
        ApplyInventoryBackPulse(true);
    }

    /// <summary>
    /// Main.CursorColor: cursorAlpha eases 0.6..1.0 by 0.015 per 60 Hz tick;
    /// cursorScale = alpha * 0.3 + 0.7 + 0.1. MouseDisplayItem draws ItemSlot.Draw
    /// context 21 at the cursor with icon centered at +26*scale and stack text at
    /// +(10,26)*scale.
    /// </summary>
    private void StepCursorPulse(float delta)
    {
        if (delta <= 0f) return;
        _cursorPulseTicks += delta * 60f;
        int ticks = (int)(_cursorPulseTicks + 1e-4f);
        if (ticks <= 0) return;
        _cursorPulseTicks = Math.Max(0f, _cursorPulseTicks - ticks);
        for (int i = 0; i < ticks; i++)
        {
            _cursorAlpha += _cursorColorDirection * 0.015f;
            if (_cursorAlpha >= 1f)
            {
                _cursorAlpha = 1f;
                _cursorColorDirection = -1;
            }
            if (_cursorAlpha <= 0.6f)
            {
                _cursorAlpha = 0.6f;
                _cursorColorDirection = 1;
            }
        }
    }

    private float CursorScale => _cursorAlpha * 0.3f + 0.7f + 0.1f;

    private void LayoutCursorVisual(Vector2 cursor)
    {
        if (_cursorVisual == null || _cursorIcon == null || _cursorAmount == null) return;
        float scale = CursorScale;
        _cursorVisual.Position = cursor;
        if (_cursorIcon.Texture is { } texture)
        {
            Vector2 pixels = texture.GetSize();
            float shrink = Math.Min(1f, 32f / Math.Max(pixels.X, pixels.Y));
            Vector2 size = pixels * (shrink * scale);
            _cursorIcon.Size = size;
            _cursorIcon.Position = new Vector2(26f, 26f) * scale - size * 0.5f;
        }
        _cursorAmount.Scale = Vector2.One * scale;
        _cursorAmount.Position = new Vector2(10f * scale, 26f * scale);
    }

    public float CursorAlphaForTest => _cursorAlpha;
    public float CursorScaleForTest => CursorScale;
    public int CursorDirectionForTest => _cursorColorDirection;

    public void ResetCursorPulseForTest()
    {
        _cursorAlpha = 0f;
        _cursorColorDirection = 1;
        _cursorPulseTicks = 0f;
    }

    public void AdvanceCursorPulseForTest(float seconds)
    {
        AdvanceCursorPulseAtForTest(seconds, GetViewport().GetMousePosition() / _hudRoot.Scale);
    }

    public void AdvanceCursorPulseAtForTest(float seconds, Vector2 logicalCursor)
    {
        StepCursorPulse(seconds);
        LayoutCursorVisual(logicalCursor);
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
                    cell.Bg.Texture = LocalAssets.Image(inv.Main[i].IsFavorite
                        ? "Inventory_Back10"
                        : ShouldHighlightNew(inv.Main[i]) ? "Inventory_Back15" : "Inventory_Back9");
                    cell.LightAlpha = 1f;
                }
            }
            BindStack(cell, inv.Main[i]);
        }
        _barSettled = false;
        if (PlayerInventoryOpen)
        {
            for (int i = 0; i < 4; i++)
            {
                _coinSlots[i].Bg.Texture = LocalAssets.Image(
                    ShouldHighlightNew(inv.Coins[i]) ? "Inventory_Back15" : "Inventory_Back");
                _ammoSlots[i].Bg.Texture = LocalAssets.Image(
                    ShouldHighlightNew(inv.Ammo[i]) ? "Inventory_Back15" : "Inventory_Back");
                BindStack(_coinSlots[i], inv.Coins[i]);
                BindStack(_ammoSlots[i], inv.Ammo[i]);
            }
            bool storageOpen = HasStoragePanel;
            _quickTools.Visible = true;
            _quickStackButton.Visible = _sortInventoryButton.Visible = !storageOpen;
            _bestiaryButton.Position = storageOpen ? new Vector2(5f, 202f) : new Vector2(0f, 34f);
            _emoteButton.Position = storageOpen ? new Vector2(41f, 202f) : new Vector2(36f, 34f);
            _trashSlot.Root.Position = storageOpen ? new Vector2(453f, 426f) : new Vector2(448f, 258f);
            _trashSlot.Root.Size = storageOpen
                ? new Vector2(52f * 0.755f, 52f * 0.755f)
                : SlotSize;
            BindStack(_trashSlot, inv.Trash);
            RefreshEquipment();
            if (_openChest != null)
            {
                for (int i = 0; i < _chestSlots.Length; i++) BindStack(_chestSlots[i], _openChest.Slots[i]);
            }
            RefreshShop();
            RefreshCraftingStrip();
            if (ReforgeOpen) RefreshReforge();
            ApplyInventoryBackPulse(true);
        }
        else AnimateHotbar(0);
        var preview = Player.MainScene?.Network?.BannerPreview;
        var cursor = preview is { IsEmpty: false }
            ? new ItemStack(preview.ItemId!, preview.Amount + _cursorItem.Amount)
            : _cursorItem;
        _cursorVisual.Visible = PlayerInventoryOpen && !cursor.IsEmpty;
        if (_cursorVisual.Visible)
        {
            _cursorIcon.Texture = ItemIcons.Icon(cursor.ItemId!);
            _cursorAmount.Text = cursor.Amount > 1 ? cursor.Amount.ToString() : "";
            LayoutCursorVisual(GetViewport().GetMousePosition() / _hudRoot.Scale);
        }
        RefreshTorchSwapButton();
        _lastOpenState = PlayerInventoryOpen;
        _lastStateHash = ComputeHudHash();
    }

}
