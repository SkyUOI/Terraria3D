using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI102-SAND-ELEMENTAL: pure tests for vanilla Sand Elemental AI_102
/// (NPC 541) and its Projectile 658 marker / 657 Sandnado state machines.
/// </summary>
[TestSuite]
public partial class Ai102SandElementalTests
{
    private static Enemy.Ai102SandElementalContext Ctx() => new()
    {
        TargetAvailable = true,
        HealthRatio = 1f,
        SelfCenterPx = Vector3.Zero,
        TargetCenterPx = new Vector3(100f, 0f, 0f),
    };

    private static Enemy.Ai102SandElementalState BaseState(float ai0 = 0f) => new()
    {
        Ai0 = ai0,
        Heading = Vector3.Right,
        Direction = 1,
        DirectionY = 1,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void CastCycleSpawnRequestAndFarReset()
    {
        var state = BaseState(0f);
        state.VelocityPx = new Vector3(2f, 0f, 0f);
        var ctx = Ctx();
        state = Enemy.StepAi102SandElementalState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(2f * 0.96f, 0.0001f);
        AssertBool(state.SandnadoSpawnRequested).IsFalse();

        state = BaseState(53f);
        ctx.SelfCenterPx = Vector3.Zero;
        ctx.TargetCenterPx = new Vector3(500f, 0f, 0f);
        state = Enemy.StepAi102SandElementalState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(54f);
        AssertBool(state.SandnadoSpawnRequested).IsTrue();

        state = BaseState(53f);
        ctx.TargetCenterPx = new Vector3(1000f, 0f, 0f);
        state = Enemy.StepAi102SandElementalState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(-200f);
        AssertBool(state.SandnadoSpawnRequested).IsFalse();

        state = BaseState(134f);
        ctx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        state = Enemy.StepAi102SandElementalState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(-300f);

        state = BaseState(-300f);
        state.VelocityPx = new Vector3(1f, 0f, 0f);
        state = Enemy.StepAi102SandElementalState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(-299f);
        AssertFloat(state.VelocityPx.X).IsGreater(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HealthScalingSteeringAndVerticalAcceleration()
    {
        var ctx = Ctx();
        ctx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        var full = BaseState(-2f);
        full = Enemy.StepAi102SandElementalState(full, ctx);
        AssertFloat(full.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        // No floor probe blocks: gravity -0.1, then directionY=1 steering -0.04.
        AssertFloat(full.VelocityPx.Y).IsEqualApprox(-0.14f, 0.0001f);
        AssertInt(full.Direction).IsEqual(1);
        AssertInt(full.DirectionY).IsEqual(1);

        ctx.HealthRatio = 0.25f;
        var low = BaseState(-2f);
        low = Enemy.StepAi102SandElementalState(low, ctx);
        AssertFloat(low.VelocityPx.X).IsEqualApprox(0.115f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StuckGravityReverseAndJustHitReset()
    {
        var ctx = Ctx();
        ctx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        ctx.SelfBelowProbeBlocked = true;
        var stuck = BaseState(-2f);
        stuck.LocalAi2 = 29f;
        stuck = Enemy.StepAi102SandElementalState(stuck, ctx);
        AssertFloat(stuck.LocalAi2).IsEqual(30f);
        AssertFloat(stuck.VelocityPx.Y).IsEqualApprox(-0.14f, 0.0001f);
        AssertFloat(stuck.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);

        var reverseCtx = Ctx();
        reverseCtx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        var reverse = BaseState(1f);
        reverse.LocalAi2 = 59f;
        reverse.VelocityPx = new Vector3(1f, 0f, 0f);
        reverse = Enemy.StepAi102SandElementalState(reverse, reverseCtx);
        AssertFloat(reverse.LocalAi2).IsEqual(-180f);
        AssertInt(reverse.Direction).IsEqual(-1);
        AssertFloat(reverse.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.96f, 0.0001f);

        var hitCtx = Ctx();
        hitCtx.JustHit = true;
        var hit = BaseState(-2f);
        hit.LocalAi2 = 50f;
        hit.LastPositionPx = new Vector3(999f, 0f, 0f);
        hit = Enemy.StepAi102SandElementalState(hit, hitCtx);
        AssertFloat(hit.LocalAi2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CollisionBouncesAndBlockedGround()
    {
        var ctx = Ctx();
        ctx.TargetAvailable = false;
        ctx.SelfBelowProbeBlocked = true;
        ctx.CollidedY = true;
        ctx.OldVelocityPx = new Vector3(0f, -2f, 0f);
        var state = BaseState(-2f);
        state.VelocityPx = new Vector3(0f, 0f, 0f);
        state = Enemy.StepAi102SandElementalState(state, ctx);
        // Ground lifts +0.1, bounce old -2 * -0.25 = 0.5 => min 1, then
        // directionY=1 steering subtracts .04 then adds .03 => 0.99.
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.99f, 0.0001f);

        var wallCtx = Ctx();
        wallCtx.TargetAvailable = false;
        wallCtx.CollidedX = true;
        wallCtx.OldVelocityPx = new Vector3(2f, 0f, 0f);
        var wall = BaseState(-2f);
        wall.VelocityPx = Vector3.Zero;
        wall = Enemy.StepAi102SandElementalState(wall, wallCtx);
        // old 2 * -0.4 = -0.8, min away from facing => -1, then steering .05.
        AssertFloat(wall.VelocityPx.X).IsEqualApprox(-0.95f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SandnadoMarkerAndColumnStateMachines()
    {
        var marker = new SandnadoProjectileState.MarkerState();
        for (int i = 1; i < 60; i++)
        {
            marker = SandnadoProjectileState.StepMarker(marker);
            AssertBool(marker.SpawnColumn).IsFalse();
        }
        marker = SandnadoProjectileState.StepMarker(marker);
        AssertBool(marker.SpawnColumn).IsTrue();
        AssertBool(marker.Finished).IsFalse();
        for (int i = 0; i < 60; i++)
            marker = SandnadoProjectileState.StepMarker(marker);
        AssertBool(marker.Finished).IsTrue();
        AssertFloat(SandnadoProjectileState.MarkerOpacity(0)).IsEqual(0f);
        AssertFloat(SandnadoProjectileState.MarkerOpacity(33)).IsEqualApprox(1f, 0.0001f);
        AssertFloat(SandnadoProjectileState.MarkerOpacity(120)).IsEqual(0f);

        AssertInt(SandnadoProjectileState.ColumnDamage(false)).IsEqual(30);
        AssertInt(SandnadoProjectileState.ColumnDamage(true)).IsEqual(22);

        var column = new SandnadoProjectileState.SandnadoState();
        for (int i = 1; i < 300; i++)
        {
            column = SandnadoProjectileState.StepSandnado(column);
            AssertBool(column.Finished).IsFalse();
        }
        column = SandnadoProjectileState.StepSandnado(column);
        AssertBool(column.Finished).IsTrue();
        AssertFloat(SandnadoProjectileState.SandnadoOpacity(150)).IsEqualApprox(1f, 0.0001f);
        AssertFloat(SandnadoProjectileState.SandnadoOpacity(270)).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(SandnadoProjectileState.SandnadoOpacity(300)).IsEqual(0f);
    }
}
