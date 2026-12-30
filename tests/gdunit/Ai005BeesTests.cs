using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI005-HORNETS-BEES: pure vanilla AI_005 tests for Hornets, Moss Hornet,
/// Bee and BeeSmall: snapped-grid steering, wobble, per-type speed/accel,
/// flag5 extra acceleration, surface altitude damping, wet lift, Bee ai[1]
/// ramp/clamp, Hornet attack timer and firing/refire/reset rules, and bounce.
/// </summary>
[TestSuite]
public partial class Ai005BeesTests
{
    private static Enemy.Ai005BeeState Step(Enemy.Ai005BeeState state,
        Enemy.Ai005BeeKind kind, Enemy.Ai005BeeStepContext ctx) =>
        Enemy.StepAi005BeeState(state, kind, ctx);

    private static Enemy.Ai005BeeStepContext Ctx(
        Vector3 self = default, Vector3 target = default, bool targetAvailable = true,
        bool targetDead = false, bool wet = false, bool aboveSurface = false,
        bool canHit = false, bool resetTimer = false, int roll1 = 0, int roll2 = 0) =>
        new()
        {
            SelfCenterPx = self,
            TargetCenterPx = target,
            TargetAvailable = targetAvailable,
            TargetDead = targetDead,
            Wet = wet,
            AboveSurface = aboveSurface,
            CanHitForShot = canHit,
            ResetHornetTimer = resetTimer,
            TimerRoll1 = roll1,
            TimerRoll2 = roll2,
        };

