using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-SWORD-PROJECTILE-AI023: pure vanilla AI_023 dash/spin cycle for Enchanted
/// Sword (84), Cursed Hammer (83) and Crimson Axe (179).
/// </summary>
[TestSuite]
public partial class SwordProjectileAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AimDashDecaySpinCycleAndSpinRotation()
    {
        var state = new Enemy.SwordProjectileState { DirectionSign = 1 };
        state = Enemy.StepSwordProjectileState(state, new Vector3(300f, 0f, 0f), justHit: false);
        AssertInt(state.Mode).IsEqual(1);
        AssertFloat(state.Timer).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqual(9f);
        AssertFloat(state.VelocityPx.Length()).IsEqual(9f);
        AssertFloat(state.RotationRadians).IsEqualApprox(Mathf.Pi / 4f, 0.0001f);

        state = Enemy.StepSwordProjectileState(state, new Vector3(300f, 0f, 0f), justHit: false);
        AssertFloat(state.Timer).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(8.91f, 0.0001f);

        // Dash reaches 100 ticks -> spin state with zeroed velocity.
        state = new Enemy.SwordProjectileState { Mode = 1, Timer = 99f, VelocityPx = new Vector3(9f, 0f, 0f) };
        state = Enemy.StepSwordProjectileState(state, new Vector3(300f, 0f, 0f), justHit: false);
        AssertInt(state.Mode).IsEqual(2);
        AssertFloat(state.Timer).IsEqual(0f);
        AssertBool(state.VelocityPx == Vector3.Zero).IsTrue();

        // Spin state decays 0.96 and rotates by (0.1 + timer/120*0.4) * direction.
        state = new Enemy.SwordProjectileState
        {
            Mode = 2,
            Timer = 0f,
            VelocityPx = new Vector3(5f, 0f, 0f),
            DirectionSign = 1,
        };
        state = Enemy.StepSwordProjectileState(state, Vector3.Zero, justHit: false);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(4.8f, 0.0001f);
        AssertFloat(state.Timer).IsEqual(1f);
        AssertFloat(state.RotationRadians).IsEqualApprox(0.1f + 0.4f / 120f, 0.0001f);

        // 120 spin ticks reset to aim mode and clear timer; velocity decayed then discarded.
        state = new Enemy.SwordProjectileState
        {
            Mode = 2,
            Timer = 119f,
            VelocityPx = new Vector3(5f, 0f, 0f),
            DirectionSign = -1,
        };
        state = Enemy.StepSwordProjectileState(state, Vector3.Zero, justHit: false);
        AssertInt(state.Mode).IsEqual(0);
        AssertFloat(state.Timer).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(4.8f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void JustHitSwitchesDashToSpinAndThreeDimensionalAim()
    {
        var hit = new Enemy.SwordProjectileState
        {
            Mode = 1,
            Timer = 10f,
            VelocityPx = new Vector3(9f, 0f, 0f),
        };
        hit = Enemy.StepSwordProjectileState(hit, new Vector3(300f, 0f, 0f), justHit: true);
        AssertInt(hit.Mode).IsEqual(2);
        AssertFloat(hit.Timer).IsEqual(1f);
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(8.91f, 0.0001f);
        AssertFloat(hit.RotationRadians).IsEqualApprox(Mathf.Pi / 4f, 0.0001f);

        var zAim = new Enemy.SwordProjectileState { Mode = 0, DirectionSign = 1 };
        zAim = Enemy.StepSwordProjectileState(zAim, new Vector3(0f, 0f, -300f), justHit: false);
        AssertInt(zAim.Mode).IsEqual(1);
        AssertFloat(zAim.VelocityPx.Z).IsEqual(-9f);
        AssertFloat(zAim.VelocityPx.Length()).IsEqual(9f);
    }
}
