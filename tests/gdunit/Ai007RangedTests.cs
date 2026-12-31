using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-RANGED: pure ranged attack states 10/12/14 (NPC.cs
/// 45924-46522, 46910-46998) and TownAttackProjectile AI/manifest tests.
/// </summary>
[TestSuite]
public partial class Ai007RangedTests
{
    private static int Zero(int min, int maxExclusive) => min;
    private static int MaxValue(int min, int maxExclusive) =>
        maxExclusive > min ? maxExclusive - 1 : min;
    private static int Five(int min, int maxExclusive) =>
        Math.Clamp(5, min, Math.Max(min, maxExclusive - 1));

    private static Ai007Town.Context ThreatCtx(bool hardMode = false)
    {
        return new Ai007Town.Context
        {
            SocialEnabled = true,
            CanTalk = false,
            ThreatNearby = true,
            ThreatDirection = 1,
            ThreatRightSlot = 1,
            ThreatRightReachable = true,
            ThreatRightCenterXPx = 200f,
            ThreatRightCenterYPx = 100f,
            ThreatRightWidthPx = 18f,
            ThreatRightHeightPx = 40f,
            CombatDamageScale = 1f,
            CombatAttackChanceScale = 2f,
            TownNpcDifficultyMultiplier = 1f,
            HardMode = hardMode,
        };
    }

    private static Ai007Town.State IdleAt(float x = 100f, float y = 100f)
    {
        return new Ai007Town.State
        {
            PositionXPx = x,
            PositionYPx = y,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State10TablesAimCadenceAndSpecialVariantsMatchVanilla()
    {
        var merchant = Ai007Town.ResolveProfile("Merchant");
        AssertInt(merchant.NpcId).IsEqual(17);
        AssertInt(merchant.AttackType).IsEqual(0);
        AssertInt(merchant.AttackTime).IsEqual(34);
        var ctx = ThreatCtx();
        var trigger = Ai007Town.Step(IdleAt(), merchant, ctx, Zero);
        AssertFloat(trigger.Ai0).IsEqual(10f);
        AssertFloat(trigger.Ai1).IsEqual(34f);
        AssertFloat(trigger.LocalAi2).IsEqual(1f);
        AssertInt(trigger.Direction).IsEqual(1);
        var quiet = ctx;
        quiet.SocialEnabled = false;
        var s = trigger;
        for (int i = 0; i < 9; i++)
        {
            s = Ai007Town.Step(s, merchant, quiet, Zero);
            AssertBool(s.AttackProjectileSpawnRequested).IsFalse();
        }
        s = Ai007Town.Step(s, merchant, quiet, Zero);
        AssertBool(s.AttackProjectileSpawnRequested).IsTrue();
        AssertInt(s.AttackProjectileId).IsEqual(48);
        AssertInt(s.AttackProjectileDamage).IsEqual(12);
        AssertFloat(s.AttackProjectileKnockback).IsEqual(1.5f);
        // Target (200,100), danger range 320, aim offset 16: aim point
        // (200, 100 - 16*200/320 = 90) from (100,100), speed 9 px/tick.
        AssertFloat(s.AttackProjectileVelocityXPx).IsEqualApprox(8.98879f, 0.001f);
        AssertFloat(s.AttackProjectileVelocityYPx).IsEqualApprox(-0.44944f, 0.001f);
        AssertFloat(s.AttackTargetCenterXPx).IsEqual(116f);
        AssertFloat(s.AttackTargetCenterYPx).IsEqual(98f);
        AssertInt(s.AttackProjectileCount).IsEqual(1);
        // Cooldown reset: 60 + Next(60) and 60/2 + Next(60).
        s.Ai1 = 1f;
        s = Ai007Town.Step(s, merchant, quiet, Five);
        AssertFloat(s.Ai0).IsEqual(0f);
        AssertFloat(s.Ai1).IsEqual(65f);
        AssertFloat(s.LocalAi1).IsEqual(35f);

        // Zoologist 633: state 10 fires 880 or hardmode/bloodmoon 929 with
        // damage *1.5, cooldown 15 + Next(10).
        var zoo = Ai007Town.ResolveProfile("BestiaryGirl");
        var zooCtx = ThreatCtx();
        zooCtx.BestiaryGirlLycantrope = true;
        var zs = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 10f,
            Ai1 = 12f,
            LocalAi3 = 0f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        zs = Ai007Town.Step(zs, zoo, zooCtx, Zero);
        AssertInt(zs.AttackProjectileId).IsEqual(929);
        AssertInt(zs.AttackProjectileDamage).IsEqual(22);
        AssertFloat(zs.AttackProjectileKnockback).IsEqual(7f);

        // Santa 142 uses 589 with extra ai1 = Next(5).
        var santa = Ai007Town.ResolveProfile("SantaClaus");
        var ss = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 10f,
            Ai1 = 34f,
            LocalAi3 = 0f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        ss = Ai007Town.Step(ss, santa, quiet, MaxValue);
        AssertInt(ss.AttackProjectileId).IsEqual(589);
        AssertFloat(ss.AttackProjectileExtraAi1).IsEqual(4f);

        // Golfer 588 projectile 721 keeps the vanilla 480 tick override.
        var golfer = Ai007Town.ResolveProfile("Golfer");
        var gs = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 10f,
            Ai1 = 19f,
            LocalAi3 = 4f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        gs = Ai007Town.Step(gs, golfer, quiet, Zero);
        AssertInt(gs.AttackProjectileId).IsEqual(721);
        AssertInt(gs.AttackProjectileTimeLeftTicks).IsEqual(480);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State12And14BurstsHardmodeAndTargetSpawnsMatchVanilla()
    {
        var guide = Ai007Town.ResolveProfile("Guide");
        var quiet = ThreatCtx();
        quiet.SocialEnabled = false;
        var s = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 12f,
            Ai1 = 30f,
            LocalAi3 = 0f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        s = Ai007Town.Step(s, guide, quiet, Zero);
        AssertBool(s.AttackProjectileSpawnRequested).IsTrue();
        AssertInt(s.AttackProjectileId).IsEqual(1);
        AssertInt(s.AttackProjectileDamage).IsEqual(12);
        AssertFloat(s.AttackProjectileKnockback).IsEqual(2.75f);
        AssertFloat(s.AttackProjectileVelocityXPx).IsEqualApprox(9.992f, 0.01f);
        AssertFloat(s.AttackProjectileVelocityYPx).IsEqualApprox(-0.39968f, 0.01f);
        AssertFloat(s.AttackProjectileRandomSpreadPx).IsEqual(0.7f);
        AssertFloat(s.AttackTargetCenterXPx).IsEqual(116f);
        AssertFloat(s.AttackTargetCenterYPx).IsEqual(98f);
        // Cooldown: 30 + Next(20) and 15 + Next(20).
        s.Ai1 = 1f;
        s = Ai007Town.Step(s, guide, quiet, Five);
        AssertFloat(s.Ai0).IsEqual(0f);
        AssertFloat(s.Ai1).IsEqual(35f);
        AssertFloat(s.LocalAi1).IsEqual(20f);

        // Hardmode Guide switches to projectile 2, damage +6, cooldown 15+Next(10).
        var hardCtx = ThreatCtx(hardMode: true);
        hardCtx.SocialEnabled = false;
        var hs = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 12f,
            Ai1 = 30f,
            LocalAi3 = 0f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        hs = Ai007Town.Step(hs, guide, hardCtx, Zero);
        AssertInt(hs.AttackProjectileId).IsEqual(2);
        AssertInt(hs.AttackProjectileDamage).IsEqual(18);

        // Pirate 229 close target uses cannonball 162 (damage 50, speed 24).
        var pirate = Ai007Town.ResolveProfile("Pirate");
        var ps = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 12f,
            Ai1 = 60f,
            LocalAi3 = 0f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        ps = Ai007Town.Step(ps, pirate, quiet, Zero);
        AssertInt(ps.AttackProjectileId).IsEqual(162);
        AssertInt(ps.AttackProjectileDamage).IsEqual(50);
        AssertFloat(ps.AttackProjectileKnockback).IsEqual(10f);
        AssertFloat(ps.AttackProjectileRandomSpreadPx).IsEqual(0.1f);

        // Wizard 108 state 14 selects a 1/2/3 burst with ±3.4 spread.
        var wizard = Ai007Town.ResolveProfile("Wizard");
        var ws = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 14f,
            Ai1 = 29f,
            LocalAi3 = 14f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        ws = Ai007Town.Step(ws, wizard, quiet, MaxValue);
        AssertInt(ws.AttackProjectileId).IsEqual(15);
        AssertInt(ws.AttackProjectileCount).IsEqual(3);
        AssertFloat(ws.AttackProjectileSpreadPx).IsEqual(3.4f);
        AssertInt(ws.AttackProjectileDamage).IsEqual(18);
        AssertFloat(ws.AttackProjectileKnockback).IsEqual(3f);

        // Princess 663 hardmode: projectile 950 spawns at random target spot,
        // damage 20, 15-tick interval; cdRange 0 handled safely.
        var princess = Ai007Town.ResolveProfile("Princess");
        var pr = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 14f,
            Ai1 = 59f,
            LocalAi3 = 14f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        pr = Ai007Town.Step(pr, princess, hardCtx, Zero);
        AssertBool(pr.AttackProjectileSpawnRequested).IsTrue();
        AssertBool(pr.AttackProjectileSpawnAtTarget).IsTrue();
        AssertInt(pr.AttackProjectileId).IsEqual(950);
        AssertInt(pr.AttackProjectileDamage).IsEqual(20);
        AssertFloat(pr.AttackTargetCenterXPx).IsEqual(200f);
        AssertFloat(pr.AttackTargetWidthPx).IsEqual(18f);
        AssertFloat(pr.AttackTargetRandomScale).IsEqual(1f);
        AssertInt(pr.AttackTargetRetries).IsEqual(5);

        // Dryad 20: 586 ward spawns at origin, base damage 0.
        var dryad = Ai007Town.ResolveProfile("Dryad");
        var ds = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 14f,
            Ai1 = 599f,
            LocalAi3 = 23f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        ds = Ai007Town.Step(ds, dryad, quiet, Zero);
        AssertInt(ds.AttackProjectileId).IsEqual(586);
        AssertInt(ds.AttackProjectileDamage).IsEqual(0);
        AssertBool(ds.AttackProjectileSpawnAtTarget).IsFalse();
        AssertFloat(ds.AttackTargetCenterXPx).IsEqual(116f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TownProjectileMetadataAndCoreAiStylesMatchVanilla()
    {
        // SetDefaults metadata samples.
        var bomb = TownAttackProjectile.CreateState(30, 0, 0, 2, 0);
        AssertInt(bomb.WidthPx).IsEqual(14);
        AssertInt(bomb.HeightPx).IsEqual(14);
        AssertInt(bomb.Penetrate).IsEqual(-1);
        AssertInt(bomb.TimeLeft).IsEqual(3600);
        var book = TownAttackProjectile.CreateState(585, 0, 0, 4, 0);
        AssertInt(book.WidthPx).IsEqual(26);
        AssertInt(book.Penetrate).IsEqual(3);
        var princess = TownAttackProjectile.CreateState(950, 0, 0, 0, 0);
        AssertInt(princess.WidthPx).IsEqual(104);
        AssertInt(princess.TimeLeft).IsEqual(180);
        AssertBool(princess.TileCollide).IsFalse();
        var bullet = TownAttackProjectile.CreateState(14, 0, 0, 10, 0);
        AssertInt(bullet.WidthPx).IsEqual(4);
        AssertInt(bullet.TimeLeft).IsEqual(600);
        AssertInt(TownAttackProjectile.ExtraUpdatesFor(14)).IsEqual(1);
        AssertInt(TownAttackProjectile.ExtraUpdatesFor(357)).IsEqual(2);
        AssertInt(TownAttackProjectile.ExtraUpdatesFor(242)).IsEqual(7);

        // AI_001 arrow 1: ai0 caps at 15 then +0.1 screen-down gravity.
        var arrow = TownAttackProjectile.CreateState(1, 0, 0, 4, 0);
        var ai = new TownAttackProjectile.AIContext();
        for (int i = 0; i < 14; i++)
            TownAttackProjectile.StepAi(ref arrow, ai);
        AssertFloat(arrow.VelocityYPx).IsEqual(0f);
        TownAttackProjectile.StepAi(ref arrow, ai);
        AssertFloat(arrow.Ai0).IsEqual(15f);
        AssertFloat(arrow.VelocityYPx).IsEqualApprox(0.1f, 0.0001f);
        TownAttackProjectile.StepAi(ref arrow, ai);
        AssertFloat(arrow.VelocityYPx).IsEqualApprox(0.2f, 0.0001f);
        // Bullet 14 has flag3=false (no gravity); 267 caps at 20 and +0.075.
        var bulletState = TownAttackProjectile.CreateState(14, 0, 0, 10, 0);
        for (int i = 0; i < 30; i++)
            TownAttackProjectile.StepAi(ref bulletState, ai);
        AssertFloat(bulletState.VelocityYPx).IsEqual(0f);
        var dart = TownAttackProjectile.CreateState(267, 0, 0, 5, 0);
        for (int i = 0; i < 20; i++)
            TownAttackProjectile.StepAi(ref dart, ai);
        AssertFloat(dart.Ai0).IsEqual(20f);
        AssertFloat(dart.VelocityYPx).IsEqualApprox(0.075f, 0.0001f);

        // AI_014 knife 24 waits ai0>5 before +0.2 gravity.
        var knife = TownAttackProjectile.CreateState(24, 0, 0, 8, 0);
        for (int i = 0; i < 5; i++)
            TownAttackProjectile.StepAi(ref knife, ai);
        AssertFloat(knife.VelocityYPx).IsEqual(0f);
        TownAttackProjectile.StepAi(ref knife, ai);
        AssertFloat(knife.Ai0).IsEqual(5f);
        AssertFloat(knife.VelocityYPx).IsEqualApprox(0.2f, 0.0001f);

        // AI_008 Wizard 15: ai1++ and +0.2 gravity once ai1>=20.
        var fire = TownAttackProjectile.CreateState(15, 0, 0, 6, 0);
        for (int i = 0; i < 19; i++)
            TownAttackProjectile.StepAi(ref fire, ai);
        AssertFloat(fire.VelocityYPx).IsEqual(0f);
        TownAttackProjectile.StepAi(ref fire, ai);
        AssertFloat(fire.Ai1).IsEqual(20f);
        AssertFloat(fire.VelocityYPx).IsEqualApprox(0.2f, 0.0001f);

        // AI_016 bomb 30 delays gravity until ai0>10.
        var b = TownAttackProjectile.CreateState(30, 0, 0, 3, 0);
        for (int i = 0; i < 10; i++)
            TownAttackProjectile.StepAi(ref b, ai);
        AssertFloat(b.VelocityYPx).IsEqual(0f);
        TownAttackProjectile.StepAi(ref b, ai);
        AssertFloat(b.Ai0).IsEqual(10f);
        AssertFloat(b.VelocityYPx).IsEqualApprox(0.2f, 0.0001f);

        // AI_109 Mechanic 582 returns to owner after 30 dead ticks.
        var wrench = TownAttackProjectile.CreateState(582, 0, 0, 10, 0);
        var owner = new TownAttackProjectile.AIContext
        {
            OwnerValid = true,
            OwnerNpcId = 124,
            OwnerCenterXPx = 0f,
            OwnerCenterYPx = 100f,
        };
        for (int i = 0; i < 31; i++)
            TownAttackProjectile.StepAi(ref wrench, owner);
        AssertFloat(wrench.Ai0).IsEqual(1f);
        TownAttackProjectile.StepAi(ref wrench, owner);
        AssertFloat(wrench.VelocityXPx).IsEqualApprox(9.6f, 0.001f);
        AssertFloat(wrench.VelocityYPx).IsEqualApprox(0.4f, 0.001f);
        owner.OwnerNpcId = 20;
        TownAttackProjectile.StepAi(ref wrench, owner);
        AssertBool(wrench.Finished).IsTrue();

        // AI_111 Dryad ward requires owner Dryad state 14 and expires at 570.
        var ward = TownAttackProjectile.CreateState(586, 0, 0, 0, 0);
        var dryadOwner = new TownAttackProjectile.AIContext
        {
            OwnerValid = true,
            OwnerNpcId = 20,
            OwnerAi0 = 14f,
        };
        for (int i = 0; i < 100; i++)
            TownAttackProjectile.StepAi(ref ward, dryadOwner);
        AssertFloat(ward.Scale).IsEqual(1f);
        for (int i = 0; i < 470; i++)
            TownAttackProjectile.StepAi(ref ward, dryadOwner);
        AssertBool(ward.Finished).IsTrue();
        var badWard = TownAttackProjectile.CreateState(586, 0, 0, 0, 0);
        dryadOwner.OwnerAi0 = 0f;
        TownAttackProjectile.StepAi(ref badWard, dryadOwner);
        AssertBool(badWard.Finished).IsTrue();

        // AI_112 Truffle spore 590 bobs with sine velocity and wraps ai0 at 180.
        var spore = TownAttackProjectile.CreateState(590, 0, 0, 0, 0);
        TownAttackProjectile.StepAi(ref spore, ai);
        AssertFloat(spore.VelocityYPx).IsEqualApprox(0.005236f, 0.0001f);
        for (int i = 0; i < 179; i++)
            TownAttackProjectile.StepAi(ref spore, ai);
        AssertFloat(spore.Ai0).IsEqual(0f);

        // AI_183 Zoologist strike decays velocity X by 0.2; AI_186 Princess
        // weapon expires after 60 ticks; AI_068 ale ticks rotation/ai0.
        var strike = TownAttackProjectile.CreateState(880, 0, 0, 10, 3);
        TownAttackProjectile.StepAi(ref strike, ai);
        AssertFloat(strike.VelocityXPx).IsEqualApprox(2f, 0.0001f);
        AssertFloat(strike.VelocityYPx).IsEqual(0f);
        var princessFx = TownAttackProjectile.CreateState(950, 0, 0, 0, 0);
        for (int i = 0; i < 59; i++)
            TownAttackProjectile.StepAi(ref princessFx, ai);
        AssertBool(princessFx.Finished).IsFalse();
        TownAttackProjectile.StepAi(ref princessFx, ai);
        AssertBool(princessFx.Finished).IsTrue();
        var ale = TownAttackProjectile.CreateState(669, 0, 0, 6, 0);
        TownAttackProjectile.StepAi(ref ale, ai);
        AssertFloat(ale.Ai0).IsEqual(1f);
        AssertFloat(ale.Rotation).IsEqualApprox(0.25f, 0.0001f);
    }
}
