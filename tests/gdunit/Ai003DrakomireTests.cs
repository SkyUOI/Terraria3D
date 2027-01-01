using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-SOLAR-DRAKOMIRE: pure tests for Drakomire 415
/// (NPC.cs SetDefaults 12913-12925, pre-AI 48091-48147, flag8 48338,
/// movement 49145-49188, hide 49313-49320, NotDiscouraged 50832, busy
/// 50854), Drakomire Rider 416 (SetDefaults 12926-12934, AI_075
/// 29963-30456, Transform life rule 67635-67670) and Solar Flare 516
/// (SetDefaults 12982-12995, aiStyle 9 18227-18350, frame 59393-59405).
/// </summary>
[TestSuite]
public partial class Ai003DrakomireTests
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

    private static Enemy.Ai003FighterContext FighterCtx(
        bool targetValid = false, bool onFloor = true, bool moved = true,
        bool justHit = false, bool dayAboveSurface = false,
        bool discouraged = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAboveSurface,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            TargetAtOrAboveBottom = true,
            HorizontalDistanceToTargetPx = 300f,
            TargetCenterDistancePx = 300f,
            ExpertMode = false,
            LifeFraction = 1f,
        };
    }

    private static LunarEnemy.LunarAi003DrakomirePreResult PreD(
        Enemy.Ai003FighterState state,
        bool targetAvailable = true, Vector3? toTarget = null,
        bool los = true, int flares = 0, bool justHit = false,
        bool onFloor = true, int roll = 0,
        bool overrideFacing = false, int facing = 1)
    {
        var ctx = new LunarEnemy.LunarAi003DrakomirePreContext
        {
            TargetAvailable = targetAvailable,
            ToTargetCenterPx = toTarget ?? new Vector3(100f, 0f, 0f),
            TargetCenterLineOfSight = los,
            ActiveSolarFlareCount = flares,
            JustHit = justHit,
            OnFloor = onFloor,
            CooldownRoll10 = roll,
            OverrideFacingSign = overrideFacing,
            FacingSign = facing,
        };
        return LunarEnemy.StepLunarAi003DrakomirePreAi(state, in ctx);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfilesKnockbackAndFighterMovement()
    {
        foreach (string id in new[]
                 {
                     "SolarDrakomire", "Drakomire", "LunarEnemy_415",
                 })
        {
            var p = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(p.Valid).OverrideFailureMessage(id).IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).IsEqual(4f);
            AssertFloat(p.AccelPx).IsEqual(0.1f);
            AssertFloat(p.Drag).IsEqual(0.95f);
            AssertBool(p.DoorPushAllowed).IsFalse();
            AssertBool(p.DayDiscouragedImmune).IsTrue();
            AssertBool(p.HasMartianBusyAction).IsTrue();
            AssertBool(p.HasSolarDrakomire).IsTrue();
            AssertBool(p.HasSolarDrakanian).IsFalse();
            AssertBool(p.SkipStuckCounter).IsFalse();
            AssertBool(p.NoJump).IsFalse();
        }
        AssertBool(Enemy.ResolveAi003FighterProfile("SolarDrakomireRider")
            .Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("SolarFlare")
            .Valid).IsFalse();

        AssertInt(LunarEnemy.LunarAi003DrakomireNpcId).IsEqual(415);
        AssertInt(LunarEnemy.LunarAi075RiderNpcId).IsEqual(416);
        AssertInt(LunarEnemy.LunarAi009SolarFlareNpcId).IsEqual(516);
        AssertFloat(LunarEnemy.LunarAi003DrakomireBaseKnockbackResist)
            .IsEqual(0.2f);
        AssertFloat(LunarEnemy.ResolveLunarAi003DrakomireKnockbackResist(
            "Classic")).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi003DrakomireKnockbackResist(
            "Expert")).IsEqualApprox(0.18f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi003DrakomireKnockbackResist(
            "Master")).IsEqualApprox(0.16f, 0.0001f);
        AssertFloat(LunarEnemy.ResolveLunarAi003DrakomireKnockbackResist(
            "Legendary")).IsEqualApprox(0.16f, 0.0001f);

        var profile = Enemy.ResolveAi003FighterProfile("SolarDrakomire");
        var accel = Enemy.StepAi003FighterState(State(), profile,
            FighterCtx());
        AssertFloat(accel.VelocityPx.X).IsEqualApprox(0.1f, 0.0001f);
        var capped = State(velocity: new Vector3(3.95f, 0f, 0f));
        capped = Enemy.StepAi003FighterState(capped, profile, FighterCtx());
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(4f, 0.0001f);
        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(5f, 0f, 0f)), profile, FighterCtx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4.75f, 0.0001f);
        // ai[2] is not a door timer for flag8=false 415.
        var ai2Preserved = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f), ai2: 50f), profile,
            FighterCtx());
        AssertFloat(ai2Preserved.Ai2).IsEqual(50f);
        // Activity busy gate while ai2 > 0: no EncourageDespawn/idle flip.
        var busy = Enemy.StepAi003FighterState(
            State(velocity: Vector3.Zero, ai2: 3f, ai3: 60f), profile,
            FighterCtx(moved: false, dayAboveSurface: true,
                discouraged: true));
        AssertBool(busy.DespawnEncouraged).IsFalse();
        AssertFloat(busy.Ai0).IsEqual(0f);
        // Gravity .3 / maxFall 10.
        var fall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -0.1f, 0f)), profile,
            FighterCtx(onFloor: false));
        AssertFloat(fall.VelocityPx.Y).IsEqualApprox(-0.4f, 0.0001f);
        var maxFall = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -9.9f, 0f)), profile,
            FighterCtx(onFloor: false));
        AssertFloat(maxFall.VelocityPx.Y).IsEqualApprox(-10f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PreAiTimerChargeAndCap()
    {
        // justHit sets 120 then the same tick decrements to 119.
        var hit = PreD(State(ai2: 5f), justHit: true);
        AssertFloat(hit.State.Ai2).IsEqual(119f);
        AssertBool(hit.ShortCircuit).IsFalse();
        AssertBool(hit.ChargeTriggered).IsFalse();

        // Positive timer decays; at 0 with > 6 active flaring 416s
        // (actually 516 Solar Flares) sets 90.
        var decay = PreD(State(ai2: 10f), flares: 7);
        AssertFloat(decay.State.Ai2).IsEqual(9f);
        var cap = PreD(State(ai2: 1f), flares: 7);
        AssertFloat(cap.State.Ai2).IsEqual(90f);
        AssertBool(cap.FlareCapReached).IsTrue();
        AssertBool(cap.ChargeTriggered).IsFalse();
        AssertBool(cap.ShortCircuit).IsFalse();

        // Exactly 6 flares is still allowed to charge.
        var six = PreD(State(ai2: 0f), flares: 6);
        AssertFloat(six.State.Ai2).IsEqual(-1f);
        AssertBool(six.ChargeTriggered).IsTrue();
        AssertBool(six.ShortCircuit).IsFalse();

        // Trigger requires same side as direction and center LOS.
        var trigger = PreD(State(ai2: 0f), flares: 0,
            toTarget: new Vector3(100f, 0f, 0f));
        AssertFloat(trigger.State.Ai2).IsEqual(-1f);
        AssertBool(trigger.ChargeTriggered).IsTrue();
        var wrongSide = PreD(State(ai2: 0f), flares: 0,
            toTarget: new Vector3(-100f, 0f, 0f));
        AssertFloat(wrongSide.State.Ai2).IsEqual(0f);
        AssertBool(wrongSide.ChargeTriggered).IsFalse();
        var facingLeft = State(heading: Vector3.Left, ai2: 0f);
        var leftTrigger = PreD(facingLeft, flares: 0,
            toTarget: new Vector3(-100f, 0f, 0f));
        AssertFloat(leftTrigger.State.Ai2).IsEqual(-1f);
        AssertBool(leftTrigger.ChargeTriggered).IsTrue();
        var noLos = PreD(State(ai2: 0f), flares: 0, los: false);
        AssertFloat(noLos.State.Ai2).IsEqual(0f);
        AssertBool(noLos.ChargeTriggered).IsFalse();
        var noTarget = PreD(State(ai2: 0f), targetAvailable: false);
        AssertFloat(noTarget.State.Ai2).IsEqual(0f);

        // Positive timer is decremented before the zero check; a value of 0
        // stays in the check every tick.
        var zeroMiss = PreD(State(ai2: 0f), los: false);
        AssertFloat(zeroMiss.State.Ai2).IsEqual(0f);
        AssertBool(zeroMiss.ShortCircuit).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PreAiNegativeChargeSpawnsAndCooldown()
    {
        // First negative tick: -1 -> -2, vel *0.8, early return with gravity.
        var start = PreD(State(ai2: -1f,
            velocity: new Vector3(10f, 0f, 3f)), onFloor: true);
        AssertFloat(start.State.Ai2).IsEqual(-2f);
        AssertFloat(start.State.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertFloat(start.State.VelocityPx.Z).IsEqualApprox(2.4f, 0.0001f);
        AssertFloat(start.State.VelocityPx.Y).IsEqual(0f);
        AssertBool(start.ShortCircuit).IsTrue();
        AssertBool(start.SpawnFlareTriggered).IsFalse();
        var airborne = PreD(State(ai2: -1f,
            velocity: new Vector3(0f, 0f, 0f)), onFloor: false);
        AssertFloat(airborne.State.VelocityPx.Y)
            .IsEqualApprox(-0.3f, 0.0001f);
        var maxFall = PreD(State(ai2: -1f,
            velocity: new Vector3(0f, -9.9f, 0f)), onFloor: false);
        AssertFloat(maxFall.State.VelocityPx.Y)
            .IsEqualApprox(-10f, 0.0001f);

        // Spawn ticks are tested after decrement: -17 -> -18, -25 -> -26,
        // -33 -> -34. Spawn offset is center + (spriteDirection*45, +8 down).
        int[] starts = [-17, -25, -33];
        foreach (int ai2 in starts)
        {
            var spawn = PreD(State(ai2: ai2,
                velocity: new Vector3(1f, 0f, 0f)), onFloor: true);
            AssertFloat(spawn.State.Ai2).IsEqual(ai2 - 1f);
            AssertBool(spawn.SpawnFlareTriggered).IsTrue();
            AssertBool(spawn.ShortCircuit).IsTrue();
            AssertFloat(spawn.SpawnFlareOffsetPx.X)
                .IsEqualApprox(45f, 0.0001f);
            // Terraria screen-down +8 maps to Godot -Y 8.
            AssertFloat(spawn.SpawnFlareOffsetPx.Y)
                .IsEqualApprox(-8f, 0.0001f);
            AssertFloat(spawn.DustOffsetPx.X)
                .IsEqualApprox(40f, 0.0001f);
        }
        // Facing left spawns to the left and snaps tiny velocity to 0.
        var spawnLeft = PreD(State(heading: Vector3.Left, ai2: -17f,
            velocity: new Vector3(0.3f, 0f, 0f)), onFloor: true);
        AssertBool(spawnLeft.SpawnFlareTriggered).IsTrue();
        AssertFloat(spawnLeft.SpawnFlareOffsetPx.X)
            .IsEqualApprox(-45f, 0.0001f);
        AssertFloat(spawnLeft.State.VelocityPx.X).IsEqual(0f);

        // -41 -> -42 rolls 180 + 30 * Next(10) and does not spawn.
        foreach (int roll in new[] { 0, 4, 9 })
        {
            var cooldown = PreD(State(ai2: -41f,
                velocity: new Vector3(1f, 0f, 0f)), onFloor: true,
                roll: roll);
            AssertBool(cooldown.CooldownReset).IsTrue();
            AssertFloat(cooldown.State.Ai2)
                .IsEqual(180f + 30f * roll);
            AssertBool(cooldown.SpawnFlareTriggered).IsFalse();
            AssertBool(cooldown.ShortCircuit).IsTrue();
        }
        // At exactly -42 the pre-AI branch no longer runs.
        var exhausted = PreD(State(ai2: -42f), onFloor: true);
        AssertFloat(exhausted.State.Ai2).IsEqual(-42f);
        AssertBool(exhausted.ShortCircuit).IsFalse();
        AssertBool(exhausted.SpawnFlareTriggered).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RiderAndDrakomireHideRule()
    {
        var npcs = new List<(int NpcType, float Ai0)>
        {
            (416, 3f),
            (415, 3f),
            (416, 9f),
        };
        AssertBool(LunarEnemy.ShouldLunarAi003DrakomireHide(3, npcs))
            .IsTrue();
        AssertBool(LunarEnemy.ShouldLunarAi003DrakomireHide(9, npcs))
            .IsTrue();
        AssertBool(LunarEnemy.ShouldLunarAi003DrakomireHide(4, npcs))
            .IsFalse();
        AssertBool(LunarEnemy.ShouldLunarAi003DrakomireHide(3,
            new List<(int, float)>())).IsFalse();
        AssertBool(LunarEnemy.ShouldLunarAi003DrakomireHide(3,
            new List<(int, float)> { (390, 3f) })).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RiderAi075SpawnMountAndTransform()
    {
        AssertFloat(LunarEnemy.LunarAi075BaseKnockbackResist)
            .IsEqual(0.2f);
        AssertInt(LunarEnemy.LunarAi075MountNpcId).IsEqual(415);
        AssertInt(LunarEnemy.LunarAi075TransformTargetNpcId).IsEqual(518);

        var fresh = new LunarEnemy.LunarAi075State();
        var ctxSpawn = new LunarEnemy.LunarAi075Context
        {
            IsClient = false,
            MountExists = true,
            MountType = 415,
            MountRuntimeId = 7,
            SpawnedMountRuntimeId = 7,
            SpawnedMountType = 415,
            MountFacingSign = -1,
        };
        var mounted = LunarEnemy.StepLunarAi075State(fresh, in ctxSpawn);
        AssertFloat(mounted.LocalAi0).IsEqual(1f);
        AssertBool(mounted.SpawnMountRequested).IsTrue();
        AssertFloat(mounted.Ai0).IsEqual(7f);
        AssertBool(mounted.MountedThisTick).IsTrue();
        AssertBool(mounted.TransformRequested).IsFalse();
        AssertInt(mounted.SpriteDirection).IsEqual(-1);

        // Client never requests a mount; no valid mount transforms.
        var client = new LunarEnemy.LunarAi075Context
        {
            IsClient = true,
        };
        var clientState = LunarEnemy.StepLunarAi075State(fresh, in client);
        AssertFloat(clientState.LocalAi0).IsEqual(0f);
        AssertBool(clientState.SpawnMountRequested).IsFalse();
        AssertBool(clientState.TransformRequested).IsTrue();

        // Existing valid mount with matching ai0: no spawn request on later ticks.
        var later = new LunarEnemy.LunarAi075State
        {
            LocalAi0 = 1f,
            Ai0 = 7f,
            MountFacingSign = 1,
            SpriteDirection = 1,
        };
        var stillMounted = LunarEnemy.StepLunarAi075State(later, in ctxSpawn);
        AssertBool(stillMounted.SpawnMountRequested).IsFalse();
        AssertBool(stillMounted.MountedThisTick).IsTrue();
        AssertBool(stillMounted.TransformRequested).IsFalse();

        // Wrong type or mismatched runtime id transforms to 518.
        var wrongTypeCtx = ctxSpawn;
        wrongTypeCtx.MountType = 518;
        var wrongType = LunarEnemy.StepLunarAi075State(later,
            in wrongTypeCtx);
        AssertBool(wrongType.MountedThisTick).IsFalse();
        AssertBool(wrongType.TransformRequested).IsTrue();
        var wrongIdCtx = ctxSpawn;
        wrongIdCtx.MountRuntimeId = 8;
        var wrongId = LunarEnemy.StepLunarAi075State(later,
            in wrongIdCtx);
        AssertBool(wrongId.MountedThisTick).IsFalse();
        AssertBool(wrongId.TransformRequested).IsTrue();

        // Mount offset: (-spriteDirection*10, screen-up 30) px mapped to 3D
        // behind the mount heading + Godot Y up.
        Vector3 right = LunarEnemy.LunarAi075MountOffsetPx(Vector3.Right);
        AssertFloat(right.X).IsEqualApprox(-10f, 0.001f);
        AssertFloat(right.Y).IsEqualApprox(30f, 0.001f);
        AssertFloat(right.Z).IsEqualApprox(0f, 0.001f);
        Vector3 left = LunarEnemy.LunarAi075MountOffsetPx(Vector3.Left);
        AssertFloat(left.X).IsEqualApprox(10f, 0.001f);
        AssertFloat(left.Y).IsEqualApprox(30f, 0.001f);
        Vector3 forwardZ = LunarEnemy.LunarAi075MountOffsetPx(
            new Vector3(0f, 0f, 1f));
        AssertFloat(forwardZ.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(forwardZ.Z).IsEqualApprox(-10f, 0.001f);
        AssertFloat(forwardZ.Y).IsEqualApprox(30f, 0.001f);

        // Transform life ratio: oldLife * 1000 / 800 integer division, min 1.
        AssertInt(LunarEnemy.ResolveLunarAi075TransformLife(800, 800, 1000))
            .IsEqual(1000);
        AssertInt(LunarEnemy.ResolveLunarAi075TransformLife(400, 800, 1000))
            .IsEqual(500);
        AssertInt(LunarEnemy.ResolveLunarAi075TransformLife(1, 800, 1000))
            .IsEqual(1);
        AssertInt(LunarEnemy.ResolveLunarAi075TransformLife(3, 800, 1000))
            .IsEqual(3);
        AssertInt(LunarEnemy.ResolveLunarAi075TransformLife(0, 800, 1000))
            .IsEqual(1);
    }

    private static Vector3 SolarFlareAfterHoming(Vector3 rawVelocity,
        Vector3 homingDirection)
    {
        Vector3 blended = (rawVelocity * LunarEnemy.LunarAi009VelocityBlendOldWeight +
            homingDirection * (rawVelocity.Length() +
                LunarEnemy.LunarAi009HomingSpeedBiasPx)) /
            LunarEnemy.LunarAi009VelocityBlendDivisor;
        if (blended.Length() < LunarEnemy.LunarAi009MinSpeedPx)
            blended *= LunarEnemy.LunarAi009MinSpeedBoost;
        return blended;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SolarFlareAi009InitialVelocityAlphaAndRotation()
    {
        AssertFloat(LunarEnemy.LunarAi009BaseKnockbackResist).IsEqual(0f);
        AssertInt(LunarEnemy.LunarAi009FrameCount).IsEqual(4);
        AssertFloat(LunarEnemy.LunarAi009AlphaStep).IsEqual(40f);
        AssertFloat(LunarEnemy.LunarAi009InitialSpeedMinPx).IsEqual(6f);
        AssertFloat(LunarEnemy.LunarAi009InitialSpeedRangePx).IsEqual(4f);
        AssertFloat(LunarEnemy.LunarAi009RotationStep).IsEqual(0.1f);

        var initial = new LunarEnemy.LunarAi009SolarFlareState
        {
            Alpha = 0f,
            Direction = 1,
        };
        var rightCtx = new LunarEnemy.LunarAi009SolarFlareContext
        {
            TargetAvailable = true,
            ToTargetCenterPx = new Vector3(100f, 0f, 0f),
            TargetCenterDistancePx = 100f,
            RotateRandA = 0f,
            RotateRandB = 0f,
            InitialSpeedRand = 0f,
            InitialFrameRand = 0,
            FrameCounterRand = 0,
        };
        var s = LunarEnemy.StepLunarAi009SolarFlareState(initial,
            in rightCtx);
        AssertFloat(s.Alpha).IsEqual(40f);
        AssertFloat(s.Ai0).IsEqual(1f);
        AssertBool(s.InitializedThisTick).IsTrue();
        // The initial velocity is immediately followed by the same-tick
        // homing blend toward the target.
        Vector3 rawRight = new(6f * 0.7071068f, 6f * 0.7071068f, 0f);
        Vector3 expectedRight = SolarFlareAfterHoming(rawRight,
            Vector3.Right);
        AssertFloat(s.VelocityPx.X).IsEqualApprox(expectedRight.X, 0.001f);
        // Screen -45 degrees rotates right vector upward: Godot +Y.
        AssertFloat(s.VelocityPx.Y).IsEqualApprox(expectedRight.Y, 0.001f);
        AssertFloat(s.VelocityPx.Z).IsEqual(0f);
        AssertFloat(s.RotationRadians).IsEqualApprox(0.1f, 0.001f);
        AssertFloat(s.FrameCounter).IsEqual(1f);
        AssertInt(s.FrameIndex).IsEqual(0);
        AssertBool(s.ExplodeTriggered).IsFalse();

        // Alpha reaches 240 and stops because the guard is alpha < 220.
        for (int i = 0; i < 6; i++)
            s = LunarEnemy.StepLunarAi009SolarFlareState(s,
                new LunarEnemy.LunarAi009SolarFlareContext
                {
                    TargetAvailable = true,
                    ToTargetCenterPx = new Vector3(100f, 0f, 0f),
                    TargetCenterDistancePx = 100f,
                });
        AssertFloat(s.Alpha).IsEqual(240f);
        for (int i = 0; i < 4; i++)
            s = LunarEnemy.StepLunarAi009SolarFlareState(s,
                new LunarEnemy.LunarAi009SolarFlareContext
                {
                    TargetAvailable = true,
                    ToTargetCenterPx = new Vector3(100f, 0f, 0f),
                    TargetCenterDistancePx = 100f,
                });
        AssertFloat(s.Alpha).IsEqual(240f);

        // Random +pi/2 rotation then -pi/4 => +45 degrees: downward screen
        // component clamps to 0.2 before multiplying by speed.
        var downCtx = rightCtx;
        downCtx.RotateRandA = 1f;
        downCtx.RotateRandB = 0f;
        var down = LunarEnemy.StepLunarAi009SolarFlareState(initial,
            in downCtx);
        Vector3 rawClamped = new(6f * 0.7071068f, -6f * 0.2f, 0f);
        Vector3 expectedClamped = SolarFlareAfterHoming(rawClamped,
            Vector3.Right);
        AssertFloat(down.VelocityPx.X)
            .IsEqualApprox(expectedClamped.X, 0.001f);
        AssertFloat(down.VelocityPx.Y)
            .IsEqualApprox(expectedClamped.Y, 0.001f);

        // Speed random range 6..10.
        var fastCtx = rightCtx;
        fastCtx.InitialSpeedRand = 1f;
        var fast = LunarEnemy.StepLunarAi009SolarFlareState(initial,
            in fastCtx);
        Vector3 rawFast = new(10f * 0.7071068f, 10f * 0.7071068f, 0f);
        Vector3 expectedFast = SolarFlareAfterHoming(rawFast,
            Vector3.Right);
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(expectedFast.X, 0.001f);
        AssertFloat(fast.VelocityPx.Y).IsEqualApprox(expectedFast.Y, 0.001f);

        // No target falls back to -screenUnitY (Godot +Y up).
        var noTargetCtx = rightCtx;
        noTargetCtx.TargetAvailable = false;
        var noTarget = LunarEnemy.StepLunarAi009SolarFlareState(initial,
            in noTargetCtx);
        Vector3 rawNoTarget = new(-6f * 0.7071068f, 6f * 0.7071068f, 0f);
        Vector3 expectedNoTarget = SolarFlareAfterHoming(rawNoTarget,
            Vector3.Right);
        AssertFloat(noTarget.VelocityPx.X)
            .IsEqualApprox(expectedNoTarget.X, 0.001f);
        AssertFloat(noTarget.VelocityPx.Y)
            .IsEqualApprox(expectedNoTarget.Y, 0.001f);

        // Rotation accumulates 0.1 * direction per tick.
        var spinning = new LunarEnemy.LunarAi009SolarFlareState
        {
            Ai0 = 1f,
            Direction = -1,
            RotationRadians = 1f,
            Alpha = 240f,
            LocalAi1 = 1f,
            VelocityPx = new Vector3(6f, 0f, 0f),
        };
        var spun = LunarEnemy.StepLunarAi009SolarFlareState(spinning,
            in rightCtx);
        AssertFloat(spun.RotationRadians).IsEqualApprox(0.9f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SolarFlareCollisionHomingFramesAndExplode()
    {
        var ctx = new LunarEnemy.LunarAi009SolarFlareContext
        {
            TargetAvailable = true,
            ToTargetCenterPx = new Vector3(100f, 0f, 0f),
            TargetCenterDistancePx = 100f,
        };
        var baseState = new LunarEnemy.LunarAi009SolarFlareState
        {
            Ai0 = 1f,
            LocalAi1 = 1f,
            Alpha = 240f,
            Direction = 1,
            VelocityPx = new Vector3(6f, 0f, 0f),
        };

        var collideX = baseState;
        collideX.CollideX = true;
        var explodedX = LunarEnemy.StepLunarAi009SolarFlareState(
            collideX, in ctx);
        AssertBool(explodedX.ExplodeTriggered).IsTrue();
        var collideY = baseState;
        collideY.CollideY = true;
        AssertBool(LunarEnemy.StepLunarAi009SolarFlareState(collideY,
            in ctx).ExplodeTriggered).IsTrue();

        // Distance threshold is strictly < 20 px.
        var nearCtx = ctx;
        nearCtx.TargetCenterDistancePx = 19.99f;
        AssertBool(LunarEnemy.StepLunarAi009SolarFlareState(baseState,
            in nearCtx).ExplodeTriggered).IsTrue();
        nearCtx.TargetCenterDistancePx = 20f;
        AssertBool(LunarEnemy.StepLunarAi009SolarFlareState(baseState,
            in nearCtx).ExplodeTriggered).IsFalse();
        var noTarget = ctx;
        noTarget.TargetAvailable = false;
        noTarget.TargetCenterDistancePx = 1f;
        AssertBool(LunarEnemy.StepLunarAi009SolarFlareState(baseState,
            in noTarget).ExplodeTriggered).IsFalse();

        // Homing: (v*14 + dir*(speed+1/12))/15, x1.05 below speed 6.
        var homingCtx = ctx;
        homingCtx.ToTargetCenterPx = new Vector3(100f, 100f, 0f);
        homingCtx.TargetCenterDistancePx = 141.42f;
        var homed = LunarEnemy.StepLunarAi009SolarFlareState(baseState,
            in homingCtx);
        Vector3 dir = new Vector3(1f, 1f, 0f).Normalized();
        float oldSpeed = 6f;
        Vector3 expected = (new Vector3(6f, 0f, 0f) * 14f +
            dir * (oldSpeed + 1f / 12f)) / 15f;
        if (expected.Length() < 6f) expected *= 1.05f;
        AssertFloat(homed.VelocityPx.X).IsEqualApprox(expected.X, 0.001f);
        AssertFloat(homed.VelocityPx.Y).IsEqualApprox(expected.Y, 0.001f);

        // Already-fast flare uses unmultiplied blend when >= 6.
        var fastState = baseState;
        fastState.VelocityPx = new Vector3(10f, 0f, 0f);
        var fastHomed = LunarEnemy.StepLunarAi009SolarFlareState(
            fastState, in ctx);
        AssertFloat(fastHomed.VelocityPx.X).IsGreater(9f);

        // Frame update: random initial frame/counter 0..2, +1 each tick,
        // advance when > 3 and wrap > 3.
        var frameState = new LunarEnemy.LunarAi009SolarFlareState
        {
            Ai0 = 1f,
            Alpha = 240f,
            Direction = 1,
            VelocityPx = new Vector3(6f, 0f, 0f),
        };
        var frameCtx = ctx;
        frameCtx.InitialFrameRand = 2;
        frameCtx.FrameCounterRand = 2;
        var f = LunarEnemy.StepLunarAi009SolarFlareState(frameState,
            in frameCtx);
        AssertFloat(f.LocalAi1).IsEqual(1f);
        AssertInt(f.FrameIndex).IsEqual(2);
        AssertFloat(f.FrameCounter).IsEqual(3f);
        AssertBool(f.FrameAdvanced).IsFalse();
        f = LunarEnemy.StepLunarAi009SolarFlareState(f, in frameCtx);
        AssertInt(f.FrameIndex).IsEqual(3);
        AssertFloat(f.FrameCounter).IsEqual(0f);
        AssertBool(f.FrameAdvanced).IsTrue();
        for (int i = 0; i < 3; i++)
            f = LunarEnemy.StepLunarAi009SolarFlareState(f, in frameCtx);
        AssertInt(f.FrameIndex).IsEqual(3);
        AssertFloat(f.FrameCounter).IsEqual(3f);
        f = LunarEnemy.StepLunarAi009SolarFlareState(f, in frameCtx);
        AssertInt(f.FrameIndex).IsEqual(0);
        AssertFloat(f.FrameCounter).IsEqual(0f);
    }
}
