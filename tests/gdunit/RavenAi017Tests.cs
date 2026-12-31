using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI017-RAVEN: pure AI_017 trigger-box and shared flight regressions for
/// NPC 301 Raven (NPC.cs 10648-10659, 20342-20435) alongside Vulture 61.
/// </summary>
[TestSuite]
public partial class RavenAi017Tests
{
    [TestCase]
    [RequireGodotRuntime]
    public void RavenAndVultureTriggerBoxDimensionsMatchVanilla()
    {
        AssertFloat(Enemy.VultureTriggerHalfWidthPx).IsEqual(128f);
        AssertFloat(Enemy.VultureTriggerHalfHeightPx).IsEqual(139f);
        AssertFloat(Enemy.RavenTriggerHalfHeightPx).IsEqual(134f);
        AssertFloat(Enemy.ResolveVultureTriggerHalfHeightPx("Vulture")).IsEqual(139f);
        AssertFloat(Enemy.ResolveVultureTriggerHalfHeightPx("Raven")).IsEqual(134f);
        AssertFloat(Enemy.ResolveVultureTriggerHalfHeightPx(null)).IsEqual(139f);

        // Raven vertical box: 13 (h/2) + 100 + 21 (player h/2) = 134 px.
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(0f, 134f, 0f), Enemy.RavenTriggerHalfHeightPx)).IsTrue();
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(0f, 134.01f, 0f), Enemy.RavenTriggerHalfHeightPx)).IsFalse();
        // 136 px is outside Raven's box but inside Vulture's 139 px box.
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(0f, 136f, 0f), Enemy.RavenTriggerHalfHeightPx)).IsFalse();
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(0f, 136f, 0f), Enemy.VultureTriggerHalfHeightPx)).IsTrue();
        // Both share width 36 -> horizontal half box 18 + 100 + 10 = 128 px.
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(128f, 0f, 0f), Enemy.RavenTriggerHalfHeightPx)).IsTrue();
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(-128f, 0f, 0f), Enemy.RavenTriggerHalfHeightPx)).IsTrue();
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(128.1f, 0f, 0f), Enemy.RavenTriggerHalfHeightPx)).IsFalse();
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(0f, 0f, -128f), Enemy.RavenTriggerHalfHeightPx)).IsTrue();
        AssertBool(Enemy.IsVulturePlayerInTriggerBoxPx(
            new Vector3(0f, 0f, 128.1f), Enemy.RavenTriggerHalfHeightPx)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RavenSharedFlightTakeoffAndSteeringMatchesVanillaAi017()
    {
        var takeoff = Enemy.StepVultureState(new Enemy.VultureState(),
            new Vector3(300f, 0f, 0f), playerInTriggerBox: true, damaged: false,
            wet: false, gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertBool(takeoff.Airborne).IsTrue();
        AssertFloat(takeoff.VelocityPxPerTick.Y).IsEqualApprox(6f, 0.0001f);

        var flight = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true },
            new Vector3(300f, 0f, 0f), playerInTriggerBox: false, damaged: false,
            wet: false, gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(flight.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(flight.VelocityPxPerTick.Y).IsEqualApprox(0.05f, 0.0001f);

        var damped = Enemy.StepVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(0f, -1f, 0f) },
            Vector3.Zero, playerInTriggerBox: false, damaged: false, wet: true,
            gravityPxPerTickSq: Enemy.VultureDefaultGravityPxPerTickSq);
        AssertFloat(damped.VelocityPxPerTick.Y).IsEqualApprox(-0.393f, 0.001f);

        var bounced = Enemy.BounceVultureState(
            new Enemy.VultureState { Airborne = true, VelocityPxPerTick = new Vector3(3f, 0f, 0f) },
            new Vector3(-1f, 0f, 0f));
        AssertFloat(bounced.VelocityPxPerTick.X).IsEqualApprox(-2f, 0.0001f);
    }
}
