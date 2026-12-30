using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-FIGHTERS-BASIC: pure tests for vanilla AI_003_Fighters generic
/// ground chase, per-type speeds, stuck/idle state, door pushing, wall/ledge/
/// Expert/rest jumps, step-up gating and ArmoredSkeleton lunge.
/// </summary>
[TestSuite]
public partial class Ai003FighterTests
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
        Vector3? targetHeading = null, bool targetValid = true, bool discouraged = false,
        bool dayAbove = false, bool onFloor = true, bool moved = true, bool justHit = false,
        bool overlap = false, bool footSolid = false, bool torsoBlocked = false,
        bool headBlocked = false, bool aboveHeadBlocked = false,
        bool tinyStep = false, bool stepPossible = false, bool ledge = false,
        bool targetAtOrAbove = false, bool expertJump = false, float horizDist = 100f,
        float vertDelta = 0f, bool doorAhead = false, bool doorLocked = false,
        float life = 1f)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAbove,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = overlap,
            AheadFootSolid = footSolid,
            AheadTorsoBlocked = torsoBlocked,
            AheadHeadBlocked = headBlocked,
            AheadAboveHeadBlocked = aboveHeadBlocked,
            TinyStepOffset = tinyStep,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledge,
            TargetAtOrAboveBottom = targetAtOrAbove,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = vertDelta,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            LifeFraction = life,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileMappingMatchesVanillaFighterFamilies()
    {
        var zombie = Enemy.ResolveAi003FighterProfile("Zombie");
        AssertBool(zombie.Valid).IsTrue();
        AssertFloat(zombie.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(zombie.AccelPx).IsEqual(0.07f);
        AssertBool(zombie.IsMummy).IsFalse();
        AssertBool(zombie.DayDiscouragedImmune).IsFalse();

        AssertFloat(Enemy.ResolveAi003FighterProfile("TheGroom").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("TheBride").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("BaldZombie").BaseMaxSpeedPx).IsEqual(0.95f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("PincushionZombie").BaseMaxSpeedPx).IsEqual(1.1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SlimedZombie").BaseMaxSpeedPx).IsEqual(0.9f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SwampZombie").BaseMaxSpeedPx).IsEqual(1.2f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("TwiggyZombie").BaseMaxSpeedPx).IsEqual(0.8f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("FemaleZombie").BaseMaxSpeedPx).IsEqual(0.87f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("ZombieRaincoat").BaseMaxSpeedPx).IsEqual(1.05f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("MaggotZombie").BaseMaxSpeedPx).IsEqual(0.8f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("MossZombie").BaseMaxSpeedPx).IsEqual(0.85f);

        var mushroom = Enemy.ResolveAi003FighterProfile("ZombieMushroom");
        AssertFloat(mushroom.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertBool(mushroom.DayDiscouragedImmune).IsTrue();
        var mushroomHat = Enemy.ResolveAi003FighterProfile("ZombieMushroomHat");
        AssertFloat(mushroomHat.BaseMaxSpeedPx).IsEqual(1f);
        AssertBool(mushroomHat.DayDiscouragedImmune).IsTrue();

        AssertFloat(Enemy.ResolveAi003FighterProfile("Skeleton").BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("UndeadViking").BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SporeSkeleton").BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("HeadacheSkeleton").BaseMaxSpeedPx).IsEqual(1.1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("MisassembledSkeleton").BaseMaxSpeedPx).IsEqual(0.9f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("PantlessSkeleton").BaseMaxSpeedPx).IsEqual(1.2f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("UndeadMiner").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("DoctorBones").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SkeletonTopHat").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SkeletonAstonaut").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SkeletonAlien").BaseMaxSpeedPx).IsEqual(1f);

        var armored = Enemy.ResolveAi003FighterProfile("ArmoredSkeleton");
        AssertFloat(armored.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(armored.CanLunge).IsTrue();
        AssertBool(armored.DayDiscouragedImmune).IsTrue();
        var viking = Enemy.ResolveAi003FighterProfile("ArmoredViking");
        AssertFloat(viking.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(viking.CanLunge).IsFalse();
        AssertBool(viking.DayDiscouragedImmune).IsFalse();

        var mummy = Enemy.ResolveAi003FighterProfile("Mummy");
        AssertBool(mummy.IsMummy).IsTrue();
        AssertBool(mummy.DarkMummy).IsFalse();
        AssertBool(mummy.DayDiscouragedImmune).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("DarkMummy").DarkMummy).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("BloodMummy").DarkMummy).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("LightMummy").IsMummy).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("SkeletonArcher").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("BoneThrowingSkeleton").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("ArmedZombie").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("BloodZombie").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("DesertGhoul").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("LibrarianSkeleton").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("GreenSlime").Valid).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ZombieAcceleratesAt007CapsAtTypeSpeedAndDampsOverspeedOnFloor()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var state = State();
        state = Enemy.StepAi003FighterState(state, profile, Ctx());
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqual(0f);
        for (int i = 0; i < 30; i++)
            state = Enemy.StepAi003FighterState(state, profile, Ctx());
        AssertFloat(state.VelocityPx.X).IsEqualApprox(1f, 0.001f);

        var over = State(velocity: new Vector3(1.5f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, profile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(1.2f, 0.001f);

        var air = State(velocity: new Vector3(1.5f, 0f, 0f));
        air = Enemy.StepAi003FighterState(air, profile, Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqual(1.5f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);

        var fast = Enemy.ResolveAi003FighterProfile("PincushionZombie");
        var fastState = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 20; i++)
            fastState = Enemy.StepAi003FighterState(fastState, fast, Ctx());
        AssertFloat(fastState.VelocityPx.X).IsEqualApprox(1.1f, 0.001f);

        var skeleton = Enemy.ResolveAi003FighterProfile("Skeleton");
        var skeletonState = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 20; i++)
            skeletonState = Enemy.StepAi003FighterState(skeletonState, skeleton, Ctx());
        AssertFloat(skeletonState.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);

        // 3D heading: target to +Z accelerates along Z.
        var zState = State(heading: new Vector3(0f, 0f, 1f));
        zState = Enemy.StepAi003FighterState(zState, profile,
            Ctx(targetHeading: new Vector3(0f, 0f, 1f)));
        AssertFloat(zState.VelocityPx.X).IsEqual(0f);
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.07f, 0.001f);

        // Lateral 3D velocity is damped by ground drag instead of vanishing or
        // accumulating unbounded speed while steering.
        var lateral = State(velocity: new Vector3(0.5f, 0f, 1.5f));
        lateral = Enemy.StepAi003FighterState(lateral, profile, Ctx());
        AssertFloat(lateral.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);
        AssertFloat(lateral.VelocityPx.Z).IsEqualApprox(1.2f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MummySpeedScalesBelowHalfLifeAndDarkMummyMultiplies()
    {
        var mummy = Enemy.ResolveAi003FighterProfile("Mummy");
        var full = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 30; i++)
            full = Enemy.StepAi003FighterState(full, mummy, Ctx(life: 1f));
        AssertFloat(full.VelocityPx.X).IsEqualApprox(1f, 0.001f);

        var low = State();
        low = Enemy.StepAi003FighterState(low, mummy, Ctx(life: 0.4f));
        AssertFloat(low.VelocityPx.X).IsEqualApprox(0.1f, 0.001f);
        for (int i = 0; i < 30; i++)
            low = Enemy.StepAi003FighterState(low, mummy, Ctx(life: 0.4f));
        AssertFloat(low.VelocityPx.X).IsEqualApprox(2f, 0.001f);

        var dark = Enemy.ResolveAi003FighterProfile("DarkMummy");
        var darkFull = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 40; i++)
            darkFull = Enemy.StepAi003FighterState(darkFull, dark, Ctx(life: 1f));
        AssertFloat(darkFull.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);

        var darkLow = State();
        for (int i = 0; i < 50; i++)
            darkLow = Enemy.StepAi003FighterState(darkLow, dark, Ctx(life: 0.4f));
        AssertFloat(darkLow.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        var over = State(velocity: new Vector3(5f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, mummy, Ctx(life: 1f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.5f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DayDiscouragedSetsDespawnFlagAndFlipsAfterTwoStationaryTicks()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var state = State(heading: Vector3.Left);
        state = Enemy.StepAi003FighterState(state, profile,
            Ctx(targetHeading: Vector3.Right, discouraged: true, dayAbove: true, moved: false));
        AssertBool(state.DespawnEncouraged).IsTrue();
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Heading.X).IsEqual(-1f);

        // Vanilla idle flip needs velocity.X == 0 at tick start twice; after the
        // first tick acceleration adds speed, so simulate the blocked tick.
        state.VelocityPx = Vector3.Zero;
        state = Enemy.StepAi003FighterState(state, profile,
            Ctx(targetHeading: Vector3.Right, discouraged: true, dayAbove: true, moved: false));
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Heading.X).IsEqual(1f);
        AssertInt(state.FacingSign).IsEqual(1);
        AssertBool(state.DespawnEncouraged).IsTrue();

        // Nonzero horizontal velocity resets the idle timer.
        var moving = State(velocity: new Vector3(-1f, 0f, 0f), ai0: 1f);
        moving = Enemy.StepAi003FighterState(moving, profile,
            Ctx(discouraged: true, dayAbove: true, moved: false));
        AssertFloat(moving.Ai0).IsEqual(0f);
        AssertFloat(moving.Heading.X).IsEqual(1f);

        // Without dayAboveSurface no EncourageDespawn flag is raised.
        var stuckNight = State(heading: Vector3.Left, ai3: 60f);
        stuckNight = Enemy.StepAi003FighterState(stuckNight, profile,
            Ctx(targetHeading: Vector3.Right, moved: false));
        AssertBool(stuckNight.DespawnEncouraged).IsFalse();

        // Not-discouraged enemies (e.g. ArmoredSkeleton/mummies) still target on
        // the surface by day.
        var armored = Enemy.ResolveAi003FighterProfile("ArmoredSkeleton");
        var hunter = State(heading: Vector3.Right);
        hunter = Enemy.StepAi003FighterState(hunter, armored,
            Ctx(targetHeading: Vector3.Left, discouraged: false, dayAbove: true));
        AssertFloat(hunter.Heading.X).IsEqual(-1f);
        AssertBool(hunter.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StuckCounterGatesTargetAndResetsOnHitOverlapOrCap()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var stuck = State(ai3: 59f);
        stuck = Enemy.StepAi003FighterState(stuck, profile, Ctx(moved: false, targetHeading: Vector3.Left));
        AssertFloat(stuck.Ai3).IsEqual(60f);
        AssertFloat(stuck.Heading.X).IsEqual(1f); // ai3 >= 60 skips TargetClosest

        stuck.VelocityPx = Vector3.Zero; // simulate blocked tick for second idle flip
        stuck = Enemy.StepAi003FighterState(stuck, profile, Ctx(moved: false, targetHeading: Vector3.Left));
        AssertFloat(stuck.Ai3).IsEqual(61f);
        AssertFloat(stuck.Heading.X).IsEqual(-1f);
        AssertFloat(stuck.Ai0).IsEqual(0f);

        var recovering = State(velocity: new Vector3(1f, 0f, 0f), ai3: 5f);
        recovering = Enemy.StepAi003FighterState(recovering, profile, Ctx(moved: true));
        AssertFloat(recovering.Ai3).IsEqual(4f);

        var hit = State(velocity: new Vector3(1f, 0f, 0f), ai3: 50f);
        hit = Enemy.StepAi003FighterState(hit, profile, Ctx(moved: false, justHit: true));
        AssertFloat(hit.Ai3).IsEqual(0f);

        var overlap = State(velocity: new Vector3(1f, 0f, 0f), ai3: 50f);
        overlap = Enemy.StepAi003FighterState(overlap, profile, Ctx(moved: false, overlap: true));
        AssertFloat(overlap.Ai3).IsEqual(0f);

        var wrongWay = State(velocity: new Vector3(-0.5f, 0f, 0f), ai3: 0f);
        wrongWay = Enemy.StepAi003FighterState(wrongWay, profile, Ctx(moved: true));
        AssertFloat(wrongWay.Ai3).IsEqual(1f);

        var cap = State(ai3: 600f);
        cap = Enemy.StepAi003FighterState(cap, profile, Ctx(moved: false));
        AssertFloat(cap.Ai3).IsEqual(0f);

        // Skipped target while ai[3] >= 60 still sees the day EncourageDespawn.
        var dayStuck = State(ai3: 60f, heading: Vector3.Left);
        dayStuck = Enemy.StepAi003FighterState(dayStuck, profile,
            Ctx(dayAbove: true, moved: false));
        AssertBool(dayStuck.DespawnEncouraged).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DoorPushBuildsProgressEverySixtyTicksAndHandlesLockedDoor()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var state = State(ai2: 59f);
        state = Enemy.StepAi003FighterState(state, profile,
            Ctx(doorAhead: true, moved: true));
        AssertFloat(state.Ai1).IsEqual(5f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.5f, 0.001f);
        AssertBool(state.DoorInteractRequested).IsFalse();

        var second = State(ai1: 5f, ai2: 59f);
        second = Enemy.StepAi003FighterState(second, profile, Ctx(doorAhead: true));
        AssertFloat(second.Ai1).IsEqual(10f);
        AssertBool(second.DoorInteractRequested).IsTrue();
        AssertFloat(second.Ai3).IsEqual(0f);

        var locked = State(ai1: 5f, ai2: 59f);
        locked = Enemy.StepAi003FighterState(locked, profile,
            Ctx(doorAhead: true, doorLocked: true));
        AssertBool(locked.DoorInteractRequested).IsTrue();
        AssertFloat(locked.Ai3).IsEqual(60f);

        var away = State(ai1: 5f, ai2: 30f);
        away = Enemy.StepAi003FighterState(away, profile, Ctx(doorAhead: false));
        AssertFloat(away.Ai1).IsEqual(0f);
        AssertFloat(away.Ai2).IsEqual(0f);

        // The door branch suppresses obstacle jumps even if a wall is also ahead.
        var doorNoJump = State(velocity: new Vector3(0.5f, 0f, 0f), ai2: 0f);
        doorNoJump = Enemy.StepAi003FighterState(doorNoJump, profile,
            Ctx(doorAhead: true, torsoBlocked: true));
        AssertFloat(doorNoJump.VelocityPx.Y).IsEqual(0f);
        AssertBool(doorNoJump.JumpedThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WallLedgeExpertAndRestJumpsMatchVanillaVelocities()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");

        var wall2 = State(velocity: new Vector3(0.5f, 0f, 0f));
        wall2 = Enemy.StepAi003FighterState(wall2, profile, Ctx(torsoBlocked: true));
        AssertBool(wall2.JumpedThisTick).IsTrue();
        AssertFloat(wall2.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f); // -6 + 0.3 gravity
        AssertFloat(wall2.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);

        var wall3 = State(velocity: new Vector3(0.5f, 0f, 0f));
        wall3 = Enemy.StepAi003FighterState(wall3, profile, Ctx(headBlocked: true));
        AssertFloat(wall3.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f); // -7 + 0.3

        var wall4 = State(velocity: new Vector3(0.5f, 0f, 0f));
        wall4 = Enemy.StepAi003FighterState(wall4, profile,
            Ctx(headBlocked: true, aboveHeadBlocked: true));
        AssertFloat(wall4.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f); // -8 + 0.3

        var tiny = State(velocity: new Vector3(0.5f, 0f, 0f));
        tiny = Enemy.StepAi003FighterState(tiny, profile,
            Ctx(footSolid: true, tinyStep: true));
        AssertFloat(tiny.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f); // -5 + 0.3

        var step = State(velocity: new Vector3(0.5f, 0f, 0f));
        step = Enemy.StepAi003FighterState(step, profile,
            Ctx(footSolid: true, stepPossible: true));
        AssertBool(step.JumpedThisTick).IsFalse();
        AssertFloat(step.VelocityPx.Y).IsEqual(0f);

        var ledge = State(velocity: new Vector3(0.5f, 0f, 0f));
        ledge = Enemy.StepAi003FighterState(ledge, profile,
            Ctx(ledge: true, targetAtOrAbove: true));
        AssertFloat(ledge.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        AssertFloat(ledge.VelocityPx.X).IsEqualApprox(0.855f, 0.001f); // (0.5+0.07)*1.5

        var ledgeBelow = State(velocity: new Vector3(0.5f, 0f, 0f));
        ledgeBelow = Enemy.StepAi003FighterState(ledgeBelow, profile,
            Ctx(ledge: true, targetAtOrAbove: false));
        AssertFloat(ledgeBelow.VelocityPx.Y).IsEqual(0f);

        // Wall jumps take priority over a ledge check later in the else-if chain.
        var wallOverLedge = State(velocity: new Vector3(0.5f, 0f, 0f));
        wallOverLedge = Enemy.StepAi003FighterState(wallOverLedge, profile,
            Ctx(headBlocked: true, ledge: true, targetAtOrAbove: true));
        AssertFloat(wallOverLedge.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f);
        AssertFloat(wallOverLedge.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);

        var expert = State(velocity: new Vector3(0.5f, 0f, 0f));
        expert = Enemy.StepAi003FighterState(expert, profile, Ctx(expertJump: true));
        AssertFloat(expert.VelocityPx.Y).IsEqualApprox(7.6f, 0.001f); // -7.9 + 0.3

        // Rest hop: velocity.X was zero at tick start (flag6), then acceleration
        // moved it forward with ai[3] == 1 after the stuck increment.
        var restHop = State(ai3: 0f);
        restHop = Enemy.StepAi003FighterState(restHop, profile, Ctx(moved: false));
        AssertFloat(restHop.Ai3).IsEqual(1f);
        AssertBool(restHop.JumpedThisTick).IsTrue();
        AssertFloat(restHop.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f); // -5 + 0.3

        // justHit clears flag6, so the same state must not rest-hop.
        var hitHop = State(ai3: 1f);
        hitHop = Enemy.StepAi003FighterState(hitHop, profile,
            Ctx(moved: false, justHit: true));
        AssertBool(hitHop.JumpedThisTick).IsFalse();
        AssertFloat(hitHop.VelocityPx.Y).IsEqual(0f);

        // Rest hop needs ai[3] == 1 after update; ai[3] == 2 does not jump.
        var noRestHop = State(ai3: 1f);
        noRestHop = Enemy.StepAi003FighterState(noRestHop, profile, Ctx(moved: false));
        AssertFloat(noRestHop.Ai3).IsEqual(2f);
        AssertBool(noRestHop.JumpedThisTick).IsFalse();
        AssertFloat(noRestHop.VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArmoredSkeletonLungesAtCloseMovingTargetButVikingDoesNot()
    {
        var armored = Enemy.ResolveAi003FighterProfile("ArmoredSkeleton");
        var lunge = State(velocity: new Vector3(0.95f, 0f, 0f));
        lunge = Enemy.StepAi003FighterState(lunge, armored,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(lunge.LungeThisTick).IsTrue();
        AssertFloat(lunge.VelocityPx.X).IsEqualApprox(2.04f, 0.001f); // (0.95+0.07)*2
        AssertFloat(lunge.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f); // -4 + 0.3

        var capped = State(velocity: new Vector3(2f, 0f, 0f));
        capped = Enemy.StepAi003FighterState(capped, armored,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        var slow = State(velocity: new Vector3(0.8f, 0f, 0f));
        slow = Enemy.StepAi003FighterState(slow, armored,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(slow.LungeThisTick).IsFalse();
        AssertFloat(slow.VelocityPx.Y).IsEqual(0f);

        var far = State(velocity: new Vector3(1.5f, 0f, 0f));
        far = Enemy.StepAi003FighterState(far, armored,
            Ctx(horizDist: 101f, vertDelta: 10f));
        AssertBool(far.LungeThisTick).IsFalse();

        var high = State(velocity: new Vector3(1.5f, 0f, 0f));
        high = Enemy.StepAi003FighterState(high, armored,
            Ctx(horizDist: 80f, vertDelta: 50f));
        AssertBool(high.LungeThisTick).IsFalse();

        var viking = Enemy.ResolveAi003FighterProfile("ArmoredViking");
        var noLunge = State(velocity: new Vector3(1.5f, 0f, 0f));
        noLunge = Enemy.StepAi003FighterState(noLunge, viking,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(noLunge.LungeThisTick).IsFalse();
        AssertFloat(noLunge.VelocityPx.Y).IsEqual(0f);
    }
}
