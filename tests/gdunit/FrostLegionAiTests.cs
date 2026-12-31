using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI038-FROST-LEGION: pure vanilla AI_038 rules for Snowman Gangsta
/// 143, Mister Stabby 144 and Snow Balla 145.
/// </summary>
[TestSuite]
public partial class FrostLegionAiTests
{
    private static FrostLegionEnemy.Ai038State State(
        int ai0 = 0, int ai1 = 0, int ai2 = 0, int ai3 = 0,
        float vx = 0f, float vy = 0f, int direction = 1,
        int spriteDirection = 1, bool hasLocal = false,
        float localX = 0f, float localZ = 0f)
    {
        return new FrostLegionEnemy.Ai038State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Direction = direction,
            SpriteDirection = spriteDirection,
            HasLocalAi2 = hasLocal,
            LocalAi2X = localX,
            LocalAi2Z = localZ,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FrostLegionProfilesAndConstantsMatchVanilla()
    {
        AssertFloat(FrostLegionEnemy.MaxSpeedPxFor(143)).IsEqual(3f);
        AssertFloat(FrostLegionEnemy.MaxSpeedPxFor(144)).IsEqual(4f);
        AssertFloat(FrostLegionEnemy.MaxSpeedPxFor(145)).IsEqual(3.5f);
        AssertFloat(FrostLegionEnemy.AccelPxFor(143)).IsEqual(0.7f);
        AssertFloat(FrostLegionEnemy.AccelPxFor(144)).IsEqual(1f);
        AssertFloat(FrostLegionEnemy.AccelPxFor(145)).IsEqual(0.8f);
        AssertFloat(FrostLegionEnemy.SmallHopVelocityPx).IsEqual(6f);
        AssertFloat(FrostLegionEnemy.BigHopVelocityPx).IsEqual(8.2f);
        AssertFloat(FrostLegionEnemy.FrostGravityPxPerTickSq).IsEqual(0.3f);
        AssertFloat(FrostLegionEnemy.FrostMaxFallPxPerTick).IsEqual(10f);
        AssertInt(FrostLegionEnemy.SnowmanGangstaMaxSpeedRoll).IsEqual(120);
        AssertInt(FrostLegionEnemy.StabbyPauseTicks).IsEqual(200);
        AssertInt(FrostLegionEnemy.BallaPauseTicks).IsEqual(16);
        AssertInt(FrostLegionEnemy.BallaFireTick).IsEqual(8);
        AssertFloat(FrostLegionEnemy.HorizontalSnowballSpeed).IsEqual(12f);
        AssertFloat(FrostLegionEnemy.AimedSnowballSpeed).IsEqual(10f);
        AssertFloat(FrostLegionEnemy.SnowballLifeSeconds).IsEqual(5f);
        AssertFloat(FrostLegionEnemy.FiringHalfWidthPx).IsEqual(910f);
        AssertFloat(FrostLegionEnemy.FiringHalfHeightPx).IsEqual(550f);
        AssertFloat(FrostLegionEnemy.SnowballOriginBackPx).IsEqual(12f);
        AssertInt(FrostLegionEnemy.Info[143].Frames).IsEqual(4);
        AssertInt(FrostLegionEnemy.Info[144].Frames).IsEqual(5);
        AssertInt(FrostLegionEnemy.Info[145].Frames).IsEqual(7);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundedHopCadenceAirAccelClampAndStationaryFlipMatchVanilla()
    {
        // 144 Mister Stabby has accel 1 and cap 4.
        var state = State();
        state = FrostLegionEnemy.StepAi038State(state, 144,
            targetValid: true, targetInFiringBounds: true,
            positionX: 0f, positionZ: 0f);
        AssertBool(state.HoppedThisTick).IsTrue();
        AssertInt(state.Ai0).IsEqual(1);
        AssertInt(state.Ai1).IsEqual(0);
        AssertFloat(state.VelocityYPx).IsEqual(6f);
        // 0.9*1 small-hop accel + 0.01*1 universal accel.
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.91f, 0.0001f);

        state.VelocityYPx = 0f; // land before the next grounded tick
        state = FrostLegionEnemy.StepAi038State(state, 144,
            targetValid: true, targetInFiringBounds: true,
            positionX: 1f, positionZ: 0f);
        AssertInt(state.Ai0).IsEqual(2);
        AssertFloat(state.VelocityXPx).IsEqualApprox(1.82f, 0.0001f);

        // Third grounded tick: ai0 > 2 => ai0=0, ai1++, vy=8.2, 1.1 accel.
        state.VelocityYPx = 0f;
        state = FrostLegionEnemy.StepAi038State(state, 144,
            targetValid: true, targetInFiringBounds: true,
            positionX: 2f, positionZ: 0f);
        AssertInt(state.Ai0).IsEqual(0);
        AssertInt(state.Ai1).IsEqual(1);
        AssertFloat(state.VelocityYPx).IsEqual(8.2f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(2.93f, 0.0001f);

        // Three big hops (9 grounded ticks) bring ai[1] to 3 (pause state).
        state.Ai0 = 0;
        state.Ai1 = 0;
        state.VelocityXPx = 0f;
        for (int tick = 0; tick < 9; tick++)
        {
            state.VelocityYPx = 0f;
            state = FrostLegionEnemy.StepAi038State(state, 144,
                targetValid: true, targetInFiringBounds: true,
                positionX: tick + 10f, positionZ: 0f);
        }
        AssertInt(state.Ai1).IsEqual(3);

        // Airborne ticks skip the hop branch and only add 0.01*accel.
        var air = State(vx: 1f, vy: 2f);
        air = FrostLegionEnemy.StepAi038State(air, 144,
            targetValid: true, targetInFiringBounds: true,
            positionX: 0f, positionZ: 0f);
        AssertBool(air.HoppedThisTick).IsFalse();
        AssertFloat(air.VelocityXPx).IsEqualApprox(1.01f, 0.0001f);
        AssertFloat(air.VelocityYPx).IsEqual(2f);

        // Stationary at the same grounded position flips direction and sets
        // ai[3]=60 (59 after the end-of-tick decrement).
        var stationary = State(direction: 1);
        stationary = FrostLegionEnemy.StepAi038State(stationary, 143,
            targetValid: true, targetInFiringBounds: true,
            positionX: 5f, positionZ: 3f);
        AssertInt(stationary.Direction).IsEqual(1);
        AssertInt(stationary.Ai3).IsEqual(0);
        stationary.VelocityYPx = 0f;
        stationary = FrostLegionEnemy.StepAi038State(stationary, 143,
            targetValid: true, targetInFiringBounds: true,
            positionX: 5f, positionZ: 3f);
        AssertInt(stationary.Direction).IsEqual(-1);
        AssertInt(stationary.Ai3).IsEqual(59);
        AssertInt(stationary.SpriteDirection).IsEqual(-1);

        // Directional cap: 143 max 3, 4 max 4, 145 max 3.5.
        var capped = FrostLegionEnemy.StepAi038State(
            State(vx: 2.9f), 143, true, true, 0f, 0f);
        AssertFloat(capped.VelocityXPx).IsEqual(3f);
        var cappedLeft = FrostLegionEnemy.StepAi038State(
            State(vx: -2.9f, direction: -1), 143,
            targetValid: false, targetInFiringBounds: false, 0f, 0f);
        AssertFloat(cappedLeft.VelocityXPx).IsEqual(-3f);
        var ballaCap = FrostLegionEnemy.StepAi038State(
            State(vx: 3.4f), 145, true, true, 0f, 0f);
        AssertFloat(ballaCap.VelocityXPx).IsEqual(3.5f);
        var stabbyCap = FrostLegionEnemy.StepAi038State(
            State(vx: 3.9f), 144, true, true, 0f, 0f);
        AssertFloat(stabbyCap.VelocityXPx).IsEqual(4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SnowmanGangsta120TickFireAndFiringBoundsMatchVanilla()
    {
        var state = State();
        for (int tick = 0; tick < 119; tick++)
        {
            state = FrostLegionEnemy.StepAi038State(state, 143,
                targetValid: true, targetInFiringBounds: true,
                positionX: tick, positionZ: 0f);
            AssertInt(state.Ai2).IsEqual(tick + 1);
            AssertBool(state.Shot == FrostLegionEnemy.Ai038Shot.None).IsTrue();
        }
        state = FrostLegionEnemy.StepAi038State(state, 143,
            targetValid: true, targetInFiringBounds: true,
            positionX: 200f, positionZ: 0f);
        AssertInt(state.Ai2).IsEqual(0);
        AssertBool(state.Shot == FrostLegionEnemy.Ai038Shot.Horizontal).IsTrue();

        // 120 ticks with target out of firing bounds: timer resets, no shot.
        state = State(ai2: 119);
        state = FrostLegionEnemy.StepAi038State(state, 143,
            targetValid: true, targetInFiringBounds: false,
            positionX: 0f, positionZ: 0f);
        AssertInt(state.Ai2).IsEqual(0);
        AssertBool(state.Shot == FrostLegionEnemy.Ai038Shot.None).IsTrue();

        // Dead/invalid target also does not fire.
        state = State(ai2: 119);
        state = FrostLegionEnemy.StepAi038State(state, 143,
            targetValid: false, targetInFiringBounds: true,
            positionX: 0f, positionZ: 0f);
        AssertInt(state.Ai2).IsEqual(0);
        AssertBool(state.Shot == FrostLegionEnemy.Ai038Shot.None).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StabbyAndBallaPausesMatchVanilla()
    {
        // 144 Mister Stabby: 200 grounded pause ticks skid vx*0.9 to zero,
        // then ai[1]/ai[2] reset. Airborne pause ticks do not count.
        var stabby = State(ai1: 3, vx: 2f);
        stabby = FrostLegionEnemy.StepAi038State(stabby, 144,
            true, true, 0f, 0f);
        AssertInt(stabby.Ai2).IsEqual(1);
        AssertFloat(stabby.VelocityXPx).IsEqualApprox(1.8f, 0.0001f);
        AssertInt(stabby.Ai1).IsEqual(3);
        var stabbyAir = State(ai1: 3, vx: 1f, vy: 1f);
        stabbyAir = FrostLegionEnemy.StepAi038State(stabbyAir, 144,
            true, true, 0f, 0f);
        AssertInt(stabbyAir.Ai2).IsEqual(0);
        AssertInt(stabbyAir.Ai1).IsEqual(3);
        var stabbyRun = State(ai1: 3, vx: 2f);
        for (int tick = 0; tick < 200; tick++)
        {
            stabbyRun = FrostLegionEnemy.StepAi038State(stabbyRun, 144,
                true, true, 0f, 0f);
        }
        AssertInt(stabbyRun.Ai2).IsEqual(0);
        AssertInt(stabbyRun.Ai1).IsEqual(0);
        AssertFloat(stabbyRun.VelocityXPx).IsEqual(0f);

        // 145 Snow Balla: ai[1]>=3 with ai[2]==0 outside firing bounds ends
        // the pause immediately.
        var outOfRange = State(ai1: 3);
        outOfRange = FrostLegionEnemy.StepAi038State(outOfRange, 145,
            true, false, 0f, 0f);
        AssertInt(outOfRange.Ai1).IsEqual(0);
        AssertInt(outOfRange.Ai2).IsEqual(0);
        AssertBool(outOfRange.Shot == FrostLegionEnemy.Ai038Shot.None).IsTrue();

        // In bounds: ai[2] counts to 16; aimed shot at exactly 8.
        var balla = State(ai1: 3, vx: 1f);
        int aimedTick = -1;
        int resetTick = -1;
        for (int tick = 1; tick <= 20; tick++)
        {
            balla = FrostLegionEnemy.StepAi038State(balla, 145,
                true, true, 0f, 0f);
            if (balla.Shot == FrostLegionEnemy.Ai038Shot.Aimed)
                aimedTick = tick;
            if (balla.Ai1 == 0 && resetTick < 0)
                resetTick = tick;
        }
        AssertInt(aimedTick).IsEqual(8);
        AssertInt(resetTick).IsEqual(16);
        AssertInt(balla.Ai1).IsEqual(0);
        AssertBool(balla.Shot == FrostLegionEnemy.Ai038Shot.None).IsTrue();
    }
}
