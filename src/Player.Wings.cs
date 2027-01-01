using System;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 wing flight and flight-star accessories:
/// - 51 wingSlot items (WingStatsInitializer FlyTime / speed override / accel multiplier,
///   with down-hover stats for Hoverboard, Vortex/Nebula, Betsy, Rainbow Trail).
/// - Player.WingMovement (wingsLogic 4 jetpack, 8/11/24/27, 21/12/20/23, 26, 37, 44, 45,
///   29/32, 30/31 special parameters) and WingAirLogicTweaks.
/// - Vanilla hasWings prevents normal fall damage; rocket boot fuel converts into flight
///   time when wings are active; EmpressFlightBooster (Soaring Insignia) refreshes wing and
///   rocket time while airborne, adds +1.8 jumpSpeedBoost, +7.5% moveSpeed and x1.75
///   runAcceleration.
/// </summary>
public partial class Player
{
    public const string EmpressFlightBoosterItemId = WingCatalog.EmpressFlightBoosterItemId;
    public const float SoaringInsigniaMoveSpeedBonus = 0.075f;
    public const float SoaringInsigniaJumpSpeedBoostPx = 1.8f;
    public const float SoaringInsigniaRunAccelerationMult = 1.75f;
    public const float WingRocketTimeToWingTimeFactor = 6f;

    private float _wingTime;
    private bool _wingFlightActive;
    private bool _wingLastHoldingUp;
    private bool _wingLastHoldingDown;
    private bool _wingLastMovingHorizontal;

    public bool HasWingAccessory => Equipment.HasWingAccessory;
    public int ActiveWingSlot => Equipment.TryGetActiveWing(out var wing) ? wing.WingSlot : 0;
    public int WingTimeMax => Equipment.TryGetActiveWing(out var wing) ? wing.FlyTime : 0;
    public float ActiveWingFlyTime => Equipment.TryGetActiveWing(out var wing) ? wing.FlyTime : 0f;
    public float ActiveWingAccRunSpeedOverride =>
        Equipment.TryGetActiveWing(out var wing) ? wing.AccRunSpeedOverride : -1f;
    public float ActiveWingAccRunAccelerationMult =>
        Equipment.TryGetActiveWing(out var wing) ? wing.AccRunAccelerationMult : 0f;
    public bool ActiveWingHasDownHoverStats =>
        Equipment.TryGetActiveWing(out var wing) && wing.HasDownHoverStats;
    public float ActiveWingDownHoverSpeedOverride =>
        Equipment.TryGetActiveWing(out var wing) ? wing.DownHoverSpeedOverride : -1f;
    public float ActiveWingDownHoverAccelerationMult =>
        Equipment.TryGetActiveWing(out var wing) ? wing.DownHoverAccelerationMult : 0f;
    public bool ActiveWingIgnoreWater =>
        Equipment.TryGetActiveWing(out var wing) && wing.IgnoreWater;
    public float SoaringJumpSpeedBoostPx =>
        Equipment.HasSoaringInsignia ? SoaringInsigniaJumpSpeedBoostPx : 0f;
    public float SoaringRunAccelerationMultiplier =>
        Equipment.HasSoaringInsignia ? SoaringInsigniaRunAccelerationMult : 1f;
    public float EffectiveJumpSpeedBoostPx =>
        BootJumpSpeedBoostPx + ClimbingJumpSpeedBoostPx + SoaringJumpSpeedBoostPx;

    public float WingTimeTicks => _wingTime;
    public float WingTimeTicksForTest => _wingTime;
    public bool WingFlightActive => _wingFlightActive;

    private static bool SupportsHoverDownFlight(int wingSlot) =>
        wingSlot is 22 or 28 or 29 or 30 or 32 or 33 or 35 or 37 or 45;

    private void RefreshWingGroundState()
    {
        _wingTime = WingTimeMax;
    }

    public void RefreshWingGroundForTest() => RefreshWingGroundState();

    public void SetWingTimeForTest(float ticks)
    {
        _wingTime = Mathf.Max(0f, ticks);
    }

    public void ResetWingStateForTest()
    {
        _wingTime = 0f;
        _wingFlightActive = false;
        _wingLastHoldingUp = false;
        _wingLastHoldingDown = false;
        _wingLastMovingHorizontal = false;
        ResetWingVisualsForTest();
    }

