using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-WALLCREEPER-AI040-WALL-FORMS: pure vanilla AI_040 wall-creeper tests
/// (8 px grid snap steering, no-LOS spiral, collision bounce with oldVelocity
/// and Expert Projectile 472 counter).
/// </summary>
[TestSuite]
public partial class WallCreeperAi040Tests
{
    private static Enemy.WallCreeperAi040State Step(Enemy.WallCreeperAi040State state,
        Enemy.WallCreeperAi040Kind kind, Enemy.WallCreeperAi040Context ctx) =>
        Enemy.StepWallCreeperAi040State(state, kind, ctx);

    private static Enemy.WallCreeperAi040Context Ctx(Vector3 player,
        Vector3 self = default, bool canHit = true) => new()
        {
            TargetAvailable = true,
            SelfCenterPx = self,
            PlayerCenterPx = player,
            CanHitPlayer = canHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void GridSnapAccelerationByKindAndCrossZeroDoubleSteer()
    {
        // Base 2 px/tick speed / 0.08 accel toward snapped target (100 -> 96).
        var baseState = new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f };
        baseState = Step(baseState, Enemy.WallCreeperAi040Kind.BlackRecluse,
            Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(baseState.VelocityPx.X).IsEqualApprox(0.08f, 0.0002f);
        AssertFloat(baseState.VelocityPx.Y).IsEqual(0f);
        AssertFloat(baseState.Direction).IsEqual(1f);

        // Jungle Creeper 3 / 0.12.
        var jungle = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.JungleCreeper, Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(jungle.VelocityPx.X).IsEqualApprox(0.12f, 0.0002f);

        // Desert Scorpion 4 / 0.16 and 8 px grid snap: 27 px snaps to 24 px.
        var scorpion = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.DesertScorpion, Ctx(new Vector3(27f, 0f, 0f)));
        AssertFloat(scorpion.VelocityPx.X).IsEqualApprox(0.16f, 0.0002f);

        // 3D Z axis maps the same steering rule; negative Z sets DirectionZ=-1.
        var zAxis = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.WallCreeper, Ctx(new Vector3(0f, 0f, -100f)));
        AssertFloat(zAxis.VelocityPx.X).IsEqual(0f);
        AssertFloat(zAxis.VelocityPx.Z).IsEqualApprox(-0.08f, 0.0002f);
        AssertFloat(zAxis.DirectionZ).IsEqual(-1f);

