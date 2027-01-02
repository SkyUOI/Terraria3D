using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Player-side Smart Cursor state machine, Ctrl toggle/hold handling,
/// and per-frame <see cref="SmartCursorHelper"/> lookup (vanilla <c>Player.TryToToggleSmartCursor</c>
/// and <c>Player.Update</c> Smart Cursor integration).
/// </summary>
public partial class Player
{
    private readonly SmartCursorHelper _smartCursor = new();
    private readonly SmartInteractSystem _smartInteract = new();
    private bool _smartCursorWanted;
    private bool _smartCursorKeyHeld;
    private bool _actuationRodLock;
    private bool _actuationRodLockWantInactive;
    private bool _autoSelectHeld;
    private bool _smartCursorAimOverride;
    private Vector3 _smartCursorAimOriginOverride;
    private Vector3 _smartCursorAimDirOverride;

    /// <summary>Whether Smart Cursor mode is currently active (vanilla <c>Main.SmartCursorIsUsed</c>).</summary>
    public bool SmartCursorWanted => _smartCursorWanted && !IsDead;

    /// <summary>Whether Smart Cursor has locked onto a valid target this frame (vanilla <c>Main.SmartCursorShowing</c>).</summary>
    public bool SmartCursorShowing => _smartCursor.Current.Showing && SmartCursorWanted;

    /// <summary>Current resolved Smart Cursor target.</summary>
    public SmartCursorResult SmartCursorTarget => _smartCursor.Current;

    /// <summary>Target voxel coordinate when showing, or <c>Vector3I.Zero</c>.</summary>
    public Vector3I SmartCursorTargetVoxel => _smartCursor.Current.VoxelPos;

    /// <summary>Target wall normal when showing a wall target, or <c>Vector3I.Zero</c>.</summary>
    public Vector3I SmartCursorTargetWallNormal => _smartCursor.Current.WallNormal;

    /// <summary>Locked continuity direction (platforms/stairs), or <c>Vector3I.Zero</c>.</summary>
    public Vector3I SmartCursorLockedDirection => _smartCursor.LockedDesiredDirection ?? Vector3I.Zero;

    /// <summary>Name of the vanilla SmartCursorHelper step that matched this frame.</summary>
    public string SmartCursorStepName => _smartCursor.Current.StepName;

    /// <summary>Whether Smart Interact resolved a genuine target this frame (vanilla <c>Main.SmartInteractShowingGenuine</c>).</summary>
    public bool SmartInteractShowing => SmartCursorWanted && _smartInteract.Current.Showing;

    public bool SmartInteractShowingGenuine => SmartInteractShowing && _smartInteract.Current.Genuine;

    public bool SmartInteractShowingFake => SmartInteractShowing && _smartInteract.Current.Fake;

    /// <summary>Vanilla <c>Main.HasSmartInteractTarget</c>.</summary>
    public bool HasSmartInteractTarget => SmartInteractShowing;

    public SmartInteractKind SmartInteractTargetKind => SmartInteractShowing ? _smartInteract.Current.Kind : SmartInteractKind.None;

    public string SmartInteractKindName => (SmartInteractShowing ? _smartInteract.Current.Kind : SmartInteractKind.None).ToString();

    public string SmartInteractTargetId => SmartInteractShowing ? _smartInteract.Current.TargetId : string.Empty;

    public string SmartInteractTargetName => SmartInteractShowing ? _smartInteract.Current.TargetName : string.Empty;

    public Vector3I SmartInteractCell => SmartInteractShowing ? _smartInteract.Current.VoxelPos : Vector3I.Zero;

    public Vector3I[] SmartInteractCells => SmartInteractShowing ? _smartInteract.Current.Cells : Array.Empty<Vector3I>();

    public Vector3I[] SmartInteractSelectedCells => SmartInteractShowing ? _smartInteract.Current.SelectedCells : Array.Empty<Vector3I>();

    public int SmartInteractCellCount => SmartInteractShowing ? _smartInteract.Current.Cells.Length : 0;

    public int SmartInteractSelectedCellCount => SmartInteractShowing ? _smartInteract.Current.SelectedCells.Length : 0;

    public SmartInteractTarget SmartInteractTarget => SmartInteractShowing ? _smartInteract.Current : SmartInteractTarget.Empty;

    public IReadOnlyList<SmartInteractTarget> SmartInteractNearbyTargets =>
        SmartInteractShowing ? _smartInteract.NearbyCandidates : Array.Empty<SmartInteractTarget>();

    public int SmartInteractNearbyCount => SmartInteractNearbyTargets.Count;

    public bool AutoSelectActive => Inventory.AutoSelectSlot >= 0;

    public int AutoSelectSlotForTest => Inventory.AutoSelectSlot;

    /// <summary>Script-accessible Smart Cursor settings bridges for gdUnit4 tests.</summary>
    public bool SmartBlocksEnabledForTest
    {
        get => GameSettings.SmartBlocksEnabled;
        set => GameSettings.SmartBlocksEnabled = value;
    }

    public bool SmartAxeAfterPickaxeForTest
    {
        get => GameSettings.SmartAxeAfterPickaxe;
        set => GameSettings.SmartAxeAfterPickaxe = value;
    }

    public bool SmartCursorModeIsToggleForTest
    {
        get => GameSettings.SmartCursorModeIsToggle;
        set => GameSettings.SmartCursorModeIsToggle = value;
    }

    public bool SmartCursorHoldCanReleaseMidUseForTest
    {
        get => GameSettings.SmartCursorHoldCanReleaseMidUse;
        set => GameSettings.SmartCursorHoldCanReleaseMidUse = value;
    }

    public bool BlockCrosshairForTest
    {
        get => GameSettings.BlockCrosshair;
        set => GameSettings.BlockCrosshair = value;
    }

