using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>Coordinates the in-world HUD, inventory, containers, map and town conversations.</summary>
public partial class MainGameUi : Control
{
    [Export] public Player Player { get; set; }
    [Export] public Control Crosshair { get; set; }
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

    private Control _hudRoot = null!;
    private Label _topTitleLabel = null!;
    private Control _expandedExtrasLayer = null!;
    private readonly SlotWidget[] _mainSlots = new SlotWidget[Inventory.MainSlots];
    private readonly SlotWidget[] _coinSlots = new SlotWidget[4];
    private readonly SlotWidget[] _ammoSlots = new SlotWidget[4];
    private SlotWidget _trashSlot = null!;

    // Minimap, Chest UI & In-Game Settings Menu
    private MinimapWidget _minimap = null!;
    private PlacedChest? _openChest;
    private string _openChestKey = string.Empty;
    private PlacedChest? _pendingChest;
    private string _pendingChestKey = string.Empty;
    private Control _chestLayer = null!;
    private readonly SlotWidget[] _chestSlots = new SlotWidget[PlacedChest.SlotCount];
    private Label _chestTitleLabel = null!;
    private Control _settingsModal = null!;
    private AudioStreamPlayer _effects = null!;

    private ItemStack _cursorItem
    {
        get => Player.Inventory.Held;
        set => Player.Inventory.Held = value;
    }

    private BossHealthBar _bossBar = null!;
    private PvpTeamIconsWidget _pvpIcons = null!;
    private MultiplayerHudOverlay _multiplayerOverlay = null!;
    public MultiplayerHudOverlay MultiplayerOverlayForTest => _multiplayerOverlay;
    public PvpTeamIconsWidget PvpTeamIconsForTest => _pvpIcons;
    public MinimapWidget MinimapForTest => _minimap;
    public Rect2 PvpIconsRectForTest => _pvpIcons != null ? new Rect2(_pvpIcons.Position, _pvpIcons.Size) : default;
    private JourneyMenu _journeyMenu = null!;
    public JourneyMenu JourneyPowersMenu => _journeyMenu;

    private int _lastStateHash;
    private bool _lastOpenState;

    public override void _Ready()
    {
        base._Ready();
        ProcessMode = ProcessModeEnum.Always;

        InventoryUI.Visible = false;
        InventoryUI.ProcessMode = ProcessModeEnum.Disabled;
        _effects = new AudioStreamPlayer { Name = "UiEffects", Bus = "Effects", MaxPolyphony = 4 };
        AddChild(_effects);
        Settings.Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;

        BuildVanillaHud();
        BuildStatusHud();
        BuildChatHud();
        BuildMinimap();
        BuildInfoHud();
        BuildChestUi();
        BuildSettingsModal();
        BuildBossHealthBar();
        BuildPvpIcons();
        BuildMultiplayerOverlay();
        BuildJourneyMenu();
        BuildTownUi();
        BuildPylonUi();
        BuildAchievementPopups();
        BuildAchievementAdvisor();
        BuildDeathOverlayHud();
        LayoutHud();
        SetPlayerInventoryOpen(false);
        InitializeIngameExtras();
    }

    public override void _ExitTree()
    {
        ReleaseGameplayPause();
        ReleaseIngameExtras();
        TeardownAchievementPopups();
        if (_effects != null && GodotObject.IsInstanceValid(_effects))
        {
            _effects.Stop();
            _effects.Stream = null;
        }
        base._ExitTree();
    }

    private void BuildJourneyMenu()
    {
        _journeyMenu = new JourneyMenu { Name = "JourneyPowersMenu", Player = Player, OnClosed = SyncMouseMode };
        AddChild(_journeyMenu);
    }

    public void BindWorldSystems(DayCycle cycle, world.WorldEventManager events)
    {
        _hudEvents = events;
        if (_journeyMenu != null)
        {
            _journeyMenu.Player = Player;
            _journeyMenu.Cycle = cycle;
            _journeyMenu.Events = events;
        }
    }

    public void ToggleJourneyMenu()
    {
        if (_journeyMenu == null) return;
        _journeyMenu.Visible = !_journeyMenu.Visible;
        Sound(_journeyMenu.Visible ? "Menu_Open" : "Menu_Close");
        SyncMouseMode();
    }

    private void BuildMinimap()
    {
        _minimap = new MinimapWidget { Name = "MinimapWidget", Player = Player };
        _hudRoot.AddChild(_minimap);
        _minimap.PylonSelected = pylon => TryMapTeleportToPylon(pylon);
        _minimap.ModeChanged = () =>
        {
            if (_minimap.FullscreenOpen && PlayerInventoryOpen) SetPlayerInventoryOpen(false);
            _minimap.LayoutMap(PlayerInventoryOpen);
            LayoutEquipment();
            SyncMouseMode();
        };
    }