        // Crossing zero doubles acceleration: -1 -> -0.84 at 0.08 accel.
        var crossing = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(-1f, 0f, 0f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper, Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(crossing.VelocityPx.X).IsEqualApprox(-0.84f, 0.0002f);

        // Decelerating when above desired velocity subtracts one accel.
        var over = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(3f, 0f, 0f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper, Ctx(new Vector3(100f, 0f, 0f)));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(2.92f, 0.0002f);

        // Zero grid delta reuses existing velocity as desired.
        var zeroDelta = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(1.5f, 0f, 0f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f)));
        AssertFloat(zeroDelta.VelocityPx.X).IsEqualApprox(1.5f, 0.0002f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NoLineOfSightSpiralResetAndDampClamp()
    {
        // ai[0] 0 -> 1: +Y is up so Terraria velocity.Y += 0.023 (down) is -0.023;
        // horizontal sweep starts with -0.023 then desired 2*0.007 = +0.014.
        var state = new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f };
        state = Step(state, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(-0.023f, 0.0002f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.009f, 0.0002f);

        // ai[0] >= 100 uses the +horizontal sweep branch.
        var positive = Step(new Enemy.WallCreeperAi040State
        {
            Ai0 = 100f,
            Direction = 1f,
            DirectionZ = 1f,
        }, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertFloat(positive.Ai0).IsEqual(101f);
        AssertFloat(positive.VelocityPx.X).IsEqualApprox(0.037f, 0.0002f);
        AssertFloat(positive.VelocityPx.Y).IsEqualApprox(-0.023f, 0.0002f);

        // ai[0] > 200 resets to -200 after applying the >100 sweep.
        var wrap = Step(new Enemy.WallCreeperAi040State
        {
            Ai0 = 200f,
            Direction = 1f,
            DirectionZ = 1f,
        }, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertFloat(wrap.Ai0).IsEqual(-200f);
        AssertFloat(wrap.VelocityPx.X).IsEqualApprox(0.037f, 0.0002f);

        // ai[0] == -100 increments to -99 (inside [-100,100]) => negative sweep.
        var negative = Step(new Enemy.WallCreeperAi040State
        {
            Ai0 = -100f,
            Direction = 1f,
            DirectionZ = 1f,
        }, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertFloat(negative.Ai0).IsEqual(-99f);
        AssertFloat(negative.VelocityPx.X).IsEqualApprox(-0.009f, 0.0002f);

        // Components over 1.5 damp *0.9; then components clamp to +/-3.
        var damp = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(2f, 2f, 2f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertFloat(damp.VelocityPx.X).IsEqualApprox(1.7919f, 0.001f);
        AssertFloat(damp.VelocityPx.Y).IsEqualApprox(1.7793f, 0.001f);
        AssertFloat(damp.VelocityPx.Z).IsEqualApprox(1.8f, 0.001f);

        var clamp = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(10f, 10f, 10f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper,
            Ctx(new Vector3(100f, 0f, 0f), canHit: false));
        AssertFloat(clamp.VelocityPx.X).IsEqual(3f);
        AssertFloat(clamp.VelocityPx.Y).IsEqual(3f);
        AssertFloat(clamp.VelocityPx.Z).IsEqual(3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CollisionBounceOldVelocityAndExpertSpitCounter()
    {
        // X bounce uses oldVelocity * -0.5, then minimum -2 when facing right.
        var bounceRightFacing = new Enemy.WallCreeperAi040Context
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = Vector3.Zero,
            CanHitPlayer = true,
            CollideX = true,
            OldVelocityPx = new Vector3(2f, 0f, 0f),
        };
        var bx = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(1f, 0f, 0f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper, bounceRightFacing);
        AssertFloat(bx.VelocityPx.X).IsEqual(-2f);

        // Facing left mirrored: old -2 -> +1 -> minimum +2.
        var bounceLeftFacing = new Enemy.WallCreeperAi040Context
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = Vector3.Zero,
            CanHitPlayer = true,
            CollideX = true,
            OldVelocityPx = new Vector3(-2f, 0f, 0f),
        };
        var bx2 = Step(new Enemy.WallCreeperAi040State
        {
            Direction = -1f,
            DirectionZ = 1f,
            VelocityPx = new Vector3(-1f, 0f, 0f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper, bounceLeftFacing);
        AssertFloat(bx2.VelocityPx.X).IsEqual(2f);

        // Y bounce: Y-up old -1 -> +0.5 -> minimum 2; old +1 -> -0.5 -> -2.
        var byUp = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.WallCreeper, new Enemy.WallCreeperAi040Context
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = Vector3.Zero,
                CanHitPlayer = true,
                CollideY = true,
                OldVelocityPx = new Vector3(0f, -1f, 0f),
            });
        AssertFloat(byUp.VelocityPx.Y).IsEqual(2f);
        var byDown = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.WallCreeper, new Enemy.WallCreeperAi040Context
            {
                TargetAvailable = true,
                SelfCenterPx = Vector3.Zero,
                PlayerCenterPx = Vector3.Zero,
                CanHitPlayer = true,
                CollideY = true,
                OldVelocityPx = new Vector3(0f, 1f, 0f),
            });
        AssertFloat(byDown.VelocityPx.Y).IsEqual(-2f);

        // 3D Z bounce mirrors X with DirectionZ.
        var bz = Step(new Enemy.WallCreeperAi040State
        {
            Direction = 1f,
            DirectionZ = -1f,
            VelocityPx = new Vector3(0f, 0f, -1f),
        }, Enemy.WallCreeperAi040Kind.WallCreeper, new Enemy.WallCreeperAi040Context
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = Vector3.Zero,
            CanHitPlayer = true,
            CollideZ = true,
            OldVelocityPx = new Vector3(0f, 0f, -2f),
        });
        AssertFloat(bz.VelocityPx.Z).IsEqual(2f);

        // Expert Black Recluse: localAI[0] increments and fires when > roll.
        var counterCtx = new Enemy.WallCreeperAi040Context
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = Vector3.Zero,
            CanHitPlayer = true,
            ExpertMode = true,
            AttackThresholdRoll = 1,
            HitCooldownRoll = 20,
        };
        var counter = new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f };
        counter = Step(counter, Enemy.WallCreeperAi040Kind.BlackRecluse, counterCtx);
        AssertFloat(counter.LocalAi0).IsEqual(1f);
        AssertBool(counter.SpawnProjectile).IsFalse();
        counterCtx.AttackThresholdRoll = 0;
        counter = Step(counter, Enemy.WallCreeperAi040Kind.BlackRecluse, counterCtx);
        AssertFloat(counter.LocalAi0).IsEqual(0f);
        AssertBool(counter.SpawnProjectile).IsTrue();

        // Non-expert and non-eligible kinds never accumulate or fire.
        var nonExpert = new Enemy.WallCreeperAi040Context
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = Vector3.Zero,
            CanHitPlayer = true,
            ExpertMode = false,
            AttackThresholdRoll = 0,
        };
        var noAttack = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.BlackRecluse, nonExpert);
        AssertFloat(noAttack.LocalAi0).IsEqual(0f);
        AssertBool(noAttack.SpawnProjectile).IsFalse();
        var wrongKindCtx = counterCtx;
        wrongKindCtx.ExpertMode = true;
        var wallCreeper = Step(new Enemy.WallCreeperAi040State { Direction = 1f, DirectionZ = 1f },
            Enemy.WallCreeperAi040Kind.WallCreeper, wrongKindCtx);
        AssertFloat(wallCreeper.LocalAi0).IsEqual(0f);
        AssertBool(wallCreeper.SpawnProjectile).IsFalse();

        // justHit subtracts the 20..59 roll after increment, clamped at 0.
        var hitCtx = new Enemy.WallCreeperAi040Context
        {
            TargetAvailable = true,
            SelfCenterPx = Vector3.Zero,
            PlayerCenterPx = Vector3.Zero,
            CanHitPlayer = true,
            ExpertMode = true,
            JustHit = true,
            AttackThresholdRoll = 100,
            HitCooldownRoll = 59,
        };
        var hitCounter = Step(new Enemy.WallCreeperAi040State
        {
            LocalAi0 = 50f,
            LocalAi1 = 2f,
            Direction = 1f,
            DirectionZ = 1f,
        }, Enemy.WallCreeperAi040Kind.JungleCreeper, hitCtx);
        AssertFloat(hitCounter.LocalAi0).IsEqual(0f);
        AssertBool(hitCounter.SpawnProjectile).IsFalse();
        AssertFloat(hitCounter.LocalAi1).IsEqual(1f);
    }
}
