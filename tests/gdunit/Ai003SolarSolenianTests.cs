using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-SOLAR-SOLENIAN: shared AI_003 profile for Selenian 419 plus the
/// type-419 pre-AI dash branch (NPC.cs 48033-48089): trigger, windup, launch,
/// dash reflection/damage multiplier flags, extra gravity and stops.
/// </summary>
[TestSuite]
public partial class Ai003SolarSolenianTests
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
        bool onFloor = true, bool moved = true, bool justHit = false,
        bool discouraged = false, bool dayAboveSurface = false,
        bool aheadTorsoBlocked = false, bool aheadHeadBlocked = false,
        bool aheadAboveHeadBlocked = false, bool ledgeNoFloor = false,
        bool targetAtOrAboveBottom = false, bool doorAhead = false,
        bool expertJump = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = Vector3.Right,
            TargetValid = true,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            AheadTorsoBlocked = aheadTorsoBlocked,
            AheadHeadBlocked = aheadHeadBlocked,
            AheadAboveHeadBlocked = aheadAboveHeadBlocked,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            ExpertMode = expertJump,
            HorizontalDistanceToTargetPx = 500f,
            TargetCenterDistancePx = 500f,
            DoorAhead = doorAhead,
            LifeFraction = 1f,
        };
    }

    private static LunarEnemy.LunarAi003SolenianPreResult Pre(
        Enemy.Ai003FighterState state, bool targetAvailable = true,
        Vector3? toTarget = null, Vector3? toAim = null, bool los = true,
        bool justHit = false, bool onFloor = true)
    {
        var ctx = new LunarEnemy.LunarAi003SolenianPreContext
        {
            TargetAvailable = targetAvailable,
            ToTargetCenterPx = toTarget ?? new Vector3(100f, 0f, 0f),
            ToAimPointPx = toAim ?? new Vector3(100f, 60f, 0f),
            TargetCenterLineOfSight = los,
            JustHit = justHit,
            OnFloor = onFloor,
        };
        return LunarEnemy.StepLunarAi003SolenianPreAi(state, in ctx);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileSpeed6BranchJumpsAndDayImmunity()
    {
        foreach (string id in new[]
        {
            "SolarSolenian", "Selenian", "LunarEnemy_419",
        })
        {
            var alias = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(alias.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(alias.BaseMaxSpeedPx).IsEqual(6f);
            AssertFloat(alias.AccelPx).IsEqual(0.15f);
            AssertFloat(alias.Drag).IsEqual(0.85f);
            AssertBool(alias.DoorPushAllowed).IsFalse();
            AssertBool(alias.DoorNeedsBloodMoon).IsFalse();
            AssertBool(alias.NoJump).IsFalse();
            AssertBool(alias.CanLunge).IsFalse();
            AssertBool(alias.HasSwipeAttack).IsFalse();
            AssertBool(alias.DayDiscouragedImmune).IsTrue();
        }

        var profile = Enemy.ResolveAi003FighterProfile("SolarSolenian");
        // +.15/tick to 6; grounded over-speed 7 * .85 = 5.95.
        var s = Enemy.StepAi003FighterState(State(), profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.15f, 0.0001f);
        for (int i = 0; i < 50; i++)
            s = Enemy.StepAi003FighterState(s, profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(6f, 0.0001f);

        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(7f, 0f, 0f)), profile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(5.95f, 0.0001f);

        var air = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(7f, -1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqualApprox(7f, 0.0001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-1.3f, 0.0001f);

        // Facing +X with reverse velocity -2 adds +.15 without reversal drag.
        var reverse = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-2f, 0f, 0f)), profile, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-1.85f, 0.0001f);

        // Normal flag5 obstacle/rest jumps remain enabled for 419.
        var head = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(aheadHeadBlocked: true));
        AssertFloat(head.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f);
        AssertBool(head.JumpedThisTick).IsTrue();
        var rest = Enemy.StepAi003FighterState(
            State(ai3: 1f), profile, Ctx());
        AssertFloat(rest.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f);
        AssertBool(rest.JumpedThisTick).IsTrue();

        // NotDiscouraged day immunity; flag10 stuck counter still active.
        var dayChase = Enemy.StepAi003FighterState(
            State(), profile, Ctx(dayAboveSurface: true));
        AssertBool(dayChase.DespawnEncouraged).IsFalse();
        AssertFloat(dayChase.VelocityPx.X).IsEqualApprox(0.15f, 0.0001f);
        var dayIdle = Enemy.StepAi003FighterState(
            State(ai3: 60f), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(dayIdle.DespawnEncouraged).IsTrue();

        var stuck = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuck.Ai3).IsEqual(6f);
        var hit = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(justHit: true, moved: false));
        AssertFloat(hit.Ai3).IsEqual(0f);

        // flag8=false: no door push progress even with a door ahead.
        var door = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f), profile, Ctx(doorAhead: true));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertFloat(door.Ai2).IsEqual(59f);
        AssertBool(door.DoorInteractRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PreAiCooldownTriggerWindupLaunchAndDashFlags()
    {
        // Positive ai[2] decrements every tick, then can trigger at 0.
        var r = Pre(State(ai2: 2f));
        AssertFloat(r.State.Ai2).IsEqual(1f);
        AssertBool(r.ShortCircuit).IsFalse();
        AssertBool(r.DashTriggered).IsFalse();
        AssertBool(r.ReflectsProjectiles).IsFalse();
        AssertFloat(r.TakenDamageMultiplier).IsEqual(1f);

        // Cooldown 1 -> 0 triggers in the same tick; normal AI continues.
        r = Pre(State(ai2: 1f));
        AssertFloat(r.State.Ai2).IsEqual(-1f);
        AssertBool(r.DashTriggered).IsTrue();
        AssertBool(r.ShortCircuit).IsFalse();
        AssertBool(r.ReflectsProjectiles).IsFalse();
        AssertFloat(r.TakenDamageMultiplier).IsEqual(1f);

        // Facing + line of sight are required.
        r = Pre(State(), toTarget: new Vector3(100f, 0f, 0f), los: true);
        AssertFloat(r.State.Ai2).IsEqual(-1f);
        AssertBool(r.DashTriggered).IsTrue();
        AssertBool(r.ShortCircuit).IsFalse();
        r = Pre(State(), toTarget: new Vector3(-100f, 0f, 0f), los: true);
        AssertFloat(r.State.Ai2).IsEqual(0f);
        AssertBool(r.DashTriggered).IsFalse();
        r = Pre(State(), toTarget: new Vector3(100f, 0f, 0f), los: false);
        AssertFloat(r.State.Ai2).IsEqual(0f);
        AssertBool(r.DashTriggered).IsFalse();
        r = Pre(State(), targetAvailable: false);
        AssertFloat(r.State.Ai2).IsEqual(0f);
        AssertBool(r.DashTriggered).IsFalse();

        // Facing -X at target -X triggers and keeps left facing.
        r = Pre(State(heading: Vector3.Left),
            toTarget: new Vector3(-100f, 0f, 0f));
        AssertFloat(r.State.Ai2).IsEqual(-1f);
        AssertFloat(r.State.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertInt(r.State.FacingSign).IsEqual(-1);

        // Windup ai2 -1..-6 (5 ticks) slows horizontal x0.9 and
        // short-circuits the normal AI; gravity stays 0 on the floor.
        var windup = State(ai2: -1f, velocity: new Vector3(10f, 0f, 0f));
        float expectedVx = 10f;
        for (int i = 0; i < 5; i++)
        {
            r = Pre(windup);
            windup = r.State;
            expectedVx *= 0.9f;
            AssertBool(r.ShortCircuit).IsTrue();
            AssertBool(r.DashLaunched).IsFalse();
            AssertBool(r.ReflectsProjectiles).IsFalse();
            AssertFloat(r.TakenDamageMultiplier).IsEqual(1f);
            AssertFloat(windup.VelocityPx.X).IsEqualApprox(expectedVx, 0.0001f);
            AssertFloat(windup.VelocityPx.Y).IsEqual(0f);
        }
        AssertFloat(windup.Ai2).IsEqual(-6f);

        // Launch at ai2 == -6 sets -7 and velocity toward player top -30px
        // at 16 px/tick, then UpdateNPC adds gravity .3.
        var launch = State(ai2: -6f, velocity: new Vector3(5f, 0f, 0f));
        r = Pre(launch, toTarget: new Vector3(100f, 0f, 0f),
            toAim: new Vector3(0f, 60f, 0f), onFloor: true);
        AssertFloat(r.State.Ai2).IsEqual(-7f);
        AssertBool(r.DashLaunched).IsTrue();
        AssertBool(r.ShortCircuit).IsTrue();
        AssertBool(r.ReflectsProjectiles).IsFalse();
        AssertFloat(r.TakenDamageMultiplier).IsEqual(1f);
        AssertFloat(r.State.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
        AssertFloat(r.State.VelocityPx.Y).IsEqualApprox(15.7f, 0.001f);

        // Zero aim vector falls back to normalize((spriteDirection, up))
        // in Godot Y-up, i.e. (facingSign, +1, 0).
        r = Pre(State(ai2: -6f), toTarget: new Vector3(100f, 0f, 0f),
            toAim: Vector3.Zero);
        float fallback = 16f / Mathf.Sqrt(2f);
        AssertFloat(r.State.VelocityPx.X).IsEqualApprox(fallback, 0.001f);
        AssertFloat(r.State.VelocityPx.Y).IsEqualApprox(fallback - 0.3f, 0.001f);

        // TargetClosest on launch points heading toward the target even if
        // the enemy was facing away.
        r = Pre(State(heading: Vector3.Right, ai2: -6f),
            toTarget: new Vector3(-100f, 0f, 0f),
            toAim: new Vector3(-16f, 60f, 0f));
        AssertFloat(r.State.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertInt(r.State.FacingSign).IsEqual(-1);

        // Dash active (ai2 < -6): decrements, gravity .3, reflect=true and
        // takenDamageMultiplier=3; extra .15 starts strictly below -16.
        var dash = State(ai2: -7f, velocity: new Vector3(14f, 4f, 0f));
        r = Pre(dash, onFloor: false);
        AssertFloat(r.State.Ai2).IsEqual(-8f);
        AssertBool(r.ShortCircuit).IsTrue();
        AssertBool(r.ReflectsProjectiles).IsTrue();
        AssertFloat(r.TakenDamageMultiplier).IsEqual(3f);
        AssertFloat(r.State.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);

        r = Pre(State(ai2: -15f, velocity: new Vector3(10f, 10f, 0f)),
            onFloor: false);
        AssertFloat(r.State.Ai2).IsEqual(-16f);
        AssertFloat(r.State.VelocityPx.Y).IsEqualApprox(9.7f, 0.001f);
        r = Pre(State(ai2: -16f, velocity: new Vector3(10f, 10f, 0f)),
            onFloor: false);
        AssertFloat(r.State.Ai2).IsEqual(-17f);
        AssertFloat(r.State.VelocityPx.Y).IsEqualApprox(9.55f, 0.001f);

        // Landing (velocity.Y == 0) resets ai2 to 60 but still exposes
        // reflect/multiplier for this tick.
        r = Pre(State(ai2: -8f, velocity: new Vector3(8f, 0f, 0f)),
            onFloor: true);
        AssertFloat(r.State.Ai2).IsEqual(60f);
        AssertBool(r.DashStoppedOnLanding).IsTrue();
        AssertBool(r.ShortCircuit).IsTrue();
        AssertBool(r.ReflectsProjectiles).IsTrue();
        AssertFloat(r.TakenDamageMultiplier).IsEqual(3f);
        AssertFloat(r.State.VelocityPx.Y).IsEqual(0f);

        // justHit during dash cancels to cooldown 60.
        r = Pre(State(ai2: -9f, velocity: new Vector3(8f, 4f, 0f)),
            justHit: true, onFloor: false);
        AssertFloat(r.State.Ai2).IsEqual(60f);
        AssertBool(r.DashStoppedByJustHit).IsTrue();
        AssertBool(r.ReflectsProjectiles).IsTrue();
        AssertFloat(r.TakenDamageMultiplier).IsEqual(3f);
        AssertFloat(r.State.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ConstantsAndKnockbackDifficultyScaling()
    {
        AssertInt(LunarEnemy.LunarAi003SolenianNpcId).IsEqual(419);
        AssertFloat(LunarEnemy.LunarAi003SolenianBaseKnockbackResist)
            .IsEqual(0.4f);
        AssertFloat(LunarEnemy.LunarAi003SolenianWindupTicks).IsEqual(6f);
        AssertFloat(LunarEnemy.LunarAi003SolenianExtraGravityDelayTicks)
            .IsEqual(10f);
        AssertFloat(LunarEnemy.LunarAi003SolenianDashSpeedPx).IsEqual(16f);
        AssertFloat(LunarEnemy.LunarAi003SolenianDashCooldownTicks).IsEqual(60f);
        AssertFloat(LunarEnemy.LunarAi003SolenianAimAboveTopPx).IsEqual(30f);
        AssertFloat(LunarEnemy.LunarAi003SolenianWindupDecay).IsEqual(0.9f);
        AssertFloat(LunarEnemy.LunarAi003SolenianExtraGravityPx).IsEqual(0.15f);
        AssertFloat(LunarEnemy.LunarAi003SolenianDashMaxFallPx).IsEqual(24f);
        AssertFloat(LunarEnemy.LunarAi003SolenianReflectDamageMultiplier)
            .IsEqual(3f);

        AssertFloat(
            LunarEnemy.ResolveLunarAi003SolenianKnockbackResist(null))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003SolenianKnockbackResist("Classic"))
            .IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003SolenianKnockbackResist("Expert"))
            .IsEqualApprox(0.36f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003SolenianKnockbackResist("Master"))
            .IsEqualApprox(0.32f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003SolenianKnockbackResist("Legendary"))
            .IsEqualApprox(0.32f, 0.0001f);
    }
}
