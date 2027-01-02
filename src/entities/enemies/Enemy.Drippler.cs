using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 490 Drippler (NPC.cs SetDefaults 12254-12265, aiStyle 22 block
/// 20875-21370). noGravity flying enemy with tile collision: cycles ai[2] from 0
/// upward while hovering near its anchor (X within 16 px, Y within 40 px), flips
/// horizontal velocity and resets ai[2] to -200 at 60, then charges back up to 0
/// while facing away from the player (a retreat phase). Horizontal max 1.5
/// px/tick (accel 0.1), vertical max 1.0 px/tick (accel 0.04); scans 4..12 tiles
/// ahead/down for ground: in air it falls at +0.03 capped 0.75, near ground it
/// lifts -0.075 when the player is above or ground is immediately ahead. Bounces
/// -0.4 on X/Z and -0.25 on Y with minimum 1 px/tick. Daytime kicks a random
/// horizontal velocity if at rest instead of cycling. justHit resets ai[2]=0.
/// </summary>
public partial class Enemy
{
    public const float DripplerPixel = 0.03125f;
    public const float DripplerMaxHorizontalSpeedPx = 1.5f;
    public const float DripplerHorizontalAccelPx = 0.1f;
    public const float DripplerHorizontalCounterAccelPx = 0.05f;
    public const float DripplerMaxVerticalSpeedPx = 1f;
    public const float DripplerVerticalAccelPx = 0.04f;
    public const float DripplerVerticalOverspeedFinePx = 0.05f;
    public const float DripplerVerticalCounterAccelPx = 0.03f;
    public const float DripplerAirGravityPx = 0.03f;
    public const float DripplerAirMaxFallPx = 0.75f;
    public const float DripplerGroundLiftPx = 0.075f;
    public const float DripplerGroundMaxLiftPx = 0.75f;
    public const float DripplerAnchorHorizontalPx = 16f;
    public const float DripplerAnchorVerticalPx = 40f;
    public const float DripplerCycleFlip = 60f;
    public const float DripplerCycleReset = -200f;
    public const float DripplerCollideXFactor = -0.4f;
    public const float DripplerCollideYFactor = -0.25f;
    public const float DripplerCenterHeightPx = 15f;
    public const float DripplerPlayerTopHeightWorld = 1.6f;

    public struct DripplerState
    {
        public Vector3 Anchor;                // vanilla ai[0]/ai[1] anchor position (world feet)
        public float Cycle;                   // vanilla ai[2] (0..60 flip, -200..0 retreat)
        public Vector3 HorizontalVelocityPx;  // Godot X/Z pixels per tick
        public float VerticalVelocityPx;      // Terraria Y-down positive pixels per tick
        public int FacingSign;                // vanilla direction: 1 right / -1 left
        public int TargetDirY;                // vanilla directionY: -1 target above, 1 below
        public bool NoSolidAhead;             // vanilla flag34 (true = no ground found)
        public bool ImmediateSolidAhead;      // vanilla flag35
        public bool DaytimeIdle;              // vanilla flag31
    }

    private bool _dripplerActive;
    private DripplerState _dripplerState;
    private float _dripplerTickAccumulator;
    private int _dripplerBounceCount;

    public bool IsDrippler => _dripplerActive;
    public float DripplerCycle => _dripplerState.Cycle;
    public Vector3 DripplerHorizontalVelocityPx => _dripplerState.HorizontalVelocityPx;
    public float DripplerVerticalVelocityPx => _dripplerState.VerticalVelocityPx;
    public int DripplerFacingSign => _dripplerState.FacingSign;
    public int DripplerTargetDirY => _dripplerState.TargetDirY;
    public bool DripplerNoSolidAhead => _dripplerState.NoSolidAhead;
    public int DripplerBounceCount => _dripplerBounceCount;

    private void ConfigureDrippler()
    {
        _dripplerActive = true;
        _dripplerState = new DripplerState
        {
            Anchor = GlobalPosition,
            FacingSign = 1,
            TargetDirY = 1,
        };
        _dripplerTickAccumulator = 0f;
        _dripplerBounceCount = 0;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz Drippler AI_022 logic tick (before MoveAndCollide).</summary>
    public static DripplerState StepDripplerState(DripplerState state, Vector3 selfPosition,
        Vector3 selfCenter, Vector3 playerCenter, bool dayTime, bool solidAheadInRange,
        bool immediateSolidAhead)
    {
        state.DaytimeIdle = dayTime;
        Vector3 toPlayer = playerCenter - selfCenter;
        Vector3 towardHorizontal = new(toPlayer.X, 0f, toPlayer.Z);
        Vector3 towardDir = towardHorizontal.LengthSquared() > 0.000001f
            ? towardHorizontal.Normalized()
            : new Vector3(state.FacingSign, 0f, 0f);
        if (!dayTime)
        {
            state.TargetDirY = playerCenter.Y <= selfCenter.Y ? 1 : -1;
            if (state.Cycle >= 0f)
            {
                Vector3 anchorDelta = (selfPosition - state.Anchor) / DripplerPixel;
                float anchorHorizontalPx = new Vector2(anchorDelta.X, anchorDelta.Z).Length();
                bool withinHorizontal = anchorHorizontalPx <= DripplerAnchorHorizontalPx;
                float vx = state.HorizontalVelocityPx.X;
                if (!withinHorizontal &&
                    ((vx < 0f && state.FacingSign > 0) || (vx > 0f && state.FacingSign < 0)))
                    withinHorizontal = true;
                bool withinVertical = Mathf.Abs(anchorDelta.Y) <= DripplerAnchorVerticalPx;
                if (withinHorizontal && withinVertical)
                {
                    state.Cycle += 1f;
                    if (state.Cycle >= DripplerCycleFlip)
                    {
                        state.Cycle = DripplerCycleReset;
                        state.FacingSign *= -1;
                        state.HorizontalVelocityPx *= -1f;
                    }
                }
                else
                {
                    state.Anchor = selfPosition;
                    state.Cycle = 0f;
                }
                // TargetClosest() at the end of the vanilla ai[2] >= 0 branch.
                state.FacingSign = playerCenter.X >= selfCenter.X ? 1 : -1;
            }
            else
            {
                state.Cycle += 1f;
                // Negative ai[2]: vanilla faces away from the player while charging up.
                state.FacingSign = playerCenter.X >= selfCenter.X ? -1 : 1;
            }
        }
        else if (state.HorizontalVelocityPx.LengthSquared() < 0.000001f)
        {
            state.HorizontalVelocityPx = new Vector3(GD.RandRange(-1, 1) * DripplerMaxHorizontalSpeedPx,
                0f, 0f);
        }

        // Horizontal steering: toward the player while facing, away during retreat.
        Vector3 desiredDir;
        if (dayTime)
            desiredDir = new Vector3(state.FacingSign, 0f, 0f);
        else if (state.Cycle >= 0f)
            desiredDir = towardDir;
        else
            desiredDir = -towardDir;
        // Vanilla AI_022 21296-21315 (type 490 max 1.5 px/tick): +0.1
        // toward facing direction; if still moving opposite after the step,
        // add another 0.1 when beyond -max, otherwise counter-accelerate 0.05.
        // Scalar along desiredDir preserves the 3D radial XZ mapping.
        float maxHorizontal = DripplerMaxHorizontalSpeedPx;
        float along = state.HorizontalVelocityPx.Dot(desiredDir);
        if (along < maxHorizontal)
        {
            along += DripplerHorizontalAccelPx;
            if (along < -maxHorizontal)
                along += DripplerHorizontalAccelPx;
            else if (along < 0f)
                along -= DripplerHorizontalCounterAccelPx;
            if (along > maxHorizontal)
                along = maxHorizontal;
        }
        state.HorizontalVelocityPx = desiredDir * along;

        state.NoSolidAhead = !solidAheadInRange;
        state.ImmediateSolidAhead = immediateSolidAhead;
        if (state.NoSolidAhead)
        {
            state.VerticalVelocityPx += DripplerAirGravityPx;
            if (state.VerticalVelocityPx > DripplerAirMaxFallPx)
                state.VerticalVelocityPx = DripplerAirMaxFallPx;
        }
        else
        {
            if ((state.TargetDirY < 0 && state.VerticalVelocityPx > 0f) || immediateSolidAhead)
                state.VerticalVelocityPx -= DripplerGroundLiftPx;
            if (state.VerticalVelocityPx < -DripplerGroundMaxLiftPx)
                state.VerticalVelocityPx = -DripplerGroundMaxLiftPx;
        }

        // Vanilla AI_022 21317-21335 (type 490 max 1.0 px/tick): 0.04 toward
        // directionY, 0.05 extra when opposing at overspeed, 0.03 counter term
        // while still moving opposite.
        float maxVertical = DripplerMaxVerticalSpeedPx;
        float vy = state.VerticalVelocityPx;
        if (state.TargetDirY == -1 && vy > -maxVertical)
        {
            vy -= DripplerVerticalAccelPx;
            if (vy > maxVertical)
                vy -= DripplerVerticalOverspeedFinePx;
            else if (vy > 0f)
                vy += DripplerVerticalCounterAccelPx;
            if (vy < -maxVertical)
                vy = -maxVertical;
        }
        else if (state.TargetDirY == 1 && vy < maxVertical)
        {
            vy += DripplerVerticalAccelPx;
            if (vy < -maxVertical)
                vy += DripplerVerticalOverspeedFinePx;
            else if (vy < 0f)
                vy -= DripplerVerticalCounterAccelPx;
            if (vy > maxVertical)
                vy = maxVertical;
        }
        state.VerticalVelocityPx = vy;
        if (state.VerticalVelocityPx < -4f)
            state.VerticalVelocityPx = -4f;
        return state;
    }

    private void TickDrippler(float dt)
    {
        if (!_dripplerActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _dripplerTickAccumulator += dt * 60f;
        int steps = (int)_dripplerTickAccumulator;
        if (steps <= 0) return;
        _dripplerTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepDripplerTick(target);
        }
    }

    private bool ProbeDripplerGround(Player target, Vector3 selfCenter, Vector3 playerCenter,
        out bool solidAheadInRange, out bool immediateSolidAhead)
    {
        solidAheadInRange = false;
        immediateSolidAhead = false;
        // Vanilla only scans when base.Bottom.Y > player.Top.Y.
        if (GlobalPosition.Y >= target.GlobalPosition.Y + DripplerPlayerTopHeightWorld)
            return false;
        float distancePx = selfCenter.DistanceTo(playerCenter) / DripplerPixel;
        int scanTiles = 4 + Mathf.Clamp((int)(distancePx / 70f), 0, 8);
        bool dayTime = Player?.MainScene?.DayCycleNode?.IsNight != true;
        Vector3 toward = new(target.GlobalPosition.X - GlobalPosition.X, 0f,
            target.GlobalPosition.Z - GlobalPosition.Z);
        Vector3 aheadDir = toward.LengthSquared() > 0.000001f
            ? toward.Normalized()
            : new Vector3(_dripplerState.FacingSign, 0f, 0f);
        if (dayTime)
            aheadDir = new Vector3(_dripplerState.FacingSign, 0f, 0f);
        else if (_dripplerState.Cycle < 0f)
            aheadDir = -aheadDir;
        Vector3 ahead = GlobalPosition + aheadDir * (2f * Constants.BlockSize) + Vector3.Up * 0.05f;
        float reach = scanTiles * Constants.BlockSize;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            ahead, ahead + Vector3.Down * reach, 1, exclude));
        if (hit.Count == 0 || hit["collider"].AsGodotObject() is Entity)
            return false;
        solidAheadInRange = true;
        float hitDistance = ahead.DistanceTo((Vector3)hit["position"]);
        if (hitDistance <= 2f * Constants.BlockSize + 0.1f)
            immediateSolidAhead = true;
        return true;
    }

    private void StepDripplerTick(Player target)
    {
        Vector3 selfCenter = GlobalPosition + Vector3.Up * (DripplerCenterHeightPx * DripplerPixel);
        Vector3 playerCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        bool dayTime = Player?.MainScene?.DayCycleNode?.IsNight != true;
        ProbeDripplerGround(target, selfCenter, playerCenter, out bool solidAhead, out bool immediateSolid);
        DripplerState before = _dripplerState;
        _dripplerState = StepDripplerState(_dripplerState, GlobalPosition, selfCenter, playerCenter,
            dayTime, solidAhead, immediateSolid);
        Vector3 motion = new(
            _dripplerState.HorizontalVelocityPx.X * DripplerPixel,
            -_dripplerState.VerticalVelocityPx * DripplerPixel,
            _dripplerState.HorizontalVelocityPx.Z * DripplerPixel);
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            float bouncedY = before.VerticalVelocityPx * DripplerCollideYFactor;
            if (bouncedY > 0f && bouncedY < 1f) bouncedY = 1f;
            else if (bouncedY < 0f && bouncedY > -1f) bouncedY = -1f;
            _dripplerState.VerticalVelocityPx = bouncedY;
            _dripplerBounceCount++;
        }
        Vector3 normalXZ = new(normal.X, 0f, normal.Z);
        if (normalXZ.LengthSquared() > 0.01f)
        {
            Vector3 bouncedXZ = before.HorizontalVelocityPx * DripplerCollideXFactor;
            if (bouncedXZ.Length() < 1f)
                bouncedXZ = normalXZ.Normalized();
            _dripplerState.HorizontalVelocityPx = bouncedXZ;
            _dripplerBounceCount++;
        }
    }

    public void ResetDripplerStateForTest()
    {
        _dripplerState = new DripplerState
        {
            Anchor = GlobalPosition,
            FacingSign = 1,
            TargetDirY = 1,
        };
        _dripplerTickAccumulator = 0f;
        _dripplerBounceCount = 0;
    }

    public void SetDripplerCycleForTest(float cycle, int facingSign)
    {
        _dripplerState.Cycle = cycle;
        _dripplerState.FacingSign = facingSign;
    }

    public void SetDripplerVelocityForTest(Vector3 horizontalPx, float verticalPx)
    {
        _dripplerState.HorizontalVelocityPx = horizontalPx;
        _dripplerState.VerticalVelocityPx = verticalPx;
    }

    public void SetDripplerAnchorForTest(Vector3 worldAnchor) =>
        _dripplerState.Anchor = worldAnchor;

    public void AdvanceDripplerForTest(int ticks)
    {
        if (!_dripplerActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepDripplerTick(target);
        }
    }
}
