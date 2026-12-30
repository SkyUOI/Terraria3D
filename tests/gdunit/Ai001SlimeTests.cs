using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI001-SLIME-CORE: pure tests for vanilla AI_001_Slimes movement
/// (NPC.cs 50860-52000): hop charge bands, type timing, air steering, gravity
/// and wet bounce/buoyancy.
/// </summary>
[TestSuite]
public partial class Ai001SlimeTests
{
    private static Enemy.Ai001SlimeState State(
        float ai0 = -500f, float ai2 = 2f, Vector3? heading = null, Vector3? velocity = null)
    {
        return new Enemy.Ai001SlimeState
        {
            Ai0 = ai0,
            Ai2 = ai2,
            Heading = heading ?? Vector3.Right,
            VelocityPx = velocity ?? Vector3.Zero,
            FacingSign = (heading ?? Vector3.Right).X < 0f ? -1 : 1,
        };
    }

    private static Enemy.Ai001SlimeContext Ctx(
        bool onFloor = true, bool wet = false, bool chase = true,
        Vector3? targetHeading = null, bool targetValid = true, bool targetAbove = false,
        Vector3? pos = null, bool expert = false, float distancePx = 0f,
        bool lineOfSight = false, bool expandedLineOfSight = false)
    {
        return new Enemy.Ai001SlimeContext
        {
            SelfPositionPx = pos ?? new Vector3(100f, 20f, 0f),
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            ChaseAllowed = chase,
            TargetAbove = targetAbove,
            ExpertMode = expert,
            DistanceToTargetPx = distancePx,
            LineOfSight = lineOfSight,
            ExpandedLineOfSight = expandedLineOfSight,
        };
    }

    private sealed class RollQueue
    {
        private readonly Queue<int> _values;

