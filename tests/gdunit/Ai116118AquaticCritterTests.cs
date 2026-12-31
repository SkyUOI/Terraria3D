using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI116-118-AQUATIC-CRITTERS: pure vanilla water strider waterline/
/// skitter RNG and seahorse dry/wet swimming/reflection state machines.
/// </summary>
[TestSuite]
public partial class Ai116118AquaticCritterTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        private readonly Queue<float> _floats;
        public List<string> Log { get; } = [];
        public Scripted(int[]? ints = null, float[]? floats = null)
        {
            _ints = new Queue<int>(ints ?? []);
            _floats = new Queue<float>(floats ?? []);
        }
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"I({min},{maxExclusive})");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
        public float NextFloat()
        {
            Log.Add("F");
            return _floats.Count > 0 ? _floats.Dequeue() : 0f;
        }
        public float NextDir()
        {
            Log.Add("D");
            return _floats.Count > 0 ? _floats.Dequeue() : 0f;
        }
    }

    private static AmbientCritter.Ai116State S116(
        int ai0 = 0, float ai1 = 0f, float vx = 0f, float vy = 0f,
        bool collideX = false, bool collideY = false, float posY = 100f)
    {
        return new AmbientCritter.Ai116State
        {
            PositionXPx = 100f,
            PositionYPx = posY,
            Ai0 = ai0,
            Ai1 = ai1,
            Direction = 1,
            VelocityXPx = vx,
            VelocityYPx = vy,
            CollideX = collideX,
            CollideY = collideY,
        };
    }

    private static AmbientCritter.Ai116Context C116(
        bool hasLine = false, float lineY = 0f, bool wet = false) =>
        new() { HasWaterLine = hasLine, WaterLineYPx = lineY, Wet = wet };

    private static AmbientCritter.Ai118State S118(
        float ai0 = 0f, float ai1 = 10f, float vx = 0f, float vy = 0f,
        bool collideX = false, bool collideY = false, float rotation = 0f,
        float posY = 100f)
    {
        return new AmbientCritter.Ai118State
        {
            PositionXPx = 100f,
            PositionYPx = posY,
            Ai0 = ai0,
            Ai1 = ai1,
            Rotation = rotation,
            Direction = 1,
            VelocityXPx = vx,
            VelocityYPx = vy,
            CollideX = collideX,
            CollideY = collideY,
        };
    }

    private static AmbientCritter.Ai118Context C118(
        bool hasLine = false, float lineY = 0f, bool wet = false) =>
        new() { HasWaterLine = hasLine, WaterLineYPx = lineY, Wet = wet };

    [TestCase]
    [RequireGodotRuntime]
    public void Ai116118ProfilesAndConstantsMatchVanilla()
    {
        AssertBool(AmbientCritter.IsAi116Type("WaterStrider")).IsTrue();
        AssertBool(AmbientCritter.IsAi116Type("GoldWaterStrider")).IsTrue();
        AssertBool(AmbientCritter.IsAi118Type("Seahorse")).IsTrue();
        AssertBool(AmbientCritter.IsAi118Type("GoldSeahorse")).IsTrue();
        AssertBool(AmbientCritter.IsAi116Type("Seahorse")).IsFalse();
        AssertInt(AmbientCritter.Ai116NpcId("WaterStrider")).IsEqual(612);
        AssertInt(AmbientCritter.Ai116NpcId("GoldWaterStrider")).IsEqual(613);
        AssertInt(AmbientCritter.Ai118NpcId("Seahorse")).IsEqual(626);
        AssertInt(AmbientCritter.Ai118NpcId("GoldSeahorse")).IsEqual(627);
        AssertFloat(AmbientCritter.Ai116GravityPxPerTickSq).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai116MaxFallPx).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai116WaterPushPx).IsEqual(0.8f);
        AssertFloat(AmbientCritter.Ai116MinRiseSpeedPx).IsEqual(-4f);
        AssertFloat(AmbientCritter.Ai116WetPushPx).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai116DampX).IsEqual(0.9f);
        AssertFloat(AmbientCritter.Ai116GroundDampX).IsEqual(0.6f);
        AssertInt(AmbientCritter.Ai116SkipNoneTimerMin).IsEqual(120);
        AssertInt(AmbientCritter.Ai116SkipNoneTimerMaxExclusive).IsEqual(241);
        AssertInt(AmbientCritter.Ai116SkipDryTimerMin).IsEqual(60);
        AssertInt(AmbientCritter.Ai116SkipDryTimerMaxExclusive).IsEqual(241);
        AssertFloat(AmbientCritter.Ai116HopSpeedPx).IsEqual(5f);
        AssertFloat(AmbientCritter.Ai116DryHopY).IsEqual(-2f);
        AssertFloat(AmbientCritter.Ai116DryHopLockTicks).IsEqual(60f);
        AssertFloat(AmbientCritter.Ai118SwimAccelPx).IsEqual(0.06f);
        AssertFloat(AmbientCritter.Ai118SwimMaxSpeedPx).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai118SwimDamp).IsEqual(0.95f);
        AssertInt(AmbientCritter.Ai118SwimTimerMin).IsEqual(450);
        AssertInt(AmbientCritter.Ai118SwimTimerMaxExclusive).IsEqual(600);
        AssertFloat(AmbientCritter.Ai118DryDampX).IsEqual(0.95f);
        AssertFloat(AmbientCritter.Ai118DryRotSpin).IsEqual(0.05f);
        AssertFloat(AmbientCritter.Ai118WetRotFactor).IsEqual(0.1f);
        AssertFloat(AmbientCritter.Ai118NearSurfacePx).IsEqual(20f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai116WaterlineAndSkitterBranchesMatchVanilla()
    {
        var noRng = new Scripted();
        // Waterline below center: vy -= .8 (clamp -4), then ai0!=0 returns
        // before timer/RNG.
        var below = S116(ai0: 1, vy: 0f, posY: 95f);
        below = AmbientCritter.StepAi116State(below,
            C116(hasLine: true, lineY: 90f), noRng.NextInt, noRng.NextDir);
        AssertFloat(below.VelocityYPx).IsEqualApprox(-0.8f, 0.00001f);
        AssertInt(noRng.Log.Count).IsEqual(0);
        var belowClamp = S116(ai0: 1, vy: -3.5f, posY: 95f);
        belowClamp = AmbientCritter.StepAi116State(belowClamp,
            C116(hasLine: true, lineY: 90f), noRng.NextInt, noRng.NextDir);
        AssertFloat(belowClamp.VelocityYPx).IsEqual(-4f);

        // Center at/above waterline: vy = min(vy, line-(center+5-1)).
        var above = S116(ai0: 1, vy: 0f, posY: 80f);
        above = AmbientCritter.StepAi116State(above,
            C116(hasLine: true, lineY: 90f), noRng.NextInt, noRng.NextDir);
        AssertFloat(above.VelocityYPx).IsEqual(0f);
        var aboveNeg = S116(ai0: 1, vy: 5f, posY: 80f);
        aboveNeg = AmbientCritter.StepAi116State(aboveNeg,
            C116(hasLine: true, lineY: 82f), noRng.NextInt, noRng.NextDir);
        // line 82 - num 84 = -2 => min(5,-2) = -2.
        AssertFloat(aboveNeg.VelocityYPx).IsEqual(-2f);

        // No line + wet: vy -= .3.
        var wetPush = S116(ai0: 1, vy: 1f);
        wetPush = AmbientCritter.StepAi116State(wetPush,
            C116(wet: true), noRng.NextInt, noRng.NextDir);
        AssertFloat(wetPush.VelocityYPx).IsEqualApprox(0.7f, 0.00001f);

        // Air dry no trigger: ai1 0->1, vx *= .9 (vy!=0 no *.6), RNG consumes
        // Next(120,241) and because !flag2 also Next(60,241), then !flag3 return.
        var air = S116(ai0: 0, ai1: 0f, vx: 2f, vy: 1f);
        var rngAir = new Scripted(ints: [200, 100]);
        air = AmbientCritter.StepAi116State(air, C116(), rngAir.NextInt,
            rngAir.NextDir);
        AssertString(string.Join(",", rngAir.Log))
            .IsEqual("I(120,241),I(60,241)");
        AssertFloat(air.Ai1).IsEqual(1f);
        AssertFloat(air.VelocityXPx).IsEqualApprox(1.8f, 0.00001f);

        // Grounded dry below threshold: vy==0 applies *.9 then *.6 = *.54,
        // both RNG calls consumed, returns because ai1 < num2.
        var groundWait = S116(ai0: 0, ai1: 0f, vx: 2f, vy: 0f);
        var rngGround = new Scripted(ints: [200, 100]);
        groundWait = AmbientCritter.StepAi116State(groundWait, C116(),
            rngGround.NextInt, rngGround.NextDir);
        AssertFloat(groundWait.VelocityXPx).IsEqualApprox(1.08f, 0.00001f);
        AssertFloat(groundWait.Ai1).IsEqual(1f);
        AssertString(string.Join(",", rngGround.Log))
            .IsEqual("I(120,241),I(60,241)");

        // Grounded dry trigger: ai1 59->60 >= num2 60; hop X=dir*5=2.5,
        // vy=0 -> -2, ai1 locked 60; consumes two ints + one direction.
        var groundJump = S116(ai0: 0, ai1: 59f, vx: 2f, vy: 0f);
        var rngJump = new Scripted(ints: [120, 60], floats: [0.5f]);
        groundJump = AmbientCritter.StepAi116State(groundJump, C116(),
            rngJump.NextInt, rngJump.NextDir);
        AssertString(string.Join(",", rngJump.Log))
            .IsEqual("I(120,241),I(60,241),D");
        AssertFloat(groundJump.VelocityXPx).IsEqual(2.5f);
        AssertFloat(groundJump.VelocityYPx).IsEqual(-2f);
        AssertFloat(groundJump.Ai1).IsEqual(60f);

        // On waterline flag=true: flag2=true consumes only Next(120,241),
        // trigger leaves vy/ai1 at zero and sets vx=dir*5=-2.
        var waterJump = S116(ai0: 0, ai1: 119f, vx: 1f, vy: 0f, posY: 80f);
        var rngWater = new Scripted(ints: [120], floats: [-0.4f]);
        waterJump = AmbientCritter.StepAi116State(waterJump,
            C116(hasLine: true, lineY: 90f), rngWater.NextInt,
            rngWater.NextDir);
        AssertString(string.Join(",", rngWater.Log)).IsEqual("I(120,241),D");
        AssertFloat(waterJump.VelocityXPx).IsEqual(-2f);
        AssertFloat(waterJump.VelocityYPx).IsEqual(0f);
        AssertFloat(waterJump.Ai1).IsEqual(0f);

        // Wet no-line trigger: wet push -> vy -.3; flag2=true (wet), only one
        // int; vx .9 then replaced with dir*5=.25*5=1.25; ai1=0, vy stays -.3.
        var wetJump = S116(ai0: 0, ai1: 119f, vx: 1f, vy: 0f);
        var rngWet = new Scripted(ints: [120], floats: [0.25f]);
        wetJump = AmbientCritter.StepAi116State(wetJump, C116(wet: true),
            rngWet.NextInt, rngWet.NextDir);
        AssertString(string.Join(",", rngWet.Log)).IsEqual("I(120,241),D");
        AssertFloat(wetJump.VelocityXPx).IsEqual(1.25f);
        AssertFloat(wetJump.VelocityYPx).IsEqualApprox(-0.3f, 0.00001f);
        AssertFloat(wetJump.Ai1).IsEqual(0f);

        // ai0 != 0 skips timer/RNG/tuning after waterline handling.
        var locked = S116(ai0: 1, ai1: 5f, vx: 2f, vy: 0f);
        var rngLocked = new Scripted();
        locked = AmbientCritter.StepAi116State(locked,
            C116(wet: true), rngLocked.NextInt, rngLocked.NextDir);
        AssertInt(rngLocked.Log.Count).IsEqual(0);
        AssertFloat(locked.Ai1).IsEqual(5f);
        AssertFloat(locked.VelocityXPx).IsEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai118DryWetSwimAndSeekBranchesMatchVanilla()
    {
        var noRng = new Scripted();
        // Dry grounded: X *= .95 then rotation += (vx+0)/2*.05 = .02375.
        var dryGround = S118(vx: 1f, vy: 0f, rotation: 0f);
        dryGround = AmbientCritter.StepAi118State(dryGround, C118(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(dryGround.VelocityXPx).IsEqual(0.95f);
        AssertFloat(dryGround.Rotation).IsEqualApprox(0.02375f, 0.00001f);
        AssertBool(dryGround.NoGravity).IsFalse();

        // Dry airborne: no X damp; rotation adds (1+1)/2*.05=.05.
        var dryAir = S118(vx: 1f, vy: 1f, rotation: 0f);
        dryAir = AmbientCritter.StepAi118State(dryAir, C118(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(dryAir.VelocityXPx).IsEqual(1f);
        AssertFloat(dryAir.Rotation).IsEqualApprox(0.05f, 0.00001f);

        // Wet timer > 0: timer 10->9, velocity*.95 both axes, rotation=vx*.1.
        var wetWait = S118(ai1: 10f, vx: 1f, vy: 0.5f);
        wetWait = AmbientCritter.StepAi118State(wetWait, C118(wet: true),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(wetWait.Ai1).IsEqual(9f);
        AssertFloat(wetWait.VelocityXPx).IsEqual(0.95f);
        AssertFloat(wetWait.VelocityYPx).IsEqual(0.475f);
        AssertFloat(wetWait.Rotation).IsEqualApprox(0.095f, 0.00001f);
        AssertBool(wetWait.NoGravity).IsTrue();

        // Wet timer <=0 slow: add angle accel .06, len <=3 keeps damping .95,
        // timer remains -1, no RNG.
        var slow = S118(ai0: 0f, ai1: 0f, vx: 0f, vy: 0f);
        slow = AmbientCritter.StepAi118State(slow, C118(wet: true),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(slow.Ai1).IsEqual(-1f);
        AssertFloat(slow.VelocityXPx).IsEqualApprox(0.057f, 0.00001f);
        AssertFloat(slow.VelocityYPx).IsEqual(0f);
        AssertFloat(slow.Ai0).IsEqual(0f);
        AssertFloat(slow.Rotation).IsEqualApprox(0.0057f, 0.00001f);

        // Wet timer <=0 fast: accel makes 3.56 -> clamp vx 3, timer
        // Next(450,600)=500, angle NextFloat*2pi=.75*2pi, rotation .3.
        var fast = S118(ai0: 0f, ai1: 0f, vx: 3.5f, vy: 0f);
        var rngFast = new Scripted(ints: [500], floats: [0.75f]);
        fast = AmbientCritter.StepAi118State(fast, C118(wet: true),
            rngFast.NextInt, rngFast.NextFloat);
        AssertString(string.Join(",", rngFast.Log)).IsEqual("I(450,600),F");
        AssertFloat(fast.VelocityXPx).IsEqual(3f);
        AssertFloat(fast.VelocityYPx).IsEqual(0f);
        AssertFloat(fast.Ai1).IsEqual(500f);
        AssertFloat(fast.Ai0).IsEqualApprox(0.75f * MathF.PI * 2f, 0.00001f);
        AssertFloat(fast.Rotation).IsEqual(0.3f);

        // Near surface flag true: angle > pi is reflected into half-plane
        // (1.5pi -> .5pi); vx clamp 3, rotation .3.
        var near = S118(ai0: 0f, ai1: 0f, vx: 3.5f, vy: 0f, posY: 100f);
        var rngNear = new Scripted(ints: [500], floats: [0.75f]);
        near = AmbientCritter.StepAi118State(near,
            C118(hasLine: true, lineY: 80f, wet: true),
            rngNear.NextInt, rngNear.NextFloat);
        AssertFloat(near.Ai0).IsEqualApprox(0.5f * MathF.PI, 0.00001f);
        AssertFloat(near.VelocityXPx).IsEqual(3f);
        AssertFloat(near.Rotation).IsEqual(0.3f);

        // Dry collideX: angle0 -> pi, velocity = toRot(pi)*length(sqrt2).
        var hitX = S118(ai0: 0f, ai1: 10f, vx: 1f, vy: 1f,
            collideX: true, rotation: 0f);
        hitX = AmbientCritter.StepAi118State(hitX, C118(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(hitX.Ai0).IsEqualApprox(MathF.PI, 0.00001f);
        AssertFloat(hitX.VelocityXPx).IsEqualApprox(-1.4142135f, 0.00001f);
        AssertFloat(hitX.VelocityYPx).IsEqualApprox(0f, 0.00001f);
        AssertFloat(hitX.Rotation).IsEqualApprox(0.05f, 0.00001f);

        // Wet collideY with flag false: flag2 true flips Y component.
        var hitY = S118(ai0: MathF.PI / 2f, ai1: 10f, vx: 1f, vy: 0f,
            collideY: true);
        hitY = AmbientCritter.StepAi118State(hitY, C118(wet: true),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(hitY.Ai1).IsEqual(9f);
        AssertFloat(hitY.Ai0).IsEqualApprox(-MathF.PI / 2f, 0.00001f);
        AssertFloat(hitY.VelocityXPx).IsEqualApprox(0f, 0.00001f);
        AssertFloat(hitY.VelocityYPx).IsEqualApprox(-0.95f, 0.00001f);
        AssertFloat(hitY.Rotation).IsEqualApprox(0.095f, 0.00001f);

        // Wet collideY near surface with velocity.Y >= 0: flag2 false -> no
        // reflection (angle unchanged).
        var held = S118(ai0: MathF.PI / 2f, ai1: 10f, vx: 1f, vy: 0f,
            collideY: true, posY: 100f);
        held = AmbientCritter.StepAi118State(held,
            C118(hasLine: true, lineY: 90f, wet: true),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(held.Ai0).IsEqualApprox(MathF.PI / 2f, 0.00001f);
        AssertFloat(held.VelocityXPx).IsEqual(0.95f);
        AssertFloat(held.VelocityYPx).IsEqual(0f);

        // Dry collideY alone never triggers reflection.
        var dryFloor = S118(ai0: MathF.PI / 2f, ai1: 10f, vx: 1f, vy: 0f,
            collideY: true);
        dryFloor = AmbientCritter.StepAi118State(dryFloor, C118(),
            noRng.NextInt, noRng.NextFloat);
        AssertFloat(dryFloor.Ai0).IsEqualApprox(MathF.PI / 2f, 0.00001f);
        AssertFloat(dryFloor.VelocityXPx).IsEqual(0.95f);
        AssertFloat(dryFloor.VelocityYPx).IsEqual(0f);
    }
}
