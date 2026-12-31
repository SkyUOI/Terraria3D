using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-NURSE-HEAL: pure Nurse state 13 trigger/cycle and Projectile 584
/// AI_110 homing/heal/bounce behavior against NPC.cs 46349-46374, 46892-46908
/// and Projectile.cs 5626-5635, 15599-15665, 29273-29307.
/// </summary>
[TestSuite]
public partial class NurseHealAi007Tests
{
    private static int Next(int min, int maxExclusive) => min;

    // Non-zero social roll: fails every ""nextInt(0,N) == 0"" social/emote
    // trigger so the Nurse heal check is reached deterministically.
    private static int NextNoZeroRoll(int min, int maxExclusive) =>
        maxExclusive > min ? maxExclusive - 1 : min;

    private static int NextFrom(int[] values, ref int index,
        int min, int maxExclusive)
    {
        int value = index < values.Length ? values[index++] : min;
        return Math.Clamp(value, min, maxExclusive - 1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NurseTriggerAndState13CycleMatchVanilla()
    {
        var nurse = Ai007Town.ResolveProfile("Nurse");
        AssertInt(nurse.NpcId).IsEqual(18);
        var ctx = new Ai007Town.Context
        {
            SocialEnabled = true,
            NurseBreathPositive = true,
            NurseHealTargetAvailable = true,
            NurseHealTargetSlot = 0,
            NurseHealTargetDirection = -1,
        };
        var state = new Ai007Town.State
        {
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        // Social rolls all fail then nurse heal triggers with ai0=13, ai1=34,
        // ai2=slot, localAI3=0, facing target direction.
        var triggered = Ai007Town.Step(state, nurse, ctx, NextNoZeroRoll);
        AssertFloat(triggered.Ai0).IsEqual(13f);
        AssertFloat(triggered.Ai1).IsEqual(34f);
        AssertFloat(triggered.Ai2).IsEqual(0f);
        AssertFloat(triggered.LocalAi3).IsEqual(0f);
        AssertInt(triggered.Direction).IsEqual(-1);
        AssertBool(triggered.HealProjectileRequested).IsFalse();

        // State 13 tick 1: decel .8, ai1--, localAI3++, spawn request once.
        var s = new Ai007Town.State
        {
            Ai0 = 13f,
            Ai1 = 34f,
            Ai2 = 0f,
            LocalAi3 = 0f,
            Direction = -1,
            VelocityXPx = 1f,
            VelocityYPx = 0f,
        };
        var quietCtx = new Ai007Town.Context();
        s = Ai007Town.Step(s, nurse, quietCtx, Next);
        AssertFloat(s.Ai0).IsEqual(13f);
        AssertFloat(s.Ai1).IsEqual(33f);
        AssertFloat(s.LocalAi3).IsEqual(1f);
        AssertFloat(s.VelocityXPx).IsEqualApprox(0.8f, 0.0001f);
        AssertBool(s.HealProjectileRequested).IsTrue();
        AssertFloat(s.VelocityYPx).IsEqualApprox(0.3f, 0.0001f);
        s = Ai007Town.Step(s, nurse, quietCtx, Next);
        AssertBool(s.HealProjectileRequested).IsFalse();
        AssertFloat(s.LocalAi3).IsEqual(2f);

        // Run to timer end: resets ai0=0, ai1=10+Next(10), localAI3=5+Next(10).
        var values = new[] { 3, 4 };
        int index = 0;
        while (s.Ai0 == 13f)
            s = Ai007Town.Step(s, nurse, quietCtx,
                (min, max) => NextFrom(values, ref index, min, max));
        AssertFloat(s.Ai0).IsEqual(0f);
        AssertFloat(s.Ai1).IsEqual(13f);
        AssertFloat(s.LocalAi3).IsEqual(9f);
        AssertFloat(s.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HealProjectileAi110HomingHealAndBounceMatchVanilla()
    {
        var state = TownHealProjectile.InitialState(0f, 0f, 8f, 0f);
        AssertFloat(state.VelocityXPx).IsEqual(8f);
        AssertInt(state.Penetrate).IsEqual(3);
        // Far target: localAI1 initialized from speed; desired vec normalized*8,
        // Y=max(vecY,velY)+1=1; velocity lerps .04; center moves; rotation += vx*.05.
        var moved = TownHealProjectile.StepAiAndMove(state,
            new TownHealProjectile.StepTarget
            {
                Valid = true,
                CenterXPx = 100f,
                CenterYPx = 0f,
                Overlaps = false,
                MissingHealth = 30,
            });
        AssertBool(moved.Finished).IsFalse();
        AssertFloat(moved.SpeedPx).IsEqual(8f);
        AssertFloat(moved.VelocityXPx).IsEqualApprox(8f, 0.0001f);
        AssertFloat(moved.VelocityYPx).IsEqualApprox(0.04f, 0.0001f);
        AssertFloat(moved.CenterXPx).IsEqualApprox(8f, 0.0001f);
        AssertFloat(moved.CenterYPx).IsEqualApprox(0.04f, 0.0001f);
        AssertFloat(moved.Rotation).IsEqualApprox(0.4f, 0.0001f);

        // Target above: vecY negative clamped to current velocityY then +1.
        var stateUp = TownHealProjectile.InitialState(0f, 0f, 0f, 2f);
        stateUp.SpeedPx = 8f;
        var up = TownHealProjectile.StepAiAndMove(stateUp,
            new TownHealProjectile.StepTarget
            {
                Valid = true,
                CenterXPx = 0f,
                CenterYPx = -100f,
                Overlaps = false,
                MissingHealth = 10,
            });
        AssertFloat(up.VelocityYPx).IsEqualApprox(2.04f, 0.0001f);
        AssertFloat(up.CenterYPx).IsEqualApprox(2.04f, 0.0001f);

        // Within speed distance heals min(20, missing) and kills.
        var heal = TownHealProjectile.StepAiAndMove(
            TownHealProjectile.InitialState(0f, 0f, 8f, 0f),
            new TownHealProjectile.StepTarget
            {
                Valid = true,
                CenterXPx = 5f,
                CenterYPx = 0f,
                Overlaps = false,
                MissingHealth = 30,
            });
        AssertBool(heal.Finished).IsTrue();
        AssertBool(heal.Healed).IsTrue();
        AssertInt(heal.HealAmount).IsEqual(20);
        var smallHeal = TownHealProjectile.StepAiAndMove(
            TownHealProjectile.InitialState(0f, 0f, 8f, 0f),
            new TownHealProjectile.StepTarget
            {
                Valid = true,
                CenterXPx = 20f,
                CenterYPx = 0f,
                Overlaps = true,
                MissingHealth = 7,
            });
        AssertBool(smallHeal.Finished).IsTrue();
        AssertInt(smallHeal.HealAmount).IsEqual(7);
        var invalid = TownHealProjectile.StepAiAndMove(
            TownHealProjectile.InitialState(0f, 0f, 8f, 0f),
            new TownHealProjectile.StepTarget { Valid = false });
        AssertBool(invalid.Finished).IsTrue();
        AssertBool(invalid.Healed).IsFalse();

        // Type 584 bounce: both axes *-0.75, then vanilla nr17 =
        // lastVelocity.Length() / velocity.Length() divides the velocity
        // (last (8,6) len 10 -> (-6,-4.5) len 7.5 -> /(4/3) = (-4.5,-3.375));
        // penetrate decrements.
        var bounce = TownHealProjectile.InitialState(0f, 0f, 8f, 6f);
        bounce.PreMoveVelocityXPx = 8f;
        bounce.PreMoveVelocityYPx = 6f;
        bounce = TownHealProjectile.ApplyTileBounce(bounce, true, true);
        AssertBool(bounce.BouncedThisTick).IsTrue();
        AssertFloat(bounce.VelocityXPx).IsEqualApprox(-4.5f, 0.0001f);
        AssertFloat(bounce.VelocityYPx).IsEqualApprox(-3.375f, 0.0001f);
        AssertInt(bounce.Penetrate).IsEqual(2);
        // X-only bounce: last (8,0) -> (-6,0) rescaled by 6/8 -> (-4.5,0).
        var xOnly = TownHealProjectile.InitialState(0f, 0f, 8f, 0f);
        xOnly.PreMoveVelocityXPx = 8f;
        xOnly.PreMoveVelocityYPx = 0f;
        xOnly = TownHealProjectile.ApplyTileBounce(xOnly, true, false);
        AssertFloat(xOnly.VelocityXPx).IsEqualApprox(-4.5f, 0.0001f);
        AssertFloat(xOnly.VelocityYPx).IsEqualApprox(0f, 0.0001f);
        AssertInt(xOnly.Penetrate).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HealProjectileLifetimeExpires()
    {
        var state = TownHealProjectile.InitialState(0f, 0f, 0f, 0f);
        state.Ticks = TownHealProjectile.LifetimeTicks;
        var expired = TownHealProjectile.StepAiAndMove(state,
            new TownHealProjectile.StepTarget
            {
                Valid = true,
                CenterXPx = 100f,
                CenterYPx = 0f,
                MissingHealth = 10,
            });
        AssertBool(expired.Finished).IsTrue();
        AssertBool(expired.Healed).IsFalse();
    }
}
