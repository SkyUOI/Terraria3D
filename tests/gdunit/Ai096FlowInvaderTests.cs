using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI096-FLOW-INVADER: pure vanilla AI_096 Flow Invader tests (250 px
/// above-player hover target, distance speed tiers, SimpleFlyMovement steering
/// with cross-zero double step, 70-tick projectile cycle and projectile initial
/// velocity distribution bounds).
/// </summary>
[TestSuite]
public partial class Ai096FlowInvaderTests
{
    private static LunarEnemy.Ai096State Step(LunarEnemy.Ai096State state,
        Vector3 player, Vector3 self = default, Vector3 projectileVelocity = default,
        bool targetAvailable = true) =>
        LunarEnemy.StepAi096State(state, new LunarEnemy.Ai096StepContext
        {
            TargetAvailable = targetAvailable,
            SelfCenterPx = self,
            PlayerCenterPx = player,
            ProjectileVelocityPx = projectileVelocity,
        });

    [TestCase]
    [RequireGodotRuntime]
    public void HoverOffsetSpeedTiersAndSimpleFlySteering()
    {
        // Player at origin: target point 250 px above -> desired speed 5 up.
        var state = new LunarEnemy.Ai096State();
        state = Step(state, Vector3.Zero);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.15f, 0.0002f);
        AssertFloat(state.VelocityPx.X).IsEqual(0f);
        AssertFloat(state.VelocityPx.Z).IsEqual(0f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Rotation).IsEqual(0f);

        // Target point under 20 px uses current velocity as desired (no steering).
        var near = new LunarEnemy.Ai096State
        {
            VelocityPx = new Vector3(1f, 2f, 0f),
        };
        near = Step(near, new Vector3(0f, -240f, 0f));
        AssertFloat(near.VelocityPx.X).IsEqual(1f);
        AssertFloat(near.VelocityPx.Y).IsEqual(2f);
        AssertFloat(near.Rotation).IsEqualApprox(0.1f, 0.0002f);

        // 20..40 px tier: desired = normalized * 5 * 0.35 = 1.75.
        var midNear = new LunarEnemy.Ai096State
        {
            VelocityPx = new Vector3(0f, 2f, 0f),
        };
        midNear = Step(midNear, new Vector3(0f, -220f, 0f));
        AssertFloat(midNear.VelocityPx.Y).IsEqualApprox(1.85f, 0.0003f);

        // 40..80 px tier: desired = normalized * 5 * 0.65 = 3.25.
        var midFar = new LunarEnemy.Ai096State
        {
            VelocityPx = new Vector3(0f, 2f, 0f),
        };
        midFar = Step(midFar, new Vector3(0f, -190f, 0f));
        AssertFloat(midFar.VelocityPx.Y).IsEqualApprox(2.15f, 0.0003f);

        // >= 80 px tier: desired = normalized * 5; 5.1 -> 4.95.
        var farOver = new LunarEnemy.Ai096State
        {
            VelocityPx = new Vector3(0f, 5.1f, 0f),
        };
        farOver = Step(farOver, new Vector3(0f, -150f, 0f));
        AssertFloat(farOver.VelocityPx.Y).IsEqualApprox(4.95f, 0.0003f);

        // SimpleFlyMovement crossing zero applies accel twice: -0.2 -> +0.10.
        var cross = new LunarEnemy.Ai096State
        {
            VelocityPx = new Vector3(0f, -0.2f, 0f),
        };
        cross = Step(cross, new Vector3(200f, 0f, 0f));
        AssertFloat(cross.VelocityPx.X).IsEqualApprox(0.15f, 0.0003f);
        AssertFloat(cross.VelocityPx.Y).IsEqualApprox(0.10f, 0.0003f);

        // 3D Z axis steered with the same 0.15 SimpleFlyMovement rule.
        var diagonal = new LunarEnemy.Ai096State();
        diagonal = Step(diagonal, new Vector3(200f, 0f, 200f));
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(0.15f, 0.0003f);
        AssertFloat(diagonal.VelocityPx.Y).IsEqualApprox(0.15f, 0.0003f);
        AssertFloat(diagonal.VelocityPx.Z).IsEqualApprox(0.15f, 0.0003f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FireCycleAt70AndProjectileVelocityDistribution()
    {
        var state = new LunarEnemy.Ai096State { Ai0 = 69f };
        Vector3 orbVel = new(3f, -2f, 1f);
        state = Step(state, Vector3.Zero, projectileVelocity: orbVel);
        AssertBool(state.SpawnProjectile).IsTrue();
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.ProjectileVelocityPx.X).IsEqual(3f);
        AssertFloat(state.ProjectileVelocityPx.Y).IsEqual(-2f);
        AssertFloat(state.ProjectileVelocityPx.Z).IsEqual(1f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.15f, 0.0002f);

        // 69 steps do not fire; 70th fires once and resets to 0.
        var cycle = new LunarEnemy.Ai096State();
        int shots = 0;
        for (int i = 0; i < 69; i++)
        {
            cycle = Step(cycle, Vector3.Zero, projectileVelocity: orbVel);
            if (cycle.SpawnProjectile) shots++;
        }
        AssertInt(shots).IsEqual(0);
        AssertFloat(cycle.Ai0).IsEqual(69f);
        cycle = Step(cycle, Vector3.Zero, projectileVelocity: orbVel);
        AssertBool(cycle.SpawnProjectile).IsTrue();
        AssertFloat(cycle.Ai0).IsEqual(0f);
        cycle = Step(cycle, Vector3.Zero, projectileVelocity: orbVel);
        AssertBool(cycle.SpawnProjectile).IsFalse();
        AssertFloat(cycle.Ai0).IsEqual(1f);

        // Generated orb initial velocity: horizontal 1.5..5, downward 0..3.
        for (int i = 0; i < 200; i++)
        {
            Vector3 v = LunarEnemy.GenerateAi096ProjectileVelocityPx();
            float horizontal = new Vector2(v.X, v.Z).Length();
            AssertFloat(horizontal).IsGreaterEqual(1.499f);
            AssertFloat(horizontal).IsLessEqual(5.001f);
            AssertFloat(v.Y).IsLessEqual(0.001f);
            AssertFloat(v.Y).IsGreaterEqual(-3.001f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClimbTowardHoverPointAndCadenceOverManyTicks()
    {
        var state = new LunarEnemy.Ai096State();
        int shots = 0;
        for (int i = 0; i < 100; i++)
        {
            state = Step(state, Vector3.Zero, self: new Vector3(0f, -500f, 0f));
            if (state.SpawnProjectile) shots++;
        }
        AssertInt(shots).IsEqual(1);
        AssertFloat(state.Ai0).IsEqual(30f);
        AssertFloat(Mathf.Abs(state.VelocityPx.Y - 5f)).IsLessEqual(0.151f);
        AssertFloat(state.VelocityPx.X).IsEqual(0f);
        AssertFloat(state.VelocityPx.Z).IsEqual(0f);
        AssertFloat(state.Rotation).IsEqual(0f);

        // Without target availability steering is skipped but cadence still runs.
        var noTarget = new LunarEnemy.Ai096State { Ai0 = 69f };
        noTarget = Step(noTarget, Vector3.Zero, targetAvailable: false);
        AssertBool(noTarget.SpawnProjectile).IsTrue();
        AssertFloat(noTarget.VelocityPx.Length()).IsEqual(0f);
    }
}
