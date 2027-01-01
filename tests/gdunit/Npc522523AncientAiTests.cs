using System;
using GdUnit4;
using Godot;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI100-AI101-ANCIENT-LIGHT-DOOM: pure vanilla 1.4.6.2 simulation for
/// Ancient Light 522 AI_100 and Ancient Doom 523 AI_101.
/// </summary>
[TestSuite]
public partial class Npc522523AncientAiTests
{
    private static BossHazardProjectile.Npc522State LightState(
        float ai0 = 0f, float ai1 = 0.01f, float ai2 = 5f, float ai3 = -3f) =>
        new()
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi0 = 0f,
            Alpha = 0f,
            VelocityXPx = ai2,
            VelocityYScreenPx = ai3,
        };

    private static BossHazardProjectile.Npc523OwnerContext DoomCtx(
        bool active, bool cultist, float lifeFraction) => new()
        {
            OwnerActive = active,
            OwnerIsLunaticCultist = cultist,
            OwnerLifeFraction = lifeFraction,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void AncientLight522InitSpinDragAndStopMatchVanilla()
    {
        var state = LightState();
        state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertBool(state.InitialDust).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(1f);
        AssertFloat(state.VelocityXPx).IsEqual(5f);
        AssertFloat(state.VelocityYScreenPx).IsEqual(-3f);
        AssertFloat(state.Rotation).IsEqualApprox(
            MathF.Atan2(-3f, 5f) - MathF.PI / 2f, 0.0001f);

        // 59 more ticks reach ai[0] == 60 without spinning or drag.
        for (int i = 0; i < 59; i++)
            state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(60f);
        AssertFloat(state.VelocityXPx).IsEqual(5f);
        AssertFloat(state.VelocityYScreenPx).IsEqual(-3f);

        // Tick 61 starts velocity.RotatedBy(ai[1]).
        state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(61f);
        float c = MathF.Cos(0.01f);
        float s = MathF.Sin(0.01f);
        AssertFloat(state.VelocityXPx).IsEqualApprox(5f * c + 3f * s, 0.0001f);
        AssertFloat(state.VelocityYScreenPx).IsEqualApprox(5f * s - 3f * c, 0.0001f);

        // Advance to tick 121: rotation plus *0.98 drag.
        for (int i = 0; i < 60; i++)
            state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(121f);
        // One more tick is enough to assert drag relative to pure rotation.
        var before = state;
        state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(122f);
        float prevLen = MathF.Sqrt(before.VelocityXPx * before.VelocityXPx +
            before.VelocityYScreenPx * before.VelocityYScreenPx);
        float len = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
            state.VelocityYScreenPx * state.VelocityYScreenPx);
        AssertFloat(len).IsEqualApprox(prevLen * 0.98f, 0.0001f);

        // Set a tiny speed while ai[0]>=0: next tick sets velocity zero,
        // following tick starts ai[0] = -1, and 5 fade ticks finish.
        state = LightState(ai0: 130f, ai1: 0f, ai2: 0.1f, ai3: 0.1f);
        state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.VelocityYScreenPx).IsEqual(0f);
        AssertBool(state.Finished).IsFalse();
        state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(-1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        for (int i = 0; i < 4; i++)
        {
            state = BossHazardProjectile.StepNpc522State(state);
            AssertBool(state.Finished).IsFalse();
        }
        state = BossHazardProjectile.StepNpc522State(state);
        AssertBool(state.Finished).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AncientLight522ZeroVerticalVelocityTriggersFiveTickFade()
    {
        var state = LightState(ai0: 0f, ai1: 0.2f, ai2: 4f, ai3: 0f);
        AssertBool(BossHazardProjectile.Npc522StartsFade(state)).IsTrue();
        state = BossHazardProjectile.StepNpc522State(state);
        AssertFloat(state.Ai0).IsEqual(-1f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertBool(state.InitialDust).IsFalse();
        AssertBool(state.Finished).IsFalse();
        for (int i = 0; i < 5; i++)
            state = BossHazardProjectile.StepNpc522State(state);
        AssertBool(state.Finished).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AncientDoom523OwnerThresholdsGrowthAndVolleyMatchVanilla()
    {
        var state = new BossHazardProjectile.Npc523State();
        state = BossHazardProjectile.StepNpc523State(state,
            DoomCtx(active: true, cultist: true, lifeFraction: 1f));
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.Scale).IsEqualApprox(1f / 120f, 0.0001f);
        AssertFloat(state.Alpha).IsEqualApprox(255f - 255f / 120f, 0.0001f);
        AssertFloat(state.LocalAi0).IsEqualApprox(MathF.PI / 60f, 0.0001f);
        AssertFloat(state.LocalAi1).IsEqualApprox(
            0.25f + MathF.Cos(MathF.PI * 2f / 60f) * 0.25f, 0.0001f);
        AssertBool(state.Finished).IsFalse();
        AssertBool(state.SpawnProjectiles).IsFalse();

        // Below half life: ai[1] += 2.
        state = BossHazardProjectile.StepNpc523State(
            new BossHazardProjectile.Npc523State(),
            DoomCtx(active: true, cultist: true, lifeFraction: 0.49f));
        AssertFloat(state.Ai1).IsEqual(2f);
        // Below quarter: ai[1] += 3.
        state = BossHazardProjectile.StepNpc523State(
            new BossHazardProjectile.Npc523State(),
            DoomCtx(active: true, cultist: true, lifeFraction: 0.24f));
        AssertFloat(state.Ai1).IsEqual(3f);

        // Scale/alpha clamp at 120 ticks.
        state = new BossHazardProjectile.Npc523State { Ai1 = 119f };
        state = BossHazardProjectile.StepNpc523State(state,
            DoomCtx(active: true, cultist: true, lifeFraction: 1f));
        AssertFloat(state.Scale).IsEqual(1f);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertBool(state.Finished).IsFalse();

        // At ai[1] >= 420: spawn 4 Projectile 593 and finish.
        state = new BossHazardProjectile.Npc523State { Ai1 = 419f };
        state = BossHazardProjectile.StepNpc523State(state,
            DoomCtx(active: true, cultist: true, lifeFraction: 1f));
        AssertFloat(state.Ai1).IsEqual(420f);
        AssertBool(state.SpawnProjectiles).IsTrue();
        AssertBool(state.Finished).IsTrue();
        AssertFloat(state.Scale).IsEqual(1f);
        AssertFloat(state.Alpha).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AncientDoom523InvalidOrNonCultistOwnerVanishes()
    {
        var inactive = BossHazardProjectile.StepNpc523State(
            new BossHazardProjectile.Npc523State(),
            DoomCtx(active: false, cultist: true, lifeFraction: 0.49f));
        AssertFloat(inactive.Ai1).IsEqual(2f);
        AssertBool(inactive.Finished).IsTrue();
        AssertBool(inactive.SpawnProjectiles).IsFalse();

        var nonCultist = BossHazardProjectile.StepNpc523State(
            new BossHazardProjectile.Npc523State(),
            DoomCtx(active: true, cultist: false, lifeFraction: 0.1f));
        AssertFloat(nonCultist.Ai1).IsEqual(1f);
        AssertBool(nonCultist.Finished).IsTrue();
        AssertBool(nonCultist.SpawnProjectiles).IsFalse();
    }
}
