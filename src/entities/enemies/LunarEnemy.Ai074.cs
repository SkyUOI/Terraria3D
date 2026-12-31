using System;
using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_074 (29698-29961) type 418 Solar Corite branch.
/// 2D pixels map onto a 3D vector: horizontal screen X becomes the XZ
/// heading toward the target, screen-down Y becomes -Godot Y.
/// </summary>
public partial class LunarEnemy
{
    public const float LunarAi074Pixel = 0.03125f;
    public const float LunarAi074InitialKnockbackResist = 0.2f;
    public const float LunarAi074NormalKnockbackMult = 0.3f;
    public const float LunarAi074ApproachSpeedPx = 8f;
    public const float LunarAi074WaypointUpPx = 175f;
    public const float LunarAi074WaypointLateralPx = 175f;
    public const float LunarAi074MinApproachDistancePx = 80f;
    public const float LunarAi074MaxApproachDistancePx = 600f;
    public const int LunarAi074ApproachSteerDivisor = 30;
    public const float LunarAi074LoSOverrideTicks = 120f;
    public const float LunarAi074ConeSectorDivisor = 8f;
    public const float LunarAi074BrakeFactor = 0.75f;
    public const int LunarAi074BrakeTicks = 20;
    public const float LunarAi074DashSpeedPx = 9f;
    public const int LunarAi074DashMaxTicks = 30;
    public const float LunarAi074DashAbortDistancePx = 150f;
    public const float LunarAi074DashMinSpeedPx = 7f;
    public const int LunarAi074DashSteerDivisor = 60;
    public const float LunarAi074DashSpeedGainPerTickPx = 16f;
    public const float LunarAi074SlowAimSpeedPx = 0.1f;
    public const float LunarAi074SlowAimLerp = 0.25f;
    public const float LunarAi074RecoveryTicks = 45f;
    public const float LunarAi074RecoveryTickStep = 3f;
    public const float LunarAi074RecoveryVelocityDecay = 0.95f;
    public const float LunarAi074AimJitterHalfRangePx = 0f;

    public struct LunarAi074State
    {
        public int Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public Vector3 AimHorizontalDir;
        public Vector3 VelocityPx;
        public float Rotation;
    }

    public struct LunarAi074Context
    {
        public Vector3 ToTargetCenterPx;
        public bool TargetValid;
        public bool CanHit;
    }

    private static Vector3 LunarAi074SafeNormalize(Vector3 value, Vector3 fallback)
    {
        float len = value.Length();
        return len > 0.000001f && float.IsFinite(len) ? value / len : fallback;
    }

    private static float LunarAi074ComputeRotation(Vector3 velocityPx)
    {
        float horizontal = new Vector2(velocityPx.X, velocityPx.Z).Length();
        float screenDown = -velocityPx.Y;
        if (horizontal <= 0.0001f && Mathf.Abs(screenDown) <= 0.0001f)
            return 0f;
        float rotation = Mathf.Atan2(screenDown, horizontal);
        if (rotation < -Mathf.Pi / 2f)
            rotation += Mathf.Pi;
        if (rotation > Mathf.Pi / 2f)
            rotation -= Mathf.Pi;
        return rotation;
    }

    /// <summary>
    /// Vanilla GetKnockbackMultiplier_ScaledByDifficulty for type 418's
    /// normalKnockbackMult 0.3: KnockbackToEnemiesMultiplier is 1.0 in
    /// Journey/Classic, 0.9 in Expert, 0.8 in Master/Legendary.
    /// </summary>
    public static float ResolveLunarAi074KnockbackResist(string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi074NormalKnockbackMult * difficultyMult;
    }

