using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.items;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Pixel-authentic 1:1 recreation of vanilla Terraria's in-game HUD (<c>Main.DrawHotbar</c> &amp;
/// <c>Main.DrawInventory</c> / <c>ItemSlot.Draw</c>):
/// - Normal play: top-left 10-slot hotbar with gold enlarged selected slot (<c>Inventory_Back14</c>)
///   and selected item title above it; hearts &amp; mana stars top-right; center crosshair.
/// - Press ESC (<c>PlayerInventoryOpen == true</c>):
///   * Top-left: "物品栏" + 5×10 main inventory (<c>Inventory_Back9</c> row 0, <c>Inventory_Back</c> rows 1-4)
///     + Coins (4) &amp; Ammo (4) mini columns + Trash slot (<c>Inventory_Back7</c> + <c>Trash</c>)
///   * Bottom-left: vanilla "制作" vertical recipe focus strip (enlarged gold <c>Inventory_Back14</c> + fading list)
///     + horizontal ingredient slots (<c>Inventory_Back4</c>) beside the active recipe
///   * Bottom-right: 3×8 Dye (<c>Inventory_Back12</c>) / Vanity (<c>Inventory_Back8</c>) / Armor &amp; Accessory (<c>Inventory_Back3</c>)
///     columns + defense shield badge + "设置" button
///   * Cursor-attached held item (<c>Main.mouseItem</c>) for click-to-move/swap/equip/trash.
/// </summary>
public partial class MainGameUi : Control
{
    [Export] public Player Player { get; set; }
    [Export] public Button Settings { get; set; }
    [Export] public Label SelectedName { get; set; }
    [Export] public Label ClockLabel { get; set; }
    [Export] public Label StatusLabel { get; set; }
    [Export] public VBoxContainer CraftList { get; set; }
    [Export] public Control OptionsPanel { get; set; }
    [Export] public Label HealthText { get; set; }
    [Export] public Label ManaText { get; set; }
    [Export] public InventoryUI InventoryUI { get; set; }
    [Export] public hearts.Hearts Hearts { get; set; }
    [Export] public stars.Stars Stars { get; set; }

    public bool PlayerInventoryOpen { get; private set; }

    // ── Vanilla Slot UI containers ──────────────────────────────────────
    private Control _hudRoot = null!;
    private Label _topTitleLabel = null!;
    private Control _mainGridLayer = null!;
    private Control _expandedExtrasLayer = null!;
    private Control _craftLayer = null!;
    private Control _equipLayer = null!;
    private Control? _crosshair;

    private readonly SlotWidget[] _mainSlots = new SlotWidget[Inventory.MainSlots];
    private readonly SlotWidget[] _coinSlots = new SlotWidget[4];
    private readonly SlotWidget[] _ammoSlots = new SlotWidget[4];
    private SlotWidget _trashSlot = null!;
    private readonly SlotWidget[] _equipSlots = new SlotWidget[8];   // 3 armor + 5 accessories
    private readonly SlotWidget[] _vanitySlots = new SlotWidget[8];  // 3 vanity armor + 5 vanity acc
    private readonly SlotWidget[] _dyeSlots = new SlotWidget[8];
    private Label _defenseLabel = null!;

    // Crafting strip state (matches vanilla Main.focusRecipe + Main.availableRecipe)
    private readonly List<Recipe> _availableRecipes = new();
    private int _focusRecipeIndex;
    private readonly SlotWidget[] _craftFocusSlots = new SlotWidget[5]; // 0 = focused gold slot, 1..4 = fading below
    private HBoxContainer _ingredientBar = null!;
    private Label _craftResultLabel = null!;
    private bool _craftGridExpanded;
    private Control _craftGridPopup = null!;

    // Minimap, Chest UI & In-Game Settings Menu
    private MinimapWidget _minimap = null!;
    private PlacedChest? _openChest;
    private Control _chestLayer = null!;
    private readonly SlotWidget[] _chestSlots = new SlotWidget[PlacedChest.SlotCount];
    private Label _chestTitleLabel = null!;
    private Control _settingsModal = null!;
    private Label _settingsWorldInfo = null!;

    // Cursor held item (mirrors vanilla Main.mouseItem)
    private ItemStack _cursorItem = ItemStack.Empty;
    private Control _cursorVisual = null!;
    private TextureRect _cursorIcon = null!;
    private Label _cursorAmount = null!;

    // Guide / Nurse / Merchant NPC dialogues
    private Control? _guideDialog;
    private Label? _guideText;
    private int _guideTipIndex;
    private Control? _merchantDialog;
    private Label? _merchantPurseLabel;
    private Control? _nurseDialog;
    private Label? _nurseText;

    private static readonly (string ItemId, long CopperCost, string PriceLabel)[] MerchantStock =
    [
        ("Torch", 50, "50 铜"),
        ("WoodenArrow", 5, "5 铜"),
        ("LesserHealingPotion", 300, "3 银"),
        ("LesserManaPotion", 100, "1 银"),
        ("IronAnvil", 5000, "50 银"),
        ("Chest", 1000, "10 银"),
        ("HermesBoots", 20000, "2 金"),
        ("CloudInABottle", 20000, "2 金"),
        ("BandOfRegeneration", 20000, "2 金"),
        ("MagicMirror", 15000, "1 金 50 银"),
    ];

    // Vanilla Bottom Boss Health Bar HUD
    private Control _bossBarRoot = null!;
    private TextureRect _bossHeadIcon = null!;
    private ColorRect _bossHpFill = null!;
    private Label _bossNameLabel = null!;
    private Label _bossHpText = null!;

    private int _lastStateHash;
    private bool _lastOpenState;

    private static readonly string[] GuideTips =
    [
        "欢迎来到 3D 泰拉瑞亚！按 ESC 展开完整物品栏、左下角制作栏和右下角装备栏。",
        "用铜斧砍伐森林大树获得木材，按 ESC 在左下角制作栏点击金色高亮格即可制作木套装与工作台。",
        "用铜镐向地下挖掘铜/铁/银/金矿脉，熔炼成金属锭后即可锻造更强武器与盔甲，并可直接点击右下角绿色装备槽穿戴！",
        "夜晚会有僵尸与恶魔眼出没。收集 6 个凝胶可制作「可疑眼球」召唤克苏鲁之眼，按 H 键可快速喝治疗药水。",
        "按 V 键可在第一人称与第三人称之间切换，随时欣赏原版装备外观！",
    ];

    private sealed class SlotWidget
    {
        public Control Root = null!;
        public TextureRect Bg = null!;
        public TextureRect Icon = null!;
        public Label KeyNum = null!;
        public Label Amount = null!;
    }

    public override void _Ready()
    {
        base._Ready();

        // Hide legacy misplaced InventoryUI & fixed Settings button so our 1:1 vanilla HUD owns them
        if (InventoryUI != null) InventoryUI.Visible = false;
        var legacySettings = GetNodeOrNull<Control>("Settings");
        if (legacySettings != null) legacySettings.Visible = false;
        _crosshair = GetNodeOrNull<Control>("Crosshair");

        BuildVanillaHud();
        BuildMinimap();
        BuildChestUi();
        BuildSettingsModal();
        BuildBossHealthBar();
        BuildGuideDialog();
        BuildMerchantShopDialog();
        BuildNurseDialog();
        SetPlayerInventoryOpen(false);
    }

