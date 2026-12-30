using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI113-WINDY-BALLOON: pure tests for vanilla AI_113 Windy Balloon
/// (NPC 594) and its negative BlueSlime-family tethered variants.
/// </summary>
[TestSuite]
public partial class Ai113WindyBalloonTests
{
    private static Enemy.Ai113WindyBalloonContext Ctx() => new()
    {
        TargetValid = true,
        SlavePresent = true,
        CanHit = false,
        WindSpeedTarget = 0f,
        InitialColorIndex = 1,
        InitialSlaveScale = 1f,
        SelfCenterPx = Vector3.Zero,
        PlayerCenterPx = new Vector3(100f, 0f, 0f),
        PlayerQuarterPx = new Vector3(100f, 10.5f, 0f),
        AheadClear = true,
    };

    private static Enemy.Ai113WindyBalloonState Base() => new()
    {
        LocalAi0 = 1f,
        Ai1 = 1f,
        Ai2 = 1f,
        Direction = 1,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void VariantRollsScalesStatsAndSlaveOffsets()
    {
        AssertInt(Enemy.ResolveAi113SlaveVariant(0, 0, 0)).IsEqual(-4);
        AssertInt(Enemy.ResolveAi113SlaveVariant(1, 0, 0)).IsEqual(-7);
        AssertInt(Enemy.ResolveAi113SlaveVariant(1, 1, 0)).IsEqual(-3);
        AssertInt(Enemy.ResolveAi113SlaveVariant(1, 1, 1)).IsEqual(0);
        AssertInt(Enemy.ResolveAi113SlaveVariant(179, 9, 2)).IsEqual(0);

        AssertFloat(Enemy.Ai113SlaveScale(-4)).IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(Enemy.Ai113SlaveScale(-7)).IsEqualApprox(1.2f, 0.0001f);
        AssertFloat(Enemy.Ai113SlaveScale(-3)).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(Enemy.Ai113SlaveScale(0)).IsEqual(1f);

        AssertInt(Enemy.Ai113SlaveLifeMax(-4)).IsEqual(150);
        AssertInt(Enemy.Ai113SlaveDefense(-4)).IsEqual(5);
        AssertInt(Enemy.Ai113SlaveContactDamage(-4)).IsEqual(5);
        AssertInt(Enemy.Ai113SlaveLifeMax(-7)).IsEqual(40);
        AssertInt(Enemy.Ai113SlaveDefense(-7)).IsEqual(6);
        AssertInt(Enemy.Ai113SlaveContactDamage(-7)).IsEqual(12);
        AssertInt(Enemy.Ai113SlaveLifeMax(-3)).IsEqual(14);
        AssertInt(Enemy.Ai113SlaveDefense(-3)).IsEqual(0);
        AssertInt(Enemy.Ai113SlaveContactDamage(-3)).IsEqual(6);
        AssertInt(Enemy.Ai113SlaveLifeMax(0)).IsEqual(25);
        AssertInt(Enemy.Ai113SlaveDefense(0)).IsEqual(2);
        AssertInt(Enemy.Ai113SlaveContactDamage(0)).IsEqual(7);

        AssertFloat(Enemy.Ai113SlaveKnockbackResistance(-7))
            .IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(Enemy.Ai113SlaveCenterOffsetYPx(1f))
            .IsEqualApprox(-58f, 0.0001f);
        AssertFloat(Enemy.Ai113SlaveCenterOffsetYPx(0.6f))
            .IsEqualApprox(-31.6f, 0.0001f);
        AssertFloat(Enemy.Ai113SlaveCenterOffsetYPx(1.2f))
            .IsEqualApprox(-71.2f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void InitializeDirectionColorAndRotation()
    {
        var ctx = Ctx();
        ctx.PlayerCenterPx = new Vector3(-100f, 0f, 0f);
        ctx.InitialColorIndex = 4;
        ctx.InitialSlaveScale = 0.6f;
        var state = new Enemy.Ai113WindyBalloonState
        {
            LocalAi0 = 0f,
            Direction = 1,
        };
        state = Enemy.StepAi113WindyBalloonState(state, ctx);
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertFloat(state.Ai1).IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(state.Ai2).IsEqual(4f);
        AssertInt(state.Direction).IsEqual(-1);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.01f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.05f, 0.0001f);
        AssertFloat(state.Rotation).IsEqual(0f);

        var rotateCtx = Ctx();
        rotateCtx.WindSpeedTarget = 1f;
        var rotate = Base();
        rotate.VelocityPx = new Vector3(2f, 0f, 0f);
        rotate = Enemy.StepAi113WindyBalloonState(rotate, rotateCtx);
        AssertFloat(rotate.Rotation).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(rotate.VelocityPx.X).IsEqualApprox(2.01f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HorizontalSteeringCounterSteerAndWindCap()
    {
        var ctx = Ctx();
        var counter = Base();
        counter.VelocityPx = new Vector3(-1f, 0f, 0f);
        counter = Enemy.StepAi113WindyBalloonState(counter, ctx);
        AssertFloat(counter.VelocityPx.X).IsEqualApprox(-0.94f, 0.0001f);

        var overSame = Base();
        overSame.VelocityPx = new Vector3(3f, 0f, 0f);
        overSame = Enemy.StepAi113WindyBalloonState(overSame, ctx);
        AssertFloat(overSame.VelocityPx.X).IsEqual(3f);

        var windCtx = Ctx();
        windCtx.WindSpeedTarget = 1.5f;
        var wind = Base();
        wind.VelocityPx = new Vector3(4f, 0f, 0f);
        wind = Enemy.StepAi113WindyBalloonState(wind, windCtx);
        AssertFloat(wind.VelocityPx.X).IsEqualApprox(4.01f, 0.0001f);

        var tooFast = Base();
        tooFast.Direction = -1;
        tooFast.VelocityPx = new Vector3(2.5f, 0f, 0f);
        tooFast = Enemy.StepAi113WindyBalloonState(tooFast, ctx);
        AssertFloat(tooFast.VelocityPx.X).IsEqualApprox(2.39f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProximityVerticalTrackingAndNoLosFlags()
    {
        var belowCtx = Ctx();
        belowCtx.CanHit = true;
        belowCtx.SelfCenterPx = new Vector3(0f, 100f, 0f);
        belowCtx.PlayerCenterPx = new Vector3(0f, 150f, 0f);
        belowCtx.PlayerQuarterPx = new Vector3(0f, 210.5f, 0f);
        var below = Base();
        below = Enemy.StepAi113WindyBalloonState(below, belowCtx);
        AssertFloat(below.VelocityPx.Y).IsEqualApprox(0.035f, 0.0001f);

        var aboveCtx = Ctx();
        aboveCtx.CanHit = true;
        aboveCtx.SelfCenterPx = new Vector3(0f, 300f, 0f);
        aboveCtx.PlayerCenterPx = Vector3.Zero;
        aboveCtx.PlayerQuarterPx = Vector3.Zero;
        var above = Base();
        above = Enemy.StepAi113WindyBalloonState(above, aboveCtx);
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(-0.035f, 0.0001f);

        var opposite = Base();
        opposite.VelocityPx = new Vector3(0f, -0.5f, 0f);
        opposite = Enemy.StepAi113WindyBalloonState(opposite, belowCtx);
        AssertFloat(opposite.VelocityPx.Y).IsEqualApprox(-0.43f, 0.0001f);

        var clearCtx = Ctx();
        clearCtx.AheadClear = true;
        var clear = Base();
        clear = Enemy.StepAi113WindyBalloonState(clear, clearCtx);
        AssertFloat(clear.VelocityPx.Y).IsEqualApprox(-0.05f, 0.0001f);

        var blockedCtx = Ctx();
        blockedCtx.AheadClear = false;
        var blocked = Base();
        blocked = Enemy.StepAi113WindyBalloonState(blocked, blockedCtx);
        AssertFloat(blocked.VelocityPx.Y).IsEqualApprox(0.1f, 0.0001f);

        var nearCtx = Ctx();
        nearCtx.AheadClear = true;
        nearCtx.AheadNearObstacle = true;
        var near = Base();
        near = Enemy.StepAi113WindyBalloonState(near, nearCtx);
        AssertFloat(near.VelocityPx.Y).IsEqualApprox(0.15f, 0.0001f);

        var clampCtx = Ctx();
        clampCtx.AheadClear = true;
        var clampDown = Base();
        clampDown.VelocityPx = new Vector3(0f, 5f, 0f);
        clampDown = Enemy.StepAi113WindyBalloonState(clampDown, clampCtx);
        AssertFloat(clampDown.VelocityPx.Y).IsEqual(4f);

        var clampUpCtx = Ctx();
        clampUpCtx.AheadClear = false;
        var clampUp = Base();
        clampUp.VelocityPx = new Vector3(0f, -3f, 0f);
        clampUp = Enemy.StepAi113WindyBalloonState(clampUp, clampUpCtx);
        AssertFloat(clampUp.VelocityPx.Y).IsEqual(-2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PopOnWetSideCeilingAndDownwardBounce()
    {
        var wetCtx = Ctx();
        wetCtx.SelfWet = true;
        wetCtx.OldVelocityPx = new Vector3(1f, 0f, 0f);
        var wet = Base();
        wet = Enemy.StepAi113WindyBalloonState(wet, wetCtx);
        AssertBool(wet.Pop).IsTrue();
        AssertFloat(wet.PopShiftXPx).IsEqual(9f);
        AssertInt(wet.Direction).IsEqual(-1);
        AssertFloat(wet.VelocityPx.X).IsEqual(-2f);
        AssertFloat(wet.VelocityPx.Y).IsEqual(0f);

        var slaveWetCtx = Ctx();
        slaveWetCtx.SlaveWet = true;
        var slaveWet = Base();
        slaveWet = Enemy.StepAi113WindyBalloonState(slaveWet, slaveWetCtx);
        AssertBool(slaveWet.Pop).IsTrue();

        var sideCtx = Ctx();
        sideCtx.CollideX = true;
        var side = Base();
        side = Enemy.StepAi113WindyBalloonState(side, sideCtx);
        AssertBool(side.Pop).IsTrue();

        var ceilingCtx = Ctx();
        ceilingCtx.CollideY = true;
        ceilingCtx.OldVelocityPx = new Vector3(0f, 2f, 0f);
        var ceiling = Base();
        ceiling = Enemy.StepAi113WindyBalloonState(ceiling, ceilingCtx);
        AssertBool(ceiling.Pop).IsTrue();

        var floorCtx = Ctx();
        floorCtx.CollideY = true;
        floorCtx.OldVelocityPx = new Vector3(0f, -2f, 0f);
        var floor = Base();
        floor = Enemy.StepAi113WindyBalloonState(floor, floorCtx);
        AssertBool(floor.Pop).IsFalse();
        AssertFloat(floor.VelocityPx.Y).IsEqualApprox(-1.05f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NoSlaveFallbackWindAndCollisionPop()
    {
        var fallCtx = Ctx();
        fallCtx.SlavePresent = false;
        fallCtx.TargetValid = false;
        fallCtx.WindSpeedTarget = 2f;
        var fall = Base();
        fall = Enemy.StepAi113WindyBalloonState(fall, fallCtx);
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(0.6f, 0.0001f);
        AssertBool(fall.Pop).IsFalse();

        var clamp = Base();
        clamp.VelocityPx = new Vector3(3.5f, 8.5f, 0f);
        clamp = Enemy.StepAi113WindyBalloonState(clamp, fallCtx);
        AssertFloat(clamp.VelocityPx.Y).IsEqual(8f);
        AssertFloat(clamp.VelocityPx.X).IsEqual(4f);

        var collideCtx = Ctx();
        collideCtx.SlavePresent = false;
        collideCtx.TargetValid = false;
        collideCtx.CollideX = true;
        collideCtx.OldVelocityPx = new Vector3(1f, 0f, 0f);
        var collide = Base();
        collide = Enemy.StepAi113WindyBalloonState(collide, collideCtx);
        AssertBool(collide.Pop).IsTrue();
        AssertInt(collide.Direction).IsEqual(-1);
        AssertFloat(collide.VelocityPx.X).IsEqual(-2f);
        AssertFloat(collide.PopShiftXPx).IsEqual(9f);
    }
}
