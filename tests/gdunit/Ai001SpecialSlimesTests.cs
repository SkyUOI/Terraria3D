using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI001-HOPPINJACK-TOWNSLIME: pure AI_001 coverage for NPC 304 Hoppin
/// Jack health-based charge bonus/always-chase and NPC 685 Bound Town Slime
/// Old gentle hop scaling + 50% direction flip (NPC.cs 51464/51883/51950).
/// </summary>
[TestSuite]
public partial class Ai001SpecialSlimesTests
{
    private static Enemy.Ai001SlimeContext GroundCtx(bool chase, float lifeFraction = 0f,
        System.Func<int, int>? nextInt = null) =>
        new()
        {
            SelfPositionPx = Vector3.Zero,
            TargetHeading = new Vector3(100f, 0f, 0f),
            TargetValid = true,
            OnFloor = true,
            Wet = false,
            ChaseAllowed = chase,
            LifeFraction = lifeFraction,
            NextInt = nextInt,
        };

    private static Enemy.Ai001SlimeState SlimeState(float ai0, int headingX = 1) =>
        new()
        {
            Ai0 = ai0,
            Ai2 = 1f,
            Heading = new Vector3(headingX, 0f, 0f),
            FacingSign = headingX < 0 ? -1 : 1,
            VelocityPx = Vector3.Zero,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void HoppinJackKindAlwaysChaseAndHealthChargeBonusMatchVanilla()
    {
        AssertInt((int)Enemy.ResolveAi001SlimeKind("HoppinJack")).IsEqual(18);
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.HoppinJack)).IsTrue();
        AssertInt((int)Enemy.ResolveAi001SlimeKind("BoundTownSlimeOld")).IsEqual(19);
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.BoundTownSlimeOld)).IsFalse();

        // Grounded charge = base 1 + chase 1 + (1 - life/lifeMax)*10.
        // At half life: -20 + 2 + 5 = -13; no jump band yet.
        var half = Enemy.StepAi001SlimeState(SlimeState(-20f),
            Enemy.Ai001SlimeKind.HoppinJack, GroundCtx(true, 0.5f));
        AssertFloat(half.Ai0).IsEqualApprox(-13f, 0.001f);
        AssertBool(half.JumpedThisTick).IsFalse();

        // Full health: -20 + 2 + 0 = -18.
        var full = Enemy.StepAi001SlimeState(SlimeState(-20f),
            Enemy.Ai001SlimeKind.HoppinJack, GroundCtx(true, 1f));
        AssertFloat(full.Ai0).IsEqualApprox(-18f, 0.001f);

        // Quarter health: -20 + 2 + 7.5 = -10.5.
        var low = Enemy.StepAi001SlimeState(SlimeState(-20f),
            Enemy.Ai001SlimeKind.HoppinJack, GroundCtx(true, 0.25f));
        AssertFloat(low.Ai0).IsEqualApprox(-10.5f, 0.001f);

        // LifeFraction default 0 (unset) does not add a bonus.
        var unset = Enemy.StepAi001SlimeState(SlimeState(-20f),
            Enemy.Ai001SlimeKind.HoppinJack, GroundCtx(true, 0f));
        AssertFloat(unset.Ai0).IsEqualApprox(-18f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BoundTownSlimeOldHopScalingAndDirectionFlipMatchVanilla()
    {
        // Band 1 jump: vy 6 * 0.5 = 3, horizontal +2 * 0.2 = 0.4; roll 0 flips
        // direction without reversing current velocity.
        var flip = Enemy.StepAi001SlimeState(SlimeState(-1f),
            Enemy.Ai001SlimeKind.BoundTownSlimeOld,
            GroundCtx(false, nextInt: _ => 0));
        AssertBool(flip.JumpedThisTick).IsTrue();
        AssertInt(flip.JumpBand).IsEqual(1);
        // Jump up 3 px/tick, then post-AI gravity subtracts 0.3 -> 2.7.
        AssertFloat(flip.VelocityPx.Y).IsEqualApprox(2.7f, 0.0001f);
        AssertFloat(flip.VelocityPx.X).IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(flip.Ai0).IsEqual(-1120f);
        AssertInt(flip.FacingSign).IsEqual(-1);
        AssertFloat(flip.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertBool(flip.FlippedThisTick).IsFalse();

        // Roll 1 keeps direction while preserving the same scaled hop velocities.
        var keep = Enemy.StepAi001SlimeState(SlimeState(-1f),
            Enemy.Ai001SlimeKind.BoundTownSlimeOld,
            GroundCtx(false, nextInt: _ => 1));
        AssertFloat(keep.VelocityPx.Y).IsEqualApprox(2.7f, 0.0001f);
        AssertFloat(keep.VelocityPx.X).IsEqualApprox(0.4f, 0.0001f);
        AssertInt(keep.FacingSign).IsEqual(1);
        AssertFloat(keep.Heading.X).IsEqualApprox(1f, 0.0001f);

        // Band 3 big hop: vy 8 * 0.5 = 4, horizontal +3 * 0.2 = 0.6.
        var big = Enemy.StepAi001SlimeState(SlimeState(-1501f),
            Enemy.Ai001SlimeKind.BoundTownSlimeOld,
            GroundCtx(false, nextInt: _ => 1));
        AssertBool(big.JumpedThisTick).IsTrue();
        AssertInt(big.JumpBand).IsEqual(3);
        AssertFloat(big.VelocityPx.Y).IsEqualApprox(3.7f, 0.0001f);
        AssertFloat(big.VelocityPx.X).IsEqualApprox(0.6f, 0.0001f);
        AssertFloat(big.Ai0).IsEqual(-200f);
    }
}