    private void BuildMinimap()
    {
        _minimap = new MinimapWidget { Name = "MinimapWidget", Player = Player };
        _hudRoot.AddChild(_minimap);
    }

    private void BuildChestUi()
    {
        _chestLayer = new Control
        {
            Name = "VanillaChestLayer",
            Visible = false,
            Position = new Vector2(68f, 274f),
            Size = new Vector2(560f, 224f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _hudRoot.AddChild(_chestLayer);

        _chestTitleLabel = new Label
        {
            Position = new Vector2(0f, -20f),
            Text = "宝箱",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_chestTitleLabel, 15, TerrariaUiKit.HoverGold, outline: 2);
        _chestLayer.AddChild(_chestTitleLabel);

        for (int i = 0; i < PlacedChest.SlotCount; i++)
        {
            int col = i % 10;
            int row = i / 10;
            var sw = CreateSlotWidget(
                $"ChestSlot_{i}",
                new Vector2(col * 44f, row * 44f),
                new Vector2(40f, 40f),
                "Inventory_Back5");
            int idx = i;
            sw.Root.GuiInput += ev => OnChestSlotInput(idx, ev);
            _chestLayer.AddChild(sw.Root);
            _chestSlots[i] = sw;
        }

        // Right-side vanilla chest action buttons (Loot All / Deposit All / Quick Stack)
        var actions = new VBoxContainer
        {
            Position = new Vector2(448f, 4f),
            Size = new Vector2(106f, 168f),
        };
        actions.AddThemeConstantOverride("separation", 6);
        actions.AddChild(CreateChestActionBtn("全部拿取", () =>
        {
            if (_openChest != null && Player != null) { _openChest.LootAll(Player.Inventory); RefreshAllHud(); }
        }));
        actions.AddChild(CreateChestActionBtn("全部存入", () =>
        {
            if (_openChest != null && Player != null) { _openChest.DepositAll(Player.Inventory); RefreshAllHud(); }
        }));
        actions.AddChild(CreateChestActionBtn("快速堆叠", () =>
        {
            if (_openChest != null && Player != null) { _openChest.QuickStack(Player.Inventory); RefreshAllHud(); }
        }));
        _chestLayer.AddChild(actions);
    }

    private static Button CreateChestActionBtn(string text, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Flat = true,
            Alignment = HorizontalAlignment.Left,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        var font = TerrariaUiKit.GetFont();
        if (font != null) btn.AddThemeFontOverride("font", font);
        btn.AddThemeFontSizeOverride("font_size", 15);
        btn.AddThemeColorOverride("font_color", Colors.White);
        btn.AddThemeColorOverride("font_hover_color", TerrariaUiKit.HoverGold);
        btn.AddThemeColorOverride("font_outline_color", Colors.Black);
        btn.AddThemeConstantOverride("outline_size", 2);
        btn.Pressed += onClick;
        return btn;
    }

    private void BuildSettingsModal()
    {
        _settingsModal = new Control
        {
            Name = "InGameSettingsModal",
            Visible = false,
            ZIndex = 18,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _settingsModal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var dim = new ColorRect { Color = new Color(0.02f, 0.04f, 0.09f, 0.65f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _settingsModal.AddChild(dim);

        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, TerrariaUiKit.HoverGold, padding: 18, name: "SettingsPanel");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 0.5f;
        panel.AnchorBottom = 0.5f;
        panel.OffsetLeft = -210f;
        panel.OffsetRight = 210f;
        panel.OffsetTop = -175f;
        panel.OffsetBottom = 175f;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);

        var title = new Label { Text = "设置", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 26, TerrariaUiKit.HoverGold, outline: 3);
        vbox.AddChild(title);
        vbox.AddChild(TerrariaUiKit.CreateDivider());

        _settingsWorldInfo = new Label { Text = "世界: Test", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(_settingsWorldInfo, 15, Colors.White, outline: 2);
        vbox.AddChild(_settingsWorldInfo);

        // Music Volume row
        var volRow = new HBoxContainer();
        volRow.AddThemeConstantOverride("separation", 10);
        var volLbl = new Label { Text = "音乐音量" };
        TerrariaUiKit.StyleLabel(volLbl, 16, Colors.White, outline: 2);
        var volSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = 0.6,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        volSlider.ValueChanged += val =>
        {
            int bus = AudioServer.GetBusIndex("Music");
            if (bus >= 0) AudioServer.SetBusVolumeLinear(bus, (float)val);
        };
        volRow.AddChild(volLbl);
        volRow.AddChild(volSlider);
        vbox.AddChild(volRow);

        var camBtn = TerrariaUiKit.CreateOptionButton("ToggleCamBtn", "切换第一 / 第三人称视角 (V)", null);
        camBtn.Pressed += () => Player?.ToggleCameraView();
        vbox.AddChild(camBtn);

        var resumeBtn = TerrariaUiKit.CreateOptionButton("ResumeBtn", "继续游戏", null);
        resumeBtn.Pressed += () =>
        {
            _settingsModal.Visible = false;
            SetPlayerInventoryOpen(false);
        };
        vbox.AddChild(resumeBtn);

        var saveExitBtn = TerrariaUiKit.CreateOptionButton("SaveExitBtn", "保存并退出到主菜单", null);
        saveExitBtn.Pressed += () =>
        {
            _settingsModal.Visible = false;
            Player?.MainScene?.SaveAndExitToMenu();
        };
        vbox.AddChild(saveExitBtn);

        panel.GetNode<MarginContainer>("Content").AddChild(vbox);
        _settingsModal.AddChild(panel);
        AddChild(_settingsModal);
    }

    private void BuildBossHealthBar()
    {
        _bossBarRoot = TerrariaUiKit.CreateNineSlicePanel(
            TerrariaUiKit.ContainerBg,
            TerrariaUiKit.HoverGold,
            padding: 8,
            name: "BossHealthBar");
        _bossBarRoot.Visible = false;
        _bossBarRoot.AnchorLeft = 0.5f;
        _bossBarRoot.AnchorRight = 0.5f;
        _bossBarRoot.AnchorTop = 1f;
        _bossBarRoot.AnchorBottom = 1f;
        _bossBarRoot.OffsetLeft = -235f;
        _bossBarRoot.OffsetRight = 235f;
        _bossBarRoot.OffsetTop = -72f;
        _bossBarRoot.OffsetBottom = -14f;
        _bossBarRoot.MouseFilter = MouseFilterEnum.Ignore;

        var hbox = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        hbox.AddThemeConstantOverride("separation", 10);

        _bossHeadIcon = new TextureRect
        {
            CustomMinimumSize = new Vector2(38f, 38f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hbox.AddChild(_bossHeadIcon);

        var barCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        barCol.AddThemeConstantOverride("separation", 3);
        hbox.AddChild(barCol);

        var topLine = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _bossNameLabel = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, Text = "" };
        TerrariaUiKit.StyleLabel(_bossNameLabel, 16, TerrariaUiKit.HoverGold, outline: 2);
        _bossHpText = new Label { Text = "" };
        TerrariaUiKit.StyleLabel(_bossHpText, 15, Colors.White, outline: 2);
        topLine.AddChild(_bossNameLabel);
        topLine.AddChild(_bossHpText);
        barCol.AddChild(topLine);

        var track = new ColorRect
        {
            CustomMinimumSize = new Vector2(0f, 14f),
            Color = new Color(0.14f, 0.04f, 0.06f, 0.92f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bossHpFill = new ColorRect
        {
            Color = new Color(0.88f, 0.14f, 0.18f, 1f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bossHpFill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        track.AddChild(_bossHpFill);
        barCol.AddChild(track);

        _bossBarRoot.GetNode<MarginContainer>("Content").AddChild(hbox);
        AddChild(_bossBarRoot);
    }

    private void UpdateBossHealthBar()
    {
        if (_bossBarRoot == null) return;
        entities.bosses.Boss? activeBoss = null;
        foreach (var node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss b && GodotObject.IsInstanceValid(b) && !b.IsDead && b.Health != null)
            {
                activeBoss = b;
                break;
            }
        }

        if (activeBoss == null)
        {
            _bossBarRoot.Visible = false;
            return;
        }

        _bossBarRoot.Visible = true;
        int cur = activeBoss.Health.CurrentHealth;
        int max = Math.Max(1, activeBoss.Health.MaxHealth);
        float ratio = Mathf.Clamp((float)cur / max, 0f, 1f);
        _bossHpFill.AnchorRight = ratio;
        _bossHpText.Text = $"{cur} / {max}";

        (string bossCn, string headTex) = activeBoss.TypeId switch
        {
            "EyeOfCthulhu" => ("克苏鲁之眼", "NPC_Head_Boss_0"),
            "KingSlime" => ("史莱姆王", "NPC_Head_Boss_7"),
            "Skeletron" => ("骷髅王", "NPC_Head_Boss_19"),
            _ => (activeBoss.TypeId, "NPC_Head_Boss_0"),
        };
        _bossNameLabel.Text = bossCn;
        _bossHeadIcon.Texture = LocalAssets.Image(headTex);
    }

    // ── HUD Construction (1:1 vanilla Main.DrawInventory coordinates) ───

    private void BuildVanillaHud()
    {
        _hudRoot = new Control { Name = "VanillaHudRoot", MouseFilter = MouseFilterEnum.Ignore };
        _hudRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_hudRoot);

        // Top-left title: shows selected item name when closed, "物品栏" when expanded
        _topTitleLabel = new Label
        {
            Name = "TopTitle",
            Position = new Vector2(36f, 4f),
            Text = "",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_topTitleLabel, 18, Colors.White, outline: 3);
        _hudRoot.AddChild(_topTitleLabel);

        // 1. Main 5x10 Inventory Layer (Row 0 always visible as Hotbar; Rows 1-4 visible on ESC)
        _mainGridLayer = new Control { Name = "MainInventoryLayer", MouseFilter = MouseFilterEnum.Ignore };
        _hudRoot.AddChild(_mainGridLayer);

        for (int i = 0; i < Inventory.MainSlots; i++)
        {
            int col = i % 10;
            int row = i / 10;
            var sw = CreateSlotWidget(
                $"InvSlot_{i}",
                new Vector2(20f + col * 48f, 28f + row * 48f),
                new Vector2(44f, 44f),
                row == 0 ? "Inventory_Back9" : "Inventory_Back",
                row == 0 ? ((col + 1) % 10).ToString() : "");
            int slotIdx = i;
            sw.Root.GuiInput += ev => OnMainSlotInput(slotIdx, ev);
            _mainGridLayer.AddChild(sw.Root);
            _mainSlots[i] = sw;
        }

        // 2. Expanded Extras: Coins (4), Ammo (4), Trash Slot
        _expandedExtrasLayer = new Control { Name = "ExpandedExtras", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _hudRoot.AddChild(_expandedExtrasLayer);

        var coinTitle = new Label { Position = new Vector2(502f, 84f), Text = "钱币", MouseFilter = MouseFilterEnum.Ignore };
        TerrariaUiKit.StyleLabel(coinTitle, 14, Colors.White, outline: 2);
        _expandedExtrasLayer.AddChild(coinTitle);

        for (int i = 0; i < _coinSlots.Length; i++)
        {
            var sw = CreateSlotWidget($"CoinSlot_{i}", new Vector2(502f, 106f + i * 34f), new Vector2(32f, 32f), "Inventory_Back");
            int idx = i;
            sw.Root.GuiInput += ev => OnCoinOrAmmoInput(isCoin: true, idx, ev);
            _expandedExtrasLayer.AddChild(sw.Root);
            _coinSlots[i] = sw;
        }

        var ammoTitle = new Label { Position = new Vector2(540f, 84f), Text = "弹药", MouseFilter = MouseFilterEnum.Ignore };
        TerrariaUiKit.StyleLabel(ammoTitle, 14, Colors.White, outline: 2);
        _expandedExtrasLayer.AddChild(ammoTitle);

        for (int i = 0; i < _ammoSlots.Length; i++)
        {
            var sw = CreateSlotWidget($"AmmoSlot_{i}", new Vector2(540f, 106f + i * 34f), new Vector2(32f, 32f), "Inventory_Back");
            int idx = i;
            sw.Root.GuiInput += ev => OnCoinOrAmmoInput(isCoin: false, idx, ev);
            _expandedExtrasLayer.AddChild(sw.Root);
            _ammoSlots[i] = sw;
        }

        // Trash slot directly below bottom-right slot of the 5x10 main grid (x = 452, y = 268)
        _trashSlot = CreateSlotWidget("TrashSlot", new Vector2(452f, 270f), new Vector2(44f, 44f), "Inventory_Back7");
        _trashSlot.Icon.Texture = LocalAssets.Image("Trash");
        _trashSlot.Icon.Modulate = new Color(1f, 1f, 1f, 0.72f);
        _trashSlot.Root.GuiInput += OnTrashSlotInput;
        _expandedExtrasLayer.AddChild(_trashSlot.Root);

        // Sort Inventory button directly beneath Coins & Ammo columns (exact vanilla screenshot placement!)
        var sortBtn = new TextureButton
        {
            Name = "SortInventoryButton",
            Position = new Vector2(506f, 248f),
            Size = new Vector2(30f, 30f),
            TextureNormal = LocalAssets.Image("UI/Sort_0"),
            TextureHover = LocalAssets.Image("UI/Sort_1"),
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            IgnoreTextureSize = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            TooltipText = "整理物品栏",
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        sortBtn.Pressed += () =>
        {
            Player?.Inventory.SortStorage();
            RefreshAllHud();
        };
        _expandedExtrasLayer.AddChild(sortBtn);

        // 3. Bottom-Left Crafting Strip (exact vanilla screenshot layout!)
        _craftLayer = new Control
        {
            Name = "VanillaCraftingLayer",
            Visible = false,
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 20f,
            OffsetTop = -278f,
            OffsetRight = 380f,
            OffsetBottom = -16f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _hudRoot.AddChild(_craftLayer);

        // Vertical recipe strip: index 0 = enlarged gold focused slot, 1..4 = fading blue slots below
        for (int i = 0; i < _craftFocusSlots.Length; i++)
        {
            bool focused = i == 0;
            float sz = focused ? 48f : 40f;
            float x = focused ? 0f : 4f;
            float y = focused ? 0f : 52f + (i - 1) * 44f;
            var sw = CreateSlotWidget(
                $"CraftSlot_{i}",
                new Vector2(x, y),
                new Vector2(sz, sz),
                focused ? "Inventory_Back14" : "Inventory_Back");
            sw.Root.Modulate = new Color(1f, 1f, 1f, focused ? 1f : MathF.Max(0.32f, 0.88f - i * 0.16f));
            int offset = i;
            sw.Root.GuiInput += ev => OnCraftSlotInput(offset, ev);
            _craftLayer.AddChild(sw.Root);
            _craftFocusSlots[i] = sw;
        }

        // "制作" title & recipe name to the right of the gold focus slot
        var craftTitle = new Label
        {
            Name = "CraftTitle",
            Position = new Vector2(58f, 2f),
            Text = "制作",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(craftTitle, 17, Colors.White, outline: 3);
        _craftLayer.AddChild(craftTitle);

        _craftResultLabel = new Label
        {
            Name = "CraftResultName",
            Position = new Vector2(104f, 4f),
            Text = "",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_craftResultLabel, 15, TerrariaUiKit.HoverGold, outline: 2);
        _craftLayer.AddChild(_craftResultLabel);

        // Horizontal ingredient slots right next to focused recipe
        _ingredientBar = new HBoxContainer
        {
            Name = "IngredientsBar",
            Position = new Vector2(56f, 28f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _ingredientBar.AddThemeConstantOverride("separation", 4);
        _craftLayer.AddChild(_ingredientBar);

        // Vanilla Crafting Grid Toggle button (UI/Craft_Toggle_0) next to the craft strip
        var craftToggle = new TextureButton
        {
            Name = "CraftGridToggle",
            Position = new Vector2(56f, 70f),
            Size = new Vector2(30f, 30f),
            TextureNormal = LocalAssets.Image("UI/Craft_Toggle_0"),
            TextureHover = LocalAssets.Image("UI/Craft_Toggle_1"),
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            IgnoreTextureSize = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            TooltipText = "展开/收起全部可制作网格",
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        craftToggle.Pressed += () =>
        {
            _craftGridExpanded = !_craftGridExpanded;
            _craftGridPopup.Visible = _craftGridExpanded;
            RefreshCraftingStrip();
        };
        _craftLayer.AddChild(craftToggle);

        _craftGridPopup = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, TerrariaUiKit.CardBorder, padding: 8, name: "CraftGridPopup");
        _craftGridPopup.Visible = false;
        _craftGridPopup.Position = new Vector2(56f, 106f);
        _craftGridPopup.Size = new Vector2(316f, 148f);
        var craftGridContainer = new GridContainer { Name = "Grid", Columns = 7 };
        craftGridContainer.AddThemeConstantOverride("h_separation", 4);
        craftGridContainer.AddThemeConstantOverride("v_separation", 4);
        _craftGridPopup.GetNode<MarginContainer>("Content").AddChild(craftGridContainer);
        _craftLayer.AddChild(_craftGridPopup);

        // 4. Bottom-Right 3x8 Equipment Columns + Defense Shield + "设置" (exact vanilla layout!)
        _equipLayer = new Control
        {
            Name = "VanillaEquipLayer",
            Visible = false,
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -240f,
            OffsetTop = -360f,
            OffsetRight = -16f,
            OffsetBottom = -16f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _hudRoot.AddChild(_equipLayer);

        // 3 columns x 8 rows (Dye | Vanity | Armor+Accessories), right-aligned
        const float eqSize = 38f;
        const float eqStep = 42f;
        float rightColX = 224f - eqSize;
        for (int row = 0; row < 8; row++)
        {
            float y = 8f + row * eqStep;
            var dye = CreateSlotWidget($"DyeSlot_{row}", new Vector2(rightColX - eqStep * 2, y), new Vector2(eqSize, eqSize), "Inventory_Back12");
            var van = CreateSlotWidget($"VanitySlot_{row}", new Vector2(rightColX - eqStep, y), new Vector2(eqSize, eqSize), "Inventory_Back8");
            var eq = CreateSlotWidget($"EquipSlot_{row}", new Vector2(rightColX, y), new Vector2(eqSize, eqSize), "Inventory_Back3");

            int r = row;
            eq.Root.GuiInput += ev => OnEquipSlotInput(r, isVanity: false, ev);
            van.Root.GuiInput += ev => OnEquipSlotInput(r, isVanity: true, ev);

            _equipLayer.AddChild(dye.Root);
            _equipLayer.AddChild(van.Root);
            _equipLayer.AddChild(eq.Root);
            _dyeSlots[row] = dye;
            _vanitySlots[row] = van;
            _equipSlots[row] = eq;
        }

        // Defense shield badge + "设置" text right beside the lower-left of the equipment columns
        var shieldTex = LocalAssets.Image("UI/Bestiary/Stat_Defense");
        if (shieldTex != null)
        {
            _equipLayer.AddChild(new TextureRect
            {
                Texture = shieldTex,
                Position = new Vector2(52f, 252f),
                Size = new Vector2(32f, 34f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        _defenseLabel = new Label
        {
            Position = new Vector2(52f, 258f),
            Size = new Vector2(32f, 24f),
            Text = "0",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(_defenseLabel, 17, Colors.White, outline: 3);
        _equipLayer.AddChild(_defenseLabel);

        var settingsBtn = new Button
        {
            Name = "VanillaSettingsButton",
            Position = new Vector2(18f, 294f),
            Size = new Vector2(82f, 40f),
            Flat = true,
            Text = "设置",
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        var font = TerrariaUiKit.GetFont();
        if (font != null) settingsBtn.AddThemeFontOverride("font", font);
        settingsBtn.AddThemeFontSizeOverride("font_size", 26);
        settingsBtn.AddThemeColorOverride("font_color", Colors.White);
        settingsBtn.AddThemeColorOverride("font_hover_color", TerrariaUiKit.HoverGold);
        settingsBtn.AddThemeColorOverride("font_outline_color", Colors.Black);
        settingsBtn.AddThemeConstantOverride("outline_size", 4);
        settingsBtn.Pressed += () =>
        {
            if (_settingsModal != null)
            {
                _settingsModal.Visible = !_settingsModal.Visible;
                if (_settingsModal.Visible && Player?.MainScene != null)
                {
                    var m = Player.MainScene;
                    _settingsWorldInfo.Text = $"世界: {m.WorldName}   时间: {m.FormattedTime}";
                }
            }
            else if (OptionsPanel != null)
            {
                OptionsPanel.Visible = !OptionsPanel.Visible;
            }
        };
        _equipLayer.AddChild(settingsBtn);

        // 5. Cursor held item overlay (follows mouse)
        _cursorVisual = new Control { Name = "CursorHeldItem", Visible = false, ZIndex = 20, MouseFilter = MouseFilterEnum.Ignore };
        _cursorIcon = new TextureRect
        {
            Size = new Vector2(36f, 36f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _cursorAmount = new Label { Position = new Vector2(16f, 20f), MouseFilter = MouseFilterEnum.Ignore };
        TerrariaUiKit.StyleLabel(_cursorAmount, 14, Colors.White, outline: 2);
        _cursorVisual.AddChild(_cursorIcon);
        _cursorVisual.AddChild(_cursorAmount);
        _hudRoot.AddChild(_cursorVisual);
    }

    private static SlotWidget CreateSlotWidget(string name, Vector2 pos, Vector2 size, string backTexName, string keyNum = "")
    {
        var root = new Control
        {
            Name = name,
            Position = pos,
            Size = size,
            CustomMinimumSize = size,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };

        var bg = new TextureRect
        {
            Name = "Bg",
            Texture = LocalAssets.Image(backTexName),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Modulate = new Color(1f, 1f, 1f, 0.88f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddChild(bg);

        var icon = new TextureRect
        {
            Name = "Icon",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        icon.AnchorLeft = 0.14f;
        icon.AnchorTop = 0.14f;
        icon.AnchorRight = 0.86f;
        icon.AnchorBottom = 0.86f;
        root.AddChild(icon);

        var keyLbl = new Label
        {
            Name = "KeyNum",
            Position = new Vector2(4f, 1f),
            Text = keyNum,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(keyLbl, 12, Colors.White, outline: 2);
        root.AddChild(keyLbl);

        var amtLbl = new Label
        {
            Name = "Amount",
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetTop = -17f,
            OffsetRight = -4f,
            HorizontalAlignment = HorizontalAlignment.Right,
            Text = "",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(amtLbl, 13, Colors.White, outline: 2);
        root.AddChild(amtLbl);

        return new SlotWidget { Root = root, Bg = bg, Icon = icon, KeyNum = keyLbl, Amount = amtLbl };
    }

    // ── ESC Toggle & Input Handling ─────────────────────────────────────

    public void TogglePlayerInventory() => SetPlayerInventoryOpen(!PlayerInventoryOpen);

    // Kept for backward compatibility with existing tests/callers
    public void ToggleCraftingPanel() => TogglePlayerInventory();

    public void OpenChest(PlacedChest chest)
    {
        _openChest = chest;
        _chestTitleLabel.Text = chest.ChestName;
        SetPlayerInventoryOpen(true);
    }

    public void SetPlayerInventoryOpen(bool open)
    {
        PlayerInventoryOpen = open;
        _expandedExtrasLayer.Visible = open;
        _craftLayer.Visible = open;
        _equipLayer.Visible = open;
        if (!open)
        {
            _openChest = null;
            if (_settingsModal != null) _settingsModal.Visible = false;
        }
        if (_chestLayer != null) _chestLayer.Visible = open && _openChest != null;
        if (_crosshair != null) _crosshair.Visible = !open;

        for (int i = 10; i < _mainSlots.Length; i++)
            _mainSlots[i].Root.Visible = open;

        // Return cursor item to inventory if closing
        if (!open && !_cursorItem.IsEmpty && !string.IsNullOrEmpty(_cursorItem.ItemId) && Player != null)
        {
            Player.Inventory.AddItem(_cursorItem.ItemId, _cursorItem.Amount);
            _cursorItem = ItemStack.Empty;
        }

        Input.MouseMode = (open || (_guideDialog?.Visible ?? false) || (_minimap?.FullscreenOpen ?? false))
            ? Input.MouseModeEnum.Visible
            : Input.MouseModeEnum.Captured;

        RefreshAllHud();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.E)
            {
                if (_openChest != null)
                {
                    SetPlayerInventoryOpen(false);
                }
                else if ((_merchantDialog?.Visible ?? false) || (_nurseDialog?.Visible ?? false) || (_guideDialog?.Visible ?? false))
                {
                    CloseAllNpcDialogs();
                }
                else
                {
                    var chest = Player?.FindNearestChest();
                    if (chest != null)
                    {
                        OpenChest(chest);
                    }
                    else
                    {
                        var npc = Player?.FindNearestNpc();
                        if (npc?.TypeId == "Merchant")
                            OpenMerchantShop();
                        else if (npc?.TypeId == "Nurse")
                            OpenNurseDialog();
                        else
                            ToggleGuideDialog();
                    }
                }
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.M && _minimap != null)
            {
                _minimap.ToggleFullscreenMap();
                Input.MouseMode = (PlayerInventoryOpen || (_guideDialog?.Visible ?? false) || _minimap.FullscreenOpen)
                    ? Input.MouseModeEnum.Visible
                    : Input.MouseModeEnum.Captured;
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Tab && _minimap != null)
            {
                _minimap.ToggleMinimapVisible();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void OnChestSlotInput(int idx, InputEvent ev)
    {
        if (!PlayerInventoryOpen || _openChest == null || Player == null || ev is not InputEventMouseButton { Pressed: true } mb) return;

        var slotStack = _openChest.Slots[idx];
        if (mb.ButtonIndex == MouseButton.Left)
        {
            if (!_cursorItem.IsEmpty && !slotStack.IsEmpty && _cursorItem.ItemId == slotStack.ItemId)
            {
                int max = ItemRegistry.Get(_cursorItem.ItemId!).MaxStack;
                int add = Math.Min(_cursorItem.Amount, max - slotStack.Amount);
                if (add > 0)
                {
                    slotStack.Amount += add;
                    _cursorItem.Amount -= add;
                    if (_cursorItem.Amount <= 0) _cursorItem = ItemStack.Empty;
                }
            }
            else
            {
                _openChest.Slots[idx] = _cursorItem;
                _cursorItem = slotStack;
            }
            RefreshAllHud();
            GetViewport().SetInputAsHandled();
        }
        else if (mb.ButtonIndex == MouseButton.Right && !slotStack.IsEmpty && !string.IsNullOrEmpty(slotStack.ItemId))
        {
            // Right-click in chest quick-moves to player inventory
            int leftover = Player.Inventory.AddItem(slotStack.ItemId, slotStack.Amount);
            _openChest.Slots[idx] = leftover > 0 ? new ItemStack(slotStack.ItemId, leftover) : ItemStack.Empty;
            RefreshAllHud();
            GetViewport().SetInputAsHandled();
        }
    }

    // ── Slot Interactions (mirrors vanilla ItemSlot.LeftClick / RightClick) ──

    private void OnMainSlotInput(int slotIdx, InputEvent ev)
    {
        if (!PlayerInventoryOpen || Player == null || ev is not InputEventMouseButton { Pressed: true } mb) return;

        var slotStack = Player.Inventory.Main[slotIdx];
        if (mb.ButtonIndex == MouseButton.Left)
        {
            // Swap cursor item with slot item (exact vanilla LeftClick behavior)
            if (!_cursorItem.IsEmpty && !slotStack.IsEmpty && _cursorItem.ItemId == slotStack.ItemId)
            {
                int max = ItemRegistry.Get(_cursorItem.ItemId!).MaxStack;
                int add = Math.Min(_cursorItem.Amount, max - slotStack.Amount);
                if (add > 0)
                {
                    slotStack.Amount += add;
                    _cursorItem.Amount -= add;
                    if (_cursorItem.Amount <= 0) _cursorItem = ItemStack.Empty;
                }
            }
            else
            {
                Player.Inventory.Main[slotIdx] = _cursorItem;
                _cursorItem = slotStack;
            }
            RefreshAllHud();
            GetViewport().SetInputAsHandled();
        }
        else if (mb.ButtonIndex == MouseButton.Right && !slotStack.IsEmpty && !string.IsNullOrEmpty(slotStack.ItemId))
        {
            // Right-click armor or accessory in inventory to quick-equip!
            var info = ItemRegistry.Get(slotStack.ItemId);
            if (info.Category == ItemCategory.Armor)
            {
                Player.EquipSelectedArmor(slotStack.ItemId);
                RefreshAllHud();
                GetViewport().SetInputAsHandled();
            }
            else if (info.Category == ItemCategory.Accessory)
            {
                Player.EquipAccessory(slotStack.ItemId);
                RefreshAllHud();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void OnCoinOrAmmoInput(bool isCoin, int idx, InputEvent ev)
    {
        if (!PlayerInventoryOpen || Player == null || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        var arr = isCoin ? Player.Inventory.Coins : Player.Inventory.Ammo;
        var prev = arr[idx];
        arr[idx] = _cursorItem;
        _cursorItem = prev;
        RefreshAllHud();
        GetViewport().SetInputAsHandled();
    }

    private void OnTrashSlotInput(InputEvent ev)
    {
        if (!PlayerInventoryOpen || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        if (!_cursorItem.IsEmpty)
        {
            _cursorItem = ItemStack.Empty;
            RefreshAllHud();
            GetViewport().SetInputAsHandled();
        }
    }

    private void OnEquipSlotInput(int row, bool isVanity, InputEvent ev)
    {
        if (!PlayerInventoryOpen || Player == null || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;

        var eq = Player.Equipment;
        ItemStack current = GetEquipSlot(eq, row, isVanity);

        // Allow empty cursor (unequip) or matching armor/accessory category
        if (!_cursorItem.IsEmpty && !string.IsNullOrEmpty(_cursorItem.ItemId))
        {
            var cat = ItemRegistry.Get(_cursorItem.ItemId).Category;
            if (row < 3 && cat != ItemCategory.Armor) return;
            if (row >= 3 && cat != ItemCategory.Accessory) return;
        }

        SetEquipSlot(eq, row, isVanity, _cursorItem);
        _cursorItem = current;
        Player.RefreshAppearance();
        RefreshAllHud();
        GetViewport().SetInputAsHandled();
    }

    private static ItemStack GetEquipSlot(Equipment eq, int row, bool isVanity) => (row, isVanity) switch
    {
        (0, false) => eq.HeadArmor,
        (1, false) => eq.BodyArmor,
        (2, false) => eq.LegsArmor,
        (>= 3, false) => eq.Accessories[row - 3],
        (>= 0 and < 3, true) => eq.VanityArmor[row],
        (>= 3, true) => eq.VanityAccessories[row - 3],
        _ => ItemStack.Empty,
    };

    private static void SetEquipSlot(Equipment eq, int row, bool isVanity, ItemStack stack)
    {
        if (!isVanity)
        {
            if (row == 0) eq.HeadArmor = stack;
            else if (row == 1) eq.BodyArmor = stack;
            else if (row == 2) eq.LegsArmor = stack;
            else eq.Accessories[row - 3] = stack;
        }
        else
        {
            if (row < 3) eq.VanityArmor[row] = stack;
            else eq.VanityAccessories[row - 3] = stack;
        }
    }

    private void OnCraftSlotInput(int offset, InputEvent ev)
    {
        if (!PlayerInventoryOpen || Player == null || ev is not InputEventMouseButton { Pressed: true } mb) return;
        if (_availableRecipes.Count == 0) return;

        if (mb.ButtonIndex == MouseButton.WheelUp)
        {
            _focusRecipeIndex = (_focusRecipeIndex - 1 + _availableRecipes.Count) % _availableRecipes.Count;
            RefreshCraftingStrip();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (mb.ButtonIndex == MouseButton.WheelDown)
        {
            _focusRecipeIndex = (_focusRecipeIndex + 1) % _availableRecipes.Count;
            RefreshCraftingStrip();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Left)
        {
            int targetIdx = (_focusRecipeIndex + offset) % _availableRecipes.Count;
            if (offset == 0)
            {
                // Click the enlarged gold focus slot -> craft 1!
                CraftingSystem.TryCraft(Player.Inventory, _availableRecipes[targetIdx]);
                RefreshAllHud();
            }
            else
            {
                _focusRecipeIndex = targetIdx;
                RefreshCraftingStrip();
            }
            GetViewport().SetInputAsHandled();
        }
    }

    // ── Live Refresh ────────────────────────────────────────────────────

    public void RefreshAllHud()
    {
        if (Player == null) return;
        var inv = Player.Inventory;

        // Top title text
        if (PlayerInventoryOpen)
        {
            _topTitleLabel.Text = "物品栏";
        }
        else
        {
            var sel = inv.SelectedItem;
            _topTitleLabel.Text = (sel != null && !sel.IsEmpty && !string.IsNullOrEmpty(sel.ItemId))
                ? ItemArt.Name(sel.ItemId)
                : "";
        }

        // Refresh 50 main slots (with vanilla enlarged gold hotbar selection when closed!)
        for (int i = 0; i < _mainSlots.Length; i++)
        {
            var sw = _mainSlots[i];
            bool isHotbar = i < 10;
            bool isSelectedHotbar = isHotbar && i == inv.SelectedIndex;

            if (!PlayerInventoryOpen && isHotbar)
            {
                float sz = isSelectedHotbar ? 50f : 42f;
                float yOff = isSelectedHotbar ? 25f : 29f;
                sw.Root.Position = new Vector2(20f + i * 48f - (isSelectedHotbar ? 3f : 0f), yOff);
                sw.Root.Size = new Vector2(sz, sz);
                sw.Bg.Texture = LocalAssets.Image(isSelectedHotbar ? "Inventory_Back14" : "Inventory_Back");
                sw.Bg.Modulate = new Color(1f, 1f, 1f, isSelectedHotbar ? 1f : 0.78f);
            }
            else
            {
                int col = i % 10;
                int row = i / 10;
                sw.Root.Position = new Vector2(20f + col * 48f, 28f + row * 48f);
                sw.Root.Size = new Vector2(44f, 44f);
                sw.Bg.Texture = LocalAssets.Image(row == 0 ? "Inventory_Back9" : "Inventory_Back");
                sw.Bg.Modulate = new Color(1f, 1f, 1f, 0.90f);
            }

            BindStack(sw, inv.Main[i]);
        }

        if (PlayerInventoryOpen)
        {
            for (int i = 0; i < _coinSlots.Length; i++) BindStack(_coinSlots[i], inv.Coins[i]);
            for (int i = 0; i < _ammoSlots.Length; i++) BindStack(_ammoSlots[i], inv.Ammo[i]);

            var eq = Player.Equipment;
            for (int row = 0; row < 8; row++)
            {
                BindStack(_equipSlots[row], GetEquipSlot(eq, row, isVanity: false));
                BindStack(_vanitySlots[row], GetEquipSlot(eq, row, isVanity: true));
            }
            _defenseLabel.Text = Player.EffectiveDefense.ToString();

            if (_openChest != null && _chestLayer.Visible)
            {
                for (int i = 0; i < PlacedChest.SlotCount; i++)
                    BindStack(_chestSlots[i], _openChest.Slots[i]);
            }

            RefreshCraftingStrip();
        }

        // Cursor held item visual
        bool hasCursor = PlayerInventoryOpen && !_cursorItem.IsEmpty && !string.IsNullOrEmpty(_cursorItem.ItemId);
        _cursorVisual.Visible = hasCursor;
        if (hasCursor)
        {
            _cursorIcon.Texture = ItemArt.Icon(_cursorItem.ItemId!);
            _cursorAmount.Text = _cursorItem.Amount > 1 ? _cursorItem.Amount.ToString() : "";
        }
    }

    private void RefreshCraftingStrip()
    {
        if (Player == null) return;
        var nearby = Player.GetNearbyStations();
        _availableRecipes.Clear();
        _availableRecipes.AddRange(CraftingSystem.GetCraftableRecipes(Player.Inventory, nearby));

        foreach (var child in _ingredientBar.GetChildren())
            child.QueueFree();

        var grid = _craftGridPopup?.GetNodeOrNull<GridContainer>("Content/Grid");
        if (grid != null)
        {
            foreach (var child in grid.GetChildren())
                child.QueueFree();
        }

        if (_availableRecipes.Count == 0)
        {
            _focusRecipeIndex = 0;
            _craftResultLabel.Text = "（暂无可制作配方）";
            for (int i = 0; i < _craftFocusSlots.Length; i++)
            {
                _craftFocusSlots[i].Root.Visible = i == 0;
                BindStack(_craftFocusSlots[i], ItemStack.Empty);
            }
            return;
        }

        _focusRecipeIndex = Math.Clamp(_focusRecipeIndex, 0, _availableRecipes.Count - 1);

        for (int i = 0; i < _craftFocusSlots.Length; i++)
        {
            bool show = i < _availableRecipes.Count;
            _craftFocusSlots[i].Root.Visible = show;
            if (!show) continue;
            var r = _availableRecipes[(_focusRecipeIndex + i) % _availableRecipes.Count];
            BindStack(_craftFocusSlots[i], new ItemStack(r.ResultItemId, r.ResultAmount));
        }

        // Render ingredients horizontally next to focused gold recipe slot
        var active = _availableRecipes[_focusRecipeIndex];
        string stationTag = string.IsNullOrEmpty(active.RequiredStation)
            ? ""
            : $" [{CraftingSystem.StationDisplayName(active.RequiredStation)}]";
        _craftResultLabel.Text = ItemArt.Name(active.ResultItemId) + stationTag;
        foreach (var (itemId, amount) in active.Ingredients)
        {
            var ingSlot = CreateSlotWidget($"Ing_{itemId}", Vector2.Zero, new Vector2(34f, 34f), "Inventory_Back4");
            ingSlot.Root.MouseFilter = MouseFilterEnum.Ignore;
            BindStack(ingSlot, new ItemStack(itemId, amount));
            _ingredientBar.AddChild(ingSlot.Root);
        }

        if (_craftGridExpanded && grid != null)
        {
            for (int i = 0; i < _availableRecipes.Count; i++)
            {
                var r = _availableRecipes[i];
                int idx = i;
                var cell = CreateSlotWidget($"CraftGrid_{i}", Vector2.Zero, new Vector2(38f, 38f),
                    i == _focusRecipeIndex ? "Inventory_Back14" : "Inventory_Back");
                BindStack(cell, new ItemStack(r.ResultItemId, r.ResultAmount));
                cell.Root.GuiInput += ev =>
                {
                    if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    {
                        _focusRecipeIndex = idx;
                        CraftingSystem.TryCraft(Player.Inventory, _availableRecipes[idx]);
                        RefreshAllHud();
                        GetViewport().SetInputAsHandled();
                    }
                };
                grid.AddChild(cell.Root);
            }
        }
    }

    private static void BindStack(SlotWidget sw, ItemStack? stack)
    {
        if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId))
        {
            sw.Icon.Texture = null;
            sw.Amount.Text = "";
            return;
        }
        sw.Icon.Texture = ItemArt.Icon(stack.ItemId);
        sw.Amount.Text = stack.Amount > 1 ? stack.Amount.ToString() : "";
    }

    // ── Guide NPC Dialogue ──────────────────────────────────────────────

    private void BuildGuideDialog()
    {
        _guideDialog = TerrariaUiKit.CreateNineSlicePanel(
            TerrariaUiKit.ContainerBg,
            TerrariaUiKit.HoverGold,
            padding: 14,
            name: "GuideDialog");
        _guideDialog.Visible = false;
        _guideDialog.AnchorLeft = 0.5f;
        _guideDialog.AnchorRight = 0.5f;
        _guideDialog.AnchorTop = 0.72f;
        _guideDialog.AnchorBottom = 0.94f;
        _guideDialog.OffsetLeft = -270f;
        _guideDialog.OffsetRight = 270f;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);

        var speaker = new Label { Text = "向导 — 泰拉瑞亚指引" };
        TerrariaUiKit.StyleLabel(speaker, 19, TerrariaUiKit.HoverGold, outline: 3);
        vbox.AddChild(speaker);
        vbox.AddChild(TerrariaUiKit.CreateDivider());

        _guideText = new Label
        {
            Text = GuideTips[0],
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(_guideText, 16, Colors.White, outline: 2);
        vbox.AddChild(_guideText);

        var btnRow = new HBoxContainer();
        btnRow.AddThemeConstantOverride("separation", 10);
        var nextBtn = TerrariaUiKit.CreateOptionButton("NextTip", "下一条帮助", null);
        nextBtn.Pressed += () =>
        {
            _guideTipIndex = (_guideTipIndex + 1) % GuideTips.Length;
            if (_guideText != null) _guideText.Text = GuideTips[_guideTipIndex];
        };
        var closeBtn = TerrariaUiKit.CreateOptionButton("CloseGuide", "关闭 (E)", null);
        closeBtn.Pressed += ToggleGuideDialog;
        btnRow.AddChild(nextBtn);
        btnRow.AddChild(closeBtn);
        vbox.AddChild(btnRow);

        _guideDialog.GetNode<MarginContainer>("Content").AddChild(vbox);
        AddChild(_guideDialog);
    }

    public void ToggleGuideDialog()
    {
        if (_guideDialog == null) return;
        bool next = !_guideDialog.Visible;
        CloseAllNpcDialogs();
        _guideDialog.Visible = next;
        SyncMouseMode();
    }

    private void CloseAllNpcDialogs()
    {
        if (_guideDialog != null) _guideDialog.Visible = false;
        if (_merchantDialog != null) _merchantDialog.Visible = false;
        if (_nurseDialog != null) _nurseDialog.Visible = false;
        SyncMouseMode();
    }

    private void SyncMouseMode()
    {
        bool anyOpen = PlayerInventoryOpen
            || (_guideDialog?.Visible ?? false)
            || (_merchantDialog?.Visible ?? false)
            || (_nurseDialog?.Visible ?? false)
            || (_settingsModal?.Visible ?? false)
            || (_minimap?.FullscreenOpen ?? false);
        Input.MouseMode = anyOpen ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
    }

    private void BuildMerchantShopDialog()
    {
        _merchantDialog = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, TerrariaUiKit.HoverGold, padding: 14, name: "MerchantShop");
        _merchantDialog.Visible = false;
        _merchantDialog.AnchorLeft = 0.5f;
        _merchantDialog.AnchorRight = 0.5f;
        _merchantDialog.AnchorTop = 0.5f;
        _merchantDialog.AnchorBottom = 0.5f;
        _merchantDialog.OffsetLeft = -270f;
        _merchantDialog.OffsetRight = 270f;
        _merchantDialog.OffsetTop = -170f;
        _merchantDialog.OffsetBottom = 170f;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);

        var header = new HBoxContainer();
        var title = new Label { Text = "商人 — 冒险补给商店", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerrariaUiKit.StyleLabel(title, 20, TerrariaUiKit.HoverGold, outline: 3);
        _merchantPurseLabel = new Label { Text = "持有: 0 铜" };
        TerrariaUiKit.StyleLabel(_merchantPurseLabel, 15, Colors.White, outline: 2);
        header.AddChild(title);
        header.AddChild(_merchantPurseLabel);
        vbox.AddChild(header);
        vbox.AddChild(TerrariaUiKit.CreateDivider());

        var grid = new GridContainer { Columns = 2, SizeFlagsVertical = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 6);
        foreach (var (itemId, cost, priceLabel) in MerchantStock)
        {
            string id = itemId;
            long c = cost;
            var btn = TerrariaUiKit.CreateOptionButton($"Buy_{id}", $"{ItemArt.Name(id)}  ({priceLabel})", null);
            btn.Icon = ItemArt.Icon(id);
            btn.Pressed += () =>
            {
                if (Player != null && Player.BuyItem(id, c))
                {
                    RefreshMerchantPurse();
                    RefreshAllHud();
                }
            };
            grid.AddChild(btn);
        }
        vbox.AddChild(grid);

        var closeBtn = TerrariaUiKit.CreateOptionButton("CloseMerchant", "关闭商店 (E)", null);
        closeBtn.Pressed += CloseAllNpcDialogs;
        vbox.AddChild(closeBtn);

        _merchantDialog.GetNode<MarginContainer>("Content").AddChild(vbox);
        AddChild(_merchantDialog);
    }

    private void RefreshMerchantPurse()
    {
        if (_merchantPurseLabel == null || Player == null) return;
        long total = Player.TotalCopperCoins;
        long g = total / 10_000;
        long s = (total % 10_000) / 100;
        long c = total % 100;
        _merchantPurseLabel.Text = $"持有: {g}金 {s}银 {c}铜";
    }

    public void OpenMerchantShop()
    {
        if (_merchantDialog == null) return;
        CloseAllNpcDialogs();
        RefreshMerchantPurse();
        _merchantDialog.Visible = true;
        SyncMouseMode();
    }

    private void BuildNurseDialog()
    {
        _nurseDialog = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, TerrariaUiKit.HoverGold, padding: 14, name: "NurseDialog");
        _nurseDialog.Visible = false;
        _nurseDialog.AnchorLeft = 0.5f;
        _nurseDialog.AnchorRight = 0.5f;
        _nurseDialog.AnchorTop = 0.68f;
        _nurseDialog.AnchorBottom = 0.92f;
        _nurseDialog.OffsetLeft = -240f;
        _nurseDialog.OffsetRight = 240f;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);

        var speaker = new Label { Text = "护士 — 生命治疗" };
        TerrariaUiKit.StyleLabel(speaker, 19, TerrariaUiKit.HoverGold, outline: 3);
        vbox.AddChild(speaker);
        vbox.AddChild(TerrariaUiKit.CreateDivider());

        _nurseText = new Label
        {
            Text = "让我看看你的伤势，需要立刻恢复全部生命值吗？",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(_nurseText, 16, Colors.White, outline: 2);
        vbox.AddChild(_nurseText);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var healBtn = TerrariaUiKit.CreateOptionButton("NurseHealBtn", "治疗至满血", null);
        healBtn.Pressed += () =>
        {
            if (Player != null && Player.HealAtNurse())
            {
                if (_nurseText != null) _nurseText.Text = "已经全部治好啦，冒险小心！";
                RefreshAllHud();
            }
            else if (_nurseText != null)
            {
                _nurseText.Text = "你现在健康得很，不需要治疗哦。";
            }
        };
        var closeBtn = TerrariaUiKit.CreateOptionButton("CloseNurse", "关闭 (E)", null);
        closeBtn.Pressed += CloseAllNpcDialogs;
        row.AddChild(healBtn);
        row.AddChild(closeBtn);
        vbox.AddChild(row);

        _nurseDialog.GetNode<MarginContainer>("Content").AddChild(vbox);
        AddChild(_nurseDialog);
    }

    public void OpenNurseDialog()
    {
        if (_nurseDialog == null) return;
        CloseAllNpcDialogs();
        if (_nurseText != null && Player != null)
            _nurseText.Text = $"当前生命 {Player.Health} / {Player.EffectiveMaxHealth}，需要立刻恢复全部生命值吗？";
        _nurseDialog.Visible = true;
        SyncMouseMode();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Player != null)
        {
            Hearts.SetHp(Player.Health);
            Hearts.SetHpMax(Player.EffectiveMaxHealth);
            Stars.SetMp(Player.Mana);
            Stars.SetMpMax(Player.EffectiveMaxMana);
            UpdateBossHealthBar();

            if (_cursorVisual.Visible)
                _cursorVisual.Position = GetViewport().GetMousePosition() + new Vector2(10f, 10f);

            int hash = ComputeHudHash();
            if (hash != _lastStateHash || PlayerInventoryOpen != _lastOpenState)
            {
                _lastStateHash = hash;
                _lastOpenState = PlayerInventoryOpen;
                RefreshAllHud();
            }
        }
        else
        {
            Hearts.SetHp(100);
            Hearts.SetHpMax(460);
            Stars.SetMp(50);
            Stars.SetMpMax(200);
        }
    }

    private int ComputeHudHash()
    {
        if (Player == null) return 0;
        unchecked
        {
            int h = 17;
            h = h * 31 + Player.Inventory.SelectedIndex;
            h = h * 31 + Player.EffectiveDefense;
            foreach (var s in Player.Inventory.Main)
            {
                h = h * 31 + (s?.ItemId?.GetHashCode() ?? 0);
                h = h * 31 + (s?.Amount ?? 0);
            }
            return h;
        }
    }

    public bool PointInUi(Vector2 point)
    {
        if (PlayerInventoryOpen) return true; // Any click while inventory is open interacts with UI, never swings weapon!
        if (_settingsModal != null && _settingsModal.Visible) return true;
        if (_minimap != null && _minimap.PointInMinimap(point)) return true;
        if (_guideDialog != null && _guideDialog.Visible && _guideDialog.GetGlobalRect().HasPoint(point)) return true;
        if (_merchantDialog != null && _merchantDialog.Visible && _merchantDialog.GetGlobalRect().HasPoint(point)) return true;
        if (_nurseDialog != null && _nurseDialog.Visible && _nurseDialog.GetGlobalRect().HasPoint(point)) return true;
        // Top-left hotbar rect
        if (new Rect2(16f, 20f, 496f, 64f).HasPoint(point)) return true;
        return Hearts.GetGlobalRect().HasPoint(point) || Stars.GetGlobalRect().HasPoint(point);
    }
}
