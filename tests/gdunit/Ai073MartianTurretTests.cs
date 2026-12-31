using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI073-MARTIAN-TURRET: pure vanilla Tesla Turret 387 deploy fade,
/// invulnerability/light, attack timer, just-hit reset and six-call spread.
/// </summary>
[TestSuite]
public partial class Ai073MartianTurretTests
{
    private sealed class Scripted
    {
        private readonly Queue<int> _values;
        public List<(int Min, int MaxExclusive)> Ranges { get; } = [];
        public Scripted(params int[] values) => _values = new Queue<int>(values);
        public int Next(int min, int maxExclusive)
        {
            Ranges.Add((min, maxExclusive));
            return _values.Count > 0 ? _values.Dequeue() : min;
        }
    }

    private static MartianEnemy.Ai073State State(
        float ai0 = 0f, float ai1 = 0f, int direction = 1,
        float vx = 0f, bool justHit = false, float posX = 100f,
        float posY = 100f)
    {
        return new MartianEnemy.Ai073State
        {
            PositionXPx = posX,
            PositionYPx = posY,
            Ai0 = ai0,
            Ai1 = ai1,
            Direction = direction,
            SpriteDirection = direction,
            VelocityXPx = vx,
            JustHit = justHit,
        };
    }

    private static MartianEnemy.Ai073Context Ctx(
        bool activeAlive = true, bool inBounds = true,
        float targetX = 300f, float targetY = 190f)
    {
        return new MartianEnemy.Ai073Context
        {
            TargetActiveAlive = activeAlive,
            TargetInFiringBounds = inBounds,
            TargetCenterXPx = targetX,
            TargetCenterYPx = targetY,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai073ProfilesBoundsAndConstantsMatchVanilla()
    {
        AssertFloat(MartianEnemy.Ai073Pixel).IsEqual(0.03125f);
        AssertFloat(MartianEnemy.Ai073VelocityDamp).IsEqual(0.93f);
        AssertFloat(MartianEnemy.Ai073VelocityStopPx).IsEqual(0.1f);
        AssertFloat(MartianEnemy.Ai073FiringHalfWidthPx).IsEqual(910f);
        AssertFloat(MartianEnemy.Ai073FiringHalfHeightPx).IsEqual(550f);
        AssertInt(MartianEnemy.Ai073DeployTicks).IsEqual(120);
        AssertInt(MartianEnemy.Ai073FadeStartTick).IsEqual(60);
        AssertFloat(MartianEnemy.Ai073LightR).IsEqual(0.1f);
        AssertFloat(MartianEnemy.Ai073LightG).IsEqual(0.5f);
        AssertFloat(MartianEnemy.Ai073LightB).IsEqual(0.7f);
        AssertInt(MartianEnemy.Ai073AttackMax).IsEqual(60);
        AssertInt(MartianEnemy.Ai073AttackReset).IsEqual(-120);
        AssertInt(MartianEnemy.Ai073JustHitReset).IsEqual(-30);
        AssertFloat(MartianEnemy.Ai073ShotSpeedPx).IsEqual(14f);
        AssertInt(MartianEnemy.Ai073NormalDamage).IsEqual(35);
        AssertFloat(MartianEnemy.Ai073ExpertDamageMultiplier).IsEqual(0.8f);
        AssertInt(MartianEnemy.Ai073DustId).IsEqual(226);
        AssertFloat(MartianEnemy.Ai073MuzzleUpPx).IsEqual(10f);
        AssertBool(MartianEnemy.Ai073InFiringBounds(100f, 100f, 1010f, 650f)).IsTrue();
        AssertBool(MartianEnemy.Ai073InFiringBounds(100f, 100f, -810f, -450f)).IsTrue();
        AssertBool(MartianEnemy.Ai073InFiringBounds(100f, 100f, 1011f, 100f)).IsFalse();
        AssertBool(MartianEnemy.Ai073InFiringBounds(100f, 100f, 100f, 651f)).IsFalse();
        var initial = MartianEnemy.InitialAi073State(10f, 20f);
        AssertFloat(initial.Ai0).IsEqual(0f);
        AssertFloat(initial.Ai1).IsEqual(0f);
        AssertInt(initial.Direction).IsEqual(1);
        AssertBool(initial.Invulnerable).IsTrue();
        AssertBool(initial.ShotRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai073DeployAlphaFadeLightSpinAndInvulnerabilityMatchVanilla()
    {
        var noRng = new Scripted();
        var state = State(ai0: 55f, ai1: 0f, vx: 1f, justHit: true);
        state = MartianEnemy.StepAi073State(state, Ctx(inBounds: false),
            noRng.Next);
        AssertInt(noRng.Ranges.Count).IsEqual(0);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.Alpha).IsEqual(255f);
        AssertBool(state.Invulnerable).IsTrue();
        AssertFloat(state.ChargeProgress).IsEqualApprox(1f / 60f, 0.00001f);
        AssertFloat(state.LightFactor).IsEqualApprox(1f / 60f, 0.00001f);
        AssertFloat(state.SpinAngle).IsEqualApprox(
            1f / 60f * 1.5f * (MathF.PI * 2f), 0.00001f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(0.93f, 0.00001f);
        AssertFloat(state.Ai0).IsEqual(55f);
        AssertBool(state.JustHit).IsFalse();
        AssertBool(state.ShotRequested).IsFalse();

        // Ticks 2..60 (59 more): alpha 255, light/spin progress 1.0.
        for (int i = 0; i < 59; i++)
            state = MartianEnemy.StepAi073State(state, Ctx(),
                noRng.Next);
        AssertFloat(state.Ai1).IsEqual(60f);
        AssertFloat(state.Alpha).IsEqual(255f);
        AssertFloat(state.LightFactor).IsEqual(1f);
        AssertFloat(state.ChargeProgress).IsEqual(1f);
        AssertFloat(state.SpinAngle).IsEqualApprox(1.5f * (MathF.PI * 2f), 0.00001f);
        AssertBool(state.Invulnerable).IsTrue();
        AssertFloat(state.Ai0).IsEqual(55f);

        // Tick 61: alpha (int)((1 - 1/60)*255) = 250, light factor 61/60.
        state = MartianEnemy.StepAi073State(state, Ctx(), noRng.Next);
        AssertFloat(state.Ai1).IsEqual(61f);
        AssertFloat(state.Alpha).IsEqual(250f);
        AssertFloat(state.LightFactor).IsEqualApprox(61f / 60f, 0.00001f);
        AssertFloat(state.ChargeProgress).IsEqualApprox(61f / 60f, 0.00001f);
        AssertBool(state.Invulnerable).IsTrue();

        // Ticks 62..120: at 120 alpha=0, light factor 2, still invulnerable
        // and early-returned before attack timer.
        for (int i = 0; i < 59; i++)
            state = MartianEnemy.StepAi073State(state, Ctx(),
                noRng.Next);
        AssertFloat(state.Ai1).IsEqual(120f);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertFloat(state.LightFactor).IsEqual(2f);
        AssertFloat(state.ChargeProgress).IsEqual(2f);
        AssertBool(state.Invulnerable).IsTrue();
        AssertFloat(state.Ai0).IsEqual(55f);
        AssertBool(state.ShotRequested).IsFalse();

        // Tick 121: ai1 120->121, vulnerable, alpha 0, full light, attack
        // timer increments 55->56 (target in bounds).
        state = MartianEnemy.StepAi073State(state, Ctx(inBounds: true),
            noRng.Next);
        AssertFloat(state.Ai1).IsEqual(121f);
        AssertBool(state.Invulnerable).IsFalse();
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertFloat(state.LightFactor).IsEqual(1f);
        AssertFloat(state.Ai0).IsEqual(56f);
        AssertBool(state.ShotRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai073AttackCooldownFireSpreadJustHitAndDampingMatchVanilla()
    {
        var noRng = new Scripted();
        // ai0==0 with target out of bounds/dead sets -120 then increments to
        // -119 on the same tick.
        var outOfBounds = State(ai0: 0f, ai1: 121f);
        outOfBounds = MartianEnemy.StepAi073State(outOfBounds,
            Ctx(inBounds: false), noRng.Next);
        AssertFloat(outOfBounds.Ai0).IsEqual(-119f);
        var deadTarget = State(ai0: 0f, ai1: 121f);
        deadTarget = MartianEnemy.StepAi073State(deadTarget,
            Ctx(activeAlive: false, inBounds: true), noRng.Next);
        AssertFloat(deadTarget.Ai0).IsEqual(-119f);
        // Next tick with target in range does not reset (ai0 != 0), just +1.
        outOfBounds = MartianEnemy.StepAi073State(outOfBounds,
            Ctx(inBounds: true), noRng.Next);
        AssertFloat(outOfBounds.Ai0).IsEqual(-118f);

        // ai0 59->60 fires with six vanilla RNG calls and resets to -120.
        // Position (100,100), muzzle (100,90), target (300,190):
        // aim=(200,100) + (10,-20) = (210,80), * (1.0, 1.2) = (210,96).
        // len=sqrt(53316)=230.902..., dir=(.909477,.415764), speed 14.
        var fire = State(ai0: 59f, ai1: 121f);
        var rng = new Scripted(10, -20, 100, 120);
        fire = MartianEnemy.StepAi073State(fire,
            Ctx(targetX: 300f, targetY: 190f), rng.Next);
        AssertInt(rng.Ranges.Count).IsEqual(4);
        AssertInt(rng.Ranges[0].Min).IsEqual(-100);
        AssertInt(rng.Ranges[0].MaxExclusive).IsEqual(101);
        AssertInt(rng.Ranges[1].Min).IsEqual(-100);
        AssertInt(rng.Ranges[1].MaxExclusive).IsEqual(101);
        AssertInt(rng.Ranges[2].Min).IsEqual(70);
        AssertInt(rng.Ranges[2].MaxExclusive).IsEqual(131);
        AssertInt(rng.Ranges[3].Min).IsEqual(70);
        AssertInt(rng.Ranges[3].MaxExclusive).IsEqual(131);
        float len = MathF.Sqrt(210f * 210f + 96f * 96f);
        AssertBool(fire.ShotRequested).IsTrue();
        AssertFloat(fire.Ai0).IsEqual(-120f);
        AssertFloat(fire.ShotDirXPx).IsEqualApprox(210f / len, 0.00001f);
        AssertFloat(fire.ShotDirYPx).IsEqualApprox(96f / len, 0.00001f);
        AssertFloat(fire.ShotSpeedPx).IsEqual(14f);

        // Zero-length aim after spread: Normalize NaN fallback to screen up.
        var zeroAim = State(ai0: 59f, ai1: 121f, posX: 100f, posY: 100f);
        var rngZero = new Scripted(0, 0, 70, 70);
        zeroAim = MartianEnemy.StepAi073State(zeroAim,
            Ctx(targetX: 100f, targetY: 90f), rngZero.Next);
        AssertBool(zeroAim.ShotRequested).IsTrue();
        AssertFloat(zeroAim.ShotDirXPx).IsEqual(0f);
        AssertFloat(zeroAim.ShotDirYPx).IsEqual(-1f);
        AssertFloat(zeroAim.ShotSpeedPx).IsEqual(14f);

        // justHit resets ai0=-30 after the increment and suppresses a shot
        // that would otherwise happen at 59->60 on this tick.
        var hit = State(ai0: 59f, ai1: 121f, justHit: true);
        hit = MartianEnemy.StepAi073State(hit, Ctx(), noRng.Next);
        AssertFloat(hit.Ai0).IsEqual(-30f);
        AssertBool(hit.ShotRequested).IsFalse();
        AssertBool(hit.JustHit).IsFalse();
        var hitMid = State(ai0: 10f, ai1: 121f, justHit: true);
        hitMid = MartianEnemy.StepAi073State(hitMid, Ctx(), noRng.Next);
        AssertFloat(hitMid.Ai0).IsEqual(-30f);

        // velocity.X damp .93 with dead-zone .1 on every tick including deploy.
        var v1 = State(ai0: 0f, ai1: 121f, vx: 1f);
        v1 = MartianEnemy.StepAi073State(v1, Ctx(), noRng.Next);
        AssertFloat(v1.VelocityXPx).IsEqualApprox(0.93f, 0.00001f);
        var smallPos = State(ai0: 0f, ai1: 121f, vx: 0.05f);
        smallPos = MartianEnemy.StepAi073State(smallPos, Ctx(), noRng.Next);
        AssertFloat(smallPos.VelocityXPx).IsEqual(0f);
        var smallNeg = State(ai0: 0f, ai1: 121f, vx: -0.05f);
        smallNeg = MartianEnemy.StepAi073State(smallNeg, Ctx(), noRng.Next);
        AssertFloat(smallNeg.VelocityXPx).IsEqual(0f);
        var neg = State(ai0: 0f, ai1: 121f, vx: -1f);
        neg = MartianEnemy.StepAi073State(neg, Ctx(), noRng.Next);
        AssertFloat(neg.VelocityXPx).IsEqualApprox(-0.93f, 0.00001f);
    }
}
