using System;
using System.Collections.Generic;
using GdUnit4;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI107-GROUND: pure vanilla 1.4.6.2 AI_107 tests for Old One's Army
/// ground enemies 552-557, 561-563, 566-573.
/// </summary>
[TestSuite]
public partial class Ai107GroundTests
{
    private static OldOnesArmyEnemy.Ai107GroundState MakeState(int npcId,
        float cx = 200f, float cy = 200f, float vx = 0f, float vy = 0f,
        float ai0 = 0f, float ai1 = 0f, float localAi3 = 60f,
        int direction = 1)
    {
        float w = OldOnesArmyEnemy.Ai107WidthPx(npcId);
        float h = OldOnesArmyEnemy.Ai107HeightPx(npcId);
        return new OldOnesArmyEnemy.Ai107GroundState
        {
            PositionXPx = cx - w * 0.5f,
            PositionYPx = cy - h * 0.5f,
            VelocityXPx = vx,
            VelocityYPx = vy,
            Rotation = 0f,
            Direction = direction,
            DirectionY = 1,
            SpriteDirection = direction,
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = 0f,
            Ai3 = 0f,
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            LocalAi2 = 0f,
            LocalAi3 = localAi3,
            Alpha = localAi3 == 0f ? 255f : 0f,
            WidthPx = w,
            HeightPx = h,
            NoGravity = false,
            NoTileCollide = false,
            DontTakeDamage = npcId is 566 or 567,
        };
    }

    private static OldOnesArmyEnemy.Ai107GroundContext MakeCtx(float tx,
        float ty = 200f, bool alive = true, bool canHit = true,
        bool onGround = true, bool blockedX = false)
    {
        return new OldOnesArmyEnemy.Ai107GroundContext
        {
            TargetAlive = alive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            TargetWidthPx = 20f,
            TargetHeightPx = 42f,
            CanHitCenter = canHit,
            CanHitBox = canHit,
            CanHitBoxLine = canHit,
            OnGround = onGround,
            BlockedX = blockedX,
            PortalBoxSolid = false,
            JustHit = false,
            Confused = false,
        };
    }

    private static int FixedInt(int _min, int _max) => 1;
    private static float HalfFloat() => 0.5f;