    /// <summary>
    /// Vanilla Player.Update wingsLogic > 0 / velocity.Y != 0 branch: convert remaining
    /// rocket boot fuel into wing flight time (rocketTime * 6) once per airborne tick.
    /// </summary>
    private bool ConvertRocketTimeToWingTime()
    {
        if (!Equipment.TryGetActiveWing(out _)) return false;
        if (_rocketTime <= 0 || _wingTime <= 0f) return false;
        float bonus = _rocketTime * WingRocketTimeToWingTimeFactor;
        _wingTime = Mathf.Min(_wingTime + bonus, WingTimeMax + bonus);
        _rocketTime = 0;
        return true;
    }

    public bool ConvertRocketTimeToWingTimeForTest() => ConvertRocketTimeToWingTime();

    /// <summary>
    /// Called after JumpMovement/WallSlide/RocketBoots/Dash and before gravity. Returns
    /// true when flag19 wing flight was active and WingMovement replaced gravity.
    /// </summary>
    private bool TryApplyWingFlight(ref Vector3 velocity, bool jumpHeld, bool holdingUp,
        bool holdingDown, Vector3 direction, float jumpSpeedWorld, float gravitySign,
        float maxFallWorld)
    {
        _wingFlightActive = false;
        if (IsIncapacitated || SpecialEquip?.IsMounted == true) return false;
        if (!Equipment.TryGetActiveWing(out var wing)) return false;
        if (_wingTime <= 0f) return false;

        if (Mathf.Abs(velocity.Y) > 0.0001f)
            ConvertRocketTimeToWingTime();

        bool hoveringDownFlight = SupportsHoverDownFlight(wing.WingSlot) && holdingDown;
        bool flightRequested = jumpHeld && _jumpTicksRemaining == 0 &&
            (Mathf.Abs(velocity.Y) > 0.0001f || hoveringDownFlight);
        if (!flightRequested) return false;

        _wingFlightActive = true;
        bool movingHorizontal = direction.LengthSquared() > 0.01f;
        _wingLastHoldingUp = holdingUp;
        _wingLastHoldingDown = holdingDown;
        _wingLastMovingHorizontal = movingHorizontal;
        ApplyWingMovement(ref velocity, wing.WingSlot, jumpHeld, holdingUp, holdingDown,
            movingHorizontal, jumpSpeedWorld, gravitySign);
        ApplyWingHoverDownClamp(ref velocity, wing.WingSlot, jumpHeld, holdingDown, gravitySign);
        if (velocity.Y * gravitySign < -maxFallWorld)
            velocity.Y = -maxFallWorld * gravitySign;
        return true;
    }

    private void ApplyWingMovement(ref Vector3 velocity, int wingSlot, bool jumpHeld,
        bool holdingUp, bool holdingDown, bool movingHorizontal, float jumpSpeedWorld,
        float gravitySign)
    {
        float pxToWorld = PlayerMovementRules.PxPerTickToWorldPerSec;
        float jumpSpeedPx = Mathf.Max(0f, jumpSpeedWorld / pxToWorld);
        float u = velocity.Y * gravitySign / pxToWorld;

        void HoverUpLift(float liftPx)
        {
            u += liftPx;
            if (u < 0f)
                u += 1f;
            else if (u < jumpSpeedPx)
                u += 0.2f;
            if (u > jumpSpeedPx * 3f)
                u = jumpSpeedPx * 3f;
        }

        if (wingSlot == 4 && holdingUp)
        {
            HoverUpLift(0.2f);
            _wingTime -= 2f;
        }
        else
        {
            float num = 0.1f;
            float num2 = 0.5f;
            float num3 = 1.5f;
            float num4 = 0.5f;
            float num5 = 0.1f;
            if (wingSlot == 26)
            {
                num2 = 0.75f; num5 = 0.15f; num4 = 1f; num3 = 2.5f; num = 0.125f;
            }
            if (wingSlot is 8 or 11 or 24 or 27 or 22)
                num3 = 1.66f;
            if (wingSlot is 21 or 12 or 20 or 23)
                num3 = 1.805f;
            if (wingSlot == 37)
            {
                num2 = 0.75f; num5 = 0.15f; num4 = 1f; num3 = 2.5f; num = 0.125f;
            }
            if (wingSlot == 44)
            {
                num2 = 0.85f; num5 = 0.15f; num4 = 1f; num3 = 2.75f; num = 0.125f;
                if (holdingUp)
                    HoverUpLift(0.4f);
                if (holdingDown && !jumpHeld && Mathf.Abs(u) > 0.0001f)
                    u -= 0.4f;
            }
            if (wingSlot == 45)
            {
                num2 = 0.95f; num5 = 0.15f; num4 = 1f; num3 = 4.5f;
                if (holdingUp)
                    HoverUpLift(0.4f);
                if (holdingDown && !jumpHeld && Mathf.Abs(u) > 0.0001f)
                    u -= 0.4f;
            }
            if (wingSlot is 29 or 32)
            {
                num2 = 0.85f; num5 = 0.15f; num4 = 1f; num3 = 3f; num = 0.135f;
            }
            if (wingSlot is 30 or 31)
            {
                num4 = 1f; num3 = 2.45f;
                if (!holdingDown) num = 0.15f;
            }

            u += num;
            if (u < 0f)
                u += num2;
            else if (u < jumpSpeedPx * num4)
                u += num5;
            if (u > jumpSpeedPx * num3)
                u = jumpSpeedPx * num3;

            bool slowHoverDown = wingSlot is 22 or 28 or 30 or 31 or 37 or 45 &&
                holdingDown && !movingHorizontal;
            _wingTime -= slowHoverDown ? 0.5f : 1f;
        }

        if (Equipment.HasSoaringInsignia && _wingTime != 0f)
            _wingTime = WingTimeMax;

        velocity.Y = u * pxToWorld * gravitySign;
    }

