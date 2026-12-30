using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI097-NEBULABRAIN: pure vanilla AI_097 Nebula Brain tests (orb cadence,
/// movement lerp/close damp, teleport schedule/execute, vanish fade and dead
/// player reset).
/// </summary>
[TestSuite]
public partial class Ai097NebulaBrainTests
{
    private static LunarEnemy.Ai097State Step(LunarEnemy.Ai097State state,
        LunarEnemy.Ai097StepContext ctx) => LunarEnemy.StepAi097State(state, ctx);

    private static LunarEnemy.Ai097StepContext Ctx(Vector3 player, Vector3 self = default,
        bool canHit = true, bool targetAvailable = true) => new()
        {
            TargetAvailable = targetAvailable,
            SelfCenterPx = self,
            PlayerCenterPx = player,
            CanHitPlayer = canHit,
        };

    [TestCase]
    [RequireGodotRuntime]
    public void OrbCadenceFirst180TicksAndVelocityBounds()
    {
        var state = new LunarEnemy.Ai097State { Direction = 1 };
        Vector3 orbVel = new(2f, -1f, 0.5f);
        var ctx = Ctx(Vector3.Zero);
        ctx.OrbVelocityPx = orbVel;
        int shots = 0;
        for (int i = 0; i < 180; i++)
        {
            state = Step(state, ctx);
            if (state.SpawnOrb)
            {
                shots++;
                AssertFloat(state.OrbVelocityPx.X).IsEqual(2f);
                AssertFloat(state.OrbVelocityPx.Y).IsEqual(-1f);
                AssertFloat(state.OrbVelocityPx.Z).IsEqual(0.5f);
            }
        }
        AssertInt(shots).IsEqual(3);
        AssertFloat(state.LocalAi2).IsEqual(180f);
        state = Step(state, ctx);
        AssertBool(state.SpawnOrb).IsFalse();
        AssertFloat(state.LocalAi2).IsEqual(180f);

        // Generated orb velocity: horizontal 1.5..4, downward 0..2.5.
        for (int i = 0; i < 200; i++)
        {
            Vector3 v = LunarEnemy.GenerateAi097OrbVelocityPx();
            float horizontal = new Vector2(v.X, v.Z).Length();
            AssertFloat(horizontal).IsGreaterEqual(1.499f);
            AssertFloat(horizontal).IsLessEqual(4.001f);
            AssertFloat(v.Y).IsLessEqual(0.001f);
            AssertFloat(v.Y).IsGreaterEqual(-2.501f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MovementLerpCloseDampAndRotation()
    {
        // Far target / no LOS: desired clamped to 7 and lerped /30.
        var far = new LunarEnemy.Ai097State { Direction = 1 };
        var farCtx = Ctx(new Vector3(1000f, 0f, 0f), canHit: false);
        far = Step(far, farCtx);
        Vector3 toPlayer = new Vector3(1000f, 0f, 0f) -
            new Vector3(20f, -6f, 0f);
        Vector3 desired = toPlayer.Normalized() * 7f;
        AssertFloat(far.VelocityPx.X).IsEqualApprox(desired.X / 30f, 0.0003f);
        AssertFloat(far.VelocityPx.Y).IsEqualApprox(desired.Y / 30f, 0.0003f);
        AssertInt(far.Direction).IsEqual(1);
        AssertFloat(far.Ai0).IsEqual(1f);

        // Within 400 px and visible: velocity *= 0.98; rotation uses pre-damp vx.
        var close = new LunarEnemy.Ai097State
        {
            Direction = 1,
            VelocityPx = new Vector3(5f, 0f, 0f),
        };
        close = Step(close, Ctx(Vector3.Zero, canHit: true));
        AssertFloat(close.VelocityPx.X).IsEqualApprox(4.9f, 0.0003f);
        AssertFloat(close.Rotation).IsEqualApprox(0.5f, 0.0003f);

        // Target left sets direction -1; rotation = abs(vx)*(-1)*0.1.
        var left = new LunarEnemy.Ai097State
        {
            Direction = 1,
            VelocityPx = new Vector3(2f, 3f, 0f),
        };
        left = Step(left, Ctx(new Vector3(-1000f, 0f, 0f), canHit: false));
        AssertInt(left.Direction).IsEqual(-1);
        AssertFloat(left.Rotation).IsEqualApprox(-0.2f, 0.0003f);

        // 3D far target with Z component lerps all axes.
        var diagonal = new LunarEnemy.Ai097State { Direction = 1 };
        diagonal = Step(diagonal, Ctx(new Vector3(0f, 0f, 1000f), canHit: false));
        AssertFloat(diagonal.VelocityPx.X).IsLess(0f);
        AssertFloat(diagonal.VelocityPx.Z).IsGreater(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TeleportScheduleExecuteVanishFadeAndDeadReset()
    {
        // ai0 479 -> 480 with valid candidate: schedule teleport for next tick.
        var scheduled = new LunarEnemy.Ai097State { Ai0 = 479f, Ai1 = 0f };
        var schedCtx = Ctx(Vector3.Zero);
        schedCtx.HasTeleportCandidate = true;
        schedCtx.TeleportCandidatePx = new Vector3(300f, 200f, 50f);
        scheduled = Step(scheduled, schedCtx);
        AssertFloat(scheduled.Ai0).IsEqual(0f);
        AssertBool(scheduled.TeleportScheduled).IsTrue();
        AssertBool(scheduled.TeleportPerformed).IsFalse();
        AssertBool(scheduled.HasTeleportTarget).IsTrue();
        AssertFloat(scheduled.Ai1).IsEqual(20f);
        AssertFloat(scheduled.TeleportTargetPx.X).IsEqual(300f);
        AssertFloat(scheduled.TeleportTargetPx.Y).IsEqual(200f);
        AssertFloat(scheduled.TeleportTargetPx.Z).IsEqual(50f);

        // Next tick executes teleport, zeroes velocity and clears target.
        scheduled.VelocityPx = new Vector3(3f, 0f, 0f);
        scheduled = Step(scheduled, Ctx(Vector3.Zero));
        AssertBool(scheduled.TeleportPerformed).IsTrue();
        AssertBool(scheduled.PlayTeleportSound).IsTrue();
        AssertBool(scheduled.HasTeleportTarget).IsFalse();
        AssertFloat(scheduled.VelocityPx.Length()).IsEqual(0f);
        AssertFloat(scheduled.Ai0).IsEqual(1f);

        // Candidate failure leaves ai0 reset and ai1 normal.
        var failed = new LunarEnemy.Ai097State { Ai0 = 479f, Ai1 = 0f };
        failed = Step(failed, Ctx(Vector3.Zero));
        AssertFloat(failed.Ai0).IsEqual(0f);
        AssertFloat(failed.Ai1).IsEqual(0f);
        AssertBool(failed.TeleportScheduled).IsFalse();
        AssertBool(failed.HasTeleportTarget).IsFalse();

        // Dead/invalid player sets ai1=1 then fades 3 ticks before despawn.
        var vanish = new LunarEnemy.Ai097State { Ai0 = 77f, Ai1 = 0f };
        var deadCtx = Ctx(Vector3.Zero, targetAvailable: false);
        vanish = Step(vanish, deadCtx);
        AssertFloat(vanish.Ai0).IsEqual(0f);
        AssertFloat(vanish.Ai1).IsEqual(1f);
        AssertFloat(vanish.Ai3).IsEqual(2f);
        AssertFloat(vanish.LocalAi3).IsEqual(1f);
        AssertBool(vanish.PlayTeleportSound).IsTrue();
        AssertBool(vanish.Despawned).IsFalse();
        vanish = Step(vanish, deadCtx);
        AssertFloat(vanish.Ai3).IsEqual(1f);
        AssertBool(vanish.Despawned).IsFalse();
        vanish = Step(vanish, deadCtx);
        AssertFloat(vanish.Ai3).IsEqual(0f);
        AssertBool(vanish.Despawned).IsTrue();
    }
}
