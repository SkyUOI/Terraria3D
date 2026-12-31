using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI115-LADYBUGS: pure vanilla AI_115 ladybug/gold ladybug/stinkbug
/// timers, mode switching, steering, scans, liquid seek and wall bounce.
/// </summary>
[TestSuite]
public partial class Ai115LadyBugTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        private readonly Queue<float> _floats;
        private readonly Queue<float> _dirs;
        public List<string> Log { get; } = [];
        public Scripted(int[]? ints = null, float[]? floats = null,
            float[]? dirs = null)
        {
            _ints = new Queue<int>(ints ?? []);
            _floats = new Queue<float>(floats ?? []);
            _dirs = new Queue<float>(dirs ?? []);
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
        public float NextDirection()
        {
            Log.Add("D");
            return _dirs.Count > 0 ? _dirs.Dequeue() : 0f;
        }
    }

    private static AmbientCritter.Ai115State State(
        float angle = 0f, float scale = 0.8f, int mode = 0,
        int localAi0 = 100, int direction = 1, float vx = 0f, float vy = 0f,
        bool collideX = false, float posX = 100f, float posY = 100f)
    {
        return new AmbientCritter.Ai115State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = angle,
            Ai1 = scale,
            Ai2 = mode,
            LocalAi0 = localAi0,
            Direction = direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
            CollideX = collideX,
        };
    }

    private static AmbientCritter.Ai115Context Ctx(
        bool targetValid = true, float targetX = 300f, float targetY = 100f,
        float distance = 200f, float wind = 0f, int blocked4 = 0,
        bool blocked30 = true, bool aheadLiquid = false)
    {
        return new AmbientCritter.Ai115Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetX,
            TargetCenterYPx = targetY,
            TargetDistancePx = distance,
            WindSpeedTarget = wind,
            DownBlocked4SolidLiquid = blocked4,
            DownBlocked30SolidLiquid = blocked30,
            AheadLiquid4 = aheadLiquid,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai115ProfilesAndConstantsMatchVanilla()
    {
        AssertBool(AmbientCritter.IsAi115Type("LadyBug")).IsTrue();
        AssertBool(AmbientCritter.IsAi115Type("GoldLadyBug")).IsTrue();
        AssertBool(AmbientCritter.IsAi115Type("Stinkbug")).IsTrue();
        AssertBool(AmbientCritter.IsAi115Type("Butterfly")).IsFalse();
        AssertInt(AmbientCritter.Ai115NpcId("LadyBug")).IsEqual(604);
        AssertInt(AmbientCritter.Ai115NpcId("GoldLadyBug")).IsEqual(605);
        AssertInt(AmbientCritter.Ai115NpcId("Stinkbug")).IsEqual(669);
        AssertFloat(AmbientCritter.Ai115ScaleBase).IsEqual(0.7f);
        AssertFloat(AmbientCritter.Ai115ScaleSpan).IsEqual(0.2f);
        AssertInt(AmbientCritter.Ai115TimerMin).IsEqual(60);
        AssertInt(AmbientCritter.Ai115TimerMaxExclusive).IsEqual(181);
        AssertFloat(AmbientCritter.Ai115FarDistancePx).IsEqual(700f);
        AssertFloat(AmbientCritter.Ai115WindScale).IsEqual(0.8f);
        AssertFloat(AmbientCritter.Ai115FlightLerp).IsEqual(0.0125f);
        AssertFloat(AmbientCritter.Ai115GroundLerp).IsEqual(0.05f);
        AssertFloat(AmbientCritter.Ai115FallLerp).IsEqual(0.005f);
        AssertFloat(AmbientCritter.Ai115GroundYStep).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai115FallTargetPx).IsEqual(2f);
        var initial = AmbientCritter.InitialAi115State(10f, 20f);
        AssertInt(initial.Direction).IsEqual(1);
        AssertFloat(initial.Ai0).IsEqual(0f);
        AssertFloat(initial.Ai1).IsEqual(0f);
        AssertInt(initial.Ai2).IsEqual(0);
        AssertInt(initial.LocalAi0).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai115FirstTickScaleTimerToggleAndNoToggleMatchVanilla()
    {
        // Mode 0 -> 1 toggle on Next(5)==0: scale F .5 => .8, timer
        // I(60,181)=120, I(0,5)=0, inner ai2==0 sets mode1/angle0, then
        // unconditional NextFloat .25 => angle pi/2. Mode1 ground branch:
        // vx=0.05, vy=0.2, direction +1.
        var state = AmbientCritter.InitialAi115State(100f, 100f);
        var rng = new Scripted(ints: [120, 0], floats: [0.5f, 0.25f]);
        state = AmbientCritter.StepAi115State(state, Ctx(),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertString(string.Join(",", rng.Log)).IsEqual("F,I(60,181),I(0,5),F");
        AssertFloat(state.Ai1).IsEqualApprox(0.8f, 0.00001f);
        AssertInt(state.LocalAi0).IsEqual(120);
        AssertInt(state.Ai2).IsEqual(1);
        AssertFloat(state.Ai0).IsEqualApprox(MathF.PI / 2f, 0.00001f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.05f, 0.00001f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0.2f, 0.00001f);
        AssertInt(state.Direction).IsEqual(1);

        // No toggle (Next(5) != 0): mode stays 0, angle0, flight target
        // (cos0,sin0) + wind 0 -> Lerp .0125 gives vx .0125, vy 0.
        var flight = AmbientCritter.InitialAi115State(100f, 100f);
        var rng2 = new Scripted(ints: [90, 1], floats: [0.5f, 0.0f]);
        flight = AmbientCritter.StepAi115State(flight, Ctx(),
            rng2.NextInt, rng2.NextFloat, rng2.NextDirection);
        AssertString(string.Join(",", rng2.Log)).IsEqual("F,I(60,181),I(0,5),F");
        AssertFloat(flight.Ai1).IsEqualApprox(0.8f, 0.00001f);
        AssertInt(flight.LocalAi0).IsEqual(90);
        AssertInt(flight.Ai2).IsEqual(0);
        AssertFloat(flight.Ai0).IsEqual(0f);
        AssertFloat(flight.VelocityXPx).IsEqualApprox(0.0125f, 0.00001f);
        AssertFloat(flight.VelocityYPx).IsEqual(0f);
        AssertInt(flight.Direction).IsEqual(1);

        // Existing scale is never rerolled (only timer RNG consumed).
        var scaled = State(scale: 0.85f, localAi0: 10, mode: 0);
        var rng3 = new Scripted();
        scaled = AmbientCritter.StepAi115State(scaled, Ctx(),
            rng3.NextInt, rng3.NextFloat, rng3.NextDirection);
        AssertInt(rng3.Log.Count).IsEqual(0);
        AssertFloat(scaled.Ai1).IsEqual(0.85f);
        AssertInt(scaled.LocalAi0).IsEqual(9);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai115TimerMode1To0NestedAndUnconditionalFarAimMatchVanilla()
    {
        // localAI0 1 -> timer reset 80, Next(5)==0 while ai2==1: inner
        // TargetClosest left, mode0, NextFloat .1, far >700 consumes
        // nextDirection .5 => angleTo(pi)+.15. Then unconditional NextFloat
        // .25 => pi/2 overwritten by far aim pi + (-.5*.3)=2.99159.
        var state = State(angle: 0f, mode: 1, localAi0: 1,
            direction: 1, vx: 0f, vy: 0f, posX: 100f, posY: 100f);
        var rng = new Scripted(ints: [80, 0],
            floats: [0.1f, 0.25f], dirs: [0.5f, -0.5f]);
        var ctx = Ctx(targetX: -800f, targetY: 100f, distance: 900f);
        state = AmbientCritter.StepAi115State(state, ctx,
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertString(string.Join(",", rng.Log))
            .IsEqual("I(60,181),I(0,5),F,D,F,D");
        AssertInt(state.Ai2).IsEqual(0);
        AssertInt(state.LocalAi0).IsEqual(80);
        float targetAngle = MathF.PI - 0.15f;
        AssertFloat(state.Ai0).IsEqualApprox(targetAngle, 0.0001f);
        // Mode0 steering uses the new far angle for velocity; velocity
        // becomes positive Y, DownBlocked4=0 so angle is not toggled.
        float wantVx = MathF.Cos(targetAngle) * 0.0125f;
        float wantVy = MathF.Sin(targetAngle) * 0.0125f;
        AssertFloat(state.VelocityXPx).IsEqualApprox(wantVx, 0.0001f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(wantVy, 0.0001f);
        AssertInt(state.Direction).IsEqual(-1);

        // Mode0 timer without toggle but far target: unconditional NextFloat
        // then far nextDirection. Target at +800 (angle 0), dir .5 => .15.
        var far = State(angle: 0f, mode: 0, localAi0: 1,
            direction: 1, vx: 0f, vy: 0f, posX: 100f, posY: 100f);
        var rng2 = new Scripted(ints: [70, 1], floats: [0.25f], dirs: [0.5f]);
        far = AmbientCritter.StepAi115State(far,
            Ctx(targetX: 900f, targetY: 100f, distance: 800f),
            rng2.NextInt, rng2.NextFloat, rng2.NextDirection);
        AssertString(string.Join(",", rng2.Log))
            .IsEqual("I(60,181),I(0,5),F,D");
        AssertInt(far.Ai2).IsEqual(0);
        AssertFloat(far.Ai0).IsEqualApprox(0.15f, 0.00001f);
        AssertInt(far.Direction).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai115Mode0WindScansAndCollideXMatchVanilla()
    {
        var rng = new Scripted();
        // Wind drift 0.5*0.8=0.4 X; angle1; velocity Lerp .0125.
        var wind = State(angle: 1f, localAi0: 100);
        float targetVx = MathF.Cos(1f) + 0.4f;
        float targetVy = MathF.Sin(1f);
        wind = AmbientCritter.StepAi115State(wind, Ctx(wind: 0.5f),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(wind.VelocityXPx).IsEqualApprox(targetVx * 0.0125f, 0.0001f);
        AssertFloat(wind.VelocityYPx).IsEqualApprox(targetVy * 0.0125f, 0.0001f);
        AssertFloat(wind.Ai0).IsEqual(1f);

        // Two downward solid/liquid hits toggle angle twice (back to 1.0)
        // and damp velocity.Y .9 twice.
        var down2 = State(angle: 1f, localAi0: 100);
        down2 = AmbientCritter.StepAi115State(down2, Ctx(blocked4: 2),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(down2.Ai0).IsEqual(1f);
        AssertFloat(down2.VelocityYPx).IsEqualApprox(targetVy * 0.0125f * 0.81f, 0.0001f);
        AssertFloat(down2.VelocityXPx).IsEqualApprox(MathF.Cos(1f) * 0.0125f, 0.0001f);

        // One hit flips angle to -1 and damps .9 once.
        var down1 = State(angle: 1f, localAi0: 100);
        down1 = AmbientCritter.StepAi115State(down1, Ctx(blocked4: 1),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(down1.Ai0).IsEqual(-1f);
        AssertFloat(down1.VelocityYPx).IsEqualApprox(targetVy * 0.0125f * 0.9f, 0.0001f);

        // Upward velocity with no support in 30 rows flips angle to +1 and
        // damps velocity.Y .9 (starting angle -1 -> target sin=-.84147).
        var up = State(angle: -1f, localAi0: 100);
        up = AmbientCritter.StepAi115State(up, Ctx(blocked30: false),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(up.Ai0).IsEqual(1f);
        AssertFloat(up.VelocityYPx).IsEqualApprox(
            MathF.Sin(-1f) * 0.0125f * 0.9f, 0.0001f);
        AssertFloat(up.VelocityXPx).IsEqualApprox(
            MathF.Cos(-1f) * 0.0125f, 0.0001f);

        // With support in 30 rows upward angle/velocity remain.
        var upHeld = State(angle: -1f, localAi0: 100);
        upHeld = AmbientCritter.StepAi115State(upHeld, Ctx(blocked30: true),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(upHeld.Ai0).IsEqual(-1f);
        AssertFloat(upHeld.VelocityYPx).IsEqualApprox(
            MathF.Sin(-1f) * 0.0125f, 0.0001f);

        // collideX: angle = -angle + pi, velocity.X *= -0.2 after Lerp.
        var hit = State(angle: 1f, localAi0: 100, vx: 1f,
            collideX: true);
        hit = AmbientCritter.StepAi115State(hit, Ctx(),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        float preBounceVx = 1f + (MathF.Cos(1f) - 1f) * 0.0125f;
        AssertFloat(hit.Ai0).IsEqualApprox(-1f + MathF.PI, 0.00001f);
        AssertFloat(hit.VelocityXPx).IsEqualApprox(preBounceVx * -0.2f, 0.0001f);
        AssertInt(hit.Direction).IsEqual(-1);
        AssertBool(hit.CollideX).IsFalse();

        // No downward hit with angle -1 keeps velocity.Y negative; support
        // check false toggles etc. already covered.
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai115Mode1LiquidSeekFallAndGroundMovementMatchVanilla()
    {
        var rng = new Scripted();
        // Airborne mode1: X *= .98, Y Lerps toward 2 by .005.
        var fall = State(mode: 1, angle: 0f, localAi0: 100,
            vx: 1f, vy: 1f);
        fall = AmbientCritter.StepAi115State(fall, Ctx(),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(fall.VelocityXPx).IsEqualApprox(0.98f, 0.00001f);
        AssertFloat(fall.VelocityYPx).IsEqualApprox(1.005f, 0.00001f);
        AssertInt(fall.Ai2).IsEqual(1);
        AssertInt(fall.Direction).IsEqual(1);

        // Liquid ahead while moving down: TargetClosest (right target),
        // velocity.Y=-1, mode0, angle = NextFloat*(pi/4)-pi/2. Return
        // before direction update so velocity.X=0 keeps direction +1.
        var liquid = State(mode: 1, angle: 0f, localAi0: 100,
            direction: -1, vx: 0f, vy: 1f, posX: 100f, posY: 100f);
        var rngLiq = new Scripted(floats: [0.5f]);
        liquid = AmbientCritter.StepAi115State(liquid,
            Ctx(targetX: 200f, targetY: 100f, distance: 100f,
                aheadLiquid: true),
            rngLiq.NextInt, rngLiq.NextFloat, rngLiq.NextDirection);
        AssertString(string.Join(",", rngLiq.Log)).IsEqual("F");
        AssertFloat(liquid.VelocityYPx).IsEqual(-1f);
        AssertInt(liquid.Ai2).IsEqual(0);
        AssertFloat(liquid.Ai0).IsEqualApprox(MathF.PI / 8f - MathF.PI / 2f, 0.00001f);
        AssertInt(liquid.Direction).IsEqual(1);
        AssertFloat(liquid.VelocityXPx).IsEqual(0f);

        // Liquid seek with far target: NextFloat then nextDirection far aim.
        var farLiquid = State(mode: 1, angle: 0f, localAi0: 100,
            direction: 1, vx: 0f, vy: 2f, posX: 100f, posY: 100f);
        var rngFar = new Scripted(floats: [0.5f], dirs: [0.5f]);
        farLiquid = AmbientCritter.StepAi115State(farLiquid,
            Ctx(targetX: 1000f, targetY: 100f, distance: 900f,
                aheadLiquid: true),
            rngFar.NextInt, rngFar.NextFloat, rngFar.NextDirection);
        AssertString(string.Join(",", rngFar.Log)).IsEqual("F,D");
        AssertFloat(farLiquid.Ai0).IsEqualApprox(0.15f, 0.00001f);

        // Ground mode1: Lerp toward UnitX*direction .05, then Y += .2.
        var ground = State(mode: 1, angle: 0f, localAi0: 100,
            direction: 1, vx: 0f, vy: 0f);
        ground = AmbientCritter.StepAi115State(ground, Ctx(),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(ground.VelocityXPx).IsEqualApprox(0.05f, 0.00001f);
        AssertFloat(ground.VelocityYPx).IsEqualApprox(0.2f, 0.00001f);
        AssertInt(ground.Direction).IsEqual(1);

        // Ground + collideX: direction flips, velocity.X *= -.2, then final
        // direction is overwritten from negative velocity.X (-1).
        var groundHit = State(mode: 1, angle: 0f, localAi0: 100,
            direction: 1, vx: 0f, vy: 0f, collideX: true);
        groundHit = AmbientCritter.StepAi115State(groundHit, Ctx(),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(groundHit.VelocityXPx).IsEqualApprox(-0.01f, 0.00001f);
        AssertFloat(groundHit.VelocityYPx).IsEqualApprox(0.2f, 0.00001f);
        AssertInt(groundHit.Direction).IsEqual(-1);
        AssertBool(groundHit.CollideX).IsFalse();

        // Ground mode1 with negative direction lerps toward -1.
        var groundLeft = State(mode: 1, angle: 0f, localAi0: 100,
            direction: -1, vx: 0f, vy: 0f);
        groundLeft = AmbientCritter.StepAi115State(groundLeft, Ctx(),
            rng.NextInt, rng.NextFloat, rng.NextDirection);
        AssertFloat(groundLeft.VelocityXPx).IsEqualApprox(-0.05f, 0.00001f);
        AssertInt(groundLeft.Direction).IsEqual(-1);
    }
}
