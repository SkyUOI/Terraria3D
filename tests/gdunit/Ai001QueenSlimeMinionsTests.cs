using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI001-QUEENSLIMEMINIONS: pure tests for the vanilla AI_001_Slimes
/// Queen Slime minion branches (Terraria 1.4.6.2 NPC.cs 51622-51734 and
/// 51877-51948): Crystal Slime 658 / Bouncy Slime 659 chase flag, charge
/// bonuses, jump threshold/scaling, Projectile 920/921 volleys, cooldowns,
/// Expert triple condition and Classic/Expert/Master damage.
/// </summary>
[TestSuite]
public partial class Ai001QueenSlimeMinionsTests
{
    private static Enemy.Ai001SlimeState State(
        float ai0 = -100f, float localAi0 = 0f, Vector3? velocity = null) =>
        new()
        {
            Ai0 = ai0,
            Ai2 = 1f,
            LocalAi0 = localAi0,
            Heading = Vector3.Right,
            FacingSign = 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };

    private static Enemy.Ai001SlimeContext Ctx(
        Vector3? targetDelta = null, float targetTopDeltaY = 0f,
        bool expert = false, bool master = false, int blueCount = 1,
        bool wet = false, bool lineOfSight = true, bool targetValid = true,
        System.Func<int, int>? nextInt = null) =>
        new()
        {
            SelfPositionPx = new Vector3(100f, 20f, 0f),
            TargetHeading = Vector3.Right,
            TargetValid = targetValid,
            OnFloor = true,
            Wet = wet,
            ChaseAllowed = true,
            ExpertMode = expert,
            MasterMode = master,
            DistanceToTargetPx = (targetDelta ?? new Vector3(100f, 0f, 0f)).Length(),
            LineOfSight = lineOfSight,
            TargetCenterDeltaPx = targetDelta ?? new Vector3(100f, 0f, 0f),
            TargetTopDeltaYPx = targetTopDeltaY,
            QueenSlimeBlueCount = blueCount,
            NextInt = nextInt ?? (_ => 0),
        };

