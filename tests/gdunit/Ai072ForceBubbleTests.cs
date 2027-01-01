using GdUnit4;
using static GdUnit4.Assertions;
using Terraria3D.entities;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI072-FORCE-BUBBLE: pure coverage for vanilla NPC 384 AI_072
/// (NPC.cs 29569-29585), HitEffect 384 (70483-70497) and NPC 383 bubble
/// spawn/immunity/180-tick cooldown lifecycle (NPC.cs 47608-47631).
/// </summary>
[TestSuite]
public partial class Ai072ForceBubbleTests
{
    private static MartianForceBubble.Ai072State Bubble(
        MartianForceBubble.Ai072Events ev, bool ownerActive, bool ownerIsOfficer = true)
    {
        var state = new MartianForceBubble.Ai072State
        {
            Ai0 = 7f,
            Active = true,
            Mode = MartianForceBubble.Ai072Mode.Following,
        };
        return MartianForceBubble.StepAi072(state, new MartianForceBubble.Ai072Context
        {
            OwnerActive = ownerActive,
            OwnerTypeIsOfficer383 = ownerIsOfficer,
        }, ev);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai072FollowsOwnerWithZeroVelocityAndCyanLight()
    {
        AssertInt(MartianForceBubble.Ai072NpcId).IsEqual(384);
        AssertInt(MartianForceBubble.Ai072OwnerNpcId).IsEqual(383);
        AssertInt(MartianForceBubble.Ai072LifeMax).IsEqual(1000);
        AssertInt(MartianForceBubble.Ai072Defense).IsEqual(20);
        AssertInt(MartianForceBubble.Ai072WidthPx).IsEqual(18);
        AssertInt(MartianForceBubble.Ai072HeightPx).IsEqual(40);
        AssertFloat(MartianForceBubble.Ai072LightR).IsEqual(0.1f);
        AssertFloat(MartianForceBubble.Ai072LightG).IsEqual(0.5f);
        AssertFloat(MartianForceBubble.Ai072LightB).IsEqual(0.7f);

        var ev = new MartianForceBubble.Ai072Events();
        var state = Bubble(ev, ownerActive: true);
        AssertInt((int)state.Mode).IsEqual((int)MartianForceBubble.Ai072Mode.Following);
        AssertBool(state.Active).IsTrue();
        AssertBool(state.ZeroVelocity).IsTrue();
        AssertBool(ev.FollowOwner).IsTrue();
        AssertBool(ev.ZeroVelocity).IsTrue();
        AssertBool(ev.AddLight).IsTrue();
        AssertBool(ev.Deactivate).IsFalse();
        AssertBool(ev.RunHitEffect).IsFalse();
        AssertBool(ev.SetLifeZero).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Ai072OwnerGoneRunsHitEffectDeactivatesAndSetsLifeZero()
    {
        foreach (var (active, officer) in new[] { (false, true), (true, false), (false, false) })
        {
            var ev = new MartianForceBubble.Ai072Events();
            var state = Bubble(ev, ownerActive: active, ownerIsOfficer: officer);
            AssertInt((int)state.Mode).IsEqual((int)MartianForceBubble.Ai072Mode.Vanished);
            AssertBool(state.Active).IsFalse();
            AssertBool(state.ZeroVelocity).IsFalse();
            AssertBool(ev.SetLifeZero).IsTrue();
            AssertBool(ev.RunHitEffect).IsTrue();
            AssertBool(ev.Deactivate).IsTrue();
            AssertBool(ev.FollowOwner).IsFalse();
            AssertBool(ev.ZeroVelocity).IsFalse();
            AssertBool(ev.AddLight).IsFalse();
        }

        // HitEffect 384 hit loop iterations: while i < dmg / lifeMax * 50.
        AssertInt(MartianForceBubble.Ai072HitDustIterations(25, 1000)).IsEqual(2);
        AssertInt(MartianForceBubble.Ai072HitDustIterations(50, 1000)).IsEqual(3);
        AssertInt(MartianForceBubble.Ai072HitDustIterations(20, 1000)).IsEqual(1);
        AssertInt(MartianForceBubble.Ai072HitDustIterations(0, 1000)).IsEqual(0);
        AssertInt(MartianForceBubble.Ai072HitDustIterations(1000, 1000)).IsEqual(50);
        AssertInt(MartianForceBubble.Ai072HitDustCount(25, 1000)).IsEqual(2);
        AssertInt(MartianForceBubble.Ai072DeathDustCount).IsEqual(70);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OfficerBubbleSpawnImmunityAndExact180TickCooldownCadence()
    {
        var ev = new MartianForceBubble.OfficerBubbleEvents();
        var state = new MartianForceBubble.OfficerBubbleState();
        var canSpawn = new MartianForceBubble.OfficerBubbleContext
        {
            BubbleActive = false,
            CanSpawn = true,
        };

        // First AI tick: ai[2]==0 && localAI[0]==0 -> spawn bubble, linked & immune.
        state = MartianForceBubble.StepOfficerBubble(state, canSpawn, ev);
        AssertBool(ev.SpawnBubble).IsTrue();
        AssertBool(state.BubbleSlotAssigned).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(-1f);
        AssertBool(state.Immune).IsTrue();
        AssertBool(ev.Immune).IsTrue();
        AssertBool(ev.ImmuneChanged).IsTrue();

        // While the bubble remains active it stays linked and immune with no events.
        var activeCtx = new MartianForceBubble.OfficerBubbleContext
        {
            BubbleActive = true,
            CanSpawn = true,
        };
        state = MartianForceBubble.StepOfficerBubble(state, activeCtx, ev);
        AssertBool(ev.SpawnBubble).IsFalse();
        AssertBool(ev.ClearSlot).IsFalse();
        AssertFloat(state.LocalAi0).IsEqual(-1f);
        AssertBool(state.Immune).IsTrue();
        AssertBool(ev.ImmuneChanged).IsFalse();
        AssertBool(ev.CooldownStarted).IsFalse();

        // Bubble died: tick clears ai[2], starts localAI[0] 180 then decrements to 179.
        var deadCtx = new MartianForceBubble.OfficerBubbleContext
        {
            BubbleActive = false,
            CanSpawn = true,
        };
        state = MartianForceBubble.StepOfficerBubble(state, deadCtx, ev);
        AssertBool(ev.ClearSlot).IsTrue();
        AssertBool(ev.CooldownStarted).IsTrue();
        AssertBool(ev.CooldownTicked).IsTrue();
        AssertBool(state.BubbleSlotAssigned).IsFalse();
        AssertBool(state.Immune).IsFalse();
        AssertBool(ev.ImmuneChanged).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(179f);
        AssertInt(ev.CooldownRemaining).IsEqual(179);

        // 178 more ticks take localAI0 to 1, no spawn.
        for (int i = 0; i < 178; i++)
        {
            state = MartianForceBubble.StepOfficerBubble(state, deadCtx, ev);
            AssertBool(ev.SpawnBubble).IsFalse();
        }
        AssertFloat(state.LocalAi0).IsEqual(1f);
        // Tick 180 decrements 1 -> 0 without deploying (spawn check precedes decrement).
        state = MartianForceBubble.StepOfficerBubble(state, deadCtx, ev);
        AssertFloat(state.LocalAi0).IsEqual(0f);
        AssertBool(ev.SpawnBubble).IsFalse();
        AssertBool(state.Immune).IsFalse();
        // Tick 181 sees ai[2]==0 && localAI[0]==0 -> deploys again immediately.
        state = MartianForceBubble.StepOfficerBubble(state, deadCtx, ev);
        AssertBool(ev.SpawnBubble).IsTrue();
        AssertBool(state.BubbleSlotAssigned).IsTrue();
        AssertFloat(state.LocalAi0).IsEqual(-1f);
        AssertBool(state.Immune).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OfficerNoSpawnKeepsReadyStateAndFailedSlotEntersCooldown()
    {
        var ev = new MartianForceBubble.OfficerBubbleEvents();
        var blocked = new MartianForceBubble.OfficerBubbleContext
        {
            BubbleActive = false,
            CanSpawn = false,
        };
        var state = new MartianForceBubble.OfficerBubbleState();
        for (int i = 0; i < 5; i++)
        {
            state = MartianForceBubble.StepOfficerBubble(state, blocked, ev);
            AssertBool(ev.SpawnBubble).IsFalse();
            AssertFloat(state.LocalAi0).IsEqual(0f);
            AssertBool(state.BubbleSlotAssigned).IsFalse();
            AssertBool(state.Immune).IsFalse();
        }

        // A linked slot whose bubble node is inactive/invalid is cleared next tick.
        var linked = new MartianForceBubble.OfficerBubbleState
        {
            BubbleSlotAssigned = true,
            LocalAi0 = -1f,
            Immune = true,
        };
        linked = MartianForceBubble.StepOfficerBubble(linked, blocked, ev);
        AssertBool(ev.ClearSlot).IsTrue();
        AssertBool(ev.CooldownStarted).IsTrue();
        AssertBool(ev.SpawnBubble).IsFalse();
        AssertFloat(linked.LocalAi0).IsEqual(179f);
    }
}
