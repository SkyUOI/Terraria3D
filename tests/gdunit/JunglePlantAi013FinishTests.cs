using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI013-JUNGLE-PLANT-FINISH: pure vanilla AI_013 anchor check,
/// Clinger/Giant Fungi Bulb localAI[0] firing timer, global firing distance,
/// jittered Clinger aim and Giant Fungi Bulb num228 aim compensation.
/// </summary>
[TestSuite]
public partial class JunglePlantAi013FinishTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AnchorStatusMatchesInWorldAndActiveTileCheck()
    {
        AssertInt((int)Enemy.EvaluateJunglePlantAnchor(true, true))
            .IsEqual((int)Enemy.JunglePlantAnchorStatus.Active);
        AssertInt((int)Enemy.EvaluateJunglePlantAnchor(true, false))
            .IsEqual((int)Enemy.JunglePlantAnchorStatus.Lost);
        AssertInt((int)Enemy.EvaluateJunglePlantAnchor(false, true))
            .IsEqual((int)Enemy.JunglePlantAnchorStatus.OutOfWorld);
        AssertInt((int)Enemy.EvaluateJunglePlantAnchor(false, false))
            .IsEqual((int)Enemy.JunglePlantAnchorStatus.OutOfWorld);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ShotCounterFiresAtIntervalAndUsesRetryOnBlockedGate()
    {
        float counter = 0f;
        for (int i = 0; i < 119; i++)
        {
            var step = Enemy.StepJunglePlantShot(counter,
                Enemy.ClingerShotIntervalTicks, true, Enemy.ClingerRetryTicks);
            AssertBool(step.FireTriggered).IsFalse();
            counter = step.Counter;
        }
        AssertFloat(counter).IsEqual(119f);
        var fired = Enemy.StepJunglePlantShot(counter,
            Enemy.ClingerShotIntervalTicks, true, Enemy.ClingerRetryTicks);
        AssertBool(fired.FireTriggered).IsTrue();
        AssertFloat(fired.Counter).IsEqual(0f);

        var blocked = Enemy.StepJunglePlantShot(119f,
            Enemy.ClingerShotIntervalTicks, false, Enemy.ClingerRetryTicks);
        AssertBool(blocked.FireTriggered).IsFalse();
        AssertFloat(blocked.Counter).IsEqual(Enemy.ClingerRetryTicks);

        var giantFired = Enemy.StepJunglePlantShot(149f,
            Enemy.GiantFungiBulbSporeIntervalTicks, true,
            Enemy.GiantFungiBulbRetryTicks);
        AssertBool(giantFired.FireTriggered).IsTrue();
        AssertFloat(giantFired.Counter).IsEqual(0f);

        var giantBlocked = Enemy.StepJunglePlantShot(149f,
            Enemy.GiantFungiBulbSporeIntervalTicks, false,
            Enemy.GiantFungiBulbRetryTicks);
        AssertBool(giantBlocked.FireTriggered).IsFalse();
        AssertFloat(giantBlocked.Counter).IsEqual(Enemy.GiantFungiBulbRetryTicks);

        // justHit resets before incrementing so the next eligible shot is tick 1.
        var hit = Enemy.StepJunglePlantShot(75f,
            Enemy.ClingerShotIntervalTicks, true, Enemy.ClingerRetryTicks,
            justHit: true);
        AssertBool(hit.FireTriggered).IsFalse();
        AssertFloat(hit.Counter).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FiringDistanceUsesVanilla910By550RectangleWith50Inflation()
    {
        AssertBool(Enemy.JunglePlantInFiringDistancePx(0f, 0f, 0f, 0f)).IsTrue();
        AssertBool(Enemy.JunglePlantInFiringDistancePx(909f, 549f, 0f, 0f)).IsTrue();
        AssertBool(Enemy.JunglePlantInFiringDistancePx(-910f, -550f, 0f, 0f)).IsTrue();
        AssertBool(Enemy.JunglePlantInFiringDistancePx(910f, 0f, 0f, 0f)).IsFalse();
        AssertBool(Enemy.JunglePlantInFiringDistancePx(0f, 550f, 0f, 0f)).IsFalse();
        AssertBool(Enemy.JunglePlantInFiringDistancePx(-911f, 0f, 0f, 0f)).IsFalse();
        AssertBool(Enemy.JunglePlantInFiringDistancePx(0f, -551f, 0f, 0f)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClingerAimAddsScreenJitterAndNormalizesSpeed()
    {
        // Screen Y is down; jitter Y +10 moves Godot-up aim Y down by 10.
        var aim = Enemy.ComputeJunglePlantJitteredAimPx(
            new Vector3(100f, 50f, 20f), new Vector2(10f, -5f));
        AssertFloat(aim.X).IsEqual(110f);
        AssertFloat(aim.Y).IsEqual(55f);
        AssertFloat(aim.Z).IsEqual(20f);

        var down = Enemy.ComputeJunglePlantJitteredAimPx(
            new Vector3(100f, 0f, 0f), new Vector2(0f, 10f));
        AssertFloat(down.Y).IsEqual(-10f);

        var velocity = Enemy.ComputeJunglePlantVelocityPx(aim, 10f);
        AssertFloat(velocity.Length()).IsEqualApprox(10f, 0.0001f);
        var zero = Enemy.ComputeJunglePlantVelocityPx(Vector3.Zero, 10f);
        AssertFloat(zero.Length()).IsEqualApprox(10f, 0.0001f);
        AssertFloat(zero.X).IsEqual(0f);
        AssertFloat(zero.Z).IsEqual(-10f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GiantFungiBulbAimUsesNum228CompensationAndAnchorYGate()
    {
        // Target above anchor top-left (screen delta <= 0): num228 = |100*0.1| = 10;
        // screen aimY 0 - 10 = -10 -> Godot up Y +10.
        var above = Enemy.ComputeGiantFungiBulbAimPx(
            new Vector3(100f, 0f, 20f), -50f, Vector2.Zero);
        AssertFloat(above.X).IsEqual(100f);
        AssertFloat(above.Y).IsEqualApprox(10f, 0.0001f);
        AssertFloat(above.Z).IsEqual(20f);

        // Target top-left below anchor: num228 = 0.
        var below = Enemy.ComputeGiantFungiBulbAimPx(
            new Vector3(100f, 0f, 0f), 1f, Vector2.Zero);
        AssertFloat(below.Y).IsEqualApprox(0f, 0.0001f);

        // Jitter X changes both aimX and num228; screen jitter Y +5 subtracts from screen Y.
        // aimX=20, comp=|20*0.1|=2, screen aimY=0+5-2=3 -> Godot Y=-3.
        var jittered = Enemy.ComputeGiantFungiBulbAimPx(
            new Vector3(0f, 0f, 0f), -50f, new Vector2(20f, 5f));
        AssertFloat(jittered.X).IsEqual(20f);
        AssertFloat(jittered.Y).IsEqualApprox(-3f, 0.0001f);

        // existing target below head Y (screen target down positive) still gets
        // Godot-up Y negative plus compensation.
        var down = Enemy.ComputeGiantFungiBulbAimPx(
            new Vector3(100f, -40f, 0f), -50f, Vector2.Zero);
        AssertFloat(down.Y).IsEqualApprox(-30f, 0.0001f);

        var velocity = Enemy.ComputeJunglePlantVelocityPx(above, 14f);
        AssertFloat(velocity.Length()).IsEqualApprox(14f, 0.0001f);
    }
}
