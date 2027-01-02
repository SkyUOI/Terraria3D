using System;
using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI039-TORTOISE-SHELLY-CHARGE: pure vanilla AI_039 state machine tests
/// for Giant Tortoise (153), Ice Tortoise (154), Giant Shelly (496/497).
/// </summary>
[TestSuite]
public partial class TortoiseShellAiTests
{
    private static Enemy.TortoiseState Step(Enemy.TortoiseState state, Vector3 toTargetPx,
        bool isShelly = false, bool canHit = true, bool wet = false, bool expert = false,
        bool justHit = false, bool wallHit = false, bool cliffAhead = false,
        bool grounded = true, bool overlapPlayer = false) =>
        Enemy.StepTortoiseState(state, toTargetPx, isShelly, canHit, wet, expert,
            justHit, wallHit, cliffAhead, grounded, overlapPlayer);

    [TestCase]
    [RequireGodotRuntime]
    public void ChargeRollDamageAndDifficultyKnockbackMatchVanilla()
    {
        // Giant Tortoise 153 / Ice Tortoise 154 defDamage 80/55: x2 normal,
        // x1.8 (normal*0.9) in Expert/Master/Legendary.
        AssertInt(Enemy.TortoiseChargeContactDamage(80, false, false)).IsEqual(160);
        AssertInt(Enemy.TortoiseChargeContactDamage(80, false, true)).IsEqual(144);
        AssertInt(Enemy.TortoiseChargeContactDamage(55, false, false)).IsEqual(110);
        AssertInt(Enemy.TortoiseChargeContactDamage(55, false, true)).IsEqual(99);
        // Giant Shelly 496/497 defDamage 16: num616 = 1.5 (not 2), x0.9 Expert.
        AssertInt(Enemy.TortoiseChargeContactDamage(16, true, false)).IsEqual(24);
        AssertInt(Enemy.TortoiseChargeContactDamage(16, true, true)).IsEqual(21);
        // Solar Sroller 417 state 6 roll: 1.8x classic, 1.4x Expert+.
        AssertInt(Enemy.TortoiseRollContactDamage(80, false)).IsEqual(144);
        AssertInt(Enemy.TortoiseRollContactDamage(80, true)).IsEqual(112);
        // GetKnockbackMultiplier_ScaledByDifficulty: Journey/Classic x1,
        // Expert x0.9, Master/Legendary x0.8.
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.3f, "Classic"))
            .IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.3f, "Journey"))
            .IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.3f, "Expert"))
            .IsEqualApprox(0.27f, 0.0001f);
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.3f, "Master"))
            .IsEqualApprox(0.24f, 0.0001f);
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.75f, "Classic"))
            .IsEqualApprox(0.75f, 0.0001f);
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.75f, "Expert"))
            .IsEqualApprox(0.675f, 0.0001f);
        AssertFloat(Enemy.TortoiseScaledKnockbackResist(0.75f, "Legendary"))
            .IsEqualApprox(0.6f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WalkSpeedsShellyWetAndDirectionReverse()
    {
        // Giant Tortoise inside 400 px: max 1 px/tick, .07 accel, 0.3 gravity.
        var tortoise = new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Grounded = true,
        };
        for (int i = 0; i < 20; i++)
        {
            tortoise = Step(tortoise, new Vector3(300f, 0f, 0f));
            tortoise.VelocityPx = new Vector3(tortoise.VelocityPx.X, 0f, tortoise.VelocityPx.Z);
        }
        AssertFloat(tortoise.VelocityPx.X).IsEqualApprox(1f, 0.001f);
        AssertFloat(tortoise.Timer).IsEqual(100f); // (4 bonus + 1) * 20 ticks
        AssertInt(tortoise.FacingSign).IsEqual(1);
        // Gravity applied at end of each tick.
        var falling = Step(tortoise, new Vector3(300f, 0f, 0f), grounded: false);
        AssertFloat(falling.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);

        // Beyond 400 px: Tortoise accelerates to 1.5 px/tick.
        var far = new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Grounded = true,
        };
        for (int i = 0; i < 30; i++)
        {
            far = Step(far, new Vector3(500f, 0f, 0f), canHit: false);
            far.VelocityPx = new Vector3(far.VelocityPx.X, 0f, far.VelocityPx.Z);
        }
        AssertFloat(far.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);

        // Shelly: max 0.5 px/tick; +2 bonus under 600 px (and +4 over 600).
        var shelly = new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            Grounded = true,
        };
        for (int i = 0; i < 12; i++)
        {
            shelly = Step(shelly, new Vector3(300f, 0f, 0f), isShelly: true);
            shelly.VelocityPx = new Vector3(shelly.VelocityPx.X, 0f, shelly.VelocityPx.Z);
        }
        AssertFloat(shelly.VelocityPx.X).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(shelly.Timer).IsEqual(36f); // (2 bonus + 1) * 12

        // Shelly above 600 px gets both bonus tiers (+2 +4 +1 = 7 per tick).
        var shellyFar = Step(new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(700f, 0f, 0f), isShelly: true);
        AssertFloat(shellyFar.Timer).IsEqual(7f);

        // Wet tortoise jumps the charge counter to 1000 and enters windup immediately.
        var wetTortoise = Step(new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(50f, 0f, 0f), canHit: false, wet: true, isShelly: false);
        AssertFloat(wetTortoise.State).IsEqual(1f);
        AssertFloat(wetTortoise.Timer).IsEqual(0f);

        // Wet Shelly is not given the wet override.
        var wetShelly = Step(new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(50f, 0f, 0f), canHit: false, wet: true, isShelly: true);
        AssertFloat(wetShelly.State).IsEqual(0f);
        AssertFloat(wetShelly.Timer).IsEqual(1f);

        // Wall collision flips heading and accelerates away.
        var wall = Step(new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(300f, 0f, 0f), wallHit: true);
        AssertFloat(wall.Heading.X).IsEqual(-1f);
        AssertInt(wall.FacingSign).IsEqual(-1);
        AssertFloat(wall.VelocityPx.X).IsEqualApprox(-0.07f, 0.0001f);

        // Cliff ahead flips heading, gives 0.1 initial speed then accelerates.
        var cliff = Step(new Enemy.TortoiseState
        {
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(300f, 0f, 0f), cliffAhead: true);
        AssertFloat(cliff.Heading.X).IsEqual(-1f);
        AssertInt(cliff.FacingSign).IsEqual(-1);
        AssertFloat(cliff.VelocityPx.X).IsEqualApprox(-0.17f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WindupDurationsAndJustHitReset()
    {
        // Tortoise windup: 30 ticks; timer zeroed and state becomes 3.
        var tortoise = new Enemy.TortoiseState
        {
            State = 1f,
            Timer = 0f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        };
        for (int i = 0; i < 29; i++)
        {
            tortoise = Step(tortoise, new Vector3(300f, 0f, 0f));
            tortoise.VelocityPx = new Vector3(tortoise.VelocityPx.X, 0f, tortoise.VelocityPx.Z);
        }
        AssertFloat(tortoise.State).IsEqual(1f);
        AssertFloat(tortoise.Timer).IsEqual(29f);
        AssertFloat(tortoise.VelocityPx.X).IsEqual(0f); // velocity halves each tick
        tortoise = Step(tortoise, new Vector3(300f, 0f, 0f));
        AssertFloat(tortoise.State).IsEqual(3f);
        AssertFloat(tortoise.Timer).IsEqual(0f);
        AssertFloat(tortoise.Spin).IsEqual(0f);

        // Shelly windup: +0.5/tick -> 60 ticks.
        var shelly = new Enemy.TortoiseState
        {
            State = 1f,
            Timer = 0f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        };
        for (int i = 0; i < 59; i++)
            shelly = Step(shelly, new Vector3(300f, 0f, 0f), isShelly: true);
        AssertFloat(shelly.State).IsEqual(1f);
        AssertFloat(shelly.Timer).IsEqual(29.5f);
        shelly = Step(shelly, new Vector3(300f, 0f, 0f), isShelly: true);
        AssertFloat(shelly.State).IsEqual(3f);

        // justHit resets state/timer to walking and faces the target left.
        var hit = Step(new Enemy.TortoiseState
        {
            State = 3f,
            Timer = 50f,
            Spin = 0.3f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            RotationRadians = 1f,
        }, new Vector3(-300f, 0f, 0f), justHit: true, grounded: false);
        AssertInt(hit.FacingSign).IsEqual(-1);
        AssertFloat(hit.Heading.X).IsEqual(-1f);
        AssertFloat(hit.Timer).IsEqualApprox(5f, 0.001f); // 4 line-of-sight bonus + 1
        AssertFloat(hit.RotationRadians).IsEqual(0f);
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(-0.07f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChargeAimBlindLiftOverlapRecoveryAndRest()
    {
        // First charge tick: 10 px/tick aimed toward target with vertical lead.
        var charge = Step(new Enemy.TortoiseState
        {
            State = 3f,
            Timer = 0f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(300f, -50f, 0f), canHit: true, grounded: false);
        double len = Math.Sqrt(300.0 * 300.0 + 29.0 * 29.0);
        AssertFloat(charge.State).IsEqual(3f);
        AssertFloat(charge.Timer).IsEqual(2f);
        AssertInt(charge.DirectionY).IsEqual(1); // target below => no upward lead
        AssertFloat(charge.Spin).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(charge.RotationRadians).IsEqualApprox(0.6f, 0.0001f); // two rotation increments
        AssertFloat(charge.VelocityPx.X).IsEqualApprox((float)(300.0 / len * 10.0), 0.001f);
        AssertFloat(charge.VelocityPx.Y).IsEqualApprox(
            (float)(-29.0 / len * 10.0 - 0.3), 0.001f);
        AssertFloat(charge.ChargeHorizontalPx.X).IsEqualApprox(charge.VelocityPx.X, 0.0001f);

        // Target above + no line of sight: directionY -1 adds |dx|*0.2 lead,
        // Shelly speed 4.5 px/tick, blind lift overrides Y to 10 px/tick.
        var blind = Step(new Enemy.TortoiseState
        {
            State = 3f,
            Timer = 0f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(300f, 100f, 0f), isShelly: true, canHit: false, grounded: false);
        double blindLen = Math.Sqrt(300.0 * 300.0 + 181.0 * 181.0);
        AssertInt(blind.DirectionY).IsEqual(-1);
        AssertFloat(blind.VelocityPx.X).IsEqualApprox((float)(300.0 / blindLen * 4.5), 0.001f);
        AssertFloat(blind.VelocityPx.Y).IsEqualApprox(9.7f, 0.001f); // +10 blind -0.3 gravity

        // Subsequent charge ticks keep horizontal speed and apply +0.22 up -0.3 gravity.
        var continued = Step(charge, new Vector3(300f, -50f, 0f), canHit: true, grounded: false);
        AssertFloat(continued.Timer).IsEqual(3f);
        AssertFloat(continued.VelocityPx.X).IsEqualApprox(charge.ChargeHorizontalPx.X, 0.0001f);
        AssertFloat(continued.VelocityPx.Y).IsEqualApprox(charge.VelocityPx.Y + 0.22f - 0.3f, 0.001f);

        // Overlapping player cancels charge horizontal lock (ai[3]=0), dampens X and slows up.
        var overlap = Step(charge, new Vector3(300f, -50f, 0f), canHit: true,
            grounded: false, overlapPlayer: true);
        AssertFloat(overlap.VelocityPx.X).IsEqualApprox(charge.VelocityPx.X * 0.8f, 0.001f);
        AssertFloat(overlap.ChargeHorizontalPx.Length()).IsEqual(0f);
        AssertFloat(overlap.VelocityPx.Y).IsEqualApprox(charge.VelocityPx.Y - 0.3f, 0.001f);

        // Tick 89 -> 90 ends the charge into recovery state 4.
        var ending = new Enemy.TortoiseState
        {
            State = 3f,
            Timer = 89f,
            Spin = 0.3f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            ChargeHorizontalPx = new Vector3(4f, 0f, 0f),
        };
        ending = Step(ending, new Vector3(300f, 0f, 0f), grounded: false);
        AssertFloat(ending.State).IsEqual(4f);
        AssertFloat(ending.Timer).IsEqual(0f);

        // Recovery drags horizontal 0.96, decays spin 0.01/tick and returns to rest on ground.
        var recover = Step(new Enemy.TortoiseState
        {
            State = 4f,
            Timer = 0f,
            Spin = 0.01f,
            RotationRadians = 0.02f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, new Vector3(300f, 0f, 0f), grounded: true);
        AssertFloat(recover.State).IsEqual(5f);
        AssertFloat(recover.Spin).IsEqualApprox(0f, 0.0001f);
        AssertFloat(recover.RotationRadians).IsEqual(0f);
        AssertFloat(recover.VelocityPx.X).IsEqualApprox(0.96f, 0.001f);

        // Rest counts to 30 (Tortoise +1/tick, Shelly +0.5/tick), wet restarts charge.
        var rest = Step(new Enemy.TortoiseState
        {
            State = 5f,
            Timer = 29f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
            VelocityPx = new Vector3(2f, 0f, 0f),
        }, new Vector3(300f, 0f, 0f));
        AssertFloat(rest.State).IsEqual(0f);
        AssertFloat(rest.Timer).IsEqual(0f);
        AssertFloat(rest.VelocityPx.X).IsEqual(0f); // rest zeroed horizontal; walk starts next tick
        AssertFloat(rest.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);

        var shellyRest = Step(new Enemy.TortoiseState
        {
            State = 5f,
            Timer = 29f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(300f, 0f, 0f), isShelly: true);
        AssertFloat(shellyRest.State).IsEqual(5f);
        AssertFloat(shellyRest.Timer).IsEqual(29.5f);

        var wetRest = Step(new Enemy.TortoiseState
        {
            State = 5f,
            Timer = 0f,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        }, new Vector3(300f, 0f, 0f), wet: true);
        AssertFloat(wetRest.State).IsEqual(3f);
        AssertFloat(wetRest.Timer).IsEqual(0f);
    }
}
