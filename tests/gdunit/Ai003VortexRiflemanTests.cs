using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-VORTEX-RIFLEMAN: pure tests for Storm Diver 425
/// (NPC.cs 12791-12801, 48338-48395, 48743-48816, 49341-49466,
/// 50551, 50823-50858, 59076, 76282) and Projectile 577
/// (Projectile.cs 5563-5573, 47693-47706, 48504-48506, 65556).
/// </summary>
[TestSuite]
public partial class Ai003VortexRiflemanTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = -100f,
        float localAi3 = 1f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi3 = localAi3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        bool targetValid = false, bool onFloor = true, bool moved = true,
        bool justHit = false, bool discouraged = false,
        bool dayAboveSurface = false, bool centerLos = false,
        float horizontalDistance = 0f, float verticalDelta = 0f,
        float targetCenterDistance = -1f,
        Vector3? toTarget = null, Vector3? targetHeading = null,
        Vector3? targetVelocity = null,
        float verticalBottomDelta = 0f,
        Vector2? jitter1 = null, Vector2? jitter2 = null,
        Vector2? jitter3 = null, Vector3[]? neighbors = null,
        bool aheadHeadBlocked = false, bool aheadTorsoBlocked = false,
        bool aheadFootSolid = false, bool stepUpPossible = false,
        bool ledgeAheadNoFloor = false,
        bool targetAtOrAboveBottom = true, bool expertMode = false,
        bool expertJump = false)
    {
        Vector3 target = toTarget ??
            new Vector3(horizontalDistance, verticalDelta, 0f);
        float centerDistance = targetCenterDistance >= 0f
            ? targetCenterDistance
            : target.Length();
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = false,
            AheadFootSolid = aheadFootSolid,
            AheadTorsoBlocked = aheadTorsoBlocked,
            AheadHeadBlocked = aheadHeadBlocked,
            StepUpPossible = stepUpPossible,
            LedgeAheadNoFloor = ledgeAheadNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistance,
            VerticalCenterDeltaPx = verticalDelta,
            TargetCenterDistancePx = centerDistance,
            ExpertMode = expertMode,
            LifeFraction = 1f,
            VortexHornetCenterLineOfSight = centerLos,
            VortexHornetNeighborDeltasPx = neighbors,
            ToTargetCenterPx = target,
            TargetVelocityPx = targetVelocity ?? Vector3.Zero,
            VerticalBottomDeltaPx = verticalBottomDelta,
            VortexRiflemanShotJitter1Px = jitter1 ?? Vector2.Zero,
            VortexRiflemanShotJitter2Px = jitter2 ?? Vector2.Zero,
            VortexRiflemanShotJitter3Px = jitter3 ?? Vector2.Zero,
        };
    }

    private static Enemy.Ai003FighterState StepR(
        Enemy.Ai003FighterState state, Enemy.Ai003FighterContext ctx) =>
        LunarEnemy.StepLunarAi003RiflemanTick(state, in ctx);

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileFlagBehaviorAndGravityIntegration()
    {
        foreach (string id in new[]
                 {
                     "VortexRifleman", "LunarEnemy_425", "StormDiver",
                 })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(6f);
            AssertFloat(alias.AccelPx).IsEqual(0.07f);
            AssertFloat(alias.Drag).IsEqual(0.8f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsTrue();
            AssertBool(alias.HasVortexRifleman).IsTrue();
            AssertBool(alias.SkipStuckCounter).IsTrue();
            AssertBool(alias.SkipStuckWhileAttacking).IsFalse();
            AssertBool(alias.HasMartianBusyAction).IsTrue();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
        }

        var profile = Enemy.ResolveAi003FighterProfile("VortexRifleman");

        // Speed-6 branch: 0 -> +.07; cap at 6; >6 with Y==0 drags x.8.
        var speed = Enemy.StepAi003FighterState(
            State(), profile, Ctx());
        AssertFloat(speed.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var fast = State(velocity: new Vector3(6f, 0f, 0f));
        for (int i = 0; i < 40; i++)
            fast = Enemy.StepAi003FighterState(fast, profile, Ctx());
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(6f, 0.0001f);

        var overGround = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(7f, 0f, 0f)), profile, Ctx());
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(5.6f, 0.0001f);
        var overAir = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(7f, 1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(overAir.VelocityPx.X).IsEqualApprox(7f, 0.0001f);

        // flag9 skips the entire generic stuck block: justHit/moved false/
        // overlap do not reset or increment ai3; the 425 timer owns ai3 and
        // increments negative values toward 0.
        var noStuck = Enemy.StepAi003FighterState(
            State(ai3: -50f), profile,
            Ctx(moved: false, justHit: true));
        AssertFloat(noStuck.Ai3).IsEqual(-49f);

        // Day NotDiscouraged (case 425): target branch, no EncourageDespawn.
        var dayChase = Enemy.StepAi003FighterState(
            State(ai3: 0f), profile,
            Ctx(dayAboveSurface: true, moved: false, targetValid: true,
                centerLos: true, targetHeading: Vector3.Left,
                toTarget: new Vector3(-200f, 0f, 0f),
                horizontalDistance: 200f, targetAtOrAboveBottom: true));
        AssertBool(dayChase.DespawnEncouraged).IsFalse();
        AssertFloat(dayChase.Ai3).IsEqual(1f);
        AssertFloat(dayChase.Heading.X).IsEqualApprox(-1f, 0.0001f);

        // Forced idle branch (ai3 >= 60): busy ai2>0 skips day EncourageDespawn
        // and idle flip; ai2==0 enters it. The 425 timer then resets ai3 to -150.
        var busyIdle = Enemy.StepAi003FighterState(
            State(ai3: 60f, ai2: 1f), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(busyIdle.DespawnEncouraged).IsFalse();
        AssertFloat(busyIdle.Ai0).IsEqual(0f);
        AssertFloat(busyIdle.Ai3).IsEqual(-150f);
        var idle = Enemy.StepAi003FighterState(
            State(ai3: 60f, ai2: 0f), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(idle.DespawnEncouraged).IsTrue();
        AssertFloat(idle.Ai0).IsEqual(1f);
        AssertFloat(idle.Ai3).IsEqual(-150f);

        // Gravity: type 425 ai2==1 uses .1, still maxFall 10; otherwise .3.
        var hoverFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false));
        AssertFloat(hoverFall.VelocityPx.Y).IsEqualApprox(-0.2f, 0.0001f);
        var hoverMaxFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f), ai2: 1f), profile,
            Ctx(onFloor: false));
        AssertFloat(hoverMaxFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);
        var normalFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f), ai2: 0f), profile,
            Ctx(onFloor: false));
        AssertFloat(normalFall.VelocityPx.Y).IsEqualApprox(-0.4f, 0.0001f);

        // Grounded tick resets ai2 before the special block.
        var groundedReset = Enemy.StepAi003FighterState(
            State(ai2: 1f, velocity: Vector3.Zero), profile,
            Ctx(onFloor: true));
        AssertFloat(groundedReset.Ai2).IsEqual(0f);
        AssertFloat(groundedReset.VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HoverSteeringJumpAndNeighborSeparation()
    {
        // Airborne ai2==1 hover: 300px desired offset, accel .3, damp .9,
        // clamp +-7; horizontal steering runs after generic speed branch.
        var far = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f),
            Enemy.ResolveAi003FighterProfile("VortexRifleman"),
            Ctx(onFloor: false, targetValid: true, centerLos: true,
                toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f));
        AssertFloat(far.VelocityPx.X).IsEqualApprox(4.37f, 0.001f);
        AssertFloat(far.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);

        // Airborne overspeed (>6) is not ground-dragged while Y != 0.
        var airOver = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(7f, 1f, 0f), ai2: 1f),
            Enemy.ResolveAi003FighterProfile("VortexRifleman"),
            Ctx(onFloor: false, targetValid: true, centerLos: true,
                toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f));
        AssertFloat(airOver.VelocityPx.X).IsEqualApprox(7f, 0.0001f);

        var tooFar = StepR(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f));
        AssertFloat(tooFar.VelocityPx.X).IsEqualApprox(4.3f, 0.0001f);

        var tooClose = StepR(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(100f, 0f, 0f),
                horizontalDistance: 100f));
        AssertFloat(tooClose.VelocityPx.X).IsEqualApprox(3.3f, 0.0001f);

        var movingAway = StepR(
            State(velocity: new Vector3(-2f, 1f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f));
        AssertFloat(movingAway.VelocityPx.X).IsEqualApprox(-1.5f, 0.0001f);

        var clampFar = StepR(
            State(velocity: new Vector3(10f, 1f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(100f, 0f, 0f),
                horizontalDistance: 100f));
        AssertFloat(clampFar.VelocityPx.X).IsEqualApprox(7f, 0.0001f);

        var exactOffset = StepR(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f));
        AssertFloat(exactOffset.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        // Lateral Z component survives heading-projected steering.
        var lateral = StepR(
            State(velocity: new Vector3(4f, 1f, 2f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f));
        AssertFloat(lateral.VelocityPx.X).IsEqualApprox(4.3f, 0.0001f);
        AssertFloat(lateral.VelocityPx.Z).IsEqualApprox(2f, 0.0001f);

        // No center LOS: no steering, only neighbor separation/timer.
        var noLos = StepR(
            State(velocity: new Vector3(4f, 1f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: false,
                toTarget: new Vector3(400f, 0f, 0f),
                horizontalDistance: 400f, verticalBottomDelta: 100f));
        AssertFloat(noLos.VelocityPx.X).IsEqualApprox(4f, 0.0001f);
        AssertFloat(noLos.VelocityPx.Y).IsEqualApprox(1f, 0.0001f);

        // Vertical bottom delta deadzone 20px, damp .8 then steer .3.
        var above = StepR(
            State(velocity: new Vector3(0f, -2f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f, verticalBottomDelta: 50f));
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(-1.3f, 0.0001f);
        var below = StepR(
            State(velocity: new Vector3(0f, 2f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f, verticalBottomDelta: -50f));
        AssertFloat(below.VelocityPx.Y).IsEqualApprox(1.3f, 0.0001f);
        var deadzone = StepR(
            State(velocity: new Vector3(0f, -2f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f, verticalBottomDelta: 20f));
        AssertFloat(deadzone.VelocityPx.Y).IsEqualApprox(-2f, 0.0001f);
        var deadzoneLow = StepR(
            State(velocity: new Vector3(0f, 2f, 0f), ai2: 1f),
            Ctx(targetValid: true, onFloor: false, centerLos: true,
                toTarget: new Vector3(300f, 0f, 0f),
                horizontalDistance: 300f, verticalBottomDelta: -20f));
        AssertFloat(deadzoneLow.VelocityPx.Y).IsEqualApprox(2f, 0.0001f);

        // Jump trigger: player center > 128px above (100 + height 56/2),
        // grounded -> vy +5, ai2=1; full state then gravity .1 -> 4.9 and
        // generic speed +.07.
        var jump = Enemy.StepAi003FighterState(
            State(), Enemy.ResolveAi003FighterProfile("VortexRifleman"),
            Ctx(onFloor: true, targetValid: true, centerLos: true,
                toTarget: new Vector3(0f, 128.1f, 0f),
                horizontalDistance: 0f, verticalDelta: 128.1f));
        AssertFloat(jump.Ai2).IsEqual(1f);
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(4.9f, 0.0001f);
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        var boundary = StepR(
            State(), Ctx(onFloor: true, targetValid: true, centerLos: true,
                toTarget: new Vector3(0f, 128f, 0f),
                horizontalDistance: 0f, verticalDelta: 128f));
        AssertBool(boundary.JumpedThisTick).IsFalse();
        AssertFloat(boundary.VelocityPx.Y).IsEqual(0f);

        var noLosJump = StepR(
            State(), Ctx(onFloor: true, targetValid: true, centerLos: false,
                toTarget: new Vector3(0f, 200f, 0f),
                horizontalDistance: 0f, verticalDelta: 200f));
        AssertBool(noLosJump.JumpedThisTick).IsFalse();

        // Midair flag scan zeroes the upward velocity, keeps ai2=1; full
        // state hover gravity .1 then yields -0.1.
        var airJump = Enemy.StepAi003FighterState(
            State(), Enemy.ResolveAi003FighterProfile("VortexRifleman"),
            Ctx(onFloor: false, targetValid: true, centerLos: true,
                toTarget: new Vector3(0f, 200f, 0f),
                horizontalDistance: 0f, verticalDelta: 200f));
        AssertBool(airJump.JumpedThisTick).IsTrue();
        AssertFloat(airJump.Ai2).IsEqual(1f);
        AssertFloat(airJump.VelocityPx.Y).IsEqualApprox(-0.1f, 0.0001f);

        // Neighbor separation < 30px Manhattan, push .15; exactly 30 ignored.
        var near = StepR(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f),
            Ctx(onFloor: false, neighbors:
                new[] { new Vector3(20f, -9f, 0f) }));
        AssertFloat(near.VelocityPx.X).IsEqualApprox(-0.15f, 0.0001f);
        AssertFloat(near.VelocityPx.Y).IsEqualApprox(1.15f, 0.0001f);

        var exact = StepR(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f),
            Ctx(onFloor: false, neighbors:
                new[] { new Vector3(20f, -10f, 0f) }));
        AssertFloat(exact.VelocityPx.X).IsEqual(0f);
        AssertFloat(exact.VelocityPx.Y).IsEqual(1f);

        var aboveNeighbor = StepR(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f),
            Ctx(onFloor: false, neighbors:
                new[] { new Vector3(0f, 10f, 0f) }));
        AssertFloat(aboveNeighbor.VelocityPx.X).IsEqualApprox(0.15f, 0.0001f);
        AssertFloat(aboveNeighbor.VelocityPx.Y).IsEqualApprox(0.85f, 0.0001f);

        var flatDiagonal = StepR(
            State(velocity: new Vector3(0f, 1f, 0f), ai2: 1f),
            Ctx(onFloor: false, neighbors:
                new[] { new Vector3(3f, 0f, 4f) }));
        AssertFloat(flatDiagonal.VelocityPx.X).IsEqualApprox(-0.09f, 0.0001f);
        AssertFloat(flatDiagonal.VelocityPx.Z).IsEqualApprox(-0.12f, 0.0001f);
        AssertFloat(flatDiagonal.VelocityPx.Y).IsEqualApprox(0.85f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TimerAimFireVolleyJitterAndChaseMath()
    {
        // localAI3 == 0 initializes to 1 and ai3 = -120, then the same tick's
        // negative countdown increments to -119.
        var init = StepR(
            State(localAi3: 0f, ai3: 0f), Ctx());
        AssertFloat(init.LocalAi3).IsEqual(1f);
        AssertFloat(init.Ai3).IsEqual(-119f);

        // Negative timer counts up; at -1 it becomes 0, then the aim gate
        // adjusts from 0 (+1 valid, clamped 0 invalid).
        var tickUp = StepR(State(ai3: -1f), Ctx());
        AssertFloat(tickUp.Ai3).IsEqual(0f);
        var validAtZero = StepR(
            State(ai3: -1f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(200f, 0f, 0f),
                horizontalDistance: 200f));
        AssertFloat(validAtZero.Ai3).IsEqual(1f);

        // Aim gate: < 800px Euclidean, |vertical| <= horizontal, center LOS.
        var gateOk = StepR(
            State(ai3: 5f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(700f, 0f, 0f),
                horizontalDistance: 700f, targetCenterDistance: 799.9f));
        AssertFloat(gateOk.Ai3).IsEqual(6f);
        var gateFar = StepR(
            State(ai3: 5f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(800f, 0f, 0f),
                horizontalDistance: 800f, targetCenterDistance: 800f));
        AssertFloat(gateFar.Ai3).IsEqual(4f);
        var gateSteep = StepR(
            State(ai3: 5f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(300f, 301f, 0f),
                horizontalDistance: 300f, verticalDelta: 301f));
        AssertFloat(gateSteep.Ai3).IsEqual(4f);
        var gateSteepEdge = StepR(
            State(ai3: 5f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(300f, 300f, 0f),
                horizontalDistance: 300f, verticalDelta: 300f));
        AssertFloat(gateSteepEdge.Ai3).IsEqual(6f);
        var gateNoLos = StepR(
            State(ai3: 5f),
            Ctx(targetValid: true, centerLos: false,
                toTarget: new Vector3(200f, 0f, 0f),
                horizontalDistance: 200f));
        AssertFloat(gateNoLos.Ai3).IsEqual(4f);
        var gateInvalid = StepR(
            State(ai3: 5f),
            Ctx(targetValid: false, centerLos: true,
                toTarget: new Vector3(200f, 0f, 0f),
                horizontalDistance: 200f));
        AssertFloat(gateInvalid.Ai3).IsEqual(4f);

        // Post-shot cooldown: 31..39 increments; 39 -> 40 resets to -150.
        var cooldown = StepR(State(ai3: 31f), Ctx());
        AssertFloat(cooldown.Ai3).IsEqual(32f);
        var cooldownEnd = StepR(State(ai3: 39f), Ctx());
        AssertFloat(cooldownEnd.Ai3).IsEqual(-150f);

        // Fire at ai3 == 30: increments to 31, origin = heading*30 + Down*2,
        // stationary chase -> speed 20 toward target from chaser / 2 = 10.
        var fire = StepR(
            State(ai3: 30f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(200f, 0f, 0f),
                horizontalDistance: 200f,
                jitter1: new Vector2(0.5f, -0.25f),
                jitter2: new Vector2(-0.8f, 0.8f),
                jitter3: new Vector2(0.1f, 0.2f)));
        AssertBool(fire.VortexRiflemanShotTriggered).IsTrue();
        AssertFloat(fire.Ai3).IsEqual(31f);
        AssertFloat(fire.VortexRiflemanShotOriginOffsetPx.X)
            .IsEqualApprox(30f, 0.0001f);
        AssertFloat(fire.VortexRiflemanShotOriginOffsetPx.Y)
            .IsEqualApprox(-2f, 0.0001f);
        AssertFloat(fire.VortexRiflemanShotOriginOffsetPx.Z).IsEqual(0f);

        float dx = 170f;
        float dy = 2f;
        float chaseDist = MathF.Sqrt(dx * dx + dy * dy);
        float baseVx = dx / chaseDist * 10f;
        float baseVy = dy / chaseDist * 10f;
        AssertFloat(fire.VortexRiflemanShotVelocity0Px.X)
            .IsEqualApprox(baseVx, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity0Px.Y)
            .IsEqualApprox(baseVy, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity1Px.X)
            .IsEqualApprox(baseVx + 0.5f, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity1Px.Y)
            .IsEqualApprox(baseVy + 0.25f, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity2Px.X)
            .IsEqualApprox(baseVx - 0.8f, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity2Px.Y)
            .IsEqualApprox(baseVy - 0.8f, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity3Px.X)
            .IsEqualApprox(baseVx + 0.1f, 0.001f);
        AssertFloat(fire.VortexRiflemanShotVelocity3Px.Y)
            .IsEqualApprox(baseVy - 0.2f, 0.001f);

        // Moving target: runner velocity uses player velocity *0.5 /2 = *0.25.
        var fireMoving = StepR(
            State(ai3: 30f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(200f, 0f, 0f),
                horizontalDistance: 200f,
                targetVelocity: new Vector3(8f, 0f, 0f)));
        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            new Vector3(30f, -2f, 0f), 20f, new Vector3(200f, 0f, 0f),
            new Vector3(2f, 0f, 0f), out Vector3 chaseV, out _)).IsTrue();
        AssertFloat(fireMoving.VortexRiflemanShotVelocity0Px.X)
            .IsEqualApprox(chaseV.X / 2f, 0.001f);
        AssertFloat(fireMoving.VortexRiflemanShotVelocity0Px.Y)
            .IsEqualApprox(chaseV.Y / 2f, 0.001f);

        // No interception (runner recedes at 25 px/tick > chaser 20): base
        // DirectionTo * 20 is kept unhalved.
        var noChase = StepR(
            State(ai3: 30f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: new Vector3(100f, 0f, 0f),
                horizontalDistance: 100f,
                targetVelocity: new Vector3(100f, 0f, 0f)));
        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            new Vector3(30f, -2f, 0f), 20f, new Vector3(100f, 0f, 0f),
            new Vector3(25f, 0f, 0f), out _, out _)).IsFalse();
        float noChaseLen = noChase.VortexRiflemanShotVelocity0Px.Length();
        AssertFloat(noChaseLen).IsEqualApprox(20f, 0.0001f);
        AssertFloat(noChase.VortexRiflemanShotVelocity0Px.X)
            .IsEqualApprox(20f, 0.001f);
        AssertFloat(noChase.VortexRiflemanShotVelocity0Px.Y)
            .IsEqual(0f);

        // Zero target delta falls back to heading before chase; the muzzle
        // offset still yields a 10 px/update interception velocity.
        var zeroDelta = StepR(
            State(ai3: 30f),
            Ctx(targetValid: true, centerLos: true,
                toTarget: Vector3.Zero, horizontalDistance: 0f));
        AssertBool(zeroDelta.VortexRiflemanShotTriggered).IsTrue();
        AssertFloat(zeroDelta.VortexRiflemanShotVelocity0Px.Length())
            .IsEqualApprox(10f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChargeMathDamageKnockbackProjectileConstantsAndAudio()
    {
        AssertInt(LunarEnemy.LunarAi003RiflemanNpcId).IsEqual(425);
        AssertFloat(LunarEnemy.LunarAi003RiflemanBaseKnockbackResist)
            .IsEqual(0.4f);
        AssertInt(LunarEnemy.LunarAi003RiflemanProjectileCount).IsEqual(4);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileJitterPx)
            .IsEqual(0.8f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileTimeLeftUpdates)
            .IsEqual(600f);
        AssertInt(LunarEnemy.LunarAi003RiflemanProjectileExtraUpdates)
            .IsEqual(2);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileLifeSeconds)
            .IsEqualApprox(600f / 180f, 0.0001f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileDamageNormal)
            .IsEqual(75f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileDamageExpert)
            .IsEqual(50f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectilePixelSize)
            .IsEqual(0.03125f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileRadius)
            .IsEqual(0.125f);
        AssertString(LunarEnemy.LunarAi003RiflemanProjectileSprite)
            .IsEqual("Projectile_577");
        AssertFloat(LunarEnemy.LunarAi003RiflemanMuzzleForwardPx)
            .IsEqual(30f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanMuzzleDownPx)
            .IsEqual(2f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanFireSpeedPx)
            .IsEqual(20f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanFireDivisor)
            .IsEqual(2f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanRunVelocityScale)
            .IsEqual(0.5f);

        // GetAttackDamage_ForProjectiles(75,50) then hostile scaling
        // (Journey .5 truncates 37.5 to 37).
        AssertInt(LunarEnemy.ResolveLunarAi003RiflemanShotDamage("Journey"))
            .IsEqual(37);
        AssertInt(LunarEnemy.ResolveLunarAi003RiflemanShotDamage("Classic"))
            .IsEqual(75);
        AssertInt(LunarEnemy.ResolveLunarAi003RiflemanShotDamage("Expert"))
            .IsEqual(100);
        AssertInt(LunarEnemy.ResolveLunarAi003RiflemanShotDamage("Master"))
            .IsEqual(150);
        AssertInt(LunarEnemy.ResolveLunarAi003RiflemanShotDamage("Legendary"))
            .IsEqual(150);

        AssertFloat(
            LunarEnemy.ResolveLunarAi003RiflemanKnockbackResist(null))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003RiflemanKnockbackResist("Classic"))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003RiflemanKnockbackResist("Expert"))
            .IsEqualApprox(0.36f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003RiflemanKnockbackResist("Master"))
            .IsEqualApprox(0.32f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003RiflemanKnockbackResist("Legendary"))
            .IsEqualApprox(0.32f, 0.0001f);

        // Projectile 577 extraUpdates=2 (3 updates/tick): 10 px/update becomes
        // 10 * 3 * .03125 * 60 = 56.25 world units/s.
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileWorldVelocity(
            new Vector3(10f, 0f, 0f)).X).IsEqualApprox(56.25f, 0.0001f);
        AssertFloat(LunarEnemy.LunarAi003RiflemanProjectileWorldVelocity(
            new Vector3(0f, -2f, 0f)).Y).IsEqualApprox(-11.25f, 0.0001f);

        // Utils.GetChaseResults generalized cases.
        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            Vector3.Zero, 20f, new Vector3(70f, 0f, 0f), Vector3.Zero,
            out Vector3 v0, out float t0)).IsTrue();
        AssertFloat(t0).IsEqualApprox(3.5f, 0.0001f);
        AssertFloat(v0.X).IsEqualApprox(20f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            Vector3.Zero, 20f, new Vector3(100f, 0f, 0f),
            new Vector3(4f, 0f, 0f), out Vector3 v1, out float t1)).IsTrue();
        AssertFloat(t1).IsEqualApprox(6.25f, 0.0001f);
        AssertFloat(v1.X).IsEqualApprox(20f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            Vector3.Zero, 20f, new Vector3(70f, 0f, 0f),
            new Vector3(-4f, 0f, 0f), out Vector3 v2, out float t2)).IsTrue();
        AssertFloat(t2).IsEqualApprox(70f / 24f, 0.0001f);
        AssertFloat(v2.X).IsEqualApprox(20f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            Vector3.Zero, 20f, new Vector3(100f, 0f, 0f),
            new Vector3(25f, 0f, 0f), out _, out _)).IsFalse();

        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            new Vector3(5f, 5f, 5f), 20f, new Vector3(5f, 5f, 5f),
            new Vector3(9f, 0f, 0f), out Vector3 v3, out float t3)).IsTrue();
        AssertFloat(t3).IsEqual(0f);
        AssertFloat(v3.Length()).IsEqual(0f);

        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            Vector3.Zero, 20f, new Vector3(0f, 50f, 0f), Vector3.Zero,
            out Vector3 v4, out float t4)).IsTrue();
        AssertFloat(t4).IsEqualApprox(2.5f, 0.0001f);
        AssertFloat(v4.Y).IsEqualApprox(20f, 0.0001f);

        AssertBool(LunarEnemy.TryLunarAi003RiflemanChase(
            Vector3.Zero, 0f, new Vector3(50f, 0f, 0f), Vector3.Zero,
            out _, out _)).IsFalse();

        // Projectile 577 audio mappings: Item_36 first tick, Item_10 tile hit.
        AssertString(BossHazardProjectile.ResolveFirstTickSpawnSound(
            "Projectile_577")).IsEqual("Item_36");
        var cues = BossHazardProjectile.ResolveFirstTickSpawnSoundChoices(
            "Projectile_577");
        AssertInt(cues.Length).IsEqual(1);
        AssertString(cues[0]).IsEqual("Item_36");
        AssertString(BossHazardProjectile.ResolveKillCue("Projectile_577"))
            .IsEqual("Item_10");
    }
}
