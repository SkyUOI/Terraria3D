using System;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI088-MOTHRON-EXACT: pure vanilla 1.4.6.2 AI_088 sign/approach/lay
/// corrections for NPC 477 Mothron.
/// </summary>
[TestSuite]
public partial class MothronAi088Tests
{
    private const float Px = 1f / 32f;

    [TestCase]
    [RequireGodotRuntime]
    public void MothronAi088ChargeAimAndSwoopOffsetsUseGodotUp()
    {
        Vector3 targetDelta = new(1f, 2f, 3f);
        Vector3 aim = MothronEnemy.ResolveMothronAi088ChargeAim(targetDelta, Px);
        AssertFloat(aim.X).IsEqual(1f);
        AssertFloat(aim.Y).IsEqualApprox(2f + 20f * Px, 0.0001f);
        AssertFloat(aim.Z).IsEqual(3f);

        // Boss left of target -> flat points right, side is left (-400px).
        Vector3 left = MothronEnemy.ResolveMothronAi088SwoopDestination(
            new Vector3(0f, 2f, 0f), new Vector3(-10f, 2f, 0f), Px);
        AssertFloat(left.X).IsEqualApprox(-400f * Px, 0.0001f);
        AssertFloat(left.Y).IsEqualApprox(2f + 12f * Px, 0.0001f);
        AssertFloat(left.Z).IsEqual(0f);

        // Boss right of target -> side is right (+400px).
        Vector3 right = MothronEnemy.ResolveMothronAi088SwoopDestination(
            new Vector3(0f, 2f, 0f), new Vector3(10f, 2f, 0f), Px);
        AssertFloat(right.X).IsEqualApprox(400f * Px, 0.0001f);
        AssertFloat(right.Y).IsEqualApprox(2f + 12f * Px, 0.0001f);

        AssertFloat(MothronEnemy.ResolveMothronAi088DespawnUpWorld())
            .IsEqualApprox(8f * 1.875f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MothronAi088EggApproachSpeedSmoothingAndClampMatchVanilla()
    {
        AssertFloat(MothronEnemy.ResolveMothronAi088EggApproachSpeedPx(0f))
            .IsEqualApprox(6f, 0.0001f);
        AssertFloat(MothronEnemy.ResolveMothronAi088EggApproachSpeedPx(150f))
            .IsEqualApprox(7f, 0.0001f);
        AssertFloat(MothronEnemy.ResolveMothronAi088EggApproachSpeedPx(600f))
            .IsEqualApprox(10f, 0.0001f);
        AssertFloat(MothronEnemy.ResolveMothronAi088EggApproachSpeedPx(1500f))
            .IsEqualApprox(10f, 0.0001f);

        // dist 300px -> speedPx 8 -> speedWorld 15; smoothing 10 from rest = 1.5.
        Vector3 v1 = MothronEnemy.StepMothronAi088EggApproachVelocity(
            Vector3.Zero, new Vector3(300f * Px, 0f, 0f), Px);
        AssertFloat(v1.X).IsEqualApprox(1.5f, 0.0001f);

        // Existing velocity far above max (speedPx 6 -> 11.25 world/s) clamps.
        Vector3 clamped = MothronEnemy.StepMothronAi088EggApproachVelocity(
            new Vector3(100f, 0f, 0f), Vector3.Zero, Px);
        AssertFloat(clamped.Length()).IsEqualApprox(6f * 1.875f, 0.0001f);

        AssertInt(MothronEnemy.ResolveMothronAi088EggLayTicks(false)).IsEqual(70);
        AssertInt(MothronEnemy.ResolveMothronAi088EggLayTicks(true)).IsEqual(52);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MothronAi088EggLayVelocityClampsTo4PxAndSmoothsHalfMatchVanilla()
    {
        // 32px away -> desired 4 px/tick (7.5 world/s); from rest next = 3.75.
        Vector3 v1 = MothronEnemy.StepMothronAi088EggLayVelocity(
            Vector3.Zero, new Vector3(32f * Px, 0f, 0f), Px);
        AssertFloat(v1.X).IsEqualApprox(3.75f, 0.0001f);
        AssertFloat(v1.Length()).IsLessEqual(7.5f + 0.001f);

        // 2px away (<4) uses exact 2px vector: desired 3.75 world/s, next 1.875.
        Vector3 close = MothronEnemy.StepMothronAi088EggLayVelocity(
            Vector3.Zero, new Vector3(2f * Px, 0f, 0f), Px);
        AssertFloat(close.X).IsEqualApprox(1.875f, 0.0001f);

        // Overspeed velocity clamps after averaging.
        Vector3 clamped = MothronEnemy.StepMothronAi088EggLayVelocity(
            new Vector3(20f, 0f, 0f), new Vector3(32f * Px, 0f, 0f), Px);
        AssertFloat(clamped.Length()).IsEqualApprox(4f * 1.875f, 0.0001f);
    }
}
