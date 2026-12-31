using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI039-SOLAR-SROLLER: pure vanilla AI_039 branches for NPC 417
/// Solar Sroller (windup -> rolling state 6, 32px roll height, 16/10 aim, blind
/// lift 12, overlap damping, 1200-tick/spin==0 end and rotation clamp).
/// </summary>
[TestSuite]
public partial class SolarSrollerAi039Tests
{
    private static Enemy.TortoiseState Step(Enemy.TortoiseState state, Vector3 toTargetPx,
        bool isShelly = false, bool canHit = true, bool wet = false, bool expert = false,
        bool justHit = false, bool wallHit = false, bool cliffAhead = false,
        bool grounded = true, bool overlapPlayer = false, Func<int, int, int>? nextInt = null) =>
        Enemy.StepTortoiseState(state, toTargetPx, isShelly, canHit, wet, expert,
            justHit, wallHit, cliffAhead, grounded, overlapPlayer,
            isSolarSroller: true, nextInt: nextInt);

    private static Enemy.TortoiseState BaseState(float state = 0f) => new()
    {
        State = state,
        Heading = new Vector3(1f, 0f, 0f),
        FacingSign = 1,
        DirectionY = 1,
        Grounded = true,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void WindupEntersRollWithRandomSpinAndJustHitDoesNotReset()
    {
        // Walk timer 399 -> 400 enters windup state 1.
        var state = BaseState();
        state.Timer = 399f;
        state = Step(state, new Vector3(100f, 0f, 0f));
        AssertFloat(state.State).IsEqual(1f);
        AssertFloat(state.Timer).IsEqual(0f);

        // Solar Sroller ignores justHit reset and transitions windup -> state 6
        // with ai[2] = rand(2,5) and velocity.X *= 0.5.
        var windup = BaseState(1f);
        windup.Timer = 29f;
        windup.VelocityPx = new Vector3(2f, 0f, 0f);
        windup = Step(windup, new Vector3(100f, 0f, 0f), justHit: true,
            nextInt: (min, max) => 3);
        AssertFloat(windup.State).IsEqual(6f);
        AssertFloat(windup.Timer).IsEqual(0f);
        AssertFloat(windup.Spin).IsEqual(3f);
        AssertFloat(windup.VelocityPx.X).IsEqual(1f);

        // Spin roll clamps to 2..4 even if RNG returns out-of-range values.
        var low = BaseState(1f);
        low.Timer = 29f;
        low = Step(low, new Vector3(100f, 0f, 0f), nextInt: (min, max) => 0);
        AssertFloat(low.Spin).IsEqual(2f);
        var high = BaseState(1f);
        high.Timer = 29f;
        high = Step(high, new Vector3(100f, 0f, 0f), nextInt: (min, max) => 99);
        AssertFloat(high.Spin).IsEqual(4f);

        // justHit on solar mid-charge state 3 does not reset ai[0]/ai[1].
        var charge = BaseState(3f);
        charge.Timer = 10f;
        charge.Spin = 0.3f;
        charge = Step(charge, new Vector3(100f, 0f, 0f), justHit: true,
            grounded: false);
        AssertFloat(charge.State).IsEqual(3f);
        AssertFloat(charge.Timer).IsEqual(11f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RollAimBlindLiftOverlapEndAndRotationClamp()
    {
        // State 6 first tick: aim at target at 16 px/tick with vertical lead.
        var roll = BaseState(6f);
        roll.Spin = 3f;
        roll = Step(roll, new Vector3(300f, -50f, 0f), canHit: true, grounded: false);
        double len = Math.Sqrt(300.0 * 300.0 + 29.0 * 29.0);
        AssertFloat(roll.State).IsEqual(6f);
        AssertFloat(roll.Timer).IsEqual(1f);
        AssertInt(roll.DirectionY).IsEqual(1);
        AssertFloat(roll.VelocityPx.X).IsEqualApprox((float)(300.0 / len * 16.0), 0.001f);
        AssertFloat(roll.VelocityPx.Y).IsEqualApprox(
            (float)(-29.0 / len * 16.0 - 0.3), 0.001f);
        AssertFloat(roll.RotationRadians).IsEqualApprox(MathF.PI / 10f, 0.0001f);

        // Target above + blind: directionY -1 adds 20% horizontal lead,
        // speed 10, blind lift overrides Y to +12 Godot (screen -12) then gravity.
        var blind = BaseState(6f);
        blind.Spin = 3f;
        blind = Step(blind, new Vector3(300f, 100f, 0f), canHit: false, grounded: false);
        double blindLen = Math.Sqrt(300.0 * 300.0 + 181.0 * 181.0);
        AssertInt(blind.DirectionY).IsEqual(-1);
        AssertFloat(blind.VelocityPx.X).IsEqualApprox(
            (float)(300.0 / blindLen * 10.0), 0.001f);
        AssertFloat(blind.VelocityPx.Y).IsEqualApprox(11.7f, 0.001f);

        // Subsequent roll tick: overlap damps horizontal by 0.9 and lifts falling Y.
        var overlap = BaseState(6f);
        overlap.Timer = 5f;
        overlap.Spin = 3f;
        overlap.VelocityPx = new Vector3(4f, -1f, 0f);
        overlap = Step(overlap, new Vector3(100f, 0f, 0f), overlapPlayer: true,
            grounded: false);
        AssertFloat(overlap.Timer).IsEqual(6f);
        AssertFloat(overlap.VelocityPx.X).IsEqualApprox(3.6f, 0.0001f);
        AssertFloat(overlap.VelocityPx.Y).IsEqualApprox(-1.1f, 0.001f); // -1+0.2-0.3
        AssertFloat(overlap.RotationRadians).IsEqualApprox(MathF.PI / 10f, 0.0001f);

        // 1200-tick roll limit ends into rest state 5; Spin == 0 also ends.
        var timeout = BaseState(6f);
        timeout.Timer = 1199f;
        timeout.Spin = 3f;
        timeout = Step(timeout, new Vector3(100f, 0f, 0f), grounded: false);
        AssertFloat(timeout.State).IsEqual(5f);
        AssertFloat(timeout.Timer).IsEqual(0f);
        var spinZero = BaseState(6f);
        spinZero.Timer = 5f;
        spinZero.Spin = 0f;
        spinZero = Step(spinZero, new Vector3(100f, 0f, 0f), grounded: false);
        AssertFloat(spinZero.State).IsEqual(5f);
        AssertFloat(spinZero.Timer).IsEqual(0f);

        // Wet roll with target above gets +0.3 up before gravity (net +0 on Y).
        var wet = BaseState(6f);
        wet.Timer = 5f;
        wet.Spin = 3f;
        wet.DirectionY = -1;
        wet.VelocityPx = new Vector3(2f, 1f, 0f);
        wet = Step(wet, new Vector3(100f, 100f, 0f), wet: true, grounded: false);
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(1f, 0.001f);
    }
}
