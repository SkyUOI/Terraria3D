using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI026-LUNAR-VARIANTS: pure vanilla AI_026 tests for NPC 410 Twinkle
/// (StardustTwinkle) and NPC 423 Evolution Beast (NebulaBeast): acceleration,
/// speed caps, wrong-way/over-speed damping, stuck counter, obstacle hops,
/// Twinkle 240-tick / above-player Projectile 538 trigger, Evolution Beast
/// charge windup/backward Projectile 575/cooldown and close-range hop.
/// </summary>
[TestSuite]
public partial class Ai026LunarTests
{
    private static LunarEnemy.LunarAi026State Step(
        LunarEnemy.LunarAi026State state, LunarEnemy.LunarAi026Kind kind,
        Vector3 toPlayerPx, bool targetValid = true, bool onFloor = true, bool wet = false,
        bool moved = true, bool justHit = false, float obstacleJump = 0f,
        int cooldownRoll = 0) =>
        LunarEnemy.StepLunarAi026State(state, kind, new LunarEnemy.LunarAi026Context
        {
            ToPlayerPx = toPlayerPx,
            TargetAvailable = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            Moved = moved,
            JustHit = justHit,
            ObstacleJumpPx = obstacleJump,
            CooldownRoll = cooldownRoll,
        });

    private static LunarEnemy.LunarAi026State BaseState(Vector3 velocityPx) => new()
    {
        Heading = new Vector3(1f, 0f, 0f),
        Direction = 1,
        SpriteDirection = 1,
        DirectionY = 1,
        VelocityPx = velocityPx,
    };

