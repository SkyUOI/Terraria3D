using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities.bosses;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI057-061-MOON-BOSSES: pure vanilla aiStyle 57-61 ports
/// (NPC.cs 27600-28608) for MourningWood/Everscream, Pumpking + arms,
/// IceQueen and SantaNK1.
/// </summary>
[TestSuite]
public partial class MoonBossAiTests
{
    private static int Zero(int min, int maxExclusive) =>
        Math.Clamp(0, min, Math.Max(min, maxExclusive - 1));

    private static int NonZeroMax(int min, int maxExclusive) =>
        maxExclusive > min ? maxExclusive - 1 : min;

    private static MoonBossAi.Context Ctx(float hp = 1f, bool day = false,
        bool bottomSolid = false, bool bottomPointSolid = false)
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
            HpFraction = hp,
            BottomSolid = bottomSolid,
            BottomPointSolid = bottomPointSolid,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai57MourningWoodAndEverscreamTimersAttacksAndPhysics()
    {
        var spawns = new List<MoonBossAi.SpawnEvent>();
        var ctx = Ctx();
        // State 0 timer reaches 300 -> selects state 1.
        var s = MoonBossAi.Create57(0f, 100f);
        s.Ai0 = 0f;
        s.Ai1 = 299f;
        s.Direction = 1;
        MoonBossAi.Step57(325, ref s, ctx, spawns,
            (min, max) => Math.Clamp(1, min, Math.Max(min, max - 1)));
        AssertFloat(s.Ai0).IsEqual(1f);
        AssertFloat(s.Ai1).IsEqual(0f);
        // <25% hp MourningWood can enter states 3..4 (nextInt(3,5)).
        var low = MoonBossAi.Create57(0f, 100f);
        low.Ai1 = 299f;
        var lowCtx = Ctx(hp: 0.1f);
        MoonBossAi.Step57(325, ref low, lowCtx, spawns,
            (min, max) => Math.Clamp(4, min, Math.Max(min, max - 1)));
        AssertFloat(low.Ai0).IsEqual(4f);

        // MourningWood state 1 fires projectile 325 damage 50 every 15 ticks.
        spawns.Clear();
        s = MoonBossAi.Create57(0f, 100f);
        s.Ai0 = 1f;
        s.Ai1 = 14f;
        s.Direction = 1;
        MoonBossAi.Step57(325, ref s, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(325);
        AssertInt(spawns[0].Damage).IsEqual(50);
        AssertFloat(spawns[0].OriginXPx).IsEqual(0f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(130f);
        // Aim at player top (100,79) from (0,130) at 10px/tick.
        float dx = 100f, dy = -51f;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        AssertFloat(spawns[0].VelocityXPx).IsEqualApprox(dx / len * 10f, 0.001f);
        AssertFloat(spawns[0].VelocityYPx).IsEqualApprox(dy / len * 10f, 0.001f);
        AssertFloat(s.Ai1).IsEqual(15f);

        // State 2 fires random 326..328 damage 40 in the 60..240 window every 8 ticks.
        spawns.Clear();
        s = MoonBossAi.Create57(0f, 100f);
        s.Ai0 = 2f;
        s.Ai1 = 63f;
        MoonBossAi.Step57(325, ref s, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(326);
        AssertInt(spawns[0].Damage).IsEqual(40);

        // State 3/4 MourningWood attacks: 75 dmg / 30 ticks and 50 dmg / 10 ticks.
        spawns.Clear();
        s = MoonBossAi.Create57(0f, 100f);
        s.Ai0 = 3f;
        s.Ai1 = 29f;
        MoonBossAi.Step57(325, ref s, ctx, spawns, Zero);
        AssertInt(spawns[0].ProjectileId).IsEqual(325);
        AssertInt(spawns[0].Damage).IsEqual(75);
        spawns.Clear();
        s = MoonBossAi.Create57(0f, 100f);
        s.Ai0 = 4f;
        s.Ai1 = 9f;
        MoonBossAi.Step57(325, ref s, ctx, spawns, Zero);
        AssertInt(spawns[0].ProjectileId).IsEqual(326);
        AssertInt(spawns[0].Damage).IsEqual(50);

        // Everscream 344 state 1 fires 345 dmg43 every 5 ticks from random box point.
        spawns.Clear();
        var ever = MoonBossAi.Create57(0f, 100f);
        ever.Ai0 = 1f;
        ever.Ai1 = 4f;
        ever.Direction = 1;
        MoonBossAi.Step57(344, ref ever, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(345);
        AssertInt(spawns[0].Damage).IsEqual(43);
        AssertFloat(spawns[0].OriginXPx).IsEqual(-66f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(55f);

        // Everscream state 2 fires 346 dmg57 extraAi1 in 0..1.
        spawns.Clear();
        ever = MoonBossAi.Create57(0f, 100f);
        ever.Ai0 = 2f;
        ever.Ai1 = 74f;
        MoonBossAi.Step57(344, ref ever, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(346);
        AssertInt(spawns[0].Damage).IsEqual(57);
        AssertFloat(spawns[0].OriginXPx).IsEqual(-66f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(95f);

        // Horizontal velocity accel/21 and bottom solid hover/gravity probes.
        var move = MoonBossAi.Create57(0f, 100f);
        move.Direction = 1;
        MoonBossAi.Step57(325, ref move, ctx, spawns, Zero);
        AssertFloat(move.VelocityXPx).IsEqualApprox(2f / 21f, 0.0001f);
        AssertFloat(move.VelocityYPx).IsEqualApprox(0.025f, 0.0001f);

        var hover = MoonBossAi.Create57(0f, 100f);
        hover.Direction = 1;
        MoonBossAi.Step57(325, ref hover, Ctx(bottomSolid: true), spawns, Zero);
        AssertFloat(hover.VelocityYPx).IsEqualApprox(-0.025f, 0.0001f);

        // Player underneath (boss overlapping horizontally, bottom above player bottom-16) => +0.5 Y.
        var underCtx = new MoonBossAi.Context
        {
            PlayerActive = true,
            PlayerLeftXPx = -10f,
            PlayerTopYPx = 79f,
            PlayerWidthPx = 20f,
            PlayerHeightPx = 42f,
            HpFraction = 1f,
        };
        var under = MoonBossAi.Create57(0f, 0f);
        under.Direction = 1;
        MoonBossAi.Step57(325, ref under, underCtx, spawns, Zero);
        AssertFloat(under.VelocityYPx).IsEqualApprox(0.5f, 0.0001f);
        AssertFloat(under.VelocityXPx).IsEqual(0f); // |dx| < 50 -> *= .9
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai58And59PumpkingArmsAndAttackTimers()
    {
        var spawns = new List<MoonBossAi.SpawnEvent>();
        var ctx = Ctx();
        var p = MoonBossAi.Create58(0f, 100f);
        MoonBossAi.Step58(ref p, ctx, spawns, Zero);
        AssertFloat(p.Ai0).IsEqual(1f);
        AssertBool(p.ArmsInitialized).IsTrue();
        AssertInt(p.LeftArm.Side).IsEqual(-1);
        AssertInt(p.RightArm.Side).IsEqual(1);
        AssertFloat(p.RightArm.Ai3).IsEqual(150f);
        AssertFloat(p.LocalAi2).IsEqual(1f);
        // Hover above player center -200: dx=100, dy=-200, speed 6, lerp /15.
        float hlen = MathF.Sqrt(100f * 100f + 200f * 200f);
        AssertFloat(p.VelocityXPx).IsEqualApprox(100f * (6f / hlen) / 15f, 0.001f);
        AssertFloat(p.VelocityYPx).IsEqualApprox(-200f * (6f / hlen) / 15f, 0.001f);

        // ai3==0 timer projectiles (326..328 dmg40) every 30 ticks after 30.
        spawns.Clear();
        p = MoonBossAi.Create58(0f, 100f);
        p.Ai0 = 1f;
        p.Ai1 = 0f;
        p.Ai2 = 0f;
        p.Ai3 = 0f;
        p.LocalAi2 = 59f;
        MoonBossAi.Ensure58Arms(ref p);
        MoonBossAi.Step58(ref p, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(326);
        AssertInt(spawns[0].Damage).IsEqual(40);
        AssertFloat(spawns[0].OriginXPx).IsEqual(0f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(130f);
        AssertFloat(p.LocalAi2).IsEqual(60f);

        // ai3==2: arm with localAI1 90 shoots projectile 329 damage 60 next tick.
        spawns.Clear();
        p = MoonBossAi.Create58(0f, 100f);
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
        MoonBossAi.Step58(ref p, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(329);
        AssertInt(spawns[0].Damage).IsEqual(60);
        AssertFloat(spawns[0].OriginXPx).IsEqual(-50f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(50f);
        AssertFloat(spawns[0].ExtraAi0).IsEqualApprox(1.25f, 0.0001f);
        AssertFloat(spawns[0].ExtraAi1).IsEqual(1f); // spriteDirection = -side = 1

        // Arm orbit Ai3 180 wraps into Ai2=1 phase.
        spawns.Clear();
        p = MoonBossAi.Create58(0f, 100f);
        p.Ai0 = 1f;
        p.Ai3 = 0f;
        MoonBossAi.Ensure58Arms(ref p);
        p.LeftArm.Ai2 = 0f;
        p.LeftArm.Ai3 = 179f;
        p.RightArm.Ai2 = 0f;
        p.RightArm.Ai3 = 0f;
        MoonBossAi.Step58(ref p, ctx, spawns, Zero);
        AssertFloat(p.LeftArm.Ai2).IsEqual(1f);
        AssertFloat(p.LeftArm.Ai3).IsEqual(0f);
        AssertFloat(p.RightArm.Ai2).IsEqual(0f);
        AssertFloat(p.RightArm.Ai3).IsEqual(1f);

        // Daytime gravity/despawn and ai1==1 dive velocity.
        var dayP = MoonBossAi.Create58(0f, 100f);
        dayP.Ai0 = 1f;
        MoonBossAi.Step58(ref dayP, Ctx(day: true), spawns, Zero);
        AssertFloat(dayP.VelocityYPx).IsEqualApprox(0.3f, 0.0001f);
        var dive = MoonBossAi.Create58(0f, 100f);
        dive.Ai0 = 1f;
        dive.Ai1 = 1f;
        dive.Ai3 = 1f;
        dive.VelocityXPx = 0f;
        dive.VelocityYPx = 0f;
        MoonBossAi.Step58(ref dive, ctx, spawns, Zero);
        // dx=100, dy=0 => dx*16/100=16, lerp (0*49+16)/50 = 0.32.
        AssertFloat(dive.VelocityXPx).IsEqualApprox(0.32f, 0.0001f);
        AssertFloat(dive.VelocityYPx).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai60IceQueenStatesAndProjectiles()
    {
        var spawns = new List<MoonBossAi.SpawnEvent>();
        var ctx = Ctx();
        // State 0: hover/charge and aimed 348 dmg42 when ai3 crosses 0.
        var q = MoonBossAi.Create60(0f, 100f);
        q.Ai0 = 0f;
        q.Ai3 = -1f;
        MoonBossAi.Step60(ref q, ctx, spawns, Zero);
        AssertInt(q.Direction).IsEqual(1);
        AssertFloat(q.Ai2).IsEqual(1f);
        AssertFloat(q.Ai1).IsEqual(1f); // Next(1,4) min = 1
        AssertFloat(q.VelocityXPx).IsEqualApprox(0.45f, 0.0001f);
        AssertFloat(q.VelocityYPx).IsEqualApprox(-0.2f, 0.0001f);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(348);
        AssertInt(spawns[0].Damage).IsEqual(42);
        AssertFloat(spawns[0].OriginXPx).IsEqualApprox(0.45f * 7f, 0.001f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(100f);
        AssertFloat(spawns[0].VelocityXPx).IsEqualApprox(6f, 0.001f);
        AssertFloat(spawns[0].VelocityYPx).IsEqual(0f);

        // State 1: upward drop shot 349 dmg37 at threshold (full hp 15+3=18).
        spawns.Clear();
        q = MoonBossAi.Create60(0f, 100f);
        q.Ai0 = 1f;
        q.Ai3 = 17f;
        MoonBossAi.Step60(ref q, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(349);
        AssertInt(spawns[0].Damage).IsEqual(37);
        AssertFloat(spawns[0].OriginXPx).IsEqual(0f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(156f);
        AssertFloat(spawns[0].VelocityXPx).IsEqualApprox(0.025f, 0.0001f);
        AssertFloat(spawns[0].VelocityYPx).IsEqualApprox(3f, 0.0001f);

        // State 2: spiral barrage 349 dmg35 threshold 7 at full hp.
        spawns.Clear();
        q = MoonBossAi.Create60(0f, 100f);
        q.Ai0 = 2f;
        q.Ai3 = 7f;
        MoonBossAi.Step60(ref q, ctx, spawns, Zero);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(349);
        AssertInt(spawns[0].Damage).IsEqual(35);
        // Fallback zero random vector uses +15 X: origin = center + (-20y) + 15*4.
        AssertFloat(spawns[0].OriginXPx).IsEqual(60f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(80f);
        AssertFloat(spawns[0].VelocityXPx).IsEqual(15f);

        // Ai0 == -1 reselects attack state 0..2 and resets timers.
        q = MoonBossAi.Create60(0f, 100f);
        q.Ai0 = -1f;
        q.Ai1 = 50f;
        q.Ai2 = 3f;
        q.Ai3 = 4f;
        MoonBossAi.Step60(ref q, ctx, spawns, Zero);
        AssertFloat(q.Ai0).IsEqual(0f);
        AssertFloat(q.Ai1).IsEqual(0f);
        AssertFloat(q.Ai2).IsEqual(0f);
        AssertFloat(q.Ai3).IsEqual(0f);

        // Day branch lifts and rotates by vx*.05.
        q = MoonBossAi.Create60(10f, 100f);
        q.VelocityXPx = 1f;
        q.VelocityYPx = 0f;
        MoonBossAi.Step60(ref q, Ctx(day: true), spawns, Zero);
        AssertFloat(q.VelocityXPx).IsEqualApprox(1.25f, 0.0001f);
        AssertFloat(q.VelocityYPx).IsEqualApprox(-0.1f, 0.0001f);
        AssertFloat(q.Rotation).IsEqualApprox(1.25f * 0.05f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai61SantaNK1TimersMachineGunAndRandomAttacks()
    {
        var spawns = new List<MoonBossAi.SpawnEvent>();
        var ctx = Ctx();
        // State 0 -> 1 after 300 ticks.
        var s = MoonBossAi.Create61(0f, 100f);
        s.Ai0 = 0f;
        s.Ai1 = 299f;
        s.Direction = 1;
        MoonBossAi.Step61(ref s, ctx, spawns, Zero);
        AssertFloat(s.Ai0).IsEqual(1f);
        AssertFloat(s.Ai1).IsEqual(0f);
        AssertBool(spawns.Exists(x => x.ProjectileId == 352 &&
            x.Damage == 80)).IsTrue();

        // State 1 machinegun: ai1%16==0 spawns 180 dmg36.
        spawns.Clear();
        s = MoonBossAi.Create61(0f, 100f);
        s.Ai0 = 1f;
        s.Ai1 = 15f;
        s.Direction = 1;
        MoonBossAi.Step61(ref s, ctx, spawns, NonZeroMax);
        AssertInt(spawns.Count).IsEqual(1);
        AssertInt(spawns[0].ProjectileId).IsEqual(180);
        AssertInt(spawns[0].Damage).IsEqual(36);
        AssertFloat(spawns[0].OriginXPx).IsEqual(50f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(135f);
        AssertFloat(MathF.Sqrt(spawns[0].VelocityXPx * spawns[0].VelocityXPx +
            spawns[0].VelocityYPx * spawns[0].VelocityYPx))
            .IsEqualApprox(15f * 1.3f, 0.05f);

        // localAI1==11 -> 12%12 spawns 350 dmg42; localAI2==8 -> 9%9 spawns 351 dmg50.
        spawns.Clear();
        s = MoonBossAi.Create61(0f, 100f);
        s.Ai0 = 0f;
        s.Ai1 = 0f;
        s.LocalAi1 = 11f;
        s.LocalAi2 = 8f;
        s.Direction = 1;
        MoonBossAi.Step61(ref s, ctx, spawns, NonZeroMax);
        AssertInt(spawns.Count).IsEqual(2);
        AssertInt(spawns[0].ProjectileId).IsEqual(350);
        AssertInt(spawns[0].Damage).IsEqual(42);
        AssertFloat(spawns[0].OriginXPx).IsEqual(-24f);
        AssertFloat(spawns[0].OriginYPx).IsEqual(36f);
        AssertInt(spawns[1].ProjectileId).IsEqual(351);
        AssertInt(spawns[1].Damage).IsEqual(50);
        AssertFloat(spawns[1].OriginXPx).IsEqual(-24f);
        AssertFloat(spawns[1].OriginYPx).IsEqual(36f);
        AssertFloat(MathF.Sqrt(spawns[1].VelocityXPx * spawns[1].VelocityXPx +
            spawns[1].VelocityYPx * spawns[1].VelocityYPx))
            .IsEqualApprox(11f * 1.2f, 0.05f);

        // Hover physics: bottom solid -> -0.025; open air -> +0.025; near player flag64 stops vx.
        var hover = MoonBossAi.Create61(0f, 100f);
        hover.Direction = 1;
        MoonBossAi.Step61(ref hover, Ctx(bottomSolid: true), spawns,
            NonZeroMax);
        AssertFloat(hover.VelocityYPx).IsEqualApprox(-0.025f, 0.0001f);
        var air = MoonBossAi.Create61(0f, 100f);
        air.Direction = 1;
        MoonBossAi.Step61(ref air, ctx, spawns, NonZeroMax);
        AssertFloat(air.VelocityYPx).IsEqualApprox(0.025f, 0.0001f);
        var close = MoonBossAi.Create61(100f, 100f);
        close.Direction = 1;
        close.VelocityXPx = 0.05f;
        close.VelocityYPx = 0f;
        MoonBossAi.Step61(ref close, ctx, spawns, NonZeroMax);
        AssertFloat(close.VelocityXPx).IsEqual(0f);
        // Horizontal accel num980=2 toward player when outside 50px.
        var accel = MoonBossAi.Create61(0f, 100f);
        accel.Direction = 1;
        MoonBossAi.Step61(ref accel, ctx, spawns, NonZeroMax);
        AssertFloat(accel.VelocityXPx).IsEqualApprox(2f / 21f, 0.0001f);
    }
}
