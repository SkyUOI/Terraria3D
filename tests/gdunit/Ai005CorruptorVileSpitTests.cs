using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI005-CORRUPTOR-VILESPIT: pure tests for Corruptor AI_005 (steering,
/// close-range boost, wet lift, rotation, 180-tick Vile Spit cadence and
/// justHit reset) and Vile Spit AI_009 (one-time 7 px/tick aim, ai[0] cap and
/// ai[0]==2 extra step, spin direction).
/// </summary>
[TestSuite]
public partial class Ai005CorruptorVileSpitTests
{
    private static Enemy.Ai005BeeStepContext Ctx(Vector3 self = default,
        Vector3 target = default, bool targetAvailable = true, bool targetDead = false,
        bool wet = false, bool canHit = false, bool justHit = false) =>
        new()
        {
            SelfCenterPx = self,
            TargetCenterPx = target,
            TargetAvailable = targetAvailable,
            TargetDead = targetDead,
            Wet = wet,
            CanHitForShot = canHit,
            JustHit = justHit,
        };

    private static Enemy.Ai005BeeState BaseCorruptor(Vector3 velocityPx = default) => new()
    {
        FacingSign = 1,
        SpriteDirection = 1,
        VelocityPx = velocityPx,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void CorruptorSteersWobblesCloseBoostWetLiftsAndRotates()
    {
        var spec = Enemy.GetAi005BeeSpec(Enemy.Ai005BeeKind.Corruptor);
        AssertFloat(spec.MaxSpeedPx).IsEqual(4.2f);
        AssertFloat(spec.AccelPx).IsEqual(0.022f);
        AssertBool(spec.Flag5ExtraAccel).IsFalse();
        AssertBool(spec.WetLift).IsTrue();
        AssertFloat(spec.WetLiftPx).IsEqual(0.3f);
        AssertFloat(spec.WetMaxRisePx).IsEqual(2f);
        AssertBool(spec.CloseBoost).IsTrue();
        AssertBool(spec.AboveSurfaceDamp).IsFalse();
        AssertBool(spec.SpawnsVileSpit).IsTrue();
        AssertInt(spec.StingerDamage).IsEqual(0);

        var state = Enemy.StepAi005BeeState(BaseCorruptor(),
            Enemy.Ai005BeeKind.Corruptor,
            Ctx(self: Vector3.Zero, target: new Vector3(100f, 0f, 0f)));
        // Wobble (Y -0.023, Z -0.023) then close boost (+0.0294 X) then
        // steering +0.022 per axis => X 0.0514, Y/Z -0.001.
        AssertFloat(state.Phase).IsEqual(1f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.0514f, 0.0002f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.001f, 0.0002f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(-0.001f, 0.0002f);
        AssertFloat(state.Rotation).IsEqualApprox(-Mathf.Pi * 0.5f, 0.0002f);
        AssertInt(state.SpriteDirection).IsEqual(1);
        AssertFloat(state.Timer).IsEqual(1f);
        AssertBool(state.SpawnVileSpit).IsFalse();

        // At snapped distance 160 >= 150 no close boost: X is just 0.022.
        var far = Enemy.StepAi005BeeState(BaseCorruptor(),
            Enemy.Ai005BeeKind.Corruptor,
            Ctx(self: Vector3.Zero, target: new Vector3(160f, 0f, 0f)));
        AssertFloat(far.VelocityPx.X).IsEqualApprox(0.022f, 0.0002f);

        // Wet Corruptor: damp down *0.95, lift +0.3, cap +2 (Godot Y-up).
        var wet = Enemy.StepAi005BeeState(BaseCorruptor(new Vector3(0f, -3f, 0f)),
            Enemy.Ai005BeeKind.Corruptor,
            Ctx(self: Vector3.Zero, target: Vector3.Zero, wet: true));
        // desired=-3Y, close boost -0.021Y, wobble -0.023Y, steer +0.022Y =>
        // -3.022, wet: *0.95 + 0.3 = -2.5709.
        AssertFloat(wet.VelocityPx.Y).IsEqualApprox(-2.5709f, 0.001f);
        AssertFloat(wet.VelocityPx.Y).IsLessEqual(2f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CorruptorVileSpitTimerCadenceAndResets()
    {
        var fire = BaseCorruptor(new Vector3(2f, 0f, 0f));
        fire.Timer = 179f;
        fire = Enemy.StepAi005BeeState(fire, Enemy.Ai005BeeKind.Corruptor,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true));
        AssertBool(fire.SpawnVileSpit).IsTrue();
        AssertFloat(fire.Timer).IsEqual(0f);

        // At 180 ticks the timer resets even when line of sight/range fails.
        var blocked = BaseCorruptor(new Vector3(2f, 0f, 0f));
        blocked.Timer = 179f;
        blocked = Enemy.StepAi005BeeState(blocked, Enemy.Ai005BeeKind.Corruptor,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: false));
        AssertBool(blocked.SpawnVileSpit).IsFalse();
        AssertFloat(blocked.Timer).IsEqual(0f);

        // Mid-cycle increment does not fire.
        var mid = BaseCorruptor(new Vector3(2f, 0f, 0f));
        mid.Timer = 100f;
        mid = Enemy.StepAi005BeeState(mid, Enemy.Ai005BeeKind.Corruptor,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true));
        AssertBool(mid.SpawnVileSpit).IsFalse();
        AssertFloat(mid.Timer).IsEqual(101f);

        // justHit clears the timer before incrementing; final value 1.
        var hit = BaseCorruptor();
        hit.Timer = 100f;
        hit = Enemy.StepAi005BeeState(hit, Enemy.Ai005BeeKind.Corruptor,
            Ctx(target: new Vector3(100f, 0f, 0f), canHit: true, justHit: true));
        AssertBool(hit.SpawnVileSpit).IsFalse();
        AssertBool(hit.AttackTimerReset).IsTrue();
        AssertFloat(hit.Timer).IsEqual(1f);

        // Dead target skips the whole localAI[0] block (timer stays 179).
        var dead = BaseCorruptor();
        dead.Timer = 179f;
        dead = Enemy.StepAi005BeeState(dead, Enemy.Ai005BeeKind.Corruptor,
            Ctx(target: new Vector3(100f, 0f, 0f), targetDead: true, canHit: true,
                justHit: true));
        AssertBool(dead.SpawnVileSpit).IsFalse();
        AssertFloat(dead.Timer).IsEqual(179f);

        // 180 ticks from zero with LOS produce exactly one Vile Spit spawn flag.
        var cadence = BaseCorruptor(new Vector3(2f, 0f, 0f));
        int spawns = 0;
        for (int i = 0; i < 360; i++)
        {
            cadence = Enemy.StepAi005BeeState(cadence, Enemy.Ai005BeeKind.Corruptor,
                Ctx(target: new Vector3(100f, 0f, 0f), canHit: true));
            if (cadence.SpawnVileSpit) spawns++;
        }
        AssertInt(spawns).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VileSpitAimsOnceCapsAi0AndExtraStepsOnSecondTick()
    {
        var state = new Enemy.VileSpitState { Direction = 1 };
        var ctx = new Enemy.VileSpitStepContext
        {
            SelfCenterPx = Vector3.Zero,
            TargetCenterPx = new Vector3(100f, 0f, 0f),
            TargetAvailable = true,
        };
        state = Enemy.StepVileSpitState(state, ctx);
        AssertBool(state.Aimed).IsTrue();
        AssertFloat(state.VelocityPx.X).IsEqualApprox(7f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqual(0f);
        AssertInt(state.Direction).IsEqual(1);
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertBool(state.ExtraStep).IsFalse();
        AssertFloat(state.Rotation).IsEqualApprox(0.4f, 0.0001f);

        // Second tick: ai[0] == 2 => extra step flag, velocity not re-aimed.
        ctx.TargetCenterPx = new Vector3(0f, 100f, 0f);
        state = Enemy.StepVileSpitState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(2f);
        AssertBool(state.ExtraStep).IsTrue();
        AssertFloat(state.VelocityPx.X).IsEqualApprox(7f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqual(0f);
        AssertFloat(state.Rotation).IsEqualApprox(0.8f, 0.0001f);

        // ai[0] caps at 3, extra step false afterward, rotation keeps spinning.
        state = Enemy.StepVileSpitState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(3f);
        AssertBool(state.ExtraStep).IsFalse();
        AssertFloat(state.Rotation).IsEqualApprox(1.2f, 0.0001f);
        state = Enemy.StepVileSpitState(state, ctx);
        AssertFloat(state.Ai0).IsEqual(3f);
        AssertBool(state.ExtraStep).IsFalse();
        AssertFloat(state.Rotation).IsEqualApprox(1.6f, 0.0001f);

        // Left-facing target yields negative X aim and negative spin.
        var left = Enemy.StepVileSpitState(new Enemy.VileSpitState { Direction = 1 },
            new Enemy.VileSpitStepContext
            {
                SelfCenterPx = Vector3.Zero,
                TargetCenterPx = new Vector3(-100f, 0f, 0f),
                TargetAvailable = true,
            });
        AssertFloat(left.VelocityPx.X).IsEqualApprox(-7f, 0.0001f);
        AssertInt(left.Direction).IsEqual(-1);
        AssertFloat(left.Rotation).IsEqualApprox(-0.4f, 0.0001f);

        // 3D target preserves 7 px/tick magnitude.
        var diag = Enemy.StepVileSpitState(new Enemy.VileSpitState { Direction = 1 },
            new Enemy.VileSpitStepContext
            {
                SelfCenterPx = Vector3.Zero,
                TargetCenterPx = new Vector3(100f, 100f, 100f),
                TargetAvailable = true,
            });
        AssertFloat(diag.VelocityPx.Length()).IsEqualApprox(7f, 0.0002f);
        AssertFloat(diag.VelocityPx.X).IsEqualApprox(diag.VelocityPx.Y, 0.0002f);
        AssertFloat(diag.VelocityPx.Y).IsEqualApprox(diag.VelocityPx.Z, 0.0002f);

        // Without a target it never aims or moves, but ai[0] still increments.
        var idle = Enemy.StepVileSpitState(new Enemy.VileSpitState { Direction = 1 },
            new Enemy.VileSpitStepContext
            {
                SelfCenterPx = Vector3.Zero,
                TargetCenterPx = new Vector3(100f, 0f, 0f),
                TargetAvailable = false,
            });
        AssertBool(idle.Aimed).IsFalse();
        AssertFloat(idle.VelocityPx.Length()).IsEqual(0f);
        AssertFloat(idle.Ai0).IsEqual(1f);
    }
}
