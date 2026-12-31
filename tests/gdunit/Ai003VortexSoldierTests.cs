using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-VORTEX-SOLDIER: profile and AI_003 behavior for VortexSoldier 429
/// (runtime TypeId "Vortexian"): speed-4 standard branch, flag8 door push with
/// flag25=false, normal flag5 jumps, flag10 stuck counter, and NotDiscouraged
/// day immunity (NPC.cs 12802-12813, 48743-48816, 50579-50740, 50823-50850).
/// </summary>
[TestSuite]
public partial class Ai003VortexSoldierTests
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
        Vector3? targetHeading = null, bool targetValid = true,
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
    public void ProfileSpeed4StandardBranchAndDayImmunity()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Vortexian");
        AssertBool(profile.Valid).IsTrue();
        AssertFloat(profile.BaseMaxSpeedPx).IsEqual(
            LunarEnemy.LunarAi003VortexSoldierMaxSpeedPx);
        AssertFloat(profile.BaseMaxSpeedPx).IsEqual(4f);
        AssertFloat(profile.AccelPx).IsEqual(0.07f);
        AssertFloat(profile.Drag).IsEqual(0.8f);
        AssertBool(profile.DoorPushAllowed).IsTrue();
        AssertBool(profile.DoorNeedsBloodMoon).IsFalse();
        AssertBool(profile.NoJump).IsFalse();
        AssertBool(profile.CanLunge).IsFalse();
        AssertBool(profile.HasSwipeAttack).IsFalse();
        AssertBool(profile.DayDiscouragedImmune).IsTrue();

        foreach (string alias in new[] { "VortexSoldier", "LunarEnemy_429" })
        {
            var resolved = Enemy.ResolveAi003FighterProfile(alias);
            AssertBool(resolved.Valid).IsTrue();
            AssertFloat(resolved.BaseMaxSpeedPx).IsEqual(4f);
            AssertBool(resolved.DayDiscouragedImmune).IsTrue();
        }

        // Speed branch: +.07 per tick up to 4 px/tick; grounded over-speed
        // drags x.8 (5 -> 4), airborne keeps 5 with gravity only.
        var s = Enemy.StepAi003FighterState(State(), profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        for (int i = 0; i < 70; i++)
            s = Enemy.StepAi003FighterState(s, profile, Ctx());
        AssertFloat(s.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(5f, 0f, 0f)), profile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        var air = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(5f, -1f, 0f)), profile,
            Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqualApprox(5f, 0.0001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-1f - 0.3f, 0.0001f);

        // NotDiscouraged: daytime surface still targets the player heading.
        var dayChase = Enemy.StepAi003FighterState(
            State(), profile, Ctx(dayAboveSurface: true));
        AssertBool(dayChase.DespawnEncouraged).IsFalse();
        AssertFloat(dayChase.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var dayIdle = Enemy.StepAi003FighterState(
            State(ai3: 60f), profile,
            Ctx(dayAboveSurface: true, moved: false));
        AssertBool(dayIdle.DespawnEncouraged).IsTrue();

        // flag10=true: stuck counter increments, justHit clears it.
        var stuck = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(moved: false));
        AssertFloat(stuck.Ai3).IsEqual(6f);
        var hit = Enemy.StepAi003FighterState(
            State(ai3: 5f), profile, Ctx(justHit: true, moved: false));
        AssertFloat(hit.Ai3).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StandardJumpsAndDoorPushWithoutBloodMoon()
    {
        var profile = Enemy.ResolveAi003FighterProfile("VortexSoldier");

        // Normal flag5 jumps are enabled for 429 (unlike Vortex Larva 428).
        var head = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(aheadHeadBlocked: true));
        AssertFloat(head.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f);
        AssertBool(head.JumpedThisTick).IsTrue();
        var head3 = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(aheadHeadBlocked: true, aheadAboveHeadBlocked: true));
        AssertFloat(head3.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        var torso = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(aheadTorsoBlocked: true));
        AssertFloat(torso.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);
        var ledge = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), profile,
            Ctx(ledgeNoFloor: true, targetAtOrAboveBottom: true));
        AssertFloat(ledge.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        AssertFloat(ledge.VelocityPx.X).IsEqualApprox(1.07f * 1.5f, 0.0001f);
        var rest = Enemy.StepAi003FighterState(
            State(ai3: 1f), profile, Ctx());
        AssertFloat(rest.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f);
        AssertBool(rest.JumpedThisTick).IsTrue();
        var expert = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), profile,
            Ctx(expertJump: true, expertMode: true));
        AssertFloat(expert.VelocityPx.Y).IsEqualApprox(7.6f, 0.001f);

        // flag8=true / flag25=false: door opens after two 60-tick pushes even
        // on a normal night (no Blood Moon or Graveyard roll required).
        var push1 = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai2: 59f), profile,
            Ctx(doorAhead: true));
        AssertFloat(push1.Ai1).IsEqual(5f);
        AssertFloat(push1.Ai2).IsEqual(0f);
        AssertFloat(push1.VelocityPx.X).IsEqualApprox(-0.5f, 0.001f);
        AssertBool(push1.DoorInteractRequested).IsFalse();

        var push2 = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 5f, ai2: 59f),
            profile, Ctx(doorAhead: true));
        AssertFloat(push2.Ai1).IsEqual(10f);
        AssertBool(push2.DoorInteractRequested).IsTrue();

        // Locked door still requests interaction but marks stuck at 60.
        var locked = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f), ai1: 5f, ai2: 59f),
            profile, Ctx(doorAhead: true, doorLocked: true));
        AssertBool(locked.DoorInteractRequested).IsTrue();
        AssertFloat(locked.Ai3).IsEqual(60f);

        // Leaving the door or becoming airborne resets ai[1]/ai[2].
        var away = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 30f), profile, Ctx(doorAhead: false));
        AssertFloat(away.Ai1).IsEqual(0f);
        AssertFloat(away.Ai2).IsEqual(0f);
        var air = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 30f, velocity: new Vector3(0f, -1f, 0f)),
            profile, Ctx(onFloor: false));
        AssertFloat(air.Ai1).IsEqual(0f);
        AssertFloat(air.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaKnockbackResistDifficultyScaling()
    {
        AssertFloat(LunarEnemy.LunarAi003VortexSoldierBaseKnockbackResist)
            .IsEqual(0.6f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003VortexSoldierKnockbackResist(null))
            .IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003VortexSoldierKnockbackResist("Journey"))
            .IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003VortexSoldierKnockbackResist("Classic"))
            .IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003VortexSoldierKnockbackResist("Expert"))
            .IsEqualApprox(0.54f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003VortexSoldierKnockbackResist("Master"))
            .IsEqualApprox(0.48f, 0.0001f);
        AssertFloat(
            LunarEnemy.ResolveLunarAi003VortexSoldierKnockbackResist("Legendary"))
            .IsEqualApprox(0.48f, 0.0001f);
    }
}
