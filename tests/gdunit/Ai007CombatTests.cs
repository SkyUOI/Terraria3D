using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-DANGER-MELEE: pure danger scan (NPC.cs 45210-45345),
/// combat tables (NPCID.cs 5342-5350), melee swing (NPC.cs 46523-46636,
/// 55993-56093) and attack trigger (NPC.cs 46700-46998).
/// </summary>
[TestSuite]
public partial class Ai007CombatTests
{
    private static int NextZero(int min, int maxExclusive) => min;
    private static int NextFive(int min, int maxExclusive) =>
        Math.Clamp(5, min, Math.Max(min, maxExclusive - 1));
    private static int NextTwo(int min, int maxExclusive) =>
        Math.Clamp(2, min, Math.Max(min, maxExclusive - 1));

    [TestCase]
    [RequireGodotRuntime]
    public void DangerScanFiltersAndSelectsNearestLeftAndRightTargets()
    {
        var stylist = Ai007Town.ResolveProfile("Stylist");
        AssertInt(stylist.NpcId).IsEqual(353);
        AssertInt(stylist.AttackType).IsEqual(3);
        AssertInt(stylist.AttackTime).IsEqual(12);
        AssertFloat(stylist.DangerDetectRange).IsEqual(60f);
        AssertFloat(stylist.PrettySafe).IsEqual(-1f);

        var candidates = new[]
        {
            new Ai007Town.ThreatCandidate
            {
                Slot = 1, CenterXPx = -80f, DistancePx = 80f, Active = true,
                Chaseable = true, CanHitLine = true,
            },
            new Ai007Town.ThreatCandidate
            {
                Slot = 2, CenterXPx = 30f, DistancePx = 40f, Active = true,
                Chaseable = false, CanHitLine = true,
            },
            new Ai007Town.ThreatCandidate
            {
                Slot = 3, CenterXPx = -50f, DistancePx = 55f, Active = true,
                Chaseable = true, CanHitLine = true,
            },
            new Ai007Town.ThreatCandidate
            {
                Slot = 4, CenterXPx = -10f, DistancePx = 10f, Active = true,
                Friendly = true, Chaseable = true, CanHitLine = true,
            },
            new Ai007Town.ThreatCandidate
            {
                Slot = 5, CenterXPx = -20f, DistancePx = 20f, Active = true,
                IsCritterThatCanTurnOnPlayer = true, Chaseable = true,
                CanHitLine = true,
            },
            new Ai007Town.ThreatCandidate
            {
                Slot = 6, CenterXPx = 40f, DistancePx = 45f, Active = true,
                NoTileCollide = true, Chaseable = true, CanHitLine = false,
            },
            new Ai007Town.ThreatCandidate
            {
                Slot = 7, CenterXPx = 1f, DistancePx = 1f, Active = false,
                Chaseable = true, CanHitLine = true,
            },
        };
        var scan = Ai007Town.ScanDanger(stylist, 0f, 0f, false,
            candidates, ReadOnlySpan<Ai007Town.StinkyPlayerCandidate>.Empty);
        AssertBool(scan.ThreatNearby).IsTrue();
        AssertBool(scan.ThreatStinky).IsFalse();
        // Right non-chaseable nearest (dx 30) sets num14 but no slot; left
        // chaseable slot 3 (dx -50) wins slot; direction picks nearer side 30.
        AssertInt(scan.Direction).IsEqual(1);
        AssertInt(scan.LeftSlot).IsEqual(3);
        AssertInt(scan.RightSlot).IsEqual(-1);
        AssertBool(scan.LeftReachable).IsTrue();
        AssertFloat(scan.NearestAbsDxPx).IsEqual(30f);

        // Talking + AttackType 3 expands num12 to 250 only for SeenThreat;
        // flag16 still requires Distance < DangerDetectRange (60).
        var far = new[]
        {
            new Ai007Town.ThreatCandidate
            {
                Slot = 9, CenterXPx = 100f, DistancePx = 100f, Active = true,
                Chaseable = true, CanHitLine = true,
            },
        };
        var talkingScan = Ai007Town.ScanDanger(stylist, 0f, 0f, true,
            far, ReadOnlySpan<Ai007Town.StinkyPlayerCandidate>.Empty);
        AssertBool(talkingScan.SeenThreat).IsTrue();
        AssertBool(talkingScan.ThreatNearby).IsFalse();
        AssertInt(talkingScan.Direction).IsEqual(0);

        // SkeletonMerchant (453) ignores skeleton enemies.
        var skeletonMerchant = Ai007Town.ResolveProfile("SkeletonMerchant");
        var skeletonScan = Ai007Town.ScanDanger(skeletonMerchant, 0f, 0f,
            false,
            new[]
            {
                new Ai007Town.ThreatCandidate
                {
                    Slot = 10, CenterXPx = -20f, DistancePx = 20f,
                    Active = true, Chaseable = true, CanHitLine = true,
                    IsSkeleton = true,
                },
                new Ai007Town.ThreatCandidate
                {
                    Slot = 11, CenterXPx = 100f, DistancePx = 100f,
                    Active = true, Chaseable = true, CanHitLine = true,
                },
            },
            ReadOnlySpan<Ai007Town.StinkyPlayerCandidate>.Empty);
        AssertBool(skeletonScan.ThreatNearby).IsTrue();
        AssertInt(skeletonScan.Direction).IsEqual(1);
        AssertInt(skeletonScan.RightSlot).IsEqual(11);
        AssertInt(skeletonScan.LeftSlot).IsEqual(-1);

        // Stinky player fallback only when no enemy threat exists.
        var guide = Ai007Town.ResolveProfile("Guide");
        var stinky = new[]
        {
            new Ai007Town.StinkyPlayerCandidate
            {
                Slot = 1000, Active = true, Stinky = true,
                CenterXPx = -100f, DistancePx = 100f,
            },
        };
        var playerScan = Ai007Town.ScanDanger(guide, 0f, 0f, false,
            ReadOnlySpan<Ai007Town.ThreatCandidate>.Empty, stinky);
        AssertBool(playerScan.ThreatNearby).IsTrue();
        AssertBool(playerScan.ThreatStinky).IsTrue();
        AssertInt(playerScan.Direction).IsEqual(-1);
        AssertInt(playerScan.LeftSlot).IsEqual(1000);
        AssertBool(playerScan.LeftReachable).IsTrue();

        var enemyAndPlayer = Ai007Town.ScanDanger(guide, 0f, 0f, false,
            new[]
            {
                new Ai007Town.ThreatCandidate
                {
                    Slot = 1, CenterXPx = 200f, DistancePx = 200f,
                    Active = true, Chaseable = true, CanHitLine = true,
                },
            }, stinky);
        AssertBool(enemyAndPlayer.ThreatStinky).IsFalse();
        AssertInt(enemyAndPlayer.RightSlot).IsEqual(1);
        AssertInt(enemyAndPlayer.LeftSlot).IsEqual(-1);
        AssertInt(enemyAndPlayer.Direction).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DangerScanTransitionsPrettySafeFleeAndPartnerWake()
    {
        var guide = Ai007Town.ResolveProfile("Guide");
        AssertFloat(guide.PrettySafe).IsEqual(200f);
        var state = new Ai007Town.State
        {
            PositionXPx = 100f,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var ctx = new Ai007Town.Context
        {
            SocialEnabled = false,
            ThreatNearby = true,
            ThreatDirection = 1,
            ThreatNearestAbsDxPx = 300f,
            ThreatRightSlot = 1,
            ThreatRightReachable = true,
        };
        // PrettySafe 200 < nearest threat dx 300 clears flag16 before the
        // state branches: no flee transition, state 0 idle countdown runs.
        var safe = Ai007Town.Step(state, guide, ctx, NextZero);
        AssertFloat(safe.Ai0).IsEqual(0f);
        AssertFloat(safe.Ai1).IsEqual(499f);
        AssertInt(safe.Direction).IsEqual(1);

        // Threat inside PrettySafe (dx 100): transition to state 1 fleeing
        // opposite threat direction (+1 -> direction -1), then state 1 runs
        // in the same tick (ai1 120 -> 119, velocity accelerates left).
        ctx.ThreatNearestAbsDxPx = 100f;
        var flee = Ai007Town.Step(state, guide, ctx, NextZero);
        AssertFloat(flee.Ai0).IsEqual(1f);
        AssertFloat(flee.Ai1).IsEqual(119f);
        AssertInt(flee.Direction).IsEqual(-1);
        AssertFloat(flee.VelocityXPx).IsEqualApprox(-0.1f, 0.0001f);

        // ai0=8 facing away from the threat re-enters state 1 with timer 300.
        var retreat = new Ai007Town.State
        {
            PositionXPx = 100f,
            Ai0 = 8f,
            Ai1 = 240f,
            Direction = -1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var restarted = Ai007Town.Step(retreat, guide, ctx, NextZero);
        AssertFloat(restarted.Ai0).IsEqual(1f);
        AssertFloat(restarted.Ai1).IsEqual(299f);
        AssertInt(restarted.Direction).IsEqual(-1);

        // Paired social state 3 wakes the partner (ai0=1, ai1=120+Next(120),
        // direction -num15) when danger interrupts the conversation.
        var stylist = Ai007Town.ResolveProfile("Stylist");
        var social = new Ai007Town.State
        {
            PositionXPx = 100f,
            Ai0 = 3f,
            Ai1 = 500f,
            Ai2 = 7f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var socialCtx = new Ai007Town.Context
        {
            SocialEnabled = false,
            ThreatNearby = true,
            ThreatDirection = -1,
            ThreatNearestAbsDxPx = 50f,
            ThreatLeftSlot = 2,
            ThreatLeftReachable = true,
        };
        var woken = Ai007Town.Step(social, stylist, socialCtx, NextFive);
        AssertBool(woken.ThreatPartnerWakeRequested).IsTrue();
        AssertInt(woken.ThreatPartnerWakeSlot).IsEqual(7);
        AssertInt(woken.ThreatPartnerWakeDirection).IsEqual(1);
        AssertInt(woken.ThreatPartnerWakeAi1).IsEqual(125);
        AssertFloat(woken.Ai0).IsEqual(1f);
        AssertFloat(woken.Ai1).IsEqual(124f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AttackTriggerMapsType3ToMeleeAndType1ToRangedState12()
    {
        var stylist = Ai007Town.ResolveProfile("Stylist");
        var state = new Ai007Town.State
        {
            PositionXPx = 100f,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var ctx = new Ai007Town.Context
        {
            SocialEnabled = true,
            CanTalk = false,
            ThreatNearby = true,
            ThreatDirection = -1,
            ThreatLeftSlot = 1,
            ThreatLeftReachable = true,
            CombatAttackChanceScale = 2f,
            CombatDamageScale = 1f,
            TownNpcDifficultyMultiplier = 1f,
        };
        var attacked = Ai007Town.Step(state, stylist, ctx, NextZero);
        AssertFloat(attacked.Ai0).IsEqual(15f);
        AssertFloat(attacked.Ai1).IsEqual(12f);
        AssertFloat(attacked.LocalAi2).IsEqual(1f);
        AssertFloat(attacked.Ai2).IsEqual(0f);
        AssertFloat(attacked.LocalAi3).IsEqual(0f);
        AssertInt(attacked.Direction).IsEqual(-1);

        // Guide is AttackType 1: trigger enters ranged state 12 (aim Y inside
        // ±0.5), not melee state 15.
        var guide = Ai007Town.ResolveProfile("Guide");
        AssertInt(guide.AttackType).IsEqual(1);
        var guideState = new Ai007Town.State
        {
            PositionXPx = 100f,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var guideCtx = ctx;
        guideCtx.ThreatRightSlot = -1;
        guideCtx.ThreatRightReachable = false;
        var guided = Ai007Town.Step(guideState, guide, guideCtx, NextZero);
        AssertFloat(guided.Ai0).IsEqual(12f);
        AssertFloat(guided.Ai1).IsEqual(30f);
        AssertFloat(guided.LocalAi2).IsEqual(1f);
        AssertInt(guided.Direction).IsEqual(-1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MeleeState15SwingRectDamageCooldownAndRetargetMatchVanilla()
    {
        var stylist = Ai007Town.ResolveProfile("Stylist");
        // ComputeSwingRect phases for 32x32 weapon, NPC height 40.
        var swingState = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Direction = 1,
        };
        swingState.Ai1 = 5f;
        Ai007Town.ComputeSwingRect(stylist, swingState,
            out float ex, out float ey, out float ew, out float eh);
        AssertFloat(ex).IsEqual(106f);
        AssertFloat(ey).IsEqual(88f);
        AssertFloat(ew).IsEqual(44f);
        AssertFloat(eh).IsEqual(35f);
        swingState.Ai1 = 10f;
        Ai007Town.ComputeSwingRect(stylist, swingState,
            out ex, out ey, out ew, out eh);
        AssertFloat(ex).IsEqual(106f);
        AssertFloat(ey).IsEqual(58f);
        AssertFloat(ew).IsEqual(32f);
        AssertFloat(eh).IsEqual(32f);
        swingState.Ai1 = 20f;
        swingState.Direction = -1;
        Ai007Town.ComputeSwingRect(stylist, swingState,
            out ex, out ey, out ew, out eh);
        AssertFloat(ex).IsEqual(78f);
        AssertFloat(ey).IsEqual(46f);
        AssertFloat(ew).IsEqual(64f);
        AssertFloat(eh).IsEqual(44f);

        // End of attack: early-phase swing rect (ai1 1 -> 0), damage/kb,
        // cooldown reset uses integer cooldownBase/2 + Next(8) = 7+2=9.
        var s = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Direction = -1,
            Ai0 = 15f,
            Ai1 = 1f,
            VelocityXPx = 1f,
            VelocityYPx = 0f,
        };
        var quiet = new Ai007Town.Context { SocialEnabled = false };
        var ended = Ai007Town.Step(s, stylist, quiet, NextTwo);
        AssertBool(ended.AttackSwingActive).IsTrue();
        AssertFloat(ended.AttackSwingRectXPx).IsEqual(50f);
        AssertFloat(ended.AttackSwingRectYPx).IsEqual(88f);
        AssertFloat(ended.AttackSwingRectWidthPx).IsEqual(44f);
        AssertFloat(ended.AttackSwingRectHeightPx).IsEqual(35f);
        AssertInt(ended.AttackDamage).IsEqual(10);
        AssertFloat(ended.AttackKnockback).IsEqual(5f);
        AssertInt(ended.AttackDirection).IsEqual(-1);
        AssertFloat(ended.VelocityXPx).IsEqualApprox(0.8f, 0.0001f);
        AssertFloat(ended.Ai0).IsEqual(0f);
        AssertFloat(ended.Ai1).IsEqual(17f);
        AssertFloat(ended.LocalAi1).IsEqual(9f);
        AssertFloat(ended.LocalAi3).IsEqual(9f);

        // TaxCollector 441: 28x28, base 9 dmg / 3.5 kb, damage scale 1.5,
        // expert multiplier 1.5 => (int)20.25 = 20; GivenName Andrew doubles
        // base damage and knockback.
        var tax = Ai007Town.ResolveProfile("TaxCollector");
        AssertInt(tax.AttackType).IsEqual(3);
        AssertInt(tax.AttackTime).IsEqual(15);
        var taxCtx = new Ai007Town.Context
        {
            SocialEnabled = false,
            CombatDamageScale = 1.5f,
            TownNpcDifficultyMultiplier = 1.5f,
        };
        var taxState = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Direction = 1,
            Ai0 = 15f,
            Ai1 = 6f,
            VelocityYPx = 0f,
        };
        var taxHit = Ai007Town.Step(taxState, tax, taxCtx, NextTwo);
        AssertInt(taxHit.AttackDamage).IsEqual(20);
        AssertFloat(taxHit.AttackKnockback).IsEqual(3.5f);
        AssertFloat(taxHit.AttackSwingRectXPx).IsEqual(104f);
        AssertFloat(taxHit.AttackSwingRectYPx).IsEqual(90f);
        AssertFloat(taxHit.AttackSwingRectWidthPx).IsEqual(39f);
        AssertFloat(taxHit.AttackSwingRectHeightPx).IsEqual(30f);
        taxCtx.GivenNameIsAndrew = true;
        var taxAndrew = Ai007Town.Step(taxState, tax, taxCtx, NextTwo);
        AssertInt(taxAndrew.AttackDamage).IsEqual(40);
        AssertFloat(taxAndrew.AttackKnockback).IsEqual(7f);

        // End with threat: cannot hit 32px away and LocalAi2==8 triggers
        // retarget to the reachable opposite-side slot, keeping state 15.
        var chase = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Direction = -1,
            Ai0 = 15f,
            Ai1 = 1f,
            LocalAi2 = 8f,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var chaseCtx = new Ai007Town.Context
        {
            SocialEnabled = false,
            ThreatNearby = true,
            ThreatDirection = -1,
            ThreatLeftSlot = 1,
            ThreatLeftReachable = false,
            ThreatRightSlot = 2,
            ThreatRightReachable = true,
            ThreatAwayPathClear = false,
        };
        var retargeted = Ai007Town.Step(chase, stylist, chaseCtx, NextTwo);
        AssertFloat(retargeted.Ai0).IsEqual(15f);
        AssertFloat(retargeted.Ai1).IsEqual(12f);
        AssertInt(retargeted.Direction).IsEqual(1);
    }
}