    private static Enemy.Ai005BeeState BaseState(Vector3 velocityPx = default) => new()
    {
        FacingSign = 1,
        SpriteDirection = 1,
        VelocityPx = velocityPx,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void HornetSteersOnSnappedGridWithWobbleAndSpecs()
    {
        var state = Step(BaseState(), Enemy.Ai005BeeKind.Hornet,
            Ctx(self: Vector3.Zero, target: new Vector3(100f, 0f, 0f)));
        AssertFloat(state.Phase).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.021f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.002f, 0.0001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(-0.002f, 0.0001f);
        AssertFloat(state.Rotation).IsEqualApprox(0.0021f, 0.0001f);
        AssertInt(state.SpriteDirection).IsEqual(1);
        AssertFloat(state.Timer).IsEqual(0f);

        // HornetFatty uses 3.0 max speed / 0.017 accel.
        var fattySpec = Enemy.GetAi005BeeSpec(Enemy.Ai005BeeKind.HornetFatty);
        AssertFloat(fattySpec.MaxSpeedPx).IsEqual(3f);
        AssertFloat(fattySpec.AccelPx).IsEqual(0.017f);
        var fatty = Step(BaseState(), Enemy.Ai005BeeKind.HornetFatty,
            Ctx(self: Vector3.Zero, target: new Vector3(100f, 0f, 0f)));
        AssertFloat(fatty.VelocityPx.X).IsEqualApprox(0.017f, 0.0001f);
        AssertFloat(fatty.VelocityPx.Y).IsEqualApprox(-0.006f, 0.0001f);

        // MossHornet has flag5 double acceleration while crossing zero, Hornet does not.
        var mossSpec = Enemy.GetAi005BeeSpec(Enemy.Ai005BeeKind.MossHornet);
        AssertBool(mossSpec.Flag5ExtraAccel).IsTrue();
        AssertInt(mossSpec.StingerDamage).IsEqual(30);
        var moss = Step(BaseState(new Vector3(-0.03f, 0f, 0f)),
            Enemy.Ai005BeeKind.MossHornet,
            Ctx(self: Vector3.Zero, target: new Vector3(100f, 0f, 0f)));
        // -0.03 + 0.017 = -0.013 (<0 and desired >0) => second 0.017 => +0.004.
        AssertFloat(moss.VelocityPx.X).IsEqualApprox(0.004f, 0.0001f);

        var hornet = Step(BaseState(new Vector3(-0.03f, 0f, 0f)),
            Enemy.Ai005BeeKind.Hornet,
            Ctx(self: Vector3.Zero, target: new Vector3(100f, 0f, 0f)));
        AssertFloat(hornet.VelocityPx.X).IsEqualApprox(-0.009f, 0.0001f);

        // Target along +Z steers on Z; horizontal wobble basis rotates to -X.
        var zState = Step(BaseState(), Enemy.Ai005BeeKind.Hornet,
            Ctx(self: Vector3.Zero, target: new Vector3(0f, 0f, 100f)));
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.021f, 0.0001f);
        AssertFloat(zState.VelocityPx.X).IsEqualApprox(0.002f, 0.0001f);

        // Phase wraps >200 to -200 and applies the outer horizontal wobble sign.
        var wrap = BaseState();
        wrap.Phase = 200f;
        wrap = Step(wrap, Enemy.Ai005BeeKind.Hornet,
            Ctx(self: Vector3.Zero, target: new Vector3(100f, 0f, 0f)));
        AssertFloat(wrap.Phase).IsEqual(-200f);
        AssertFloat(wrap.VelocityPx.Y).IsEqualApprox(-0.002f, 0.0001f);
        AssertFloat(wrap.VelocityPx.Z).IsEqualApprox(0.002f, 0.0001f);

        // Dead target: preserve facing and drift toward previous facing + up.
        var dead = Step(BaseState(), Enemy.Ai005BeeKind.Hornet,
            Ctx(self: new Vector3(100f, 0f, 0f), target: new Vector3(500f, 0f, 0f),
                targetDead: true));
        AssertInt(dead.FacingSign).IsEqual(1);
        AssertFloat(dead.VelocityPx.Y).IsGreater(-0.01f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HornetAttackTimerFiresRefiresAndResets()
    {
        var spec = Enemy.GetAi005BeeSpec(Enemy.Ai005BeeKind.Hornet);
        AssertInt(spec.StingerDamage).IsEqual(10);

        var firing = BaseState(new Vector3(2f, 0f, 0f));
        firing.Timer = 129.6f;
        firing = Step(firing, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, roll1: 10));
        AssertBool(firing.SpawnProjectile).IsTrue();
        AssertFloat(firing.Timer).IsEqual(101f);
        AssertFloat(firing.VelocityPx.X).IsEqualApprox(2.021f, 0.0001f);

        // Next tick: 101 plays refire sound, resets to 0, then adds the new roll.
        firing = Step(firing, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, roll1: 5));
        AssertBool(firing.RefireSound).IsTrue();
        AssertBool(firing.SpawnProjectile).IsFalse();
        AssertFloat(firing.Timer).IsEqualApprox(0.5f, 0.0001f);

        // No line of sight resets timer instead of firing.
        var blocked = BaseState(new Vector3(2f, 0f, 0f));
        blocked.Timer = 129.6f;
        blocked = Step(blocked, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: false, roll1: 10));
        AssertBool(blocked.SpawnProjectile).IsFalse();
        AssertFloat(blocked.Timer).IsEqual(0f);