    /// <summary>Scoop liquid directly from the Smart Cursor target cell when holding EmptyBucket.</summary>
    private bool TryScoopSmartCursorBucket(items.ItemStack selected)
    {
        if (!SmartCursorShowing || SmartCursorTarget.Kind != SmartCursorTargetKind.ScoopLiquid ||
            _main?.FluidSystem == null || _main.Terrain == null)
            return false;

        Vector3 targetWorld = _main.Terrain.ToGlobal((Vector3)SmartCursorTarget.VoxelPos + Vector3.One * 0.5f);
        if (!_main.FluidSystem.TryScoopLiquid(targetWorld, out world.FluidType fluid))
            return false;
        if (!world.FluidSystem.IsBucketableFluid(fluid))
            return false;

        selected.ItemId = fluid switch
        {
            world.FluidType.Water => "WaterBucket",
            world.FluidType.Lava => "LavaBucket",
            world.FluidType.Honey => "HoneyBucket",
            _ => "EmptyBucket",
        };
        SoundManager.PlaySplash();
        return true;
    }

    /// <summary>Toggle Smart Cursor on/off directly (plays vanilla Menu_Tick sound 12).</summary>
    public void ToggleSmartCursor()
    {
        SetSmartCursorWanted(!_smartCursorWanted, playSound: true);
    }

    public void SetSmartCursorWanted(bool wanted, bool playSound = false)
    {
        if (IsDead) wanted = false;
        if (playSound && wanted != _smartCursorWanted)
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
        _smartCursorWanted = wanted;
        if (!wanted)
        {
            _smartCursor.Clear();
            _smartInteract.Clear();
        }
        else
            UpdateSmartCursor(isUsingItemOverride: false);
    }

    /// <summary>
    /// Vanilla <c>Player.TryToToggleSmartCursor</c>: handles Ctrl press and release
    /// in both Toggle mode (<c>cSmartCursorModeIsToggleAndNotHold = true</c>) and Hold mode.
    /// </summary>
    public void HandleSmartCursorKey(bool pressed, bool isEcho, bool isUsingItem)
    {
        if (IsDead)
        {
            _smartCursorKeyHeld = false;
            _smartCursorWanted = false;
            _smartCursor.Clear();
            _smartInteract.Clear();
            return;
        }

        if (GameSettings.SmartCursorModeIsToggle)
        {
            if (pressed && !isEcho)
            {
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
                _smartCursorWanted = !_smartCursorWanted;
                if (!_smartCursorWanted)
                {
                    _smartCursor.Clear();
                    _smartInteract.Clear();
                }
            }
            _smartCursorKeyHeld = pressed;
            return;
        }

        // Hold mode (vanilla Main.cSmartCursorModeIsToggleAndNotHold == false)
        if (pressed && !_smartCursorKeyHeld && !isEcho)
            SoundManager.PlayLegacyNamedCue("Menu_Tick");

        _smartCursorKeyHeld = pressed;

        if (GameSettings.SmartCursorHoldCanReleaseMidUse)
        {
            _smartCursorWanted = pressed;
        }
        else if (_smartCursorWanted)
        {
            if (!pressed && !isUsingItem)
                _smartCursorWanted = false;
        }
        else
        {
            _smartCursorWanted = pressed;
        }

        if (!_smartCursorWanted)
        {
            _smartCursor.Clear();
            _smartInteract.Clear();
        }
    }

    /// <summary>Set a deterministic 3D aim ray for automated Smart Cursor tests.</summary>
    public void SetSmartCursorAimForTest(Vector3 originWorld, Vector3 dirWorld)
    {
        _smartCursorAimOverride = true;
        _smartCursorAimOriginOverride = originWorld;
        _smartCursorAimDirOverride = dirWorld;
    }

    public void ClearSmartCursorAimForTest() => _smartCursorAimOverride = false;

    /// <summary>Immediately refresh Smart Cursor lookup for tests and showcases.</summary>
    public bool RefreshSmartCursorForTest(bool isUsingItem = false)
    {
        UpdateSmartCursor(isUsingItem);
        return SmartCursorShowing;
    }

    /// <summary>Immediately refresh Smart Interact lookup for tests and showcases.</summary>
    public bool RefreshSmartInteractForTest(bool isUsingItem = false)
    {
        UpdateSmartCursor(isUsingItem);
        return SmartInteractShowing;
    }

    /// <summary>
    /// Activate the currently highlighted Smart Interact target (vanilla
    /// <c>Player.LookForTileInteractions</c> / right-click use-tile interaction).
    /// </summary>
    public bool TryActivateSmartInteract()
    {
        if (IsDead || _main == null || !SmartInteractShowing) return false;
        SmartInteractTarget target = _smartInteract.Current;
        return target.Kind switch
        {
            SmartInteractKind.Npc => target.Npc != null && _mainGameUi != null &&
                _mainGameUi.TryTalkToNpc(target.Npc),
            SmartInteractKind.Chest => target.Chest != null &&
                OpenSmartInteractChest(target.Chest),
            SmartInteractKind.Door => target.HouseItem != null && target.HouseItem.UseDoor(_main),
            SmartInteractKind.Switch => target.Device != null
                ? TriggerSmartInteractSwitch(target.Device)
                : target.HouseItem != null && ToggleSmartInteractFixture(target.HouseItem),
            SmartInteractKind.Fixture => target.HouseItem != null && ToggleSmartInteractFixture(target.HouseItem),
            SmartInteractKind.Pylon => target.Pylon != null && _mainGameUi != null &&
                OpenSmartInteractPylon(target.Pylon),
            SmartInteractKind.PotionOfReturn => TryUsePotionOfReturnPortal(),
            SmartInteractKind.Seat => target.HouseItem != null && TrySitOnChair(target.HouseItem),
            SmartInteractKind.LihzahrdAltar => target.TargetNode is PlacedStation altar &&
                TryUseLihzahrdAltar(altar),
            SmartInteractKind.Bank => target.BankContainerIndex >= 0 &&
                TogglePlayerBank(target.BankContainerIndex, target.HouseItem),
            SmartInteractKind.MoneyTrough => SpecialEquip != null && SpecialEquip.MoneyTroughVisible &&
                TogglePlayerBank(PlacedChest.PiggyBankContainerIndex, SpecialEquip.MoneyTroughSpriteNode),
            SmartInteractKind.VoidLens => ToggleVoidLensVault(),
            SmartInteractKind.DisplayFurniture => target.HouseItem != null &&
                target.HouseItem.TryInteractDisplay(this),
            SmartInteractKind.WarTable => TryUseWarTableNearby(TalkRange),
            SmartInteractKind.EterniaStand => TrySkipOldOnesArmyWaveByInteraction(),
            SmartInteractKind.GemLock => TryToggleGemLockAt(target.VoxelPos),
            _ => false,
        };
    }

