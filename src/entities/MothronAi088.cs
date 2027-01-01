using System;
using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Targeted vanilla 1.4.6.2 AI_088 Mothron 477 corrections (NPC.cs 31943-32388):
/// screen-Y offsets converted to Godot +Up, justHit attack timer bonus,
/// egg-approach speed/clamp and egg-lay approach/timer rules.
/// </summary>
public partial class MothronEnemy
{
    public const float MothronAi088ChargeAimUpPx = 20f;
    public const float MothronAi088SwoopSideOffsetPx = 400f;
    public const float MothronAi088SwoopUpPx = 12f;
    public const float MothronAi088HoverAbovePx = 200f;
    public const float MothronAi088DespawnUpPx = 8f;
    public const float MothronAi088EggApproachBaseSpeedPx = 6f;
    public const float MothronAi088EggApproachMaxSpeedPx = 10f;
    public const float MothronAi088EggApproachRangePx = 150f;
    public const float MothronAi088EggLayMaxSpeedPx = 4f;
    public const int MothronAi088EggLayTicksClassic = 70;
    public const int MothronAi088EggLayTicksExpert = 52;

    public float MothronAi088AttackTimerTicks => _attackTimerTicks;
    public bool MothronAi088HasEggSpot => _hasEggSpot;

    /// <summary>Vanilla state 2 vector173.Y -= 20 screen px => Godot +Up 20 px.</summary>
    public static Vector3 ResolveMothronAi088ChargeAim(Vector3 targetDeltaWorld,
        float pxWorld) =>
        targetDeltaWorld + Vector3.Up * (MothronAi088ChargeAimUpPx * pxWorld);

    /// <summary>Vanilla state 3/3.1 vector174: horizontal +/-400 px away side,
    /// screen Y -= 12 => Godot +Up 12 px.</summary>
    public static Vector3 ResolveMothronAi088SwoopDestination(
        Vector3 targetCenterWorld, Vector3 bossCenterWorld, float pxWorld)
    {
        Vector3 flat = targetCenterWorld - bossCenterWorld;
        flat.Y = 0f;
        Vector3 side = flat.LengthSquared() > 0.0001f
            ? -flat.Normalized()
            : Vector3.Right;
        return targetCenterWorld +
            side * (MothronAi088SwoopSideOffsetPx * pxWorld) +
            Vector3.Up * (MothronAi088SwoopUpPx * pxWorld);
    }

    public static float ResolveMothronAi088DespawnUpWorld()
    {
        return MothronAi088DespawnUpPx * PxTickToSpeed;
    }

    public static float ResolveMothronAi088EggApproachSpeedPx(float distPx)
    {
        return MathF.Min(
            MothronAi088EggApproachBaseSpeedPx + distPx / MothronAi088EggApproachRangePx,
            MothronAi088EggApproachMaxSpeedPx);
    }

    /// <summary>One vanilla state 4.1 tick: smoothing 10 and max-speed clamp.</summary>
    public static Vector3 StepMothronAi088EggApproachVelocity(
        Vector3 velocityWorld, Vector3 targetDeltaWorld, float pxWorld)
    {
        if (pxWorld <= 0.000001f) return velocityWorld;
        float distPx = targetDeltaWorld.Length() / pxWorld;
        float speedPx = ResolveMothronAi088EggApproachSpeedPx(distPx);
        float speedWorld = speedPx * PxTickToSpeed;
        Vector3 desired = targetDeltaWorld.LengthSquared() > 0.0000001f
            ? targetDeltaWorld.Normalized() * speedWorld
            : Vector3.Zero;
        Vector3 next = (velocityWorld * 9f + desired) / 10f;
        if (next.Length() > speedWorld && next.LengthSquared() > 0.0000001f)
            next = next.Normalized() * speedWorld;
        return next;
    }

    public static int ResolveMothronAi088EggLayTicks(bool expertMode) =>
        expertMode ? MothronAi088EggLayTicksExpert : MothronAi088EggLayTicksClassic;

    /// <summary>One vanilla state 4.2 tick: vector to egg spot clamped to 4 px/tick,
    /// velocity = (velocity*(2-1)+vector)/2, then velocity clamped to 4 px/tick.</summary>
    public static Vector3 StepMothronAi088EggLayVelocity(
        Vector3 velocityWorld, Vector3 targetDeltaWorld, float pxWorld)
    {
        if (pxWorld <= 0.000001f) return velocityWorld;
        Vector3 deltaPx = targetDeltaWorld / pxWorld;
        if (deltaPx.Length() > MothronAi088EggLayMaxSpeedPx)
            deltaPx = deltaPx.Normalized() * MothronAi088EggLayMaxSpeedPx;
        Vector3 desired = deltaPx * PxTickToSpeed;
        Vector3 next = (velocityWorld + desired) * 0.5f;
        float maxWorld = MothronAi088EggLayMaxSpeedPx * PxTickToSpeed;
        if (next.Length() > maxWorld && next.LengthSquared() > 0.0000001f)
            next = next.Normalized() * maxWorld;
        return next;
    }
}
