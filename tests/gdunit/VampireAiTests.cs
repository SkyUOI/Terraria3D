using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-VAMPIRE: pure vanilla values for Vampire (159) AI_003 speed
/// branch and VampireBat (158) AI_014 flight, daytime flee, erratic drift and
/// bidirectional transform boundaries.
/// </summary>
[TestSuite]
public partial class VampireAiTests
{
    private static Enemy.Ai003FighterState FighterState(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext FighterCtx(
        Vector3? targetHeading = null, bool targetValid = true,
        bool discouraged = false, bool dayAbove = false, bool onFloor = true,
        float targetCenterDist = 900f)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAbove,
            OnFloor = onFloor,
            MovedHorizontally = true,
            LifeFraction = 1f,
            TargetCenterDistancePx = targetCenterDist,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VampireProfileAndDayDiscouragementMatchVanilla()
    {
        var vampire = Enemy.ResolveAi003FighterProfile("Vampire");
        AssertBool(vampire.Valid).IsTrue();
        AssertBool(vampire.HasVampire).IsTrue();
        AssertFloat(vampire.BaseMaxSpeedPx).IsEqual(6f);
        AssertFloat(vampire.AccelPx).IsEqual(0.07f);
        AssertFloat(vampire.Drag).IsEqual(0.8f);
        AssertBool(vampire.DoorPushAllowed).IsTrue();
        AssertBool(vampire.DoorNeedsBloodMoon).IsFalse();
        AssertBool(vampire.DayDiscouragedImmune).IsFalse();
        AssertFloat(Enemy.Ai003FighterVampireCounterDrag).IsEqual(0.95f);
        AssertFloat(Enemy.Ai003FighterVampireReversalDrag).IsEqual(0.99f);
        AssertFloat(Enemy.Ai003FighterVampireGroundDrag).IsEqual(0.8f);
        AssertFloat(Enemy.Ai003FighterVampireTransformDistancePx).IsEqual(300f);

        var state = FighterState();
        state = Enemy.StepAi003FighterState(state, vampire,
            FighterCtx(targetValid: false, discouraged: true, dayAbove: true));
        AssertBool(state.DespawnEncouraged).IsTrue();
        AssertBool(state.VampireBatTransformTriggered).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VampireSpeedBranchMatchesVanilla()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Vampire");

        // Standstill facing the target: 0 -> +0.07 px/tick.
        var run = FighterState();
        run = Enemy.StepAi003FighterState(run, profile, FighterCtx());
        AssertFloat(run.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        AssertFloat(run.VelocityPx.Y).IsEqual(0f);

        // Grounded speed > 6 drags x0.8 and skips acceleration: 6.5 -> 5.2.
        var over = FighterState(velocity: new Vector3(6.5f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, profile, FighterCtx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(5.2f, 0.0001f);

        // Airborne speed > 6 keeps velocity; gravity 0.3 applies afterward.
        var airOver = FighterState(velocity: new Vector3(6.5f, 1f, 0f));
        airOver = Enemy.StepAi003FighterState(airOver, profile,
            FighterCtx(onFloor: false));
        AssertFloat(airOver.VelocityPx.X).IsEqualApprox(6.5f, 0.0001f);
        AssertFloat(airOver.VelocityPx.Y).IsEqualApprox(0.7f, 0.0001f);

        // Facing +X while moving left: counter x0.95, grounded reversal x0.99,
        // then +0.07 = -0.8705 px/tick.
        var counter = FighterState(velocity: new Vector3(-1f, 0f, 0f));
        counter = Enemy.StepAi003FighterState(counter, profile,
            FighterCtx(targetValid: false, discouraged: true));
        AssertFloat(counter.VelocityPx.X).IsEqualApprox(-0.8705f, 0.0001f);

        // Symmetric facing -X while moving right ends at +0.8705.
        var counterLeft = FighterState(heading: Vector3.Left,
            velocity: new Vector3(1f, 0f, 0f));
        counterLeft = Enemy.StepAi003FighterState(counterLeft, profile,
            FighterCtx(targetValid: false, discouraged: true));
        AssertFloat(counterLeft.VelocityPx.X).IsEqualApprox(0.8705f, 0.0001f);

        // 5.96 + 0.07 caps at 6; exactly 6 never accelerates again.
        var cap = FighterState(velocity: new Vector3(5.96f, 0f, 0f));
        cap = Enemy.StepAi003FighterState(cap, profile, FighterCtx());
        AssertFloat(cap.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
        var atCap = FighterState(velocity: new Vector3(6f, 0f, 0f));
        atCap = Enemy.StepAi003FighterState(atCap, profile, FighterCtx());
        AssertFloat(atCap.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VampireRevertsOnlyBeyond300Pixels()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Vampire");

        var atLimit = Enemy.StepAi003FighterState(
            FighterState(), profile, FighterCtx(targetCenterDist: 300f));
        AssertBool(atLimit.VampireBatTransformTriggered).IsFalse();

        var beyond = Enemy.StepAi003FighterState(
            FighterState(), profile, FighterCtx(targetCenterDist: 300.01f));
        AssertBool(beyond.VampireBatTransformTriggered).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VampireBatFlightDayFleeAndDriftMatchVanilla()
    {
        var right = Enemy.StepVampireBatMovement(new Enemy.DemonState(),
            new Vector3(300f, 0f, 0f), daySurface: false, eclipse: false);
        AssertFloat(right.VelocityPxPerTick.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(right.VelocityPxPerTick.Y).IsEqual(0f);

        // Moving right while turning left: -0.2 to 0.8, then counter +0.05.
        var counter = Enemy.StepVampireBatMovement(new Enemy.DemonState
        {
            VelocityPxPerTick = new Vector3(1f, 0f, 0f),
        }, new Vector3(-300f, 0f, 0f), daySurface: false, eclipse: false);
        AssertFloat(counter.VelocityPxPerTick.X).IsEqualApprox(0.85f, 0.0001f);

        // Fast acceleration while still moving the other way: -5+0.2+0.1=-4.7.
        var fast = Enemy.StepVampireBatMovement(new Enemy.DemonState
        {
            VelocityPxPerTick = new Vector3(-5f, 0f, 0f),
        }, new Vector3(300f, 0f, 0f), daySurface: false, eclipse: false);
        AssertFloat(fast.VelocityPxPerTick.X).IsEqualApprox(-4.7f, 0.0001f);

        var up = Enemy.StepVampireBatMovement(new Enemy.DemonState(),
            new Vector3(0f, 300f, 0f), daySurface: false, eclipse: false);
        AssertFloat(up.VelocityPxPerTick.Y).IsEqualApprox(0.2f, 0.0001f);
        var down = Enemy.StepVampireBatMovement(new Enemy.DemonState(),
            new Vector3(0f, -300f, 0f), daySurface: false, eclipse: false);
        AssertFloat(down.VelocityPxPerTick.Y).IsEqualApprox(-0.2f, 0.0001f);

        var clamped = Enemy.StepVampireBatMovement(new Enemy.DemonState
        {
            VelocityPxPerTick = new Vector3(6.9f, 0f, 0f),
        }, new Vector3(300f, 0f, 0f), daySurface: false, eclipse: false);
        AssertFloat(clamped.VelocityPxPerTick.X)
            .IsEqualApprox(Enemy.VampireBatMaxSpeedPx, 0.0001f);

        // Daytime above surface: directionY=-1 (up) and horizontal flips away.
        var fleeRight = Enemy.StepVampireBatMovement(new Enemy.DemonState(),
            new Vector3(300f, -300f, 0f), daySurface: true, eclipse: false);
        AssertFloat(fleeRight.VelocityPxPerTick.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(fleeRight.VelocityPxPerTick.Y).IsEqualApprox(0.2f, 0.0001f);
        var fleeLeft = Enemy.StepVampireBatMovement(new Enemy.DemonState(),
            new Vector3(-300f, 300f, 0f), daySurface: true, eclipse: false);
        AssertFloat(fleeLeft.VelocityPxPerTick.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(fleeLeft.VelocityPxPerTick.Y).IsEqualApprox(0.2f, 0.0001f);

        // Solar eclipse suppresses daytime flee and uses normal chase.
        var eclipse = Enemy.StepVampireBatMovement(new Enemy.DemonState(),
            new Vector3(300f, -300f, 0f), daySurface: true, eclipse: true);
        AssertFloat(eclipse.VelocityPxPerTick.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(eclipse.VelocityPxPerTick.Y).IsEqualApprox(-0.2f, 0.0001f);

        // ai[1] increments twice per tick.
        var idle = Enemy.StepVampireBatDrift(new Enemy.DemonState(),
            wet: false, canHit: true);
        AssertFloat(idle.HoverTimer).IsEqual(2f);
        AssertFloat(idle.ErraticTimer).IsEqual(0f);

        // >200 with dry target + LOS resets ai[1] then runs general drift:
        // erratic ai[2] 0->1 (down) applies vx -0.2, vy -0.1.
        var drift = Enemy.StepVampireBatDrift(new Enemy.DemonState
        {
            HoverTimer = 199f,
        }, wet: false, canHit: true);
        AssertFloat(drift.HoverTimer).IsEqual(0f);
        AssertFloat(drift.ErraticTimer).IsEqual(1f);
        AssertFloat(drift.VelocityPxPerTick.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(drift.VelocityPxPerTick.Y).IsEqualApprox(-0.1f, 0.0001f);

        // Wet or blocked LOS keeps ai[1] (199+2=201), and >1000 wraps to 0.
        var blocked = Enemy.StepVampireBatDrift(new Enemy.DemonState
        {
            HoverTimer = 199f,
        }, wet: true, canHit: false);
        AssertFloat(blocked.HoverTimer).IsEqual(201f);
        AssertFloat(blocked.ErraticTimer).IsEqual(1f);
        var wrap = Enemy.StepVampireBatDrift(new Enemy.DemonState
        {
            HoverTimer = 999f,
        }, wet: true, canHit: false);
        AssertFloat(wrap.HoverTimer).IsEqual(0f);
        AssertFloat(wrap.ErraticTimer).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VampireBatTransformConditionsMatchVanilla()
    {
        AssertBool(Enemy.ShouldVampireBatTransform(199.99f, 2f, 1f, true))
            .IsTrue();
        AssertBool(Enemy.ShouldVampireBatTransform(200f, 2f, 1f, true))
            .IsFalse();
        AssertBool(Enemy.ShouldVampireBatTransform(100f, 1f, 1f, true))
            .IsFalse();
        AssertBool(Enemy.ShouldVampireBatTransform(100f, 0.5f, 1f, true))
            .IsFalse();
        AssertBool(Enemy.ShouldVampireBatTransform(100f, 2f, 1f, false))
            .IsFalse();
    }
}