        // Moving away from the target resets timer.
        var away = BaseState(new Vector3(-2f, 0f, 0f));
        away.Timer = 129.6f;
        away = Step(away, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, roll1: 10));
        AssertBool(away.SpawnProjectile).IsFalse();
        AssertFloat(away.Timer).IsEqual(0f);

        // Stealth/item-use reset clears timer even after increment.
        var reset = BaseState(new Vector3(2f, 0f, 0f));
        reset.Timer = 129.6f;
        reset = Step(reset, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, resetTimer: true, roll1: 10));
        AssertBool(reset.SpawnProjectile).IsFalse();
        AssertBool(reset.AttackTimerReset).IsTrue();
        AssertFloat(reset.Timer).IsEqual(0f);

        // MossHornet rolls twice: 128 + 1.0 + 1.0 = 130 fires; Hornet only 129.
        var moss = BaseState(new Vector3(2f, 0f, 0f));
        moss.Timer = 128f;
        moss = Step(moss, Enemy.Ai005BeeKind.MossHornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, roll1: 10, roll2: 10));
        AssertBool(moss.SpawnProjectile).IsTrue();
        AssertFloat(moss.Timer).IsEqual(101f);

        var single = BaseState(new Vector3(2f, 0f, 0f));
        single.Timer = 128f;
        single = Step(single, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, roll1: 10, roll2: 10));
        AssertBool(single.SpawnProjectile).IsFalse();
        AssertFloat(single.Timer).IsEqual(129f);

        // Dead target never fires.
        var dead = BaseState(new Vector3(2f, 0f, 0f));
        dead.Timer = 129.6f;
        dead = Step(dead, Enemy.Ai005BeeKind.Hornet,
            Ctx(target: new Vector3(100f, 0f, 0f), targetDead: true, canHit: true, roll1: 10));
        AssertBool(dead.SpawnProjectile).IsFalse();
        AssertFloat(dead.Timer).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BeeRampClampsVelocityAndHasNoWetLift()
    {
        // At ai[1] 0 -> 1: ramp = -59/60, accel = -59/600; flag5 double-steps X.
        var bee = Step(BaseState(), Enemy.Ai005BeeKind.Bee,
            Ctx(target: new Vector3(100f, 0f, 0f)));
        AssertFloat(bee.Timer).IsEqual(1f);
        AssertFloat(bee.VelocityPx.X).IsEqualApprox(-59f / 300f, 0.0002f);
        AssertFloat(bee.VelocityPx.Y).IsEqualApprox(-0.023f - 59f / 600f, 0.0002f);
        AssertFloat(bee.VelocityPx.Z).IsEqualApprox(-0.023f - 59f / 600f, 0.0002f);
        AssertInt(bee.SpriteDirection).IsEqual(1);

        // At ai[1] 119 -> 120 ramp == 1, so velocity is clamped to +-6 then steered.
        var clamped = BaseState(new Vector3(6.5f, 0f, 0f));
        clamped.Timer = 119f;
        clamped = Step(clamped, Enemy.Ai005BeeKind.Bee,
            Ctx(target: new Vector3(100f, 0f, 0f)));
        AssertFloat(clamped.Timer).IsEqual(120f);
        AssertFloat(clamped.VelocityPx.X).IsEqualApprox(5.9f, 0.0001f);
        AssertFloat(clamped.VelocityPx.Y).IsEqualApprox(0.077f, 0.0001f);
        AssertFloat(clamped.VelocityPx.Z).IsEqualApprox(0.077f, 0.0001f);

        // At ai[1] 120 -> 121 ramp > 1 caps to 1 and skips the +-6 clamp.
        var unclamped = BaseState(new Vector3(6.5f, 0f, 0f));
        unclamped.Timer = 120f;
        unclamped = Step(unclamped, Enemy.Ai005BeeKind.Bee,
            Ctx(target: new Vector3(100f, 0f, 0f)));
        AssertFloat(unclamped.Timer).IsEqual(121f);
        AssertFloat(unclamped.VelocityPx.X).IsEqualApprox(6.4f, 0.0001f);

        // Wet Hornet is lifted (+0.5, cap +4) after downward damping.
        var hornet = BaseState(new Vector3(0f, -3f, 0f));
        hornet = Step(hornet, Enemy.Ai005BeeKind.Hornet,
            Ctx(self: Vector3.Zero, target: Vector3.Zero, wet: true));
        AssertFloat(hornet.VelocityPx.Y).IsEqualApprox(
            (-3f - 0.023f + 0.021f) * 0.95f + 0.5f, 0.0002f);

        // Bee has no wet lift branch.
        var wetBee = BaseState(new Vector3(0f, -3f, 0f));
        wetBee.Timer = 120f;
        wetBee = Step(wetBee, Enemy.Ai005BeeKind.Bee,
            Ctx(self: Vector3.Zero, target: Vector3.Zero, wet: true));
        AssertFloat(wetBee.VelocityPx.Y).IsEqualApprox(-3f - 0.023f + 0.1f, 0.0002f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AltitudeDampingAndCollisionBounce()
    {
        // Hornet above surface with target far below: rising velocity *0.97.
        var rising = BaseState(new Vector3(0f, 2f, 0f));
        rising = Step(rising, Enemy.Ai005BeeKind.Hornet,
            Ctx(self: Vector3.Zero, target: new Vector3(0f, -400f, 0f), aboveSurface: true));
        AssertFloat(rising.VelocityPx.Y).IsEqualApprox(1.896f, 0.0001f);

        // MossHornet has no altitude damping branch.
        var mossSpec = Enemy.GetAi005BeeSpec(Enemy.Ai005BeeKind.MossHornet);
        AssertBool(mossSpec.AboveSurfaceDamp).IsFalse();
        var mossRising = BaseState(new Vector3(0f, 2f, 0f));
        mossRising = Step(mossRising, Enemy.Ai005BeeKind.MossHornet,
            Ctx(self: Vector3.Zero, target: new Vector3(0f, -400f, 0f), aboveSurface: true));
        // MossHornet has flag5 double acceleration while crossing toward a negative target.
        AssertFloat(mossRising.VelocityPx.Y).IsEqualApprox(2f - 0.023f - 2f * 0.017f, 0.0001f);

        // X bounce: -0.7 factor; min 2 only when bounced magnitude is under 2
        // and opposite the facing direction rule.
        var bx = BaseState(new Vector3(5f, 0f, 0f));
        bx = Enemy.BounceAi005BeeState(bx, new Vector3(5f, 0f, 0f), new Vector3(-1f, 0f, 0f));
        AssertFloat(bx.VelocityPx.X).IsEqualApprox(-3.5f, 0.0001f);

        var bxMin = BaseState(new Vector3(2f, 0f, 0f));
        bxMin.FacingSign = 1;
        bxMin = Enemy.BounceAi005BeeState(bxMin, new Vector3(2f, 0f, 0f),
            new Vector3(-1f, 0f, 0f));
        AssertFloat(bxMin.VelocityPx.X).IsEqualApprox(-2f, 0.0001f);

        var bxMinLeft = BaseState(new Vector3(-2f, 0f, 0f));
        bxMinLeft.FacingSign = -1;
        bxMinLeft = Enemy.BounceAi005BeeState(bxMinLeft, new Vector3(-2f, 0f, 0f),
            new Vector3(1f, 0f, 0f));
        AssertFloat(bxMinLeft.VelocityPx.X).IsEqualApprox(2f, 0.0001f);

        // Y bounce minimum is 1.5 px/tick.
        var byUp = BaseState(new Vector3(0f, 1f, 0f));
        byUp = Enemy.BounceAi005BeeState(byUp, new Vector3(0f, 1f, 0f),
            new Vector3(0f, -1f, 0f));
        AssertFloat(byUp.VelocityPx.Y).IsEqualApprox(-2f, 0.0001f);

        var byDown = BaseState(new Vector3(0f, -1f, 0f));
        byDown = Enemy.BounceAi005BeeState(byDown, new Vector3(0f, -1f, 0f),
            new Vector3(0f, 1f, 0f));
        AssertFloat(byDown.VelocityPx.Y).IsEqualApprox(2f, 0.0001f);

        // Z bounce uses the same 2 px/tick minimum in the new 3D horizontal axis.
        var bz = BaseState(new Vector3(0f, 0f, 2f));
        bz = Enemy.BounceAi005BeeState(bz, new Vector3(0f, 0f, 2f),
            new Vector3(0f, 0f, -1f));
        AssertFloat(bz.VelocityPx.Z).IsEqualApprox(-2f, 0.0001f);
    }
}
