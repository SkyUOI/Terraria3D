using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI006-STARDUST-MILKYWAY-WEAVER: pure tests for NPC 402
/// StardustWormHead / Milkyway Weaver (NPC.cs SetDefaults 12620-12635,
/// AI_006 timer 43207-43252, worm steering 43900-44220,
/// SpawnStardustMark_StardustWorm 37118-37188) and Projectile 540
/// Stardust Mark AI_103 (Projectile.cs 5455-5463, 28746-28775,
/// 17455-17458, 68404-68405).
/// </summary>
[TestSuite]
public partial class Ai006MilkywayTests
{
    private static LunarEnemy.Ai006MilkywayState State(float ai2 = 0f,
        Vector3? velocity = null, float rotation = 0f) => new()
        {
            Ai2 = ai2,
            VelocityPx = velocity ?? Vector3.Zero,
            RotationRadians = rotation,
        };

    private static LunarEnemy.Ai006MilkywayStepContext Ctx(
        Vector2 delta, Vector3? axis = null, bool target = true) => new()
        {
            TargetAvailable = target,
            HorizontalAxis = axis ?? Vector3.Right,
            QuantizedTargetDeltaPx = delta,
        };

    private static Vector3 ScreenToWorld(float vx, float vyDown) =>
        new(vx, -vyDown, 0f);

    private static Vector2 ScreenToWorld2(float vx, float vyDown) =>
        new(vx, -vyDown);