    [TestCase]
    [RequireGodotRuntime]
    public void GoblinAi107PortalFadeMeleeAttackAndSpeedRampMatchVanilla()
    {
        // Fade: localAI3 0..60, alpha -5/tick, portal sound at localAI3==30,
        // fade dust iterations = (int)localAI3 / 10.
        var state = MakeState(552, cx: 200f, cy: 200f, localAi3: 0f);
        var ctx = MakeCtx(tx: 1600f);
        var ev = new OldOnesArmyEnemy.Ai107GroundEvents();
        int portalTick = -1, maxFadeDust = 0;
        float tick1Alpha = -1f;
        for (int tick = 1; tick <= 65; tick++)
        {
            state = OldOnesArmyEnemy.StepAi107Ground(552, state, ctx,
                FixedInt, HalfFloat, ref ev);
            if (tick == 1) tick1Alpha = state.Alpha;
            if (ev.PortalSoundAt30) portalTick = tick;
            if (ev.FadeDustIterations > maxFadeDust)
                maxFadeDust = ev.FadeDustIterations;
        }
        AssertFloat(tick1Alpha).IsEqual(250f);
        AssertInt(portalTick).IsEqual(31);
        AssertFloat(state.LocalAi3).IsEqual(60f);
        AssertFloat(state.Alpha).IsEqual(0f);
        AssertInt(maxFadeDust).IsEqual(6);
        AssertFloat(state.VelocityXPx).IsGreater(0f);

        // Melee flag5: target within num4=40 triggers ai0=30, stops movement,
        // decrements to 0 after 30 ticks, then re-triggers on tick 31.
        var melee = MakeState(552, cx: 200f, cy: 200f, localAi3: 60f);
        var meleeCtx = MakeCtx(tx: 230f);
        var attackTicks = new List<int>();
        bool attackNameOk = false;
        for (int tick = 1; tick <= 31; tick++)
        {
            melee = OldOnesArmyEnemy.StepAi107Ground(552, melee, meleeCtx,
                FixedInt, HalfFloat, ref ev);
            if (ev.AttackStarted)
            {
                attackTicks.Add(tick);
                if (ev.AttackName == "GoblinMelee") attackNameOk = true;
            }
        }
        AssertBool(attackNameOk).IsTrue();
        AssertInt(attackTicks.Count).IsEqual(2);
        AssertInt(attackTicks[0]).IsEqual(1);
        AssertInt(attackTicks[1]).IsEqual(31);
        AssertFloat(melee.VelocityXPx).IsEqual(0f);

        // Speed ramp: 552 .07/1.0, 553 .08/1.2, 554 .09/1.4 after fade.
        int[] ids = [552, 553, 554];
        float[] expectedSpeeds = [1f, 1.2f, 1.4f];
        for (int i = 0; i < ids.Length; i++)
        {
            var ramp = MakeState(ids[i], cx: 200f, cy: 200f, localAi3: 60f);
            var rampCtx = MakeCtx(tx: 5000f);
            for (int tick = 1; tick <= 40; tick++)
                ramp = OldOnesArmyEnemy.StepAi107Ground(ids[i], ramp, rampCtx,
                    FixedInt, HalfFloat, ref ev);
            AssertFloat(ramp.VelocityXPx).IsEqualApprox(expectedSpeeds[i], 0.0001f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BomberAi107SpawnGateTimingAndProjectile681MatchVanilla()
    {
        // Before localAI3>=60, num13=1 so no flag12 attack can start.
        var state = MakeState(555, cx: 200f, cy: 200f, localAi3: 0f);
        var ctx = MakeCtx(tx: 400f);
        var ev = new OldOnesArmyEnemy.Ai107GroundEvents();
        bool startedBefore60 = false;
        for (int tick = 1; tick <= 60; tick++)
        {
            state = OldOnesArmyEnemy.StepAi107Ground(555, state, ctx,
                FixedInt, HalfFloat, ref ev);
            if (ev.AttackStarted) startedBefore60 = true;
            AssertBool(ev.ProjectileFired).IsFalse();
        }
        AssertBool(startedBefore60).IsFalse();
        state = OldOnesArmyEnemy.StepAi107Ground(555, state, ctx,
            FixedInt, HalfFloat, ref ev);
        AssertBool(ev.AttackStarted).IsTrue();
        AssertString(ev.AttackName).IsEqual("BombeThrow");

        // After trigger ai1=42: fire at tick 25 (ai1 dec to num9=18) and
        // BomberThrow sound fires next tick when ai1==18 at switch.
        var fire = MakeState(555, cx: 200f, cy: 200f, localAi3: 60f);
        var fireCtx = MakeCtx(tx: 400f);
        int fireTick = -1, soundTick = -1;
        int projId = 0, dmgC = 0, dmgE = 0;
        float ox = 0, oy = 0, vx = 0, vy = 0;
        for (int tick = 1; tick <= 40; tick++)
        {
            fire = OldOnesArmyEnemy.StepAi107Ground(555, fire, fireCtx,
                FixedInt, HalfFloat, ref ev);
            if (ev.BomberThrowSound) soundTick = tick;
            if (ev.ProjectileFired)
            {
                fireTick = tick;
                projId = ev.ProjectileId;
                dmgC = ev.ProjectileDamageClassic;
                dmgE = ev.ProjectileDamageExpert;
                ox = ev.ProjectileOriginXPx;
                oy = ev.ProjectileOriginYPx;
                vx = ev.ProjectileVelocityXPx;
                vy = ev.ProjectileVelocityYPx;
            }
        }
        AssertInt(fireTick).IsEqual(25);
        AssertInt(soundTick).IsEqual(26);
        AssertInt(projId).IsEqual(681);
        AssertInt(dmgC).IsEqual(20);
        AssertInt(dmgE).IsEqual(15);
        AssertInt(OldOnesArmyEnemy.ResolveAi107ProjectileDamage(
            dmgC, dmgE, "Classic")).IsEqual(20);
        AssertInt(OldOnesArmyEnemy.ResolveAi107ProjectileDamage(
            dmgC, dmgE, "Expert")).IsEqual(15);
        // vector=(0,-14), target (400,200): v=(200,14), lead .4 => (200,-66),
        // speed 6, origin = center+vector+velocity (num18=1, spread 0).
        float len = MathF.Sqrt(200f * 200f + 66f * 66f);
        float expectedVx = 200f / len * 6f;
        float expectedVy = -66f / len * 6f;
        AssertFloat(vx).IsEqualApprox(expectedVx, 0.001f);
        AssertFloat(vy).IsEqualApprox(expectedVy, 0.001f);
        AssertFloat(ox).IsEqualApprox(200f + expectedVx, 0.001f);
        AssertFloat(oy).IsEqualApprox(186f + expectedVy, 0.001f);
        AssertFloat(MathF.Sqrt(vx * vx + vy * vy)).IsEqualApprox(6f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void JavelinAndDrakinAi107BurstTimingsAndDamageMatchVanilla()
    {
        // Javelin 563: ai0=3 ai1=90, fire at tick 9 when ai1 dec to num9=82,
        // attack sound at tick 10 when ai1==82 at switch.
        var jav = MakeState(563, cx: 200f, cy: 200f, localAi3: 60f);
        var javCtx = MakeCtx(tx: 400f);
        var ev = new OldOnesArmyEnemy.Ai107GroundEvents();
        int javFire = -1, javSound = -1, javId = 0, javDmgC = 0, javDmgE = 0;
        float jvx = 0, jvy = 0, jox = 0, joy = 0;
        bool javStarted = false;
        for (int tick = 1; tick <= 20; tick++)
        {
            jav = OldOnesArmyEnemy.StepAi107Ground(563, jav, javCtx,
                FixedInt, HalfFloat, ref ev);
            if (ev.AttackStarted && ev.AttackName == "JavelinThrow") javStarted = true;
            if (ev.JavelinAttackSound) javSound = tick;
            if (ev.ProjectileFired)
            {
                javFire = tick;
                javId = ev.ProjectileId;
                javDmgC = ev.ProjectileDamageClassic;
                javDmgE = ev.ProjectileDamageExpert;
                jvx = ev.ProjectileVelocityXPx;
                jvy = ev.ProjectileVelocityYPx;
                jox = ev.ProjectileOriginXPx;
                joy = ev.ProjectileOriginYPx;
            }
        }
        AssertBool(javStarted).IsTrue();
        AssertInt(javFire).IsEqual(9);
        AssertInt(javSound).IsEqual(10);
        AssertInt(javId).IsEqual(685);
        AssertInt(javDmgC).IsEqual(45);
        AssertInt(javDmgE).IsEqual(30);
        float jlen = MathF.Sqrt(200f * 200f + 14f * 14f);
        AssertFloat(jvx).IsEqualApprox(200f / jlen * 13f, 0.001f);
        AssertFloat(jvy).IsEqualApprox(14f / jlen * 13f, 0.001f);
        AssertFloat(jox).IsEqualApprox(200f + jvx, 0.001f);
        AssertFloat(joy).IsEqualApprox(186f + jvy, 0.001f);

        // Javelin 561/562 tiers: id 662, damages 15/10 and 30/20, speeds 11.5/12.2.
        int[] javIds = [561, 562];
        float[] javSpeeds = [11.5f, 12.2f];
        int[] javClassic = [15, 30];
        int[] javExpert = [10, 20];
        for (int i = 0; i < 2; i++)
        {
            var j = MakeState(javIds[i], cx: 200f, cy: 200f, localAi3: 60f);
            float sp = 0;
            int id = 0, dc = 0, de = 0;
            for (int tick = 1; tick <= 15; tick++)
            {
                j = OldOnesArmyEnemy.StepAi107Ground(javIds[i], j, javCtx,
                    FixedInt, HalfFloat, ref ev);
                if (ev.ProjectileFired)
                {
                    id = ev.ProjectileId;
                    dc = ev.ProjectileDamageClassic;
                    de = ev.ProjectileDamageExpert;
                    sp = MathF.Sqrt(ev.ProjectileVelocityXPx *
                        ev.ProjectileVelocityXPx +
                        ev.ProjectileVelocityYPx * ev.ProjectileVelocityYPx);
                }
            }
            AssertInt(id).IsEqual(662);
            AssertInt(dc).IsEqual(javClassic[i]);
            AssertInt(de).IsEqual(javExpert[i]);
            AssertFloat(sp).IsEqualApprox(javSpeeds[i], 0.001f);
        }

        // Drakin 571: 60-tick burst, ai1==60 breath-in sound tick 2,
        // shots at ticks 21,26,32,38,44,50, shot sound at tick 22.
        var drak = MakeState(571, cx: 200f, cy: 200f, localAi3: 60f);
        var drakCtx = MakeCtx(tx: 400f);
        var fireTicks = new List<int>();
        int breathTick = -1, shotSoundTick = -1, drakId = 0, ddC = 0, ddE = 0;
        float dvx = 0, dvy = 0, dox = 0, doy = 0;
        bool drakStarted = false;
        for (int tick = 1; tick <= 60; tick++)
        {
            drak = OldOnesArmyEnemy.StepAi107Ground(571, drak, drakCtx,
                FixedInt, HalfFloat, ref ev);
            if (ev.AttackStarted && ev.AttackName == "DrakinBreathShot")
                drakStarted = true;
            if (ev.DrakinBreathInSound) breathTick = tick;
            if (ev.DrakinShotSound) shotSoundTick = tick;
            if (ev.ProjectileFired)
            {
                fireTicks.Add(tick);
                drakId = ev.ProjectileId;
                ddC = ev.ProjectileDamageClassic;
                ddE = ev.ProjectileDamageExpert;
                dvx = ev.ProjectileVelocityXPx;
                dvy = ev.ProjectileVelocityYPx;
                dox = ev.ProjectileOriginXPx;
                doy = ev.ProjectileOriginYPx;
            }
        }
        AssertBool(drakStarted).IsTrue();
        AssertInt(breathTick).IsEqual(2);
        AssertInt(shotSoundTick).IsEqual(22);
        AssertInt(fireTicks.Count).IsEqual(6);
        int[] expectedTicks = [21, 26, 32, 38, 44, 50];
        for (int i = 0; i < expectedTicks.Length; i++)
            AssertInt(fireTicks[i]).IsEqual(expectedTicks[i]);
        AssertInt(drakId).IsEqual(671);
        AssertInt(ddC).IsEqual(60);
        AssertInt(ddE).IsEqual(45);
        // vector=(22,0), num18=0 so origin is center+vector; lead .15 drops
        // aimed Y by abs(v.X)*.15 (178*0.15=26.7) before normalizing *13.
        AssertFloat(dox).IsEqualApprox(222f, 0.001f);
        AssertFloat(doy).IsEqualApprox(200f, 0.001f);
        float dlen = MathF.Sqrt(178f * 178f + 26.7f * 26.7f);
        AssertFloat(dvx).IsEqualApprox(178f / dlen * 13f, 0.001f);
        AssertFloat(dvy).IsEqualApprox(-26.7f / dlen * 13f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void KoboldAi107IgniteChargeAndThreeTickExplosionMatchVanilla()
    {
        var state = MakeState(573, cx: 200f, cy: 200f, localAi3: 60f);
        var ctx = MakeCtx(tx: 300f);
        var ev = new OldOnesArmyEnemy.Ai107GroundEvents();
        int igniteTick = -1, loopTick = -1, firstExplosionTick = -1;
        int explosionTicks = 0, finishTick = -1;
        bool explosionSound = false;
        bool centerPreserved = false;
        float preExplosionCenterX = 0f, preExplosionCenterY = 0f;
        for (int tick = 1; tick <= 120; tick++)
        {
            bool enteringExplosion = state.Ai1 == 2f &&
                state.WidthPx == 18f;
            float preCx = OldOnesArmyEnemy.Ai107StateCenterXPx(state);
            float preCy = OldOnesArmyEnemy.Ai107StateCenterYPx(state);
            state = OldOnesArmyEnemy.StepAi107Ground(573, state, ctx,
                FixedInt, HalfFloat, ref ev);
            if (ev.KoboldIgniteSound) igniteTick = tick;
            if (ev.KoboldLoopSoundsStart && loopTick < 0) loopTick = tick;
            if (ev.KoboldExplosionTick)
            {
                if (firstExplosionTick < 0)
                {
                    firstExplosionTick = tick;
                    preExplosionCenterX = preCx;
                    preExplosionCenterY = preCy;
                }
                explosionTicks++;
                if (state.WidthPx == 192f && state.HeightPx == 192f &&
                    MathF.Abs(OldOnesArmyEnemy.Ai107StateCenterXPx(state) -
                        preExplosionCenterX) < 0.001f &&
                    MathF.Abs(OldOnesArmyEnemy.Ai107StateCenterYPx(state) -
                        preExplosionCenterY) < 0.001f)
                    centerPreserved = true;
            }
            if (ev.KoboldExplosionSound) explosionSound = true;
            if (ev.KoboldExplosionFinished)
            {
                finishTick = tick;
                break;
            }
        }
        AssertInt(igniteTick).IsEqual(2);
        AssertInt(loopTick).IsEqual(31);
        AssertInt(firstExplosionTick).IsGreater(41);
        AssertInt(explosionTicks).IsEqual(3);
        AssertInt(finishTick).IsEqual(firstExplosionTick + 2);
        AssertBool(explosionSound).IsTrue();
        AssertBool(centerPreserved).IsTrue();
        AssertFloat(state.WidthPx).IsEqual(192f);
        AssertFloat(state.HeightPx).IsEqual(192f);
        AssertFloat(state.VelocityXPx).IsEqual(0f);
        AssertFloat(state.Alpha).IsEqual(255f);
        // Explosion scaling: GetAttackDamage_ScaledByDifficulty(80).
        AssertInt(OldOnesArmyEnemy.ResolveAi107ScaledDamage(80, "Classic")).IsEqual(80);
        AssertInt(OldOnesArmyEnemy.ResolveAi107ScaledDamage(80, "Expert")).IsEqual(160);
        AssertInt(OldOnesArmyEnemy.ResolveAi107ScaledDamage(80, "Master")).IsEqual(240);
        AssertInt(OldOnesArmyEnemy.ResolveAi107ScaledDamage(80, "Journey")).IsEqual(40);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WitherBeastAuraHealAndSkeletonSpawnMatchVanilla()
    {
        // WitherBeast 568: ai0=110 trigger -> countdown to ai0==1 aura loop;
        // pulse sound once, aura debuff every aura tick, heal at tick 110 and 170.
        var wither = MakeState(568, cx: 200f, cy: 200f, localAi3: 60f);
        var ctx = MakeCtx(tx: 300f);
        var ev = new OldOnesArmyEnemy.Ai107GroundEvents();
        var pulseTicks = new List<int>();
        var healTicks = new List<int>();
        int debuffTicks = 0;
        bool witherStarted = false;
        for (int tick = 1; tick <= 180; tick++)
        {
            wither = OldOnesArmyEnemy.StepAi107Ground(568, wither, ctx,
                FixedInt, HalfFloat, ref ev);
            if (ev.AttackStarted && ev.AttackName == "WitherAura")
                witherStarted = true;
            if (ev.WitherAuraPulseSound) pulseTicks.Add(tick);
            if (ev.WitherHeal) healTicks.Add(tick);
            if (ev.WitherAuraDebuffTick) debuffTicks++;
        }
        AssertBool(witherStarted).IsTrue();
        AssertInt(pulseTicks.Count).IsEqual(1);
        AssertInt(pulseTicks[0]).IsEqual(110);
        AssertInt(healTicks.Count).IsEqual(2);
        AssertInt(healTicks[0]).IsEqual(110);
        AssertInt(healTicks[1]).IsEqual(170);
        AssertInt(debuffTicks).IsEqual(71);
        AssertFloat(wither.Ai0).IsEqual(1f);
        AssertFloat(wither.Ai1).IsEqual(50f);
        AssertFloat(wither.VelocityXPx).IsEqual(0f);

        // Skeleton 566: invisible/invulnerable 120-tick summon with alpha fade
        // only from localAI3>=110 (alpha -26), then becomes a normal walker.
        var skel = MakeState(566, cx: 200f, cy: 200f, localAi3: 0f);
        var skelCtx = MakeCtx(tx: 300f);
        bool sawDust = false, sawGore = false;
        bool vulnerableWhileSpawning = false;
        bool realDamageFlag = false;
        bool dt120 = false, dt121 = false;
        float alpha109 = -1f, alpha110 = -1f, alpha119 = -1f;
        float velAfterSpawn = 0f;
        for (int tick = 1; tick <= 130; tick++)
        {
            skel = OldOnesArmyEnemy.StepAi107Ground(566, skel, skelCtx,
                FixedInt, HalfFloat, ref ev);
            if (ev.SkeletonDust) sawDust = true;
            if (ev.SkeletonGore) sawGore = true;
            if (tick <= 120 && !skel.DontTakeDamage)
                vulnerableWhileSpawning = true;
            if (tick == 109) alpha109 = skel.Alpha;
            if (tick == 110) alpha110 = skel.Alpha;
            if (tick == 119) alpha119 = skel.Alpha;
            if (tick == 120)
            {
                dt120 = skel.DontTakeDamage;
                AssertFloat(skel.LocalAi3).IsEqual(120f);
            }
            if (tick == 121)
            {
                dt121 = skel.DontTakeDamage;
                realDamageFlag = true;
            }
            if (tick == 130) velAfterSpawn = skel.VelocityXPx;
        }
        AssertBool(sawDust).IsTrue();
        AssertBool(sawGore).IsTrue();
        AssertBool(vulnerableWhileSpawning).IsFalse();
        AssertBool(dt120).IsTrue();
        AssertBool(dt121).IsFalse();
        AssertBool(realDamageFlag).IsTrue();
        AssertFloat(alpha109).IsEqual(255f);
        AssertFloat(alpha110).IsEqual(229f);
        AssertFloat(alpha119).IsEqual(0f);
        AssertFloat(velAfterSpawn).IsGreater(0f);
    }
}