    [TestCase]
    [RequireGodotRuntime]
    public void TwinkleAcceleratesAt02CapsAt6DampsWrongWayAndOverspeed()
    {
        var state = BaseState(Vector3.Zero);
        state = Step(state, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(state.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.VelocityPx.Z).IsEqualApprox(0f, 0.0001f);
        AssertFloat(state.Ai1).IsEqual(1f);
        AssertFloat(state.Ai3).IsEqual(0f);

        for (int i = 0; i < 100; i++)
            state = Step(state, LunarEnemy.LunarAi026Kind.StardustTwinkle,
                new Vector3(100f, 0f, 0f));
        AssertFloat(state.VelocityPx.X).IsEqualApprox(6f, 0.0001f);

        // Above max speed on the floor: velocity (including Y) damped *0.8.
        var tooFast = Step(BaseState(new Vector3(8f, 2f, 0f)),
            LunarEnemy.LunarAi026Kind.StardustTwinkle, new Vector3(100f, 0f, 0f));
        AssertFloat(tooFast.VelocityPx.X).IsEqualApprox(6.4f, 0.0001f);
        // Gravity runs after AI: +2 * 0.8 = 1.6, then -0.3 = 1.3.
        AssertFloat(tooFast.VelocityPx.Y).IsEqualApprox(1.3f, 0.0001f);

        // Airborne over-speed is not damped and gravity is applied (-0.3).
        var airFast = Step(BaseState(new Vector3(8f, 0f, 0f)),
            LunarEnemy.LunarAi026Kind.StardustTwinkle, new Vector3(100f, 0f, 0f),
            onFloor: false);
        AssertFloat(airFast.VelocityPx.X).IsEqualApprox(8f, 0.0001f);
        AssertFloat(airFast.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);

        // Wrong-way on floor: 0.9 damping then 0.2 acceleration; wrong-way also
        // double-increments ai[3] (pre-increment + stuck increment).
        var wrongWay = Step(BaseState(new Vector3(-4f, 0f, 0f)),
            LunarEnemy.LunarAi026Kind.StardustTwinkle, new Vector3(100f, 0f, 0f));
        AssertFloat(wrongWay.VelocityPx.X).IsEqualApprox(-3.4f, 0.0001f);
        AssertFloat(wrongWay.Ai3).IsEqual(2f);

        // Heading along +Z accelerates on Z only.
        var zState = BaseState(Vector3.Zero);
        zState.Heading = new Vector3(0f, 0f, 1f);
        zState = Step(zState, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(0f, 0f, 100f));
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.2f, 0.0001f);
        AssertFloat(zState.VelocityPx.X).IsEqualApprox(0f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TwinkleExplodesAt240TicksOrAbovePlayerWithin20PxAndDespawns()
    {
        // Lifetime 239 -> 240 triggers 538 burst and despawn.
        var lifetime = BaseState(Vector3.Zero);
        lifetime.Ai1 = 239f;
        lifetime = Step(lifetime, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(100f, 0f, 0f));
        AssertBool(lifetime.SpawnProjectile).IsTrue();
        AssertInt(lifetime.ProjectileKind).IsEqual(538);
        AssertBool(lifetime.DespawnRequested).IsTrue();
        AssertFloat(lifetime.Ai1).IsEqual(240f);
        AssertFloat(lifetime.VelocityPx.X).IsEqualApprox(0f, 0.0001f);

        // Above player within 20 px 3D horizontal radius triggers early.
        var above = BaseState(Vector3.Zero);
        above.Ai1 = 10f;
        above = Step(above, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(10f, 300f, 10f));
        AssertBool(above.SpawnProjectile).IsTrue();
        AssertInt(above.ProjectileKind).IsEqual(538);
        AssertBool(above.DespawnRequested).IsTrue();
        AssertFloat(above.Ai1).IsEqual(11f);

        // Horizontal window is strict < 20 px.
        var tooWide = BaseState(Vector3.Zero);
        tooWide.Ai1 = 10f;
        tooWide = Step(tooWide, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(20.5f, 300f, 0f));
        AssertBool(tooWide.SpawnProjectile).IsFalse();
        AssertBool(tooWide.DespawnRequested).IsFalse();
        AssertFloat(tooWide.Ai1).IsEqual(11f);

        // Player below does not trigger.
        var below = BaseState(Vector3.Zero);
        below.Ai1 = 10f;
        below = Step(below, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(0f, -300f, 0f));
        AssertBool(below.SpawnProjectile).IsFalse();
        AssertFloat(below.Ai1).IsEqual(11f);

        // Only triggers when velocity.Y == 0 (not while jumping upward).
        var jumping = BaseState(new Vector3(0f, 5f, 0f));
        jumping.Ai1 = 10f;
        jumping = Step(jumping, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(0f, 300f, 0f), onFloor: false);
        AssertBool(jumping.SpawnProjectile).IsFalse();
        AssertFloat(jumping.VelocityPx.Y).IsEqualApprox(4.7f, 0.0001f);

        // Out of 800 px range does not trigger.
        var far = BaseState(Vector3.Zero);
        far.Ai1 = 10f;
        far = Step(far, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(0f, 900f, 0f));
        AssertBool(far.SpawnProjectile).IsFalse();
        AssertFloat(far.Ai1).IsEqual(11f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EvolutionBeastChargeWindupsFires575BackwardAndSleeps()
    {
        // ai[1] 179 -> 180 while grounded within 500 px enters ai[2]=1 and resets ai[1].
        var enter = BaseState(new Vector3(4f, 0f, 0f));
        enter.Ai1 = 179f;
        enter = Step(enter, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(100f, 0f, 0f));
        AssertFloat(enter.Ai1).IsEqual(0f);
        AssertFloat(enter.Ai2).IsEqual(1f);
        AssertBool(enter.ChargeStarted).IsTrue();
        AssertFloat(enter.VelocityPx.X).IsEqualApprox(4f, 0.0001f);

        // Not grounded or out of range does not enter charge.
        var airborne = BaseState(new Vector3(4f, 0f, 0f));
        airborne.Ai1 = 179f;
        airborne = Step(airborne, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(100f, 0f, 0f), onFloor: false);
        AssertFloat(airborne.Ai1).IsEqual(180f);
        AssertFloat(airborne.Ai2).IsEqual(0f);
        AssertBool(airborne.ChargeStarted).IsFalse();

        // Charge tick 29 -> 30: horizontal *0.7, then +0.2 acceleration;
        // Projectile 575 spawns 20 px behind heading moving backward 7 px/tick.
        var fire = BaseState(new Vector3(4f, 0f, 0f));
        fire.Ai1 = 29f;
        fire.Ai2 = 1f;
        fire = Step(fire, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(100f, 0f, 0f), cooldownRoll: 450);
        AssertBool(fire.SpawnProjectile).IsTrue();
        AssertInt(fire.ProjectileKind).IsEqual(575);
        AssertFloat(fire.ProjectileOriginOffsetPx.X).IsEqualApprox(-20f, 0.0001f);
        AssertFloat(fire.ProjectileVelocityPx.X).IsEqualApprox(-7f, 0.0001f);
        AssertFloat(fire.ProjectileVelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(fire.Ai1).IsEqual(30f);
        AssertFloat(fire.VelocityPx.X).IsEqualApprox(3f, 0.0001f);

        // Charge tick 59 -> 60 sleeps for signed cooldown -450 and clears ai[2];
        // horizontal 1 * 0.7 + 0.2 acceleration = 0.9.
        var finish = BaseState(new Vector3(1f, 0f, 0f));
        finish.Ai1 = 59f;
        finish.Ai2 = 1f;
        finish = Step(finish, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(100f, 0f, 0f), cooldownRoll: 450);
        AssertBool(finish.SpawnProjectile).IsFalse();
        AssertFloat(finish.Ai1).IsEqual(-450f);
        AssertFloat(finish.Ai2).IsEqual(0f);
        AssertFloat(finish.VelocityPx.X).IsEqualApprox(0.9f, 0.0001f);

        // Invalid cooldown roll falls back to 320 ticks.
        var fallback = BaseState(new Vector3(1f, 0f, 0f));
        fallback.Ai1 = 59f;
        fallback.Ai2 = 1f;
        fallback = Step(fallback, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(100f, 0f, 0f), cooldownRoll: 0);
        AssertFloat(fallback.Ai1).IsEqual(-320f);
        AssertFloat(fallback.Ai2).IsEqual(0f);

        // Close-range hop: grounded, dist 50 < 100, moving >3 px/tick toward player:
        // +4 px/tick upward, gravity after AI yields 3.7; horizontal accelerates 4 -> 4.2.
        var hop = BaseState(new Vector3(4f, 0f, 0f));
        hop.Ai1 = 10f;
        hop = Step(hop, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(50f, 0f, 0f));
        AssertFloat(hop.VelocityPx.X).IsEqualApprox(4.2f, 0.0001f);
        AssertFloat(hop.VelocityPx.Y).IsEqualApprox(3.7f, 0.0001f);

        // Slow or moving away: no hop.
        var slow = BaseState(new Vector3(2f, 0f, 0f));
        slow.Ai1 = 10f;
        slow = Step(slow, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(50f, 0f, 0f));
        AssertFloat(slow.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(slow.VelocityPx.X).IsEqualApprox(2.2f, 0.0001f);

        var away = BaseState(new Vector3(-4f, 0f, 0f));
        away.Ai1 = 10f;
        away = Step(away, LunarEnemy.LunarAi026Kind.NebulaBeast,
            new Vector3(50f, 0f, 0f));
        AssertFloat(away.VelocityPx.Y).IsEqualApprox(0f, 0.0001f);
        AssertFloat(away.VelocityPx.X).IsEqualApprox(-3.2f, 0.0001f);

        // Speed cap 10 px/tick.
        var fast = BaseState(Vector3.Zero);
        for (int i = 0; i < 100; i++)
            fast = Step(fast, LunarEnemy.LunarAi026Kind.NebulaBeast,
                new Vector3(300f, 0f, 0f));
        AssertFloat(fast.VelocityPx.X).IsEqualApprox(10f, 0.0001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StuckCounterResetsFlipsDirectionAndObstacleHop()
    {
        // Wrong-way increments ai[3] twice in one tick.
        var wrong = BaseState(new Vector3(-4f, 0f, 0f));
        wrong = Step(wrong, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(300f, 0f, 0f));
        AssertFloat(wrong.Ai3).IsEqual(2f);

        // ai[3] 300 -> 301 resets to 0 (> 300 strict).
        var cap = BaseState(Vector3.Zero);
        cap.Ai3 = 300f;
        cap = Step(cap, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(300f, 0f, 0f), moved: true);
        AssertFloat(cap.Ai3).IsEqual(0f);

        // Close <200 px reset applies only when !flag3 (moved true, under 30).
        var close = BaseState(Vector3.Zero);
        close.Ai3 = 20f;
        close = Step(close, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(100f, 0f, 0f), moved: true);
        AssertFloat(close.Ai3).IsEqual(0f);

        // justHit clears ai[3].
        var hit = BaseState(Vector3.Zero);
        hit.Ai3 = 25f;
        hit = Step(hit, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(300f, 0f, 0f), moved: false, justHit: true);
        AssertFloat(hit.Ai3).IsEqual(0f);

        // Stuck with blocked velocity: first floor tick ai[0]=1, second tick flips
        // direction/heading and acceleration pushes -X.
        var flip = BaseState(Vector3.Zero);
        flip.Ai3 = 30f;
        flip = Step(flip, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(300f, 0f, 0f), moved: true);
        AssertFloat(flip.Ai0).IsEqual(1f);
        AssertInt(flip.Direction).IsEqual(1);
        // Simulate MoveAndSlide collision zeroing velocity while stuck.
        flip.VelocityPx = Vector3.Zero;
        flip = Step(flip, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(300f, 0f, 0f), moved: true);
        AssertFloat(flip.Ai0).IsEqual(0f);
        AssertInt(flip.Direction).IsEqual(-1);
        AssertInt(flip.SpriteDirection).IsEqual(-1);
        AssertFloat(flip.Heading.X).IsEqualApprox(-1f, 0.0001f);
        AssertFloat(flip.VelocityPx.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertInt(flip.DirectionY).IsEqual(-1);

        // Obstacle jump 8.5 overwrites upward velocity then gravity subtracts 0.3.
        var jump = BaseState(new Vector3(4f, 0f, 0f));
        jump = Step(jump, LunarEnemy.LunarAi026Kind.StardustTwinkle,
            new Vector3(300f, 0f, 0f), obstacleJump: 8.5f);
        AssertFloat(jump.VelocityPx.X).IsEqualApprox(4.2f, 0.0001f);
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(8.2f, 0.0001f);

        // Airborne obstacle probe does not jump.
        var airJump = Step(BaseState(new Vector3(4f, 0f, 0f)),
            LunarEnemy.LunarAi026Kind.StardustTwinkle, new Vector3(300f, 0f, 0f),
            onFloor: false, obstacleJump: 8.5f);
        AssertFloat(airJump.VelocityPx.Y).IsEqualApprox(-0.3f, 0.0001f);
    }
}
