using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.bosses;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI059-PUMPKING-BLADE: pure vanilla AI_059 arm state checks for NPC 328 and
/// NPC 328 runtime representation constants/scaling.
/// </summary>
[TestSuite]
public partial class Ai059PumpkingBladeTests
{
    private static int Zero(int min, int maxExclusive) =>
        Math.Clamp(0, min, Math.Max(min, maxExclusive - 1));

    private static MoonBossAi.Context Ctx(bool day = false)
    {
        return new MoonBossAi.Context
        {
            PlayerActive = true,
            PlayerDead = false,
            PlayerLeftXPx = 90f,
            PlayerTopYPx = 79f,
            PlayerWidthPx = 20f,
            PlayerHeightPx = 42f,
            DayTime = day,
            HpFraction = 1f,
        };
    }

    private static void AssertArm60(MoonBossAi.Arm59 arm, int side, float ai3,
        int spriteDirection)
    {
        AssertInt(arm.Side).IsEqual(side);
        AssertFloat(arm.Ai3).IsEqual(ai3);
        AssertInt(arm.SpriteDirection).IsEqual(spriteDirection);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai058SpawnsTwoAi059ArmsWithVanillaSidesInitialTimerAndDirections()
    {
        var spawns = new List<MoonBossAi.SpawnEvent>();
        var p = MoonBossAi.Create58(0f, 100f);
        MoonBossAi.Step58(ref p, Ctx(), spawns, Zero);
        AssertFloat(p.Ai0).IsEqual(1f);
        AssertBool(p.ArmsInitialized).IsTrue();
        // Left ai0=-1, right ai0=+1; right initial ai[3]=150.
        AssertArm60(p.LeftArm, -1, 0f, 1);
        AssertArm60(p.RightArm, 1, 150f, -1);
        // Spawn tick places both arms at Pumpking center before their first AI_059 tick.
        AssertFloat(p.LeftArm.CenterXPx).IsEqual(0f);
        AssertFloat(p.RightArm.CenterXPx).IsEqual(0f);
        AssertInt(spawns.Count).IsEqual(0);

        // Following tick steps both arms: ai3 increments and spriteDirection = -side.
        MoonBossAi.Step58(ref p, Ctx(), spawns, Zero);
        AssertArm60(p.LeftArm, -1, 1f, 1);
        AssertArm60(p.RightArm, 1, 151f, -1);
        AssertFloat(p.LeftArm.CenterXPx).IsEqual(p.LeftArm.VelocityXPx);
        AssertFloat(p.RightArm.CenterYPx).IsEqual(100f + p.RightArm.VelocityYPx);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai059ArmAimPhaseTimerSpawnsProjectile329AtNinetyTickAndDespawnsByDayGravity()
    {
        var spawns = new List<MoonBossAi.SpawnEvent>();
        var p = MoonBossAi.Create58(0f, 100f);
        p.Ai0 = 1f;
        p.Ai3 = 2f;
        MoonBossAi.Ensure58Arms(ref p);
        p.LeftArm.CenterXPx = -50f;
        p.LeftArm.CenterYPx = 50f;
        p.LeftArm.LocalAi1 = 90f;
        p.LeftArm.Rotation = 1.25f;
        p.RightArm.CenterXPx = 50f;
        p.RightArm.CenterYPx = 50f;
        p.RightArm.LocalAi1 = 0f;
        MoonBossAi.Step58(ref p, Ctx(), spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(329);
        AssertInt(spawns[0].Damage).IsEqual(60);
        AssertFloat(spawns[0].OriginXPx).IsEqual(-50f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(50f);
        AssertFloat(spawns[0].ExtraAi0).IsEqualApprox(1.25f, 0.0001f);
        AssertFloat(spawns[0].ExtraAi1).IsEqual(1f); // left arm spriteDirection=1
        AssertFloat(p.LeftArm.LocalAi1).IsEqual(0f);
        AssertFloat(p.RightArm.LocalAi1).IsEqual(1f);

        // Parent ai3==2: each arm fires when its own localAI1 wraps >90.
        spawns.Clear();
        p.LeftArm.LocalAi1 = 90f;
        MoonBossAi.Step58(ref p, Ctx(), spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(329);
        AssertFloat(p.LeftArm.LocalAi1).IsEqual(0f);

        // Night/timer arm orbit wraps ai2 0->1 after ai3 reaches 180; arm motion gravity
        // in daytime uses velocity.Y += 0.3 and velocity.X *= 0.9.
        var dayP = MoonBossAi.Create58(0f, 100f);
        dayP.Ai0 = 1f;
        MoonBossAi.Ensure58Arms(ref dayP);
        dayP.LeftArm.Ai2 = 0f;
        dayP.LeftArm.Ai3 = 179f;
        dayP.LeftArm.VelocityXPx = 10f;
        dayP.LeftArm.VelocityYPx = 0f;
        MoonBossAi.Step58(ref dayP, Ctx(day: true), spawns, Zero);
        AssertFloat(dayP.LeftArm.Ai2).IsEqual(0f);
        AssertFloat(dayP.LeftArm.Ai3).IsEqual(179f);
        AssertFloat(dayP.LeftArm.VelocityXPx).IsEqualApprox(9f, 0.0001f);
        AssertFloat(dayP.LeftArm.VelocityYPx).IsEqualApprox(0.3f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Npc328ClassicSetDefaultsAndDifficultyScalingMatchVanilla()
    {
        AssertFloat(PumpkingBlade.WidthPx).IsEqual(80f);
        AssertFloat(PumpkingBlade.HeightPx).IsEqual(80f);
        AssertInt(PumpkingBlade.ClassicLife).IsEqual(5000);
        AssertInt(PumpkingBlade.BaseDefense).IsEqual(14);
        AssertInt(PumpkingBlade.ClassicContactDamage).IsEqual(65);
        AssertFloat(PumpkingBlade.WidthPx * PumpkingBlade.Pixel).IsEqual(2.5f);
        AssertFloat(PumpkingBlade.HeightPx * PumpkingBlade.Pixel).IsEqual(2.5f);
        AssertInt(BossPart.ScaleMaxHealth(5000, "Classic", 1f, 1f)).IsEqual(5000);
        AssertInt(BossPart.ScaleMaxHealth(5000, "Expert", 1f, 1f)).IsEqual(10000);
        AssertInt(BossPart.ScaleMaxHealth(5000, "Master", 1f, 1f)).IsEqual(15000);
    }
}
