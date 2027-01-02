using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-SHARKRON-AI071-CHARGE: pure vanilla AI_071 Sharkron/Sharkron2 state
/// tests (90-tick rise, 373 wobble/alpha, launch velocity/sound trigger,
/// flight alpha fade, solid crash, 60-tick gravity clamp).
/// </summary>
[TestSuite]
public partial class SharkronAiTests
{
    private static Enemy.SharkronState Step(Enemy.SharkronState state, bool variant2,
        Vector3 toTargetPx = default, bool targetValid = true, bool solid = false) =>
        Enemy.StepSharkronState(state, variant2, toTargetPx, targetValid, solid);

    [TestCase]
    [RequireGodotRuntime]
    public void RisePhase372StaysHiddenThenLaunchesAt16PxPerTick()
    {
        var state = new Enemy.SharkronState
        {
            Alpha = 255f,
            Direction = 1f,
            SpriteDirection = 1f,
            Ai3 = 0f,
        };
        for (int i = 0; i < 89; i++)
        {
            state = Step(state, variant2: false, toTargetPx: new Vector3(0f, 0f, -100f));
            AssertFloat(state.Ai1).IsEqualApprox(i + 1, 0.0001f);
            AssertFloat(state.Alpha).IsEqualApprox(255f, 0.0001f);
            AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
            AssertBool(state.LaunchedThisTick).IsFalse();
            AssertBool(state.CrashedThisTick).IsFalse();
        }
        AssertFloat(state.Ai0).IsEqualApprox(0f, 0.0001f);

        state = Step(state, variant2: false, toTargetPx: new Vector3(0f, 0f, -100f));
        AssertFloat(state.Ai0).IsEqualApprox(1f, 0.0001f);
        AssertFloat(state.Ai1).IsEqualApprox(1f, 0.0001f);
        AssertBool(state.LaunchedThisTick).IsTrue();
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(-16f, 0.0001f);
        AssertFloat(state.SpriteDirection).IsEqualApprox(1f, 0.0001f);

        // Solid at the launch tick keeps ai[1]=0 (vanilla SolidCollision branch).
        var blocked = new Enemy.SharkronState { Ai1 = 89f, Alpha = 255f, Direction = 1f };
        blocked = Step(blocked, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f),
            solid: true);
        AssertFloat(blocked.Ai0).IsEqualApprox(1f, 0.0001f);
        AssertFloat(blocked.Ai1).IsEqualApprox(0f, 0.0001f);
        AssertFloat(blocked.VelocityPx.X).IsEqualApprox(16f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RisePhase373WobblesOnAi2FadesMinus6AndLaunchesToward3DTarget()
    {
        var state = new Enemy.SharkronState
        {
            Alpha = 255f,
            Ai2 = 150f,
            Ai3 = -1.5f,
            Direction = 1f,
            SpriteDirection = 1f,
        };
        state = Step(state, variant2: true, toTargetPx: new Vector3(100f, -50f, 100f));
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(1.5f, 0.0001f);
        float expectedDelta = ((Mathf.Cos(0f) - 0.5f) - (Mathf.Cos(Enemy.SharkronWobblePhaseStep) - 0.5f)) * 150f;
        AssertFloat(state.PositionDeltaPx.X).IsEqualApprox(expectedDelta, 0.001f);
        AssertFloat(state.PositionDeltaPx.X).IsGreater(0.8f);
        AssertFloat(state.SpriteDirection).IsEqualApprox(-1f, 0.0001f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.15f, 0.001f);
        AssertFloat(state.Alpha).IsEqualApprox(249f, 0.0001f);

        // 43 ticks of -6 fade alpha to 0 (255 - 258 -> clamp 0).
        for (int i = 1; i < 43; i++)
            state = Step(state, variant2: true, toTargetPx: new Vector3(100f, -50f, 100f));
        AssertFloat(state.Alpha).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.Ai1).IsEqualApprox(43f, 0.0001f);

        for (int i = 43; i < 90; i++)
            state = Step(state, variant2: true, toTargetPx: new Vector3(300f, 0f, -400f));
        AssertFloat(state.Ai0).IsEqualApprox(1f, 0.0001f);
        AssertBool(state.LaunchedThisTick).IsTrue();
        // 3D normalized target direction (300,0,-400) length 500 -> (0.6,0,-0.8)*16.
        AssertFloat(state.VelocityPx.X).IsEqualApprox(9.6f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(-12.8f, 0.001f);
        AssertFloat(state.Alpha).IsEqualApprox(0f, 0.001f);

        // Missing target forces direction=1 (vanilla TargetClosest(faceTarget:false); direction=1).
        var noTarget = new Enemy.SharkronState { Direction = -1f, SpriteDirection = -1f };
        noTarget = Step(noTarget, variant2: false, targetValid: false);
        AssertFloat(noTarget.Direction).IsEqualApprox(1f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RiseAndLaunchInvulnerabilityClearsOnceFlightStarts()
    {
        // Rise sets dontTakeDamage=true (NPC.cs 29484), including the launch tick.
        var rise = new Enemy.SharkronState { Alpha = 255f, Direction = 1f };
        rise = Step(rise, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f));
        AssertBool(rise.Invulnerable).IsTrue();

        var launching = new Enemy.SharkronState
        {
            Ai0 = 0f,
            Ai1 = 89f,
            Alpha = 255f,
            Direction = 1f,
        };
        launching = Step(launching, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f));
        AssertBool(launching.LaunchedThisTick).IsTrue();
        AssertBool(launching.Invulnerable).IsTrue();

        // First flight tick with ai[1] >= 1 clears dontTakeDamage (NPC.cs 29548).
        launching = Step(launching, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f));
        AssertBool(launching.Invulnerable).IsFalse();

        // Blocked launch keeps ai[1]=0 and remains invulnerable until free.
        var blocked = new Enemy.SharkronState
        {
            Ai0 = 0f,
            Ai1 = 89f,
            Alpha = 255f,
            Direction = 1f,
        };
        blocked = Step(blocked, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f),
            solid: true);
        AssertBool(blocked.Invulnerable).IsTrue();
        blocked = Step(blocked, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f),
            solid: true);
        AssertBool(blocked.Invulnerable).IsTrue();
        blocked = Step(blocked, variant2: false, toTargetPx: new Vector3(100f, 0f, 0f),
            solid: false);
        AssertBool(blocked.Invulnerable).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FlightFadesMinus60CrashesIntoSolidAndAppliesGravityAfter60()
    {
        var flying = new Enemy.SharkronState
        {
            Ai0 = 1f,
            Ai1 = 1f,
            Alpha = 255f,
            Direction = 1f,
            VelocityPx = new Vector3(0f, 0f, -16f),
        };
        flying = Step(flying, variant2: false);
        AssertFloat(flying.Alpha).IsEqualApprox(195f, 0.0001f);
        AssertFloat(flying.Ai1).IsEqualApprox(2f, 0.0001f);
        AssertBool(flying.CrashedThisTick).IsFalse();
        for (int i = 0; i < 4; i++)
            flying = Step(flying, variant2: false);
        AssertFloat(flying.Alpha).IsEqualApprox(0f, 0.0001f);
        AssertFloat(flying.Ai1).IsEqualApprox(6f, 0.0001f);

        // Inside solid with ai1=0: alpha clamps to 150, then flight alpha -60 -> 90 and crash.
        var inside = new Enemy.SharkronState
        {
            Ai0 = 1f,
            Ai1 = 0f,
            Alpha = 255f,
            Direction = 1f,
            VelocityPx = new Vector3(16f, 0f, 0f),
        };
        inside = Step(inside, variant2: false, solid: true);
        AssertFloat(inside.Alpha).IsEqualApprox(240f, 0.0001f);
        AssertFloat(inside.Ai1).IsEqualApprox(0f, 0.0001f);
        AssertBool(inside.CrashedThisTick).IsFalse();
        inside = Step(inside, variant2: false, solid: false);
        AssertFloat(inside.Ai1).IsEqualApprox(2f, 0.0001f);
        AssertFloat(inside.Alpha).IsEqualApprox(180f, 0.0001f);
        AssertBool(inside.CrashedThisTick).IsFalse();

        var crash = new Enemy.SharkronState
        {
            Ai0 = 1f,
            Ai1 = 1f,
            Alpha = 50f,
            Direction = 1f,
            VelocityPx = new Vector3(0f, 0f, -16f),
        };
        crash = Step(crash, variant2: false, solid: true);
        AssertBool(crash.CrashedThisTick).IsTrue();
        AssertFloat(crash.Alpha).IsEqualApprox(90f, 0.0001f);
        AssertFloat(crash.Ai1).IsEqualApprox(2f, 0.0001f);

        // Gravity begins once ai1 reaches 60: 4 px/tick up decreases 0.3/tick, capped at -10.
        var gravity = new Enemy.SharkronState
        {
            Ai0 = 1f,
            Ai1 = 58f,
            Alpha = 0f,
            Direction = 1f,
            VelocityPx = new Vector3(0f, 4f, 0f),
        };
        gravity = Step(gravity, variant2: false);
        AssertFloat(gravity.Ai1).IsEqualApprox(59f, 0.0001f);
        AssertFloat(gravity.VelocityPx.Y).IsEqualApprox(4f, 0.0001f);
        gravity = Step(gravity, variant2: false);
        AssertFloat(gravity.Ai1).IsEqualApprox(60f, 0.0001f);
        AssertFloat(gravity.VelocityPx.Y).IsEqualApprox(3.7f, 0.0001f);
        for (int i = 0; i < 120; i++)
            gravity = Step(gravity, variant2: false);
        AssertFloat(gravity.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Direction -1 adds PI to the launch/flight rotation.
        var rotated = new Enemy.SharkronState
        {
            Ai0 = 1f,
            Ai1 = 1f,
            Alpha = 0f,
            Direction = -1f,
            VelocityPx = new Vector3(16f, 0f, 0f),
        };
        rotated = Step(rotated, variant2: false);
        AssertFloat(rotated.RotationRadians).IsEqualApprox(Mathf.Pi, 0.0001f);
    }
}
