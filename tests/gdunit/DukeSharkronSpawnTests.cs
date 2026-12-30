using System.Collections.Generic;
using GdUnit4;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// BOSS-DUKE-SHARKNADO-SPAWN: pure vanilla Projectile AI_64 384 Sharknado and
/// 386 Cthulhunado spawn-chain schedule tests (Sharkron 372 every 4th step,
/// Sharkron2 373 every 2nd step, width/vertical offset scaling).
/// </summary>
[TestSuite]
public partial class DukeSharkronSpawnTests
{
    private static List<(int Tick, float Width, float Offset)> Run(
        BossHazardProjectile.DukeTornadoState state, int ticks, out BossHazardProjectile.DukeTornadoState final)
    {
        var events = new List<(int, float, float)>();
        for (int tick = 1; tick <= ticks; tick++)
        {
            state = BossHazardProjectile.StepDukeTornadoState(state);
            if (state.SpawnMinionThisTick)
                events.Add((tick, state.MinionWidthPx, state.MinionVerticalOffsetPx));
        }
        final = state;
        return events;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Sharknado384SpawnsThreeSharkronsAt42_78_114Ticks()
    {
        var state = new BossHazardProjectile.DukeTornadoState { Kind = 1, Ai0 = 16, Ai1 = 15 };
        var events = Run(state, 200, out var final);
        AssertInt(events.Count).OverrideFailureMessage(
            "Sharknado 384 must spawn 3 Sharkrons (ai1 12/8/4)").IsEqual(3);
        AssertInt(events[0].Tick).IsEqual(42);
        AssertInt(events[1].Tick).IsEqual(78);
        AssertInt(events[2].Tick).IsEqual(114);
        AssertFloat(events[0].Width).IsEqualApprox(78f, 0.001f);
        AssertFloat(events[1].Width).IsEqualApprox(102f, 0.001f);
        AssertFloat(events[2].Width).IsEqualApprox(126f, 0.001f);
        AssertFloat(events[0].Offset).IsEqualApprox(20.68f, 0.001f);
        AssertFloat(events[1].Offset).IsEqualApprox(27.4f, 0.001f);
        AssertFloat(events[2].Offset).IsEqualApprox(34.12f, 0.001f);
        AssertInt(final.Ai1).IsEqual(0);
        AssertInt(final.Ai0).IsEqual(0);
        AssertInt(final.SpawnedMinionCount).IsEqual(3);
        AssertInt(state.SpawnedMinionCount).IsEqual(0); // pure value semantics
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Cthulhunado386SpawnsTwelveSharkron2FromTick15Every18Ticks()
    {
        var state = new BossHazardProjectile.DukeTornadoState { Kind = 2, Ai0 = 16, Ai1 = 24 };
        var events = Run(state, 300, out var final);
        AssertInt(events.Count).OverrideFailureMessage(
            "Cthulhunado 386 must spawn 12 Sharkron2 (ai1 24..2 even)").IsEqual(12);
        for (int i = 0; i < events.Count; i++)
            AssertInt(events[i].Tick).IsEqual(15 + 18 * i);
        AssertFloat(events[0].Width).IsEqualApprox(56.25f, 0.001f);
        AssertFloat(events[0].Offset).IsEqualApprox(14.734375f, 0.001f);
        AssertFloat(events[1].Width).IsEqualApprox(70.3125f, 0.001f);
        AssertFloat(events[^1].Width).IsEqualApprox(150f * 30f * 1.5f / 32f, 0.001f);
        AssertInt(final.Ai1).IsEqual(0);
        AssertInt(final.Ai0).IsEqual(0);
        AssertInt(final.SpawnedMinionCount).IsEqual(12);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ZeroOrInvalidKindAndEmptyChainDoNothing()
    {
        var invalid = new BossHazardProjectile.DukeTornadoState { Kind = 0, Ai0 = 1, Ai1 = 24 };
        var events = Run(invalid, 100, out var final);
        AssertInt(events.Count).IsEqual(0);
        AssertInt(final.Ai1).IsEqual(24);

        var empty = new BossHazardProjectile.DukeTornadoState { Kind = 2, Ai0 = 0, Ai1 = 0 };
        events = Run(empty, 100, out final);
        AssertInt(events.Count).IsEqual(0);
        AssertInt(final.Ai0).IsEqual(0);
    }
}
