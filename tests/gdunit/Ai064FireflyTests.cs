using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI064-FIREFLIES: pure vanilla AI_064 steering, glow timers, terrain
/// scans, collision bounce and Shimmerfly 677 avoidance/boundary rules.
/// </summary>
[TestSuite]
public partial class Ai064FireflyTests
{
    private sealed class ScriptedRng
    {
        private readonly Queue<int> _values;
        public List<(int Min, int MaxExclusive)> Ranges { get; } = [];
        public ScriptedRng(params int[] values) => _values = new Queue<int>(values);
        public int Next(int min, int maxExclusive)
        {
            Ranges.Add((min, maxExclusive));
            return _values.Count > 0 ? _values.Dequeue() : min;
        }
    }

    private static AmbientCritter.Ai064State State(
        float desiredX = 0f, float desiredY = 0f, float vx = 0f, float vy = 0f,
        float scale = 1f, int direction = 1, int localAi0 = 10,
        int localAi1 = 0, int localAi2 = 0, int localAi3 = 0,
        bool collideX = false, float posX = 100f, float posY = 100f)
    {
        return new AmbientCritter.Ai064State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = desiredX,
            Ai1 = desiredY,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Scale = scale,
            Direction = direction,
            LocalAi0 = localAi0,
            LocalAi1 = localAi1,
            LocalAi2 = localAi2,
            LocalAi3 = localAi3,
            CollideX = collideX,
        };
    }

    private static AmbientCritter.Ai064Context Ctx(
        bool targetAlive = true, float targetCenterX = 200f,
        float targetTopY = 0f, bool isDay = true, bool belowSurface = false,
        bool nearLeft = false, bool nearRight = false, bool nearTop = false,
        bool nearBottom = false, int downBlocked4 = 0, bool solidBelow30 = true,
        int avoidCount = 0, float avoidSumX = 0f, float avoidSumY = 0f)
    {
        return new AmbientCritter.Ai064Context
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = targetCenterX,
            TargetTopYPx = targetTopY,
            IsDay = isDay,
            BelowSurfacePlus10 = belowSurface,
            NearWorldLeft = nearLeft,
            NearWorldRight = nearRight,
            NearWorldTop = nearTop,
            NearWorldBottom = nearBottom,
            DownBlockedTiles4 = downBlocked4,
            SolidBelow30 = solidBelow30,
            AvoidCount = avoidCount,
            AvoidSumX = avoidSumX,
            AvoidSumY = avoidSumY,
        };
    }

    private static void AssertRange((int Min, int MaxExclusive) range,
        int min, int maxExclusive)
    {
        AssertInt(range.Min).IsEqual(min);
        AssertInt(range.MaxExclusive).IsEqual(maxExclusive);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064ProfilesAndConstantsMatchVanilla()
    {
        AssertBool(AmbientCritter.IsAi064Type("Firefly")).IsTrue();
        AssertBool(AmbientCritter.IsAi064Type("LightningBug")).IsTrue();
        AssertBool(AmbientCritter.IsAi064Type("Lavafly")).IsTrue();
        AssertBool(AmbientCritter.IsAi064Type("Shimmerfly")).IsTrue();
        AssertBool(AmbientCritter.IsAi064Type("GoldBird")).IsFalse();
        AssertInt(AmbientCritter.Ai064NpcId("Firefly")).IsEqual(355);
        AssertInt(AmbientCritter.Ai064NpcId("LightningBug")).IsEqual(358);
        AssertInt(AmbientCritter.Ai064NpcId("Lavafly")).IsEqual(654);
        AssertInt(AmbientCritter.Ai064NpcId("Shimmerfly")).IsEqual(677);
        AssertFloat(AmbientCritter.Ai064WidthPx(355)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai064HeightPx(355)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai064WidthPx(358)).IsEqual(12f);
        AssertFloat(AmbientCritter.Ai064HeightPx(358)).IsEqual(12f);
        AssertFloat(AmbientCritter.Ai064WidthPx(654)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai064HeightPx(677)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai064SpeedSmoothing).IsEqual(80f);
        AssertFloat(AmbientCritter.Ai064CollisionDamping).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai064VerticalDamping).IsEqual(0.9f);
        AssertFloat(AmbientCritter.Ai064MaxAvoidSpeedPx).IsEqual(8f);
        AssertFloat(AmbientCritter.Ai064MaxShimmerBoundarySpeedPx).IsEqual(3f);
        AssertFloat(AmbientCritter.Ai064LightningLightR).IsEqual(0.10124999f);
        AssertFloat(AmbientCritter.Ai064LightningLightG).IsEqual(0.21374999f);
        AssertFloat(AmbientCritter.Ai064LightningLightB).IsEqual(0.225f);
        AssertFloat(AmbientCritter.Ai064LavaLightR).IsEqual(0.225f);
        AssertFloat(AmbientCritter.Ai064LavaLightG).IsEqual(0.105000004f);
        AssertFloat(AmbientCritter.Ai064LavaLightB).IsEqual(0.060000002f);
        AssertFloat(AmbientCritter.Ai064DefaultLightR).IsEqual(0.109500006f);
        AssertFloat(AmbientCritter.Ai064DefaultLightG).IsEqual(0.15f);
        AssertFloat(AmbientCritter.Ai064DefaultLightB).IsEqual(0.0615f);
        var initial = AmbientCritter.InitialAi064State(10f, 20f);
        AssertFloat(initial.PositionXPx).IsEqual(10f);
        AssertFloat(initial.PositionYPx).IsEqual(20f);
        AssertFloat(initial.Scale).IsEqual(0f);
        AssertInt(initial.Direction).IsEqual(1);
        AssertBool(initial.LightComputed).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064FirstTickRollsScaleSteersNearTargetAndStartsTimers()
    {
        var state = State(scale: 0f, localAi0: 0, localAi1: 0,
            localAi2: 0, localAi3: 0, posX: 100f, posY: 100f);
        // scale 75..111, localAi0 60..180, near flutter speed 5..151,
        // dx -100..101, dy -100..101, outer rest timer 30..180.
        var rng = new ScriptedRng(100, 90, 100, 0, 50, 60);
        state = AmbientCritter.StepAi064State(state, 355,
            Ctx(targetAlive: true, targetCenterX: 200f, isDay: true), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(6);
        AssertRange(rng.Ranges[0], 75, 111);
        AssertRange(rng.Ranges[1], 60, 180);
        AssertRange(rng.Ranges[2], 5, 151);
        AssertRange(rng.Ranges[3], -100, 101);
        AssertRange(rng.Ranges[4], -100, 101);
        AssertRange(rng.Ranges[5], 30, 180);
        AssertFloat(state.Scale).IsEqualApprox(1.0f, 0.0001f);
        AssertInt(state.LocalAi0).IsEqual(90);
        AssertInt(state.LocalAi1).IsEqual(60);
        AssertInt(state.LocalAi2).IsEqual(0);
        AssertInt(state.LocalAi3).IsEqual(1);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(0.0125f, 0.00001f);
        AssertBool(state.LightComputed).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064FarFlightThresholdsAndVerticalBiasMatchVanilla()
    {
        // distance 1000 (>850 <=1000): speed Next(100,151)=125 -> 1.25.
        var state = State(scale: 1f, localAi0: 1, localAi1: 10,
            localAi2: 1, localAi3: 0, posX: 100f, posY: 200f);
        var rng = new ScriptedRng(70, 80, 125, 200, 25);
        state = AmbientCritter.StepAi064State(state, 355,
            Ctx(targetCenterX: 1100f, targetTopY: 300f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(5);
        AssertRange(rng.Ranges[0], 60, 180);
        AssertRange(rng.Ranges[1], 50, 151);
        AssertRange(rng.Ranges[2], 100, 151);
        AssertRange(rng.Ranges[3], 100, 251);
        AssertRange(rng.Ranges[4], -50, 51);
        float len = MathF.Sqrt(200f * 200f + 25f * 25f);
        AssertFloat(state.Ai0).IsEqualApprox(1.25f * 200f / len, 0.0001f);
        AssertFloat(state.Ai1).IsEqualApprox(1.25f * 25f / len, 0.0001f);
        AssertFloat(state.VelocityXPx)
            .IsEqualApprox(1.25f * 200f / len / 80f, 0.0001f);
        AssertFloat(state.VelocityYPx)
            .IsEqualApprox(1.25f * 25f / len / 80f, 0.0001f);
        AssertInt(state.LocalAi3).IsEqual(0);
        AssertInt(state.LocalAi0).IsEqual(70);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064DiveAndVerticalScanDirectionMatchVanilla()
    {
        var dive = State(scale: 1f, localAi0: 1, localAi1: 10,
            localAi2: 1, localAi3: 0, posX: 100f, posY: 300f);
        var rng = new ScriptedRng(60, 70, 175, 200, 10, 180);
        dive = AmbientCritter.StepAi064State(dive, 355,
            Ctx(targetCenterX: 1200f, targetTopY: 300f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(6);
        AssertRange(rng.Ranges[0], 60, 180);
        AssertRange(rng.Ranges[1], 50, 151);
        AssertRange(rng.Ranges[2], 150, 201);
        AssertRange(rng.Ranges[3], 100, 251);
        AssertRange(rng.Ranges[4], -50, 51);
        AssertRange(rng.Ranges[5], 100, 251);
        float dx = 200f;
        float dy = 10f - 180f;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float desiredX = 1.75f * dx / len;
        float desiredY = 1.75f * dy / len;
        AssertFloat(dive.Ai0).IsEqualApprox(desiredX, 0.0001f);
        AssertFloat(dive.Ai1).IsEqualApprox(desiredY, 0.0001f);
        AssertFloat(dive.VelocityXPx).IsEqualApprox(desiredX / 80f, 0.0001f);
        AssertFloat(dive.VelocityYPx).IsEqualApprox(desiredY / 80f, 0.0001f);
        // Direction follows horizontal velocity sign only (positive here).
        AssertInt(dive.Direction).IsEqual(1);
        // Upward velocity with solidBelow30=true is preserved.
        AssertFloat(dive.VelocityYPx).IsLess(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064RestGlowTimersAndTypeLightColorsMatchVanilla()
    {
        // Night idle: first tick sets LocalAi1 30..179 and LocalAi2 10..29;
        // glow begins on the following tick. Scale is not rerolled once set.
        var night = State(scale: 0.8f, localAi0: 10, localAi1: 0,
            localAi2: 0, localAi3: 0, desiredX: 1f, posX: 100f);
        var rng = new ScriptedRng(60, 15);
        night = AmbientCritter.StepAi064State(night, 355,
            Ctx(isDay: false), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(2);
        AssertRange(rng.Ranges[0], 30, 180);
        AssertRange(rng.Ranges[1], 10, 30);
        AssertFloat(night.Scale).IsEqual(0.8f);
        AssertInt(night.LocalAi0).IsEqual(9);
        AssertInt(night.LocalAi1).IsEqual(60);
        AssertInt(night.LocalAi2).IsEqual(15);
        AssertBool(night.LightComputed).IsFalse();
        AssertFloat(night.VelocityXPx).IsEqualApprox(0.0125f, 0.00001f);

        var rng2 = new ScriptedRng();
        night = AmbientCritter.StepAi064State(night, 355,
            Ctx(isDay: false), rng2.Next);
        AssertInt(rng2.Ranges.Count).IsEqual(0);
        AssertBool(night.LightComputed).IsTrue();
        AssertFloat(night.LightR).IsEqualApprox(0.109500006f * 0.8f, 0.00001f);
        AssertFloat(night.LightG).IsEqualApprox(0.15f * 0.8f, 0.00001f);
        AssertFloat(night.LightB).IsEqualApprox(0.0615f * 0.8f, 0.00001f);
        AssertInt(night.LocalAi2).IsEqual(14);

        // LightningBug 358 color.
        var bug = State(scale: 1f, localAi0: 10, localAi1: 10, localAi2: 10);
        var noRng = new ScriptedRng();
        bug = AmbientCritter.StepAi064State(bug, 358, Ctx(), noRng.Next);
        AssertBool(bug.LightComputed).IsTrue();
        AssertFloat(bug.LightR).IsEqualApprox(0.10124999f, 0.000001f);
        AssertFloat(bug.LightG).IsEqualApprox(0.21374999f, 0.000001f);
        AssertFloat(bug.LightB).IsEqualApprox(0.225f, 0.000001f);
        AssertInt(bug.LocalAi2).IsEqual(9);

        // Lavafly 654 color scales by ai[3].
        var lava = State(scale: 0.5f, localAi0: 10, localAi1: 10, localAi2: 5);
        lava = AmbientCritter.StepAi064State(lava, 654, Ctx(), noRng.Next);
        AssertBool(lava.LightComputed).IsTrue();
        AssertFloat(lava.LightR).IsEqualApprox(0.1125f, 0.00001f);
        AssertFloat(lava.LightG).IsEqualApprox(0.0525f, 0.00001f);
        AssertFloat(lava.LightB).IsEqualApprox(0.030000001f, 0.00001f);
        AssertInt(lava.LocalAi2).IsEqual(4);

        // localAI[2] > 3 is required to emit light; decrement still happens.
        var dim = State(scale: 1f, localAi0: 10, localAi1: 10, localAi2: 3);
        dim = AmbientCritter.StepAi064State(dim, 355, Ctx(), noRng.Next);
        AssertBool(dim.LightComputed).IsFalse();
        AssertInt(dim.LocalAi2).IsEqual(2);

        // Timer chain: LocalAi2=1 expires to 0; LocalAi1=10 then decrements.
        var expire = State(localAi0: 10, localAi1: 10, localAi2: 1);
        expire = AmbientCritter.StepAi064State(expire, 355, Ctx(), noRng.Next);
        AssertInt(expire.LocalAi2).IsEqual(0);
        AssertBool(expire.LightComputed).IsFalse();
        expire = AmbientCritter.StepAi064State(expire, 355, Ctx(), noRng.Next);
        AssertInt(expire.LocalAi1).IsEqual(9);

        // Daytime idle sets LocalAi1 without starting glow.
        var day = State(localAi0: 10, localAi1: 0, localAi2: 0);
        var rngDay = new ScriptedRng(45);
        day = AmbientCritter.StepAi064State(day, 355,
            Ctx(isDay: true), rngDay.Next);
        AssertInt(rngDay.Ranges.Count).IsEqual(1);
        AssertRange(rngDay.Ranges[0], 30, 180);
        AssertInt(day.LocalAi1).IsEqual(45);
        AssertInt(day.LocalAi2).IsEqual(0);
        AssertBool(day.LightComputed).IsFalse();

        // Below world surface + 10 at daytime still starts glow.
        var deep = State(localAi0: 10, localAi1: 0, localAi2: 0);
        var rngDeep = new ScriptedRng(40, 12);
        deep = AmbientCritter.StepAi064State(deep, 355,
            Ctx(isDay: true, belowSurface: true), rngDeep.Next);
        AssertInt(rngDeep.Ranges.Count).IsEqual(2);
        AssertInt(deep.LocalAi1).IsEqual(40);
        AssertInt(deep.LocalAi2).IsEqual(12);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064DownUpScansCollisionBounceAndDirectionMatchVanilla()
    {
        // Downward velocity, two blocked rows among 4: desired Y toggles twice
        // (back to +1) and velocity.Y is damped 0.9 twice -> 0.81.
        var down = State(desiredY: 1f, vy: 1f, localAi0: 10,
            localAi1: 10, localAi2: 1, localAi3: 1, scale: 1f);
        var noRng = new ScriptedRng();
        down = AmbientCritter.StepAi064State(down, 355,
            Ctx(downBlocked4: 2), noRng.Next);
        AssertFloat(down.Ai1).IsEqual(1f);
        AssertFloat(down.VelocityYPx).IsEqualApprox(0.81f, 0.00001f);

        // Three blocked rows: odd toggles desired Y to -1, velocity 0.729.
        var down3 = State(desiredY: 1f, vy: 1f, localAi0: 10,
            localAi1: 10, localAi2: 1, localAi3: 1, scale: 1f);
        down3 = AmbientCritter.StepAi064State(down3, 355,
            Ctx(downBlocked4: 3), noRng.Next);
        AssertFloat(down3.Ai1).IsEqual(-1f);
        AssertFloat(down3.VelocityYPx).IsEqualApprox(0.729f, 0.00001f);

        // Upward velocity with no solid in 30 rows below: desired flips down
        // and velocity damps 0.9 (-0.9).
        var up = State(desiredY: -1f, vy: -1f, localAi0: 10,
            localAi1: 10, localAi2: 1, localAi3: 1, scale: 1f);
        up = AmbientCritter.StepAi064State(up, 355,
            Ctx(solidBelow30: false), noRng.Next);
        AssertFloat(up.Ai1).IsEqual(1f);
        AssertFloat(up.VelocityYPx).IsEqualApprox(-0.9f, 0.00001f);

        // With solid below within 30 rows, upward desired/velocity preserved.
        var upSolid = State(desiredY: -1f, vy: -1f, localAi0: 10,
            localAi1: 10, localAi2: 1, localAi3: 1, scale: 1f);
        upSolid = AmbientCritter.StepAi064State(upSolid, 355,
            Ctx(solidBelow30: true), noRng.Next);
        AssertFloat(upSolid.Ai1).IsEqual(-1f);
        AssertFloat(upSolid.VelocityYPx).IsEqual(-1f);

        // CollideX moving left: smoothed velocity = (-79 + 2)/80 = -0.9625
        // (<0) so desired becomes +abs(2)=2, velocity *= -0.2 => +0.1925,
        // direction follows positive velocity (+1).
        var hitLeft = State(desiredX: 2f, vx: -1f, localAi0: 10,
            localAi1: 10, localAi2: 1, localAi3: 1, collideX: true);
        hitLeft = AmbientCritter.StepAi064State(hitLeft, 355, Ctx(), noRng.Next);
        AssertBool(hitLeft.CollideX).IsFalse();
        AssertFloat(hitLeft.Ai0).IsEqual(2f);
        AssertFloat(hitLeft.VelocityXPx).IsEqualApprox(0.1925f, 0.00001f);
        AssertInt(hitLeft.Direction).IsEqual(1);

        // CollideX moving right: smoothed velocity = (79 - 2)/80 = +0.9625
        // so desired becomes -abs(-2)=-2, velocity -0.1925, direction -1.
        var hitRight = State(desiredX: -2f, vx: 1f, localAi0: 10,
            localAi1: 10, localAi2: 1, localAi3: 1, collideX: true);
        hitRight = AmbientCritter.StepAi064State(hitRight, 355, Ctx(), noRng.Next);
        AssertFloat(hitRight.Ai0).IsEqual(-2f);
        AssertFloat(hitRight.VelocityXPx).IsEqualApprox(-0.1925f, 0.00001f);
        AssertInt(hitRight.Direction).IsEqual(-1);

        // Shimmerfly 677 rotation = velocity.X * 0.3 and no glow/rest timers.
        var shimmer = State(desiredX: 2f, vx: 1f, localAi0: 10,
            localAi1: 1, localAi2: 10, localAi3: 0);
        shimmer = AmbientCritter.StepAi064State(shimmer, 677, Ctx(), noRng.Next);
        AssertFloat(shimmer.VelocityXPx).IsEqualApprox(1.0125f, 0.00001f);
        AssertFloat(shimmer.RotationRadians).IsEqualApprox(1.0125f * 0.3f, 0.00001f);
        AssertInt(shimmer.LocalAi1).IsEqual(0);
        AssertInt(shimmer.LocalAi2).IsEqual(10);
        AssertBool(shimmer.LightComputed).IsFalse();
        AssertInt(shimmer.Direction).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai064ShimmerflyBoundariesAvoidanceAndCooldownMatchVanilla()
    {
        var noRng = new ScriptedRng();
        // Left boundary pushes desired X +0.5; boundary disables avoidance so
        // localAI[1] stays 0. Shimmerfly skips glow decrement (LocalAi2=10).
        var left = State(desiredX: 0f, localAi0: 10, localAi1: 0,
            localAi2: 10, localAi3: 0);
        left = AmbientCritter.StepAi064State(left, 677,
            Ctx(nearLeft: true), noRng.Next);
        AssertFloat(left.Ai0).IsEqual(0.5f);
        AssertFloat(left.VelocityXPx).IsEqualApprox(0.5f / 80f, 0.00001f);
        AssertInt(left.LocalAi1).IsEqual(0);
        AssertInt(left.LocalAi2).IsEqual(10);
        AssertBool(left.LightComputed).IsFalse();

        // Right boundary pushes desired X -0.5.
        var right = State(desiredX: 0f, localAi0: 10, localAi1: 0,
            localAi2: 10, localAi3: 0);
        right = AmbientCritter.StepAi064State(right, 677,
            Ctx(nearRight: true), noRng.Next);
        AssertFloat(right.Ai0).IsEqual(-0.5f);
        AssertFloat(right.VelocityXPx).IsEqualApprox(-0.5f / 80f, 0.00001f);

        // Top boundary: desired Y +=0.5 (not clamped); if over 3 the actual
        // velocity.Y is forced to 3 before the 80x smoothing.
        var top = State(desiredY: 2.6f, vy: 0f, localAi0: 10,
            localAi1: 0, localAi2: 10, localAi3: 0);
        top = AmbientCritter.StepAi064State(top, 677,
            Ctx(nearTop: true), noRng.Next);
        AssertFloat(top.Ai1).IsEqualApprox(3.1f, 0.0001f);
        AssertFloat(top.VelocityYPx).IsEqualApprox(3.00125f, 0.00001f);

        // Bottom boundary: desired Y -=0.5 clamped at -3.
        var bottom = State(desiredY: -2.8f, vy: 0f, localAi0: 10,
            localAi1: 0, localAi2: 10, localAi3: 0);
        bottom = AmbientCritter.StepAi064State(bottom, 677,
            Ctx(nearBottom: true), noRng.Next);
        AssertFloat(bottom.Ai1).IsEqual(-3f);
        AssertFloat(bottom.VelocityYPx).IsEqualApprox(-3f / 80f, 0.00001f);

        // Avoidance: count 1, sum (-1,0) -> zero (-2,0); velocity becomes -2,
        // LocalAi1=15, steering timer reset to 10, smoothed velocity -1.975.
        var avoid = State(desiredX: 0f, vy: 0f, vx: 0f, localAi0: 10,
            localAi1: 0, localAi2: 10, localAi3: 0);
        avoid = AmbientCritter.StepAi064State(avoid, 677,
            Ctx(avoidCount: 1, avoidSumX: -1f, avoidSumY: 0f), noRng.Next);
        AssertInt(avoid.LocalAi1).IsEqual(15);
        AssertInt(avoid.LocalAi0).IsEqual(10);
        AssertFloat(avoid.VelocityXPx).IsEqualApprox(-1.975f, 0.00001f);
        AssertFloat(avoid.Ai0).IsEqual(0f);
        AssertFloat(avoid.RotationRadians).IsEqualApprox(-1.975f * 0.3f, 0.00001f);
        AssertInt(avoid.Direction).IsEqual(-1);

        // Avoidance speed clamp to length 8 before smoothing: initial 7 + 4
        // = 11 -> 8 -> smoothed 7.9.
        var clamp = State(vx: 7f, localAi0: 10, localAi1: 0,
            localAi2: 10, localAi3: 0);
        clamp = AmbientCritter.StepAi064State(clamp, 677,
            Ctx(avoidCount: 1, avoidSumX: 2f), noRng.Next);
        AssertFloat(clamp.VelocityXPx).IsEqualApprox(7.9f, 0.00001f);
        AssertFloat(clamp.RotationRadians).IsEqualApprox(7.9f * 0.3f, 0.00001f);
        AssertInt(clamp.LocalAi1).IsEqual(15);

        // Cooldown: LocalAi1>0 decrements and ignores AvoidCount.
        var cooldown = State(vx: 7.9f, localAi0: 10, localAi1: 15,
            localAi2: 10, localAi3: 0);
        cooldown = AmbientCritter.StepAi064State(cooldown, 677,
            Ctx(avoidCount: 1, avoidSumX: 2f), noRng.Next);
        AssertInt(cooldown.LocalAi1).IsEqual(14);
        AssertInt(cooldown.LocalAi0).IsEqual(9);
        AssertFloat(cooldown.VelocityXPx).IsEqualApprox(7.9f * 79f / 80f, 0.00001f);
    }
}