    private bool OpenSmartInteractChest(PlacedChest chest)
    {
        if (chest.IsTrappedChest) return chest.TriggerTrappedChest(_main!);
        if (_mainGameUi == null) return false;
        if (chest.IsDresser)
        {
            _mainGameUi.OpenDresser(chest);
            return true;
        }
        return _mainGameUi.OpenChest(chest);
    }

    private bool TriggerSmartInteractSwitch(WiringSystem.WiredDevice device)
    {
        if (_main?.Wiring == null) return false;
        _main.Wiring.TriggerAt(device.VoxelPos);
        return true;
    }

    private bool ToggleSmartInteractFixture(PlacedHouseItem fixture)
    {
        fixture.ToggleFixture();
        if (fixture.FurnitureId == "EchoMonolith" || fixture.MusicCue >= 0)
            SoundManager.PlayLegacyNamedCue("Mech_0");
        else
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
        return true;
    }

    private bool OpenSmartInteractPylon(PlacedPylon pylon)
    {
        if (_mainGameUi == null) return false;
        _mainGameUi.OpenPylonPanel(pylon);
        return true;
    }

    /// <summary>Run vanilla Smart Cursor item-use steps against the resolved highlight cell.</summary>
    private bool TryUseSmartCursorSpecialAction(items.ItemStack selected)
    {
        // PerformAttack invokes this first for every held item: route vanilla one-shot
        // special items (Combat Books, Peddler's Satchel, pet licenses, event items,
        // Beach Ball) here even when Smart Cursor is hidden.
        if (selected?.ItemId != null && TryUseVanillaUnlockItem(selected.ItemId))
            return true;
        // Held kites (Item.DefaultToKite / Projectile AI_160_Kites): spawns/refreshes
        // the held kite projectile and keeps the use input from falling through to melee.
        if (selected?.ItemId != null && TryUseVanillaKiteItem(selected))
            return true;
        // Vanilla ItemCheck_PlayInstruments: Bell/Harp notes and guitar chords.
        if (selected?.ItemId != null && TryUseVanillaInstrument(selected))
            return true;
        // Yoyo weapons (Projectile.cs aiStyle 99 / AI_099_2_Yoyos) are also dispatched
        // from this early held-item entry so all 17 catalog yoyos work through UseSelectedItem.
        if (selected?.ItemId != null &&
            TryUseVanillaYoyoWeapon(selected.ItemId, selected.Type?.Damage ?? 1, selected.Type?.CritBonus ?? 0))
            return true;
        // Channeled flails (Projectile.cs aiStyle 15 / AI_015_Flails).
        if (selected?.ItemId != null &&
            TryUseVanillaFlailWeapon(selected.ItemId, selected.Type?.Damage ?? 1, selected.Type?.CritBonus ?? 0))
            return true;
        // Special chain weapons: Golem Fist, KO Cannon, Chain Knife, Anchor, Chain Guillotines.
        if (selected?.ItemId != null &&
            TryUseVanillaChainWeapon(selected.ItemId, selected.Type?.Damage ?? 1, selected.Type?.CritBonus ?? 0))
            return true;
        // Sword projectile weapons: beams, sickles, Seedler pod, Bladetongue ichor on hit.
        if (selected?.ItemId != null &&
            TryUseVanillaSwordWeapon(selected.ItemId, selected.Type?.Damage ?? 1, selected.Type?.CritBonus ?? 0))
            return true;
        // Special ranged weapons: Shotguns, Minishark/Megashark, Sniper/Uzi, Pulse Bow.
        if (selected?.ItemId != null && TryUseVanillaSpecialRangedWeapon(selected.ItemId))
            return true;
        // Phantasm (3540): channeled held Projectile 630 volleys + 631 echo arrows.
        if (selected?.ItemId != null && TryUseVanillaPhantasm(selected.ItemId))
            return true;
        // Generic bows: consume any Arrow ammo and spawn vanilla arrow projectiles
        // (Flaming/Unholy/Jesters/Hellfire/Holy/Cursed/Frostburn/Chlorophyte/Ichor/
        // Venom/Bone/Moonlord/Shimmer/Endless + WoodenArrow baseline).
        if (selected?.ItemId != null && TryUseVanillaSpecialArrowBow(selected.ItemId))
            return true;
        // Legacy bullet-ammo weapons: SDMG, Chain Gun and Pew-matic Horn resolve any
        // Bullet ammo (special bullet projectiles, ammo stats, ammo-save chances).
        if (selected?.ItemId != null && TryUseVanillaLegacyBulletGun(selected.ItemId))
            return true;
        // Vortex Beater (3475): channeled held Projectile 615 + special bullets + 616 bursts.
        if (selected?.ItemId != null && TryUseVanillaVortexBeater(selected.ItemId))
            return true;
        // Launchers: Grenade Launcher, Rocket Launcher, Proximity Mine Launcher.
        if (selected?.ItemId != null && TryUseVanillaSpecialLauncherWeapon(selected.ItemId))
            return true;
        // Festive launchers: Snowman Cannon (homing rockets) and Celebration Mk2.
        if (selected?.ItemId != null && TryUseVanillaFestiveLauncherWeapon(selected.ItemId))
            return true;
        // Sandgun (266) and consumable Confetti Gun (1000).
        if (selected?.ItemId != null && TryUseVanillaSandgunConfettiWeapon(selected.ItemId))
            return true;
        // Special-ammo guns: Star/Super Star Cannon, Piranha Gun, Dart Pistol/Rifle,
        // Nail Gun and Stynger.
        if (selected?.ItemId != null && TryUseVanillaSpecialGunWeapon(selected.ItemId))
            return true;
        if (!SmartCursorShowing || selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId))
            return false;
        string itemId = selected.ItemId!;
        SmartCursorResult smart = SmartCursorTarget;
        switch (smart.Kind)
        {
            case SmartCursorTargetKind.CultivateDirt:
                if (!SmartCursorHelper.IsStaffOfRegrowth(itemId)) return false;
                if (!TryApplyStaffOfRegrowth(smart.VoxelPos)) return false;
                SoundManager.PlayLegacyNamedCue("Dig_0");
                _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                return true;

            case SmartCursorTargetKind.PlantSeed:
                if (!TryPlantGrassSeed(smart.VoxelPos, itemId)) return false;
                SoundManager.PlayLegacyNamedCue("Dig_0");
                _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                return true;

            case SmartCursorTargetKind.PlantHerb:
                if (!SmartCursorHelper.IsHerbSeedItem(itemId)) return false;
                if (!TryPlantHerbAt(smart.VoxelPos, itemId)) return false;
                _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
                return true;

            case SmartCursorTargetKind.PlantSapling:
                if (!SmartCursorHelper.IsSaplingItem(itemId)) return false;
                if (!TryPlantSaplingAt(smart.VoxelPos, itemId)) return false;
                SoundManager.PlayLegacyNamedCue("Dig_0");
                _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                return true;

            case SmartCursorTargetKind.MowGrass:
                if (itemId != "LawnMower" || !MowGrassAt(smart.VoxelPos)) return false;
                _useCooldown = Mathf.Max(_useCooldown, 0.15f);
                return true;

            case SmartCursorTargetKind.ToggleActuator:
                if (itemId != "ActuationRod" || _main?.Wiring == null) return false;
                if (!_actuationRodLock)
                {
                    _actuationRodLock = true;
                    _actuationRodLockWantInactive = _main.Wiring.IsCellInactive(smart.VoxelPos);
                }
                if (!_main.Wiring.ToggleActuatorAt(smart.VoxelPos)) return false;
                SoundManager.PlayLegacyNamedCue("Mech_0");
                _useCooldown = Mathf.Max(_useCooldown, 0.12f);
                return true;

            case SmartCursorTargetKind.PlaceWire:
                if (!SmartCursorHelper.IsWireToolItem(itemId) || _main?.Wiring == null) return false;
                if (!TryPlaceWiringItemAt(smart.VoxelPos, itemId)) return false;
                _useCooldown = Mathf.Max(_useCooldown, 0.12f);
                return true;

            case SmartCursorTargetKind.CutWire:
                if (itemId != "WireCutter" || _main?.Wiring == null) return false;
                if (!TryPlaceWiringItemAt(smart.VoxelPos, itemId))
                {
                    if (!_main.Wiring.HasDeviceAt(smart.VoxelPos, "Actuator")) return false;
                    string removed = _main.Wiring.RemoveDeviceAt(smart.VoxelPos);
                    if (string.IsNullOrEmpty(removed)) return false;
                    SoundManager.PlayLegacyNamedCue("Menu_Tick");
                }
                _useCooldown = Mathf.Max(_useCooldown, 0.12f);
                return true;

            case SmartCursorTargetKind.PaintBlock:
            case SmartCursorTargetKind.PaintWall:
                if (!SmartCursorHelper.IsPaintBrush(itemId) && !SmartCursorHelper.IsPaintRoller(itemId) &&
                    !SmartCursorHelper.IsPaintScraper(itemId)) return false;
                if (!TryPaintSmartTarget(itemId, smart)) return false;
                // Vanilla paint tools all use useTime 10 (ApplyItemTime).
                _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Vanilla Player.PlaceThing_Tiles_PlaceIt for Items 307..312/2357: plant an immature
    /// herb (TileID 82) style 0..6 above matching soil or PlanterBox/ClayPot. Replaces only
    /// harvestable existing herbs/cuttable flora, matching PlaceThing's alchemy rules.
    /// </summary>
    public bool TryPlantHerbAt(Vector3I cell, string seedItemId)
    {
        if (_main?.Terrain == null || !HerbRules.TryStyleForSeedItem(seedItemId, out int style))
            return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || selected.ItemId != seedItemId) return false;
        if (PlacedHouseItem.DoorAt(_main, cell) != null || PlacedHouseItem.FloorAt(_main, cell) != null ||
            PlacedChest.At(_main, cell) != null || _main.Walls.MountedAt(cell) != null)
            return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int existing = (int)tool.GetVoxel(cell);
        if (existing > 0)
        {
            if (!Blocks.IsCuttableModel(existing)) return false;
            if (Blocks.TryGetHerbVariant(existing, out int oldStyle, out int oldStage))
            {
                var env = HerbGrowthSystem.EnvironmentAt(_main, cell);
                if (oldStage == 0 ||
                    !HerbRules.IsHarvestableWithSeed(oldStage, oldStyle, env, cell.Y))
                    return false;
            }
            if (!CutPlant(tool, cell)) return false;
            if ((int)tool.GetVoxel(cell) != 0) return false;
        }
        Vector3I groundCell = cell + Vector3I.Down;
        bool hasPlanter = PlacedHouseItem.IsHerbPlanterOrPotAt(_main, groundCell);
        if (!hasPlanter)
        {
            int groundModel = (int)tool.GetVoxel(groundCell);
            if (groundModel <= 0 || !Blocks.IsFullSolidModel(groundModel) ||
                !HerbRules.IsSupportGroundAllowed(style, Blocks.Id(groundModel), false))
                return false;
        }
        Vector3 worldCenter = _main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        FluidType fluid = _main.FluidSystem?.GetFluidAt(worldCenter) ?? FluidType.None;
        if (!HerbRules.IsLiquidAllowedForPlanting(style, fluid)) return false;
        Vector3 delta = worldCenter - GlobalPosition;
        float halfW = GetBodyRadius() + 0.1f;
        float halfH = GetFeetOffsetY() + 0.05f;
        if (Mathf.Abs(delta.X) < halfW && Mathf.Abs(delta.Z) < halfW &&
            delta.Y > -halfH && delta.Y < halfH)
            return false;
        int model = Blocks.HerbModel(style, 0);
        if (model <= 0) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
        _main.MossSystem?.NotifyBlockChanged(cell, model);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SoundManager.PlayLegacyNamedCue("Dig_0");
        return true;
    }

