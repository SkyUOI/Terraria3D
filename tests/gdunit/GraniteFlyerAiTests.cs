using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-GRANITEFLYER-AI091-STALKER: pure vanilla AI_091 Granite Elemental tests
/// (line-of-sight chase, axis pathing, collision rebound/re-path, Expert hit
/// invulnerability fall and state-2 noTileCollide).
/// </summary>
[TestSuite]
public partial class GraniteFlyerAiTests
{
    private static Enemy.GraniteFlyerAi091State Step(Enemy.GraniteFlyerAi091State state,
        Enemy.GraniteFlyerAi091StepContext ctx) =>
        Enemy.StepGraniteFlyerAi091State(state, ctx);

    private static Enemy.GraniteFlyerAi091StepContext Ctx(Vector3 player,
        Vector3 self = default) => new()
        {
            TargetAvailable = true,
            SelfCenterPx = self,
            PlayerCenterPx = player,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void SeekAxisPathDirectChaseAndFallback()
    {
        // Direct line of sight switches 0 -> 1 and returns before moving (vanilla return).
        var state = new Enemy.GraniteFlyerAi091State();
        var direct = Ctx(new Vector3(100f, 0f, 0f));
        direct.CanHitPlayer = true;
        state = Step(state, direct);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertBool(state.SkipMovementThisTick).IsTrue();
        AssertFloat(state.VelocityPx.Length()).IsEqual(0f);

        // State 1 homes with desired speed 2+dist/200 and /50 velocity smoothing.
        var chase = new Enemy.GraniteFlyerAi091State { Ai0 = 1f };
        var chaseCtx = Ctx(new Vector3(200f, 0f, 0f));
        chaseCtx.CanHitPlayer = true;
        chase = Step(chase, chaseCtx);
        AssertFloat(chase.VelocityPx.X).IsEqualApprox(0.06f, 0.0002f);
        AssertFloat(chase.Ai0).IsEqual(1f);
        chase = Step(chase, chaseCtx);
        AssertFloat(chase.VelocityPx.X).IsEqualApprox(0.1188f, 0.0002f);
        // Losing line of sight updates velocity then returns to seek state 0.
        chaseCtx.CanHitPlayer = false;
        chase = Step(chase, chaseCtx);
        AssertFloat(chase.Ai0).IsEqual(0f);
        AssertFloat(chase.Ai1).IsEqual(0f);

        // State 0: X-aligned path point selected when X is clear and Y path fails.
        var xPath = Step(new Enemy.GraniteFlyerAi091State(),
            new Enemy.GraniteFlyerAi091StepContext
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = new Vector3(100f, 50f, 0f),
                CanHitXAxis = true,
            });
        AssertFloat(xPath.Ai0).IsEqual(3f);
        AssertFloat(xPath.Ai1).IsEqual(100f);
        AssertFloat(xPath.Ai2).IsEqual(0f);
        AssertFloat(xPath.Ai3).IsEqual(0f);
        AssertBool(xPath.SkipMovementThisTick).IsFalse();

        // Vanilla nested check prefers the Y-aligned point when X was clear and
        // the Y point is reachable from both self and player.
        var yPreferred = Step(new Enemy.GraniteFlyerAi091State(),
            new Enemy.GraniteFlyerAi091StepContext
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = new Vector3(100f, 50f, 0f),
                CanHitXAxis = true,
                CanHitYAxis = true,
                CanHitYAxisFromPlayer = true,
            });
        AssertFloat(yPreferred.Ai0).IsEqual(3f);
        AssertFloat(yPreferred.Ai1).IsEqual(0f);
        AssertFloat(yPreferred.Ai2).IsEqual(50f);
        AssertFloat(yPreferred.Ai3).IsEqual(0f);

