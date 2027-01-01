using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-GOBLIN-SUMMONER-EXACT: pure tests for vanilla AI_003 type 471
/// Goblin Summoner custom block (NPC.cs 47840-48031) integrated with the
/// generic AI_003 ground core.
/// </summary>
[TestSuite]
public partial class GoblinSummonerAi003Tests
{
    private static Enemy.Ai003FighterProfile Profile =>
        Enemy.ResolveAi003FighterProfile("GoblinSummoner");

    private static Enemy.Ai003FighterState State(
        float ai1 = 0f, float ai2 = 0f, float ai3 = 0f,
        Vector3? velocity = null, Vector3? heading = null, float localAi3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi3 = localAi3,
            VelocityPx = velocity ?? Vector3.Zero,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        bool onFloor = true, bool targetValid = true,
        Vector3? targetHeading = null, float horizontalDistancePx = 100f,
        float verticalCenterDeltaPx = 0f, float targetCenterDistancePx = 100f,
        int apparitionCount = 0, int chaosRoll = 100,
        bool landingFloor = false, bool bodyOverlap = false,
        bool moved = true, bool justHit = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalCenterDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            GoblinApparitionCount = apparitionCount,
            GoblinChaosBallRoll = chaosRoll,
            GoblinLandingFloorSolid = landingFloor,
            GoblinBodyOverlapsSolid = bodyOverlap,
            LifeFraction = 1f,
            ExpertMode = false,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileMatchesVanillaGoblinSummoner471()
    {
        var profile = Profile;
        AssertBool(profile.Valid).IsTrue();
        AssertBool(profile.HasGoblinSummoner).IsTrue();
        AssertBool(profile.SkipStuckCounter).IsTrue(); // vanilla flag9=true
        AssertBool(profile.DoorPushAllowed).IsFalse(); // flag8=false
        AssertBool(profile.GoblinArmyDayExempt).IsTrue();
        AssertFloat(profile.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(profile.AccelPx).IsEqual(0.07f);
        AssertFloat(profile.Drag).IsEqual(0.8f);
        AssertBool(profile.CanLunge).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundTimerSummonsAt180AndOutOfRangeStartsHoming()
    {
        var state = State();
        var ctx = Ctx(targetCenterDistancePx: 100f, horizontalDistancePx: 100f);
        for (int i = 0; i < 179; i++)
            state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(179f);
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertBool(state.GoblinSummonerSummonHoldThisTick).IsFalse();

        state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(1f);

        var far = State();
        far = Enemy.StepAi003FighterState(far, Profile,
            Ctx(horizontalDistancePx: 801f, targetCenterDistancePx: 801f));
        AssertFloat(far.Ai3).IsEqual(-1f);
        AssertFloat(far.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SummonHoldSpawnsAt60EndsAt90AndDamagesHorizontalVelocity()
    {
        var state = State(ai3: 1f, velocity: new Vector3(1f, 0f, 0f));
        var ctx = Ctx();
        state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertBool(state.GoblinSummonerSummonHoldThisTick).IsTrue();
        AssertFloat(state.Ai2).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.8f, 0.0001f);
        AssertBool(state.GoblinShadowflameSpawnRequested).IsFalse();

        for (int i = 0; i < 58; i++)
            state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(59f);
        AssertBool(state.GoblinShadowflameSpawnRequested).IsFalse();
        state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(60f);
        AssertBool(state.GoblinShadowflameSpawnRequested).IsTrue();
        AssertFloat(state.Ai3).IsEqual(1f);

        state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(61f);
        AssertBool(state.GoblinShadowflameSpawnRequested).IsFalse();
        for (int i = 0; i < 28; i++)
            state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(89f);
        state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(-2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TenApparitionsDoubleTimerAndOverflowLaunchesIntoAscend()
    {
        var state = State();
        var ctx = Ctx(apparitionCount: 10);
        state = Enemy.StepAi003FighterState(state, Profile, ctx);
        AssertFloat(state.Ai2).IsEqual(2f);
        AssertFloat(state.Ai3).IsEqual(0f);

        var launch = State(ai2: 358f, velocity: new Vector3(0.5f, 0f, 0f));
        launch = Enemy.StepAi003FighterState(launch, Profile,
            Ctx(apparitionCount: 10));
        AssertFloat(launch.Ai3).IsEqual(-2f);
        AssertFloat(launch.Ai2).IsEqual(0f);
        // Velocity.Y started 0, launch +3, post-AI gravity -0.3 = 2.7.
        AssertFloat(launch.VelocityPx.Y).IsEqualApprox(2.7f, 0.001f);
        AssertBool(launch.JumpedThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HomingLandsUnder500WithoutSolidOverlapAndKeepsChaosThreshold()
    {
        var state = State(ai3: -1f, velocity: new Vector3(0f, 0f, 0f),
            localAi3: 0f);
        state = Enemy.StepAi003FighterState(state, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 200f, targetCenterDistancePx: 200f,
                chaosRoll: 100));
        AssertBool(state.GoblinSummonerAirThisTick).IsTrue();
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.225f, 0.0001f);
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.LocalAi3).IsEqual(1f);
        AssertBool(state.GoblinChaosBallSpawnRequested).IsFalse();

        var overlap = State(ai3: -1f);
        overlap = Enemy.StepAi003FighterState(overlap, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 200f, targetCenterDistancePx: 200f,
                bodyOverlap: true, chaosRoll: 100));
        AssertFloat(overlap.Ai3).IsEqual(-1f);
        AssertFloat(overlap.VelocityPx.X).IsEqualApprox(0.225f, 0.0001f);
        AssertBool(overlap.GoblinSummonerAirThisTick).IsTrue();

        var far = State(ai3: -1f);
        far = Enemy.StepAi003FighterState(far, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 600f, targetCenterDistancePx: 600f,
                chaosRoll: 100));
        AssertFloat(far.Ai3).IsEqual(-1f);
        AssertFloat(far.VelocityPx.X).IsEqualApprox(0.275f, 0.0001f);

        var chaos = State(ai3: -1f, localAi3: 20f);
        chaos = Enemy.StepAi003FighterState(chaos, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 600f, targetCenterDistancePx: 600f,
                chaosRoll: 20));
        AssertBool(chaos.GoblinChaosBallSpawnRequested).IsTrue();
        AssertFloat(chaos.LocalAi3).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AscendDashDescendTransitionsAndCapsMatchVanilla()
    {
        var ascend = State(ai3: -2f, velocity: new Vector3(2f, 1f, 0f));
        ascend = Enemy.StepAi003FighterState(ascend, Profile,
            Ctx(onFloor: false, verticalCenterDeltaPx: -100f, chaosRoll: 100));
        AssertBool(ascend.GoblinSummonerAirThisTick).IsTrue();
        AssertFloat(ascend.VelocityPx.Y).IsEqualApprox(1.2f, 0.0001f);
        AssertFloat(ascend.VelocityPx.X).IsEqualApprox(1.98f, 0.0001f);
        AssertFloat(ascend.Ai3).IsEqual(-2f);

        // Cap +10 px/tick upward.
        var cap = State(ai3: -2f, velocity: new Vector3(0f, 9.95f, 0f));
        cap = Enemy.StepAi003FighterState(cap, Profile, Ctx(onFloor: false, chaosRoll: 100));
        AssertFloat(cap.VelocityPx.Y).IsEqual(10f);

        // Player >200px below starts dash toward the target heading.
        var dashStart = State(ai3: -2f, velocity: new Vector3(-2f, 0f, 0f));
        dashStart = Enemy.StepAi003FighterState(dashStart, Profile,
            Ctx(onFloor: false, targetHeading: Vector3.Left, verticalCenterDeltaPx: -201f,
                horizontalDistancePx: 300f, chaosRoll: 100));
        AssertFloat(dashStart.Ai3).IsEqual(-3f);
        AssertFloat(dashStart.Ai2).IsEqual(-1f);
        AssertFloat(dashStart.VelocityPx.X).IsEqualApprox(-1.98f, 0.0001f);
        AssertFloat(dashStart.Heading.X).IsEqual(-1f);

        var dash = State(ai3: -3f, ai2: 1f,
            velocity: new Vector3(1f, 2f, 0f));
        dash = Enemy.StepAi003FighterState(dash, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 100f, chaosRoll: 100));
        AssertFloat(dash.VelocityPx.X).IsEqualApprox(1.3f, 0.0001f);
        AssertFloat(dash.VelocityPx.Y).IsEqualApprox(1.8f, 0.0001f);
        AssertFloat(dash.Ai3).IsEqual(-3f);

        var dashCap = State(ai3: -3f, ai2: 1f,
            velocity: new Vector3(9.9f, 0f, 0f));
        dashCap = Enemy.StepAi003FighterState(dashCap, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 100f, chaosRoll: 100));
        AssertFloat(dashCap.VelocityPx.X).IsEqual(10f);

        var behind = State(ai3: -3f, ai2: 1f);
        behind = Enemy.StepAi003FighterState(behind, Profile,
            Ctx(onFloor: false, targetHeading: Vector3.Left, horizontalDistancePx: 350f,
                targetCenterDistancePx: 350f, chaosRoll: 100));
        AssertFloat(behind.Ai3).IsEqual(-4f);
        AssertFloat(behind.Ai2).IsEqual(0f);

        var dashFar = State(ai3: -3f, ai2: 1f);
        dashFar = Enemy.StepAi003FighterState(dashFar, Profile,
            Ctx(onFloor: false, horizontalDistancePx: 801f, targetCenterDistancePx: 801f,
                chaosRoll: 100));
        AssertFloat(dashFar.Ai3).IsEqual(-1f);
        AssertFloat(dashFar.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DescendFallsThroughGenericSteeringWithLandingAndExitBranches()
    {
        var state = State(ai3: -4f, ai2: 10f,
            velocity: new Vector3(1f, 1f, 0f));
        state = Enemy.StepAi003FighterState(state, Profile,
            Ctx(onFloor: false, targetValid: false, landingFloor: false, bodyOverlap: false,
                chaosRoll: 100));
        AssertFloat(state.Ai2).IsEqual(11f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0.9f, 0.0001f);
        AssertBool(state.GoblinSummonerAirThisTick).IsTrue();
        AssertBool(state.DespawnEncouraged).IsTrue();

        var blockedLanding = State(ai3: -4f, ai2: 10f,
            velocity: new Vector3(0f, 1f, 0f));
        blockedLanding = Enemy.StepAi003FighterState(blockedLanding, Profile,
            Ctx(onFloor: false, landingFloor: true, bodyOverlap: true, chaosRoll: 100));
        AssertFloat(blockedLanding.Ai3).IsEqual(-4f);
        AssertFloat(blockedLanding.Ai2).IsEqual(11f);

        var landed = State(ai3: -4f, ai2: 10f,
            velocity: new Vector3(0f, 1f, 0f));
        landed = Enemy.StepAi003FighterState(landed, Profile,
            Ctx(onFloor: false, landingFloor: true, bodyOverlap: false, chaosRoll: 100));
        AssertFloat(landed.Ai3).IsEqual(0f);
        AssertFloat(landed.Ai2).IsEqual(0f);

        var timeout = State(ai3: -4f, ai2: 300f,
            velocity: new Vector3(0f, 1f, 0f));
        timeout = Enemy.StepAi003FighterState(timeout, Profile,
            Ctx(onFloor: false, landingFloor: false, chaosRoll: 100));
        AssertFloat(timeout.Ai3).IsEqual(-1f);
        AssertFloat(timeout.Ai2).IsEqual(0f);

        var belowTarget = State(ai3: -4f, ai2: 10f,
            velocity: new Vector3(0f, 1f, 0f));
        belowTarget = Enemy.StepAi003FighterState(belowTarget, Profile,
            Ctx(onFloor: false, verticalCenterDeltaPx: 201f, chaosRoll: 100));
        AssertFloat(belowTarget.Ai3).IsEqual(-1f);
        AssertFloat(belowTarget.Ai2).IsEqual(0f);
    }
}
