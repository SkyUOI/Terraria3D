using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-SOLAR-DRAKANIAN: profile and AI_003 behavior for
/// SolarDrakanian / SolarSpearman 518 (NPC.cs 12935-12945, 49145-49188,
/// 50548-50808, 50823-50850).
/// </summary>
[TestSuite]
public partial class Ai003SolarDrakanianTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = false,
        bool onFloor = true, bool moved = true, bool justHit = false,
        bool discouraged = false, bool dayAboveSurface = false,
        bool aheadFootSolid = false, bool aheadTorsoBlocked = false,
        bool aheadHeadBlocked = false, bool aheadAboveHeadBlocked = false,
        bool stepUpPossible = false, bool ledgeNoFloor = false,
        bool targetAtOrAboveBottom = false, bool expertJump = false,
        float horizDist = 500f, float vertDelta = 0f,
        float targetCenterDist = 500f, bool doorAhead = false,
        bool doorLocked = false, bool bloodMoon = false,
        bool goodWorld = false, bool doorGraveyardSkip = false,
        bool insideUnbreakableWalls = false, bool expertMode = false) => new()
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            AheadFootSolid = aheadFootSolid,
            AheadTorsoBlocked = aheadTorsoBlocked,
            AheadHeadBlocked = aheadHeadBlocked,
            AheadAboveHeadBlocked = aheadAboveHeadBlocked,
            StepUpPossible = stepUpPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = vertDelta,
            TargetCenterDistancePx = targetCenterDist,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = doorGraveyardSkip,
            InsideUnbreakableWalls = insideUnbreakableWalls,
            ExpertMode = expertMode,
            LifeFraction = 1f,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileSpeed5BranchDayDiscouragedStuckAndDoors()
    {
        foreach (string alias in new[]
                 {
                     "SolarDrakanian", "SolarSpearman", "Drakanian",
                     "LunarEnemy_518",
                 })
        {
            var resolved = Enemy.ResolveAi003FighterProfile(alias);
            AssertBool(resolved.Valid).OverrideFailureMessage(alias).IsTrue();
            AssertFloat(resolved.BaseMaxSpeedPx).IsEqual(5f);
            AssertFloat(resolved.AccelPx).IsEqual(0.1f);
            AssertFloat(resolved.Drag).IsEqual(0.95f);
            AssertBool(resolved.DoorPushAllowed).IsTrue();
            AssertBool(resolved.DoorNeedsBloodMoon).IsFalse();
            AssertBool(resolved.NoJump).IsFalse();
            AssertBool(resolved.DayDiscouragedImmune).IsFalse();
            AssertBool(resolved.HasSolarDrakanian).IsTrue();
            AssertBool(resolved.SkipStuckWhileAttacking).IsFalse();
            AssertBool(resolved.SkipStuckCounter).IsFalse();
            AssertBool(resolved.HasMartianBusyAction).IsFalse();
            AssertBool(resolved.CanLunge).IsFalse();
            AssertBool(resolved.HasSwipeAttack).IsFalse();
        }

        AssertInt(LunarEnemy.LunarAi003DrakanianNpcId).IsEqual(518);
        AssertFloat(LunarEnemy.LunarAi003SolarDrakanianMaxSpeedPx)
            .IsEqual(5f);
        AssertFloat(LunarEnemy.LunarAi003DrakanianBaseKnockbackResist)
            .IsEqual(0.4f);

        var profile = Enemy.ResolveAi003FighterProfile("SolarDrakanian");

        // Speed-5 branch: 0 -> +.1, cap 5, overspeed x.95 when Y==0
        // (including airborne Y==0), not when Y!=0.
        var speed = Enemy.StepAi003FighterState(
            State(), profile, Ctx());
        AssertFloat(speed.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        var maxSpeed = State();
        for (int i = 0; i < 60; i++)
            maxSpeed = Enemy.StepAi003FighterState(maxSpeed, profile, Ctx());
        AssertFloat(maxSpeed.VelocityPx.X).IsEqualApprox(5f, 0.0001f);
        var overGround = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), profile, Ctx());
        AssertFloat(overGround.VelocityPx.X).IsEqualApprox(5.7f, 0.0001f);
        var overAirZeroY = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(overAirZeroY.VelocityPx.X)
            .IsEqualApprox(5.7f, 0.0001f);
        AssertFloat(overAirZeroY.VelocityPx.Y)
            .IsEqualApprox(-0.3f, 0.0001f);
        var overAirFalling = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(overAirFalling.VelocityPx.X).IsEqualApprox(6f, 0.0001f);
        AssertFloat(overAirFalling.VelocityPx.Y)
            .IsEqualApprox(0.7f, 0.0001f);
        var reverse = Enemy.StepAi003FighterState(
            State(heading: Vector3.Left,
                velocity: new Vector3(-0.5f, 0f, 0f)), profile,
            Ctx(targetHeading: Vector3.Left));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.6f, 0.0001f);

        // Default gravity .3 / maxFall 10.
        var fall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-0.4f, 0.0001f);
        AssertFloat(fall.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        var maxFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(maxFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);

        // Stuck counter always active; wrongWay/justHit/PlayerOverlap rules.
        var stuck = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuck.Ai3).IsEqual(6f);
        var wrongWay = Enemy.StepAi003FighterState(
            State(ai3: 5f, velocity: new Vector3(-1f, 0f, 0f)), profile,
            Ctx(moved: true));
        AssertFloat(wrongWay.Ai3).IsEqual(6f);
        var hitReset = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false, justHit: true));
        AssertFloat(hitReset.Ai3).IsEqual(0f);

        // Day-discouraged surface: target branch skipped, DespawnEncouraged
        // set, idle flip timer advances, heading not turned toward target.
        var day = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(targetValid: true, targetHeading: Vector3.Left,
                discouraged: true, dayAboveSurface: true, moved: true));
        AssertBool(day.DespawnEncouraged).IsTrue();
        AssertFloat(day.Ai0).IsEqual(1f);
        AssertFloat(day.Heading.X).IsEqual(1f);
        AssertFloat(day.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        // Same ctx with discouraged=false (night/underground) chases target.
        var night = Enemy.StepAi003FighterState(
            State(), profile,
            Ctx(targetValid: true, targetHeading: Vector3.Left,
                discouraged: false, dayAboveSurface: true, moved: true));
        AssertBool(night.DespawnEncouraged).IsFalse();
        AssertFloat(night.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertFloat(night.VelocityPx.X).IsEqualApprox(-0.1f, 0.0001f);

        // Busy ai2>0 does not skip the day idle/despawn branch for 518
        // (CanBeBusyWithAction false), then DoorPushAllowed with no door
        // clears door counters.
        var dayBusy = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 5f), profile,
            Ctx(discouraged: true, dayAboveSurface: true, moved: true));
        AssertBool(dayBusy.DespawnEncouraged).IsTrue();
        AssertFloat(dayBusy.Ai0).IsEqual(1f);
        AssertFloat(dayBusy.Ai1).IsEqual(0f);
        AssertFloat(dayBusy.Ai2).IsEqual(0f);

        // Door push: 60 ticks -> progress +5; second push opens door at 10;
        // locked door raises stuck counter; no door resets counters.
        var push1 = Enemy.StepAi003FighterState(
            State(ai1: 0f, ai2: 59f), profile,
            Ctx(doorAhead: true));
        AssertFloat(push1.Ai2).IsEqual(0f);
        AssertFloat(push1.Ai1).IsEqual(5f);
        AssertBool(push1.DoorInteractRequested).IsFalse();
        var push2 = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f), profile,
            Ctx(doorAhead: true));
        AssertFloat(push2.Ai2).IsEqual(0f);
        AssertFloat(push2.Ai1).IsEqual(10f);
        AssertBool(push2.DoorInteractRequested).IsTrue();
        var locked = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f), profile,
            Ctx(doorAhead: true, doorLocked: true));
        AssertFloat(locked.Ai1).IsEqual(10f);
        AssertBool(locked.DoorInteractRequested).IsTrue();
        AssertFloat(locked.Ai3).IsEqual(60f);
        var noDoorReset = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 30f), profile,
            Ctx(doorAhead: false));
        AssertFloat(noDoorReset.Ai1).IsEqual(0f);
        AssertFloat(noDoorReset.Ai2).IsEqual(0f);

        // Normal flag5 two-block obstacle jump is enabled.
        var jump = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(aheadHeadBlocked: true, aheadAboveHeadBlocked: false));
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void KnockbackResistanceScaling()
    {
        AssertFloat(
            LunarEnemy.ResolveLunarAi003DrakanianKnockbackResist(null))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003DrakanianKnockbackResist("Journey"))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003DrakanianKnockbackResist("Classic"))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003DrakanianKnockbackResist("Expert"))
            .IsEqualApprox(0.36f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003DrakanianKnockbackResist("Master"))
            .IsEqualApprox(0.32f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003DrakanianKnockbackResist("Legendary"))
            .IsEqualApprox(0.32f, 0.0001f);
    }
}