    [TestCase]
    [RequireGodotRuntime]
    public void ConstantsMarkerMetadataAndStats()
    {
        AssertInt(LunarEnemy.LunarAi006MilkywayWeaverNpcId).IsEqual(402);
        AssertInt(StardustMarkProjectile.ProjectileNumericId).IsEqual(540);
        AssertFloat(LunarEnemy.LunarAi006MaxSpeedPx).IsEqual(9f);
        AssertFloat(LunarEnemy.LunarAi006AccelPx).IsEqual(0.3f);
        AssertFloat(LunarEnemy.LunarAi006TimerMax).IsEqual(600f);
        AssertFloat(LunarEnemy.LunarAi006SlowStartTick).IsEqual(570f);
        AssertFloat(LunarEnemy.LunarAi006SlowMidTick).IsEqual(285f);
        AssertFloat(LunarEnemy.LunarAi006SlowMaxFactor).IsEqual(0.5f);
        AssertFloat(LunarEnemy.LunarAi006MarkResetSpeedPx).IsEqual(6f);
        AssertFloat(LunarEnemy.LunarAi006GridStepPx).IsEqual(16f);
        AssertFloat(StardustMarkProjectile.FadeOutStartAi0).IsEqual(30f);
        AssertFloat(StardustMarkProjectile.FadeKillAlpha).IsEqual(250f);
        AssertFloat(StardustMarkProjectile.InitialAlpha).IsEqual(255f);
        AssertFloat(StardustMarkProjectile.AlphaStep).IsEqual(25f);

        AssertInt(StardustMarkProjectile.NpcIdForTypeId("StardustCellBig"))
            .IsEqual(405);
        AssertInt(StardustMarkProjectile.NpcIdForTypeId(
            "StardustMilkywayWeaver")).IsEqual(402);
        AssertInt(StardustMarkProjectile.NpcIdForTypeId(
            "StardustFlowInvader")).IsEqual(407);
        AssertInt(StardustMarkProjectile.NpcIdForTypeId("Unknown"))
            .IsEqual(0);

        // NewNPC Bottom=(Center.X, Bottom.Y): marker center offset is
        // height/2 - markerHalfHeight(10) px converted to Godot Y-up.
        Vector3 cellOffset = StardustMarkProjectile.SpawnCenterOffsetWorld(405);
        AssertFloat(cellOffset.X).IsEqual(0f);
        AssertFloat(cellOffset.Y).IsEqualApprox(12f * 0.03125f, 0.0001f);
        AssertFloat(cellOffset.Z).IsEqual(0f);
        Vector3 wormOffset = StardustMarkProjectile.SpawnCenterOffsetWorld(402);
        AssertFloat(wormOffset.Y).IsEqualApprox(6f * 0.03125f, 0.0001f);
        Vector3 invaderOffset =
            StardustMarkProjectile.SpawnCenterOffsetWorld(407);
        AssertFloat(invaderOffset.Y).IsEqualApprox(20f * 0.03125f, 0.0001f);
        AssertFloat(StardustMarkProjectile.SpawnHeightPxForNpcId(405))
            .IsEqual(44f);
        AssertFloat(StardustMarkProjectile.SpawnHeightPxForNpcId(402))
            .IsEqual(32f);
        AssertFloat(StardustMarkProjectile.SpawnHeightPxForNpcId(407))
            .IsEqual(60f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void QuantizeDeltaUsesTruncating16pxGrid()
    {
        Vector2 delta = LunarEnemy.QuantizeLunarAi006TargetDeltaPx(
            new Vector2(100f, 100f), new Vector2(130f, 80f));
        AssertFloat(delta.X).IsEqual(32f);
        AssertFloat(delta.Y).IsEqual(-16f);
        Vector2 neg = LunarEnemy.QuantizeLunarAi006TargetDeltaPx(
            new Vector2(-100f, -100f), new Vector2(-130f, -80f));
        // C# (int) truncates toward zero: -130/16 = -8.125 -> -8*16=-128.
        AssertFloat(neg.X).IsEqual(-32f);
        AssertFloat(neg.Y).IsEqual(16f);
        Vector2 same = LunarEnemy.QuantizeLunarAi006TargetDeltaPx(
            new Vector2(15f, 15f), new Vector2(15f, 15f));
        AssertFloat(same.X).IsEqual(0f);
        AssertFloat(same.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TimerSlowSpawnTriggerReset()
    {
        // ai2 285 (from 284) => Remap t=0 factor 1.
        var t285 = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(284f, new Vector3(8f, 0f, 0f)));
        AssertFloat(t285.Ai2).IsEqual(285f);
        AssertFloat(t285.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertBool(t285.SpawnMarkTriggered).IsFalse();
        AssertBool(t285.TimerReset).IsFalse();

        // ai2 428 => t=(428-285)/285, factor=1-0.5*t.
        var t428 = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(427f, new Vector3(8f, 0f, 0f)));
        float t = (428f - 285f) / 285f;
        float factor = 1f - 0.5f * t;
        AssertFloat(t428.Ai2).IsEqual(428f);
        AssertFloat(t428.VelocityPx.X)
            .IsEqualApprox(8f * factor, 0.0005f);

        // ai2 570: factor 0.5 then SpawnMarkTriggered and SafeNormalize*6.
        var t570 = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(569f, new Vector3(8f, 0f, 0f)));
        AssertFloat(t570.Ai2).IsEqual(570f);
        AssertFloat(t570.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(t570.VelocityPx.Y).IsEqual(0f);
        AssertBool(t570.SpawnMarkTriggered).IsTrue();
        AssertBool(t570.TimerReset).IsFalse();
        AssertFloat(t570.VelocityPx.Length())
            .IsEqualApprox(6f, 0.0001f);
        var diagonal = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(569f, new Vector3(3f, -4f, 0f)));
        AssertFloat(diagonal.VelocityPx.Length())
            .IsEqualApprox(6f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.X)
            .IsEqualApprox(3.6f, 0.0001f);
        AssertFloat(diagonal.VelocityPx.Y)
            .IsEqualApprox(-4.8f, 0.0001f);

        // Length < 1 skips the slow multiply but nonzero still normalizes to 6.
        var shortVel = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(569f, new Vector3(0.5f, 0f, 0f)));
        AssertFloat(shortVel.VelocityPx.X)
            .IsEqualApprox(6f, 0.0001f);
        AssertBool(shortVel.SpawnMarkTriggered).IsTrue();
        var zeroVel = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(569f, Vector3.Zero));
        AssertFloat(zeroVel.VelocityPx.Length()).IsEqual(0f);
        AssertBool(zeroVel.SpawnMarkTriggered).IsTrue();

        // ai2 600 resets to 0, no spawn trigger, no slow multiply above 570.
        var reset = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(599f, new Vector3(8f, 0f, 0f)));
        AssertFloat(reset.Ai2).IsEqual(0f);
        AssertFloat(reset.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertBool(reset.SpawnMarkTriggered).IsFalse();
        AssertBool(reset.TimerReset).IsFalse();
        var at571 = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(570f, new Vector3(8f, 0f, 0f)));
        AssertFloat(at571.Ai2).IsEqual(571f);
        AssertFloat(at571.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertBool(at571.SpawnMarkTriggered).IsFalse();

        // Slow multiply requires length >= 1 before the increment check.
        var tinySlow = LunarEnemy.StepLunarAi006MilkywayTimer(
            State(427f, new Vector3(0.5f, 0f, 0f)));
        AssertFloat(tinySlow.VelocityPx.X)
            .IsEqualApprox(0.5f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SteeringQuantizedTargetAndRotation()
    {
        // Target straight up: screen delta (0,-64) => normalized (0,-9).
        // Zero velocity goes to else branch: vy += -0.33, abs(vx)+abs(vy)
        // < 4.5 then vx -= 0.3.
        var up = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(), Ctx(new Vector2(0f, -64f)));
        AssertFloat(up.VelocityPx.X).IsEqualApprox(-0.3f, 0.0001f);
        AssertFloat(up.VelocityPx.Y).IsEqualApprox(0.33f, 0.0001f);
        AssertFloat(up.VelocityPx.Z).IsEqual(0f);
        AssertFloat(up.RotationRadians).IsEqualApprox(
            Mathf.Atan2(-0.33f, -0.3f) + Mathf.Pi / 2f, 0.0001f);

        // Target right: num66 > num67 branch: vx += 0.33, then low-speed
        // vertical nudge vy -= 0.3.
        var right = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(), Ctx(new Vector2(64f, 0f)));
        AssertFloat(right.VelocityPx.X).IsEqualApprox(0.33f, 0.0001f);
        AssertFloat(right.VelocityPx.Y).IsEqualApprox(0.3f, 0.0001f);

        var left = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(), Ctx(new Vector2(-64f, 0f)));
        AssertFloat(left.VelocityPx.X).IsEqualApprox(-0.33f, 0.0001f);
        AssertFloat(left.VelocityPx.Y).IsEqualApprox(0.3f, 0.0001f);

