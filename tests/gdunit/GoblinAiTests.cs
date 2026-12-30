using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-GOBLIN-FAMILY: pure vanilla AI_003 profiles for Goblin Peon 26,
/// Thief 27, Warrior 28 and Scout 73, including speed caps, Goblin Army day
/// exemption, Scout day immunity, Peon door destruction and Thief +1 door push.
/// </summary>
[TestSuite]
public partial class GoblinAiTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai1 = 0f, float ai2 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai1 = ai1,
            Ai2 = ai2,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = true,
        bool discouraged = false, bool dayAbove = false, bool onFloor = true,
        bool doorAhead = false, bool doorLocked = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAbove,
            OnFloor = onFloor,
            MovedHorizontally = true,
            AttackLineOfSight = true,
            TargetCenterDistancePx = 100f,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            LifeFraction = 1f,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GoblinProfilesMatchVanillaSpeedsAndRules()
    {
        var peon = Enemy.ResolveAi003FighterProfile("GoblinPeon");
        AssertBool(peon.Valid).IsTrue();
        AssertFloat(peon.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(peon.AccelPx).IsEqual(0.07f);
        AssertFloat(peon.Drag).IsEqual(0.8f);
        AssertBool(peon.DoorPushAllowed).IsTrue();
        AssertBool(peon.DoorNeedsBloodMoon).IsFalse();
        AssertBool(peon.BreaksDoorOnOpen).IsTrue();
        AssertFloat(peon.DoorProgressPerPush).IsEqual(5f);
        AssertBool(peon.GoblinArmyDayExempt).IsTrue();
        AssertBool(peon.DayDiscouragedImmune).IsFalse();

        var thief = Enemy.ResolveAi003FighterProfile("GoblinThief");
        AssertBool(thief.Valid).IsTrue();
        AssertFloat(thief.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(thief.DoorPushAllowed).IsTrue();
        AssertBool(thief.BreaksDoorOnOpen).IsFalse();
        AssertFloat(thief.DoorProgressPerPush).IsEqual(6f);
        AssertBool(thief.GoblinArmyDayExempt).IsTrue();
        AssertBool(thief.DayDiscouragedImmune).IsFalse();

        var warrior = Enemy.ResolveAi003FighterProfile("GoblinWarrior");
        AssertBool(warrior.Valid).IsTrue();
        AssertFloat(warrior.BaseMaxSpeedPx).IsEqual(1f);
        AssertBool(warrior.DoorPushAllowed).IsTrue();
        AssertBool(warrior.BreaksDoorOnOpen).IsFalse();
        AssertFloat(warrior.DoorProgressPerPush).IsEqual(5f);
        AssertBool(warrior.GoblinArmyDayExempt).IsTrue();
        AssertBool(warrior.DayDiscouragedImmune).IsFalse();

        var scout = Enemy.ResolveAi003FighterProfile("GoblinScout");
        AssertBool(scout.Valid).IsTrue();
        AssertFloat(scout.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertBool(scout.DoorPushAllowed).IsTrue();
        AssertBool(scout.GoblinArmyDayExempt).IsFalse();
        AssertBool(scout.DayDiscouragedImmune).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GoblinSpeedBranchesMatchVanillaCaps()
    {
        var peon = Enemy.ResolveAi003FighterProfile("GoblinPeon");
        var peonCap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.49f, 0f, 0f)), peon, Ctx());
        AssertFloat(peonCap.VelocityPx.X).IsEqualApprox(1.5f, 0.0001f);

        var thief = Enemy.ResolveAi003FighterProfile("GoblinThief");
        var thiefCap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.99f, 0f, 0f)), thief, Ctx());
        AssertFloat(thiefCap.VelocityPx.X).IsEqualApprox(2f, 0.0001f);

        var warrior = Enemy.ResolveAi003FighterProfile("GoblinWarrior");
        var warriorRun = Enemy.StepAi003FighterState(State(), warrior, Ctx());
        AssertFloat(warriorRun.VelocityPx.X).IsEqualApprox(0.07f, 0.0001f);
        var warriorCap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.99f, 0f, 0f)), warrior, Ctx());
        AssertFloat(warriorCap.VelocityPx.X).IsEqualApprox(1f, 0.0001f);

        var scout = Enemy.ResolveAi003FighterProfile("GoblinScout");
        var scoutCap = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1.49f, 0f, 0f)), scout, Ctx());
        AssertFloat(scoutCap.VelocityPx.X).IsEqualApprox(1.5f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PeonBreaksDoorAtOpenThresholdAndThiefGainsOneProgress()
    {
        var peon = Enemy.ResolveAi003FighterProfile("GoblinPeon");
        // First push: 0 -> 5, not open yet.
        var peonFirst = Enemy.StepAi003FighterState(
            State(ai1: 0f, ai2: 59f), peon, Ctx(doorAhead: true));
        AssertFloat(peonFirst.Ai1).IsEqual(5f);
        AssertBool(peonFirst.DoorInteractRequested).IsFalse();
        AssertBool(peonFirst.DoorBreakRequested).IsFalse();
        // Second push: 5 -> 10, opens flag29; Peon destroys the door.
        var peonSecond = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f), peon, Ctx(doorAhead: true));
        AssertFloat(peonSecond.Ai1).IsEqual(10f);
        AssertBool(peonSecond.DoorInteractRequested).IsFalse();
        AssertBool(peonSecond.DoorBreakRequested).IsTrue();
        AssertFloat(peonSecond.VelocityPx.X).IsEqualApprox(-0.5f, 0.0001f);

        var thief = Enemy.ResolveAi003FighterProfile("GoblinThief");
        // Thief adds +1: first push 0 -> 6.
        var thiefFirst = Enemy.StepAi003FighterState(
            State(ai1: 0f, ai2: 59f), thief, Ctx(doorAhead: true));
        AssertFloat(thiefFirst.Ai1).IsEqual(6f);
        AssertBool(thiefFirst.DoorInteractRequested).IsFalse();
        // Second push 6 -> 12 clamped 10; Thief opens rather than breaks.
        var thiefSecond = Enemy.StepAi003FighterState(
            State(ai1: 6f, ai2: 59f), thief, Ctx(doorAhead: true));
        AssertFloat(thiefSecond.Ai1).IsEqual(10f);
        AssertBool(thiefSecond.DoorInteractRequested).IsTrue();
        AssertBool(thiefSecond.DoorBreakRequested).IsFalse();
    }
}
