using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Tabi / Black Belt / Master Ninja Gear:
/// - Tabi (977): dashType=1; double-tap left/right within 15 ticks starts a 16.9 px/tick
///   horizontal dash (half speed if a wall is immediately ahead), decays at 0.992 above
///   12 px/tick, 0.96 above max(accRunSpeed,maxRunSpeed), then sets 20-tick cooldown.
/// - BlackBelt (963): blackBelt flag; Player.Hurt 1/10 dodge (NinjaDodge) grants 80 ticks
///   all-damage immunity (120 with longInvince) and prevents the hit.
/// - MasterNinjaGear (984): blackBelt + dashType=1 (spikedBoots=2 handled in
///   Player.ClimbingAccessories).
/// </summary>
public partial class Player
{
    public const float TabiDashStartPxPerTick = 16.9f;
    public const float TabiDashDecayAbovePx = 12f;
    public const float TabiDashHighDecay = 0.992f;
    public const float TabiDashRunDecay = 0.96f;
    public const int TabiDashCooldownTicks = 20;
    public const int DashDoubleTapWindowTicks = 15;
    public const int BlackBeltDodgeImmunityTicks = 80;
    public const int BlackBeltLongInvinceImmunityTicks = 120;

    private int _dashDelay;
    private Vector3 _dashDirection;
    // Signed vanilla dashTime: right tap sets +15, left tap sets -15. A second release on
    // the same side while the timer still points that way starts the dash.
    private int _dashTime;
    private bool _dashLeftHeld;
    private bool _dashRightHeld;

    public int BlackBeltDodgeRollOverrideForTest { get; set; } = -1;
    public int BlackBeltDodgesForTest { get; private set; }
    public float BlackBeltLastDodgeImmunitySeconds { get; private set; }

    public bool HasBlackBeltDodge =>
        Equipment.HasAccessory("BlackBelt") || Equipment.HasAccessory("MasterNinjaGear");