    private void BuildChestUi()
    {
        // Vanilla ChestUI.DrawSlots: inventoryScale 0.755, grid origin (73, invBottom 258).
        const float chestScale = 0.755f;
        const float chestPitch = 56f * chestScale;
        const float chestSlotSide = 52f * chestScale;
        _chestLayer = new Control
        {
            Name = "VanillaChestLayer",
            Visible = false,
            Position = new Vector2(73f, 258f),
            Size = new Vector2(560f * chestScale, 224f * chestScale),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _hudRoot.AddChild(_chestLayer);

        // Vanilla ChestUI.DrawName draws at (504, invBottom) with white MouseText.
        _chestTitleLabel = Caption(_chestLayer, "ChestTitle", Tr("Main.Terraria3D.Chest.Default"), 431f, -2f, 19);
        _chestTitleLabel.Name = "ChestTitle";

        for (int i = 0; i < PlacedChest.SlotCount; i++)
        {
            int col = i % 10;
            int row = i / 10;
            var sw = CreateSlotWidget(
                $"ChestSlot_{i}",
                new Vector2(Mathf.Floor(col * chestPitch), Mathf.Floor(row * chestPitch)),
                new Vector2(chestSlotSide, chestSlotSide),
                "Inventory_Back2");
            int idx = i;
            sw.Root.GuiInput += ev => OnChestSlotInput(idx, ev);
            _chestLayer.AddChild(sw.Root);
            _chestSlots[i] = sw;
        }

        // Vanilla ChestUI.DrawButtons: left edge x=506, text center y=invBottom+40+ID*26.
        var actions = Layer(_chestLayer, "ChestActions", 506f - 73f, 0f);
        void AddAction(string text, Action onClick, int index) =>
            AddChestActionButton(actions, text, onClick, index);
        AddAction(Tr("Main.Terraria3D.Chest.LootAll"), () =>
        {
            if (_openChest != null && Player != null) { _openChest.LootAll(Player.Inventory); RefreshAllHud(); }
        }, 0);
        AddAction(Tr("Main.Terraria3D.Chest.DepositAll"), () =>
        {
            if (_openChest != null && Player != null) { _openChest.DepositAll(Player.Inventory); RefreshAllHud(); }
        }, 1);
        AddAction(Tr("Main.Terraria3D.Chest.QuickStack"), () =>
        {
            if (_openChest != null && Player != null) { _openChest.QuickStack(Player.Inventory); RefreshAllHud(); }
        }, 2);
    }

    private void BuildBossHealthBar()
    {
        _bossBar = new BossHealthBar { Name = "BossHealthBar" };
        _hudRoot.AddChild(_bossBar);
    }

    private void BuildMultiplayerOverlay()
    {
        _multiplayerOverlay = new MultiplayerHudOverlay { Name = "MultiplayerHudOverlay", Player = Player };
        AddChild(_multiplayerOverlay);
    }

    private void BuildPvpIcons()
    {
        _pvpIcons = new PvpTeamIconsWidget
        {
            Name = "PvpTeamIcons",
            Player = Player,
            Visible = false,
            ZIndex = 2,
        };
        _hudRoot.AddChild(_pvpIcons);
        _pvpIcons.StateChanged = () => RefreshAllHud();
        LayoutPvpIcons();
    }

    private void LayoutPvpIcons()
    {
        if (_pvpIcons == null || _hudRoot == null) return;
        // Vanilla Main.DrawPVPIcons anchor: num = 52*0.6 = 31; num2 = 707 - 4*num + screenWidth - 800;
        // num3 = 114 + mH + num*2 + num/2 - 12, where mH = 256 when the corner minimap is open.
        float screenWidth = _hudRoot.Size.X;
        float mH = _minimap != null && _minimap.CornerVisible ? 256f : 0f;
        const float invScale = 0.6f;
        float num = 52f * invScale;
        float num2 = 707f - num * 4f + screenWidth - 800f;
        float num3 = 114f + mH + num * 2f + num / 2f - 12f;
        _pvpIcons.Position = new Vector2(Mathf.Floor(num2 - 10f), Mathf.Floor(num3));
    }

    private net.NetworkEntityProxy? _bossProxyTargetForTest;

    private void UpdateBossHealthBar()
    {
        entities.bosses.Boss? target = null;
        net.NetworkEntityProxy? proxyTarget = null;
        float nearest = float.PositiveInfinity;
        if (Player?.MainScene is { } main)
        {
            main.SpatialIndex.PruneBosses();
            var bosses = main.SpatialIndex.ActiveBosses;
            for (int i = 0; i < bosses.Count; i++)
            {
                var boss = bosses[i];
                if (boss.IsDead || boss.IsQueuedForDeletion()) continue;
                float distance = Player.GlobalPosition.DistanceSquaredTo(boss.GlobalPosition);
                if (distance >= nearest) continue;
                nearest = distance;
                target = boss;
            }
            if (GetTree() != null && GetTree().HasGroup("network_proxy"))
            {
                foreach (var node in GetTree().GetNodesInGroup("network_proxy"))
                {
                    if (node is not net.NetworkEntityProxy proxy || !GodotObject.IsInstanceValid(proxy) ||
                        !proxy.IsBoss || proxy.IsDead || proxy.IsQueuedForDeletion()) continue;
                    float distance = Player.GlobalPosition.DistanceSquaredTo(proxy.GlobalPosition);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    target = null;
                    proxyTarget = proxy;
                }
            }
        }
        _bossProxyTargetForTest = proxyTarget;
        _bossBar.Position = new Vector2(Mathf.Floor(_hudRoot.Size.X / 2f) - 260f, _hudRoot.Size.Y - 85f);
        if (proxyTarget != null)
            _bossBar.UpdateBossProxy(proxyTarget.TypeId, proxyTarget.Health, proxyTarget.MaxHealth,
                proxyTarget.BossPhaseIndex, proxyTarget.IsDead);
        else
            _bossBar.UpdateBoss(target);
    }

    public bool BossBarShowsNetworkProxyForTest => _bossProxyTargetForTest != null && _bossBar.Visible;
    public string BossBarTypeForTest => _bossProxyTargetForTest?.TypeId ?? string.Empty;

    public void TogglePlayerInventory() => SetPlayerInventoryOpen(!PlayerInventoryOpen);
    public void ToggleCraftingPanel() => TogglePlayerInventory();

    public void HandleEscape()
    {
        if (_settingsModal.Visible) CloseSettings();
        else if (MultilinePromptOpen) CancelMultilinePrompt();
        else if (ChatOpen) CloseChat();
        else if (_journeyMenu?.Visible == true) ToggleJourneyMenu();
        else if (_bestiary.Visible || _emotes.Visible) CloseUtilities();
        else if (_minimap.FullscreenOpen) ToggleMap();
        else if (_recipePanel.Visible && !_guideSearch) ToggleRecipePanel();
        else if (PylonMenuOpen) ClosePylonPanel();
        else if (ReforgeOpen) CloseConversation();
        else if (IsTalking) CloseConversation();
        else TogglePlayerInventory();
    }

    public string OpenChestKey => _openChestKey;
    public int OpenBankContainerIndex =>
        _openChest is { IsPlayerBankView: true } bankView ? bankView.BankContainerIndex : 0;
    /// <summary>Vanilla has no locked-chest chat line; keep the denial feedback out of the chat monitor.</summary>
    public string LastChestLockDeniedMessage { get; private set; } = string.Empty;

    /// <summary>
    /// Open one of the player's shared personal banks (Piggy Bank -2, Safe -3,
    /// Defender's Forge -4, Void Vault -5) using the vanilla ChestUI layout.
    /// </summary>
    public bool OpenBank(int containerIndex) => OpenBankAt(containerIndex, null);

    public bool OpenBankAt(int containerIndex, Node3D? anchor)
    {
        if (Player == null) return false;
        var slots = Player.GetBankSlots(containerIndex);
        if (slots == null) return false;
        if (PylonMenuOpen) ClosePylonPanel();
        if (IsTalking) EndConversation();
        if (_openChest != null) SetPlayerInventoryOpen(false);
        _pendingChest = null;
        _pendingChestKey = string.Empty;
        var view = PlacedChest.CreatePlayerBankView(containerIndex, slots, anchor);
        _openChest = view;
        _openChestKey = string.Empty;
        _chestTitleLabel.Text = view.DisplayName;
        SetPlayerInventoryOpen(true);
        return true;
    }

    public bool OpenChest(PlacedChest chest)
    {
        if (chest == null) return false;
        if (!chest.IsPlayerBankView &&
            PlacedChest.TryGetBankContainerForChestKey(chest.ChestKey, out int bankContainerIndex))
        {
            // Migrate any world-stored contents from the pre-bank Defender's Forge
            // implementation into the player's shared bank once it is opened.
            if (bankContainerIndex == PlacedChest.DefendersForgeContainerIndex &&
                Player?.GetBankSlots(bankContainerIndex) is { } bankSlots)
            {
                bool migrated = false;
                var legacyView = PlacedChest.CreatePlayerBankView(bankContainerIndex, bankSlots, null);
                for (int i = 0; i < PlacedChest.SlotCount; i++)
                {
                    var legacy = chest.Slots[i];
                    if (legacy.IsEmpty || string.IsNullOrEmpty(legacy.ItemId)) continue;
                    int leftover = legacyView.AddItem(legacy.ItemId, legacy.Amount, legacy.PrefixId);
                    chest.Slots[i] = leftover > 0
                        ? new ItemStack(legacy.ItemId, leftover, legacy.PrefixId)
                        : ItemStack.Empty;
                    migrated = true;
                }
                legacyView.Free();
                if (migrated) chest.NotifyNetworkChanged();
            }
            return OpenBankAt(bankContainerIndex, chest);
        }
        var main = Player?.MainScene;
        if (chest.IsLocked && !chest.CanUnlock(main, Player?.Inventory)) return false;
        if (PylonMenuOpen) ClosePylonPanel();
        if (IsTalking) EndConversation();
        if (_openChest != null && _openChest != chest) SetPlayerInventoryOpen(false);
        var net = main?.Network;
        if (net != null && net.SessionActive)
        {
            string key = net.ChestKeyFor(chest);
            if (net.IsHosting)
            {
                if (!net.TryAcquireHostChestLock(key, 1, Player?.PlayerName))
                {
                    LastChestLockDeniedMessage = string.Format(
                        Tr("Main.Terraria3D.Chest.LockedBy"), net.LastChestLockDeniedHolder);
                    return false;
                }
                if (chest.IsLocked)
                {
                    if (!chest.TryUnlock(main, Player?.Inventory))
                    {
                        net.ReleaseHostChestLock(key, 1);
                        return false;
                    }
                    net.NotifyChestLockStateChanged(chest);
                }
                OpenChestNow(chest, key);
                return true;
            }
            _pendingChest = chest;
            _pendingChestKey = key;
            net.RequestChestLockRemote(key);
            return true;
        }
        if (chest.IsLocked && !chest.TryUnlock(main, Player?.Inventory)) return false;
        OpenChestNow(chest, string.Empty);
        return true;
    }

    private void OpenChestNow(PlacedChest chest, string key)
    {
        _openChest = chest;
        chest.SetOpen(true);
        Player?.MainScene?.Network?.NotifyChestOpen(chest, true);
        _openChestKey = key;
        _chestTitleLabel.Text = chest.DisplayName;
        SetPlayerInventoryOpen(true);
    }

    private void PollChestLockResults()
    {
        var net = Player?.MainScene?.Network;
        if (net == null) return;
        while (net.TryConsumeChestLockResult(out string key, out bool granted, out string holder))
        {
            if (string.IsNullOrEmpty(_pendingChestKey) || key != _pendingChestKey) continue;
            var chest = _pendingChest;
            _pendingChest = null;
            _pendingChestKey = string.Empty;
            if (granted)
            {
                if (chest != null && IsInstanceValid(chest) && Player != null &&
                    Player.GlobalPosition.DistanceSquaredTo(chest.GlobalPosition) <= 8f * 8f)
                {
                    if (chest.IsLocked)
                    {
                        if (!chest.TryUnlock(Player.MainScene, Player.Inventory))
                        {
                            net.ReleaseChestLockKey(key);
                            continue;
                        }
                        net.RequestChestUnlockRemote(chest);
                    }
                    OpenChestNow(chest, key);
                }
                else
                    net.ReleaseChestLockKey(key);
            }
            else
            {
                LastChestLockDeniedMessage = string.Format(
                    Tr("Main.Terraria3D.Chest.LockedBy"), holder);
            }
        }
    }

    public void SetPlayerInventoryOpen(bool open)
    {
        if (_settingsModal.Visible) CloseSettings();
        if (open != PlayerInventoryOpen) Sound(open ? "Menu_Open" : "Menu_Close");
        PlayerInventoryOpen = open;
        if (!open)
        {
            Player?.ClearNewAndShinyHighlights();
            ResetHousingMode();
            if (_housingStatus != null && GodotObject.IsInstanceValid(_housingStatus))
                _housingStatus.Text = Tr("Main.Terraria3D.Housing.SelectPrompt");
            if (_dresser != null)
            {
                if (IsInstanceValid(_dresser)) _dresser.SetOpen(false);
                _dresser = null;
                _clothesPanel!.Hide();
                _hudRoot.Show();
            }
            _bannerPage = _bannerGrid = false;
            _repeatBanner = null;
            if (IsTalking) EndConversation();
            var closingChest = IsInstanceValid(_openChest) ? _openChest : null;
            string closingKey = _openChestKey;
            if (closingChest != null)
            {
                closingChest.SetOpen(false);
                if (!string.IsNullOrEmpty(closingKey))
                    Player?.MainScene?.Network?.NotifyChestOpen(closingChest, false);
            }
            if (!string.IsNullOrEmpty(closingKey))
                Player?.MainScene?.Network?.ReleaseChestLockKey(closingKey);
            _openChest = null;
            _openChestKey = string.Empty;
            if (closingChest is { IsPlayerBankView: true } && GodotObject.IsInstanceValid(closingChest))
                closingChest.Free();
            _pendingChest = null;
            _pendingChestKey = string.Empty;
            _settingsModal.Visible = false;
            _settingsHovered = false;
            _recipePanel.Visible = false;
            _recipeFocusY = 0f;
            _recipeAnimTicks = 0f;
            CloseUtilities();
            Player?.Inventory.StowHeld();
        }
        _minimap.LayoutMap(open);
        _expandedExtrasLayer.Visible = open;
        if (_pvpIcons != null)
        {
            _pvpIcons.Visible = open && Player?.MainScene?.Network is { SessionActive: true };
            if (_pvpIcons.Visible) _pvpIcons.QueueRedraw();
        }
        _craftLayer.Visible = open;
        _equipLayer.Visible = open;
        _chestLayer.Visible = open && _openChest != null;
        for (int i = 10; i < _mainSlots.Length; i++)
            _mainSlots[i].Root.Visible = open;
        SyncMouseMode();
        RefreshAllHud();
    }

    private void Sound(string id)
    {
        RecordIngameOptionSound(id);
        if (_effects == null || DisplayServer.GetName() == "headless") return;
        _effects.Stream = LocalAssets.Sound(id);
        if (_effects.Stream != null) _effects.Play();
    }

    private void ToggleMap()
    {
        _minimap.ToggleFullscreenMap();
        SyncMouseMode();
    }

    public override void _UnhandledKeyInput(InputEvent ev)
    {
        if (ev is not InputEventKey { Pressed: true, Echo: false } key || _settingsModal.Visible) return;
        if (MultilinePromptOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CancelMultilinePrompt();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (ChatOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CloseChat();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (DresserOpen) return;
        if (key.IsActionPressed("LockOn3D") && !IsTalking)
        {
            CycleLockOnTarget();
            GetViewport().SetInputAsHandled();
            return;
        }
        if ((key.Keycode == Key.Enter || key.Keycode == Key.KpEnter) &&
            !key.AltPressed && !key.CtrlPressed && !key.MetaPressed && CanOpenChat())
        {
            OpenChat();
            GetViewport().SetInputAsHandled();
            return;
        }
        switch (key.Keycode)
        {
            case Key.E when !_minimap.FullscreenOpen:
                if (IsTalking) CloseConversation();
                else if (_openChest != null) SetPlayerInventoryOpen(false);
                else if (PylonMenuOpen) ClosePylonPanel();
                else if (Player?.TryUseWarTableNearby() == true)
                {
                    // Vanilla War Table (tile 464) interaction grants Strategist (+1 sentry).
                }
                else if (Player?.TrySkipOldOnesArmyWaveByInteraction() == true)
                {
                    // Vanilla Eternia Crystal Stand interaction cuts the between-wave wait to 1s.
                }
                else if (!TryTalkAt(PointerPosition()))
                {
                    if (Player?.FindNearestChest() is { } chest) OpenChest(chest);
                    else TryOpenPylonPanelNearby();
                }
                break;
            case Key.M when !IsTalking:
                ToggleMap();
                break;
            case Key.J when !IsTalking && !_minimap.FullscreenOpen:
                ToggleJourneyMenu();
                break;
            case Key.Tab when !IsTalking && !_minimap.FullscreenOpen:
                _minimap.ToggleMinimapVisible();
                LayoutHud();
                break;
            case Key.T when !IsTalking && !_minimap.FullscreenOpen:
                DropSelectedOrCursorItem();
                break;
            case Key.F1 when !IsTalking && !_minimap.FullscreenOpen:
                SwitchLoadoutHotkey(0);
                break;
            case Key.F2 when !IsTalking && !_minimap.FullscreenOpen:
                SwitchLoadoutHotkey(1);
                break;
            case Key.F3 when !IsTalking && !_minimap.FullscreenOpen:
                SwitchLoadoutHotkey(2);
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    private static bool IsSlotPress(InputEvent ev) =>
        ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right };

    private void Exchange(ItemStack[] items, int index, bool single)
    {
        var stack = items[index];
        if (single)
        {
            if (stack.IsEmpty || (!_cursorItem.IsEmpty && (_cursorItem.ItemId != stack.ItemId ||
                _cursorItem.PrefixId != stack.PrefixId || _cursorItem.Amount >= stack.MaxStack))) return;
            _cursorItem = new ItemStack(stack.ItemId!, _cursorItem.Amount + 1, stack.PrefixId);
            if (--stack.Amount == 0) items[index] = ItemStack.Empty;
        }
        else if (!stack.IsEmpty && stack.ItemId == _cursorItem.ItemId && stack.PrefixId == _cursorItem.PrefixId) stack.Merge(_cursorItem);
        else (items[index], _cursorItem) = (_cursorItem, stack);
    }

    private void OnChestSlotInput(int idx, InputEvent ev)
    {
        if (!PlayerInventoryOpen || _openChest == null || !IsSlotPress(ev)) return;
        var mouse = (InputEventMouseButton)ev;
        var stack = _openChest.Slots[idx];
        stack.NewAndShiny = false;
        if (mouse.CtrlPressed && !GameSettings.DisableQuickTrash && GameSettings.DisableLeftShiftTrashCan &&
            !stack.IsEmpty && !stack.IsFavorite)
        {
            QuickTrashArraySlot(_openChest.Slots, idx);
            return;
        }
        if (mouse.ShiftPressed && !stack.IsEmpty)
        {
            int left = Player.Inventory.AddItem(stack.ItemId!, stack.Amount, stack.PrefixId);
            _openChest.Slots[idx] = left == 0 ? ItemStack.Empty : new ItemStack(stack.ItemId!, left, stack.PrefixId);
        }
        else Exchange(_openChest.Slots, idx, mouse.ButtonIndex == MouseButton.Right);
        FinishSlotInput();
    }

    private void OnMainSlotInput(int index, InputEvent ev)
    {
        if (!PlayerInventoryOpen || !IsSlotPress(ev)) return;
        var mouse = (InputEventMouseButton)ev;
        var main = Player.Inventory.Main;
        var stack = main[index];
        stack.NewAndShiny = false;
        bool right = mouse.ButtonIndex == MouseButton.Right;
        // Vanilla ItemSlot.OverrideHover/LeftClick: hold FavoriteKey (LeftAlt) + left-click toggles favorite.
        if (!right && mouse.AltPressed && !stack.IsEmpty)
        {
            stack.IsFavorite = !stack.IsFavorite;
            Sound("Menu_Tick");
            FinishSlotInput(false);
            return;
        }
        bool canQuickTrash = !GameSettings.DisableQuickTrash && !stack.IsEmpty && !stack.IsFavorite;
        if (canQuickTrash && mouse.CtrlPressed && GameSettings.DisableLeftShiftTrashCan)
        {
            QuickTrashMainSlot(index);
            return;
        }
        if (_guideSearch && (mouse.ShiftPressed || right) && !stack.IsEmpty) LookupMaterial(stack.ItemId);
        else if (mouse.ShiftPressed && !stack.IsEmpty && ShopOpen)
        {
            if (Sell(stack)) main[index] = ItemStack.Empty;
        }
        else if (mouse.ShiftPressed && !stack.IsEmpty && _openChest != null)
        {
            if (!_openChest.CanAcceptFromInventory(stack))
            {
                FinishSlotInput(false);
                return;
            }
            int left = _openChest.AddItem(stack.ItemId!, stack.Amount, stack.PrefixId);
            main[index] = left == 0 ? ItemStack.Empty : new ItemStack(stack.ItemId!, left, stack.PrefixId);
        }
        else if (canQuickTrash && mouse.ShiftPressed && !GameSettings.DisableLeftShiftTrashCan &&
                 !ShopOpen && _openChest == null && !_guideSearch)
        {
            QuickTrashMainSlot(index);
            return;
        }
        else if (right && _cursorItem.IsEmpty && Player.TryToggleFlaironForm(stack))
        {
            Sound("Menu_Tick");
            FinishSlotInput(false);
            return;
        }
        else if (right && _cursorItem.IsEmpty && Player.IsGuideBookItem(stack.ItemId))
        {
            // Vanilla HasItemSwap only swaps stack==1 and never equips the book.
            Player.TryToggleGuideBook(stack);
            FinishSlotInput(false);
            return;
        }
        else if (right && _cursorItem.IsEmpty && FishingCrateLoot.IsFishingCrate(stack.ItemId))
            Player.OpenLegacyCrate(index);
        else if (right && _cursorItem.IsEmpty && stack.Type?.Category == ItemCategory.Armor)
            Player.EquipArmorFromInventorySlot(index);
        else if (right && _cursorItem.IsEmpty && !string.IsNullOrEmpty(stack.ItemId) &&
            (stack.Type?.Category == ItemCategory.Accessory || stack.ItemId == "EchoMonolith"))
            Player.EquipAccessoryFromInventorySlot(index);
        else Exchange(main, index, right);
        FinishSlotInput();
    }

    private void QuickTrashMainSlot(int index)
    {
        var main = Player.Inventory.Main;
        var stack = main[index];
        if (stack.IsEmpty || stack.IsFavorite) return;
        Player.Inventory.Trash = stack;
        main[index] = ItemStack.Empty;
        Sound("Menu_Tick");
        FinishSlotInput();
    }

    private void QuickTrashArraySlot(ItemStack[] array, int index)
    {
        var stack = array[index];
        if (stack.IsEmpty || stack.IsFavorite) return;
        Player.Inventory.Trash = stack;
        array[index] = ItemStack.Empty;
        Sound("Menu_Tick");
        FinishSlotInput();
    }

    private void FinishSlotInput(bool playGrabSound = true)
    {
        if (_openChest != null && IsInstanceValid(_openChest))
            _openChest.NotifyNetworkChanged();
        if (playGrabSound) Sound("Grab");
        RefreshAllHud();
        GetViewport().SetInputAsHandled();
    }

    private void OnCoinOrAmmoInput(bool isCoin, int idx, InputEvent ev)
    {
        if (!PlayerInventoryOpen || !IsSlotPress(ev)) return;
        if (!_cursorItem.IsEmpty && (isCoin ? Inventory.CoinCopperValue(_cursorItem.ItemId) <= 0 :
            _cursorItem.Type?.Category != ItemCategory.Ammo)) return;
        var array = isCoin ? Player.Inventory.Coins : Player.Inventory.Ammo;
        var mouse = (InputEventMouseButton)ev;
        array[idx].NewAndShiny = false;
        bool quickTrash = !GameSettings.DisableQuickTrash && !array[idx].IsEmpty && !array[idx].IsFavorite &&
            ((mouse.CtrlPressed && GameSettings.DisableLeftShiftTrashCan) ||
             (mouse.ShiftPressed && !GameSettings.DisableLeftShiftTrashCan));
        if (quickTrash)
        {
            QuickTrashArraySlot(array, idx);
            return;
        }
        Exchange(array, idx, mouse.ButtonIndex == MouseButton.Right);
        FinishSlotInput();
    }

    private void OnTrashSlotInput(InputEvent ev)
    {
        if (!PlayerInventoryOpen || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        if (_cursorItem.IsEmpty)
        {
            _cursorItem = Player.Inventory.Trash;
            Player.Inventory.Trash = ItemStack.Empty;
        }
        else
        {
            Player.Inventory.Trash = _cursorItem;
            _cursorItem = ItemStack.Empty;
        }
        FinishSlotInput();
    }

    private void OnEquipSlotInput(int row, bool isVanity, InputEvent ev)
    {
        if (!PlayerInventoryOpen || !IsSlotPress(ev)) return;
        var eq = Player.Equipment;
        if (row < 0 || row >= 3 + eq.Accessories.Length) return;
        if (row >= 8 && !eq.IsAccessorySlotUsable(row - 3)) return;
        ItemStack current = GetEquipSlot(eq, row, isVanity);
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Right })
        {
            if (current.IsEmpty || !Player.Inventory.CanAdd(current.ItemId!, current.Amount, current.PrefixId)) return;
            Player.Inventory.AddItem(current.ItemId!, current.Amount, current.PrefixId);
            SetEquipSlot(eq, row, isVanity, ItemStack.Empty);
        }
        else
        {
            if (!_cursorItem.IsEmpty)
            {
                string id = _cursorItem.ItemId!;
                if (row < 3 && (_cursorItem.Type?.Category != ItemCategory.Armor || Equipment.ArmorRow(id) != row)) return;
                if (row >= 3 && (_cursorItem.Type?.Category != ItemCategory.Accessory ||
                    (!isVanity && eq.HasAccessory(id) && current.ItemId != id))) return;
            }
            SetEquipSlot(eq, row, isVanity, _cursorItem);
            _cursorItem = current;
        }
        Player.RefreshAppearance();
        FinishSlotInput();
    }

    private static ItemStack GetEquipSlot(Equipment eq, int row, bool isVanity) => (row, isVanity) switch
    {
        (0, false) => eq.HeadArmor,
        (1, false) => eq.BodyArmor,
        (2, false) => eq.LegsArmor,
        ( >= 3, false) => eq.Accessories[row - 3],
        ( >= 0 and < 3, true) => eq.VanityArmor[row],
        ( >= 3, true) => eq.VanityAccessories[row - 3],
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

    public override void _Process(double delta)
    {
        base._Process(delta);
        TickIngameOptionsRuntime((float)delta);
        UpdateSettingsButton((float)delta);
        UpdateAchievementPopups((float)delta);
        UpdateAchievementAdvisor();
        if (Player != null)
        {
            UpdateRainbowCursor((float)delta);
            StepInventoryPulse((float)delta);
            StepCraftingStripAnimation((float)delta);
            Hearts.SetVitals(Player.Health, Player.HealthMax, Player.EffectiveMaxHealth);
            Stars.SetMana(Player.Mana, Player.EffectiveMaxMana);
            UpdateBossHealthBar();
            UpdateDefenseCounter((float)delta);
            PollChestLockResults();
            if (_dresser != null)
            {
                if (!IsInstanceValid(_dresser) || _dresser.IsQueuedForDeletion() ||
                    Player.GlobalPosition.DistanceSquaredTo(_dresser.GlobalPosition) > 4.5f * 4.5f)
                    SetPlayerInventoryOpen(false);
                else LayoutDresserPanel();
            }
            if (_openChest != null)
            {
                bool closeBankView = _openChest.IsPlayerBankView &&
                    _openChest.BankAnchorNode is { } bankAnchor &&
                    (!GodotObject.IsInstanceValid(bankAnchor) || bankAnchor.IsQueuedForDeletion() ||
                     (bankAnchor is Hd2dSprite bankSprite && !bankSprite.Visible) ||
                     Player.GlobalPosition.DistanceSquaredTo(bankAnchor.GlobalPosition) > 6.5f * 6.5f);
                bool closeWorldChest = !_openChest.IsPlayerBankView &&
                    (!IsInstanceValid(_openChest) || _openChest.IsQueuedForDeletion() ||
                     (_openChest.Animated || _openChest.IsDresser) &&
                     Player.GlobalPosition.DistanceSquaredTo(_openChest.GlobalPosition) > 4.5f * 4.5f);
                if (closeBankView || closeWorldChest)
                    SetPlayerInventoryOpen(false);
            }
            UpdatePylonPanel((float)delta);
            TickHairWindowDrag();
            UpdateChestActionScales((float)delta);

            if (_lastViewport != GetViewportRect().Size) LayoutHud();
            if (!PlayerInventoryOpen) AnimateHotbar((float)delta);
            else if (Player.GlobalPosition.DistanceSquaredTo(_lastStationPosition) > 0.25f) RefreshCraftingStrip();
            if (PlayerInventoryOpen) UpdateBannerPage(delta);
            UpdateTools((float)delta);
            if (_pvpIcons != null)
            {
                bool shouldShow = PlayerInventoryOpen && Player.MainScene?.Network is { SessionActive: true };
                if (_pvpIcons.Visible != shouldShow)
                {
                    _pvpIcons.Visible = shouldShow;
                    if (shouldShow) { _pvpIcons.QueueRedraw(); RefreshAllHud(); }
                }
                if (_pvpIcons.Visible) _pvpIcons.QueueRedraw();
                LayoutPvpIcons();
            }
            UpdateHover((float)delta);
            ApplyInventoryBackPulse();
            UpdateStatusHud((float)delta);
            UpdateInfoHud((float)delta);
            UpdateMechanicalHud((float)delta);
            UpdateDeathOverlayHud((float)delta);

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
            UpdateDeathOverlayHud((float)delta);
        }
    }

    private int ComputeHudHash()
    {
        if (Player == null) return 0;
        unchecked
        {
            int h = 17;
            h = h * 31 + (_cursorItem.ItemId?.GetHashCode() ?? 0);
            h = h * 31 + _cursorItem.Amount;
            h = h * 31 + (Player.MainScene?.Network?.BannerPreview.Amount ?? 0);
            h = h * 31 + Player.Inventory.SelectedIndex;
            h = h * 31 + Player.EffectiveDefense;
            foreach (var s in Player.Inventory.Main)
            {
                h = h * 31 + (s?.ItemId?.GetHashCode() ?? 0);
                h = h * 31 + (s?.Amount ?? 0);
                h = h * 31 + (s?.PrefixId ?? 0);
            }
            if (_openChest != null)
                foreach (var slot in _openChest.Slots)
                {
                    h = h * 31 + (slot.ItemId?.GetHashCode() ?? 0);
                    h = h * 31 + slot.Amount;
                    h = h * 31 + slot.PrefixId;
                }
            return h;
        }
    }

    // ── Showcase/test helpers for rendered multiplayer HUD screenshots ──
    public void StageMultiplayerHudShowcaseForTest()
    {
        if (Player?.MainScene?.Network is not { } net) return;
        net.SetupShowcaseSessionForTest();
        Player.Team = 3;
        Player.PvpEnabled = true;
        if (Player.Profile != null) Player.Profile.Team = 3;
        SetPlayerInventoryOpen(true);
        RefreshAllHud();
        LayoutHud();
        if (_pvpIcons != null) { _pvpIcons.Visible = true; _pvpIcons.QueueRedraw(); }
        if (_minimap != null) _minimap.RefreshMapForTest();
    }

    public void ShowOnlinePanelForTest()
    {
        if (_multiplayerOverlay == null) return;
        if (!_multiplayerOverlay.OnlinePanelVisible) _multiplayerOverlay.ToggleOnlinePanel();
    }

    public void ShowFailureOverlayForTest(string code)
    {
        _multiplayerOverlay?.ShowFailure(code, string.Empty);
    }

    public void HideFailureOverlayForTest() => _multiplayerOverlay?.ClearFailureForTest();

    public void OpenFullscreenMapForTest()
    {
        if (_minimap != null && !_minimap.FullscreenOpen) _minimap.ToggleFullscreenMap();
        if (_minimap != null) _minimap.RefreshMapForTest();
    }

    public void CloseFullscreenMapForTest()
    {
        if (_minimap != null && _minimap.FullscreenOpen) _minimap.ToggleFullscreenMap();
    }

    public bool PointInUi(Vector2 point) =>
        BlocksWorldInput || _minimap.PointInMinimap(point) || Hearts.GetGlobalRect().HasPoint(point) ||
        Stars.GetGlobalRect().HasPoint(point) || PointInBuffBar(point);
}