        public RollQueue(params int[] values) => _values = new Queue<int>(values);

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new System.ArgumentOutOfRangeException(nameof(maxExclusive));
            if (_values.Count == 0)
                throw new System.InvalidOperationException("RollQueue exhausted");
            int value = _values.Dequeue();
            return ((value % maxExclusive) + maxExclusive) % maxExclusive;
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TypeMappingAndTraitsMatchVanillaRoster()
    {
        AssertInt((int)Enemy.ResolveAi001SlimeKind("BlueSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Basic);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("GreenSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Basic);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("Pinky")).IsEqual((int)Enemy.Ai001SlimeKind.Basic);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("MotherSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Basic);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("LavaSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Lava);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("DungeonSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Dungeon);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("CorruptSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Corrupt);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("IlluminantSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Illuminant);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("ToxicSludge")).IsEqual((int)Enemy.Ai001SlimeKind.Toxic);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("Crimslime")).IsEqual((int)Enemy.Ai001SlimeKind.Crimslime);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("IceSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Basic);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SpikedIceSlime")).IsEqual((int)Enemy.Ai001SlimeKind.SpikedIce);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SpikedJungleSlime")).IsEqual((int)Enemy.Ai001SlimeKind.SpikedJungle);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("UmbrellaSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Umbrella);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("RainbowSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Rainbow);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SlimeMasked")).IsEqual((int)Enemy.Ai001SlimeKind.Masked);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SlimeRibbonWhite")).IsEqual((int)Enemy.Ai001SlimeKind.Ribbon);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SlimeRibbonRed")).IsEqual((int)Enemy.Ai001SlimeKind.Ribbon);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SandSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Sand);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SlimeSpiked")).IsEqual((int)Enemy.Ai001SlimeKind.SlimeSpiked);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("GoldenSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Golden);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("ShimmerSlime")).IsEqual((int)Enemy.Ai001SlimeKind.Shimmer);

        // Slimer is NPC 121 AI_014; SlimedZombie is a zombie, not a slime.
        AssertInt((int)Enemy.ResolveAi001SlimeKind("Slimer")).IsEqual((int)Enemy.Ai001SlimeKind.None);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("SlimedZombie")).IsEqual((int)Enemy.Ai001SlimeKind.None);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("ArmedZombieSlimed")).IsEqual((int)Enemy.Ai001SlimeKind.None);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("KingSlime")).IsEqual((int)Enemy.Ai001SlimeKind.None);
        AssertInt((int)Enemy.ResolveAi001SlimeKind("WindyBalloon")).IsEqual((int)Enemy.Ai001SlimeKind.None);

        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Corrupt)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Crimslime)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Rainbow)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Golden)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.SpikedIce)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.SpikedJungle)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.SlimeSpiked)).IsTrue();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Basic)).IsFalse();
        AssertBool(Enemy.Ai001AlwaysChases(Enemy.Ai001SlimeKind.Lava)).IsFalse();

        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Lava)).IsEqual(2f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Dungeon)).IsEqual(3f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Corrupt)).IsEqual(4f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Illuminant)).IsEqual(2f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Crimslime)).IsEqual(1f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Rainbow)).IsEqual(2f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Golden)).IsEqual(3f);
        AssertFloat(Enemy.Ai001GroundChargeBonus(Enemy.Ai001SlimeKind.Basic)).IsEqual(0f);
        AssertFloat(Enemy.Ai001JumpThreshold(Enemy.Ai001SlimeKind.Golden)).IsEqual(-400f);
        AssertFloat(Enemy.Ai001JumpThreshold(Enemy.Ai001SlimeKind.Basic)).IsEqual(-1000f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpawnResetsAi0AndTargetThenFirstChaseHopArrivesOnTick50()
    {
        var state = State(ai0: 0f, ai2: 0f, heading: Vector3.Left);
        var ctx = Ctx(onFloor: true, chase: true, targetHeading: Vector3.Right);
        state = Enemy.StepAi001SlimeState(state, Enemy.Ai001SlimeKind.Basic, ctx);
        AssertFloat(state.Ai2).IsEqual(1f);
        AssertFloat(state.Ai0).IsEqual(-98f);
        AssertFloat(state.Heading.X).IsEqual(1f);
        AssertBool(state.NeedsTarget).IsTrue();
        AssertBool(state.JumpedThisTick).IsFalse();
        AssertFloat(state.VelocityPx.Y).IsEqual(0f);

        // Grow deterministic target heading each tick; only the first reset targets.
        for (int i = 2; i <= 49; i++)
        {
            state = Enemy.StepAi001SlimeState(state, Enemy.Ai001SlimeKind.Basic, ctx);
            AssertBool(state.JumpedThisTick).IsFalse();
        }
        AssertFloat(state.Ai0).IsEqual(-2f);

        state = Enemy.StepAi001SlimeState(state, Enemy.Ai001SlimeKind.Basic, ctx);
        AssertBool(state.JumpedThisTick).IsTrue();
        AssertInt(state.JumpBand).IsEqual(1);
        AssertFloat(state.Ai0).IsEqual(-1120f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);
        AssertFloat(state.VelocityPx.X).IsEqual(2f);
        AssertBool(state.HasAnchor).IsTrue();
        AssertBool(state.NeedsTarget).IsTrue();
        AssertVector(state.AnchorPx).IsEqual(ctx.SelfPositionPx);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChaseFlagControlsGroundChargeAndDoesNotRetargetWhileFullDaytime()
    {
        var calmCtx = Ctx(onFloor: true, chase: false, targetHeading: Vector3.Right);
        var calm = State(-100f, 1f, Vector3.Left);
        calm = Enemy.StepAi001SlimeState(calm, Enemy.Ai001SlimeKind.Basic, calmCtx);
        AssertFloat(calm.Ai0).IsEqual(-99f);
        AssertFloat(calm.Heading.X).IsEqual(-1f);
        AssertBool(calm.NeedsTarget).IsFalse();
        AssertBool(calm.JumpedThisTick).IsFalse();

        var chaseCtx = Ctx(onFloor: true, chase: true, targetHeading: Vector3.Right);
        var chase = State(-100f, 1f, Vector3.Left);
        chase = Enemy.StepAi001SlimeState(chase, Enemy.Ai001SlimeKind.Basic, chaseCtx);
        AssertFloat(chase.Ai0).IsEqual(-98f);
        AssertFloat(chase.Heading.X).IsEqual(-1f);

        // At ai2 == 1 a jump re-runs TargetClosest when chase is allowed.
        var jumpState = State(-2f, 1f, Vector3.Left);
        jumpState = Enemy.StepAi001SlimeState(jumpState, Enemy.Ai001SlimeKind.Basic, chaseCtx);
        AssertBool(jumpState.JumpedThisTick).IsTrue();
        AssertBool(jumpState.NeedsTarget).IsTrue();
        AssertFloat(jumpState.Heading.X).IsEqual(1f);
        AssertFloat(jumpState.VelocityPx.X).IsEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LowHighAndBigJumpBandsMatchVanillaValues()
    {
        var low1 = State(-2f, 2f, Vector3.Right);
        low1 = Enemy.StepAi001SlimeState(low1, Enemy.Ai001SlimeKind.Basic, Ctx(chase: true));
        AssertInt(low1.JumpBand).IsEqual(1);
        AssertFloat(low1.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);
        AssertFloat(low1.VelocityPx.X).IsEqual(2f);
        AssertFloat(low1.Ai0).IsEqual(-1120f);

        var low2 = State(-1002f, 2f, Vector3.Right);
        low2 = Enemy.StepAi001SlimeState(low2, Enemy.Ai001SlimeKind.Basic, Ctx(chase: true));
        AssertInt(low2.JumpBand).IsEqual(2);
        AssertFloat(low2.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);
        AssertFloat(low2.VelocityPx.X).IsEqual(2f);
        AssertFloat(low2.Ai0).IsEqual(-2120f);

        var big = State(-2002f, 2f, Vector3.Right);
        big = Enemy.StepAi001SlimeState(big, Enemy.Ai001SlimeKind.Basic, Ctx(chase: true));
        AssertInt(big.JumpBand).IsEqual(3);
        AssertFloat(big.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        AssertFloat(big.VelocityPx.X).IsEqual(3f);
        AssertFloat(big.Ai0).IsEqual(-200f);

        // Golden Slime uses -400 band boundaries: 20 ticks per charge, 5/tick.
        var goldenWait = State(-500f, 2f, Vector3.Right);
        goldenWait = Enemy.StepAi001SlimeState(goldenWait, Enemy.Ai001SlimeKind.Golden, Ctx(chase: true));
        AssertBool(goldenWait.JumpedThisTick).IsFalse();
        AssertFloat(goldenWait.Ai0).IsEqual(-495f);

        var goldenLow = State(-404f, 2f, Vector3.Right);
        goldenLow = Enemy.StepAi001SlimeState(goldenLow, Enemy.Ai001SlimeKind.Golden, Ctx(chase: true));
        AssertInt(goldenLow.JumpBand).IsEqual(2);
        AssertFloat(goldenLow.Ai0).IsEqual(-920f);
        AssertFloat(goldenLow.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);

        var goldenBig = State(-804f, 2f, Vector3.Right);
        goldenBig = Enemy.StepAi001SlimeState(goldenBig, Enemy.Ai001SlimeKind.Golden, Ctx(chase: true));
        AssertInt(goldenBig.JumpBand).IsEqual(3);
        AssertFloat(goldenBig.Ai0).IsEqual(-200f);
        AssertFloat(goldenBig.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GroundFrictionAirSteeringCapsAndFallSpeed()
    {
        var ground = State(ai0: -500f, velocity: new Vector3(10f, 0f, 5f));
        ground = Enemy.StepAi001SlimeState(ground, Enemy.Ai001SlimeKind.Basic, Ctx(chase: false, targetValid: false));
        AssertFloat(ground.VelocityPx.X).IsEqualApprox(8f, 0.001f);
        AssertFloat(ground.VelocityPx.Z).IsEqualApprox(4f, 0.001f);
        AssertFloat(ground.VelocityPx.Y).IsEqual(0f);

        var stop = State(ai0: -500f, velocity: new Vector3(0.1f, 0f, -0.1f));
        stop = Enemy.StepAi001SlimeState(stop, Enemy.Ai001SlimeKind.Basic, Ctx(chase: false, targetValid: false));
        AssertFloat(stop.VelocityPx.X).IsEqual(0f);
        AssertFloat(stop.VelocityPx.Z).IsEqual(0f);

        var air = State(ai0: -50f, ai2: 2f, velocity: Vector3.Zero);
        var airCtx = Ctx(onFloor: false, chase: false, targetHeading: Vector3.Right);
        air = Enemy.StepAi001SlimeState(air, Enemy.Ai001SlimeKind.Basic, airCtx);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(0.2f, 0.001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);
        for (int i = 0; i < 24; i++)
            air = Enemy.StepAi001SlimeState(air, Enemy.Ai001SlimeKind.Basic, airCtx);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-7.5f, 0.001f);

        var opposite = State(ai0: -50f, ai2: 2f, velocity: new Vector3(-1f, 0f, 0f));
        opposite = Enemy.StepAi001SlimeState(opposite, Enemy.Ai001SlimeKind.Basic, airCtx);
        AssertFloat(opposite.VelocityPx.X).IsEqualApprox(-0.93f, 0.001f);

        var leftAirCtx = Ctx(onFloor: false, chase: false, targetHeading: Vector3.Left);
        var leftAir = State(ai0: -50f, ai2: 2f, heading: Vector3.Left, velocity: new Vector3(-2.9f, 0f, 0f));
        leftAir = Enemy.StepAi001SlimeState(leftAir, Enemy.Ai001SlimeKind.Basic, leftAirCtx);
        AssertFloat(leftAir.VelocityPx.X).IsEqualApprox(-3.1f, 0.001f);

        var noTarget = State(ai0: -50f, ai2: 2f, velocity: new Vector3(1f, 0f, 0f));
        noTarget = Enemy.StepAi001SlimeState(noTarget, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, chase: false, targetValid: false));
        AssertFloat(noTarget.VelocityPx.X).IsEqual(1f);

        var fall = State(ai0: -50f, ai2: 2f, velocity: new Vector3(0f, -20f, 0f));
        fall = Enemy.StepAi001SlimeState(fall, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, chase: false, targetValid: false));
        AssertFloat(fall.VelocityPx.Y).IsEqual(-10f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ToxicSludgeScalesJumpVelocityAndLavaUsesStrongerHops()
    {
        var toxicLow = State(-2f, 2f, Vector3.Right);
        toxicLow = Enemy.StepAi001SlimeState(toxicLow, Enemy.Ai001SlimeKind.Toxic, Ctx(chase: true));
        AssertFloat(toxicLow.VelocityPx.Y).IsEqualApprox(7.5f, 0.001f);
        AssertFloat(toxicLow.VelocityPx.X).IsEqualApprox(2.4f, 0.001f);
        AssertFloat(toxicLow.Ai0).IsEqual(-1120f);

        var toxicBig = State(-2002f, 2f, Vector3.Right);
        toxicBig = Enemy.StepAi001SlimeState(toxicBig, Enemy.Ai001SlimeKind.Toxic, Ctx(chase: true));
        AssertFloat(toxicBig.VelocityPx.Y).IsEqualApprox(10.1f, 0.001f);
        AssertFloat(toxicBig.VelocityPx.X).IsEqualApprox(3.6f, 0.001f);
        AssertFloat(toxicBig.Ai0).IsEqual(-200f);

        var lavaLow = State(-4f, 2f, Vector3.Right);
        lavaLow = Enemy.StepAi001SlimeState(lavaLow, Enemy.Ai001SlimeKind.Lava, Ctx(chase: true));
        AssertInt(lavaLow.JumpBand).IsEqual(1);
        AssertFloat(lavaLow.VelocityPx.X).IsEqual(4f);
        AssertFloat(lavaLow.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);

        var lavaBig = State(-2004f, 2f, Vector3.Right);
        lavaBig = Enemy.StepAi001SlimeState(lavaBig, Enemy.Ai001SlimeKind.Lava, Ctx(chase: true));
        AssertInt(lavaBig.JumpBand).IsEqual(3);
        AssertFloat(lavaBig.VelocityPx.X).IsEqual(3.5f);
        AssertFloat(lavaBig.VelocityPx.Y).IsEqualApprox(9.7f, 0.001f);
        AssertFloat(lavaBig.Ai0).IsEqual(-200f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TypeChargeBonusesApplyBeforeJumpBandCheck()
    {
        var cases = new (Enemy.Ai001SlimeKind Kind, float ExpectedInc)[]
        {
            (Enemy.Ai001SlimeKind.Basic, 2f),
            (Enemy.Ai001SlimeKind.Lava, 4f),
            (Enemy.Ai001SlimeKind.Dungeon, 5f),
            (Enemy.Ai001SlimeKind.Corrupt, 6f),
            (Enemy.Ai001SlimeKind.Illuminant, 4f),
            (Enemy.Ai001SlimeKind.Crimslime, 3f),
            (Enemy.Ai001SlimeKind.Rainbow, 4f),
            (Enemy.Ai001SlimeKind.Golden, 5f),
            (Enemy.Ai001SlimeKind.Toxic, 2f),
        };
        foreach (var (kind, expectedInc) in cases)
        {
            var state = State(-500f, 2f, Vector3.Right);
            state = Enemy.StepAi001SlimeState(state, kind, Ctx(chase: true));
            AssertFloat(state.Ai0).IsEqual(-500f + expectedInc);
            AssertBool(state.JumpedThisTick).IsFalse();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WetBounceBuoyancyCapAndCooldownRetarget()
    {
        var bounce = State(-50f, 2f, Vector3.Right);
        bounce = Enemy.StepAi001SlimeState(bounce, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: true, wet: true, chase: false, targetValid: true));
        AssertFloat(bounce.VelocityPx.Y).IsEqualApprox(2.2f, 0.001f);
        AssertFloat(bounce.VelocityPx.X).IsEqualApprox(0.2f, 0.001f);
        AssertFloat(bounce.Ai2).IsEqual(1f);

        var refresh = State(-50f, 2f, Vector3.Left);
        refresh = Enemy.StepAi001SlimeState(refresh, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, wet: true, chase: true, targetHeading: Vector3.Right,
                pos: new Vector3(100f, 20f, 0f)));
        AssertBool(refresh.NeedsTarget).IsTrue();
        AssertFloat(refresh.Heading.X).IsEqual(1f);

        var regularFall = State(-50f, 3f, velocity: new Vector3(0f, -5f, 0f));
        regularFall = Enemy.StepAi001SlimeState(regularFall, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, wet: true, chase: false, targetValid: false));
        AssertFloat(regularFall.VelocityPx.Y).IsEqualApprox(-4.3f, 0.001f);
        AssertBool(regularFall.HasAnchor).IsTrue();
        AssertVector(regularFall.AnchorPx).IsEqual(new Vector3(100f, 20f, 0f));

        var lavaAbove = State(-50f, 3f, velocity: new Vector3(0f, -5f, 0f));
        lavaAbove = Enemy.StepAi001SlimeState(lavaAbove, Enemy.Ai001SlimeKind.Lava,
            Ctx(onFloor: false, wet: true, chase: false, targetValid: false, targetAbove: true));
        AssertFloat(lavaAbove.VelocityPx.Y).IsEqualApprox(-3.5f, 0.001f);

        var lavaBelow = State(-50f, 3f, velocity: new Vector3(0f, -5f, 0f));
        lavaBelow = Enemy.StepAi001SlimeState(lavaBelow, Enemy.Ai001SlimeKind.Lava,
            Ctx(onFloor: false, wet: true, chase: false, targetValid: false, targetAbove: false));
        AssertFloat(lavaBelow.VelocityPx.Y).IsEqualApprox(-4.3f, 0.001f);

        var regularRise = State(-50f, 3f, velocity: new Vector3(0f, 9f, 0f));
        regularRise = Enemy.StepAi001SlimeState(regularRise, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, wet: true, chase: false, targetValid: false));
        AssertFloat(regularRise.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);

        var lavaRise = State(-50f, 3f, velocity: new Vector3(0f, 12f, 0f));
        lavaRise = Enemy.StepAi001SlimeState(lavaRise, Enemy.Ai001SlimeKind.Lava,
            Ctx(onFloor: false, wet: true, chase: false, targetValid: false, targetAbove: true));
        AssertFloat(lavaRise.VelocityPx.Y).IsEqualApprox(9.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WetCeilingAnchorFlipAndLandingAnchorFlip()
    {
        var pos = new Vector3(100f, 20f, 0f);
        var ceiling = State(-1000f, 2f, Vector3.Right, new Vector3(0f, 1f, 0f));
        ceiling.HasAnchor = true;
        ceiling.AnchorPx = pos;
        ceiling = Enemy.StepAi001SlimeState(ceiling, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, wet: true, chase: false, targetValid: true, pos: pos));
        AssertBool(ceiling.FlippedThisTick).IsTrue();
        AssertInt(ceiling.FacingSign).IsEqual(-1);
        AssertFloat(ceiling.Heading.X).IsEqual(-1f);
        AssertFloat(ceiling.Ai2).IsEqual(200f);
        AssertBool(ceiling.HasAnchor).IsFalse();
        AssertFloat(ceiling.VelocityPx.X).IsEqualApprox(-0.2f, 0.001f);
        AssertFloat(ceiling.VelocityPx.Y).IsEqualApprox(1.2f, 0.001f);

        var landing = State(-500f, 2f, Vector3.Right);
        landing.HasAnchor = true;
        landing.AnchorPx = pos;
        landing = Enemy.StepAi001SlimeState(landing, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: true, chase: false, targetValid: false, pos: pos));
        AssertBool(landing.FlippedThisTick).IsTrue();
        AssertInt(landing.FacingSign).IsEqual(-1);
        AssertFloat(landing.Heading.X).IsEqual(-1f);
        AssertFloat(landing.Ai2).IsEqual(200f);
        AssertBool(landing.HasAnchor).IsFalse();
        AssertFloat(landing.Ai0).IsEqual(-499f);
        AssertBool(landing.JumpedThisTick).IsFalse();

        var moved = State(-500f, 2f, Vector3.Right);
        moved.HasAnchor = true;
        moved.AnchorPx = new Vector3(150f, 20f, 0f);
        moved = Enemy.StepAi001SlimeState(moved, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: true, chase: false, targetValid: false, pos: pos));
        AssertBool(moved.FlippedThisTick).IsFalse();
        AssertFloat(moved.Heading.X).IsEqual(1f);
        AssertBool(moved.HasAnchor).IsFalse();
    }

    private static Enemy.Ai001BodyItemContext BodyCtx(
        bool above = true, bool rock = false, bool slimeRain = false, bool remix = false,
        bool lowTiles = false, bool noFossils = false, bool goodWorld = false,
        bool noTraps = false, bool birthday = false, bool hardmode = false,
        bool noHellstone = false, bool downedBoss3 = false, bool noLife = false,
        int moonPhase = 0) => new()
        {
            IsAboveSurface = above,
            IsInRockLayer = rock,
            SlimeRain = slimeRain,
            RemixWorld = remix,
            SkyblockLowTiles = lowTiles,
            SkyblockNoFossils = noFossils,
            GoodWorld = goodWorld,
            NoTrapsWorld = noTraps,
            BirthdayParty = birthday,
            Hardmode = hardmode,
            SkyblockNoHellstone = noHellstone,
            DownedBoss3 = downedBoss3,
            SkyblockNoLifeCrystals = noLife,
            MoonPhase = moonPhase,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void SpikedIceAndSlimeSpikedLosAttacksAndCooldownMatchVanilla()
    {
        var aimed = State(-500f, 2f, Vector3.Right, new Vector3(2f, 0f, 0f));
        aimed = Enemy.StepAi001SlimeState(aimed, Enemy.Ai001SlimeKind.SpikedIce,
            Ctx(distancePx: 199f, lineOfSight: true, chase: true));
        AssertBool(aimed.FireAimed).IsTrue();
        AssertBool(aimed.FireSpread).IsFalse();
        AssertInt(aimed.FireProjectileType).IsEqual(174);
        AssertFloat(aimed.LocalAi0).IsEqual(50f);
        AssertFloat(aimed.Ai0).IsEqual(-38f);
        AssertFloat(aimed.VelocityPx.X).IsEqualApprox(1.44f, 0.001f);

        var outOfRange = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedIce,
            Ctx(distancePx: 200f, lineOfSight: true, chase: true));
        AssertBool(outOfRange.FireAimed).IsFalse();
        AssertFloat(outOfRange.LocalAi0).IsEqual(0f);

        var noLos = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedIce,
            Ctx(distancePx: 100f, lineOfSight: false, chase: true));
        AssertBool(noLos.FireAimed).IsFalse();
        var wet = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedIce,
            Ctx(onFloor: true, wet: true, distancePx: 100f, lineOfSight: true, chase: true));
        AssertBool(wet.FireAimed).IsFalse();
        var air = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedIce,
            Ctx(onFloor: false, distancePx: 100f, lineOfSight: true, chase: true));
        AssertBool(air.FireAimed).IsFalse();

        var expert = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedIce,
            Ctx(expert: true, distancePx: 119f, lineOfSight: true, chase: true));
        AssertBool(expert.FireSpread).IsTrue();
        AssertBool(expert.FireAimed).IsFalse();
        AssertInt(expert.FireProjectileType).IsEqual(174);
        AssertFloat(expert.LocalAi0).IsEqual(30f);

        var slimeSpiked = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SlimeSpiked,
            Ctx(distancePx: 80f, lineOfSight: true, chase: true));
        AssertBool(slimeSpiked.FireAimed).IsTrue();
        AssertInt(slimeSpiked.FireProjectileType).IsEqual(605);
        var slimeSpikedExpert = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SlimeSpiked,
            Ctx(expert: true, distancePx: 80f, lineOfSight: true, chase: true));
        AssertBool(slimeSpikedExpert.FireSpread).IsTrue();
        AssertInt(slimeSpikedExpert.FireProjectileType).IsEqual(605);

        // 30 tick cooldown: 29 non-firing ticks, fire again on tick 30.
        var cooldown = aimed;
        cooldown.LocalAi0 = 30f;
        var ctx = Ctx(expert: true, distancePx: 80f, lineOfSight: true, chase: true);
        for (int i = 0; i < 29; i++)
        {
            cooldown = Enemy.StepAi001SlimeState(cooldown, Enemy.Ai001SlimeKind.SpikedIce, ctx);
            AssertBool(cooldown.FireSpread).IsFalse();
        }
        AssertFloat(cooldown.LocalAi0).IsEqual(1f);
        cooldown = Enemy.StepAi001SlimeState(cooldown, Enemy.Ai001SlimeKind.SpikedIce, ctx);
        AssertBool(cooldown.FireSpread).IsTrue();
        AssertFloat(cooldown.LocalAi0).IsEqual(30f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SpikedJungleExpertSpreadOverridesCloseAimedAndUses80Or65Cooldown()
    {
        var expert = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedJungle,
            Ctx(expert: true, distancePx: 199f, expandedLineOfSight: true, chase: true));
        AssertBool(expert.FireSpread).IsTrue();
        AssertBool(expert.FireAimed).IsFalse();
        AssertInt(expert.FireProjectileType).IsEqual(176);
        AssertFloat(expert.LocalAi0).IsEqual(80f);
        AssertFloat(expert.Ai0).IsEqual(-78f);

        var aimed = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedJungle,
            Ctx(expert: false, distancePx: 399f, expandedLineOfSight: true, chase: true));
        AssertBool(aimed.FireAimed).IsTrue();
        AssertBool(aimed.FireSpread).IsFalse();
        AssertInt(aimed.FireProjectileType).IsEqual(176);
        AssertFloat(aimed.LocalAi0).IsEqual(65f);
        AssertFloat(aimed.Ai0).IsEqual(-78f);

        var outOfRange = Enemy.StepAi001SlimeState(State(-500f, 2f),
            Enemy.Ai001SlimeKind.SpikedJungle,
            Ctx(expert: false, distancePx: 400f, expandedLineOfSight: true, chase: true));
        AssertBool(outOfRange.FireAimed).IsFalse();
        AssertFloat(outOfRange.LocalAi0).IsEqual(0f);

        // Expert within 200 that fires spread keeps LocalAi0=80, so the second
        // independent aimed block resets Ai0 to -80 but cannot fire.
        var expertBlocked = State(-500f, 2f);
        expertBlocked = Enemy.StepAi001SlimeState(expertBlocked,
            Enemy.Ai001SlimeKind.SpikedJungle,
            Ctx(expert: true, distancePx: 150f, expandedLineOfSight: true, chase: true));
        expertBlocked.Ai2 = 2f;
        var nextTick = Enemy.StepAi001SlimeState(expertBlocked,
            Enemy.Ai001SlimeKind.SpikedJungle,
            Ctx(expert: true, distancePx: 150f, expandedLineOfSight: true, chase: true));
        AssertBool(nextTick.FireSpread).IsFalse();
        AssertBool(nextTick.FireAimed).IsFalse();
        AssertFloat(nextTick.LocalAi0).IsEqual(79f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BodyItemTableMatchesVanillaSelections()
    {
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(0, 1).Next)).IsEqual(292);
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(1, 2).Next)).IsEqual(166);
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(2, 0, 2).Next)).IsEqual(13);
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(2, 1, 0).Next)).IsEqual(699);
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(2, 0, 0, 0, 5).Next,
            skyblockLowTiles: true, isInRockLayer: true, hardmode: true)).IsEqual(1106);
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(3, 2).Next)).IsEqual(73);
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(0, 10).Next,
            isBallooned: true)).IsEqual(4344);

        // Sequential path for RecallPotion (group 0, next(7) >= 4).
        AssertInt(Enemy.GenerateAi001BodyItem(new RollQueue(0, 6).Next)).IsEqual(2350);
        AssertString(Enemy.ResolveAi001ItemId(292)).IsEqual("IronskinPotion");
        AssertString(Enemy.ResolveAi001ItemId(73)).IsEqual("GoldCoin");
        AssertString(Enemy.ResolveAi001ItemId(1106)).IsEqual("TitaniumOre");
        AssertString(Enemy.ResolveAi001ItemId(2350)).IsEqual("RecallPotion");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BodyItemRollBranchesCoverBlueIceSandAndLava()
    {
        AssertInt(Enemy.RollAi001BodyItem("GreenSlime", new RollQueue().Next, BodyCtx()))
            .IsEqual(-1);
        AssertInt(Enemy.Ai001BodyItemAttempts(false)).IsEqual(1);
        AssertInt(Enemy.Ai001BodyItemAttempts(true)).IsEqual(3);

        // Blue above surface: 1/20 body table, 1/40 Cloud, 1/40 underground item, 1/500 trap.
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(0, 0, 6).Next,
            BodyCtx(above: true))).IsEqual(2350);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 0).Next,
            BodyCtx(above: true))).IsEqual(751);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 0, 2).Next,
            BodyCtx(above: false, rock: false))).IsEqual(9);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 0, 0).Next,
            BodyCtx(above: false, rock: true))).IsEqual(3609);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 0, 1, 2).Next,
            BodyCtx(above: false, rock: true))).IsEqual(3086);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 1, 0, 1, 1, 2).Next,
            BodyCtx(above: false, rock: true, lowTiles: true, hardmode: true))).IsEqual(3086);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 1, 0, 1, 0, 5).Next,
            BodyCtx(above: false, rock: true, lowTiles: true, hardmode: true))).IsEqual(1106);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 1, 0).Next,
            BodyCtx(above: false, rock: false))).IsEqual(539);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(0).Next,
            BodyCtx(above: false, rock: true, lowTiles: true))).IsEqual(29);

        // Slime Rain retries up to 3 attempts; Remix i==0 branch yields Fallen Star 75.
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 1, 0, 0, 6).Next,
            BodyCtx(above: true, slimeRain: true))).IsEqual(2350);
        AssertInt(Enemy.RollAi001BodyItem("BlueSlime", new RollQueue(1, 1, 0).Next,
            BodyCtx(above: true, remix: true))).IsEqual(75);

        // Ice / Spiked Ice below surface, Sand noFossils, Lava Remix / noHellstone.
        AssertInt(Enemy.RollAi001BodyItem("IceSlime", new RollQueue(0, 0).Next,
            BodyCtx(above: false))).IsEqual(1103);
        AssertInt(Enemy.RollAi001BodyItem("SpikedIceSlime", new RollQueue(0, 1).Next,
            BodyCtx(above: false))).IsEqual(593);
        AssertInt(Enemy.RollAi001BodyItem("SandSlime", new RollQueue(0).Next,
            BodyCtx(noFossils: true))).IsEqual(3347);
        AssertInt(Enemy.RollAi001BodyItem("LavaSlime", new RollQueue(0, 0, 1).Next,
            BodyCtx(remix: true))).IsEqual(292);
        AssertInt(Enemy.RollAi001BodyItem("LavaSlime", new RollQueue(0).Next,
            BodyCtx(noHellstone: true, downedBoss3: true))).IsEqual(174);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BlueColorBlendAndPaintTableMatchVanilla()
    {
        var cloud = Enemy.BlendAi001Color(Enemy.Ai001BlueBaseColor, new Enemy.Ai001Rgba(185f, 235f, 255f, 100f));
        AssertFloat(cloud.R).IsEqualApprox(9.25f, 0.001f);
        AssertFloat(cloud.G).IsEqualApprox(87.75f, 0.001f);
        AssertFloat(cloud.B).IsEqualApprox(255f, 0.001f);
        AssertFloat(cloud.A).IsEqualApprox(100f, 0.001f);

        var red = Enemy.Ai001PaintColorRgba(1);
        AssertFloat(red.R).IsEqual(255f);
        AssertFloat(red.G).IsEqual(0f);
        AssertFloat(red.A).IsEqual(100f);
        var blended = Enemy.BlendAi001Color(Enemy.Ai001BlueBaseColor, red);
        AssertFloat(blended.R).IsEqualApprox(12.75f, 0.001f);
        AssertFloat(blended.G).IsEqualApprox(76f, 0.001f);
        AssertFloat(blended.B).IsEqualApprox(242.25f, 0.001f);

        AssertFloat(Enemy.Ai001ItemColor(751)!.Value.R).IsEqual(185f);
        AssertFloat(Enemy.Ai001ItemColor(3609)!.Value.G).IsEqual(172f);
        AssertFloat(Enemy.Ai001ItemColor(29)!.Value.A).IsEqual(125f);
        AssertObject(Enemy.Ai001ItemColor(291)).IsNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BodyItemEffectsDriveDirtCloudStoneConveyorAndFossilMovement()
    {
        var dirt = State(-100f, 2f);
        dirt.Ai1 = 2f;
        dirt = Enemy.StepAi001SlimeState(dirt, Enemy.Ai001SlimeKind.Basic,
            Ctx(chase: false, targetValid: false));
        AssertFloat(dirt.Ai0).IsEqual(-90f);

        var conveyor = State(-500f, 2f, Vector3.Right, new Vector3(3f, 0f, 0f));
        conveyor.Ai1 = 3609f;
        conveyor = Enemy.StepAi001SlimeState(conveyor, Enemy.Ai001SlimeKind.Basic,
            Ctx(chase: false, targetValid: false));
        AssertFloat(conveyor.VelocityPx.X).IsEqualApprox(2.5f, 0.001f);
        AssertFloat(conveyor.Ai0).IsEqual(-499f);

        var fossil = State(-500f, 2f);
        fossil.Ai1 = 3347f;
        fossil = Enemy.StepAi001SlimeState(fossil, Enemy.Ai001SlimeKind.Basic,
            Ctx(chase: false, targetValid: false));
        AssertFloat(fossil.Ai0).IsEqual(-498f);

        // Cloud Slime: first airborne tick from vy=0 gets base gravity -0.3;
        // next tick gets (vy - 0.3 + 0.18) = -0.42 net.
        var cloud = State(-50f, 2f);
        cloud.Ai1 = 751f;
        cloud = Enemy.StepAi001SlimeState(cloud, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, chase: false, targetValid: false));
        AssertFloat(cloud.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);
        cloud = Enemy.StepAi001SlimeState(cloud, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, chase: false, targetValid: false));
        AssertFloat(cloud.VelocityPx.Y).IsEqualApprox(-0.42f, 0.001f);

        var stone = State(-50f, 2f, velocity: new Vector3(0f, -0.3f, 0f));
        stone.Ai1 = 3f;
        stone = Enemy.StepAi001SlimeState(stone, Enemy.Ai001SlimeKind.Basic,
            Ctx(onFloor: false, chase: false, targetValid: false));
        AssertFloat(stone.VelocityPx.Y).IsEqualApprox(-1.2f, 0.001f);
    }
}
