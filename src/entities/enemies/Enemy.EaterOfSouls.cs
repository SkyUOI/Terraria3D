using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 6 Eater of Souls, 173 Crimera, 205 Moth, 23 Meteor Head and 5
/// Servant of Cthulhu (NPC.cs AI_005_EaterOfSouls 42553-43107).
/// noGravity flyers: target and self centers snap to an 8 px grid. Per-type
/// parameters: Eater of Souls max 4 accel .02 (.035 Expert+); Crimera max 4
/// accel .02; Moth max 3.25 accel .018; Meteor Head max 1 accel .03; Servant
/// of Cthulhu max 5 accel .03. Eater/Crimera/Moth wobble around the 100 px
/// ring (+-.023) and wrap >200 -> -200; Eater/Crimera also get the <150 px
/// aim boost (*.007) and +0.3 wet lift (cap 2), Moth gets +0.5 wet lift
/// (cap 4), and all except Eater/Crimera use flag5 extra acceleration when
/// crossing the desired-velocity sign. Servant/Meteor Head have noTileCollide;
/// Eater/Crimera/Moth collide with tiles and bounce at -0.4 (-0.7 for Moth)
/// with minimum 2 px/tick X and 1.5->2 px/tick Y. Servant (and any type when
/// the player is dead) accelerates upward +2*accel and calls EncourageDespawn(10).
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

    public enum Ai005RotationMode
    {
        Generic,
        Target,
        MeteorHead,
        VelocityX,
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
        bool DayAscent,
        bool NoTileCollide = false,
        float CollisionBounceFactor = -0.4f,
        Ai005RotationMode RotationMode = Ai005RotationMode.Generic);

    public const float EaterOfSoulsPixel = 0.03125f;
    public const float EaterOfSoulsMaxSpeedPx = 4f;
    public const float EaterOfSoulsAccelPx = 0.02f;
    public const float EaterOfSoulsExpertAccelPx = 0.035f;
    public const float Ai005MothMaxSpeedPx = 3.25f;
    public const float Ai005MothAccelPx = 0.018f;
    public const float Ai005MeteorHeadMaxSpeedPx = 1f;
    public const float Ai005MeteorHeadAccelPx = 0.03f;
    public const float Ai005ServantMaxSpeedPx = 5f;
    public const float Ai005ServantAccelPx = 0.03f;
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
    public const float Ai005MothBounceFactor = -0.7f;
    public const float EaterOfSoulsMinBouncePx = 2f;
    public const float EaterOfSoulsMinBounceYThresholdPx = 1.5f;

    public struct EaterOfSoulsState
    {
        public float Phase;            // vanilla ai[0] (-200..200 oscillator)
        public Vector3 VelocityPx;     // Godot X/Y-up/Z pixels per tick
        public int FacingSign;         // vanilla direction (1 right, -1 left)
        public int SpriteDirection;    // vanilla spriteDirection
        public float RotationRadians;  // vanilla rotation (screen-space radians)
        public bool DespawnEncouraged; // vanilla EncourageDespawn state
    }

    private bool _eaterOfSoulsActive;
    private Ai005FlightKind _ai005Kind;
    private Ai005FlightSpec _ai005Spec;
    private EaterOfSoulsState _eaterOfSoulsState;
    private float _eaterOfSoulsTickAccumulator;

    public bool IsEaterOfSouls => _eaterOfSoulsActive;
    public bool IsEaterOfSoulsType => _ai005Kind == Ai005FlightKind.EaterOfSouls;
    public Ai005FlightKind Ai005FlightKindValue => _ai005Kind;
    public Ai005FlightSpec Ai005ActiveSpec => _ai005Spec;
    public float EaterOfSoulsPhase => _eaterOfSoulsState.Phase;
    public Vector3 EaterOfSoulsVelocityPx => _eaterOfSoulsState.VelocityPx;
    public int EaterOfSoulsFacingSign => _eaterOfSoulsState.FacingSign;
    public int EaterOfSoulsSpriteDirection => _eaterOfSoulsState.SpriteDirection;
    public float EaterOfSoulsRotationRadians => _eaterOfSoulsState.RotationRadians;
    public bool EaterOfSoulsDespawnEncouraged => _eaterOfSoulsState.DespawnEncouraged;

    public static Ai005FlightSpec GetAi005FlightSpec(Ai005FlightKind kind) => kind switch
    {
        Ai005FlightKind.EaterOfSouls => new(4f, 0.02f, 0.035f, true, true, false,
            0.3f, 2f, false, false, EaterOfSoulsBounceFactor, Ai005RotationMode.Target),
        Ai005FlightKind.Crimera => new(4f, 0.02f, 0f, true, true, false,
            0.3f, 2f, false, false, EaterOfSoulsBounceFactor, Ai005RotationMode.Target),
        Ai005FlightKind.Moth => new(3.25f, 0.018f, 0f, true, false, true,
            0.5f, 4f, false, false, Ai005MothBounceFactor, Ai005RotationMode.VelocityX),
        Ai005FlightKind.MeteorHead => new(1f, 0.03f, 0f, false, false, true,
            0f, 0f, false, true, Ai005MothBounceFactor, Ai005RotationMode.MeteorHead),
        Ai005FlightKind.ServantOfCthulhu => new(5f, 0.03f, 0f, false, false, true,
            0f, 0f, true, true, Ai005MothBounceFactor, Ai005RotationMode.Generic),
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
        // Vanilla SetDefaults 5/23 (Servant of Cthulhu, Meteor Head):
        // noGravity = true, noTileCollide = true. 6/173/205 collide with tiles.
        if (_ai005Spec.NoTileCollide)
            CollisionMask = 0;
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

    private static float SteerAi005Component(float current, float target, float accel,
        bool flag5ExtraAccel)
    {
        // Vanilla applies +/-accel once per axis without clamping to the target;
        // flag5 adds a second step while crossing zero from the opposite side.
        if (current < target)
        {
            current += accel;
            if (flag5ExtraAccel && current < 0f && target > 0f)
                current += accel;
        }
        else if (current > target)
        {
            current -= accel;
            if (flag5ExtraAccel && current > 0f && target < 0f)
                current -= accel;
        }
        return current;
    }

    /// <summary>One fixed 60 Hz AI_005 tick for NPC 6 Eater of Souls / NPC 173 Crimera.</summary>
    public static EaterOfSoulsState StepEaterOfSoulsState(EaterOfSoulsState state,
        Vector3 selfCenterPx, Vector3 targetCenterPx, float maxSpeedPx, float accelPx,
        bool wet, bool targetDead = false)
    {
        Ai005FlightSpec spec = new(maxSpeedPx, accelPx, 0f, true, true, false,
            EaterOfSoulsWaterLiftPx, EaterOfSoulsWaterMaxRisePx, false, false,
            EaterOfSoulsBounceFactor, Ai005RotationMode.Target);
        return StepEaterOfSoulsSpecState(state, selfCenterPx, targetCenterPx, spec, accelPx,
            wet, targetDead, dayTime: false);
    }

    /// <summary>One fixed 60 Hz AI_005 tick with a per-type flight spec.</summary>
    public static EaterOfSoulsState StepEaterOfSoulsSpecState(EaterOfSoulsState state,
        Vector3 selfCenterPx, Vector3 targetCenterPx, Ai005FlightSpec spec, float accelPx,
        bool wet, bool targetDead, bool dayTime)
    {
        state.FacingSign = targetCenterPx.X >= selfCenterPx.X ? 1 : -1;
        state.SpriteDirection = state.FacingSign;
        state.DespawnEncouraged = false;
        Vector3 delta = EaterOfSoulsRound8(targetCenterPx) - EaterOfSoulsRound8(selfCenterPx);
        float distance = delta.Length();
        Vector3 desired = distance <= 0.0001f
            ? state.VelocityPx
            : delta / distance * spec.MaxSpeedPx;

        if (spec.Wobble && distance > EaterOfSoulsWobbleRangePx)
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
        if (spec.CloseBoost && distance < EaterOfSoulsCloseRangePx)
            state.VelocityPx += desired * EaterOfSoulsCloseBoostFactor;

        // Vanilla dead-player fallback: desired = (direction*num/2, -num/2)
        // (screen Y-down), overriding the steering target after wobble/boost.
        if (targetDead)
            desired = new Vector3(state.FacingSign * spec.MaxSpeedPx * 0.5f,
                spec.MaxSpeedPx * 0.5f, 0f);

        state.VelocityPx.X = SteerAi005Component(state.VelocityPx.X, desired.X, accelPx,
            spec.Flag5ExtraAccel);
        state.VelocityPx.Y = SteerAi005Component(state.VelocityPx.Y, desired.Y, accelPx,
            spec.Flag5ExtraAccel);
        state.VelocityPx.Z = SteerAi005Component(state.VelocityPx.Z, desired.Z, accelPx,
            spec.Flag5ExtraAccel);

        switch (spec.RotationMode)
        {
            case Ai005RotationMode.Target:
                state.RotationRadians = Mathf.Atan2(-desired.Y, desired.X) - Mathf.Pi / 2f;
                break;
            case Ai005RotationMode.MeteorHead:
                if (desired.X > 0f)
                {
                    state.SpriteDirection = 1;
                    state.RotationRadians = Mathf.Atan2(-desired.Y, desired.X);
                }
                else if (desired.X < 0f)
                {
                    state.SpriteDirection = -1;
                    state.RotationRadians = Mathf.Atan2(-desired.Y, desired.X) + Mathf.Pi;
                }
                break;
            case Ai005RotationMode.VelocityX:
                state.SpriteDirection = state.VelocityPx.X > 0f ? 1 : -1;
                state.RotationRadians = state.VelocityPx.X * 0.1f;
                break;
            default:
                state.RotationRadians = Mathf.Atan2(-state.VelocityPx.Y, state.VelocityPx.X) -
                    Mathf.Pi / 2f;
                break;
        }

        if (wet && spec.WetLiftPx > 0f)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= EaterOfSoulsWaterDamp;
            state.VelocityPx.Y += spec.WetLiftPx;
            if (state.VelocityPx.Y > spec.WetMaxRisePx)
                state.VelocityPx.Y = spec.WetMaxRisePx;
        }
        if ((spec.DayAscent && dayTime) || targetDead)
        {
            state.VelocityPx.Y += accelPx * 2f;
            state.DespawnEncouraged = true;
        }
        return state;
    }

    private Vector2 EaterOfSoulsBodyHalfExtentsWorld()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (HitCollider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(0.45f, 0.6f);
    }

    private bool EaterOfSoulsIsWet()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla Collision.WetCollision tests the full NPC rectangle against any
        // liquid tile (water/honey/lava/shimmer); sample center + inset AABB corners.
        Vector2 half = EaterOfSoulsBodyHalfExtentsWorld();
        float hx = Mathf.Max(0.05f, half.X * 0.9f);
        float hy = Mathf.Max(0.05f, half.Y * 0.9f);
        Vector3 center = GlobalPosition;
        if (fluids.GetFluidAt(center) != FluidType.None) return true;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 probe = center + new Vector3(sx * hx, sy * hy, sz * hx);
                    if (fluids.GetFluidAt(probe) != FluidType.None) return true;
                }
            }
        }
        return false;
    }

    private void TickEaterOfSouls(float dt)
    {
        if (!_eaterOfSoulsActive || IsDead || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        if (!aggroTarget.Found)
        {
            if (Player != null && GodotObject.IsInstanceValid(Player) && Player.IsDead)
            {
                _eaterOfSoulsTickAccumulator += dt * 60f;
                int deadSteps = (int)_eaterOfSoulsTickAccumulator;
                if (deadSteps <= 0) return;
                _eaterOfSoulsTickAccumulator -= deadSteps;
                if (deadSteps > 8) deadSteps = 8;
                for (int i = 0; i < deadSteps; i++)
                {
                    if (IsDead || IsQueuedForDeletion()) return;
                    StepEaterOfSoulsTick(Player);
                    if (StepEaterOfSoulsDespawn(Player)) return;
                }
            }
            return;
        }
        _eaterOfSoulsTickAccumulator += dt * 60f;
        int steps = (int)_eaterOfSoulsTickAccumulator;
        if (steps <= 0) return;
        _eaterOfSoulsTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepEaterOfSoulsTick(aggroTarget.Position, targetDead: false);
            if (StepEaterOfSoulsDespawn(aggroTarget.LocalPlayer)) return;
        }
    }

    private bool StepEaterOfSoulsDespawn(Player? target)
    {
        if (_eaterOfSoulsState.DespawnEncouraged && !SpawnedFromStatue) EncourageAiDespawn(10);
        return StepAiDespawnClock(target);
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

    private void StepEaterOfSoulsTick(Player target) =>
        StepEaterOfSoulsTick(target.GlobalPosition, target.IsDead);

    private void StepEaterOfSoulsTick(Vector3 targetPos, bool targetDead)
    {
        Vector3 selfCenterPx = GlobalPosition / EaterOfSoulsPixel;
        Vector3 targetCenterPx = (targetPos + Vector3.Up * 0.8f) / EaterOfSoulsPixel;
        bool wet = EaterOfSoulsIsWet();
        bool dayTime = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.DayCycleNode?.IsNight != true;
        EaterOfSoulsState before = _eaterOfSoulsState;
        _eaterOfSoulsState = StepEaterOfSoulsSpecState(_eaterOfSoulsState, selfCenterPx,
            targetCenterPx, _ai005Spec, EaterOfSoulsAccel(), wet, targetDead, dayTime);

        Vector3 motion = _eaterOfSoulsState.VelocityPx * EaterOfSoulsPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        // Vanilla 5/23 noTileCollide never reach this bounce block; Eater/Crimera
        // use 0.4 and Moth uses 0.7 (NPC.cs 42894-42917).
        float bounceFactor = _ai005Spec.CollisionBounceFactor;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            float bouncedY = before.VelocityPx.Y * bounceFactor;
            if (bouncedY > 0f && bouncedY < EaterOfSoulsMinBounceYThresholdPx) bouncedY = EaterOfSoulsMinBouncePx;
            else if (bouncedY < 0f && bouncedY > -EaterOfSoulsMinBounceYThresholdPx) bouncedY = -EaterOfSoulsMinBouncePx;
            _eaterOfSoulsState.VelocityPx.Y = bouncedY;
        }
        Vector3 normalXZ = new(normal.X, 0f, normal.Z);
        if (normalXZ.LengthSquared() > 0.01f)
        {
            normalXZ = normalXZ.Normalized();
            Vector3 oldH = new(before.VelocityPx.X, 0f, before.VelocityPx.Z);
            Vector3 bounced = oldH * bounceFactor;
            if (bounced.Length() < EaterOfSoulsMinBouncePx || bounced.Dot(normalXZ) < 0f)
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
            if (IsDead || IsQueuedForDeletion()) return;
            StepEaterOfSoulsTick(target);
            if (StepEaterOfSoulsDespawn(target)) return;
        }
    }
}