        // 3D extension: Z-aligned path point when X is blocked/zero.
        var zPath = Step(new Enemy.GraniteFlyerAi091State(),
            new Enemy.GraniteFlyerAi091StepContext
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = new Vector3(0f, 0f, 120f),
                CanHitZAxis = true,
            });
        AssertFloat(zPath.Ai0).IsEqual(3f);
        AssertFloat(zPath.Ai1).IsEqual(0f);
        AssertFloat(zPath.Ai2).IsEqual(0f);
        AssertFloat(zPath.Ai3).IsEqual(120f);

        // Y-only path when horizontal axes are unavailable.
        var yPath = Step(new Enemy.GraniteFlyerAi091State(),
            new Enemy.GraniteFlyerAi091StepContext
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = new Vector3(0f, 70f, 0f),
                CanHitYAxis = true,
            });
        AssertFloat(yPath.Ai0).IsEqual(3f);
        AssertFloat(yPath.Ai1).IsEqual(0f);
        AssertFloat(yPath.Ai2).IsEqual(70f);
        AssertFloat(yPath.Ai3).IsEqual(0f);

        // No path: ai[0]=4, localAI[0]=0, velocity += aim-normalized * 0.5.
        var fallback = Step(new Enemy.GraniteFlyerAi091State(),
            new Enemy.GraniteFlyerAi091StepContext
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = new Vector3(50f, 20f, 0f),
            });
        Vector3 expected = new Vector3(50f, 20f + Enemy.GraniteFlyerPlayerAimOffsetPx, 0f)
            .Normalized() * 0.5f;
        AssertFloat(fallback.Ai0).IsEqual(4f);
        AssertFloat(fallback.Ai1).IsEqual(0f);
        AssertFloat(fallback.LocalAi0).IsEqual(0f);
        AssertFloat(fallback.VelocityPx.X).IsEqualApprox(expected.X, 0.0002f);
        AssertFloat(fallback.VelocityPx.Y).IsEqualApprox(expected.Y, 0.0002f);

        // Missing target keeps state static and skips movement.
        var noTarget = Step(new Enemy.GraniteFlyerAi091State(),
            new Enemy.GraniteFlyerAi091StepContext { TargetAvailable = false });
        AssertBool(noTarget.SkipMovementThisTick).IsTrue();
        AssertFloat(noTarget.VelocityPx.Length()).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AxisPathTravelCollisionReboundAndLocalRepath()
    {
        // State 3 follows stored point at 1 px/tick with /3 smoothing.
        var path = new Enemy.GraniteFlyerAi091State
        {
            Ai0 = 3f,
            Ai1 = 0f,
            Ai2 = 0f,
            Ai3 = 90f,
        };
        path = Step(path, Ctx(Vector3.Zero));
        AssertFloat(path.Ai0).IsEqual(3f);
        AssertFloat(path.VelocityPx.Z).IsEqualApprox(1f / 3f, 0.0002f);
        AssertBool(path.SkipMovementThisTick).IsFalse();

        // Arrival (<1 px), too far (>800 px), or line of sight returns to seek.
        var arrived = new Enemy.GraniteFlyerAi091State { Ai0 = 3f, Ai1 = 0.5f };
        arrived = Step(arrived, Ctx(Vector3.Zero));
        AssertFloat(arrived.Ai0).IsEqual(0f);
        var tooFar = new Enemy.GraniteFlyerAi091State { Ai0 = 3f, Ai1 = 801f };
        tooFar = Step(tooFar, Ctx(Vector3.Zero));
        AssertFloat(tooFar.Ai0).IsEqual(0f);
        var seePlayer = new Enemy.GraniteFlyerAi091State { Ai0 = 3f, Ai1 = 100f };
        var seeCtx = Ctx(Vector3.Zero);
        seeCtx.CanHitPlayer = true;
        seeCtx.CollideX = true;
        seePlayer = Step(seePlayer, seeCtx);
        AssertFloat(seePlayer.Ai0).IsEqual(0f);

        // Previous tick collision while in state 3 switches to rebound state 4.
        var pathHit = new Enemy.GraniteFlyerAi091State { Ai0 = 3f, Ai1 = 100f };
        var hitCtx = Ctx(Vector3.Zero);
        hitCtx.CollideX = true;
        pathHit = Step(pathHit, hitCtx);
        AssertFloat(pathHit.Ai0).IsEqual(4f);
        AssertFloat(pathHit.Ai1).IsEqual(0f);

        // State 4 rebound multiplies blocked velocity by -0.8 then smooths /20.
        var rebound = new Enemy.GraniteFlyerAi091State
        {
            Ai0 = 4f,
            VelocityPx = new Vector3(1f, 0f, 0f),
        };
        var bounceCtx = Ctx(new Vector3(100f, 0f, 0f));
        bounceCtx.CollideX = true;
        rebound = Step(rebound, bounceCtx);
        AssertFloat(rebound.Ai0).IsEqual(4f);
        AssertFloat(rebound.Ai1).IsEqual(1f);
        AssertFloat(rebound.VelocityPx.X).IsEqualApprox(-0.835f, 0.0002f);
        AssertBool(rebound.SkipMovementThisTick).IsTrue(); // localAI < 5 vanilla return

        // Zero velocity redirects toward player (slightly above center) at 0.1 then smooths.
        var stop = new Enemy.GraniteFlyerAi091State { Ai0 = 4f };
        var stopCtx = Ctx(new Vector3(100f, 0f, 0f));
        stop = Step(stop, stopCtx);
        Vector3 aimDir = new Vector3(100f, Enemy.GraniteFlyerPlayerAimOffsetPx, 0f).Normalized();
        AssertFloat(stop.VelocityPx.X).IsEqualApprox(aimDir.X * 0.17f, 0.0005f);
        AssertFloat(stop.VelocityPx.Y).IsEqualApprox(aimDir.Y * 0.17f, 0.0005f);
        AssertFloat(stop.LocalAi0).IsEqual(1f);
        AssertBool(stop.SkipMovementThisTick).IsTrue();

        // Every 5th tick outside expanded solid re-paths to state 3 and returns.
        var repath = new Enemy.GraniteFlyerAi091State { Ai0 = 4f, LocalAi0 = 4f };
        var repathCtx = new Enemy.GraniteFlyerAi091StepContext
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = new Vector3(100f, 0f, 0f),
            CanHitXAxis = true,
            CanHitXAxisFromPlayer = true,
        };
        repath = Step(repath, repathCtx);
        AssertFloat(repath.Ai0).IsEqual(3f);
        AssertFloat(repath.LocalAi0).IsEqual(0f);
        AssertFloat(repath.Ai1).IsEqual(100f);
        AssertBool(repath.SkipMovementThisTick).IsTrue();

        // Inside expanded solid tiles localAI keeps counting and pathing is blocked.
        var blocked = new Enemy.GraniteFlyerAi091State { Ai0 = 4f, LocalAi0 = 4f };
        var blockedCtx = new Enemy.GraniteFlyerAi091StepContext
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = new Vector3(100f, 0f, 0f),
            CanHitXAxis = true,
            CanHitXAxisFromPlayer = true,
            ExpandedSolidOverlap = true,
        };
        blocked = Step(blocked, blockedCtx);
        AssertFloat(blocked.Ai0).IsEqual(4f);
        AssertFloat(blocked.LocalAi0).IsEqual(5f);
        AssertBool(blocked.SkipMovementThisTick).IsTrue();

        // 180 tick rebound timeout returns to seek 0; unknown states early-return.
        var timeout = new Enemy.GraniteFlyerAi091State { Ai0 = 4f, Ai1 = 180f, LocalAi0 = 4f };
        timeout = Step(timeout, Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(timeout.Ai0).IsEqual(0f);
        AssertFloat(timeout.Ai1).IsEqual(0f);
        AssertBool(timeout.SkipMovementThisTick).IsFalse();

        var unknown = new Enemy.GraniteFlyerAi091State { Ai0 = 9f };
        unknown = Step(unknown, Ctx(Vector3.Zero));
        AssertFloat(unknown.Ai0).IsEqual(9f);
        AssertBool(unknown.SkipMovementThisTick).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FindFrameCase483RotationAndModelRollRule()
    {
        // Normal states assign rotation = velocity.X * 0.1.
        AssertFloat(Enemy.NextGraniteFlyerRotation(1f, 0.7f, 2f)).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(Enemy.NextGraniteFlyerRotation(0f, 0.7f, -3f)).IsEqualApprox(-0.3f, 0.0001f);
        // Expert invulnerable ai[0] == -1 accumulates velocity.X * 0.2.
        AssertFloat(Enemy.NextGraniteFlyerRotation(-1f, 0.5f, 2f)).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(Enemy.NextGraniteFlyerRotation(-1f, 0.9f, -1f)).IsEqualApprox(0.7f, 0.0001f);
        var state = new Enemy.GraniteFlyerAi091State();
        AssertFloat(state.RotationRadians).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExpertJustHitInvulnerableFallAndNoTileCollideState()
    {
        // Classic or non-zero Expert roll never enters invulnerable state -1.
        var classic = new Enemy.GraniteFlyerAi091State();
        var classicCtx = Ctx(new Vector3(100f, 0f, 0f));
        classicCtx.CanHitPlayer = true;
        classicCtx.JustHit = true;
        classicCtx.ExpertMode = false;
        classicCtx.JustHitRoll = 0;
        classic = Step(classic, classicCtx);
        AssertFloat(classic.Ai0).IsEqual(1f);
        AssertBool(classic.InvulnerableThisTick).IsFalse();

        var failedRoll = new Enemy.GraniteFlyerAi091State();
        var rollCtx = Ctx(new Vector3(100f, 0f, 0f));
        rollCtx.CanHitPlayer = true;
        rollCtx.JustHit = true;
        rollCtx.ExpertMode = true;
        rollCtx.JustHitRoll = 1;
        failedRoll = Step(failedRoll, rollCtx);
        AssertFloat(failedRoll.Ai0).IsEqual(1f);

        // Expert 1/6 roll enters ai[0]=-1 same tick: invulnerable, gravity, damp X/Z.
        var hit = new Enemy.GraniteFlyerAi091State
        {
            Ai0 = 1f,
            VelocityPx = new Vector3(1f, 2f, 3f),
        };
        var hitCtx = Ctx(new Vector3(100f, 0f, 0f));
        hitCtx.JustHit = true;
        hitCtx.ExpertMode = true;
        hitCtx.JustHitRoll = 0;
        hit = Step(hit, hitCtx);
        AssertFloat(hit.Ai0).IsEqual(-1f);
        AssertFloat(hit.Ai1).IsEqual(1f);
        AssertBool(hit.InvulnerableThisTick).IsTrue();
        AssertBool(hit.GravityThisTick).IsTrue();
        AssertBool(hit.SkipMovementThisTick).IsFalse();
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(0.98f, 0.0002f);
        AssertFloat(hit.VelocityPx.Z).IsEqualApprox(2.94f, 0.0002f);
        AssertFloat(hit.VelocityPx.Y).IsEqualApprox(1.7f, 0.0002f);

        // 120th tick resets ai[0..3] but remains invulnerable/gravity for that tick.
        var last = new Enemy.GraniteFlyerAi091State
        {
            Ai0 = -1f,
            Ai1 = 119f,
            VelocityPx = new Vector3(0f, -10f, 0f),
        };
        last = Step(last, Ctx(Vector3.Zero));
        AssertFloat(last.Ai0).IsEqual(0f);
        AssertFloat(last.Ai1).IsEqual(0f);
        AssertFloat(last.Ai2).IsEqual(0f);
        AssertFloat(last.Ai3).IsEqual(0f);
        AssertFloat(last.VelocityPx.Y).IsEqualApprox(-10f, 0.0002f);
        AssertBool(last.InvulnerableThisTick).IsTrue();
        AssertBool(last.GravityThisTick).IsTrue();

        // Next tick no longer invulnerable and no gravity.
        last = Step(last, new Enemy.GraniteFlyerAi091StepContext { TargetAvailable = false });
        AssertBool(last.InvulnerableThisTick).IsFalse();
        AssertBool(last.GravityThisTick).IsFalse();
        AssertFloat(last.VelocityPx.Y).IsEqualApprox(-10f, 0.0002f);

        // State 2 sets noTileCollide for this tick even when it exits to state 0.
        var ghost = new Enemy.GraniteFlyerAi091State { Ai0 = 2f };
        var ghostCtx = Ctx(new Vector3(100f, 0f, 0f));
        ghost = Step(ghost, ghostCtx);
        AssertBool(ghost.NoTileCollideThisTick).IsTrue();
        AssertFloat(ghost.Ai0).IsEqual(0f);
        AssertFloat(ghost.VelocityPx.X).IsEqualApprox(0.5f, 0.0002f);
        AssertBool(ghost.SkipMovementThisTick).IsFalse();

        // State 2 stays active while overlapping solid tiles / distance >= 600.
        var ghostStay = new Enemy.GraniteFlyerAi091State { Ai0 = 2f };
        var stayCtx = Ctx(new Vector3(700f, 0f, 0f));
        ghostStay = Step(ghostStay, stayCtx);
        AssertBool(ghostStay.NoTileCollideThisTick).IsTrue();
        AssertFloat(ghostStay.Ai0).IsEqual(2f);
    }
}
