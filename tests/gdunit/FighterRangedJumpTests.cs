using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-RANGED-JUMP: pure vanilla AI_003 ranged grounded jump decisions,
/// gravity and ai[3] stuck counter (NPC.cs 50455-50740).
/// </summary>
[TestSuite]
public partial class FighterRangedJumpTests
{
    private static Enemy.FighterRangedJumpState State(
        float vx = 0.5f, float vy = 0f, float vz = 0f, float stuck = 0f) =>
        new()
        {
            VelocityPx = new Vector3(vx, vy, vz),
            StuckTicks = stuck,
        };

    private static Enemy.FighterRangedJumpContext Ctx(
        bool onFloor = true, bool floorSupport = true, bool overhead = false,
        bool movingForward = true, bool justHit = false, bool startedAtRest = false,
        bool foot = false, bool torso = false, bool head = false,
        bool aboveHead = false, bool tiny = false, bool ledge = false,
        bool targetAtOrAbove = false, bool expert = false,
        bool targetAboveTop = false, float horiz = 100f,
        float playerWidth = 20f, float gap = 0f, bool lineOfSight = false,
        bool platform = false) =>
        new()
        {
            OnFloor = onFloor,
            FloorSupport = floorSupport,
            OverheadBlocked = overhead,
            MovingForward = movingForward,
            JustHit = justHit,
            StartedAtRest = startedAtRest,
            AheadFootSolid = foot,
            AheadTorsoBlocked = torso,
            AheadHeadBlocked = head,
            AheadAboveHeadBlocked = aboveHead,
            TinyStepOffset = tiny,
            LedgeAheadNoFloor = ledge,
            TargetAtOrAboveBottom = targetAtOrAbove,
            ExpertMode = expert,
            TargetBottomAboveTop = targetAboveTop,
            HorizontalCenterDistancePx = horiz,
            PlayerWidthPx = playerWidth,
            PlayerBottomToTopGapPx = gap,
            TargetLineOfSight = lineOfSight,
            PlatformWithinSixTilesAbove = platform,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void WallAndStepJumpsMatchVanillaVelocityBranches()
    {
        // One voxel above feet: -6 then post-AI gravity 0.3 -> 5.7.
        var one = Enemy.StepFighterRangedJump(
            State(), Ctx(torso: true));
        AssertBool(one.JumpedThisTick).IsTrue();
        AssertInt((int)one.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.OneBlock);
        AssertFloat(one.VelocityPx.Y).IsEqualApprox(5.7f, 0.0001f);
        AssertFloat(one.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);

        // Head cell blocked with clear above-head cell: -7 - 0.3 = 6.7.
        var two = Enemy.StepFighterRangedJump(
            State(), Ctx(head: true));
        AssertBool(two.JumpedThisTick).IsTrue();
        AssertInt((int)two.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.TwoBlock);
        AssertFloat(two.VelocityPx.Y).IsEqualApprox(6.7f, 0.0001f);

        // High wall with above-head cell blocked: -8 - 0.3 = 7.7.
        var three = Enemy.StepFighterRangedJump(
            State(), Ctx(head: true, aboveHead: true));
        AssertBool(three.JumpedThisTick).IsTrue();
        AssertInt((int)three.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.ThreeBlock);
        AssertFloat(three.VelocityPx.Y).IsEqualApprox(7.7f, 0.0001f);

        // Small obstacle >20px below feet tile: -5 - 0.3 = 4.7.
        var tiny = Enemy.StepFighterRangedJump(
            State(), Ctx(foot: true, tiny: true));
        AssertBool(tiny.JumpedThisTick).IsTrue();
        AssertInt((int)tiny.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.TinyStep);
        AssertFloat(tiny.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);

        // TinyStepOffset alone without a solid foot cell does not jump.
        var noFoot = Enemy.StepFighterRangedJump(
            State(), Ctx(tiny: true));
        AssertBool(noFoot.JumpedThisTick).IsFalse();
        AssertFloat(noFoot.VelocityPx.Y).IsEqual(0f);

        // One voxel obstacle alone (foot cell solid, torso clear) is a step-up,
        // not a jump.
        var step = Enemy.StepFighterRangedJump(State(), Ctx(foot: true));
        AssertBool(step.JumpedThisTick).IsFalse();
        AssertFloat(step.VelocityPx.Y).IsEqual(0f);

        // Wall jumps require grounded floor support, moving forward, and no
        // overhead ceiling blocking the head scan.
        AssertBool(Enemy.StepFighterRangedJump(
            State(), Ctx(head: true, floorSupport: false)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(), Ctx(head: true, overhead: true)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(), Ctx(head: true, movingForward: false)).JumpedThisTick).IsFalse();
        AssertFloat(Enemy.StepFighterRangedJump(
            State(), Ctx(head: true, movingForward: false)).VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LedgeJumpScalesHorizontalByOnePointFiveWhenTargetAtOrAbove()
    {
        var ledge = Enemy.StepFighterRangedJump(
            State(vx: 0.5f, vz: 0.4f),
            Ctx(ledge: true, targetAtOrAbove: true));
        AssertBool(ledge.JumpedThisTick).IsTrue();
        AssertInt((int)ledge.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.Ledge);
        AssertFloat(ledge.VelocityPx.Y).IsEqualApprox(7.7f, 0.0001f);
        AssertFloat(ledge.VelocityPx.X).IsEqualApprox(0.75f, 0.0001f);
        AssertFloat(ledge.VelocityPx.Z).IsEqualApprox(0.6f, 0.0001f);

        var below = Enemy.StepFighterRangedJump(
            State(vx: 0.5f, vz: 0.4f),
            Ctx(ledge: true, targetAtOrAbove: false));
        AssertBool(below.JumpedThisTick).IsFalse();
        AssertFloat(below.VelocityPx.Y).IsEqual(0f);
        AssertFloat(below.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(below.VelocityPx.Z).IsEqualApprox(0.4f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RestHopRequiresAtRestFlagNotJustHitAndStuckOne()
    {
        var hop = Enemy.StepFighterRangedJump(
            State(stuck: 1f),
            Ctx(startedAtRest: true, justHit: false));
        AssertBool(hop.JumpedThisTick).IsTrue();
        AssertInt((int)hop.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.RestHop);
        AssertFloat(hop.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);

        AssertBool(Enemy.StepFighterRangedJump(
            State(stuck: 1f),
            Ctx(startedAtRest: false)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(stuck: 1f),
            Ctx(startedAtRest: true, justHit: true)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(stuck: 0f),
            Ctx(startedAtRest: true)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(stuck: 2f),
            Ctx(startedAtRest: true)).JumpedThisTick).IsFalse();

        // Wall jump takes precedence over rest hop and expert jump on the same tick.
        var wall = Enemy.StepFighterRangedJump(
            State(stuck: 1f),
            Ctx(startedAtRest: true, head: true, expert: true,
                targetAboveTop: true, gap: 20f, lineOfSight: true));
        AssertInt((int)wall.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.TwoBlock);
        AssertFloat(wall.VelocityPx.Y).IsEqualApprox(6.7f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExpertElevatedTargetJumpUsesThreeWidthsSixTilesAndLineOfSight()
    {
        var expert = Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: true, targetAboveTop: true, horiz: 45f,
                playerWidth: 20f, gap: 80f, lineOfSight: true));
        AssertBool(expert.JumpedThisTick).IsTrue();
        AssertInt((int)expert.JumpKind).IsEqual((int)Enemy.FighterRangedJumpKind.Expert);
        AssertFloat(expert.VelocityPx.Y).IsEqualApprox(7.6f, 0.0001f);

        // Beyond 6 tiles, a platform within 6 tiles above the feet enables 7.9.
        var platform = Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: true, targetAboveTop: true, horiz: 45f,
                gap: 120f, lineOfSight: true, platform: true));
        AssertBool(platform.JumpedThisTick).IsTrue();
        AssertFloat(platform.VelocityPx.Y).IsEqualApprox(7.6f, 0.0001f);

        AssertBool(Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: true, targetAboveTop: true, horiz: 45f,
                gap: 120f, lineOfSight: true)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: true, targetAboveTop: true, horiz: 60f,
                playerWidth: 20f, gap: 80f, lineOfSight: true)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: true, targetAboveTop: true, horiz: 45f,
                gap: 80f, lineOfSight: false)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: false, targetAboveTop: true, horiz: 45f,
                gap: 80f, lineOfSight: true)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepFighterRangedJump(
            State(),
            Ctx(expert: true, targetAboveTop: false, horiz: 45f,
                gap: 80f, lineOfSight: true)).JumpedThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AirborneGravityAndStuckCounterMatchVanilla()
    {
        var air = Enemy.StepFighterRangedJump(
            State(vx: 0.5f, vy: 2f), Ctx(onFloor: false));
        AssertBool(air.JumpedThisTick).IsFalse();
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(1.7f, 0.0001f);
        for (int i = 0; i < 100; i++)
            air = Enemy.StepFighterRangedJump(air, Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.Y).IsEqual(-Enemy.FighterRangedMaxFallPxPerTick);

        // Stuck counter: increment when not moved / at threshold / wrong way.
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            0f, new Vector3(0.5f, 0f, 0f), Vector3.Right, true,
            movedHorizontally: false, justHit: false, playerOverlap: false,
            update: true)).IsEqual(1f);
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            Enemy.FighterRangedStuckThresholdTicks,
            new Vector3(0.5f, 0f, 0f), Vector3.Right, true,
            movedHorizontally: true, justHit: false, playerOverlap: false,
            update: true)).IsEqual(Enemy.FighterRangedStuckThresholdTicks + 1f);
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            2f, new Vector3(-0.5f, 0f, 0f), Vector3.Right, true,
            movedHorizontally: true, justHit: false, playerOverlap: false,
            update: true)).IsEqual(3f);
        // Fast forward movement decrements; >600 wraps to zero.
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            5f, new Vector3(1.0f, 0f, 0f), Vector3.Right, true,
            movedHorizontally: true, justHit: false, playerOverlap: false,
            update: true)).IsEqual(4f);
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            601f, new Vector3(0f, 0f, 0f), Vector3.Right, true,
            movedHorizontally: false, justHit: false, playerOverlap: false,
            update: true)).IsEqual(0f);
        // justHit and player overlap reset; attack lockout skips update.
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            12f, Vector3.Zero, Vector3.Right, true,
            movedHorizontally: false, justHit: true, playerOverlap: false,
            update: true)).IsEqual(0f);
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            12f, Vector3.Zero, Vector3.Right, true,
            movedHorizontally: false, justHit: false, playerOverlap: true,
            update: true)).IsEqual(0f);
        AssertFloat(Enemy.StepFighterRangedStuckCounter(
            12f, Vector3.Zero, Vector3.Right, true,
            movedHorizontally: false, justHit: true, playerOverlap: false,
            update: false)).IsEqual(12f);
    }
}
