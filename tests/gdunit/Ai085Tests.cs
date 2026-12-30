using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI085-CELESTIAL-ECLIPSE: pure tests for the vanilla AI_085 six-state
/// machine used by Star Cell (405), Nebula Headcrab (421) and Deadly Sphere
/// (467): state 0 LOS/waypoint/fallback, state 1 chase lerp and headcrab
/// attach, state 2 no-tile-collide return, state 3 waypoint pursuit, state 4
/// bounce/repath/timeout, state 5 attach + hide, separation and rotation rules.
/// </summary>
[TestSuite]
public partial class Ai085Tests
{
    private static Enemy.Ai085StepContext Ctx() => new()
    {
        TargetAvailable = true,
        PlayerFacingSign = 1,
    };

    private static Enemy.Ai085State BaseState(float ai0 = 0f) => new()
    {
        Ai0 = ai0,
        Direction = 1,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void State0LosWaypointsAndFallback()
    {
        var los = Ctx();
        los.SelfCenterPx = Vector3.Zero;
        los.TargetCenterPx = new Vector3(100f, 0f, 0f);
        los.CanHitTarget = true;
        var state = Enemy.StepAi085State(BaseState(), Enemy.Ai085Kind.StardustCellBig, los);
        AssertFloat(state.Ai0).IsEqual(1f);

        var far = Ctx();
        far.SelfCenterPx = Vector3.Zero;
        far.TargetCenterPx = new Vector3(900f, 0f, 0f);
        state = Enemy.StepAi085State(BaseState(), Enemy.Ai085Kind.StardustCellBig, far);
        AssertFloat(state.Ai0).IsEqual(2f);
        AssertFloat(state.VelocityPx.X).IsEqual(0f);

        var horiz = Ctx();
        horiz.SelfCenterPx = Vector3.Zero;
        horiz.TargetCenterPx = new Vector3(100f, 50f, 0f);
        horiz.CanHitAlignHorizontal = true;
        state = Enemy.StepAi085State(BaseState(), Enemy.Ai085Kind.StardustCellBig, horiz);
        AssertFloat(state.Ai0).IsEqual(3f);
        AssertFloat(state.WaypointPx.X).IsEqualApprox(100f, 0.0001f);
        AssertFloat(state.WaypointPx.Y).IsEqual(0f);

        var vertical = Ctx();
        vertical.SelfCenterPx = Vector3.Zero;
        vertical.TargetCenterPx = new Vector3(100f, 50f, 0f);
        vertical.CanHitAlignHorizontal = true;
        vertical.CanHitAlignVertical = true;
        vertical.CanHitVerticalToTarget = true;
        state = Enemy.StepAi085State(BaseState(), Enemy.Ai085Kind.StardustCellBig, vertical);
        AssertFloat(state.Ai0).IsEqual(3f);
        AssertFloat(state.WaypointPx.X).IsEqual(0f);
        AssertFloat(state.WaypointPx.Y).IsEqualApprox(50f, 0.0001f);

        var fallback = Ctx();
        fallback.SelfCenterPx = Vector3.Zero;
        fallback.TargetCenterPx = new Vector3(100f, 0f, 0f);
        state = Enemy.StepAi085State(BaseState(), Enemy.Ai085Kind.StardustCellBig, fallback);
        AssertFloat(state.Ai0).IsEqual(4f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.LocalAi0).IsEqual(0f);
        AssertFloat(state.VelocityPx.Length()).IsEqualApprox(0.5f, 0.0002f);
        AssertFloat(state.VelocityPx.X).IsGreater(0.49f);
        AssertFloat(state.VelocityPx.Y).IsGreater(0.05f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State1ChaseUsesPerTypeTargetAndRotation()
    {
        var cellCtx = Ctx();
        cellCtx.SelfCenterPx = Vector3.Zero;
        cellCtx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        cellCtx.CanHitTarget = true;
        var cell = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.StardustCellBig, cellCtx);
        // (8 + 100/100) / 50 = 0.18, and Star Cell forces rotation 0.
        AssertFloat(cell.VelocityPx.X).IsEqualApprox(0.18f, 0.0001f);
        AssertFloat(cell.Rotation).IsEqual(0f);
        AssertFloat(cell.Ai0).IsEqual(1f);

        // Nebula Headcrab uses player top for the chase vector.
        var crabCtx = Ctx();
        crabCtx.SelfCenterPx = Vector3.Zero;
        crabCtx.TargetCenterPx = Vector3.Zero;
        crabCtx.TargetTopPx = new Vector3(100f, 0f, 0f);
        crabCtx.CanHitTarget = true;
        var crab = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.NebulaHeadcrab, crabCtx);
        AssertFloat(crab.VelocityPx.X).IsEqualApprox(0.13f, 0.0001f);
        AssertFloat(crab.Rotation).IsEqualApprox(0.013f, 0.0002f);

        // Deadly Sphere uses player center, keeps direction spin, no separation.
        var sphereCtx = Ctx();
        sphereCtx.SelfCenterPx = Vector3.Zero;
        sphereCtx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        sphereCtx.TargetTopPx = new Vector3(0f, 1000f, 0f);
        sphereCtx.CanHitTarget = true;
        var sphere = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.DeadlySphere, sphereCtx);
        AssertFloat(sphere.VelocityPx.X).IsEqualApprox(0.13f, 0.0001f);
        AssertFloat(sphere.Rotation).IsEqualApprox(0.3f, 0.0002f);

        var lost = Ctx();
        lost.TargetAvailable = true;
        lost.CanHitTarget = false;
        var reset = BaseState(1f);
        reset.Ai1 = 5f;
        reset = Enemy.StepAi085State(reset, Enemy.Ai085Kind.DeadlySphere, lost);
        AssertFloat(reset.Ai0).IsEqual(0f);
        AssertFloat(reset.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NebulaHeadcrabAttachesSnapsAndBlocksDuplicates()
    {
        var attachCtx = Ctx();
        attachCtx.SelfCenterPx = Vector3.Zero;
        attachCtx.TargetCenterPx = new Vector3(35f, 0f, 0f);
        attachCtx.TargetTopPx = new Vector3(35f, 0f, 0f);
        attachCtx.CanHitTarget = true;
        attachCtx.PlayerFacingSign = -1;
        var state = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.NebulaHeadcrab, attachCtx);
        AssertFloat(state.Ai0).IsEqual(5f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertBool(state.Attached).IsTrue();
        AssertBool(state.Hide).IsTrue();
        AssertFloat(state.VelocityPx.Length()).IsEqual(0f);
        AssertFloat(state.WaypointPx.X).IsEqualApprox(35f, 0.0001f);

        // Next tick state 5 offsets the attach point by facing * 4 px.
        var holdCtx = Ctx();
        holdCtx.SelfCenterPx = new Vector3(35f, 0f, 0f);
        holdCtx.TargetTopPx = new Vector3(35f, 10f, 0f);
        holdCtx.PlayerFacingSign = -1;
        state = Enemy.StepAi085State(state, Enemy.Ai085Kind.NebulaHeadcrab, holdCtx);
        AssertFloat(state.Ai0).IsEqual(5f);
        AssertBool(state.Attached).IsTrue();
        AssertBool(state.Hide).IsTrue();
        AssertFloat(state.WaypointPx.X).IsEqualApprox(31f, 0.0001f);
        AssertFloat(state.WaypointPx.Y).IsEqualApprox(10f, 0.0001f);

        // Target dies: state 5 exits, hide clears, velocity zero.
        var deadCtx = Ctx();
        deadCtx.TargetDead = true;
        state = Enemy.StepAi085State(state, Enemy.Ai085Kind.NebulaHeadcrab, deadCtx);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertBool(state.Attached).IsFalse();
        AssertBool(state.Hide).IsFalse();
        AssertFloat(state.VelocityPx.Length()).IsEqual(0f);

        // A second headcrab does not attach while one is already attached.
        var duplicateCtx = Ctx();
        duplicateCtx.SelfCenterPx = Vector3.Zero;
        duplicateCtx.TargetTopPx = new Vector3(35f, 0f, 0f);
        duplicateCtx.CanHitTarget = true;
        duplicateCtx.OtherHeadcrabAttached = true;
        var second = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.NebulaHeadcrab, duplicateCtx);
        AssertFloat(second.Ai0).IsEqual(1f);
        AssertBool(second.Attached).IsFalse();
        AssertBool(second.Hide).IsFalse();
        AssertFloat(second.VelocityPx.X).IsEqualApprox(0.117f, 0.0002f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State2NoTileCollideAndState3Waypoint()
    {
        var ctx = Ctx();
        ctx.SelfCenterPx = Vector3.Zero;
        ctx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        ctx.CanHitTarget = false;
        var state2 = Enemy.StepAi085State(BaseState(2f),
            Enemy.Ai085Kind.StardustCellBig, ctx);
        // Star Cell state 2 speed 6 lerp /3 => 2.0; within 600 => state 0.
        AssertFloat(state2.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        AssertBool(state2.NoTileCollide).IsTrue();
        AssertFloat(state2.Ai0).IsEqual(0f);

        ctx.SolidAtSelf = true;
        state2 = Enemy.StepAi085State(BaseState(2f),
            Enemy.Ai085Kind.StardustCellBig, ctx);
        AssertFloat(state2.Ai0).IsEqual(2f);
        AssertBool(state2.NoTileCollide).IsTrue();

        var sphere = Enemy.StepAi085State(BaseState(2f),
            Enemy.Ai085Kind.DeadlySphere, ctx);
        // Deadly Sphere state 2 speed 3 /3 => 1.0.
        AssertFloat(sphere.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(sphere.Ai0).IsEqual(2f);

        var pathCtx = Ctx();
        pathCtx.SelfCenterPx = Vector3.Zero;
        pathCtx.CanHitTarget = false;
        var path = BaseState(3f);
        path.WaypointPx = new Vector3(60f, 0f, 0f);
        path = Enemy.StepAi085State(path, Enemy.Ai085Kind.StardustCellBig, pathCtx);
        // Waypoint speed 3 /3 => 1.0, distance 60 stays in state 3.
        AssertFloat(path.VelocityPx.X).IsEqualApprox(1f, 0.0001f);
        AssertFloat(path.Ai0).IsEqual(3f);

        pathCtx.CollidedX = true;
        path = BaseState(3f);
        path.WaypointPx = new Vector3(60f, 0f, 0f);
        path = Enemy.StepAi085State(path, Enemy.Ai085Kind.StardustCellBig, pathCtx);
        AssertFloat(path.Ai0).IsEqual(4f);
        AssertFloat(path.Ai1).IsEqual(0f);

        var reachedCtx = Ctx();
        reachedCtx.SelfCenterPx = Vector3.Zero;
        reachedCtx.CanHitTarget = false;
        var reached = BaseState(3f);
        reached.WaypointPx = new Vector3(2f, 0f, 0f);
        reached = Enemy.StepAi085State(reached, Enemy.Ai085Kind.StardustCellBig, reachedCtx);
        AssertFloat(reached.Ai0).IsEqual(0f);

        var losCtx = Ctx();
        losCtx.SelfCenterPx = Vector3.Zero;
        losCtx.CanHitTarget = true;
        var los = BaseState(3f);
        los.WaypointPx = new Vector3(60f, 0f, 0f);
        los = Enemy.StepAi085State(los, Enemy.Ai085Kind.StardustCellBig, losCtx);
        AssertFloat(los.Ai0).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State4BounceLerpTimeoutAndRepathProbe()
    {
        var ctx = Ctx();
        ctx.SelfCenterPx = Vector3.Zero;
        ctx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        ctx.CanHitTarget = false;
        ctx.SolidExpanded = true;
        var bounce = BaseState(4f);
        bounce.Ai1 = 10f;
        bounce.VelocityPx = new Vector3(4f, 0f, 0f);
        ctx.CollidedX = true;
        bounce = Enemy.StepAi085State(bounce, Enemy.Ai085Kind.StardustCellBig, ctx);
        // X * -0.8 = -3.2 then lerp /20 toward normalized speed 3 => -3.19.
        AssertFloat(bounce.VelocityPx.X).IsEqualApprox(-3.19f, 0.0002f);
        AssertFloat(bounce.Ai1).IsEqual(11f);
        AssertFloat(bounce.LocalAi0).IsEqual(1f);
        AssertFloat(bounce.Rotation).IsEqual(0f);

        ctx.CollidedX = false;
        ctx.CollidedY = true;
        var bounceY = BaseState(4f);
        bounceY.VelocityPx = new Vector3(0f, 2f, 0f);
        bounceY = Enemy.StepAi085State(bounceY, Enemy.Ai085Kind.StardustCellBig, ctx);
        AssertFloat(bounceY.VelocityPx.Y).IsEqualApprox(-1.67f, 0.0002f);
        ctx.CollidedY = false;

        var zero = BaseState(4f);
        zero = Enemy.StepAi085State(zero, Enemy.Ai085Kind.StardustCellBig, ctx);
        AssertFloat(zero.VelocityPx.X).IsGreater(0.24f);
        AssertFloat(zero.VelocityPx.Y).IsGreater(0.025f);

        var timedOut = BaseState(4f);
        timedOut.Ai1 = 180f;
        timedOut.VelocityPx = new Vector3(1f, 0f, 0f);
        timedOut = Enemy.StepAi085State(timedOut, Enemy.Ai085Kind.StardustCellBig, ctx);
        AssertFloat(timedOut.Ai0).IsEqual(0f);
        AssertFloat(timedOut.Ai1).IsEqual(0f);

        var losCtx = Ctx();
        losCtx.SelfCenterPx = Vector3.Zero;
        losCtx.CanHitTarget = true;
        losCtx.SolidExpanded = true;
        var los = BaseState(4f);
        los.Ai1 = 10f;
        los.VelocityPx = new Vector3(1f, 0f, 0f);
        los = Enemy.StepAi085State(los, Enemy.Ai085Kind.StardustCellBig, losCtx);
        AssertFloat(los.Ai0).IsEqual(0f);

        var repathCtx = Ctx();
        repathCtx.SelfCenterPx = Vector3.Zero;
        repathCtx.TargetCenterPx = new Vector3(100f, 50f, 0f);
        repathCtx.CanHitTarget = false;
        repathCtx.SolidExpanded = false;
        repathCtx.CanHitAlignHorizontal = true;
        repathCtx.CanHitPlayerToAlignHorizontal = true;
        var repath = BaseState(4f);
        repath.Ai1 = 10f;
        repath.LocalAi0 = 4f;
        repath.VelocityPx = new Vector3(2f, 0f, 0f);
        repath = Enemy.StepAi085State(repath, Enemy.Ai085Kind.StardustCellBig, repathCtx);
        AssertFloat(repath.LocalAi0).IsEqual(0f);
        AssertFloat(repath.Ai0).IsEqual(3f);
        AssertFloat(repath.WaypointPx.X).IsEqualApprox(100f, 0.0001f);
        AssertFloat(repath.WaypointPx.Y).IsEqual(0f);

        var verticalCtx = Ctx();
        verticalCtx.SelfCenterPx = Vector3.Zero;
        verticalCtx.TargetCenterPx = new Vector3(100f, 50f, 0f);
        verticalCtx.CanHitTarget = false;
        verticalCtx.SolidExpanded = false;
        verticalCtx.CanHitAlignVertical = true;
        verticalCtx.CanHitPlayerToAlignVertical = true;
        var vertical = BaseState(4f);
        vertical.Ai1 = 10f;
        vertical.LocalAi0 = 4f;
        vertical.VelocityPx = new Vector3(2f, 0f, 0f);
        vertical = Enemy.StepAi085State(vertical, Enemy.Ai085Kind.StardustCellBig,
            verticalCtx);
        AssertFloat(vertical.Ai0).IsEqual(3f);
        AssertFloat(vertical.WaypointPx.X).IsEqual(0f);
        AssertFloat(vertical.WaypointPx.Y).IsEqualApprox(50f, 0.0001f);

        var blockedCtx = Ctx();
        blockedCtx.SelfCenterPx = Vector3.Zero;
        blockedCtx.TargetCenterPx = new Vector3(100f, 50f, 0f);
        blockedCtx.CanHitTarget = false;
        blockedCtx.SolidExpanded = true;
        blockedCtx.CanHitAlignHorizontal = true;
        blockedCtx.CanHitPlayerToAlignHorizontal = true;
        var blocked = BaseState(4f);
        blocked.Ai1 = 10f;
        blocked.LocalAi0 = 4f;
        blocked.VelocityPx = new Vector3(2f, 0f, 0f);
        blocked = Enemy.StepAi085State(blocked, Enemy.Ai085Kind.StardustCellBig, blockedCtx);
        AssertFloat(blocked.LocalAi0).IsEqual(5f);
        AssertFloat(blocked.Ai0).IsEqual(4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SeparationAndPerTypeRotationRules()
    {
        var cellCtx = Ctx();
        cellCtx.SelfCenterPx = Vector3.Zero;
        cellCtx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        cellCtx.CanHitTarget = true;
        cellCtx.SeparationPushPx = new Vector3(0.05f, -0.05f, 0.05f);
        var cell = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.StardustCellBig, cellCtx);
        AssertFloat(cell.VelocityPx.X).IsEqualApprox(0.23f, 0.0002f);
        AssertFloat(cell.VelocityPx.Y).IsEqualApprox(-0.05f, 0.0002f);
        AssertFloat(cell.VelocityPx.Z).IsEqualApprox(0.05f, 0.0002f);
        AssertFloat(cell.Rotation).IsEqual(0f);

        var crabCtx = Ctx();
        crabCtx.SelfCenterPx = Vector3.Zero;
        crabCtx.TargetTopPx = new Vector3(100f, 0f, 0f);
        crabCtx.CanHitTarget = true;
        crabCtx.SeparationPushPx = new Vector3(0.05f, -0.05f, 0.05f);
        var crab = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.NebulaHeadcrab, crabCtx);
        AssertFloat(crab.VelocityPx.X).IsEqualApprox(0.18f, 0.0002f);
        // Rotation assigned from pre-separation velocity 0.13 * 0.1.
        AssertFloat(crab.Rotation).IsEqualApprox(0.013f, 0.0002f);

        var sphereCtx = Ctx();
        sphereCtx.SelfCenterPx = Vector3.Zero;
        sphereCtx.TargetCenterPx = new Vector3(100f, 0f, 0f);
        sphereCtx.CanHitTarget = true;
        sphereCtx.SeparationPushPx = new Vector3(0.05f, -0.05f, 0.05f);
        var sphere = Enemy.StepAi085State(BaseState(1f),
            Enemy.Ai085Kind.DeadlySphere, sphereCtx);
        AssertFloat(sphere.VelocityPx.X).IsEqualApprox(0.13f, 0.0002f);
        AssertFloat(sphere.VelocityPx.Y).IsEqual(0f);
        AssertFloat(sphere.VelocityPx.Z).IsEqual(0f);
        AssertFloat(sphere.Rotation).IsEqualApprox(0.3f, 0.0002f);
    }
}
