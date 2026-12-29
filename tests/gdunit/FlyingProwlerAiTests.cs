using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-FLYING-FISH-ANTLION-AI044: pure vanilla AI_044 flight rules for Flying
/// Fish (224), Flying Antlion (581) and Giant Flying Antlion (509).
/// </summary>
[TestSuite]
public partial class FlyingProwlerAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SpecsAndHoverAccelerationDeadzone()
    {
        var fish = Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.FlyingFish);
        AssertFloat(fish.AccelX).IsEqual(0.05f);
        AssertFloat(fish.AccelY).IsEqual(0.01f);
        AssertFloat(fish.MaxX).IsEqual(3f);
        AssertFloat(fish.MaxY).IsEqual(1f);
        AssertFloat(fish.HorizontalDeadzonePx).IsEqual(30f);
        AssertFloat(fish.MaxDistancePx).IsEqual(100f);
        AssertFloat(fish.SeparationWidthPx).IsEqual(0f);
        AssertBool(fish.RotatesWithVx).IsFalse();

        var antlion = Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.FlyingAntlion);
        AssertFloat(antlion.AccelX).IsEqual(0.06f);
        AssertFloat(antlion.AccelY).IsEqual(0.02f);
        AssertFloat(antlion.MaxX).IsEqual(4f);
        AssertFloat(antlion.MaxY).IsEqual(2f);
        AssertFloat(antlion.HorizontalDeadzonePx).IsEqual(40f);
        AssertFloat(antlion.MaxDistancePx).IsEqual(150f);
        AssertFloat(antlion.SeparationWidthPx).IsEqual(30f);
        AssertBool(antlion.RotatesWithVx).IsTrue();

        var giant = Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.GiantFlyingAntlion);
        AssertFloat(giant.AccelX).IsEqual(0.08f);
        AssertFloat(giant.AccelY).IsEqual(0.03f);
        AssertFloat(giant.MaxX).IsEqual(4.5f);
        AssertFloat(giant.MaxY).IsEqual(2f);
        AssertFloat(giant.SeparationWidthPx).IsEqual(40f);

        var state = new Enemy.FlyingProwlerState { DirectionX = 1, DirectionY = 1 };
        state = Enemy.StepFlyingProwlerState(state, new Vector3(100f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(state.Timer).IsEqual(90f);
        AssertInt(state.DirectionX).IsEqual(1);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.05f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.01f, 0.0001f);

        // Inside 30 px deadzone: no horizontal acceleration; vertical hovers up slightly.
        var close = new Enemy.FlyingProwlerState { DirectionX = 1, DirectionY = 1 };
        close = Enemy.StepFlyingProwlerState(close, new Vector3(20f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(close.VelocityPx.X).IsEqual(0f);
        AssertFloat(close.VelocityPx.Y).IsEqualApprox(0.01f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HiddenRetreatFarDistanceShiftAndWetLift()
    {
        var fish = Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.FlyingFish);
        // Timer 1 with no sight/wet decrements to 0 -> hidden retreat: maxX 2.4, accelX 0.035,
        // direction follows velocity, vertical target center+directionY*1000 (down here).
        var hidden = new Enemy.FlyingProwlerState { Timer = 1f, DirectionX = 1, DirectionY = 1 };
        hidden = Enemy.StepFlyingProwlerState(hidden, new Vector3(100f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: false, targetDeadOrInvalid: false);
        AssertFloat(hidden.Timer).IsEqual(0f);
        AssertFloat(hidden.VelocityPx.X).IsEqualApprox(0.035f, 0.0001f);
        AssertFloat(hidden.VelocityPx.Y).IsEqualApprox(-0.01f, 0.0001f);
        hidden = Enemy.StepFlyingProwlerState(hidden, new Vector3(100f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: false, targetDeadOrInvalid: false);
        AssertFloat(hidden.Timer).IsEqual(0f);
        AssertFloat(hidden.VelocityPx.X).IsGreater(0.035f);
        AssertFloat(hidden.VelocityPx.Y).IsEqualApprox(-0.02f, 0.0001f);

        // Beyond maxDistance (150 > 100) shifts vertical target up by +50: a player 10 px
        // below now sits above the shifted target, so vertical velocity moves up (+0.01).
        var far = new Enemy.FlyingProwlerState { DirectionX = 1, DirectionY = 1 };
        far = Enemy.StepFlyingProwlerState(far, new Vector3(150f, -10f, 0f), fish,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(far.VelocityPx.Y).IsEqualApprox(0.01f, 0.0001f);

        // Wet: downward velocity (-1) -> damp 0.95 then +0.5 lift = -0.431 (after steering).
        var wet = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(0f, -1f, 0f),
        };
        wet = Enemy.StepFlyingProwlerState(wet, new Vector3(100f, 0f, 0f), fish,
            wet: true, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-0.431f, 0.001f);
    }
}
