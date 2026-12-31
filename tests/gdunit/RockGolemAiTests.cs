using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-ROCK-GOLEM: pure vanilla Rock Golem 631 AI_003 charge/fire state
/// machine and Projectile 909 acceleration/lifetime rules.
/// </summary>
[TestSuite]
public partial class RockGolemAiTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai2 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai2 = ai2,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = true,
        bool discouraged = false, bool dayAbove = false, bool onFloor = true,
        bool attackLos = true, float targetDist = 100f,
        bool playerOverlap = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAbove,
            OnFloor = onFloor,
            MovedHorizontally = true,
            AttackLineOfSight = attackLos,
            TargetCenterDistancePx = targetDist,
            PlayerOverlap = playerOverlap,
            LifeFraction = 1f,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RockGolemProfileAndConstantsMatchVanilla()
    {
        var golem = Enemy.ResolveAi003FighterProfile("RockGolem");
        AssertBool(golem.Valid).IsTrue();
        AssertBool(golem.HasRockGolem).IsTrue();
        AssertFloat(golem.BaseMaxSpeedPx).IsEqual(0.9f);
        AssertFloat(golem.AccelPx).IsEqual(0.07f);
        AssertFloat(golem.Drag).IsEqual(0.8f);
        AssertBool(golem.DoorPushAllowed).IsFalse();
        AssertBool(golem.DoorNeedsBloodMoon).IsFalse();
        AssertBool(golem.DayDiscouragedImmune).IsFalse();
        AssertFloat(Enemy.Ai003FighterRockGolemMaxSpeedPx).IsEqual(0.9f);
        AssertFloat(Enemy.Ai003FighterRockGolemTriggerDistancePx)
            .IsEqual(320f);
        AssertFloat(Enemy.Ai003FighterRockGolemEnterSpeedPx)
            .IsEqual(0.01f);
        AssertFloat(Enemy.Ai003FighterRockGolemChargeMax).IsEqual(100f);
        AssertFloat(Enemy.Ai003FighterRockGolemShotCharge).IsEqual(84f);
        AssertFloat(Enemy.Ai003FighterRockGolemResumeCharge).IsEqual(68f);
        AssertFloat(Enemy.Ai003FighterRockGolemProjectileSpeedPx)
            .IsEqual(8f);
        AssertInt(Enemy.Ai003FighterRockGolemProjectileDamage).IsEqual(20);
        AssertInt(Enemy.Ai003FighterRockGolemProjectileId).IsEqual(909);
        AssertInt(Enemy.Ai003FighterRockGolemBoulderId).IsEqual(99);

        var capped = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.89f, 0f, 0f)), golem,
            Ctx(targetDist: 400f));
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Projectile909AccelerationDragAndLifetimeMatchVanilla()
    {
        var state = RockGolemRockProjectile.InitialState(
            new Vector3(8f, 0f, 1f), frame: 3);
        AssertInt(state.Ai1).IsEqual(3);
        AssertInt(state.Ai0).IsEqual(0);
        AssertInt(state.TimeLeftTicks).IsEqual(3600);
        AssertBool(state.Finished).IsFalse();

        state = RockGolemRockProjectile.StepState(state);
        AssertInt(state.Ai0).IsEqual(1);
        AssertInt(state.TimeLeftTicks).IsEqual(3579);
        AssertFloat(state.VelocityPxPerTick.X).IsEqualApprox(8f, 0.0001f);
        AssertFloat(state.VelocityPxPerTick.Y).IsEqualApprox(0.7f, 0.0001f);
        AssertFloat(state.VelocityPxPerTick.Z).IsEqualApprox(1f, 0.0001f);

        for (int i = 0; i < 36; i++)
            state = RockGolemRockProjectile.StepState(state);
        AssertInt(state.Ai0).IsEqual(37);
        AssertFloat(state.VelocityPxPerTick.Y).IsEqualApprox(25.9f, 0.001f);
        AssertFloat(state.VelocityPxPerTick.X).IsEqualApprox(8f, 0.0001f);

        // Tick 38: AI_002 +0.7 then type-909 -0.4 downward, X/Z *0.97.
        state = RockGolemRockProjectile.StepState(state);
        AssertInt(state.Ai0).IsEqual(38);
        AssertFloat(state.VelocityPxPerTick.Y).IsEqualApprox(26.2f, 0.001f);
        AssertFloat(state.VelocityPxPerTick.X).IsEqualApprox(7.76f, 0.0001f);
        AssertFloat(state.VelocityPxPerTick.Z).IsEqualApprox(0.97f, 0.0001f);

        var life = RockGolemRockProjectile.InitialState(
            new Vector3(8f, 0f, 0f));
        int ticks = 0;
        while (!life.Finished && ticks < 500)
        {
            life = RockGolemRockProjectile.StepState(life);
            ticks++;
        }
        AssertBool(life.Finished).IsTrue();
        AssertInt(ticks).IsEqual(172);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RockGolemChargeStateMachineMatchesVanilla()
    {
        var golem = Enemy.ResolveAi003FighterProfile("RockGolem");

        // ai[2]==0 outside 320 px: standby sets ai[3] toward 65, stays 0.
        var far = Enemy.StepAi003FighterState(State(), golem,
            Ctx(targetDist: 400f));
        AssertFloat(far.Ai2).IsEqual(0f);
        AssertFloat(far.Ai3).IsGreaterEqual(65f);

        // Inside 320 px + LOS: ai[2]=100, ai[3]=0, velocity 0.01 along
        // heading then normal +0.07 accel = 0.08 on the same tick.
        var trigger = Enemy.StepAi003FighterState(State(), golem,
            Ctx(targetDist: 100f));
        AssertFloat(trigger.Ai2).IsEqual(100f);
        AssertFloat(trigger.Ai3).IsEqual(0f);
        AssertFloat(trigger.VelocityPx.X).IsEqualApprox(0.08f, 0.0001f);

        // ai[2]=68..99: increment, horizontal x0.9, early return (no +.07).
        var charge = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f), ai2: 68f), golem, Ctx());
        AssertFloat(charge.Ai2).IsEqual(69f);
        AssertFloat(charge.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);
        AssertBool(charge.DespawnEncouraged).IsFalse();

        // Horizontal stop clamp below 0.001.
        var stop = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.001f, 0f, 0f), ai2: 70f), golem, Ctx());
        AssertFloat(stop.VelocityPx.X).IsEqual(0f);

        // |velocity.Y| > 1 resets ai[2] to 0; gravity applies on early return.
        var aerial = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 2f, 0f), ai2: 68f), golem,
            Ctx(onFloor: false));
        AssertFloat(aerial.Ai2).IsEqual(0f);
        AssertFloat(aerial.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(aerial.VelocityPx.Y).IsEqualApprox(1.7f, 0.0001f);

        // ai[2] becomes 84 with clear LOS and no overlap: shot requested.
        var shot = Enemy.StepAi003FighterState(
            State(ai2: 83f), golem,
            Ctx(targetDist: 500f, attackLos: true, playerOverlap: false));
        AssertFloat(shot.Ai2).IsEqual(84f);
        AssertBool(shot.RockGolemProjectileTriggered).IsTrue();

        // Overlapping player or blocked LOS suppresses the shot.
        var overlap = Enemy.StepAi003FighterState(
            State(ai2: 83f), golem, Ctx(playerOverlap: true));
        AssertBool(overlap.RockGolemProjectileTriggered).IsFalse();
        var blocked = Enemy.StepAi003FighterState(
            State(ai2: 83f), golem, Ctx(attackLos: false));
        AssertBool(blocked.RockGolemProjectileTriggered).IsFalse();

        // Reaching 100 clamps, clears ai[3], sets velocity 0.01 and returns.
        var ready = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f), ai2: 99f, ai3: 12f),
            golem, Ctx());
        AssertFloat(ready.Ai2).IsEqual(100f);
        AssertFloat(ready.Ai3).IsEqual(0f);
        AssertFloat(ready.VelocityPx.X).IsEqualApprox(0.01f, 0.0001f);

        // ai[2]==100 grounded near/LOS resets to 68 and continues normal AI
        // (normal .07 acceleration from zero on this tick).
        var resume = Enemy.StepAi003FighterState(
            State(ai2: 100f), golem, Ctx(targetDist: 100f));
        AssertFloat(resume.Ai2).IsEqual(68f);
        AssertFloat(resume.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);

        // Day surface discouraged does not set EncourageDespawn for Golem.
        var day = Enemy.StepAi003FighterState(State(), golem,
            Ctx(targetValid: false, discouraged: true, dayAbove: true));
        AssertBool(day.DespawnEncouraged).IsFalse();
    }
}
