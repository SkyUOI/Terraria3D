using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI103-SANDSHARK-SWIM-LEAP: pure vanilla AI_103 Sand Shark tests
/// (outside-sand fall/ground slide, sand swim bob/bounce, leap probe and
/// cooldown rules).
/// </summary>
[TestSuite]
public partial class Ai103SandSharkTests
{
    private static Enemy.Ai103SandSharkState Step(Enemy.Ai103SandSharkState state,
        Enemy.Ai103SandSharkContext ctx) =>
        Enemy.StepAi103SandSharkState(state, ctx);

    private static Enemy.Ai103SandSharkContext Ctx(Vector3 player, Vector3 self = default) => new()
    {
        TargetAvailable = true,
        SelfCenterPx = self,
        PlayerCenterPx = player,
        LeapDistancePx = 400f,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void OutsideSandGravityGroundSlideAndInitialFacing()
    {
        // First tick outside sand from rest: +0.1 X ground accel, -0.3 Y-up gravity.
        var state = new Enemy.Ai103SandSharkState { Direction = 1, DirectionY = 1 };
        state = Step(state, Ctx(new Vector3(300f, 0f, 0f)));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.1f, 0.0002f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0002f);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Rotation).IsEqualApprox(0.03f, 0.0002f);

        // Gravity clamps at -10 and rotation clamps at +0.2.
        var falling = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(0f, -10f, 0f),
        };
        falling = Step(falling, Ctx(new Vector3(300f, 0f, 0f)));
        AssertFloat(falling.VelocityPx.Y).IsEqual(-10f);
        AssertFloat(falling.VelocityPx.X).IsEqual(0f);
        AssertFloat(falling.Rotation).IsEqual(0.2f);

        // On floor with ChasesPlayer=true: TargetClosest flips direction, accel .1.
        var ground = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(1f, 0f, 0f),
        };
        var groundCtx = Ctx(new Vector3(-100f, 0f, 0f));
        groundCtx.ChasesPlayer = true;
        ground = Step(ground, groundCtx);
        AssertInt(ground.Direction).IsEqual(-1);
        AssertInt(ground.DirectionY).IsEqual(1);
        AssertFloat(ground.VelocityPx.X).IsEqualApprox(0.9f, 0.0002f);
        AssertFloat(ground.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0002f);

        // Over ground max 1 damp *0.95: 1 + 0.1 = 1.1 -> 1.045.
        var overGround = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(1f, 0f, 0f),
        };
        var overCtx = Ctx(new Vector3(100f, 0f, 0f));
        overCtx.ChasesPlayer = true;
        overGround = Step(overGround, overCtx);
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(1.045f, 0.0003f);

        // Direction 0 initially calls TargetClosest; player above => DirectionY -1.
        var init = new Enemy.Ai103SandSharkState();
        init = Step(init, Ctx(new Vector3(100f, 50f, 0f)));
        AssertInt(init.Direction).IsEqual(1);
        AssertInt(init.DirectionY).IsEqual(-1);
        AssertFloat(init.VelocityPx.X).IsEqualApprox(0.1f, 0.0002f);
        AssertFloat(init.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0002f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SandSwimBobFlag124DampingAndCollisionBounce()
    {
        // In sand, no chase, flag124 false: 0.1 swim accel, ai0=1, -0.01 Y bob.
        var swim = new Enemy.Ai103SandSharkState { Direction = 1, DirectionY = 1 };
        var swimCtx = Ctx(new Vector3(500f, 0f, 0f));
        swimCtx.InSandOrWet = true;
        swim = Step(swim, swimCtx);
        AssertFloat(swim.Ai1).IsEqual(0f);
        AssertFloat(swim.Ai2).IsEqual(1f);
        AssertFloat(swim.Ai0).IsEqual(1f);
        AssertFloat(swim.VelocityPx.X).IsEqualApprox(0.1f, 0.0002f);
        AssertFloat(swim.VelocityPx.Y).IsEqualApprox(-0.01f, 0.0002f);

        // flag124 sand above: ai1=1 and ai0=-1 starts upward +0.01 Y bob.
        var above = new Enemy.Ai103SandSharkState { Direction = 1, DirectionY = 1 };
        var aboveCtx = Ctx(new Vector3(500f, 0f, 0f));
        aboveCtx.InSandOrWet = true;
        aboveCtx.SandAboveProbe = true;
        above = Step(above, aboveCtx);
        AssertFloat(above.Ai1).IsEqual(1f);
        AssertFloat(above.Ai0).IsEqual(-1f);
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(0.01f, 0.0002f);

        // ai0=1 bob flips to -1 when Y goes below -0.06.
        var flipDown = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai0 = 1f,
            VelocityPx = new Vector3(0f, -0.055f, 0f),
        };
        var flipCtx = Ctx(new Vector3(500f, 0f, 0f));
        flipCtx.InSandOrWet = true;
        flipDown = Step(flipDown, flipCtx);
        AssertFloat(flipDown.VelocityPx.Y).IsEqualApprox(-0.065f, 0.0002f);
        AssertFloat(flipDown.Ai0).IsEqual(-1f);

        // ai0=-1 bob flips to +1 when Y goes above +0.06.
        var flipUp = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai0 = -1f,
            VelocityPx = new Vector3(0f, 0.055f, 0f),
        };
        var flipUpCtx = Ctx(new Vector3(500f, 0f, 0f));
        flipUpCtx.InSandOrWet = true;
        flipUpCtx.SandAboveProbe = true;
        flipUp = Step(flipUp, flipUpCtx);
        AssertFloat(flipUp.VelocityPx.Y).IsEqualApprox(0.065f, 0.0002f);
        AssertFloat(flipUp.Ai0).IsEqual(1f);

        // Vertical over 0.4 damp *0.95: 0.5 + 0.01 = 0.51 -> 0.4845.
        var dampY = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(0f, 0.5f, 0f),
        };
        var dampCtx = Ctx(new Vector3(500f, 0f, 0f));
        dampCtx.InSandOrWet = true;
        dampCtx.SandAboveProbe = true;
        dampY = Step(dampY, dampCtx);
        AssertFloat(dampY.VelocityPx.Y).IsEqualApprox(0.4845f, 0.0003f);
        AssertFloat(dampY.Ai0).IsEqual(1f);

        // Horizontal over 6 damp *0.95: 6 + 0.1 = 6.1 -> 5.795.
        var dampX = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            VelocityPx = new Vector3(6f, 0f, 0f),
        };
        var dampXCtx = Ctx(new Vector3(500f, 0f, 0f));
        dampXCtx.InSandOrWet = true;
        dampX = Step(dampX, dampXCtx);
        AssertFloat(dampX.VelocityPx.X).IsEqualApprox(5.795f, 0.0005f);

        // Collision bounce X/Y: vel *= -1, direction flips, then accel/bob/damp applies.
        var bounce = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = 30f,
            VelocityPx = new Vector3(1f, 1f, 0f),
        };
        var bounceCtx = Ctx(new Vector3(500f, 0f, 0f));
        bounceCtx.InSandOrWet = true;
        bounceCtx.CollideX = true;
        bounceCtx.CollideY = true;
        bounce = Step(bounce, bounceCtx);
        AssertInt(bounce.Direction).IsEqual(-1);
        AssertInt(bounce.DirectionY).IsEqual(1);
        AssertFloat(bounce.Ai0).IsEqual(-1f);
        AssertFloat(bounce.VelocityPx.X).IsEqualApprox(-1.1f, 0.0003f);
        AssertFloat(bounce.VelocityPx.Y).IsEqualApprox(-0.9595f, 0.0005f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LeapProbeThresholdsAi2CooldownAndLocalAi0()
    {
        Vector3 capturedProbe = Vector3.Zero;
        int probeCalls = 0;
        var leapCtx = new Enemy.Ai103SandSharkContext
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = new Vector3(300f, 0f, 0f),
            InSandOrWet = true,
            ChasesPlayer = true,
            LeapDistancePx = 400f,
            ProbeAheadSandOrWet = probe =>
            {
                probeCalls++;
                capturedProbe = probe;
                return false;
            },
        };
        var leap = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = 29f,
            LocalAi0 = 0f,
        };
        leap = Step(leap, leapCtx);
        Vector3 expectedBoost = new Vector3(0.15f, -0.15f, 0f);
        Vector3 expectedProbe = expectedBoost.Normalized() * Enemy.Ai103ProbeRadiusPx +
            expectedBoost;
        AssertInt(probeCalls).IsEqual(1);
        AssertFloat(capturedProbe.X).IsEqualApprox(expectedProbe.X, 0.001f);
        AssertFloat(capturedProbe.Y).IsEqualApprox(expectedProbe.Y, 0.001f);
        AssertBool(leap.PlayLeapSound).IsTrue();
        AssertBool(leap.LeapTriggered).IsTrue();
        AssertFloat(leap.LocalAi0).IsEqual(-1f);
        AssertFloat(leap.Ai2).IsEqual(-30f);
        Vector3 expectedLeap = new Vector3(300f, 80f, 0f).Normalized() * 12f;
        AssertFloat(leap.VelocityPx.X).IsEqualApprox(expectedLeap.X, 0.002f);
        AssertFloat(leap.VelocityPx.Y).IsEqualApprox(expectedLeap.Y, 0.002f);

        // Second leap while localAI0=-1 resets ai2 again but does not replay sound.
        var second = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = -30f,
            LocalAi0 = -1f,
        };
        second = Step(second, leapCtx);
        AssertBool(second.PlayLeapSound).IsFalse();
        AssertBool(second.LeapTriggered).IsTrue();
        AssertFloat(second.Ai2).IsEqual(-30f);
        AssertFloat(second.LocalAi0).IsEqual(-1f);

        // Probe hits sand/water ahead: no leap, keeps boosted velocity, ai2=30.
        var blockedCtx = leapCtx;
        blockedCtx.ProbeAheadSandOrWet = _ => true;
        var blocked = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = 29f,
            LocalAi0 = 0f,
        };
        blocked = Step(blocked, blockedCtx);
        AssertBool(blocked.LeapTriggered).IsFalse();
        AssertBool(blocked.PlayLeapSound).IsFalse();
        AssertFloat(blocked.Ai2).IsEqual(30f);
        AssertFloat(blocked.LocalAi0).IsEqual(0f);
        AssertFloat(blocked.VelocityPx.X).IsEqualApprox(0.15f, 0.0003f);
        AssertFloat(blocked.VelocityPx.Y).IsEqualApprox(-0.15f, 0.0003f);

        // Player beyond 400 px does not trigger leap.
        var farCtx = leapCtx;
        farCtx.PlayerCenterPx = new Vector3(500f, 0f, 0f);
        var far = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = 29f,
            LocalAi0 = 0f,
        };
        far = Step(far, farCtx);
        AssertBool(far.LeapTriggered).IsFalse();
        AssertFloat(far.Ai2).IsEqual(30f);

        // ai2=0 increments to 1 and does not meet >=30 or <0.
        var cooldown = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = 0f,
            LocalAi0 = 0f,
        };
        cooldown = Step(cooldown, leapCtx);
        AssertBool(cooldown.LeapTriggered).IsFalse();
        AssertFloat(cooldown.Ai2).IsEqual(1f);

        // ai2=-2 increments to -1 (<0) and can leap; ai2=-1 increments to 0 (cannot).
        var negTwo = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = -2f,
            LocalAi0 = 0f,
        };
        negTwo = Step(negTwo, leapCtx);
        AssertBool(negTwo.LeapTriggered).IsTrue();
        var negOne = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            Ai2 = -1f,
            LocalAi0 = 0f,
        };
        negOne = Step(negOne, leapCtx);
        AssertBool(negOne.LeapTriggered).IsFalse();

        // Leaving sand converts localAI0=-1 -> 20 then decrements to 19; 20 outside ticks reach 0.
        var leave = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            LocalAi0 = -1f,
            Ai2 = 30f,
        };
        var outsideCtx = Ctx(new Vector3(300f, 0f, 0f));
        leave = Step(leave, outsideCtx);
        AssertFloat(leave.LocalAi0).IsEqual(19f);
        for (int i = 0; i < 19; i++)
            leave = Step(leave, outsideCtx);
        AssertFloat(leave.LocalAi0).IsEqual(0f);

        // Remaining in sand leaves localAI0=-1 untouched; ai2 caps at 30 and increments from -30.
        var stillSandCtx = Ctx(new Vector3(500f, 0f, 0f));
        stillSandCtx.InSandOrWet = true;
        var stillSand = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            LocalAi0 = -1f,
            Ai2 = 30f,
        };
        stillSand = Step(stillSand, stillSandCtx);
        AssertFloat(stillSand.LocalAi0).IsEqual(-1f);
        AssertFloat(stillSand.Ai2).IsEqual(30f);
        var negativeAi2 = new Enemy.Ai103SandSharkState
        {
            Direction = 1,
            DirectionY = 1,
            LocalAi0 = 0f,
            Ai2 = -30f,
        };
        negativeAi2 = Step(negativeAi2, stillSandCtx);
        AssertFloat(negativeAi2.Ai2).IsEqual(-29f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SandSoundDelayCountdownAndClampMatchVanilla()
    {
        // Vanilla AI_103 34285-34295: while in sand/wet with soundDelay==0,
        // play legacy (15,4) and set soundDelay = clamp(dist/40, 10..20).
        var farCtx = Ctx(new Vector3(900f, 0f, 0f));
        farCtx.InSandOrWet = true;
        var far = new Enemy.Ai103SandSharkState { Direction = 1, DirectionY = 1 };
        far = Step(far, farCtx);
        AssertBool(far.PlaySandSound).IsTrue();
        AssertInt(far.SoundDelay).IsEqual(20);

        // Next tick decrements before the check; no retrigger until zero.
        far = Step(far, farCtx);
        AssertBool(far.PlaySandSound).IsFalse();
        AssertInt(far.SoundDelay).IsEqual(19);

        // Near player: 120 / 40 = 3 -> clamped to minimum 10.
        var nearCtx = Ctx(new Vector3(120f, 0f, 0f));
        nearCtx.InSandOrWet = true;
        var near = new Enemy.Ai103SandSharkState { Direction = 1, DirectionY = 1 };
        near = Step(near, nearCtx);
        AssertBool(near.PlaySandSound).IsTrue();
        AssertInt(near.SoundDelay).IsEqual(10);
        for (int i = 0; i < 9; i++)
        {
            near = Step(near, nearCtx);
            AssertBool(near.PlaySandSound).IsFalse();
        }
        AssertInt(near.SoundDelay).IsEqual(1);
        near = Step(near, nearCtx);
        AssertBool(near.PlaySandSound).IsTrue();
        AssertInt(near.SoundDelay).IsEqual(10);

        // Outside sand: no sound trigger even when soundDelay is 0.
        var dryCtx = Ctx(new Vector3(120f, 0f, 0f));
        var dry = new Enemy.Ai103SandSharkState { Direction = 1, DirectionY = 1 };
        dry = Step(dry, dryCtx);
        AssertBool(dry.PlaySandSound).IsFalse();
        AssertInt(dry.SoundDelay).IsEqual(0);
    }
}
