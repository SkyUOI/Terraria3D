using Godot;
using Terraria3D.audio;

namespace Terraria3D;

/// <summary>
/// Player-side Smart Cursor state machine, Ctrl toggle/hold handling,
/// and per-frame <see cref="SmartCursorHelper"/> lookup (vanilla <c>Player.TryToToggleSmartCursor</c>
/// and <c>Player.Update</c> Smart Cursor integration).
/// </summary>
public partial class Player
{
    private readonly SmartCursorHelper _smartCursor = new();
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
            _smartCursor.Clear();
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
            return;
        }

        if (GameSettings.SmartCursorModeIsToggle)
        {
            if (pressed && !isEcho)
            {
                SoundManager.Play("Menu_Tick", -4f, 0.04f);
                _smartCursorWanted = !_smartCursorWanted;
                if (!_smartCursorWanted)
                    _smartCursor.Clear();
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
            _smartCursor.Clear();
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

    private void UpdateSmartCursor(bool? isUsingItemOverride = null)
    {
        if (IsDead)
        {
            _smartCursorWanted = false;
            _smartCursorKeyHeld = false;
            _smartCursor.Clear();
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
            return;
        }

        if (!_smartCursorWanted)
        {
            _smartCursor.Clear();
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
            return;
        }

        _smartCursor.Lookup(this, _smartCursorWanted, isUsingItem, origin, dir);
    }
}
