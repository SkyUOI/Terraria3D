using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI009-BURNING-WATER-CHAOS-SPHERES: pure vanilla AI_009 helpers for Burning
/// Sphere (25), Water Sphere (33), Chaos Ball (30) and Tim's Chaos Ball (665).
/// </summary>
[TestSuite]
public partial class HomingShotAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AimVelocityMatchesVanillaSpeedsAndDirection()
    {
        AssertFloat(Enemy.BurningSphereSpeedPxPerTick).IsEqual(5f);
        AssertFloat(Enemy.HomingShotDefaultSpeedPxPerTick).IsEqual(6f);
        AssertFloat(Enemy.HomingShotSpinRadiansPerTick).IsEqual(0.4f);

        var v = Enemy.AimHomingShotVelocity(new Vector3(3f, 4f, 0f), 5f);
        AssertFloat(v.Length()).IsEqualApprox(5f, 0.0001f);
        AssertFloat(v.X).IsEqualApprox(3f, 0.0001f);
        AssertFloat(v.Y).IsEqualApprox(4f, 0.0001f);
        AssertFloat(v.Z).IsEqualApprox(0f, 0.0001f);

        var v3 = Enemy.AimHomingShotVelocity(new Vector3(0f, 0f, -10f), 6f);
        AssertFloat(v3.Length()).IsEqualApprox(6f, 0.0001f);
        AssertFloat(v3.Z).IsEqualApprox(-6f, 0.0001f);

        AssertBool(Enemy.AimHomingShotVelocity(Vector3.Zero, 6f) == Vector3.Zero).IsTrue();
        AssertBool(Enemy.AimHomingShotVelocity(new Vector3(1f, 0f, 0f), 0f) == Vector3.Zero).IsTrue();
    }
}
