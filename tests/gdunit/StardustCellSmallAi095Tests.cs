using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI095-STARDUST-CELL-FINISH: pure coverage for vanilla AI_095 dust ring
/// threshold/ring count/scale radius/rolls and preserved transform/scale rules
/// (NPC.cs 33281-33321).
/// </summary>
[TestSuite]
public partial class StardustCellSmallAi095Tests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DustRingThresholdCountRadiusAndRollsMatchVanilla()
    {
        int calls = 0;
        int AlwaysSpawn(int min, int max)
        {
            calls++;
            return 1;
        }
        int NeverSpawn(int min, int max)
        {
            calls++;
            return 0;
        }

        // ai0 19 -> 20: no dust (> 20 strict).
        var edge = new LunarEnemy.Ai095State
        {
            Ai0 = 19f,
            VelocityPx = Vector3.Zero,
            Scale = 1f,
        };
        edge = LunarEnemy.StepAi095State(edge, AlwaysSpawn);
        AssertFloat(edge.Ai0).IsEqual(20f);
        AssertInt(edge.DustAttempts).IsEqual(0);
        AssertInt(edge.DustSpawned).IsEqual(0);
        AssertFloat(edge.DustRingRadiusPx).IsEqual(0f);

        // ai0 20 -> 21: ring=0, attempts 1, radius 12; roll 1 spawns dust.
        var first = new LunarEnemy.Ai095State
        {
            Ai0 = 20f,
            VelocityPx = Vector3.Zero,
            Scale = 1f,
        };
        calls = 0;
        first = LunarEnemy.StepAi095State(first, AlwaysSpawn);
        AssertInt(calls).IsEqual(1);
        AssertFloat(first.Ai0).IsEqual(21f);
        AssertInt(first.DustAttempts).IsEqual(1);
        AssertInt(first.DustSpawned).IsEqual(1);
        AssertFloat(first.DustRingRadiusPx).IsEqual(12f);

        // Roll 0 never spawns.
        var never = new LunarEnemy.Ai095State
        {
            Ai0 = 20f,
            VelocityPx = Vector3.Zero,
            Scale = 1f,
        };
        never = LunarEnemy.StepAi095State(never, NeverSpawn);
        AssertInt(never.DustAttempts).IsEqual(1);
        AssertInt(never.DustSpawned).IsEqual(0);

        // ai0 149 -> 150: num1398=1, attempts 2, radius 10; mixed rolls 1 then0.
        int roll = 0;
        int Mixed(int min, int max) => roll++ == 0 ? 1 : 0;
        var ring1 = new LunarEnemy.Ai095State
        {
            Ai0 = 149f,
            VelocityPx = Vector3.Zero,
            Scale = 1f,
        };
        ring1 = LunarEnemy.StepAi095State(ring1, Mixed);
        AssertInt(ring1.DustAttempts).IsEqual(2);
        AssertInt(ring1.DustSpawned).IsEqual(1);
        AssertFloat(ring1.DustRingRadiusPx).IsEqual(10f);
        AssertFloat(ring1.Rotation).IsEqual(0f);

        // ai0 299 -> 300: transform returns before dust/rotation and reports zero ring.
        var ready = new LunarEnemy.Ai095State
        {
            Ai0 = 299f,
            VelocityPx = new Vector3(2f, 0f, 0f),
            Rotation = 0.5f,
        };
        ready = LunarEnemy.StepAi095State(ready, AlwaysSpawn);
        AssertBool(ready.TransformReady).IsTrue();
        AssertFloat(ready.Ai0).IsEqual(300f);
        AssertFloat(ready.Scale).IsEqualApprox(1.3f, 0.0001f);
        AssertInt(ready.DustAttempts).IsEqual(0);
        AssertInt(ready.DustSpawned).IsEqual(0);
        AssertFloat(ready.DustRingRadiusPx).IsEqual(0f);
        AssertFloat(ready.Rotation).IsEqualApprox(0.5f, 0.0001f);

        // Scale/rotation/dust remain correct at ai0 74 -> 75 (25% progress).
        var mid = new LunarEnemy.Ai095State
        {
            Ai0 = 74f,
            VelocityPx = new Vector3(2f, 0f, 0f),
            Scale = 1f,
        };
        mid = LunarEnemy.StepAi095State(mid, AlwaysSpawn);
        AssertFloat(mid.Scale).IsEqualApprox(1f + 0.3f * 75f / 300f, 0.0001f);
        AssertFloat(mid.Rotation).IsEqualApprox(2f * 0.99f * 0.1f, 0.0001f);
        AssertInt(mid.DustAttempts).IsEqual(1);
        AssertInt(mid.DustSpawned).IsEqual(1);
        AssertFloat(mid.DustRingRadiusPx).IsEqual(12f);
    }
}
