using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI016-FISH-SWIMMING: pure vanilla AI_016 fish chase caps, wet bounce
/// oscillation and dry flop/gravity tests.
/// </summary>
[TestSuite]
public partial class FishAi016Tests
{
    private static Enemy.FishAi016State Step(Enemy.FishAi016State state, Enemy.FishAi016Kind kind,
        Vector3 toTarget, bool wet = true, bool playerWet = true, bool canHit = true,
        bool collideH = false, bool collideV = false, Vector3 flop = default) =>
        Enemy.StepFishAi016State(state, kind, toTarget, targetValid: true, wet, playerWet,
            canHit, collideH, collideV, flop);

    [TestCase]
    [RequireGodotRuntime]
    public void ChaseCapsByKindAndUses3DHorizontalHeading()
    {
        var piranha = new Enemy.FishAi016State();
        for (int i = 0; i < 40; i++)
            piranha = Step(piranha, Enemy.FishAi016Kind.Default, new Vector3(100f, 100f, 0f));
        AssertFloat(piranha.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        AssertFloat(piranha.VelocityPx.Y).IsEqualApprox(2f, 0.001f);
        AssertFloat(piranha.VelocityPx.Z).IsEqualApprox(0f, 0.001f);

        var diagonal = new Enemy.FishAi016State();
        for (int i = 0; i < 40; i++)
            diagonal = Step(diagonal, Enemy.FishAi016Kind.Default, new Vector3(0f, 100f, 100f));
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(diagonal.VelocityPx.Y).IsEqualApprox(2f, 0.001f);
        AssertFloat(diagonal.VelocityPx.Z).IsEqualApprox(3f, 0.001f);

        var shark = new Enemy.FishAi016State();
        for (int i = 0; i < 40; i++)
            shark = Step(shark, Enemy.FishAi016Kind.SharkAngler, new Vector3(100f, 100f, 0f));
        AssertFloat(shark.VelocityPx.X).IsEqualApprox(5f, 0.001f);
        AssertFloat(shark.VelocityPx.Y).IsEqualApprox(3f, 0.001f);

        var arapaima = new Enemy.FishAi016State();
        float maxH = 0f;
        float maxV = 0f;
        for (int i = 0; i < 100; i++)
        {
            arapaima = Step(arapaima, Enemy.FishAi016Kind.Arapaima, new Vector3(100f, 100f, 0f));
            maxH = Mathf.Max(maxH, arapaima.VelocityPx.X);
            maxV = Mathf.Max(maxV, arapaima.VelocityPx.Y);
        }
        AssertFloat(maxH).IsGreater(6.5f);
        AssertFloat(maxH).IsLessEqual(8.001f);
        AssertFloat(maxV).IsGreater(4f);
        AssertFloat(maxV).IsLessEqual(5.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WetBounceAndNonChasingOscillation()
    {
        // Horizontal collision reverses velocity and flips direction; default
        // swim accel then adds 0.1 in the reversed direction, capped by 0.95 damp.
        var bounceH = Step(new Enemy.FishAi016State { VelocityPx = new Vector3(2f, 0f, 0f) },
            Enemy.FishAi016Kind.Default, new Vector3(100f, 0f, 0f),
            playerWet: false, collideH: true);
        AssertFloat(bounceH.VelocityPx.X).IsEqualApprox(-1.995f, 0.001f);
        AssertFloat(bounceH.VelocityPx.Y).IsEqualApprox(-0.01f, 0.001f);
        AssertFloat(bounceH.Ai0).IsEqual(1f);

        // Vertical bounce of downward velocity reverses upward and sets Ai0=1.
        var bounceV = Step(new Enemy.FishAi016State { VelocityPx = new Vector3(0f, -2f, 0f) },
            Enemy.FishAi016Kind.Default, new Vector3(100f, 0f, 0f),
            playerWet: false, collideV: true);
        AssertFloat(bounceV.VelocityPx.Y).IsEqualApprox(1.8905f, 0.002f);
        AssertFloat(bounceV.Ai0).IsEqual(1f);

        // Default vertical oscillation flips Ai0 from -1 to 1 at >0.3 px/tick upward.
        var osc = Step(new Enemy.FishAi016State { Ai0 = -1f, VelocityPx = new Vector3(0f, 0.3f, 0f) },
            Enemy.FishAi016Kind.Default, new Vector3(100f, 0f, 0f), playerWet: false);
        AssertFloat(osc.Ai0).IsEqual(1f);
        AssertFloat(osc.VelocityPx.Y).IsGreater(0.3f);

        // Arapaima non-chase swims +0.2 and oscillates -0.02 on Ai0=1.
        var arap = Step(new Enemy.FishAi016State(), Enemy.FishAi016Kind.Arapaima,
            new Vector3(100f, 0f, 0f), playerWet: false);
        AssertFloat(arap.VelocityPx.X).IsEqualApprox(0.2f, 0.001f);
        AssertFloat(arap.VelocityPx.Y).IsEqualApprox(-0.02f, 0.001f);
        AssertFloat(arap.Ai0).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DryFlopGravitySharkSlideAndFallClamp()
    {
        var flop = Step(new Enemy.FishAi016State(), Enemy.FishAi016Kind.Default,
            new Vector3(100f, 0f, 0f), wet: false, playerWet: false, canHit: false,
            flop: new Vector3(1.5f, 4f, 0f));
        AssertFloat(flop.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        AssertFloat(flop.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);
        AssertFloat(flop.Ai0).IsEqual(1f);

        // Airborne (Vy != 0) does not re-flop; gravity subtracts 0.3 again.
        var fall = Step(flop, Enemy.FishAi016Kind.Default,
            new Vector3(100f, 0f, 0f), wet: false, playerWet: false, canHit: false,
            flop: new Vector3(2f, 5f, 0f));
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(3.4f, 0.001f);

        // Shark on floor slides horizontally *0.94 then gravity.
        var shark = Step(new Enemy.FishAi016State { VelocityPx = new Vector3(1f, 0f, 0f) },
            Enemy.FishAi016Kind.SharkAngler, new Vector3(100f, 0f, 0f), wet: false);
        AssertFloat(shark.VelocityPx.X).IsEqualApprox(0.94f, 0.001f);
        AssertFloat(shark.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);
        var sharkStop = Step(new Enemy.FishAi016State { VelocityPx = new Vector3(0.1f, 0f, 0f) },
            Enemy.FishAi016Kind.SharkAngler, new Vector3(100f, 0f, 0f), wet: false);
        AssertFloat(sharkStop.VelocityPx.X).IsEqual(0f);

        // Terminal fall speed clamps to -10 px/tick.
        var clamped = Step(new Enemy.FishAi016State { VelocityPx = new Vector3(0f, -9.9f, 0f) },
            Enemy.FishAi016Kind.Default, Vector3.Zero, wet: false);
        AssertFloat(clamped.VelocityPx.Y).IsEqualApprox(-10f, 0.001f);
    }
}
