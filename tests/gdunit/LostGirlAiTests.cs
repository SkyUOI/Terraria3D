using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-LOSTGIRL-AI042-NYMPH-TRANSFORM: pure vanilla AI_042 trigger and
/// 21-tick Lost Girl -> Nymph transformation tests.
/// </summary>
[TestSuite]
public partial class LostGirlAiTests
{
    private static Enemy.LostGirlState Step(Enemy.LostGirlState state, Vector3 toTargetPx = default,
        bool hasTarget = false, bool canHit = false, bool movedOrJumped = false, bool damaged = false) =>
        Enemy.StepLostGirlState(state, toTargetPx, hasTarget, canHit, movedOrJumped, damaged);

    [TestCase]
    [RequireGodotRuntime]
    public void PlayerWithin200PxAndLineOfSightTriggersAfter21Ticks()
    {
        // Exactly 200 px does not trigger (vanilla strict < 200).
        var state = Step(new Enemy.LostGirlState(), new Vector3(200f, 0f, 0f),
            hasTarget: true, canHit: true);
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertBool(state.Transformed).IsFalse();

        state = Step(state, new Vector3(199f, 0f, 0f), hasTarget: true, canHit: true);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertBool(state.Transformed).IsFalse();

        for (int i = 0; i < 19; i++)
            state = Step(state, new Vector3(199f, 0f, 0f), hasTarget: true, canHit: true);
        AssertFloat(state.Ai0).IsEqual(20f);
        AssertBool(state.Transformed).IsFalse();

        state = Step(state, new Vector3(199f, 0f, 0f), hasTarget: true, canHit: true);
        AssertFloat(state.Ai0).IsEqual(21f);
        AssertBool(state.Transformed).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaTransform196IntegerLifeScalingClampsToOne()
    {
        AssertInt(Enemy.LostGirlTransformedLife(250, 250, 300)).IsEqual(300);
        AssertInt(Enemy.LostGirlTransformedLife(125, 250, 300)).IsEqual(150);
        // Integer truncation: 3 * 300 / 250 = 3 (not rounded to 4).
        AssertInt(Enemy.LostGirlTransformedLife(3, 250, 300)).IsEqual(3);
        AssertInt(Enemy.LostGirlTransformedLife(2, 250, 300)).IsEqual(2);
        AssertInt(Enemy.LostGirlTransformedLife(1, 250, 300)).IsEqual(1);
        AssertInt(Enemy.LostGirlTransformedLife(0, 250, 300)).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MissingLineOfSightOrInvalidTargetDoesNotTrigger()
    {
        var noLos = Step(new Enemy.LostGirlState(), new Vector3(100f, 0f, 0f),
            hasTarget: true, canHit: false);
        AssertFloat(noLos.Ai0).IsEqual(0f);
        AssertBool(noLos.Transformed).IsFalse();

        var noTarget = Step(new Enemy.LostGirlState(), Vector3.Zero, hasTarget: false, canHit: true);
        AssertFloat(noTarget.Ai0).IsEqual(0f);
        AssertBool(noTarget.Transformed).IsFalse();

        // 3D vertical distance also counts toward the 200 px radius.
        var farVertical = Step(new Enemy.LostGirlState(), new Vector3(0f, 250f, 0f),
            hasTarget: true, canHit: true);
        AssertFloat(farVertical.Ai0).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MovementOrDamageTriggersEvenWithoutPlayerAndContinuesCountdown()
    {
        var moved = Step(new Enemy.LostGirlState(), movedOrJumped: true);
        AssertFloat(moved.Ai0).IsEqual(1f);
        AssertBool(moved.Transformed).IsFalse();

        var damaged = Step(new Enemy.LostGirlState(), damaged: true);
        AssertFloat(damaged.Ai0).IsEqual(1f);

        var ticking = moved;
        for (int i = 0; i < 20; i++)
            ticking = Step(ticking);
        AssertFloat(ticking.Ai0).IsEqual(21f);
        AssertBool(ticking.Transformed).IsTrue();
    }
}
