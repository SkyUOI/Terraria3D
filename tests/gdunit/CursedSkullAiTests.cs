using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-CURSED-SKULL-AI010-FLIGHT: pure vanilla AI_010 tick regressions for NPC 34
/// (distance speed/acceleration brackets, 600/650-tick boost, close-range wobble).
/// </summary>
[TestSuite]
public partial class CursedSkullAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DistanceBracketsSetVanillaSpeedAndAcceleration()
    {
        // >350 px: speed 5, accel 0.3.
        var far = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(), new Vector3(360f, 0f, 0f));
        AssertInt((int)far.Timer).IsEqual(1);
        AssertFloat(far.VelocityPxPerTick.X).IsEqualApprox(0.3f, 0.0001f);
        AssertFloat(far.VelocityPxPerTick.Y).IsEqual(0f);

        // >300 px: speed 3, accel 0.2.
        var mid = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(), new Vector3(320f, 0f, 0f));
        AssertFloat(mid.VelocityPxPerTick.X).IsEqualApprox(0.2f, 0.0001f);

        // >250 px: speed 1.5, accel 0.1, no close wobble.
        var near = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(), new Vector3(270f, 0f, 0f));
        AssertFloat(near.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(near.Oscillator).IsEqual(0f);

        // <=250 px: speed 1, accel 0.011 plus ai[0] wobble before acceleration.
        var close = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(), new Vector3(100f, 0f, 0f));
        AssertFloat(close.Oscillator).IsEqualApprox(0.9f, 0.0001f);
        AssertFloat(close.VelocityPxPerTick.X).IsEqualApprox(-0.008f, 0.0001f);
        AssertFloat(close.VelocityPxPerTick.Y).IsEqualApprox(0.008f, 0.0001f);

        // 3D depth axis uses the same distance bracket and component acceleration.
        var depth = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(), new Vector3(0f, 0f, 360f));
        AssertFloat(depth.VelocityPxPerTick.Z).IsEqualApprox(0.3f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BoostIntervalAndCloseWobbleMatchVanillaSequence()
    {
        // ai[1] 600 -> 601 triggers the >600 boost for distance <=250.
        var boosted = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { Timer = 600f }, new Vector3(100f, 0f, 0f));
        AssertInt((int)boosted.Timer).IsEqual(601);
        AssertFloat(boosted.VelocityPxPerTick.X).IsEqualApprox(0.088f, 0.0001f);
        AssertFloat(boosted.Oscillator).IsEqual(0f);

        // >650 resets ai[1] to 0 on that same tick while still using the boost until distance
        // brackets override it (distance <=250 keeps speed 4 / accel 0.088).
        var reset = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { Timer = 650f }, new Vector3(100f, 0f, 0f));
        AssertInt((int)reset.Timer).IsEqual(0);
        AssertFloat(reset.VelocityPxPerTick.X).IsEqualApprox(0.088f, 0.0001f);

        // Distance brackets (>350 -> 5 / 0.3) override the boost speed/accel like vanilla.
        var farBoost = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { Timer = 600f }, new Vector3(400f, 0f, 0f));
        AssertFloat(farBoost.VelocityPxPerTick.X).IsEqualApprox(0.3f, 0.0001f);

        // Oscillator wraps from >200 back to -200 after the X/Y wobble adjustments.
        var wrap = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { Oscillator = 199.5f, Timer = 10f }, new Vector3(10f, 0f, 0f));
        AssertFloat(wrap.Oscillator).IsEqualApprox(-200f, 0.0001f);
        AssertFloat(wrap.VelocityPxPerTick.X).IsEqualApprox(0.019f + 0.011f, 0.0001f);
        AssertFloat(wrap.VelocityPxPerTick.Y).IsEqualApprox(0.019f - 0.011f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GiantCursedSkullChargeCycleMatchesVanillaAi010()
    {
        // NPC 34 (giant flag false) never advances charge state.
        var skull = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { ChargeTimer = 120f }, new Vector3(300f, 0f, 0f));
        AssertFloat(skull.ChargeTimer).IsEqual(120f);
        AssertFloat(skull.ChargeMode).IsEqual(0f);
        AssertBool(skull.FireShadowflames).IsFalse();

        // NPC 289 within 500 px: ai[2] > 120 resets timer to 0 and sets ai[3] = 1.
        var start = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { ChargeTimer = 120f, ChargeMode = 0f },
            new Vector3(300f, 0f, 0f), giantCursedSkull: true);
        AssertFloat(start.ChargeTimer).IsEqual(0f);
        AssertFloat(start.ChargeMode).IsEqual(1f);
        AssertBool(start.FireShadowflames).IsFalse();

        // Charging ticks: ai[2] reaches 20 and fires Shadowflames exactly once.
        var state = start;
        for (int i = 1; i <= 19; i++)
        {
            state = Enemy.StepCursedSkullState(state, new Vector3(300f, 0f, 0f), giantCursedSkull: true);
            AssertFloat(state.ChargeTimer).IsEqual(i);
            AssertBool(state.FireShadowflames).IsFalse();
        }
        state = Enemy.StepCursedSkullState(state, new Vector3(300f, 0f, 0f), giantCursedSkull: true);
        AssertFloat(state.ChargeTimer).IsEqual(20f);
        AssertBool(state.FireShadowflames).IsTrue();
        state = Enemy.StepCursedSkullState(state, new Vector3(300f, 0f, 0f), giantCursedSkull: true);
        AssertFloat(state.ChargeTimer).IsEqual(21f);
        AssertBool(state.FireShadowflames).IsFalse();

        // At >40 charging ends (ai[3] = 0) but ai[2] is not reset.
        state.ChargeTimer = 40f;
        state.ChargeMode = 1f;
        state = Enemy.StepCursedSkullState(state, new Vector3(300f, 0f, 0f), giantCursedSkull: true);
        AssertFloat(state.ChargeTimer).IsEqual(41f);
        AssertFloat(state.ChargeMode).IsEqual(0f);

        // Beyond 500 px resets both ai[2] and ai[3].
        var far = Enemy.StepCursedSkullState(
            new Enemy.CursedSkullState { ChargeTimer = 50f, ChargeMode = 1f },
            new Vector3(501f, 0f, 0f), giantCursedSkull: true);
        AssertFloat(far.ChargeTimer).IsEqual(0f);
        AssertFloat(far.ChargeMode).IsEqual(0f);
        AssertBool(far.FireShadowflames).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RotationSpriteDirectionDeadFallbackAndShadowflameSpeedMatchVanilla()
    {
        // Right target: vanilla spriteDirection = -1, rotation 0.
        var right = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(),
            new Vector3(300f, 0f, 0f));
        AssertInt(right.SpriteDirection).IsEqual(-1);
        AssertInt(right.FacingSign).IsEqual(1);
        AssertFloat(right.RotationRadians).IsEqualApprox(0f, 0.0001f);

        // Left target: spriteDirection = 1, rotation atan2 + PI = 2*PI.
        var left = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(),
            new Vector3(-300f, 0f, 0f));
        AssertInt(left.SpriteDirection).IsEqual(1);
        AssertInt(left.FacingSign).IsEqual(-1);
        AssertFloat(left.RotationRadians).IsEqualApprox(2f * Mathf.Pi, 0.0001f);
        AssertFloat(left.VelocityPxPerTick.X).IsLess(0f);

        // Dead player: rotation uses saved target direction, steering uses
        // (direction*speed/2, +speed/2) fallback at the 300px bracket accel 0.1.
        var dead = Enemy.StepCursedSkullState(new Enemy.CursedSkullState(),
            new Vector3(300f, 0f, 0f), giantCursedSkull: false, targetDead: true);
        AssertInt(dead.SpriteDirection).IsEqual(-1);
        AssertFloat(dead.RotationRadians).IsEqualApprox(0f, 0.0001f);
        AssertFloat(dead.VelocityPxPerTick.X).IsEqualApprox(0.1f, 0.0001f);
        AssertFloat(dead.VelocityPxPerTick.Y).IsEqualApprox(0.1f, 0.0001f);

        // Projectile 299 extraUpdates=2: 6 px/update * 3 updates = 18 px/tick;
        // default projectile timeLeft 3600 ticks = 60 seconds.
        AssertFloat(Enemy.GiantCursedSkullShadowflameEffectiveSpeedPx).IsEqual(18f);
        AssertFloat(Enemy.GiantCursedSkullShadowflameLifeSeconds).IsEqual(60f);
    }
}
