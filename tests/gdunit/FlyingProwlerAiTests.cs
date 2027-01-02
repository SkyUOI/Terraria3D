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
        AssertBool(fish.RotatesWithVerticalVelocity).IsTrue();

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
    public void AntlionRotationUsesPreSeparationPreAccelerationVelocity()
    {
        var antlion = Enemy.GetFlyingProwlerSpec(
            Enemy.FlyingProwlerArchetype.FlyingAntlion);
        var state = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Timer = 10f,
            VelocityPx = new Vector3(2f, 0f, 0f),
        };
        // Incoming velocity 2 -> rotation 0.2, then separation +0.05 X, then
        // acceleration +0.06 -> final velocity 2.11 and rotation stays 0.2.
        state = Enemy.StepFlyingProwlerState(state, new Vector3(100f, 0f, 0f),
            antlion, wet: false, playerWet: false, canHit: true,
            targetDeadOrInvalid: false, daytime: false,
            separationPx: new Vector3(0.05f, 0.05f, 0f));
        AssertFloat(state.RotationRadians).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(2.11f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.07f, 0.0001f);

        // Next tick rotation uses the updated 2.11 incoming X (0.211) before
        // acceleration again; Flying Fish (not RotatesWithVx) uses the
        // FindFrame vertical-velocity pitch instead.
        state = Enemy.StepFlyingProwlerState(state, new Vector3(100f, 0f, 0f),
            antlion, wet: false, playerWet: false, canHit: true,
            targetDeadOrInvalid: false, daytime: false);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.211f, 0.0001f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(2.17f, 0.0001f);

        var fish = Enemy.GetFlyingProwlerSpec(
            Enemy.FlyingProwlerArchetype.FlyingFish);
        var fishState = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Timer = 10f,
            VelocityPx = new Vector3(2f, 0f, 0f),
        };
        fishState = Enemy.StepFlyingProwlerState(fishState, new Vector3(100f, 0f, 0f),
            fish, wet: false, playerWet: false, canHit: true,
            targetDeadOrInvalid: false);
        // targetDeltaY == 0 adds +0.01 vy -> fish pitch = -0.01 * 0.2 = -0.002.
        AssertFloat(fishState.RotationRadians).IsEqualApprox(-0.002f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FishPitchRotationFollowsFinalizedVerticalVelocityAndSign()
    {
        var fish = Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.FlyingFish);
        // Moving right (+vx) and up in Godot (+vy) = Terraria vy -1:
        // vanilla rotation = vy_terraria * 0.2 = -0.2. vx 2 -> 2.05, vy 1
        // stays clamped to max 1 after targetDeltaY == 0 acceleration.
        var right = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Timer = 10f,
            VelocityPx = new Vector3(2f, 1f, 0f),
        };
        right = Enemy.StepFlyingProwlerState(right, new Vector3(100f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(right.VelocityPx.Y).IsEqualApprox(1f, 0.0001f);
        AssertFloat(right.RotationRadians).IsEqualApprox(-0.2f, 0.0001f);

        // Moving left (-vx): vanilla rotation = -vy_terraria * 0.2 = +0.2.
        var left = new Enemy.FlyingProwlerState
        {
            DirectionX = -1,
            DirectionY = 1,
            Timer = 10f,
            VelocityPx = new Vector3(-2f, 1f, 0f),
        };
        left = Enemy.StepFlyingProwlerState(left, new Vector3(-100f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(left.VelocityPx.X).IsEqualApprox(-2.05f, 0.0001f);
        AssertFloat(left.RotationRadians).IsEqualApprox(0.2f, 0.0001f);

        // vx == 0 retains the previous rotation even while vy changes.
        var still = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Timer = 10f,
            RotationRadians = 0.15f,
            VelocityPx = new Vector3(0f, 0.5f, 0f),
        };
        still = Enemy.StepFlyingProwlerState(still, new Vector3(10f, 0f, 0f), fish,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(still.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(still.RotationRadians).IsEqualApprox(0.15f, 0.0001f);

        // Eyeball Flying Fish 587 shares the 224/587 FindFrame pitch rule;
        // accelY 0.09 gives final vy 1 + 0.09 = 1.09 -> rotation -0.218.
        var eyeball = Enemy.GetFlyingProwlerSpec(
            Enemy.FlyingProwlerArchetype.EyeballFlyingFish);
        AssertBool(eyeball.RotatesWithVerticalVelocity).IsTrue();
        var eb = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Timer = 10f,
            VelocityPx = new Vector3(2f, 1f, 0f),
        };
        eb = Enemy.StepFlyingProwlerState(eb, new Vector3(100f, 0f, 0f), eyeball,
            wet: false, playerWet: false, canHit: true, targetDeadOrInvalid: false);
        AssertFloat(eb.RotationRadians).IsEqualApprox(-0.218f, 0.0001f);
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
