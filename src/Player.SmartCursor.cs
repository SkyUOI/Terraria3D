using System;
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
            SoundManager.Play("Menu_Tick", -4f, 0.04f);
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
                SoundManager.Play("Menu_Tick", -4f, 0.04f);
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
            SoundManager.Play("Menu_Tick", -4f, 0.04f);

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
            _ => false,
        };
    }

    private bool OpenSmartInteractChest(PlacedChest chest)
    {
        if (chest.IsTrappedChest) return chest.TriggerTrappedChest(_main!);
        if (_mainGameUi == null) return false;
        if (chest.IsDresser)
            _mainGameUi.OpenDresser(chest);
        else
            _mainGameUi.OpenChest(chest);
        return true;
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
            SoundManager.Play("Mech_0", pitchJitter: 0.1f);
        else
            SoundManager.Play("Menu_Tick", -3f);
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
        if (!SmartCursorShowing || selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId))
            return false;
        string itemId = selected.ItemId!;
        SmartCursorResult smart = SmartCursorTarget;
        switch (smart.Kind)
        {
            case SmartCursorTargetKind.CultivateDirt:
                if (!SmartCursorHelper.IsStaffOfRegrowth(itemId)) return false;
                if (!TrySetSmartVoxelIf(smart.VoxelPos, "Dirt", "Grass")) return false;
                SoundManager.Play("Dig_0", -5f);
                _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                return true;

            case SmartCursorTargetKind.PlantSeed:
                if (!TryPlantGrassSeed(smart.VoxelPos, itemId)) return false;
                SoundManager.Play("Dig_0", -5f);
                _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                return true;

            case SmartCursorTargetKind.MowGrass:
                if (itemId != "LawnMower" || !MowGrassAt(smart.VoxelPos)) return false;
                _useCooldown = Mathf.Max(_useCooldown, 0.15f);
                return true;

            case SmartCursorTargetKind.ToggleActuator:
                if (itemId != "ActuationRod" || _main == null) return false;
                if (!TryPlaceWiringItemAt(smart.VoxelPos, itemId)) return false;
                _useCooldown = Mathf.Max(_useCooldown, 0.12f);
                return true;

            case SmartCursorTargetKind.PaintBlock:
            case SmartCursorTargetKind.PaintWall:
                if (!SmartCursorHelper.IsPaintBrush(itemId) && !SmartCursorHelper.IsPaintRoller(itemId) &&
                    !SmartCursorHelper.IsPaintScraper(itemId)) return false;
                if (!TryPaintSmartTarget(itemId, smart)) return false;
                _useCooldown = Mathf.Max(_useCooldown, 0.18f);
                return true;

            default:
                return false;
        }
    }

    private bool TrySetSmartVoxelIf(Vector3I cell, string requiredBlockId, string replacementBlockId)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int current = (int)tool.GetVoxel(cell);
        if (current <= 0 || Blocks.Id(current) != requiredBlockId) return false;
        int model = Blocks.Model(replacementBlockId);
        if (model <= 0) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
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
        int removed = 0;
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = 1; dy <= 2; dy++)
                {
                    var cell = grassCell + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0 || !Blocks.IsCuttableModel(model)) continue;
                    tool.SetVoxel(cell, 0);
                    _main.Persistence?.RecordVoxelEdit(cell, 0);
                    _main.Network?.NotifyLocalVoxelEdit(cell, 0);
                    removed++;
                }
        if (removed == 0) return false;
        SoundManager.Play("Dig_0", -5f);
        return true;
    }

    private bool TryPaintSmartTarget(string itemId, SmartCursorResult smart)
    {
        if (_main == null) return false;
        if (SmartCursorHelper.IsPaintScraper(itemId))
        {
            if (smart.Kind == SmartCursorTargetKind.PaintWall)
            {
                if (WorldPaint.GetWall(_main, smart.VoxelPos, smart.WallNormal) != default)
                {
                    WorldPaint.ClearWall(_main, smart.VoxelPos, smart.WallNormal);
                    NotifyPaintWallChange(smart.VoxelPos, smart.WallNormal, default, string.Empty);
                }
            }
            else if (WorldPaint.GetBlock(_main, smart.VoxelPos) != default)
            {
                WorldPaint.ClearBlock(_main, smart.VoxelPos);
                NotifyPaintBlockChange(smart.VoxelPos, default, string.Empty);
            }
            SoundManager.Play("Dig_1", -5f);
            return true;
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
        SoundManager.Play("Dig_0", -5f);
        return true;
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
            _smartCursor.Clear();
            _smartInteract.Clear();
            return;
        }

        bool isUsingItem = isUsingItemOverride ?? (
            DisplayServer.GetName() != "headless" &&
            Input.IsMouseButtonPressed(MouseButton.Left) &&
            (_mainGameUi == null || !_mainGameUi.BlocksWorldInput));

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

        _smartCursor.Lookup(this, _smartCursorWanted, isUsingItem, origin, dir);
    }
}
