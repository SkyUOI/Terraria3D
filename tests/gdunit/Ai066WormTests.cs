using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI066-WORMS: pure vanilla AI_066 ground crawler timers, speeds,
/// EnchantedNightcrawler glow and TruffleWorm Digger transformation.
/// </summary>
[TestSuite]
public partial class Ai066WormTests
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

    private static AmbientCritter.Ai066State State(
        float ai0 = 1f, int ai1 = 0, int localAi1 = 100, int direction = 1,
        float vx = 0f, float vy = 0f, bool collideX = false,
        float posX = 100f, float posY = 100f)
    {
        return new AmbientCritter.Ai066State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi1 = localAi1,
            Direction = direction,
            SpriteDirection = direction,
            VelocityXPx = vx,
            VelocityYPx = vy,
            CollideX = collideX,
        };
    }

    private static AmbientCritter.Ai066Context Ctx(
        bool targetValid = true, float targetCenterX = 300f,
        float essScale = 1f, bool playerWithin160 = false)
    {
        return new AmbientCritter.Ai066Context
        {
            TargetValid = targetValid,
            TargetCenterXPx = targetCenterX,
            EssScale = essScale,
            PlayerWithin160Px = playerWithin160,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai066ProfilesAndConstantsMatchVanilla()
    {
        var types = new[]
        {
            "Worm", "TruffleWorm", "GoldWorm", "EnchantedNightcrawler",
            "Grubby", "Sluggy", "Buggy", "Maggot",
        };
        foreach (string type in types)
            AssertBool(AmbientCritter.IsAi066Type(type)).IsTrue();
        AssertBool(AmbientCritter.IsAi066Type("Firefly")).IsFalse();
        AssertBool(AmbientCritter.IsAi066Type("Rat")).IsFalse();
        AssertInt(AmbientCritter.Ai066NpcId("Worm")).IsEqual(357);
        AssertInt(AmbientCritter.Ai066NpcId("TruffleWorm")).IsEqual(374);
        AssertInt(AmbientCritter.Ai066NpcId("GoldWorm")).IsEqual(448);
        AssertInt(AmbientCritter.Ai066NpcId("EnchantedNightcrawler")).IsEqual(484);
        AssertInt(AmbientCritter.Ai066NpcId("Grubby")).IsEqual(485);
        AssertInt(AmbientCritter.Ai066NpcId("Sluggy")).IsEqual(486);
        AssertInt(AmbientCritter.Ai066NpcId("Buggy")).IsEqual(487);
        AssertInt(AmbientCritter.Ai066NpcId("Maggot")).IsEqual(606);
        AssertFloat(AmbientCritter.Ai066WidthPx(357)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai066HeightPx(357)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai066WidthPx(374)).IsEqual(20f);
        AssertFloat(AmbientCritter.Ai066HeightPx(374)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai066WidthPx(606)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai066HeightPx(606)).IsEqual(4f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(357)).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(374)).IsEqual(0.6f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(448)).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(484)).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(485)).IsEqual(0.25f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(486)).IsEqual(0.325f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(487)).IsEqual(0.4f);
        AssertFloat(AmbientCritter.Ai066SpeedPx(606)).IsEqual(0.2f);
        AssertFloat(AmbientCritter.Ai066GravityPxPerTickSq).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai066MaxFallPx).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai066EssScaleDefault).IsEqual(1f);
        AssertFloat(AmbientCritter.Ai066TruffleTransformDistancePx).IsEqual(160f);
        AssertInt(AmbientCritter.Ai066TruffleTransformTicks).IsEqual(90);
        AssertFloat(AmbientCritter.Ai066TruffleTransformShiftPx).IsEqual(16f);
        AssertInt(AmbientCritter.Ai066TruffleDiggerNpcId).IsEqual(375);
        var initial = AmbientCritter.InitialAi066State(12f, 34f);
        AssertFloat(initial.Ai0).IsEqual(0f);
        AssertInt(initial.Direction).IsEqual(0);
        AssertInt(initial.LocalAi1).IsEqual(0);
        AssertFloat(initial.PositionXPx).IsEqual(12f);
        AssertFloat(initial.PositionYPx).IsEqual(34f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai066GroundedTimersAndDirectionSelectionMatchVanilla()
    {
        // First grounded tick with ai0=0: velocity.X=0, localAI1 -1 <=0 ->
        // ai0=1 and Next(600,1800); direction stays 0 until next active tick.
        var state = AmbientCritter.InitialAi066State(100f, 100f);
        var rng = new ScriptedRng(1000);
        state = AmbientCritter.StepAi066State(state, 357,
            Ctx(targetCenterX: 300f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(1);
        AssertInt(rng.Ranges[0].Min).IsEqual(600);
        AssertInt(rng.Ranges[0].MaxExclusive).IsEqual(1800);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertInt(state.LocalAi1).IsEqual(1000);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertInt(state.Direction).IsEqual(0);

        // Next active grounded tick: direction 0 calls TargetClosest toward
        // player X (right) and moves 0.2 px/tick.
        var noRng = new ScriptedRng();
        state = AmbientCritter.StepAi066State(state, 357,
            Ctx(targetCenterX: 300f), noRng.Next);
        AssertInt(noRng.Ranges.Count).IsEqual(0);
        AssertInt(state.Direction).IsEqual(1);
        AssertFloat(state.VelocityXPx).IsEqual(0.2f);
        AssertInt(state.LocalAi1).IsEqual(999);
        AssertFloat(state.Ai0).IsEqual(1f);

        // Player left of the worm selects direction -1.
        var left = State(ai0: 1f, localAi1: 100, direction: 0);
        left = AmbientCritter.StepAi066State(left, 357,
            Ctx(targetCenterX: 50f), noRng.Next);
        AssertInt(left.Direction).IsEqual(-1);
        AssertFloat(left.VelocityXPx).IsEqual(-0.2f);

        // collideX flips direction before applying speed; flag is consumed.
        var hit = State(ai0: 1f, localAi1: 100, direction: 1,
            collideX: true);
        hit = AmbientCritter.StepAi066State(hit, 357, Ctx(),
            noRng.Next);
        AssertInt(hit.Direction).IsEqual(-1);
        AssertFloat(hit.VelocityXPx).IsEqual(-0.2f);
        AssertBool(hit.CollideX).IsFalse();

        // Active -> rest toggle: movement is computed from old ai0=1 first,
        // then ai0=0 and LocalAi1 Next(300,900).
        var toggleOff = State(ai0: 1f, localAi1: 1, direction: 1);
        var rngOff = new ScriptedRng(500);
        toggleOff = AmbientCritter.StepAi066State(toggleOff, 357, Ctx(),
            rngOff.Next);
        AssertFloat(toggleOff.VelocityXPx).IsEqual(0.2f);
        AssertFloat(toggleOff.Ai0).IsEqual(0f);
        AssertInt(toggleOff.LocalAi1).IsEqual(500);
        AssertInt(rngOff.Ranges.Count).IsEqual(1);
        AssertInt(rngOff.Ranges[0].Min).IsEqual(300);
        AssertInt(rngOff.Ranges[0].MaxExclusive).IsEqual(900);

        // While resting ai0=0 stops velocity.X and still drains LocalAi1
        // without consuming RNG until it reaches zero.
        toggleOff = AmbientCritter.StepAi066State(toggleOff, 357, Ctx(),
            noRng.Next);
        AssertFloat(toggleOff.VelocityXPx).IsEqual(0f);
        AssertInt(toggleOff.LocalAi1).IsEqual(499);
        AssertFloat(toggleOff.Ai0).IsEqual(0f);

        // Rest -> active toggle: old ai0=0 forces vx=0, then activates with
        // Next(600,1800).
        var toggleOn = State(ai0: 0f, localAi1: 1, direction: 1);
        var rngOn = new ScriptedRng(700);
        toggleOn = AmbientCritter.StepAi066State(toggleOn, 357, Ctx(),
            rngOn.Next);
        AssertFloat(toggleOn.VelocityXPx).IsEqual(0f);
        AssertFloat(toggleOn.Ai0).IsEqual(1f);
        AssertInt(toggleOn.LocalAi1).IsEqual(700);
        AssertInt(rngOn.Ranges.Count).IsEqual(1);
        AssertInt(rngOn.Ranges[0].Min).IsEqual(600);
        AssertInt(rngOn.Ranges[0].MaxExclusive).IsEqual(1800);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai066SpeedsAndAirborneBranchMatchVanilla()
    {
        var noRng = new ScriptedRng();
        (int Npc, float Speed)[] expectations =
        [
            (357, 0.2f), (374, 0.6f), (448, 0.2f), (484, 0.2f),
            (485, 0.25f), (486, 0.325f), (487, 0.4f), (606, 0.2f),
        ];
        foreach (var (npc, speed) in expectations)
        {
            var state = State(ai0: 1f, localAi1: 100, direction: 1);
            var rng = npc == 484 ? new ScriptedRng(100) : noRng;
            state = AmbientCritter.StepAi066State(state, npc, Ctx(),
                rng.Next);
            AssertFloat(state.VelocityXPx).IsEqual(speed);
        }

        // Airborne (velocity.Y != 0): timer/ai0/velocity do not change;
        // direction==0 is derived from velocity.X sign, else preserved.
        var airLeft = State(ai0: 1f, localAi1: 50, direction: 0,
            vx: -0.35f, vy: 2f);
        airLeft = AmbientCritter.StepAi066State(airLeft, 357, Ctx(),
            noRng.Next);
        AssertInt(airLeft.Direction).IsEqual(-1);
        AssertFloat(airLeft.VelocityXPx).IsEqual(-0.35f);
        AssertInt(airLeft.LocalAi1).IsEqual(50);
        AssertFloat(airLeft.Ai0).IsEqual(1f);

        var airRight = State(ai0: 1f, localAi1: 50, direction: 0,
            vx: 0.5f, vy: 1f);
        airRight = AmbientCritter.StepAi066State(airRight, 357, Ctx(),
            noRng.Next);
        AssertInt(airRight.Direction).IsEqual(1);

        var airPreserve = State(ai0: 1f, localAi1: 50, direction: 1,
            vx: -0.5f, vy: 1f);
        airPreserve = AmbientCritter.StepAi066State(airPreserve, 357, Ctx(),
            noRng.Next);
        AssertInt(airPreserve.Direction).IsEqual(1);

        AssertFloat(AmbientCritter.Ai066ApplyGravity(0f)).IsEqual(0.3f);
        AssertFloat(AmbientCritter.Ai066ApplyGravity(5f)).IsEqual(5.3f);
        AssertFloat(AmbientCritter.Ai066ApplyGravity(9.8f)).IsEqual(10f);
        AssertFloat(AmbientCritter.Ai066ApplyGravity(12f)).IsEqual(10f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai066EnchantedNightcrawlerLightMatchesVanilla()
    {
        var state = State(ai0: 0f, localAi1: 100, direction: 1);
        var rng = new ScriptedRng(100);
        state = AmbientCritter.StepAi066State(state, 484,
            Ctx(essScale: 1f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(1);
        AssertInt(rng.Ranges[0].Min).IsEqual(90);
        AssertInt(rng.Ranges[0].MaxExclusive).IsEqual(111);
        // factor = 100*.01 * (1 + .5)/2 = .75
        AssertBool(state.LightComputed).IsTrue();
        AssertFloat(state.LightR).IsEqualApprox(0.225f, 0.00001f);
        AssertFloat(state.LightG).IsEqualApprox(0.075f, 0.00001f);
        AssertFloat(state.LightB).IsEqualApprox(0.1875f, 0.00001f);

        // essScale .5 -> factor = 1 * (0.5 + 0.5)/2 = .5
        var dim = State(ai0: 0f, localAi1: 100, direction: 1);
        var rng2 = new ScriptedRng(100);
        dim = AmbientCritter.StepAi066State(dim, 484,
            Ctx(essScale: 0.5f), rng2.Next);
        AssertFloat(dim.LightR).IsEqualApprox(0.15f, 0.00001f);
        AssertFloat(dim.LightG).IsEqualApprox(0.05f, 0.00001f);
        AssertFloat(dim.LightB).IsEqualApprox(0.125f, 0.00001f);

        // Light still emits while airborne; RNG precedes no grounded timer.
        var air = State(ai0: 1f, localAi1: 50, direction: 1,
            vx: 0f, vy: 1f);
        var rng3 = new ScriptedRng(110);
        air = AmbientCritter.StepAi066State(air, 484,
            Ctx(essScale: 1f), rng3.Next);
        AssertBool(air.LightComputed).IsTrue();
        AssertFloat(air.LightR).IsEqualApprox(0.2475f, 0.00001f);
        AssertFloat(air.LightG).IsEqualApprox(0.0825f, 0.00001f);
        AssertFloat(air.LightB).IsEqualApprox(0.20625f, 0.00001f);

        // Other worm types never emit light.
        var worm = State(ai0: 0f, localAi1: 100, direction: 1);
        worm = AmbientCritter.StepAi066State(worm, 357, Ctx(),
            new ScriptedRng().Next);
        AssertBool(worm.LightComputed).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai066TruffleWormTransformCounterAndShiftMatchVanilla()
    {
        var noRng = new ScriptedRng();
        // Within 160 px: ai1 89 -> 90 and transform true; position.Y += 16.
        var near = State(ai0: 1f, ai1: 89, localAi1: 50, direction: 1,
            vy: 1f, posY: 100f);
        near = AmbientCritter.StepAi066State(near, 374, Ctx(
            playerWithin160: true), noRng.Next);
        AssertInt(near.Ai1).IsEqual(90);
        AssertBool(near.TransformsToTruffleDigger).IsTrue();
        AssertFloat(near.PositionYPx).IsEqual(116f);
        AssertInt(near.SpriteDirection).IsEqual(1);

        // ai1 already 90 transforms even when player is outside 160 px.
        var already = State(ai0: 1f, ai1: 90, localAi1: 50, direction: -1,
            vy: 1f, posY: 100f);
        already = AmbientCritter.StepAi066State(already, 374, Ctx(
            playerWithin160: false), noRng.Next);
        AssertInt(already.Ai1).IsEqual(90);
        AssertBool(already.TransformsToTruffleDigger).IsTrue();
        AssertFloat(already.PositionYPx).IsEqual(116f);
        AssertInt(already.SpriteDirection).IsEqual(-1);

        // Outside 160 px at ai1=89 does not increment or transform.
        var far = State(ai0: 1f, ai1: 89, localAi1: 50, direction: 1,
            vy: 1f, posY: 100f);
        far = AmbientCritter.StepAi066State(far, 374, Ctx(
            playerWithin160: false), noRng.Next);
        AssertInt(far.Ai1).IsEqual(89);
        AssertBool(far.TransformsToTruffleDigger).IsFalse();
        AssertFloat(far.PositionYPx).IsEqual(100f);

        // Non-374 types ignore playerWithin160 and never transform.
        var other = State(ai0: 1f, ai1: 89, localAi1: 50, direction: 1,
            vy: 1f);
        other = AmbientCritter.StepAi066State(other, 357, Ctx(
            playerWithin160: true), noRng.Next);
        AssertInt(other.Ai1).IsEqual(89);
        AssertBool(other.TransformsToTruffleDigger).IsFalse();
    }
}