    public static LunarAi074State StepLunarAi074State(
        LunarAi074State state, in LunarAi074Context ctx)
    {
        state.Rotation = LunarAi074ComputeRotation(state.VelocityPx);
        Vector3 hdir = state.AimHorizontalDir;
        hdir.Y = 0f;
        hdir = hdir.LengthSquared() > 0.000001f
            ? hdir.Normalized()
            : Vector3.Right;
        state.AimHorizontalDir = hdir;

        Vector3 toTarget = ctx.ToTargetCenterPx;
        float distance = toTarget.Length();
        Vector3 flatTarget = new(toTarget.X, 0f, toTarget.Z);
        float horizontalDistance = flatTarget.Length();
        Vector3 transitionDir = horizontalDistance > 0.000001f
            ? flatTarget / horizontalDistance
            : hdir;
        float screenDown = -toTarget.Y;
        float targetAngle = horizontalDistance > 0.0001f ||
            Mathf.Abs(screenDown) > 0.0001f
            ? Mathf.Atan2(screenDown, horizontalDistance)
            : 0f;
        Vector3 targetDir = LunarAi074SafeNormalize(toTarget, Vector3.Zero);
        Vector3 approachDir = targetDir * LunarAi074ApproachSpeedPx;

        if (state.Ai0 == 0)
        {
            Vector3 waypointDelta = toTarget +
                Vector3.Up * LunarAi074WaypointUpPx -
                transitionDir * LunarAi074WaypointLateralPx;
            Vector3 waypointDir = LunarAi074SafeNormalize(
                waypointDelta, Vector3.Up) * LunarAi074ApproachSpeedPx;
            bool canHit = ctx.CanHit;
            if (state.Ai3 >= LunarAi074LoSOverrideTicks)
                canHit = true;
            bool inCone =
                targetAngle > Mathf.Pi / LunarAi074ConeSectorDivisor &&
                targetAngle < Mathf.Pi - Mathf.Pi / LunarAi074ConeSectorDivisor;
            canHit = canHit && inCone;
            bool tooClose = distance < LunarAi074MinApproachDistancePx;
            bool tooFar = distance > LunarAi074MaxApproachDistancePx;
            if (tooClose || tooFar || !canHit)
            {
                state.VelocityPx =
                    (state.VelocityPx * (LunarAi074ApproachSteerDivisor - 1) +
                        waypointDir) / LunarAi074ApproachSteerDivisor;
                if (!canHit)
                {
                    if (!tooClose && !tooFar)
                        state.Ai3 += 1f;
                }
                else
                {
                    state.Ai3 = 0f;
                }
            }
            else
            {
                state.Ai0 = 1;
                state.AimHorizontalDir = transitionDir;
                state.Ai2 = approachDir.Dot(transitionDir);
                state.Ai3 = -approachDir.Y;
            }
        }
        else if (state.Ai0 == 1)
        {
            bool fast = state.VelocityPx.Length() > 2f;
            if (!fast && ctx.TargetValid)
            {
                Vector3 value = LunarAi074SafeNormalize(
                    toTarget, Vector3.Zero) * LunarAi074SlowAimSpeedPx;
                state.VelocityPx = state.VelocityPx.Lerp(
                    value, LunarAi074SlowAimLerp);
            }
            if (fast)
                state.VelocityPx *= LunarAi074BrakeFactor;
            state.Ai1 += 1f;
            if (state.Ai1 >= LunarAi074BrakeTicks)
            {
                state.Ai0 = 2;
                state.Ai1 = 0f;
                Vector3 aim = state.AimHorizontalDir * state.Ai2 +
                    Vector3.Up * -state.Ai3;
                Vector3 dashDir = LunarAi074SafeNormalize(
                    aim, state.AimHorizontalDir);
                state.VelocityPx = dashDir * LunarAi074DashSpeedPx;
            }
        }
        else if (state.Ai0 == 2)
        {
            state.Ai1 += 1f;
            bool belowTarget = toTarget.Y > 0f;
            bool abortByTimer = state.Ai1 >= LunarAi074DashMaxTicks &&
                distance > LunarAi074DashAbortDistancePx && belowTarget;
            float speed = state.VelocityPx.Length();
            if (abortByTimer || speed < LunarAi074DashMinSpeedPx)
            {
                state.VelocityPx /= 2f;
                state.Ai0 = 4;
                state.Ai1 = LunarAi074RecoveryTicks;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
            else
            {
                Vector3 dir = LunarAi074SafeNormalize(
                    toTarget, state.AimHorizontalDir);
                state.VelocityPx =
                    (state.VelocityPx * (LunarAi074DashSteerDivisor - 1) +
                        dir * (speed + LunarAi074DashSpeedGainPerTickPx)) /
                    LunarAi074DashSteerDivisor;
            }
        }
        else if (state.Ai0 == 4)
        {
            state.Ai1 -= LunarAi074RecoveryTickStep;
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = 0;
                state.Ai1 = 0f;
            }
            state.VelocityPx *= LunarAi074RecoveryVelocityDecay;
        }
        return state;
    }

    private bool _lunarAi074Active;
    private LunarAi074State _lunarAi074State;
    private float _lunarAi074Accumulator;
    private int _lunarAi074TicksProcessed;
    private float _lunarAi074CurrentKnockbackResist;

