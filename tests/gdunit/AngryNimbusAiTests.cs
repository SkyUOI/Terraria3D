using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-ANGRYNIMBUS-AI049-RAIN: pure vanilla AI_049 steering and Rain Nimbus
/// (Projectile 264) attack counter tests.
/// </summary>
[TestSuite]
public partial class AngryNimbusAiTests
{
    private static Enemy.AngryNimbusState Step(Enemy.AngryNimbusState state,
        Vector3 toNimbusTargetPx, bool overlapAndAbove = false, bool canHit = true) =>
        Enemy.StepAngryNimbusState(state, toNimbusTargetPx, overlapAndAbove, canHit);

    [TestCase]
    [RequireGodotRuntime]
    public void SteeringAccelerationOvershootStopDistanceAnd3D()
    {
        // Toward +X at 4 px/tick: 0.25 accel.
        var accel = Step(new Enemy.AngryNimbusState(), new Vector3(100f, 0f, 0f));
        AssertFloat(accel.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(accel.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);

        // Opposite direction gets the vanilla extra 2*accel step: -1 => -0.75 => -0.25.
        var reverse = Step(new Enemy.AngryNimbusState
        {
            VelocityPx = new Vector3(-1f, 0f, 0f),
        }, new Vector3(100f, 0f, 0f));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.25f, 0.0001f);

        // Overshooting positive velocity while target is negative: 5 => 4.75 => 4.25.
        var reversePos = Step(new Enemy.AngryNimbusState
        {
            VelocityPx = new Vector3(5f, 0f, 0f),
        }, new Vector3(-100f, 0f, 0f));
        AssertFloat(reversePos.VelocityPx.X).IsEqualApprox(4.25f, 0.0001f);

        // 3D axes independently accelerate toward target point (Y/Z used in 3D).
        var yz = Step(new Enemy.AngryNimbusState(), new Vector3(0f, 100f, 100f));
        AssertFloat(yz.VelocityPx.Y).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(yz.VelocityPx.Z).IsEqualApprox(0.25f, 0.0001f);

        // Diagonal desired (30, 40 px => len 50 => desired 2.4, 3.2).
        var diagonal = Step(new Enemy.AngryNimbusState(), new Vector3(30f, 40f, 0f));
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Y).IsEqualApprox(0.25f, 0.0001f);

        // Under 20 px keeps current velocity unchanged.
        var close = Step(new Enemy.AngryNimbusState
        {
            VelocityPx = new Vector3(1f, -1f, 0f),
        }, new Vector3(12f, 13f, 0f));
        AssertFloat(close.VelocityPx.X).IsEqual(1f);
        AssertFloat(close.VelocityPx.Y).IsEqual(-1f);

        // Exactly 20 px still steers (vanilla strict < 20 check).
        var edge = Step(new Enemy.AngryNimbusState(), new Vector3(20f, 0f, 0f));
        AssertFloat(edge.VelocityPx.X).IsEqualApprox(0.25f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RainAttackCounterRequiresOverlapAboveAndLineOfSight()
    {
        // In range/above: counter increments 0..8 without firing, then >8 fires and resets.
        var counter = new Enemy.AngryNimbusState { AttackCounter = 0f };
        for (int i = 0; i < 8; i++)
            counter = Step(counter, new Vector3(0f, 100f, 0f), overlapAndAbove: true);
        AssertFloat(counter.AttackCounter).IsEqual(8f);
        AssertBool(counter.FireProjectileThisTick).IsFalse();
        counter = Step(counter, new Vector3(0f, 100f, 0f), overlapAndAbove: true);
        AssertFloat(counter.AttackCounter).IsEqual(0f);
        AssertBool(counter.FireProjectileThisTick).IsTrue();

        // Not overlapping/above: counter does not advance and no shot fires.
        var blocked = Step(new Enemy.AngryNimbusState { AttackCounter = 8f },
            new Vector3(0f, 100f, 0f), overlapAndAbove: false);
        AssertFloat(blocked.AttackCounter).IsEqual(8f);
        AssertBool(blocked.FireProjectileThisTick).IsFalse();

        // No line of sight: counter does not advance even when overlap/above is true.
        var noLos = Step(new Enemy.AngryNimbusState { AttackCounter = 8f },
            new Vector3(0f, 100f, 0f), overlapAndAbove: true, canHit: false);
        AssertFloat(noLos.AttackCounter).IsEqual(8f);
        AssertBool(noLos.FireProjectileThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Projectile264RotationShimmerFlipAndVelocityRules()
    {
        // Desired velocity (0,5) Y-down: rotation = atan2(5,0)+pi/2 = pi.
        var state = new BossHazardProjectile.Projectile264State();
        state = BossHazardProjectile.StepProjectile264State(state, 0f, 5f, false);
        AssertBool(state.ShimmerFlippedThisTick).IsFalse();
        AssertFloat(state.VelocityYScreenPx).IsEqual(5f);
        AssertFloat(state.RotationRadians).IsEqualApprox(Mathf.Pi, 0.0001f);

        // Full Shimmer at the bottom reverses positive screen Y => rotation 0.
        state = BossHazardProjectile.StepProjectile264State(state, 0f, 5f, true);
        AssertBool(state.ShimmerFlippedThisTick).IsTrue();
        AssertFloat(state.VelocityYScreenPx).IsEqual(-5f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0f, 0.0001f);

        // Upward velocity never flips in Shimmer; diagonal rotation matches atan2.
        state = BossHazardProjectile.StepProjectile264State(state, 0f, -5f, true);
        AssertBool(state.ShimmerFlippedThisTick).IsFalse();
        AssertFloat(state.RotationRadians).IsEqualApprox(0f, 0.0001f);
        state = BossHazardProjectile.StepProjectile264State(state, 5f, 5f, false);
        AssertFloat(state.RotationRadians).IsEqualApprox(
            Mathf.Atan2(5f, 5f) + Mathf.Pi / 2f, 0.0001f);
    }
}
