using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI089-AI090-MOTHRON-EGG-BABY: pure vanilla 1.4.6.2 Mothron Egg
/// AI_089 (NPC 478) and Baby Mothron AI_090 (NPC 479) state tests.
/// </summary>
[TestSuite]
public partial class MothronAi089090Tests
{
    private static MothronEnemy.MothronEggAi089Context EggCtx(
        bool grounded = true, int threshold = 900,
        float justHit = 0f, int roll = 9999, int rollY = 30, int rollX = 0) =>
        new()
        {
            Grounded = grounded,
            HatchTicksThreshold = threshold,
            JustHitReductionTicks = justHit,
            JitterRollP10To119 = roll,
            JitterRandomY20To40 = rollY,
            JitterRandomXNeg20To20 = rollX,
        };

    private static MothronEnemy.MothronSpawnAi090Context SpawnCtx(
        Vector3 targetDeltaPx, bool eclipse = true, bool solid = false,
        Vector3 siblingPush = default) => new()
        {
            TargetDeltaPx = targetDeltaPx,
            SiblingPushPx = siblingPush,
            EclipseActive = eclipse,
            BodySolid = solid,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void MothronEggAi089FrictionRotationHitAndHatchMatchVanilla()
    {
        var grounded = new MothronEnemy.MothronEggAi089State
        {
            Ai0 = 0f,
            VelocityXPx = 2f,
            VelocityYScreenPx = 3f,
        };
        grounded = MothronEnemy.StepMothronEggAi089State(grounded, EggCtx());
        AssertFloat(grounded.VelocityXPx).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(grounded.VelocityYScreenPx).IsEqualApprox(3f, 0.0001f);
        AssertFloat(grounded.Rotation).IsEqualApprox(1.8f * 0.02f, 0.0001f);
        AssertFloat(grounded.Ai0).IsEqual(1f);
        AssertBool(grounded.Finished).IsFalse();

        var air = new MothronEnemy.MothronEggAi089State
        {
            Ai0 = 0f,
            VelocityXPx = 2f,
            VelocityYScreenPx = 3f,
        };
        air = MothronEnemy.StepMothronEggAi089State(air, EggCtx(grounded: false));
        AssertFloat(air.VelocityXPx).IsEqualApprox(1.98f, 0.0001f);
        AssertFloat(air.Rotation).IsEqualApprox(1.98f * 0.04f, 0.0001f);

        // justHit reduction is applied before ai[0]++.
        var hit = new MothronEnemy.MothronEggAi089State { Ai0 = 500f };
        hit = MothronEnemy.StepMothronEggAi089State(hit,
            EggCtx(threshold: 900, justHit: 35f));
        AssertFloat(hit.Ai0).IsEqual(466f);
        AssertBool(hit.Finished).IsFalse();

        var hatch = new MothronEnemy.MothronEggAi089State { Ai0 = 899f };
        hatch = MothronEnemy.StepMothronEggAi089State(hatch, EggCtx());
        AssertFloat(hatch.Ai0).IsEqual(900f);
        AssertBool(hatch.Finished).IsTrue();

        var expertHatch = new MothronEnemy.MothronEggAi089State { Ai0 = 599f };
        expertHatch = MothronEnemy.StepMothronEggAi089State(expertHatch,
            EggCtx(threshold: 600));
        AssertBool(expertHatch.Finished).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MothronEggAi089FinalQuarterJitterMatchesVanilla()
    {
        // At ai[0]=900, num1331=1: roll 99 < 100 triggers; roll 100 fails.
        var state = new MothronEnemy.MothronEggAi089State
        {
            Ai0 = 899f,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
        };
        var jitter = MothronEnemy.StepMothronEggAi089State(state,
            EggCtx(grounded: true, roll: 99, rollY: 30, rollX: 10));
        AssertBool(jitter.JitteredThisTick).IsTrue();
        AssertBool(jitter.Finished).IsTrue();
        // X += 10*0.025=0.25; Yscreen -= 30*0.025=-0.75; then * (1+1*2)=3.
        AssertFloat(jitter.VelocityXPx).IsEqualApprox(0.75f, 0.0001f);
        AssertFloat(jitter.VelocityYScreenPx).IsEqualApprox(-2.25f, 0.0001f);

        var noJitter = MothronEnemy.StepMothronEggAi089State(state,
            EggCtx(grounded: true, roll: 100, rollY: 30, rollX: 10));
        AssertBool(noJitter.JitteredThisTick).IsFalse();
        AssertFloat(noJitter.VelocityXPx).IsEqual(0f);
        AssertFloat(noJitter.VelocityYScreenPx).IsEqual(0f);

        // num1331=0.5 at ai[0]=787.5 -> threshold 50: roll 49 succeeds, 50 fails.
        var mid = new MothronEnemy.MothronEggAi089State { Ai0 = 786.5f };
        var midHit = MothronEnemy.StepMothronEggAi089State(mid,
            EggCtx(grounded: true, roll: 49, rollY: 20, rollX: 0));
        AssertBool(midHit.JitteredThisTick).IsTrue();
        AssertFloat(midHit.VelocityYScreenPx).IsEqualApprox(
            -20f * 0.025f * 2f, 0.0001f); // scale = 1 + 0.5*2 = 2
        var midMiss = MothronEnemy.StepMothronEggAi089State(mid,
            EggCtx(grounded: true, roll: 50, rollY: 20, rollX: 0));
        AssertBool(midMiss.JitteredThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BabyMothronAi090EscapeAndState0MatchVanilla()
    {
        var escape = new MothronEnemy.MothronSpawnAi090State { Ai0 = 0 };
        escape = MothronEnemy.StepMothronSpawnAi090State(escape,
            SpawnCtx(Vector3.Zero, eclipse: false));
        AssertBool(escape.Escaping).IsTrue();
        AssertBool(escape.NoTileCollide).IsTrue();
        AssertFloat(escape.VelocityPx.Y).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(escape.EscapingTicks).IsEqual(1f);

        var cap = new MothronEnemy.MothronSpawnAi090State
        {
            Ai0 = 0,
            VelocityPx = new Vector3(0f, 8f, 0f),
        };
        cap = MothronEnemy.StepMothronSpawnAi090State(cap,
            SpawnCtx(Vector3.Zero, eclipse: false));
        AssertFloat(cap.VelocityPx.Y).IsEqualApprox(8f, 0.0001f);

        // Target >800 px switches to state 1 and resets ai[1..3].
        var far = new MothronEnemy.MothronSpawnAi090State
        {
            Ai0 = 0,
            Ai1 = 12f,
            Ai2 = 3f,
            Ai3 = 4f,
        };
        far = MothronEnemy.StepMothronSpawnAi090State(far,
            SpawnCtx(new Vector3(801f, 0f, 0f)));
        AssertInt(far.Ai0).IsEqual(1);
        AssertFloat(far.Ai1).IsEqual(0f);
        AssertFloat(far.Ai2).IsEqual(0f);
        AssertFloat(far.Ai3).IsEqual(0f);

        // >200 px steering: speed = 5.5 + 300/100 + 0 = 8.5; velocity 0 -> 8.5/40.
        var steer = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 0 },
            SpawnCtx(new Vector3(300f, 0f, 0f)));
        AssertFloat(steer.VelocityPx.X).IsEqualApprox(8.5f / 40f, 0.0001f);
        AssertFloat(steer.Ai1).IsEqual(1f);

        // <=200 px: speed >2 damp 0.95, <1 accel 1.05, and ai[1]>=90 -> state 2.
        var damp = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State
            {
                Ai0 = 0,
                VelocityPx = new Vector3(3f, 0f, 0f),
            },
            SpawnCtx(new Vector3(100f, 0f, 0f)));
        AssertFloat(damp.VelocityPx.X).IsEqualApprox(2.85f, 0.0001f);

        var accel = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State
            {
                Ai0 = 0,
                VelocityPx = new Vector3(0.5f, 0f, 0f),
            },
            SpawnCtx(new Vector3(100f, 0f, 0f)));
        AssertFloat(accel.VelocityPx.X).IsEqualApprox(0.525f, 0.0001f);

        var cycle = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 0, Ai1 = 89f },
            SpawnCtx(new Vector3(100f, 0f, 0f)));
        AssertInt(cycle.Ai0).IsEqual(2);
        AssertFloat(cycle.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BabyMothronAi090States1_2_21AndSiblingPushMatchVanilla()
    {
        // State 1: ai[2] += 1/60, speed 5.5 + ai2 + dist/150, smoothing 35.
        var chase = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 1 },
            SpawnCtx(new Vector3(400f, 0f, 0f)));
        float expectedSpeed = 5.5f + 1f / 60f + 400f / 150f;
        AssertFloat(chase.VelocityPx.X).IsEqualApprox(expectedSpeed / 35f, 0.0001f);
        AssertFloat(chase.Ai2).IsEqualApprox(1f / 60f, 0.0001f);
        AssertInt(chase.Ai0).IsEqual(1);
        AssertBool(chase.NoTileCollide).IsTrue();

        // State 1 with dist < 300 and clear body resets ai0=0 then still applies
        // the state-1 steering step with ai2=1/60 (vanilla sequential flow).
        var returnToHover = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State
            {
                Ai0 = 1,
                Ai1 = 3f,
                VelocityPx = new Vector3(1f, 0f, 0f),
            },
            SpawnCtx(new Vector3(100f, 0f, 0f), solid: false));
        float expectedReturnSpeed = 5.5f + 1f / 60f + 100f / 150f;
        AssertInt(returnToHover.Ai0).IsEqual(0);
        AssertFloat(returnToHover.Ai1).IsEqual(0f);
        AssertFloat(returnToHover.Ai2).IsEqualApprox(1f / 60f, 0.0001f);
        AssertFloat(returnToHover.VelocityPx.X).IsEqualApprox(
            (34f + expectedReturnSpeed) / 35f, 0.0001f);

        var staySolid = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 1 },
            SpawnCtx(new Vector3(100f, 0f, 0f), solid: true));
        AssertInt(staySolid.Ai0).IsEqual(1);

        // State 2: aim adds 8 px Godot-up above target, speed 9, smoothing 8.
        Vector3 target = new(0f, 0f, 300f);
        var windup = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 2 },
            SpawnCtx(target));
        Vector3 aim = target + new Vector3(0f, 8f, 0f);
        float aimLen = aim.Length();
        AssertFloat(windup.VelocityPx.X).IsEqual(0f);
        AssertFloat(windup.VelocityPx.Y).IsEqualApprox(
            8f / aimLen * 9f / 8f, 0.0001f);
        AssertFloat(windup.VelocityPx.Z).IsEqualApprox(
            300f / aimLen * 9f / 8f, 0.0001f);
        AssertFloat(windup.Ai1).IsEqual(1f);

        var dash = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 2, Ai1 = 10f },
            SpawnCtx(target));
        AssertInt(dash.Ai0).IsEqual(21);
        AssertBool(dash.SpawnDashedThisTick).IsTrue();
        AssertFloat(dash.Ai1).IsEqual(0f);
        AssertFloat(dash.VelocityPx.Length()).IsEqualApprox(9f, 0.0001f);

        // State 21: *1.01/tick; >45 clear -> state0; solid continues until >90 -> state1.
        var dashEnd = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State
            {
                Ai0 = 21,
                Ai1 = 45f,
                VelocityPx = new Vector3(10f, 0f, 0f),
            },
            SpawnCtx(Vector3.Zero, solid: false));
        AssertFloat(dashEnd.VelocityPx.X).IsEqualApprox(10.1f, 0.0001f);
        AssertInt(dashEnd.Ai0).IsEqual(0);
        AssertFloat(dashEnd.Ai1).IsEqual(0f);
        AssertFloat(dashEnd.Ai2).IsEqual(0f);

        var dashSolid = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State
            {
                Ai0 = 21,
                Ai1 = 90f,
                VelocityPx = new Vector3(10f, 0f, 0f),
            },
            SpawnCtx(Vector3.Zero, solid: true));
        AssertFloat(dashSolid.VelocityPx.X).IsEqualApprox(10.1f, 0.0001f);
        AssertInt(dashSolid.Ai0).IsEqual(1);
        AssertFloat(dashSolid.Ai1).IsEqual(0f);
        AssertFloat(dashSolid.Ai2).IsEqual(0f);

        // Sibling push applies in state 0/1 only; state 2 ignores it.
        var repulse = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 0 },
            SpawnCtx(new Vector3(100f, 0f, 0f),
                siblingPush: new Vector3(0.5f, 0f, 0f)));
        AssertFloat(repulse.VelocityPx.X).IsEqualApprox(0.525f, 0.0001f);

        var noPush = MothronEnemy.StepMothronSpawnAi090State(
            new MothronEnemy.MothronSpawnAi090State { Ai0 = 2 },
            SpawnCtx(Vector3.Zero, siblingPush: new Vector3(5f, 0f, 0f)));
        AssertFloat(noPush.VelocityPx.X).IsEqual(0f);
        AssertFloat(noPush.VelocityPx.Y).IsEqualApprox(9f / 8f, 0.0001f);
    }
}