    public bool IsLunarAi074 => _lunarAi074Active;
    public int LunarAi074Ai0 => _lunarAi074State.Ai0;
    public float LunarAi074Ai1 => _lunarAi074State.Ai1;
    public float LunarAi074Ai2 => _lunarAi074State.Ai2;
    public float LunarAi074Ai3 => _lunarAi074State.Ai3;
    public Vector3 LunarAi074VelocityPx => _lunarAi074State.VelocityPx;
    public Vector3 LunarAi074AimHorizontalDir => _lunarAi074State.AimHorizontalDir;
    public float LunarAi074RotationRadians => _lunarAi074State.Rotation;
    public int LunarAi074TicksProcessed => _lunarAi074TicksProcessed;
    public float LunarAi074KnockbackResist => _lunarAi074CurrentKnockbackResist;

    private void ConfigureLunarAi074()
    {
        _lunarAi074Active = TypeId == "SolarCorite";
        if (!_lunarAi074Active) return;
        IsFlying = true;
        _lunarAi074State = new LunarAi074State
        {
            AimHorizontalDir = Vector3.Right,
        };
        _lunarAi074Accumulator = 0f;
        _lunarAi074TicksProcessed = 0;
        _lunarAi074CurrentKnockbackResist = LunarAi074InitialKnockbackResist;
        if (Health != null)
            Health.KnockbackResistance = 1f - _lunarAi074CurrentKnockbackResist;
    }

    private bool LunarAi074CanHit(Vector3 from, Vector3 to)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.3f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private bool TryTickLunarAi074(float dt)
    {
        if (!_lunarAi074Active || IsDead) return false;
        if (dt <= 0f) return true;
        var target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target))
        {
            var players = GetTree()?.GetNodesInGroup("player");
            target = players != null && players.Count > 0 ? players[0] as Player : null;
        }
        bool targetExists = target != null && GodotObject.IsInstanceValid(target);
        bool targetValid = targetExists && !target!.IsDead;
        Vector3 targetCenter = targetExists
            ? target!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        _lunarAi074Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi074Accumulator);
        if (steps <= 0) return true;
        _lunarAi074Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return true;
            StepLunarAi074RuntimeTick(targetCenter, targetValid);
        }
        return true;
    }

    private void StepLunarAi074RuntimeTick(Vector3 targetCenter, bool targetValid)
    {
        var main = GetTree()?.CurrentScene as Main;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / LunarAi074Pixel;
        var ctx = new LunarAi074Context
        {
            ToTargetCenterPx = toTargetPx,
            TargetValid = targetValid,
            CanHit = LunarAi074CanHit(GlobalPosition, targetCenter),
        };
        int previousState = _lunarAi074State.Ai0;
        _lunarAi074State = StepLunarAi074State(_lunarAi074State, in ctx);
        _lunarAi074TicksProcessed++;

        if (previousState == 0)
            _lunarAi074CurrentKnockbackResist =
                ResolveLunarAi074KnockbackResist(main?.WorldDifficulty);
        else if (previousState is 1 or 2)
            _lunarAi074CurrentKnockbackResist = 0f;
        if (Health != null)
            Health.KnockbackResistance = 1f - _lunarAi074CurrentKnockbackResist;

        GlobalPosition += _lunarAi074State.VelocityPx * LunarAi074Pixel;
        Velocity = _lunarAi074State.VelocityPx * (LunarAi074Pixel * 60f);
    }

    public void ResetLunarAi074StateForTest()
    {
        _lunarAi074State = new LunarAi074State
        {
            AimHorizontalDir = Vector3.Right,
        };
        _lunarAi074Accumulator = 0f;
        _lunarAi074TicksProcessed = 0;
        _lunarAi074CurrentKnockbackResist = LunarAi074InitialKnockbackResist;
        if (Health != null)
            Health.KnockbackResistance = 1f - _lunarAi074CurrentKnockbackResist;
    }

    public void SetLunarAi074StateForTest(int ai0, float ai1, float ai2, float ai3,
        Vector3 velocityPx, Vector3 aimHorizontalDir)
    {
        _lunarAi074State.Ai0 = ai0;
        _lunarAi074State.Ai1 = ai1;
        _lunarAi074State.Ai2 = ai2;
        _lunarAi074State.Ai3 = ai3;
        _lunarAi074State.VelocityPx = velocityPx;
        _lunarAi074State.AimHorizontalDir = aimHorizontalDir.LengthSquared() > 0.000001f
            ? new Vector3(aimHorizontalDir.X, 0f, aimHorizontalDir.Z).Normalized()
            : Vector3.Right;
    }

    public void AdvanceLunarAi074ForTest(int ticks)
    {
        if (!_lunarAi074Active || IsDead) return;
        var target = Player;
        bool targetExists = target != null && GodotObject.IsInstanceValid(target);
        bool targetValid = targetExists && !target!.IsDead;
        Vector3 targetCenter = targetExists
            ? target!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi074RuntimeTick(targetCenter, targetValid);
        }
    }
}
