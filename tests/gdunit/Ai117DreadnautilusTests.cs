using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI117-DREADNAUTILUS: pure vanilla AI_117 Blood Nautilus state machine
/// (NPC.cs 39938-40290) and Projectile 813 marker timing (Projectile.cs AI_108).
/// </summary>
[TestSuite]
public partial class Ai117DreadnautilusTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _ints;
        private readonly Queue<float> _floats;
        public List<string> Log { get; } = [];
        public Scripted(int[]? ints = null, float[]? floats = null)
        {
            _ints = new Queue<int>(ints ?? []);
            _floats = new Queue<float>(floats ?? []);
        }
        public int NextInt(int min, int maxExclusive)
        {
            Log.Add($"I({min},{maxExclusive})");
            return _ints.Count > 0 ? _ints.Dequeue() : min;
        }
        public float NextFloat()
        {
            Log.Add("F");
            return _floats.Count > 0 ? _floats.Dequeue() : 0f;
        }
    }

    private static BloodMoonFishingEnemy.Ai117Context Ctx(
        float tx = 1000f, float ty = 0f, bool alive = true, bool day = false,
        bool blood = true, bool solid = false) =>
        new()
        {
            PlayerAlive = alive,
            DayTime = day,
            BloodMoon = blood,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            SolidCollisionAtCenter = solid,
        };

    private static BloodMoonFishingEnemy.Ai117State BaseState(
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f,
        float cx = 0f, float cy = 0f, float vx = 0f, float vy = 0f,
        float rotation = 0f, int direction = 1, int spriteDirection = 1)
    {
        return new BloodMoonFishingEnemy.Ai117State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            CenterXPx = cx,
            CenterYPx = cy,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Rotation = rotation,
            Direction = direction,
            SpriteDirection = spriteDirection,
            LocalAi0 = 1f,
            Alpha = 255,
            TargetSelected = true,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai117ConstantsProfilesDamageAndMouthMatchVanilla()
    {
        AssertBool(BloodMoonFishingEnemy.Info.TryGetValue(618, out var info)).IsTrue();
        AssertInt(info.Frames).IsEqual(4);
        AssertInt(info.Life).IsEqual(7000);
        AssertInt(info.Defense).IsEqual(24);
        AssertInt(info.Damage).IsEqual(55);
        AssertInt(info.ShotDamage).IsEqual(30);
        AssertString(info.Sprite).IsEqual("NPC_618");

        AssertFloat(BloodMoonFishingEnemy.Ai117Pixel).IsEqual(0.03125f);
        AssertFloat(BloodMoonFishingEnemy.Ai117MoveAccelPx).IsEqual(0.15f);
        AssertFloat(BloodMoonFishingEnemy.Ai117DesiredSpeedPx).IsEqual(7.5f);
        AssertFloat(BloodMoonFishingEnemy.Ai117HoverTicks).IsEqual(60f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ChargeWindupTicks).IsEqual(90f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ChargeDashTicks).IsEqual(180f);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageWindupTicks).IsEqual(90f);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageWindowTicks).IsEqual(90f);
        AssertInt(BloodMoonFishingEnemy.Ai117BarrageBurstCount).IsEqual(3);
        AssertInt(BloodMoonFishingEnemy.Ai117BarrageBurstPeriod).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.Ai117BarrageBurstMin).IsEqual(5);
        AssertInt(BloodMoonFishingEnemy.Ai117BarrageBurstMaxExclusive).IsEqual(11);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageJitterPx).IsEqual(6f);
        AssertFloat(BloodMoonFishingEnemy.Ai117SummonTicks).IsEqual(180f);
        AssertFloat(BloodMoonFishingEnemy.Ai117EmergeTicks).IsEqual(50f);
        AssertFloat(BloodMoonFishingEnemy.Ai117EmergeDamp).IsEqual(0.98f);
        AssertFloat(BloodMoonFishingEnemy.Ai117RetargetDistancePx).IsEqual(2000f);
        AssertFloat(BloodMoonFishingEnemy.Ai117MouthOffsetPx).IsEqual(50f);
        AssertFloat(BloodMoonFishingEnemy.Ai117MouthAngleOffset).IsEqual(0.47123894f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ChargeSpeedPx).IsEqual(16f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ChargeAimFactor).IsEqual(1.5f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ChargeAimMinDistancePx).IsEqual(150f);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageWindupDamp).IsEqual(0.95f);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageDamp).IsEqual(0.9f);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageRecoilPx).IsEqual(8f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ShotSpeedPx).IsEqual(10f);
        AssertFloat(BloodMoonFishingEnemy.Ai117ShotJitterPx).IsEqual(6f);
        AssertInt(BloodMoonFishingEnemy.Ai117BarrageShotNormalDamage).IsEqual(30);
        AssertFloat(BloodMoonFishingEnemy.Ai117BarrageShotExpertDamage).IsEqual(25f);
        AssertInt(BloodMoonFishingEnemy.Ai117SummonMarkerProjectileId).IsEqual(813);
        AssertInt(BloodMoonFishingEnemy.Ai117SummonMaxSquids).IsEqual(3);
        AssertInt(BloodMoonFishingEnemy.Ai117MarkerSpawnTick).IsEqual(90);
        AssertInt(BloodMoonFishingEnemy.Ai117MarkerFadeStartTick).IsEqual(120);
        AssertInt(BloodMoonFishingEnemy.Ai117MarkerFadeEndTick).IsEqual(180);
        AssertFloat(BloodMoonFishingEnemy.Ai117ShotLifeSeconds).IsEqual(60f);

        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotNormalDamage("Journey")).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotNormalDamage("Classic")).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotNormalDamage("Expert")).IsEqual(25);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotNormalDamage("Master")).IsEqual(25);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotNormalDamage("Legendary")).IsEqual(25);
        AssertFloat(BloodMoonFishingEnemy.ResolveAi117HostileProjectileMultiplier("Journey"))
            .IsEqual(0.5f);
        AssertFloat(BloodMoonFishingEnemy.ResolveAi117HostileProjectileMultiplier("Classic"))
            .IsEqual(1f);
        AssertFloat(BloodMoonFishingEnemy.ResolveAi117HostileProjectileMultiplier("Expert"))
            .IsEqual(2f);
        AssertFloat(BloodMoonFishingEnemy.ResolveAi117HostileProjectileMultiplier("Master"))
            .IsEqual(3f);
        AssertFloat(BloodMoonFishingEnemy.ResolveAi117HostileProjectileMultiplier("Legendary"))
            .IsEqual(3f);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Journey")).IsEqual(15);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Classic")).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Expert")).IsEqual(50);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Master")).IsEqual(75);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Legendary")).IsEqual(75);

        BloodMoonFishingEnemy.Ai117GetMouthPositionAndRotation(100f, 200f, 0f, 1,
            out float mx, out float my, out float dx, out float dy);
        AssertFloat(dx).IsEqualApprox(0.8910065f, 0.00001f);
        AssertFloat(dy).IsEqualApprox(0.4539905f, 0.00001f);
        AssertFloat(mx).IsEqualApprox(144.5503f, 0.001f);
        AssertFloat(my).IsEqualApprox(222.6995f, 0.001f);
        BloodMoonFishingEnemy.Ai117GetMouthPositionAndRotation(100f, 200f, 0f, -1,
            out mx, out my, out dx, out dy);
        AssertFloat(dx).IsEqualApprox(-0.8910065f, 0.00001f);
        AssertFloat(dy).IsEqualApprox(0.4539905f, 0.00001f);
        AssertFloat(mx).IsEqualApprox(55.4497f, 0.001f);
        AssertFloat(my).IsEqualApprox(222.6995f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai117EmergenceFadeRiseTargetSelectionAndSolidClampMatchVanilla()
    {
        var noRng = new Scripted();
        var state = BloodMoonFishingEnemy.InitialAi117State(0f, 0f);
        var shots = new List<BloodMoonFishingEnemy.Ai117Shot>();
        var events = new BloodMoonFishingEnemy.Ai117TickEvents();
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertInt(state.Alpha).IsEqual(0);

        state = BloodMoonFishingEnemy.StepAi117State(state,
            Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(state.Ai0).IsEqual(-1f);
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertInt(state.Alpha).IsEqual(255);
        AssertBool(state.TargetSelected).IsTrue();
        AssertInt(state.Direction).IsEqual(1);
        AssertInt(state.SpriteDirection).IsEqual(-1);
        AssertFloat(state.Ai2).IsEqual(2f);
        AssertFloat(state.CenterXPx).IsEqual(0f);
        AssertFloat(state.CenterYPx).IsEqual(0f);

        for (int i = 2; i <= 5; i++)
            state = BloodMoonFishingEnemy.StepAi117State(state,
                Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(state.Ai2).IsEqual(6f);
        AssertInt(state.Alpha).IsEqual(255);
        AssertFloat(state.VelocityYPx).IsEqual(0f);

        state = BloodMoonFishingEnemy.StepAi117State(state,
            Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(state.Alpha).IsEqual(245);
        AssertFloat(state.VelocityYPx).IsEqual(-2.5f);
        AssertFloat(state.CenterYPx).IsEqual(-2.5f);
        AssertBool(events.EmergenceDustRing).IsFalse();

        for (int i = 7; i <= 21; i++)
            state = BloodMoonFishingEnemy.StepAi117State(state,
                Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(state.Alpha).IsEqual(95);
        AssertFloat(state.LocalAi1).IsEqual(0f);
        AssertFloat(state.CenterYPx).IsEqualApprox(-40f, 0.0001f);
        AssertBool(events.EmergenceDustRing).IsFalse();

        state = BloodMoonFishingEnemy.StepAi117State(state,
            Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(state.Alpha).IsEqual(85);
        AssertFloat(state.LocalAi1).IsEqual(1f);
        AssertBool(events.EmergenceDustRing).IsTrue();
        AssertFloat(state.Ai2).IsEqual(23f);

        for (int i = 23; i <= 49; i++)
            state = BloodMoonFishingEnemy.StepAi117State(state,
                Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertInt(state.Alpha).IsEqual(0);
        AssertFloat(state.CenterYPx).IsEqualApprox(-110f, 0.0001f);
        AssertFloat(state.VelocityYPx).IsEqual(-2.5f);

        // Solid collision adds +15 after -10, capped at 150.
        var solidState = BaseState(ai0: -1f, ai2: 10f, cy: 0f);
        solidState.Alpha = 200;
        solidState = BloodMoonFishingEnemy.StepAi117State(solidState,
            Ctx(solid: true), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(solidState.Alpha).IsEqual(150);
        var openState = BaseState(ai0: -1f, ai2: 10f);
        openState.Alpha = 200;
        openState = BloodMoonFishingEnemy.StepAi117State(openState,
            Ctx(solid: false), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(openState.Alpha).IsEqual(190);

        // Daytime / non-blood-moon uses default NPCAimedTarget center (0,0).
        var dayState = BaseState(ai0: -1f, ai2: 11f, cx: 100f, direction: 1,
            spriteDirection: -1);
        dayState = BloodMoonFishingEnemy.StepAi117State(dayState,
            Ctx(tx: 1000f, ty: 0f, day: true, blood: true),
            shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(dayState.Direction).IsEqual(-1);
        AssertInt(dayState.SpriteDirection).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai117HoverSimpleFlyRotationAndAttackSelectionMatchVanilla()
    {
        var noRng = new Scripted();
        var shots = new List<BloodMoonFishingEnemy.Ai117Shot>();
        var events = new BloodMoonFishingEnemy.Ai117TickEvents();

        var state = BaseState(ai0: 0f, ai1: 0f, ai2: 1f, ai3: 0f,
            direction: 1, spriteDirection: 1);
        state = BloodMoonFishingEnemy.StepAi117State(state,
            Ctx(tx: 1000f, ty: 500f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(state.Direction).IsEqual(1);
        AssertInt(state.SpriteDirection).IsEqual(1);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.15f, 0.00001f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0.15f, 0.00001f);
        AssertFloat(state.Rotation).IsEqualApprox(-0.00759133f, 0.00001f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.CenterXPx).IsEqualApprox(0.15f, 0.00001f);
        AssertFloat(state.CenterYPx).IsEqualApprox(0.15f, 0.00001f);
        AssertBool(events.Item170Cue).IsFalse();

        for (int i = 2; i <= 60; i++)
            state = BloodMoonFishingEnemy.StepAi117State(state,
                Ctx(tx: 1000f, ty: 500f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(60f);
        AssertBool(events.Item170Cue).IsFalse();
        // SimpleFlyMovement steps by 0.15 px/tick and chases the shrinking
        // destination vector (desired speed 7.5), landing at (6.9, 2.7) on tick 60.
        AssertFloat(state.VelocityXPx).IsEqualApprox(6.9f, 0.00001f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(2.7f, 0.00001f);
        AssertFloat(state.Rotation).IsEqualApprox(-0.01646445f, 0.00001f);
        AssertFloat(state.CenterXPx).IsEqualApprox(259.8f, 0.001f);
        AssertFloat(state.CenterYPx).IsEqualApprox(137.4f, 0.001f);

        state = BloodMoonFishingEnemy.StepAi117State(state,
            Ctx(tx: 1000f, ty: 500f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(state.Ai0).IsEqual(2f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.Ai3).IsEqual(1f);
        AssertBool(events.Item170Cue).IsTrue();
        AssertBool(events.EnteredAttack).IsTrue();
        AssertInt(events.NewAttackState).IsEqual(2);

        var odd = BaseState(ai0: 0f, ai1: 60f, ai2: 1f, ai3: 1f);
        odd = BloodMoonFishingEnemy.StepAi117State(odd,
            Ctx(tx: 1000f, ty: 500f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(odd.Ai0).IsEqual(1f);
        AssertBool(events.Item170Cue).IsTrue();
        AssertInt(events.NewAttackState).IsEqual(1);

        var summon = BaseState(ai0: 0f, ai1: 60f, ai2: 1f, ai3: 3f);
        summon = BloodMoonFishingEnemy.StepAi117State(summon,
            Ctx(tx: 1000f, ty: 500f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(summon.Ai0).IsEqual(3f);
        AssertBool(events.Item170Cue).IsFalse();
        AssertInt(events.NewAttackState).IsEqual(3);

        var summonSecondCycle = BaseState(ai0: 0f, ai1: 60f, ai2: 1f, ai3: 10f);
        summonSecondCycle = BloodMoonFishingEnemy.StepAi117State(summonSecondCycle,
            Ctx(tx: 1000f, ty: 500f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(summonSecondCycle.Ai0).IsEqual(3f);
        AssertBool(events.Item170Cue).IsFalse();

        // SimpleFlyMovement double step across zero when desired velocity sign flips.
        var crossing = BaseState(ai0: 0f, ai1: 0f, ai2: 0f, cx: 0f, vx: -0.2f);
        crossing = BloodMoonFishingEnemy.StepAi117State(crossing,
            Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(crossing.VelocityXPx).IsEqualApprox(0.1f, 0.00001f);

        // Facing flip mirrors rotation only while hovering (AngleTowards 0.02).
        var flip = BaseState(ai0: 0f, ai1: 0f, ai2: 0f, cx: 500f,
            rotation: 0.3f, direction: 1, spriteDirection: 1);
        flip = BloodMoonFishingEnemy.StepAi117State(flip,
            Ctx(tx: 0f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(flip.Direction).IsEqual(-1);
        AssertInt(flip.SpriteDirection).IsEqual(-1);
        AssertFloat(flip.Rotation).IsEqualApprox(-0.32f, 0.00001f);
        AssertFloat(flip.CenterXPx).IsEqualApprox(499.85f, 0.0001f);

        // Target data invalid during day: destination/direction uses (0,0).
        var day = BaseState(ai0: 0f, ai1: 0f, ai2: 0f, cx: 100f);
        day = BloodMoonFishingEnemy.StepAi117State(day,
            Ctx(tx: 1000f, ty: 0f, day: true), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(day.Direction).IsEqual(-1);
        var night = BaseState(ai0: 0f, ai1: 0f, ai2: 0f, cx: 100f);
        night = BloodMoonFishingEnemy.StepAi117State(night,
            Ctx(tx: 1000f, ty: 0f, day: false), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(night.Direction).IsEqual(1);

        // >2000px target invalidates target selection update even with default target data.
        var retarget = BaseState(ai0: -1f, ai2: 11f, cx: 0f, direction: 1,
            spriteDirection: -1);
        retarget = BloodMoonFishingEnemy.StepAi117State(retarget,
            Ctx(tx: -3000f, ty: 0f, day: true), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(retarget.Direction).IsEqual(-1);
        var noRetarget = BaseState(ai0: -1f, ai2: 11f, cx: 0f, direction: 1,
            spriteDirection: -1);
        noRetarget = BloodMoonFishingEnemy.StepAi117State(noRetarget,
            Ctx(tx: -1500f, ty: 0f, day: true), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(noRetarget.Direction).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai117ChargeWindupDashReflectionAndCompletionMatchVanilla()
    {
        var noRng = new Scripted();
        var shots = new List<BloodMoonFishingEnemy.Ai117Shot>();
        var events = new BloodMoonFishingEnemy.Ai117TickEvents();

        var windup = BaseState(ai0: 1f, ai1: 10f, vx: 10f, vy: -4f);
        windup = BloodMoonFishingEnemy.StepAi117State(windup,
            Ctx(tx: 200f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(windup.Rotation).IsEqualApprox(0.05340707f, 0.00001f);
        AssertFloat(windup.VelocityXPx).IsEqualApprox(9.5f, 0.00001f);
        AssertFloat(windup.VelocityYPx).IsEqualApprox(-3.8f, 0.00001f);
        AssertBool(windup.ReflectsProjectiles).IsTrue();
        AssertFloat(windup.Ai1).IsEqual(11f);
        AssertBool(events.Item172Cue).IsFalse();

        var cue = BaseState(ai0: 1f, ai1: 89f, rotation: 0.05340707f);
        cue = BloodMoonFishingEnemy.StepAi117State(cue,
            Ctx(tx: 200f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertBool(events.Item172Cue).IsTrue();
        AssertBool(cue.ReflectsProjectiles).IsTrue();
        AssertFloat(cue.Ai1).IsEqual(90f);

        var flip = BaseState(ai0: 1f, ai1: 10f, rotation: 0.2f,
            direction: 1, spriteDirection: 1);
        flip = BloodMoonFishingEnemy.StepAi117State(flip,
            Ctx(tx: -200f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(flip.Direction).IsEqual(-1);
        AssertInt(flip.SpriteDirection).IsEqual(-1);
        AssertFloat(flip.Rotation).IsEqualApprox(-0.186574f, 0.0001f);

        var dashLocked = BaseState(ai0: 1f, ai1: 100f, rotation: 0.2f,
            direction: 1, spriteDirection: 1);
        dashLocked = BloodMoonFishingEnemy.StepAi117State(dashLocked,
            Ctx(tx: -200f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertInt(dashLocked.Direction).IsEqual(-1);
        AssertInt(dashLocked.SpriteDirection).IsEqual(1);
        AssertBool(dashLocked.ReflectsProjectiles).IsFalse();

        var dash = BaseState(ai0: 1f, ai1: 90f);
        dash = BloodMoonFishingEnemy.StepAi117State(dash,
            Ctx(tx: 200f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(dash.Rotation).IsEqualApprox(0.13351769f, 0.00001f);
        AssertFloat(dash.VelocityXPx).IsEqualApprox(-11.662248f, 0.0001f);
        AssertFloat(dash.VelocityYPx).IsEqualApprox(-9.096990f, 0.0001f);
        AssertFloat(dash.CenterXPx).IsEqualApprox(-11.662248f, 0.0001f);
        AssertFloat(dash.CenterYPx).IsEqualApprox(-9.096990f, 0.0001f);
        AssertFloat(dash.Ai1).IsEqual(91f);
        AssertBool(dash.ReflectsProjectiles).IsFalse();

        // <=150px dash keeps velocity unchanged.
        var near = BaseState(ai0: 1f, ai1: 90f, vx: 7f, vy: 8f);
        near = BloodMoonFishingEnemy.StepAi117State(near,
            Ctx(tx: 100f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(near.VelocityXPx).IsEqual(7f);
        AssertFloat(near.VelocityYPx).IsEqual(8f);
        AssertFloat(near.CenterXPx).IsEqual(7f);
        AssertFloat(near.CenterYPx).IsEqual(8f);

        var finish = BaseState(ai0: 1f, ai1: 269f, cx: 0f);
        finish = BloodMoonFishingEnemy.StepAi117State(finish,
            Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
        AssertFloat(finish.Ai0).IsEqual(0f);
        AssertFloat(finish.Ai1).IsEqual(0f);
        AssertFloat(finish.Ai2).IsEqual(1f);
        AssertFloat(finish.Ai3).IsEqual(0f);
        AssertBool(events.EnteredAttack).IsTrue();
        AssertInt(events.NewAttackState).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai117BarrageTimingSpreadRecoilAndDamageMatchVanilla()
    {
        var rng = new Scripted(ints: [6],
            floats: [0.5f, 0.5f, 0f, 0f, 1f, 0f, 0f, 1f, 0.25f, 0.75f, 0.9f, 0.1f]);
        var shots = new List<BloodMoonFishingEnemy.Ai117Shot>();
        var events = new BloodMoonFishingEnemy.Ai117TickEvents();

        var burst = BaseState(ai0: 2f, ai1: 90f, vx: 10f, vy: 20f);
        burst = BloodMoonFishingEnemy.StepAi117State(burst,
            Ctx(tx: 200f, ty: 0f), shots, rng.NextInt, rng.NextFloat, events);
        AssertBool(events.BarrageBurst).IsTrue();
        AssertFloat(burst.Rotation).IsEqualApprox(-0.09424779f, 0.00001f);
        AssertInt(shots.Count).IsEqual(6);
        AssertInt(rng.Log.Count).IsEqual(13);
        AssertString(rng.Log[0]).IsEqual("I(5,11)");
        AssertFloat(shots[0].PositionXPx).IsEqualApprox(41.83994f, 0.001f);
        AssertFloat(shots[0].PositionYPx).IsEqualApprox(16.56561f, 0.001f);
        AssertFloat(shots[0].VelocityXPx).IsEqualApprox(9.297765f, 0.001f);
        AssertFloat(shots[0].VelocityYPx).IsEqualApprox(3.681246f, 0.001f);
        AssertFloat(shots[1].VelocityXPx).IsEqualApprox(3.297765f, 0.001f);
        AssertFloat(shots[1].VelocityYPx).IsEqualApprox(-2.318754f, 0.001f);
        AssertFloat(shots[2].VelocityXPx).IsEqualApprox(15.297765f, 0.001f);
        AssertFloat(shots[3].VelocityYPx).IsEqualApprox(9.681246f, 0.001f);
        AssertFloat(shots[4].VelocityXPx).IsEqualApprox(6.297765f, 0.001f);
        AssertFloat(shots[5].VelocityYPx).IsEqualApprox(-1.118754f, 0.001f);
        AssertFloat(burst.VelocityXPx).IsEqualApprox(1.561788f, 0.001f);
        AssertFloat(burst.VelocityYPx).IsEqualApprox(15.055003f, 0.001f);
        AssertFloat(burst.CenterXPx).IsEqualApprox(1.561788f, 0.001f);
        AssertFloat(burst.CenterYPx).IsEqualApprox(15.055003f, 0.001f);
        AssertFloat(burst.Ai1).IsEqual(91f);

        var windup = BaseState(ai0: 2f, ai1: 0f, vx: 10f, vy: 20f);
        windup = BloodMoonFishingEnemy.StepAi117State(windup,
            Ctx(tx: 200f, ty: 0f), shots, rng.NextInt, rng.NextFloat, events);
        AssertFloat(windup.VelocityXPx).IsEqualApprox(9.5f, 0.00001f);
        AssertFloat(windup.VelocityYPx).IsEqualApprox(19f, 0.00001f);
        AssertInt(shots.Count).IsEqual(0);
        AssertBool(events.BarrageBurst).IsFalse();

        var nonBurst = BaseState(ai0: 2f, ai1: 91f, vx: 10f, vy: 20f);
        nonBurst = BloodMoonFishingEnemy.StepAi117State(nonBurst,
            Ctx(tx: 200f, ty: 0f), shots, rng.NextInt, rng.NextFloat, events);
        AssertFloat(nonBurst.VelocityXPx).IsEqualApprox(9f, 0.00001f);
        AssertFloat(nonBurst.VelocityYPx).IsEqualApprox(18f, 0.00001f);
        AssertInt(shots.Count).IsEqual(0);
        AssertBool(events.BarrageBurst).IsFalse();

        // Full 180-tick state 2: bursts on ticks 91/121/151 (Ai1 90/120/150),
        // then transition to hover state 0.
        var timerRng = new Scripted(ints: [5], floats: [0.5f, 0.5f, 0.5f, 0.5f,
            0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f]);
        var full = BaseState(ai0: 2f, ai1: 0f);
        var burstTicks = new List<int>();
        int totalShots = 0;
        for (int tick = 1; tick <= 180; tick++)
        {
            full = BloodMoonFishingEnemy.StepAi117State(full,
                Ctx(tx: 200f, ty: 0f), shots, timerRng.NextInt,
                timerRng.NextFloat, events);
            if (events.BarrageBurst)
            {
                burstTicks.Add(tick);
                totalShots += shots.Count;
            }
        }
        AssertInt(burstTicks.Count).IsEqual(3);
        AssertInt(burstTicks[0]).IsEqual(91);
        AssertInt(burstTicks[1]).IsEqual(121);
        AssertInt(burstTicks[2]).IsEqual(151);
        AssertInt(totalShots).IsEqual(15);
        AssertFloat(full.Ai0).IsEqual(0f);
        AssertFloat(full.Ai1).IsEqual(0f);
        AssertFloat(full.Ai2).IsEqual(1f);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Classic")).IsEqual(30);
        AssertInt(BloodMoonFishingEnemy.ResolveAi117ShotDamage("Expert")).IsEqual(50);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai117SummonLightCueAndProjectile813MarkerMatchVanilla()
    {
        var noRng = new Scripted();
        var shots = new List<BloodMoonFishingEnemy.Ai117Shot>();
        var events = new BloodMoonFishingEnemy.Ai117TickEvents();
        var state = BaseState(ai0: 3f, ai1: 0f, vx: 5f, vy: 5f, rotation: 1f);
        var calls = new List<int>();
        float centerLight = -1f;
        float startLight = -1f;
        for (int tick = 1; tick <= 180; tick++)
        {
            state = BloodMoonFishingEnemy.StepAi117State(state,
                Ctx(tx: 1000f, ty: 0f), shots, noRng.NextInt, noRng.NextFloat, events);
            if (events.CallForHelp) calls.Add(tick);
            if (tick == 1) startLight = events.LightFactor;
            if (tick == 91) centerLight = events.LightFactor;
            AssertFloat(state.VelocityXPx).IsEqual(0f);
            AssertFloat(state.VelocityYPx).IsEqual(0f);
        }
        AssertInt(calls.Count).IsEqual(3);
        AssertInt(calls[0]).IsEqual(11);
        AssertInt(calls[1]).IsEqual(21);
        AssertInt(calls[2]).IsEqual(31);
        AssertFloat(startLight).IsEqual(0f);
        AssertFloat(centerLight).IsEqualApprox(1f, 0.00001f);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(1f);
        AssertBool(state.ReflectsProjectiles).IsFalse();

        var marker = BloodMoonFishingEnemy.InitialAi117MarkerState();
        AssertFloat(marker.Ai0).IsEqual(0f);
        AssertFloat(marker.Scale).IsEqual(1f);
        AssertFloat(marker.Alpha).IsEqual(255f);
        bool spawned = false;
        bool sounded = false;
        for (int tick = 1; tick <= 50; tick++)
        {
            marker = BloodMoonFishingEnemy.StepAi117MarkerState(marker);
            AssertFloat(marker.Scale).IsEqual(1f);
            AssertFloat(marker.Alpha).IsEqual(255f);
            AssertFloat(marker.Rotation).IsEqual(0f);
            spawned |= marker.SpawnSquidThisTick;
            sounded |= marker.SoundAt90;
        }
        AssertBool(spawned).IsFalse();
        AssertBool(sounded).IsFalse();
        for (int tick = 51; tick <= 89; tick++)
        {
            marker = BloodMoonFishingEnemy.StepAi117MarkerState(marker);
            spawned |= marker.SpawnSquidThisTick;
            sounded |= marker.SoundAt90;
        }
        AssertBool(spawned).IsFalse();
        AssertFloat(marker.Scale).IsEqualApprox(39f / 40f, 0.00001f);
        AssertFloat(marker.Alpha).IsEqualApprox(7f, 0.0001f);
        AssertFloat(marker.Rotation).IsEqualApprox(-39f * MathF.PI / 20f, 0.0001f);

        marker = BloodMoonFishingEnemy.StepAi117MarkerState(marker);
        AssertBool(marker.SpawnSquidThisTick).IsTrue();
        AssertBool(marker.SoundAt90).IsTrue();
        AssertFloat(marker.Ai0).IsEqual(90f);
        AssertFloat(marker.Scale).IsEqual(1f);
        AssertFloat(marker.Alpha).IsEqual(0f);
        AssertFloat(marker.Rotation).IsEqualApprox(-2f * MathF.PI, 0.0001f);
        AssertBool(marker.Finished).IsFalse();

        for (int tick = 91; tick <= 120; tick++)
        {
            marker = BloodMoonFishingEnemy.StepAi117MarkerState(marker);
            AssertBool(marker.Finished).IsFalse();
            AssertFloat(marker.Scale).IsEqual(1f);
            AssertFloat(marker.Alpha).IsEqual(0f);
        }
        AssertFloat(marker.Rotation).IsEqualApprox(-2.5f * MathF.PI, 0.0001f);

        for (int tick = 121; tick <= 179; tick++)
        {
            marker = BloodMoonFishingEnemy.StepAi117MarkerState(marker);
            AssertBool(marker.Finished).IsFalse();
        }
        AssertFloat(marker.Ai0).IsEqual(179f);
        AssertFloat(marker.Scale).IsEqualApprox(1f / 60f, 0.00001f);
        AssertFloat(marker.Alpha).IsEqualApprox(251f, 0.0001f);
        marker = BloodMoonFishingEnemy.StepAi117MarkerState(marker);
        AssertBool(marker.Finished).IsTrue();
        AssertFloat(marker.Scale).IsEqual(0f);
        AssertFloat(marker.Alpha).IsEqual(255f);
    }
}