    private void ApplyWingHoverDownClamp(ref Vector3 velocity, int wingSlot, bool jumpHeld,
        bool holdingDown, float gravitySign)
    {
        if (!jumpHeld || !holdingDown || _wingTime <= 0f || MermanActive) return;
        float pxToWorld = PlayerMovementRules.PxPerTickToWorldPerSec;
        if (wingSlot is 22 or 28 or 30 or 31 or 33 or 35 or 37 or 45)
        {
            velocity.Y *= wingSlot == 45 ? 0.8f : 0.9f;
            float vanillaY = -velocity.Y * gravitySign / pxToWorld;
            if (vanillaY > -2f && vanillaY < 1f)
                velocity.Y = -1e-5f * pxToWorld * gravitySign;
        }
        if (wingSlot == 37)
        {
            velocity.Y *= 0.92f;
            float vanillaY = -velocity.Y * gravitySign / pxToWorld;
            if (vanillaY > -2f && vanillaY < 1f)
                velocity.Y = -1e-5f * pxToWorld * gravitySign;
        }
    }

    /// <summary>Deterministic one-tick WingMovement + hover clamp step for gdUnit tests.</summary>
    public Vector3 ApplyWingMovementStepForTest(Vector3 velocity, bool jumpHeld, bool holdingUp,
        bool holdingDown, bool movingHorizontal, float jumpSpeedWorld)
    {
        if (!Equipment.TryGetActiveWing(out var wing)) return velocity;
        float gravitySign = GravityDirection;
        ApplyWingMovement(ref velocity, wing.WingSlot, jumpHeld, holdingUp, holdingDown,
            movingHorizontal, jumpSpeedWorld, gravitySign);
        ApplyWingHoverDownClamp(ref velocity, wing.WingSlot, jumpHeld, holdingDown, gravitySign);
        return velocity;
    }

    /// <summary>Vanilla WingAirLogicTweaks horizontal accRunSpeed/acceleration stats.</summary>
    private void ApplyWingAirLogicTweaks(ref float accRunSpeedPx, ref float accel,
        ref float slowdown, bool wingDownHoverRequested, float velocityY)
    {
        accel *= SoaringRunAccelerationMultiplier;
        if (SpecialEquip?.IsMounted == true) return;
        if (!Equipment.TryGetActiveWing(out var wing)) return;
        if (MermanActive || Mathf.Abs(velocityY) <= 0.0001f) return;

        bool downHover = wing.HasDownHoverStats && wingDownHoverRequested;
        if (downHover)
        {
            if (wing.DownHoverSpeedOverride != -1f)
                accRunSpeedPx = wing.DownHoverSpeedOverride;
            accel *= wing.DownHoverAccelerationMult;
        }
        else
        {
            if (wing.AccRunSpeedOverride != -1f && wing.AccRunSpeedOverride > accRunSpeedPx)
                accRunSpeedPx = wing.AccRunSpeedOverride;
            accel *= wing.AccRunAccelerationMult;
        }
        // Vanilla WingAirLogicTweaks wing 45 runSlowdown *= 6 once past the dash timer.
        if (wing.WingSlot == 45)
            slowdown *= 6f;
    }
}
