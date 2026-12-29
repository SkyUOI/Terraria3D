using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 6 Eater of Souls, 173 Crimera, 205 Moth, 23 Meteor Head and 5
/// Servant of Cthulhu (NPC.cs AI_005_EaterOfSouls 42551-43090).
/// noGravity tile-colliding flyers: target and self centers snap to an 8 px
/// grid. Per-type parameters: Eater of Souls max 4 accel .02 (.035 Expert+);
/// Crimera max 4 accel .02; Moth max 3.25 accel .018; Meteor Head max 1 accel
/// .03; Servant of Cthulhu max 6 accel .05. Eater/Crimera/Moth use the above
/// 100 px ai[0] wobble (+-.023) and wrap >200 -> -200; Eater/Crimera also get
/// the <150 px aim boost (*.007) and +0.3 wet lift (cap 2), Moth gets +0.5 wet
/// lift (cap 4), and all except Eater/Crimera use flag5 extra acceleration when
/// moving opposite the desired velocity. Servant accelerates upward +2*accel
/// in daytime. Collisions bounce at -0.4 with minimum 2 px/tick.
/// </summary>
public partial class Enemy
{
    public enum Ai005FlightKind
    {
        None,
        EaterOfSouls,
        Crimera,
        Moth,
        MeteorHead,
        ServantOfCthulhu,
    }

    public readonly record struct Ai005FlightSpec(
        float MaxSpeedPx,
        float AccelPx,
        float ExpertAccelPx,
        bool Wobble,
        bool CloseBoost,
        bool Flag5ExtraAccel,
        float WetLiftPx,
        float WetMaxRisePx,
        bool DayAscent);

    public const float EaterOfSoulsPixel = 0.03125f;
    public const float EaterOfSoulsMaxSpeedPx = 4f;
    public const float EaterOfSoulsAccelPx = 0.02f;
    public const float EaterOfSoulsExpertAccelPx = 0.035f;
    public const float Ai005MothMaxSpeedPx = 3.25f;
    public const float Ai005MothAccelPx = 0.018f;
    public const float Ai005MeteorHeadMaxSpeedPx = 1f;
    public const float Ai005MeteorHeadAccelPx = 0.03f;
    public const float Ai005ServantMaxSpeedPx = 6f;
    public const float Ai005ServantAccelPx = 0.05f;
    public const float EaterOfSoulsWobbleAccelPx = 0.023f;
    public const float EaterOfSoulsCloseBoostFactor = 0.007f;
    public const float EaterOfSoulsCloseRangePx = 150f;
    public const float EaterOfSoulsWobbleRangePx = 100f;
    public const float EaterOfSoulsPhaseLimit = 200f;
    public const float EaterOfSoulsWaterLiftPx = 0.3f;
    public const float EaterOfSoulsWaterDamp = 0.95f;
    public const float EaterOfSoulsWaterMaxRisePx = 2f;
    public const float Ai005MothWaterLiftPx = 0.5f;
    public const float Ai005MothWaterMaxRisePx = 4f;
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
    private Ai005FlightKind _ai005Kind;
    private Ai005FlightSpec _ai005Spec;
    private EaterOfSoulsState _eaterOfSoulsState;
    private float _eaterOfSoulsTickAccumulator;

    public bool IsEaterOfSouls => _eaterOfSoulsActive;
    public bool IsEaterOfSoulsType => _ai005Kind == Ai005FlightKind.EaterOfSouls;
    public Ai005FlightKind Ai005FlightKindValue => _ai005Kind;
    public float EaterOfSoulsPhase => _eaterOfSoulsState.Phase;
    public Vector3 EaterOfSoulsVelocityPx => _eaterOfSoulsState.VelocityPx;
    public int EaterOfSoulsFacingSign => _eaterOfSoulsState.FacingSign;

    public static Ai005FlightSpec GetAi005FlightSpec(Ai005FlightKind kind) => kind switch
    {
        Ai005FlightKind.EaterOfSouls => new(4f, 0.02f, 0.035f, true, true, false, 0.3f, 2f, false),
        Ai005FlightKind.Crimera => new(4f, 0.02f, 0f, true, true, false, 0.3f, 2f, false),
        Ai005FlightKind.Moth => new(3.25f, 0.018f, 0f, true, false, true, 0.5f, 4f, false),
        Ai005FlightKind.MeteorHead => new(1f, 0.03f, 0f, false, false, true, 0f, 0f, false),
        Ai005FlightKind.ServantOfCthulhu => new(6f, 0.05f, 0f, false, false, true, 0f, 0f, true),
        _ => default,
    };