    private bool TryPlantGrassSeed(Vector3I cell, string seedItemId)
    {
        if (_main?.Terrain == null || !SmartCursorHelper.IsGrassSeedItem(seedItemId)) return false;
        string? grassBlockId = SmartCursorHelper.GrassBlockForSeed(seedItemId);
        if (grassBlockId == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int current = (int)tool.GetVoxel(cell);
        if (current <= 0) return false;
        string currentId = Blocks.Id(current);
        bool validBase = seedItemId switch
        {
            "GrassSeeds" or "HallowedSeeds" => currentId == "Dirt",
            "CorruptSeeds" or "CrimsonSeeds" => currentId is "Dirt" or "Mud",
            "MushroomGrassSeeds" or "JungleGrassSeeds" => currentId == "Mud",
            "AshGrassSeeds" => currentId == "AshBlock",
            _ => false,
        };
        if (!validBase) return false;
        int model = Blocks.Model(grassBlockId);
        if (model <= 0) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.MossSystem?.NotifyBlockChanged(cell, model);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        return true;
    }

    private bool MowGrassAt(Vector3I grassCell)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        bool changed = false;
        int targetModel = (int)tool.GetVoxel(grassCell);
        string targetId = targetModel > 0 ? Blocks.Id(targetModel) : string.Empty;
        string? mowedId = targetId switch
        {
            "Grass" => "GolfGrass",
            "HallowedGrass" => "GolfGrassHallowed",
            _ => null,
        };
        if (mowedId != null)
        {
            int mowedModel = Blocks.Model(mowedId);
            if (mowedModel > 0)
            {
                tool.SetVoxel(grassCell, (ulong)mowedModel);
                _main.Persistence?.RecordVoxelEdit(grassCell, mowedModel);
                _main.Network?.NotifyLocalVoxelEdit(grassCell, mowedModel);
                _main.MossSystem?.NotifyBlockChanged(grassCell, mowedModel);
                changed = true;
            }
        }
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = 1; dy <= 2; dy++)
                {
                    var cell = grassCell + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0 || !Blocks.IsCuttableModel(model)) continue;
                    tool.SetVoxel(cell, 0);
                    _main.MossSystem?.NotifyBlockChanged(cell, 0);
                    _main.Trees?.NotifyBlockChanged(cell, 0);
                    _main.Persistence?.RecordVoxelEdit(cell, 0);
                    _main.Network?.NotifyLocalVoxelEdit(cell, 0);
                    changed = true;
                }
        if (!changed) return false;
        SoundManager.PlayLegacyNamedCue("Dig_0");
        return true;
    }

    private bool TryPaintSmartTarget(string itemId, SmartCursorResult smart)
    {
        if (_main == null) return false;
        if (SmartCursorHelper.IsPaintScraper(itemId))
        {
            bool scrapedPaint = false;
            if (smart.Kind == SmartCursorTargetKind.PaintWall)
            {
                if (WorldPaint.GetWall(_main, smart.VoxelPos, smart.WallNormal) != default)
                {
                    WorldPaint.ClearWall(_main, smart.VoxelPos, smart.WallNormal);
                    NotifyPaintWallChange(smart.VoxelPos, smart.WallNormal, default, string.Empty);
                    scrapedPaint = true;
                }
            }
            else if (WorldPaint.GetBlock(_main, smart.VoxelPos) != default)
            {
                WorldPaint.ClearBlock(_main, smart.VoxelPos);
                NotifyPaintBlockChange(smart.VoxelPos, default, string.Empty);
                scrapedPaint = true;
            }
            // Vanilla PlaceThing_PaintScraper calls TryScraping then LongMoss on the same tile.
            bool scrapedLongMoss = TryScrapeLongMossAtWithTool(smart.VoxelPos, itemId);
            if (scrapedPaint) SoundManager.PlayLegacyNamedCue("Dig_1");
            return scrapedPaint || scrapedLongMoss;
        }
        var paintStack = WorldPaint.FindPaintOrCoating(Inventory);
        if (paintStack == null || !WorldPaint.TryGetPaintForItem(paintStack.ItemId, out int color, out int coating) ||
            (color == 0 && coating == 0)) return false;
        string paintItemId = paintStack.ItemId ?? string.Empty;
        bool changed = false;
        if (smart.Kind == SmartCursorTargetKind.PaintWall)
        {
            PaintCellData existing = WorldPaint.GetWall(_main, smart.VoxelPos, smart.WallNormal);
            PaintCellData updated = existing;
            if (coating != 0 && existing.Coating != coating)
            {
                updated = updated with { Coating = coating };
                changed = true;
            }
            if (color != 0 && existing.Color != color)
            {
                updated = updated with { Color = color };
                changed = true;
            }
            if (changed)
            {
                WorldPaint.SetWall(_main, smart.VoxelPos, smart.WallNormal, updated);
                NotifyPaintWallChange(smart.VoxelPos, smart.WallNormal, updated, paintItemId);
            }
        }
        else
        {
            PaintCellData existing = WorldPaint.GetBlock(_main, smart.VoxelPos);
            PaintCellData updated = existing;
            if (coating != 0 && existing.Coating != coating)
            {
                updated = updated with { Coating = coating };
                changed = true;
            }
            if (color != 0 && existing.Color != color)
            {
                updated = updated with { Color = color };
                changed = true;
            }
            if (changed)
            {
                WorldPaint.SetBlock(_main, smart.VoxelPos, updated);
                NotifyPaintBlockChange(smart.VoxelPos, updated, paintItemId);
            }
        }
        if (!changed) return false;
        paintStack.Amount--;
        if (paintStack.Amount <= 0) paintStack.Clear();
        SoundManager.PlayLegacyNamedCue("Dig_0");
        return true;
    }

    /// <summary>
    /// Direct-aim (non-Smart-Cursor) Paint Scraper support for TileID 184 LongMoss.
    /// Traces the camera ray through voxel cells so a non-solid cutout LongMoss in front of
    /// its solid moss support is found before the opaque support cell blocks the ray.
    /// </summary>
    private bool TryScrapePaintDirectAim(string itemId)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        Vector3 originWorld = _camera3D.GlobalPosition;
        Vector3 dirWorld = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 originLocal = _main.Terrain.ToLocal(originWorld);
        Vector3 dirLocal = (_main.Terrain.ToLocal(originWorld + dirWorld) - originLocal).Normalized();
        int paintBoost = TileInteractionBoost(itemId, placement: true);
        float maxBlocks = TileInteractionRayDistanceBlocks(paintBoost);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I? lastCell = null;
        for (float t = 0f; t <= maxBlocks; t += 0.05f)
        {
            Vector3I cell = (Vector3I)(originLocal + dirLocal * t).Floor();
            if (lastCell.HasValue && cell == lastCell.Value) continue;
            lastCell = cell;
            int model = (int)tool.GetVoxel(cell);
            if (model <= 0) continue;
            if (!IsInTileInteractionRange(cell, paintBoost)) return false;
            if (Blocks.IsLongMossModel(model))
                return TryScrapeLongMossAtWithTool(cell, itemId);
            if (Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                return false;
        }
        return false;
    }

    /// <summary>Scrape a LongMoss cell with the currently selected Paint Scraper.</summary>
    public bool TryScrapeLongMossAt(Vector3I voxelPos) =>
        TryScrapeLongMossAtWithTool(voxelPos, Inventory.SelectedItem?.ItemId);

    /// <summary>
    /// Vanilla Player.PlaceThing_PaintScraper_LongMoss: kills TileID 184, applies item use
    /// time, then Main.rand.Next(9) == 0 drops the style-mapped moss item (4349+style with
    /// 4377/4378/4389/5127/5128 overrides for styles 6..10). In multiplayer clients, the
    /// host validates the scrape and owns the removal + drop roll (nothing is rolled locally).
    /// </summary>
    private bool TryScrapeLongMossAtWithTool(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Terrain == null || !SmartCursorHelper.IsPaintScraper(toolId)) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(voxelPos);
        if (!Blocks.IsLongMossModel(model) || !Blocks.TryGetLongMossVariant(model, out var variant))
            return false;
        int style = variant.Style;
        Vector3 center = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        if (_main.Network is { SessionActive: true, IsClient: true } network)
        {
            // Predict the local removal without submitting a generic ServerSubmitVoxelEdit;
            // the dedicated host RPC validates Paint Scraper ownership, reach and tile style,
            // applies the authoritative removal, rolls 1/9 and replicates the moss drop.
            RemoveTerrainCell(tool, voxelPos, replicate: false);
            if ((int)tool.GetVoxel(voxelPos) != 0) return false;
            if (!network.NotifyLocalPaintScraperLongMossScrape(voxelPos, style, toolId!))
            {
                tool.SetVoxel(voxelPos, (ulong)model);
                _main.Persistence?.RecordVoxelEdit(voxelPos, model);
                _main.MossSystem?.NotifyBlockChanged(voxelPos, model);
                return false;
            }
            SoundManager.PlayTileImpact(BlockPalette.LongMossTileId, true, center);
            MiningDust.Spawn(_main, center, BlockPalette.LongMossTileId, true, "LongMoss", style);
            return true;
        }
        RemoveTerrainCell(tool, voxelPos);
        if ((int)tool.GetVoxel(voxelPos) != 0) return false;
        RollLongMossPaintScraperDrop(style, center);
        SoundManager.PlayTileImpact(BlockPalette.LongMossTileId, true, center);
        MiningDust.Spawn(_main, center, BlockPalette.LongMossTileId, true, "LongMoss", style);
        return true;
    }

    /// <summary>Host-authoritative removal + 1/9 moss drop for a client Paint Scraper scrape.</summary>
    public bool HostScrapeLongMossAt(Vector3I voxelPos, int expectedStyle)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(voxelPos);
        if (!Blocks.IsLongMossModel(model) || !Blocks.TryGetLongMossVariant(model, out var variant) ||
            variant.Style != expectedStyle)
            return false;
        Vector3 center = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        RemoveTerrainCell(tool, voxelPos);
        if ((int)tool.GetVoxel(voxelPos) != 0) return false;
        RollLongMossPaintScraperDrop(variant.Style, center);
        SoundManager.PlayTileImpact(BlockPalette.LongMossTileId, true, center);
        MiningDust.Spawn(_main, center, BlockPalette.LongMossTileId, true, "LongMoss", variant.Style);
        return true;
    }

    private void RollLongMossPaintScraperDrop(int style, Vector3 center)
    {
        int roll = PaintScraperLongMossRollOverrideForTest >= 0
            ? PaintScraperLongMossRollOverrideForTest % 9
            : GD.RandRange(0, 8);
        if (roll != 0) return;
        string? dropItem = MossConversionSystem.MossItemIdForStyle(style);
        if (!string.IsNullOrEmpty(dropItem))
            _main?.SpawnManager?.SpawnDroppedItem(dropItem!, 1, center);
    }

    /// <summary>
    /// Host broadcasts the authoritative paint state; a client submits its optimistic
    /// color/coating change for host validation (with the consumed paint item for refunds).
    /// </summary>
    private void NotifyPaintBlockChange(Vector3I cell, PaintCellData value, string paintItemId)
    {
        if (_main.Network is not { SessionActive: true } net) return;
        if (net.IsHosting)
            net.NotifyHostPaintBlockChanged(cell);
        else if (net.IsClient)
            net.RequestPaintBlockChange(cell, value.Color, value.Coating, paintItemId);
    }

    private void NotifyPaintWallChange(Vector3I solidCell, Vector3I normal, PaintCellData value, string paintItemId)
    {
        if (_main.Network is not { SessionActive: true } net) return;
        if (net.IsHosting)
            net.NotifyHostPaintWallChanged(solidCell, normal);
        else if (net.IsClient)
            net.RequestPaintWallChange(solidCell, normal, value.Color, value.Coating, paintItemId);
    }

    public void SetBlockPaintForTest(Vector3I cell, int coating)
    {
        if (_main != null) WorldPaint.SetBlock(_main, cell, new PaintCellData(0, coating));
    }

    public void SetBlockPaintColorForTest(Vector3I cell, int color, int coating)
    {
        if (_main != null) WorldPaint.SetBlock(_main, cell, new PaintCellData(color, coating));
    }

    public int BlockPaintColorForTest(Vector3I cell) =>
        _main != null ? WorldPaint.GetBlock(_main, cell).Color : 0;

    public int BlockPaintCoatingForTest(Vector3I cell) =>
        _main != null ? WorldPaint.GetBlock(_main, cell).Coating : 0;

    public void SetWallPaintForTest(Vector3I solid, Vector3I normal, int coating)
    {
        if (_main != null) WorldPaint.SetWall(_main, solid, normal, new PaintCellData(0, coating));
    }

    public void SetWallPaintColorForTest(Vector3I solid, Vector3I normal, int color, int coating)
    {
        if (_main != null) WorldPaint.SetWall(_main, solid, normal, new PaintCellData(color, coating));
    }

    public int WallPaintColorForTest(Vector3I solid, Vector3I normal) =>
        _main != null ? WorldPaint.GetWall(_main, solid, normal).Color : 0;

    public int WallPaintCoatingForTest(Vector3I solid, Vector3I normal) =>
        _main != null ? WorldPaint.GetWall(_main, solid, normal).Coating : 0;

    public int PaintOverlayBlockCountForTest => _main?.PaintOverlay?.BlockOverlayCount ?? 0;
    public int PaintOverlayWallCountForTest => _main?.PaintOverlay?.WallOverlayCount ?? 0;

    public void ClearPaintForTest()
    {
        if (_main != null) WorldPaint.ClearAll(_main);
    }

    private void UpdateSmartCursor(bool? isUsingItemOverride = null)
    {
        if (IsDead)
        {
            _smartCursorWanted = false;
            _smartCursorKeyHeld = false;
            _actuationRodLock = false;
            _actuationRodLockWantInactive = false;
            _smartCursor.Clear();
            _smartInteract.Clear();
            return;
        }

        bool isUsingItem = isUsingItemOverride ?? (
            DisplayServer.GetName() != "headless" &&
            Input.IsMouseButtonPressed(MouseButton.Left) &&
            (_mainGameUi == null || !_mainGameUi.BlocksWorldInput));

        if (!isUsingItem || Inventory.SelectedItem?.ItemId != "ActuationRod")
        {
            _actuationRodLock = false;
            _actuationRodLockWantInactive = false;
        }

        // Hold mode deferred release once left-click is released (vanilla SmartCursorHoldCanReleaseMidUse == false).
        if (!GameSettings.SmartCursorModeIsToggle && !GameSettings.SmartCursorHoldCanReleaseMidUse &&
            _smartCursorWanted && !_smartCursorKeyHeld && !isUsingItem)
        {
            _smartCursorWanted = false;
            _smartCursor.Clear();
            _smartInteract.Clear();
            return;
        }

        if (!_smartCursorWanted)
        {
            _smartCursor.Clear();
            _smartInteract.Clear();
            return;
        }

        Vector3 origin;
        Vector3 dir;
        if (_smartCursorAimOverride)
        {
            origin = _smartCursorAimOriginOverride;
            dir = _smartCursorAimDirOverride;
        }
        else if (_camera3D != null)
        {
            origin = _camera3D.GlobalPosition;
            dir = -_camera3D.GlobalBasis.Z;
        }
        else
        {
            _smartCursor.Clear();
            _smartInteract.Clear();
            return;
        }

        Main? main = _main ?? MainScene;
        bool canSmartInteract = main != null &&
            (_mainGameUi == null || !_mainGameUi.BlocksWorldInput) &&
            Inventory.Held.IsEmpty;
        if (canSmartInteract)
        {
            float reach = TalkRange + PlacementRangeBonusBlocks * Constants.BlockSize;
            _smartInteract.RunQuery(this, main!, origin, dir, fullInteraction: true, reach);
        }
        else
        {
            _smartInteract.Clear();
        }

        _smartCursor.Lookup(
            this,
            _smartCursorWanted,
            isUsingItem,
            origin,
            dir,
            directInteractBlocksSmartCursor: canSmartInteract && _smartInteract.DirectAimHitsBlockingObject,
            actuationRodLock: _actuationRodLock,
            actuationRodLockWantInactive: _actuationRodLockWantInactive);
    }

    // ── Auto-Select (Shift / vanilla Player.SmartSelectLookup) ─────────────────

    /// <summary>Handle Shift press/release for vanilla Auto-Select.</summary>
    public void HandleAutoSelectKey(bool pressed)
    {
        _autoSelectHeld = pressed;
        if (!pressed || IsDead || (_mainGameUi != null && _mainGameUi.BlocksWorldInput))
        {
            Inventory.AutoSelectSlot = -1;
            return;
        }
        UpdateAutoSelect();
    }

    /// <summary>Immediately refresh Auto-Select lookup for automated tests.</summary>
    public bool RefreshAutoSelectForTest()
    {
        UpdateAutoSelect();
        return AutoSelectActive;
    }

    private static bool IsGlowstickItemId(string? itemId) => itemId is
        "Glowstick" or "StickyGlowstick" or "SpelunkerGlowstick" or
        "BouncyGlowstick" or "FairyGlowstick" or "RainbowGlowstick";

    private void UpdateAutoSelect()
    {
        if (!_autoSelectHeld || IsDead || (_mainGameUi != null && _mainGameUi.BlocksWorldInput) ||
            !Inventory.Held.IsEmpty)
        {
            Inventory.AutoSelectSlot = -1;
            return;
        }

        Vector3 origin;
        Vector3 dir;
        if (_smartCursorAimOverride)
        {
            origin = _smartCursorAimOriginOverride;
            dir = _smartCursorAimDirOverride;
        }
        else if (_camera3D != null)
        {
            origin = _camera3D.GlobalPosition;
            dir = -_camera3D.GlobalBasis.Z;
        }
        else
        {
            Inventory.AutoSelectSlot = -1;
            return;
        }

        if (dir.LengthSquared() < 1e-6f)
            dir = -Vector3.Forward;
        else
            dir = dir.Normalized();

        Main? main = _main ?? MainScene;
        if (main?.Terrain == null)
        {
            Inventory.AutoSelectSlot = -1;
            return;
        }

        // Compute best tool powers & maximum reach per category across main inventory (0..49).
        int bestPickSlot = -1, bestPickPower = 0, maxPickBoost = int.MinValue;
        int bestAxeSlot = -1, bestAxePower = 0, maxAxeBoost = int.MinValue;
        int bestHammerSlot = -1, bestHammerPower = 0, maxHammerBoost = int.MinValue;
        int bestScraperSlot = -1, bestScraperRank = 0, maxScraperBoost = int.MinValue;
        int waterTorchSlot = -1, torchSlot = -1, glowstickHotbarSlot = -1;

        for (int i = 0; i < Inventory.MainSlots; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            string id = stack.ItemId!;
            int boost = ItemTileBoost(id);

            int pick = MiningSystem.GetPickaxePower(id);
            if (pick > 0)
            {
                if (boost > maxPickBoost) maxPickBoost = boost;
                if (pick > bestPickPower) { bestPickPower = pick; bestPickSlot = i; }
            }

            int axe = MiningSystem.GetAxePower(id);
            if (axe > 0)
            {
                if (boost > maxAxeBoost) maxAxeBoost = boost;
                if (axe > bestAxePower) { bestAxePower = axe; bestAxeSlot = i; }
            }

            int hammer = MiningSystem.GetHammerPower(id);
            if (hammer > 0)
            {
                if (boost > maxHammerBoost) maxHammerBoost = boost;
                if (hammer > bestHammerPower) { bestHammerPower = hammer; bestHammerSlot = i; }
            }

            if (SmartCursorHelper.IsPaintScraper(id))
            {
                int rank = id == "SpectrePaintScraper" ? 2 : 1;
                if (boost > maxScraperBoost) maxScraperBoost = boost;
                if (rank > bestScraperRank) { bestScraperRank = rank; bestScraperSlot = i; }
            }

            if (waterTorchSlot < 0 && SmartCursorHelper.IsWaterTorch(id))
                waterTorchSlot = i;
            if (torchSlot < 0 && SmartCursorHelper.IsTorchItem(id))
                torchSlot = i;
            // Player.Glowsticks consumes Inventory.SelectedIndex; only auto-select glowsticks from hotbar 0..9.
            if (glowstickHotbarSlot < 0 && i < Inventory.HotbarSize && IsGlowstickItemId(id))
                glowstickHotbarSlot = i;
        }

        int maxBoost = Math.Max(0, Math.Max(Math.Max(maxPickBoost, maxAxeBoost), Math.Max(maxHammerBoost, maxScraperBoost)));
        float maxRayBlocks = TileInteractionRayDistanceBlocks(maxBoost);
        bool wet = main.FluidSystem != null &&
            (main.FluidSystem.GetFluidAt(GlobalPosition) != FluidType.None ||
             main.FluidSystem.GetFluidAt(GlobalPosition - Vector3.Up * 0.4f) != FluidType.None);
        float hitDistBlocks = float.PositiveInfinity;
        int chosen = -1;

        using var tool = main.Terrain.GetVoxelTool();
        if (tool != null)
        {
            using var hit = tool.Raycast(origin, dir, maxRayBlocks * Constants.BlockSize);
            if (hit != null)
            {
                hitDistBlocks = (hit.Distance / Constants.BlockSize) / Constants.BlockSize;
                Vector3I cell = hit.Position;
                Vector3I prevCell = hit.PreviousPosition;
                Vector3I normal = prevCell - cell;
                int model = (int)tool.GetVoxel(cell);
                string blockId = model > 0 ? Blocks.Id(model) : string.Empty;

                if (main.FluidSystem != null)
                {
                    Vector3 cellWorld = main.Terrain.ToGlobal((Vector3)prevCell + Vector3.One * 0.5f);
                    if (main.FluidSystem.GetFluidAt(cellWorld) != FluidType.None)
                        wet = true;
                }

                // Vanilla SmartSelect_GetToolStrategy priority:
                // PaintScraper (LongMoss) -> Hammer (wall/altar/track) -> Axe (tree/cactus) -> Pickaxe (solid block).
                if (bestScraperSlot >= 0 && Blocks.IsLongMossModel(model) &&
                    IsInTileInteractionRange(cell, maxScraperBoost))
                {
                    chosen = bestScraperSlot;
                }
                else if (bestHammerSlot >= 0 && IsInTileInteractionRange(cell, maxHammerBoost) &&
                    ((main.Walls != null && normal != Vector3I.Zero &&
                      main.Walls.HasWall(cell, normal) && main.Walls.CanPlayerSmashWall(cell, normal)) ||
                     blockId == "DemonAltar" ||
                     Blocks.IsTrackModel(model)))
                {
                    chosen = bestHammerSlot;
                }
                else if (bestAxeSlot >= 0 && IsInTileInteractionRange(cell, maxAxeBoost) &&
                    (Blocks.IsTreeTrunk(blockId) || Blocks.IsCactusBlock(blockId)))
                {
                    chosen = bestAxeSlot;
                }
                else if (bestPickSlot >= 0 && IsInTileInteractionRange(cell, maxPickBoost) &&
                    model > 0 && !Blocks.IsCuttableModel(model))
                {
                    chosen = bestPickSlot;
                }
            }
        }

        if (chosen < 0)
        {
            // Light source fallback: wet -> WaterTorch > Glowstick > Torch;
            // dry & far (> 12.5 blocks = vanilla 200px) -> Glowstick > Torch;
            // dry & near -> Torch > Glowstick.
            bool far = hitDistBlocks > 12.5f;
            if (wet)
                chosen = waterTorchSlot >= 0 ? waterTorchSlot : (glowstickHotbarSlot >= 0 ? glowstickHotbarSlot : torchSlot);
            else if (far)
                chosen = glowstickHotbarSlot >= 0 ? glowstickHotbarSlot : torchSlot;
            else
                chosen = torchSlot >= 0 ? torchSlot : glowstickHotbarSlot;
        }

        Inventory.AutoSelectSlot = chosen;
    }
}
