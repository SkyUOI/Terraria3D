using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI065-BUTTERFLIES: pure vanilla AI_065 butterfly steering, styles,
/// lights, avoidance, collision scans and EmpressButterfly 661 fade/despawn.
/// </summary>
[TestSuite]
public partial class Ai065ButterflyTests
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

    private static AmbientCritter.Ai065State State(
        float desiredX = 0f, float desiredY = 0f, float vx = 0f, float vy = 0f,
        float scale = 1f, int ai2 = 4, int direction = 1, int localAi0 = 10,
        int localAi1 = 0, int localAi3 = 0, bool collideX = false,
        float posX = 100f, float posY = 100f, float opacity = 1f,
        bool dontTakeDamage = false)
    {
        return new AmbientCritter.Ai065State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = desiredX,
            Ai1 = desiredY,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Ai3 = scale,
            Ai2 = ai2,
            Direction = direction,
            LocalAi0 = localAi0,
            LocalAi1 = localAi1,
            LocalAi3 = localAi3,
            CollideX = collideX,
            Opacity = opacity,
            DontTakeDamage = dontTakeDamage,
        };
    }

    private static AmbientCritter.Ai065Context Ctx(
        bool targetValid = true, bool targetIsPlayer = true,
        float targetCenterX = 200f, float targetTopY = 0f,
        float targetDistance = 100f, bool targetInHallow = true,
        bool remixWorld = false, int downBlocked3 = 0, bool solidBelow30 = true,
        int avoidCount = 0, float avoidSumX = 0f, float avoidSumY = 0f,
        float time = 0f)
    {
        return new AmbientCritter.Ai065Context
        {
            TargetValid = targetValid,
            TargetIsPlayer = targetIsPlayer,
            TargetCenterXPx = targetCenterX,
            TargetTopYPx = targetTopY,
            TargetDistancePx = targetDistance,
            TargetInHallow = targetInHallow,
            RemixWorld = remixWorld,
            DownBlockedTiles3 = downBlocked3,
            SolidBelow30 = solidBelow30,
            AvoidCount = avoidCount,
            AvoidSumX = avoidSumX,
            AvoidSumY = avoidSumY,
            TimeWrappedHourly = time,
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
    public void Ai065ProfilesStyleMapAndHslColorsMatchVanilla()
    {
        AssertBool(AmbientCritter.IsAi065Type("Butterfly")).IsTrue();
        AssertBool(AmbientCritter.IsAi065Type("GoldButterfly")).IsTrue();
        AssertBool(AmbientCritter.IsAi065Type("HellButterfly")).IsTrue();
        AssertBool(AmbientCritter.IsAi065Type("EmpressButterfly")).IsTrue();
        AssertBool(AmbientCritter.IsAi065Type("Firefly")).IsFalse();
        AssertInt(AmbientCritter.Ai065NpcId("Butterfly")).IsEqual(356);
        AssertInt(AmbientCritter.Ai065NpcId("GoldButterfly")).IsEqual(444);
        AssertInt(AmbientCritter.Ai065NpcId("HellButterfly")).IsEqual(653);
        AssertInt(AmbientCritter.Ai065NpcId("EmpressButterfly")).IsEqual(661);
        foreach (int id in new[] { 356, 444, 653, 661 })
        {
            AssertFloat(AmbientCritter.Ai065WidthPx(id)).IsEqual(10f);
            AssertFloat(AmbientCritter.Ai065HeightPx(id)).IsEqual(10f);
        }
        AssertFloat(AmbientCritter.Ai065SpeedSmoothing).IsEqual(60f);
        AssertFloat(AmbientCritter.Ai065CollisionDamping).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai065VerticalDamping).IsEqual(0.9f);
        AssertFloat(AmbientCritter.Ai065MaxAvoidSpeedPx).IsEqual(16f);
        AssertInt(AmbientCritter.Ai065DespawnFadeTicks).IsEqual(60);
        AssertInt(AmbientCritter.Ai065DefaultFadeLimit).IsEqual(50);
        AssertFloat(AmbientCritter.Ai065OpacityStart).IsEqual(60f);
        AssertFloat(AmbientCritter.Ai065HellLightR).IsEqual(0.6f);
        AssertFloat(AmbientCritter.Ai065HellLightG).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai065HellLightB).IsEqual(0.1f);

        AssertInt(AmbientCritter.Ai065StyleForRoll(0)).IsEqual(6);
        AssertInt(AmbientCritter.Ai065StyleForRoll(1)).IsEqual(2);
        AssertInt(AmbientCritter.Ai065StyleForRoll(2)).IsEqual(2);
        AssertInt(AmbientCritter.Ai065StyleForRoll(3)).IsEqual(3);
        AssertInt(AmbientCritter.Ai065StyleForRoll(8)).IsEqual(3);
        AssertInt(AmbientCritter.Ai065StyleForRoll(9)).IsEqual(8);
        AssertInt(AmbientCritter.Ai065StyleForRoll(18)).IsEqual(8);
        AssertInt(AmbientCritter.Ai065StyleForRoll(19)).IsEqual(4);
        AssertInt(AmbientCritter.Ai065StyleForRoll(33)).IsEqual(4);
        AssertInt(AmbientCritter.Ai065StyleForRoll(34)).IsEqual(7);
        AssertInt(AmbientCritter.Ai065StyleForRoll(52)).IsEqual(7);
        AssertInt(AmbientCritter.Ai065StyleForRoll(53)).IsEqual(5);
        AssertInt(AmbientCritter.Ai065StyleForRoll(74)).IsEqual(5);
        AssertInt(AmbientCritter.Ai065StyleForRoll(75)).IsEqual(1);
        AssertInt(AmbientCritter.Ai065StyleForRoll(99)).IsEqual(1);
        for (int roll = 0; roll < 100; roll++)
        {
            int style = AmbientCritter.Ai065StyleForRoll(roll);
            AssertBool(style >= 1 && style <= 8).IsTrue();
            AssertInt(style).IsEqual(
                Terraria3D.entities.CritterCatalog.ButterflyStyleForRoll(roll));
        }

        Color red = AmbientCritter.Ai065HslToRgb(0f, 1f, 0.5f);
        AssertFloat(red.R).IsEqualApprox(1f, 0.0001f);
        AssertFloat(red.G).IsEqualApprox(0f, 0.0001f);
        AssertFloat(red.B).IsEqualApprox(0f, 0.0001f);
        Color green = AmbientCritter.Ai065HslToRgb(1f / 3f, 1f, 0.5f);
        AssertFloat(green.R).IsEqualApprox(0f, 0.01f);
        AssertFloat(green.G).IsEqualApprox(1f, 0.01f);
        AssertFloat(green.B).IsEqualApprox(0f, 0.01f);
        Color blue = AmbientCritter.Ai065HslToRgb(2f / 3f, 1f, 0.5f);
        AssertFloat(blue.R).IsEqualApprox(0f, 0.01f);
        AssertFloat(blue.G).IsEqualApprox(0f, 0.01f);
        AssertFloat(blue.B).IsEqualApprox(1f, 0.01f);

        var initial = AmbientCritter.InitialAi065State(10f, 20f, 3);
        AssertInt(initial.Ai2).IsEqual(3);
        AssertFloat(initial.Opacity).IsEqual(1f);
        AssertFloat(initial.PositionXPx).IsEqual(10f);
        AssertFloat(initial.PositionYPx).IsEqual(20f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai065FirstTickStyleRollScaleFlutterAndTimersMatchVanilla()
    {
        var state = AmbientCritter.InitialAi065State(100f, 100f);
        state.LocalAi0 = 0;
        state.LocalAi1 = 0;
        var rng = new ScriptedRng(33, 100, 100, 100, 0, 50);
        state = AmbientCritter.StepAi065State(state, 356,
            Ctx(targetCenterX: 200f, targetTopY: 0f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(6);
        AssertRange(rng.Ranges[0], 0, 100);
        AssertRange(rng.Ranges[1], 75, 111);
        AssertRange(rng.Ranges[2], 90, 240);
        AssertRange(rng.Ranges[3], 26, 301);
        AssertRange(rng.Ranges[4], -100, 101);
        AssertRange(rng.Ranges[5], -100, 101);
        AssertInt(state.Ai2).IsEqual(4);
        AssertFloat(state.Ai3).IsEqual(1f);
        AssertInt(state.LocalAi0).IsEqual(100);
        AssertInt(state.LocalAi1).IsEqual(15);
        AssertInt(state.LocalAi3).IsEqual(1);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.VelocityYPx).IsEqualApprox(1f / 60f, 0.00001f);
        AssertBool(state.LightComputed).IsFalse();
        AssertBool(state.Despawned).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai065FarFlightThresholdsAndVerticalBiasMatchVanilla()
    {
        // distance 1000 (>850 <=1000): unconditional speed Next(50,151)=70 is
        // ignored after override Next(100,151)=125 -> 1.25.
        var state = State(scale: 1f, ai2: 4, localAi0: 1, localAi1: 10,
            localAi3: 0, posX: 100f, posY: 200f);
        var rng = new ScriptedRng(100, 70, 125, 200, 25);
        state = AmbientCritter.StepAi065State(state, 356,
            Ctx(targetCenterX: 1100f, targetTopY: 300f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(5);
        AssertRange(rng.Ranges[0], 90, 240);
        AssertRange(rng.Ranges[1], 50, 151);
        AssertRange(rng.Ranges[2], 100, 151);
        AssertRange(rng.Ranges[3], 100, 251);
        AssertRange(rng.Ranges[4], -50, 51);
        float len = MathF.Sqrt(200f * 200f + 25f * 25f);
        AssertFloat(state.Ai0).IsEqualApprox(1.25f * 200f / len, 0.0001f);
        AssertFloat(state.Ai1).IsEqualApprox(1.25f * 25f / len, 0.0001f);
        AssertFloat(state.VelocityXPx)
            .IsEqualApprox(1.25f * 200f / len / 60f, 0.0001f);
        AssertFloat(state.VelocityYPx)
            .IsEqualApprox(1.25f * 25f / len / 60f, 0.0001f);
        AssertInt(state.LocalAi0).IsEqual(100);
        AssertInt(state.LocalAi1).IsEqual(9);
        AssertInt(state.LocalAi3).IsEqual(0);
        AssertInt(state.Direction).IsEqual(1);

        // distance 1100 (>1000): override Next(150,201)=175 -> 1.75; self top
        // 295 > target top 200 consumes extra Next(100,251)=180 -> dirY -170.
        var dive = State(scale: 1f, ai2: 4, localAi0: 1, localAi1: 10,
            localAi3: 0, posX: 100f, posY: 300f);
        var rng2 = new ScriptedRng(60, 70, 175, 200, 10, 180);
        dive = AmbientCritter.StepAi065State(dive, 356,
            Ctx(targetCenterX: 1200f, targetTopY: 300f), rng2.Next);
        AssertInt(rng2.Ranges.Count).IsEqual(6);
        AssertRange(rng2.Ranges[0], 90, 240);
        AssertRange(rng2.Ranges[1], 50, 151);
        AssertRange(rng2.Ranges[2], 150, 201);
        AssertRange(rng2.Ranges[3], 100, 251);
        AssertRange(rng2.Ranges[4], -50, 51);
        AssertRange(rng2.Ranges[5], 100, 251);
        float dx = 200f;
        float dy = -170f;
        float len2 = MathF.Sqrt(dx * dx + dy * dy);
        float wantX = 1.75f * dx / len2;
        float wantY = 1.75f * dy / len2;
        AssertFloat(dive.Ai0).IsEqualApprox(wantX, 0.0001f);
        AssertFloat(dive.Ai1).IsEqualApprox(wantY, 0.0001f);
        AssertFloat(dive.VelocityXPx).IsEqualApprox(wantX / 60f, 0.0001f);
        AssertFloat(dive.VelocityYPx).IsEqualApprox(wantY / 60f, 0.0001f);
        AssertInt(dive.LocalAi0).IsEqual(60);
        AssertInt(dive.Direction).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai065AvoidanceCooldownCollisionAndTerrainScansMatchVanilla()
    {
        var noRng = new ScriptedRng();
        // Avoidance runs after smoothing: velocity 0 + zeroX -2 = -2 exactly,
        // LocalAi1=15, desired unchanged 0, direction follows velocity -1.
        var avoid = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 0,
            desiredX: 0f, vx: 0f);
        avoid = AmbientCritter.StepAi065State(avoid, 356,
            Ctx(avoidCount: 1, avoidSumX: -1f), noRng.Next);
        AssertInt(avoid.LocalAi1).IsEqual(15);
        AssertInt(avoid.LocalAi0).IsEqual(9);
        AssertFloat(avoid.VelocityXPx).IsEqual(-2f);
        AssertFloat(avoid.Ai0).IsEqual(0f);
        AssertInt(avoid.Direction).IsEqual(-1);

        // Clamp to length 16 after avoidance: smooth 15 -> 14.75, +4 = 18.75
        // -> normalized 16.
        var clamp = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 0,
            desiredX: 0f, vx: 15f);
        clamp = AmbientCritter.StepAi065State(clamp, 444,
            Ctx(avoidCount: 1, avoidSumX: 2f), noRng.Next);
        AssertFloat(clamp.VelocityXPx).IsEqual(16f);
        AssertInt(clamp.LocalAi1).IsEqual(15);
        AssertInt(clamp.Direction).IsEqual(1);

        // Cooldown: LocalAi1=15 decrements to 14 and skips avoidance force.
        var cooldown = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 15,
            desiredX: 0f, vx: 15f);
        cooldown = AmbientCritter.StepAi065State(cooldown, 444,
            Ctx(avoidCount: 1, avoidSumX: 2f), noRng.Next);
        AssertInt(cooldown.LocalAi1).IsEqual(14);
        AssertInt(cooldown.LocalAi0).IsEqual(9);
        AssertFloat(cooldown.VelocityXPx).IsEqualApprox(14.75f, 0.00001f);

        // CollideX bounce with 60x smoothing: desired 2, vx -1 -> smooth
        // -59/60 + 2/60 = -0.95 (<0) => desired +2, vx * -0.2 = +0.19.
        var hitLeft = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredX: 2f, vx: -1f, collideX: true);
        hitLeft = AmbientCritter.StepAi065State(hitLeft, 356, Ctx(), noRng.Next);
        AssertBool(hitLeft.CollideX).IsFalse();
        AssertFloat(hitLeft.Ai0).IsEqual(2f);
        AssertFloat(hitLeft.VelocityXPx).IsEqualApprox(0.19f, 0.00001f);
        AssertInt(hitLeft.Direction).IsEqual(1);

        var hitRight = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredX: -2f, vx: 1f, collideX: true);
        hitRight = AmbientCritter.StepAi065State(hitRight, 356, Ctx(), noRng.Next);
        AssertFloat(hitRight.Ai0).IsEqual(-2f);
        AssertFloat(hitRight.VelocityXPx).IsEqualApprox(-0.19f, 0.00001f);
        AssertInt(hitRight.Direction).IsEqual(-1);

        // Downward scan: 2 blocked rows toggle desired twice (back to +1)
        // and damp velocity 0.9 twice -> 0.81.
        var down2 = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredY: 1f, vy: 1f);
        down2 = AmbientCritter.StepAi065State(down2, 356,
            Ctx(downBlocked3: 2), noRng.Next);
        AssertFloat(down2.Ai1).IsEqual(1f);
        AssertFloat(down2.VelocityYPx).IsEqualApprox(0.81f, 0.00001f);

        var down1 = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredY: 1f, vy: 1f);
        down1 = AmbientCritter.StepAi065State(down1, 356,
            Ctx(downBlocked3: 1), noRng.Next);
        AssertFloat(down1.Ai1).IsEqual(-1f);
        AssertFloat(down1.VelocityYPx).IsEqualApprox(0.9f, 0.00001f);

        var down3 = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredY: 1f, vy: 1f);
        down3 = AmbientCritter.StepAi065State(down3, 356,
            Ctx(downBlocked3: 3), noRng.Next);
        AssertFloat(down3.Ai1).IsEqual(-1f);
        AssertFloat(down3.VelocityYPx).IsEqualApprox(0.729f, 0.00001f);

        // Upward scan without solid below 30 rows flips desiredY and damps .9.
        var up = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredY: -1f, vy: -1f);
        up = AmbientCritter.StepAi065State(up, 356,
            Ctx(solidBelow30: false), noRng.Next);
        AssertFloat(up.Ai1).IsEqual(1f);
        AssertFloat(up.VelocityYPx).IsEqualApprox(-0.9f, 0.00001f);
        var upSolid = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10,
            desiredY: -1f, vy: -1f);
        upSolid = AmbientCritter.StepAi065State(upSolid, 356,
            Ctx(solidBelow30: true), noRng.Next);
        AssertFloat(upSolid.Ai1).IsEqual(-1f);
        AssertFloat(upSolid.VelocityYPx).IsEqual(-1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai065ButterflyTypeLightsMatchVanilla()
    {
        var noRng = new ScriptedRng();
        var hell = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10);
        hell = AmbientCritter.StepAi065State(hell, 653, Ctx(), noRng.Next);
        AssertBool(hell.LightComputed).IsTrue();
        AssertFloat(hell.LightR).IsEqual(0.6f);
        AssertFloat(hell.LightG).IsEqual(0.3f);
        AssertFloat(hell.LightB).IsEqual(0.1f);
        AssertInt(hell.Ai2).IsEqual(4);

        var gold = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10);
        gold = AmbientCritter.StepAi065State(gold, 444, Ctx(), noRng.Next);
        AssertBool(gold.LightComputed).IsFalse();

        var butterfly = State(ai2: 4, scale: 1f, localAi0: 10, localAi1: 10);
        butterfly = AmbientCritter.StepAi065State(butterfly, 356, Ctx(), noRng.Next);
        AssertBool(butterfly.LightComputed).IsFalse();
        AssertInt(butterfly.Ai2).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai065EmpressButterflyFadeOpacityLightAndDespawnMatchVanilla()
    {
        var noRng = new ScriptedRng();
        // In Hallow within 300 with valid player: ai2 stays clamped at 0,
        // opacity 1, not immune, rainbow light at time 0 = (.4,.1,.1).
        var hallow = State(ai2: 0, scale: 1f, localAi0: 10, localAi1: 0,
            opacity: 0.25f);
        hallow = AmbientCritter.StepAi065State(hallow, 661,
            Ctx(targetInHallow: true, targetDistance: 100f, time: 0f),
            noRng.Next);
        AssertInt(hallow.Ai2).IsEqual(0);
        AssertFloat(hallow.Opacity).IsEqual(1f);
        AssertBool(hallow.DontTakeDamage).IsFalse();
        AssertBool(hallow.Despawned).IsFalse();
        AssertBool(hallow.LightComputed).IsTrue();
        AssertFloat(hallow.LightR).IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(hallow.LightG).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(hallow.LightB).IsEqualApprox(0.1f, 0.0001f);
        AssertInt(hallow.LocalAi1).IsEqual(10);
        AssertInt(hallow.LocalAi0).IsEqual(9);

        // Outside Hallow (valid player, non-remix): num4=60, ai2 0->1, still
        // full opacity, not immune yet, light computed.
        var fade = State(ai2: 0, scale: 1f, localAi0: 10, localAi1: 0);
        fade = AmbientCritter.StepAi065State(fade, 661,
            Ctx(targetInHallow: false, targetDistance: 100f, time: 0f),
            noRng.Next);
        AssertInt(fade.Ai2).IsEqual(1);
        AssertFloat(fade.Opacity).IsEqualApprox(1f, 0.0001f);
        AssertBool(fade.DontTakeDamage).IsFalse();
        AssertBool(fade.Despawned).IsFalse();
        AssertBool(fade.LightComputed).IsTrue();
        AssertFloat(fade.LightR).IsEqualApprox(0.4f, 0.0001f);
        AssertFloat(fade.LightG).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(fade.LightB).IsEqualApprox(0.1f, 0.0001f);
        AssertInt(fade.LocalAi1).IsEqual(10);

        // ai2 29->30: opacity (30-60)/(30-60)=1, immune at >= 60/2.
        var immune = State(ai2: 29, scale: 1f, localAi0: 10, localAi1: 10);
        immune = AmbientCritter.StepAi065State(immune, 661,
            Ctx(targetInHallow: false, targetDistance: 100f), noRng.Next);
        AssertInt(immune.Ai2).IsEqual(30);
        AssertFloat(immune.Opacity).IsEqualApprox(1f, 0.00001f);
        AssertBool(immune.DontTakeDamage).IsTrue();
        AssertBool(immune.Despawned).IsFalse();

        // ai2 59->60: active=false return before steering/avoidance; light
        // was still added at the top.
        var despawn = State(ai2: 59, scale: 1f, localAi0: 10, localAi1: 10);
        despawn = AmbientCritter.StepAi065State(despawn, 661,
            Ctx(targetInHallow: false, targetDistance: 100f), noRng.Next);
        AssertInt(despawn.Ai2).IsEqual(60);
        AssertBool(despawn.Despawned).IsTrue();
        AssertBool(despawn.LightComputed).IsTrue();
        AssertInt(despawn.LocalAi0).IsEqual(10);
        AssertInt(despawn.LocalAi1).IsEqual(10);

        // Invalid target: flag true but num4 stays 50 (not Hallow override),
        // so ai2 clamps at 50 and never hits despawn 60; opacity 2/7 and
        // immune true.
        var invalid = State(ai2: 49, scale: 1f, localAi0: 10, localAi1: 10);
        invalid = AmbientCritter.StepAi065State(invalid, 661,
            Ctx(targetValid: false, targetDistance: 999f), noRng.Next);
        AssertInt(invalid.Ai2).IsEqual(50);
        AssertBool(invalid.Despawned).IsFalse();
        AssertFloat(invalid.Opacity).IsEqualApprox(2f / 7f, 0.00001f);
        AssertBool(invalid.DontTakeDamage).IsTrue();

        // Remix world suppresses ZoneHallow->num4=60 promotion; valid target
        // in Hallow distance >=300 still fades with default num4=50.
        var remix = State(ai2: 0, scale: 1f, localAi0: 10, localAi1: 10);
        remix = AmbientCritter.StepAi065State(remix, 661,
            Ctx(targetInHallow: true, targetDistance: 400f, remixWorld: true),
            noRng.Next);
        AssertInt(remix.Ai2).IsEqual(1);
        AssertBool(remix.Despawned).IsFalse();
    }
}
