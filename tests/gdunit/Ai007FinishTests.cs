using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI007-FINISH: combat-book scaling inputs, state 9 interactable tile
/// trigger (NPC.cs 46874-46890), non-pet emote partner context
/// (NPC.cs 46728-46777) and pure social/sitting state outputs.
/// </summary>
[TestSuite]
public partial class Ai007FinishTests
{
    private static Ai007Town.Context BaseCtx() => new()
    {
        SocialEnabled = true,
        CanTalk = true,
        ThreatNearby = false,
        LifeFraction = 1f,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void CombatBookScaledDamageAndChanceApplyToTownAttacks()
    {
        var stylist = Ai007Town.ResolveProfile("Stylist");
        var ctx = BaseCtx();
        ctx.CanTalk = false;
        ctx.ThreatNearby = true;
        ctx.ThreatDirection = 1;
        ctx.ThreatRightSlot = 1;
        ctx.ThreatRightReachable = true;
        ctx.ThreatRightCenterXPx = 200f;
        ctx.ThreatRightCenterYPx = 100f;
        ctx.CombatDamageScale = 1.5f; // two combat books: 1 + .25 + .25
        ctx.CombatAttackChanceScale = 1.28f; // 2 * .8 * .8
        int seenMax = -1;
        int Next(int min, int maxExclusive)
        {
            seenMax = maxExclusive;
            return 0;
        }
        var state = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var triggered = Ai007Town.Step(state, stylist, ctx, Next);
        // Stylist AttackAverageChance 1 -> int(1 * 1.28) = 1.
        AssertInt(seenMax).IsEqual(1);
        AssertFloat(triggered.Ai0).IsEqual(15f);
        var attack = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 15f,
            Ai1 = 12f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        attack = Ai007Town.Step(attack, stylist, ctx, Next);
        AssertInt(attack.AttackDamage).IsEqual(15); // int(10 * 1.5)

        // Guide ranged damage uses the same num2 scale: 12 * 1.5 = 18.
        var guide = Ai007Town.ResolveProfile("Guide");
        var rangedCtx = BaseCtx();
        rangedCtx.SocialEnabled = true;
        rangedCtx.CanTalk = false;
        rangedCtx.ThreatNearby = true;
        rangedCtx.ThreatDirection = 1;
        rangedCtx.ThreatRightSlot = 1;
        rangedCtx.ThreatRightReachable = true;
        rangedCtx.ThreatRightCenterXPx = 200f;
        rangedCtx.ThreatRightCenterYPx = 100f;
        rangedCtx.CombatDamageScale = 1.5f;
        rangedCtx.CombatAttackChanceScale = 1.28f;
        int guideSeenMax = -1;
        int GuideNext(int min, int maxExclusive)
        {
            guideSeenMax = maxExclusive;
            return 0;
        }
        var guideState = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        var g = Ai007Town.Step(guideState, guide, rangedCtx, GuideNext);
        // Guide AttackAverageChance 30 -> int(30 * 1.28) = 38.
        AssertInt(guideSeenMax).IsEqual(38);
        AssertFloat(g.Ai0).IsEqual(12f);
        var shot = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 12f,
            Ai1 = 30f,
            LocalAi3 = 0f,
            Direction = 1,
            VelocityXPx = 0f,
        };
        shot = Ai007Town.Step(shot, guide, rangedCtx, Next);
        AssertInt(shot.AttackProjectileDamage).IsEqual(18);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void State9InteractableTriggerAndExitMatchVanilla()
    {
        var cat = Ai007Town.ResolveProfile("TownDog");
        AssertInt(cat.NpcId).IsEqual(638);
        var ctx = BaseCtx();
        ctx.InteractableAheadAvailable = true;
        ctx.InteractableAheadClear = true;
        var state = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 1f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        // TownDog skips the sitting branch (SittingNumberPositive false);
        // nextInt(600)==0 and interactable ahead enters state 9 with
        // ai1 = 40 + Next(90), facing preserved.
        var entered = Ai007Town.Step(state, cat, ctx, (min, max) => min);
        AssertFloat(entered.Ai0).IsEqual(9f);
        AssertFloat(entered.Ai1).IsEqual(40f);
        AssertFloat(entered.VelocityXPx).IsEqual(0f);
        AssertFloat(entered.VelocityYPx).IsEqualApprox(0.3f, 0.0001f);
        AssertInt(entered.Direction).IsEqual(1);
        // State 9 stationary branch counts down and resets to 0 at zero.
        var tick = entered;
        for (int i = 0; i < 39; i++)
            tick = Ai007Town.Step(tick, cat, ctx, (min, max) => min);
        AssertFloat(tick.Ai0).IsEqual(9f);
        AssertFloat(tick.Ai1).IsEqual(1f);
        tick = Ai007Town.Step(tick, cat, ctx, (min, max) => min);
        AssertFloat(tick.Ai0).IsEqual(0f);
        AssertFloat(tick.Ai1).IsEqual(60f);
        AssertFloat(tick.Ai2).IsEqual(0f);
        AssertFloat(tick.LocalAi3).IsEqual(30f);

        // No interactable ahead: social branch does nothing, state 1 runs.
        var noObjCtx = ctx;
        noObjCtx.InteractableAheadAvailable = false;
        var stayed = Ai007Town.Step(state, cat, noObjCtx, (min, max) => min);
        AssertFloat(stayed.Ai0).IsEqual(1f);
        // Blocked side (clear=false): nextInt is short-circuited, no state 9.
        var blockedCtx = ctx;
        blockedCtx.InteractableAheadClear = false;
        bool rolled = false;
        var blocked = Ai007Town.Step(state, cat, blockedCtx,
            (min, max) => { rolled = true; return 0; });
        AssertBool(rolled).IsFalse();
        AssertFloat(blocked.Ai0).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EmoteUsesNonPetPartnerContextAndExcludesPetPartner()
    {
        var guide = Ai007Town.ResolveProfile("Guide");
        var ctx = BaseCtx();
        ctx.NearbyTownPartnerAvailable = true;
        ctx.NearbyTownPartnerIsPet = true;
        ctx.NearbyTownPartnerSlot = 0;
        ctx.NearbyTownPartnerDirection = 1;
        ctx.NearbyTownPartnerNonPetAvailable = true;
        ctx.NearbyTownPartnerNonPetSlot = 1;
        ctx.NearbyTownPartnerNonPetDirection = -1;
        var state = new Ai007Town.State
        {
            PositionXPx = 100f,
            PositionYPx = 100f,
            Ai0 = 0f,
            Ai1 = 500f,
            Direction = 1,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
        };
        // Call 1: talk roll (0,300) nonzero. Call 2: emote roll (0,1800)=0.
        // Calls 3-6: multiplier/local ai values (all nonzero where valid).
        int call = 0;
        int Next(int min, int maxExclusive)
        {
            call++;
            if (call == 2) return min;
            return Math.Clamp(1, min, Math.Max(min, maxExclusive - 1));
        }
        var emote = Ai007Town.Step(state, guide, ctx, Next);
        AssertFloat(emote.Ai0).IsEqual(16f);
        AssertFloat(emote.Ai2).IsEqual(1f);
        AssertInt(emote.Direction).IsEqual(-1);
        AssertBool(emote.SocialPartnerSignalRequested).IsTrue();
        AssertInt(emote.SocialPartnerSlot).IsEqual(1);
        AssertInt(emote.SocialPartnerSignalAi0).IsEqual(17);
        AssertInt(emote.SocialPartnerDirection).IsEqual(1);
        AssertFloat(emote.LocalAi2).IsEqual(1f);
        AssertFloat(emote.LocalAi3).IsEqual(1f);

        // If the only nearby partner is a pet, no emote state is entered.
        var petOnly = ctx;
        petOnly.NearbyTownPartnerNonPetAvailable = false;
        call = 0;
        var none = Ai007Town.Step(state, guide, petOnly, Next);
        AssertFloat(none.Ai0).IsEqual(0f);
        AssertBool(none.SocialPartnerSignalRequested).IsFalse();
    }
}
