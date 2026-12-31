using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-PROJECTILE-PRESSURE-PAD: vanilla Collision.SwitchTiles tile 442
/// oriented 16x10/10x16 strip hitbox and entry-only projectile trigger rules.
/// </summary>
[TestSuite]
public partial class ProjectilePressurePadRulesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void PressurePadHitboxesMatchVanillaStripOrientations()
    {
        AssertBool(ProjectilePressurePadRules.TryGetHitbox(0, out var down)).IsTrue();
        AssertVector(down.Min).IsEqual(new Vector3(0f, 0f, 0f));
        AssertVector(down.Max).IsEqual(new Vector3(1f, 0.625f, 1f));
        AssertBool(ProjectilePressurePadRules.TryGetHitbox(22, out var up)).IsTrue();
        AssertVector(up.Min).IsEqual(new Vector3(0f, 0.375f, 0f));
        AssertVector(up.Max).IsEqual(new Vector3(1f, 1f, 1f));
        AssertBool(ProjectilePressurePadRules.TryGetHitbox(44, out var left)).IsTrue();
        AssertVector(left.Min).IsEqual(new Vector3(0f, 0f, 0f));
        AssertVector(left.Max).IsEqual(new Vector3(0.625f, 1f, 1f));
        AssertBool(ProjectilePressurePadRules.TryGetHitbox(66, out var right)).IsTrue();
        AssertVector(right.Min).IsEqual(new Vector3(0.375f, 0f, 0f));
        AssertVector(right.Max).IsEqual(new Vector3(1f, 1f, 1f));
        AssertBool(ProjectilePressurePadRules.TryGetHitbox(-1, out _)).IsFalse();
        AssertBool(ProjectilePressurePadRules.TryGetHitbox(88, out _)).IsFalse();

        // Frame 0 = lower Y strip, full X and Z.
        AssertBool(ProjectilePressurePadRules.Intersects(0, new Vector3(0.5f, 0.2f, 0.5f), 0.1f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.Intersects(0, new Vector3(0.05f, 0.2f, 0.5f), 0.1f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.Intersects(0, new Vector3(0.5f, 0.8f, 0.5f), 0.1f)).IsFalse();
        AssertBool(ProjectilePressurePadRules.Intersects(0, new Vector3(0.5f, 0.2f, 1.2f), 0.1f)).IsFalse();
        // Inclusive edge (vanilla FloatIntersect).
        AssertBool(ProjectilePressurePadRules.Intersects(0, new Vector3(0.5f, 0.725f, 0.5f), 0.1f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.Intersects(0, new Vector3(0.5f, 0.726f, 0.5f), 0.1f)).IsFalse();

        // Frame 1 = upper Y; frame 2 = left X; frame 3 = right X.
        AssertBool(ProjectilePressurePadRules.Intersects(22, new Vector3(0.5f, 0.8f, 0.5f), 0.1f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.Intersects(22, new Vector3(0.5f, 0.2f, 0.5f), 0.1f)).IsFalse();
        AssertBool(ProjectilePressurePadRules.Intersects(44, new Vector3(0.2f, 0.5f, 0.5f), 0.1f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.Intersects(44, new Vector3(0.8f, 0.5f, 0.5f), 0.1f)).IsFalse();
        AssertBool(ProjectilePressurePadRules.Intersects(66, new Vector3(0.8f, 0.5f, 0.5f), 0.1f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.Intersects(66, new Vector3(0.2f, 0.5f, 0.5f), 0.1f)).IsFalse();
        AssertBool(ProjectilePressurePadRules.Intersects(88, new Vector3(0.5f, 0.5f, 0.5f), 0.1f)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PressurePadTriggerRequiresEntryNotStayOrExit()
    {
        // Entering frame 0 lower strip from above: true.
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            0, new Vector3(0.5f, 1.10f, 0.5f), new Vector3(0.5f, 0.80f, 0.5f), 0.25f)).IsTrue();
        // Already inside -> false.
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            0, new Vector3(0.5f, 0.50f, 0.5f), new Vector3(0.5f, 0.30f, 0.5f), 0.25f)).IsFalse();
        // Leaving -> false.
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            0, new Vector3(0.5f, 0.40f, 0.5f), new Vector3(0.5f, 1.20f, 0.5f), 0.25f)).IsFalse();
        // Both outside (including fast crossing) -> false, matching vanilla old/new rectangle test.
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            0, new Vector3(0.5f, 1.20f, 0.5f), new Vector3(0.5f, -0.50f, 0.5f), 0.25f)).IsFalse();
        // Re-entering after leaving -> true.
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            0, new Vector3(0.5f, 1.10f, 0.5f), new Vector3(0.5f, 0.80f, 0.5f), 0.25f)).IsTrue();
        // Frame 66 only responds to the right strip; a vertical path at x=0.05 misses it.
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            66, new Vector3(0.05f, 1.20f, 0.5f), new Vector3(0.05f, 0.50f, 0.5f), 0.25f)).IsFalse();
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            66, new Vector3(0.80f, 1.50f, 0.5f), new Vector3(0.80f, 0.80f, 0.5f), 0.25f)).IsTrue();
        AssertBool(ProjectilePressurePadRules.ShouldTrigger(
            88, new Vector3(0.5f, 1.2f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), 0.25f)).IsFalse();
    }

    [TestCase]
    public void ProjectileHalfExtentFromWorldRadiusIsClamped()
    {
        AssertFloat(ProjectilePressurePadRules.HalfExtentForWorldRadius(0.30f, 0.5f))
            .IsEqualApprox(0.30f, 0.001f);
        AssertFloat(ProjectilePressurePadRules.HalfExtentForWorldRadius(0.55f, 0.5f))
            .IsEqualApprox(0.35f, 0.001f);
        AssertFloat(ProjectilePressurePadRules.HalfExtentForWorldRadius(0.02f, 0.5f))
            .IsEqualApprox(0.12f, 0.001f);
        AssertFloat(ProjectilePressurePadRules.HalfExtentForWorldRadius(0.30f, 0f))
            .IsEqualApprox(ProjectilePressurePadRules.DefaultProjectileHalfExtentCells, 0.001f);
        AssertFloat(ProjectilePressurePadRules.HalfExtentForWorldRadius(float.NaN, 0.5f))
            .IsEqualApprox(ProjectilePressurePadRules.DefaultProjectileHalfExtentCells, 0.001f);
    }
}