    private void ConfigureEaterOfSouls()
    {
        _ai005Kind = TypeId switch
        {
            "EaterOfSouls" => Ai005FlightKind.EaterOfSouls,
            "Crimera" => Ai005FlightKind.Crimera,
            "Moth" => Ai005FlightKind.Moth,
            "MeteorHead" => Ai005FlightKind.MeteorHead,
            "ServantofCthulhu" => Ai005FlightKind.ServantOfCthulhu,
            _ => Ai005FlightKind.None,
        };
        _eaterOfSoulsActive = _ai005Kind != Ai005FlightKind.None;
        if (!_eaterOfSoulsActive) return;
        _ai005Spec = GetAi005FlightSpec(_ai005Kind);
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

    private static float SteerAi005Component(float current, float target, float accel,
        bool flag5ExtraAccel)
    {
        float next = MoveTowardPx(current, target, accel);
        if (flag5ExtraAccel)
        {
            if (target > 0f && next < 0f)
                next = MoveTowardPx(next, target, accel);
            else if (target < 0f && next > 0f)
                next = MoveTowardPx(next, target, accel);
        }
        return next;
    }

    /// <summary>One fixed 60 Hz AI_005 tick for NPC 6 Eater of Souls / NPC 173 Crimera.</summary>
    public static EaterOfSoulsState StepEaterOfSoulsState(EaterOfSoulsState state,
        Vector3 selfCenterPx, Vector3 targetCenterPx, float maxSpeedPx, float accelPx,
        bool wet, bool targetDead = false)
    {
        Ai005FlightSpec spec = new(maxSpeedPx, accelPx, 0f, true, true, false,
            EaterOfSoulsWaterLiftPx, EaterOfSoulsWaterMaxRisePx, false);
        return StepEaterOfSoulsSpecState(state, selfCenterPx, targetCenterPx, spec, accelPx,
            wet, targetDead, dayTime: false);
    }

    /// <summary>One fixed 60 Hz AI_005 tick with a per-type flight spec.</summary>
    public static EaterOfSoulsState StepEaterOfSoulsSpecState(EaterOfSoulsState state,
        Vector3 selfCenterPx, Vector3 targetCenterPx, Ai005FlightSpec spec, float accelPx,
        bool wet, bool targetDead, bool dayTime)
    {
        state.FacingSign = targetCenterPx.X >= selfCenterPx.X ? 1 : -1;
        Vector3 delta = EaterOfSoulsRound8(targetCenterPx) - EaterOfSoulsRound8(selfCenterPx);
        float distance = delta.Length();
        Vector3 desired;
        if (targetDead)
            desired = new Vector3(state.FacingSign * spec.MaxSpeedPx * 0.5f,
                spec.MaxSpeedPx * 0.5f, 0f);
        else if (distance <= 0.0001f)
            desired = state.VelocityPx;
        else
            desired = delta / distance * spec.MaxSpeedPx;

        if (spec.Wobble && !targetDead && distance > EaterOfSoulsWobbleRangePx)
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
        if (spec.CloseBoost && !targetDead && distance < EaterOfSoulsCloseRangePx)
            state.VelocityPx += desired * EaterOfSoulsCloseBoostFactor;

        state.VelocityPx.X = SteerAi005Component(state.VelocityPx.X, desired.X, accelPx,
            spec.Flag5ExtraAccel);
        state.VelocityPx.Y = SteerAi005Component(state.VelocityPx.Y, desired.Y, accelPx,
            spec.Flag5ExtraAccel);
        state.VelocityPx.Z = SteerAi005Component(state.VelocityPx.Z, desired.Z, accelPx,
            spec.Flag5ExtraAccel);

        if (wet && spec.WetLiftPx > 0f)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= EaterOfSoulsWaterDamp;
            state.VelocityPx.Y += spec.WetLiftPx;
            if (state.VelocityPx.Y > spec.WetMaxRisePx)
                state.VelocityPx.Y = spec.WetMaxRisePx;
        }
        if (spec.DayAscent && dayTime)
            state.VelocityPx.Y += accelPx * 2f;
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
        if (_ai005Spec.ExpertAccelPx > 0f)
        {
            string difficulty = Player?.MainScene?.WorldDifficulty ?? "Classic";
            if (difficulty is "Expert" or "Master" or "Legendary")
                return _ai005Spec.ExpertAccelPx;
        }
        return _ai005Spec.AccelPx;
    }

    private void StepEaterOfSoulsTick(Player target)
    {
        Vector3 selfCenterPx = GlobalPosition / EaterOfSoulsPixel;
        Vector3 targetCenterPx = (target.GlobalPosition + Vector3.Up * 0.8f) / EaterOfSoulsPixel;
        bool wet = EaterOfSoulsInWater();
        bool dayTime = Player?.MainScene?.DayCycleNode?.IsNight != true;
        EaterOfSoulsState before = _eaterOfSoulsState;
        _eaterOfSoulsState = StepEaterOfSoulsSpecState(_eaterOfSoulsState, selfCenterPx,
            targetCenterPx, _ai005Spec, EaterOfSoulsAccel(), wet, target.IsDead, dayTime);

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