    [TestCase]
    [RequireGodotRuntime]
    public void QueenSlimeSlimeKindsChargeThresholdAndHopScalingMatchVanilla()
    {
        AssertInt((int)Enemy.ResolveAi001SlimeKind("QueenSlimeMinionBlue"))
            .IsEqual((int)Enemy.Ai001SlimeKind.QueenSlimeMinionBlue);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("QueenSlimeMinionPink"))
            .IsEqual((int)Enemy.Ai001SlimeKind.QueenSlimeMinionPink);
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.QueenSlimeMinionBlue)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.QueenSlimeMinionPink)).IsTrue();
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.QueenSlimeMinionBlue))
            .IsEqual(5f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.QueenSlimeMinionPink))
            .IsEqual(3f);
        AssertFloat(Enemy.Ai001JumpThreshold(Enemy.Ai001SlimeKind.QueenSlimeMinionBlue))
            .IsEqual(-1000f);
        AssertFloat(Enemy.Ai001JumpThreshold(Enemy.Ai001SlimeKind.QueenSlimeMinionPink))
            .IsEqual(-500f);

        // Crystal 658: ground charge 1+1+5=7; band1 small hop is vanilla 6 up / 2 forward.
        var crystal = Enemy.StepAi001SlimeState(State(ai0: -1f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue, Ctx(targetValid: false));
        AssertBool(crystal.JumpedThisTick).IsTrue();
        AssertInt(crystal.JumpBand).IsEqual(1);
        AssertFloat(crystal.VelocityPx.Y).IsEqualApprox(5.7f, 0.0001f);
        AssertFloat(crystal.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        AssertFloat(crystal.Ai0).IsEqual(-1120f);

        // Bouncy 659: ground charge 1+1+3=5; band1 uses threshold -500 and
        // scales the hop vertically x1.6 (6->9.6 then gravity -0.3) and x1.2.
        var bouncySmall = Enemy.StepAi001SlimeState(State(ai0: -1f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink, Ctx(targetValid: false));
        AssertBool(bouncySmall.JumpedThisTick).IsTrue();
        AssertInt(bouncySmall.JumpBand).IsEqual(1);
        AssertFloat(bouncySmall.VelocityPx.Y).IsEqualApprox(9.3f, 0.0001f);
        AssertFloat(bouncySmall.VelocityPx.X).IsEqualApprox(2.4f, 0.0001f);
        AssertFloat(bouncySmall.Ai0).IsEqual(-620f);

        // Bouncy band3 big hop: 8*1.6-0.3=12.5 up, 3*1.2=3.6 forward.
        var bouncyBig = Enemy.StepAi001SlimeState(State(ai0: -755f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink, Ctx(targetValid: false));
        AssertBool(bouncyBig.JumpedThisTick).IsTrue();
        AssertInt(bouncyBig.JumpBand).IsEqual(3);
        AssertFloat(bouncyBig.VelocityPx.Y).IsEqualApprox(12.5f, 0.0001f);
        AssertFloat(bouncyBig.VelocityPx.X).IsEqualApprox(3.6f, 0.0001f);
        AssertFloat(bouncyBig.Ai0).IsEqual(-200f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CrystalSlimeAimedShotCooldownVelocityAndDamageMatchVanilla()
    {
        var classic = Enemy.StepAi001SlimeState(
            State(ai0: -100f, velocity: new Vector3(10f, 0f, 0f)),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue, Ctx());
        AssertFloat(classic.Ai0).IsEqual(-33f);
        AssertFloat(classic.VelocityPx.X).IsEqualApprox(7.2f, 0.0001f); // 10*0.9*0.8
        AssertFloat(classic.LocalAi0).IsEqual(50f);
        AssertInt(classic.QueenSlimeShotCount).IsEqual(1);
        AssertInt(classic.QueenSlimeShotProjectileType).IsEqual(920);
        AssertInt(classic.QueenSlimeShotDamage).IsEqual(15);
        AssertFloat(classic.QueenSlimeShotVelocityPx0.X).IsEqualApprox(9f, 0.0001f);
        AssertFloat(classic.QueenSlimeShotVelocityPx0.Y).IsEqualApprox(0f, 0.0001f);

        // Expert <5 Crystal Slimes takes the triple branch; force the single
        // aimed branch with count=5 to check the 17/20 MultiLerp damage.
        var expert = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue,
            Ctx(expert: true, blueCount: 5));
        AssertInt(expert.QueenSlimeShotCount).IsEqual(1);
        AssertInt(expert.QueenSlimeShotProjectileType).IsEqual(920);
        AssertInt(expert.QueenSlimeShotDamage).IsEqual(17);
        AssertFloat(expert.LocalAi0).IsEqual(50f);

        var master = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue,
            Ctx(expert: true, master: true, blueCount: 5));
        AssertInt(master.QueenSlimeShotDamage).IsEqual(20);
        AssertFloat(master.LocalAi0).IsEqual(50f);

        // Line-of-sight and strict |dx|<500, |dy|<550 gates suppress the shot.
        var outOfRange = Enemy.StepAi001SlimeState(
            State(ai0: -100f), Enemy.Ai001SlimeKind.QueenSlimeMinionBlue,
            Ctx(targetDelta: new Vector3(500f, 0f, 0f)));
        AssertInt(outOfRange.QueenSlimeShotCount).IsEqual(0);
        AssertFloat(outOfRange.LocalAi0).IsEqual(0f);
        AssertFloat(outOfRange.Ai0).IsEqual(-93f);

        var noLos = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue, Ctx(lineOfSight: false));
        AssertInt(noLos.QueenSlimeShotCount).IsEqual(0);

        // localAI[0] decrements before the wet gate, like NPC.cs 51624-51627.
        var wet = Enemy.StepAi001SlimeState(State(localAi0: 5f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue, Ctx(wet: true));
        AssertFloat(wet.LocalAi0).IsEqual(4f);
        AssertInt(wet.QueenSlimeShotCount).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CrystalSlimeExpertTripleVolleyThresholdAndCountMatchVanilla()
    {
        var triple = Enemy.StepAi001SlimeState(State(ai0: -100f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue,
            Ctx(expert: true, blueCount: 4));
        AssertInt(triple.QueenSlimeShotCount).IsEqual(3);
        AssertInt(triple.QueenSlimeShotProjectileType).IsEqual(920);
        AssertInt(triple.QueenSlimeShotDamage).IsEqual(17);
        AssertFloat(triple.LocalAi0).IsEqual(25f);
        AssertFloat(triple.VelocityPx.X).IsEqual(0f);
        // Deterministic NextInt=0 => jitter rolls -50 (x0.75) and speed 5.5.
        AssertFloat(triple.QueenSlimeShotVelocityPx0.X).IsEqualApprox(-1.33395f, 0.001f);
        AssertFloat(triple.QueenSlimeShotVelocityPx0.Y).IsEqualApprox(5.33578f, 0.001f);
        AssertFloat(triple.QueenSlimeShotVelocityPx1.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(triple.QueenSlimeShotVelocityPx1.Y).IsEqualApprox(5.5f, 0.001f);
        AssertFloat(triple.QueenSlimeShotVelocityPx2.X).IsEqualApprox(1.33395f, 0.001f);
        AssertFloat(triple.QueenSlimeShotVelocityPx2.Y).IsEqualApprox(5.33578f, 0.001f);

        // At 5 active Crystal Slimes Expert falls back to the single aimed shot.
        var capped = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue,
            Ctx(expert: true, blueCount: 5));
        AssertInt(capped.QueenSlimeShotCount).IsEqual(1);
        AssertInt(capped.QueenSlimeShotProjectileType).IsEqual(920);
        AssertInt(capped.QueenSlimeShotDamage).IsEqual(17);
        AssertFloat(capped.LocalAi0).IsEqual(50f);

        // Non-Expert always uses the single aimed shot, even with count < 5.
        var classic = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionBlue,
            Ctx(expert: false, blueCount: 1));
        AssertInt(classic.QueenSlimeShotCount).IsEqual(1);
        AssertInt(classic.QueenSlimeShotDamage).IsEqual(15);
        AssertFloat(classic.LocalAi0).IsEqual(50f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BouncySlimeAimedShotCooldownScalingVelocityAndDamageMatchVanilla()
    {
        // 300 px: (4.5/300*2)*1.25 = 0.0375 => 11.25 px/tick toward target.
        var classic = Enemy.StepAi001SlimeState(State(ai0: -100f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink,
            Ctx(targetDelta: new Vector3(300f, 0f, 0f)));
        AssertFloat(classic.Ai0).IsEqual(-35f);
        AssertFloat(classic.LocalAi0).IsEqual(40f);
        AssertInt(classic.QueenSlimeShotCount).IsEqual(1);
        AssertInt(classic.QueenSlimeShotProjectileType).IsEqual(921);
        AssertInt(classic.QueenSlimeShotDamage).IsEqual(15);
        AssertFloat(classic.QueenSlimeShotVelocityPx0.X).IsEqualApprox(11.25f, 0.0001f);

        // 400 px: 1.75x range multiplier => 4.5*2*1.75 = 15.75 px/tick.
        var far = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink,
            Ctx(targetDelta: new Vector3(400f, 0f, 0f)));
        AssertFloat(far.QueenSlimeShotVelocityPx0.X).IsEqualApprox(15.75f, 0.0001f);

        // Expert/Master cooldown drops 40 -> 30; damage MultiLerp 15/17/20.
        var expert = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink,
            Ctx(expert: true));
        AssertFloat(expert.LocalAi0).IsEqual(30f);
        AssertInt(expert.QueenSlimeShotDamage).IsEqual(17);

        var master = Enemy.StepAi001SlimeState(State(),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink,
            Ctx(expert: true, master: true));
        AssertFloat(master.LocalAi0).IsEqual(30f);
        AssertInt(master.QueenSlimeShotDamage).IsEqual(20);

        // Vertical gate |dy| < 550.
        var outOfRange = Enemy.StepAi001SlimeState(State(ai0: -100f),
            Enemy.Ai001SlimeKind.QueenSlimeMinionPink,
            Ctx(targetDelta: new Vector3(100f, 550f, 0f)));
        AssertInt(outOfRange.QueenSlimeShotCount).IsEqual(0);
        AssertFloat(outOfRange.Ai0).IsEqual(-95f);
    }
}