    public int NinjaDashType
    {
        get
        {
            if (Equipment.HasCrystalAssassinSet) return 5;
            int type = 0;
            foreach (var stack in Equipment.EnumerateActiveAccessories())
            {
                if (stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
                if (stack.ItemId is "Tabi" or "MasterNinjaGear") type = 1;
            }
            return type;
        }
    }

    public bool NinjaDashing => _dashDelay < 0;
    public int DashDelayTicksForTest => _dashDelay;
    public Vector3 DashDirectionForTest => _dashDirection;

    private Vector3 HorizontalDashDirection(int dir)
    {
        Vector3 right = Transform.Basis.X;
        right.Y = 0f;
        if (right.LengthSquared() < 0.0001f) right = Vector3.Right;
        right = right.Normalized();
        return dir > 0 ? right : -right;
    }

    private bool IsWallAheadForDash(Vector3 dir)
    {
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        float radiusCells = GetBodyRadius() / Constants.BlockSize;
        float halfHeightCells = GetFeetOffsetY() / Constants.BlockSize;
        float probe = radiusCells + 0.25f;
        int x = Mathf.FloorToInt(local.X + dir.X * probe);
        int z = Mathf.FloorToInt(local.Z + dir.Z * probe);
        int yFeet = Mathf.FloorToInt(local.Y - halfHeightCells + 0.2f);
        int yMid = Mathf.FloorToInt(local.Y);
        return Blocks.IsSolidModel(_main.GetVoxelModel(new Vector3I(x, yFeet, z))) ||
               Blocks.IsSolidModel(_main.GetVoxelModel(new Vector3I(x, yMid, z)));
    }

    /// <summary>
    /// Vanilla DashMovement type 1 + DoCommonDashHandle. Call once per physics tick
    /// after jump/wall-slide/rocket and before gravity. Updates horizontal velocity only;
    /// tests can call via StepNinjaDashForTest to drive exact release edges.
    /// </summary>
    private void StepNinjaDash(ref Vector3 velocity, bool leftReleased, bool rightReleased,
        bool movementBlocked)
    {
        int dashType = NinjaDashType;
        if (dashType == 0)
        {
            _dashDelay = 0;
            _dashTime = 0;
            _dashDirection = Vector3.Zero;
            return;
        }

        float pxToWorld = PlayerMovementRules.PxPerTickToWorldPerSec;
        if (_dashDelay > 0)
        {
            _dashDelay--;
            return;
        }
        if (_dashDelay < 0)
        {
            Vector3 dir = _dashDirection;
            float along = velocity.X * dir.X + velocity.Z * dir.Z;
            float speedPx = along / pxToWorld;
            float maxRunPx = Mathf.Max(AccRunSpeedPixelsPerTick, EffectiveSpeed);
            if (speedPx > TabiDashDecayAbovePx)
                speedPx *= TabiDashHighDecay;
            else if (speedPx > maxRunPx)
                speedPx *= TabiDashRunDecay;
            else
            {
                speedPx = maxRunPx;
                _dashDelay = TabiDashCooldownTicks;
            }
            velocity.X = dir.X * speedPx * pxToWorld;
            velocity.Z = dir.Z * speedPx * pxToWorld;
            return;
        }

        // Vanilla DoCommonDashHandle runs only in the dashDelay == 0 branch.
        if (_dashTime > 0) _dashTime--;
        if (_dashTime < 0) _dashTime++;
        int requestedDir = 0;
        if (rightReleased)
        {
            if (_dashTime > 0) { requestedDir = 1; _dashTime = 0; }
            else _dashTime = DashDoubleTapWindowTicks;
        }
        else if (leftReleased)
        {
            if (_dashTime < 0) { requestedDir = -1; _dashTime = 0; }
            else _dashTime = -DashDoubleTapWindowTicks;
        }

        if (requestedDir == 0 || movementBlocked || IsIncapacitated) return;
        Vector3 dashDir = HorizontalDashDirection(requestedDir);
        float startPx = TabiDashStartPxPerTick;
        if (IsWallAheadForDash(dashDir)) startPx *= 0.5f;
        _dashDirection = dashDir;
        _dashDelay = -1;
        velocity.X = dashDir.X * startPx * pxToWorld;
        velocity.Z = dashDir.Z * startPx * pxToWorld;
    }

    /// <summary>Sample held/released edges so untouched actions never arm a dash.</summary>
    private void StepNinjaDashFromInput(ref Vector3 velocity, bool movementBlocked)
    {
        bool leftDown = !movementBlocked && Input.IsActionPressed("move_left");
        bool rightDown = !movementBlocked && Input.IsActionPressed("move_right");
        bool leftReleased = _dashLeftHeld && !leftDown;
        bool rightReleased = _dashRightHeld && !rightDown;
        _dashLeftHeld = leftDown;
        _dashRightHeld = rightDown;
        StepNinjaDash(ref velocity, leftReleased, rightReleased, movementBlocked);
    }

    /// <summary>Deterministic dash tick hook for tests (same path as Move).</summary>
    public Vector3 StepNinjaDashForTest(Vector3 velocity, bool leftReleased, bool rightReleased,
        bool movementBlocked = false)
    {
        StepNinjaDash(ref velocity, leftReleased, rightReleased, movementBlocked);
        return velocity;
    }

    private bool TryBlackBeltDodge()
    {
        if (!HasBlackBeltDodge) return false;
        int roll = BlackBeltDodgeRollOverrideForTest >= 0
            ? BlackBeltDodgeRollOverrideForTest
            : GD.RandRange(0, 9);
        if (roll != 0) return false;
        BlackBeltDodgesForTest++;
        BlackBeltLastDodgeImmunitySeconds = (HasLongInvince
            ? BlackBeltLongInvinceImmunityTicks
            : BlackBeltDodgeImmunityTicks) / 60f;
        _invincibilityTimer = BlackBeltLastDodgeImmunitySeconds;
        return true;
    }

    public void ResetNinjaGearStateForTest()
    {
        _dashDelay = 0;
        _dashDirection = Vector3.Zero;
        _dashTime = 0;
        _dashLeftHeld = false;
        _dashRightHeld = false;
        BlackBeltDodgeRollOverrideForTest = -1;
        BlackBeltDodgesForTest = 0;
        BlackBeltLastDodgeImmunitySeconds = 0f;
    }
}
