using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-WATERBOLTMIMIC-AI010-BOOK: pure vanilla Water Bolt Mimic AI_010 tests
/// (dormant/wake, 3D chase tiers, boost/retreat, attack cycle and charge).
/// </summary>
[TestSuite]
public partial class WaterBoltMimicAiTests
{
    private static Enemy.WaterBoltMimicState Step(Enemy.WaterBoltMimicState state,
        Vector3 toTarget, Vector3? toAttack = null, bool targetValid = true, bool justHit = false,
        bool chooseCharge = false) =>
        Enemy.StepWaterBoltMimicState(state, toTarget, toAttack ?? toTarget, targetValid,
            justHit, chooseCharge);

    private static Enemy.WaterBoltMimicState ActiveState() => new()
    {
        Ai3 = 0f,
        SpriteDirection = 1f,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void DormantWaitsForHitThenWakesFor80Ticks()
    {
        var state = new Enemy.WaterBoltMimicState { Ai3 = 3f, SpriteDirection = 1f };
        state = Step(state, new Vector3(0f, 0f, 400f));
        AssertFloat(state.Ai3).IsEqual(3f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.VelocityPx.Length()).IsEqual(0f);

        state = Step(state, new Vector3(0f, 0f, 400f), justHit: true);
        AssertFloat(state.Ai3).IsEqual(4f);
        AssertFloat(state.Ai1).IsEqual(0f);
        AssertFloat(state.VelocityPx.Length()).IsEqual(0f);

        for (int i = 0; i < 80; i++)
        {
            state = Step(state, new Vector3(0f, 0f, 400f));
            AssertFloat(state.Ai3).IsEqual(4f);
            AssertFloat(state.VelocityPx.Length()).IsEqual(0f);
        }
        AssertFloat(state.Ai1).IsEqual(80f);
        state = Step(state, new Vector3(0f, 0f, 400f));
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertFloat(state.Ai1).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MovementTiersBoostRetreatOscillatorAndJustHitReset()
    {
        // Far distance >350: speed 5, accel 0.3.
        var far = Step(ActiveState(), new Vector3(0f, 0f, 400f));
        AssertFloat(far.VelocityPx.Z).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(far.Ai1).IsEqual(1f);

        // ai[1] >600: accel *8 speed 4 within the <=250 px tier; >650 resets timer.
        var boost = Step(new Enemy.WaterBoltMimicState { Ai1 = 651f, Ai3 = 0f },
            new Vector3(0f, 0f, 200f));
        AssertFloat(boost.VelocityPx.Z).IsEqualApprox(0.088f, 0.0001f);
        AssertFloat(boost.Ai1).IsEqual(0f);

        // ai[1] < -30: retreat reversed at speed 8 accel 0.25.
        var retreat = Step(new Enemy.WaterBoltMimicState { Ai1 = -32f, Ai3 = 0f },
            new Vector3(0f, 0f, 400f));
        AssertFloat(retreat.Ai1).IsEqual(-31f);
        AssertFloat(retreat.VelocityPx.Z).IsEqualApprox(-0.25f, 0.0001f);

        // <250 px oscillator: ai0 += 0.9 and +/-0.019 perturbations.
        var near = Step(ActiveState(), new Vector3(100f, 0f, 0f));
        AssertFloat(near.Ai0).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(near.VelocityPx.X).IsEqualApprox(-0.008f, 0.0001f);
        AssertFloat(near.VelocityPx.Y).IsEqualApprox(-0.008f, 0.0001f);

        // Active justHit resets attack state, then the attack machine re-enters at ai2=1.
        var hit = new Enemy.WaterBoltMimicState { Ai3 = 1f, Ai2 = 10f, Ai1 = 0f };
        hit = Step(hit, new Vector3(0f, 0f, 400f), justHit: true);
        AssertFloat(hit.Ai3).IsEqual(0f);
        AssertFloat(hit.Ai2).IsEqual(1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AttackCycleSpawnsWaterSphereAt17AndChargeStateAt60()
    {
        // 400 px: only flag20 path (windup 120 ticks -> weave ai3=1).
        var state = ActiveState();
        for (int i = 0; i < 121; i++)
            state = Step(state, new Vector3(0f, 0f, 400f));
        AssertFloat(state.Ai3).IsEqual(1f);
        AssertFloat(state.Ai2).IsEqual(0f);

        for (int i = 0; i < 16; i++)
        {
            state = Step(state, new Vector3(0f, 0f, 400f));
            AssertBool(state.SpawnWaterSphere).IsFalse();
        }
        AssertFloat(state.Ai2).IsEqual(16f);
        state = Step(state, new Vector3(0f, 0f, 400f));
        AssertFloat(state.Ai2).IsEqual(17f);
        AssertBool(state.SpawnWaterSphere).IsTrue();
        AssertBool(state.PlayCastSound).IsTrue();

        for (int i = 0; i < 14; i++)
            state = Step(state, new Vector3(0f, 0f, 400f));
        AssertFloat(state.Ai3).IsEqual(0f);
        AssertFloat(state.Ai2).IsEqual(0f);

        // 200 px: both flag19 and flag20 are true; random choice picks ai3=2 or ai3=1.
        var charge = new Enemy.WaterBoltMimicState { Ai3 = 0f, Ai2 = 120f };
        charge = Step(charge, new Vector3(200f, 0f, 0f), chooseCharge: true);
        AssertFloat(charge.Ai3).IsEqual(2f);
        AssertFloat(charge.Ai2).IsEqual(0f);

        var weave = new Enemy.WaterBoltMimicState { Ai3 = 0f, Ai2 = 120f };
        weave = Step(weave, new Vector3(200f, 0f, 0f), chooseCharge: false);
        AssertFloat(weave.Ai3).IsEqual(1f);
        AssertFloat(weave.Ai2).IsEqual(0f);

        // Charge movement: ai2<10 halves velocity; ai2>=10 snaps to speed 14.
        var half = new Enemy.WaterBoltMimicState
        {
            Ai3 = 2f,
            Ai2 = 0f,
            VelocityPx = new Vector3(4f, 0f, 0f),
        };
        half = Step(half, new Vector3(200f, 0f, 0f));
        AssertFloat(half.VelocityPx.X).IsEqualApprox(2f, 0.0001f);
        AssertFloat(half.Ai2).IsEqual(1f);

        var dash = new Enemy.WaterBoltMimicState
        {
            Ai3 = 2f,
            Ai2 = 10f,
            VelocityPx = new Vector3(2f, 0f, 0f),
        };
        dash = Step(dash, new Vector3(200f, 0f, 0f));
        AssertFloat(dash.VelocityPx.X).IsEqualApprox(14f, 0.0001f);
        AssertFloat(dash.Ai2).IsEqual(11f);

        var endCharge = new Enemy.WaterBoltMimicState
        {
            Ai3 = 2f,
            Ai2 = 60f,
            VelocityPx = new Vector3(2f, 0f, 0f),
        };
        endCharge = Step(endCharge, new Vector3(200f, 0f, 0f));
        AssertFloat(endCharge.Ai2).IsEqual(-300f);
        AssertFloat(endCharge.Ai3).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LeftRotationDeadFallbackAndFacingRetentionMatchVanilla()
    {
        // Left target: spriteDirection -1 (flag13 flipped) and +PI rotation.
        var left = Step(ActiveState(), new Vector3(-100f, 0f, 0f));
        AssertFloat(left.SpriteDirection).IsEqual(-1f);
        AssertFloat(left.RotationRadians).IsEqualApprox(2f * Mathf.Pi, 0.0001f);
        AssertInt(left.FacingSign).IsEqual(-1);

        // Invalid/dead target after flag18 ordering: fallback is
        // (FacingSign * speed/2, +speed/2 Godot-up) with default speed 1.
        var dead = new Enemy.WaterBoltMimicState { Ai3 = 0f, FacingSign = -1 };
        dead = Enemy.StepWaterBoltMimicState(dead, Vector3.Zero, Vector3.Zero,
            targetValid: false, justHit: false, chooseChargeBranch: false);
        AssertFloat(dead.Ai1).IsEqual(-60f); // <100px branch sets retreat timer
        AssertFloat(dead.VelocityPx.X).IsEqualApprox(-0.011f, 0.0001f);
        AssertFloat(dead.VelocityPx.Y).IsEqualApprox(0.011f, 0.0001f);
        AssertInt(dead.FacingSign).IsEqual(-1);
    }
}
