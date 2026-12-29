using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 6 Eater of Souls and NPC 173 Crimera (NPC.cs SetDefaults 6785 /
/// 9048, AI_005_EaterOfSouls 42551-43090). noGravity tile-colliding erratic
/// flyers: target and self centers snap to an 8 px grid, max speed 4 px/tick,
/// acceleration 0.02 px/tick^2 (type 6 uses 0.035 on Expert+); above 100 px an
/// ai[0] oscillator pushes vertical velocity +-0.023 and sideways +-0.023
/// (wrapping 200 -> -200); below 150 px the aim velocity adds 0.007 of desired
/// velocity; wet lift is +0.3 up (damped 0.95) capped 2; collisions bounce at
/// -0.4 with minimum 2 px/tick.
/// </summary>
public partial class Enemy
{
    public const float EaterOfSoulsPixel = 0.03125f;
    public const float EaterOfSoulsMaxSpeedPx = 4f;
    public const float EaterOfSoulsAccelPx = 0.02f;
    public const float EaterOfSoulsExpertAccelPx = 0.035f;
    public const float EaterOfSoulsWobbleAccelPx = 0.023f;
    public const float EaterOfSoulsCloseBoostFactor = 0.007f;
    public const float EaterOfSoulsCloseRangePx = 150f;
    public const float EaterOfSoulsWobbleRangePx = 100f;
    public const float EaterOfSoulsPhaseLimit = 200f;
    public const float EaterOfSoulsWaterLiftPx = 0.3f;
    public const float EaterOfSoulsWaterDamp = 0.95f;
    public const float EaterOfSoulsWaterMaxRisePx = 2f;
    public const float EaterOfSoulsBounceFactor = -0.4f;
    public const float EaterOfSoulsMinBouncePx = 2f;
    public const float EaterOfSoulsMinBounceYThresholdPx = 1.5f;

    public struct EaterOfSoulsState
    {
        public float Phase;            // vanilla ai[0] (-200..200 oscillator)
        public Vector3 VelocityPx;     // Godot X/Y-up/Z pixels per tick
        public int FacingSign;         // vanilla direction (1 right, -1 left)
    }

    private bool _eaterOfSoulsActive;
    private bool _eaterOfSoulsIsEater;
    private EaterOfSoulsState _eaterOfSoulsState;
    private float _eaterOfSoulsTickAccumulator;

    public bool IsEaterOfSouls => _eaterOfSoulsActive;
    public bool IsEaterOfSoulsType => _eaterOfSoulsIsEater;
    public float EaterOfSoulsPhase => _eaterOfSoulsState.Phase;
    public Vector3 EaterOfSoulsVelocityPx => _eaterOfSoulsState.VelocityPx;
    public int EaterOfSoulsFacingSign => _eaterOfSoulsState.FacingSign;

    private void ConfigureEaterOfSouls()
    {
        _eaterOfSoulsActive = TypeId is "EaterOfSouls" or "Crimera";
        if (!_eaterOfSoulsActive) return;
        _eaterOfSoulsIsEater = TypeId == "EaterOfSouls";
        _eaterOfSoulsState = default;
        _eaterOfSoulsTickAccumulator = 0f;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float EaterOfSoulsRound8(float px) => (int)(px / 8f) * 8f;

    private static Vector3 EaterOfSoulsRound8(Vector3 px) => new(
        EaterOfSoulsRound8(px.X),
        EaterOfSoulsRound8(px.Y),
        EaterOfSoulsRound8(px.Z));

    private static float MoveTowardPx(float current, float target, float maxDelta)
    {
        if (Mathf.Abs(target - current) <= maxDelta) return target;
        return current + Mathf.Sign(target - current) * maxDelta;
    }

    /// <summary>One fixed 60 Hz AI_005 tick for NPC 6 Eater of Souls / NPC 173 Crimera.</summary>
    public static EaterOfSoulsState StepEaterOfSoulsState(EaterOfSoulsState state,
        Vector3 selfCenterPx, Vector3 targetCenterPx, float maxSpeedPx, float accelPx,
        bool wet, bool targetDead = false)
    {
        state.FacingSign = targetCenterPx.X >= selfCenterPx.X ? 1 : -1;
        Vector3 delta = EaterOfSoulsRound8(targetCenterPx) - EaterOfSoulsRound8(selfCenterPx);
        float distance = delta.Length();
        Vector3 desired;
        if (targetDead)
            desired = new Vector3(state.FacingSign * maxSpeedPx * 0.5f, maxSpeedPx * 0.5f, 0f);
        else if (distance <= 0.0001f)
            desired = state.VelocityPx;
        else
            desired = delta / distance * maxSpeedPx;

        if (!targetDead && distance > EaterOfSoulsWobbleRangePx)
        {
            state.Phase += 1f;
            if (state.Phase > 0f)
                state.VelocityPx.Y -= EaterOfSoulsWobbleAccelPx;
            else
                state.VelocityPx.Y += EaterOfSoulsWobbleAccelPx;
            Vector3 horizontal = new(delta.X, 0f, delta.Z);
            Vector3 perp = horizontal.LengthSquared() > 0.0001f
                ? new Vector3(-horizontal.Z, 0f, horizontal.X).Normalized()
                : new Vector3(0f, 0f, 1f);
            if (state.Phase < -100f || state.Phase > 100f)
                state.VelocityPx += perp * EaterOfSoulsWobbleAccelPx;
            else
                state.VelocityPx -= perp * EaterOfSoulsWobbleAccelPx;
            if (state.Phase > EaterOfSoulsPhaseLimit)
                state.Phase = -EaterOfSoulsPhaseLimit;
        }
        if (!targetDead && distance < EaterOfSoulsCloseRangePx)
            state.VelocityPx += desired * EaterOfSoulsCloseBoostFactor;

        state.VelocityPx.X = MoveTowardPx(state.VelocityPx.X, desired.X, accelPx);
        state.VelocityPx.Y = MoveTowardPx(state.VelocityPx.Y, desired.Y, accelPx);
        state.VelocityPx.Z = MoveTowardPx(state.VelocityPx.Z, desired.Z, accelPx);

        if (wet)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= EaterOfSoulsWaterDamp;
            state.VelocityPx.Y += EaterOfSoulsWaterLiftPx;
            if (state.VelocityPx.Y > EaterOfSoulsWaterMaxRisePx)
                state.VelocityPx.Y = EaterOfSoulsWaterMaxRisePx;
        }
        return state;
    }

    private bool EaterOfSoulsInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        return fluids.GetFluidAt(GlobalPosition) == FluidType.Water;
    }

    private void TickEaterOfSouls(float dt)
    {
        if (!_eaterOfSoulsActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _eaterOfSoulsTickAccumulator += dt * 60f;
        int steps = (int)_eaterOfSoulsTickAccumulator;
        if (steps <= 0) return;
        _eaterOfSoulsTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepEaterOfSoulsTick(target);
        }
    }

    private float EaterOfSoulsAccel()
    {
        if (!_eaterOfSoulsIsEater) return EaterOfSoulsAccelPx;
        string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
        return difficulty is "Expert" or "Master" or "Legendary"
            ? EaterOfSoulsExpertAccelPx
            : EaterOfSoulsAccelPx;
    }

    private void StepEaterOfSoulsTick(Player target)
    {
        Vector3 selfCenterPx = GlobalPosition / EaterOfSoulsPixel;
        Vector3 targetCenterPx = (target.GlobalPosition + Vector3.Up * 0.8f) / EaterOfSoulsPixel;
        bool wet = EaterOfSoulsInWater();
        EaterOfSoulsState before = _eaterOfSoulsState;
        _eaterOfSoulsState = StepEaterOfSoulsState(_eaterOfSoulsState, selfCenterPx,
            targetCenterPx, EaterOfSoulsMaxSpeedPx, EaterOfSoulsAccel(), wet, target.IsDead);

        Vector3 motion = _eaterOfSoulsState.VelocityPx * EaterOfSoulsPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            float bouncedY = before.VelocityPx.Y * EaterOfSoulsBounceFactor;
            if (bouncedY > 0f && bouncedY < EaterOfSoulsMinBounceYThresholdPx) bouncedY = EaterOfSoulsMinBouncePx;
            else if (bouncedY < 0f && bouncedY > -EaterOfSoulsMinBounceYThresholdPx) bouncedY = -EaterOfSoulsMinBouncePx;
            _eaterOfSoulsState.VelocityPx.Y = bouncedY;
        }
        Vector3 normalXZ = new(normal.X, 0f, normal.Z);
        if (normalXZ.LengthSquared() > 0.01f)
        {
            normalXZ = normalXZ.Normalized();
            Vector3 oldH = new(before.VelocityPx.X, 0f, before.VelocityPx.Z);
            Vector3 bounced = oldH * EaterOfSoulsBounceFactor;
            if (bounced.Length() < 2f || bounced.Dot(normalXZ) < 0f)
                bounced = normalXZ * EaterOfSoulsMinBouncePx;
            _eaterOfSoulsState.VelocityPx.X = bounced.X;
            _eaterOfSoulsState.VelocityPx.Z = bounced.Z;
        }
    }

    public void ResetEaterOfSoulsStateForTest()
    {
        _eaterOfSoulsState = default;
        _eaterOfSoulsTickAccumulator = 0f;
    }

    public void SetEaterOfSoulsPhaseForTest(float phase) =>
        _eaterOfSoulsState.Phase = phase;

    public void SetEaterOfSoulsVelocityForTest(Vector3 velocityPx) =>
        _eaterOfSoulsState.VelocityPx = velocityPx;

    public void AdvanceEaterOfSoulsForTest(int ticks)
    {
        if (!_eaterOfSoulsActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepEaterOfSoulsTick(target);
        }
    }
}
