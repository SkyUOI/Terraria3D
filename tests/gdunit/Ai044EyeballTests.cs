using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI044-EYEBALL-FLYING-FISH: pure AI_044 tests for NPC 587 Eyeball
/// Flying Fish against NPC.cs 25984-26193.
/// </summary>
[TestSuite]
public partial class Ai044EyeballTests
{
    private static Enemy.FlyingProwlerState Step(Enemy.FlyingProwlerState state,
        Vector3 toTarget, bool wet = false, bool playerWet = false, bool canHit = true,
        bool targetDead = false, bool daytime = false) =>
        Enemy.StepFlyingProwlerState(state, toTarget,
            Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.EyeballFlyingFish),
            wet, playerWet, canHit, targetDead, daytime);

    [TestCase]
    [RequireGodotRuntime]
    public void EyeballFlyingFishSpecAndSpawnFadeMatchVanilla()
    {
        var spec = Enemy.GetFlyingProwlerSpec(
            Enemy.FlyingProwlerArchetype.EyeballFlyingFish);
        AssertFloat(spec.AccelX).IsEqual(0.13f);
        AssertFloat(spec.AccelY).IsEqual(0.09f);
        AssertFloat(spec.MaxX).IsEqual(6.5f);
        AssertFloat(spec.MaxY).IsEqual(3.5f);
        AssertFloat(spec.HorizontalDeadzonePx).IsEqual(0f);
        AssertFloat(spec.MaxDistancePx).IsEqual(250f);
        AssertFloat(spec.SeparationWidthPx).IsEqual(0f);
        AssertBool(spec.RotatesWithVx).IsFalse();
        AssertBool(spec.IgnorePlayerWet).IsTrue();
        AssertBool(spec.SkipWetLift).IsTrue();
        AssertBool(spec.IsEyeball).IsTrue();

        // First tick at alpha=255 launches with upward 6 px/tick (Godot +Y),
        // fades alpha to 240, applies 0.13 horizontal accel and clamps Y to 3.5.
        var state = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Alpha = Enemy.EyeballFlyingFishSpawnAlpha,
        };
        state = Step(state, new Vector3(100f, 100f, 0f));
        AssertBool(state.LaunchBurst).IsTrue();
        AssertFloat(state.Alpha).IsEqual(240f);
        AssertFloat(state.Timer).IsEqual(90f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.13f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(3.5f, 0.0001f);

        // Fade continues -15/tick to 0; only the first tick launches.
        int steps = 1;
        while (state.Alpha > 0f && steps < 40)
        {
            state = Step(state, new Vector3(100f, 100f, 0f));
            AssertBool(state.LaunchBurst).IsFalse();
            steps++;
        }
        AssertInt(steps).IsEqual(17);
        AssertFloat(state.Alpha).IsEqual(0f);

        // Hidden/retreat state resets DirectionX toward velocity after fade.
        var idle = new Enemy.FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Alpha = 0f,
        };
        idle = Step(idle, new Vector3(100f, 0f, 0f), canHit: false);
        AssertFloat(idle.Alpha).IsEqual(0f);
        AssertBool(idle.LaunchBurst).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EyeballFlyingFishIgnoresPlayerWetAndSkipsWetLift()
    {
        // Eyeball 587 reset condition excludes player.wet: timer still counts
        // down 10 -> 9 and wet lift is skipped entirely.
        var eye = new Enemy.FlyingProwlerState
        {
            Timer = 10f,
            DirectionX = 1,
            DirectionY = 1,
            Alpha = 0f,
        };
        eye = Step(eye, new Vector3(100f, 0f, 0f), wet: true, playerWet: true,
            canHit: false);
        AssertFloat(eye.Timer).IsEqual(9f);
        AssertFloat(eye.VelocityPx.X).IsEqualApprox(0.13f, 0.0001f);
        AssertFloat(eye.VelocityPx.Y).IsEqualApprox(0.09f, 0.0001f);

        // Control: Flying Fish 224 resets timer on wet player and receives +0.5
        // wet lift after vertical steering.
        var fish = new Enemy.FlyingProwlerState
        {
            Timer = 10f,
            DirectionX = 1,
            DirectionY = 1,
        };
        fish = Enemy.StepFlyingProwlerState(fish, new Vector3(100f, 0f, 0f),
            Enemy.GetFlyingProwlerSpec(Enemy.FlyingProwlerArchetype.FlyingFish),
            wet: true, playerWet: true, canHit: false, targetDeadOrInvalid: false);
        AssertFloat(fish.Timer).IsEqual(90f);
        AssertFloat(fish.VelocityPx.X).IsEqualApprox(0.05f, 0.0001f);
        AssertFloat(fish.VelocityPx.Y).IsEqualApprox(0.51f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EyeballFlyingFishHiddenRetreatFarDistanceAndDaytimeMatchVanilla()
    {
        // Timer 1 with no reset decrements to 0 -> hidden: maxX*0.8=5.2,
        // accelX*0.7=0.091, vertical retreat target -DirectionY*1000. Far
        // distance 300 > 250 adds +125 in Godot Y-up but remains downward.
        var hidden = new Enemy.FlyingProwlerState
        {
            Timer = 1f,
            DirectionX = 1,
            DirectionY = 1,
            Alpha = 0f,
        };
        hidden = Step(hidden, new Vector3(300f, -10f, 0f), canHit: false);
        AssertFloat(hidden.Timer).IsEqual(0f);
        AssertFloat(hidden.VelocityPx.X).IsEqualApprox(0.091f, 0.0001f);
        AssertFloat(hidden.VelocityPx.Y).IsEqualApprox(-0.09f, 0.0001f);
        AssertInt(hidden.DirectionX).IsEqual(1);

        // Far distance shift: target 10 px below + 125 shift = +115 upward.
        var far = new Enemy.FlyingProwlerState
        {
            Timer = 10f,
            DirectionX = 1,
            DirectionY = 1,
            Alpha = 0f,
        };
        far = Step(far, new Vector3(300f, -10f, 0f));
        AssertFloat(far.VelocityPx.Y).IsEqualApprox(0.09f, 0.0001f);
        // Within 250 px target stays below -> steer down (-0.09).
        var near = new Enemy.FlyingProwlerState
        {
            Timer = 10f,
            DirectionX = 1,
            DirectionY = 1,
            Alpha = 0f,
        };
        near = Step(near, new Vector3(100f, -10f, 0f));
        AssertFloat(near.VelocityPx.Y).IsEqualApprox(-0.09f, 0.0001f);

        // Daytime: direction flips after TargetClosest each tick and horizontal
        // steering accelerates away from the player while vertical targets up.
        var day = new Enemy.FlyingProwlerState
        {
            Timer = 10f,
            DirectionX = 1,
            DirectionY = 1,
            Alpha = 0f,
        };
        day = Step(day, new Vector3(100f, 0f, 0f), canHit: false, daytime: true);
        AssertInt(day.DirectionX).IsEqual(-1);
        AssertFloat(day.Timer).IsEqual(9f);
        AssertFloat(day.VelocityPx.X).IsEqualApprox(-0.13f, 0.0001f);
        AssertFloat(day.VelocityPx.Y).IsEqualApprox(0.09f, 0.0001f);
        day = Step(day, new Vector3(100f, 0f, 0f), canHit: false, daytime: true);
        AssertInt(day.DirectionX).IsEqual(-1);
        AssertFloat(day.Timer).IsEqual(8f);
        AssertFloat(day.VelocityPx.X).IsEqualApprox(-0.26f, 0.0001f);
    }
}