        // Same-sign acceleration adds 0.3 toward normalized target (9,0).
        var sameSign = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(velocity: new Vector3(5f, 0f, 0f)),
            Ctx(new Vector2(64f, 0f)));
        AssertFloat(sameSign.VelocityPx.X).IsEqualApprox(5.3f, 0.0001f);
        AssertFloat(sameSign.VelocityPx.Y).IsEqual(0f);
        AssertFloat(sameSign.RotationRadians).IsEqualApprox(
            Mathf.Pi / 2f, 0.0001f);

        // Diagonal correction: n49=-8.934,n50=-0.893, velocity screen
        // (1,-1) (Godot Y +1) has same sign via vy<0 && n50<0. vx -> 0.7,
        // vy -> -0.7, then abs(n50)<1.8 and (vx>0 && n49<0) applies
        // vy -= 0.3*2 => -1.3. World Y = -vyDown = +1.3.
        var diag = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(velocity: new Vector3(1f, 1f, 0f)),
            Ctx(new Vector2(-160f, -16f)));
        AssertFloat(diag.VelocityPx.X).IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(diag.VelocityPx.Y).IsEqualApprox(1.3f, 0.0002f);

        // Screen-down velocity gives rotation atan2(vy,vx)+pi/2 = pi.
        var down = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(velocity: ScreenToWorld(0f, 8f)),
            Ctx(new Vector2(0f, 64f)));
        AssertFloat(down.VelocityPx.Y).IsEqualApprox(-8.3f, 0.0001f);
        AssertFloat(down.RotationRadians).IsEqualApprox(
            Mathf.Pi, 0.0001f);

        // Axis mapping: Left axis flips horizontal output direction.
        var leftAxis = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(velocity: Vector3.Left * 5f),
            Ctx(new Vector2(64f, 0f), Vector3.Left));
        AssertFloat(leftAxis.VelocityPx.X).IsEqualApprox(-5.3f, 0.0001f);
        AssertFloat(leftAxis.VelocityPx.Y).IsEqual(0f);

        // Combined tick = timer followed by steering.
        var combinedCtx = Ctx(new Vector2(0f, -160f));
        var combined = LunarEnemy.StepLunarAi006MilkywayTick(
            State(569f, new Vector3(8f, 0f, 0f)), combinedCtx);
        var expected = LunarEnemy.StepLunarAi006MilkywaySteering(
            LunarEnemy.StepLunarAi006MilkywayTimer(
                State(569f, new Vector3(8f, 0f, 0f))), combinedCtx);
        AssertBool(combined.SpawnMarkTriggered).IsTrue();
        AssertFloat(combined.VelocityPx.X)
            .IsEqualApprox(expected.VelocityPx.X, 0.0001f);
        AssertFloat(combined.VelocityPx.Y)
            .IsEqualApprox(expected.VelocityPx.Y, 0.0001f);
        AssertFloat(combined.RotationRadians)
            .IsEqualApprox(expected.RotationRadians, 0.0001f);

        // Zero delta still applies the vanilla low-speed nudge at rest.
        var zero = LunarEnemy.StepLunarAi006MilkywaySteering(
            State(), Ctx(Vector2.Zero));
        AssertFloat(zero.VelocityPx.X).IsEqualApprox(-0.3f, 0.0001f);
        AssertFloat(zero.VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StardustMarkPlanBranchingSelectionAndCaps()
    {
        // Deterministic all-min RNG + 0.5 floats: selected 405, num2=3,
        // num3=0 -> one node per level 0..3 (4 marks), only last spawns.
        var allMin = new LunarEnemy.LunarAi006Rng
        {
            Next = (min, _) => min,
            NextFloat = () => 0.5f,
        };
        var simple = LunarEnemy.BuildLunarAi006StardustMarkPlan(
            0, 0, 0, 0, allMin);
        AssertString(simple.SelectedEnemyTypeId).IsEqual("StardustCellBig");
        AssertInt(simple.Marks.Count).IsEqual(4);
        AssertFloat(simple.Marks[0].PositionPx.X).IsEqual(0f);
        AssertFloat(simple.Marks[0].PositionPx.Y).IsEqual(0f);
        AssertFloat(simple.Marks[0].VelocityPx.X).IsEqual(0f);
        AssertFloat(simple.Marks[0].VelocityPx.Y)
            .IsEqualApprox(-150f, 0.001f);
        float[] expectedAi0 = [0f, -10f, -20f, -30f];
        for (int i = 0; i < 4; i++)
        {
            AssertFloat(simple.Marks[i].Ai0).IsEqual(expectedAi0[i]);
            AssertFloat(simple.Marks[i].Scale)
                .IsEqualApprox(0.75f, 0.0001f);
            AssertBool(simple.Marks[i].SpawnsSelectedEnemy)
                .IsEqual(i == 3);
        }
        AssertFloat(simple.Marks[1].PositionPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(simple.Marks[1].PositionPx.Y)
            .IsEqualApprox(-150f, 0.001f);
        AssertFloat(simple.Marks[1].VelocityPx.X)
            .IsEqualApprox(-88.38835f, 0.001f);
        AssertFloat(simple.Marks[1].VelocityPx.Y)
            .IsEqualApprox(88.38835f, 0.001f);
        AssertFloat(simple.Marks[2].PositionPx.Y)
            .IsEqualApprox(-61.61165f, 0.001f);
        AssertFloat(simple.Marks[2].VelocityPx.X)
            .IsEqualApprox(-88.38835f, 0.001f);
        AssertFloat(simple.Marks[2].VelocityPx.Y)
            .IsEqualApprox(-88.38835f, 0.001f);
        AssertFloat(simple.Marks[3].PositionPx.X)
            .IsEqualApprox(-176.7767f, 0.001f);
        AssertFloat(simple.Marks[3].PositionPx.Y)
            .IsEqualApprox(-150f, 0.001f);

        // Selection eligibility caps: 405+406<2, 402<3, 407<1.
        var only407 = LunarEnemy.BuildLunarAi006StardustMarkPlan(
            2, 0, 3, 0, allMin);
        AssertString(only407.SelectedEnemyTypeId)
            .IsEqual("StardustFlowInvader");
        var none = LunarEnemy.BuildLunarAi006StardustMarkPlan(
            2, 0, 3, 1, allMin);
        AssertString(none.SelectedEnemyTypeId).IsEqual(string.Empty);
        AssertInt(none.Marks.Count).IsEqual(0);
        var twoChoices = LunarEnemy.BuildLunarAi006StardustMarkPlan(
            1, 0, 3, 0, allMin);
        AssertString(twoChoices.SelectedEnemyTypeId)
            .IsEqual("StardustCellBig");
        var secondChoice = new LunarEnemy.LunarAi006Rng
        {
            Next = (min, max) => max > min ? max - 1 : min,
            NextFloat = () => 0.25f,
        };
        var pickedSecond = LunarEnemy.BuildLunarAi006StardustMarkPlan(
            0, 0, 0, 0, secondChoice);
        AssertString(pickedSecond.SelectedEnemyTypeId)
            .IsEqual("StardustFlowInvader");

        // Seeded random plans satisfy structural invariants across branches.
        foreach (var counts in new[]
                 {
                     (0, 0, 0, 0), (1, 1, 2, 0), (0, 0, 1, 0),
                     (2, 0, 3, 0),
                 })
        {
            var random = new Random(1337 + counts.Item1 * 17 +
                counts.Item2 * 31 + counts.Item3 * 7 +
                counts.Item4 * 101);
            var rng = new LunarEnemy.LunarAi006Rng
            {
                Next = (min, max) => max > min
                    ? random.Next(min, max)
                    : min,
                NextFloat = () => (float)random.NextDouble(),
            };
            var plan = LunarEnemy.BuildLunarAi006StardustMarkPlan(
                counts.Item1, counts.Item2, counts.Item3, counts.Item4,
                rng);
            AssertBool(plan.Marks.Count > 0).IsTrue();
            AssertInt(plan.Marks.FindAll(m => m.SpawnsSelectedEnemy).Count)
                .IsEqual(1);
            AssertBool(plan.Marks[^1].SpawnsSelectedEnemy).IsTrue();
            foreach (var mark in plan.Marks)
            {
                AssertFloat(mark.Ai0).IsLessEqual(0f);
                AssertFloat(mark.Ai0).IsGreaterEqual(-50f);
                AssertFloat(mark.Ai0 % 10f).IsEqual(0f);
                AssertFloat(mark.Scale).IsGreaterEqual(0.5f);
                AssertFloat(mark.Scale).IsLess(1f);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StardustMarkAi103TickLifecycle()
    {
        var state = new StardustMarkProjectile.MarkerState
        {
            Ai0 = 0f,
            Ai1Scale = 0.75f,
            Alpha = StardustMarkProjectile.InitialAlpha,
            Hidden = true,
        };
        state = StardustMarkProjectile.StepMarkerState(state, true);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Alpha).IsEqual(230f);
        AssertInt(state.TicksProcessed).IsEqual(1);
        AssertBool(state.Hidden).IsFalse();
        AssertBool(state.SpawnRequested).IsFalse();
        AssertFloat(state.LocalAi1).IsEqual(0f);

        // 10 more ticks: alpha reaches <0 on tick 11, clamps 0 and spawns.
        for (int i = 0; i < 9; i++)
            state = StardustMarkProjectile.StepMarkerState(state, true);
        AssertFloat(state.Alpha).IsEqual(5f);
        AssertBool(state.SpawnRequested).IsFalse();
        AssertFloat(state.LocalAi1).IsEqual(0f);
        state = StardustMarkProjectile.StepMarkerState(state, true);
        AssertFloat(state.Ai0).IsEqual(11f);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertBool(state.SpawnRequested).IsTrue();
        AssertFloat(state.LocalAi1).IsEqual(1f);

        // Only one spawn request, even while alpha stays clamped 0.
        state = StardustMarkProjectile.StepMarkerState(state, true);
        AssertBool(state.SpawnRequested).IsFalse();
        AssertFloat(state.LocalAi1).IsEqual(1f);
        AssertFloat(state.Alpha).IsEqual(0f);

        // From tick 30 alpha climbs +25; tick 39 reaches 250 and dies.
        int guard = 0;
        while (!state.Dead && guard++ < 100)
            state = StardustMarkProjectile.StepMarkerState(state, true);
        AssertBool(state.Dead).IsTrue();
        AssertInt(state.TicksProcessed).IsEqual(39);
        AssertFloat(state.Alpha).IsEqual(250f);

        // Decoration marker (no selected NPC) never requests a spawn.
        var deco = new StardustMarkProjectile.MarkerState
        {
            Ai0 = 0f,
            Ai1Scale = 0.5f,
            Alpha = StardustMarkProjectile.InitialAlpha,
        };
        for (int i = 0; i < 20; i++)
            deco = StardustMarkProjectile.StepMarkerState(deco, false);
        AssertBool(deco.SpawnRequested).IsFalse();
        AssertFloat(deco.LocalAi1).IsEqual(0f);
        AssertFloat(deco.Alpha).IsEqual(0f);

        // Negative ai0 waits (alpha stays 255, hidden) until it reaches 0.
        var delayed = new StardustMarkProjectile.MarkerState
        {
            Ai0 = -10f,
            Ai1Scale = 0.8f,
            Alpha = StardustMarkProjectile.InitialAlpha,
            Hidden = true,
        };
        delayed = StardustMarkProjectile.StepMarkerState(delayed, true);
        AssertFloat(delayed.Ai0).IsEqual(-9f);
        AssertFloat(delayed.Alpha).IsEqual(255f);
        AssertBool(delayed.Hidden).IsTrue();
        AssertInt(delayed.TicksProcessed).IsEqual(1);
        for (int i = 0; i < 9; i++)
            delayed = StardustMarkProjectile.StepMarkerState(delayed, true);
        AssertFloat(delayed.Ai0).IsEqual(0f);
        AssertFloat(delayed.Alpha).IsEqual(230f);
        AssertBool(delayed.Hidden).IsFalse();
        for (int i = 0; i < 10; i++)
            delayed = StardustMarkProjectile.StepMarkerState(delayed, true);
        AssertFloat(delayed.Alpha).IsEqual(0f);
        AssertBool(delayed.SpawnRequested).IsTrue();

        // Scale is preserved as ai[1]; marker scale output helper check.
        AssertFloat(delayed.Ai1Scale).IsEqual(0.8f);
        AssertFloat(StardustMarkProjectile.StepMarkerState(
            delayed, true).Ai1Scale).IsEqual(0.8f);
    }
}
